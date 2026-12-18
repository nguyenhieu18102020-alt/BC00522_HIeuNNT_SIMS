using System.Text;

namespace SIMS.Infrastructure.Csv;

/// <summary>Low-level file access: streamed reading with byte offsets, atomic writing and appending.</summary>
public static class CsvFile
{
    public static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>Creates the folder and the file with its header row when they do not exist yet.</summary>
    public static void EnsureHeader(string path, string header)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            File.WriteAllText(path, header + "\n", Utf8NoBom);
    }

    /// <summary>
    /// Streams the data lines of a file one at a time. Yields the byte offset where each line starts,
    /// its line number in the file (the header is line 1) and its text. Blank lines are skipped.
    /// </summary>
    public static IEnumerable<(long Offset, int LineNumber, string Line)> ReadLines(string path)
    {
        if (!File.Exists(path)) yield break;

        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
        var buffer = new byte[1 << 16];
        var line = new byte[512];
        var length = 0;
        long position = 0;
        long lineStart = 0;
        var lineNumber = 0;
        int read;

        while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var b = buffer[i];
                if (b == (byte)'\n')
                {
                    lineNumber++;
                    if (lineNumber > 1)
                    {
                        var text = Decode(line, length);
                        if (text.Length > 0) yield return (lineStart, lineNumber, text);
                    }
                    length = 0;
                    lineStart = position + i + 1;
                }
                else
                {
                    if (length == line.Length) line = Grow(line);
                    line[length++] = b;
                }
            }
            position += read;
        }

        if (length > 0)                                   // last line without a line break
        {
            lineNumber++;
            if (lineNumber > 1)
            {
                var text = Decode(line, length);
                if (text.Length > 0) yield return (lineStart, lineNumber, text);
            }
        }
    }

    /// <summary>Seeks to a byte offset and reads one line (used with the identifier index).</summary>
    public static string? ReadLineAt(string path, long offset)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096);
        fs.Seek(offset, SeekOrigin.Begin);

        var buffer = new byte[1024];
        var line = new byte[256];
        var length = 0;
        int read;
        while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                if (buffer[i] == (byte)'\n') return Decode(line, length);
                if (length == line.Length) line = Grow(line);
                line[length++] = buffer[i];
            }
        }
        return length == 0 ? null : Decode(line, length);
    }

    /// <summary>Writes a complete new file next to the old one and replaces the old one in a single step.</summary>
    public static void WriteAtomic(string path, string header, IEnumerable<string> lines)
    {
        var temp = path + ".tmp";
        using (var writer = new StreamWriter(temp, false, Utf8NoBom, 1 << 16))
        {
            writer.NewLine = "\n";
            writer.WriteLine(header);
            foreach (var line in lines) writer.WriteLine(line);
        }
        File.Move(temp, path, overwrite: true);                 // the new file replaces the old one in one step
    }

    /// <summary>Appends rows at the end of the file and returns the byte offset of each new row.</summary>
    public static long[] AppendMany(string path, IReadOnlyList<string> lines)
    {
        using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        var offsets = new long[lines.Count];
        var start = fs.Length;
        using var block = new MemoryStream();
        for (var i = 0; i < lines.Count; i++)
        {
            offsets[i] = start + block.Length;
            var bytes = Utf8NoBom.GetBytes(lines[i] + "\n");
            block.Write(bytes, 0, bytes.Length);
        }
        fs.Write(block.GetBuffer(), 0, (int)block.Length);
        return offsets;
    }

    private static string Decode(byte[] buffer, int length)
    {
        if (length > 0 && buffer[length - 1] == (byte)'\r') length--;
        return Utf8NoBom.GetString(buffer, 0, length);
    }

    private static byte[] Grow(byte[] old)
    {
        var bigger = new byte[old.Length * 2];
        Buffer.BlockCopy(old, 0, bigger, 0, old.Length);
        return bigger;
    }
}
