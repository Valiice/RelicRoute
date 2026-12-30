using Dalamud.Game.Inventory;
using FFXIVClientStructs.FFXIV.Application.Network.WorkDefinitions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using RelicRoute.Core;

namespace RelicRoute.Game;

internal static unsafe class GameState
{
    public const uint StormSeals = 20;
    public const uint AlliedSeals = 27;
    public const uint Poetics = 28;
    public const uint Mathematics = 48;
    public const uint BicolorGemstones = 26807;

    private const uint PasteQuest = 70991;
    private const uint AnimaDensityQuest = 67932;

    private static readonly GameInventoryType[] WeaponBags =
    [
        GameInventoryType.EquippedItems, GameInventoryType.ArmoryMainHand, GameInventoryType.ArmoryOffHand,
        GameInventoryType.Inventory1, GameInventoryType.Inventory2, GameInventoryType.Inventory3, GameInventoryType.Inventory4,
    ];

    public static Snapshot Read(Relic relic, uint job, CharacterProgress progress)
    {
        var snapshot = new Snapshot { CompanyRank = CompanyRank() };
        var storage = new Storage();
        foreach (var stage in relic.Stages)
        {
            foreach (var weapon in stage.Weapons.GetValueOrDefault(job, []))
                AddItem(snapshot, weapon, Count(weapon), storage.Of(weapon));
            AddQuest(snapshot, stage.TurnIn?.Quest ?? 0);
            AddState(snapshot, stage.TurnIn?.Quest ?? 0, job);
            if (stage.TurnIn is { Quest: not 0 } turnIn && IsActive(turnIn.Quest))
                snapshot.QuestsActive.Add(turnIn.Quest);
            foreach (var task in stage.Tasks)
                AddTask(snapshot, task, job, storage);
        }

        snapshot.Ticks.UnionWith(progress.Ticks);
        return snapshot;
    }

    public static uint CompanySeals => StormSeals - 1 + Math.Max(1, Services.PlayerState.GrandCompany.RowId);

    private static int CompanyRank() =>
        Services.PlayerState.GrandCompany.ValueNullable is { RowId: not 0 } company ? Services.PlayerState.GetGrandCompanyRank(company) : 0;

    public static void FindItem(uint item) => ItemFinderModule.Instance()->SearchForItem(item);

    public static void ShowRecipe(uint item) => AgentRecipeNote.Instance()->SearchRecipeByItemId(item);

    public static bool Owns(uint item) => Count(item) > 0;

    // Weapons keep their light and mahatma in the field other gear uses for spiritbond.
    public static int WeaponValue(uint weapon)
    {
        return FindWeapon(weapon) is { } item ? (int)item.SpiritbondOrCollectability : 0;
    }

    public static GameInventoryItem? FindWeapon(uint weapon)
    {
        foreach (var bag in WeaponBags)
        {
            foreach (var item in Services.GameInventory.GetInventoryItems(bag))
            {
                if (item.BaseItemId == weapon)
                    return item;
            }
        }

        return null;
    }

    public static IEnumerable<uint> BooksDone(IReadOnlyCollection<uint> weapons)
    {
        var done = new List<uint>();
        foreach (var row in Services.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Relic>())
        {
            if (!weapons.Contains(row.ItemAtma.RowId) || FindWeapon(row.ItemAtma.RowId) is not { } item)
                continue;
            uint[][] books =
            [
                [row.NoteMain0.RowId, row.NoteSub0.RowId, row.NoteSelection10.RowId],
                [row.NoteMain1.RowId, row.NoteSub1.RowId, row.NoteSelection1.RowId],
                [row.NoteMain2.RowId, row.NoteSub2.RowId],
                [row.NoteSelection3.RowId],
            ];
            done.AddRange(WeaponProgress.BooksDone(item.Materia.ToArray(), item.MateriaGrade.ToArray(), books));
        }

        return done;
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
        var quest = Quest(AnimaDensityQuest);
        return quest is null ? "not accepted" : $"step {quest->Sequence}, variables {Convert.ToHexString(quest->Variables)}";
    }

    public static int LevelOf(uint job) =>
        Services.PlayerState.GetClassJobLevel(Services.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ClassJob>().GetRow(job));

    public static bool IsQuestDone(uint quest) => QuestManager.IsQuestComplete(quest);

    public static bool IsCleared(uint instanceContent) => UIState.IsInstanceContentCompleted(instanceContent);

    public static bool IsActive(uint quest) => QuestManager.Instance()->IsQuestAccepted(quest);

    public static ActiveBook? ReadBook(IReadOnlyList<TrialsBook> books)
    {
        var note = RelicNote.Instance();
        var book = books.FirstOrDefault(b => b.Id == note->RelicNoteId);
        if (book is null)
            return null;

        return new ActiveBook(
            book,
            Services.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Relic>().GetRowOrDefault(note->RelicId)?.ItemAtma.RowId ?? 0,
            book.Monsters.Select((_, i) => (int)note->GetMonsterProgress(i)).ToList(),
            book.Dungeons.Select((_, i) => note->IsDungeonComplete(i)).ToList(),
            book.Fates.Select((_, i) => note->IsFateComplete(i)).ToList(),
            book.Leves.Select((_, i) => note->IsLeveComplete(i)).ToList());
    }

    // The game only knows the lower half of a quest id here.
    private static QuestWork* Quest(uint quest) => QuestManager.Instance()->GetQuestById((ushort)quest);

    // A repeatable quest belongs to the job it was accepted on.
    private static void AddState(Snapshot snapshot, uint quest, uint job, bool ownQuest = false)
    {
        var state = quest == 0 ? null : Quest(quest);
        if (state is not null && (ownQuest || state->AcceptClassJob == job))
            snapshot.Quests[quest] = new QuestState(state->Sequence, state->Variables.ToArray());
    }

    private static void AddItem(Snapshot snapshot, uint item, int inBags, Stored stored)
    {
        snapshot.Items[item] = inBags + stored.Total;
        snapshot.Stored[item] = stored;
    }

    private static void AddTask(Snapshot snapshot, RelicTask task, uint job, Storage storage)
    {
        if (task.Item != 0)
            AddItem(snapshot, task.Item, (task.Hq ? CountHq(task.Item) : Count(task.Item)) + CountMelded(task), storage.Of(task.Item, task.Hq));
        foreach (var proof in task.AllProofs)
            AddItem(snapshot, proof, Count(proof), storage.Of(proof));
        foreach (var handOver in task.HandOvers)
            AddState(snapshot, handOver.Quest, job, ownQuest: true);
        foreach (var source in task.Sources)
        {
            if (source.Currency != 0)
                snapshot.Items[source.Currency] = CurrencyCount(source.Currency);
            foreach (var item in source.Trade?.Items ?? [])
                AddItem(snapshot, item.Item, Count(item.Item), storage.Of(item.Item));
        }

        AddQuest(snapshot, task.Quest);
        AddQuest(snapshot, task.OnlyBeforeQuest);
        AddQuest(snapshot, task.OnlyAfterQuest);
        AddQuest(snapshot, task.SoldAfterQuest);
        AddQuest(snapshot, task.QuestToFinish);
        AddQuest(snapshot, task.DropsDuringQuest);
        AddQuest(snapshot, task.TrackedByQuest);
        AddState(snapshot, task.TrackedByQuest, job, ownQuest: task.Jobs.Contains(job) || task.Proofs.Length > 0 || task.OnlyBeforeQuest != 0);
        if (task.DropsDuringQuest != 0 && IsActive(task.DropsDuringQuest))
            snapshot.QuestsActive.Add(task.DropsDuringQuest);
    }

    private static int CountMelded(RelicTask task)
    {
        if (task.MeldedInto == 0 || FindWeapon(task.MeldedInto) is not { } weapon)
            return 0;
        var materia = Services.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Materia>();
        var count = 0;
        for (var i = 0; i < weapon.Materia.Length; i++)
        {
            var grade = weapon.MateriaGrade[i];
            if (weapon.Materia[i] != 0 && materia.GetRowOrDefault(weapon.Materia[i]) is { } row && grade < row.Item.Count && row.Item[grade].RowId == task.Item)
                count++;
        }

        return count;
    }

    private static void AddQuest(Snapshot snapshot, uint quest)
    {
        if (quest != 0 && IsQuestDone(quest))
            snapshot.QuestsDone.Add(quest);
    }

    public static int CurrencyCount(uint currency) =>
        currency == StormSeals
            ? (int)InventoryManager.Instance()->GetCompanySeals((byte)Services.PlayerState.GrandCompany.RowId)
            : Count(currency);

    private static int Count(uint item) => InventoryManager.Instance()->GetInventoryItemCount(item) + CountHq(item);

    private static int CountHq(uint item) => InventoryManager.Instance()->GetInventoryItemCount(item, isHq: true);
}
