using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace RelicRoute.Game;

internal static class WeaponSwap
{
    private const ushort MainHand = 0;
    private const ushort OffHand = 1;

    private static readonly TimeSpan NextPieceDelay = TimeSpan.FromMilliseconds(500);

    private static bool IsBlocked => Services.Condition.Any(
        ConditionFlag.InCombat,
        ConditionFlag.Casting,
        ConditionFlag.Unconscious,
        ConditionFlag.BetweenAreas,
        ConditionFlag.BetweenAreas51,
        ConditionFlag.Occupied,
        ConditionFlag.OccupiedInEvent,
        ConditionFlag.OccupiedInQuestEvent,
        ConditionFlag.OccupiedInCutSceneEvent,
        ConditionFlag.OccupiedSummoningBell,
        ConditionFlag.WatchingCutscene,
        ConditionFlag.Crafting,
        ConditionFlag.Gathering);

    public static void Equip(IReadOnlyList<uint> weapons, uint job)
    {
        if (IsBlocked)
        {
            Services.ToastGui.ShowError("Cannot change weapons right now.");
            return;
        }

        for (var i = 0; i < weapons.Count; i++)
        {
            var weapon = weapons[i];
            Services.Framework.RunOnTick(() => Equip(weapon, job), NextPieceDelay * i);
        }
    }

    private static unsafe void Equip(uint weapon, uint job)
    {
        // A weapon of another job would change the job.
        if (IsBlocked || !Services.PlayerState.IsLoaded || Services.PlayerState.ClassJob.RowId != job || GameState.FindWeapon(weapon) is not { } item || GameState.IsEquipped(weapon))
            return;

        var isOffHand = Services.DataManager.GetExcelSheet<Item>().GetRowOrDefault(weapon)?.EquipSlotCategory.ValueNullable is { MainHand: 0, OffHand: 1 };
        var result = InventoryManager.Instance()->MoveItemSlot((InventoryType)item.ContainerType, (ushort)item.InventorySlot, InventoryType.EquippedItems, isOffHand ? OffHand : MainHand, true);
        Diagnostics.Event($"equip {weapon} from {item.ContainerType} slot {item.InventorySlot}: {result}");
    }
}
