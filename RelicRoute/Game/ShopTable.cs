using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace RelicRoute.Game;

internal static class ShopTable
{
    // The menu entries that lead to the shops of this NPC that sell one of the items.
    public static IEnumerable<string> MenusTo(uint npc, IReadOnlyCollection<uint> items) =>
        Services.DataManager.GetExcelSheet<ENpcBase>().GetRowOrDefault(npc) is { } row ? row.ENpcData.SelectMany(d => MenusTo(d, items)) : [];

    private static IEnumerable<string> MenusTo(RowRef entry, IReadOnlyCollection<uint> items)
    {
        if (entry.TryGetValue<TopicSelect>(out var topic))
            return Under(topic.Name.ExtractText(), topic.Shop.SelectMany(s => MenusTo(s, items)));
        if (entry.TryGetValue<PreHandler>(out var handler))
            return MenusTo(handler.Target, items);
        if (entry.TryGetValue<InclusionShop>(out var shop))
            return shop.Category.Where(c => c.IsValid).SelectMany(c => Under(c.Value.Name.ExtractText(), MenusTo(c.Value, items)));
        if (entry.TryGetValue<SpecialShop>(out var special))
            return MenusTo(special, items);
        return entry.TryGetValue<GilShop>(out var gil) && Sells(gil, items) ? [gil.Name.ExtractText()] : [];
    }

    private static IEnumerable<string> MenusTo(InclusionShopCategory category, IReadOnlyCollection<uint> items) =>
        category.InclusionShopSeries.ValueNullable is { } series ? series.Where(s => s.SpecialShop.IsValid).SelectMany(s => MenusTo(s.SpecialShop.Value, items)) : [];

    private static IEnumerable<string> MenusTo(SpecialShop shop, IReadOnlyCollection<uint> items) =>
        shop.Item.Any(i => i.ReceiveItems.Any(r => items.Contains(r.Item.RowId))) ? [shop.Name.ExtractText()] : [];

    private static bool Sells(GilShop shop, IReadOnlyCollection<uint> items) =>
        Services.DataManager.GetSubrowExcelSheet<GilShopItem>().TryGetRow(shop.RowId, out var sold) && sold.Any(i => items.Contains(i.Item.RowId));

    private static IEnumerable<string> Under(string menu, IEnumerable<string> found)
    {
        var inside = found.ToList();
        return inside.Count == 0 ? [] : [menu, .. inside];
    }
}
