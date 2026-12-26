using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class QuestLineTests
{
    private static readonly Dictionary<uint, Prerequisites> Quests = new()
    {
        [1] = new([], false),
        [2] = new([1], false),
        [3] = new([], false),
        [4] = new([2, 3], false),
        [5] = new([1, 3], true),
    };

    [Theory]
    [InlineData(4, new uint[0], 1, 4)]
    [InlineData(4, new uint[] { 1 }, 2, 3)]
    [InlineData(4, new uint[] { 1, 2 }, 3, 2)]
    [InlineData(4, new uint[] { 1, 2, 3 }, 4, 1)]
    [InlineData(5, new uint[0], 1, 2)]
    [InlineData(5, new uint[] { 3 }, 5, 1)]
    public void FindsTheQuestToDoNow(uint goal, uint[] done, uint next, int left) =>
        Assert.Equal(new QuestLine(next, left), QuestLine.To(goal, q => Quests[q], done.Contains));

    [Fact]
    public void AFinishedQuestHasNothingLeft() => Assert.Null(QuestLine.To(4, q => Quests[q], _ => true));
}
