using Dalamud.Game.Text.SeStringHandling;
using RelicRoute.Core;

namespace RelicRoute.Tracking;

internal static class GainMessage
{
    private const ushort GainColour = 45;
    private const ushort TotalColour = 500;

    public static void Print(TaskPlan task, int amount)
    {
        var runs = task.Runs(new Source(string.Empty, string.Empty) { Yield = amount });
        Services.ChatGui.Print(
            new SeStringBuilder()
                .AddText($"{task.Task.Name} ")
                .AddUiForeground($"+{amount}", GainColour)
                .AddText("  |  ")
                .AddUiForeground($"{task.Have:N0} / {task.Need:N0}", TotalColour)
                .AddText(task.Done ? "  |  done" : $"  |  {runs:N0} more like this")
                .Build(),
            "RelicRoute");
    }
}
