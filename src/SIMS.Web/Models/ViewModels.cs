using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SIMS.Application.Common;
using SIMS.Application.DataExchange;
using SIMS.Application.Reports;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Infrastructure.DataExchange;

namespace SIMS.Web.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class AccessDeniedViewModel
{
    public string Role { get; set; } = "anonymous";
    public string Path { get; set; } = "/";
}

public class DashboardViewModel
{
    public int Students { get; set; }
    public int Courses { get; set; }
    public int Enrollments { get; set; }
    public int Faculty { get; set; }
    public IReadOnlyDictionary<string, int> ByProgramme { get; set; } = new Dictionary<string, int>();
    public IReadOnlyList<AuditEntry> Recent { get; set; } = [];
}

public class PagerViewModel
{
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalCount { get; set; }
    public int PageSize { get; set; }
    public string Action { get; set; } = "Index";
    public IDictionary<string, string?> Query { get; set; } = new Dictionary<string, string?>();
}

public class StudentListViewModel
{
    public PagedResult<Student> Result { get; set; } = new([], 1, 20, 0);
    public string? Term { get; set; }
    public string? Programme { get; set; }
}

public class StudentFormViewModel
{
    [Required(ErrorMessage = "Student ID is required.")]
    [StringLength(14)]
    [Display(Name = "Student ID")]
    public string StudentId { get; set; } = "";

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Date of birth is required.")]
    [Display(Name = "Date of birth")]
    public DateOnly? DateOfBirth { get; set; }

    [Required(ErrorMessage = "A valid e-mail is required.")]
    [EmailAddress(ErrorMessage = "A valid e-mail is required.")]
    [Display(Name = "E-mail")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Programme is required.")]
    public string Programme { get; set; } = Programmes.SoftwareEngineering;

    public StudentStatus Status { get; set; } = StudentStatus.Active;

    public bool IsEdit { get; set; }
}

public class StudentDetailsViewModel
{
    public Student Student { get; set; } = null!;
    public Transcript Transcript { get; set; } = null!;
}

public class CourseListViewModel
{
    public IReadOnlyList<CourseRow> Courses { get; set; } = [];
    public string? Programme { get; set; }
}

public class CourseFormViewModel
{
    [Required(ErrorMessage = "Course code is required.")]
    [Display(Name = "Course code")]
    public string CourseCode { get; set; } = "";

    [Required(ErrorMessage = "Course title is required.")]
    public string Title { get; set; } = "";

    [Required]
    public string Programme { get; set; } = Programmes.SoftwareEngineering;

    [Range(1, Course.MaxCredits, ErrorMessage = "Credits must be between 1 and 10.")]
    public int Credits { get; set; } = 4;

    [Display(Name = "Lecturer")]
    public string? StaffId { get; set; }

    public bool IsEdit { get; set; }
    public IReadOnlyList<Faculty> Lecturers { get; set; } = [];
}

public class AssignViewModel
{
    public string StudentId { get; set; } = "";
    public string? CourseCode { get; set; }
    [BindNever] public Student? Student { get; set; }
    [BindNever] public IReadOnlyList<Course> Courses { get; set; } = [];
    [BindNever] public string? Message { get; set; }
    [BindNever] public bool Success { get; set; }
}

public class TeachingIndexViewModel
{
    public IReadOnlyList<CourseRow> Courses { get; set; } = [];
}

public class ClassViewModel
{
    public Course Course { get; set; } = null!;
    public IReadOnlyList<ClassListRow> Rows { get; set; } = [];
}

public class MyViewModel
{
    public Student Student { get; set; } = null!;
    public Transcript Transcript { get; set; } = null!;
    public IReadOnlyList<Course> Available { get; set; } = [];
}

public class ReportViewModel
{
    public ReportPage Page { get; set; } = new([], 1, 20, 0);
    public string? Programme { get; set; }
    public string? Course { get; set; }
    public string Sort { get; set; } = "id";
}

public class DataViewModel
{
    public string? FileName { get; set; }
    public ImportResult? Import { get; set; }
    public BenchmarkReport? Benchmark { get; set; }
}
