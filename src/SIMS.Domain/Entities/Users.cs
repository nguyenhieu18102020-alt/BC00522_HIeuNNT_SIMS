using SIMS.Domain.Interfaces;

namespace SIMS.Domain.Entities;

/// <summary>
/// A login account. Login() is abstract: each role may add its own checks, but every
/// subtype honours the same contract (LSP): return true or false and never throw.
/// </summary>
public abstract class User
{
    public string UserId { get; }
    public string Username { get; }
    public string PasswordHash { get; }
    public abstract UserRole Role { get; }
    public virtual string? StudentId => null;
    public virtual string? StaffId => null;

    protected User(string userId, string username, string passwordHash)
    {
        UserId = userId;
        Username = username;
        PasswordHash = passwordHash;
    }

    public abstract bool Login(string password, IPasswordHasher hasher);

    protected bool PasswordMatches(string password, IPasswordHasher hasher)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(PasswordHash)) return false;
        try { return hasher.Verify(password, PasswordHash); }
        catch { return false; }
    }
}

public sealed class StudentUser : User
{
    private readonly string _studentId;
    public StudentUser(string userId, string username, string passwordHash, string studentId)
        : base(userId, username, passwordHash) => _studentId = studentId;

    public override UserRole Role => UserRole.Student;
    public override string? StudentId => _studentId;

    public override bool Login(string password, IPasswordHasher hasher) =>
        !string.IsNullOrWhiteSpace(_studentId) && PasswordMatches(password, hasher);
}

public sealed class FacultyUser : User
{
    private readonly string _staffId;
    public FacultyUser(string userId, string username, string passwordHash, string staffId)
        : base(userId, username, passwordHash) => _staffId = staffId;

    public override UserRole Role => UserRole.Faculty;
    public override string? StaffId => _staffId;

    public override bool Login(string password, IPasswordHasher hasher) =>
        !string.IsNullOrWhiteSpace(_staffId) && PasswordMatches(password, hasher);
}

public sealed class AdministratorUser : User
{
    public AdministratorUser(string userId, string username, string passwordHash)
        : base(userId, username, passwordHash) { }

    public override UserRole Role => UserRole.Administrator;

    public override bool Login(string password, IPasswordHasher hasher) => PasswordMatches(password, hasher);
}
