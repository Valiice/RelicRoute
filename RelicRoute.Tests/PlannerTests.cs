using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class PlannerTests
{
    private const uint Warrior = 21;
    private const uint DarkKnight = 32;
    private const uint Poetics = 28;

    private static readonly RelicData Data = RelicData.Load();
    private static readonly Dictionary<string, string> NoChoices = [];

    private static Relic Relic(string id) => Data.Relics.Single(r => r.Id == id);

    private static IReadOnlyList<StagePlan> Plan(string relic, uint job, int owned, Snapshot snapshot, string route = Planner.AnyRoute) =>
        Planner.Plan(Relic(relic), job, owned, snapshot, route, NoChoices);

    private static TaskPlan Task(StagePlan plan, string name) => plan.Tasks.Single(t => t.Task.Name == name);

    [Fact]
    public void HighestOwnedWeaponSetsTheStage()
    {
        Assert.Equal(2, Planner.OwnedStage(Relic("resistance"), Warrior, new Dictionary<uint, int> { [30787] = 1 }));
        Assert.Equal(4, Planner.OwnedStage(Relic("phantom"), DarkKnight, new Dictionary<uint, int> { [51010] = 1 }));
        Assert.Equal(0, Planner.OwnedStage(Relic("eureka"), DarkKnight, new Dictionary<uint, int> { [17823] = 1 }));
        Assert.Equal(-1, Planner.OwnedStage(Relic("resistance"), DarkKnight, new Dictionary<uint, int> { [30787] = 1 }));
    }

    [Fact]
    public void FinishedRelicHasNothingLeft() => Assert.Empty(Plan("phantom", DarkKnight, 4, new Snapshot()));

    [Fact]
    public void ItemsInTheBagAreNotCountedForTwoStages()
    {
        var snapshot = new Snapshot { Items = { [21801] = 450 } };

        var plans = Plan("eureka", DarkKnight, 0, snapshot);

        Assert.True(plans[0].Ready);
        Assert.Equal((350, 400), (plans[1].Tasks[0].Have, plans[1].Tasks[0].Need));
        Assert.Equal(0, plans[2].Tasks[0].Have);
    }

    [Fact]
    public void OneTimeTasksDisappearAfterTheirQuest()
    {
        var snapshot = new Snapshot();
        Assert.Contains(Plan("phantom", Warrior, 1, snapshot)[0].Tasks, t => t.Task.Name == "Umbral Clay");

        snapshot.QuestsDone.Add(70990);

        Assert.DoesNotContain(Plan("phantom", Warrior, 1, snapshot)[0].Tasks, t => t.Task.Name == "Umbral Clay");
    }

    [Fact]
    public void FirstResistanceWeaponIsFree()
    {
        var snapshot = new Snapshot();
        Assert.DoesNotContain(Plan("resistance", Warrior, -1, snapshot)[0].Tasks, t => t.Task.Name == "Thavnairian Scalepowder");

        snapshot.QuestsDone.Add(69380);

        Assert.Equal(1000, Task(Plan("resistance", Warrior, -1, snapshot)[0], "Thavnairian Scalepowder").Cost(
            Task(Plan("resistance", Warrior, -1, snapshot)[0], "Thavnairian Scalepowder").Source!));
    }

    [Fact]
    public void LightOnlyCountsForTheWeaponBeingWorkedOn()
    {
        var snapshot = new Snapshot { Counters = { ["light"] = 1248 } };

        var light = Task(Plan("zodiac", Warrior, 4, snapshot)[0], "Light");

        Assert.Equal(752, light.Remaining);
        Assert.Equal(24, light.Runs(light.Source!));
        Assert.Equal(0, Task(Plan("zodiac", Warrior, 3, snapshot)[1], "Light").Have);
    }

    [Fact]
    public void MahatmaRunsDoNotCarryPointsOver()
    {
        var points = Task(Plan("zodiac", Warrior, 6, new Snapshot())[0], "Mahatma points");
        var dungeon = points.Task.Sources.First(s => s.Yield == 24);

        Assert.Equal(24, points.Runs(dungeon));
        Assert.Equal(36, points.Runs(points.Source!));
    }

    [Fact]
    public void HandedInPasteLowersWhatIsNeeded()
    {
        var snapshot = new Snapshot { Counters = { ["paste"] = 300 }, Items = { [Item("Crystal Paste")] = 250 } };

        var paste = Task(Plan("phantom", Warrior, 1, snapshot)[0], "Crystal Paste");

        Assert.Equal((900, 250, 650), (paste.Need, paste.Have, paste.Remaining));
    }

    [Fact]
    public void NoduleCoversTheCrystalsItWasMadeFrom()
    {
        var snapshot = new Snapshot { Items = { [13575] = 1 } };

        var tasks = Plan("anima", Warrior, -1, snapshot)[0].Tasks;

        Assert.True(tasks.Single(t => t.Task.Name == "Luminous Fire Crystal").Done);
        Assert.False(tasks.Single(t => t.Task.Name == "Luminous Ice Crystal").Done);
    }

    [Fact]
    public void RoutePicksMatchingSourcesAndChoicesWin()
    {
        var law = Plan("resistance", Warrior, 2, new Snapshot(), "duties")[0];
        var memory = Task(law, "Loathsome Memory of the Dying");
        Assert.Equal("duties", memory.Source!.Via);

        var chosen = Planner.Plan(Relic("resistance"), Warrior, 2, new Snapshot(), "duties", new Dictionary<string, string> { [memory.Key] = memory.Task.Sources[0].Name });

        Assert.Equal("field", Task(chosen[0], "Loathsome Memory of the Dying").Source!.Via);
    }

    [Fact]
    public void BuyAheadSpendsTheBalanceOnceAndMarksLockedItems()
    {
        var snapshot = new Snapshot { Items = { [Poetics] = 585 } };

        var purchases = Planner.BuyAhead(Plan("anima", Warrior, 2, snapshot), snapshot, Poetics);

        Assert.Equal(("Aether Oil", 1), (purchases[0].Task.Task.Name, purchases[0].Affordable));
        Assert.Equal(("Umbrite", 3), (purchases[1].Task.Task.Name, purchases[1].Affordable));
        Assert.NotEqual(0u, purchases.Single(p => p.Task.Task.Name == "Archaic Enchanted Ink").LockedBy);
        Assert.True(purchases.Sum(p => p.Affordable * p.Source.Price) <= 585);
    }

    [Fact]
    public void LeftoverBalanceIsSavedForLockedItemsInOrder()
    {
        var snapshot = new Snapshot { Items = { [Poetics] = 1700 } };

        var purchases = Planner.BuyAhead(Plan("manderville", Warrior, -1, snapshot), snapshot, Poetics);

        Assert.All(purchases, p => Assert.Equal(0, p.Affordable));
        Assert.Equal([1500, 200, 0, 0], purchases.Select(p => p.Saved));
    }

    [Fact]
    public void CurrencyIsSavedForThingsThatCannotBeStocked()
    {
        var snapshot = new Snapshot { Items = { [Poetics] = 1000 } };

        var purchases = Planner.BuyAhead(Plan("zodiac", Warrior, 5, snapshot), snapshot, Poetics);

        Assert.Equal([("Sacred Spring Water", 800), ("Mahatma", 200)], purchases.Select(p => (p.Task.Task.Name, p.Saved)));
    }

    [Fact]
    public void PneumiteIsLockedForPoeticsButNotForSeals()
    {
        var task = Plan("anima", Warrior, 5, new Snapshot()).SelectMany(p => p.Tasks).Single(t => t.Task.Name == "Pneumite").Task;

        Assert.NotEqual(0u, Planner.LockedBy(task, task.Sources.First(s => s.Currency == Poetics), new Snapshot()));
        Assert.Equal(0u, Planner.LockedBy(task, task.Sources.First(s => s.Via == "seals"), new Snapshot()));
    }

    [Fact]
    public void VendorsStayOpenAfterTheQuestButDropsDoNot()
    {
        var meteorite = Task(Plan("manderville", Warrior, -1, new Snapshot())[0], "Manderium Meteorite");
        var crystal = Task(Plan("anima", Warrior, -1, new Snapshot())[0], "Luminous Wind Crystal");
        var done = new Snapshot { QuestsDone = { meteorite.Task.During, crystal.Task.During } };
        var active = new Snapshot { QuestsActive = { meteorite.Task.During, crystal.Task.During } };

        Assert.Equal(0u, Planner.LockedBy(meteorite.Task, meteorite.Source!, done));
        Assert.Equal(crystal.Task.During, Planner.LockedBy(crystal.Task, crystal.Source!, done));
        Assert.Equal(0u, Planner.LockedBy(crystal.Task, crystal.Source!, active));
        Assert.Empty(Planner.DropsToWaitFor(Plan("anima", Warrior, -1, active), active));
    }

    [Theory]
    [InlineData("zodiac", -1, "A Relic Reborn: the Chimera", false, true, false)]
    [InlineData("zodiac", -1, "A Relic Reborn: the Chimera", true, true, true)]
    [InlineData("anima", 0, "Snowcloak", true, false, false)]
    [InlineData("anima", 0, "Snowcloak", true, true, true)]
    [InlineData("anima", 5, "Sohm Al (Hard)", false, true, false)]
    [InlineData("anima", 5, "Sohm Al (Hard)", true, false, true)]
    public void DutiesOnlyCountOnTheRightJobAndWeapon(string relic, int owned, string duty, bool onJob, bool wearing, bool counts)
    {
        var plan = Plan(relic, Warrior, owned, new Snapshot())[0];
        var id = plan.Tasks.SelectMany(t => t.Task.Checks).First(c => c.Name == duty).Duty;

        Assert.Equal(counts, Planner.ChecksFinishedIn(id, plan, onJob, wearing).Any());
    }

    [Fact]
    public void TotalsAddUpPerCurrency()
    {
        var totals = Planner.Totals(Plan("manderville", Warrior, -1, new Snapshot()));

        Assert.Equal(6000, totals[Poetics]);
    }

    [Fact]
    public void HandedInItemsCanBeTickedOff()
    {
        var oil = Task(Plan("anima", Warrior, 2, new Snapshot())[0], "Aether Oil");
        var snapshot = new Snapshot { Ticks = { oil.Key } };

        Assert.True(Plan("anima", Warrior, 2, snapshot)[0].Ready);
    }

    private static uint Item(string name) =>
        Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).First(t => t.Name == name).Item;
}
