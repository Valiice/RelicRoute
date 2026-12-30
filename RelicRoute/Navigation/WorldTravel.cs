using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;
using RelicRoute.Core;

namespace RelicRoute.Navigation;

internal sealed class WorldTravel(Travel travel) : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromMinutes(5);

    private readonly ICallGateSubscriber<string, bool> changeWorld = Services.PluginInterface.GetIpcSubscriber<string, bool>("Lifestream.ChangeWorld");
    private (Spot Spot, string World, ulong Character)? pending;
    private TimeSpan sincePoll;
    private TimeSpan waited;

    public static string CurrentWorld => Services.PlayerState.CurrentWorld.ValueNullable?.Name.ExtractText() ?? string.Empty;

    public void Go(Spot spot, string world)
    {
        this.Stop();
        if (world == CurrentWorld)
        {
            travel.Go(spot);
            return;
        }

        var started = this.ChangeWorld(world);
        Diagnostics.Event($"world change to {world}, started {started}");
        if (!started)
        {
            Services.ToastGui.ShowError($"Cannot travel to {world} right now. This needs Lifestream.");
            return;
        }

        this.pending = (spot, world, Services.PlayerState.ContentId);
        this.sincePoll = this.waited = TimeSpan.Zero;
        Services.Framework.Update += this.OnUpdate;
    }

    public void Dispose() => this.Stop();

    private void Stop()
    {
        if (this.pending is null)
            return;
        this.pending = null;
        Services.Framework.Update -= this.OnUpdate;
    }

    private bool ChangeWorld(string world)
    {
        try
        {
            return this.changeWorld.InvokeFunc(world);
        }
        catch (Exception e) when (Travel.IsLifestreamError(e))
        {
            Diagnostics.Error(e, "world change");
            return false;
        }
    }

    private void OnUpdate(IFramework framework)
    {
        this.sincePoll += framework.UpdateDelta;
        if (this.sincePoll < PollInterval || this.pending is not { } trip)
            return;
        this.waited += this.sincePoll;
        this.sincePoll = TimeSpan.Zero;

        if (this.waited > GiveUpAfter)
        {
            Diagnostics.Event($"gave up waiting to arrive on {trip.World}");
            this.Stop();
        }
        else if (Services.PlayerState.ContentId is not 0 and var character && character != trip.Character)
        {
            Diagnostics.Event($"trip to {trip.World} dropped, another character logged in");
            this.Stop();
        }
        else if (CurrentWorld == trip.World && Services.ObjectTable.LocalPlayer is not null && !Services.Condition[ConditionFlag.BetweenAreas] && !travel.IsBusy())
        {
            this.Stop();
            travel.Go(trip.Spot);
        }
    }
}
