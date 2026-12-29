namespace RelicRoute.Core;

public static class ShopLabel
{
    private const byte PayloadStart = 2;
    private const byte PayloadEnd = 3;

    // Works on the raw text of the game, where colours sit around the name as payloads.
    public static bool Matches(ReadOnlySpan<byte> shown, ReadOnlySpan<byte> label)
    {
        if (label.IsEmpty)
            return false;
        var start = shown.IndexOf(label);
        if (start < 0)
            return IsCutOff(shown, label);
        var end = start + label.Length;
        return (start == 0 || shown[start - 1] == PayloadEnd) && (end == shown.Length || shown[end] == PayloadStart);
    }

    private static bool IsCutOff(ReadOnlySpan<byte> shown, ReadOnlySpan<byte> label)
    {
        var dots = shown.IndexOf("..."u8);
        if (dots < 0)
            return false;
        var start = shown[..dots].LastIndexOf(PayloadEnd) + 1;
        return dots > start && label.StartsWith(shown[start..dots]);
    }
}
