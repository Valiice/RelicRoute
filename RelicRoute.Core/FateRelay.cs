using System.Text.Json;
using System.Text.RegularExpressions;

namespace RelicRoute.Core;

public static partial class FateRelay
{
    public const string OwnTag = "[RelicRoute]";

    // Sonar numbers its report ranges from narrow to wide: 4 is your world, 5 the data center.
    private const int DataCenterRange = 5;

    private static readonly string[] OverWords = ["FINISHED", "FAILED", "DEAD"];

    // Matches Sonar relays and players sharing a FATE with a map flag. The caller checks that the flag is in the right zone.
    public static bool Announces(string message, string fateName) =>
        fateName.Length > 0
        && message.Contains(fateName, StringComparison.OrdinalIgnoreCase)
        && !message.Contains(OwnTag, StringComparison.Ordinal)
        && !OverWords.Any(w => message.EndsWith(w, StringComparison.OrdinalIgnoreCase));

    // Sonar ends its lines with the world in angle brackets, with an icon in front of the name on other worlds.
    public static string? World(string message) => WorldTag().Match(message) is { Success: true } match ? match.Groups[1].Value : null;

    public static SonarSettings ReadSettings(string json)
    {
        using var settings = JsonDocument.Parse(json);
        return new SonarSettings(ReportedFates(settings.RootElement), OwnWorldOnly(settings.RootElement));
    }

    private static HashSet<uint> ReportedFates(JsonElement settings)
    {
        if (!settings.TryGetProperty("SendFateToChat", out var fates) || fates.ValueKind != JsonValueKind.Array)
            return [];
        if (settings.TryGetProperty("EnableFateChatReports", out var enabled) && enabled.ValueKind == JsonValueKind.False)
            return [];
        return fates.EnumerateArray().Select(f => f.GetUInt32()).ToHashSet();
    }

    private static bool OwnWorldOnly(JsonElement settings) =>
        settings.TryGetProperty("SonarConfig", out var sonar)
        && sonar.TryGetProperty("FateConfig", out var fates)
        && fates.TryGetProperty("DefaultJurisdiction", out var range)
        && range.GetInt32() is > 0 and < DataCenterRange;

    [GeneratedRegex(@"<[^\p{L}<>]*(\p{L}+)>")]
    private static partial Regex WorldTag();
}

public sealed record SonarSettings(IReadOnlySet<uint> Fates, bool OwnWorldOnly);
