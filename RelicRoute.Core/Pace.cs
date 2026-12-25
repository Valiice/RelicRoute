namespace RelicRoute.Core;

public sealed class RunTime
{
    public int Runs { get; set; }

    public double Minutes { get; set; }
}

// What the player really earns and how long their duties take, kept for the last two weeks. Days are DateOnly day numbers.
public sealed class Pace
{
    public const int DaysNeeded = 3;

    private const int Window = 14;
    private const int RunsRemembered = 10;

    public int Since { get; set; }

    public Dictionary<uint, Dictionary<int, int>> Earned { get; set; } = [];

    public Dictionary<int, double> DutyMinutes { get; set; } = [];

    public Dictionary<uint, RunTime> Runs { get; set; } = [];

    public void Earn(uint currency, int amount, int today)
    {
        this.Start(today);
        if (!this.Earned.TryGetValue(currency, out var days))
            this.Earned[currency] = days = [];
        days[today] = days.GetValueOrDefault(today) + amount;
        DropOld(days, today);
    }

    public void Finish(uint duty, double minutes, int today)
    {
        this.Start(today);
        this.DutyMinutes[today] = this.DutyMinutes.GetValueOrDefault(today) + minutes;
        DropOld(this.DutyMinutes, today);

        if (!this.Runs.TryGetValue(duty, out var time))
            this.Runs[duty] = time = new RunTime();
        time.Runs = Math.Min(time.Runs + 1, RunsRemembered);
        time.Minutes += (minutes - time.Minutes) / time.Runs;
    }

    public double? EarnedPerDay(uint currency, int today) =>
        this.Earned.TryGetValue(currency, out var days) ? this.PerDay(days.Where(d => d.Key > today - Window).Sum(d => d.Value), today) : null;

    public double? MinutesPerDay(int today) => this.PerDay(this.DutyMinutes.Where(d => d.Key > today - Window).Sum(d => d.Value), today);

    private static void DropOld<T>(Dictionary<int, T> days, int today)
    {
        foreach (var day in days.Keys.Where(d => d <= today - Window).ToList())
            days.Remove(day);
    }

    private void Start(int today)
    {
        if (this.Since == 0)
            this.Since = today;
    }

    private double? PerDay(double total, int today)
    {
        var days = Math.Min(today - this.Since + 1, Window);
        return this.Since == 0 || days < DaysNeeded || total <= 0 ? null : total / days;
    }
}
