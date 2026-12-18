namespace SIMS.Infrastructure.Csv;

/// <summary>Where the CSV data files live (SIMS.Web/App_Data by default, a temp folder in tests).</summary>
public sealed class CsvOptions
{
    public string DataDirectory { get; }

    public CsvOptions(string dataDirectory)
    {
        DataDirectory = Path.GetFullPath(dataDirectory);
        Directory.CreateDirectory(DataDirectory);
    }

    public string PathFor(string fileName) => Path.Combine(DataDirectory, fileName);
}
