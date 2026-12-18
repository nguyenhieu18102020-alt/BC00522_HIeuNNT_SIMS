using SIMS.Application.Strategies;
using SIMS.Domain.Entities;

namespace SIMS.Application.Services;

public sealed record TranscriptLine(string CourseCode, string Title, int Credits, decimal? Grade, decimal? Points, string Result);

/// <summary>A student's results. The GPA is delegated to an interchangeable strategy.</summary>
public sealed class Transcript
{
    public Student Student { get; }
    public IReadOnlyList<TranscriptLine> Lines { get; }
    public IGpaStrategy Strategy { get; }

    public Transcript(Student student, IEnumerable<(Course Course, Enrollment Enrollment)> entries, IGpaStrategy strategy)
    {
        Student = student;
        Strategy = strategy;
        Lines = entries
            .OrderBy(e => e.Course.CourseCode, StringComparer.OrdinalIgnoreCase)
            .Select(e => ToLine(e.Course, e.Enrollment))
            .ToList();
    }

    private TranscriptLine ToLine(Course course, Enrollment enrollment)
    {
        if (enrollment.Grade is not { } grade)
            return new TranscriptLine(course.CourseCode, course.Title, course.Credits, null, null, "In progress");
        var result = grade >= StudentService.PassMark ? "Passed" : "Failed";
        return new TranscriptLine(course.CourseCode, course.Title, course.Credits, grade, Strategy.ToPoints(grade), result);
    }

    public int CourseCount => Lines.Count;
    public int GradedCount => Lines.Count(l => l.Grade is not null);
    public int TotalCredits => Lines.Sum(l => l.Credits);
    public int CreditsEarned => Lines.Where(l => l.Result == "Passed").Sum(l => l.Credits);

    /// <summary>GPA weighted by credits over the graded courses; null when nothing is graded yet.</summary>
    public decimal? Gpa
    {
        get
        {
            var graded = Lines.Where(l => l.Points is not null).ToList();
            var credits = graded.Sum(l => l.Credits);
            if (credits == 0) return null;
            return Math.Round(graded.Sum(l => l.Points!.Value * l.Credits) / credits, 2, MidpointRounding.AwayFromZero);
        }
    }
}
