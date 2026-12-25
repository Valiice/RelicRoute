using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using RelicRoute.Core;

namespace RelicRoute.Windows;

internal sealed class NowView(Tracker tracker, FateWatch fates, Texts texts, Widgets widgets)
{
    private const float CounterWidth = 110;
    private const int CounterStep = 1;
    private const int CounterFastStep = 100;

    public void Draw(float width)
    {
        if (texts.Stages.Count == 0)
        {
            using (new Theme.Panel(Theme.Green, Theme.Track, width))
                ImGui.TextColored(Theme.Bright, "This relic is finished.");
            return;
        }

        var stage = texts.Stages[0];
        this.DrawHeading(stage, width);
        widgets.TimeLeft(texts.StepTime, width);
        this.DrawQuests(stage, width);
        this.DrawBook(width);
        this.DrawRelayHint(width);
        this.DrawFatesHere(stage, width);
        foreach (var row in stage.Open)
        {
            if (row.Plan.Task.QuestStep == 0)
                this.DrawTask(row, width);
        }

        this.DrawDone(stage, width);
    }

    private void DrawHeading(StageRow stage, float width)
    {
        using var panel = new Theme.Panel(stage.Open.Count == 0 ? Theme.Green : Theme.Amber, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, stage.Title);
        if (tracker.NeedsEquip)
            Theme.Pill("weapon not equipped", Theme.Red, "Progress for this step only counts with the current relic equipped.");
        if (stage.Plan.Stage.Tip is { } tip)
            Widgets.Wrapped(tip, Theme.Muted);
        if (stage.Plan.Stage.TurnIn is not { } turnIn)
            return;
        if (turnIn.At is { } spot)
        {
            widgets.TravelButton(spot, "turnin");
            ImGui.SameLine();
        }

        Widgets.Wrapped(turnIn.Text, stage.Open.Count == 0 ? Theme.Green : Theme.Muted);
    }

    private void DrawQuests(StageRow stage, float width)
    {
        if (!stage.HasOpenQuests)
            return;
        using var panel = new Theme.Panel(Theme.Blue, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, "Quests to do");
        foreach (var row in stage.Open)
        {
            if (row.Plan.Task.QuestStep == 0 || row.Best is null)
                continue;
            using var id = ImRaii.PushId(row.Plan.Key);
            if (row.Best.Source.At is { } spot)
            {
                widgets.TravelButton(spot, "quest");
                ImGui.SameLine();
            }

            ImGui.TextColored(Theme.Bright, row.Title);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, row.Best.Text);
        }
    }

    private void DrawRelayHint(float width)
    {
        var sonar = tracker.Sonar;
        if (fates.Watching.Count == 0 || sonar.State == SonarState.Ready)
            return;
        using var panel = new Theme.Panel(Theme.Amber, Theme.Track, width);
        if (sonar.State != SonarState.NotReporting)
        {
            Widgets.Wrapped("You only hear about FATEs in the zone you are in. The Sonar plugin finds them everywhere.", Theme.Muted);
            if (sonar.State == SonarState.Off && ImGui.Button("Turn on Sonar"))
                SonarLink.TurnOn();
            if (sonar.State == SonarState.NotInstalled && ImGui.Button("Get Sonar"))
                SonarLink.OpenInstaller();
            return;
        }

        Widgets.Wrapped("Sonar does not report these FATEs yet. Click a name to copy it, search for it on the Fates tab in Sonar and tick Chat.", Theme.Muted);
        foreach (var name in sonar.Missing)
        {
            if (ImGui.Selectable(name))
                ImGui.SetClipboardText(name);
        }

        if (sonar.OwnWorldOnly)
            Widgets.Wrapped("Sonar only reports your own world. Set Default Report Jurisdiction to Data Center on the same tab to hear about more FATEs.", Theme.Muted);
        if (ImGui.Button("Open Sonar"))
            SonarLink.OpenSettings();
    }

    private void DrawTask(TaskRow row, float width)
    {
        using var id = ImRaii.PushId(row.Plan.Key);
        using var panel = new Theme.Panel(Theme.Blue, Theme.Track, width);
        this.DrawTitle(row, width);
        if (row.Plan.Need > 1)
            Theme.Bar(row.Fraction, Theme.Blue, width - (Theme.PanelPadding * 2 * ImGuiHelpers.GlobalScale));
        if (row.AskedBy is not null)
            ImGui.TextColored(Theme.Muted, row.AskedBy);
        if (row.Locked is not null)
            Widgets.Wrapped(row.Locked, Theme.Amber);
        if (row.Weapon is not null)
            Widgets.Wrapped(row.Weapon, !row.Plan.Task.Equip ? Theme.Green : tracker.NeedsEquip ? Theme.Red : Theme.Amber);
        if (row.Best is not null)
            widgets.SourceLine(row.Best, Theme.Bright);
        foreach (var fate in row.Best?.Source.Fates ?? [])
        {
            using var fateId = ImRaii.PushId(fate.Id);
            widgets.FateButtons(fate);
        }

        if (row.Plan.Task.Tip is { } tip)
            Widgets.Wrapped(tip, Theme.Muted);
        if (row.Plan.Task.Manual)
            this.DrawCounter(row);
        this.DrawChecks(row);
        this.DrawOthers(row);
    }

    private void DrawTitle(TaskRow row, float width)
    {
        widgets.Item(row.Plan, row.Title, Theme.Bright);
        Widgets.RightAligned(row.Amount, Theme.Muted, width);
    }

    private void DrawCounter(TaskRow row)
    {
        var value = row.Plan.Have;
        ImGui.SetNextItemWidth(CounterWidth * ImGuiHelpers.GlobalScale);
        ImGui.InputInt("done so far", ref value, CounterStep, CounterFastStep);
        if (ImGui.IsItemDeactivatedAfterEdit() || (value != row.Plan.Have && !ImGui.IsItemActive()))
            tracker.SetCounter(row.Plan, value);
    }

    private void DrawChecks(TaskRow row)
    {
        foreach (var check in row.Plan.Task.Checks)
        {
            using var id = ImRaii.PushId(check.Name);
            var done = row.Plan.ChecksDone.Contains(check);
            if (ImGui.Checkbox("##done", ref done))
                tracker.SetTick(Planner.CheckKey(row.Plan.Key, check), done);
            ImGui.SameLine();
            if (check.Duty != 0)
            {
                Widgets.DutyButton(check.Duty, "duty");
                ImGui.SameLine();
            }

            Widgets.Wrapped(check.Name, done ? Theme.Muted : Theme.Bright);
        }
    }

    private void DrawOthers(TaskRow row)
    {
        if (row.Others.Count == 0)
            return;
        using var node = ImRaii.TreeNode("Other ways", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (!node)
            return;
        foreach (var other in row.Others)
        {
            using var id = ImRaii.PushId(other.Index);
            if (ImGui.SmallButton("Use"))
                tracker.Choose(row.Plan, other.Source);
            ImGui.SameLine();
            widgets.SourceLine(other, Theme.Muted);
        }
    }

    private void DrawBook(float width)
    {
        if (tracker.Book is not { } active || tracker.Relic.Id != "zodiac")
            return;

        using var id = ImRaii.PushId("book");
        using var panel = new Theme.Panel(Theme.Amber, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, active.Book.Name);
        foreach (var row in texts.Monsters)
        {
            widgets.TravelButton(row.Monster.At, row.Monster.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, row.Text);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, row.Monster.At.Name);
        }

        for (var i = 0; i < active.Book.Fates.Count; i++)
        {
            if (active.FatesDone[i])
                continue;
            using var row = ImRaii.PushId(active.Book.Fates[i].Id);
            widgets.FateButtons(active.Book.Fates[i]);
        }

        for (var i = 0; i < active.Book.Dungeons.Count; i++)
        {
            if (active.DungeonsDone[i])
                continue;
            Widgets.DutyButton(active.Book.Dungeons[i].Duty, active.Book.Dungeons[i].Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, active.Book.Dungeons[i].Name);
        }

        for (var i = 0; i < active.Book.Leves.Count; i++)
        {
            if (active.LevesDone[i])
                continue;
            var leve = active.Book.Leves[i];
            widgets.TravelButton(leve.At, leve.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, leve.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, leve.At.Name);
        }
    }

    private void DrawFatesHere(StageRow stage, float width)
    {
        var wanted = AnyFateHereCounts(stage);
        fates.ListAll(wanted);
        if (!wanted || fates.Here.Count == 0)
            return;

        using var id = ImRaii.PushId("here");
        using var panel = new Theme.Panel(Theme.Green, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, "FATEs up in this zone");
        foreach (var fate in fates.Here)
        {
            using var row = ImRaii.PushId(fate.Id);
            widgets.TravelButton(fate.At, "live");
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, fate.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, fate.Status);
        }
    }

    private static bool AnyFateHereCounts(StageRow stage)
    {
        var territory = Services.ClientState.TerritoryType;
        foreach (var row in stage.Open)
        {
            if (row.Best is { Source: { Via: "fates", At: { } spot } } && spot.Territory == territory)
                return true;
        }

        return false;
    }

    private void DrawDone(StageRow stage, float width)
    {
        if (stage.Done.Count == 0)
            return;
        using var panel = new Theme.Panel(Theme.Green, Theme.Track, width);
        using var node = ImRaii.TreeNode("Done or in your bags", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (!node)
            return;
        foreach (var row in stage.Done)
        {
            using var id = ImRaii.PushId(row.Plan.Key);
            widgets.Item(row.Plan, row.Title, Theme.Green);
        }
    }
}
