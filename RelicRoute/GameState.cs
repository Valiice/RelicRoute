using Dalamud.Game.Inventory;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using RelicRoute.Core;

namespace RelicRoute;

internal static unsafe class GameState
{
    public const uint StormSeals = 20;
    public const uint AlliedSeals = 27;
    public const uint Poetics = 28;
    public const uint Mathematics = 48;
    public const uint BicolorGemstones = 26807;

    private const uint PasteQuest = 70991;
    private const ushort AnimaDensityQuest = 67932 & 0xFFFF;

    private static readonly GameInventoryType[] WeaponBags =
    [
        GameInventoryType.EquippedItems, GameInventoryType.ArmoryMainHand,
        GameInventoryType.Inventory1, GameInventoryType.Inventory2, GameInventoryType.Inventory3, GameInventoryType.Inventory4,
    ];

    public static Snapshot Read(Relic relic, uint job, CharacterProgress progress)
    {
        var snapshot = new Snapshot();
        foreach (var stage in relic.Stages)
        {
            foreach (var weapon in stage.Weapons.GetValueOrDefault(job, []))
                snapshot.Items[weapon] = Count(weapon);
            AddQuest(snapshot, stage.TurnIn?.Quest ?? 0);
            foreach (var task in stage.Tasks)
                AddTask(snapshot, task);
        }

        snapshot.Ticks.UnionWith(progress.Ticks);
        return snapshot;
    }

    public static uint CompanySeals => StormSeals - 1 + Math.Max(1, Services.PlayerState.GrandCompany.RowId);

    public static void FindItem(uint item) => ItemFinderModule.Instance()->SearchForItem(item);

    public static void ShowRecipe(uint item) => AgentRecipeNote.Instance()->SearchRecipeByItemId(item);

    public static bool Owns(uint item) => Count(item) > 0;

    // Weapons keep their light and mahatma in the field other gear uses for spiritbond.
    public static int WeaponValue(uint weapon)
    {
        foreach (var bag in WeaponBags)
        {
            foreach (var item in Services.GameInventory.GetInventoryItems(bag))
            {
                if (item.BaseItemId == weapon)
                    return (int)item.SpiritbondOrCollectability;
            }
        }

        return 0;
    }

    public static bool IsEquipped(uint weapon)
    {
        foreach (var item in Services.GameInventory.GetInventoryItems(GameInventoryType.EquippedItems))
        {
            if (item.BaseItemId == weapon)
                return true;
        }

        return false;
    }

    public static int PasteDelivered() => WeaponProgress.PasteDelivered(QuestManager.GetQuestSequence(PasteQuest));

    public static string AnimaQuestState()
    {
        var quest = QuestManager.Instance()->GetQuestById(AnimaDensityQuest);
        return quest is null ? "not accepted" : $"step {quest->Sequence}, variables {Convert.ToHexString(quest->Variables)}";
    }

    public static ActiveBook? ReadBook(IReadOnlyList<TrialsBook> books)
    {
        var note = RelicNote.Instance();
        var book = books.FirstOrDefault(b => b.Id == note->RelicNoteId);
        if (book is null)
            return null;

        return new ActiveBook(
            book,
            book.Monsters.Select((_, i) => (int)note->GetMonsterProgress(i)).ToList(),
            book.Dungeons.Select((_, i) => note->IsDungeonComplete(i)).ToList(),
            book.Fates.Select((_, i) => note->IsFateComplete(i)).ToList(),
            book.Leves.Select((_, i) => note->IsLeveComplete(i)).ToList());
    }

    private static void AddTask(Snapshot snapshot, RelicTask task)
    {
        if (task.Item != 0)
            snapshot.Items[task.Item] = task.Hq ? CountHq(task.Item) : Count(task.Item);
        if (task.Alt != 0)
            snapshot.Items[task.Alt] = Count(task.Alt);
        foreach (var source in task.Sources)
        {
            if (source.Currency != 0)
                snapshot.Items[source.Currency] = CurrencyCount(source.Currency);
        }

        AddQuest(snapshot, task.Quest);
        AddQuest(snapshot, task.Once);
        AddQuest(snapshot, task.After);
        AddQuest(snapshot, task.Unlock);
        AddQuest(snapshot, task.QuestStep);
        AddQuest(snapshot, task.During);
        if (task.During != 0 && QuestManager.Instance()->IsQuestAccepted(task.During))
            snapshot.QuestsActive.Add(task.During);
    }

    private static void AddQuest(Snapshot snapshot, uint quest)
    {
        if (quest != 0 && QuestManager.IsQuestComplete(quest))
            snapshot.QuestsDone.Add(quest);
    }

    public static int CurrencyCount(uint currency) =>
        currency == StormSeals
            ? (int)InventoryManager.Instance()->GetCompanySeals((byte)Services.PlayerState.GrandCompany.RowId)
            : Count(currency);

    private static int Count(uint item) => InventoryManager.Instance()->GetInventoryItemCount(item) + CountHq(item);

    private static int CountHq(uint item) => InventoryManager.Instance()->GetInventoryItemCount(item, isHq: true);
}

internal sealed record ActiveBook(
    TrialsBook Book,
    IReadOnlyList<int> Kills,
    IReadOnlyList<bool> DungeonsDone,
    IReadOnlyList<bool> FatesDone,
    IReadOnlyList<bool> LevesDone);
