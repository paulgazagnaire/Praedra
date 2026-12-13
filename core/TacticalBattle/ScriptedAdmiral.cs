namespace Praedra.Core.TacticalBattle;

/// <summary>
/// The scripted computer admiral, version 1: a simple opponent so the first slice can be played. It reads only its side's view and gives the same
/// orders a player gives; it draws no random numbers. rule: m7-battle-tactical §16.2
/// </summary>
public sealed class ScriptedAdmiral : ITacticalAdmiral
{
    /// <summary>The focus is dropped after this many ticks unseen (10 s). rule: m7-battle-tactical §16.2 (focus fire)</summary>
    public const int FocusMemoryTicks = 100;

    private readonly TacticalMath _m;
    private bool _started, _aggressive, _retreating;
    private int _focus = -1;
    private Tile? _goal;
    private bool _engaged;
    private int _formStart = -1;
    private long _formHull;

    /// <summary>The longest the fleet waits for its line before it attacks anyway (30 s). rule: m7-battle-tactical §16.2 (advance as a line)</summary>
    public const int LineFormTicks = 300;

    private readonly TacticalParams _p;
    private int _engagedAt = -1;

    public ScriptedAdmiral(TacticalData data, TacticalParams p) { _m = new TacticalMath(data, p); _p = p; }

    /// <summary>True once the admiral has ordered its fleet out (its strength fell under the threshold).</summary>
    public bool Retreating => _retreating;

    private TClass C(string name) => _m.Data.Class(name);

    private static long Ratio(long hull, long max) => max <= 0 ? 0 : Math.Clamp(hull * 1000 / max, 0, 1000);

    public void Think(SideView view, IOrderSink orders)
    {
        var own = view.Own.Where(u => !u.IsSquadron).ToList();
        if (own.Count == 0)
        {
            // a side of squadrons only: they go in aggressive (nearest enemy, squadrons first). rule: m7-battle-tactical §12, §16.2
            if (!_started && view.Own.Count > 0)
            {
                _started = true;
                orders.Submit(new SetBehaviourOrder(view.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
            }
            return;
        }
        if (!_started)
        {
            _started = true;
            // the attacker goes in aggressive; the defender holds its zone (defensive) until it sees an enemy
            _aggressive = !view.IsDefender;
            orders.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), _aggressive ? Behaviour.Aggressive : Behaviour.Defensive));
        }

        Specials(view, own, orders);
        if (_retreating) { OrderOut(view, own, orders); return; }

        // morale: own x 100 < threshold x enemy, both from what the view shows. rule: m7-battle-tactical §16.2 (retreat)
        var mine = own.Select(u => new Fighting(C(u.ClassName), Ratio(u.Hull, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
        var theirs = view.Enemies.Where(e => !e.IsSquadron).Select(e => new Fighting(C(e.ClassName), Ratio(e.Hull, e.HullMax), e.Shield, 0))
            .Concat(view.Markers.Select(m => new Fighting(C(m.ClassName), Ratio(m.Hull, m.HullMax), m.Shield, 0))).ToList();
        if (theirs.Count > 0 && _m.ShouldRetreat(_m.Strength(mine, theirs), _m.Strength(theirs, mine)))
        {
            _retreating = true;
            OrderOut(view, own, orders);
            return;
        }

        // known targets: seen enemy capital ships, and markers (for a focus kept 10 s after it was last seen)
        var seen = view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => e.Id).ToList();
        // the defender holds its zone until an enemy unit is within its own capital ships' sight, it is shot, or hiding has ended: what its
        // scouts see far away does not pull it out of its home ground (Admiral, review of Step 3). rule: m7-battle-tactical §16.2
        long pool = own.Sum(u => u.Hull + u.Shield);
        if (view.IsDefender && !_aggressive)
        {
            bool shot = _lastPool >= 0 && pool < _lastPool;
            _lastPool = pool;
            bool near = view.HidingEnded || shot || view.Enemies.Any(e => own.Any(u => u.Tiles.Any(t => e.Tiles.Any(x =>
                Field.Steps(t, x) <= 1 || Field.Within(t, x, u.Sight)))));
            if (!near)
            {
                Wings(view, own, orders);
                return;
            }
        }
        if (seen.Count > 0 && !_aggressive)
        {
            _aggressive = true;
            orders.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }
        bool focusOk = _focus >= 0 && (seen.Any(e => e.Id == _focus) || view.Markers.Any(m => m.Id == _focus && view.Tick - m.LastSeenTick < FocusMemoryTicks));
        if (!focusOk) _focus = -1;
        if (seen.Count == 0 && view.Markers.Count == 0) { _engaged = false; _formStart = -1; } // nobody known: the next contact starts with a line again
        if (_focus < 0 && seen.Count > 0) _focus = Best(seen, mine, theirs).First().Id;
        Wings(view, own, orders);

        if (_focus >= 0)
        {
            // form a line, then attack together: on contact the fleet forms a flat line across the way to the nearest enemy, just outside its own
            // longest reach (or where its nearest ship already is, if closer), each ship on its own tile facing the enemy; when every ship is in
            // place, or after LineFormTicks, or once one of them is hit, every ship attacks. rule: m7-battle-tactical §16.2 (advance as a line)
            if (!_engaged)
            {
                if (_formStart < 0)
                {
                    _formStart = view.Tick;
                    _formHull = own.Sum(u => u.Hull + u.Shield); // shield hits count as hits (Ponytail on #578)
                    FormLine(view, own, seen, orders);
                    _goal = null;
                    return;
                }
                bool placed = own.All(u => u.Order != OrderKind.Move);
                bool hit = own.Sum(u => u.Hull + u.Shield) < _formHull;
                if (!placed && !hit && view.Tick - _formStart < LineFormTicks) { _goal = null; return; }
                _engaged = true;
                _engagedAt = view.Tick;
            }
            bool spread = _p.ScriptedSpreadOnContact && view.Tick - _engagedAt < LineFormTicks;
            // focus fire: every ship that can hurt the focus attacks it; the others take the best target they can hurt. rule: m7-battle-tactical §16.2
            var ranked = seen.Count > 0 ? Best(seen, mine, theirs).ToList() : new List<UnitView>();
            var (fc, fup) = TargetInfo(view, _focus);
            foreach (var u in own)
            {
                var uc = C(u.ClassName);
                if (!uc.HasWeapon || u.Order == OrderKind.Retreat || u.Order == OrderKind.HoldBeam) continue;
                int target = _focus;
                if (spread)
                {
                    // round 2c experiment: for the first LineFormTicks after the line engages, each ship takes the nearest enemy it can hurt, so the
                    // line enters reach together instead of converging on one focus. rule: m7-battle-tactical §16.2 (experiment, DEFAULT off)
                    var near = seen.Where(e => CanHurt(uc, C(e.ClassName), e.Shield > 0)).OrderBy(e => Field.Dist2(u.Anchor, e.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (near != null) target = near.Id;
                }
                else if (!CanHurt(uc, fc, fup))
                {
                    var alt = ranked.FirstOrDefault(e => e.Id != _focus && CanHurt(uc, C(e.ClassName), e.Shield > 0));
                    if (alt != null) target = alt.Id;
                }
                if (u.Order == OrderKind.Attack && u.OrderTarget == target) continue;
                orders.Submit(new AttackOrder(new[] { u.Id }, target));
            }
            _goal = null;
            return;
        }

        // nobody known: the attacker keeps together and goes for the centre, then the newest marker; with no marker it searches the enemy's
        // deployment edge (centre, then east and west of it). The defender holds its zone. rule: m7-battle-tactical §16.2 (keep together;
        // the search after the centre is the rules lead's addition, see the Step 2 report: without it a blind attacker parks at the centre)
        if (view.IsDefender) return;
        var movers = own.Where(u => u.Order != OrderKind.Retreat).ToList();
        if (movers.Count == 0 || movers.Any(u => u.Order != OrderKind.None)) return; // a bound is under way
        // moves in bounds of BoundTiles: the group stops after each bound until every ship is in place and faces the way on, so it meets the enemy
        // in shape instead of strung out (turns cost the slow hulls seconds they never make up). rule: m7-battle-tactical §16.2 (advance as a line)
        long n = movers.Count, mx = movers.Sum(u => (long)u.Anchor.X), my = movers.Sum(u => (long)u.Anchor.Y);
        var lead = movers.OrderBy(u => { long a = u.Anchor.X * n - mx, b = u.Anchor.Y * n - my; return a * a + a * b + b * b; }).ThenBy(u => u.Id).First().Anchor;
        var newest = view.Markers.OrderByDescending(m => m.LastSeenTick).ThenBy(m => m.Id).FirstOrDefault();
        var route = Search(view);
        Tile goal;
        if (newest != null) goal = newest.Anchor;
        else
        {
            if (_search >= route.Length) _search = 1;
            // a search tile on debris the side knows is skipped: waiting to stand on a rock parked the fleet for good (Ponytail on #578,
            // about 1 game in 4 or 5)
            var known = new HashSet<Tile>(view.KnownDebris); // membership only
            for (int k = 0; k < route.Length && known.Contains(route[_search]); k++) _search = _search + 1 >= route.Length ? 1 : _search + 1;
            goal = route[_search];
            if (known.Contains(goal)) return; // every search tile is on known debris
            // reached, or no closer than after the last bound (a goal it cannot reach, such as the unseen middle of a rock): the next one
            bool stuck = _lastGoal == goal && Field.Dist2(lead, goal) >= _lastDist;
            if (stuck || Field.Steps(goal, lead) <= 1)
            {
                _search++;
                if (_search >= route.Length) _search = 1;
                goal = route[_search];
                if (known.Contains(goal)) return; // skipped at the next think
            }
            _lastGoal = goal; _lastDist = Field.Dist2(lead, goal);
        }
        int dx = goal.X - lead.X, dy = goal.Y - lead.Y, c = Field.Steps(lead, goal);
        if (c == 0) return;
        var step = c <= BoundTiles ? goal : new Tile(lead.X + dx * BoundTiles / c, lead.Y + dy * BoundTiles / c);
        if (view.KnownDebris.Contains(step)) step = goal;
        if (view.KnownDebris.Contains(step)) return;
        _goal = goal;
        orders.Submit(new MoveOrder(movers.Select(u => u.Id).ToList(), new[] { step }, Dirs.Toward(lead, goal)));
    }

    /// <summary>
    /// Specials: every interdictor switches its field on once an enemy unit is seen and keeps it on; a free Hold beam (power and counter allowing)
    /// takes the nearest seen smaller enemy capital ship whose jump countdown runs (the spool-up is seen). rule: m7-battle-tactical §16.2 (hold and interdiction)
    /// </summary>
    private void Specials(SideView view, List<UnitView> own, IOrderSink orders)
    {
        if (view.Enemies.Count > 0)
            foreach (var u in own)
                if (!u.Interdicting && C(u.ClassName).GravityWell > 0) orders.Submit(new InterdictionOrder(u.Id, true));
        var leaving = view.Enemies.Where(e => !e.IsSquadron && e.CountdownTicksLeft >= 0 && e.HeldBy < 0).ToList();
        if (leaving.Count == 0) return;
        var taken = new HashSet<int>(own.Where(u => u.Order == OrderKind.HoldBeam).Select(u => u.OrderTarget));
        foreach (var h in own.OrderBy(u => u.Id))
        {
            var hc = C(h.ClassName);
            if (hc.HoldBeamPower < _p.HoldBeamMinPower || hc.HoldBeamReach <= 0 || h.Order is OrderKind.HoldBeam or OrderKind.Retreat || h.Holding >= 0) continue;
            if (h.Hits is { Count: > 2 } hits && hits[2] > 0) continue;
            var t = leaving.Where(e => !taken.Contains(e.Id) && C(e.ClassName).HullMilli < hc.HullMilli)
                .OrderBy(e => Field.Dist2(h.Anchor, e.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
            if (t == null) continue;
            taken.Add(t.Id);
            orders.Submit(new HoldBeamOrder(h.Id, t.Id));
        }
    }

    /// <summary>The length of one bound of the blind advance (4 tiles). rule: m7-battle-tactical §16.2 (advance as a line)</summary>
    public const int BoundTiles = 4;

    private int _search;
    private long _lastPool = -1;
    private Tile? _lastGoal;
    private long _lastDist;

    /// <summary>The blind attacker's search: the field centre, then the enemy's edge zone: middle, east, west.</summary>
    private static Tile[] Search(SideView view)
    {
        int R = view.D / 2, y = (view.North ? 1 : -1) * (R - 3), x = R / 2;
        // hexes: (0, y) lies straight south (or north) of the centre; the side points sit at three quarters of that depth
        return new[] { new Tile(0, 0), new Tile(0, y), Dirs.At(x, 2 * (y * 3 / 4)), Dirs.At(-x, 2 * (y * 3 / 4)) };
    }

    private bool CanJump(UnitView u)
    {
        var c = C(u.ClassName);
        return c.Hyperdrive > 0 && (u.Hits is not { Count: > 4 } h || h[4] < Math.Max(1, c.HyperdriveComponents));
    }

    private void OrderOut(SideView view, List<UnitView> own, IOrderSink orders)
    {
        // only ships whose hyperdrive still works: the engine refuses the rest (NoHyperdrive), and a refused order was re-sent every beat
        // (step 6 marks, row 1d seed 69). rule: m7-battle-tactical §14.3
        var ids = own.Where(u => u.Order != OrderKind.Retreat && CanJump(u)).Select(u => u.Id).ToList();
        if (ids.Count > 0) orders.Submit(new RetreatOrder(ids));
        // squadrons leave only inside a carrier: recall every carrier's launched squadrons (once). rule: m7-battle-tactical §13.6
        foreach (var c in own.Where(c => view.Own.Any(q => q.IsSquadron && !q.Docked && q.Carrier == c.Id && q.Order != OrderKind.Recall)))
            orders.Submit(new RecallOrder(c.Id));
    }

    /// <summary>
    /// Fighters: carriers launch on first sight (their behaviour does it). Each wing attacks the nearest seen enemy squadron within
    /// ScriptedWingGuardTiles of the admiral's capital ships, else the focus target; with neither it keeps its behaviour (defends its carrier).
    /// rule: m7-battle-tactical §16.2 (fighters)
    /// </summary>
    private void Wings(SideView view, List<UnitView> own, IOrderSink orders)
    {
        var squads = view.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Recall).ToList();
        if (squads.Count == 0) return;
        long g = _p.ScriptedWingGuardTiles;
        var threats = view.Enemies.Where(e => e.IsSquadron && own.Any(c => c.Tiles.Any(t => Field.Steps(t, e.Anchor) <= g))).ToList();
        bool focusKnown = _focus >= 0 && (view.Enemies.Any(e => e.Id == _focus) || view.Markers.Any(m => m.Id == _focus));
        foreach (var wing in squads.GroupBy(q => q.Wing).OrderBy(w => w.Key))
        {
            var lead = wing.OrderBy(q => q.Id).First();
            int target = threats.OrderBy(e => Field.Dist2(lead.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(-1).First();
            if (target < 0 && focusKnown) target = _focus;
            if (target < 0) continue;
            var ids = wing.Where(q => !(q.Order == OrderKind.Attack && q.OrderTarget == target)).Select(q => q.Id).ToList();
            if (ids.Count > 0) orders.Submit(new AttackOrder(ids, target));
        }
    }

    /// <summary>
    /// The line: direction d from the fleet's mean tile to the nearest seen enemy ship E; the line's middle P lies L tiles from E back along d,
    /// L = min(1 + the longest reach in the fleet, the distance of the fleet's nearest ship to E); the ships, sorted along the line's axis (d turned
    /// 90 degrees), take every second tile along that axis through P in the same order (no crossing); a tile off the field, on known debris or taken
    /// moves to the nearest free one. Each ship gets its own Move order with facing d. Integer only. rule: m7-battle-tactical §16.2
    /// </summary>
    private static void FormLine(SideView view, List<UnitView> own, List<UnitView> seen, IOrderSink orders)
    {
        var ships = own.Where(u => u.Order != OrderKind.Retreat).ToList();
        if (ships.Count == 0 || seen.Count == 0) return;
        long n = ships.Count, mx = ships.Sum(u => (long)u.Anchor.X), my = ships.Sum(u => (long)u.Anchor.Y);
        var mean = new Tile((int)(mx / n), (int)(my / n));
        var e = seen.OrderBy(x => Field.Dist2(mean, x.Anchor)).ThenBy(x => x.Id).First();
        int d = Dirs.Toward(mean, e.Anchor);
        var perp = Dirs.Perp(d); // across the way, √3 hex steps a slot: a free hex between ships
        int reach = 1 + ships.Max(u => u.Reach is { Count: > 0 } r ? r.Max() : 1);
        int near = ships.Min(u => Field.Steps(u.Anchor, e.Anchor));
        int L = Math.Max(1, Math.Min(reach, near));
        var back = Dirs.Vec(d);
        var mid = new Tile(e.Anchor.X - back.X * L, e.Anchor.Y - back.Y * L);
        int R = view.D / 2;
        var debris = new HashSet<Tile>(view.KnownDebris);
        var taken = new HashSet<Tile>();
        bool Ok(Tile t) => Field.InDisc(t, R) && !debris.Contains(t) && !taken.Contains(t);
        var order = ships.OrderBy(u => Dirs.Dot2(perp, u.Anchor)).ThenBy(u => u.Id).ToList();
        for (int i = 0; i < order.Count; i++)
        {
            // slots around the middle: -n/2 .. (an even count has one more slot on the minus side)
            int k = i - order.Count / 2;
            var t = new Tile(mid.X + perp.X * k, mid.Y + perp.Y * k);
            if (!Ok(t))
            {
                Tile best = t; long bd = long.MaxValue;
                foreach (var c in Field.DiscTiles(R))
                    {
                        if (!Ok(c)) continue;
                        long dd = Field.Dist2(c, t);
                        if (dd < bd) { bd = dd; best = c; }
                    }
                t = best;
            }
            taken.Add(t);
            orders.Submit(new MoveOrder(new[] { order[i].Id }, new[] { t }, d));
        }
    }

    private static int Isqrt(long v)
    {
        long r = 0;
        while ((r + 1) * (r + 1) <= v) r++;
        return (int)r;
    }

    private (TClass Class, bool ShieldUp) TargetInfo(SideView view, int id)
    {
        var e = view.Enemies.FirstOrDefault(x => x.Id == id);
        if (e != null) return (C(e.ClassName), e.Shield > 0);
        var m = view.Markers.First(x => x.Id == id);
        return (C(m.ClassName), m.Shield > 0);
    }

    private bool CanHurt(TClass shooter, TClass target, bool shieldUp)
    {
        foreach (var v in _m.PerBattery(shooter, target, shieldUp)) if (v > 0) return true;
        return false;
    }

    /// <summary>
    /// Seen enemy capital ships by today's target score against the fleet's summed dps: threat x min(1000, expected x 1000 / (hull + shield)),
    /// threat = cost-weighted mean facing dps of the enemy against our ships, expected = our summed facing dps x ExpectedHorizon. Ties lowest id.
    /// rule: m7-battle-tactical §16.2 (focus fire), §10.5 iii
    /// </summary>
    private IEnumerable<UnitView> Best(List<UnitView> seen, List<Fighting> mine, List<Fighting> theirs)
    {
        long w = mine.Sum(x => (long)x.Class.Cost);
        var scored = new List<(UnitView E, long Score)>();
        foreach (var e in seen)
        {
            var ef = new Fighting(C(e.ClassName), Ratio(e.Hull, e.HullMax), e.Shield, 0);
            long threat = 0, dps = 0;
            foreach (var o in mine)
            {
                threat += o.Class.Cost * _m.FacingDps(ef, o);
                dps += _m.FacingDps(o, ef);
            }
            if (w > 0) threat /= w;
            long remaining = Math.Max(1, e.Hull + e.Shield);
            long score = threat * Math.Min(1000, dps * _m.P.ExpectedHorizon * 1000 / remaining);
            scored.Add((e, score));
        }
        return scored.OrderByDescending(x => x.Score).ThenBy(x => x.E.Id).Select(x => x.E);
    }
}
