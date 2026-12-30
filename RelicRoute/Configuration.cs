using System.Numerics;
using Dalamud.Configuration;
using Dalamud.Plugin;
using Newtonsoft.Json;
using RelicRoute.Core;

namespace RelicRoute;

public class Configuration : IPluginConfiguration
{
    // GetPluginConfig reads the file back, so this has to match what SavePluginConfig writes.
    private static readonly JsonSerializerSettings DalamudFormat = new()
    {
        TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple,
        TypeNameHandling = TypeNameHandling.Objects,
    };

    private static readonly TimeSpan UnloadPatience = TimeSpan.FromSeconds(5);

    private readonly BackgroundSaver saver;

    public Configuration() => this.saver = new BackgroundSaver(
        () => JsonConvert.SerializeObject(this, Formatting.Indented, DalamudFormat),
        text => Services.FileStorage.WriteAllTextAsync(Services.PluginInterface.ConfigFile.FullName, text),
        e => Diagnostics.Error(e, "save settings"));

    public int Version { get; set; } = 1;

    public bool DebugTrace { get; set; }

    public string? LastSeenVersion { get; set; }

    public bool DiscordNoticeDismissed { get; set; }

    public bool ShowHeaderLinks { get; set; } = true;

    public string SelectedRelic { get; set; } = string.Empty;

    public uint SelectedJob { get; set; }

    public string Route { get; set; } = Planner.AnyRoute;

    public Vector2 WindowSize { get; set; } = new(504, 700);

    public bool AnnounceFates { get; set; } = true;

    public HashSet<ushort> WatchedFates { get; set; } = [];

    public Dictionary<ulong, CharacterProgress> Characters { get; set; } = [];

    public static Configuration Load(IDalamudPluginInterface pluginInterface) =>
        pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

    public void Save() => this.saver.Save();

    public void FinishSaving()
    {
        try
        {
            this.saver.Finish(UnloadPatience, () => Services.PluginInterface.SavePluginConfig(this));
        }
        catch (Exception e)
        {
            Diagnostics.Error(e, "save settings on unload");
        }
    }
}

public class CharacterProgress
{
    public Dictionary<string, int> OwnedStages { get; set; } = [];

    public Dictionary<string, int> Counters { get; set; } = [];

    public Dictionary<string, string> Choices { get; set; } = [];

    public HashSet<string> Ticks { get; set; } = [];

    public Pace Pace { get; set; } = new();
}
