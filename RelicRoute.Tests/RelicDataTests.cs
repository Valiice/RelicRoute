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
    public void PurchasesNeverMentionTheWeaponOrSync()
    {
        var tasks = Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).Where(t => t.Checks.Count == 0);
        Assert.All(tasks, t => Assert.All(t.Sources.Where(s => s.Price > 0), s => Assert.Null(t.WeaponAdvice(s))));
    }

    [Fact]
    public void ChecklistsAlwaysSayWhereTheWeaponMustBe()
    {
        var tasks = Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).Where(t => t.Checks.Count > 0 && t.Weapon != WeaponRule.None);
        Assert.All(tasks, t => Assert.All(t.Sources.Append(null), s => Assert.StartsWith("Weapon", t.WeaponAdvice(s), StringComparison.Ordinal)));
    }

    [Fact]
    public void TrialsForLuxNameTheWeaponToWear()
    {
        var trials = Data.Relics.First(r => r.Id == "anima").Stages.First(s => s.Name == "Lux").Tasks.First(t => t.Checks.Count > 0);
        Assert.StartsWith("Cronus equipped when the last boss dies.", trials.WeaponAdvice(null, "Cronus"), StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyDutiesMentionSync()
    {
        var task = new RelicTask("Light") { Weapon = WeaponRule.NotNeeded, Unsync = true };
        Assert.Equal("Weapon not needed, any job works. Unsynced is fine.", task.WeaponAdvice(new Source("duties", "The Vault")));
        Assert.Equal("Weapon not needed, any job works.", task.WeaponAdvice(new Source("fates", "Any FATE")));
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
        Assert.Equal(["Immortal Flames 4", "Maelstrom 4", "Twin Adder 4"], Data.Books.SelectMany(b => b.Leves).Where(l => l.Company is not null).GroupBy(l => l.Company).Select(g => $"{g.Key} {g.Count()}").Order());
        var enemySpots = Data.Books.SelectMany(b => b.Monsters).Select(m => (m.At.Territory, m.At.X, m.At.Y)).ToList();
        Assert.True(enemySpots.Distinct().Count() > 60, "enemies in one area must not all share the area's own position");
        var chained = Data.Books.SelectMany(b => b.Fates).Where(f => f.After is not null).ToList();
        Assert.Equal([611, 571, 569], chained.Select(f => (int)f.Id));
        Assert.All(chained, f => Assert.True(f.After!.At.HasCoordinates && f.After.At.Territory == f.At.Territory));
    }

    [Fact]
    public void AveragesHaveAnAmount() =>
        Assert.All(
            Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Sources).Where(s => s.Average),
            s => Assert.True(s.Yield > 0, s.Name));
}
