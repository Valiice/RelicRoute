namespace RelicRoute.Core;

public enum QuestStanding
{
    Ready,
    Later,
    LevelTooLow,
    Active,
    OnOtherJob,
}

public sealed record QuestChoice(IReadOnlyList<uint> Quests, bool Begun, bool NeedsJob, bool NeedsWeapon)
{
    public static QuestChoice Of(IReadOnlyList<uint> story, IReadOnlyList<uint> weapon, Func<uint, QuestStanding> standingOf)
    {
        var begun = story.Concat(weapon).Any(q => standingOf(q) is QuestStanding.Active or QuestStanding.OnOtherJob);
        var shown = weapon.Where(q => standingOf(q) is QuestStanding.Ready or QuestStanding.LevelTooLow or QuestStanding.OnOtherJob).ToList();
        if (story.Count == 0 && shown.Count == 0 && !begun)
            shown = weapon.Take(1).ToList();

        var quests = story.Concat(shown).ToList();
        return new QuestChoice(
            quests,
            begun,
            shown.Any(q => standingOf(q) == QuestStanding.Ready),
            quests.Any(q => standingOf(q) is QuestStanding.Ready or QuestStanding.Active));
    }
}
