using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>
/// The computer admiral, version 2 (Step 7, Admiral: "the admiral must be hard"). Built from the scripted admiral's approach (bounds, a flat line
/// just outside its reach, engage when placed, hit or after 30 s), with one fleet target re-ranked every beat (the quickest kill in reach, else the
/// enemy nearest the fleet), wings on enemy squadrons near our capital ships else on that target, and the safety rules the first computer admiral
/// earned (closing rows, shot-out ships, unarmed hulls, the Hand's rearguard, no order the engine refuses). It reads only its side's view and the
/// read-only queries of <see cref="IAdmiralContext"/>, gives the orders a player gives, and draws no random number. Version 1 (spec 10, drafts 1
/// and 2) is <see cref="ComputerAdmiralV1"/>, kept for comparison. rule: m7-battle-tactical §16.4
/// </summary>
public sealed class ComputerAdmiral : IComputerAdmiral
{
    private readonly TacticalMath _m;
    private readonly TacticalParams _p;
    private readonly ComputerAdmiralParams _a;
    private readonly Side _side, _style;
    private readonly Dictionary<int, long> _minShare = new(); // lowest hull share (milli) seen per enemy capital ship
    private readonly Dictionary<int, int> _ownCost = new(); // own capital ship -> its cost, from the first think (lookup only)
    private readonly Dictionary<int, int> _enemyCost = new(); // seen enemy capital ship -> its cost (lookup only)
    private readonly Dictionary<int, long> _ownShare = new(); // own capital ship -> hull share (milli) when last seen (lookup only)
    private readonly HashSet<int> _wentOut = new(); // own capital ships last seen on a Retreat order (membership only)
    private IAdmiralContext? _ctx;
    private readonly ComputerAdmiralV1? _holdPosition; // the defender's hold position only (§16.4.3), when DefenderHoldPosition is on

    /// <summary>Why it ordered its fleet out (None while it fights). rule: §16.4.7</summary>
    public LeaveCase Left { get; private set; }
    public int LeaveTick { get; private set; } = -1;
    public int LeaveRatio { get; private set; } = -1;
    /// <summary>The strength ratio of its last read (ours x 100 / theirs; 100 when no enemy is known).</summary>
    public int Ratio { get; private set; } = 100;
    /// <summary>The ratio when the shooting started (-1 before).</summary>
    public int ContactRatio { get; private set; } = -1;
    /// <summary>Tick the defender stopped holding its zone (-1: not yet, or not a defender).</summary>
    public int SprangAt { get; private set; } = -1;
    /// <summary>The attacker's opening route: -1 west, 0 centre, +1 east (2 = not drawn; SeedRoutes off or a defender).</summary>
    public int Route { get; private set; } = 2;
    /// <summary>Every order it gave that replaced a live order of the same unit: (tick, unit). T91.</summary>
    public List<(int Tick, int Unit)> Replaced { get; } = new();
    /// <summary>The defender's hold position shift (DefenderHoldPosition), 0,0 when kept.</summary>
    public Tile HoldShift => _holdPosition?.HoldShift ?? default;
    /// <summary>The fleet target of its last think (-1 none): tests and tables.</summary>
    public int Target => _t;

    private bool _started, _aggressive, _leaving, _broke, _engaged;
    private BreakOffReason _breakWhy; // why it broke off, and the enemy capital ship it names (rule: §16.5.8)
    private int _breakHit = -1;
    private readonly HashSet<int> _holding = new(); // ships holding at their longer reach (membership only)
    private int _t = -1;
    private int _formStart = -1, _firstShot = -1;
    private long _formPool, _lastPool = -1;
    private int _search;
    private Tile? _lastGoal;
    private long _lastDist;
    private HashSet<Tile> _debris = new(); // the side's known debris this think (membership only)
    private readonly HashSet<int> _cover = new(); // the rearguard (membership only). rule: §16.4.11
    private readonly HashSet<int> _covering = new(), _goers = new(); // the covered withdrawal (membership only). rule: §16.5.8
    private bool _coverSplit;
    private int _finishUntil = -1, _finishTarget = -1; // finish the cripple: -1 not started, -2 done (once per battle). rule: §16.5.8
    private LeaveCase _finishWhy;
    private readonly HashSet<int> _rescue = new(); // units sent off a closing row this beat (membership only)
    private readonly Dictionary<int, int> _given = new(); // unit -> tick of its last order from this admiral (lookup only)
    private readonly Dictionary<int, long> _enemyPool = new(); // lookup only

    /// <param name="style">Whose way of fighting it follows (DEFAULT its own side's). For mirror checks; never set in the game.</param>
    public ComputerAdmiral(TacticalData data, TacticalParams p, Side side, ComputerAdmiralParams? a = null, Side? style = null)
    {
        _m = new TacticalMath(data, p); _p = p; _side = side; _a = a ?? new ComputerAdmiralParams(); _style = style ?? side;
        if (_a.DefenderHoldPosition) _holdPosition = new ComputerAdmiralV1(data, p, side, _a, style);
    }

    public void Attach(IAdmiralContext context)
    {
        _ctx = context;
        ((ITacticalAdmiral?)_holdPosition)?.Attach(context);
    }

    /// <summary>The defender's deployment: version 1's hold position when DefenderHoldPosition is on, else the sheet's formation. rule: §16.4.3</summary>
    public void Deploy(SideView view, IOrderSink orders) => _holdPosition?.Deploy(view, orders);

    private TClass C(string name) => _m.Data.Class(name);
    private static long Share(long hull, long max) => max <= 0 ? 0 : Math.Clamp(hull * 1000 / max, 0, 1000);

    private static Tile Mean(IReadOnlyCollection<Tile> ts)
    {
        long n = Math.Max(1, ts.Count), x = ts.Sum(t => (long)t.X), y = ts.Sum(t => (long)t.Y);
        return new Tile((int)(x / n), (int)(y / n));
    }

    /// <summary>Hex steps between the nearest pair of footprint tiles (QA-151).</summary>
    private static int Gap(IReadOnlyList<Tile> a, IReadOnlyList<Tile> b)
    {
        int best = int.MaxValue;
        foreach (var x in a) foreach (var y in b) best = Math.Min(best, Field.Steps(x, y));
        return best;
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
            // the attacker goes in aggressive; the defender holds its zone (defensive) until an enemy comes near; a side of squadrons only
            // goes in aggressive. rule: §16.4.2
            _aggressive = !view.IsDefender;
            if (caps.Count > 0) orders.Submit(new SetBehaviourOrder(caps.Select(u => u.Id).ToList(), _aggressive ? Behaviour.Aggressive : Behaviour.Defensive));
            else if (view.Own.Count > 0) orders.Submit(new SetBehaviourOrder(view.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }
        if (caps.Count == 0) return;

        // ---- the read. rule: §16.4.2. Every seen enemy counts in the strength read; one standing on a row due to close is left out of the targets
        // (going after it means parking on a closing row, Admiral on QA-154). rule: §16.4.10
        var known = view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => e.Id).ToList();
        var seen = known.Where(e => !Soon(e.Anchor)).ToList();
        var marks = view.Markers.Where(mk => !C(mk.ClassName).IsSquadron && !known.Any(e => e.Id == mk.Id)).OrderBy(mk => mk.Id).ToList();
        var fresh = marks.Where(mk => tick - mk.LastSeenTick <= _a.MarkerMemoryTicks).ToList();
        // hull left plus shield MAXIMUM of ships still alive: a leave follows real damage, not a shield flicker (Admiral on #585)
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
        long pool = caps.Sum(u => u.Hull + u.Shield); // shield hits count as hits (Ponytail on #578)
        bool shot = _lastPool >= 0 && pool < _lastPool;
        _lastPool = pool;
        Track(known, shot, tick);
        if (ContactRatio < 0 && _firstShot >= 0 && theirs.Count > 0) ContactRatio = ratio;
        foreach (var u in caps)
        {
            _ownCost.TryAdd(u.Id, C(u.ClassName).Cost);
            _ownHs.TryAdd(u.Id, C(u.ClassName).HullMilli + C(u.ClassName).ShieldPoolMilli);
            _ownShare[u.Id] = Share(u.Hull, u.HullMax);
            if (u.Order == OrderKind.Retreat) _wentOut.Add(u.Id); else _wentOut.Remove(u.Id);
        }

        Rows(view, orders, tick);
        Specials(view, caps, orders, tick);
        GunlessOut(view, caps, known, fresh, orders, tick);

        // ---- leave: every fleet leaves under HandLeaveRatio (the floor); the Collective's character leaves earlier, once and completely: before
        // contact when it reads the fight as lost, after contact only once it has destroyed or crippled something. rule: §16.5.8
        if (!_leaving && theirs.Count > 0)
        {
            LeaveCase why = LeaveCase.None;
            // the Collective that has exchanged fire stays until it has lost a ship (CollectiveStaysOnceFired). rule: §16.5.8
            bool committed = _style == Side.Collective && _a.CollectiveStaysOnceFired && _firstShot >= 0 && ShipsLost(view) == 0
                && (_a.CollectiveStayMaxTicks <= 0 || tick - _firstShot < _a.CollectiveStayMaxTicks) && ratio >= _a.CollectiveStayBreakRatio;
            if (ratio < _a.HandLeaveRatio && !committed) why = _style == Side.Hand ? LeaveCase.HandBeaten : LeaveCase.Beaten;
            else if (_style == Side.Collective && _a.CollectiveCharacter && ratio < _a.CollectiveStayRatio) why = CollectiveLeave(view, ratio, tick);
            // finish the cripple (Admiral on report 23 H2: the exit works, its timing wastes the lead): before an exit after the first shot, a
            // crippled enemy capital ship within reach of the line is fought until it dies or CollectiveFinishTicks pass; not under the break
            // ratio. rule: §16.5.8
            if (_style == Side.Collective && _a.CollectiveFinishTicks > 0 && _firstShot >= 0)
            {
                if (_finishUntil >= 0)
                {
                    bool gone = !view.Enemies.Any(e => e.Id == _finishTarget);
                    // the exit it delayed, unless a fresher reason stands now (e.g. beaten under the break ratio)
                    if (gone || tick >= _finishUntil || ratio < _a.CollectiveStayBreakRatio) { if (why == LeaveCase.None) why = _finishWhy; _finishUntil = -2; }
                    else
                    {
                        why = LeaveCase.None;
                        var go = caps.Where(u => Armed(u) && u.Order != OrderKind.Retreat && !(u.Order == OrderKind.Attack && u.OrderTarget == _finishTarget) && Free(u, tick)).ToList();
                        if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), _finishTarget), go, tick);
                        return;
                    }
                }
                else if (_finishUntil == -1 && why != LeaveCase.None && ratio >= _a.CollectiveStayBreakRatio)
                {
                    var armed = caps.Where(Armed).ToList();
                    var target = view.Enemies.Where(e => !e.IsSquadron && Share(e.Hull, e.HullMax) * 100 < (long)_a.CripplePercent * 1000
                            && armed.Any(u => u.Tiles.Min(t => e.Tiles.Min(x => Field.Steps(t, x))) <= C(u.ClassName).LongestReach))
                        .OrderBy(e => Share(e.Hull, e.HullMax)).ThenBy(e => e.Id).FirstOrDefault();
                    if (target != null)
                    {
                        _finishUntil = tick + _a.CollectiveFinishTicks; _finishTarget = target.Id; _finishWhy = why;
                        var go = armed.Where(u => u.Order != OrderKind.Retreat && Free(u, tick)).ToList();
                        if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), target.Id), go, tick);
                        return;
                    }
                }
            }
            if (why != LeaveCase.None)
            {
                _leaving = true; LeaveTick = tick; LeaveRatio = ratio; Left = why;
                _breakWhy = why switch
                {
                    LeaveCase.CollectiveAfterHit or LeaveCase.CollectiveAhead => BreakOffReason.AfterHit, LeaveCase.CollectiveLate => BreakOffReason.Late,
                    LeaveCase.CollectiveOutmatched => BreakOffReason.Refused,
                    _ => _firstShot < 0 ? BreakOffReason.Refused : BreakOffReason.Beaten, // no shot yet: a refusal, however hopeless (Ponytail on #614)
                };
                _breakHit = HitShip(view);
            }
        }
        if (_leaving) { Leave(view, caps, seen, fresh, orders, tick); return; }

        // ---- the defender holds its zone until an enemy unit is next to one of its capital ships or within its sight, it is shot, or hiding has
        // ended: what its scouts see far away does not pull it off its home ground (Admiral, review of Step 3). rule: §16.4.4
        if (view.IsDefender && !_aggressive)
        {
            // a squadron springs it only next to a ship (its scouts' sightings never do: T87, version 1's rule; Admiral, review of Step 3)
            bool near = view.HidingEnded || shot || view.Enemies.Any(e => caps.Any(u => u.Tiles.Any(t => e.Tiles.Any(x =>
                Field.Steps(t, x) <= 1 || (!e.IsSquadron && Field.Within(t, x, u.Sight))))));
            if (!near) { Wings(view, caps, orders, tick); return; }
            SprangAt = tick;
        }
        if (known.Count > 0 && !_aggressive)
        {
            _aggressive = true;
            orders.Submit(new SetBehaviourOrder(caps.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }

        // ---- unarmed hulls (troop and cargo ships) stand behind the line, outside every seen enemy's reach, and hold no slot in it. rule: §16.4.12
        var line = caps.Where(u => u.Order != OrderKind.Retreat && !ShotOut(u) && !(_a.UnarmedStandOff && Unarmed(u))).ToList();
        // fragile hulls stand back with the unarmed ones while a sturdier ship holds the line (FragileBackPercent; report 23 dissection: the
        // Collective's Wasp was the first capital ship lost in 91-100% of main battles). rule: §16.5.9
        var fragile = _a.FragileBackPercent > 0 ? line.Where(Fragile).ToList() : new List<UnitView>();
        if (fragile.Count > 0 && fragile.Count < line.Count) line = line.Except(fragile).ToList(); else fragile.Clear();
        if ((_a.UnarmedStandOff || fragile.Count > 0) && seen.Count > 0)
        {
            var util = caps.Where(u => (_a.UnarmedStandOff && Unarmed(u)) || fragile.Contains(u)).ToList();
            if (util.Count > 0) StandBack(view, util, line, seen, orders, tick);
        }

        // ---- the fleet target. rule: §16.4.5
        if (seen.Count == 0 && view.Markers.Count == 0) { _engaged = false; _formStart = -1; } // nobody known: the next contact forms a line again
        if (!_engaged) _t = -1; // until the line engages the target is picked afresh each beat: the line engages on what is nearest then
        PickTarget(line, seen, marks, tick);
        Wings(view, caps, orders, tick);
        if (_t < 0) { Search(view, caps, orders, tick); return; }

        // ---- the line: on contact a flat line across the way to the nearest seen enemy, just outside our longest reach; every ship attacks when
        // all are in place, once one is hit, or after FormWaitTicks. rule: §16.4.5
        if (!_engaged)
        {
            if (_formStart < 0)
            {
                _formStart = tick; _formPool = pool;
                FormLine(view, line, seen, orders, tick);
                return;
            }
            bool placed = line.All(u => u.Order != OrderKind.Move);
            if (!placed && pool >= _formPool && tick - _formStart < _a.FormWaitTicks) return;
            _engaged = true;
        }
        if (_a.OffensivePin) Pin(caps, line, seen, orders, tick);
        Fight(line, seen, orders, tick);
    }

    /// <summary>
    /// OffensivePin: once the line has engaged, a free Hold-beam ship (power, counter and beam allowing) holds the best seen enemy capital ship
    /// it may hold within its beam's reach: one that out-ranges our line first, then the least hull and shield left; the fleet's target becomes the held
    /// ship while it is held and seen, so the line kills what cannot get away (report 20: +27 in 100). A ship already holding keeps its hold.
    /// rule: §16.4.6 (Step 7 add-on a)
    /// </summary>
    private void Pin(List<UnitView> caps, List<UnitView> line, List<UnitView> seen, IOrderSink orders, int tick)
    {
        var held = caps.Where(h => h.Holding >= 0 && seen.Any(e => e.Id == h.Holding)).Select(h => h.Holding).ToList();
        var taken = new HashSet<int>(held.Concat(caps.Where(u => u.Order == OrderKind.HoldBeam).Select(u => u.OrderTarget))); // membership only
        int ourReach = line.Where(Armed).Select(u => C(u.ClassName).LongestReach).DefaultIfEmpty(0).Max();
        foreach (var h in caps)
        {
            var hc = C(h.ClassName);
            if (hc.HoldBeamPower < _p.HoldBeamMinPower || hc.HoldBeamReach <= 0 || h.Order is OrderKind.HoldBeam or OrderKind.Retreat || h.Holding >= 0) continue;
            if (h.Hits is { Count: > 2 } hits && hits[2] > 0) continue;
            var t = seen.Where(e => !taken.Contains(e.Id) && e.HeldBy < 0 && C(e.ClassName).HullMilli < hc.HullMilli && Gap(h.Tiles, e.Tiles) <= hc.HoldBeamReach)
                .OrderByDescending(e => C(e.ClassName).LongestReach > ourReach ? 1 : 0).ThenBy(e => e.Hull + e.Shield).ThenBy(e => e.Id).FirstOrDefault();
            if (t == null) continue;
            taken.Add(t.Id);
            held.Add(t.Id);
            Give(orders, new HoldBeamOrder(h.Id, t.Id), new[] { h }, tick);
        }
        // the line kills the held ship: the one held longest (lowest id when several), if some armed ship can hurt it
        var pin = seen.Where(e => held.Contains(e.Id) && line.Any(u => Armed(u) && CanHurt(u, e))).OrderBy(e => e.Id).FirstOrDefault();
        if (pin != null) _t = pin.Id;
    }

    // ================================================================== target. rule: §16.4.5

    /// <summary>
    /// One target for the fleet. TargetRule picks it among seen enemy capital ships (Step 7 measures the four):
    /// 0 quickest kill: among those some armed ship of the line reaches, the one the line kills soonest (hull + shield over the summed facing
    ///   dps of the ships that reach it), re-ranked every beat; it changes only for a kill RetargetPercent as long or less, or when it is out of
    ///   everyone's reach; with nobody in reach the seen enemy nearest the fleet's mean.
    /// 1 the script's focus: the highest threat x share killed within ExpectedHorizon (16.2), kept until destroyed or unseen TargetMemoryTicks.
    /// 2 the script's score re-ranked every beat among those in reach (else among all seen), changing only for a score
    ///   at least 100 / RetargetPercent times the current one's (with 70: 43% higher).
    /// 3 value rate: among those in reach, the highest threat x 1000 / kill time (else the nearest), with the same hysteresis.
    /// 4 the script's score among those in reach, with the same hysteresis; with nobody in reach the seen enemy nearest the fleet's mean.
    /// 5 rule 2 while the read's ratio is 100 or more (we are the stronger), else rule 0.
    /// 6 cost rate: among those in reach, the highest class cost x 1000 / kill time (else the nearest), with the same hysteresis (report 23).
    /// Threat = the enemy's cost-weighted mean facing dps against our ships (16.2). With nobody seen: the target kept while marked within
    /// TargetMemoryTicks, else the marker nearest the fleet. rule: §16.5 (Step 7)
    /// </summary>
    private void PickTarget(List<UnitView> line, List<UnitView> seen, List<MarkerView> marks, int tick)
    {
        bool ok = _t >= 0 && (seen.Any(e => e.Id == _t) || marks.Any(mk => mk.Id == _t && tick - mk.LastSeenTick < _a.TargetMemoryTicks));
        if (!ok) _t = -1;
        var armed = line.Where(Armed).ToList();
        if (armed.Count == 0) { if (seen.Count == 0) _t = -1; return; }
        var c0 = Mean(armed.Select(u => u.Anchor).ToList());
        var mine = armed.Select(u => new Fighting(C(u.ClassName), Share(u.Hull, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
        long w = mine.Sum(x => (long)x.Class.Cost);
        var ef = new Dictionary<int, Fighting>(); // lookup only
        foreach (var e in seen) ef[e.Id] = new Fighting(C(e.ClassName), Share(e.Hull, e.HullMax), e.Shield, 0);
        bool InReach(int i, UnitView e) => Gap(armed[i].Tiles, e.Tiles) <= Math.Max(1, C(armed[i].ClassName).LongestReach);
        long Ttk(UnitView e)
        {
            long dps = 0;
            for (int i = 0; i < armed.Count; i++) if (InReach(i, e)) dps += _m.FacingDps(mine[i], ef[e.Id]);
            return dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
        }
        long Threat(UnitView e)
        {
            long t = 0;
            foreach (var o in mine) t += o.Class.Cost * _m.FacingDps(ef[e.Id], o);
            return w > 0 ? t / w : 0;
        }
        long ScriptScore(UnitView e)
        {
            long dps = 0;
            foreach (var o in mine) dps += _m.FacingDps(o, ef[e.Id]);
            long remaining = Math.Max(1, e.Hull + e.Shield);
            return Threat(e) * Math.Min(1000, dps * _m.P.ExpectedHorizon * 1000 / remaining);
        }
        var cur = seen.FirstOrDefault(e => e.Id == _t);
        int rule = _a.TargetRule == 5 ? (Ratio >= 100 ? 2 : 0) : _a.TargetRule;
        switch (rule)
        {
            case 1:
                if (cur == null && seen.Count > 0) _t = seen.OrderByDescending(ScriptScore).ThenBy(e => e.Id).First().Id;
                break;
            case 2:
            case 3:
            case 4:
            case 6:
                {
                    long Score(UnitView e)
                    {
                        if (rule is not (3 or 6)) return ScriptScore(e);
                        long k = Ttk(e);
                        if (k == long.MaxValue) return -1;
                        // 6: cost destroyed per second (Admiral on report 22: one try at a rule that might hold in every seat)
                        return rule == 6 ? (long)C(e.ClassName).Cost * 1_000_000 / Math.Max(1, k) : Threat(e) * 1000 / Math.Max(1, k);
                    }
                    var reach = seen.Where(e => Ttk(e) < long.MaxValue).ToList();
                    var pool = reach.Count > 0 || rule != 2 ? reach : seen;
                    if (pool.Count == 0)
                    {
                        if (cur == null && seen.Count > 0) _t = seen.OrderBy(e => Field.Dist2(e.Anchor, c0)).ThenBy(e => e.Id).First().Id;
                        break;
                    }
                    var best = pool.Select(e => (E: e, S: Score(e))).OrderByDescending(x => x.S).ThenBy(x => x.E.Id).First();
                    bool curIn = cur != null && pool.Contains(cur);
                    long curS = curIn ? Score(cur!) : -1;
                    if (!curIn || best.S * _a.RetargetPercent >= curS * 100 + 1) _t = best.E.Id;
                    break;
                }
            default:
                {
                    var reach = seen.Select(e => (E: e, T: Ttk(e))).Where(x => x.T < long.MaxValue).OrderBy(x => x.T).ThenBy(x => x.E.Id).ToList();
                    if (reach.Count > 0)
                    {
                        long curT = cur == null ? long.MaxValue : Ttk(cur);
                        if (cur == null || curT == long.MaxValue || reach[0].T * 100 <= curT * _a.RetargetPercent) _t = reach[0].E.Id;
                    }
                    else if (cur == null && seen.Count > 0) _t = seen.OrderBy(e => Field.Dist2(e.Anchor, c0)).ThenBy(e => e.Id).First().Id;
                    break;
                }
        }
        if (_t < 0 && seen.Count == 0)
            _t = marks.Where(mk => tick - mk.LastSeenTick < _a.TargetMemoryTicks).OrderBy(mk => Field.Dist2(mk.Anchor, c0)).ThenBy(mk => mk.Id)
                .Select(mk => mk.Id).DefaultIfEmpty(-1).First();
    }

    /// <summary>Every armed ship of the line attacks the target; one that cannot hurt it (shields, lasers) takes the nearest seen enemy it can
    /// hurt. A ship holding with its beam or leaving is left alone. rule: §16.4.5</summary>
    private void Fight(List<UnitView> ships, List<UnitView> seen, IOrderSink orders, int tick)
    {
        if (_t < 0) return;
        var te = seen.FirstOrDefault(e => e.Id == _t);
        // EnterTogetherTicks: a ship that would come into its reach of the target more than N ticks before the line's slowest ship waits where
        // it is, unless a seen enemy already has it in reach (report 23 dissection: the fast Wasp ran ahead of the line and died first).
        // rule: §16.5.9 (report 23)
        long slow = 0;
        if (_a.EnterTogetherTicks > 0 && te != null)
            slow = ships.Where(u => Armed(u) && u.Order is not (OrderKind.Retreat or OrderKind.HoldBeam)).Select(u => ArriveTicks(u, te)).DefaultIfEmpty(0).Max();
        foreach (var u in ships)
        {
            if (!Armed(u) || u.Order is OrderKind.Retreat or OrderKind.HoldBeam) continue;
            int tt = _t;
            if (te != null && !CanHurt(u, te))
            {
                var alt = seen.Where(e => CanHurt(u, e)).OrderBy(e => Field.Dist2(e.Anchor, u.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                if (alt != null) tt = alt.Id;
            }
            if (slow > 0 && ArriveTicks(u, te!) is long at && at > 0 && at + _a.EnterTogetherTicks < slow
                && !seen.Any(e => Gap(u.Tiles, e.Tiles) <= C(e.ClassName).LongestReach))
            {
                if (u.Order != OrderKind.None && Free(u, tick)) Give(orders, new StopOrder(new[] { u.Id }), new[] { u }, tick);
                continue;
            }
            if ((_a.HoldLongReach == 2 || (_a.HoldLongReach == 1 && _style == Side.Hand)) && seen.FirstOrDefault(e => e.Id == tt) is UnitView tv && OutRanges(u, tv))
            {
                // out-ranging: inside our longest reach and outside the target's, it stops and fires from there (defensive: it turns its
                // strongest side, never closes). rule: §16.5.4 (HoldLongReach)
                if (!_holding.Contains(u.Id) && Free(u, tick))
                {
                    _holding.Add(u.Id);
                    orders.Submit(new SetBehaviourOrder(new[] { u.Id }, Behaviour.Defensive));
                    Give(orders, new StopOrder(new[] { u.Id }), new[] { u }, tick);
                }
                continue;
            }
            _holding.Remove(u.Id);
            if (u.Order == OrderKind.Attack && u.OrderTarget == tt) continue;
            // a new target waits out OrderGapTicks like every other order (T91: never twitches; measured within noise, report 21)
            if (!Free(u, tick)) continue;
            Give(orders, new AttackOrder(new[] { u.Id }, tt), new[] { u }, tick);
        }
    }

    /// <summary>Ticks a ship needs at full speed to close to its longest reach of e (0 when already there). rule: §16.5.9 (report 23)</summary>
    private long ArriveTicks(UnitView u, UnitView e)
    {
        var c = C(u.ClassName);
        int gap = Gap(u.Tiles, e.Tiles) - c.LongestReach;
        if (gap <= 0) return 0;
        return (long)gap * _p.StepOrtho / Math.Max(1, _p.SpeedBase + _p.SpeedPerSublight * c.Sublight);
    }

    /// <summary>The target stands inside our longest reach and outside its own of us (footprints, hex steps).</summary>
    private bool OutRanges(UnitView u, UnitView e)
    {
        int d = u.Tiles.Min(t => e.Tiles.Min(x => Field.Steps(t, x)));
        return d <= C(u.ClassName).LongestReach && d > C(e.ClassName).LongestReach;
    }

    private bool CanHurt(UnitView u, UnitView e)
    {
        foreach (var v in _m.PerBattery(C(u.ClassName), C(e.ClassName), e.Shield > 0)) if (v > 0) return true;
        return false;
    }

    /// <summary>
    /// Fighters: carriers launch on first sight (their behaviour does it). Each launched squadron attacks the nearest seen enemy squadron within
    /// WingGuardTiles of our capital ships, else the fleet target (with WingsOnBiggest: the biggest seen enemy capital ship); with neither it
    /// keeps its behaviour (defends its carrier). rule: §16.4.9
    /// </summary>
    private void Wings(SideView view, List<UnitView> caps, IOrderSink orders, int tick)
    {
        var squads = view.Own.Where(q => q.IsSquadron && !q.Docked && q.Order is not (OrderKind.Recall or OrderKind.Retreat)).ToList();
        if (squads.Count == 0) return;
        int g = _a.WingGuardTiles;
        var threats = view.Enemies.Where(e => e.IsSquadron && caps.Any(c => c.Tiles.Any(t => Field.Steps(t, e.Anchor) <= g))).ToList();
        // WingsOnBiggest: with no enemy squadron near our capital ships, the wings go for the biggest seen enemy capital ship (cost), not the
        // fleet's target (report 20: +13 in 100 on main). rule: §16.4.9 (Step 7 add-on b)
        int fallback = _t;
        if (_a.WingsOnBiggest && threats.Count == 0)
            fallback = view.Enemies.Where(e => !e.IsSquadron).OrderByDescending(e => C(e.ClassName).Cost).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(_t).First();
        if (_a.WingsAsWings)
        {
            // the script's handling (Admiral on report 21, fair Hand seat dissection): a wing moves as one, on the threat nearest its lead
            foreach (var wing in squads.GroupBy(q => q.Wing).OrderBy(w => w.Key))
            {
                var lead = wing.OrderBy(q => q.Id).First();
                int target = threats.OrderBy(e => Field.Dist2(lead.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(fallback).First();
                if (target < 0) continue;
                var go = wing.Where(q => !(q.Order == OrderKind.Attack && q.OrderTarget == target)).OrderBy(q => q.Id).ToList();
                if (go.Count > 0) Give(orders, new AttackOrder(go.Select(q => q.Id).ToList(), target), go, tick);
            }
            return;
        }
        foreach (var q in squads)
        {
            int target = threats.OrderBy(e => Field.Dist2(q.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(fallback).First();
            if (target < 0 || (q.Order == OrderKind.Attack && q.OrderTarget == target)) continue;
            Give(orders, new AttackOrder(new[] { q.Id }, target), new[] { q }, tick);
        }
    }

    // ================================================================== the line. rule: §16.4.5

    /// <summary>
    /// The line: direction d from the fleet's mean tile to the nearest seen enemy ship E; the line's middle lies L tiles from E back along d,
    /// L = min(1 + the longest reach in the fleet, the distance of the fleet's nearest ship to E); the ships, sorted along the line's axis (d turned
    /// 90 degrees), take every second tile along that axis in the same order (no crossing); a tile off the field, on known debris, closing soon or
    /// taken moves to the nearest free one. Each ship that can move gets its own Move order with facing d. rule: §16.4.5 (the script's line, §16.2)
    /// </summary>
    private void FormLine(SideView view, List<UnitView> ships, List<UnitView> seen, IOrderSink orders, int tick)
    {
        if (ships.Count == 0 || seen.Count == 0) return;
        var mean = Mean(ships.Select(u => u.Anchor).ToList());
        var e = seen.OrderBy(x => Field.Dist2(mean, x.Anchor)).ThenBy(x => x.Id).First();
        int d = Dirs.Toward(mean, e.Anchor);
        var perp = Dirs.Perp(d);
        int reach = 1 + ships.Max(u => u.Reach is { Count: > 0 } r ? r.Max() : 1);
        int near = ships.Min(u => Field.Steps(u.Anchor, e.Anchor));
        int L = Math.Max(1, Math.Min(reach, near));
        var back = Dirs.Vec(d);
        var mid = new Tile(e.Anchor.X - back.X * L, e.Anchor.Y - back.Y * L);
        int R = view.D / 2;
        var taken = new HashSet<Tile>();
        bool Ok(Tile t) => Field.InDisc(t, R) && (_ctx?.In(t) ?? true) && !_debris.Contains(t) && !taken.Contains(t) && !Soon(t);
        var order = ships.OrderBy(u => Dirs.Dot2(perp, u.Anchor)).ThenBy(u => u.Id).ToList();
        for (int i = 0; i < order.Count; i++)
        {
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
            Give(orders, new MoveOrder(new[] { order[i].Id }, new[] { t }, d), new[] { order[i] }, tick);
        }
    }

    // ================================================================== search. rule: §16.4.4

    /// <summary>
    /// Nobody known: the attacker keeps together and goes for the newest marker, else the field centre, then the enemy's deployment edge (middle,
    /// east, west), in bounds of BoundTiles: the group stops after each bound until every ship is in place, so it meets the enemy in shape. A goal
    /// on known debris is skipped; a goal it gets no closer to is dropped for the next. The defender holds its zone. rule: §16.4.4 (the script's
    /// search, §16.2)
    /// </summary>
    private void Search(SideView view, List<UnitView> caps, IOrderSink orders, int tick)
    {
        if (view.IsDefender) return;
        var movers = caps.Where(u => u.Order != OrderKind.Retreat && !_cover.Contains(u.Id)).ToList();
        if (movers.Count == 0 || movers.Any(u => u.Order != OrderKind.None)) return; // a bound is under way
        long n = movers.Count, mx = movers.Sum(u => (long)u.Anchor.X), my = movers.Sum(u => (long)u.Anchor.Y);
        var lead = movers.OrderBy(u => { long a = u.Anchor.X * n - mx, b = u.Anchor.Y * n - my; return a * a + a * b + b * b; }).ThenBy(u => u.Id).First().Anchor;
        var newest = view.Markers.Where(mk => !C(mk.ClassName).IsSquadron).OrderByDescending(mk => mk.LastSeenTick).ThenBy(mk => mk.Id).FirstOrDefault()
            ?? view.Markers.OrderByDescending(mk => mk.LastSeenTick).ThenBy(mk => mk.Id).FirstOrDefault();
        // the lane: west, centre or east, one in three each (Admiral on #609: free variety). Only against a defender on its home ground does the
        // mid-field tile move off the centre; in a meeting both close straight (a detour there cost 21 to 53 wins in 200). rule: §16.5.2
        int half = Math.Max(1, _a.RouteLanes / 2);
        if (Route == 2 && _ctx != null && _a.SeedRoutes) Route = _ctx.Rng.NextInt(0, 2 * half) - half;
        var route = SearchRoute(view, Route == 2 ? 0 : Route, view.EnemyDefends ? _a.RouteShiftPercent / half : 0);
        Tile goal;
        if (newest != null && !Soon(newest.Anchor)) goal = newest.Anchor;
        else
        {
            if (_search >= route.Length) _search = 1;
            for (int k = 0; k < route.Length && Skip(route[_search]); k++) _search = _search + 1 >= route.Length ? 1 : _search + 1;
            goal = route[_search];
            if (Skip(goal)) return;
            bool stuck = _lastGoal == goal && Field.Dist2(lead, goal) >= _lastDist;
            if (stuck || Field.Steps(goal, lead) <= 1)
            {
                _search++;
                if (_search >= route.Length) _search = 1;
                goal = route[_search];
                if (Skip(goal)) return;
            }
            _lastGoal = goal; _lastDist = Field.Dist2(lead, goal);
        }
        int dx = goal.X - lead.X, dy = goal.Y - lead.Y, c = Field.Steps(lead, goal);
        if (c == 0) return;
        int bound = _a.BoundTiles;
        var step = c <= bound ? goal : new Tile(lead.X + dx * bound / c, lead.Y + dy * bound / c);
        if (_debris.Contains(step) || !(_ctx?.In(step) ?? true)) step = goal;
        if (_debris.Contains(step)) return;
        Give(orders, new MoveOrder(movers.Select(u => u.Id).ToList(), new[] { step }, Dirs.Toward(lead, goal)), movers, tick);
    }

    private bool Skip(Tile t) => _debris.Contains(t) || Soon(t);

    /// <summary>The blind attacker's search: the route's mid-field tile (centre, west or east, drawn per battle with SeedRoutes, as version 1),
    /// then the enemy's edge zone: middle, then the route's side first (the enemy's side is public). rule: §16.5.3</summary>
    private static Tile[] SearchRoute(SideView view, int r, int shift)
    {
        int R = view.D / 2, y = (view.North ? 1 : -1) * (R - 3), x = R / 2, first = r == 0 ? 1 : Math.Sign(r);
        return new[] { Dirs.At(x * r * shift / 100, 0), new Tile(0, y), Dirs.At(first * x, 2 * (y * 3 / 4)), Dirs.At(-first * x, 2 * (y * 3 / 4)) };
    }

    // ================================================================== specials. rule: §16.4.6

    /// <summary>
    /// Interdiction: every interdictor switches its field on once an enemy unit is seen and keeps it on while the fleet fights. Hold beam: a free
    /// holder (power, counter and beam allowing) takes the nearest seen smaller enemy capital ship whose jump countdown runs. rule: §16.4.6
    /// </summary>
    private void Specials(SideView view, List<UnitView> caps, IOrderSink orders, int tick)
    {
        if (view.Enemies.Count > 0 && !_leaving)
            foreach (var u in caps)
                if (!u.Interdicting && C(u.ClassName).GravityWell > 0) orders.Submit(new InterdictionOrder(u.Id, true));
        var leaving = view.Enemies.Where(e => !e.IsSquadron && e.CountdownTicksLeft >= 0 && e.HeldBy < 0).ToList();
        if (leaving.Count == 0) return;
        var taken = new HashSet<int>(caps.Where(u => u.Order == OrderKind.HoldBeam).Select(u => u.OrderTarget)); // membership only
        foreach (var h in caps)
        {
            var hc = C(h.ClassName);
            if (hc.HoldBeamPower < _p.HoldBeamMinPower || hc.HoldBeamReach <= 0 || h.Order is OrderKind.HoldBeam or OrderKind.Retreat || h.Holding >= 0) continue;
            if (h.Hits is { Count: > 2 } hits && hits[2] > 0) continue;
            var t = leaving.Where(e => !taken.Contains(e.Id) && C(e.ClassName).HullMilli < hc.HullMilli)
                .OrderBy(e => Field.Dist2(h.Anchor, e.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
            if (t == null) continue;
            taken.Add(t.Id);
            Give(orders, new HoldBeamOrder(h.Id, t.Id), new[] { h }, tick);
        }
    }

    // ================================================================== the read: first shot. rule: §16.4.2

    private void Track(List<UnitView> seen, bool shot, int tick)
    {
        bool fired = shot;
        foreach (var e in seen)
        {
            long share = Share(e.Hull, e.HullMax);
            _enemyCost.TryAdd(e.Id, C(e.ClassName).Cost);
            _minShare[e.Id] = _minShare.TryGetValue(e.Id, out long m) ? Math.Min(m, share) : share;
            long p = e.Hull + e.Shield;
            if (_enemyPool.TryGetValue(e.Id, out long q) && p < q) fired = true;
            _enemyPool[e.Id] = p;
        }
        if (fired && _firstShot < 0) _firstShot = tick;
    }

    /// <summary>The Collective's character (Paul: hit first, then leave; Admiral on #609: leave once and completely, only after a visible hit, or
    /// before contact when the fight reads as lost). rule: §16.5.8</summary>
    private LeaveCase CollectiveLeave(SideView view, int ratio, int tick)
    {
        if (_firstShot < 0) return ratio < _a.CollectiveLeaveRatio ? LeaveCase.CollectiveOutmatched : LeaveCase.None;
        if (HitShip(view) < 0) return LeaveCase.None;
        // the first exchange decides nothing: no leave after a hit in the first CollectiveTradeGraceTicks after the first shot (Admiral on the
        // field-size sweep, report 22)
        if (tick - _firstShot < _a.CollectiveTradeGraceTicks) return LeaveCase.None;
        if (_a.CollectiveHitMinPercent > 0 && HitCost(view) * 100 < (long)_a.CollectiveHitMinPercent * _enemyCost.Values.Sum())
            // the hit is not yet worth the trip: fight on unless outmatched (Admiral on report 21)
            return ratio < _a.CollectiveLeaveRatio ? LeaveCase.CollectiveAfterHit : tick - _firstShot >= _a.CollectiveLateTicks ? LeaveCase.CollectiveLate : LeaveCase.None;
        // hit first, then leave (Paul; Admiral on the QA r362 mirrors): after a kill or cripple that puts it ahead in cost traded by at least
        // CollectiveLeadLeavePercent of the enemy's starting cost (as seen), it takes the lead and goes; the trade-turned exit below stays the
        // other door. rule: §16.5.8
        if (_a.CollectiveLeadLeavePercent > 0
            && (EnemyLost(view) - OwnLost(view)) * 100 >= (long)_a.CollectiveLeadLeavePercent * _enemyCost.Values.Sum())
            return LeaveCase.CollectiveAhead;
        if (_a.CollectiveTradeTurnPercent > 0)
        {
            // the trade has turned: what we have lost (hull and ships, at cost) reaches this share of what we have seen the enemy lose
            long own = _a.CollectiveTradeShipsOnly ? OwnShipsLost(view) : OwnLost(view), enemy = _a.CollectiveTradeShipsOnly ? HitCost(view) : EnemyLost(view);
            if (_a.CollectiveTradeMarginPercent > 0)
            {
                // the trade has turned only once we are behind by more than this share of our own starting cost (Admiral on report 23: a 412-cost
                // fleet left the field because a 10-cost Wasp died first); outmatched still leaves at once. rule: §16.5.8
                if (ratio < _a.CollectiveLeaveRatio) return LeaveCase.CollectiveAfterHit;
                long start = _ownCost.Values.Sum();
                if (own * 100 >= enemy * _a.CollectiveTradeTurnPercent && (own - enemy) * 100 > _a.CollectiveTradeMarginPercent * start)
                    return LeaveCase.CollectiveAfterHit;
            }
            else if (own * 100 >= enemy * _a.CollectiveTradeTurnPercent) return LeaveCase.CollectiveAfterHit;
        }
        else if (ratio < _a.CollectiveHitLeaveRatio && (_a.CollectiveHitDropPoints <= 0 || (ContactRatio >= 0 && ratio <= ContactRatio - _a.CollectiveHitDropPoints)))
            return LeaveCase.CollectiveAfterHit;
        return tick - _firstShot >= _a.CollectiveLateTicks ? LeaveCase.CollectiveLate : LeaveCase.None;
    }

    /// <summary>Cost we have lost: each own capital ship's cost x the hull share it has lost, its whole cost once it is gone (destroyed; one ordered
    /// out keeps the damage it had when it left).</summary>
    /// <summary>Own capital ships destroyed: not those ordered out, nor those the closing field pushed off (Ponytail on #609). rule: §16.5.8</summary>
    private int ShipsLost(SideView view) => _ownCost.Keys.Count(id => view.Own.All(o => o.Id != id) && (_ctx?.OwnDestroyed(id) ?? !_wentOut.Contains(id)));

    /// <summary>Cost of own capital ships destroyed or crippled (hull under CripplePercent): the ships-only trade read. rule: §16.5.8</summary>
    private long OwnShipsLost(SideView view)
    {
        long lost = 0;
        foreach (var kv in _ownCost.OrderBy(kv => kv.Key))
        {
            var u = view.Own.FirstOrDefault(o => o.Id == kv.Key);
            if (u != null) { if (Share(u.Hull, u.HullMax) * 100 < (long)_a.CripplePercent * 1000) lost += kv.Value; }
            else if (!_wentOut.Contains(kv.Key) || _ownShare[kv.Key] * 100 < (long)_a.CripplePercent * 1000) lost += kv.Value;
        }
        return lost;
    }

    private long OwnLost(SideView view)
    {
        long lost = 0;
        foreach (var kv in _ownCost.OrderBy(kv => kv.Key))
        {
            var u = view.Own.FirstOrDefault(o => o.Id == kv.Key);
            if (u != null) lost += (long)kv.Value * (1000 - Share(u.Hull, u.HullMax)) / 1000;
            else if (!_wentOut.Contains(kv.Key)) lost += kv.Value;
            else lost += (long)kv.Value * (1000 - _ownShare[kv.Key]) / 1000; // ordered out: the damage it took still counts
        }
        return lost;
    }

    /// <summary>Cost we have seen the enemy lose: each seen capital ship's cost x the hull share it has lost at worst, its whole cost when it was
    /// seen hurt and is gone from sight and markers (as HitSomething).</summary>
    private long EnemyLost(SideView view)
    {
        long lost = 0;
        foreach (var kv in _minShare.OrderBy(kv => kv.Key))
        {
            if (kv.Value >= 1000) continue;
            int cost = _enemyCost.TryGetValue(kv.Key, out int c) ? c : 0;
            bool gone = !view.Enemies.Any(e => e.Id == kv.Key) && !view.Markers.Any(mk => mk.Id == kv.Key);
            lost += gone ? cost : (long)cost * (1000 - kv.Value) / 1000;
        }
        return lost;
    }

    /// <summary>The enemy capital ship we destroyed or crippled (-1 none): one seen under CripplePercent, or one seen hurt that is gone from sight
    /// and markers (destroyed). Of several, the costliest (ties lowest id): the break-off notice names it. rule: §16.4.7 (Collective case a), §16.5.8</summary>
    /// <summary>The cost of every enemy capital ship we destroyed or crippled (HitShip's test). rule: §16.5.8 (CollectiveHitMinPercent)</summary>
    private long HitCost(SideView view)
    {
        long sum = 0;
        foreach (var kv in _minShare.OrderBy(kv => kv.Key))
            if (kv.Value * 100 < (long)_a.CripplePercent * 1000 || (kv.Value < 1000 && !view.Enemies.Any(e => e.Id == kv.Key) && !view.Markers.Any(mk => mk.Id == kv.Key)))
                sum += _enemyCost.TryGetValue(kv.Key, out int c) ? c : 0;
        return sum;
    }

    private int HitShip(SideView view)
    {
        int best = -1, bestCost = -1;
        foreach (var kv in _minShare.OrderBy(kv => kv.Key))
        {
            bool hit = kv.Value * 100 < (long)_a.CripplePercent * 1000
                || (kv.Value < 1000 && !view.Enemies.Any(e => e.Id == kv.Key) && !view.Markers.Any(mk => mk.Id == kv.Key));
            int cost = _enemyCost.TryGetValue(kv.Key, out int c) ? c : 0;
            if (hit && cost > bestCost) { best = kv.Key; bestCost = cost; }
        }
        return best;
    }

    // ================================================================== orders. rule: §16.4.1 (limits)

    /// <summary>The engine would take a Move for this own unit: engines that still turn and no Hold beam on it. rule: §11 (Move), §16.1</summary>
    private bool CanMove(UnitView u) => u.HeldBy == -1 && EnginesTurn(u);

    /// <summary>The engine's integer sublight now: sublight x (4 - engine hits) / 4 (the covered withdrawal's "slow"). rule: §3, §16.5.8</summary>
    private int Speed(UnitView u) => C(u.ClassName).Sublight * (4 - (u.Hits is { Count: > 3 } h ? Math.Min(h[3], 4) : 0)) / 4;

    /// <summary>Its engines still turn: the engine's integer sublight is above 0 (Ponytail on #606). rule: §3</summary>
    private bool EnginesTurn(UnitView u) => Speed(u) > 0;

    /// <summary>Gives an order the engine takes: a move leaves out the units that cannot move (one would refuse the whole order) and is never aimed
    /// at known debris or off the field. rule: §16.1 (an admiral gives only orders the engine takes)</summary>
    private void Give(IOrderSink sink, TacticalOrder o, IEnumerable<UnitView> units, int tick)
    {
        if (o is MoveOrder mo)
        {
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

    // ================================================================== closing rows. rule: §16.4.10 (Admiral, QA-154)

    /// <summary>The tile's row closes within CloseAvoidTicks as far as this side is told, or is closed.</summary>
    private bool Soon(Tile t) => _ctx != null && _ctx.TicksUntilClosed(t) is int x && x >= 0 && x <= _a.CloseAvoidTicks;

    /// <summary>The tile itself, or the first tile on the way to the centre that is on the field, not known debris and not closing soon.</summary>
    private Tile Safe(Tile t)
    {
        var c = new Tile(0, 0);
        for (int g = 0; g < 200 && t != c && (Soon(t) || _debris.Contains(t) || !(_ctx?.In(t) ?? true)); g++) t = t.Step(Dirs.Toward(t, c));
        return t;
    }

    /// <summary>A unit standing on a row due to close within CloseAvoidTicks, or whose remaining path crosses one, is sent to the nearest safe tile
    /// toward the centre (retreating units and recalled squadrons are left alone), at most once per OrderGapTicks. rule: §16.4.10</summary>
    private void Rows(SideView view, IOrderSink orders, int tick)
    {
        _rescue.Clear();
        if (_ctx == null) return;
        foreach (var u in view.Own.Where(x => !x.Docked).OrderBy(x => x.Id))
        {
            if (u.Order is OrderKind.Retreat or OrderKind.Recall) continue;
            bool on = Soon(u.Anchor), through = !on && u.Path is { Count: > 0 } p && p.Any(Soon);
            if (!on && !through) continue;
            var to = Safe(u.Anchor);
            if (to == u.Anchor) continue;
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == to) { _rescue.Add(u.Id); continue; }
            if (u.Order != OrderKind.None && _given.TryGetValue(u.Id, out int t) && tick - t < _a.OrderGapTicks) continue;
            Give(orders, new MoveOrder(new[] { u.Id }, new[] { to }), new[] { u }, tick);
            _rescue.Add(u.Id);
        }
    }

    // ================================================================== leave. rule: §16.4.7, §16.4.11

    /// <summary>
    /// Leaving: said once (BreakOff, both sides are told), then every ship jumps by the edge tile it reaches soonest that is not toward the enemy.
    /// Interdicted: the line turns on the interdictor, or heads along the hint while it is unseen. Held: the free ships turn on the holder. The Hand's
    /// rearguard (HandRearguard): an armed ship that cannot get out stays and fights. A ship that cannot jump fights on. rule: §16.4.7, §16.4.11
    /// </summary>
    private void Leave(SideView view, List<UnitView> caps, List<UnitView> seen, List<MarkerView> fresh, IOrderSink orders, int tick)
    {
        if (!_broke) { _broke = true; orders.Submit(new BreakOffOrder(_breakWhy, _breakHit)); }
        var squads = view.Own.Where(q => q.IsSquadron && !q.Docked).ToList();
        if (view.Interdicted.Count > 0)
        {
            var hint = view.Interdicted.OrderBy(h => h.Unit < 0 ? 1 : 0).ThenBy(h => h.Unit).First();
            bool known = hint.Unit >= 0 && (seen.Any(e => e.Id == hint.Unit) || view.Markers.Any(mk => mk.Id == hint.Unit));
            if (known)
            {
                var go = caps.Where(Armed).Concat(squads).Where(u => !(u.Order == OrderKind.Attack && u.OrderTarget == hint.Unit) && Free(u, tick)).ToList();
                if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), hint.Unit), go, tick);
                return;
            }
            if (hint.Hint != Compass.Centre && caps.All(u => u.Order != OrderKind.Move))
            {
                int R = view.D / 2, d = Array.IndexOf(Dirs.AsCompass, hint.Hint);
                var to = Safe(new Tile(Dirs.Dq[d] * (R / 2), Dirs.Dr[d] * (R / 2)));
                var go = caps.Where(u => Free(u, tick)).ToList();
                if (go.Count > 0) Give(orders, new MoveOrder(go.Select(u => u.Id).ToList(), new[] { to }), go, tick);
            }
            return;
        }
        int holder = caps.Where(u => u.HeldBy >= 0 && seen.Any(e => e.Id == u.HeldBy)).Select(u => u.HeldBy).DefaultIfEmpty(-1).First();
        if (holder >= 0)
        {
            var go = caps.Where(u => Armed(u) && u.HeldBy < 0 && !(u.Order == OrderKind.Attack && u.OrderTarget == holder) && Free(u, tick)).ToList();
            if (go.Count > 0) Give(orders, new AttackOrder(go.Select(u => u.Id).ToList(), holder), go, tick);
            return;
        }
        var foe = seen.SelectMany(e => e.Tiles).Concat(fresh.SelectMany(mk => mk.Tiles)).ToList();
        Tile em = foe.Count > 0 ? Mean(foe) : new Tile(0, (view.North ? 1 : -1) * (view.D / 2));
        var ids = new List<int>(); var edges = new List<Tile>(); var plain = new List<UnitView>(); var moved = new List<UnitView>();
        if (_style == Side.Hand && _a.HandRearguard)
        {
            var cover = caps.Where(u => !_cover.Contains(u.Id) && Armed(u) && u.CountdownTicksLeft < 0 && u.Order != OrderKind.Retreat && CannotGetOut(u)).ToList();
            if (cover.Count > 0)
            {
                foreach (var u in cover) _cover.Add(u.Id);
                orders.Submit(new CoverWithdrawalOrder(cover.Select(u => u.Id).ToList()));
            }
        }
        // the covered withdrawal (CollectiveCoverWithdrawal): hurt and slow ships go first, the healthy fast ones fight on until the goers are
        // about to jump. rule: §16.5.8
        if (_style == Side.Collective && _a.CollectiveCoverWithdrawal)
        {
            if (!_coverSplit)
            {
                _coverSplit = true;
                var able = caps.Where(u => CanJump(u) && EnginesTurn(u)).ToList();
                int fast = able.Count == 0 ? 0 : able.Max(Speed);
                var goers = able.Where(u => Share(u.Hull, u.HullMax) * 100 < (long)_a.CoverHurtPercent * 1000 || Speed(u) < fast || !Armed(u)).ToList();
                var holders = able.Except(goers).ToList();
                if (goers.Count > 0 && holders.Count > 0) { foreach (var u in holders) _covering.Add(u.Id); foreach (var u in goers) _goers.Add(u.Id); }
            }
            if (_covering.Count > 0)
            {
                bool done = tick - LeaveTick >= _a.CoverMaxTicks || _goers.All(id =>
                    view.Own.FirstOrDefault(o => o.Id == id) is not UnitView g || CannotGetOut(g)
                    || (g.CountdownTicksLeft >= 0 && g.CountdownTicksLeft <= _a.CoverJumpWaitTicks));
                if (done) _covering.Clear();
            }
        }
        foreach (var u in caps)
        {
            if (u.Order == OrderKind.Retreat || !CanJump(u) || !Free(u, tick) || _cover.Contains(u.Id) || _covering.Contains(u.Id)) continue;
            Away(u, em, ids, edges, moved, plain);
        }
        if (ids.Count > 0) Give(orders, new RetreatOrder(ids, edges), moved, tick);
        if (plain.Count > 0) Give(orders, new RetreatOrder(plain.Select(u => u.Id).ToList()), plain, tick);
        var stay = caps.Where(u => (!CanJump(u) || _cover.Contains(u.Id) || _covering.Contains(u.Id)) && Armed(u)).ToList();
        if (stay.Count > 0 && seen.Count > 0)
        {
            if (_t < 0 || !seen.Any(e => e.Id == _t)) _t = seen.OrderBy(e => Field.Dist2(e.Anchor, Mean(stay.Select(u => u.Anchor).ToList()))).ThenBy(e => e.Id).First().Id;
            Fight(stay, seen, orders, tick);
        }
    }

    /// <summary>A unit may take an order that replaces its live order only OrderGapTicks after its last one (the leave's re-sends).</summary>
    private bool Free(UnitView u, int tick) => !_rescue.Contains(u.Id) && (u.Order == OrderKind.None || !_given.TryGetValue(u.Id, out int t) || tick - t >= _a.OrderGapTicks);

    /// <summary>A ship that cannot get out: no working hyperdrive or no working engines. rule: §16.4.11</summary>
    private bool CannotGetOut(UnitView u) => !CanJump(u) || !EnginesTurn(u);

    /// <summary>The ship's retreat edge away from the enemy's mean: an edge tile at 90 degrees or more from the way to it (else farther from it;
    /// else any); with none, a plain retreat. rule: §16.4.7</summary>
    private void Away(UnitView u, Tile em, List<int> ids, List<Tile> edges, List<UnitView> moved, List<UnitView> plain)
    {
        long here = Field.Dist2(u.Anchor, em);
        var toEnemy = em - u.Anchor;
        var e = _ctx?.NearestEdge(u.Id, t => Dirs.Dot2(t - u.Anchor, toEnemy) <= 0)
            ?? _ctx?.NearestEdge(u.Id, t => Field.Dist2(t, em) >= here) ?? _ctx?.NearestEdge(u.Id, _ => true);
        // leave behind debris (LeaveBehindDebrisPercent): the nearest edge away whose line to the enemy crosses known debris, if its path is at
        // most this percent longer. rule: §16.5.8
        if (_a.LeaveBehindDebrisPercent > 0 && _ctx != null && e is Tile plainEdge && _ctx.KnownClear(plainEdge, em))
        {
            var d = _ctx.NearestEdge(u.Id, t => Dirs.Dot2(t - u.Anchor, toEnemy) <= 0 && !_ctx.KnownClear(t, em));
            if (d is Tile de)
            {
                long a = _ctx.PathTicks(u.Id, plainEdge), b = _ctx.PathTicks(u.Id, de);
                if (a >= 0 && b >= 0 && b * 100 <= a * (100 + _a.LeaveBehindDebrisPercent)) e = de;
            }
        }
        if (e is Tile et) { ids.Add(u.Id); edges.Add(et); moved.Add(u); }
        else plain.Add(u);
    }

    /// <summary>
    /// A ship whose guns are all shot away leaves on its own, away from the enemy, if its engines and hyperdrive still work (Admiral on QA-155); not
    /// the side's only interdictor, not a carrier with squadrons out. One that cannot jump steps out of every seen enemy's reach. rule: §16.4.7
    /// </summary>
    private void GunlessOut(SideView view, List<UnitView> caps, List<UnitView> known, List<MarkerView> fresh, IOrderSink orders, int tick)
    {
        List<UnitView>? go = null;
        foreach (var u in caps)
        {
            var c = C(u.ClassName);
            if (!ShotOut(u) || !EnginesTurn(u) || u.Order == OrderKind.Retreat || !Free(u, tick)) continue;
            if (!CanJump(u)) { StandOff(view, u, known, orders, tick); continue; }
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

    /// <summary>A gunless ship that can move but not jump steps to the nearest open tile outside every seen enemy's reach. rule: §16.4.7</summary>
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

    /// <summary>A fragile hull: its class hull + shield under FragileBackPercent of the mean over the side's capital ship classes (fixed at the
    /// first call). rule: §16.5.9 (report 23)</summary>
    private bool Fragile(UnitView u)
    {
        if (_fragileMean < 0) _fragileMean = _ownHs.Count == 0 ? 0 : _ownHs.Values.Sum() / _ownHs.Count;
        var k = C(u.ClassName);
        return (k.HullMilli + k.ShieldPoolMilli) * 100 < _a.FragileBackPercent * _fragileMean;
    }
    private long _fragileMean = -1;
    private readonly Dictionary<int, long> _ownHs = new(); // own capital ship -> its class hull + shield (lookup only)

    /// <summary>An unarmed hull: born with no weapon at all (troop and cargo ships). rule: §16.4.12</summary>
    private bool Unarmed(UnitView u) => !C(u.ClassName).HasWeapon;

    /// <summary>Born with guns, all of them shot away. rule: §16.4.7</summary>
    private bool ShotOut(UnitView u) => C(u.ClassName).HasWeapon && u.Hits is { Count: > 1 } h && h[1] >= 4;

    /// <summary>A ship with guns that still work.</summary>
    private bool Armed(UnitView u) => C(u.ClassName).HasWeapon && !ShotOut(u);

    private bool CanJump(UnitView u)
    {
        var c = C(u.ClassName);
        return c.Hyperdrive > 0 && (u.Hits is not { Count: > 4 } h || h[4] < Math.Max(1, c.HyperdriveComponents));
    }

    /// <summary>
    /// Unarmed hulls stand two hexes behind the line's centre, away from the seen enemies' middle, on open tiles outside every seen enemy's reach
    /// where the field allows (else the farthest from reach), one hull a tile. rule: §16.4.12 (Admiral, Step 6.2)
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
            if (u.Tiles.Count != 1 || u.Order == OrderKind.Retreat || !Free(u, tick)) continue;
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
}
