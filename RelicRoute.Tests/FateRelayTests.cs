using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class FateRelayTests
{
    [Theory]
    [InlineData("FATE: Make It Rain Outer La Noscea ( 25.2 , 17.9 ) <Omega>", true)]
    [InlineData("make it rain up now", true)]
    [InlineData("FATE: Make It Rain Outer La Noscea ( 25.2 , 17.9 ) FINISHED", false)]
    [InlineData("[RelicRoute] Make It Rain is up", false)]
    [InlineData("FATE: Schism", false)]
    public void RecognisesRelays(string message, bool expected) =>
        Assert.Equal(expected, FateRelay.Announces(message, "Make It Rain"));

    [Theory]
    [InlineData("FATE: Make It Rain Outer La Noscea ( 21.6 , 7.1 ) <Omega>", "Omega")]
    [InlineData("FATE: Make It Rain Outer La Noscea ( 21.6 , 7.1 ) <\ue05dRagnarok>", "Ragnarok")]
    [InlineData("anyone for Make It Rain?", null)]
    public void WorldComesFromTheEndOfASonarLine(string message, string? expected) => Assert.Equal(expected, FateRelay.World(message));

    [Theory]
    [InlineData("""{"SendFateToChat":[137,366],"EnableFateChatReports":true}""", 2)]
    [InlineData("""{"SendFateToChat":[137,366],"EnableFateChatReports":false}""", 0)]
    [InlineData("{}", 0)]
    public void ReportedFatesComeFromSonarSettings(string settings, int count) => Assert.Equal(count, FateRelay.ReadSettings(settings).Fates.Count);

    [Theory]
    [InlineData("""{"SonarConfig":{"FateConfig":{"DefaultJurisdiction":4}}}""", true)]
    [InlineData("""{"SonarConfig":{"FateConfig":{"DefaultJurisdiction":5}}}""", false)]
    [InlineData("{}", false)]
    public void KnowsWhenSonarOnlyCoversTheOwnWorld(string settings, bool expected) => Assert.Equal(expected, FateRelay.ReadSettings(settings).OwnWorldOnly);
}
