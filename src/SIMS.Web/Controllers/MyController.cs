using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>A student's own profile, transcript and self-enrolment. Depends on the facade only (SRP).</summary>
[Authorize(Roles = Roles.Student)]
public class MyController : Controller
{
    private readonly StudentService _students;
    private readonly CourseService _courses;
    private readonly EnrollmentService _enrollments;
    private readonly EnrollmentFacade _facade;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;

    public MyController(StudentService students, CourseService courses, EnrollmentService enrollments,
                        EnrollmentFacade facade, ExportService export, ITableExporter exporter)
    {
        _students = students;
        _courses = courses;
        _enrollments = enrollments;
        _facade = facade;
        _export = export;
        _exporter = exporter;
    }

    public IActionResult Index()
    {
        var student = _students.GetById(User.StudentId() ?? "");
        if (student is null) return NotFound();

        var transcript = _enrollments.BuildTranscript(student.StudentId);
        var taken = transcript.Lines.Select(l => l.CourseCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var available = _courses.List(student.Programme)
            .Select(r => r.Course)
            .Where(c => !taken.Contains(c.CourseCode))
            .ToList();
        return View(new MyViewModel { Student = student, Transcript = transcript, Available = available });
    }

    [HttpPost]
    public IActionResult Enroll(string courseCode)
    {
        var outcome = _facade.EnrollStudent(User.StudentId() ?? "", courseCode);
        TempData[outcome.Success ? "Success" : "Error"] = outcome.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>A student can download only his or her own transcript.</summary>
    public IActionResult Transcript() =>
        new TableExportResult(_export.StudentTranscript(User.StudentId() ?? "", User.Actor()), _exporter);
}
