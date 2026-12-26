using Dalamud.Utility;
using Lumina.Excel.Sheets;
using RelicRoute.Core;

namespace RelicRoute;

internal sealed record SourceRow(Source Source, Spot? At, int Index, string Text, string? Hint);

// Without a title there is only one row and nothing to fold.
internal sealed record SourceGroup(string? Title, IReadOnlyList<SourceRow> Rows);

internal sealed record TaskRow(TaskPlan Plan, string Title, string Amount, string? AskedBy, string? Locked, string? Weapon, string? Stored, SourceRow? Best, IReadOnlyList<SourceGroup> Others)
{
    public float Fraction => this.Plan.Need == 0 ? 1 : (float)this.Plan.Have / this.Plan.Need;
}

internal sealed record StageRow(StagePlan Plan, string Title, IReadOnlyList<TaskRow> Open, IReadOnlyList<TaskRow> Done)
{
    public bool HasOpenQuests { get; } = Open.Any(r => r.Plan.Task.QuestStep != 0);
}

internal sealed record PurchaseRow(Purchase Purchase, string Title, string Detail, string Verdict);

internal sealed record WaitRow(string Title, IReadOnlyList<TaskPlan> Tasks);

internal sealed record MonsterRow(BookMonster Monster, string Text);

internal sealed record DungeonRow(BookDungeon Dungeon, string Text);

internal sealed record LeveRow(BookLeve Leve, string Text);

internal sealed record BookPart<T>(string Title, IReadOnlyList<T> Open);

internal sealed record BookRows(string Name, BookPart<MonsterRow> Monsters, BookPart<FateSpot> Fates, BookPart<DungeonRow> Dungeons, BookPart<LeveRow> Leves);

internal sealed record TimeRow(string Pace, string PaceHint, string Fastest, string FastestHint, IReadOnlyList<TotalRow> Waits, string? Runs, string? Uncounted);

internal sealed record TotalRow(uint Currency, string Text);

internal sealed record ItemInfo(string Name, string Description, bool HasRecipe, bool IsKeyItem);

internal sealed record CurrencyRows(uint Currency, string Title, bool NearCap, IReadOnlyList<PurchaseRow> Purchases);

// Everything the window shows as text, built once per refresh so drawing stays free of allocations.
internal sealed class Texts(Tracker tracker, DutyFacts duties, QuestGuide guide)
{
    private const float NearCap = 0.75f;
    private const uint Gil = 1;
    private const int FoldedDuties = 3;
    private static readonly uint[] Currencies = [GameState.Poetics, GameState.Mathematics, GameState.StormSeals, GameState.AlliedSeals, GameState.BicolorGemstones, Gil];

    private readonly Dictionary<uint, string> names = [];
    private readonly Dictionary<uint, uint> icons = [];
    private readonly Dictionary<uint, ItemInfo> items = [];

    public IReadOnlyList<StageRow> Stages { get; private set; } = [];

    public IReadOnlyList<CurrencyRows> BuyAhead { get; private set; } = [];

    public BookRows? Book { get; private set; }

    public IReadOnlyList<WaitRow> Waits { get; private set; } = [];

    public IReadOnlyList<TotalRow> Totals { get; private set; } = [];

    // For the step being worked on: duties and quests that are still closed, and what opens them.
    public IReadOnlyDictionary<uint, QuestHint> ClosedDuties { get; private set; } = new Dictionary<uint, QuestHint>();

    public IReadOnlyDictionary<uint, QuestHint> ClosedQuests { get; private set; } = new Dictionary<uint, QuestHint>();

    public TimeRow? StepTime { get; private set; }

    public TimeRow? RouteTime { get; private set; }

    public string? MissingWeapon { get; private set; }

    public void Rebuild()
    {
        this.MissingWeapon = tracker.NeedsEquip ? $"Equip {this.Info(tracker.CurrentWeapon).Name}" : null;
        this.StepTime = this.DescribeTime(tracker.Plans.Take(1).ToList());
        this.RouteTime = this.DescribeTime(tracker.Plans);
        this.Stages = tracker.Plans.Select(this.Describe).ToList();
        this.BuyAhead = Currencies.Select(this.DescribeCurrency).Where(c => c.Purchases.Count > 0).ToList();
        this.Waits = Planner.DropsToWaitFor(tracker.Plans, tracker.Snapshot)
            .Select(w => new WaitRow($"After you accept {QuestName(w.Quest)}", w.Tasks))
            .ToList();
        this.Book = tracker.OwnBook is { } active ? DescribeBook(active) : null;
        this.Totals = Planner.Totals(tracker.Plans).Select(t => new TotalRow(t.Key, $"{t.Value:N0} {this.Currency(t.Key)}")).ToList();
        this.DescribeClosed(this.Stages.Count > 0 ? this.Stages[0].Open : []);
    }

    private void DescribeClosed(IReadOnlyList<TaskRow> open)
    {
        var duties = open.SelectMany(r => r.Plan.Task.Checks.Except(r.Plan.ChecksDone).Select(c => c.Duty).Append(r.Best?.Source.Duty ?? 0))
            .Concat(this.Book?.Dungeons.Open.Select(d => d.Dungeon.Duty) ?? []);
        this.ClosedDuties = Closed(duties, guide.ForDuty);

        var quests = open.Select(r => r.Plan.Task.QuestStep).ToHashSet();
        this.ClosedQuests = Closed(quests, q => guide.ForQuest(q) is { } hint && !quests.Contains(hint.Next) ? hint : null);
    }

    private static Dictionary<uint, QuestHint> Closed(IEnumerable<uint> ids, Func<uint, QuestHint?> describe) =>
        ids.Where(id => id != 0).Distinct()
            .Select(id => (Id: id, Hint: describe(id)))
            .Where(c => c.Hint is not null)
            .ToDictionary(c => c.Id, c => c.Hint!);

    public uint Icon(uint item)
    {
        if (!this.icons.TryGetValue(item, out var icon))
            this.icons[item] = icon = ItemRow(item == GameState.StormSeals ? GameState.CompanySeals : item)?.Icon ?? KeyItemRow(item)?.Icon ?? 0;
        return icon;
    }

    public ItemInfo Info(uint item)
    {
        if (!this.items.TryGetValue(item, out var info))
        {
            this.items[item] = info = ItemRow(item) is { } row
                ? new ItemInfo(row.Name.ExtractText(), row.Description.ExtractText(), Services.DataManager.GetExcelSheet<RecipeLookup>().HasRow(item), IsKeyItem: false)
                : new ItemInfo(
                    KeyItemRow(item)?.Name.ExtractText() ?? "?",
                    Services.DataManager.GetExcelSheet<EventItemHelp>().GetRowOrDefault(item)?.Description.ExtractText() ?? string.Empty,
                    HasRecipe: false,
                    IsKeyItem: true);
        }

        return info;
    }

    private static Item? ItemRow(uint item) => Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(item);

    private static EventItem? KeyItemRow(uint item) => Services.DataManager.GetExcelSheet<EventItem>().GetRowOrDefault(item);

    private static BookRows DescribeBook(ActiveBook active)
    {
        var book = active.Book;
        return new BookRows(
            book.Name,
            Part("Enemies", book.Monsters.Select((m, i) => new MonsterRow(m, $"{m.Name} {active.Kills[i]} / {m.Count}")), i => active.Kills[i] >= book.Monsters[i].Count),
            Part("FATEs", book.Fates, i => active.FatesDone[i]),
            Part("Dungeons", book.Dungeons.Select(d => new DungeonRow(d, $"{DutyName(d.Duty)}: {d.Name}")), i => active.DungeonsDone[i]),
            Part("Leves", book.Leves.Select(l => new LeveRow(l, l.Company is null ? l.At.Name : $"{l.At.Name}, {l.Company} leve")), i => active.LevesDone[i]));
    }

    private static BookPart<T> Part<T>(string name, IEnumerable<T> rows, Func<int, bool> done)
    {
        var all = rows.ToList();
        var open = all.Where((_, i) => !done(i)).ToList();
        return new BookPart<T>($"{name} {all.Count - open.Count} / {all.Count}", open);
    }

    public static string DutyName(uint duty) =>
        Services.DataManager.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(duty)?.Name.ExtractText().FirstCharToUpper() ?? "?";

    private static string Plural(string unit, int? count) => count == 1 || unit.EndsWith('s') ? unit : $"{unit}s";

    public static string QuestName(uint quest) =>
        new string([.. (Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest)?.Name.ExtractText() ?? string.Empty).Where(c => !char.IsBetween(c, '\ue000', '\uf8ff'))]).Trim();

    private static string Hours(double minutes) => minutes < 60 ? $"{Math.Max(1, minutes):0} min" : $"{minutes / 60:0.#} h";

    private static string Days(double days) => days <= 1 ? "a day" : $"{Math.Ceiling(days):N0} days";

    private TimeRow? DescribeTime(IReadOnlyList<StagePlan> plans)
    {
        if (plans.All(p => p.Ready))
            return null;

        var estimate = new Estimator(duties, tracker.Pace, Tracker.Today).For(plans, tracker.Snapshot.Items);
        var spread = estimate.FastestDays > 0 ? $", over at least {Days(estimate.FastestDays)}" : string.Empty;
        var waits = estimate.Currencies.Select(c => new TotalRow(c.Currency, $"{this.Currency(c.Currency)}: {c.Have:N0} of {c.Need:N0}{(c.Days is { } days ? $", about {Days(days)}" : ", no time known")}")).ToList();
        var farms = duties.Farms.Where(f => estimate.Currencies.Any(c => c.Currency == f.Key)).Select(f => $"{Environment.NewLine}Best duty to repeat for {this.Currency(f.Key)}: {f.Value.Duty}, {f.Value.PerRun} per run.");
        return new TimeRow(
            $"{(estimate.OwnPace ? "At your pace" : "At a normal pace")}: about {Days(estimate.Days)}",
            estimate.OwnPace ? "Based on what you earned and how long you spent in duties over the last two weeks."
                : $"Every daily roulette once a day and {Hours(Estimator.UsualMinutesPerDay)} of other runs. After {Pace.DaysNeeded} days it uses your own pace.",
            $"As fast as possible: about {Hours(estimate.FastestMinutes)} of play{spread}",
            $"The quickest way for every part, one after another without breaks or queues.{string.Concat(farms)}",
            waits,
            waits.Count > 0 && estimate.RunMinutes > 0 ? $"Runs and quests: about {Hours(estimate.RunMinutes)}" : null,
            estimate.Uncounted.Count > 0 ? $"Not counted, because it is luck or something you buy or craft: {string.Join(", ", estimate.Uncounted)}" : null);
    }

    public string Currency(uint item)
    {
        if (!this.names.TryGetValue(item, out var name))
        {
            name = item == GameState.StormSeals
                ? "Company Seals"
                : (ItemRow(item)?.Name.ExtractText() ?? "?").Replace("Allagan Tomestone of ", string.Empty, StringComparison.Ordinal);
            this.names[item] = name;
        }

        return name;
    }

    private StageRow Describe(StagePlan plan)
    {
        var weapon = this.WeaponBefore(plan);
        var rows = plan.Tasks.Select(t => this.Describe(t, weapon)).ToList();
        return new StageRow(plan, $"{plan.Stage.Name}, item level {plan.Stage.ItemLevel}", rows.Where(r => !r.Plan.Done).ToList(), rows.Where(r => r.Plan.Done).ToList());
    }

    // A step is done with the weapon from the step before it.
    private string WeaponBefore(StagePlan plan)
    {
        if (plan.Index == 0)
            return "Weapon";
        var weapon = plan.Index == tracker.Owned + 1 ? tracker.CurrentWeapon : tracker.Relic.Stages[plan.Index - 1].Weapons[tracker.Job][0];
        return this.Info(weapon).Name;
    }

    private TaskRow Describe(TaskPlan plan, string weaponName)
    {
        var weapon = plan.Task.WeaponAdvice(plan.Source, weaponName);
        var sources = plan.Task.Sources.Select((s, i) => new SourceRow(s, plan.Place(s), i, this.Describe(plan, s) + OwnAdvice(plan.Task, s, weapon, weaponName), this.Note(s))).ToList();
        var quest = plan.Task.QuestStep == 0 && plan.Task.Quest != 0 ? $"For {QuestName(plan.Task.Quest)}" : null;
        return new TaskRow(
            plan,
            plan.Task.Name,
            plan.Task.QuestStep != 0 ? string.Empty : $"{plan.Have:N0} / {plan.Need:N0}",
            quest,
            plan is { Done: false, Source: { } best } ? this.DescribeLock(plan.Task, best) : null,
            weapon,
            this.DescribeStored(plan),
            sources.FirstOrDefault(s => s.Index == plan.SourceIndex),
            Fold(sources.Where(s => s.Index != plan.SourceIndex)).ToList());
    }

    private string? DescribeStored(TaskPlan plan)
    {
        var snapshot = tracker.Snapshot;
        return snapshot.Ticks.Contains(plan.Key) ? null
            : snapshot.Stored.GetValueOrDefault(plan.Task.Item).Describe(snapshot.Items.GetValueOrDefault(plan.Task.Item), plan.Need);
    }

    // Some tasks accept dozens of duties that all give the same, so those share one line.
    private static IEnumerable<SourceGroup> Fold(IEnumerable<SourceRow> rows)
    {
        foreach (var same in rows.GroupBy(r => r.Source.Duty == 0 ? $"{r.Index}" : r.Text[r.Source.Name.Length..]).Select(g => g.ToList()))
        {
            if (same.Count >= FoldedDuties)
            {
                // The part after ### keeps the line open when the numbers in it change.
                yield return new SourceGroup($"{same.Count} duties{same[0].Text[same[0].Source.Name.Length..]}###{same[0].Source.Yield}", same.Select(r => r with { Text = r.Source.Name }).ToList());
                continue;
            }

            foreach (var row in same)
                yield return new SourceGroup(null, [row]);
        }
    }

    private static string OwnAdvice(RelicTask task, Source source, string? shown, string weaponName) =>
        task.WeaponAdvice(source, weaponName) is { } advice && shown?.Contains(advice, StringComparison.Ordinal) != true ? $". {advice}" : string.Empty;

    private string? DescribeLock(RelicTask task, Source source)
    {
        var quest = Planner.LockedBy(task, source, tracker.Snapshot);
        if (quest == 0)
            return null;
        var opens = source.Price > 0 ? "Sold" : task.Item == 0 ? "Counts" : "Drops";
        return quest == task.During ? $"{opens} once you accept {QuestName(quest)}" : $"{opens} after you finish {QuestName(quest)}";
    }

    private string Describe(TaskPlan plan, Source source)
    {
        if (source.Trade is { } trade)
            return plan.Done ? source.Name : this.DescribeTrade(plan, source, trade);

        if (source.Price > 0)
        {
            var each = $"{source.Name}: {source.Price:N0} {this.Currency(source.Currency)}";
            if (source.Yield > 1)
                each += $" for {source.Yield:0.#}";
            return plan.Done ? each : $"{each}, {plan.Cost(source):N0} in total";
        }

        if (source.Yield <= 0)
            return source.Name;

        var unit = source.Unit ?? (source.Via is "fates" ? "FATE" : "run");
        var about = source.Average || source.Yield < 1 ? "about " : string.Empty;
        var gives = source.Yield < 1 ? $"{about}{source.Yield:P0} per {unit}" : $"{about}{source.Yield:0.#} per {unit}";
        return plan.Done ? $"{source.Name}: {gives}" : $"{source.Name}: {gives}, {about}{plan.Runs(source):N0} {Plural(unit, plan.Runs(source))} to go";
    }

    private CurrencyRows DescribeCurrency(uint currency)
    {
        var purchases = Planner.BuyAhead(tracker.Plans, tracker.Snapshot, currency);
        var balance = tracker.Snapshot.Items.GetValueOrDefault(currency);
        var cap = ItemRow(currency)?.StackSize ?? 0;
        var showCap = currency != Gil && currency != GameState.StormSeals;
        return new CurrencyRows(
            currency,
            showCap ? $"{this.Currency(currency)}  {balance:N0} / {cap:N0}" : $"{this.Currency(currency)}  {balance:N0}",
            showCap && balance >= cap * NearCap,
            purchases.Select(this.Describe).ToList());
    }

    private PurchaseRow Describe(Purchase purchase)
    {
        var (task, source) = (purchase.Task, purchase.Source);
        var detail = source.Trade is { } trade ? $"{purchase.Stage.Name}. {this.DescribeTrade(task, source, trade)}"
            : $"{purchase.Stage.Name}. {Seller(source)}, {source.Price:N0} each, {task.Cost(source):N0} in total";
        if (this.DescribeLock(task.Task, source) is { } locked)
            detail += $". {locked}";
        else if (task.Task.Item == 0)
            detail += ". Only bought during that step";
        if (this.Note(source) is { } note)
            detail += $". {note}";
        var others = task.Task.Sources.Where(s => s.Price > 0 && s.Currency != purchase.Source.Currency && Currencies.Contains(s.Currency)).DistinctBy(s => s.Currency)
            .Select(s => $"{task.Cost(s):N0} {this.Currency(s.Currency)}").ToList();
        if (others.Count > 0)
            detail += $". Or use {string.Join(" or ", others)} instead";
        return new PurchaseRow(purchase, $"{task.Remaining}x {task.Task.Name}", detail, Verdict(purchase));
    }

    private string? Note(Source source)
    {
        if (tracker.Snapshot.HasRankFor(source))
            return source.Note;
        var rank = $"Your Grand Company rank is too low, this needs {source.Rank!.Name}";
        return source.Note is null ? rank : $"{rank}. {source.Note}";
    }

    private static string Seller(Source source) => source.At is { HasCoordinates: true } at ? $"{source.Name} in {at.Zone}" : source.Name;

    private static string Verdict(Purchase purchase)
    {
        var cost = purchase.Task.Cost(purchase.Source);
        if (cost == 0)
            return "ready to trade";
        if (purchase.Affordable == 0)
            return purchase.Saved == cost ? "saved up" : $"save {cost - purchase.Saved:N0} more";
        if (purchase.Affordable * purchase.Source.Price >= cost)
            return "buy all";
        return purchase.Source.Trade?.Items switch
        {
            null => $"buy {purchase.Affordable}",
            [var only] => $"buy {purchase.Affordable * only.Each} {only.Name}",
            var items => $"buy {purchase.Affordable * items[0].Each} of each",
        };
    }

    private string DescribeTrade(TaskPlan plan, Source source, Trade trade)
    {
        var swap = source.At is { } at && at != trade.At ? $"trade with {at.Name} in {at.Zone}" : null;
        var missing = plan.ToBuy(source);
        if (missing.Count == 0)
            return swap is null ? "You have all you need" : $"You have all you need, {swap}";

        var items = missing.Select(m => plan.Stock.GetValueOrDefault(m.Item.Item) is > 0 and { } owned
            ? $"{m.Count:N0}x {m.Item.Name} (you have {owned:N0})" : $"{m.Count:N0}x {m.Item.Name}");
        var buy = $"Buy {string.Join(" and ", items)} from {trade.From} for {plan.Cost(source):N0} {this.Currency(source.Currency)}";
        return swap is null ? buy : $"{buy}, then {swap}";
    }
}
