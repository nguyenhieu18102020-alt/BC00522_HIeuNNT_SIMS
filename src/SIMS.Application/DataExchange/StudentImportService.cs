using System.Diagnostics;
using System.Globalization;
using SIMS.Application.Common;
using SIMS.Domain.Entities;
using SIMS.Domain.Exceptions;
using SIMS.Domain.Interfaces;

namespace SIMS.Application.DataExchange;

/// <summary>Imports students from a CSV file: row-by-row validation, one write for all valid rows.</summary>
public class StudentImportService
{
    public const int MaxRows = 200_000;
    public const string ExpectedHeader = "StudentId,FullName,DateOfBirth,Programme,Email,Status";
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];

    private readonly IStudentImportReader _reader;
    private readonly IStudentRepository _students;
    private readonly IAuditLogger _audit;

    public StudentImportService(IStudentImportReader reader, IStudentRepository students, IAuditLogger audit)
    {
        _reader = reader;
        _students = students;
        _audit = audit;
    }

    /// <param name="dryRun">"Validate only": runs every check but saves nothing.</param>
    public ImportResult Import(Stream input, string actor, bool dryRun = false)
    {
        var sw = Stopwatch.StartNew();
        var valid = new List<Student>();
        var errors = new List<ImportError>();
        var idsInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var total = 0;

        foreach (var record in _reader.Read(input))       // header is checked first, then rows are streamed
        {
            if (++total > MaxRows) throw new DomainException($"A file may contain at most {MaxRows:N0} rows.");
            Student? student = null;
            var error = record.ParseError ?? Validate(record.Fields!, idsInFile, out student);
            if (error is null)
            {
                valid.Add(student!);
                idsInFile.Add(student!.StudentId);         // detects a duplicate later in the same file
            }
            else errors.Add(new ImportError(record.LineNumber, record.Fields?[0] ?? "", error));
        }

        if (!dryRun && valid.Count > 0) _students.AddRange(valid);        // one write for all valid rows
        _audit.Log(actor, dryRun ? "ValidateStudentImport" : "ImportStudents", $"{valid.Count} of {total} rows accepted");
        return new ImportResult(total, valid.Count, errors, sw.ElapsedMilliseconds, dryRun);
    }

    /// <summary>The rules of the registration form, in a fixed order. Returns an error text or null.</summary>
    private string? Validate(string[] fields, HashSet<string> idsInFile, out Student? student)
    {
        student = null;
        if (fields.Length != 6) return $"Expected 6 fields but found {fields.Length}.";

        var id = fields[0].Trim();
        if (!Student.IsValidId(id)) return "Student ID must be letters followed by digits (for example BC00522).";
        if (idsInFile.Contains(id)) return "Duplicate Student ID inside the file.";
        if (_students.GetById(id) is not null) return "Student ID already exists in SIMS.";

        var dobText = fields[2].Trim();
        if (!DateOnly.TryParseExact(dobText, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
            return $"Date of birth '{dobText}' is not a valid date (use yyyy-MM-dd).";

        var programme = Programmes.Normalise(fields[3]);
        if (programme is null) return $"Unknown programme '{fields[3].Trim()}'.";

        var status = StudentStatus.Active;
        var statusText = fields[5].Trim();
        if (statusText.Length > 0 && !Enum.TryParse(statusText, ignoreCase: true, out status))
            return $"Unknown status '{statusText}'.";

        try
        {
            student = new Student(id, fields[1], dob, programme, fields[4], status);   // name, e-mail, future date
            return null;
        }
        catch (DomainException ex)
        {
            return ex.Message;
        }
    }
}
