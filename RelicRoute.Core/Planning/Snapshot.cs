namespace RelicRoute.Core;

public sealed class Snapshot
{
    public Dictionary<uint, int> Items { get; } = [];

    public Dictionary<uint, Stored> Stored { get; } = [];

    public HashSet<uint> QuestsDone { get; } = [];

    public HashSet<uint> QuestsActive { get; } = [];

    public Dictionary<string, int> Counters { get; } = [];

    public HashSet<string> Exact { get; } = [];

    public HashSet<string> Ticks { get; } = [];

    public Dictionary<uint, QuestState> Quests { get; } = [];

    public HashSet<uint> BooksDone { get; } = [];

    public uint ActiveBook { get; set; }

    public int CompanyRank { get; init; }

    public Stored OnlyStored(uint item)
    {
        var stored = this.Stored.GetValueOrDefault(item);
        return this.Items.GetValueOrDefault(item) > stored.Total ? default : stored;
    }

    public bool HasRankFor(Source source) => source.Rank is null || this.CompanyRank >= source.Rank.Level;
}

public readonly record struct Stored(int Retainers, int Saddlebag)
{
    public int Total => this.Retainers + this.Saddlebag;

    public static Stored operator +(Stored a, Stored b) => new(a.Retainers + b.Retainers, a.Saddlebag + b.Saddlebag);

    public string? Describe(int have, int need)
    {
        if (this.Total == 0 || have - this.Total >= need)
            return null;
        var places = new[] { (this.Retainers, "on your retainers"), (this.Saddlebag, "in your saddlebag") };
        return string.Join(", ", places.Where(p => p.Item1 > 0).Select(p => $"{p.Item1:N0} {p.Item2}"));
    }
}

public sealed record QuestState(int Step, byte[] Variables)
{
    public bool IsPast(int step, int? part = null) =>
        this.Step > step || (part is { } half && this.Step == step && (this.Variables[half / 2] >> (half % 2 * 4) & 0xF) != 0);
}
