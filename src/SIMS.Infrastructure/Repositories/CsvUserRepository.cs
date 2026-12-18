using SIMS.Application.Factories;
using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Repositories;

/// <summary>users.csv. UserFactory creates the right User subtype for every row.</summary>
public sealed class CsvUserRepository : IUserRepository
{
    public const string Header = "UserId,Username,PasswordHash,Role,StudentId,StaffId";

    private readonly string _path;
    private readonly object _lock;
    private Dictionary<string, User>? _users;

    public CsvUserRepository(CsvOptions options)
    {
        _path = options.PathFor("users.csv");
        _lock = CsvFileLock.Instance.For(_path);
        CsvFile.EnsureHeader(_path, Header);
    }

    private Dictionary<string, User> Users
    {
        get { lock (_lock) return _users ??= Load(); }
    }

    private Dictionary<string, User> Load()
    {
        var map = new Dictionary<string, User>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, _, line) in CsvFile.ReadLines(_path))
        {
            try
            {
                var f = CsvParser.ParseLine(line);
                if (f.Length < 6 || !Enum.TryParse<UserRole>(f[3], true, out var role)) continue;
                var user = UserFactory.Create(f[0], f[1], f[2], role, f[4], f[5]);
                map[user.Username] = user;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException) { /* skip */ }
        }
        return map;
    }

    public User? GetByUsername(string username) =>
        string.IsNullOrWhiteSpace(username) ? null : Users.GetValueOrDefault(username.Trim());

    public int Count() => Users.Count;

    public void Add(User user)
    {
        lock (_lock)
        {
            if (Users.ContainsKey(user.Username))
                throw new InvalidOperationException($"The user name {user.Username} is already taken.");
            CsvFile.AppendMany(_path, [CsvParser.FormatLine([
                user.UserId, user.Username, user.PasswordHash, user.Role.ToString(), user.StudentId, user.StaffId])]);
            Users[user.Username] = user;
        }
    }
}
