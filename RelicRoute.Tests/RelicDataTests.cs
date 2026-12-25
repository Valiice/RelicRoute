using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class RelicDataTests
{
    private static readonly RelicData Data = RelicData.Load();
    private static readonly string[] Routes = ["tomestones", "gil", "seals", "duties", "fates", "field", "crafting", "other"];
    private static readonly string[] Counters =
        ["light", "mahatma", "mahatmaPoints", "materia", "sand", "density", "logos", "green", "blue", "red", "yellow", "paste"];

    [Fact]
    public void CoversEveryRelicWeaponLine() =>
        Assert.Equal(["zodiac", "anima", "eureka", "resistance", "manderville", "phantom"], Data.Relics.Select(r => r.Id));

    [Fact]
    public void EveryStageOffersTheSameJobs()
    {
        foreach (var relic in Data.Relics)
        {
            var jobs = relic.Stages[0].Weapons.Keys.Order().ToList();
            Assert.All(relic.Stages, s => Assert.Equal(jobs, s.Weapons.Keys.Order()));
        }
    }

    [Fact]
    public void NoWeaponBelongsToTwoStages()
    {
        var weapons = Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Weapons.Values).SelectMany(w => w).ToList();
        Assert.Equal(weapons.Count, weapons.Distinct().Count());
        Assert.DoesNotContain(0u, weapons);
    }

    [Fact]
    public void TaskNamesAreUniquePerJobInAStage()
    {
        foreach (var stage in Data.Relics.SelectMany(r => r.Stages))
        {
            foreach (var job in stage.Weapons.Keys)
            {
                var names = stage.Tasks.Where(t => t.Jobs.Length == 0 || t.Jobs.Contains(job)).Select(t => t.Name).ToList();
                Assert.Equal(names.Distinct(), names);
            }
        }
    }

    [Fact]
    public void EveryDutyAndFateSaysWhereTheWeaponMustBe()
    {
        string[] fights = ["duties", "fates", "field"];
        foreach (var stage in Data.Relics.SelectMany(r => r.Stages))
        {
            var tasks = stage.Tasks.Where(t => t.Sources.Any(s => fights.Contains(s.Via)) || t.Checks.Any(c => c.Duty != 0 || c.Book != 0));
            Assert.All(tasks, t => Assert.True(t.Weapon != WeaponRule.None, $"{stage.Name}: {t.Name}"));
        }
    }

    [Fact]
    public void EveryTaskSaysHowToDoIt()
    {
        foreach (var task in Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks))
        {
            Assert.True(task.Sources.Count > 0 || task.Checks.Count > 0, task.Name);
            Assert.True(task.Count > 0, task.Name);
            Assert.Equal(task.Sources.Count, task.Sources.DistinctBy(s => s.Name).Count());
            Assert.All(task.Sources, s => Assert.Contains(s.Via, Routes));
            Assert.All(task.Sources, s => Assert.NotEqual("?", s.Name));
            if (task.Counter is not null)
                Assert.Contains(task.Counter, Counters);
        }
    }

    [Fact]
    public void TrialsBooksAreComplete()
    {
        Assert.Equal(9, Data.Books.Count);
        Assert.All(Data.Books, b => Assert.Equal((10, 3, 3, 3), (b.Monsters.Count, b.Dungeons.Count, b.Fates.Count, b.Leves.Count)));
        Assert.All(Data.Books.SelectMany(b => b.Fates), f => Assert.True(f.At.HasCoordinates));
    }

    [Fact]
    public void AveragesHaveAnAmount() =>
        Assert.All(
            Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Sources).Where(s => s.Average),
            s => Assert.True(s.Yield > 0, s.Name));
}
