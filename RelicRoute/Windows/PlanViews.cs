using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace RelicRoute.Windows;

internal sealed class PlanViews(Texts texts, Widgets widgets)
{
    public void DrawBuyAhead(float width)
    {
        if (texts.BuyAhead.Count == 0)
            ImGui.TextColored(Theme.Muted, "Nothing left to buy for this relic.");

        foreach (var currency in texts.BuyAhead)
        {
            using var id = ImRaii.PushId((int)currency.Currency);
            using var panel = new Theme.Panel(currency.NearCap ? Theme.Amber : Theme.Blue, Theme.Track, width);
            widgets.CurrencyIcon(currency.Currency);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, currency.Title);
            if (currency.NearCap)
            {
                ImGui.SameLine();
                Theme.Pill("spend soon", Theme.Amber, "You are close to the cap.");
            }

            foreach (var row in currency.Purchases)
                this.DrawPurchase(row, width);
        }

        if (texts.Waits.Count == 0)
            return;
        using var waits = new Theme.Panel(Theme.Amber, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, "Do not farm these yet");
        foreach (var wait in texts.Waits)
        {
            ImGui.TextColored(Theme.Amber, wait.Title);
            foreach (var task in wait.Tasks)
            {
                using var id = ImRaii.PushId(task.Key);
                widgets.Item(task, task.Task.Name, Theme.Muted);
            }
        }
    }

    public void DrawRoute(float width)
    {
        widgets.TimeLeft(texts.RouteTime, width);
        if (texts.Totals.Count > 0)
        {
            using var panel = new Theme.Panel(Theme.Amber, Theme.Track, width);
            ImGui.TextColored(Theme.Bright, "Total cost from here");
            foreach (var total in texts.Totals)
            {
                widgets.CurrencyIcon(total.Currency);
                ImGui.SameLine();
                ImGui.TextColored(Theme.Muted, total.Text);
            }
        }

        foreach (var stage in texts.Stages)
        {
            using var id = ImRaii.PushId(stage.Title);
            using var panel = new Theme.Panel(stage.Open.Count == 0 ? Theme.Green : Theme.Blue, Theme.Track, width);
            ImGui.TextColored(Theme.Bright, stage.Title);
            foreach (var row in stage.Open)
            {
                using var task = ImRaii.PushId(row.Plan.Key);
                widgets.Item(row.Plan, row.Title, Theme.Bright);
                Widgets.RightAligned(row.Amount, Theme.Muted, width);
                if (row.Best is not null)
                    widgets.SourceLine(row.Best, Theme.Muted);
            }
        }
    }

    private void DrawPurchase(PurchaseRow row, float width)
    {
        using var id = ImRaii.PushId(row.Purchase.Task.Key);
        widgets.Item(row.Purchase.Task, row.Title, Theme.Bright);
        var color = row.Purchase.Affordable > 0 ? Theme.Green : Theme.Amber;
        Widgets.RightAligned(row.Verdict, color, width);
        if (row.Purchase.Source.At is { } spot)
        {
            widgets.TravelButton(spot, "buy");
            ImGui.SameLine();
        }

        Widgets.Wrapped(row.Detail, Theme.Muted);
    }
}
