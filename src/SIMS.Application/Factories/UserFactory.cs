using SIMS.Domain.Entities;

namespace SIMS.Application.Factories;

/// <summary>Factory Method: the role stored in users.csv decides which User subtype is created.</summary>
public static class UserFactory
{
    public static User Create(string userId, string username, string passwordHash, UserRole role,
                              string? studentId, string? staffId) => role switch
    {
        UserRole.Student => new StudentUser(userId, username, passwordHash, studentId!),
        UserRole.Faculty => new FacultyUser(userId, username, passwordHash, staffId!),
        UserRole.Administrator => new AdministratorUser(userId, username, passwordHash),
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };
}
