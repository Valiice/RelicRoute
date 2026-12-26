namespace RelicRoute.Core;

public sealed record AetherytePoint(uint Id, string Name, uint Territory, float X, float Y);

public static class TravelMath
{
    private const float WorthTeleporting = 0.5f;

    public static AetherytePoint? Nearest(IEnumerable<AetherytePoint> attuned, uint territory, Spot? target, IReadOnlyList<uint> byFates)
    {
        var inZone = attuned.Where(a => a.Territory == territory).ToList();
        return target is { HasCoordinates: true } && target.Territory == territory
            ? inZone.MinBy(a => Distance(a.X, a.Y, target))
            : byFates.Select(id => inZone.Find(a => a.Id == id)).FirstOrDefault(a => a is not null) ?? inZone.FirstOrDefault();
    }

    public static bool ShouldTeleportWithinZone(float playerX, float playerY, AetherytePoint aetheryte, Spot target) =>
        target.HasCoordinates
        && Distance(aetheryte.X, aetheryte.Y, target) < Distance(playerX, playerY, target) * WorthTeleporting;

    private static float Distance(float x, float y, Spot target) => MathF.Sqrt(((x - target.X) * (x - target.X)) + ((y - target.Y) * (y - target.Y)));
}
