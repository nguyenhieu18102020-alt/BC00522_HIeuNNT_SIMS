using System.Text;
using SIMS.Application.DataExchange;
using SIMS.Infrastructure.Csv;

namespace SIMS.Infrastructure.DataExchange;

/// <summary>
/// Streams a table as CSV: UTF-8 with a byte-order mark and CRLF line endings, which Microsoft Excel
/// needs to show Vietnamese names correctly. Rows are flushed in blocks of 5,000.
/// </summary>
public sealed class CsvTableExporter : ITableExporter
{
    public const int FlushEvery = 5_000;

    public void Write(Stream output, IReadOnlyList<string> header, IEnumerable<IReadOnlyList<string>> rows)
    {
        using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), 1 << 16, leaveOpen: true)
        {
            NewLine = "\r\n"
        };

        writer.WriteLine(CsvParser.FormatLine(header));
        var count = 0;
        foreach (var row in rows)
        {
            writer.WriteLine(CsvParser.FormatLine(row));
            if (++count % FlushEvery == 0) writer.Flush();
        }
        writer.Flush();
    }
}
