namespace RelicRoute.Core;

public readonly record struct Prerequisites(IReadOnlyList<uint> Quests, bool AnyIsEnough);

// The quest to do now and how many are left, both counting the goal itself.
public sealed record QuestLine(uint Next, int Left)
{
    public static QuestLine? To(uint goal, Func<uint, Prerequisites> before, Func<uint, bool> isDone)
    {
        var next = 0u;
        var seen = new HashSet<uint>();
        var open = new Stack<uint>([goal]);
        while (open.TryPop(out var quest))
        {
            if (isDone(quest) || !seen.Add(quest))
                continue;
            var missing = Missing(before(quest), isDone);
            if (missing.Count == 0 && next == 0)
                next = quest;
            for (var i = missing.Count - 1; i >= 0; i--)
                open.Push(missing[i]);
        }

        return next == 0 ? null : new QuestLine(next, seen.Count);
    }

    private static List<uint> Missing(Prerequisites before, Func<uint, bool> isDone)
    {
        var missing = before.Quests.Where(q => !isDone(q)).ToList();
        if (!before.AnyIsEnough || missing.Count == 0)
            return missing;
        return missing.Count < before.Quests.Count ? [] : [missing[0]];
    }
}
