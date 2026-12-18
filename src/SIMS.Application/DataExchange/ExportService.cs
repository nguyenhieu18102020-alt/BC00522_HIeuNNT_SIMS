using System.Globalization;
using SIMS.Application.Common;
using SIMS.Application.Reports;
using SIMS.Application.Services;
using SIMS.Application.Strategies;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.DataExchange;

/// <summary>
/// Produces the tables that administrators, lecturers and students may download (Table 7).
/// Rows are produced lazily; the exporter writes them in blocks, so memory use is constant.
/// </summary>
public class ExportService
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly IStudentReader _students;
    private readonly ICourseRepository _courses;
    private readonly IEnrollmentRepository _enrollments;
    private readonly IGpaStrategySelector _gpa;
    private readonly ReportBuilder _report;
    private readonly IAuditLogger _audit;

    public ExportService(IStudentReader students, ICourseRepository courses, IEnrollmentRepository enrollments,
                         IGpaStrategySelector gpa, ReportBuilder report, IAuditLogger audit)
    {
        _students = students;
        _courses = courses;
        _enrollments = enrollments;
        _gpa = gpa;
        _report = report;
        _audit = audit;
    }

    /// <summary>Same columns as students.csv, so the file can be imported again.</summary>
    public ExportTable Students(string? programme, string? term, string actor)
    {
        _audit.Log(actor, "ExportStudents", string.IsNullOrWhiteSpace(programme) ? "all" : programme);
        var name = string.IsNullOrWhiteSpace(programme) ? "all" : Programmes.Slug(programme);
        var rows = _students.GetAll()
            .Where(s => string.IsNullOrWhiteSpace(programme) || s.Programme == programme)
            .Where(s => string.IsNullOrWhiteSpace(term)
                        || s.StudentId.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || s.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || s.Email.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(s => (IReadOnlyList<string>)new[]
            {
                s.StudentId, s.FullName, s.DateOfBirth.ToString("yyyy-MM-dd", Inv), s.Programme, s.Email, s.Status.ToString()
            });
        return new ExportTable($"sims-students-{name}.csv",
            ["StudentId", "FullName", "DateOfBirth", "Programme", "Email", "Status"], rows);
    }

    public ExportTable Courses(string? programme, string actor)
    {
        _audit.Log(actor, "ExportCourses", string.IsNullOrWhiteSpace(programme) ? "all" : programme);
        var name = string.IsNullOrWhiteSpace(programme) ? "all" : Programmes.Slug(programme);
        var rows = _courses.GetAll()
            .Where(c => string.IsNullOrWhiteSpace(programme) || c.Programme == programme)
            .OrderBy(c => c.CourseCode, StringComparer.OrdinalIgnoreCase)
            .Select(c => (IReadOnlyList<string>)new[]
            {
                c.CourseCode, c.Title, c.Programme, c.Credits.ToString(Inv), c.StaffId ?? ""
            });
        return new ExportTable($"sims-courses-{name}.csv",
            ["CourseCode", "Title", "Programme", "Credits", "StaffId"], rows);
    }

    /// <summary>The results report, built by the same ReportBuilder as the report page.</summary>
    public ExportTable Results(string? programme, string? courseCode, string? sort, string actor)
    {
        _audit.Log(actor, "ExportResults", $"{programme ?? "all"} {courseCode}".Trim());
        var name = string.IsNullOrWhiteSpace(programme) ? "all" : Programmes.Slug(programme);
        var rows = _report.ForProgramme(programme).ForCourse(courseCode).SortBy(sort).AllRows()
            .Select(r => (IReadOnlyList<string>)new[]
            {
                r.StudentId, r.FullName, r.Programme, r.Courses.ToString(Inv), r.Graded.ToString(Inv),
                r.Average?.ToString("0.00", Inv) ?? ""
            });
        return new ExportTable($"sims-report-{name}.csv",
            ["StudentId", "FullName", "Programme", "Courses", "Graded", "Average"], rows);
    }

    /// <param name="onlyStaffId">When set (a lecturer), the course must be taught by this person.</param>
    public ExportTable ClassList(string courseCode, string? onlyStaffId, string actor)
    {
        var course = _courses.GetByCode(courseCode) ?? throw new DomainException($"Course {courseCode} was not found.");
        if (onlyStaffId is not null && !string.Equals(course.StaffId, onlyStaffId, StringComparison.OrdinalIgnoreCase))
            throw new DomainException($"You do not teach {course.CourseCode}.");

        _audit.Log(actor, "ExportClassList", course.CourseCode);
        var rows = _enrollments.ByCourse(course.CourseCode)
            .Select(e => (Enrollment: e, Student: _students.GetById(e.StudentId)))
            .OrderBy(x => x.Student?.FullName ?? x.Enrollment.StudentId, StringComparer.Ordinal)
            .Select(x => (IReadOnlyList<string>)new[]
            {
                x.Enrollment.EnrollmentId, x.Enrollment.StudentId, x.Student?.FullName ?? "", x.Student?.Email ?? "",
                x.Enrollment.EnrolledOn.ToString("yyyy-MM-dd", Inv), x.Enrollment.Grade?.ToString("0.0", Inv) ?? ""
            });
        return new ExportTable($"sims-class-{course.CourseCode}.csv",
            ["EnrollmentId", "StudentId", "FullName", "Email", "EnrolledOn", "Grade"], rows);
    }

    public ExportTable StudentTranscript(string studentId, string actor)
    {
        var student = _students.GetById(studentId) ?? throw new DomainException($"Student {studentId} was not found.");
        var entries = _enrollments.ByStudent(student.StudentId)
            .Select(e => (Course: _courses.GetByCode(e.CourseCode), Enrollment: e))
            .Where(x => x.Course is not null)
            .Select(x => (x.Course!, x.Enrollment));
        var transcript = new Transcript(student, entries, _gpa.For(student.Programme));

        _audit.Log(actor, "ExportTranscript", student.StudentId);
        var rows = transcript.Lines
            .Select(l => (IReadOnlyList<string>)new[]
            {
                l.CourseCode, l.Title, l.Credits.ToString(Inv), l.Grade?.ToString("0.0", Inv) ?? "",
                l.Points?.ToString("0.0", Inv) ?? "", l.Result
            })
            .Append(new[]
            {
                "GPA", transcript.Strategy.Label, transcript.TotalCredits.ToString(Inv), "",
                transcript.Gpa?.ToString("0.00", Inv) ?? "", ""
            });
        return new ExportTable($"sims-transcript-{student.StudentId}.csv",
            ["CourseCode", "Title", "Credits", "Grade", "Points", "Result"], rows);
    }
}
