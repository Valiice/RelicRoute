using Lumina.Excel.Sheets;
using RelicRoute.Core;

namespace RelicRoute;

internal sealed record SourceRow(Source Source, int Index, string Text, string? Hint);

internal sealed record TaskRow(TaskPlan Plan, string Title, string Amount, string? AskedBy, string? Locked, string? Weapon, SourceRow? Best, IReadOnlyList<SourceRow> Others)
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

internal sealed record TimeRow(string Pace, string PaceHint, string Fastest, string FastestHint, IReadOnlyList<TotalRow> Waits, string? Runs, string? Uncounted);

internal sealed record TotalRow(uint Currency, string Text);

internal sealed record ItemInfo(string Name, string Description, bool HasRecipe);

internal sealed record CurrencyRows(uint Currency, string Title, bool NearCap, IReadOnlyList<PurchaseRow> Purchases);

// Everything the window shows as text, built once per refresh so drawing stays free of allocations.
internal sealed class Texts(Tracker tracker)
{
    private const float NearCap = 0.75f;
    private const uint Gil = 1;
    private static readonly uint[] Currencies = [GameState.Poetics, GameState.Mathematics, GameState.StormSeals, GameState.AlliedSeals, GameState.BicolorGemstones, Gil];

    private readonly Lazy<DutyFacts> duties = new(DutyTable.Load);
    private readonly Dictionary<uint, string> names = [];
    private readonly Dictionary<uint, uint> icons = [];
    private readonly Dictionary<uint, ItemInfo> items = [];

    public IReadOnlyList<StageRow> Stages { get; private set; } = [];

    public IReadOnlyList<CurrencyRows> BuyAhead { get; private set; } = [];

    public IReadOnlyList<MonsterRow> Monsters { get; private set; } = [];

    public IReadOnlyList<WaitRow> Waits { get; private set; } = [];

    public IReadOnlyList<TotalRow> Totals { get; private set; } = [];

    public TimeRow? StepTime { get; private set; }

    public TimeRow? RouteTime { get; private set; }

    public void Rebuild()
    {
        this.StepTime = this.DescribeTime(tracker.Plans.Take(1).ToList());
        this.RouteTime = this.DescribeTime(tracker.Plans);
        this.Stages = tracker.Plans.Select(this.Describe).ToList();
        this.BuyAhead = Currencies.Select(this.DescribeCurrency).Where(c => c.Purchases.Count > 0).ToList();
        this.Waits = Planner.DropsToWaitFor(tracker.Plans, tracker.Snapshot)
            .Select(w => new WaitRow($"After you accept {QuestName(w.Quest)}", w.Tasks))
            .ToList();
        this.Monsters = tracker.Book is { } active ? DescribeMonsters(active) : [];
        this.Totals = Planner.Totals(tracker.Plans).Select(t => new TotalRow(t.Key, $"{t.Value:N0} {this.Currency(t.Key)}")).ToList();
    }

    public uint Icon(uint item)
    {
        if (!this.icons.TryGetValue(item, out var icon))
            this.icons[item] = icon = ItemRow(item == GameState.StormSeals ? GameState.CompanySeals : item)?.Icon ?? 0;
        return icon;
    }

    public ItemInfo Info(uint item)
    {
        if (!this.items.TryGetValue(item, out var info))
        {
            var row = ItemRow(item);
            this.items[item] = info = new ItemInfo(
                row?.Name.ExtractText() ?? "?",
                row?.Description.ExtractText() ?? string.Empty,
                Services.DataManager.GetExcelSheet<RecipeLookup>().HasRow(item));
        }

        return info;
    }

    private static Item? ItemRow(uint item) => Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(item);

    private static List<MonsterRow> DescribeMonsters(ActiveBook active) =>
        active.Book.Monsters
            .Select((m, i) => (Monster: m, Kills: active.Kills[i]))
            .Where(m => m.Kills < m.Monster.Count)
            .Select(m => new MonsterRow(m.Monster, $"{m.Monster.Name} {m.Kills} / {m.Monster.Count}"))
            .ToList();

    private static string Plural(string unit, int? count) => count == 1 || unit.EndsWith('s') ? unit : $"{unit}s";

    private static string QuestName(uint quest) =>
        new string([.. (Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest)?.Name.ExtractText() ?? string.Empty).Where(c => !char.IsBetween(c, '\ue000', '\uf8ff'))]).Trim();

    private static string Hours(double minutes) => minutes < 60 ? $"{Math.Max(1, minutes):0} min" : $"{minutes / 60:0.#} h";

    private static string Days(double days) => days <= 1 ? "a day" : $"{Math.Ceiling(days):N0} days";

    private TimeRow? DescribeTime(IReadOnlyList<StagePlan> plans)
    {
        if (plans.All(p => p.Ready))
            return null;

        var estimate = new Estimator(this.duties.Value, tracker.Pace, Tracker.Today).For(plans, tracker.Snapshot.Items);
        var spread = estimate.FastestDays > 0 ? $", over at least {Days(estimate.FastestDays)}" : string.Empty;
        var waits = estimate.Currencies.Select(c => new TotalRow(c.Currency, $"{this.Currency(c.Currency)}: {c.Have:N0} of {c.Need:N0}{(c.Days is { } days ? $", about {Days(days)}" : ", no time known")}")).ToList();
        var farms = this.duties.Value.Farms.Where(f => estimate.Currencies.Any(c => c.Currency == f.Key)).Select(f => $"{Environment.NewLine}Best duty to repeat for {this.Currency(f.Key)}: {f.Value.Duty}, {f.Value.PerRun} per run.");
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
        var rows = plan.Tasks.Select(this.Describe).ToList();
        return new StageRow(plan, $"{plan.Stage.Name}, item level {plan.Stage.ItemLevel}", rows.Where(r => !r.Plan.Done).ToList(), rows.Where(r => r.Plan.Done).ToList());
    }

    private TaskRow Describe(TaskPlan plan)
    {
        var sources = plan.Task.Sources.Select((s, i) => new SourceRow(s, i, this.Describe(plan, s), s.Note)).ToList();
        var quest = plan.Task.QuestStep == 0 && plan.Task.Quest != 0 ? $"For {QuestName(plan.Task.Quest)}" : null;
        return new TaskRow(
            plan,
            plan.Task.Name,
            plan.Task.QuestStep != 0 ? string.Empty : $"{plan.Have:N0} / {plan.Need:N0}",
            quest,
            plan is { Done: false, Source: { } best } ? this.DescribeLock(plan.Task, best) : null,
            DescribeWeapon(plan.Task),
            sources.FirstOrDefault(s => s.Index == plan.SourceIndex),
            sources.Where(s => s.Index != plan.SourceIndex).ToList());
    }

    private static string? DescribeWeapon(RelicTask task)
    {
        var rule = task.Weapon switch
        {
            WeaponRule.Equipped => $"Weapon equipped {task.WeaponNote ?? "when the last boss dies"}.",
            WeaponRule.Bags => $"Weapon can stay in your bags{(task.WeaponNote is null ? string.Empty : $", {task.WeaponNote}")}.",
            WeaponRule.NotNeeded => $"Weapon not needed, {task.WeaponNote ?? "any job works"}.",
            _ => null,
        };
        return task.Unsync switch
        {
            true => $"{rule} Unsynced is fine.",
            false => $"{rule} Synced only.",
            null => rule,
        };
    }

    private string? DescribeLock(RelicTask task, Source source)
    {
        var quest = Planner.LockedBy(task, source, tracker.Snapshot);
        if (quest == 0)
            return null;
        var opens = source.Price > 0 ? "Sold" : "Drops";
        return quest == task.During ? $"{opens} once you accept {QuestName(quest)}" : $"{opens} after you finish {QuestName(quest)}";
    }

    private string Describe(TaskPlan plan, Source source)
    {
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
        var remaining = purchase.Task.Remaining;
        var cost = purchase.Task.Cost(purchase.Source);
        var verdict = purchase.Affordable == 0 ? (purchase.Saved == cost ? "saved up" : $"save {cost - purchase.Saved:N0} more")
            : purchase.Affordable == remaining ? "buy all" : $"buy {purchase.Affordable}";
        var detail = $"{purchase.Stage.Name}, {purchase.Source.Price:N0} each, {cost:N0} in total";
        if (this.DescribeLock(purchase.Task.Task, purchase.Source) is { } locked)
            detail += $". {locked}";
        else if (purchase.Task.Task.Item == 0)
            detail += ". Only bought during that step";
        return new PurchaseRow(purchase, $"{remaining}x {purchase.Task.Task.Name}", detail, verdict);
    }
}
