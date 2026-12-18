using SIMS.Application.Common;
using SIMS.Application.Observers;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Tests.Fakes;

public sealed class FakeAuditLogger : IAuditLogger
{
    public List<AuditEntry> Entries { get; } = [];
    public void Log(string actor, string action, string details) => Entries.Add(new AuditEntry(DateTime.Now, actor, action, details));
    public IReadOnlyList<AuditEntry> Recent(int count) => Entries.AsEnumerable().Reverse().Take(count).ToList();
}

public sealed class FixedClock : IClock
{
    public DateOnly Today => new(2026, 12, 10);
}

public sealed class FakePasswordHasher : IPasswordHasher
{
    public string Hash(string password) => "hash:" + password;
    public bool Verify(string password, string hash) => hash == "hash:" + password;
}

public sealed class FakeStudentRepository : IStudentRepository
{
    private readonly Dictionary<string, Student> _students = new(StringComparer.OrdinalIgnoreCase);
    public int AddCalls { get; private set; }
    public int GetByIdCalls { get; private set; }

    public Student? GetById(string studentId)
    {
        GetByIdCalls++;
        return _students.GetValueOrDefault(studentId);
    }

    public IEnumerable<Student> GetAll() => _students.Values.ToList();
    public int Count() => _students.Count;

    public void Add(Student student)
    {
        if (_students.ContainsKey(student.StudentId)) throw new InvalidOperationException("duplicate");
        _students[student.StudentId] = student;
        AddCalls++;
    }

    public void AddRange(IReadOnlyCollection<Student> students) { foreach (var s in students) Add(s); }
    public void Update(Student student) => _students[student.StudentId] = student;
    public void Delete(string studentId) => _students.Remove(studentId);
}

public sealed class FakeCourseRepository : ICourseRepository
{
    private readonly Dictionary<string, Course> _courses = new(StringComparer.OrdinalIgnoreCase);
    public Course? GetByCode(string courseCode) => _courses.GetValueOrDefault(courseCode);
    public IEnumerable<Course> GetAll() => _courses.Values.ToList();
    public int Count() => _courses.Count;
    public void Add(Course course) => _courses[course.CourseCode] = course;
    public void Update(Course course) => _courses[course.CourseCode] = course;
    public void Delete(string courseCode) => _courses.Remove(courseCode);
}

public sealed class FakeEnrollmentRepository : IEnrollmentRepository
{
    private readonly List<Enrollment> _items = [];
    private int _next;

    public string NextId() => "E" + (++_next).ToString("D7");
    public Enrollment? GetById(string enrollmentId) => _items.FirstOrDefault(e => e.EnrollmentId == enrollmentId);
    public Enrollment? Find(string studentId, string courseCode) =>
        _items.FirstOrDefault(e => e.StudentId == studentId && e.CourseCode == courseCode);
    public IReadOnlyList<Enrollment> ByStudent(string studentId) => _items.Where(e => e.StudentId == studentId).ToList();
    public IReadOnlyList<Enrollment> ByCourse(string courseCode) => _items.Where(e => e.CourseCode == courseCode).ToList();
    public IEnumerable<Enrollment> GetAll() => _items.ToList();
    public int Count() => _items.Count;
    public void Add(Enrollment enrollment) => _items.Add(enrollment);
    public void Update(Enrollment enrollment) { }
    public int DeleteByCourse(string courseCode) => _items.RemoveAll(e => e.CourseCode == courseCode);
}

public sealed class FakeUserRepository : IUserRepository
{
    private readonly Dictionary<string, User> _users = new(StringComparer.OrdinalIgnoreCase);
    public User? GetByUsername(string username) => _users.GetValueOrDefault(username);
    public void Add(User user) => _users[user.Username] = user;
    public int Count() => _users.Count;
}

public sealed class FakeFacultyRepository : IFacultyRepository
{
    public List<Faculty> Items { get; } = [new Faculty("F001", "Tran Van Nhuom", "nhuom.tv@sims.edu.vn", "D01")];
    public Faculty? GetByStaffId(string staffId) => Items.FirstOrDefault(f => f.StaffId == staffId);
    public IEnumerable<Faculty> GetAll() => Items;
}

public sealed class RecordingObserver : IEnrollmentObserver
{
    public List<string> Calls { get; } = [];
    public void OnStudentEnrolled(Enrollment enrollment, Student student, Course course) =>
        Calls.Add($"{student.StudentId}->{course.CourseCode}");
}

/// <summary>A temporary data folder that is deleted when the test ends.</summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sims-tests-" + Guid.NewGuid().ToString("N"));
    public CsvOptions Options { get; }

    public TempFolder() => Options = new CsvOptions(Path);

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); }
        catch (IOException) { /* a leftover temp folder is harmless */ }
    }
}

public static class Samples
{
    public static Student NewStudent(string id = "BC100001", string name = "Tran Minh Khoa", string programme = Programmes.SoftwareEngineering,
                                  StudentStatus status = StudentStatus.Active) =>
        new(id, name, new DateOnly(2005, 3, 14), programme, id.ToLowerInvariant() + "@student.sims.edu.vn", status);
}
