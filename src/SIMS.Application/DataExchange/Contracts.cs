namespace SIMS.Application.DataExchange;

/// <summary>One data row of an uploaded file: its line number in the file and its fields (or a parse error).</summary>
public sealed record ImportRecord(int LineNumber, string[]? Fields, string? ParseError);

public interface IStudentImportReader
{
    /// <summary>The expected header is checked first (DomainException if wrong), then rows are streamed.</summary>
    IEnumerable<ImportRecord> Read(Stream input);
}

public interface ITableExporter
{
    /// <summary>Writes a UTF-8 file with a byte-order mark, CRLF line endings and RFC 4180 quoting.</summary>
    void Write(Stream output, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows);
}

public sealed record ImportError(int LineNumber, string StudentId, string Message);

public sealed record ImportResult(int TotalRows, int Imported, IReadOnlyList<ImportError> Errors, long ElapsedMs, bool DryRun)
{
    public int Rejected => Errors.Count;
}

/// <summary>A table ready to be written by an ITableExporter.</summary>
public sealed record ExportTable(string FileName, IReadOnlyList<string> Header, IEnumerable<IReadOnlyList<string>> Rows);
