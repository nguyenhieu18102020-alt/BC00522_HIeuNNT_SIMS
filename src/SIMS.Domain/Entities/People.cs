namespace SIMS.Domain.Entities;

/// <summary>A lecturer. Belongs to a department (aggregation: the faculty member can exist without it).</summary>
public sealed class Faculty
{
    public string StaffId { get; }
    public string FullName { get; }
    public string Email { get; }
    public string DepartmentId { get; }

    public Faculty(string staffId, string fullName, string email, string departmentId)
    {
        StaffId = staffId;
        FullName = fullName;
        Email = email;
        DepartmentId = departmentId;
    }
}

public sealed class Department
{
    public string DepartmentId { get; }
    public string Name { get; }

    public Department(string departmentId, string name)
    {
        DepartmentId = departmentId;
        Name = name;
    }
}
