using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.DataExchange;
using SIMS.Application.Services;
using SIMS.Domain.Exceptions;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>Register and manage students (administrators only, Table 7). HTTP concerns only (SRP).</summary>
[Authorize(Roles = Roles.Administrator)]
public class StudentsController : Controller
{
    private readonly StudentService _students;
    private readonly EnrollmentService _enrollments;
    private readonly ExportService _export;
    private readonly ITableExporter _exporter;

    public StudentsController(StudentService students, EnrollmentService enrollments, ExportService export,
                              ITableExporter exporter)
    {
        _students = students;
        _enrollments = enrollments;
        _export = export;
        _exporter = exporter;
    }

    public IActionResult Index(string? term, string? programme, int page = 1)
    {
        var result = _students.Search(term, programme, page);
        return View(new StudentListViewModel { Result = result, Term = term, Programme = programme });
    }

    public IActionResult Details(string id)
    {
        var student = _students.GetById(id);
        if (student is null) return NotFound();
        return View(new StudentDetailsViewModel { Student = student, Transcript = _enrollments.BuildTranscript(student.StudentId) });
    }

    [HttpGet]
    public IActionResult Create() => View("Form", new StudentFormViewModel());

    [HttpPost]
    public IActionResult Create(StudentFormViewModel model)
    {
        if (!ModelState.IsValid) return View("Form", model);
        try
        {
            var student = _students.Register(ToInput(model), User.Actor());
            TempData["Success"] =
                $"Student {student.StudentId} — {student.FullName} was registered. " +
                $"Login: {StudentService.UsernameFor(student.StudentId)} / {StudentService.DefaultPassword}";
            return RedirectToAction(nameof(Details), new { id = student.StudentId });
        }
        catch (Exception ex) when (ex is DomainException or InvalidOperationException)
        {
            ModelState.AddModelError("", ex.Message);                 // TC02, TC03
            return View("Form", model);
        }
    }

    [HttpGet]
    public IActionResult Edit(string id)
    {
        var s = _students.GetById(id);
        if (s is null) return NotFound();
        return View("Form", new StudentFormViewModel
        {
            StudentId = s.StudentId, FullName = s.FullName, DateOfBirth = s.DateOfBirth,
            Email = s.Email, Programme = s.Programme, Status = s.Status, IsEdit = true
        });
    }

    [HttpPost]
    public IActionResult Edit(string id, StudentFormViewModel model)
    {
        model.StudentId = id;
        model.IsEdit = true;
        if (!ModelState.IsValid) return View("Form", model);
        try
        {
            var student = _students.Update(ToInput(model), User.Actor());
            TempData["Success"] = $"Student {student.StudentId} — {student.FullName} was updated.";
            return RedirectToAction(nameof(Details), new { id = student.StudentId });
        }
        catch (Exception ex) when (ex is DomainException or InvalidOperationException)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Form", model);
        }
    }

    /// <summary>Downloads the current selection (programme and search term) as CSV.</summary>
    public IActionResult Export(string? programme, string? term) =>
        new TableExportResult(_export.Students(programme, term, User.Actor()), _exporter);

    private static StudentInput ToInput(StudentFormViewModel m) =>
        new(m.StudentId, m.FullName, m.DateOfBirth ?? default, m.Programme, m.Email, m.Status);
}
