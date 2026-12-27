namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a beginner in command, the grade Easy. It has the guns, the hulls and the eyes of anybody and makes mistakes that one can see and punish: its best ship rushes ahead and the others follow one after another, each goes for
/// whoever is nearest, and nobody guards anybody. rule: m7-space-battle §30.12 (board order 177)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private readonly SortedDictionary<int, int> _setsOut = new(); // by ship: the tick from which on it goes
    private const int LooseS = 10;                // the time between two ships is drawn, so much more or less than OneByOneS. DEFAULT. rule: m7-space-battle §30.12
    private const int LastS = 75;                 // the last ones set out then at the latest: nobody stands at home for half the battle. DEFAULT. rule: m7-space-battle §30.12

    private const int WingsAfterS = 90;           // so long after he has seen the first enemy he thinks of his bombers. DEFAULT. rule: m7-space-battle §30.12
    private int _firstSeen = -1;                  // the tick of that

    private bool Beginner => _d.OneByOneS > 0;

    /// <summary>His bombers are still on their decks: a beginner has his hands full with the first ships and thinks of them late.</summary>
    private bool ForgetsWings()
    {
        if (!Beginner) return false;
        if (_firstSeen < 0 && _p.Seen.Count > 0) _firstSeen = _p.Tick;
        return _firstSeen < 0 || _p.Tick < _firstSeen + WingsAfterS * 10;
    }

    /// <summary>It is not this ship's turn yet. Whoever has an enemy nearly in reach waits for nothing.</summary>
    private bool Later(ShipView s)
    {
        if (!Beginner || !_setsOut.TryGetValue(s.Id, out int at) || _p.Tick >= at) return false;
        foreach (var f in _p.Seen) if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + ContactSpareMm) return false;
        return true;
    }

    /// <summary>
    /// The whole of what it does with its ships, on the way in and in the fight: one after another, with each big ship its share of the small ones. Everybody flies straight to where
    /// they stood; whoever sees somebody takes the nearest one and keeps at it until it is gone.
    /// </summary>
    private void OneByOne()
    {
        if (_p.Tick % StepTicks != 1 && _p.Tick > 1) return;
        if (_setsOut.Count == 0) LineUp();
        long first = 0;
        foreach (var s in _p.Own.OrderBy(s => _setsOut.GetValueOrDefault(s.Id)).ThenBy(s => s.Id))
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat) continue;
            first = Math.Max(first, Along(s));
            if (Later(s) || AtOne(s)) continue;
            if (_p.Seen.OrderBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is { } near) Give(SpaceOrder.Attack(s.Id, near.Id));
            else if (_stage == Stage.Approach || s.Order == null && !_sentTo.ContainsKey(s.Id)) Send(s, Spot(s, _theirs), null); // also whose turn comes while the others fight and see nobody for a moment
        }
        if (_stage == Stage.Approach && first > _way - ThereMm) { _stage = Stage.Search; _quietSince = Math.Max(1, _seenAt); } // it stands where they stood
    }

    /// <summary>
    /// The best one rushes ahead. Who follows, and when, is drawn: whoever has fought him twice does not know the third time who comes next. In a big fleet all draw closer together, so that the last one is off in time. The ship that must not
    /// be lost, or must get away, leads nobody: it is the last.
    /// </summary>
    private void LineUp()
    {
        bool Precious(ShipView s) => Cause is { } task && Kept(task, s);
        var big = _p.Big.Where(s => !s.Docked && !Precious(s)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToList();
        for (int i = 1; i < big.Count - 1; i++) { int k = _rng.NextInt(i, big.Count - 1); (big[i], big[k]) = (big[k], big[i]); }
        var at = new int[Math.Max(1, big.Count > 0 ? big.Count : (_p.Small.Count + 1) / 2)]; // without big ones the small ones come in pairs
        for (int i = 1; i < at.Length; i++) at[i] = at[i - 1] + _rng.NextInt(_d.OneByOneS - LooseS, _d.OneByOneS + LooseS) * 10;
        int last = at[^1]; if (last > LastS * 10) for (int i = 1; i < at.Length; i++) at[i] = at[i] * LastS * 10 / last;
        for (int i = 0; i < big.Count; i++) _setsOut[big[i].Id] = at[i];
        for (int k = 0; k < _p.Small.Count; k++) _setsOut[_p.Small[k].Id] = at[big.Count > 0 ? k % at.Length : k / 2];
        foreach (var s in _p.Own.Where(Precious)) _setsOut[s.Id] = at[^1];
    }

    /// <summary>It is at an enemy that somebody still sees.</summary>
    private bool AtOne(ShipView s) => s.Order is { Kind: SpaceOrderKind.Attack } o && _p.Foe(o.Target) is { Seen: true };
}
