using SIMS.Application.Common;
using SIMS.Application.Observers;
using SIMS.Application.Strategies;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public sealed record ClassListRow(Enrollment Enrollment, Student? Student);

/// <summary>Enrolment rules, grades, class lists and transcripts.</summary>
public class EnrollmentService
{
    private readonly IStudentReader _students;
    private readonly ICourseRepository _courses;
    private readonly IEnrollmentRepository _enrollments;
    private readonly IEnumerable<IEnrollmentObserver> _observers;
    private readonly IGpaStrategySelector _gpa;
    private readonly IClock _clock;

    public EnrollmentService(IStudentReader students, ICourseRepository courses, IEnrollmentRepository enrollments,
                             IEnumerable<IEnrollmentObserver> observers, IGpaStrategySelector gpa, IClock clock)
    {
        _students = students;
        _courses = courses;
        _enrollments = enrollments;
        _observers = observers;
        _gpa = gpa;
        _clock = clock;
    }

    /// <summary>TC04-TC06: a student may only join a course of their own programme, once.</summary>
    public Enrollment Enroll(string studentId, string courseCode)
    {
        var student = _students.GetById((studentId ?? "").Trim())
            ?? throw new DomainException($"Student {studentId} was not found.");
        if (student.Status != StudentStatus.Active)
            throw new DomainException($"Student {student.StudentId} is {student.Status.ToString().ToLowerInvariant()} and cannot be enrolled.");

        var course = _courses.GetByCode((courseCode ?? "").Trim())
            ?? throw new DomainException($"Course {courseCode} was not found.");

        if (!string.Equals(course.Programme, student.Programme, StringComparison.OrdinalIgnoreCase))
            throw new DomainException(
                $"Course {course.CourseCode} belongs to {course.Programme}, but the student is in {student.Programme}.");

        if (_enrollments.Find(student.StudentId, course.CourseCode) is not null)
            throw new DomainException($"Student {student.StudentId} is already enrolled in {course.CourseCode}.");

        var enrollment = new Enrollment(_enrollments.NextId(), student.StudentId, course.CourseCode, _clock.Today);
        _enrollments.Add(enrollment);
        foreach (var observer in _observers) observer.OnStudentEnrolled(enrollment, student, course);
        return enrollment;
    }

    /// <summary>A lecturer enters a grade (0-10) for a course that he or she teaches.</summary>
    public Enrollment AssignGrade(string staffId, string enrollmentId, decimal grade)
    {
        var enrollment = _enrollments.GetById(enrollmentId)
            ?? throw new DomainException($"Enrolment {enrollmentId} was not found.");
        var course = _courses.GetByCode(enrollment.CourseCode)
            ?? throw new DomainException($"Course {enrollment.CourseCode} was not found.");
        if (!string.Equals(course.StaffId, staffId, StringComparison.OrdinalIgnoreCase))
            throw new DomainException($"You do not teach {course.CourseCode}, so you cannot enter its grades.");

        enrollment.AssignGrade(grade);
        _enrollments.Update(enrollment);
        return enrollment;
    }

    public IReadOnlyList<ClassListRow> ClassList(string courseCode) =>
        _enrollments.ByCourse(courseCode)
            .Select(e => new ClassListRow(e, _students.GetById(e.StudentId)))
            .OrderBy(r => r.Student?.FullName ?? r.Enrollment.StudentId, StringComparer.Ordinal)
            .ToList();

    public Transcript BuildTranscript(string studentId)
    {
        var student = _students.GetById(studentId) ?? throw new DomainException($"Student {studentId} was not found.");
        var entries = _enrollments.ByStudent(student.StudentId)
            .Select(e => (Course: _courses.GetByCode(e.CourseCode), Enrollment: e))
            .Where(x => x.Course is not null)
            .Select(x => (x.Course!, x.Enrollment));
        return new Transcript(student, entries, _gpa.For(student.Programme));
    }

    public int CountEnrollments() => _enrollments.Count();
}
