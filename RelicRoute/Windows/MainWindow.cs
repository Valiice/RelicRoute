using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;
using RelicRoute.Core;
using RelicRoute.Fates;
using RelicRoute.Game;
using RelicRoute.Navigation;
using RelicRoute.Tracking;

namespace RelicRoute.Windows;

internal enum View
{
    Now,
    BuyAhead,
    Route,
}

internal sealed record JobRow(uint Id, string Role);

internal sealed class MainWindow : Window
{
    private const float RelicShare = 0.38f;
    private const float JobShare = 0.31f;
    private const string BetaHint = "RelicRoute is in beta and still needs testing.\nFound a problem or a wrong number? Tell us on Discord.\nClick to join.";
    private static readonly WindowSizeConstraints Resizable = new() { MinimumSize = new Vector2(504, 320), MaximumSize = new Vector2(float.MaxValue) };
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private static readonly string Title = "RelicRoute".ToUpperInvariant();

    private static readonly (string Via, string Name)[] Routes =
    [
        (Planner.AnyRoute, "Best route"), ("tomestones", "Tomestones first"), ("gil", "Gil first"),
        ("seals", "Seals first"), ("duties", "Duties first"), ("fates", "FATEs first"), ("field", "Field zones first"),
    ];

    private static readonly (View View, string Name)[] Views = [(View.Now, "Now"), (View.BuyAhead, "Buy ahead"), (View.Route, "Whole route")];

    private readonly RelicData data;
    private readonly Configuration config;
    private readonly Tracker tracker;
    private readonly FateWatch fates;
    private readonly Texts texts;
    private readonly NowView nowView;
    private readonly PlanViews planViews;
    private readonly Dictionary<uint, string> jobs;
    private readonly IReadOnlyList<JobRow> jobList;
    private readonly Widgets widgets;
    private DateTime nextRefresh;
    private bool showSettings;
    private bool collapsed;
    private bool restoreSize = true;

    public MainWindow(RelicData data, Configuration config, Tracker tracker, FateWatch fates, Travel travel, Texts texts)
        : base("RelicRoute###RelicRouteMain", Theme.CardFlags)
    {
        this.data = data;
        this.config = config;
        this.tracker = tracker;
        this.fates = fates;
        this.texts = texts;
        this.tracker.Refreshed += this.OnRefreshed;
        this.widgets = new Widgets(travel, tracker, fates);
        this.nowView = new NowView(tracker, fates, texts, this.widgets);
        this.planViews = new PlanViews(tracker, texts, this.widgets);
        var sheet = Services.DataManager.GetExcelSheet<ClassJob>();
        this.jobs = sheet.ToDictionary(j => j.RowId, j => GameNames.JobName(j.RowId));
        this.jobList = sheet.Where(j => data.Relics.Any(r => r.Stages[0].Weapons.ContainsKey(j.RowId)))
            .OrderBy(j => j.UIPriority)
            .Select(j => new JobRow(j.RowId, RoleName(j.JobType)))
            .ToList();
    }

    public View View { get; set; }

    public void ToggleCollapsed()
    {
        this.collapsed = !this.collapsed;
        this.restoreSize = true;
        if (this.collapsed)
            this.fates.ListAll(false);
    }

    public override void OnOpen() => this.nextRefresh = DateTime.MinValue;

    public override void OnClose() => this.fates.ListAll(false);

    public override void PreDraw()
    {
        this.Flags = this.collapsed ? Theme.CardFlags : Theme.CardFlags & ~ImGuiWindowFlags.AlwaysAutoResize;
        this.SizeConstraints = this.collapsed ? null : Resizable;
        this.Size = this.restoreSize && !this.collapsed ? this.config.WindowSize : null;
        this.restoreSize = false;
        Theme.PushWindow();
    }

    public override void PostDraw() => Theme.PopWindow();

    public override void Draw()
    {
        var open = this.IsOpen;
        if (Theme.Header(Title, ref open, "Hide. /relicroute brings it back.", this.config.ShowHeaderLinks, BetaHint))
            this.ToggleSettings();
        this.IsOpen = open;
        if (HeaderDoubleClicked())
            this.ToggleCollapsed();
        if (this.collapsed)
            return;

        this.RememberSize();
        this.RefreshWhenDue();

        ImGui.Spacing();
        var width = ImGui.GetContentRegionAvail().X;
        if (this.showSettings)
            this.DrawSettings(width);
        if (!this.config.DiscordNoticeDismissed)
            DiscordNotice.Draw(this.config, "We now have a Discord!", "Help, ideas and release news for all of Vali's plugins.", "Join", width, markNew: false);

        if (this.tracker.Job == 0)
        {
            ImGui.TextColored(Theme.Muted, "Log in to see your relics.");
            return;
        }

        this.DrawSelection(width);
        ImGui.Spacing();
        this.DrawStages(width);
        ImGui.Spacing();
        this.DrawViewButtons();
        ImGui.Spacing();
        this.DrawContent(width);
    }

    private static bool HeaderDoubleClicked() =>
        ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && ImGui.IsWindowHovered() && !ImGui.IsAnyItemHovered()
        && ImGui.GetMousePos().Y < ImGui.GetCursorScreenPos().Y;

    private void OnRefreshed()
    {
        if (!this.IsOpen)
            return;
        this.tracker.Sonar.Refresh(this.fates);
        this.texts.Rebuild();
    }

    public void ToggleSettings()
    {
        this.showSettings = this.collapsed || !this.showSettings;
        if (this.collapsed)
            this.ToggleCollapsed();
    }

    private void RememberSize()
    {
        var size = ImGui.GetWindowSize() / ImGuiHelpers.GlobalScale;
        if (this.restoreSize || size == this.config.WindowSize || ImGui.IsMouseDown(ImGuiMouseButton.Left))
            return;
        this.config.WindowSize = size;
        this.config.Save();
    }

    private void RefreshWhenDue()
    {
        if (DateTime.UtcNow < this.nextRefresh)
            return;
        this.nextRefresh = DateTime.UtcNow + RefreshInterval;
        this.tracker.Refresh();
    }

    private void DrawSelection(float width)
    {
        var combos = width - ImGui.GetFrameHeight() - (ImGui.GetStyle().ItemSpacing.X * 3);
        ImGui.SetNextItemWidth(combos * RelicShare);
        using (var combo = ImRaii.Combo("##relic", this.tracker.Relic.Name))
        {
            if (combo)
            {
                foreach (var relic in this.data.Relics)
                {
                    Widgets.RelicIcon(relic, this.tracker.Job);
                    ImGui.SameLine();
                    if (ImGui.Selectable(relic.Name, relic == this.tracker.Relic))
                        this.tracker.Select(relic.Id, this.tracker.Job);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip(relic.Expansion);
                }
            }
        }

        ImGui.SameLine();
        Widgets.JobIcon(this.tracker.Job, ImGui.GetFrameHeight());
        ImGui.SameLine();
        ImGui.SetNextItemWidth(combos * JobShare);
        using (var combo = ImRaii.Combo("##job", this.jobs[this.tracker.Job], ImGuiComboFlags.HeightLargest))
        {
            if (combo)
                this.DrawJobs();
        }

        ImGui.SameLine();
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X);
        using var routes = ImRaii.Combo("##route", this.RouteName());
        if (!routes)
            return;
        foreach (var (via, name) in Routes)
        {
            if (ImGui.Selectable(name, via == this.config.Route))
                this.tracker.SetRoute(via);
        }
    }

    private void DrawJobs()
    {
        var shown = string.Empty;
        foreach (var (job, role) in this.jobList)
        {
            if (!this.tracker.Relic.Stages[0].Weapons.ContainsKey(job))
                continue;
            if (role != shown)
                ImGui.TextColored(Theme.Muted, role);
            shown = role;
            Widgets.JobIcon(job, ImGui.GetTextLineHeight());
            ImGui.SameLine();
            if (ImGui.Selectable(this.jobs[job], job == this.tracker.Job))
                this.tracker.Select(this.tracker.Relic.Id, job);
        }
    }

    private static string RoleName(byte type) => type switch
    {
        1 => "Tanks",
        2 or 6 => "Healers",
        3 => "Melee",
        4 => "Ranged",
        _ => "Casters",
    };

    private string RouteName()
    {
        foreach (var (via, name) in Routes)
        {
            if (via == this.config.Route)
                return name;
        }

        return string.Empty;
    }

    private void DrawStages(float width)
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var x = 0f;
        for (var i = 0; i < this.tracker.Relic.Stages.Count; i++)
        {
            var stage = this.tracker.Relic.Stages[i];
            var name = stage.Name;
            var size = Theme.PillWidth(name);
            if (i > 0 && x + size <= width)
                ImGui.SameLine();
            else
                x = 0;
            x += size + spacing;

            var color = i <= this.tracker.Owned ? Theme.Green : i == this.tracker.Owned + 1 ? Theme.Amber : Theme.Muted;
            Theme.Pill(name, color);
            if (ImGui.IsItemHovered())
                this.widgets.WeaponTooltip(stage, i <= this.tracker.Held ? Widgets.WeaponSeen : "Click if you already have this one, for example on a retainer. Right-click to undo.");
            if (i <= this.tracker.Held)
                continue;
            if (ImGui.IsItemClicked())
                this.tracker.SetOwned(i);
            if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
                this.tracker.SetOwned(i - 1);
        }
    }

    private void DrawViewButtons()
    {
        foreach (var (view, name) in Views)
        {
            var selected = view == this.View;
            using (ImRaii.PushColor(ImGuiCol.Button, Theme.Pressed, selected).Push(ImGuiCol.Text, Theme.Muted, !selected))
            {
                if (ImGui.Button(name))
                    this.View = view;
            }

            ImGui.SameLine();
        }

        ImGui.NewLine();
    }

    private void DrawContent(float width)
    {
        using var child = new Theme.ScrollArea("content");
        if (!child.Visible)
            return;

        if (this.View != View.Now)
            this.fates.ListAll(false);
        switch (this.View)
        {
            case View.Now:
                this.nowView.Draw(width);
                break;
            case View.BuyAhead:
                this.planViews.DrawBuyAhead(width);
                break;
            case View.Route:
                this.planViews.DrawRoute(width);
                break;
        }
    }

    private void DrawSettings(float width)
    {
        using var panel = new Theme.Panel(Theme.Muted, Theme.Track, width);
        ImGui.TextColored(Theme.Bright, "Settings");
        var announce = this.config.AnnounceFates;
        if (Theme.Checkbox("Announce watched FATEs in chat and on screen", ref announce))
        {
            this.config.AnnounceFates = announce;
            this.config.Save();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("The map flag is always set. For FATEs in other zones, turn on chat alerts for them in Sonar.");

        var trace = this.config.DebugTrace;
        if (Theme.Checkbox("Debug trace", ref trace))
        {
            this.config.DebugTrace = Diagnostics.Enabled = trace;
            this.config.Save();
            Diagnostics.Event("trace enabled");
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip($"Records what the plugin sees and decides, for troubleshooting.{Environment.NewLine}{Diagnostics.TracePath}");

        var links = this.config.ShowHeaderLinks;
        if (Theme.Checkbox("Show Support and Discord buttons", ref links))
        {
            this.config.ShowHeaderLinks = links;
            this.config.Save();
        }
    }
}
