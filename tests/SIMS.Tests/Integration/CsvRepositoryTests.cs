using System.Diagnostics;
using System.Text;
using SIMS.Application.Common;
using SIMS.Application.Services;
using SIMS.Application.Strategies;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Infrastructure.Csv;
using SIMS.Infrastructure.Repositories;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Integration;

/// <summary>The real CSV repositories working on real files in a temporary folder.</summary>
public class CsvRepositoryTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly FakeAuditLogger _audit = new();

    public void Dispose() => _folder.Dispose();

    private string StudentsPath => _folder.Options.PathFor("students.csv");

    [Fact("TC06")]
    public void Enroll_DifferentProgramme_LeavesCsvUnchanged()
    {
        var students = new CsvStudentRepository(_folder.Options, _audit);
        var courses = new CsvCourseRepository(_folder.Options);
        var enrollments = new CsvEnrollmentRepository(_folder.Options);
        students.Add(Samples.NewStudent("BC00522", "Nguyen Ngoc Trung Hieu"));
        courses.Add(new Course("GD101", "Fundamentals of Programming", Programmes.GraphicDesign, 4, null));
        var service = new EnrollmentService(students, courses, enrollments, [], new GpaStrategySelector(), new FixedClock());
        var before = File.ReadAllText(_folder.Options.PathFor("enrollments.csv"));

        var ex = Assert.Throws<DomainException>(() => service.Enroll("BC00522", "GD101"));

        Assert.Contains("belongs to Graphic Design", ex.Message);
        Assert.Equal(before, File.ReadAllText(_folder.Options.PathFor("enrollments.csv")));   // the file was not touched
    }

    [Fact("TC11")]
    public void MalformedRow_IsSkippedAndLogged_OtherRowsLoad()
    {
        File.WriteAllText(StudentsPath, string.Join("\n",
            CsvStudentRepository.Header,
            "BC00001,An Nguyen,2005-01-02,Software Engineering,bc00001@student.sims.edu.vn,Active",
            "BC00002,Broken Row,not-a-date,Software Engineering,bc00002@student.sims.edu.vn,Active",
            "BC00003,Chi Le,2004-05-06,Computer Science,bc00003@student.sims.edu.vn,Suspended") + "\n");

        var repository = new CsvStudentRepository(_folder.Options, _audit);

        Assert.Equal(2, repository.GetAll().Count());                 // 2 of 3 rows loaded
        Assert.Equal(2, repository.Count());
        Assert.Equal(1, repository.MalformedRowCount);
        Assert.Contains("line 3", _audit.Entries.Single(e => e.Action == "CsvRowSkipped").Details);
        Assert.NotNull(repository.GetById("BC00003"));
        Assert.Null(repository.GetById("BC00002"));
        Assert.Equal(StudentStatus.Suspended, repository.GetById("BC00003")!.Status);
    }

    [Fact("TC12")]
    public void Performance_IndexAndLookup_On100kRows()
    {
        const int rows = 100_000;
        using (var writer = new StreamWriter(StudentsPath, false, new UTF8Encoding(false)) { NewLine = "\n" })
        {
            writer.WriteLine(CsvStudentRepository.Header);
            for (var i = 1; i <= rows; i++)
                writer.WriteLine($"BC{i:D5},Student {i},2005-01-02,Software Engineering,bc{i:D5}@student.sims.edu.vn,Active");
        }

        var sw = Stopwatch.StartNew();
        var repository = new CsvStudentRepository(_folder.Options, _audit);
        var count = repository.Count();                                // builds the index by streaming the file
        var indexMs = sw.ElapsedMilliseconds;

        var random = new Random(1);
        sw.Restart();
        for (var i = 0; i < 1000; i++)
        {
            var n = random.Next(1, rows + 1);
            Assert.Equal($"Student {n}", repository.GetById($"BC{n:D5}")!.FullName);
        }
        var lookupMs = sw.ElapsedMilliseconds;

        TestOutput.WriteLine($"index build: {indexMs} ms, 1,000 random lookups: {lookupMs} ms");
        Assert.Equal(rows, count);
        Assert.True(indexMs < 10_000, $"index build took {indexMs} ms");
        Assert.True(lookupMs < 5_000, $"1,000 lookups took {lookupMs} ms");
    }

    [Fact]
    public void Student_RoundTripsThroughCsv_IncludingCommasInNames()
    {
        var repository = new CsvStudentRepository(_folder.Options, _audit);
        repository.Add(Samples.NewStudent("BC00007", "Le, \"Hoang\" Minh"));

        var reopened = new CsvStudentRepository(_folder.Options, _audit);   // a second instance reads the same file
        Assert.Equal("Le, \"Hoang\" Minh", reopened.GetById("BC00007")!.FullName);
        Assert.Equal(1, reopened.Count());

        // update rewrites the file atomically: no temporary file is left and the change is visible
        repository.Update(Samples.NewStudent("BC00007", "Le Hoang Minh"));
        Assert.False(File.Exists(StudentsPath + ".tmp"));
        Assert.Equal("Le Hoang Minh", repository.GetById("BC00007")!.FullName);
        Assert.Equal("Le Hoang Minh", new CsvStudentRepository(_folder.Options, _audit).GetById("BC00007")!.FullName);

        Assert.Throws<InvalidOperationException>(() => repository.Add(Samples.NewStudent("BC00007")));
        Assert.True(ReferenceEquals(CsvFileLock.Instance.For(StudentsPath), CsvFileLock.Instance.For(StudentsPath)));
    }

    [Fact]
    public void DeletingCourse_DeletesItsEnrollments()
    {
        var courses = new CsvCourseRepository(_folder.Options);
        var enrollments = new CsvEnrollmentRepository(_folder.Options);
        var service = new CourseService(courses, enrollments, new FakeFacultyRepository(), _audit);

        service.Add(new CourseInput("SE201", "Clean Architecture", Programmes.SoftwareEngineering, 4, "F001"), "admin");
        service.Add(new CourseInput("SE202", "Cloud Native", Programmes.SoftwareEngineering, 3, null), "admin");
        enrollments.Add(new Enrollment(enrollments.NextId(), "BC00001", "SE201", new DateOnly(2026, 1, 1)));
        enrollments.Add(new Enrollment(enrollments.NextId(), "BC00002", "SE201", new DateOnly(2026, 1, 1)));
        enrollments.Add(new Enrollment(enrollments.NextId(), "BC00001", "SE202", new DateOnly(2026, 1, 1)));

        var removed = service.Delete("SE201", "admin");

        Assert.Equal(2, removed);
        Assert.Equal(1, enrollments.Count());
        var reopened = new CsvEnrollmentRepository(_folder.Options);
        Assert.Equal(1, reopened.Count());
        Assert.Equal("SE202", reopened.GetAll().Single().CourseCode);
        Assert.Equal("E0000004", reopened.NextId());                    // numbering continues after the highest id
        Assert.Null(new CsvCourseRepository(_folder.Options).GetByCode("SE201"));
        Assert.NotNull(new CsvCourseRepository(_folder.Options).GetByCode("SE202"));
    }
}
