using Lumina.Excel.Sheets;

namespace RelicRoute.Game;

internal sealed record ItemInfo(string Name, string Description, bool HasRecipe, bool IsKeyItem);

internal static class ItemTable
{
    private static readonly Dictionary<uint, string> Currencies = [];
    private static readonly Dictionary<uint, uint> Icons = [];
    private static readonly Dictionary<uint, ItemInfo> Items = [];

    public static uint Icon(uint item)
    {
        if (!Icons.TryGetValue(item, out var icon))
            Icons[item] = icon = ItemRow(item == GameState.StormSeals ? GameState.CompanySeals : item)?.Icon ?? KeyItemRow(item)?.Icon ?? 0;
        return icon;
    }

    public static ItemInfo Info(uint item)
    {
        if (!Items.TryGetValue(item, out var info))
        {
            Items[item] = info = ItemRow(item) is { } row
                ? new ItemInfo(row.Name.ExtractText(), row.Description.ExtractText(), Services.DataManager.GetExcelSheet<RecipeLookup>().HasRow(item), IsKeyItem: false)
                : new ItemInfo(
                    KeyItemRow(item)?.Name.ExtractText() ?? "?",
                    Services.DataManager.GetExcelSheet<EventItemHelp>().GetRowOrDefault(item)?.Description.ExtractText() ?? string.Empty,
                    HasRecipe: false,
                    IsKeyItem: true);
        }

        return info;
    }

    public static string Currency(uint item)
    {
        if (!Currencies.TryGetValue(item, out var name))
        {
            name = item == GameState.StormSeals
                ? "Company Seals"
                : (ItemRow(item)?.Name.ExtractText() ?? "?").Replace("Allagan Tomestone of ", string.Empty, StringComparison.Ordinal);
            Currencies[item] = name;
        }

        return name;
    }

    public static string Names(IEnumerable<uint> items) => string.Join(" and ", items.Select(i => ItemRow(i)?.Name.ExtractText() ?? "?"));

    public static uint Cap(uint currency) => ItemRow(currency)?.StackSize ?? 0;

    private static Item? ItemRow(uint item) => Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(item);

    private static EventItem? KeyItemRow(uint item) => Services.DataManager.GetExcelSheet<EventItem>().GetRowOrDefault(item);
}
