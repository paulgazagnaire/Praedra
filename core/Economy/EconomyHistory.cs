using Praedra.Core.Clock;

namespace Praedra.Core.Economy;

/// <summary>One day of a side's economy as it ended: refined in stock, refined its refineries made that day (batches smuggled in included), refined its
/// yards took, the upkeep load and the limit. Short names keep the save small.</summary>
public sealed record EconomyDay(int D, int R, int M, int U, int L, int C);

/// <summary>
/// The last days of each side's economy, for the Refined and Upkeep cards' charts (Paul 2026-11-30, "All A": 90 days back). Written once a day
/// inside the Step (slot 6.10) and saved with the game on a line of its own, outside the state: it decides nothing, no rule and no AI reads it, and
/// the state hash leaves it out. An older save has none and starts empty. Display only, so it is not a rule sheet's; the numbers it keeps are
/// m2-mines-refineries-pools §Pools and m2-maintenance §Capacity, §Load.
/// </summary>
public sealed class EconomyHistory
{
    /// <summary>Days kept per side: the chart's 90 and some to spare. DEFAULT (Economy management thread, 2026-11-30; screen only).</summary>
    public const int Keep = 120;

    public List<EconomyDay> Hand { get; set; } = new();
    public List<EconomyDay> Collective { get; set; } = new();

    public IReadOnlyList<EconomyDay> Of(Side side) => side == Side.Hand ? Hand : Collective;

    // refined made today, per side, counted from the ResourceProduced events of the Step being run (never saved)
    private int _madeDay = -1, _madeHand, _madeCollective;

    internal void NoteMade(int t, Side pool)
    {
        if (_madeDay != t) { _madeDay = t; _madeHand = 0; _madeCollective = 0; }
        if (pool == Side.Hand) _madeHand++; else _madeCollective++;
    }

    internal int MadeOn(int t, Side side) => _madeDay != t ? 0 : side == Side.Hand ? _madeHand : _madeCollective;

    internal void Record(Side side, EconomyDay day)
    {
        var list = side == Side.Hand ? Hand : Collective;
        list.RemoveAll(x => x.D >= day.D);   // a reloaded game that replays a day writes it again
        list.Add(day);
        if (list.Count > Keep) list.RemoveRange(0, list.Count - Keep);
    }

    /// <summary>Wire the history to a game: count refined batches as they are made, and write each side's day at slot 6.10. Draws nothing,
    /// changes no state.</summary>
    public void Attach(Game game, EconomyModule eco, Construction.ConstructionModule cons)
    {
        game.ObserveEvents((ctx, e) =>
        {
            if (e is ResourceProduced { Resource: "Refined" } r) NoteMade(r.Day, r.PoolSide);
        });
        game.RegisterHook("6.10", ctx =>
        {
            int t = ctx.Day + 1;
            foreach (var side in new[] { Side.Hand, Side.Collective })
                Record(side, new EconomyDay(t, eco.Refined(side), MadeOn(t, side), cons.RefinedTakenOn(t, side), eco.Load(side), eco.Capacity(side)));
        });
    }
}
