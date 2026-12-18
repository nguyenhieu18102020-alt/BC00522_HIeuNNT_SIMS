using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Reports;

public sealed record ReportRow(string StudentId, string FullName, string Programme, int Courses, int Graded, decimal? Average);

public sealed record ReportPage(IReadOnlyList<ReportRow> Rows, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

/// <summary>
/// Builder: the optional filters of a results report are set step by step, then Build() assembles it.
/// The report page and the CSV export use the same builder (AllRows), so they cannot disagree.
/// </summary>
public class ReportBuilder
{
    private readonly IStudentReader _students;
    private readonly IEnrollmentRepository _enrollments;

    private string? _programme;
    private string? _courseCode;
    private string _sort = "id";
    private int _page = 1;
    private int _pageSize = 20;

    public ReportBuilder(IStudentReader students, IEnrollmentRepository enrollments)
    {
        _students = students;
        _enrollments = enrollments;
    }

    public ReportBuilder ForProgramme(string? programme)
    {
        _programme = string.IsNullOrWhiteSpace(programme) ? null : programme.Trim();
        return this;
    }

    public ReportBuilder ForCourse(string? courseCode)
    {
        _courseCode = string.IsNullOrWhiteSpace(courseCode) ? null : courseCode.Trim();
        return this;
    }

    /// <summary>"id" (default), "name", "average" (highest first) or "courses".</summary>
    public ReportBuilder SortBy(string? sort)
    {
        _sort = string.IsNullOrWhiteSpace(sort) ? "id" : sort.Trim().ToLowerInvariant();
        return this;
    }

    public ReportBuilder Page(int page)
    {
        _page = Math.Max(1, page);
        return this;
    }

    public ReportBuilder PageSize(int pageSize)
    {
        _pageSize = Math.Clamp(pageSize, 1, 200);
        return this;
    }

    public ReportPage Build()
    {
        var skip = (_page - 1) * _pageSize;

        if (_sort == "id")
        {
            // Streamed: rows are computed only for the requested page, the rest is only counted.
            var total = 0;
            var rows = new List<ReportRow>(_pageSize);
            foreach (var student in Source())
            {
                if (total >= skip && rows.Count < _pageSize) rows.Add(ToRow(student));
                total++;
            }
            return new ReportPage(rows, _page, _pageSize, total);
        }

        var all = AllRows().ToList();
        var page = all.Skip(skip).Take(_pageSize).ToList();
        return new ReportPage(page, _page, _pageSize, all.Count);
    }

    /// <summary>Every row of the report with the current filters and sort (used by the CSV export).</summary>
    public IEnumerable<ReportRow> AllRows()
    {
        var rows = Source().Select(ToRow);
        return _sort switch
        {
            "name" => rows.OrderBy(r => r.FullName, StringComparer.Ordinal),
            "average" => rows.OrderByDescending(r => r.Average ?? -1m).ThenBy(r => r.StudentId, StringComparer.Ordinal),
            "courses" => rows.OrderByDescending(r => r.Courses).ThenBy(r => r.StudentId, StringComparer.Ordinal),
            _ => rows
        };
    }

    private IEnumerable<Student> Source()
    {
        IEnumerable<Student> students;
        if (_courseCode is not null)
        {
            students = _enrollments.ByCourse(_courseCode)
                .Select(e => _students.GetById(e.StudentId))
                .Where(s => s is not null)
                .Select(s => s!)
                .OrderBy(s => s.StudentId, StringComparer.Ordinal);
        }
        else
        {
            students = _students.GetAll();
        }

        if (_programme is not null) students = students.Where(s => s.Programme == _programme);
        return students;
    }

    private ReportRow ToRow(Student student)
    {
        var enrolments = _enrollments.ByStudent(student.StudentId);
        var grades = enrolments.Where(e => e.Grade is not null).Select(e => e.Grade!.Value).ToList();
        decimal? average = grades.Count == 0 ? null : Math.Round(grades.Average(), 2, MidpointRounding.AwayFromZero);
        return new ReportRow(student.StudentId, student.FullName, student.Programme, enrolments.Count, grades.Count, average);
    }
}
