using RelicRoute.Core;
using RelicRoute.Game;

namespace RelicRoute.Tracking;

internal static class CounterReader
{
    public const string Phantom = "phantom";
    public const string Density = "density";
    private const string Light = "light";
    private const string MahatmaPoints = "mahatmaPoints";

    private static readonly Dictionary<string, (string Relic, int Stage)> Steps = new()
    {
        [Light] = ("zodiac", 4),
        [MahatmaPoints] = ("zodiac", 6),
        [Density] = ("anima", 5),
    };

    public static string BookRelic => Steps[Light].Relic;

    public static (string Relic, int Stage) StepOf(string counter) => Steps[counter];

    public static void Read(Relic relic, uint job, int owned, Snapshot snapshot, CharacterProgress progress)
    {
        foreach (var task in relic.Stages.SelectMany(s => s.Tasks))
        {
            if (task.Counter is not null)
                snapshot.Counters[task.Counter] = Planner.CounterKeys(relic, job, task).Max(progress.Counters.GetValueOrDefault);
        }

        if (relic.Id == Phantom)
            snapshot.Counters["paste"] = GameState.PasteDelivered();
        if (relic.Id == Steps[Density].Relic && snapshot.Quests.ContainsKey(relic.Stages[Steps[Density].Stage + 1].TurnIn!.Quest) && AnimaGlass.Density is > 0 and { } density)
        {
            snapshot.Counters[Density] = density;
            snapshot.Exact.Add(Density);
        }

        if (relic.Id != Steps[Light].Relic || owned < 0)
            return;

        var value = GameState.WeaponValue(relic.Stages[owned].Weapons[job][0]);
        if (owned == Steps[Light].Stage)
        {
            snapshot.Counters[Light] = value;
        }
        else if (owned == Steps[MahatmaPoints].Stage)
        {
            (snapshot.Counters["mahatma"], snapshot.Counters[MahatmaPoints]) = WeaponProgress.Mahatma(value);
        }
    }
}
