using RelicRoute.Core;

namespace RelicRoute.Game;

internal sealed record ActiveBook(
    TrialsBook Book,
    uint Weapon,
    IReadOnlyList<int> Kills,
    IReadOnlyList<bool> DungeonsDone,
    IReadOnlyList<bool> FatesDone,
    IReadOnlyList<bool> LevesDone)
{
    public bool Finished => this.Book.Monsters.Select((m, i) => this.Kills[i] >= m.Count).Concat(this.DungeonsDone).Concat(this.FatesDone).Concat(this.LevesDone).All(done => done);
}
