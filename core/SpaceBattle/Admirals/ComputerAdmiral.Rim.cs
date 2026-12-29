namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a ship that must not get away is not where it looked for it. It knows how fast that ship is, where it began and what its own ships have looked at since, so it knows where it can be by now. One fast ship flies along the rim, for that
/// is where a ship leaves, the way round on which it should meet it soonest. Nobody tells it where the ship is. rule: m7-space-battle §30.9 (order 228)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private const int Stations = 24;             // so many places on the rim
    private const long RimMm = 1_000_000;        // so far from the edge they lie. DEFAULT
    private const int MissedTicks = 150;         // so long after the first contact, when nobody has seen it, one goes looking. DEFAULT
    private const int LaterTicks = 600;          // and on Easy so much later. DEFAULT
    private const int SpreadTicks = 50;          // so often it asks where that ship can have got to, and whether the way is still the best
    private const int UnderGuns = 4;             // on the way to the rim a stretch in the reach of a big enemy counts for so much more. DEFAULT
    private const int InsidePercent = 60;        // the big one flies the same arc so far out from the middle of the field. DEFAULT
    private const long TurnsMm = 6_000_000;      // and to turn round for so much. DEFAULT
    private const long LikelyMm = 2_000_000;     // so far from where it began it is half as likely as there. DEFAULT
    private const int Nowhere = int.MaxValue;    // it cannot be there
    private (long X, long Y)[] _places = Array.Empty<(long, long)>(); // first the stations, clockwise, then the squares farther in
    private ulong[] _hides = Array.Empty<ulong>(); // which clouds each lies in
    private int[] _canBe = Array.Empty<int>();   // from which tick on it can be there
    private readonly SortedDictionary<int, (long X, long Y)> _lastSeen = new(); // by ship of the task: where, as long as it is known
    private int _touchAt = -1, _wereLeft;
    private readonly List<Party> _parties = new(); // those that look for a ship of the task
    public static readonly int ZZ = int.TryParse(Environment.GetEnvironmentVariable("ZZV"), out int zz) ? zz : 0;

    /// <summary>Two that go together: a small one ahead along the rim, which sees, and a big one behind it farther in, which destroys what the other finds. The rounds of a small ship bounce off every shield. rule: m7-space-battle §12.10</summary>
    private sealed class Party { public int Scout = -1, Gun = -1, At = -1, To; public (long X, long Y)[] Ring = [], Arc = []; }

    /// <summary>Every look: where a ship of the task that nobody knows of can be by now.</summary>
    private void Traces(SpaceTask task)
    {
        int left = _p.View.TaskLeft; var known = _p.Foes.Where(f => task.Ships.Contains(f.Id)).ToList(); long pace = task.Ships.Max(i => _p.View.Data[_p.View.Scene.Ships[i].Class].TopSpeed);
        if (_places.Length == 0)
        {
            if (_squares.Length == 0) Squares();
            long rim = _p.View.Scene.RadiusMm - RimMm;
            _places = Enumerable.Range(0, Stations).Select(k => SpaceMath.Turn / Stations * k).Select(h => (SpaceMath.Scale(rim, SpaceMath.Sin(h)), SpaceMath.Scale(rim, SpaceMath.Cos(h)))).Concat(_squares.Where(q => SpaceMath.Length(q.X, q.Y) < rim - RimMm)).ToArray();
            _hides = _places.Select(GasAt).ToArray(); _canBe = _places.Select(q => Began(q) ? 0 : Nowhere).ToArray(); _wereLeft = left;
        }
        if (left <= known.Count) Array.Fill(_canBe, Nowhere); // all of them are known
        foreach (int i in _lastSeen.Keys.Where(i => !known.Exists(f => f.Id == i)).ToList())
        {
            if (left == _wereLeft) { var at = _lastSeen[i]; _canBe[Enumerable.Range(0, _places.Length).MinBy(q => SpaceMath.Length(_places[q].X - at.X, _places[q].Y - at.Y))] = _p.Tick; } // lost out of sight, not destroyed
            _lastSeen.Remove(i);
        }
        _wereLeft = left;
        foreach (var f in known) _lastSeen[f.Id] = (f.M.Xmm, f.M.Ymm);
        for (int i = 0; i < _places.Length; i++) if (_canBe[i] != Nowhere && Looked(_places[i], _hides[i])) _canBe[i] = Nowhere;
        if (_p.Tick % SpreadTicks != 1) return;
        var from = Enumerable.Range(0, _places.Length).Where(i => _canBe[i] <= _p.Tick).ToList();
        for (int i = 0; i < _places.Length; i++)
            if (_canBe[i] > _p.Tick) foreach (int j in from) _canBe[i] = (int)Math.Min(_canBe[i], _p.Tick + SpaceMath.Length(_places[i].X - _places[j].X, _places[i].Y - _places[j].Y) * 1000 / pace);
    }

    /// <summary>They were here first and may have put it anywhere in their third; else it came with the others. rule: m7-space-battle §26.1</summary>
    private bool Began((long X, long Y) q) => _p.View.Scene.Places == 1 - _side && _p.View.Scene.Third is { } third ? third.Behind(q.X, q.Y) >= 0 : SpaceMath.Length(q.X - _theirs.X, q.Y - _theirs.Y) < BehindMm;

    /// <summary>From a while after the first contact on, for as long as one of the ships they came for has not been seen: a party for each of them, the fastest first, and no two the same way round.</summary>
    private void Look(SpaceTask task, List<Known> prey)
    {
        if (_touchAt < 0 && InTouch()) _touchAt = _p.Tick;
        int missing = _p.View.TaskLeft - prey.Count; bool late = _touchAt >= 0 && _p.Tick - _touchAt >= MissedTicks, looks = missing > 0 && ((ZZ & 64) != 0 && !Beginner || late && (!Beginner || _p.Tick - _touchAt >= LaterTicks)) && _canBe.Any(t => t <= _p.Tick);
        while (looks && _parties.Count < ((ZZ & 8) != 0 ? 2 : Math.Min(2, missing))) _parties.Add(new Party());
        foreach (var party in _parties) if (looks) Ahead(party); else (party.Scout, party.Ring) = (-1, []);
        int guns = Math.Min(_parties.Count, _p.View.TaskLeft);
        foreach (var party in _parties.OrderBy(q => q.Gun < 0).ThenBy(q => q.Scout < 0)) // who has one keeps it; then those that have a small one ahead
            if (guns-- > 0) Behind(party, prey, (late || (ZZ & 1024) != 0 || (ZZ & 2048) != 0 && _p.Big.Count <= _p.View.TaskLeft) && looks); else (party.Gun, party.Arc) = (-1, []);
    }

    /// <summary>The small one of them: the fastest that is free, along the rim or, when it can be nowhere there, farther in.</summary>
    private void Ahead(Party party)
    {
        bool Can(ShipView x) => !Picture.Drifts(x) && x.Order?.Kind != SpaceOrderKind.Retreat && !_parties.Exists(q => q != party && q.Scout == x.Id);
        if (_p.Small.Find(x => x.Id == party.Scout && Can(x)) is not { } s)
        {
            (party.Scout, party.Ring) = (-1, []);
            if (_p.Small.Where(Can).OrderByDescending(x => x.Class.TopSpeed).ThenByDescending(x => x.Hull + x.Shield).ThenBy(x => x.Id).FirstOrDefault() is not { } next) return;
            (s, party.Scout, party.To) = (next, next.Id, 0);
        }
        if (party.Ring.Length == 0 || _p.Tick % SpreadTicks == 1) party.Ring = AroundRim(s, party) ?? Inside(s);
        if (party.Ring.Length > 0) Go(s, party.Ring);
    }

    /// <summary>The big one of them: at the ship they came for as soon as one is known, until then the same way round as the small one.</summary>
    private void Behind(Party party, List<Known> prey, bool looks)
    {
        bool Can(ShipView x) => !Picture.Drifts(x) && x.Order?.Kind != SpaceOrderKind.Retreat && !Grips(x) && !_parties.Exists(q => q != party && q.Gun == x.Id);
        if (!looks && prey.Count == 0 || _p.Big.Count(Can) < ((ZZ & 16) != 0 ? 2 : 1)) { (party.Gun, party.Arc) = (-1, []); return; }
        long When(ShipView x) => prey.Min(f => Math.Max(0, Costly(x, (f.M.Xmm, f.M.Ymm)) - x.Class.LongReachMm * 2L / 3)) * 1000 / x.Class.TopSpeed;
        if ((ZZ & 128) != 0 && prey.Count > 0 && _p.Big.Where(Can).OrderBy(When).ThenBy(x => x.Id).First() is var soonest && (_p.Big.Find(x => x.Id == party.Gun) is not { } old || When(soonest) * 2 < When(old))) (party.Gun, party.Arc) = (soonest.Id, []);
        if (_p.Big.Find(x => x.Id == party.Gun && Can(x)) is not { } s) { s = _p.Big.Where(Can).OrderByDescending(x => x.Class.TopSpeed).ThenByDescending(x => x.Class.LongReachMm).ThenBy(x => x.Id).First(); (party.Gun, party.Arc) = (s.Id, []); }
        if (prey.Where(f => ((ZZ & 512) != 0 || !looks) && prey.Count < _parties.Count(q => q.Gun >= 0) || !_parties.Exists(q => q != party && q.Gun >= 0 && q.At == f.Id)).OrderBy(f => (ZZ & 512) == 0 && f.Id != party.At).ThenBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is { } at)
        {
            party.At = at.Id;
            if ((ZZ & 256) == 0 && (!at.Seen || Picture.Far(s.Motion, at.M) > s.Class.LongReachMm)) { Go(s, Meets(s, at)); return; }
            if (!at.Seen) { Go(s, (at.M.Xmm, at.M.Ymm)); return; }
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (s.Order is not { Kind: SpaceOrderKind.Attack } a || a.Target != at.Id) Give(SpaceOrder.Attack(s.Id, at.Id));
            return;
        }
        party.At = -1;
        if (!looks) { (party.Gun, party.Arc) = (-1, []); return; }
        if (party.Scout < 0) { if (party.Arc.Length == 0 || _p.Tick % SpreadTicks == 1) party.Arc = AroundRim(s, party) ?? Inside(s); }
        else if ((party.Arc.Length == 0 || _p.Tick % SpreadTicks == 1) && party.Ring.Select(p => (X: p.X * InsidePercent / 100, Y: p.Y * InsidePercent / 100)).Where(p => Free(s.Class, p)).ToArray() is { Length: > 0 } arc)
        {
            int from = Enumerable.Range(0, arc.Length).MinBy(i => Costly(s, arc[i]));
            party.Arc = arc[(from + 1 < arc.Length && Picture.Far(s.Motion, arc[from]) < BehindMm / 2 ? from + 1 : from)..];
        }
        if (party.Arc.Length > 0) Go(s, party.Arc);
    }

    /// <summary>
    /// The way to where it will be when this ship has it in reach, if it goes on as it does now, straight or round one side: whichever keeps out of the reach of their big guns and is there first. An attack from far away would lead through the middle of them.
    /// </summary>
    private (long X, long Y)[] Meets(ShipView s, Known f)
    {
        long rim = _p.View.Scene.RadiusMm - RimMm; (long X, long Y) here = (s.Motion.Xmm, s.Motion.Ymm), at = (f.M.Xmm, f.M.Ymm);
        for (int i = 0; i < 3; i++)
        {
            long ticks = Math.Max(0, Turns(s, at) + SpaceMath.Length(at.X - here.X, at.Y - here.Y) - s.Class.GoodRangeMm) * 1000 / s.Class.TopSpeed, far = f.M.Speed * ticks / 1000;
            at = (f.M.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(f.M.H)), f.M.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(f.M.H)));
            if (SpaceMath.Length(at.X, at.Y) is var out_ && out_ > rim) at = (at.X * rim / out_, at.Y * rim / out_); // it turns at the edge
        }
        long dx = at.X - here.X, dy = at.Y - here.Y, d = Math.Max(1, SpaceMath.Length(dx, dy)); (long X, long Y)[] best = [at]; long least = Turns(s, at) + Leg(here, at);
        foreach (long aside in new[] { -2, -1, 1, 2 })
        {
            (long X, long Y) by = (here.X + dx / 2 + dy * aside * RoundMm / d, here.Y + dy / 2 - dx * aside * RoundMm / d);
            if (SpaceMath.Length(by.X, by.Y) > rim || !Free(s.Class, by)) continue;
            long costs = Turns(s, by) + Leg(here, by) + Leg(by, at);
            if (costs < least) (least, best) = (costs, [by, at]);
        }
        return best;
    }
    private const long RoundMm = 2_000_000;      // so far, and twice as far, aside of the straight way. DEFAULT

    /// <summary>This way, and nobody gives it another order. One that has the same end is on its way.</summary>
    private void Go(ShipView s, params (long X, long Y)[] way)
    {
        _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
        if (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - way[^1].X, m.Points[^1].Y - way[^1].Y) > 2 * DoneMm) Give(SpaceOrder.Move(s.Id, way));
    }

    /// <summary>Along the rim, as far as there is a place where it can be: where to begin and which way round, so that it is met soonest, the likely places counting for more. Null when it can be nowhere there.</summary>
    private (long X, long Y)[]? AroundRim(ShipView s, Party party)
    {
        long[] likely = new long[Stations];
        for (int i = 0; i < Stations; i++) if (_canBe[i] <= _p.Tick) likely[i] = 1000 * LikelyMm / (LikelyMm + SpaceMath.Length(_places[i].X - _theirs.X, _places[i].Y - _theirs.Y));
        long all = likely.Sum(); if (all == 0) return null;
        long step = SpaceMath.Length(_places[1].X - _places[0].X, _places[1].Y - _places[0].Y), least = long.MaxValue; (int At, int To, int Steps) best = default;
        for (int at = 0; at < Stations; at++)
        {
            if (Behind(s.Motion, _places[at])) continue;
            long way = Costly(s, _places[at]);
            foreach (int to in new[] { 1, -1 })
            {
                if (_parties.Exists(q => q != party && (q.Scout >= 0 || q.Gun >= 0) && q.To == to)) continue;
                long costs = party.To == -to ? TurnsMm : 0; int last = 0;
                for (int k = 0; k < Stations; k++) if (likely[((at + to * k) % Stations + Stations) % Stations] is > 0 and var l) { costs += l * (way + step * k) / all; last = k; }
                if (costs < least) (least, best) = (costs, (at, to, last));
            }
        }
        if (least == long.MaxValue) return null;
        party.To = best.To;
        while (best.Steps > 0 && Picture.Far(s.Motion, _places[((best.At + best.To) % Stations + Stations) % Stations]) < step * 5 / 4) best = (((best.At + best.To) % Stations + Stations) % Stations, best.To, best.Steps - 1); // it is past the first one: no way back to that
        var way2 = Enumerable.Range(0, best.Steps + 1).Select(k => _places[((best.At + best.To * k) % Stations + Stations) % Stations]).Where(q => Free(s.Class, q)).ToArray();
        return way2.Length > 0 ? way2 : null;
    }

    /// <summary>The rim is empty: farther in, the place that is nearest.</summary>
    private (long X, long Y)[] Inside(ShipView s) => Enumerable.Range(Stations, _places.Length - Stations).Where(i => _canBe[i] <= _p.Tick).Select(i => _places[i]).OrderBy(q => Costly(s, q)).Take(1).ToArray();

    /// <summary>How long the straight way there is for it, the turn and the guns counted in.</summary>
    private long Costly(ShipView s, (long X, long Y) p) => Turns(s, p) + Leg((s.Motion.Xmm, s.Motion.Ymm), p);

    /// <summary>As far as it would fly while it turns there.</summary>
    private static long Turns(ShipView s, (long X, long Y) p) => Math.Abs((long)SpaceMath.Delta(s.Motion.H, SpaceMath.Direction(p.X - s.Motion.Xmm, p.Y - s.Motion.Ymm))) * s.Class.QuarterTicks / SpaceMath.QuarterTurn * s.Class.TopSpeed / 1000;

    /// <summary>From here to there, a stretch in the reach of a big enemy counting for `UnderGuns` times as much.</summary>
    private long Leg((long X, long Y) a, (long X, long Y) b)
    {
        int shot = Enumerable.Range(1, WaySteps).Count(k => (a.X + (b.X - a.X) * k / WaySteps, a.Y + (b.Y - a.Y) * k / WaySteps) is var q && _p.Foes.Exists(f => !f.Class.Small && Picture.Far(f.M, q) < f.Class.LongReachMm));
        return SpaceMath.Length(b.X - a.X, b.Y - a.Y) * (WaySteps + (UnderGuns - 1) * shot) / WaySteps;
    }
}
