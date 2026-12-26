namespace RelicRoute.Core;

public sealed class Snapshot
{
    // Everything the player has, wherever it is.
    public Dictionary<uint, int> Items { get; } = [];

    // The part of Items that is not in the bags.
    public Dictionary<uint, Stored> Stored { get; } = [];

    public HashSet<uint> QuestsDone { get; } = [];

    public HashSet<uint> QuestsActive { get; } = [];

    public Dictionary<string, int> Counters { get; } = [];

    // Counters the game knows itself, so the player does not have to type them in.
    public HashSet<string> Exact { get; } = [];

    public HashSet<string> Ticks { get; } = [];

    // Quests in the journal for the job this snapshot is about.
    public Dictionary<uint, QuestState> Quests { get; } = [];

    public HashSet<uint> BooksDone { get; } = [];

    public uint ActiveBook { get; set; }

    public int CompanyRank { get; init; }

    public bool HasRankFor(Source source) => source.Rank is null || this.CompanyRank >= source.Rank.Level;
}

public readonly record struct Stored(int Retainers, int Saddlebag)
{
    public int Total => this.Retainers + this.Saddlebag;

    public static Stored operator +(Stored a, Stored b) => new(a.Retainers + b.Retainers, a.Saddlebag + b.Saddlebag);

    // Where to fetch an item from, or null when the bags hold enough.
    public string? Describe(int have, int need)
    {
        if (this.Total == 0 || have - this.Total >= need)
            return null;
        var places = new[] { (this.Retainers, "on your retainers"), (this.Saddlebag, "in your saddlebag") };
        return string.Join(", ", places.Where(p => p.Item1 > 0).Select(p => $"{p.Item1:N0} {p.Item2}"));
    }
}

public sealed record QuestState(int Step, byte[] Variables)
{
    public bool IsPast(int step, int? part = null) =>
        this.Step > step || (part is { } half && this.Step == step && (this.Variables[half / 2] >> (half % 2 * 4) & 0xF) != 0);
}

public sealed record TaskPlan(RelicTask Task, string Key, int Need, int Have, IReadOnlyList<Check> ChecksDone, int SourceIndex)
{
    // Bought but not finished, so it still counts as remaining.
    public int Paid { get; init; }

    // Everything the player has, to see which trade items are still missing.
    public IReadOnlyDictionary<uint, int> Stock { get; init; } = new Dictionary<uint, int>();

    public int Remaining => Math.Max(0, this.Need - this.Have);

    public bool Done => this.Remaining == 0;

    public Source? Source => this.SourceIndex < this.Task.Sources.Count ? this.Task.Sources[this.SourceIndex] : null;

    public int? Runs(Source source)
    {
        if (source.Yield <= 0)
            return null;
        if (this.Task.Chunk == 0)
            return (int)Math.Ceiling(this.Remaining / source.Yield);

        var current = this.Remaining % this.Task.Chunk;
        var whole = this.Remaining / this.Task.Chunk;
        return (int)Math.Ceiling(current / source.Yield) + (whole * (int)Math.Ceiling(this.Task.Chunk / source.Yield));
    }

    public IReadOnlyList<(TradeItem Item, int Count)> ToBuy(Source source) =>
        (source.Trade?.Items ?? [])
            .Select(i => (Item: i, Count: ((this.Runs(source) ?? 0) * i.Each) - this.Stock.GetValueOrDefault(i.Item)))
            .Where(i => i.Count > 0)
            .ToList();

    // Where to go next: the seller while something is missing, then whoever takes the trade.
    public Spot? Place(Source source) => this.ToBuy(source).Count > 0 ? source.Trade!.At : source.At;

    public int Cost(Source source) =>
        source.Trade is not null ? this.ToBuy(source).Sum(i => i.Count * i.Item.Price)
        : source.Price * (source.Yield > 0 ? this.Runs(source) ?? 0 : this.Remaining - this.Paid);
}

public sealed record StagePlan(int Index, Stage Stage, IReadOnlyList<TaskPlan> Tasks)
{
    public bool Ready => this.Tasks.All(t => t.Done);
}

public sealed record Purchase(TaskPlan Task, Stage Stage, Source Source, int Affordable, int Saved, uint LockedBy);

public sealed record Wait(uint Quest, IReadOnlyList<TaskPlan> Tasks);

public static class Planner
{
    public const string AnyRoute = "";

    // The furthest step the game itself knows about, even when the weapon is stored somewhere else.
    public static int ReachedStage(Relic relic, uint job, Snapshot snapshot)
    {
        for (var i = relic.Stages.Count - 1; i >= 0; i--)
        {
            var stage = relic.Stages[i];
            if (stage.Weapons.GetValueOrDefault(job, []).Any(w => snapshot.Items.GetValueOrDefault(w) > 0)
                || stage.Tasks.Any(t => t.Jobs.Contains(job) && snapshot.QuestsDone.Contains(t.Progress)))
                return i;
            if (stage.TurnIn is { } turnIn && snapshot.Quests.ContainsKey(turnIn.Quest))
                return i - 1;
        }

        return -1;
    }

    public static string TaskKey(Relic relic, int stage, RelicTask task, uint job) =>
        $"{relic.Id}/{(task.Once != 0 ? 0 : job)}/{stage}/{task.Name}";

    public static string CounterKey(Relic relic, uint job, string counter) => $"{relic.Id}/{job}/{counter}";

    public static string CounterKey(Relic relic, uint job, RelicTask task) => CounterKey(relic, task.Once != 0 ? 0 : job, task.Counter!);

    // The tick for a finished book, found through the weapon the book was started with.
    public static string? BookKey(IEnumerable<Relic> relics, uint weapon, uint book)
    {
        foreach (var relic in relics)
        {
            for (var i = 1; i < relic.Stages.Count; i++)
            {
                var job = relic.Stages[i - 1].Weapons.FirstOrDefault(w => w.Value.Contains(weapon)).Key;
                foreach (var task in relic.Stages[i].Tasks)
                {
                    if (job != 0 && task.Checks.FirstOrDefault(c => c.Book == book) is { } check)
                        return CheckKey(TaskKey(relic, i, task, job), check);
                }
            }
        }

        return null;
    }

    // Only for duties the game keeps no readable record of. The others come from the quest itself.
    public static IEnumerable<string> ChecksFinishedIn(IEnumerable<Relic> relics, uint duty, uint job, Func<uint, bool> isActive) =>
        from relic in relics
        from stage in relic.Stages.Index()
        from task in stage.Item.Tasks
        where task.Progress == 0 && task.During != 0
        from check in task.Checks
        where check.Duty != 0 && check.Duty == duty && isActive(task.During)
        select CheckKey(TaskKey(relic, stage.Index, task, job), check);

    public static IReadOnlyList<StagePlan> Plan(
        Relic relic, uint job, int owned, Snapshot snapshot, string route, IReadOnlyDictionary<string, string> choices)
    {
        var bag = new Dictionary<uint, int>(snapshot.Items);
        var plans = new List<StagePlan>();
        for (var i = owned + 1; i < relic.Stages.Count; i++)
        {
            var tasks = new List<TaskPlan>();
            foreach (var task in relic.Stages[i].Tasks)
            {
                if (Applies(task, job, snapshot))
                    tasks.Add(PlanTask(relic, i, task, job, snapshot, bag, isNext: i == owned + 1, route, choices));
            }

            plans.Add(new StagePlan(i, relic.Stages[i], tasks));
        }

        return plans;
    }

    public static IReadOnlyDictionary<uint, int> Totals(IEnumerable<StagePlan> plans) =>
        plans.SelectMany(p => p.Tasks)
            .Where(t => t is { Done: false, Source.Currency: not 0 })
            .GroupBy(t => t.Source!.Currency)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Cost(t.Source!)));

    public static IReadOnlyList<Purchase> BuyAhead(IEnumerable<StagePlan> plans, Snapshot snapshot, uint currency)
    {
        var balance = snapshot.Items.GetValueOrDefault(currency);
        var purchases = new List<Purchase>();
        foreach (var plan in plans)
        {
            foreach (var task in plan.Tasks.Where(t => !t.Done))
            {
                var source = task.Task.Sources.FirstOrDefault(s => s.Currency == currency && s.Price > 0);
                if (source is null)
                    continue;

                var lockedBy = LockedBy(task.Task, source, snapshot);
                var stockable = lockedBy == 0 && snapshot.HasRankFor(source) && task.Task.Item != 0 && (source.Trade is null ? source.Yield <= 0 : !source.Trade.OneAtATime);
                var cost = task.Cost(source);
                var affordable = !stockable ? 0 : Math.Min((int)Math.Ceiling(cost / (double)source.Price), balance / source.Price);
                balance -= Math.Min(affordable * source.Price, cost);
                purchases.Add(new Purchase(task, plan.Stage, source, affordable, 0, lockedBy));
            }
        }

        // What is on sale now comes first, so capped currency never sits idle. The rest is saved for what cannot be bought yet.
        for (var i = 0; i < purchases.Count; i++)
        {
            if (purchases[i].Affordable > 0)
                continue;
            var saved = Math.Min(purchases[i].Task.Cost(purchases[i].Source), balance);
            balance -= saved;
            purchases[i] = purchases[i] with { Saved = saved };
        }

        return purchases;
    }

    public static IReadOnlyList<Wait> DropsToWaitFor(IEnumerable<StagePlan> plans, Snapshot snapshot) =>
        plans.SelectMany(p => p.Tasks)
            .Where(t => t is { Done: false, Source.Price: 0 } && LockedBy(t.Task, t.Source, snapshot) != 0)
            .GroupBy(t => t.Task.During)
            .Select(g => new Wait(g.Key, g.ToList()))
            .ToList();

    public static uint LockedBy(RelicTask task, Source source, Snapshot snapshot)
    {
        if (source.Ungated)
            return 0;

        var sold = source.Price > 0;
        if (sold && task.Unlock != 0 && !snapshot.QuestsDone.Contains(task.Unlock))
            return task.Unlock;
        if (task.During == 0 || snapshot.QuestsActive.Contains(task.During) || (sold && snapshot.QuestsDone.Contains(task.During)))
            return 0;
        return task.During;
    }

    private static bool Applies(RelicTask task, uint job, Snapshot snapshot) =>
        (task.Jobs.Length == 0 || task.Jobs.Contains(job))
        && (task.Once == 0 || !snapshot.QuestsDone.Contains(task.Once))
        && (task.After == 0 || snapshot.QuestsDone.Contains(task.After));

    private static TaskPlan PlanTask(
        Relic relic, int stage, RelicTask task, uint job, Snapshot snapshot, Dictionary<uint, int> bag, bool isNext, string route, IReadOnlyDictionary<string, string> choices)
    {
        var key = TaskKey(relic, stage, task, job);
        var need = task.Checks.Count > 0 ? task.Checks.Count : task.Count;
        List<Check> checksDone = [];
        var have = 0;
        var proven = task.Proofs.Length == 0 || !isNext || IsForOtherJob(relic.Stages[stage], snapshot) ? 0 : need * task.Proofs.Count(p => bag.GetValueOrDefault(p) > 0) / task.Proofs.Length;
        var progress = snapshot.Quests.GetValueOrDefault(task.Progress);

        if (snapshot.Ticks.Contains(key) || (task.Past != 0 && progress?.IsPast(task.Past) == true) || (proven > 0 && proven == need))
        {
            have = need;
        }
        else if (task.QuestStep != 0)
        {
            have = snapshot.QuestsDone.Contains(task.QuestStep) ? 1 : 0;
        }
        else if (task.Checks.Count > 0)
        {
            checksDone = task.Checks.Where(c => snapshot.Ticks.Contains(CheckKey(key, c)) || IsSeen(c, progress, snapshot)).ToList();
            have = checksDone.Count;
        }
        else
        {
            // Counters describe the weapon being worked on now, never a later stage of the same relic.
            var counted = isNext && task.Counter is not null ? snapshot.Counters.GetValueOrDefault(task.Counter) : 0;
            if (task.Item == 0)
            {
                have = Math.Min(need, counted);
            }
            else
            {
                need = Math.Max(0, need - counted);
                have = proven + Take(bag, task.Item, Math.Max(0, need - proven));
            }
        }

        var started = have < need && isNext && task.Checks.Except(checksDone).Any(c => c.Book != 0 && c.Book == snapshot.ActiveBook);
        return new TaskPlan(task, key, need, have, checksDone, ChooseSource(task, key, route, choices)) { Paid = started ? 1 : 0, Stock = snapshot.Items };
    }

    // The bags are shared by all jobs, so what is in them may belong to the weapon another job is working on.
    private static bool IsForOtherJob(Stage stage, Snapshot snapshot) =>
        stage.TurnIn is { } turnIn && snapshot.QuestsActive.Contains(turnIn.Quest) && !snapshot.Quests.ContainsKey(turnIn.Quest);

    private static bool IsSeen(Check check, QuestState? progress, Snapshot snapshot) =>
        (check.Past != 0 && progress?.IsPast(check.Past, check.Part) == true) || (check.Book != 0 && snapshot.BooksDone.Contains(check.Book));

    public static string CheckKey(string taskKey, Check check) => $"{taskKey}/{check.Name}";

    private static int Take(Dictionary<uint, int> bag, uint item, int need)
    {
        var taken = Math.Min(need, bag.GetValueOrDefault(item));
        if (taken > 0)
            bag[item] -= taken;
        return taken;
    }

    private static int ChooseSource(RelicTask task, string key, string route, IReadOnlyDictionary<string, string> choices)
    {
        var chosen = choices.TryGetValue(key, out var name) ? IndexOf(task, s => s.Name == name) : -1;
        return Math.Max(0, chosen >= 0 ? chosen : IndexOf(task, s => s.Via == route));
    }

    private static int IndexOf(RelicTask task, Func<Source, bool> matches)
    {
        for (var i = 0; i < task.Sources.Count; i++)
        {
            if (matches(task.Sources[i]))
                return i;
        }

        return -1;
    }
}
