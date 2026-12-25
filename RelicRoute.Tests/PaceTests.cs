using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class PaceTests
{
    private const uint Poetics = 28;
    private const uint Gil = 1;
    private const uint Dungeon = 100;
    private const int Today = 1000;

    private static readonly DutyFacts Facts = new(
        new Dictionary<uint, DutyKind> { [Dungeon] = DutyKind.Dungeon },
        new Dictionary<uint, double> { [Poetics] = 500 },
        new Dictionary<uint, Farm> { [Poetics] = new("Farm", 100, 5) });

    private static readonly Source Vendor = new("tomestones", "Vendor") { Currency = Poetics, Price = 100 };
    private static readonly Source Run = new("duties", "Dungeon") { Duty = Dungeon, Yield = 10 };

    private static Estimate Estimate(Pace pace, int balance, int count, params Source[] sources)
    {
        var task = new TaskPlan(new RelicTask("Thing") { Count = count, Sources = sources }, "key", count, 0, [], 0);
        var stage = new Stage("Stage", 1, new Dictionary<uint, uint[]>(), []);
        return new Estimator(Facts, pace, Today).For([new StagePlan(0, stage, [task])], new Dictionary<uint, int> { [Poetics] = balance });
    }

    [Fact]
    public void PaceNeedsAFewDaysFirst()
    {
        var pace = new Pace();
        pace.Earn(Poetics, 300, Today);

        Assert.Null(pace.EarnedPerDay(Poetics, Today + 1));
        Assert.Equal(100, pace.EarnedPerDay(Poetics, Today + 2));
    }

    [Fact]
    public void PaceForgetsOldDays()
    {
        var pace = new Pace();
        pace.Earn(Poetics, 1400, Today);

        Assert.Equal(100, pace.EarnedPerDay(Poetics, Today + 13));
        Assert.Null(pace.EarnedPerDay(Poetics, Today + 14));
    }

    [Fact]
    public void RunTimeIsAnAverage()
    {
        var pace = new Pace();
        pace.Finish(Dungeon, 10, Today);
        pace.Finish(Dungeon, 20, Today);

        Assert.Equal(15, pace.Runs[Dungeon].Minutes);
    }

    [Fact]
    public void WhatYouHaveShortensTheWait()
    {
        var estimate = Estimate(new Pace(), balance: 500, count: 15, Vendor);

        Assert.Equal(2, estimate.Days);
        Assert.Equal(200, estimate.FastestMinutes);
        Assert.False(estimate.OwnPace);
        Assert.Equal(0, Estimate(new Pace(), balance: 1500, count: 15, Vendor).Days);
    }

    [Fact]
    public void OwnPaceReplacesTheRoulettes()
    {
        var pace = new Pace();
        pace.Earn(Poetics, 1000, Today - 9);

        var estimate = Estimate(pace, balance: 0, count: 15, Vendor);

        Assert.Equal(15, estimate.Days);
        Assert.True(estimate.OwnPace);
    }

    [Fact]
    public void FastestTakesTheQuickestSource()
    {
        var slow = new Source("fates", "FATEs") { Yield = 1 };

        var estimate = Estimate(new Pace(), balance: 0, count: 10, slow, Run);

        Assert.Equal(60, estimate.RunMinutes);
        Assert.Equal(19, estimate.FastestMinutes);
    }

    [Fact]
    public void BooksCountTheirObjectivesAndTheirPrice()
    {
        var books = new RelicTask("Books") { Checks = [new Check("One", 0, 1), new Check("Two", 0, 2)], Sources = [Vendor] };
        var stage = new Stage("Stage", 1, new Dictionary<uint, uint[]>(), []);
        var plan = new StagePlan(0, stage, [new TaskPlan(books, "key", 2, 0, [], 0)]);

        var estimate = new Estimator(Facts, new Pace(), Today).For([plan], new Dictionary<uint, int>());

        Assert.Equal(140, estimate.RunMinutes);
        Assert.Equal(200, estimate.Currencies.Single().Need);
    }

    [Fact]
    public void UnknownAmountsAreListedInsteadOfGuessed()
    {
        var estimate = Estimate(new Pace(), balance: 0, count: 10, new Source("field", "Random drop"));

        Assert.Equal(["Thing"], estimate.Uncounted);
        Assert.Null(Estimate(new Pace(), balance: 0, count: 10, new Source("gil", "Shop") { Currency = Gil, Price = 5 }).Currencies[0].Days);
    }
}
