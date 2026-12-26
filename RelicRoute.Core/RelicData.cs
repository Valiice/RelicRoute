using System.Text.Json;
using System.Text.Json.Serialization;

namespace RelicRoute.Core;

public sealed record RelicData(
    IReadOnlyList<Relic> Relics,
    IReadOnlyList<TrialsBook> Books,
    IReadOnlyList<Gateway> Gateways,
    IReadOnlyList<Spot> Quartermasters,
    IReadOnlyDictionary<uint, uint> Unlocks,
    IReadOnlyDictionary<uint, UnlockTalk> UnlockTalks,
    IReadOnlyList<uint> FateAetherytes)
{
    [JsonIgnore]
    public IReadOnlyList<FateSpot> Fates => field ??=
    [
        .. this.Books.SelectMany(b => b.Fates).SelectMany(f => new[] { f, f.StartsAfter }).OfType<FateSpot>(),
        .. this.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Sources).SelectMany(s => s.Fates),
    ];

    public static RelicData Load()
    {
        using var stream = typeof(RelicData).Assembly.GetManifestResourceStream("relics.json")
            ?? throw new InvalidOperationException("relics.json is not embedded");
        return JsonSerializer.Deserialize<RelicData>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("relics.json is empty");
    }
}

public sealed record UnlockTalk(Spot At, bool EarlierFights);

public sealed record Relic(string Id, string Name, string Expansion, IReadOnlyList<Stage> Stages);

public sealed record Stage(string Name, int ItemLevel, IReadOnlyDictionary<uint, uint[]> Weapons, IReadOnlyList<RelicTask> Tasks)
{
    public TurnIn? TurnIn { get; init; }

    public string? Tip { get; init; }
}

public sealed record TurnIn(string Text, uint Quest, Spot? At, string? Take, TurnInStop? First, IReadOnlyList<QuestTalk>? Talks)
{
    public HandIn Next(Snapshot snapshot)
    {
        var step = snapshot.Quests.GetValueOrDefault(this.Quest)?.Step;
        if (this.Talks?.FirstOrDefault(t => t.Step == step) is { } talk)
            return new HandIn(talk.Text, talk.At, IsTalk: true, talk.Wear);
        return this.First is { } first && !first.IsDone(snapshot, this.Quest)
            ? new HandIn(first.Text, first.At, IsTalk: false)
            : new HandIn(this.Text, this.At, IsTalk: false);
    }
}

public sealed record HandIn(string Text, Spot? At, bool IsTalk, bool Wear = false);

public sealed record QuestTalk(int Step, string Text, Spot At, bool Wear);

public sealed record TurnInStop(string Text, Spot At, uint[]? Until, int DoneAfterStep)
{
    public bool IsDone(Snapshot snapshot, uint quest) => this.Until is null
        ? snapshot.Quests.GetValueOrDefault(quest)?.IsPast(this.DoneAfterStep) == true
        : this.Until.All(i => snapshot.Items.GetValueOrDefault(i) > 0);
}

[JsonConverter(typeof(JsonStringEnumConverter<WeaponRule>))]
public enum WeaponRule
{
    None,
    Equipped,
    Bags,
    NotNeeded,
}

public sealed record RelicTask(string Name)
{
    public uint Item { get; init; }

    public int Count { get; init; } = 1;

    public uint[] Proofs { get; init; } = [];

    public bool Hq { get; init; }

    public uint[] Jobs { get; init; } = [];

    public uint Quest { get; init; }

    public uint OnlyBeforeQuest { get; init; }

    public uint OnlyAfterQuest { get; init; }

    public uint SoldAfterQuest { get; init; }

    public uint DropsDuringQuest { get; init; }

    public uint TrackedByQuest { get; init; }

    public int DoneAfterStep { get; init; }

    public uint QuestToFinish { get; init; }

    public string? Counter { get; init; }

    public bool Manual { get; init; }

    public int Chunk { get; init; }

    public WeaponRule Weapon { get; init; }

    public string? WeaponNote { get; init; }

    public bool AnyWeapon { get; init; }

    public bool OneWeaponIsEnough => this.AnyWeapon || this.Checks.Any(c => c.Book != 0);

    public bool OwnJob { get; init; }

    public bool? Unsync { get; init; }

    [JsonIgnore]
    public bool Equip => this.Weapon == WeaponRule.Equipped;

    public string? Tip { get; init; }

    public IReadOnlyList<Check> Checks { get; init; } = [];

    public IReadOnlyList<Source> Sources { get; init; } = [];

    public string? WeaponAdvice(Source? source, string weapon = "Weapon")
    {
        if (this.Checks.Count > 0)
            source = null;
        if (source is { Price: > 0 })
            return null;
        var rule = this.Weapon switch
        {
            WeaponRule.Equipped => $"{weapon} equipped {this.WeaponNote ?? "when the last boss dies"}.",
            WeaponRule.Bags => $"{weapon} can stay in your bags{(this.WeaponNote is null ? string.Empty : $", {this.WeaponNote}")}.",
            WeaponRule.NotNeeded => $"Weapon not needed, {this.WeaponNote ?? "any job works"}.",
            _ => null,
        };
        if (source is { IsDuty: false })
            return rule;
        return this.Unsync switch
        {
            true => $"{rule} Unsynced is fine.",
            false => $"{rule} Synced only.",
            null => rule,
        };
    }

    public bool IsDoneIn(uint duty) => this.Checks.Any(c => c.Duty == duty) || this.Sources.Any(s => s.Duty == duty);
}

public sealed record Check(string Name, uint Duty, uint Book)
{
    public int DoneAfterStep { get; init; }

    // Which half byte of the quest's variables turns 1 when this one is done, for checks that share a step.
    public int? HalfByte { get; init; }
}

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

public sealed record Spot(string Name, string Zone, uint Territory, uint Map, float X, float Y)
{
    public bool HasCoordinates => this.X > 0;
}

public sealed record FateSpot(ushort Id, Spot At)
{
    public FateSpot? StartsAfter { get; init; }

    public string? Tip { get; init; }
}

public sealed record TrialsBook(
    uint Id,
    string Name,
    IReadOnlyList<BookMonster> Monsters,
    IReadOnlyList<BookDungeon> Dungeons,
    IReadOnlyList<FateSpot> Fates,
    IReadOnlyList<BookLeve> Leves);

public sealed record BookMonster(string Name, int Count, Spot At);

public sealed record BookDungeon(string Name, uint Duty);

public sealed record BookLeve(string Name, string? Company, Spot At);

public sealed record Gateway(uint Territory, uint From, Spot? At);
