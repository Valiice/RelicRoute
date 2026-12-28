namespace RelicRoute.Core;

public sealed record Spot(string Name, string Zone, uint Territory, uint Map, float X, float Y)
{
    public bool HasCoordinates => this.X > 0;
}

public sealed record FateSpot(ushort Id, Spot At)
{
    public FateSpot? StartsAfter { get; init; }

    public string? Tip { get; init; }
}
