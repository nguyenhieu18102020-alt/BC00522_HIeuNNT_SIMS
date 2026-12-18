using SIMS.Application.Factories;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Infrastructure.Logging;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Security;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Integration;

/// <summary>Real CSV user store, real salted hashes, real audit file.</summary>
public class AuthServiceTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly Pbkdf2PasswordHasher _hasher = new(iterations: 1_000);   // fewer iterations only to keep the tests fast
    private readonly FileAuditLogger _audit;
    private readonly CsvUserRepository _users;
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        _audit = new FileAuditLogger(_folder.Options);
        _users = new CsvUserRepository(_folder.Options);
        _users.Add(UserFactory.Create("U0001", "admin", _hasher.Hash("Admin@123"), UserRole.Administrator, null, null));
        _users.Add(UserFactory.Create("U0002", "nhuom.tv", _hasher.Hash("Faculty@123"), UserRole.Faculty, null, "F001"));
        _users.Add(UserFactory.Create("U-BC00522", "bc00522", _hasher.Hash("Student@123"), UserRole.Student, "BC00522", null));
        _auth = new AuthService(_users, _hasher, _audit);
    }

    public void Dispose() => _folder.Dispose();

    [Fact("TC07")]
    public void CorrectCredentials_ForEachRole_SignIn()
    {
        var admin = _auth.Login("admin", "Admin@123");
        var faculty = _auth.Login("nhuom.tv", "Faculty@123");
        var student = _auth.Login("BC00522", "Student@123");           // the user name is not case-sensitive

        Assert.True(admin.Success);
        Assert.Equal(UserRole.Administrator, admin.User!.Role);
        Assert.True(faculty.Success);
        Assert.Equal("F001", faculty.User!.StaffId);
        Assert.True(student.Success);
        Assert.Equal("BC00522", student.User!.StudentId);
        Assert.Equal("LoginSucceeded", _audit.Recent(1)[0].Action);

        // the accounts are stored on disk: a new repository instance finds them again
        Assert.NotNull(new CsvUserRepository(_folder.Options).GetByUsername("nhuom.tv"));
    }

    [Fact]
    public void Hash_IsSalted()
    {
        var first = _hasher.Hash("Student@123");
        var second = _hasher.Hash("Student@123");

        Assert.NotEqual(first, second);                                // a new random salt every time
        Assert.True(_hasher.Verify("Student@123", first));
        Assert.True(_hasher.Verify("Student@123", second));
        Assert.False(_hasher.Verify("student@123", first));
        Assert.False(_hasher.Verify("Student@123", "not-a-hash"));
        Assert.False(_hasher.Verify("Student@123", "1000.@@@.@@@"));
    }

    [Fact("TC08")]
    public void WrongPassword_IsRejectedAndLogged()
    {
        var wrongPassword = _auth.Login("admin", "wrong");
        var unknownUser = _auth.Login("nobody", "Admin@123");

        Assert.False(wrongPassword.Success);
        Assert.Null(wrongPassword.User);
        Assert.False(unknownUser.Success);

        var latest = _audit.Recent(2);
        Assert.Equal("LoginFailed", latest[0].Action);
        Assert.Equal("nobody", latest[0].Actor);
        Assert.Equal("LoginFailed", latest[1].Action);
        Assert.Equal("admin", latest[1].Actor);
    }
}
