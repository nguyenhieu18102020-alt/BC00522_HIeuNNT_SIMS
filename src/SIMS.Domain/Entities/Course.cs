using System.Text.RegularExpressions;
using SIMS.Domain.Exceptions;

namespace SIMS.Domain.Entities;

public sealed class Course
{
    public const int MaxCredits = 10;
    private static readonly Regex CodePattern = new(@"^[A-Za-z]{2,4}\d{2,4}$", RegexOptions.Compiled);

    public string CourseCode { get; }
    public string Title { get; }
    public string Programme { get; }
    public int Credits { get; }
    /// <summary>Staff id of the lecturer who teaches the course (may be empty).</summary>
    public string? StaffId { get; }

    public Course(string courseCode, string title, string programme, int credits, string? staffId)
    {
        courseCode = (courseCode ?? "").Trim().ToUpperInvariant();
        if (!CodePattern.IsMatch(courseCode))
            throw new DomainException("Course code must be letters followed by digits (for example SE101).");

        title = (title ?? "").Trim();
        if (title.Length == 0) throw new DomainException("Course title is required.");

        programme = (programme ?? "").Trim();
        if (programme.Length == 0) throw new DomainException("Programme is required.");

        if (credits < 1 || credits > MaxCredits)
            throw new DomainException($"Credits must be between 1 and {MaxCredits}.");

        CourseCode = courseCode;
        Title = title;
        Programme = programme;
        Credits = credits;
        StaffId = string.IsNullOrWhiteSpace(staffId) ? null : staffId.Trim();
    }
}
