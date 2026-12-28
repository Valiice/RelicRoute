using RelicRoute.Core;
using RelicRoute.Game;

namespace RelicRoute.Tracking;

internal sealed class Earnings
{
    private static readonly uint[] Currencies = [GameState.Poetics, GameState.Mathematics, GameState.StormSeals, GameState.AlliedSeals, GameState.BicolorGemstones];

    private readonly Dictionary<uint, int> balances = [];

    public void Forget() => this.balances.Clear();

    public bool Record(Pace pace, int today)
    {
        var earned = false;
        foreach (var currency in Currencies)
        {
            var now = GameState.CurrencyCount(currency);
            // The game reports 0 while a character is still loading.
            if (this.balances.TryGetValue(currency, out var before) && before > 0 && now > before)
            {
                pace.Earn(currency, now - before, today);
                Diagnostics.Event($"earned {now - before} of currency {currency}");
                earned = true;
            }

            this.balances[currency] = now;
        }

        return earned;
    }
}
