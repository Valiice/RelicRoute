using System.Reflection;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using Map = Lumina.Excel.Sheets.Map;
using RelicRoute.Core;

namespace RelicRoute.Navigation;

internal sealed class Travel(RelicData data, SellerGuide guide)
{
    private const byte AetheryteMarker = 3;
    public const float RawPerYalm = 1000f;

    private readonly ICallGateSubscriber<bool> lifestreamBusy = Services.PluginInterface.GetIpcSubscriber<bool>("Lifestream.IsBusy");
    private readonly ICallGateSubscriber<uint, byte, bool> lifestreamTeleport = Services.PluginInterface.GetIpcSubscriber<uint, byte, bool>("Lifestream.Teleport");
    private readonly Lazy<List<AetherytePoint>> aetherytes = new(LoadAetherytes);

    public void Go(Spot spot, IReadOnlyCollection<uint>? items = null)
    {
        var (flag, territory) = this.Route(spot);
        guide.Follow([flag, this.Resolve(spot)], items ?? []);
        var aetheryte = this.Nearest(flag, territory);
        if (IsCloseEnough(aetheryte, flag, territory))
        {
            if (flag.HasCoordinates)
                OpenMap(flag);
            return;
        }

        if (flag.HasCoordinates)
            SetFlag(flag);

        if (aetheryte is null)
        {
            Services.ToastGui.ShowError($"No attuned aetheryte for {spot.Zone}.");
            return;
        }

        var started = this.Teleport(aetheryte.Id);
        Diagnostics.Event($"travel to {spot.Name} in {spot.Zone}: aetheryte {aetheryte.Id} {aetheryte.Name}, started {started}");
        if (!started)
            Services.ToastGui.ShowError("Cannot teleport right now.");
    }

    public void ShowOnMap(Spot spot, IReadOnlyCollection<uint>? items = null)
    {
        var (flag, _) = this.Route(spot);
        guide.Follow([flag, this.Resolve(spot)], items ?? []);
        if (flag.HasCoordinates)
            OpenMap(flag);
    }

    public static unsafe void SetFlag(Spot spot)
    {
        var link = new MapLinkPayload(spot.Territory, spot.Map, spot.X, spot.Y);
        var map = AgentMap.Instance();
        // The game keeps the old flag and ignores the new one unless the old one is cleared first.
        map->FlagMarkerCount = 0;
        map->SetFlagMapMarker(spot.Territory, spot.Map, link.RawX / RawPerYalm, link.RawY / RawPerYalm);
    }

    public static unsafe void OpenDuty(uint duty)
    {
        AgentContentsFinder.Instance()->OpenRegularDuty(duty);
        Diagnostics.Event($"opened duty {duty}");
    }

    // Dalamud wraps whatever the other plugin throws in a TargetInvocationException.
    public static bool IsLifestreamError(Exception e) => e is IpcError or TargetInvocationException;

    public bool IsBusy()
    {
        try
        {
            return this.lifestreamBusy.InvokeFunc();
        }
        catch (Exception e) when (IsLifestreamError(e))
        {
            return false;
        }
    }

    public string Describe(Spot spot)
    {
        var (flag, territory) = this.Route(spot);
        var place = flag.HasCoordinates ? $"{flag.Name}, {flag.Zone} ({flag.X:0.0}, {flag.Y:0.0})" : flag.Zone;
        var aetheryte = this.Nearest(flag, territory);
        if (IsCloseEnough(aetheryte, flag, territory))
            return $"{place}{Environment.NewLine}You are in this zone.{(flag.HasCoordinates ? " Click to show it on the map." : string.Empty)}";

        var via = aetheryte is null ? "No attuned aetheryte there."
            : $"Click to teleport to {aetheryte.Name}.";
        var onward = flag.Territory != this.Resolve(spot).Territory ? $"{Environment.NewLine}{flag.Name} takes you on to {spot.Zone}." : string.Empty;
        var map = flag.HasCoordinates ? $"{Environment.NewLine}Right-click to only show it on the map." : string.Empty;
        return $"{place}{Environment.NewLine}{via}{onward}{map}";
    }

    // The game refuses to open some maps from outside, the Doman Enclave for one, but still accepts a flag there.
    private static void OpenMap(Spot flag)
    {
        if (!Services.GameGui.OpenMapWithMapLink(new MapLinkPayload(flag.Territory, flag.Map, flag.X, flag.Y)))
            SetFlag(flag);
    }

    private static bool IsCloseEnough(AetherytePoint? aetheryte, Spot flag, uint territory) =>
        Services.ClientState.TerritoryType == territory && !ShouldTeleportWithinZone(aetheryte, flag);

    private static bool ShouldTeleportWithinZone(AetherytePoint? aetheryte, Spot flag)
    {
        if (aetheryte is null || Services.ObjectTable.LocalPlayer is not { } player)
            return false;
        var position = player.GetMapCoordinates();
        return TravelMath.ShouldTeleportWithinZone(position.X, position.Y, aetheryte, flag);
    }

    private (Spot Flag, uint Territory) Route(Spot spot)
    {
        var target = this.Resolve(spot);
        var gateway = data.Gateways.FirstOrDefault(g => g.Territory == target.Territory);
        var here = Services.ClientState.TerritoryType;
        if (gateway is null || here == target.Territory)
            return (target, target.Territory);
        return gateway.At is { } at && at.Territory == here ? (at, here) : (gateway.At ?? target, gateway.From);
    }

    private Spot Resolve(Spot spot)
    {
        if (spot.Territory != 0)
            return spot;
        var company = Services.PlayerState.GrandCompany.RowId;
        return data.Quartermasters[company == 0 ? 0 : (int)company - 1];
    }

    private AetherytePoint? Nearest(Spot flag, uint territory)
    {
        var attuned = Services.AetheryteList.Select(a => a.AetheryteId).ToHashSet();
        return TravelMath.Nearest(this.aetherytes.Value.Where(a => attuned.Contains(a.Id)), territory, flag, data.FateAetherytes);
    }

    private unsafe bool Teleport(uint aetheryte)
    {
        try
        {
            return !this.IsBusy() && this.lifestreamTeleport.InvokeFunc(aetheryte, 0);
        }
        catch (Exception e) when (IsLifestreamError(e))
        {
            Diagnostics.Event($"Lifestream not available ({e.GetType().Name}), using the game teleport");
            return Telepo.Instance()->Teleport(aetheryte, 0);
        }
    }

    private static List<AetherytePoint> LoadAetherytes()
    {
        var markers = Services.DataManager.GetSubrowExcelSheet<MapMarker>();
        var points = new List<AetherytePoint>();
        foreach (var row in Services.DataManager.GetExcelSheet<Aetheryte>())
        {
            if (!row.IsAetheryte || row.Territory.ValueNullable?.Map.ValueNullable is not { } map || !markers.TryGetRow(map.MapMarkerRange, out var onMap))
                continue;
            foreach (var marker in onMap)
            {
                if (marker.DataType != AetheryteMarker || marker.DataKey.RowId != row.RowId)
                    continue;
                points.Add(new AetherytePoint(row.RowId, row.PlaceName.Value.Name.ExtractText(), row.Territory.RowId, ToMap(marker.X, map), ToMap(marker.Y, map)));
                break;
            }
        }

        return points;
    }

    private static float ToMap(int marker, Map map) => (4100f / map.SizeFactor * marker / 2048f) + 1f;
}
