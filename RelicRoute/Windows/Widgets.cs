using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using RelicRoute.Core;
using RelicRoute.Fates;
using RelicRoute.Game;
using RelicRoute.Navigation;
using RelicRoute.Tracking;

namespace RelicRoute.Windows;

internal sealed class Widgets(Travel travel, Tracker tracker, FateWatch fates)
{
    public const string WeaponSeen = "RelicRoute sees this weapon, or a later one, in your bags, saddlebag or on a retainer.";

    private const float TooltipWidth = 320;
    private const float WeaponPictureSize = 40;
    private const uint JobIcons = 62100;
    private static readonly TimeSpan DescribeInterval = TimeSpan.FromSeconds(1);
    private static readonly string Map = FontAwesomeIcon.MapMarkerAlt.ToIconString();
    private static readonly string Door = FontAwesomeIcon.DoorOpen.ToIconString();
    private static readonly string Eye = FontAwesomeIcon.Eye.ToIconString();
    private static readonly string EyeOff = FontAwesomeIcon.EyeSlash.ToIconString();

    private Spot? described;
    private string description = string.Empty;
    private DateTime describeAgain;

    public static bool IconButton(string icon, string id, Vector4 color)
    {
        var size = new Vector2(ImGui.GetTextLineHeight());
        using var pushed = ImRaii.PushId(id);
        using var font = ImRaii.PushFont(UiBuilder.IconFont);
        using var colors = ImRaii.PushColor(ImGuiCol.Text, color).Push(ImGuiCol.Button, Vector4.Zero);
        using var style = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, Vector2.Zero);
        return ImGui.Button(icon, size);
    }

    public static void Wrapped(string text, Vector4 color)
    {
        using var pushed = ImRaii.PushColor(ImGuiCol.Text, color);
        ImGui.TextWrapped(text);
    }

    public static void RightAligned(string text, Vector4 color, float panelWidth)
    {
        var edge = Theme.PanelRight(panelWidth);
        ImGui.SameLine();
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), edge - ImGui.CalcTextSize(text).X));
        ImGui.TextColored(color, text);
    }

    public void Item(TaskPlan plan, string title, Vector4 color)
    {
        var item = plan.Task.Item;
        if (item == 0)
        {
            ImGui.TextColored(color, title);
            return;
        }

        using (ImRaii.Group())
        {
            ItemIcon(item);
            ImGui.SameLine();
            ImGui.TextColored(color, title);
        }

        if (ImGui.IsItemHovered())
            this.ItemTooltip(plan);
        this.ItemMenu(plan);
    }

    public void CurrencyIcon(uint currency)
    {
        ItemIcon(currency);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"{ItemTable.Currency(currency)}: you have {tracker.Snapshot.Items.GetValueOrDefault(currency):N0}");
    }

    public void TimeLeft(TimeRow? row, float width)
    {
        if (row is null)
            return;
        using var panel = new Theme.Panel(Theme.Green, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, row.Pace);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(row.PaceHint);
        ImGui.TextColored(Theme.Green, row.Fastest);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(row.FastestHint);
        foreach (var wait in row.Waits)
        {
            this.CurrencyIcon(wait.Currency);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, wait.Text);
            if (wait.Duty == 0)
                continue;
            using var id = ImRaii.PushId((int)wait.Currency);
            DutyButton(wait.Duty, "farm");
            ImGui.SameLine();
            Wrapped(wait.Tip, Theme.Blue);
        }

        if (row.Runs is not null)
            ImGui.TextColored(Theme.Muted, row.Runs);
        if (row.Uncounted is not null)
            Wrapped(row.Uncounted, Theme.Muted);
    }

    private void ItemTooltip(TaskPlan plan)
    {
        var info = ItemTable.Info(plan.Task.Item);
        using var tooltip = ImRaii.Tooltip();
        using var wrap = ImRaii.TextWrapPos(TooltipWidth * ImGuiHelpers.GlobalScale);
        ItemIcon(plan.Task.Item);
        ImGui.SameLine();
        ImGui.TextColored(Theme.Bright, info.Name);
        ImGui.TextColored(plan.Done ? Theme.Green : Theme.Amber, $"You have {tracker.Snapshot.Items.GetValueOrDefault(plan.Task.Item):N0}, still needed {plan.Remaining:N0}");
        if (info.Description.Length > 0)
            Wrapped(info.Description, Theme.Muted);
        ImGui.TextColored(Theme.Blue, "Right-click for more");
    }

    private void ItemMenu(TaskPlan plan)
    {
        using var menu = ImRaii.ContextPopupItem("item");
        if (!menu)
            return;
        var item = plan.Task.Item;
        var info = ItemTable.Info(item);
        if (!info.IsKeyItem && ImGui.Selectable("Find in my bags and retainers"))
            GameState.FindItem(item);
        if (info.HasRecipe && ImGui.Selectable("Show the recipe"))
            GameState.ShowRecipe(item);
        if (!info.IsKeyItem && ImGui.Selectable("Print a link in my chat"))
            Services.ChatGui.Print(SeString.CreateItemLink(item), "RelicRoute");
        if (ImGui.Selectable("Copy the name"))
            ImGui.SetClipboardText(info.Name);
        ImGui.Separator();
        var ticked = tracker.Snapshot.Ticks.Contains(plan.Key);
        if (ImGui.Selectable(ticked ? "Not done after all" : "I already did this"))
            tracker.SetTick(plan.Key, !ticked);
    }

    public static void JobIcon(uint job, float size) => Icon(JobIcons + job, size);

    public static void RelicIcon(Relic relic, uint job)
    {
        var weapons = relic.Stages[^1].Weapons;
        ItemIcon((weapons.TryGetValue(job, out var own) ? own : weapons.Values.First())[0]);
    }

    public void WeaponIcon(Stage stage)
    {
        var weapon = this.Weapon(stage);
        ItemIcon(weapon);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(ItemTable.Info(weapon).Name);
    }

    public void WeaponTooltip(Stage stage, string hint)
    {
        var weapon = this.Weapon(stage);
        using var tooltip = ImRaii.Tooltip();
        Icon(ItemTable.Icon(weapon), WeaponPictureSize * ImGuiHelpers.GlobalScale);
        ImGui.SameLine();
        ImGui.TextColored(Theme.Bright, ItemTable.Info(weapon).Name);
        ImGui.TextColored(Theme.Muted, hint);
    }

    private uint Weapon(Stage stage) => stage.Weapons[tracker.Job][0];

    private static void ItemIcon(uint item) => Icon(ItemTable.Icon(item), ImGui.GetTextLineHeight());

    private static void Icon(uint icon, float size) =>
        ImGui.Image(Services.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty().Handle, new Vector2(size));

    public void TravelButton(Spot spot, string id, IReadOnlyCollection<uint>? items = null)
    {
        if (IconButton(Map, id, Theme.Blue))
            travel.Go(spot, items);
        if (!ImGui.IsItemHovered())
            return;
        ImGui.SetTooltip(this.Describe(spot));
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            travel.ShowOnMap(spot, items);
    }

    private string Describe(Spot spot)
    {
        if (spot != this.described || DateTime.UtcNow > this.describeAgain)
        {
            this.described = spot;
            this.description = travel.Describe(spot);
            this.describeAgain = DateTime.UtcNow + DescribeInterval;
        }

        return this.description;
    }

    public void QuestHintLine(QuestHint hint)
    {
        if (hint.At is { } spot)
        {
            this.TravelButton(spot, "hint");
            ImGui.SameLine();
        }

        Wrapped(hint.Text, Theme.Amber);
    }

    public static void DutyButton(uint duty, string id)
    {
        if (IconButton(Door, id, Theme.Blue))
            Travel.OpenDuty(duty);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Open in the Duty Finder");
    }

    public void FateButtons(FateSpot fate)
    {
        this.TravelButton(fate.At, "go");
        ImGui.SameLine();
        var watching = fates.IsWatching(fate.Id);
        var automatic = watching && !tracker.IsPicked(fate.Id);
        if (IconButton(watching ? Eye : EyeOff, "watch", watching ? Theme.Amber : Theme.Muted) && !automatic)
            tracker.ToggleFate(fate.Id);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(automatic ? "Watched automatically because this step needs it." : watching ? "Watching. Click to stop." : "Watch this FATE and mark it when it spawns.");
        ImGui.SameLine();
        var up = fates.IsUp(fate.Id);
        ImGui.TextColored(up ? Theme.Green : Theme.Bright, fate.At.Name);
        ImGui.SameLine();
        ImGui.TextColored(up ? Theme.Green : Theme.Muted, up ? "up now" : fate.At.Zone);
    }

    public void SourceLine(SourceRow row, Vector4 color)
    {
        using var id = ImRaii.PushId(row.Index);
        if (row.Source.Duty != 0)
        {
            DutyButton(row.Source.Duty, "duty");
            ImGui.SameLine();
        }
        else if (row.At is { } spot)
        {
            this.TravelButton(spot, "travel", row.Items);
            ImGui.SameLine();
        }

        if (row.Source.Currency != 0)
        {
            this.CurrencyIcon(row.Source.Currency);
            ImGui.SameLine();
        }

        Wrapped(row.Text, color);
        if (row.Hint is not null && ImGui.IsItemHovered())
            ImGui.SetTooltip(row.Hint);
    }
}
