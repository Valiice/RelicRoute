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

public sealed record Gateway(uint Territory, uint From, Spot? At);
