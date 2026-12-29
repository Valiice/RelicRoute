using System.Text;
using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class ShopLabelTests
{
    [Theory]
    [InlineData("Thavnairian Mist", true)]
    [InlineData("\u0002H\u0004\u0003Thavnairian Mist\u0002H\u0002\u0003", true)]
    [InlineData("Thavnairian M...", true)]
    [InlineData("\u0002H\u0004\u0003Thavnairian M...\u0002H\u0002\u0003", true)]
    [InlineData("Thavnairian Mist II", false)]
    [InlineData("Old Thavnairian Mist", false)]
    [InlineData("Thavnairian S...", false)]
    [InlineData("...", false)]
    [InlineData("", false)]
    public void FindsTheWholeNameInARow(string shown, bool expected) =>
        Assert.Equal(expected, ShopLabel.Matches(Encoding.UTF8.GetBytes(shown), "Thavnairian Mist"u8));

    [Fact]
    public void NothingIsNotAName() => Assert.False(ShopLabel.Matches("Thavnairian Mist"u8, []));
}
