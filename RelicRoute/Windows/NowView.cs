using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using RelicRoute.Core;
using RelicRoute.Fates;
using RelicRoute.Tracking;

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
            fates.ListAll(false);
            using (new Theme.Panel(Theme.Green, Theme.Track, width))
                ImGui.TextColored(Theme.Bright, "This relic is finished.");
            return;
        }

        var stage = texts.Stages[0];
        this.DrawQuests(width);
        this.DrawHeading(stage, width);
        widgets.TimeLeft(texts.StepTime, width);
        this.DrawBook(width);
        this.DrawRelayHint(width);
        this.DrawFatesHere(stage, width);
        foreach (var row in stage.Open)
        {
            if (row.Plan.Task.QuestToFinish == 0)
                this.DrawTask(row, width);
        }

        this.DrawDone(stage, width);
    }

    private void DrawHeading(StageRow stage, float width)
    {
        var ready = texts.HandIn is { IsTalk: true } || (stage.Open.Count == 0 && texts.Quests is null);
        using var panel = new Theme.Panel(ready ? Theme.Green : Theme.Amber, Theme.Track, width);
        widgets.WeaponIcon(stage.Plan.Stage);
        ImGui.SameLine();
        ImGui.TextColored(Theme.Muted, "Next weapon:");
        ImGui.SameLine();
        ImGui.TextColored(Theme.Bright, stage.Title);
        if (texts.MissingWeapon is { } missing)
        {
            Theme.Pill(missing, Theme.Red, "Progress for this step only counts with the weapon you are upgrading equipped.");
            this.DrawEquip("missing", sameLine: true);
        }

        if (tracker.Owned < 0)
            Widgets.Wrapped("Already further? Click the weapon you have in the row of steps above.", Theme.Blue);
        this.DrawTurnIn(ready);
        DrawTip(stage.Plan.Stage);
    }

    private static void DrawTip(Stage stage)
    {
        if (stage.Tip is null)
            return;
        using var node = ImRaii.TreeNode("Good to know", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (node)
            Widgets.Wrapped(stage.Tip, Theme.Muted);
    }

    private void DrawTurnIn(bool ready)
    {
        if (texts.HandIn is not { } turnIn)
            return;
        ImGui.TextColored(Theme.Bright, ready ? "Now:" : "When you have everything:");
        if (turnIn.At is { } spot)
        {
            widgets.TravelButton(spot, "turnin");
            ImGui.SameLine();
        }

        Widgets.Wrapped(turnIn.Text, ready ? Theme.Green : Theme.Muted);
        if (turnIn.Wear)
            this.DrawEquip("talk");
    }

    private void DrawQuests(float width)
    {
        if (texts.Quests is not { } rows)
            return;
        using var panel = new Theme.Panel(Theme.Blue, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, rows.Title);
        foreach (var row in rows.Quests)
        {
            using var id = ImRaii.PushId((int)row.Quest);
            if (row.At is { } spot)
            {
                widgets.TravelButton(spot, "quest");
                ImGui.SameLine();
            }

            Widgets.Wrapped(row.Text, Theme.Bright);
            if (row.Hint is { } hint)
                widgets.QuestHintLine(hint);
        }

        if (rows.Take is not { } take)
            return;
        Widgets.Wrapped(take, Theme.Amber);
        this.DrawEquip("take");
    }

    private void DrawEquip(string id, bool sameLine = false)
    {
        if (tracker.EquippableWeapons.Count == 0)
            return;
        using var scope = ImRaii.PushId(id);
        if (sameLine)
            ImGui.SameLine();
        if (ImGui.Button("Equip now"))
            tracker.EquipWeapons();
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
        if (row.Stored is not null)
            Widgets.Wrapped(row.Stored, Theme.Amber);
        if (row.Weapon is not null)
            Widgets.Wrapped(row.Weapon, !row.Plan.Task.Equip ? Theme.Green : tracker.NeedsEquip ? Theme.Red : Theme.Amber);
        if (row.Best is not null)
            widgets.SourceLine(row.Best, Theme.Bright);
        if (row.Best?.Hint is { } hint)
            Widgets.Wrapped(hint, Theme.Muted);
        if (row.Best is not null)
            this.DrawClosedDuty(row.Best.Source.Duty);
        foreach (var fate in row.Best?.Source.Fates ?? [])
        {
            using var fateId = ImRaii.PushId(fate.Id);
            widgets.FateButtons(fate);
        }

        if (row.Plan.Task.Tip is { } tip)
            Widgets.Wrapped(tip, Theme.Muted);
        this.DrawCounter(row);
        this.DrawChecks(row);
        this.DrawOthers(row);
    }

    private void DrawTitle(TaskRow row, float width)
    {
        this.DrawDoneBox(row.Plan);
        widgets.Item(row.Plan, row.Title, Theme.Bright);
        Widgets.RightAligned(row.Amount, Theme.Muted, width);
    }

    private void DrawDoneBox(TaskPlan plan)
    {
        var done = plan.Done;
        var detected = done && !tracker.Snapshot.Ticks.Contains(plan.Key);
        using (ImRaii.Disabled(detected))
        {
            if (ImGui.Checkbox("##handled", ref done))
                tracker.SetTick(plan.Key, done);
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(detected ? "Every part of this is done." : "Tick this if you already did it.");
        ImGui.SameLine();
    }

    private void DrawCounter(TaskRow row)
    {
        if (!row.Plan.Task.Manual || tracker.Snapshot.Exact.Contains(row.Plan.Task.Counter!))
            return;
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
            this.DrawCheckBox(Planner.CheckKey(row.Plan.Key, check), done);
            ImGui.SameLine();
            if (check.Duty != 0)
            {
                Widgets.DutyButton(check.Duty, "duty");
                ImGui.SameLine();
            }

            Widgets.Wrapped(check.Name, done ? Theme.Muted : Theme.Bright);
            if (!done)
                this.DrawClosedDuty(check.Duty);
        }
    }

    private void DrawClosedDuty(uint duty)
    {
        if (texts.ClosedDuties.TryGetValue(duty, out var hint))
            widgets.QuestHintLine(hint);
    }

    private void DrawCheckBox(string key, bool done)
    {
        var seen = done && !tracker.Snapshot.Ticks.Contains(key);
        using (ImRaii.Disabled(seen))
        {
            if (ImGui.Checkbox("##done", ref done))
                tracker.SetTick(key, done);
        }

        if (seen && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("The game says this is done.");
    }

    private void DrawOthers(TaskRow row)
    {
        if (row.Others.Count == 0)
            return;
        using var node = ImRaii.TreeNode("Other ways", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (!node)
            return;
        foreach (var group in row.Others)
        {
            if (group.Title is null)
            {
                this.DrawOther(row, group.Rows[0]);
                continue;
            }

            using var duties = ImRaii.TreeNode(group.Title, ImGuiTreeNodeFlags.NoTreePushOnOpen);
            if (!duties)
                continue;
            using var indent = ImRaii.PushIndent();
            foreach (var other in group.Rows)
                this.DrawOther(row, other);
        }
    }

    private void DrawOther(TaskRow row, SourceRow other)
    {
        using var id = ImRaii.PushId(other.Index);
        if (ImGui.SmallButton("Use"))
            tracker.Choose(row.Plan, other.Source);
        ImGui.SameLine();
        widgets.SourceLine(other, Theme.Muted);
    }

    private void DrawBook(float width)
    {
        if (texts.Book is not { } book)
            return;

        using var id = ImRaii.PushId("book");
        using var panel = new Theme.Panel(Theme.Amber, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, book.Name);
        PartTitle(book.Fates);
        foreach (var fate in book.Fates.Open)
            this.DrawBookFate(fate);

        PartTitle(book.Dungeons);
        foreach (var row in book.Dungeons.Open)
        {
            using var dungeonId = ImRaii.PushId(row.Dungeon.Name);
            Widgets.DutyButton(row.Dungeon.Duty, row.Dungeon.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, row.Text);
            this.DrawClosedDuty(row.Dungeon.Duty);
        }

        PartTitle(book.Leves);
        foreach (var row in book.Leves.Open)
        {
            widgets.TravelButton(row.Leve.At, row.Leve.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, row.Leve.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, row.Text);
        }

        PartTitle(book.Monsters);
        foreach (var row in book.Monsters.Open)
        {
            widgets.TravelButton(row.Monster.At, row.Monster.Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Bright, row.Text);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Muted, row.Monster.At.Name);
        }
    }

    private static void PartTitle<T>(BookPart<T> part) => ImGui.TextColored(part.Open.Count == 0 ? Theme.Green : Theme.Amber, part.Title);

    private void DrawBookFate(FateSpot fate)
    {
        using var id = ImRaii.PushId(fate.Id);
        widgets.FateButtons(fate);
        using var indent = ImRaii.PushIndent();
        if (fate.Tip is not null)
            Widgets.Wrapped(fate.Tip, Theme.Muted);
        if (fate.StartsAfter is not { } first)
            return;
        ImGui.TextColored(Theme.Amber, "Only starts after this one succeeds:");
        this.DrawBookFate(first);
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
        foreach (var row in stage.Done)
        {
            if (row.Stored is null)
                continue;
            ImGui.TextColored(Theme.Bright, row.Title);
            ImGui.SameLine();
            Widgets.Wrapped(row.Stored, Theme.Amber);
        }

        using var node = ImRaii.TreeNode("Done or already yours", ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (!node)
            return;
        foreach (var row in stage.Done)
        {
            using var id = ImRaii.PushId(row.Plan.Key);
            this.DrawDoneBox(row.Plan);
            widgets.Item(row.Plan, row.Title, Theme.Green);
            if (tracker.Snapshot.Ticks.Contains(row.Plan.Key))
                continue;
            using var indent = ImRaii.PushIndent();
            this.DrawCounter(row);
            this.DrawChecks(row);
        }
    }
}
