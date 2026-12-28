namespace RelicRoute.Core;

public sealed record Relic(string Id, string Name, string Expansion, IReadOnlyList<Stage> Stages);

public sealed record Stage(string Name, int ItemLevel, IReadOnlyDictionary<uint, uint[]> Weapons, IReadOnlyList<RelicTask> Tasks)
{
    public TurnIn? TurnIn { get; init; }

    public string? Tip { get; init; }
}
