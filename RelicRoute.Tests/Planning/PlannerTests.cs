using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class PlannerTests
{
    private const uint Warrior = 21;
    private const uint DarkKnight = 32;
    private const uint Paladin = 19;
    private const uint BornAgainAnima = 67932;
    private const uint Poetics = 28;

    private static readonly RelicData Data = RelicData.Load();
    private static readonly Dictionary<string, string> NoChoices = [];
    private static readonly byte[] NoVariables = new byte[6];

    private static Relic Relic(string id) => Data.Relics.Single(r => r.Id == id);

    private static IReadOnlyList<StagePlan> Plan(string relic, uint job, int owned, Snapshot snapshot, string route = Planner.AnyRoute) =>
        Planner.Plan(Relic(relic), job, owned, snapshot, route, NoChoices);

    private static TaskPlan Task(StagePlan plan, string name) => plan.Tasks.Single(t => t.Task.Name == name);

    [Theory]
    [InlineData("resistance", Warrior, 30787, 2)]
    [InlineData("phantom", DarkKnight, 51010, 4)]
    [InlineData("eureka", DarkKnight, 17823, 0)]
    [InlineData("resistance", DarkKnight, 30787, -1)]
    public void HighestOwnedWeaponSetsTheStage(string relic, uint job, uint weapon, int stage) =>
        Assert.Equal(stage, Planner.ReachedStage(Relic(relic), job, new Snapshot { Items = { [weapon] = 1 } }));

    [Fact]
    public void QuestsShowTheStageWhenTheWeaponIsStoredElsewhere()
    {
        const uint relicRebornWarrior = 66655;

        Assert.Equal(0, Planner.ReachedStage(Relic("zodiac"), Warrior, new Snapshot { QuestsDone = { relicRebornWarrior } }));
        Assert.Equal(-1, Planner.ReachedStage(Relic("zodiac"), Paladin, new Snapshot { QuestsDone = { relicRebornWarrior } }));
        Assert.Equal(5, Planner.ReachedStage(Relic("anima"), Warrior, new Snapshot { Quests = { [BornAgainAnima] = new QuestState(1, NoVariables) } }));
        Assert.Equal(-1, Planner.ReachedStage(Relic("anima"), Warrior, new Snapshot()));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 3)]
    [InlineData(9, 6)]
    [InlineData(12, 9)]
    [InlineData(255, 10)]
    public void QuestStepShowsWhichOfTheTenDungeonsAreDone(int step, int done)
    {
        const uint tougheningUp = 67749;
        var snapshot = new Snapshot { Quests = { [tougheningUp] = new QuestState(step, NoVariables) } };

        var dungeons = Task(Plan("anima", Warrior, 0, snapshot)[0], "Ten dungeons in order");

        Assert.Equal(dungeons.Task.Checks.Take(done), dungeons.ChecksDone);
        Assert.Equal(done, dungeons.Have);
    }

    [Fact]
    public void ChecksInTheSameStepAreReadOneByOne()
    {
        // Half bytes five, four and seven: Lost City, Great Gubal Library and Sohm Al.
        var state = new QuestState(1, [0, 0, 0x10, 0x10, 0, 0]);
        var snapshot = new Snapshot { Quests = { [BornAgainAnima] = state } };

        var dungeons = Task(Plan("anima", Warrior, 5, snapshot)[0], "Three dungeons on the weapon job");

        Assert.Equal(["The Lost City of Amdapor (Hard)", "Sohm Al (Hard)"], dungeons.ChecksDone.Select(c => c.Name));
    }

    [Fact]
    public void RelicRebornFollowsItsQuest()
    {
        const uint relicRebornWarrior = 66655;
        var snapshot = new Snapshot { Quests = { [relicRebornWarrior] = new QuestState(7, NoVariables) } };

        var plan = Plan("zodiac", Warrior, -1, snapshot)[0];

        Assert.Equal("Talk to Rowena in Mor Dhona, before Amdapor Keep", Task(plan, "A Relic Reborn").ChecksDone[^1].Name);
        Assert.True(Task(plan, "Barbarian's Bardiche").Done);
        Assert.False(Task(plan, "Radz-at-Han Quenching Oil").Done);
    }

    [Fact]
    public void DensityIsOverOnceTheQuestMovedOn()
    {
        TaskPlan density(int step) => Task(Plan("anima", Warrior, 5, new Snapshot { Counters = { ["density"] = 640 }, Quests = { [BornAgainAnima] = new QuestState(step, NoVariables) } })[0], "Aetheric density");

        Assert.Equal(1360, density(5).Remaining);
        Assert.True(density(255).Done);
    }

    [Fact]
    public void EveryQuestRewardProvesAQuarterOfTheSharedMaterials()
    {
        const uint ponzeOfFleshReward = 9506;
        var snapshot = new Snapshot { Items = { [ponzeOfFleshReward] = 1, [Item("Bombard Core")] = 2 } };

        var plan = Plan("zodiac", Warrior, 5, snapshot)[0];

        Assert.Equal((3, 4), (Task(plan, "Bombard Core").Have, Task(plan, "Bombard Core").Need));
        Assert.True(Task(plan, "A Ponze of Flesh").Done);
        Assert.True(Task(plan, "Sickle Fang").Done);
        Assert.False(Task(plan, "Labor of Love").Done);
    }

    [Theory]
    [InlineData(5, true, true, true)]
    [InlineData(5, false, false, true)]
    [InlineData(5, true, false, false)]
    [InlineData(1, true, false, false)]
    public void ItemsMadeForAnotherJobDoNotTickThisOne(int owned, bool active, bool own, bool done)
    {
        const uint newbornSoulstone = 16932;
        var snapshot = new Snapshot { Items = { [newbornSoulstone] = 1 } };
        if (active)
            snapshot.QuestsActive.Add(BornAgainAnima);
        if (own)
            snapshot.Quests[BornAgainAnima] = new QuestState(1, NoVariables);

        var complete = Plan("anima", Warrior, owned, snapshot).Single(p => p.Stage.Name == "Complete");

        Assert.Equal(done, Task(complete, "Pneumite").Done);
    }

    [Theory]
    [InlineData(10, 10, 0, "10 on your retainers")]
    [InlineData(10, 4, 3, "4 on your retainers, 3 in your saddlebag")]
    [InlineData(14, 4, 0, null)]
    [InlineData(3, 0, 0, null)]
    public void StoredItemsSayWhereToFetchThem(int have, int retainers, int saddlebag, string? text) =>
        Assert.Equal(text, new Stored(retainers, saddlebag).Describe(have, need: 10));

    [Fact]
    public void TradesSayWhatToBuyWithTheCurrency()
    {
        var snapshot = new Snapshot { Items = { [Item("Crystal Sand")] = 3 } };
        var sand = Task(Plan("anima", Warrior, 3, snapshot)[0], "Crystal Sand");
        var moonstone = sand.Task.Sources.Single(s => s.Via == "seals");

        Assert.Equal(580_000, sand.Cost(moonstone));
        Assert.Equal(("Moonstone", 145), sand.ToBuy(moonstone).Select(i => (i.Item.Name, i.Count)).Single());
        Assert.Equal("Grand Company quartermaster", sand.Place(moonstone)!.Name);
    }

    [Theory]
    [InlineData(20, 500_000, 2)]
    [InlineData(143, 8_000, 1)]
    [InlineData(150, 0, 0)]
    public void TradeItemsYouHaveAreNotBoughtAgain(int owned, int cost, int affordable)
    {
        var moonstone = Relic("anima").Stages[4].Tasks.Single(t => t.Name == "Crystal Sand").Sources.Single(s => s.Via == "seals");
        var snapshot = new Snapshot { CompanyRank = 9, Items = { [Item("Crystal Sand")] = 3, [moonstone.Trade!.Items[0].Item] = owned, [moonstone.Currency] = 47_021 } };

        var purchase = Planner.BuyAhead(Plan("anima", Warrior, 3, snapshot), snapshot, moonstone.Currency)[0];

        Assert.Equal((cost, affordable), (purchase.Task.Cost(moonstone), purchase.Affordable));
        Assert.Equal(cost > 0 ? "Grand Company quartermaster" : "Ulan", purchase.Task.Place(moonstone)!.Name);
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(9, 2)]
    public void SealsOnlyBuyWithTheRankForIt(int rank, int affordable)
    {
        var seals = Relic("zodiac").Stages.SelectMany(s => s.Tasks).First(t => t.Name == "Bombard Core").Sources[0].Currency;
        var snapshot = new Snapshot { CompanyRank = rank, Items = { [seals] = 40_000 } };

        var purchase = Planner.BuyAhead(Plan("zodiac", Warrior, 5, snapshot), snapshot, seals)[0];

        Assert.Equal(("Bombard Core", affordable), (purchase.Task.Task.Name, purchase.Affordable));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 0)]
    [InlineData(0, 0, 0)]
    public void AWeaponInTheBagsDoesNotHaveToBeFetched(int total, int retainers, int toFetch)
    {
        var snapshot = new Snapshot { Items = { [1] = total }, Stored = { [1] = new Stored(retainers, 0) } };

        Assert.Equal(toFetch, snapshot.OnlyStored(1).Retainers);
    }

    [Fact]
    public void PaladinsNeedBothPiecesForLight()
    {
        var (sword, shield) = PaladinSet("Novus");

        Assert.Equal([sword, shield], MissingWeapons("Novus"));
        Assert.Equal([shield], MissingWeapons("Novus", sword));
        Assert.Equal([sword], MissingWeapons("Novus", shield));
        Assert.Empty(MissingWeapons("Novus", sword, shield));
    }

    [Fact]
    public void OnePieceIsEnoughForBooks()
    {
        var (sword, shield) = PaladinSet("Atma");

        Assert.Equal([sword], MissingWeapons("Atma"));
        Assert.Empty(MissingWeapons("Atma", shield));
        Assert.Equal([sword], MissingWeapons("Atma", Relic("zodiac").Stages.Single(s => s.Name == "Atma").Weapons[Warrior][0]));
    }

    [Fact]
    public void AnyZenithWeaponCountsForAtmas()
    {
        var (sword, _) = PaladinSet("Zenith");

        Assert.Equal([sword], MissingWeapons("Zenith"));
        Assert.Empty(MissingWeapons("Zenith", Relic("zodiac").Stages.Single(s => s.Name == "Zenith").Weapons[Warrior][0]));
    }

    private static (uint Sword, uint Shield) PaladinSet(string stage)
    {
        var weapons = Relic("zodiac").Stages.Single(s => s.Name == stage).Weapons[Paladin];
        return (weapons[0], weapons[1]);
    }

    private static IReadOnlyList<uint> MissingWeapons(string ownedStage, params uint[] equipped)
    {
        var relic = Relic("zodiac");
        var owned = relic.Stages.ToList().FindIndex(s => s.Name == ownedStage);
        return Planner.MissingWeapons(relic, owned, Plan("zodiac", Paladin, owned, new Snapshot())[0], relic.Stages[owned].Weapons[Paladin], equipped.Contains);
    }

    [Fact]
    public void TradePricesAddUp()
    {
        var trades = Data.Relics.SelectMany(r => r.Stages).SelectMany(s => s.Tasks).SelectMany(t => t.Sources).Where(s => s.Trade is not null).ToList();

        Assert.NotEmpty(trades);
        Assert.All(trades, s => Assert.Equal(s.Price, s.Trade!.Items.Sum(i => i.Each * i.Price)));
    }

    [Fact]
    public void FinishedBooksOnTheWeaponAreChecked()
    {
        var snapshot = new Snapshot { BooksDone = { 1, 2, 4 }, ActiveBook = 7 };

        var books = Task(Plan("zodiac", Warrior, 2, snapshot)[0], "Trials of the Braves books");

        Assert.Equal(6, books.Remaining);
        Assert.Equal(500, books.Cost(books.Source!));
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
    public void FinishedBookTicksTheWeaponItWasStartedWith()
    {
        const uint warriorAtma = 7826;
        const uint paladinShield = 7833;

        Assert.Equal("zodiac/21/3/Trials of the Braves books/Book of Skyfire II", Planner.BookKey(Data.Relics, warriorAtma, 2));
        Assert.Equal("zodiac/19/3/Trials of the Braves books/Book of Netherfire I", Planner.BookKey(Data.Relics, paladinShield, 3));
        Assert.Null(Planner.BookKey(Data.Relics, 0, 2));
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

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 15)]
    public void PneumiteHandedInAheadStaysDone(bool madeForOtherJob, int remaining)
    {
        const uint newbornSoulstone = 16932;
        var snapshot = new Snapshot { Items = { [newbornSoulstone] = 1 } };
        if (madeForOtherJob)
            snapshot.QuestsActive.Add(BornAgainAnima);

        Assert.Equal(remaining, Task(Plan("anima", Warrior, 4, snapshot)[1], "Pneumite").Remaining);
    }

    [Theory]
    [InlineData("zodiac", 5, 65893, 1, "Bronze Lake Crystal", false)]
    [InlineData("zodiac", 5, 65893, 2, "Bronze Lake Crystal", true)]
    [InlineData("zodiac", 5, 65893, 4, "Horn of the Beast", true)]
    [InlineData("zodiac", 5, 65893, 255, "Sickle Fang", true)]
    [InlineData("zodiac", 5, 65893, 255, "Furnace Ring", false)]
    [InlineData("zodiac", 5, 65894, 255, "Perfect Mortar", true)]
    [InlineData("zodiac", 5, 65895, 9, "Perfect Vellum", false)]
    [InlineData("zodiac", 5, 65895, 255, "Furite Sand", false)]
    [InlineData("zodiac", 5, 65896, 5, "Lost Treasure of Amdapor", true)]
    [InlineData("phantom", 0, 70916, 2, "Rroneek Glue", false)]
    [InlineData("phantom", 0, 70916, 255, "Rroneek Glue", true)]
    [InlineData("phantom", 1, 70990, 255, "Umbral Clay", true)]
    [InlineData("phantom", 2, 71038, 255, "Monarch Whetstone", true)]
    public void ItemsHandedInHalfwayAQuestStayDone(string relic, int owned, uint quest, int step, string name, bool done)
    {
        var snapshot = new Snapshot { Quests = { [quest] = new QuestState(step, NoVariables) } };

        Assert.Equal(done, Task(Plan(relic, Warrior, owned, snapshot)[0], name).Done);
    }

    [Fact]
    public void ACoreGivenToOneQuestCountsBeforeThatQuestIsFinished()
    {
        const uint laborOfLoveReward = 9507;
        var snapshot = new Snapshot { Items = { [laborOfLoveReward] = 1 }, Quests = { [65893] = new QuestState(2, NoVariables), [65895] = new QuestState(255, NoVariables) } };

        Assert.Equal(2, Task(Plan("zodiac", Warrior, 5, snapshot)[0], "Bombard Core").Have);
    }

    [Fact]
    public void ProgressOfTheWholeCharacterCountsForLaterStepsToo()
    {
        var logos = Plan("eureka", Warrior, 0, new Snapshot { Counters = { ["logos"] = 20 } });
        var paste = Plan("phantom", Warrior, -1, new Snapshot { Counters = { ["paste"] = 300 } });

        Assert.Equal([true, true, false], logos.SelectMany(p => p.Tasks).Where(t => t.Task.Counter == "logos").Select(t => t.Done));
        Assert.Equal(900, paste.SelectMany(p => p.Tasks).Single(t => t.Task.Name == "Crystal Paste").Remaining);
    }

    [Theory]
    [InlineData("anima", 6, "Pneumite", 67933)]
    [InlineData("anima", 6, "Aetheric density", 67932)]
    [InlineData("anima", 7, "Words of Wisdom", 0)]
    [InlineData("eureka", 1, "Protean Crystal", 0)]
    [InlineData("manderville", 0, "Manderium Meteorite", 70188)]
    public void TasksBelongToTheQuestThatAsksForThem(string relic, int stage, string name, uint quest)
    {
        var step = Relic(relic).Stages[stage];

        Assert.Equal(quest, Planner.QuestFor(step, step.Tasks.Single(t => t.Name == name), new Snapshot()));
    }

    [Fact]
    public void EveryItemHandedToAQuestNamesThatQuest()
    {
        var unnamed = from relic in Data.Relics
            from stage in relic.Stages
            where stage.TurnIn?.Quest > 0
            from task in stage.Tasks
            where task.QuestToFinish == 0 && Planner.QuestFor(stage, task, new Snapshot()) == 0
            select task.Name;

        Assert.Empty(unnamed);
    }

    [Theory]
    [InlineData(0, "Radz-at-Han Quenching Oil", 66655)]
    [InlineData(4, "Superior Enchanted Ink", 66998)]
    public void ZodiacItemsNameTheQuestThatAsksForThem(int stage, string name, uint quest)
    {
        var step = Relic("zodiac").Stages[stage];
        var task = step.Tasks.Single(t => t.Name == name && t.Jobs.Contains(Warrior));

        Assert.Equal(quest, Planner.QuestFor(step, task, new Snapshot()));
        Assert.Equal(0u, Planner.QuestFor(step, task, new Snapshot { QuestsDone = { quest } }));
    }

    [Fact]
    public void InkTradedForTheSphereScrollIsDone()
    {
        const uint bravuraScroll = 7875;

        Assert.False(Task(Plan("zodiac", Warrior, 3, new Snapshot())[0], "Superior Enchanted Ink").Done);
        Assert.True(Task(Plan("zodiac", Warrior, 3, new Snapshot { Items = { [bravuraScroll] = 1 } })[0], "Superior Enchanted Ink").Done);
    }

    [Fact]
    public void AFinishedFirstQuestMakesWayForTheRepeatableOne()
    {
        const uint firstManderville = 70188;
        var step = Relic("manderville").Stages[0];

        Assert.Equal(step.TurnIn!.Quest, Planner.QuestFor(step, step.Tasks.Single(t => t.Name == "Manderium Meteorite"), new Snapshot { QuestsDone = { firstManderville } }));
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
        var done = new Snapshot { QuestsDone = { meteorite.Task.DropsDuringQuest, crystal.Task.DropsDuringQuest } };
        var active = new Snapshot { QuestsActive = { meteorite.Task.DropsDuringQuest, crystal.Task.DropsDuringQuest } };

        Assert.Equal(0u, Planner.LockedBy(meteorite.Task, meteorite.Source!, done));
        Assert.Equal(crystal.Task.DropsDuringQuest, Planner.LockedBy(crystal.Task, crystal.Source!, done));
        Assert.Equal(0u, Planner.LockedBy(crystal.Task, crystal.Source!, active));
        Assert.Empty(Planner.DropsToWaitFor(Plan("anima", Warrior, -1, active), active));
    }

    [Fact]
    public void DutiesOnlyTickWhatTheGameKeepsNoRecordOf()
    {
        const uint ihuykatumu = 826;
        const uint snowcloak = 27;

        Assert.Equal(["phantom/0/4/Leveling dungeons/Ihuykatumu"], Planner.ChecksFinishedIn(Data.Relics, ihuykatumu, Warrior, _ => true));
        Assert.Empty(Planner.ChecksFinishedIn(Data.Relics, ihuykatumu, Warrior, _ => false));
        Assert.Empty(Planner.ChecksFinishedIn(Data.Relics, snowcloak, Warrior, _ => true));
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
