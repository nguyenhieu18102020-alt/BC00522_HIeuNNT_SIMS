using SIMS.Application.Common;
using SIMS.Application.Factories;
using SIMS.Application.Reports;
using SIMS.Application.Services;
using SIMS.Application.Strategies;
using SIMS.Domain.Entities;
using SIMS.Infrastructure.Repositories;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Unit;

/// <summary>Decorator, Strategy, Builder, Factory Method and the GPA rules behind them.</summary>
public class PatternTests
{
    [Fact]
    public void CachingDecorator_ServesRepeatedReadsFromCache_AndInvalidatesOnWrite()
    {
        var inner = new FakeStudentRepository();
        inner.Add(Samples.NewStudent("BC00001", "Old Name"));
        var cached = new CachingStudentRepository(inner);

        cached.GetById("BC00001");
        cached.GetById("BC00001");
        Assert.Equal(1, inner.GetByIdCalls);                         // the second read came from the cache

        cached.Update(Samples.NewStudent("BC00001", "New Name"));
        Assert.Equal("New Name", cached.GetById("BC00001")!.FullName);   // a write invalidated the cached copy
        Assert.Equal(2, inner.GetByIdCalls);
    }

    [Fact]
    public void FourPointStrategy_MapsGradeBands()
    {
        var four = new FourPointGpaStrategy();
        Assert.Equal(4.0m, four.ToPoints(9m));
        Assert.Equal(3.0m, four.ToPoints(7.5m));
        Assert.Equal(2.0m, four.ToPoints(6m));
        Assert.Equal(1.0m, four.ToPoints(4.5m));
        Assert.Equal(0m, four.ToPoints(3m));
        Assert.Equal(8.5m, new TenPointGpaStrategy().ToPoints(8.5m));

        var selector = new GpaStrategySelector();
        Assert.Equal(4m, selector.For(Programmes.ComputerScience).MaxPoints);
        Assert.Equal(4m, selector.For(Programmes.BusinessComputing).MaxPoints);
        Assert.Equal(10m, selector.For(Programmes.SoftwareEngineering).MaxPoints);
    }

    [Fact]
    public void ReportBuilder_FiltersSortsAndPages()
    {
        var students = new FakeStudentRepository();
        var enrollments = new FakeEnrollmentRepository();
        students.Add(Samples.NewStudent("BC00001", "An Nguyen"));
        students.Add(Samples.NewStudent("BC00002", "Binh Tran"));
        students.Add(Samples.NewStudent("BC00003", "Chi Le", Programmes.ComputerScience));
        students.Add(Samples.NewStudent("BC00004", "Dung Pham"));

        void Grade(string student, string course, decimal? grade) =>
            enrollments.Add(new Enrollment(enrollments.NextId(), student, course, new DateOnly(2026, 1, 1), grade));
        Grade("BC00001", "SE101", 9m);
        Grade("BC00001", "SE102", 7m);       // average 8.00
        Grade("BC00002", "SE101", 5m);       // average 5.00
        Grade("BC00004", "SE101", 10m);      // average 10.00

        var builder = new ReportBuilder(students, enrollments);
        var page1 = builder.ForProgramme(Programmes.SoftwareEngineering).SortBy("average").PageSize(2).Page(1).Build();

        Assert.Equal(3, page1.TotalCount);                           // the Computer Science student is filtered out
        Assert.Equal("BC00004", page1.Rows[0].StudentId);
        Assert.Equal(10.00m, page1.Rows[0].Average);
        Assert.Equal("BC00001", page1.Rows[1].StudentId);
        Assert.Equal(8.00m, page1.Rows[1].Average);

        var page2 = new ReportBuilder(students, enrollments)
            .ForProgramme(Programmes.SoftwareEngineering).SortBy("average").PageSize(2).Page(2).Build();
        Assert.Equal("BC00002", page2.Rows.Single().StudentId);

        var forCourse = new ReportBuilder(students, enrollments).ForCourse("SE102").AllRows().ToList();
        Assert.Equal("BC00001", forCourse.Single().StudentId);
    }

    [Fact]
    public void Transcript_GpaIsWeightedByCredits()
    {
        var student = Samples.NewStudent("BC00522", "Nguyen Ngoc Trung Hieu");
        Course C(string code, int credits) => new(code, "Title " + code, Programmes.SoftwareEngineering, credits, "F001");
        Enrollment E(string code, decimal? grade) => new("E" + code, "BC00522", code, new DateOnly(2026, 1, 1), grade);

        var transcript = new Transcript(student,
            [(C("SE101", 5), E("SE101", 8.5m)), (C("SE102", 4), E("SE102", 7.0m)),
             (C("SE105", 4), E("SE105", 9.0m)), (C("SE110", 3), E("SE110", null))],
            new TenPointGpaStrategy());

        Assert.Equal(8.19m, transcript.Gpa);                         // (8.5*5 + 7*4 + 9*4) / 13
        Assert.Equal(4, transcript.CourseCount);
        Assert.Equal(3, transcript.GradedCount);
        Assert.Equal(16, transcript.TotalCredits);
        Assert.Equal(13, transcript.CreditsEarned);
        Assert.Equal("In progress", transcript.Lines.Last().Result);

        var failing = new Transcript(student, [(C("SE101", 5), E("SE101", 4.9m))], new TenPointGpaStrategy());
        Assert.Equal("Failed", failing.Lines.Single().Result);
        Assert.Equal(0, failing.CreditsEarned);
    }

    [Fact]
    public void UserFactory_CreatesSubtypeFromRole()
    {
        var hasher = new FakePasswordHasher();
        var student = UserFactory.Create("U1", "bc00522", hasher.Hash("pw"), UserRole.Student, "BC00522", null);
        var faculty = UserFactory.Create("U2", "nhuom.tv", hasher.Hash("pw"), UserRole.Faculty, null, "F001");
        var admin = UserFactory.Create("U3", "admin", hasher.Hash("pw"), UserRole.Administrator, null, null);

        Assert.True(student is StudentUser);
        Assert.True(faculty is FacultyUser);
        Assert.True(admin is AdministratorUser);
        Assert.Equal("BC00522", student.StudentId);
        Assert.Equal("F001", faculty.StaffId);
        Assert.True(admin.Login("pw", hasher));
        Assert.False(admin.Login("wrong", hasher));
        Assert.False(admin.Login("", hasher));                       // Login never throws, it answers false
        Assert.Throws<ArgumentOutOfRangeException>(() => UserFactory.Create("U4", "x", "h", (UserRole)99, null, null));
    }
}
