using SIMS.Application.Common;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public sealed record CourseInput(string CourseCode, string Title, string Programme, int Credits, string? StaffId);

public sealed record CourseRow(Course Course, string? LecturerName, int EnrolledCount);

public class CourseService
{
    private readonly ICourseRepository _courses;
    private readonly IEnrollmentRepository _enrollments;
    private readonly IFacultyRepository _faculty;
    private readonly IAuditLogger _audit;

    public CourseService(ICourseRepository courses, IEnrollmentRepository enrollments,
                         IFacultyRepository faculty, IAuditLogger audit)
    {
        _courses = courses;
        _enrollments = enrollments;
        _faculty = faculty;
        _audit = audit;
    }

    public int Count() => _courses.Count();

    public IReadOnlyList<CourseRow> List(string? programme = null, string? staffId = null)
    {
        var lecturers = _faculty.GetAll().ToDictionary(f => f.StaffId, f => f.FullName, StringComparer.OrdinalIgnoreCase);
        return _courses.GetAll()
            .Where(c => string.IsNullOrWhiteSpace(programme) || c.Programme == programme)
            .Where(c => string.IsNullOrWhiteSpace(staffId) || string.Equals(c.StaffId, staffId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Programme).ThenBy(c => c.CourseCode, StringComparer.OrdinalIgnoreCase)
            .Select(c => new CourseRow(
                c,
                c.StaffId is not null && lecturers.TryGetValue(c.StaffId, out var name) ? name : null,
                _enrollments.ByCourse(c.CourseCode).Count))
            .ToList();
    }

    public Course? Get(string courseCode) => _courses.GetByCode(courseCode);

    public IReadOnlyList<Faculty> Lecturers() => _faculty.GetAll().OrderBy(f => f.FullName).ToList();

    public Course Add(CourseInput input, string actor)
    {
        var course = ToCourse(input);
        if (_courses.GetByCode(course.CourseCode) is not null)
            throw new DomainException($"A course with code {course.CourseCode} already exists.");
        _courses.Add(course);
        _audit.Log(actor, "AddCourse", course.CourseCode);
        return course;
    }

    public Course Update(CourseInput input, string actor)
    {
        var course = ToCourse(input);
        if (_courses.GetByCode(course.CourseCode) is null)
            throw new DomainException($"Course {course.CourseCode} was not found.");
        _courses.Update(course);
        _audit.Log(actor, "UpdateCourse", course.CourseCode);
        return course;
    }

    /// <summary>Deleting a course deletes its enrolments too (Course composes Enrollment).</summary>
    public int Delete(string courseCode, string actor)
    {
        if (_courses.GetByCode(courseCode) is null)
            throw new DomainException($"Course {courseCode} was not found.");
        var removed = _enrollments.DeleteByCourse(courseCode);
        _courses.Delete(courseCode);
        _audit.Log(actor, "DeleteCourse", $"{courseCode} ({removed} enrolments removed)");
        return removed;
    }

    private Course ToCourse(CourseInput input)
    {
        var programme = Programmes.Normalise(input.Programme)
            ?? throw new DomainException($"Unknown programme '{input.Programme}'.");
        if (!string.IsNullOrWhiteSpace(input.StaffId) && _faculty.GetByStaffId(input.StaffId.Trim()) is null)
            throw new DomainException($"Lecturer {input.StaffId} was not found.");
        return new Course(input.CourseCode, input.Title, programme, input.Credits, input.StaffId);
    }
}
