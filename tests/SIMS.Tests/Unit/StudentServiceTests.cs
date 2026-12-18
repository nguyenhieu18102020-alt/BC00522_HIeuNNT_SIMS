using SIMS.Application.Common;
using SIMS.Application.Services;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Unit;

public class StudentServiceTests
{
    private readonly FakeStudentRepository _students = new();
    private readonly FakeUserRepository _users = new();
    private readonly FakeAuditLogger _audit = new();
    private readonly StudentService _service;

    public StudentServiceTests() =>
        _service = new StudentService(_students, new FakeEnrollmentRepository(), _users, new FakePasswordHasher(), _audit);

    private static StudentInput Input(string id = "BC100001", string name = "Tran Minh Khoa", DateOnly? dob = null) =>
        new(id, name, dob ?? new DateOnly(2005, 3, 14), Programmes.SoftwareEngineering, "khoa@student.sims.edu.vn");

    [Fact("TC01")]
    public void Register_SavesStudentAndCreatesLogin()
    {
        var student = _service.Register(Input(), "admin");

        Assert.Equal("BC100001", student.StudentId);
        Assert.NotNull(_students.GetById("BC100001"));
        var user = _users.GetByUsername("bc100001");
        Assert.NotNull(user, "a login account must be created");
        Assert.Equal(UserRole.Student, user!.Role);
        Assert.True(user.Login(StudentService.DefaultPassword, new FakePasswordHasher()));
        Assert.Equal("RegisterStudent", _audit.Entries.Last().Action);
    }

    [Fact("TC02")]
    public void Register_ThrowsWhenStudentAlreadyExists()
    {
        _service.Register(Input(), "admin");

        var ex = Assert.Throws<InvalidOperationException>(() => _service.Register(Input(), "admin"));

        Assert.Contains("already exists", ex.Message);
        Assert.Equal(1, _students.AddCalls);                       // the second Add never happened
    }

    [Fact("TC03")]
    public void Register_RejectsEmptyName()
    {
        var ex = Assert.Throws<DomainException>(() => _service.Register(Input(name: "  "), "admin"));

        Assert.Contains("Full name", ex.Message);
        Assert.Equal(0, _students.AddCalls);
    }

    [Fact("TC03")]
    public void Register_RejectsFutureDateOfBirth()
    {
        var future = DateOnly.FromDateTime(DateTime.Today.AddDays(30));

        var ex = Assert.Throws<DomainException>(() => _service.Register(Input(dob: future), "admin"));

        Assert.Contains("future", ex.Message);
        Assert.Equal(0, _students.AddCalls);
    }

    [Fact]
    public void Search_ReturnsOnePageAndTotal()
    {
        for (var i = 1; i <= 45; i++)
            _students.Add(Samples.NewStudent($"BC{i:D5}", $"Student {i}",
                i % 2 == 0 ? Programmes.SoftwareEngineering : Programmes.ComputerScience));

        var page = _service.Search(null, Programmes.SoftwareEngineering, page: 2, pageSize: 10);   // 22 even numbers

        Assert.Equal(22, page.TotalCount);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal("BC00022", page.Items[0].StudentId);          // items 11-20 of the even numbers start at 22
    }
}
