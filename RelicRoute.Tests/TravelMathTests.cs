using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class TravelMathTests
{
    private static readonly AetherytePoint[] Points =
    [
        new(1, "West", 10, 5, 5),
        new(2, "East", 10, 30, 30),
        new(3, "Elsewhere", 11, 28, 28),
    ];

    private static readonly Spot Target = new("Fate", "Zone", 10, 1, 28, 28);

    [Fact]
    public void PicksTheNearestAetheryteOfTheZone() => Assert.Equal(2u, TravelMath.Nearest(Points, 10, Target, [])!.Id);

    [Fact]
    public void ZoneWithoutCoordinatesStillFindsAnAetheryte() =>
        Assert.Equal(3u, TravelMath.Nearest(Points, 11, new Spot("Zone", "Zone", 11, 1, 0, 0), [])!.Id);

    [Theory]
    [InlineData(2u, 2u, 1u)]
    [InlineData(1u, 9u, 1u)]
    public void WithoutCoordinatesTheBestUnlockedAetheryteForFatesIsUsed(uint expected, params uint[] byFates) =>
        Assert.Equal(expected, TravelMath.Nearest(Points, 10, new Spot("Zone", "Zone", 10, 1, 0, 0), byFates)!.Id);

    [Fact]
    public void ZoneWithoutAetheryteFindsNothing() => Assert.Null(TravelMath.Nearest(Points, 12, Target, []));

    [Theory]
    [InlineData(5, 5, true)]
    [InlineData(26, 26, false)]
    public void TeleportsInsideTheZoneOnlyWhenItSavesTheWalk(float x, float y, bool expected) =>
        Assert.Equal(expected, TravelMath.ShouldTeleportWithinZone(x, y, Points[1], Target));
}
