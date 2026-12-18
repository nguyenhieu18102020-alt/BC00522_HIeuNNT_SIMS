using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Application.Services;
using SIMS.Domain.Exceptions;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>Course management and "Assign to course" (administrators only).</summary>
[Authorize(Roles = Roles.Administrator)]
public class CoursesController : Controller
{
    private readonly CourseService _courses;
    private readonly StudentService _students;
    private readonly EnrollmentFacade _facade;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;

    public CoursesController(CourseService courses, StudentService students, EnrollmentFacade facade,
                             ExportService export, ITableExporter exporter)
    {
        _courses = courses;
        _students = students;
        _facade = facade;
        _export = export;
        _exporter = exporter;
    }

    public IActionResult Index(string? programme) =>
        View(new CourseListViewModel { Courses = _courses.List(programme), Programme = programme });

    [HttpGet]
    public IActionResult Create() => View("Form", NewForm(new CourseFormViewModel()));

    [HttpPost]
    public IActionResult Create(CourseFormViewModel model)
    {
        if (!ModelState.IsValid) return View("Form", NewForm(model));
        try
        {
            var course = _courses.Add(ToInput(model), User.Actor());
            TempData["Success"] = $"Course {course.CourseCode} — {course.Title} was added.";
            return RedirectToAction(nameof(Index), new { programme = course.Programme });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", NewForm(model));
        }
    }

    [HttpGet]
    public IActionResult Edit(string id)
    {
        var c = _courses.Get(id);
        if (c is null) return NotFound();
        return View("Form", NewForm(new CourseFormViewModel
        {
            CourseCode = c.CourseCode, Title = c.Title, Programme = c.Programme,
            Credits = c.Credits, StaffId = c.StaffId, IsEdit = true
        }));
    }

    [HttpPost]
    public IActionResult Edit(string id, CourseFormViewModel model)
    {
        model.CourseCode = id;
        model.IsEdit = true;
        if (!ModelState.IsValid) return View("Form", NewForm(model));
        try
        {
            var course = _courses.Update(ToInput(model), User.Actor());
            TempData["Success"] = $"Course {course.CourseCode} was updated.";
            return RedirectToAction(nameof(Index), new { programme = course.Programme });
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", NewForm(model));
        }
    }

    [HttpPost]
    public IActionResult Delete(string id, string? programme)
    {
        try
        {
            var removed = _courses.Delete(id, User.Actor());
            TempData["Success"] = $"Course {id} was deleted together with its {removed:N0} enrolments.";
        }
        catch (DomainException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index), new { programme });
    }

    [HttpGet]
    public IActionResult Assign(string? studentId, string? courseCode) => View(BuildAssign(studentId, courseCode));

    [HttpPost]
    public IActionResult Assign(AssignViewModel input)
    {
        var model = BuildAssign(input.StudentId, input.CourseCode);
        var outcome = _facade.EnrollStudent(input.StudentId ?? "", input.CourseCode ?? "");   // one call: rules, saving, notification
        model.Success = outcome.Success;
        model.Message = outcome.Message;
        return View(model);
    }

    public IActionResult Export(string? programme) =>
        new TableExportResult(_export.Courses(programme, User.Actor()), _exporter);

    private AssignViewModel BuildAssign(string? studentId, string? courseCode)
    {
        var student = string.IsNullOrWhiteSpace(studentId) ? null : _students.GetById(studentId);
        var courses = _courses.List()
            .Select(r => r.Course)
            .OrderBy(c => student is not null && c.Programme == student.Programme ? 0 : 1)
            .ThenBy(c => c.CourseCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new AssignViewModel
        {
            StudentId = studentId?.Trim() ?? "",
            CourseCode = courseCode,
            Student = student,
            Courses = courses
        };
    }

    private CourseFormViewModel NewForm(CourseFormViewModel model)
    {
        model.Lecturers = _courses.Lecturers();
        return model;
    }

    private static CourseInput ToInput(CourseFormViewModel m) =>
        new(m.CourseCode, m.Title, m.Programme, m.Credits, m.StaffId);
}
