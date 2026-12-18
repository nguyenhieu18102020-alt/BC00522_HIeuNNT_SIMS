using SIMS.Domain.Entities;
using SIMS.Domain.Interfaces;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.Repositories;

/// <summary>faculty.csv (read-only reference data, loaded once).</summary>
public sealed class CsvFacultyRepository : IFacultyRepository
{
    public const string Header = "StaffId,FullName,Email,DepartmentId";
    private readonly Lazy<Dictionary<string, Faculty>> _faculty;

    public CsvFacultyRepository(CsvOptions options)
    {
        var path = options.PathFor("faculty.csv");
        CsvFile.EnsureHeader(path, Header);
        _faculty = new Lazy<Dictionary<string, Faculty>>(() =>
        {
            var map = new Dictionary<string, Faculty>(StringComparer.OrdinalIgnoreCase);
            foreach (var (_, _, line) in CsvFile.ReadLines(path))
            {
                try
                {
                    var f = CsvParser.ParseLine(line);
                    if (f.Length >= 4) map[f[0]] = new Faculty(f[0], f[1], f[2], f[3]);
                }
                catch (FormatException) { /* skip a damaged row */ }
            }
            return map;
        });
    }

    public Faculty? GetByStaffId(string staffId) =>
        string.IsNullOrWhiteSpace(staffId) ? null : _faculty.Value.GetValueOrDefault(staffId.Trim());

    public IEnumerable<Faculty> GetAll() => _faculty.Value.Values;
}

/// <summary>departments.csv (read-only reference data, loaded once).</summary>
public sealed class CsvDepartmentRepository : IDepartmentRepository
{
    public const string Header = "DepartmentId,Name";
    private readonly Lazy<List<Department>> _departments;

    public CsvDepartmentRepository(CsvOptions options)
    {
        var path = options.PathFor("departments.csv");
        CsvFile.EnsureHeader(path, Header);
        _departments = new Lazy<List<Department>>(() =>
        {
            var list = new List<Department>();
            foreach (var (_, _, line) in CsvFile.ReadLines(path))
            {
                try
                {
                    var f = CsvParser.ParseLine(line);
                    if (f.Length >= 2) list.Add(new Department(f[0], f[1]));
                }
                catch (FormatException) { /* skip a damaged row */ }
            }
            return list;
        });
    }

    public IEnumerable<Department> GetAll() => _departments.Value;
}
