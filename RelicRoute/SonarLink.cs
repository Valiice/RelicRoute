using System.Text.Json;
using Dalamud.Interface;
using RelicRoute.Core;

namespace RelicRoute;

internal enum SonarState
{
    NotInstalled,
    Off,
    NotReporting,
    Ready,
}

// Sonar only posts the FATEs ticked in its own settings, so this reads those settings to tell what is missing.
internal sealed class SonarLink
{
    private const string InternalName = "SonarPlugin";
    private readonly string settingsPath = Path.Combine(Services.PluginInterface.ConfigDirectory.Parent!.FullName, $"{InternalName}.json");
    private SonarSettings settings = new(new HashSet<uint>(), OwnWorldOnly: false);
    private DateTime readAt;
    private string lastTrace = string.Empty;

    public SonarState State { get; private set; }

    public IReadOnlyList<string> Missing { get; private set; } = [];

    public bool OwnWorldOnly => this.settings.OwnWorldOnly;

    public static void OpenInstaller() => Services.PluginInterface.OpenPluginInstallerTo(PluginInstallerOpenKind.AllPlugins, "Sonar");

    public static void TurnOn() => Services.CommandManager.ProcessCommand("/xlenableplugin \"Sonar\"");

    public static void OpenSettings() => Services.CommandManager.ProcessCommand("/sonarconfig");

    public void Refresh(FateWatch fates)
    {
        var plugin = Services.PluginInterface.InstalledPlugins.FirstOrDefault(p => p.InternalName == InternalName);
        this.Missing = [];
        if (plugin is not { IsLoaded: true })
        {
            this.State = plugin is null ? SonarState.NotInstalled : SonarState.Off;
        }
        else
        {
            this.ReadSettings();
            this.Missing = fates.Watching.Where(id => !this.settings.Fates.Contains(id)).Select(fates.NameOf).Distinct().ToList();
            this.State = this.Missing.Count > 0 ? SonarState.NotReporting : SonarState.Ready;
        }

        if (Diagnostics.Enabled)
            Diagnostics.Changed(ref this.lastTrace, $"Sonar {this.State}, not reported: {string.Join(", ", this.Missing)}");
    }

    private void ReadSettings()
    {
        try
        {
            var written = File.GetLastWriteTimeUtc(this.settingsPath);
            if (written == this.readAt || !File.Exists(this.settingsPath))
                return;
            var json = File.ReadAllText(this.settingsPath);
            this.readAt = written;
            this.settings = FateRelay.ReadSettings(json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            Diagnostics.Error(e, "reading Sonar settings");
        }
    }
}
