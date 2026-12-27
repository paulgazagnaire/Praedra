namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a beginner in command, the grade Easy. It has the guns, the hulls and the eyes of anybody and makes mistakes that one can see and punish: its best ship rushes ahead and the others follow one after another, each goes for
/// whoever is nearest, and nobody guards anybody. rule: m7-space-battle §30.12 (board order 177)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private readonly SortedDictionary<int, int> _turn = new(); // by ship: how many go before it

    private bool Beginner => _d.OneByOneS > 0;

    /// <summary>It is not this ship's turn yet. Whoever has an enemy nearly in reach waits for nothing.</summary>
    private bool Later(ShipView s)
    {
        if (!Beginner || !_turn.TryGetValue(s.Id, out int turn) || _p.Tick >= turn * _d.OneByOneS * 10) return false;
        foreach (var f in _p.Seen) if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + ContactSpareMm) return false;
        return true;
    }

    /// <summary>
    /// The whole of what it does with its ships, on the way in and in the fight: one after another, the best one first and the least one last, with each big ship its share of the small ones. Everybody flies straight to where
    /// they stood; whoever sees somebody takes the nearest one and keeps at it until it is gone.
    /// </summary>
    private void OneByOne()
    {
        if (_p.Tick % StepTicks != 1 && _p.Tick > 1) return;
        if (_turn.Count == 0)
        {
            var big = _p.Big.OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToList();
            for (int i = 0; i < big.Count; i++) _turn[big[i].Id] = i;
            for (int i = 0; i < _p.Small.Count; i++) _turn[_p.Small[i].Id] = big.Count > 0 ? i % big.Count : i / 2; // without big ones they come in pairs
        }
        long first = 0;
        foreach (var s in _p.Own.OrderBy(s => _turn.GetValueOrDefault(s.Id)).ThenBy(s => s.Id))
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat) continue;
            first = Math.Max(first, Along(s));
            if (Later(s) || AtOne(s)) continue;
            if (_p.Seen.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is { } near) Give(SpaceOrder.Attack(s.Id, near.Id));
            else if (_stage == Stage.Approach) Send(s, Spot(s, _theirs), null);
        }
        if (_stage == Stage.Approach && first > _way - ThereMm) { _stage = Stage.Search; _quietSince = Math.Max(1, _seenAt); } // it stands where they stood
    }

    /// <summary>It is at an enemy that somebody still sees.</summary>
    private bool AtOne(ShipView s) => s.Order is { Kind: SpaceOrderKind.Attack } o && _p.Foe(o.Target) is { Seen: true };
}
