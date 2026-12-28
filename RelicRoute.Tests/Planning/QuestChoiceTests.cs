using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class QuestChoiceTests
{
    private const uint Story = 1;
    private const uint First = 2;
    private const uint Repeat = 3;

    [Fact]
    public void AReadyWeaponQuestIsWhereToStart()
    {
        var choice = Choose([], [First], (First, QuestStanding.Ready));

        Assert.Equal([First], choice.Quests);
        Assert.Equal((false, true, true), (choice.Begun, choice.NeedsJob, choice.NeedsWeapon));
    }

    [Fact]
    public void AnAcceptedWeaponQuestIsNoLongerShown()
    {
        var choice = Choose([], [First, Repeat], (First, QuestStanding.Active), (Repeat, QuestStanding.Later));

        Assert.Empty(choice.Quests);
        Assert.True(choice.Begun);
    }

    [Fact]
    public void AQuestOnAnotherJobAsksForNoJobOrWeapon()
    {
        var choice = Choose([], [Repeat], (Repeat, QuestStanding.OnOtherJob));

        Assert.Equal([Repeat], choice.Quests);
        Assert.Equal((true, false, false), (choice.Begun, choice.NeedsJob, choice.NeedsWeapon));
    }

    [Fact]
    public void ATooLowJobStillSeesTheQuestButIsNotSentThere()
    {
        var choice = Choose([], [Repeat], (Repeat, QuestStanding.LevelTooLow));

        Assert.Equal([Repeat], choice.Quests);
        Assert.False(choice.NeedsJob || choice.NeedsWeapon);
    }

    [Fact]
    public void WeaponQuestsWaitForTheStory()
    {
        var choice = Choose([Story], [First], (Story, QuestStanding.Ready), (First, QuestStanding.Later));

        Assert.Equal([Story], choice.Quests);
        Assert.False(choice.NeedsJob);
    }

    [Fact]
    public void WithNothingReadyTheFirstQuestShowsWhatItWaitsFor() =>
        Assert.Equal([First], Choose([], [First, Repeat], (First, QuestStanding.Later), (Repeat, QuestStanding.Later)).Quests);

    private static QuestChoice Choose(uint[] story, uint[] weapon, params (uint Quest, QuestStanding Standing)[] standings) =>
        QuestChoice.Of(story, weapon, standings.ToDictionary(s => s.Quest, s => s.Standing).GetValueOrDefault);
}
