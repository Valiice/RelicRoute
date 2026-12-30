using Dalamud.Game.Chat;
using Dalamud.Game.ClientState.Fates;
using Dalamud.Game.Gui.Toast;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using RelicRoute.Core;
using RelicRoute.Navigation;

namespace RelicRoute.Fates;

internal sealed record LiveFate(ushort Id, string Name, Spot At, string Status);

internal sealed class FateWatch : IDisposable
{
    private const ushort LinkColour = 45;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RelayRepeat = TimeSpan.FromMinutes(10);

    private readonly Configuration config;
    private readonly WorldTravel worldTravel;
    private readonly Dictionary<ushort, Watched> watched = [];
    private readonly Dictionary<(ushort Fate, string World), DateTime> relayed = [];
    private readonly HashSet<ushort> announced = [];
    private readonly List<LiveFate> here = [];
    private readonly List<ushort> gone = [];
    private TimeSpan sincePoll;
    private bool polling;
    private bool listening;
    private bool listAll;
    private uint links;

    public FateWatch(Configuration config, WorldTravel worldTravel)
    {
        this.config = config;
        this.worldTravel = worldTravel;
        Services.ClientState.TerritoryChanged += this.OnTerritoryChanged;
    }

    public IReadOnlyList<LiveFate> Here => this.here;

    public IReadOnlyCollection<ushort> Watching => this.watched.Keys;

    public string NameOf(ushort fate) => this.watched[fate].Name;

    public bool IsUp(ushort fate) => this.announced.Contains(fate);

    public bool IsWatching(ushort fate) => this.watched.ContainsKey(fate);

    public void ListAll(bool wanted)
    {
        if (this.listAll == wanted)
            return;
        this.listAll = wanted;
        this.Subscribe();
    }

    public void Watch(IEnumerable<FateSpot> fates)
    {
        var wanted = fates.DistinctBy(f => f.Id).ToDictionary(f => f.Id);
        if (wanted.Count == this.watched.Count && wanted.Keys.All(this.watched.ContainsKey))
            return;

        this.watched.Clear();
        var names = Services.DataManager.GetExcelSheet<Fate>();
        foreach (var (id, fate) in wanted)
            this.watched[id] = new Watched(names.GetRow(id).Name.ExtractText(), fate.At);
        Diagnostics.Event($"watching FATEs {string.Join(", ", this.watched.Values.Select(w => w.Name))}");
        this.Subscribe();
    }

    public void Announce(ushort id, string name, Spot at, string how, string? otherWorld = null)
    {
        Diagnostics.Event($"FATE {id} {name} up in {at.Zone} ({at.X:0.0}, {at.Y:0.0}), {how}, other world {otherWorld ?? "no"}");
        if (otherWorld is null)
            Travel.SetFlag(at);
        if (!this.config.AnnounceFates)
            return;

        var world = otherWorld ?? WorldTravel.CurrentWorld;
        var message = new SeStringBuilder()
            .AddText($"{name} is up ({how}) ")
            .Append(SeString.CreateMapLink(at.Territory, at.Map, at.X, at.Y))
            .AddText(" ")
            .Add(Services.ChatGui.AddChatLinkHandler(++this.links, (_, _) => this.worldTravel.Go(at, world)))
            .AddUiForeground(otherWorld is null ? "[Teleport]" : $"[Go to {otherWorld}]", LinkColour)
            .Add(RawPayload.LinkTerminator)
            .Build();
        Services.ChatGui.Print(message, "RelicRoute");
        Services.ToastGui.ShowQuest(otherWorld is null ? $"{name} is up in {at.Zone}" : $"{name} is up on {otherWorld}", new QuestToastOptions { PlaySound = true });
    }

    public void Dispose()
    {
        Services.ClientState.TerritoryChanged -= this.OnTerritoryChanged;
        if (this.listening)
            Services.ChatGui.ChatMessage -= this.OnChatMessage;
        if (this.polling)
            Services.Framework.Update -= this.OnUpdate;
        Services.ChatGui.RemoveChatLinkHandler();
    }

    private void OnTerritoryChanged(uint territory)
    {
        this.announced.Clear();
        this.Subscribe();
    }

    private void Subscribe()
    {
        var territory = Services.ClientState.TerritoryType;
        var poll = this.listAll || this.watched.Values.Any(w => w.At.Territory == territory);
        if (poll != this.polling)
        {
            if (poll)
                Services.Framework.Update += this.OnUpdate;
            else
                Services.Framework.Update -= this.OnUpdate;
            this.polling = poll;
            this.here.Clear();
            this.announced.Clear();
        }

        var listen = this.watched.Count > 0;
        if (listen == this.listening)
            return;
        if (listen)
            Services.ChatGui.ChatMessage += this.OnChatMessage;
        else
            Services.ChatGui.ChatMessage -= this.OnChatMessage;
        this.listening = listen;
    }

    private void OnUpdate(IFramework framework)
    {
        this.sincePoll += framework.UpdateDelta;
        if (this.sincePoll < PollInterval)
            return;
        this.sincePoll = TimeSpan.Zero;
        this.Poll();
    }

    private void Poll()
    {
        this.here.Clear();
        foreach (var fate in Services.FateTable)
        {
            // Dalamud lists empty entries while no character is loaded.
            if (fate?.State is not (FateState.Running or FateState.Preparing))
                continue;

            var id = fate.FateId;
            var isWatched = this.watched.ContainsKey(id);
            if (!isWatched && !this.listAll)
                continue;

            var live = Describe(fate);
            this.here.Add(live);
            if (isWatched && this.announced.Add(id))
                this.Announce(id, live.Name, live.At, "in this zone");
        }

        this.ForgetFinished();
    }

    private void ForgetFinished()
    {
        this.gone.Clear();
        foreach (var id in this.announced)
        {
            if (!this.IsHere(id))
                this.gone.Add(id);
        }

        foreach (var id in this.gone)
        {
            this.announced.Remove(id);
            Diagnostics.Event($"FATE {id} is gone");
        }
    }

    private bool IsHere(ushort id)
    {
        foreach (var fate in this.here)
        {
            if (fate.Id == id)
                return true;
        }

        return false;
    }

    // Sonar has no interface for other plugins, but it posts what it finds to chat with a map link.
    private void OnChatMessage(IHandleableChatMessage message)
    {
        MapLinkPayload? link = null;
        foreach (var payload in message.Message.Payloads)
            link ??= payload as MapLinkPayload;
        if (link is null)
            return;

        var text = message.Message.TextValue;
        var here = WorldTravel.CurrentWorld;
        var world = FateRelay.World(text) ?? here;
        if (world == here && link.TerritoryType.RowId == Services.ClientState.TerritoryType)
            return;

        foreach (var (id, fate) in this.watched)
        {
            if (link.TerritoryType.RowId != fate.At.Territory || !FateRelay.Announces(text, fate.Name))
                continue;
            if (this.relayed.TryGetValue((id, world), out var last) && DateTime.UtcNow - last < RelayRepeat)
                continue;

            this.relayed[(id, world)] = DateTime.UtcNow;
            var spot = fate.At with { X = link.XCoord, Y = link.YCoord };
            Services.Framework.RunOnTick(() => this.Announce(id, fate.Name, spot, world == here ? "seen in chat" : $"on {world}", world == here ? null : world));
        }
    }

    private static LiveFate Describe(IFate fate)
    {
        var territory = Services.ClientState.TerritoryType;
        var map = Services.ClientState.MapId;
        var link = new MapLinkPayload(territory, map, (int)(fate.Position.X * Travel.RawPerYalm), (int)(fate.Position.Z * Travel.RawPerYalm));
        var name = fate.Name.TextValue;
        return new LiveFate(
            fate.FateId,
            name,
            new Spot(name, link.PlaceName, territory, map, link.XCoord, link.YCoord),
            fate.TimeRemaining > 0 ? $"{fate.Progress}%, {TimeSpan.FromSeconds(fate.TimeRemaining):m\\:ss} left" : "starting");
    }

    private sealed record Watched(string Name, Spot At);
}
