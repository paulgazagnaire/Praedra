namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: a ship that must not get away is not where it looked for it. It knows how fast that ship is, where it can have begun and what its own ships have looked at since, so it knows where it can be by now. One fast small ship flies
/// along the rim, for that is where a ship leaves, the way round on which it should meet it soonest; when it has found it a big one goes there and destroys it. Nobody tells it where the ship is. rule: m7-space-battle §30.9 (order 228, T784)
/// </summary>
public sealed partial class ComputerAdmiral
{
    private const int Stations = 24;             // so many places on the rim
    private const long RimMm = 1_000_000;        // so far from the edge they lie. DEFAULT
    private const int SpreadTicks = 50;          // so often it asks where that ship can have got to, and whether the way is still the best
    private const int UnderGuns = 2;             // a stretch in the reach of a big enemy counts for so much more. With 4 the scout flew away from them first and came to the edge behind them last. DEFAULT
    private const long AloneMm = 4_000_000;      // a ship of the task that far from every big ship of its side has left their line. DEFAULT
    private const long TurnsMm = 6_000_000;      // and to turn round, or to begin somewhere else, for so much. DEFAULT
    private const long RoundMm = 2_000_000;      // round the enemy it flies so far, or twice as far, aside of the straight way. DEFAULT
    private const long LikelyMm = 2_000_000;     // so far from where it began it is half as likely as there. DEFAULT
    private const int Nowhere = int.MaxValue;    // it cannot be there
    private (long X, long Y)[] _places = Array.Empty<(long, long)>(); // first the stations, clockwise, then the squares farther in
    private ulong[] _hides = Array.Empty<ulong>(); // which clouds each lies in
    private int[] _canBe = Array.Empty<int>();   // from which tick on it can be there
    private readonly SortedDictionary<int, (long X, long Y)> _lastSeen = new(); // by ship of the task: where, as long as it is known
    private int _touchAt = -1, _wereLeft, _wereMost; // since when they are in contact, and how many ships of the task there were at the last look and at first
    private readonly List<Party> _parties = new(); // those that look for a ship of the task

    /// <summary>
    /// Two for one ship of the task: a small one that looks for it along the rim, and a big one that destroys it, for the rounds of a small ship bounce off every shield (§12.10). `At` is the ship the big one is after,
    /// `Ring` the way of the one that looks, `From` the station it goes to first, `To` the way round: 1 clockwise, -1 the other.
    /// </summary>
    private sealed class Party { public int Scout = -1, Gun = -1, At = -1, From, To; public (long X, long Y)[] Ring = []; }

    /// <summary>Every look: where a ship of the task that nobody knows of can be by now.</summary>
    private void Traces(SpaceTask task)
    {
        int left = _p.View.TaskLeft; var known = _p.Foes.Where(f => task.Ships.Contains(f.Id)).ToList(); long pace = _p.View.TaskPace;
        if (_places.Length == 0)
        {
            if (_squares.Length == 0) Squares();
            long rim = _p.View.Scene.RadiusMm - RimMm;
            _places = Enumerable.Range(0, Stations).Select(k => SpaceMath.Turn / Stations * k).Select(h => (SpaceMath.Scale(rim, SpaceMath.Sin(h)), SpaceMath.Scale(rim, SpaceMath.Cos(h)))).Concat(_squares.Where(q => SpaceMath.Length(q.X, q.Y) < rim - RimMm)).ToArray();
            _hides = _places.Select(GasAt).ToArray(); _canBe = _places.Select(q => Began(q) ? 0 : Nowhere).ToArray(); _wereLeft = _wereMost = left;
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

    /// <summary>
    /// As long as one of the ships they came for has not been seen: a party for each of them and for each that is known and alone, two at the most, and no two the same way round. They set out soon after the first contact, on Easy much later
    /// (`LooksS`). A small ship sets out from the start when two are to be found, or on Hard, as long as another one stays with the fleet as its eyes; a big one never does: whoever splits up on the way in is beaten one by one.
    /// </summary>
    private void Look(SpaceTask task, List<Known> prey)
    {
        if (_touchAt < 0 && InTouch()) _touchAt = _p.Tick;
        bool late = _touchAt >= 0 && _p.Tick - _touchAt >= _d.LooksS * 10, looks = prey.Count < _p.View.TaskLeft && (late || _d.LooksAtOnce || !Beginner && _wereMost > 1) && _canBe.Any(t => t <= _p.Tick);
        int asked = Math.Min(2, (looks ? _p.View.TaskLeft - prey.Count : 0) + (Beginner ? 0 : prey.Count(Alone)));
        while (_parties.Count < asked) _parties.Add(new Party());
        if (_touchAt < 0 && _parties.Count > asked) _parties.RemoveRange(asked, _parties.Count - asked); // a bait: there is a big ship beside it after all, and the fight has not begun
        foreach (var party in _parties)
            if (looks && (late || party.Scout >= 0 || _p.Small.Count > 1 + _parties.Count(q => q.Scout >= 0))) Ahead(party);
            else party.Scout = -1;
        int guns = Math.Min(_parties.Count, _p.View.TaskLeft);
        foreach (var party in _parties.OrderBy(q => q.Gun < 0)) // who has one keeps it
            if (guns-- > 0) Gun(party, prey, late && looks && _parties.TrueForAll(q => q.Scout < 0));
            else (party.Gun, party.At) = (-1, -1);
    }

    /// <summary>
    /// It is known, and none of their big ships is near it: a gun goes there at once, whoever has come for it does not wait for the line. While he knows where none of them is he cannot tell. rule: m7-space-battle §30.9
    /// </summary>
    private bool Alone(Known f) => _p.Foes.Exists(b => !b.Class.Small && b.Id != f.Id) && !_p.Foes.Exists(b => !b.Class.Small && b.Id != f.Id && Picture.Far(b.M, f.M) < AloneMm);

    /// <summary>The small one of them: the fastest that is free. When it is shot, the next one goes.</summary>
    private void Ahead(Party party)
    {
        bool Can(ShipView x) => !Picture.Drifts(x) && x.Order?.Kind != SpaceOrderKind.Retreat && !_parties.Exists(q => q != party && q.Scout == x.Id);
        if (_p.Small.Find(x => x.Id == party.Scout && Can(x)) is not { } s)
        {
            (party.Scout, party.Ring) = (-1, []);
            if (_p.Small.Where(Can).OrderByDescending(x => x.Class.TopSpeed).ThenByDescending(x => x.Hull + x.Shield).ThenBy(x => x.Id).FirstOrDefault() is not { } next) return;
            (s, party.Scout, party.To) = (next, next.Id, 0);
        }
        AlongRim(s, party);
    }

    /// <summary>
    /// The big one of them stays in the line until a ship they came for is known: the one that is there first goes, and it changes only for one that is there in half the time. When no small ship is left to look, the fastest big one does. On Easy only one goes that has no enemy.
    /// </summary>
    private void Gun(Party party, List<Known> prey, bool looks)
    {
        bool Can(ShipView x) => !Picture.Drifts(x) && x.Order?.Kind != SpaceOrderKind.Retreat && !Grips(x) && !(Beginner && AtOne(x)) && !_parties.Exists(q => q != party && q.Gun == x.Id);
        long When(ShipView x) => prey.Count == 0 ? -x.Class.TopSpeed : prey.Min(f => Math.Max(0, Costly(x, (f.M.Xmm, f.M.Ymm)) - x.Class.LongReachMm * 2L / 3)) * 1000 / x.Class.TopSpeed;
        var first = _p.Big.Where(Can).OrderBy(When).ThenByDescending(x => x.Class.LongReachMm).ThenBy(x => x.Id).FirstOrDefault();
        var at = prey.Where(f => prey.Count < _parties.Count(q => q.Gun >= 0) || !_parties.Exists(q => q != party && q.Gun >= 0 && q.At == f.Id));
        if (first == null || !at.Any() && !(looks && prey.Count == 0 && party == _parties[0])) { (party.Gun, party.At) = (-1, -1); return; }
        var s = _p.Big.Find(x => x.Id == party.Gun && Can(x));
        if (s == null || prey.Count > 0 && When(first) * 2 < When(s)) (s, party.Gun, party.Ring) = (first, first.Id, []);
        if (at.OrderBy(f => f.Id != party.At).ThenBy(f => Picture.Far(s.Motion, f.M)).ThenBy(f => f.Id).FirstOrDefault() is { } f)
        {
            party.At = f.Id;
            if (!f.Seen || Picture.Far(s.Motion, f.M) > s.Class.LongReachMm) { Go(s, Meets(s, f)); return; }
            if (Beginner) return; // there he takes the nearest, as always (§30.12)
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id);
            if (s.Order is not { Kind: SpaceOrderKind.Attack } a || a.Target != f.Id) Give(SpaceOrder.Attack(s.Id, f.Id));
            return;
        }
        party.At = -1; AlongRim(s, party);
    }

    /// <summary>Along the rim or, when it can be nowhere there, farther in.</summary>
    private void AlongRim(ShipView s, Party party)
    {
        if (party.Ring.Length == 0 || _p.Tick % SpreadTicks == 1) party.Ring = AroundRim(s, party) ?? Inside(s);
        if (party.Ring.Length > 0) Go(s, party.Ring);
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
            at = Runs(f.M, far, rim);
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

    /// <summary>Where a ship will be that flies on so far as it does now: straight on, and from the edge along it, the way round that its bow is nearer to.</summary>
    private static (long X, long Y) Runs(Motion m, long far, long rim)
    {
        (long X, long Y) On(long d) => (m.Xmm + SpaceMath.Scale(d, SpaceMath.Sin(m.H)), m.Ymm + SpaceMath.Scale(d, SpaceMath.Cos(m.H)));
        if (On(far) is var end && SpaceMath.Length(end.X, end.Y) <= rim) return end;
        long there = 0, beyond = far; // so far it is to the edge
        while (beyond - there > RimMm / 10) if (On((there + beyond) / 2) is var half && SpaceMath.Length(half.X, half.Y) <= rim) there = (there + beyond) / 2; else beyond = (there + beyond) / 2;
        var turns = On(there); int at = SpaceMath.Direction(turns.X, turns.Y); long round = (far - there) * SpaceMath.Turn / (Math.Max(rim, SpaceMath.Length(turns.X, turns.Y)) * 710 / 113); // 2 pi
        int h = SpaceMath.Wrap(at + (SpaceMath.Delta(at, m.H) >= 0 ? round : -round)); return (SpaceMath.Scale(rim, SpaceMath.Sin(h)), SpaceMath.Scale(rim, SpaceMath.Cos(h)));
    }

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
        int next = party.From; for (int k = 0; k < Stations && likely[next] == 0; k++) next = Round(next + party.To); // the first one on its way that it has not looked at
        for (int at = 0; at < Stations; at++)
        {
            if (Behind(s.Motion, _places[at])) continue;
            long way = Costly(s, _places[at]);
            foreach (int to in new[] { 1, -1 })
            {
                if (_parties.Exists(q => q != party && q.Scout >= 0 && q.To == to)) continue;
                long costs = party.To == 0 || to == party.To && at == next ? 0 : TurnsMm; int last = 0; // it leaves no hole behind it that it would have to come back for
                for (int k = 0; k < Stations; k++) if (likely[Round(at + to * k)] is > 0 and var l) { costs += l * (way + step * k) / all; last = k; }
                if (costs < least) (least, best) = (costs, (at, to, last));
            }
        }
        if (least == long.MaxValue) return null;
        while (best.Steps > 0 && Picture.Far(s.Motion, _places[Round(best.At + best.To)]) < step * 5 / 4) best = (Round(best.At + best.To), best.To, best.Steps - 1); // it is past the first one: no way back to that
        (party.From, party.To) = (best.At, best.To);
        var round = Enumerable.Range(0, best.Steps + 1).Select(k => _places[Round(best.At + best.To * k)]).Where(q => Free(s.Class, q)).ToArray();
        return round.Length > 0 ? round : null;
        static int Round(int k) => (k % Stations + Stations) % Stations;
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
