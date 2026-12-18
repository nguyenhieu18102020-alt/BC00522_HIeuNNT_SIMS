using SIMS.Application.Common;
using SIMS.Application.Services;
using SIMS.Application.Strategies;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Unit;

public class EnrollmentServiceTests
{
    private readonly FakeStudentRepository _students = new();
    private readonly FakeCourseRepository _courses = new();
    private readonly FakeEnrollmentRepository _enrollments = new();
    private readonly RecordingObserver _observer = new();
    private readonly EnrollmentService _service;

    public EnrollmentServiceTests()
    {
        _students.Add(Samples.NewStudent("BC00522", "Nguyen Ngoc Trung Hieu"));
        _courses.Add(new Course("SE101", "Applied Programming and Design Principles", Programmes.SoftwareEngineering, 5, "F001"));
        _courses.Add(new Course("CS101", "Fundamentals of Programming", Programmes.ComputerScience, 4, "F002"));
        _service = new EnrollmentService(_students, _courses, _enrollments, [_observer], new GpaStrategySelector(), new FixedClock());
    }

    [Fact("TC06")]
    public void Enroll_DifferentProgramme_IsRejected()
    {
        var ex = Assert.Throws<DomainException>(() => _service.Enroll("BC00522", "CS101"));

        Assert.Contains("belongs to Computer Science", ex.Message);
        Assert.Equal(0, _enrollments.Count());
        Assert.Equal(0, _observer.Calls.Count);
    }

    [Fact("TC04")]
    public void Enroll_SameProgramme_CreatesEnrollmentAndNotifiesObservers()
    {
        var enrollment = _service.Enroll("BC00522", "SE101");

        Assert.Equal("E0000001", enrollment.EnrollmentId);
        Assert.Equal(new DateOnly(2026, 12, 10), enrollment.EnrolledOn);
        Assert.Equal(1, _enrollments.Count());
        Assert.Equal("BC00522->SE101", _observer.Calls.Single());
    }

    [Fact("TC05")]
    public void Enroll_Twice_IsRejected()
    {
        _service.Enroll("BC00522", "SE101");

        var ex = Assert.Throws<DomainException>(() => _service.Enroll("BC00522", "SE101"));

        Assert.Contains("already enrolled", ex.Message);
        Assert.Equal(1, _enrollments.Count());
    }

    [Fact]
    public void EnterGrade_OnlyByTheCourseLecturer()
    {
        var enrollment = _service.Enroll("BC00522", "SE101");

        var ex = Assert.Throws<DomainException>(() => _service.AssignGrade("F002", enrollment.EnrollmentId, 8m));
        Assert.Contains("do not teach", ex.Message);
        Assert.Null(enrollment.Grade);

        _service.AssignGrade("F001", enrollment.EnrollmentId, 8.46m);
        Assert.Equal(8.5m, enrollment.Grade);                        // rounded to one decimal place
    }

    [Fact]
    public void Grade_OutOfRange_IsRejected()
    {
        var enrollment = _service.Enroll("BC00522", "SE101");

        Assert.Throws<DomainException>(() => _service.AssignGrade("F001", enrollment.EnrollmentId, 10.5m));
        Assert.Throws<DomainException>(() => _service.AssignGrade("F001", enrollment.EnrollmentId, -0.1m));
        Assert.Null(enrollment.Grade);
    }

    [Fact]
    public void Facade_ReturnsMessageInsteadOfThrowing()
    {
        var facade = new EnrollmentFacade(_service);

        var refused = facade.EnrollStudent("BC00522", "CS101");
        Assert.False(refused.Success);
        Assert.Contains("belongs to", refused.Message);

        var accepted = facade.EnrollStudent("BC00522", "SE101");
        Assert.True(accepted.Success);
        Assert.Contains("was enrolled in SE101", accepted.Message);
    }
}
