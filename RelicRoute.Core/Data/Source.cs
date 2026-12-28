using System.Text.Json.Serialization;

namespace RelicRoute.Core;

public sealed record Source(string Via, string Name)
{
    public uint Currency { get; init; }

    public int Price { get; init; }

    public double Yield { get; init; }

    public Trade? Trade { get; init; }

    public bool Average { get; init; }

    public bool Ungated { get; init; }

    public CompanyRank? Rank { get; init; }

    public string? Unit { get; init; }

    public Spot? At { get; init; }

    public uint Duty { get; init; }

    [JsonIgnore]
    public bool IsDuty => this.Duty != 0 || this.Via == "duties";

    public string? Note { get; init; }

    public IReadOnlyList<FateSpot> Fates { get; init; } = [];
}

public sealed record CompanyRank(int Level, string Name);

public sealed record Trade(string From, Spot At, IReadOnlyList<TradeItem> Items)
{
    public bool OneAtATime { get; init; }
}

public sealed record TradeItem(string Name, uint Item, int Each, int Price);
