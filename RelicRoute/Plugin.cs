using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using RelicRoute.Core;
using RelicRoute.Dev;
using RelicRoute.Fates;
using RelicRoute.Game;
using RelicRoute.Navigation;
using RelicRoute.Tracking;
using RelicRoute.Windows;

namespace RelicRoute;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/relicroute";

    private readonly WindowSystem windowSystem = new("RelicRoute");
    private readonly Configuration config;
    private readonly MainWindow mainWindow;
    private readonly ChangelogWindow changelogWindow;
    private readonly SellerGuide sellerGuide;
    private readonly WorldTravel worldTravel;
    private readonly FateWatch fateWatch;
    private readonly Tracker tracker;
    private DevBridge? devBridge;
    private bool disposed;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();
        var warmup = Warmup.Start();

        // Dalamud never calls Dispose on a plugin whose ctor threw, so tear down ourselves.
        try
        {
            var config = this.config = Configuration.Load(pluginInterface);
            Diagnostics.Start(config.DebugTrace);
            var current = typeof(Plugin).Assembly.GetName().Version ?? new Version();
            var all = LoadChangelog();
            var releases = pluginInterface.IsDev ? all : Changelog.Shipped(all, current);
            var seenUpTo = releases.Select(r => r.Version).Append(current).Max()!;
            this.changelogWindow = new ChangelogWindow(releases, config, () => MarkSeen(config, seenUpTo));
            var data = RelicData.Load();
            var duties = DutyTable.Load();
            this.sellerGuide = new SellerGuide();
            var travel = new Travel(data, this.sellerGuide);
            this.worldTravel = new WorldTravel(travel);
            this.fateWatch = new FateWatch(config, this.worldTravel);
            this.tracker = new Tracker(data, config, this.fateWatch);
            var guide = new QuestGuide(data);
            var texts = new Texts(this.tracker, duties, guide);
            this.mainWindow = new MainWindow(data, config, this.tracker, this.fateWatch, travel, texts);
            this.windowSystem.AddWindow(this.mainWindow);
            this.windowSystem.AddWindow(this.changelogWindow);

            var unseen = Changelog.Unseen(releases, config.LastSeenVersion, freshInstall: pluginInterface.Reason == PluginLoadReason.Installer);
            Diagnostics.Event($"changelog: last seen {config.LastSeenVersion ?? "none"}, running {current}, {releases.Count} releases, {unseen.Count} unseen");
            if (unseen.Count == 0)
                MarkSeen(config, seenUpTo);

            pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
            pluginInterface.UiBuilder.OpenMainUi += this.OpenMain;
            pluginInterface.UiBuilder.OpenConfigUi += this.OpenMain;
            Services.CommandManager.AddHandler(CommandName, new CommandInfo((_, _) => this.mainWindow.Toggle())
            {
                HelpMessage = "Open the RelicRoute window.",
            });
            if (pluginInterface.IsDev)
            {
                var devTools = new DevTools(data, config, this.tracker, this.fateWatch, travel, texts, this.mainWindow, this.changelogWindow, releases, guide, this.sellerGuide);
                this.devBridge = new DevBridge("RelicRoute", devTools.ReadState, devTools.Actions());
            }

            // Unlike Run, RunOnFrameworkThread runs on the calling thread while the game shuts down.
            warmup.ContinueWith(_ => Services.Framework.Run(() => this.OnWarmedUp(unseen)), TaskScheduler.Default);
        }
        catch
        {
            this.Teardown();
            throw;
        }
    }

    public void Dispose() => this.Teardown();

    private void OnWarmedUp(IReadOnlyList<Release> unseen)
    {
        if (this.disposed)
            return;
        Diagnostics.Event("warmed up");
        if (unseen.Count > 0)
            this.changelogWindow.Show(unseen);
        this.tracker.Refresh();
    }

    private void Teardown()
    {
        this.disposed = true;
        this.devBridge?.Dispose();
        Services.CommandManager.RemoveHandler(CommandName);
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenMain;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenMain;
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        this.windowSystem.RemoveAllWindows();
        this.tracker?.Dispose();
        this.fateWatch?.Dispose();
        this.worldTravel?.Dispose();
        this.sellerGuide?.Dispose();
        this.config?.FinishSaving();
    }

    private static IReadOnlyList<Release> LoadChangelog()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null)
            return [];
        using var reader = new StreamReader(stream);
        return Changelog.Parse(reader.ReadToEnd());
    }

    private static void MarkSeen(Configuration config, Version seen)
    {
        var version = seen.ToString();
        if (config.LastSeenVersion == version)
            return;
        config.LastSeenVersion = version;
        config.Save();
        Diagnostics.Event($"changelog seen up to {version}");
    }

    private void OpenMain() => this.mainWindow.IsOpen = true;
}
