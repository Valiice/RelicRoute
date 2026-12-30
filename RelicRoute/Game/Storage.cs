using Dalamud.Game.Inventory;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using RelicRoute.Core;

namespace RelicRoute.Game;

internal sealed unsafe class Storage
{
    private const uint HighQuality = 1_000_000;

    private static readonly GameInventoryType[] Saddlebags =
    [
        GameInventoryType.SaddleBag1, GameInventoryType.SaddleBag2, GameInventoryType.PremiumSaddleBag1, GameInventoryType.PremiumSaddleBag2,
    ];

    private static string traced = string.Empty;

    private readonly Dictionary<uint, Stored> items = [];

    public Storage()
    {
        var finder = ItemFinderModule.Instance();
        if (finder is null)
            return;

        foreach (var (_, pointer) in finder->RetainerInventories)
        {
            var retainer = pointer.Value;
            if (retainer is null)
                continue;
            for (var i = 0; i < retainer->ItemIds.Length; i++)
                this.Add(retainer->ItemIds[i], new Stored(retainer->ItemCount[i], 0));
            foreach (var worn in retainer->EquippedItemIds)
                this.Add(worn, new Stored(1, 0));
        }

        var loaded = this.AddLoadedSaddlebag();
        if (Diagnostics.Enabled)
            Diagnostics.Changed(ref traced, $"saddlebag loaded {loaded}, opened since login {finder->IsSaddleBagCached}, remembered {finder->SaddleBagItemIds.ToArray().Count(i => i != 0)}");
        if (loaded)
            return;
        for (var i = 0; i < finder->SaddleBagItemIds.Length; i++)
        {
            this.Add(finder->SaddleBagItemIds[i], new Stored(0, finder->SaddleBagItemCount[i]));
            this.Add(finder->PremiumSaddleBagItemIds[i], new Stored(0, finder->PremiumSaddleBagItemCount[i]));
        }
    }

    // These bags stay empty until the saddlebag is opened, so nothing here means not loaded, not empty.
    private bool AddLoadedSaddlebag()
    {
        var any = false;
        foreach (var bag in Saddlebags)
        {
            foreach (var item in Services.GameInventory.GetInventoryItems(bag))
            {
                this.Add(item.ItemId, new Stored(0, item.Quantity));
                any |= item.ItemId != 0;
            }
        }

        return any;
    }

    public Stored Of(uint item, bool onlyHighQuality = false)
    {
        var high = this.items.GetValueOrDefault(item + HighQuality);
        return onlyHighQuality ? high : high + this.items.GetValueOrDefault(item);
    }

    private void Add(uint item, Stored amount)
    {
        if (item != 0)
            this.items[item] = this.items.GetValueOrDefault(item) + amount;
    }
}
