using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Repositories;

/// <summary>courses.csv (about 500 rows): kept in memory, rewritten atomically on every change.</summary>
public sealed class CsvCourseRepository : ICourseRepository
{
    public const string Header = "CourseCode,Title,Programme,Credits,StaffId";

    private readonly string _path;
    private readonly object _lock;
    private Dictionary<string, Course>? _courses;

    public CsvCourseRepository(CsvOptions options)
    {
        _path = options.PathFor("courses.csv");
        _lock = CsvFileLock.Instance.For(_path);
        CsvFile.EnsureHeader(_path, Header);
    }

    private Dictionary<string, Course> Courses
    {
        get { lock (_lock) return _courses ??= Load(); }
    }

    private Dictionary<string, Course> Load()
    {
        var map = new Dictionary<string, Course>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, _, line) in CsvFile.ReadLines(_path))
        {
            try
            {
                var f = CsvParser.ParseLine(line);
                if (f.Length < 5) continue;
                var course = new Course(f[0], f[1], f[2], int.Parse(f[3]), f[4]);
                map[course.CourseCode] = course;
            }
            catch (Exception ex) when (ex is FormatException or DomainException or OverflowException) { /* skip */ }
        }
        return map;
    }

    public Course? GetByCode(string courseCode) =>
        string.IsNullOrWhiteSpace(courseCode) ? null : Courses.GetValueOrDefault(courseCode.Trim());

    public IEnumerable<Course> GetAll()
    {
        lock (_lock) return Courses.Values.ToList();
    }

    public int Count() => Courses.Count;

    public void Add(Course course)
    {
        lock (_lock)
        {
            if (Courses.ContainsKey(course.CourseCode))
                throw new InvalidOperationException($"A course with code {course.CourseCode} already exists.");
            Courses[course.CourseCode] = course;
            Save();
        }
    }

    public void Update(Course course)
    {
        lock (_lock)
        {
            if (!Courses.ContainsKey(course.CourseCode))
                throw new InvalidOperationException($"Course {course.CourseCode} was not found.");
            Courses[course.CourseCode] = course;
            Save();
        }
    }

    public void Delete(string courseCode)
    {
        lock (_lock)
        {
            if (Courses.Remove(courseCode.Trim())) Save();
        }
    }

    private void Save() =>
        CsvFile.WriteAtomic(_path, Header, Courses.Values
            .OrderBy(c => c.Programme).ThenBy(c => c.CourseCode, StringComparer.OrdinalIgnoreCase)
            .Select(c => CsvParser.FormatLine([c.CourseCode, c.Title, c.Programme, c.Credits.ToString(), c.StaffId])));
}
