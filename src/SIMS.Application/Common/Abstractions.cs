namespace SIMS.Application.Common;

public sealed record AuditEntry(DateTime Time, string Actor, string Action, string Details);

/// <summary>Audit trail. One shared instance is registered in the container (Singleton).</summary>
public interface IAuditLogger
{
    void Log(string actor, string action, string details);
    /// <summary>Newest entries first.</summary>
    IReadOnlyList<AuditEntry> Recent(int count);
}

public interface IClock
{
    DateOnly Today { get; }
}

public sealed class SystemClock : IClock
{
    public DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
}
