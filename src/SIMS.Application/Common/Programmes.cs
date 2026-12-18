namespace SIMS.Application.Common;

/// <summary>The five academic programmes of the university and helpers to work with their names.</summary>
public static class Programmes
{
    public const string SoftwareEngineering = "Software Engineering";
    public const string ComputerScience = "Computer Science";
    public const string InformationSystems = "Information Systems";
    public const string BusinessComputing = "Business Computing";
    public const string GraphicDesign = "Graphic Design";

    public static readonly IReadOnlyList<string> All =
    [
        SoftwareEngineering, ComputerScience, InformationSystems, BusinessComputing, GraphicDesign
    ];

    /// <summary>Returns the canonical name ("computer science" -> "Computer Science") or null if unknown.</summary>
    public static string? Normalise(string? value)
    {
        var text = value?.Trim();
        return All.FirstOrDefault(p => string.Equals(p, text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Prefix of the course codes of a programme (SE101, GD101...).</summary>
    public static string CodePrefix(string programme) => programme switch
    {
        SoftwareEngineering => "SE",
        ComputerScience => "CS",
        InformationSystems => "IS",
        BusinessComputing => "BU",
        GraphicDesign => "GD",
        _ => "XX"
    };

    /// <summary>"Software Engineering" -> "softwareengineering" (used in export file names).</summary>
    public static string Slug(string programme) => programme.Replace(" ", "").ToLowerInvariant();
}
