namespace RelicRoute.Core;

public sealed record Gain(string Counter, int Amount);

public static class WeaponProgress
{
    public const int MahatmaCount = 12;
    public const int MahatmaPoints = 40;
    public const int PhantomPaste = 1200;

    private const int MahatmaStep = 500;

    private static readonly Dictionary<uint, Gain> Gains = new()
    {
        [4649] = new("light", 8), [4650] = new("light", 16), [4651] = new("light", 32),
        [4652] = new("light", 48), [4653] = new("light", 96), [4654] = new("light", 128),
        [4660] = new("mahatmaPoints", 4), [4661] = new("mahatmaPoints", 8), [4662] = new("mahatmaPoints", 16),
        [4663] = new("mahatmaPoints", 24), [4664] = new("mahatmaPoints", 48), [4665] = new("mahatmaPoints", 64),
        [3728] = new("density", 4), [3729] = new("density", 8), [3730] = new("density", 16),
        [3731] = new("density", 32), [3732] = new("density", 64), [3733] = new("density", 96), [3734] = new("density", 128),
    };

    private static readonly int[] PasteHandedIn = [0, 0, 100, 300, 600];

    public static Gain? FromLogMessage(uint id) => Gains.GetValueOrDefault(id);

    // The Zeta weapon stores the mahatma it is on in steps of 500 and two units per point.
    public static (int Bought, int Points) Mahatma(int spiritbond)
    {
        if (spiritbond <= 0)
            return (0, 0);
        var index = Math.Min(spiritbond / MahatmaStep, MahatmaCount - 1);
        return (index + 1, (index * MahatmaPoints) + Math.Min((spiritbond - (index * MahatmaStep)) / 2, MahatmaPoints));
    }

    // An Atma weapon stores its finished books as materia: one slot per kind of book, and the grade counts them in the order they are sold.
    public static IEnumerable<uint> BooksDone(IReadOnlyList<ushort> materia, IReadOnlyList<byte> grades, IReadOnlyList<uint[]> books) =>
        books.SelectMany((kind, i) => kind.Take(materia[i] == 0 ? 0 : grades[i] + 1)).Where(b => b != 0);

    // In Pursuit of Perfection takes the paste in parts, so its step says how much is already gone.
    public static int PasteDelivered(int questSequence) =>
        questSequence < PasteHandedIn.Length ? PasteHandedIn[questSequence] : PhantomPaste;
}
