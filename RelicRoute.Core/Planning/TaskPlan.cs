namespace RelicRoute.Core;

public sealed record TaskPlan(RelicTask Task, string Key, int Need, int Have, IReadOnlyList<Check> ChecksDone, int SourceIndex)
{
    public int Paid { get; init; }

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
