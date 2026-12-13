using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>Why a computer admiral ordered its fleet out (balance tables and tests). rule: m7-battle-tactical §16.4.8</summary>
public enum LeaveCase { None = 0, HandBeaten = 1, Beaten = 2, CollectiveAfterHit = 3, CollectiveOutmatched = 4, CollectiveLate = 5, CollectiveAhead = 6 }

/// <summary>
/// The computer admiral (Admiral's spec 10-computer-admiral-spec.md, drafts 1 and 2). It reads only its side's view and the read-only queries of
/// <see cref="IAdmiralContext"/>, gives the orders a player gives, and draws only from its own generator. Two characters share every rule and
/// differ in a few data rows: the Hand's admiral is a machine that comes straight on; the Collective's hits first, hurts something and is gone.
/// rule: m7-battle-tactical §16.4
/// </summary>
public sealed class ComputerAdmiralV1 : IComputerAdmiral
{
    private readonly TacticalMath _m;
    private readonly TacticalParams _p;
    private readonly ComputerAdmiralParams _a;
    private readonly Side _side;
    private IAdmiralContext? _ctx;

    // read-only to the outside: what the admiral decided (tables, tests)
    public LeaveCase Left { get; private set; }
    public int LeaveTick { get; private set; } = -1;
    public int LeaveRatio { get; private set; } = -1;
    /// <summary>The opening route the attacker drew: -1 left, 0 centre, +1 right (2 = not drawn).</summary>
    public int Route { get; private set; } = 2;
    /// <summary>The defender's hold position: the shift it gave its deployment (0,0 = kept the sheet's formation).</summary>
    public Tile HoldShift { get; private set; }
    /// <summary>The strength ratio of its last read (ours x 100 / theirs; 100 when no enemy is known).</summary>
    /// <summary>The ratio when the shooting started (-1 before); case (a) measures its drop from here. rule: m7-battle-tactical §16.4.3</summary>
    public int ContactRatio => _contactRatio;
    public int Ratio { get; private set; } = 100;
    /// <summary>Tick the defender's line sprang (-1: not yet, or not a defender).</summary>
    public int SprangAt { get; private set; } = -1;
    /// <summary>Every order this admiral gave that replaced a live order of the same unit: (tick, unit). Test 8.</summary>
    public List<(int Tick, int Unit)> Replaced { get; } = new();

    private bool _started, _leaving, _sprung, _engaged, _broke;
    private int _formStart = -1;
    private int _firstPlaced = -1; // the tick the first ship of a forming line stood on its slot (-1: none yet)
    private HashSet<Tile> _debris = new(); // the side's known debris this think (membership only)
    private readonly HashSet<int> _cover = new(); // the rearguard: ships told to cover the withdrawal (membership only). rule: §16.4.11
    private int _lastReachEdge; // our reach minus theirs at the last read with anybody known (seen or a fresh marker)
    private long _formPool, _lastPool = -1;
    private int _focus = -1, _focusSeen = -1;
    private int _firstShot = -1, _contactRatio = -1;
    private int _scoutCarrier = -1;
    private int _search;
    private Tile? _lastGoal, _moveGoal;
    private long _lastDist;
    // lookups only, never iterated where order could matter (hard rule 3)
    private readonly Dictionary<int, int> _given = new();
    private readonly SortedDictionary<int, long> _minShare = new();
    private readonly Dictionary<int, long> _enemyPool = new();
    private readonly SortedSet<int> _recalled = new();

    /// <param name="style">Whose way of fighting it follows (DEFAULT its own side's): a Collective fleet with the Hand's style stands and fights.
    /// For the mirror checks where the same admiral must lead both sides (rules lead, hex grid re-runs); never set in the game.</param>
    public ComputerAdmiralV1(TacticalData data, TacticalParams p, Side side, ComputerAdmiralParams? a = null, Side? style = null)
    {
        _m = new TacticalMath(data, p); _p = p; _side = side; _a = a ?? new ComputerAdmiralParams(); _style = style ?? side;
    }

    private readonly Side _style;

    public void Attach(IAdmiralContext context) => _ctx = context;

    private bool Hand => _style == Side.Hand;
    private TClass C(string name) => _m.Data.Class(name);
    private static long Share(long hull, long max) => max <= 0 ? 0 : Math.Clamp(hull * 1000 / max, 0, 1000);

    /// <summary>Raw firepower of a class: shot damage x guns / reload, every battery (milli per tick). rule: §16.4 (read, draft 2 item 5)</summary>
    private static long Raw(TClass c)
    {
        long f = 0;
        foreach (var b in c.Batteries) f += b.ShotMilli * b.Guns / Math.Max(1, b.Reload);
        return f;
    }

    /// <summary>A side's reach: the largest R such that the ships whose longest side reaches R hold ReachSharePercent of the side's raw firepower.
    /// rule: §16.4 (read, draft 2 item 5)</summary>
    private int SideReach(IEnumerable<TClass> ships)
    {
        var l = ships.Where(c => c.HasWeapon).Select(c => (R: c.LongestReach, F: Raw(c))).OrderByDescending(x => x.R).ToList();
        long total = l.Sum(x => x.F);
        if (total <= 0) return 0;
        long acc = 0;
        foreach (var x in l)
        {
            acc += x.F;
            if (acc * 100 >= total * _a.ReachSharePercent) return x.R;
        }
        return l[^1].R;
    }

    /// <summary>Nearest pair of footprint tiles within r (QA-151; no line test: the view is the admiral's only knowledge).</summary>
    private static bool Near(IReadOnlyList<Tile> a, IReadOnlyList<Tile> b, int r)
    {
        foreach (var x in a) foreach (var y in b) if (Field.Within(x, y, r)) return true;
        return false;
    }

    /// <summary>Within r with a line clear of the debris the side knows: what a ship can really shoot at (an out-ranging line that counted
    /// distance only sat 15 minutes behind a rock it knew, never firing; QA-154 sweep, mixed matchup seed 225). rule: §16.4.6</summary>
    private bool NearClear(IReadOnlyList<Tile> a, IReadOnlyList<Tile> b, int r)
    {
        foreach (var x in a) foreach (var y in b) if (Field.Within(x, y, r) && (_ctx?.KnownClear(x, y) ?? true)) return true;
        return false;
    }

    private static long FootDist2(IReadOnlyList<Tile> a, IReadOnlyList<Tile> b)
    {
        long best = long.MaxValue;
        foreach (var x in a) foreach (var y in b) best = Math.Min(best, Field.Dist2(x, y));
        return best;
    }

    private static Tile Mean(IReadOnlyCollection<Tile> ts)
    {
        long n = Math.Max(1, ts.Count), x = ts.Sum(t => (long)t.X), y = ts.Sum(t => (long)t.Y);
        return new Tile((int)(x / n), (int)(y / n));
    }

    // ================================================================== order gate. rule: §16.4.1 (limits; draft 2 item 11)

    /// <summary>A unit may take an order that replaces its live order only OrderGapTicks after its last one.</summary>
    private bool Free(UnitView u, int tick) => !_rescue.Contains(u.Id) && (u.Order == OrderKind.None || !_given.TryGetValue(u.Id, out int t) || tick - t >= _a.OrderGapTicks);

    // ================================================================== closing rows. rule: §16.4.10 (Admiral, QA-154)

    private readonly HashSet<int> _rescue = new(); // units sent off a closing row this beat (membership only)

    /// <summary>The tile's row closes within CloseAvoidTicks as far as this side is told, or is closed.</summary>
    private bool Soon(Tile t) => _ctx != null && _ctx.TicksUntilClosed(t) is int x && x >= 0 && x <= _a.CloseAvoidTicks;

    /// <summary>The tile itself, or the first tile on the way to the centre that is on the field, not known debris and not closing soon (the
    /// centre row never closes, so the walk ends).</summary>
    private Tile Safe(Tile t, ICollection<Tile> debris)
    {
        var c = new Tile(0, 0);
        for (int g = 0; g < 200 && t != c && (Soon(t) || debris.Contains(t) || !(_ctx?.In(t) ?? true)); g++) t = t.Step(Dirs.Toward(t, c));
        return t;
    }

    /// <summary>Never parks on or moves through a row due to close within CloseAvoidTicks: a unit standing on one, or whose remaining path
    /// crosses one, is sent to the nearest safe tile toward the centre (retreating units and recalled squadrons are left alone: an edge is where they go).</summary>
    private void Rows(SideView view, IOrderSink orders, int tick)
    {
        _rescue.Clear();
        if (_ctx == null) return;
        var debris = new HashSet<Tile>(view.KnownDebris); // membership only
        foreach (var u in view.Own.Where(x => !x.Docked).OrderBy(x => x.Id))
        {
            if (u.Order is OrderKind.Retreat or OrderKind.Recall) continue; // a wing flying home to a leaving carrier is not turned back (T96d)
            bool on = Soon(u.Anchor), through = !on && u.Path is { Count: > 0 } p && p.Any(Soon);
            if (!on && !through) continue;
            var to = Safe(u.Anchor, debris);
            if (to == u.Anchor) continue;
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == to) { _rescue.Add(u.Id); continue; }
            if (!(u.Order == OrderKind.None || !_given.TryGetValue(u.Id, out int t) || tick - t >= _a.OrderGapTicks)) continue;
            Give(orders, new MoveOrder(new[] { u.Id }, new[] { to }), new[] { u }, tick);
            _rescue.Add(u.Id);
        }
    }

    /// <summary>The engine would take a Move for this own unit: engines that still turn (the engine's integer sublight) and no Hold beam on it.
    /// rule: m7-battle-tactical §11 (Move), §16.1 (an admiral gives only orders the engine takes; pace report D)</summary>
    private bool CanMove(UnitView u) => u.HeldBy == -1 && EnginesTurn(u);

    /// <summary>Its engines still turn: the engine's integer sublight, sublight x (4 - engine hits) / 4, is above 0. A sublight-3 ship (Decree,
    /// Writ) stops at 3 engine hits, a sublight-1 ship (Barge) at the first. The one test for "can move" in this admiral (Ponytail on #606).
    /// rule: m7-battle-tactical §3 (speed row)</summary>
    private bool EnginesTurn(UnitView u) => u.Hits is not { Count: > 3 } h || C(u.ClassName).Sublight * (4 - Math.Min(h[3], 4)) / 4 > 0;

    private void Give(IOrderSink sink, TacticalOrder o, IEnumerable<UnitView> units, int tick)
    {
        if (o is MoveOrder mo)
        {
            // a body move leaves out a ship that cannot move (it would refuse the whole order) and is never aimed at known debris
            if (mo.Waypoints.Any(w => _debris.Contains(w) || (_ctx != null && !_ctx.In(w)))) return;
            var all = units.ToList();
            var ok = all.Where(CanMove).ToList();
            if (ok.Count == 0) return;
            if (ok.Count < all.Count) { o = mo with { Units = ok.Select(u => u.Id).ToList() }; units = ok; }
        }
        foreach (var u in units)
        {
            if (u.Order != OrderKind.None) Replaced.Add((tick, u.Id));
            _given[u.Id] = tick;
        }
        sink.Submit(o);
    }

    // ================================================================== deploy. rule: §16.4.3

    /// <summary>
    /// The defender's hold position: every shift of the sheet's formation that keeps each ship on free zone tiles it knows is scored
    /// (4 x hidden debris in front of the line + open tiles in front within the side's reach - 6 x known debris inside the line's own box);
    /// "hidden" means the attacker does not know it at deployment (draft 2 item 9). One of the DeployChoices best (at least 3 tiles apart) is
    /// drawn from the admiral's generator. Facing kept; every ship then Defensive. rule: §16.4.3
    /// </summary>
    public void Deploy(SideView view, IOrderSink orders)
    {
        if (_ctx == null || !view.IsDefender) return;
        var caps = view.Own.Where(u => !u.IsSquadron).OrderBy(u => u.Id).ToList();
        if (caps.Count == 0) return;
        var zone = new HashSet<Tile>(view.Zone); // membership only
        var debris = new HashSet<Tile>(view.KnownDebris); // membership only
        int fwd = view.North ? 1 : -1; // north = smallest southing; the attacker comes from the other edge
        int reach = Math.Max(1, SideReach(caps.Select(u => C(u.ClassName))));
        int B = Field.BoundFor(view.D / 2);
        var all = caps.SelectMany(u => u.Tiles).ToList();
        var scored = new List<(Tile Off, long Score)>();
        // hexes: rows are counted in half rows of the centre's southing 2r + q (two half rows = one hex row), columns by q
        for (int dy = -B; dy <= B; dy++)
            for (int dx = -B; dx <= B; dx++)
            {
                var o = new Tile(dx, dy);
                bool ok = true;
                foreach (var t in all)
                {
                    var n = t + o;
                    if (!zone.Contains(n) || debris.Contains(n)) { ok = false; break; }
                }
                if (!ok) continue;
                int minX = int.MaxValue, maxX = int.MinValue, minS = int.MaxValue, maxS = int.MinValue;
                foreach (var t in all)
                {
                    var n = t + o;
                    minX = Math.Min(minX, n.X); maxX = Math.Max(maxX, n.X);
                    minS = Math.Min(minS, n.South); maxS = Math.Max(maxS, n.South);
                }
                int front = fwd > 0 ? maxS : minS;
                long cover = 0, fire = 0, split = 0;
                foreach (var d in view.KnownDebris)
                {
                    int ahead = (d.South - front) * fwd; // half rows
                    if (ahead >= 1 && ahead <= 12 && d.X >= minX - 2 && d.X <= maxX + 2 && !_ctx.AttackerKnowsAtDeployment(d)) cover++;
                    if (d.X >= minX && d.X <= maxX && d.South >= minS && d.South <= maxS) split++;
                }
                var front2 = new HashSet<Tile>(); // membership only
                for (int a = 1; a <= 2 * reach; a++)
                    for (int x = minX - reach / 2; x <= maxX + reach / 2; x++)
                    {
                        var t = Dirs.At(x, front + a * fwd);
                        if (_ctx.In(t) && !debris.Contains(t)) front2.Add(t);
                    }
                fire = front2.Count;
                scored.Add((o, 4 * cover + fire - 6 * split));
            }
        if (scored.Count == 0) return;
        var ranked = scored.OrderByDescending(x => x.Score).ThenBy(x => Field.Steps(new Tile(0, 0), x.Off)).ThenBy(x => Field.Order(x.Off)).ToList();
        var picks = new List<Tile>();
        foreach (var s in ranked)
        {
            if (picks.Count >= Math.Max(1, _a.DeployChoices)) break;
            if (picks.Any(q => Field.Steps(q, s.Off) < 3)) continue;
            picks.Add(s.Off);
        }
        var off = picks[_ctx.Rng.NextInt(0, picks.Count - 1)];
        HoldShift = off;
        if (off.X != 0 || off.Y != 0)
            // the leading ships along the shift move first, so a pure shift never lands on a ship not yet moved
            foreach (var u in caps.OrderByDescending(u => Dirs.Dot2(u.Anchor, off)).ThenBy(u => u.Id))
                orders.Submit(new PlaceOrder(u.Id, new Tile(u.Anchor.X + off.X, u.Anchor.Y + off.Y), u.Facing));
        orders.Submit(new SetBehaviourOrder(view.Own.Select(u => u.Id).ToList(), Behaviour.Defensive));
        _started = true;
    }


    // ================================================================== think. rule: §16.4

    public void Think(SideView view, IOrderSink orders)
    {
        if (view.Phase != Phase.Running) return;
        int tick = view.Tick;
        _debris = new HashSet<Tile>(view.KnownDebris); // membership only
        var caps = view.Own.Where(u => !u.IsSquadron).OrderBy(u => u.Id).ToList();
        if (!_started)
        {
            _started = true;
            if (caps.Count > 0) orders.Submit(new SetBehaviourOrder(view.Own.Select(u => u.Id).ToList(), Behaviour.Defensive));
            // a side of squadrons only goes in aggressive. rule: §16.4.2
            else if (view.Own.Count > 0) orders.Submit(new SetBehaviourOrder(view.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
            if (!view.IsDefender) DrawRoute();
            LaunchScouts(view, caps, orders, tick);
        }
        if (caps.Count == 0) return;

        // ---- the read. rule: §16.4.2
        // every seen enemy counts in the strength read until it has left the field or is destroyed: one standing on a row due to close can
        // still shoot and may step off (Admiral on #594). It is only left out of the targets: going after it means parking on a closing row
        // (Admiral, QA-154). rule: §16.4.2, §16.4.10
        var known = view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => e.Id).ToList();
        var seen = known.Where(e => !Soon(e.Anchor)).ToList();
        var fresh = view.Markers.Where(mk => tick - mk.LastSeenTick <= _a.MarkerMemoryTicks && !C(mk.ClassName).IsSquadron && !known.Any(e => e.Id == mk.Id)).OrderBy(mk => mk.Id).ToList();
        // hull left plus shield MAXIMUM of ships still alive, never current shields: a leave follows real damage, not a shield flicker (Admiral on #585)
        var mine = caps.Select(u => new Fighting(C(u.ClassName), Share(u.Hull, u.HullMax), u.ShieldMax, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
        var theirs = known.Select(e => new Fighting(C(e.ClassName), Share(e.Hull, e.HullMax), e.ShieldMax, 0))
            .Concat(fresh.Select(mk => new Fighting(C(mk.ClassName), Share(mk.Hull, mk.HullMax), mk.ShieldMax, 0))).ToList();
        int ratio = 100;
        if (theirs.Count > 0)
        {
            long ours = _m.Strength(mine, theirs), them = _m.Strength(theirs, mine);
            ratio = them <= 0 ? 999 : (int)Math.Min(999, ours * 100 / them);
        }
        Ratio = ratio;
        int ourReach = SideReach(caps.Select(u => C(u.ClassName)));
        int theirReach = theirs.Count > 0 ? SideReach(theirs.Select(f => f.Class)) : ourReach;
        int reachEdge = ourReach - theirReach;
        if (theirs.Count > 0) _lastReachEdge = reachEdge; // the last read with anybody known (seen or a fresh marker)
        long pool = caps.Sum(u => u.Hull + u.Shield);
        bool shot = _lastPool >= 0 && pool < _lastPool;
        _lastPool = pool;
        Track(view, known, fresh, shot, tick);
        if (_contactRatio < 0 && _firstShot >= 0 && theirs.Count > 0) _contactRatio = ratio; // the ratio when the shooting started

        Rows(view, orders, tick);
        Specials(view, caps, seen, ratio, orders, tick);
        GunlessOut(view, caps, known, fresh, orders, tick);

        if (!_leaving) CheckLeave(view, caps, theirs.Count > 0, ratio, tick);
        if (_leaving) { Leave(view, caps, seen, fresh, orders, tick); return; }

        // a held ship: every ship turns on the holder until it is free. rule: §16.4.5 (draft 2 item 10)
        int holder = caps.Where(u => u.HeldBy >= 0 && seen.Any(e => e.Id == u.HeldBy)).Select(u => u.HeldBy).DefaultIfEmpty(-1).First();

        // ---- the defender holds its ground until it springs. rule: §16.4.4 (find, close: defender)
        if (view.IsDefender && !_sprung)
        {
            int inReach = seen.Count(e => caps.Any(u => Near(u.Tiles, e.Tiles, Math.Max(1, C(u.ClassName).LongestReach))));
            bool spring = shot || view.HidingEnded || holder >= 0 || inReach >= _a.SpringShips || (inReach > 0 && inReach * 2 >= seen.Count);
            if (!spring) { Wings(view, caps, seen, orders, tick, false); return; }
            _sprung = true; _engaged = true; SprangAt = tick;
        }

        if (seen.Count == 0 && holder < 0)
        {
            bool focusKnown = _focus >= 0 && fresh.Any(mk => mk.Id == _focus) && tick - _focusSeen < _a.FocusLostTicks;
            if (!(_engaged && focusKnown))
            {
                // nobody seen: the next contact starts with a line again; find them. rule: §16.4.4
                _engaged = false;
                _formStart = -1; _firstPlaced = -1; _focus = -1;
                Wings(view, caps, seen, orders, tick, false);
                // out-ranging, the search toward a marker stops at our reach (within our sight) short of it, never inside it (hexes, T88)
                int shortBy = _lastReachEdge >= _a.ReachEdgeTiles ? Math.Min(ourReach, LineSight(caps)) : 0;
                if (!view.IsDefender || _sprung) Find(view, caps, fresh, orders, tick, shortBy);
                return;
            }
        }

        // ---- unarmed hulls (troop and cargo ships) stand behind the line's centre, outside every seen enemy's reach, and hold no slot in it
        // (Admiral, Step 6.2: the wider "utility" rule with interdictors failed its marks and was dropped). rule: §16.4.12
        if (_a.UnarmedStandOff && seen.Count > 0)
        {
            var util = caps.Where(Unarmed).ToList();
            if (util.Count > 0)
            {
                caps = caps.Where(u => !util.Contains(u)).ToList();
                StandBack(view, util, caps, seen, orders, tick);
                if (caps.Count == 0) { Wings(view, util, seen, orders, tick, true); return; }
            }
        }

        // ---- close: form the line just outside our reach, then every ship attacks together; out-ranged, the attacker charges. rule: §16.4.5
        if (!_engaged && holder < 0)
        {
            if (reachEdge <= -_a.ReachEdgeTiles) _engaged = true;
            else if (_formStart < 0)
            {
                _formStart = tick; _formPool = pool; _firstPlaced = -1;
                // out-ranging, the line stands at our reach but never beyond the line's best sight: a line out of its own sight loses the enemy,
                // then the search walks it into their guns (hexes, T88). rule: §16.4.5
                int L = reachEdge >= _a.ReachEdgeTiles ? Math.Min(ourReach, LineSight(caps)) : ourReach + 1;
                FormLine(view, caps, seen, L, orders, tick);
                Wings(view, caps, seen, orders, tick, false);
                return;
            }
            else
            {
                bool placed = caps.All(u => u.Order != OrderKind.Move);
                // the stragglers' wait runs from the first ship on its slot, not from the order: a line formed from afar (an enemy seen far off)
                // needs its march time first (hex PR, T86 with the defender's line known). rule: §16.4.5
                if (_firstPlaced < 0 && caps.Any(u => u.Order != OrderKind.Move)) _firstPlaced = tick;
                int waited = _firstPlaced < 0 ? 0 : tick - _firstPlaced;
                if (!placed && pool >= _formPool && waited < _a.FormWaitTicks) { Wings(view, caps, seen, orders, tick, false); return; }
                _engaged = true;
            }
        }

        if (holder < 0 && reachEdge >= _a.ReachEdgeTiles) Hold(view, caps, seen, ourReach, orders, tick);
        else Fight(view, caps, seen, fresh, holder, orders, tick);
        Wings(view, caps, seen, orders, tick, true);
    }

    /// <summary>
    /// We out-range them (draft 2 item 1): the line holds its tiles and fires (Defensive turns each ship's strongest side to the nearest enemy);
    /// no attack order, which would close inside their reach. With nobody in any ship's reach for FormWaitTicks, the line forms again at our reach
    /// from the nearest enemy. It never backs away. rule: §16.4.5
    /// </summary>
    private void Hold(SideView view, List<UnitView> caps, List<UnitView> seen, int ourReach, IOrderSink orders, int tick)
    {
        var line = caps.Where(u => Armed(u) && u.Order is not (OrderKind.Retreat or OrderKind.HoldBeam)).ToList();
        // an attack order stops; so does a move (a search toward a marker) of a ship that now has a seen enemy within its own reach (capped
        // at the line's sight, as Reach reads it): it never walks on inside that reach (T88). rule: §16.4.5
        var stop = line.Where(u => Free(u, tick) && (u.Order == OrderKind.Attack ||
            (u.Order == OrderKind.Move && seen.Any(e => NearClear(u.Tiles, e.Tiles, Math.Min(Math.Max(1, C(u.ClassName).LongestReach), LineSight(line))))))).ToList();
        if (stop.Count > 0) Give(orders, new StopOrder(stop.Select(u => u.Id).ToList()), stop, tick);
        bool inReach = seen.Any(e => line.Any(u => NearClear(u.Tiles, e.Tiles, Math.Max(1, C(u.ClassName).LongestReach))));
        if (inReach) { _formStart = tick; Reach(view, line, seen, ourReach, orders, tick); return; }
        if (line.Any(u => u.Order == OrderKind.Move) || tick - _formStart < _a.FormWaitTicks) return;
        _formStart = tick;
        FormLine(view, caps, seen, Math.Min(ourReach, LineSight(caps)), orders, tick);
    }

    /// <summary>
    /// The line holds and fires; a ship of it with no seen enemy within its own reach (the far end of a line facing a slanted or narrow enemy)
    /// steps to the open tile nearest it that is at its reach (within the line's sight) from a seen enemy and no nearer than that to any seen
    /// enemy. Only an idle ship moves; it never closes inside its reach. rule: §16.4.5 (hexes, T88)
    /// </summary>
    private void Reach(SideView view, List<UnitView> line, List<UnitView> seen, int ourReach, IOrderSink orders, int tick) =>
        ReachFrom(view, line, seen.SelectMany(e => e.Tiles).ToList(), true, orders, tick);

    /// <summary>
    /// Each ship (only idle ones when <paramref name="idleOnly"/>) with no enemy tile within its reach (capped at the line's sight) moves to the
    /// open tile nearest it at exactly that distance from the nearest enemy tile, never nearer to any. Used by the out-ranging line (seen enemies)
    /// and its search (fresh markers). rule: §16.4.5 (hexes, T88)
    /// </summary>
    private void ReachFrom(SideView view, List<UnitView> line, List<Tile> enemyTiles, bool idleOnly, IOrderSink orders, int tick)
    {
        if (enemyTiles.Count == 0) return;
        int R = view.D / 2;
        var debris = new HashSet<Tile>(view.KnownDebris); // membership only
        var taken = new HashSet<Tile>(view.Own.Where(u => !u.IsSquadron).SelectMany(u => u.Tiles)); // membership only
        foreach (var u in line.OrderBy(x => x.Id))
        {
            if ((idleOnly && u.Order != OrderKind.None) || !Free(u, tick) || u.Tiles.Count != 1) continue;
            int r = Math.Min(Math.Max(1, C(u.ClassName).LongestReach), LineSight(line));
            if (enemyTiles.Any(t => Field.Steps(t, u.Anchor) <= r && (_ctx?.KnownClear(u.Anchor, t) ?? true))) continue;
            Tile best = u.Anchor; long bd = long.MaxValue;
            foreach (var c in Field.DiscTiles(R))
            {
                if (debris.Contains(c) || taken.Contains(c) || !(_ctx?.In(c) ?? true) || Soon(c)) continue;
                int near = enemyTiles.Min(t => Field.Steps(t, c));
                if (near != r || !enemyTiles.Any(t => Field.Steps(t, c) == r && (_ctx?.KnownClear(c, t) ?? true))) continue;
                long dd = Field.Dist2(c, u.Anchor);
                if (dd < bd || (dd == bd && Field.Order(c) < Field.Order(best))) { bd = dd; best = c; }
            }
            if (best == u.Anchor) continue;
            taken.Add(best);
            var aim = enemyTiles.OrderBy(t => Field.Dist2(t, best)).ThenBy(Field.Order).First();
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == best) continue; // already on its way there
            Give(orders, new MoveOrder(new[] { u.Id }, new[] { best }, Dirs.Toward(best, aim)), new[] { u }, tick);
        }
    }

    /// <summary>The longest sight in the line (at least 1). rule: §16.4.5</summary>
    private int LineSight(List<UnitView> caps) => Math.Max(1, caps.Select(u => C(u.ClassName).Sight).DefaultIfEmpty(1).Max());

    // ================================================================== the read: first shot, hits on the enemy. rule: §16.4.2, §16.4.7

    private void Track(SideView view, List<UnitView> seen, List<MarkerView> fresh, bool shot, int tick)
    {
        bool fired = shot;
        foreach (var e in seen)
        {
            long share = Share(e.Hull, e.HullMax);
            _minShare[e.Id] = _minShare.TryGetValue(e.Id, out long m) ? Math.Min(m, share) : share;
            long p = e.Hull + e.Shield;
            if (_enemyPool.TryGetValue(e.Id, out long q) && p < q) fired = true;
            _enemyPool[e.Id] = p;
        }
        if (fired && _firstShot < 0) _firstShot = tick;
    }

    /// <summary>We destroyed or crippled an enemy capital ship: one seen under CripplePercent, or one seen hurt that is gone from sight and
    /// markers (destroyed). rule: §16.4.7 (Collective case a)</summary>
    private bool HitSomething(SideView view)
    {
        foreach (var kv in _minShare)
        {
            if (kv.Value * 100 < (long)_a.CripplePercent * 1000) return true;
            if (kv.Value < 1000 && !view.Enemies.Any(e => e.Id == kv.Key) && !view.Markers.Any(mk => mk.Id == kv.Key)) return true;
        }
        return false;
    }


    // ================================================================== leave. rule: §16.4.7

    private void CheckLeave(SideView view, List<UnitView> caps, bool known, int ratio, int tick)
    {
        LeaveCase why = LeaveCase.None;
        if (Hand)
        {
            // the Hand leaves under HandLeaveRatio and for no other reason (Admiral on #585: the flagship clause is deleted)
            if (known && ratio < _a.HandLeaveRatio) why = LeaveCase.HandBeaten;
        }
        else if (known && ratio < _a.CollectiveStayRatio)
        {
            if (ratio < _a.CollectiveLeaveRatio) why = LeaveCase.CollectiveOutmatched;
            // (a) after a hit; with CollectiveHitDropPoints > 0 only once the exchange has turned: ratio that many points under its ratio at first contact
            else if (ratio < _a.CollectiveHitLeaveRatio && HitSomething(view) && (_a.CollectiveHitDropPoints <= 0 || (_contactRatio >= 0 && ratio <= _contactRatio - _a.CollectiveHitDropPoints)))
                why = LeaveCase.CollectiveAfterHit;
            else if (_firstShot >= 0 && tick - _firstShot >= _a.CollectiveLateTicks) why = LeaveCase.CollectiveLate;
        }
        if (why == LeaveCase.None) return;
        _leaving = true; Left = why; LeaveTick = tick; LeaveRatio = known ? ratio : -1;
    }

    /// <summary>
    /// Leaving: said once (BreakOff, both sides are told), then every ship jumps by the edge tile it reaches soonest that is not toward the enemy;
    /// a carrier's Retreat recalls its wing and its jump waits for it (engine, QA-152). Interdicted: the line turns on the interdictor (bombers too), or heads along
    /// the hint while it is unseen. Held: the free ships turn on the holder. Never turns back. rule: §16.4.7
    /// </summary>
    private void Leave(SideView view, List<UnitView> caps, List<UnitView> seen, List<MarkerView> fresh, IOrderSink orders, int tick)
    {
        if (!_broke) { _broke = true; orders.Submit(new BreakOffOrder()); }
        var squads = view.Own.Where(q => q.IsSquadron && !q.Docked).ToList();
        if (view.Interdicted.Count > 0)
        {
            var hint = view.Interdicted.OrderBy(h => h.Unit < 0 ? 1 : 0).ThenBy(h => h.Unit).First();
            bool known = hint.Unit >= 0 && (seen.Any(e => e.Id == hint.Unit) || view.Markers.Any(mk => mk.Id == hint.Unit));
            var armed = caps.Where(u => C(u.ClassName).HasWeapon).ToList();
            if (known)
            {
                var go = armed.Concat(squads).Where(u => !(u.Order == OrderKind.Attack && u.OrderTarget == hint.Unit) && Free(u, tick)).ToList();
                if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), hint.Unit), go, tick);
                return;
            }
            if (hint.Hint != Compass.Centre && caps.All(u => u.Order != OrderKind.Move))
            {
                int R = view.D / 2, d = Array.IndexOf(Dirs.AsCompass, hint.Hint);
                var to = Safe(new Tile(Dirs.Dq[d] * (R / 2), Dirs.Dr[d] * (R / 2)), view.KnownDebris.ToList());
                var go = caps.Where(u => Free(u, tick)).ToList();
                if (go.Count > 0 && !view.KnownDebris.Contains(to)) Give(orders, new MoveOrder(go.Select(u => u.Id).ToList(), new[] { to }), go, tick);
            }
            return;
        }
        int holder = caps.Where(u => u.HeldBy >= 0 && seen.Any(e => e.Id == u.HeldBy)).Select(u => u.HeldBy).DefaultIfEmpty(-1).First();
        if (holder >= 0)
        {
            var go = caps.Where(u => C(u.ClassName).HasWeapon && u.HeldBy < 0 && !(u.Order == OrderKind.Attack && u.OrderTarget == holder) && Free(u, tick)).ToList();
            if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), holder), go, tick);
            return;
        }
        // away from the enemy: an edge tile no nearer the enemy's mean than the ship is now
        var foe = seen.SelectMany(e => e.Tiles).Concat(fresh.SelectMany(mk => mk.Tiles)).ToList();
        Tile em = foe.Count > 0 ? Mean(foe) : new Tile(0, (view.North ? 1 : -1) * (view.D / 2));
        var ids = new List<int>(); var edges = new List<Tile>(); var plain = new List<UnitView>(); var moved = new List<UnitView>();
        // the Hand's rearguard: an armed ship that cannot get out turns and fights while the rest leave; a healthy ship is never held back.
        // rule: §16.4.11 (Admiral, Step 6 B2)
        if (Hand && _a.HandRearguard)
        {
            // never a ship already on its way out: stopping one whose hyperdrive died on the way cost the Hand 6 points of escaped cost over
            // 400 battles (it ran with the fleet and drew fire; stopped, it did not). rule: §16.4.11 (#608 review)
            var cover = caps.Where(u => !_cover.Contains(u.Id) && Armed(u) && u.CountdownTicksLeft < 0 && u.Order != OrderKind.Retreat && CannotGetOut(u)).ToList();
            if (cover.Count > 0)
            {
                foreach (var u in cover) _cover.Add(u.Id);
                orders.Submit(new CoverWithdrawalOrder(cover.Select(u => u.Id).ToList()));
            }
        }
        foreach (var u in caps)
        {
            if (u.Order == OrderKind.Retreat || !CanJump(u) || !Free(u, tick) || _cover.Contains(u.Id)) continue;
            // a carrier's Retreat recalls its wing and its jump waits for it in the engine (Admiral on QA-152). rule: §16.4.7, §14.3
            Away(u, em, ids, edges, moved, plain);
        }
        if (ids.Count > 0) Give(orders, new RetreatOrder(ids, edges), moved, tick);
        if (plain.Count > 0) Give(orders, new RetreatOrder(plain.Select(u => u.Id).ToList()), plain, tick);
        // a ship that cannot jump fights on, and so does the rearguard
        var stay = caps.Where(u => (!CanJump(u) || _cover.Contains(u.Id)) && Armed(u)).ToList();
        if (stay.Count > 0 && seen.Count > 0) Fight(view, stay, seen, fresh, -1, orders, tick);
    }

    /// <summary>A ship that cannot get out: no working hyperdrive or no working engines (Admiral on #608: the low-hull clause is deleted).
    /// rule: §16.4.11</summary>
    private bool CannotGetOut(UnitView u) => !CanJump(u) || !EnginesTurn(u);

    /// <summary>The ship's retreat edge away from the enemy's mean: an edge tile at 90 degrees or more from the way to it (else farther from
    /// it; else any); with none, a plain retreat. rule: §16.4.7</summary>
    private void Away(UnitView u, Tile em, List<int> ids, List<Tile> edges, List<UnitView> moved, List<UnitView> plain)
    {
        long here = Field.Dist2(u.Anchor, em);
        var toEnemy = em - u.Anchor;
        var e = _ctx?.NearestEdge(u.Id, t => Dirs.Dot2(t - u.Anchor, toEnemy) <= 0)
            ?? _ctx?.NearestEdge(u.Id, t => Field.Dist2(t, em) >= here) ?? _ctx?.NearestEdge(u.Id, _ => true);
        if (e is Tile et) { ids.Add(u.Id); edges.Add(et); moved.Add(u); }
        else plain.Add(u);
    }

    /// <summary>
    /// A ship whose guns are all shot away leaves on its own, away from the enemy, if its engines and hyperdrive still work: it can only be
    /// killed (Admiral on QA-155). Not a ship born without guns, not the side's only ship with an interdiction field, not a carrier with
    /// squadrons out on the field (they still hurt, and need its berths). rule: §16.4.7
    /// </summary>
    private void GunlessOut(SideView view, List<UnitView> caps, List<UnitView> known, List<MarkerView> fresh, IOrderSink orders, int tick)
    {
        List<UnitView>? go = null;
        foreach (var u in caps)
        {
            var c = C(u.ClassName);
            if (!c.HasWeapon || u.Hits is not { Count: > 1 } h || h[1] < 4 || !EnginesTurn(u) || u.Order == OrderKind.Retreat) continue;
            if (!Free(u, tick)) continue;
            if (!CanJump(u)) { StandOff(view, u, known, orders, tick); continue; }
            // never the side's only interdiction field, never a carrier with squadrons out on the field (Admiral on QA-155)
            if (c.GravityWell > 0 && !caps.Any(o => o.Id != u.Id && C(o.ClassName).GravityWell > 0)) continue;
            if (view.Own.Any(q => q.IsSquadron && q.Carrier == u.Id && !q.Docked)) continue;
            (go ??= new()).Add(u);
        }
        if (go == null) return;
        var foe = known.SelectMany(e => e.Tiles).Concat(fresh.SelectMany(mk => mk.Tiles)).ToList();
        Tile em = foe.Count > 0 ? Mean(foe) : new Tile(0, (view.North ? 1 : -1) * (view.D / 2));
        var ids = new List<int>(); var edges = new List<Tile>(); var plain = new List<UnitView>(); var moved = new List<UnitView>();
        foreach (var u in go) Away(u, em, ids, edges, moved, plain);
        if (ids.Count > 0) Give(orders, new RetreatOrder(ids, edges), moved, tick);
        if (plain.Count > 0) Give(orders, new RetreatOrder(plain.Select(u => u.Id).ToList()), plain, tick);
    }

    /// <summary>
    /// A gunless ship that can still move but cannot jump (its hyperdrive shot away) steps out of every seen enemy's reach, to the nearest open
    /// tile that is: it can only be killed where it stands, and a lame enemy that cannot follow then has nobody to hurt (the battle ends by
    /// §17.3). It stays put when no such tile is open, or when it already stands outside every seen enemy's reach.
    /// rule: §16.4.7 (deploy-closer PR: a 20-minute grind, a gunless Decree on Attack beside an engineless one)
    /// </summary>
    private void StandOff(SideView view, UnitView u, List<UnitView> known, IOrderSink orders, int tick)
    {
        if (known.Count == 0 || u.Tiles.Count != 1 || u.Order == OrderKind.Move) return;
        int Clear(Tile t) => known.Min(e => e.Tiles.Min(x => Field.Steps(x, t)) - Math.Max(1, C(e.ClassName).LongestReach));
        if (Clear(u.Anchor) > 0) return;
        int R = view.D / 2;
        var taken = new HashSet<Tile>(view.Own.Where(o => !o.IsSquadron && o.Id != u.Id).SelectMany(o => o.Tiles)); // membership only
        Tile? best = null; long bd = long.MaxValue;
        foreach (var t in Field.DiscTiles(R))
        {
            if (!(_ctx?.In(t) ?? true) || _debris.Contains(t) || taken.Contains(t) || Soon(t) || Clear(t) <= 0) continue;
            long d = Field.Dist2(t, u.Anchor);
            if (d < bd) { bd = d; best = t; }
        }
        if (best is Tile b) Give(orders, new MoveOrder(new[] { u.Id }, new[] { b }), new[] { u }, tick);
    }

    /// <summary>An unarmed hull: born with no weapon at all (Bond, Barge and other troop or cargo ships). A ship whose guns were shot away is
    /// not: it leaves or stands off by §16.4.7. rule: §16.4.12 (Admiral, Step 6.2)</summary>
    private bool Unarmed(UnitView u) => !C(u.ClassName).HasWeapon;

    /// <summary>
    /// Unarmed hulls stand behind the line's centre (two hexes behind it, away from the seen enemies' middle), on open tiles outside every seen
    /// enemy's reach where the field allows (else the farthest from reach), one hull a tile. A hull within a hex of its tile, or already going
    /// there, is left alone. rule: §16.4.12 (Admiral, Step 6.2)
    /// </summary>
    private void StandBack(SideView view, List<UnitView> util, List<UnitView> line, List<UnitView> seen, IOrderSink orders, int tick)
    {
        var lineMean = Mean((line.Count > 0 ? line : util).Select(u => u.Anchor).ToList());
        var eMean = Mean(seen.Select(e => e.Anchor).ToList());
        var dv = Dirs.Vec(Dirs.Toward(eMean, lineMean));
        var behind = new Tile(lineMean.X + 2 * dv.X, lineMean.Y + 2 * dv.Y);
        int Clear(Tile t) => seen.Min(e => e.Tiles.Min(x => Field.Steps(x, t)) - Math.Max(1, C(e.ClassName).LongestReach));
        int R = view.D / 2;
        var taken = new HashSet<Tile>(view.Own.Where(o => !o.IsSquadron && !util.Contains(o)).SelectMany(o => o.Tiles)); // membership only
        foreach (var u in util.OrderBy(x => x.Id))
        {
            if (u.Tiles.Count != 1 || !Free(u, tick)) continue;
            Tile? best = null; long bd = long.MaxValue; bool bestOut = false;
            foreach (var t in Field.DiscTiles(R))
            {
                if (!(_ctx?.In(t) ?? true) || _debris.Contains(t) || taken.Contains(t) || Soon(t)) continue;
                bool o = Clear(t) > 0;
                long d = Field.Dist2(t, behind);
                if ((o && !bestOut) || (o == bestOut && (d < bd || (d == bd && Field.Order(t) < Field.Order(best!.Value))))) { best = t; bd = d; bestOut = o; }
            }
            if (best is not Tile b) continue;
            taken.Add(b);
            if (Field.Steps(u.Anchor, b) <= 1 && (Clear(u.Anchor) > 0 || !bestOut)) continue;
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == b) continue;
            Give(orders, new MoveOrder(new[] { u.Id }, new[] { b }, Dirs.Toward(b, eMean)), new[] { u }, tick);
        }
    }

    /// <summary>A ship with guns that still work: born with weapons, not all of them shot away (a shot-out ship gets no attack order and holds
    /// no line slot; it leaves or stands off, §16.4.7).</summary>
    private bool Armed(UnitView u) => C(u.ClassName).HasWeapon && !(u.Hits is { Count: > 1 } h && h[1] >= 4);

    private bool CanJump(UnitView u)
    {
        var c = C(u.ClassName);
        return c.Hyperdrive > 0 && (u.Hits is not { Count: > 4 } h || h[4] < Math.Max(1, c.HyperdriveComponents));
    }

    // ================================================================== specials. rule: §16.4.6

    private void Specials(SideView view, List<UnitView> caps, List<UnitView> seen, int ratio, IOrderSink orders, int tick)
    {
        // interdiction: on from the first sighting at the character's ratio, and on for good (draft 2 item 7)
        int need = Hand ? _a.HandInterdictRatio : _a.CollectiveInterdictRatio;
        if (seen.Count > 0 && ratio >= need && !_leaving)
            foreach (var u in caps)
                if (!u.Interdicting && C(u.ClassName).GravityWell > 0) orders.Submit(new InterdictionOrder(u.Id, true));
        // Hold beam: any enemy whose jump countdown runs, strongest first, by the nearest free holder
        var leaving = seen.Where(e => e.CountdownTicksLeft >= 0 && e.HeldBy < 0).OrderByDescending(e => Raw(C(e.ClassName))).ThenBy(e => e.Id).ToList();
        if (leaving.Count == 0) return;
        var taken = new HashSet<int>(caps.Where(u => u.Order == OrderKind.HoldBeam).Select(u => u.OrderTarget));
        var free = caps.Where(h =>
        {
            var hc = C(h.ClassName);
            return hc.HoldBeamPower >= _p.HoldBeamMinPower && hc.HoldBeamReach > 0 && h.Order is not (OrderKind.HoldBeam or OrderKind.Retreat) && h.Holding < 0
                && !(h.Hits is { Count: > 2 } hits && hits[2] > 0) && Free(h, tick);
        }).ToList();
        foreach (var t in leaving)
        {
            if (taken.Contains(t.Id)) continue;
            var h = free.Where(x => C(t.ClassName).HullMilli < C(x.ClassName).HullMilli).OrderBy(x => FootDist2(x.Tiles, t.Tiles)).ThenBy(x => x.Id).FirstOrDefault();
            if (h == null) continue;
            free.Remove(h); taken.Add(t.Id);
            Give(orders, new HoldBeamOrder(h.Id, t.Id), new[] { h }, tick);
        }
    }

    // ================================================================== find. rule: §16.4.4

    private void DrawRoute()
    {
        if (_ctx == null || Route != 2) return;
        if (Hand) Route = _ctx.Rng.NextInt(0, 4) < _a.HandCentreIn5 ? 0 : (_ctx.Rng.NextInt(0, 1) == 0 ? -1 : 1);
        else Route = _ctx.Rng.NextInt(0, 1) == 0 ? -1 : 1; // the Collective never takes the centre (its "not twice for one system" needs campaign memory)
    }

    /// <summary>The search: the route's mid-field tile, then the enemy's edge zone: middle, the side with more known debris, the other side.</summary>
    private Tile[] SearchRoute(SideView view)
    {
        int R = view.D / 2, y = (view.North ? 1 : -1) * (R - 3), x = R / 2, r = Route == 2 ? 0 : Route;
        long left = view.KnownDebris.Count(t => t.X < 0 && (long)t.South * y > 0), right = view.KnownDebris.Count(t => t.X > 0 && (long)t.South * y > 0);
        int first = left > right ? -1 : right > left ? 1 : (r == 0 ? 1 : r);
        // hexes: (0, y) lies straight south (or north) of the centre; the others are placed by column and southing
        return new[] { Dirs.At(x * r, 0), new Tile(0, y), Dirs.At(first * x, 2 * (y * 3 / 4)), Dirs.At(-first * x, 2 * (y * 3 / 4)) };
    }

    /// <summary>
    /// The line moves as one body: one group order to the goal (the engine keeps the offsets and brings them in together), renewed when the goal
    /// changes or the group stands idle. Goal: the newest marker, else the search route. Scouts fly 6 tiles ahead of the line. rule: §16.4.4
    /// </summary>
    private void Find(SideView view, List<UnitView> caps, List<MarkerView> fresh, IOrderSink orders, int tick, int shortBy = 0)
    {
        var movers = caps.Where(u => u.Order != OrderKind.Retreat).ToList();
        if (movers.Count == 0) return;
        var lead = Mean(movers.Select(u => u.Anchor).ToList());
        lead = movers.OrderBy(u => Field.Dist2(u.Anchor, lead)).ThenBy(u => u.Id).First().Anchor;
        var newest = view.Markers.Where(mk => !mk.Side.Equals(_side)).OrderByDescending(mk => mk.LastSeenTick).ThenBy(mk => mk.Id).FirstOrDefault();
        var known = new HashSet<Tile>(view.KnownDebris); // membership only
        var route = SearchRoute(view);
        Tile goal;
        if (newest != null && shortBy > 0)
        {
            // out-ranging: every ship to its own tile at its reach from the markers, never inside it (a group move keeps offsets and would
            // carry the leading ships inside). rule: §16.4.5 (hexes, T88)
            var marks = view.Markers.Where(mk => !mk.Side.Equals(_side)).SelectMany(mk => mk.Tiles).ToList();
            ReachFrom(view, movers, marks, false, orders, tick);
            return;
        }
        if (newest != null)
        {
            goal = newest.Anchor;
            if (shortBy > 0 && Field.Steps(lead, goal) > shortBy)
            {
                // the open tile shortBy steps from the marker on the side we come from (nearest to the lead among those). rule: §16.4.5
                int R = view.D / 2;
                var m = goal;
                Tile best = goal; long bd = long.MaxValue;
                foreach (var c in Field.DiscTiles(R))
                {
                    if (Field.Steps(c, m) != shortBy || known.Contains(c) || !(_ctx?.In(c) ?? true)) continue;
                    long dd = Field.Dist2(c, lead);
                    if (dd < bd || (dd == bd && Field.Order(c) < Field.Order(best))) { bd = dd; best = c; }
                }
                goal = best;
            }
            else if (shortBy > 0) return; // already within our reach of the marker: hold (the line forms again when it sees them)
        }
        else
        {
            if (_search >= route.Length) _search = 1;
            for (int k = 0; k < route.Length && known.Contains(route[_search]); k++) _search = _search + 1 >= route.Length ? 1 : _search + 1;
            goal = route[_search];
            if (known.Contains(goal)) return;
            bool stuck = _lastGoal == goal && Field.Dist2(lead, goal) >= _lastDist && movers.All(u => u.Order == OrderKind.None);
            if (stuck || Field.Steps(goal, lead) <= 1)
            {
                _search++;
                if (_search >= route.Length) _search = 1;
                goal = route[_search];
                if (known.Contains(goal)) return;
            }
        }
        goal = Safe(goal, known); // never a goal on a row due to close soon (QA-154). rule: §16.4.10
        Scouts(view, lead, goal, orders, tick);
        // one group order to the goal (the engine keeps the offsets and brings the ships in together); a new one only when the goal changes or
        // the group stands idle. rule: §16.4.4
        bool idle = movers.All(u => u.Order == OrderKind.None);
        if (!idle && _moveGoal == goal) return;
        if (newest == null) { _lastGoal = goal; _lastDist = Field.Dist2(lead, goal); }
        if (lead == goal) return;
        var go = movers.Where(u => Free(u, tick)).ToList();
        if (go.Count < movers.Count) return; // the whole body or nobody
        _moveGoal = goal;
        Give(orders, new MoveOrder(movers.Select(u => u.Id).ToList(), new[] { goal }, Dirs.Toward(lead, goal)), movers, tick);
    }

    /// <summary>The fastest wing scouts: launched at the start (attacker and defender alike). rule: §16.4.2 (bodies), §16.4.4</summary>
    private void LaunchScouts(SideView view, List<UnitView> caps, IOrderSink orders, int tick)
    {
        var best = caps.Where(c => c.DockedSquadrons is { Count: > 0 })
            .Select(c => (C: c, S: c.DockedSquadrons!.Max(id => C(view.Own.First(q => q.Id == id).ClassName).Sublight)))
            .OrderByDescending(x => x.S).ThenBy(x => x.C.Id).FirstOrDefault();
        if (best.C == null) return;
        _scoutCarrier = best.C.Id;
        orders.Submit(new LaunchOrder(_scoutCarrier));
    }

    private void Scouts(SideView view, Tile lead, Tile goal, IOrderSink orders, int tick)
    {
        if (_scoutCarrier < 0) return;
        var wing = view.Own.Where(q => q.IsSquadron && !q.Docked && q.Carrier == _scoutCarrier).ToList();
        if (wing.Count == 0 || wing.Any(q => q.Order == OrderKind.Move) || !wing.All(q => Free(q, tick))) return;
        int dx = goal.X - lead.X, dy = goal.Y - lead.Y, c = Math.Max(1, Field.Steps(lead, goal));
        // the nearest tile at most 6 ahead along the line that is open as far as the side knows (never a known rock: the engine refuses it)
        Tile? pick = null;
        for (int ahead = Math.Min(c, 6); ahead >= 1 && pick == null; ahead--)
        {
            var t = new Tile(lead.X + dx * ahead / c, lead.Y + dy * ahead / c);
            if (!_debris.Contains(t) && (_ctx == null || (_ctx.In(t) && !Soon(t)))) pick = t;
        }
        if (pick is not Tile to) return;
        if (wing.All(q => Field.Steps(q.Anchor, to) <= 1)) return;
        Give(orders, new MoveOrder(wing.Select(q => q.Id).ToList(), new[] { to }), wing, tick);
    }

    // ================================================================== close: the line. rule: §16.4.5, draft 2 item 6

    /// <summary>
    /// The line across the way to the nearest seen enemy ship E, its front row L tiles from E; with SecondRowMin ships or more a second row
    /// RowGapTiles behind holds the rest, the flagship always in the back row; the front row holds the ceil(2n/3) highest-firepower ships. Ships keep
    /// their order along the line (no crossing); a tile off the field, on known debris or taken moves to the nearest free one. rule: §16.4.5
    /// </summary>
    private void FormLine(SideView view, List<UnitView> caps, List<UnitView> seen, int L, IOrderSink orders, int tick)
    {
        var ships = caps.Where(u => u.Order != OrderKind.Retreat && u.Order != OrderKind.HoldBeam).ToList();
        if (ships.Count == 0 || seen.Count == 0) return;
        var mean = Mean(ships.Select(u => u.Anchor).ToList());
        var e = seen.OrderBy(x => Field.Dist2(mean, x.Anchor)).ThenBy(x => x.Id).First();
        // across the way to the seen enemy's middle, centred on it (hexes: a line drawn on the nearest ship alone stood slanted to the enemy's
        // line and off its centre, so its ends came into reach far apart; hex PR, T86). rule: §16.4.5
        var eMean = Mean(seen.Select(x => x.Anchor).ToList());
        int d = Dirs.Toward(mean, eMean);
        var perp = Dirs.Perp(d); // across the way, a free hex between ships
        int near = ships.Min(u => u.Tiles.Min(a => e.Tiles.Min(b => Field.Steps(a, b))));
        L = Math.Max(1, Math.Min(L, near));
        var rows = new List<List<UnitView>>();
        if (ships.Count >= _a.SecondRowMin)
        {
            int frontN = (ships.Count * 2 + 2) / 3;
            var front = ships.Where(u => !u.IsFlagship).OrderByDescending(u => Raw(C(u.ClassName))).ThenBy(u => u.Id).Take(frontN).ToList();
            rows.Add(front);
            rows.Add(ships.Where(u => !front.Contains(u)).ToList());
        }
        else rows.Add(ships);
        int R = view.D / 2;
        var debris = new HashSet<Tile>(view.KnownDebris); // membership only
        var taken = new HashSet<Tile>();
        bool Ok(Tile t) => (_ctx?.In(t) ?? Field.InDisc(t, R)) && !debris.Contains(t) && !taken.Contains(t) && !Soon(t);
        int Near(Tile t) => seen.Min(x => x.Tiles.Min(y => Field.Steps(y, t)));
        var dv = Dirs.Vec(d);
        for (int r = 0; r < rows.Count; r++)
        {
            int back = L + r * _a.RowGapTiles;
            var mid = new Tile(eMean.X - dv.X * back, eMean.Y - dv.Y * back);
            var order = rows[r].OrderBy(u => Dirs.Dot2(perp, u.Anchor)).ThenBy(u => u.Id).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                int k = i - order.Count / 2;
                var t = new Tile(mid.X + perp.X * k, mid.Y + perp.Y * k);
                // a slot never stands nearer than the row's distance to any seen enemy (a deep, wide or slanted enemy line): it steps back along
                // the way until it does (at most 2 x `back` steps). rule: §16.4.5
                for (int g = 0; g < 2 * back && seen.Any(x => x.Tiles.Any(y => Field.Steps(y, t) < back)); g++) t = new Tile(t.X - dv.X, t.Y - dv.Y);
                // and a slot farther than the row's distance from every seen enemy (the far end of a line facing a slanted enemy line) steps
                // forward along the way while that brings it nearer, so the whole row comes into reach together. rule: §16.4.5 (deploy closer)
                for (int g = 0; g < back && Near(t) > back && Near(new Tile(t.X + dv.X, t.Y + dv.Y)) < Near(t); g++) t = new Tile(t.X + dv.X, t.Y + dv.Y);
                if (!Ok(t))
                {
                    // the open tile nearest the slot, never nearer than the row's distance to a seen enemy while one such tile is open
                    Tile best = t; long bd = long.MaxValue; bool bestOut = false;
                    foreach (var c in Field.DiscTiles(R))
                        {
                            if (!Ok(c)) continue;
                            bool cOut = Near(c) >= back;
                            long dd = Field.Dist2(c, t);
                            if ((cOut && !bestOut) || (cOut == bestOut && dd < bd)) { bd = dd; best = c; bestOut = cOut; }
                        }
                    t = best;
                }
                taken.Add(t);
                var u = order[i];
                if (!Free(u, tick)) continue;
                // already on its slot: a ship still under an older move (a search toward a marker) stops there. rule: §16.4.5
                if (u.Anchor == t) { if (u.Order == OrderKind.Move) Give(orders, new StopOrder(new List<int> { u.Id }), new[] { u }, tick); continue; }
                Give(orders, new MoveOrder(new[] { u.Id }, new[] { t }, d), new[] { u }, tick);
            }
        }
    }

    // ================================================================== fight. rule: §16.4.6

    /// <summary>
    /// One focus: the seen enemy ship we destroy soonest among those within reach of at least half the line (else among all seen); ties: most raw
    /// firepower, an interdictor, a carrier, lowest id. Kept until it dies or is unseen FocusLostTicks. A ship that cannot hurt the focus takes the
    /// best it can hurt. A seen holder of one of our ships overrides the focus. rule: §16.4.6
    /// </summary>
    private void Fight(SideView view, List<UnitView> caps, List<UnitView> seen, List<MarkerView> fresh, int holder, IOrderSink orders, int tick)
    {
        if (_focus >= 0)
        {
            if (seen.Any(e => e.Id == _focus)) _focusSeen = tick;
            else if (tick - _focusSeen >= _a.FocusLostTicks || !fresh.Any(mk => mk.Id == _focus)) _focus = -1;
        }
        var line = caps.Where(Armed).ToList();
        var ranked = Rank(seen, line);
        if (_focus < 0 && ranked.Count > 0) { _focus = ranked[0].Id; _focusSeen = tick; }
        int target0 = holder >= 0 ? holder : _focus;
        if (target0 < 0) return;
        var (fc, fup) = Info(view, target0);
        foreach (var u in line)
        {
            if (u.Order is OrderKind.Retreat or OrderKind.HoldBeam) continue;
            var uc = C(u.ClassName);
            int target = target0;
            if (!CanHurt(uc, fc, fup))
            {
                var alt = ranked.FirstOrDefault(e => e.Id != target0 && CanHurt(uc, C(e.ClassName), e.Shield > 0));
                if (alt != null) target = alt.Id;
            }
            if (u.Order == OrderKind.Attack && u.OrderTarget == target) continue;
            if (!Free(u, tick)) continue;
            Give(orders, new AttackOrder(new[] { u.Id }, target), new[] { u }, tick);
        }
    }

    private List<UnitView> Rank(List<UnitView> seen, List<UnitView> line)
    {
        if (seen.Count == 0 || line.Count == 0) return seen.ToList();
        var inHalf = seen.Where(e => line.Count(u => Near(u.Tiles, e.Tiles, Math.Max(1, C(u.ClassName).LongestReach))) * 2 >= line.Count).ToList();
        // none in reach of half the line yet: the one nearest the line (never a ship deep in their formation)
        var lineTiles = line.SelectMany(u => u.Tiles).ToList();
        var pool = inHalf.Count > 0 ? inHalf : seen.OrderBy(e => FootDist2(lineTiles, e.Tiles)).ThenBy(e => e.Id).Take(1).ToList();
        var mine = line.Select(u => new Fighting(C(u.ClassName), Share(u.Hull, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
        var scored = new List<(UnitView E, long Ttk, long Fire, int Intd, int Carrier)>();
        foreach (var e in pool)
        {
            var ec = C(e.ClassName);
            var ef = new Fighting(ec, Share(e.Hull, e.HullMax), e.Shield, 0);
            long dps = 0;
            foreach (var o in mine) dps += _m.FacingDps(o, ef);
            long ttk = dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
            scored.Add((e, ttk, Raw(ec), e.Interdicting ? 0 : 1, ec.FighterSquadrons > 0 ? 0 : 1));
        }
        var first = scored.OrderBy(x => x.Ttk).ThenByDescending(x => x.Fire).ThenBy(x => x.Intd).ThenBy(x => x.Carrier).ThenBy(x => x.E.Id).Select(x => x.E).ToList();
        // the rest after the pool, nearest first (alternatives for ships that cannot hurt the focus)
        return first.Concat(seen.Where(e => !pool.Contains(e)).OrderBy(e => FootDist2(lineTiles, e.Tiles)).ThenBy(e => e.Id)).ToList();
    }

    private (TClass Class, bool ShieldUp) Info(SideView view, int id)
    {
        var e = view.Enemies.FirstOrDefault(x => x.Id == id);
        if (e != null) return (C(e.ClassName), e.Shield > 0);
        var mk = view.Markers.First(x => x.Id == id);
        return (C(mk.ClassName), mk.Shield > 0);
    }

    private bool CanHurt(TClass shooter, TClass target, bool shieldUp)
    {
        foreach (var v in _m.PerBattery(shooter, target, shieldUp)) if (v > 0) return true;
        return false;
    }

    // ================================================================== wings. rule: §16.4.6

    /// <summary>
    /// Wings: a wing under WingRecallPercent of its hull is recalled, and launched again once docked above WingRelaunchPercent. Interceptors (no
    /// torpedoes) attack the nearest enemy squadron within WingGuardTiles of the line, else (fighting) defend the line ship nearest the focus.
    /// Bombers attack the focus only with its shield down (or the enemy flagship with its shield down), else defend a back ship. Scouts before
    /// contact: see Find. rule: §16.4.6
    /// </summary>
    private void Wings(SideView view, List<UnitView> caps, List<UnitView> seen, IOrderSink orders, int tick, bool fighting)
    {
        // relaunch repaired wings
        foreach (var c in caps)
        {
            if (!_recalled.Contains(c.Id) || c.Order == OrderKind.Retreat || c.DockedSquadrons is not { Count: > 0 } docked) continue;
            if (view.Own.Any(q => q.IsSquadron && !q.Docked && q.Carrier == c.Id) || c.LaunchTicksLeft >= 0) continue;
            var ds = view.Own.Where(q => docked.Contains(q.Id)).ToList();
            long h = ds.Sum(q => q.Hull), hm = ds.Sum(q => q.HullMax);
            if (hm > 0 && h * 100 >= hm * _a.WingRelaunchPercent && view.Enemies.Count > 0)
            {
                _recalled.Remove(c.Id);
                orders.Submit(new LaunchOrder(c.Id));
            }
        }
        var squads = view.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Recall).ToList();
        if (squads.Count == 0) return;
        long g = _a.WingGuardTiles;
        var lineTiles = caps.SelectMany(u => u.Tiles).ToList();
        var threats = view.Enemies.Where(e => e.IsSquadron && lineTiles.Any(t => Field.Steps(t, e.Anchor) <= g)).OrderBy(e => e.Id).ToList();
        var focus = _focus >= 0 ? view.Enemies.FirstOrDefault(e => e.Id == _focus) : null;
        var flag = view.Enemies.FirstOrDefault(e => e.IsFlagship && !e.IsSquadron);
        foreach (var wing in squads.GroupBy(q => q.Wing).OrderBy(w => w.Key))
        {
            var ws = wing.OrderBy(q => q.Id).ToList();
            var lead = ws[0];
            int carrier = lead.Carrier;
            long h = ws.Sum(q => q.Hull), hm = ws.Sum(q => q.HullMax);
            if (carrier >= 0 && caps.Any(c => c.Id == carrier) && hm > 0 && h * 100 < hm * _a.WingRecallPercent)
            {
                if (!_recalled.Contains(carrier)) { _recalled.Add(carrier); orders.Submit(new RecallOrder(carrier)); }
                continue;
            }
            if (!fighting && carrier == _scoutCarrier && seen.Count == 0) continue; // scouting (Find)
            bool bomber = ws.Any(q => C(q.ClassName).Torpedoes > 0 && q.TorpedoesLeft > 0);
            int target = -1, defend = -1;
            if (!bomber)
            {
                target = threats.OrderBy(e => Field.Dist2(lead.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(-1).First();
                if (target < 0 && fighting && focus != null)
                    defend = caps.OrderBy(c => FootDist2(c.Tiles, focus.Tiles)).ThenBy(c => c.Id).First().Id;
            }
            else
            {
                if (focus != null && focus.Shield <= 0) target = focus.Id;
                else if (flag != null && flag.Shield <= 0) target = flag.Id;
                else if (fighting && focus != null) defend = caps.OrderByDescending(c => FootDist2(c.Tiles, focus.Tiles)).ThenBy(c => c.Id).First().Id;
            }
            if (target >= 0)
            {
                var go = ws.Where(q => !(q.Order == OrderKind.Attack && q.OrderTarget == target) && Free(q, tick)).ToList();
                if (go.Count > 0) Give(orders, new AttackOrder(go.Select(q => q.Id).ToList(), target), go, tick);
            }
            else if (defend >= 0)
            {
                var go = ws.Where(q => !(q.Order == OrderKind.Defend && q.OrderTarget == defend) && Free(q, tick)).ToList();
                if (go.Count > 0) Give(orders, new DefendOrder(go.Select(q => q.Id).ToList(), defend), go, tick);
            }
        }
    }
}
