namespace RelicRoute.Core;

public enum DutyKind
{
    Dungeon,
    Trial,
    Raid,
    AllianceRaid,
}

public sealed record Farm(uint Duty, string Name, int PerRun, double PerMinute);

public sealed record DutyFacts(
    IReadOnlyDictionary<uint, DutyKind> Kinds,
    IReadOnlyDictionary<uint, double> RouletteIncome,
    IReadOnlyDictionary<uint, IReadOnlyList<Farm>> FarmsFastestFirst);

public sealed record CurrencyNeed(uint Currency, int Have, int Need, double? PerDay, Farm? Farm)
{
    public double? Days => (this.Need - this.Have) / this.PerDay;

    public int? FarmRuns => this.Farm is { } farm ? (int)Math.Ceiling((this.Need - this.Have) / (double)farm.PerRun) : null;
}

public sealed record Estimate(
    double Days, double RunMinutes, double FastestMinutes, double FastestDays, IReadOnlyList<CurrencyNeed> Currencies, IReadOnlyList<string> Uncounted, bool OwnPace);

public sealed class Estimator(DutyFacts facts, Pace pace, int today, Func<uint, bool> isUnlocked)
{
    public const double UsualMinutesPerDay = 60;

    private const double LoadingMinutes = 1;
    private const double QuestMinutes = 10;
    private const double BookMinutes = 70;
    private const double FateMinutes = 6;
    private const double FieldMinutes = 8;
    private const double RouletteMinutes = 20;
    private const int DaysPerWeek = 7;

    private readonly Dictionary<uint, Farm> farms = facts.FarmsFastestFirst.ToDictionary(f => f.Key, f => f.Value.FirstOrDefault(d => isUnlocked(d.Duty)) ?? f.Value[0]);

    public static double UsualMinutes(DutyKind kind, bool unsynced) => kind switch
    {
        DutyKind.Dungeon => unsynced ? 5 : 18,
        DutyKind.Trial => unsynced ? 2 : 8,
        DutyKind.Raid => unsynced ? 4 : 12,
        _ => unsynced ? 15 : 28,
    };

    public Estimate For(IEnumerable<StagePlan> plans, IReadOnlyDictionary<uint, int> balances)
    {
        Total chosen = new(), fastest = new();
        var uncounted = new List<string>();
        foreach (var task in plans.SelectMany(p => p.Tasks).Where(t => !t.Done))
        {
            var own = this.Of(task, task.Source);
            var quick = task.Task.Sources.Select(s => this.Of(task, s)).OfType<Effort>().Where(this.CanFarm).OrderBy(e => e.Days).ThenBy(this.MinutesOf).FirstOrDefault() ?? own;
            if (own is null)
                uncounted.Add(task.Task.Name);
            else
                chosen.Add(own);
            if (quick is not null)
                fastest.Add(quick);
        }

        var ownMinutes = pace.MinutesPerDay(today);
        var needs = chosen.Costs.Select(c => this.Need(c.Key, balances.GetValueOrDefault(c.Key), c.Value)).Where(n => n.Need > n.Have).ToList();
        var days = needs.Select(n => n.Days ?? 0).Append(chosen.Days).Append(chosen.Minutes / (ownMinutes ?? UsualMinutesPerDay)).Max();
        var farming = fastest.Costs.Sum(c => this.farms.TryGetValue(c.Key, out var farm) ? Math.Max(0, c.Value - balances.GetValueOrDefault(c.Key)) / farm.PerMinute : 0);
        var ownPace = ownMinutes is not null || needs.Any(n => pace.EarnedPerDay(n.Currency, today) is not null);
        return new Estimate(days, chosen.Minutes, fastest.Minutes + farming, fastest.Days, needs, uncounted.Distinct().ToList(), ownPace);
    }

    private CurrencyNeed Need(uint currency, int have, int need)
    {
        var perDay = pace.EarnedPerDay(currency, today) ?? (facts.RouletteIncome.TryGetValue(currency, out var income) ? income : null);
        return new CurrencyNeed(currency, have, need, perDay, this.farms.TryGetValue(currency, out var farm) && isUnlocked(farm.Duty) ? farm : null);
    }

    private bool CanFarm(Effort effort) => effort.Cost == 0 || this.farms.ContainsKey(effort.Currency);

    private double MinutesOf(Effort effort) => effort.Cost == 0 ? effort.Minutes : effort.Cost / this.farms[effort.Currency].PerMinute;

    private Effort? Of(TaskPlan task, Source? source)
    {
        if (task.Task.QuestToFinish != 0)
            return new Effort(QuestMinutes);
        if (task.Task.Checks.Count > 0)
            return new Effort(task.Task.Checks.Except(task.ChecksDone).Sum(c => this.Minutes(task.Task, c)), 0, source?.Currency ?? 0, source is { Price: > 0 } ? task.Cost(source) : 0);
        if (source is { Price: > 0 })
            return new Effort(0, 0, source.Currency, task.Cost(source));
        if (source is null || task.Runs(source) is not { } runs)
            return null;

        return source.Unit switch
        {
            "day" => new Effort(0, runs),
            "week" => new Effort(0, runs * DaysPerWeek),
            null or "FATE" or "10 stones" => new Effort(runs * this.Minutes(task.Task, source)),
            _ => null,
        };
    }

    private double Minutes(RelicTask task, Source source)
    {
        if (source.Duty != 0)
            return this.Minutes(source.Duty, task.Unsync == true);
        return source.Via switch
        {
            "fates" => FateMinutes,
            "duties" => RouletteMinutes,
            _ => FieldMinutes,
        };
    }

    private double Minutes(RelicTask task, Check check) =>
        check.Duty != 0 ? this.Minutes(check.Duty, task.Unsync == true) : check.Book != 0 ? BookMinutes : QuestMinutes;

    private double Minutes(uint duty, bool unsynced) =>
        LoadingMinutes + (pace.Runs.TryGetValue(duty, out var own) ? own.Minutes : UsualMinutes(facts.Kinds.GetValueOrDefault(duty), unsynced));

    private sealed record Effort(double Minutes, double Days = 0, uint Currency = 0, int Cost = 0);

    private sealed class Total
    {
        public double Minutes { get; private set; }

        public double Days { get; private set; }

        public Dictionary<uint, int> Costs { get; } = [];

        public void Add(Effort effort)
        {
            this.Minutes += effort.Minutes;
            this.Days = Math.Max(this.Days, effort.Days);
            if (effort.Cost > 0)
                this.Costs[effort.Currency] = this.Costs.GetValueOrDefault(effort.Currency) + effort.Cost;
        }
    }
}
