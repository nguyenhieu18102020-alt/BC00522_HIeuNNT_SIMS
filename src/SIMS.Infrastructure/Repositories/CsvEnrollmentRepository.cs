using System.Globalization;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Repositories;

/// <summary>
/// enrollments.csv. Transcripts and class lists need both directions on almost every page, so the file is
/// loaded once into memory with two lookups, by StudentId and by CourseCode (replaces nested loops).
/// </summary>
public sealed class CsvEnrollmentRepository : IEnrollmentRepository
{
    public const string Header = "EnrollmentId,StudentId,CourseCode,EnrolledOn,Grade";

    private readonly string _path;
    private readonly object _lock;
    private bool _loaded;
    private long _lastNumber;
    private readonly Dictionary<string, Enrollment> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Enrollment>> _byStudent = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Enrollment>> _byCourse = new(StringComparer.OrdinalIgnoreCase);

    public CsvEnrollmentRepository(CsvOptions options)
    {
        _path = options.PathFor("enrollments.csv");
        _lock = CsvFileLock.Instance.For(_path);
        CsvFile.EnsureHeader(_path, Header);
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_lock)
        {
            if (_loaded) return;
            foreach (var (_, _, line) in CsvFile.ReadLines(_path))
            {
                var e = TryParse(line);
                if (e is null) continue;
                Register(e);
                if (long.TryParse(e.EnrollmentId.AsSpan(1), out var number) && number > _lastNumber) _lastNumber = number;
            }
            _loaded = true;
        }
    }

    public string NextId()
    {
        EnsureLoaded();
        return "E" + Interlocked.Increment(ref _lastNumber).ToString("D7", CultureInfo.InvariantCulture);
    }

    public Enrollment? GetById(string enrollmentId)
    {
        EnsureLoaded();
        lock (_lock) return _byId.GetValueOrDefault(enrollmentId);
    }

    public Enrollment? Find(string studentId, string courseCode)
    {
        EnsureLoaded();
        lock (_lock)
            return _byStudent.TryGetValue(studentId, out var list)
                ? list.FirstOrDefault(e => string.Equals(e.CourseCode, courseCode, StringComparison.OrdinalIgnoreCase))
                : null;
    }

    public IReadOnlyList<Enrollment> ByStudent(string studentId)
    {
        EnsureLoaded();
        lock (_lock) return _byStudent.TryGetValue(studentId, out var list) ? list.ToArray() : [];
    }

    public IReadOnlyList<Enrollment> ByCourse(string courseCode)
    {
        EnsureLoaded();
        lock (_lock) return _byCourse.TryGetValue(courseCode, out var list) ? list.ToArray() : [];
    }

    public IEnumerable<Enrollment> GetAll()
    {
        EnsureLoaded();
        lock (_lock) return _byId.Values.ToArray();
    }

    public int Count()
    {
        EnsureLoaded();
        lock (_lock) return _byId.Count;
    }

    public void Add(Enrollment enrollment)
    {
        EnsureLoaded();
        lock (_lock)
        {
            if (_byId.ContainsKey(enrollment.EnrollmentId))
                throw new InvalidOperationException($"Enrolment {enrollment.EnrollmentId} already exists.");
            CsvFile.AppendMany(_path, [Format(enrollment)]);
            Register(enrollment);
        }
    }

    public void Update(Enrollment enrollment)
    {
        EnsureLoaded();
        lock (_lock) Save();
    }

    public int DeleteByCourse(string courseCode)
    {
        EnsureLoaded();
        lock (_lock)
        {
            if (!_byCourse.Remove(courseCode, out var removed)) return 0;
            foreach (var e in removed)
            {
                _byId.Remove(e.EnrollmentId);
                if (_byStudent.TryGetValue(e.StudentId, out var list)) list.Remove(e);
            }
            Save();
            return removed.Count;
        }
    }

    private void Register(Enrollment e)
    {
        _byId[e.EnrollmentId] = e;
        if (!_byStudent.TryGetValue(e.StudentId, out var s)) _byStudent[e.StudentId] = s = new List<Enrollment>(4);
        s.Add(e);
        if (!_byCourse.TryGetValue(e.CourseCode, out var c)) _byCourse[e.CourseCode] = c = new List<Enrollment>();
        c.Add(e);
    }

    private void Save() => CsvFile.WriteAtomic(_path, Header, _byId.Values.Select(Format));

    private static string Format(Enrollment e) => CsvParser.FormatLine([
        e.EnrollmentId, e.StudentId, e.CourseCode,
        e.EnrolledOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        e.Grade?.ToString("0.0", CultureInfo.InvariantCulture)
    ]);

    private static Enrollment? TryParse(string line)
    {
        try
        {
            var f = CsvParser.ParseLine(line);
            if (f.Length < 5 || f[0].Length < 2) return null;
            if (!DateOnly.TryParseExact(f[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return null;
            decimal? grade = null;
            if (f[4].Length > 0)
            {
                if (!decimal.TryParse(f[4], NumberStyles.Number, CultureInfo.InvariantCulture, out var g)) return null;
                grade = g;
            }
            return new Enrollment(f[0], f[1], f[2], date, grade);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
