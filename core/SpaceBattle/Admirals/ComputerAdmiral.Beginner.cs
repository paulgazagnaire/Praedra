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

    private bool Beginner => _d.OneByOneS > 0;
    private int _rushes = -1;                     // a beginner's best ship: it hides behind nobody, even when it is the one that must get away. rule: m7-space-battle §30.12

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
    /// be lost, or must get away, leads nobody: it is the last. Unless it is his best one: that one he cannot leave at home, it comes in the middle of the row, neither first nor last, as is drawn, and hides behind nobody. Kept back it came fresh against a fleet that was already hurt, and Easy was harder than Normal; ahead of all it was dead, and the battle over, a minute and a half after the start, before the last of his big ships was in the fight.
    /// </summary>
    private void LineUp()
    {
        _rushes = _p.Big.Where(s => !s.Docked).MaxBy(s => (s.Class.Worth, -s.Id))?.Id ?? -1;
        bool Precious(ShipView s) => s.Id != _rushes && Cause is { } task && Kept(task, s);
        var big = _p.Big.Where(s => !s.Docked && !Precious(s)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).ToList();
        var best = big.Count > 1 && Cause is { } about && Kept(about, big[0]) ? big[0] : null; // the battle ends with it
        if (best != null) big.RemoveAt(0);
        for (int i = 1; i < big.Count - 1; i++) { int k = _rng.NextInt(i, big.Count - 1); (big[i], big[k]) = (big[k], big[i]); }
        if (best != null) big.Insert(_rng.NextInt(1, Math.Max(1, big.Count - 1)), best); // in the middle of the row: neither first nor, of three or more, last
        var at = new int[Math.Max(1, big.Count > 0 ? big.Count : (_p.Small.Count + 1) / 2)]; // without big ones the small ones come in pairs
        int gap = _p.View.Scene.EasyGapS > 0 ? _p.View.Scene.EasyGapS : _d.OneByOneS; // a fight may have its own
        for (int i = 1; i < at.Length; i++) at[i] = at[i - 1] + _rng.NextInt(Math.Max(1, gap - LooseS), gap + LooseS) * 10;
        int last = at[^1]; if (last > LastS * 10) for (int i = 1; i < at.Length; i++) at[i] = at[i] * LastS * 10 / last;
        for (int i = 0; i < big.Count; i++) _setsOut[big[i].Id] = at[i];
        for (int k = 0; k < _p.Small.Count; k++) _setsOut[_p.Small[k].Id] = at[big.Count > 0 ? k % at.Length : k / 2];
        foreach (var s in _p.Own.Where(Precious)) _setsOut[s.Id] = at[^1];
    }

    /// <summary>It is at an enemy that somebody still sees.</summary>
    private bool AtOne(ShipView s) => s.Order is { Kind: SpaceOrderKind.Attack } o && _p.Foe(o.Target) is { Seen: true };
}
