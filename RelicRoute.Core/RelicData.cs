using System.Text.Json;
using System.Text.Json.Serialization;

namespace RelicRoute.Core;

public sealed record RelicData(
    IReadOnlyList<Relic> Relics,
    IReadOnlyList<TrialsBook> Books,
    IReadOnlyList<Gateway> Gateways,
    IReadOnlyList<Spot> Quartermasters)
{
    public static RelicData Load()
    {
        using var stream = typeof(RelicData).Assembly.GetManifestResourceStream("relics.json")
            ?? throw new InvalidOperationException("relics.json is not embedded");
        return JsonSerializer.Deserialize<RelicData>(stream, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("relics.json is empty");
    }
}

public sealed record Relic(string Id, string Name, string Expansion, IReadOnlyList<Stage> Stages);

public sealed record Stage(string Name, int ItemLevel, IReadOnlyDictionary<uint, uint[]> Weapons, IReadOnlyList<RelicTask> Tasks)
{
    public TurnIn? TurnIn { get; init; }

    public string? Tip { get; init; }
}

public sealed record TurnIn(string Text, uint Quest, Spot? At);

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

    // An item that proves this one was already handed in, such as the nodule made from three crystals.
    public uint Alt { get; init; }

    public bool Hq { get; init; }

    public uint[] Jobs { get; init; } = [];

    // The quest that asks for this task.
    public uint Quest { get; init; }

    // Completing this quest makes the task disappear for every later weapon.
    public uint Once { get; init; }

    // The task only exists after this quest, because the first weapon is free.
    public uint After { get; init; }

    // The vendor sells the item only after this quest.
    public uint Unlock { get; init; }

    // Drops need this quest in the journal. Vendors keep selling once it was done.
    public uint During { get; init; }

    // Set when completing this quest is the whole task.
    public uint QuestStep { get; init; }

    public string? Counter { get; init; }

    public bool Manual { get; init; }

    // Progress is lost beyond each multiple of this, such as the 40 points of one mahatma.
    public int Chunk { get; init; }

    // Where the relic has to be for this task to count.
    public WeaponRule Weapon { get; init; }

    public string? WeaponNote { get; init; }

    // Only counts on the job the weapon is for, even when it does not have to be equipped.
    public bool OwnJob { get; init; }

    public bool? Unsync { get; init; }

    [JsonIgnore]
    public bool Equip => this.Weapon == WeaponRule.Equipped;

    public string? Tip { get; init; }

    public IReadOnlyList<Check> Checks { get; init; } = [];

    public IReadOnlyList<Source> Sources { get; init; } = [];

    public bool IsDoneIn(uint duty) => this.Checks.Any(c => c.Duty == duty) || this.Sources.Any(s => s.Duty == duty);
}

public sealed record Check(string Name, uint Duty, uint Book);

public sealed record Source(string Via, string Name)
{
    public uint Currency { get; init; }

    public int Price { get; init; }

    public double Yield { get; init; }

    // The amount differs per run, so the yield is an average.
    public bool Average { get; init; }

    // Sold by a vendor that ignores the quest other vendors ask for.
    public bool Ungated { get; init; }

    public string? Unit { get; init; }

    public Spot? At { get; init; }

    public uint Duty { get; init; }

    public string? Note { get; init; }

    public IReadOnlyList<FateSpot> Fates { get; init; } = [];
}

public sealed record Spot(string Name, string Zone, uint Territory, uint Map, float X, float Y)
{
    public bool HasCoordinates => this.X > 0;
}

public sealed record FateSpot(ushort Id, Spot At);

public sealed record TrialsBook(
    uint Id,
    string Name,
    IReadOnlyList<BookMonster> Monsters,
    IReadOnlyList<BookDungeon> Dungeons,
    IReadOnlyList<FateSpot> Fates,
    IReadOnlyList<BookLeve> Leves);

public sealed record BookMonster(string Name, int Count, Spot At);

public sealed record BookDungeon(string Name, uint Duty);

public sealed record BookLeve(string Name, Spot At);

// A zone without its own aetheryte, and where you leave for it.
public sealed record Gateway(uint Territory, uint From, Spot? At);
