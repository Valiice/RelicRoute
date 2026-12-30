using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using RelicRoute.Core;
using RelicRoute.Tracking;

namespace RelicRoute.Windows;

internal sealed class PlanViews(Tracker tracker, Texts texts, Widgets widgets)
{
    public void DrawBuyAhead(float width)
    {
        if (texts.BuyAhead.Count == 0)
        {
            using var nothing = new Theme.Panel(Theme.Green, Theme.Track, width);
            ImGui.TextColored(Theme.Bright, "Nothing left to buy for this relic.");
        }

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
                Theme.Pill("spend soon", Theme.Amber, "You are close to the cap.", ImGui.GetTextLineHeight());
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

        this.DrawFinishedSteps(width);
        foreach (var stage in texts.Stages)
        {
            using var id = ImRaii.PushId(stage.Title);
            using var panel = new Theme.Panel(stage.Open.Count == 0 ? Theme.Green : Theme.Blue, Theme.Track, width);
            this.DrawStepBox(stage.Plan.Index);
            widgets.WeaponIcon(stage.Plan.Stage);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, stage.Title);
            foreach (var quest in stage.ByQuest)
                this.DrawQuestTasks(quest, width);

            foreach (var row in stage.Done)
            {
                using var task = ImRaii.PushId(row.Plan.Key);
                widgets.Item(row.Plan, row.Title, Theme.Green);
                Widgets.RightAligned(row.Amount.Length > 0 ? row.Amount : "done", Theme.Green, width);
                if (row.Stored is not null)
                    Widgets.Wrapped(row.Stored, Theme.Amber);
            }
        }
    }

    private void DrawQuestTasks(QuestTasks quest, float width)
    {
        ImGui.Spacing();
        if (quest.Title is not null)
            Widgets.Wrapped(quest.Title, Theme.Blue);
        using var indent = ImRaii.PushIndent(1, condition: quest.Title is not null);
        foreach (var row in quest.Rows)
        {
            using var task = ImRaii.PushId(row.Plan.Key);
            widgets.Item(row.Plan, row.Title, Theme.Bright);
            Widgets.RightAligned(row.Amount, Theme.Muted, width);
            if (row.Stored is not null)
                Widgets.Wrapped(row.Stored, Theme.Amber);
            if (row.Best is not null)
                widgets.SourceLine(row.Best, Theme.Muted);
            DrawChecks(row.Plan);
        }
    }

    private static void DrawChecks(TaskPlan plan)
    {
        if (plan.Task.Checks.Count < 2)
            return;
        using var node = Theme.Fold($"Show all {plan.Task.Checks.Count}");
        if (!node)
            return;
        foreach (var check in plan.Task.Checks)
        {
            using var id = ImRaii.PushId(check.Name);
            if (check.Duty != 0)
            {
                Widgets.DutyButton(check.Duty, "duty");
                ImGui.SameLine();
            }

            Widgets.Wrapped(check.Name, plan.ChecksDone.Contains(check) ? Theme.Green : Theme.Muted);
        }
    }

    private void DrawFinishedSteps(float width)
    {
        if (tracker.Owned < 0)
            return;
        using var panel = new Theme.Panel(Theme.Green, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, "Steps you finished");
        for (var i = 0; i <= tracker.Owned; i++)
        {
            using var id = ImRaii.PushId(i);
            this.DrawStepBox(i);
            widgets.WeaponIcon(tracker.Relic.Stages[i]);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Green, tracker.Relic.Stages[i].Name);
        }
    }

    private void DrawStepBox(int step)
    {
        var done = step <= tracker.Owned;
        var held = step <= tracker.Held;
        using (ImRaii.Disabled(held))
        {
            if (Theme.Checkbox("##step", ref done))
                tracker.SetOwned(done ? step : step - 1);
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(held ? Widgets.WeaponSeen : "Tick this if you already have this weapon. That also ticks the steps before it.");
        ImGui.SameLine();
    }

    private void DrawPurchase(PurchaseRow row, float width)
    {
        using var id = ImRaii.PushId(row.Purchase.Task.Key);
        ImGui.Spacing();
        widgets.Item(row.Purchase.Task, row.Title, Theme.Bright);
        var color = row.Purchase.Affordable > 0 ? Theme.Green : Theme.Amber;
        Widgets.RightAligned(row.Verdict, color, width);
        if (row.Purchase.Task.Place(row.Purchase.Source) is { } spot)
        {
            widgets.TravelButton(spot, "buy", row.Items);
            ImGui.SameLine();
        }

        Widgets.Wrapped(row.Detail, Theme.Muted);
    }
}
