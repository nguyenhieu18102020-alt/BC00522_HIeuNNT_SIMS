using System.Security.Claims;

namespace SIMS.Web.Models;

/// <summary>Role names used in [Authorize(Roles = ...)] (Table 7).</summary>
public static class Roles
{
    public const string Student = "Student";
    public const string Faculty = "Faculty";
    public const string Administrator = "Administrator";
    public const string FacultyOrAdministrator = "Faculty,Administrator";
}

public static class PrincipalExtensions
{
    public const string StudentIdClaim = "StudentId";
    public const string StaffIdClaim = "StaffId";

    public static string Actor(this ClaimsPrincipal user) => user.Identity?.Name ?? "anonymous";
    public static string? StudentId(this ClaimsPrincipal user) => user.FindFirstValue(StudentIdClaim);
    public static string? StaffId(this ClaimsPrincipal user) => user.FindFirstValue(StaffIdClaim);
    public static string RoleName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Role) ?? "anonymous";
}
