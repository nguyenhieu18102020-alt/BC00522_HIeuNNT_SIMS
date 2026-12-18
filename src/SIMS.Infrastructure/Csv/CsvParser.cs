using System.Text;

namespace SIMS.Infrastructure.Csv;

/// <summary>The one CSV parser/formatter used for every file (RFC 4180 quoting rules).</summary>
public static class CsvParser
{
    /// <summary>Splits one line into fields. Quoted fields may contain commas and doubled quotes.</summary>
    public static string[] ParseLine(string line)
    {
        var fields = new List<string>(8);
        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = false;
                }
                else sb.Append(c);
            }
            else if (c == '"' && sb.Length == 0) inQuotes = true;
            else if (c == ',') { fields.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }

        if (inQuotes) throw new FormatException("A quoted field is not closed.");
        fields.Add(sb.ToString());
        return fields.ToArray();
    }

    /// <summary>Quotes a field when it contains a comma, a quotation mark or a line break.</summary>
    public static string FormatField(string? value)
    {
        value ??= "";
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0 && value == value.Trim()) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public static string FormatLine(IEnumerable<string?> fields) => string.Join(',', fields.Select(FormatField));
}
