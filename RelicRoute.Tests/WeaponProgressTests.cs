using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class WeaponProgressTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(32, 1, 16)]
    [InlineData(80, 1, 40)]
    [InlineData(500, 2, 40)]
    [InlineData(1048, 3, 104)]
    [InlineData(5580, 12, 480)]
    public void ReadsMahatmaFromTheWeapon(int spiritbond, int bought, int points) =>
        Assert.Equal((bought, points), WeaponProgress.Mahatma(spiritbond));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 100)]
    [InlineData(4, 600)]
    [InlineData(5, 1200)]
    [InlineData(255, 1200)]
    public void ReadsPasteFromTheQuestStep(int sequence, int delivered) =>
        Assert.Equal(delivered, WeaponProgress.PasteDelivered(sequence));

    [Fact]
    public void KnowsTheGainMessages()
    {
        Assert.Equal(new Gain("light", 48), WeaponProgress.FromLogMessage(4652));
        Assert.Null(WeaponProgress.FromLogMessage(1));
    }

    [Fact]
    public void FinishedBooksAreCountedPerKindInTheOrderTheyAreSold()
    {
        uint[][] books = [[1, 2, 3], [4, 5, 6], [7, 8], [9]];

        Assert.Equal([1u, 2u, 7u], WeaponProgress.BooksDone([39, 0, 44, 0], [1, 0, 0, 0], books));
        Assert.Empty(WeaponProgress.BooksDone([0, 0, 0, 0], [0, 0, 0, 0], books));
        Assert.Equal([3u], WeaponProgress.BooksDone([39, 0, 0, 0], [0, 0, 0, 0], [[3, 0, 0], [6, 0, 0], [0, 0], [0]]));
    }
}
