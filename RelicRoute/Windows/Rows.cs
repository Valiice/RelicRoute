using RelicRoute.Core;
using RelicRoute.Game;

namespace RelicRoute.Windows;

internal sealed record SourceRow(Source Source, Spot? At, IReadOnlyList<uint> Items, int Index, string Text, string? Hint);

internal sealed record SourceGroup(string? Title, IReadOnlyList<SourceRow> Rows);

internal sealed record TaskRow(TaskPlan Plan, string Title, string Amount, string? AskedBy, string? Locked, string? Weapon, string? Stored, SourceRow? Best, IReadOnlyList<SourceGroup> Others)
{
    public float Fraction => this.Plan.Need == 0 ? 1 : (float)this.Plan.Have / this.Plan.Need;
}

internal sealed record QuestTasks(string? Title, IReadOnlyList<TaskRow> Rows);

internal sealed record StageRow(StagePlan Plan, string Title, IReadOnlyList<TaskRow> Open, IReadOnlyList<QuestTasks> ByQuest, IReadOnlyList<TaskRow> Done);

internal sealed record QuestRow(uint Quest, string Text, Spot? At, QuestHint? Hint);

internal sealed record QuestRows(string Title, string? Take, IReadOnlyList<QuestRow> Quests);

internal sealed record PurchaseRow(Purchase Purchase, IReadOnlyList<uint> Items, string Title, string Detail, string Verdict);

internal sealed record WaitRow(string Title, IReadOnlyList<TaskPlan> Tasks);

internal sealed record MonsterRow(BookMonster Monster, string Text);

internal sealed record DungeonRow(BookDungeon Dungeon, string Text);

internal sealed record LeveRow(BookLeve Leve, string Text);

internal sealed record BookPart<T>(string Title, IReadOnlyList<T> Open);

internal sealed record BookRows(string Name, BookPart<MonsterRow> Monsters, BookPart<FateSpot> Fates, BookPart<DungeonRow> Dungeons, BookPart<LeveRow> Leves);

internal sealed record TimeRow(string Pace, string PaceHint, string Fastest, string FastestHint, IReadOnlyList<EarnRow> Waits, string? Runs, string? Uncounted);

internal sealed record EarnRow(uint Currency, string Text, uint Duty, string Tip);

internal sealed record TotalRow(uint Currency, string Text);

internal sealed record CurrencyRows(uint Currency, string Title, bool NearCap, IReadOnlyList<PurchaseRow> Purchases);
