using Dalamud.Utility;
using Lumina.Excel.Sheets;
using RelicRoute.Core;

namespace RelicRoute;

// The game's own rewards per duty and per daily roulette.
internal static class DutyTable
{
    private const uint Trials = 4;
    private const uint Raids = 5;

    private static readonly (uint Roulette, Func<ContentFinderCondition, bool> Has)[] Roulettes =
    [
        (1, d => d.LevelingRoulette), (2, d => d.HighLevelRoulette), (3, d => d.MSQRoulette), (5, d => d.ExpertRoulette),
        (6, d => d.TrialRoulette), (8, d => d.LevelCapRoulette), (15, d => d.AllianceRoulette), (17, d => d.NormalRaidRoulette),
    ];

    public static DutyFacts Load()
    {
        var duties = new List<Duty>();
        foreach (var content in Services.DataManager.GetExcelSheet<InstanceContent>())
        {
            if (content.ContentFinderCondition.ValueNullable is not { RowId: not 0 } duty || duty.Content.RowId != content.RowId)
                continue;
            var kind = duty.AllianceRoulette ? DutyKind.AllianceRaid : duty.ContentType.RowId switch { Trials => DutyKind.Trial, Raids => DutyKind.Raid, _ => DutyKind.Dungeon };
            duties.Add(new Duty(duty, kind, content.FinalBossCurrencyA + content.BossCurrencyA.Sum(c => c), content.FinalBossCurrencyB + content.BossCurrencyB.Sum(c => c), content.WeekRestriction != 0));
        }

        var bonus = Services.DataManager.GetExcelSheet<ContentRoulette>();
        double poetics = 0, uncapped = 0;
        foreach (var (roulette, has) in Roulettes)
        {
            var row = bonus.GetRow(roulette);
            var pool = duties.Where(d => has(d.Row)).ToList();
            poetics += row.RewardTomeA + pool.Select(d => d.Poetics).DefaultIfEmpty().Average();
            uncapped += row.RewardTomeB + pool.Select(d => d.Uncapped).DefaultIfEmpty().Average();
        }

        return new DutyFacts(
            duties.ToDictionary(d => d.Row.RowId, d => d.Kind),
            new Dictionary<uint, double> { [GameState.Poetics] = poetics, [GameState.Mathematics] = uncapped },
            new Dictionary<uint, Farm> { [GameState.Poetics] = Best(duties, d => d.Poetics), [GameState.Mathematics] = Best(duties, d => d.Uncapped) });
    }

    // Main scenario duties pay well, but their cutscenes cannot be skipped.
    private static Farm Best(IEnumerable<Duty> duties, Func<Duty, int> reward) =>
        duties.Where(d => !d.Weekly && !d.Row.MSQRoulette)
            .Select(d => new Farm(d.Row.Name.ExtractText().FirstCharToUpper(), reward(d), reward(d) / Estimator.UsualMinutes(d.Kind, unsynced: false)))
            .MaxBy(f => f.PerMinute)!;

    private sealed record Duty(ContentFinderCondition Row, DutyKind Kind, int Poetics, int Uncapped, bool Weekly);
}
