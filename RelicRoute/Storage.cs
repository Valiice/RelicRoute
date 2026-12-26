using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using RelicRoute.Core;

namespace RelicRoute;

// The game keeps its own list of what is on retainers and in the saddlebag for its item search, also between sessions.
internal sealed unsafe class Storage
{
    private const uint HighQuality = 1_000_000;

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

        if (!finder->IsSaddleBagCached)
            return;
        for (var i = 0; i < finder->SaddleBagItemIds.Length; i++)
        {
            this.Add(finder->SaddleBagItemIds[i], new Stored(0, finder->SaddleBagItemCount[i]));
            this.Add(finder->PremiumSaddleBagItemIds[i], new Stored(0, finder->PremiumSaddleBagItemCount[i]));
        }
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
