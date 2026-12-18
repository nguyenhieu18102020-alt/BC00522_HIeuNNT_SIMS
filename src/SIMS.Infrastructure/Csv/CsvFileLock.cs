using System.Collections.Concurrent;

namespace SIMS.Infrastructure.Csv;

/// <summary>Singleton: one lock object per CSV file, shared by every repository instance.</summary>
public sealed class CsvFileLock
{
    private static readonly Lazy<CsvFileLock> _instance = new(() => new CsvFileLock());
    private readonly ConcurrentDictionary<string, object> _locks = new(StringComparer.OrdinalIgnoreCase);

    private CsvFileLock() { }

    public static CsvFileLock Instance => _instance.Value;

    public object For(string path) => _locks.GetOrAdd(Path.GetFullPath(path), _ => new object());
}
