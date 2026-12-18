using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Application.Common;
using SIMS.Application.Services;
using SIMS.Web.Models;

namespace SIMS.Web.Controllers;

/// <summary>Sends each role to its own start page; administrators see the dashboard.</summary>
public class HomeController : Controller
{
    private readonly StudentService _students;
    private readonly CourseService _courses;
    private readonly EnrollmentService _enrollments;
    private readonly IAuditLogger _audit;

    public HomeController(StudentService students, CourseService courses, EnrollmentService enrollments, IAuditLogger audit)
    {
        _students = students;
        _courses = courses;
        _enrollments = enrollments;
        _audit = audit;
    }

    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Faculty)) return RedirectToAction("Index", "Teaching");
        if (User.IsInRole(Roles.Student)) return RedirectToAction("Index", "My");

        var model = new DashboardViewModel
        {
            Students = _students.Count(),
            Courses = _courses.Count(),
            Enrollments = _enrollments.CountEnrollments(),
            Faculty = _courses.Lecturers().Count,
            ByProgramme = _students.CountByProgramme(),
            Recent = _audit.Recent(5)
        };
        return View(model);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}
