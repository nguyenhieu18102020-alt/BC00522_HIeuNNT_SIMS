using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Application.Services;
using SIMS.Domain.Exceptions;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>Lecturers: their own courses, class lists and grade entry.</summary>
[Authorize(Roles = Roles.Faculty)]
public class TeachingController : Controller
{
    private readonly CourseService _courses;
    private readonly EnrollmentService _enrollments;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;

    public TeachingController(CourseService courses, EnrollmentService enrollments, ExportService export,
                              ITableExporter exporter)
    {
        _courses = courses;
        _enrollments = enrollments;
        _export = export;
        _exporter = exporter;
    }

    public IActionResult Index() =>
        View(new TeachingIndexViewModel { Courses = _courses.List(staffId: User.StaffId() ?? "none") });

    public IActionResult Class(string id)
    {
        var course = _courses.Get(id);
        if (course is null) return NotFound();
        if (!string.Equals(course.StaffId, User.StaffId(), StringComparison.OrdinalIgnoreCase)) return Forbid();   // only own courses
        return View(new ClassViewModel { Course = course, Rows = _enrollments.ClassList(course.CourseCode) });
    }

    [HttpPost]
    public IActionResult SaveGrade(string courseCode, string enrollmentId, string grade)
    {
        var text = (grade ?? "").Trim().Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            TempData["Error"] = "Enter the grade as a number from 0 to 10.";
            return RedirectToAction(nameof(Class), new { id = courseCode });
        }

        try
        {
            var e = _enrollments.AssignGrade(User.StaffId() ?? "", enrollmentId, value);
            TempData["Success"] = $"Grade {e.Grade:0.0} saved for enrolment {e.EnrollmentId}.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Class), new { id = courseCode });
    }

    public IActionResult Export(string id)
    {
        try
        {
            return new TableExportResult(_export.ClassList(id, User.StaffId() ?? "none", User.Actor()), _exporter);
        }
        catch (DomainException)
        {
            return Forbid();
        }
    }
}
