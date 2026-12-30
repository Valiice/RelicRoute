using System.Numerics;
using Dalamud.Utility;
using Lumina.Excel.Sheets;
using RelicRoute.Core;

namespace RelicRoute.Game;

internal sealed record QuestHint(uint Next, string Text, Spot? At);

internal sealed record Fight(uint Content, uint Duty);

internal sealed record QuestNeeds(Prerequisites Before, Fight[] Fights);

internal sealed class QuestGuide(RelicData data)
{
    private const byte AnyIsEnough = 2;
    private const byte InstanceContentLink = 1;
    private const uint HisDarkMateria = 65897;

    // The game lists nothing before His Dark Materia, but it asks for what these four quests give.
    private static readonly uint[] BeforeHisDarkMateria = [65893, 65894, 65895, 65896];

    private readonly Dictionary<uint, QuestLine> lines = [];
    private readonly Dictionary<uint, QuestNeeds> needs = [];
    private ulong character;

    public QuestHint? ForDuty(uint duty)
    {
        if (IsUnlocked(duty))
            return null;
        var talk = data.UnlockTalks.GetValueOrDefault(duty);
        if (!data.Unlocks.TryGetValue(duty, out var quest) || this.LineTo(quest) is not { } line)
            return talk is null ? new QuestHint(0, "You have not unlocked this yet", null) : new QuestHint(0, $"Locked. Talk to {Describe(talk)}", talk.At);
        var then = talk is null ? "" : $". Then talk to {Describe(talk)}";
        return line.Next == quest
            ? Hint(line, $"Locked. {this.Start(quest)} to open it{then}")
            : Hint(line, $"Locked. {GameNames.QuestName(quest)} opens it, {line.Left:N0} quests to go. {this.Start(line.Next)} next{then}");
    }

    public QuestHint? ForQuest(uint quest) =>
        this.LineTo(quest) is { } line && line.Next != quest
            ? Hint(line, $"{Quests(line.Left - 1)} before this one. {this.Start(line.Next)} next")
            : null;

    public static bool IsOpen(uint quest) =>
        !GameState.IsQuestDone(quest) || Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest) is { IsRepeatable: true };

    public static int LevelFor(uint quest) => Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest)?.ClassJobLevel[0] ?? 0;

    private static string Describe(UnlockTalk talk) =>
        $"{talk.At.Name} in {talk.At.Zone}{(talk.EarlierFights ? " and clear the fights before it" : "")}";

    private static string Quests(int count) => count == 1 ? "1 quest" : $"{count:N0} quests";

    private static QuestHint Hint(QuestLine line, string text) => new(line.Next, text, GameState.IsActive(line.Next) ? null : StartOf(line.Next));

    private string Start(uint quest)
    {
        if (GameState.IsActive(quest))
            return $"Finish {GameNames.QuestName(quest)} from your journal";
        var fights = this.FightsBefore(quest).Select(GameNames.DutyName).ToList();
        var start = fights.Count == 0 ? "Do" : $"Clear {string.Join(" and ", fights)}, then do";
        return StartOf(quest) is { } spot ? $"{start} {GameNames.QuestName(quest)} from {spot.Name} in {spot.Zone}" : $"{start} {GameNames.QuestName(quest)}";
    }

    private QuestLine? LineTo(uint quest)
    {
        if (this.character != Services.PlayerState.ContentId)
        {
            this.character = Services.PlayerState.ContentId;
            this.lines.Clear();
        }

        if (this.lines.TryGetValue(quest, out var known) && !GameState.IsQuestDone(known.Next))
            return known;
        this.lines.Remove(quest);
        if (QuestLine.To(quest, this.Before, GameState.IsQuestDone) is not { } line)
            return null;
        Diagnostics.Event($"quest line goal={quest} next={line.Next} left={line.Left}");
        return this.lines[quest] = line;
    }

    private IEnumerable<uint> FightsBefore(uint quest) => this.NeedsOf(quest).Fights.Where(f => !GameState.IsCleared(f.Content)).Select(f => f.Duty);

    private Prerequisites Before(uint quest)
    {
        if (quest == HisDarkMateria)
            return new Prerequisites(BeforeHisDarkMateria, AnyIsEnough: false);
        var (before, fights) = this.NeedsOf(quest);
        if (before.AnyIsEnough || fights.Length == 0)
            return before;
        var openers = this.FightsBefore(quest).Select(d => data.Unlocks.GetValueOrDefault(d)).Where(q => q != 0);
        return new Prerequisites([.. before.Quests, .. openers], AnyIsEnough: false);
    }

    private QuestNeeds NeedsOf(uint quest) => this.needs.TryGetValue(quest, out var known) ? known : this.needs[quest] = ReadNeeds(quest);

    private static QuestNeeds ReadNeeds(uint quest)
    {
        if (Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest) is not { } row)
            return new QuestNeeds(new Prerequisites([], AnyIsEnough: false), []);
        var quests = row.PreviousQuest.Select(q => q.RowId).Where(q => q != 0).ToArray();
        var fights = row.InstanceContent
            .Where(c => c.RowId != 0)
            .Select(c => new Fight(c.RowId, c.ValueNullable?.ContentFinderCondition.RowId ?? 0))
            .Where(f => f.Duty != 0)
            .ToArray();
        return new QuestNeeds(new Prerequisites(quests, row.PreviousQuestJoin == AnyIsEnough), fights);
    }

    public static bool IsUnlocked(uint duty)
    {
        if (Services.DataManager.GetExcelSheet<ContentFinderCondition>().GetRowOrDefault(duty) is not { ContentLinkType: InstanceContentLink } row)
            return true;
        return Services.DataManager.GetExcelSheet<InstanceContent>().GetRowOrDefault(row.Content.RowId) is not { } content
            || Services.UnlockState.IsInstanceContentUnlocked(content);
    }

    public static Spot? StartOf(uint quest)
    {
        if (Services.DataManager.GetExcelSheet<Quest>().GetRowOrDefault(quest)?.IssuerLocation.ValueNullable is not { } level || level.Map.ValueNullable is not { } map)
            return null;
        var at = MapUtil.WorldToMap(new Vector2(level.X, level.Z), map);
        var name = Services.DataManager.GetExcelSheet<ENpcResident>().GetRowOrDefault(level.Object.RowId)?.Singular.ExtractText().FirstCharToUpper();
        return string.IsNullOrEmpty(name) ? null : new Spot(name, map.PlaceName.Value.Name.ExtractText(), level.Territory.RowId, map.RowId, at.X, at.Y);
    }
}
