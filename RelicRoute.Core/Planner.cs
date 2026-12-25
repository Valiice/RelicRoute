namespace RelicRoute.Core;

public sealed class Snapshot
{
    public Dictionary<uint, int> Items { get; } = [];

    public HashSet<uint> QuestsDone { get; } = [];

    public HashSet<uint> QuestsActive { get; } = [];

    public Dictionary<string, int> Counters { get; } = [];

    public HashSet<string> Ticks { get; } = [];
}

public sealed record TaskPlan(RelicTask Task, string Key, int Need, int Have, IReadOnlyList<Check> ChecksDone, int SourceIndex)
{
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

    public int Cost(Source source) =>
        source.Price * (source.Yield > 0 ? this.Runs(source) ?? 0 : this.Remaining);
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

    public static int OwnedStage(Relic relic, uint job, IReadOnlyDictionary<uint, int> items)
    {
        for (var i = relic.Stages.Count - 1; i >= 0; i--)
        {
            if (relic.Stages[i].Weapons.TryGetValue(job, out var weapons) && weapons.Any(w => items.GetValueOrDefault(w) > 0))
                return i;
        }

        return -1;
    }

    public static string TaskKey(Relic relic, int stage, RelicTask task, uint job) =>
        $"{relic.Id}/{(task.Once != 0 ? 0 : job)}/{stage}/{task.Name}";

    public static string CounterKey(Relic relic, uint job, string counter) => $"{relic.Id}/{job}/{counter}";

    public static string CounterKey(Relic relic, uint job, RelicTask task) => CounterKey(relic, task.Once != 0 ? 0 : job, task.Counter!);

    public static IEnumerable<string> ChecksFinishedIn(uint duty, StagePlan plan, bool onJob, bool wearing) =>
        plan.Tasks
            .Where(t => (onJob || !t.Task.OwnJob) && (wearing || !t.Task.Equip))
            .SelectMany(t => t.Task.Checks.Where(c => c.Duty != 0 && c.Duty == duty).Select(c => CheckKey(t.Key, c)));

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
                var stockable = lockedBy == 0 && task.Task.Item != 0 && source.Yield <= 0;
                var affordable = !stockable ? 0 : Math.Min(task.Remaining, balance / source.Price);
                balance -= affordable * source.Price;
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

        if (snapshot.Ticks.Contains(key))
        {
            have = need;
        }
        else if (task.QuestStep != 0)
        {
            have = snapshot.QuestsDone.Contains(task.QuestStep) ? 1 : 0;
        }
        else if (task.Checks.Count > 0)
        {
            checksDone = task.Checks.Where(c => snapshot.Ticks.Contains(CheckKey(key, c))).ToList();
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
                have = Take(bag, task.Item, need);
                if (have < need && task.Alt != 0 && bag.GetValueOrDefault(task.Alt) > 0)
                    have = need;
            }
        }

        return new TaskPlan(task, key, need, have, checksDone, ChooseSource(task, key, route, choices));
    }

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
