using SIMS.Application.Common;

namespace SIMS.Application.Strategies;

/// <summary>Strategy: interchangeable GPA scales for a 0-10 course grade.</summary>
public interface IGpaStrategy
{
    decimal MaxPoints { get; }
    string Label { get; }
    decimal ToPoints(decimal grade);
}

public sealed class TenPointGpaStrategy : IGpaStrategy
{
    public decimal MaxPoints => 10m;
    public string Label => "10-point scale";
    public decimal ToPoints(decimal grade) => Math.Clamp(grade, 0m, 10m);
}

public sealed class FourPointGpaStrategy : IGpaStrategy
{
    public decimal MaxPoints => 4m;
    public string Label => "4-point scale";
    public decimal ToPoints(decimal grade) => grade switch
    {
        >= 8.5m => 4.0m,
        >= 7.0m => 3.0m,
        >= 5.5m => 2.0m,
        >= 4.0m => 1.0m,
        _ => 0m
    };
}

public interface IGpaStrategySelector
{
    IGpaStrategy For(string programme);
}

/// <summary>Four-point scale for Computer Science and Business Computing, ten-point for the others.</summary>
public sealed class GpaStrategySelector : IGpaStrategySelector
{
    private static readonly IGpaStrategy Four = new FourPointGpaStrategy();
    private static readonly IGpaStrategy Ten = new TenPointGpaStrategy();

    public IGpaStrategy For(string programme) =>
        programme is Programmes.ComputerScience or Programmes.BusinessComputing ? Four : Ten;
}
