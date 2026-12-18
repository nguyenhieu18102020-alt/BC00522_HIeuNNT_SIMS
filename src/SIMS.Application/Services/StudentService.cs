using SIMS.Application.Common;
using SIMS.Application.Factories;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public sealed record StudentInput(string StudentId, string FullName, DateOnly DateOfBirth, string Programme,
                                  string Email, StudentStatus Status = StudentStatus.Active);

/// <summary>Registration rules for students (SRP: no HTTP, no file access).</summary>
public class StudentService
{
    public const decimal PassMark = 5.0m;
    public const string DefaultPassword = "Student@123";

    private readonly IStudentRepository _students;
    private readonly IEnrollmentRepository _enrollments;
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditLogger _audit;

    public StudentService(IStudentRepository students, IEnrollmentRepository enrollments, IUserRepository users,
                          IPasswordHasher hasher, IAuditLogger audit)
    {
        _students = students;
        _enrollments = enrollments;
        _users = users;
        _hasher = hasher;
        _audit = audit;
    }

    public static string UsernameFor(string studentId) => studentId.Trim().ToLowerInvariant();

    /// <summary>TC01-TC03: validates, rejects a duplicate id, saves, creates the login account and logs it.</summary>
    public Student Register(StudentInput input, string actor)
    {
        var student = ToStudent(input);                       // throws DomainException (TC03)
        if (_students.GetById(student.StudentId) is not null)
            throw new InvalidOperationException($"A student with ID {student.StudentId} already exists.");

        _students.Add(student);

        var username = UsernameFor(student.StudentId);
        if (_users.GetByUsername(username) is null)
            _users.Add(UserFactory.Create("U-" + student.StudentId, username, _hasher.Hash(DefaultPassword),
                                          UserRole.Student, student.StudentId, null));

        _audit.Log(actor, "RegisterStudent", student.StudentId);
        return student;
    }

    public Student Update(StudentInput input, string actor)
    {
        var student = ToStudent(input);
        if (_students.GetById(student.StudentId) is null)
            throw new DomainException($"Student {student.StudentId} was not found.");
        _students.Update(student);
        _audit.Log(actor, "UpdateStudent", student.StudentId);
        return student;
    }

    public Student? GetById(string studentId) =>
        string.IsNullOrWhiteSpace(studentId) ? null : _students.GetById(studentId.Trim());

    /// <summary>Search by identifier, name or e-mail and filter by programme, in one streamed pass.</summary>
    public PagedResult<Student> Search(string? term, string? programme, int page, int pageSize = 20)
    {
        page = Math.Max(1, page);

        // Fast path: an exact identifier is answered from the index in microseconds.
        if (!string.IsNullOrWhiteSpace(term) && string.IsNullOrWhiteSpace(programme))
        {
            var exact = _students.GetById(term.Trim());
            if (exact is not null) return new PagedResult<Student>(new List<Student> { exact }, 1, pageSize, 1);
        }

        IEnumerable<Student> query = _students.GetAll();                    // streamed, not loaded
        if (!string.IsNullOrWhiteSpace(programme)) query = query.Where(s => s.Programme == programme);
        if (!string.IsNullOrWhiteSpace(term))
            query = query.Where(s => s.StudentId.Contains(term, StringComparison.OrdinalIgnoreCase)
                                  || s.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                                  || s.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
        var total = 0;
        var items = new List<Student>(pageSize);
        var skip = (page - 1) * pageSize;
        foreach (var s in query)
        {
            if (total >= skip && items.Count < pageSize) items.Add(s);     // keep only the requested page
            total++;
        }
        return new PagedResult<Student>(items, page, pageSize, total);
    }

    /// <summary>Counts students per programme in a single pass over the file (used by the dashboard).</summary>
    public IReadOnlyDictionary<string, int> CountByProgramme()
    {
        var counts = Programmes.All.ToDictionary(p => p, _ => 0);
        foreach (var s in _students.GetAll())
            if (counts.ContainsKey(s.Programme)) counts[s.Programme]++;
        return counts;
    }

    public int Count() => _students.Count();

    private static Student ToStudent(StudentInput input)
    {
        var programme = Programmes.Normalise(input.Programme)
            ?? throw new DomainException($"Unknown programme '{input.Programme}'.");
        return new Student(input.StudentId, input.FullName, input.DateOfBirth, programme, input.Email, input.Status);
    }
}
