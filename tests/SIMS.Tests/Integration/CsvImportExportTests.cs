using System.Text;
using SIMS.Application.Common;
using SIMS.Application.DataExchange;
using SIMS.Application.Reports;
using SIMS.Application.Strategies;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Infrastructure.DataExchange;
using SIMS.Infrastructure.Repositories;
using SIMS.Tests.Fakes;
using SIMS.Tests.Framework;

namespace SIMS.Tests.Integration;

public class CsvImportExportTests : IDisposable
{
    private const string Header = "StudentId,FullName,DateOfBirth,Programme,Email,Status";

    private readonly TempFolder _folder = new();
    private readonly FakeAuditLogger _audit = new();
    private readonly CsvStudentRepository _students;
    private readonly StudentImportService _import;

    public CsvImportExportTests()
    {
        _students = new CsvStudentRepository(_folder.Options, _audit);
        _import = new StudentImportService(new CsvStudentImportReader(), _students, _audit);
    }

    public void Dispose() => _folder.Dispose();

    private static MemoryStream Utf8(string text, bool bom = false) =>
        new((bom ? new UTF8Encoding(true).GetPreamble() : [])
            .Concat(new UTF8Encoding(false).GetBytes(text)).ToArray());

    [Fact("TC15")]
    public void Import_SavesValidRows_AndReportsEachInvalidRowWithItsLine()
    {
        var file = string.Join("\n",
            Header,
            "BC200001,Tran Thi Mai,2005-01-02,Software Engineering,mai.tt@student.sims.edu.vn,Active",   // line 2: valid
            "BC200001,Tran Thi Mai,2005-01-02,Software Engineering,mai.tt@student.sims.edu.vn,Active",   // line 3: duplicate in the file
            "BC200002,Le Van Binh,2005-02-30,Software Engineering,binh.lv@student.sims.edu.vn,Active",   // line 4: impossible date
            "BC200003,Pham Duc An,2005-03-04,Data Science,an.pd@student.sims.edu.vn,Active",             // line 5: unknown programme
            "BC200004,Vo Minh Tam,2005-08-08,Software Engineering",                                      // line 6: too few fields
            "BC200005,\"Le, Hoang Minh\",14/02/2005,computer science,minh.lh@student.sims.edu.vn,") + "\n";   // line 7: valid (quoted comma, dd/MM/yyyy, empty status)

        var result = _import.Import(Utf8(file), "admin");

        Assert.Equal(6, result.TotalRows);
        Assert.Equal(2, result.Imported);
        Assert.Equal(4, result.Rejected);
        Assert.Equal(new[] { 3, 4, 5, 6 }, result.Errors.Select(e => e.LineNumber).ToArray());
        Assert.Contains("Duplicate Student ID inside the file", result.Errors[0].Message);
        Assert.Contains("not a valid date", result.Errors[1].Message);
        Assert.Contains("Unknown programme 'Data Science'", result.Errors[2].Message);
        Assert.Contains("Expected 6 fields but found 4", result.Errors[3].Message);

        Assert.Equal(2, _students.Count());
        var saved = _students.GetById("BC200005")!;
        Assert.Equal("Le, Hoang Minh", saved.FullName);
        Assert.Equal(Programmes.ComputerScience, saved.Programme);        // "computer science" was normalised
        Assert.Equal(StudentStatus.Active, saved.Status);                  // an empty status means Active

        // importing the same file again: both valid rows now exist in SIMS, so nothing new is saved
        var again = _import.Import(Utf8(file), "admin");
        Assert.Equal(0, again.Imported);
        Assert.Contains("already exists in SIMS", again.Errors.First(e => e.LineNumber == 2).Message);
    }

    [Fact("TC15")]
    public void Import_WrongHeader_IsRejectedBeforeAnyRowIsRead()
    {
        var file = "Id,Name,Born\nBC1,An,2005-01-01\n";

        Assert.Throws<DomainException>(() => _import.Import(Utf8(file), "admin"));
        Assert.Equal(0, _students.Count());
    }

    [Fact]
    public void Import_DryRun_ValidatesButSavesNothing()
    {
        var file = Header + "\nBC200001,Tran Thi Mai,2005-01-02,Software Engineering,mai.tt@student.sims.edu.vn,Active\n" +
                            "BC200002,,2005-01-02,Software Engineering,x@student.sims.edu.vn,Active\n";

        var result = _import.Import(Utf8(file), "admin", dryRun: true);

        Assert.True(result.DryRun);
        Assert.Equal(1, result.Imported);                               // counted as valid ...
        Assert.Equal(1, result.Rejected);
        Assert.Contains("Full name is required", result.Errors.Single().Message);
        Assert.Equal(0, _students.Count());                             // ... but nothing was written
    }

    [Fact]
    public void Import_ExcelFileWithBom_IsAccepted()
    {
        var file = Header + "\r\nBC200001,Nguyễn Thị Mai,2005-01-02,Software Engineering,mai.nt@student.sims.edu.vn,Active\r\n";

        var result = _import.Import(Utf8(file, bom: true), "admin");

        Assert.Equal(1, result.Imported);
        Assert.Equal("Nguyễn Thị Mai", _students.GetById("BC200001")!.FullName);   // Vietnamese letters survive
    }

    [Fact("TC16")]
    public void Export_ThenImport_RoundTripsTheSameData()
    {
        _students.Add(Samples.NewStudent("BC00001", "Tran Thi Mai"));
        _students.Add(Samples.NewStudent("BC00002", "Le, Hoang Minh", Programmes.ComputerScience, StudentStatus.Suspended));
        _students.Add(Samples.NewStudent("BC00003", "Nguyễn Văn An", Programmes.GraphicDesign));

        var enrollments = new CsvEnrollmentRepository(_folder.Options);
        var export = new ExportService(_students, new CsvCourseRepository(_folder.Options), enrollments,
            new GpaStrategySelector(), new ReportBuilder(_students, enrollments), _audit);
        using var file = new MemoryStream();
        var table = export.Students(null, null, "admin");
        new CsvTableExporter().Write(file, table.Header, table.Rows);
        var bytes = file.ToArray();

        Assert.Equal("sims-students-all.csv", table.FileName);
        Assert.True(bytes.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "the file starts with a byte-order mark");
        Assert.Contains("\r\n", Encoding.UTF8.GetString(bytes));

        // import the exported file into a completely new data folder
        using var other = new TempFolder();
        var target = new CsvStudentRepository(other.Options, new FakeAuditLogger());
        var importer = new StudentImportService(new CsvStudentImportReader(), target, new FakeAuditLogger());
        var result = importer.Import(new MemoryStream(bytes), "admin");

        Assert.Equal(3, result.Imported);
        Assert.Equal(0, result.Rejected);
        foreach (var original in _students.GetAll())
        {
            var copy = target.GetById(original.StudentId)!;
            Assert.Equal(original.FullName, copy.FullName);
            Assert.Equal(original.DateOfBirth, copy.DateOfBirth);
            Assert.Equal(original.Programme, copy.Programme);
            Assert.Equal(original.Email, copy.Email);
            Assert.Equal(original.Status, copy.Status);
        }
    }

    [Fact]
    public void AddRange_AppendsOnce_AndIndexFindsEveryNewRow()
    {
        var batch = Enumerable.Range(1, 1000)
            .Select(i => Samples.NewStudent($"BC{i:D5}", $"Student {i}"))
            .ToList();

        _students.AddRange(batch);

        var lines = File.ReadAllLines(_folder.Options.PathFor("students.csv"));
        Assert.Equal(1001, lines.Length);                                // header + 1000 rows, written in one append
        Assert.Equal("Student 1", _students.GetById("BC00001")!.FullName);
        Assert.Equal("Student 500", _students.GetById("BC00500")!.FullName);
        Assert.Equal("Student 1000", _students.GetById("BC01000")!.FullName);

        Assert.Throws<InvalidOperationException>(() => _students.AddRange([Samples.NewStudent("BC00500")]));
        Assert.Equal(1001, File.ReadAllLines(_folder.Options.PathFor("students.csv")).Length);   // the file did not change
    }
}
