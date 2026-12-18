using System.Runtime.InteropServices;

namespace SIMS.Web.Models;

/// <summary>Facts about the running build, shown on the Data (CSV) page next to the measurements.</summary>
public static class BuildInfo
{
#if DEBUG
    public const bool IsRelease = false;
#else
    public const bool IsRelease = true;
#endif

    public static string Configuration => IsRelease ? "Release build" : "Debug build";
    public static int CpuCores => Environment.ProcessorCount;
    public static string Runtime => $".NET {Environment.Version}";
    public static string Os => RuntimeInformation.OSDescription;
}
