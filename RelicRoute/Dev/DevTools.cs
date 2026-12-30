using System.Diagnostics;
using Dalamud.Game;
using Dalamud.Game.Text.SeStringHandling;
using ENpcResident = Lumina.Excel.Sheets.ENpcResident;
using Fate = Lumina.Excel.Sheets.Fate;
using RelicRoute.Core;
using RelicRoute.Fates;
using RelicRoute.Game;
using RelicRoute.Navigation;
using RelicRoute.Tracking;
using RelicRoute.Windows;

namespace RelicRoute.Dev;

internal sealed class DevTools(
    RelicData data,
    Configuration config,
    Tracker tracker,
    FateWatch fateWatch,
    Travel travel,
    Texts texts,
    MainWindow mainWindow,
    ChangelogWindow changelogWindow,
    IReadOnlyList<Release> releases,
    QuestGuide guide,
    SellerGuide sellerGuide)
{
    public object ReadState() => new
    {
        windowOpen = mainWindow.IsOpen,
        relic = tracker.Relic.Id,
        job = tracker.Job,
        owned = tracker.Owned,
        held = tracker.Held,
        density = AnimaGlass.Density,
        quests = tracker.Snapshot.Quests.Select(q => $"{q.Key} step {q.Value.Step} {Convert.ToHexString(q.Value.Variables)}"),
        needsEquip = tracker.NeedsEquip,
        missingWeapon = texts.MissingWeapon,
        equippable = tracker.EquippableWeapons,
        refreshMs = this.TimeRefresh(),
        lifestreamBusy = travel.IsBusy(),
        sonar = $"{tracker.Sonar.State} {string.Join(", ", tracker.Sonar.Missing)}",
        watching = fateWatch.Watching,
        fatesHere = fateWatch.Here.Select(f => $"{f.Name} {f.At.X:0.0} {f.At.Y:0.0}"),
        stages = texts.Stages.Select(s => new { s.Title, open = s.Open.Select(t => $"{t.Title} {t.Amount} | {t.Best?.Text}"), done = s.Done.Select(t => t.Title) }),
        byQuest = texts.Stages.SelectMany(s => s.ByQuest.Select(q => $"{s.Plan.Stage.Name}: {q.Title}: {string.Join(", ", q.Rows.Select(r => r.Title))}")),
        stored = tracker.Snapshot.Stored.Where(s => s.Value.Total > 0).Select(s => $"{ItemTable.Info(s.Key).Name}: {s.Value.Retainers} retainers, {s.Value.Saddlebag} saddlebag, {tracker.Snapshot.Items[s.Key]} in total"),
        otherWays = texts.Stages.SelectMany(s => s.Open).SelectMany(t => t.Others.Select(g => $"{t.Title}: {g.Title ?? g.Rows[0].Text}")),
        buyAhead = texts.BuyAhead.Select(c => new { c.Title, items = c.Purchases.Select(p => $"{p.Title} | {p.Detail} | {p.Verdict}") }),
        closed = texts.ClosedDuties.Select(d => $"{GameNames.DutyName(d.Key)}: {d.Value.Text}"),
        questTitle = $"{texts.Quests?.Title} | {texts.Quests?.Take}",
        questRows = texts.Quests?.Quests.Select(q => $"{q.Text} | {q.At?.X:0.0}, {q.At?.Y:0.0} | {q.Hint?.Text}"),
        turnIn = $"{texts.HandIn?.Text} | {texts.HandIn?.At?.Name} {texts.HandIn?.At?.Zone}",
        lockedDuties = data.Unlocks.Keys.Select(d => (d, guide.ForDuty(d))).Where(d => d.Item2 is not null).Select(d => $"{GameNames.DutyName(d.d)}: {d.Item2!.Text}"),
        waits = texts.Waits.Select(w => $"{w.Title}: {string.Join(", ", w.Tasks.Select(t => t.Task.Name))}"),
        weapons = texts.Stages.SelectMany(s => s.Open).Where(t => t.Weapon is not null).Select(t => $"{t.Title}: {t.Weapon}"),
        time = new[] { texts.StepTime, texts.RouteTime }.OfType<TimeRow>().Select(t => $"{t.Pace} | {t.Fastest} | {t.FastestHint} | {string.Join("; ", t.Waits.Select(w => $"{w.Text} / {w.Tip}"))} | {t.Runs} | {t.Uncounted}"),
        totals = texts.Totals.Select(t => t.Text),
        gaps = this.FindGaps(),
    };

    private List<string> FindGaps()
    {
        var gaps = new List<string>();
        var tasks = data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).ToList();
        foreach (var task in tasks.Where(t => t.Item != 0))
        {
            var info = ItemTable.Info(task.Item);
            if (!info.Name.Equals(task.Name, StringComparison.OrdinalIgnoreCase) || ItemTable.Icon(task.Item) == 0)
                gaps.Add($"item {task.Item}: {task.Name} is shown as {info.Name}, icon {ItemTable.Icon(task.Item)}");
        }

        gaps.AddRange(tasks.SelectMany(t => t.Sources).Select(s => s.Currency).Where(c => c != 0).Distinct()
            .Where(c => ItemTable.Currency(c) is "?" or "" || ItemTable.Icon(c) == 0).Select(c => $"currency {c}"));
        gaps.AddRange(tasks.SelectMany(t => t.Sources.Select(s => s.Duty).Concat(t.Checks.Select(c => c.Duty))).Concat(data.Books.SelectMany(b => b.Dungeons).Select(d => d.Duty))
            .Where(d => d != 0).Distinct().Where(d => GameNames.DutyName(d) is "?" or "").Select(d => $"duty {d}"));
        gaps.AddRange(tasks.SelectMany(t => new[] { t.Quest, t.OnlyBeforeQuest, t.OnlyAfterQuest, t.SoldAfterQuest, t.DropsDuringQuest, t.QuestToFinish }).Where(q => q != 0).Distinct()
            .Where(q => GameNames.QuestName(q).Length == 0).Select(q => $"quest {q}"));
        var names = Services.DataManager.GetExcelSheet<Fate>();
        gaps.AddRange(data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Weapons.Values).SelectMany(w => w).Where(w => ItemTable.Icon(w) == 0).Select(w => $"weapon {w}"));
        gaps.AddRange(data.Unlocks.Where(u => GameNames.QuestName(u.Value).Length == 0 || QuestGuide.StartOf(u.Value) is null).Select(u => $"unlock {GameNames.DutyName(u.Key)}: quest {u.Value} {GameNames.QuestName(u.Value)}"));
        gaps.AddRange(data.Fates.Where(f => names.GetRowOrDefault(f.Id)?.Name.ExtractText() != f.At.Name).Select(f => $"fate {f.Id} {f.At.Name}"));
        return gaps;
    }

    public Dictionary<string, Action> Actions()
    {
        var actions = new Dictionary<string, Action>
        {
            ["open"] = () => mainWindow.IsOpen = true,
            ["close"] = () => mainWindow.IsOpen = false,
            ["collapse"] = mainWindow.ToggleCollapsed,
            ["settings"] = mainWindow.ToggleSettings,
            ["changelog"] = () => changelogWindow.Show(releases),
            ["close-changelog"] = () => changelogWindow.IsOpen = false,
            ["discord-reset"] = () => config.DiscordNoticeDismissed = false,
            ["trace-on"] = () => Diagnostics.Enabled = true,
            ["trace-off"] = () => Diagnostics.Enabled = false,
            ["gain-sample"] = () =>
            {
                var density = data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).First(t => t.Counter == "density");
                GainMessage.Print(new TaskPlan(density, string.Empty, density.Count, 580, [], 0), 16);
                GainMessage.Print(new TaskPlan(density, string.Empty, density.Count, density.Count, [], 0), 16);
            },
            ["gain-light"] = () => tracker.SimulateGain(4652),
            ["relay"] = () => PrintRelay(data.Books[0].Fates[1].At),
            ["relay-away"] = () => PrintRelay(data.Books[0].Fates[1].At, "Shiva"),
            ["describe-all"] = () =>
            {
                foreach (var spot in data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks.SelectMany(t => t.Sources).SelectMany(x => x.Fates.Select(f => f.At).Append(x.At)).Append(s.TurnIn?.At).Append(s.TurnIn?.First?.At).Concat(s.TurnIn?.Talks?.Select(t => t.At) ?? [])).OfType<Spot>()
                             .Concat(data.Books.SelectMany(b => b.Fates.SelectMany(f => new[] { f.At, f.StartsAfter?.At }).OfType<Spot>().Concat(b.Monsters.Select(m => m.At)).Concat(b.Leves.Select(l => l.At)))).DistinctBy(s => (s.Name, s.Territory, s.X)))
                    Diagnostics.Event($"spot {spot.Name} | {spot.Zone} | {travel.Describe(spot).ReplaceLineEndings(" / ")}");
            },
            ["sellers"] = this.TraceSellers,
            ["equip"] = tracker.EquipWeapons,
            ["watch"] = () => tracker.ToggleFate(data.Books[0].Fates[1].Id),
            ["announce"] = () => fateWatch.Announce(data.Books[0].Fates[1].Id, "Make It Rain", data.Books[0].Fates[1].At, "test"),
        };
        for (var i = -1; i < 8; i++)
        {
            var stage = i;
            actions[$"own-{i}"] = () => tracker.SetOwned(stage);
        }

        foreach (var duty in data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Checks).Select(c => c.Duty).Where(d => d != 0).Distinct())
            actions[$"duty-{duty}"] = () => tracker.SimulateDuty(duty);
        foreach (var turnIn in data.Relics.SelectMany(r => r.Stages).Select(s => s.TurnIn).OfType<TurnIn>())
        {
            foreach (var talk in turnIn.Talks ?? [])
                actions[$"talk-{turnIn.Quest}-{talk.Step}"] = () =>
                {
                    tracker.Snapshot.Quests[turnIn.Quest] = new QuestState(talk.Step, new byte[6]);
                    texts.Rebuild();
                };
        }

        actions["book-off"] = () => tracker.PreviewBook = null;
        foreach (var book in data.Books)
        {
            actions[$"book-{book.Id}"] = () => tracker.PreviewBook = new ActiveBook(book, 0, new int[book.Monsters.Count], new bool[3], new bool[3], new bool[3]);
            actions[$"book-done-{book.Id}"] = () => tracker.PreviewBook = new ActiveBook(book, 7826, [.. book.Monsters.Select(m => m.Count)], [true, true, true], [true, true, true], [true, true, true]);
            actions[$"book-half-{book.Id}"] = () => tracker.PreviewBook = new ActiveBook(book, 0, [.. book.Monsters.Select(m => m.Count)], [true, false, true], [true, false, false], [true, true, true]);
        }

        foreach (var (task, source) in this.Bought())
            actions[$"seller-{source.At!.Name}-{task.Item}"] = () => sellerGuide.Follow([source.Trade?.At ?? source.At], task.Wares(source));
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

    private IEnumerable<(RelicTask Task, Source Source)> Bought() =>
        data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Sources.Where(s => s is { At: not null } && (s.Price > 0 || s.Trade is not null)).Select(s => (t, s)));

    private void TraceSellers()
    {
        var names = Services.DataManager.GetExcelSheet<ENpcResident>(ClientLanguage.English).ToLookup(n => n.Singular.ExtractText(), n => n.RowId, StringComparer.OrdinalIgnoreCase);
        foreach (var (task, source) in this.Bought())
        {
            foreach (var spot in new[] { source.Trade?.At, source.At }.OfType<Spot>().Distinct())
            {
                var menus = names[spot.Name].SelectMany(n => ShopTable.MenusTo(n, task.Wares(source))).Distinct();
                Diagnostics.Event($"seller {spot.Name} | {spot.Zone} | {task.Name} {task.Item} | {names[spot.Name].Count()} npcs | {string.Join(" > ", menus)}");
            }
        }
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
