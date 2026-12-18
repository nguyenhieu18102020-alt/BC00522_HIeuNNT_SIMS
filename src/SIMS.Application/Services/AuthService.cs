using SIMS.Application.Common;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.Services;

public sealed record AuthResult(bool Success, User? User);

public class AuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditLogger _audit;

    public AuthService(IUserRepository users, IPasswordHasher hasher, IAuditLogger audit)
    {
        _users = users;
        _hasher = hasher;
        _audit = audit;
    }

    /// <summary>
    /// TC07/TC08. A wrong password and an unknown user give the same answer, so the message
    /// does not reveal whether the username exists. Every attempt is written to the audit log.
    /// </summary>
    public AuthResult Login(string username, string password)
    {
        username = (username ?? "").Trim();
        var user = username.Length == 0 ? null : _users.GetByUsername(username);
        if (user is null || !user.Login(password ?? "", _hasher))
        {
            _audit.Log(username.Length == 0 ? "anonymous" : username, "LoginFailed", "Invalid username or password");
            return new AuthResult(false, null);
        }
        _audit.Log(user.Username, "LoginSucceeded", user.Role.ToString());
        return new AuthResult(true, user);
    }
}
