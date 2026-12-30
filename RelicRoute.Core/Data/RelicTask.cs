using System.Text.Json.Serialization;

namespace RelicRoute.Core;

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

    public IReadOnlyList<HandOver> HandOvers { get; init; } = [];

    [JsonIgnore]
    public IEnumerable<uint> AllProofs => this.Proofs.Concat(this.HandOvers.Select(h => h.Proof));

    public uint MeldedInto { get; init; }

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

    public bool PerCharacter { get; init; }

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

    public IReadOnlyList<uint> Wares(Source source) =>
        [.. (source.Trade?.Items ?? []).Select(i => i.Item).Append(this.Item).Where(i => i != 0)];

    public bool IsDoneIn(uint duty) => this.Checks.Any(c => c.Duty == duty) || this.Sources.Any(s => s.Duty == duty);
}

// One of several quests that each take an equal part of the item and give the proof in return.
public sealed record HandOver(uint Quest, uint Proof)
{
    public int DoneAfterStep { get; init; }
}

public sealed record Check(string Name, uint Duty, uint Book)
{
    public int DoneAfterStep { get; init; }

    // Which half byte of the quest's variables turns 1 when this one is done, for checks that share a step.
    public int? HalfByte { get; init; }
}
