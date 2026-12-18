using System.Text;
using SIMS.Application.DataExchange;
using SIMS.Domain.Exceptions;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.DataExchange;

/// <summary>Reads an uploaded students file (UTF-8, with or without the byte-order mark Excel writes).</summary>
public sealed class CsvStudentImportReader : IStudentImportReader
{
    public IEnumerable<ImportRecord> Read(Stream input)
    {
        using var reader = new StreamReader(input, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true,
                                            bufferSize: 1 << 16, leaveOpen: true);

        var header = reader.ReadLine();
        var normalised = (header ?? "").Trim().TrimStart('\uFEFF').Replace(" ", "");
        if (!string.Equals(normalised, StudentImportService.ExpectedHeader, StringComparison.OrdinalIgnoreCase))
            throw new DomainException($"The first line must be the header: {StudentImportService.ExpectedHeader}");

        var lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            yield return TryParse(lineNumber, line);
        }
    }

    private static ImportRecord TryParse(int lineNumber, string line)
    {
        try
        {
            return new ImportRecord(lineNumber, CsvParser.ParseLine(line), null);
        }
        catch (FormatException ex)
        {
            return new ImportRecord(lineNumber, null, ex.Message);
        }
    }
}
