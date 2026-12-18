using System.Globalization;
using System.Text;
using SIMS.Application.Common;
using SIMS.Application.Observers;
using SIMS.Domain.Entities;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Logging;

/// <summary>
/// The audit trail. Registered as a single shared instance (Singleton lifetime): it keeps the most
/// recent entries in memory for the dashboard and appends every entry to App_Data/audit.log.
/// </summary>
public sealed class FileAuditLogger : IAuditLogger
{
    private const int MaxInMemory = 500;
    private const string Header = "Time,Actor,Action,Details";
    private readonly string _path;
    private readonly object _gate = new();
    private readonly LinkedList<AuditEntry> _recent = new();   // newest first

    public FileAuditLogger(CsvOptions options)
    {
        _path = options.PathFor("audit.log");
        CsvFile.EnsureHeader(_path, Header);
        LoadTail();
    }

    public void Log(string actor, string action, string details)
    {
        var entry = new AuditEntry(DateTime.Now, actor, action, details);
        lock (_gate)
        {
            _recent.AddFirst(entry);
            while (_recent.Count > MaxInMemory) _recent.RemoveLast();
            try
            {
                File.AppendAllText(_path,
                    CsvParser.FormatLine([entry.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                                          actor, action, details]) + "\n", CsvFile.Utf8NoBom);
            }
            catch (IOException) { /* logging must never break a request */ }
        }
    }

    public IReadOnlyList<AuditEntry> Recent(int count)
    {
        lock (_gate) return _recent.Take(count).ToList();
    }

    private void LoadTail()
    {
        var tail = new Queue<string>();
        foreach (var (_, _, line) in CsvFile.ReadLines(_path))
        {
            tail.Enqueue(line);
            if (tail.Count > 100) tail.Dequeue();
        }
        foreach (var line in tail)
        {
            try
            {
                var f = CsvParser.ParseLine(line);
                if (f.Length >= 4 && DateTime.TryParse(f[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                    _recent.AddFirst(new AuditEntry(time, f[1], f[2], f[3]));
            }
            catch (FormatException) { /* skip a damaged log line */ }
        }
    }
}

/// <summary>Observer: writes an audit entry for every enrolment.</summary>
public sealed class AuditEnrollmentObserver : IEnrollmentObserver
{
    private readonly IAuditLogger _audit;

    public AuditEnrollmentObserver(IAuditLogger audit) => _audit = audit;

    public void OnStudentEnrolled(Enrollment e, Student s, Course c) =>
        _audit.Log("system", "StudentEnrolled", $"{s.StudentId} -> {c.CourseCode} ({e.EnrollmentId})");
}

/// <summary>
/// Observer: "sends" a confirmation e-mail. No mail server is available to the project,
/// so every message is queued in App_Data/outbox.csv instead.
/// </summary>
public sealed class EmailEnrollmentObserver : IEnrollmentObserver
{
    private const string Header = "QueuedAt,To,Subject,Body";
    private readonly string _path;
    private readonly object _gate = new();

    public EmailEnrollmentObserver(CsvOptions options)
    {
        _path = options.PathFor("outbox.csv");
        CsvFile.EnsureHeader(_path, Header);
    }

    public void OnStudentEnrolled(Enrollment e, Student s, Course c)
    {
        var line = CsvParser.FormatLine([
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            s.Email,
            $"Enrolment confirmed: {c.CourseCode}",
            $"Dear {s.FullName}, you have been enrolled in {c.CourseCode} - {c.Title} ({e.EnrollmentId})."
        ]);
        lock (_gate) File.AppendAllText(_path, line + "\n", CsvFile.Utf8NoBom);
    }
}
