using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class SavedKeysTests
{
    // SavedKeys.txt lists every name players have ticks, numbers, choices and steps saved under. Add lines for new ones.
    // A line that disappears loses that progress when players update, unless the old name is converted first.
    [Fact]
    public void UpdatesKeepEverythingPlayersSaved()
    {
        var current = CurrentKeys().ToHashSet();
        var saved = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "SavedKeys.txt"));

        Assert.Empty(saved.Except(current));
        Assert.Empty(current.Except(saved));
    }

    // Dalamud writes these names into the settings file, so a renamed or moved class loses everything saved.
    [Fact]
    public void SavedClassesKeepTheirNames()
    {
        Assert.Equal("RelicRoute.Core.Pace", typeof(Pace).FullName);
        Assert.Equal("RelicRoute.Core.RunTime", typeof(RunTime).FullName);
    }

    private static IEnumerable<string> CurrentKeys()
    {
        foreach (var relic in RelicData.Load().Relics)
        {
            for (var i = 0; i < relic.Stages.Count; i++)
            {
                yield return $"step {relic.Id}/{i}/{relic.Stages[i].Name}";
                foreach (var task in relic.Stages[i].Tasks)
                {
                    foreach (var source in task.Sources)
                        yield return $"choice {relic.Id}/{i}/{task.Name}/{source.Name}";
                    foreach (var job in task.Jobs.Length > 0 ? task.Jobs : relic.Stages[i].Weapons.Keys)
                    {
                        var key = Planner.TaskKey(relic, i, task, job);
                        yield return $"tick {key}";
                        foreach (var check in task.Checks)
                            yield return $"tick {Planner.CheckKey(key, check)}";
                        if (task.Counter is not null)
                            yield return $"number {Planner.CounterKey(relic, job, task)}";
                    }
                }
            }
        }
    }
}
