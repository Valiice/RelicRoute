using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace RelicRoute.Windows;

internal static class DiscordNotice
{
    public static void Draw(Configuration config, string title, string body, string joinLabel, float width, bool markNew)
    {
        bool joined, dismissed;
        using (new Theme.Panel(Theme.Discord, Theme.Discord with { W = 0.1f }, width))
        {
            ImGui.TextColored(Theme.Bright, title);
            if (markNew)
            {
                ImGui.SameLine();
                Theme.Pill("NEW", Theme.Discord, lineHeight: ImGui.GetTextLineHeight());
            }

            ImGui.TextColored(Theme.Muted, body);
            ImGui.Spacing();
            joined = Theme.DiscordButton(joinLabel);
            ImGui.SameLine();
            dismissed = ImGui.Button("Dismiss");
        }

        if (joined)
            Util.OpenLink(Theme.DiscordLink);
        if (!joined && !dismissed)
            return;

        config.DiscordNoticeDismissed = true;
        config.Save();
        Diagnostics.Event(joined ? "discord notice: joined" : "discord notice: dismissed");
    }
}
