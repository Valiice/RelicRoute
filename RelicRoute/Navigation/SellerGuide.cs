using System.Numerics;
using System.Text;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using Lumina.Excel.Sheets;
using RelicRoute.Core;
using RelicRoute.Game;
using RelicRoute.Windows;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using ObjectHighlightColor = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectHighlightColor;

namespace RelicRoute.Navigation;

// Outlines the NPC of the last clicked pin and marks what to buy there, until you walk away.
internal sealed class SellerGuide : IDisposable
{
    private const float SameSpot = 1.5f;
    private const float WalkedAway = 10;
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    private readonly Dictionary<uint, bool> named = [];
    private IReadOnlyList<Spot> stops = [];
    private IReadOnlyCollection<uint> items = [];
    private IReadOnlyList<byte[]> labels = [];
    private Spot? here;
    private uint talkedTo;
    private bool talking;
    private TimeSpan sinceUpdate;

    public void Follow(IReadOnlyList<Spot> route, IReadOnlyCollection<uint> wanted)
    {
        this.Stop();
        this.stops = route;
        this.items = wanted;
        Services.ClientState.TerritoryChanged += this.OnTerritory;
        this.Arrive(Services.ClientState.TerritoryType);
    }

    public void Dispose() => Services.Framework.RunOnFrameworkThread(this.Stop);

    private void Stop()
    {
        Services.ClientState.TerritoryChanged -= this.OnTerritory;
        this.Leave();
        this.stops = [];
    }

    private void OnTerritory(uint territory)
    {
        if (this.here is not null && this.here == this.stops[^1])
        {
            this.Stop();
            return;
        }

        this.Leave();
        this.Arrive(territory);
    }

    private void Arrive(uint territory)
    {
        this.here = this.stops.FirstOrDefault(s => s.Territory == territory && s.HasCoordinates);
        if (this.here is null)
            return;
        this.sinceUpdate = Interval;
        Services.Framework.Update += this.OnUpdate;
    }

    private void Leave()
    {
        if (this.here is null)
            return;
        Services.Framework.Update -= this.OnUpdate;
        this.SetTalking(false);
        this.Outline(ObjectHighlightColor.None);
        this.here = null;
        this.talkedTo = 0;
        this.named.Clear();
    }

    private void OnUpdate(IFramework framework)
    {
        this.sinceUpdate += framework.UpdateDelta;
        if (this.sinceUpdate < Interval)
            return;
        this.sinceUpdate = TimeSpan.Zero;
        try
        {
            this.Outline(ObjectHighlightColor.Red);
            this.FollowTalk();
        }
        catch (Exception e)
        {
            Diagnostics.Error(e, "seller guide");
            this.Stop();
        }
    }

    private void FollowTalk()
    {
        if (IsInConversation() && Services.TargetManager.Target is { } target && this.IsSeller(target))
        {
            if (this.talkedTo != target.BaseId)
                this.LearnLabels(target.BaseId);
            this.SetTalking(true);
            return;
        }

        this.SetTalking(false);
        if (this.talkedTo != 0 && this.IsFarAway())
            this.Stop();
    }

    // The game sets no condition while an NPC's menu is open, only once a line is picked.
    private static bool IsInConversation() =>
        Services.Condition[ConditionFlag.OccupiedInEvent] || Services.Condition[ConditionFlag.OccupiedInQuestEvent] || ShopMarker.IsShopOpen();

    private void LearnLabels(uint npc)
    {
        this.talkedTo = npc;
        var names = this.items.Select(i => ItemTable.Info(i).Name).Concat(ShopTable.MenusTo(npc, this.items)).Where(n => n.Length > 0).Distinct().ToList();
        this.labels = names.ConvertAll(Encoding.UTF8.GetBytes);
        Diagnostics.Event($"talking to {npc} {this.here?.Name}, marking {string.Join(" | ", names)}");
    }

    private void SetTalking(bool now)
    {
        if (now == this.talking)
            return;
        this.talking = now;
        if (now)
            Services.PluginInterface.UiBuilder.Draw += this.DrawMarks;
        else
            Services.PluginInterface.UiBuilder.Draw -= this.DrawMarks;
    }

    private void DrawMarks() => ShopMarker.Draw(this.labels);

    private bool IsFarAway()
    {
        if (Services.ObjectTable.LocalPlayer is not { } player)
            return false;
        foreach (var npc in Services.ObjectTable)
        {
            if (npc.BaseId == this.talkedTo && this.IsSeller(npc))
                return Vector3.Distance(npc.Position, player.Position) > WalkedAway;
        }

        return true;
    }

    private unsafe void Outline(ObjectHighlightColor color)
    {
        foreach (var npc in Services.ObjectTable)
        {
            if (this.IsSeller(npc))
                ((GameObject*)npc.Address)->Highlight(color);
        }
    }

    private bool IsSeller(IGameObject npc)
    {
        if (npc.ObjectKind != ObjectKind.EventNpc || this.here is not { } spot || !this.IsNamed(npc.BaseId, spot.Name))
            return false;
        var position = npc.GetMapCoordinates();
        return MathF.Abs(position.X - spot.X) < SameSpot && MathF.Abs(position.Y - spot.Y) < SameSpot;
    }

    // Places in relics.json carry the English name, places read from the game the player's own language.
    private bool IsNamed(uint npc, string name)
    {
        if (!this.named.TryGetValue(npc, out var same))
            this.named[npc] = same = NameIs(npc, name, ClientLanguage.English) || NameIs(npc, name, Services.ClientState.ClientLanguage);
        return same;
    }

    private static bool NameIs(uint npc, string name, ClientLanguage language) =>
        Services.DataManager.GetExcelSheet<ENpcResident>(language).GetRowOrDefault(npc)?.Singular.ExtractText().Equals(name, StringComparison.OrdinalIgnoreCase) == true;
}
