using System.Globalization;
using SIMS.Application.Common;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Repositories;

/// <summary>
/// students.csv behind IStudentRepository. Only "StudentId -> byte offset" is kept in memory;
/// the records stay on disk and a lookup seeks to the offset and parses one line.
/// </summary>
public sealed class CsvStudentRepository : IStudentRepository
{
    public const string Header = "StudentId,FullName,DateOfBirth,Programme,Email,Status";

    private readonly string _path;
    private readonly IAuditLogger _audit;
    private readonly object _lock;
    private Dictionary<string, long>? _index;

    /// <summary>Number of unreadable rows found the last time the index was built (TC11).</summary>
    public int MalformedRowCount { get; private set; }

    public CsvStudentRepository(CsvOptions options, IAuditLogger audit)
    {
        _path = options.PathFor("students.csv");
        _audit = audit;
        _lock = CsvFileLock.Instance.For(_path);          // Singleton: the same lock for every writer
        CsvFile.EnsureHeader(_path, Header);
    }

    private Dictionary<string, long> Index
    {
        get { lock (_lock) return _index ??= BuildIndex(); }
    }

    /// <summary>Streams the file once and returns StudentId -> byte offset. Damaged rows are skipped and logged.</summary>
    public Dictionary<string, long> BuildIndex()
    {
        var index = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        MalformedRowCount = 0;
        foreach (var (offset, lineNumber, line) in CsvFile.ReadLines(_path))   // one line at a time
        {
            var comma = line.IndexOf(',');
            if (comma <= 0 || TryParse(line) is null)
            {
                MalformedRowCount++;                                           // TC11: skip and log
                _audit.Log("system", "CsvRowSkipped", $"students.csv line {lineNumber}");
                continue;
            }
            index[line[..comma].Trim()] = offset;
        }
        return index;
    }

    public Student? GetById(string studentId) =>
        Index.TryGetValue(studentId.Trim(), out var offset)
            ? TryParse(CsvFile.ReadLineAt(_path, offset))                      // seek to one line
            : null;

    public IEnumerable<Student> GetAll()
    {
        foreach (var (_, _, line) in CsvFile.ReadLines(_path))
        {
            var student = TryParse(line);
            if (student is not null) yield return student;
        }
    }

    public int Count() => Index.Count;

    public void Add(Student student)
    {
        lock (_lock)
        {
            if (Index.ContainsKey(student.StudentId))
                throw new InvalidOperationException($"A student with ID {student.StudentId} already exists.");
            var offsets = CsvFile.AppendMany(_path, [Format(student)]);
            Index[student.StudentId] = offsets[0];
        }
    }

    /// <summary>An import of n rows is one append, not n rewrites.</summary>
    public void AddRange(IReadOnlyCollection<Student> students)
    {
        lock (_lock)                                             // per-file lock from the CsvFileLock singleton
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in students)
                if (Index.ContainsKey(s.StudentId) || !seen.Add(s.StudentId))
                    throw new InvalidOperationException($"A student with ID {s.StudentId} already exists.");

            var offsets = CsvFile.AppendMany(_path, students.Select(Format).ToList());
            var i = 0;
            foreach (var s in students) Index[s.StudentId] = offsets[i++];
        }
    }

    public void Update(Student student)
    {
        lock (_lock)
        {
            if (!Index.ContainsKey(student.StudentId))
                throw new InvalidOperationException($"Student {student.StudentId} was not found.");
            var replacement = Format(student);
            CsvFile.WriteAtomic(_path, Header, CsvFile.ReadLines(_path)
                .Select(l => KeyOf(l.Line).Equals(student.StudentId, StringComparison.OrdinalIgnoreCase) ? replacement : l.Line));
            _index = null;                                       // offsets changed: rebuilt on the next read
        }
    }

    public void Delete(string studentId)
    {
        lock (_lock)
        {
            if (!Index.ContainsKey(studentId.Trim())) return;
            CsvFile.WriteAtomic(_path, Header, CsvFile.ReadLines(_path)
                .Where(l => !KeyOf(l.Line).Equals(studentId.Trim(), StringComparison.OrdinalIgnoreCase))
                .Select(l => l.Line));
            _index = null;
        }
    }

    // ---- format and parse -------------------------------------------------------------------

    private static string KeyOf(string line)
    {
        var comma = line.IndexOf(',');
        return comma < 0 ? line.Trim() : line[..comma].Trim();
    }

    private static string Format(Student s) => CsvParser.FormatLine([
        s.StudentId, s.FullName, s.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        s.Programme, s.Email, s.Status.ToString()
    ]);

    /// <summary>Returns null for a row that cannot be read (wrong field count, bad date, invalid data).</summary>
    private static Student? TryParse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        string[] f;
        try { f = CsvParser.ParseLine(line); }
        catch (FormatException) { return null; }

        if (f.Length < 6) return null;
        if (!DateOnly.TryParseExact(f[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
            return null;
        if (!Enum.TryParse<StudentStatus>(f[5], ignoreCase: true, out var status)) status = StudentStatus.Active;
        try { return new Student(f[0], f[1], dob, f[3], f[4], status); }
        catch (DomainException) { return null; }
    }
}
