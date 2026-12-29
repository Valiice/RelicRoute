using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using FFXIVClientStructs.FFXIV.Common.Math;
using FFXIVClientStructs.FFXIV.Component.GUI;
using RelicRoute.Core;
using Vector2 = System.Numerics.Vector2;

namespace RelicRoute.Windows;

// Draws over the shop instead of adding to it, so the game's own window stays untouched.
internal static unsafe class ShopMarker
{
    private const float Fill = 0.25f;
    private const float Rounding = 4;
    private const float Thickness = 2;
    private const int FirstComponentType = 1000;
    private static readonly string[] Shops =
        ["SelectString", "SelectIconString", "Shop", "ShopExchangeCurrency", "ShopExchangeItem", "InclusionShop", "GrandCompanyExchange"];

    public static void Draw(IReadOnlyList<byte[]> labels)
    {
        foreach (var name in Shops)
        {
            var addon = Find(name);
            if (addon != null)
                MarkRows(ref addon->UldManager, null, labels);
        }
    }

    public static bool IsShopOpen()
    {
        foreach (var name in Shops)
        {
            if (Find(name) != null)
                return true;
        }

        return false;
    }

    private static AtkUnitBase* Find(string name)
    {
        var addon = Services.GameGui.GetAddonByName<AtkUnitBase>(name);
        return addon != null && addon->IsReady && addon->IsVisible ? addon : null;
    }

    private static void MarkRows(ref AtkUldManager parts, AtkResNode* list, IReadOnlyList<byte[]> labels)
    {
        for (var i = 0; i < parts.NodeListCount && parts.NodeList != null; i++)
        {
            var node = parts.NodeList[i];
            if (node == null || (int)node->Type < FirstComponentType || !IsShown(node))
                continue;
            var component = ((AtkComponentNode*)node)->Component;
            if (component == null)
                continue;
            switch (component->GetComponentType())
            {
                case ComponentType.ListItemRenderer when Shows(ref component->UldManager, labels):
                    Mark(node, list);
                    break;
                case ComponentType.List or ComponentType.TreeList:
                    MarkRows(ref component->UldManager, node, labels);
                    break;
                case ComponentType.DropDownList:
                    MarkRows(ref component->UldManager, list, labels);
                    break;
            }
        }
    }

    private static bool IsShown(AtkResNode* node)
    {
        for (; node != null; node = node->ParentNode)
        {
            if (!node->IsVisible())
                return false;
        }

        return true;
    }

    private static bool Shows(ref AtkUldManager row, IReadOnlyList<byte[]> labels)
    {
        for (var i = 0; i < row.NodeListCount && row.NodeList != null; i++)
        {
            var node = row.NodeList[i];
            if (node == null || node->Type != NodeType.Text || !node->IsVisible())
                continue;
            var shown = ((AtkTextNode*)node)->NodeText.AsSpan();
            foreach (var label in labels)
            {
                if (ShopLabel.Matches(shown, label))
                    return true;
            }
        }

        return false;
    }

    private static void Mark(AtkResNode* row, AtkResNode* list)
    {
        Bounds bounds;
        row->GetBounds(&bounds);
        var (top, bottom) = (bounds.Pos1.Y, bounds.Pos2.Y);
        if (list != null)
        {
            Bounds visible;
            list->GetBounds(&visible);
            top = Math.Max(top, visible.Pos1.Y);
            bottom = Math.Min(bottom, visible.Pos2.Y);
        }

        if (bottom <= top)
            return;
        var origin = ImGuiHelpers.MainViewport.Pos;
        var from = origin + new Vector2(bounds.Pos1.X, top);
        var to = origin + new Vector2(bounds.Pos2.X, bottom);
        var canvas = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
        var rounding = Rounding * ImGuiHelpers.GlobalScale;
        canvas.AddRectFilled(from, to, ImGui.GetColorU32(Theme.Red with { W = Fill }), rounding);
        canvas.AddRect(from, to, ImGui.GetColorU32(Theme.Red), rounding, ImDrawFlags.None, Thickness * ImGuiHelpers.GlobalScale);
    }
}
