namespace RelicRoute.Core;

public sealed record TurnIn(string Text, uint Quest, Spot? At, string? Take, TurnInStop? First, IReadOnlyList<QuestTalk>? Talks)
{
    public HandIn Next(Snapshot snapshot)
    {
        var step = snapshot.Quests.GetValueOrDefault(this.Quest)?.Step;
        if (this.Talks?.FirstOrDefault(t => t.Step == step) is { } talk)
            return new HandIn(talk.Text, talk.At, IsTalk: true, talk.Wear);
        return this.First is { } first && !first.IsDone(snapshot, this.Quest)
            ? new HandIn(first.Text, first.At, IsTalk: false)
            : new HandIn(this.Text, this.At, IsTalk: false);
    }
}

public sealed record HandIn(string Text, Spot? At, bool IsTalk, bool Wear = false);

public sealed record QuestTalk(int Step, string Text, Spot At, bool Wear);

public sealed record TurnInStop(string Text, Spot At, uint[]? Until, int DoneAfterStep)
{
    public bool IsDone(Snapshot snapshot, uint quest) => this.Until is null
        ? snapshot.Quests.GetValueOrDefault(quest)?.IsPast(this.DoneAfterStep) == true
        : this.Until.All(i => snapshot.Items.GetValueOrDefault(i) > 0);
}
