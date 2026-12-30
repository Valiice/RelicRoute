using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Utility;

namespace RelicRoute.Windows;

internal static class Theme
{
    public const ImGuiWindowFlags CardFlags =
        ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar;

    public static readonly Vector4 Background = new(0.08f, 0.09f, 0.12f, 0.95f);
    public static readonly Vector4 Track = new(1f, 1f, 1f, 0.08f);
    public static readonly Vector4 Hover = new(1f, 1f, 1f, 0.16f);
    public static readonly Vector4 Pressed = new(1f, 1f, 1f, 0.24f);
    public static readonly Vector4 Bright = new(0.93f, 0.94f, 0.97f, 1f);
    public static readonly Vector4 Muted = new(0.56f, 0.59f, 0.66f, 1f);
    public static readonly Vector4 Amber = new(0.98f, 0.69f, 0.28f, 1f);
    public static readonly Vector4 Red = new(0.96f, 0.39f, 0.39f, 1f);
    public static readonly Vector4 Blue = new(0.48f, 0.68f, 0.98f, 1f);
    public static readonly Vector4 Green = new(0.42f, 0.83f, 0.56f, 1f);

    public const string DiscordLink = "https://discord.gg/hugEwtvCGM";
    public static readonly Vector4 Discord = new(0.345f, 0.396f, 0.949f, 1f);

    private const float Gap = 8;
    private const float RowGap = 4;
    private const float WindowRounding = 10;
    private const float PanelRounding = 8;
    private const float ControlRounding = 5;
    private const float ScrollbarSize = 10;
    private const float ScrollbarGap = 3;
    private const float AccentWidth = 3;
    private const int WindowStyles = 13;
    private const int WindowColors = 15;
    private static readonly Vector2 WindowPadding = new(14, 12);
    private static readonly Vector2 PanelPadding = new(12, 10);
    private static readonly Vector2 ControlPadding = new(8, 4);
    private static readonly Vector2 PillPadding = new(8, 2);
    private static readonly Vector4 Line = new(1f, 1f, 1f, 0.12f);
    private static readonly Vector4 Popup = Background with { W = 0.98f };

    private const string SupportLink = "https://ko-fi.com/valiice";
    private const string DiscordLogo = "discord.png";
    private static readonly Vector4 DiscordHovered = Discord with { W = 0.8f };
    private static readonly Vector4 DiscordActive = new(0.28f, 0.32f, 0.8f, 1f);
    private static readonly Vector4 Support = new(1.0f, 0.35f, 0.35f, 0.9f);
    private static readonly Vector4 SupportActive = new(1.0f, 0.25f, 0.25f, 1.0f);
    private static readonly Vector4 SupportHovered = new(1.0f, 0.35f, 0.35f, 0.75f);
    private static readonly string Cog = FontAwesomeIcon.Cog.ToIconString();
    private static readonly string Times = FontAwesomeIcon.Times.ToIconString();
    private static float supportWidth;
    private static float discordWidth;
    private static ISharedImmediateTexture? discordLogo;

    public static void PushWindow()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, WindowRounding * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, WindowPadding * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, PanelRounding * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, ControlRounding * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 0f);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, ControlPadding * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(Gap, RowGap) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(RowGap) * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.IndentSpacing, ImGui.GetTextLineHeight() + (Gap * scale));
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, ScrollbarSize * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, ScrollbarSize * scale);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Background);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, Popup);
        ImGui.PushStyleColor(ImGuiCol.Border, Line);
        ImGui.PushStyleColor(ImGuiCol.Text, Bright);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Amber);
        ImGui.PushStyleColor(ImGuiCol.FrameBg, Track);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Hover);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Pressed);
        ImGui.PushStyleColor(ImGuiCol.Button, Track);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Hover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Pressed);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, Hover);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, Pressed);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, Pressed);
    }

    public static void PopWindow()
    {
        ImGui.PopStyleColor(WindowColors);
        ImGui.PopStyleVar(WindowStyles);
    }

    public static bool Checkbox(string label, ref bool value)
    {
        using var style = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, Vector2.Zero);
        return ImGui.Checkbox(label, ref value);
    }

    public static ImRaii.TreeNodeDisposable Fold(string label)
    {
        using var style = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(Gap / 2 * ImGuiHelpers.GlobalScale, 0));
        return ImRaii.TreeNode(label, ImGuiTreeNodeFlags.NoTreePushOnOpen);
    }

    public static float PanelRight(float width) => width - (PanelPadding.X * ImGuiHelpers.GlobalScale);

    public static float PanelContentWidth(float width) => width - (((PanelPadding.X * 2) + AccentWidth) * ImGuiHelpers.GlobalScale);

    public static bool Header(string title, ref bool open, string closeHint, bool showLinks, string betaHint)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Muted, title);
        ImGui.SameLine();
        Pill("BETA", Amber, betaHint, ImGui.GetFrameHeight());
        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (ImGui.IsItemClicked())
            Util.OpenLink(DiscordLink);

        var style = ImGui.GetStyle();
        var width = (ImGui.GetFrameHeight() * 2) + style.ItemSpacing.X;
        if (showLinks)
            width += supportWidth + discordWidth + (style.ItemSpacing.X * 2);

        ImGui.SameLine();
        // Right-aligning before the Support width is known would widen the auto-sized window for good.
        if (!showLinks || supportWidth > 0)
            ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - style.WindowPadding.X - width));
        if (showLinks)
            DrawLinks();
        var settings = HeaderButton(Cog, "Settings");
        ImGui.SameLine();
        if (HeaderButton(Times, closeHint))
            open = false;
        return settings;
    }

    private static void DrawLinks()
    {
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Coffee, "Support", Support, SupportActive, SupportHovered))
            Util.OpenLink(SupportLink);
        supportWidth = ImGui.GetItemRectSize().X;
        ImGui.SameLine();
        if (DiscordButton("Discord"))
            Util.OpenLink(DiscordLink);
        discordWidth = ImGui.GetItemRectSize().X;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Join Vali's Plugins on Discord: help, ideas and release news.");
        ImGui.SameLine();
    }

    public static bool DiscordButton(string label)
    {
        var style = ImGui.GetStyle();
        var icon = ImGui.GetTextLineHeight();
        var size = new Vector2((style.FramePadding.X * 2) + icon + style.ItemInnerSpacing.X + ImGui.CalcTextSize(label).X, ImGui.GetFrameHeight());
        var min = ImGui.GetCursorScreenPos();
        bool clicked;
        using (ImRaii.PushId(label))
        using (ImRaii.PushColor(ImGuiCol.Button, Discord).Push(ImGuiCol.ButtonHovered, DiscordHovered).Push(ImGuiCol.ButtonActive, DiscordActive))
            clicked = ImGui.Button("##discord", size);

        discordLogo ??= Services.TextureProvider.GetFromManifestResource(typeof(Theme).Assembly, DiscordLogo);
        var draw = ImGui.GetWindowDrawList();
        var iconMin = min + style.FramePadding;
        draw.AddImage(discordLogo.GetWrapOrEmpty().Handle, iconMin, iconMin + new Vector2(icon));
        draw.AddText(iconMin + new Vector2(icon + style.ItemInnerSpacing.X, 0), ImGui.GetColorU32(Bright), label);
        return clicked;
    }

    public static bool HeaderButton(string icon, string hint)
    {
        bool clicked;
        var size = new Vector2(ImGui.GetFrameHeight());
        using (ImRaii.PushFont(UiBuilder.IconFont))
        using (ImRaii.PushColor(ImGuiCol.Button, Vector4.Zero).Push(ImGuiCol.Text, Muted))
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, Vector2.Zero))
            clicked = ImGui.Button(icon, size);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(hint);
        return clicked;
    }

    public static float PillWidth(string text) => ImGui.CalcTextSize(text).X + (PillPadding.X * 2 * ImGuiHelpers.GlobalScale);

    public static void Pill(string text, Vector4 color, string? hint = null, float? lineHeight = null)
    {
        var padding = PillPadding * ImGuiHelpers.GlobalScale;
        var size = ImGui.CalcTextSize(text) + (padding * 2);
        var line = lineHeight ?? size.Y;
        var min = ImGui.GetCursorScreenPos() + new Vector2(0, (line - size.Y) / 2);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, min + size, ImGui.GetColorU32(color with { W = 0.18f }), size.Y / 2);
        draw.AddText(min + padding, ImGui.GetColorU32(color), text);
        ImGui.Dummy(size with { Y = line });
        if (hint is not null && ImGui.IsItemHovered())
            ImGui.SetTooltip(hint);
    }

    public static void Bar(float fraction, Vector4 color, float? width = null)
    {
        var size = new Vector2(width ?? ImGui.GetContentRegionAvail().X, 4 * ImGuiHelpers.GlobalScale);
        var min = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, min + size, ImGui.GetColorU32(Track), size.Y / 2);
        draw.AddRectFilled(min, min + new Vector2(size.X * Math.Clamp(fraction, 0, 1), size.Y), ImGui.GetColorU32(color), size.Y / 2);
        ImGui.Dummy(size);
    }

    public readonly struct ScrollArea : IDisposable
    {
        public readonly bool Visible;

        // The scrollbar sits in the window padding, so cards keep the same margin on both sides.
        public ScrollArea(string id, float height = 0)
        {
            var min = ImGui.GetWindowPos();
            ImGui.PushClipRect(min, min + ImGui.GetWindowSize(), false);
            var width = ImGui.GetContentRegionAvail().X + ((ScrollbarSize + ScrollbarGap) * ImGuiHelpers.GlobalScale);
            this.Visible = ImGui.BeginChild(id, new Vector2(width, height));
        }

        public void Dispose()
        {
            ImGui.EndChild();
            ImGui.PopClipRect();
        }
    }

    public readonly struct Panel : IDisposable
    {
        private readonly Vector2 min;
        private readonly float width;
        private readonly Vector4 accent;
        private readonly Vector4 fill;

        public Panel(Vector4 accent, Vector4 fill, float width)
        {
            this.min = ImGui.GetCursorScreenPos();
            this.width = width;
            this.accent = accent;
            this.fill = fill;
            var draw = ImGui.GetWindowDrawList();
            draw.ChannelsSplit(2);
            draw.ChannelsSetCurrent(1);
            ImGui.SetCursorScreenPos(this.min + ((PanelPadding + new Vector2(AccentWidth, 0)) * ImGuiHelpers.GlobalScale));
            ImGui.BeginGroup();
            ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + PanelContentWidth(width));
        }

        public void Dispose()
        {
            ImGui.PopTextWrapPos();
            ImGui.EndGroup();
            var scale = ImGuiHelpers.GlobalScale;
            var rounding = PanelRounding * scale;
            var max = new Vector2(this.min.X + this.width, ImGui.GetItemRectMax().Y + (PanelPadding.Y * scale));
            var draw = ImGui.GetWindowDrawList();
            draw.ChannelsSetCurrent(0);
            draw.AddRectFilled(this.min, max, ImGui.GetColorU32(this.fill), rounding);
            draw.AddRectFilled(this.min, new Vector2(this.min.X + (AccentWidth * scale), max.Y), ImGui.GetColorU32(this.accent), rounding, ImDrawFlags.RoundCornersLeft);
            draw.ChannelsMerge();
            ImGui.SetCursorScreenPos(new Vector2(this.min.X, max.Y));
            ImGui.Dummy(new Vector2(this.width, (Gap - RowGap) * scale));
        }
    }
}
