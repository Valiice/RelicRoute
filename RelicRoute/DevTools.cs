using System.Diagnostics;
using Dalamud.Game.Text.SeStringHandling;
using RelicRoute.Core;
using RelicRoute.Windows;

namespace RelicRoute;

// State and test actions for DevBridge, only reachable in dev builds.
internal sealed class DevTools(
    RelicData data,
    Configuration config,
    Tracker tracker,
    FateWatch fateWatch,
    Travel travel,
    Texts texts,
    MainWindow mainWindow,
    ChangelogWindow changelogWindow,
    IReadOnlyList<Release> releases)
{
    public object ReadState() => new
    {
        windowOpen = mainWindow.IsOpen,
        relic = tracker.Relic.Id,
        job = tracker.Job,
        owned = tracker.Owned,
        needsEquip = tracker.NeedsEquip,
        refreshMs = this.TimeRefresh(),
        lifestreamBusy = travel.IsBusy(),
        sonar = $"{tracker.Sonar.State} {string.Join(", ", tracker.Sonar.Missing)}",
        watching = fateWatch.Watching,
        fatesHere = fateWatch.Here.Select(f => $"{f.Name} {f.At.X:0.0} {f.At.Y:0.0}"),
        stages = texts.Stages.Select(s => new { s.Title, open = s.Open.Select(t => $"{t.Title} {t.Amount} | {t.Best?.Text}"), done = s.Done.Select(t => t.Title) }),
        buyAhead = texts.BuyAhead.Select(c => new { c.Title, items = c.Purchases.Select(p => $"{p.Title} | {p.Detail} | {p.Verdict}") }),
        waits = texts.Waits.Select(w => $"{w.Title}: {string.Join(", ", w.Tasks.Select(t => t.Task.Name))}"),
        weapons = texts.Stages.SelectMany(s => s.Open).Where(t => t.Weapon is not null).Select(t => $"{t.Title}: {t.Weapon}"),
        time = new[] { texts.StepTime, texts.RouteTime }.OfType<TimeRow>().Select(t => $"{t.Pace} | {t.Fastest} | {t.FastestHint} | {string.Join("; ", t.Waits.Select(w => w.Text))} | {t.Runs} | {t.Uncounted}"),
        totals = texts.Totals.Select(t => t.Text),
    };

    public Dictionary<string, Action> Actions()
    {
        var actions = new Dictionary<string, Action>
        {
            ["open"] = () => mainWindow.IsOpen = true,
            ["close"] = () => mainWindow.IsOpen = false,
            ["collapse"] = mainWindow.ToggleCollapsed,
            ["changelog"] = () => changelogWindow.Show(releases),
            ["close-changelog"] = () => changelogWindow.IsOpen = false,
            ["discord-reset"] = () => config.DiscordNoticeDismissed = false,
            ["trace-on"] = () => Diagnostics.Enabled = true,
            ["trace-off"] = () => Diagnostics.Enabled = false,
            ["gain-light"] = () => tracker.SimulateGain(4652),
            ["relay"] = () => PrintRelay(data.Books[0].Fates[1].At),
            ["relay-away"] = () => PrintRelay(data.Books[0].Fates[1].At, "Shiva"),
            ["describe-all"] = () =>
            {
                foreach (var spot in data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks.SelectMany(t => t.Sources).SelectMany(x => x.Fates.Select(f => f.At).Append(x.At)).Append(s.TurnIn?.At)).OfType<Spot>()
                             .Concat(data.Books.SelectMany(b => b.Fates.Select(f => f.At).Concat(b.Monsters.Select(m => m.At)).Concat(b.Leves.Select(l => l.At)))).DistinctBy(s => (s.Name, s.Territory, s.X)))
                    Diagnostics.Event($"spot {spot.Name} | {spot.Zone} | {travel.Describe(spot).ReplaceLineEndings(" / ")}");
            },
            ["watch"] = () => tracker.ToggleFate(data.Books[0].Fates[1].Id),
            ["announce"] = () => fateWatch.Announce(data.Books[0].Fates[1].Id, "Make It Rain", data.Books[0].Fates[1].At, "test"),
        };
        for (var i = -1; i < 8; i++)
        {
            var stage = i;
            actions[$"own-{i}"] = () => tracker.SetOwned(stage);
        }

        foreach (var view in Enum.GetValues<View>())
            actions[$"view-{view}"] = () => mainWindow.View = view;
        foreach (var relic in data.Relics)
        {
            foreach (var job in relic.Stages[0].Weapons.Keys)
                actions[$"select-{relic.Id}-{job}"] = () => tracker.Select(relic.Id, job);
        }

        foreach (var spot in data.Books.SelectMany(b => b.Fates).Select(f => f.At).Concat(data.Quartermasters).Concat(data.Gateways.Select(g => g.At).OfType<Spot>()))
            actions[$"describe-{spot.Name}"] = () => Diagnostics.Event(travel.Describe(spot));
        return actions;
    }

    private double TimeRefresh()
    {
        var start = Stopwatch.GetTimestamp();
        tracker.Refresh();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static void PrintRelay(Spot spot, string? world = null) =>
        Services.ChatGui.Print(new SeStringBuilder().AddText($"FATE: {spot.Name} ").Append(SeString.CreateMapLink(spot.Territory, spot.Map, spot.X, spot.Y)).AddText($" <{world ?? Services.PlayerState.CurrentWorld.Value.Name.ExtractText()}>").Build());
}
