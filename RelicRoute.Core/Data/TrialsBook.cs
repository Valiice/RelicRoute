namespace RelicRoute.Core;

public sealed record TrialsBook(
    uint Id,
    string Name,
    IReadOnlyList<BookMonster> Monsters,
    IReadOnlyList<BookDungeon> Dungeons,
    IReadOnlyList<FateSpot> Fates,
    IReadOnlyList<BookLeve> Leves);

public sealed record BookMonster(string Name, int Count, Spot At);

public sealed record BookDungeon(string Name, uint Duty);

public sealed record BookLeve(string Name, string? Company, Spot At);
