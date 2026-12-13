using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;

namespace Praedra.Core.TacticalBattle;

// Planning, sight, the combat beat, retreat, the closing field, flagships and the end. rule: m7-battle-tactical §6, §8, §10, §11, §12, §14, §17
public sealed partial class TacticalBattle
{
    // ================================================================== planning on beats. rule: m7-battle-tactical §11 (Attack), §12, §14.3

    private void PlanBeat()
    {
        foreach (var u in TurnOrder()) // neither side plans or claims first by id (AlternateSideOrder). rule: m7-battle-tactical §Tick order
        {
            if (!u.OnField || u.Countdown >= 0) continue;
            if (u.C.IsSquadron) { PlanSquadron(u); continue; }
            switch (u.Kind)
            {
                case OrderKind.Attack:
                    if (u.SelfDefence && (SelfDefenceEnds(u) || AtLeash(u) && StopAtLeash(u))) break;
                    PlanAttackBeat(u); break;
                case OrderKind.HoldBeam: PlanAttackBeat(u); break; // closes like an attack, to beam reach. rule: m7-battle-tactical §15.2
                case OrderKind.Move when u.Auto && u.Beh == Behaviour.Defensive: SelfDefend(u); break; // going back to its post
                case OrderKind.Retreat:
                    if (!u.Moving && !AtExit(u)) PlanRetreat(u, false);
                    break;
                case OrderKind.None: Behave(u); break;
            }
        }
    }

    /// <summary>What a unit does with no order. rule: m7-battle-tactical §12</summary>
    private void Behave(U u)
    {
        switch (u.Beh)
        {
            case Behaviour.Aggressive:
                {
                    if (!u.C.HasWeapon) return;
                    // nearest seen enemy capital ship (ties lowest id), else the nearest last-seen marker
                    U? best = null; long bd = long.MaxValue;
                    foreach (var e in _u)
                    {
                        if (e.S == u.S || !e.OnField || e.C.IsSquadron || !_seen[u.S][e.Id]) continue;
                        long d = Field.Dist2(u.Anchor, e.Anchor);
                        if (d < bd) { bd = d; best = e; }
                    }
                    if (best == null)
                        foreach (var m in _markers[u.S].Values)
                        {
                            long d = Field.Dist2(u.Anchor, m.Anchor);
                            if (d < bd) { bd = d; best = _u[m.Id]; }
                        }
                    if (best == null) return;
                    ClearOrder(u);
                    u.Kind = OrderKind.Attack; u.Target = best.Id; u.Auto = true;
                    PlanAttackBeat(u);
                    return;
                }
            case Behaviour.Defensive:
                {
                    if (SelfDefend(u)) return;
                    if (u.Moving) return;
                    // turn so the nearest seen enemy capital ship falls in the strongest side against it
                    U? best = null; long bd = long.MaxValue;
                    foreach (var e in _u)
                    {
                        if (e.S == u.S || !e.OnField || e.C.IsSquadron || !_seen[u.S][e.Id]) continue;
                        long d = Field.Dist2(u.Anchor, e.Anchor);
                        if (d < bd) { bd = d; best = e; }
                    }
                    u.FinalFacing = best == null || !CanTurn(u) ? -1 : FacingFor(StrongestArc(u, best), u.Anchor, AimTile(u.Anchor, best), u.Facing);
                    return;
                }
            default:
                u.FinalFacing = -1;
                return;
        }
    }

    /// <summary>
    /// Self-defence (Admiral 2026-12-13, the screen lead's one-order First battle: Defensive Mandates stood still while an out-ranging Grudge
    /// dealt 1,420 and took 13): a Defensive ship hit within SelfDefenceQuietTicks by an enemy capital ship it sees (firing reveals it) that no
    /// side of it can reach from where it stands closes on it as an Attack until one side can reply, then holds (the Attack's own rule). It never
    /// chases: the defence ends when the assailant is out of sight, gone, or has not hit it for SelfDefenceQuietTicks, and the ship then goes
    /// back to where it stood, facing as it faced. A ship that cannot move or has no weapon does nothing. Returns true when it acted.
    /// rule: m7-battle-tactical §12
    /// </summary>
    private bool SelfDefend(U u)
    {
        if (!_p.SelfDefence || u.C.IsSquadron || !u.C.HasWeapon) return false;
        if (!_p.SelfDefenceOnOwnGround && _setup.Owner is Side ow && Si(ow) == u.S) return false; // measured lever: the home side keeps its posts
        bool hit = UnderFire(u);
        if (u.OrderedUnderFire) { if (hit) return false; u.OrderedUnderFire = false; } // its own order holds until it is quiet again
        if (hit && _u[u.Assailant] is var a && a.OnField && _seen[u.S][a.Id] && SublightNow(u) > 0 && !CanReply(u, a) && !AtLeash(u))
        {
            // the leash's centre is where the defence began; hit again on its way back, it keeps that centre
            if (!u.HasPost) { if (!(u.Auto && u.Kind == OrderKind.Move)) u.DefenceFrom = u.Anchor; u.HasPost = true; u.Post = u.Kind == OrderKind.Move && u.Waypoints.Count > 0 ? u.Waypoints[^1] : u.Anchor; u.PostFacing = u.Kind == OrderKind.Move ? u.FinalFacing : u.Facing; }
            ClearOrder(u);
            u.Kind = OrderKind.Attack; u.Target = a.Id; u.Auto = true; u.SelfDefence = true;
            PlanAttackBeat(u);
            return true;
        }
        if (u.Kind == OrderKind.None && u.HasPost && !hit && !u.Moving)
        {
            // quiet again: back to its post
            u.HasPost = false;
            if (u.Anchor == u.Post) { u.FinalFacing = u.PostFacing >= 0 && CanTurn(u) ? u.PostFacing : -1; return u.FinalFacing >= 0; }
            u.Kind = OrderKind.Move; u.Auto = true; u.Waypoints = new List<Tile> { u.Post };
            u.FinalFacing = u.PostFacing >= 0 && CanTurn(u) ? u.PostFacing : -1;
            return true;
        }
        return false;
    }

    /// <summary>A ship on self-defence has gone SelfDefenceLeashSteps from where its defence began. rule: m7-battle-tactical §12</summary>
    private bool AtLeash(U u) => _p.SelfDefenceLeashSteps > 0 && u.HasPost && Field.Steps(u.Anchor, u.DefenceFrom) >= _p.SelfDefenceLeashSteps;

    /// <summary>At the leash it stops (the post is kept) and waits for quiet. rule: m7-battle-tactical §12</summary>
    private bool StopAtLeash(U u)
    {
        bool post = u.HasPost; var at = u.Post; int pf = u.PostFacing; var from = u.DefenceFrom;
        ClearOrder(u);
        u.HasPost = post; u.Post = at; u.PostFacing = pf; u.DefenceFrom = from;
        return true;
    }

    /// <summary>An enemy capital ship it saw has hit it within SelfDefenceQuietTicks. rule: m7-battle-tactical §12</summary>
    private bool UnderFire(U u) => u.Assailant >= 0 && Tick - u.AssailedTick < _p.SelfDefenceQuietTicks;

    /// <summary>The self-defence Attack is over: the assailant is gone or unseen (no chase), or it has not hit us for SelfDefenceQuietTicks. The
    /// ship stops (its post is kept; Behave takes it back once quiet). rule: m7-battle-tactical §12</summary>
    private bool SelfDefenceEnds(U u)
    {
        var t = _u[u.Target];
        if (t.OnField && _seen[u.S][t.Id] && Tick - u.AssailedTick < _p.SelfDefenceQuietTicks) return false;
        bool post = u.HasPost; var at = u.Post; int pf = u.PostFacing;
        ClearOrder(u);
        u.HasPost = post; u.Post = at; u.PostFacing = pf;
        return true;
    }

    /// <summary>Some side of u reaches a from where u stands (the Attack's in-position test, without moving). rule: m7-battle-tactical §12</summary>
    private bool CanReply(U u, U a)
    {
        var arc = StrongestArc(u, a);
        return PlanPair(u, u.Anchor, a, arc) is (Tile pf, Tile pt) && Field.Within(pf, pt, ReachFor(u, a, arc));
    }

    /// <summary>
    /// Attack: go to the nearest tile (path cost) from which the strongest side reaches the target at its best range with a clear line (as the side
    /// knows the debris), then turn that side to it; plan again when the target moved out of reach or sight; chase the last-seen tile; TargetLost
    /// when the target is not there. rule: m7-battle-tactical §11 (Attack)
    /// </summary>
    private void PlanAttackBeat(U u)
    {
        var t = _u[u.Target];
        // destroyed or gone where the side saw it: the order ends; gone unseen, the side still chases its marker until reached or stale (no fog leak,
        // Dev lead on #581). rule: m7-battle-tactical §11 (Attack), §6.5
        if (!t.OnField && !_markers[u.S].ContainsKey(t.Id))
        {
            if (u.Chase && !u.Auto) Emit(new TargetLost(Tick, u.Id), MaskOf(u.S)); // its marker went stale or was found empty
            ClearOrder(u); return;
        }
        if (_seen[u.S][t.Id])
        {
            u.Chase = false;
            if (u.Stepping) return; // never re-plan in the middle of a step; the next beat looks again
            var arc = StrongestArc(u, t);
            int reach = ReachFor(u, t, arc);
            var end = u.PathIdx < u.Path.Count ? u.Path[^1] : u.Anchor;
            var aim = AimTile(end, t);
            bool ok = PlanPair(u, end, t, arc) is (Tile pf, Tile pt) && Field.Within(pf, pt, reach); // nearest tiles both ways (QA-151)
            if (ok && u.PathIdx >= u.Path.Count)
            {
                // in position: keep the strongest side turned to the target
                u.Path.Clear(); u.PathIdx = 0;
                u.FinalFacing = CanTurn(u) ? FacingFor(arc, end, aim, u.Facing) : -1;
                return;
            }
            if (ok && u.HasPlanAim) return; // the plan still holds
            AttackPlan(u, false);
            return;
        }
        if (_markers[u.S].TryGetValue(t.Id, out var m))
        {
            if (u.PathIdx < u.Path.Count || u.Stepping || u.Turning) return;
            if (u.Anchor == m.Anchor || (u.Chase && u.PlanAim == m.Anchor))
            {
                if (!u.Auto) Emit(new TargetLost(Tick, u.Id), MaskOf(u.S));
                ClearOrder(u);
                return;
            }
            u.FinalFacing = -1;
            SetPath(u, FindPath(u, x => x == m.Anchor, m.Anchor, false) ?? Nearest(u, m.Anchor, false));
            u.PlanAim = m.Anchor; u.HasPlanAim = true; u.Chase = true;
            if (u.Path.Count == 0) { if (!u.Auto) Emit(new TargetLost(Tick, u.Id), MaskOf(u.S)); ClearOrder(u); }
            return;
        }
        if (!u.Auto) Emit(new TargetLost(Tick, u.Id), MaskOf(u.S));
        ClearOrder(u);
    }

    /// <summary>Plans the way to a firing position on the attack target (Dijkstra by path cost; nearest tile to it when none is reachable).</summary>
    private void AttackPlan(U u, bool blockAll)
    {
        var t = _u[u.Target];
        if (!t.OnField) return;
        var arc = StrongestArc(u, t);
        int reach = ReachFor(u, t, arc);
        // own firing position: no two capital ships of a side plan the same tile, and none plans a tile where a ship of its side is parked;
        // the nearest free tile on the reach ring by path cost wins (earlier ids plan first). rule: m7-battle-tactical §11 (Attack, spread)
        u.HasClaim = false;
        HashSet<Tile>? taken = null;
        if (!u.C.IsSquadron && _p.AttackSpread)
            foreach (var o in _u)
            {
                if (o == u || o.S != u.S || !o.OnField || o.C.IsSquadron) continue;
                if (o.HasClaim) (taken ??= new()).Add(o.Claim);
                if (!o.Moving && o.PathIdx >= o.Path.Count) foreach (var x in o.Tiles) (taken ??= new()).Add(x);
            }
        // nearest tiles both ways (QA-151)
        bool InReach(Tile p) => PlanPair(u, p, t, arc) is (Tile f, Tile a) && Field.Within(f, a, reach);
        bool Goal(Tile p) => (taken == null || !taken.Contains(p)) && InReach(p);
        var direct = Goal(u.Anchor) ? new List<Tile>() : FindPath(u, Goal, null, blockAll);
        var path = direct ?? Nearest(u, t.Anchor, blockAll);
        if (direct is { Count: > 0 } && _p.ArriveTurned && CanTurn(u))
        {
            // arrive turned (round 2c): the last step runs along the reach ring, from a tile outside reach, in the facing that shows the strongest
            // side to the target, so the ship turns before it enters reach. rule: m7-battle-tactical §11 (Attack, arrive turned)
            var turned = TurnedPath(u, Goal, g => FacingFor(arc, g, AimTile(g, t), u.Facing), InReach, blockAll);
            if (turned != null && PathCost(u, turned) <= PathCost(u, direct) + (long)_p.ArriveTurnedDetourSteps * _p.StepOrtho) path = turned;
        }
        SetPath(u, path);
        if (direct == null) BackPlan(u, Goal, null); // no forward way to a firing tile: one that may back astern. rule: m7-battle-tactical §7.8
        u.PlanAim = t.Anchor; u.HasPlanAim = true;
        var end = u.Path.Count > 0 ? u.Path[^1] : u.Anchor;
        // only a real firing tile is claimed: the nearest-tile fallback (no way into reach) claims nothing (Ponytail on #578)
        if (!u.C.IsSquadron && _p.AttackSpread && direct != null) { u.Claim = end; u.HasClaim = true; }
        u.FinalFacing = CanTurn(u) ? FacingFor(arc, end, AimTile(end, t), u.Facing) : -1;
    }

    /// <summary>How close an Attack plan goes: the best range; a Hold beam order goes to beam reach. rule: m7-battle-tactical §11 (Attack), §15.2</summary>
    private int ReachFor(U u, U t, Arc arc) => u.Kind == OrderKind.HoldBeam ? u.C.HoldBeamReach : BestRange(u, t, arc);

    /// <summary>The unit's guns favour its ordered target: an Attack's, or the ship its Hold beam is ordered onto. rule: m7-battle-tactical §10.5, §15.2</summary>
    private static bool HasOrderedTarget(U u) => u.Kind is OrderKind.Attack or OrderKind.HoldBeam;

    /// <summary>
    /// The facing that shows <paramref name="arc"/> to the aim tile most squarely (fore: largest dot product; aft: smallest; starboard: largest
    /// cross term; port: smallest); ties the fewer 60 degree turns from <paramref name="current"/>, then the lower index. With 6 facings a side
    /// can only be 30 degrees off square, so both candidates keep the aim inside the quarter. rule: m7-battle-tactical §8.1
    /// </summary>
    private static int FacingFor(Arc arc, Tile from, Tile aim, int current)
    {
        var d = aim - from;
        if (d == default) return current;
        int best = current; long bv = long.MinValue; int bt = int.MaxValue;
        for (int f = 0; f < Dirs.Count; f++)
        {
            var fv = new Tile(Dirs.Dq[f], Dirs.Dr[f]);
            long v = arc switch
            {
                Arc.Fore => Dirs.Dot2(fv, d),
                Arc.Aft => -Dirs.Dot2(fv, d),
                Arc.Starboard => Dirs.Cross(fv, d),
                _ => -Dirs.Cross(fv, d),
            };
            int turns = Dirs.TurnsBetween(current, f);
            if (v > bv || (v == bv && turns < bt)) { best = f; bv = v; bt = turns; }
        }
        return best;
    }

    private static readonly Arc[] TieOrder = { Arc.Fore, Arc.Port, Arc.Starboard, Arc.Aft };

    /// <summary>The side with the highest dps against the target, range ignored (shield as if down when nothing can hurt it now); ties fore, port, starboard, aft. rule: m7-battle-tactical §11 (Attack), §8.2</summary>
    private Arc StrongestArc(U u, U t)
    {
        bool up = t.Shield > 0;
        Arc best = Arc.Fore; long bv = -1;
        foreach (var a in TieOrder)
        {
            long v = _m.ArcDps(u.C, u.Hits[1], a, t.C, up);
            if (v > bv) { bv = v; best = a; }
        }
        if (bv > 0 || !up) return best;
        bv = -1;
        foreach (var a in TieOrder)
        {
            long v = _m.ArcDps(u.C, u.Hits[1], a, t.C, false);
            if (v > bv) { bv = v; best = a; }
        }
        return best;
    }

    /// <summary>
    /// Best range: the largest reach R such that this side's batteries with reach &gt;= R hold at least ReachDpsShare of the side's dps against the
    /// target (shield as if down when none can hurt it now). rule: m7-battle-tactical §11 (Attack; today's reach rule)
    /// </summary>
    private int BestRange(U u, U t, Arc arc)
    {
        bool up = t.Shield > 0;
        var per = _m.PerBattery(u.C, t.C, up);
        long total = 0;
        for (int i = 0; i < per.Length; i++) if (u.C.Batteries[i].Arc == arc) total += TacticalMath.GunsActive(u.C.Batteries[i], u.Hits[1]) * per[i];
        if (total <= 0 && up) { per = _m.PerBattery(u.C, t.C, false); for (int i = 0; i < per.Length; i++) if (u.C.Batteries[i].Arc == arc) total += TacticalMath.GunsActive(u.C.Batteries[i], u.Hits[1]) * per[i]; }
        if (total <= 0) return Math.Max(1, u.C.LongestReach);
        int best = 1;
        foreach (int r in u.C.Batteries.Where(b => b.Arc == arc).Select(b => b.Reach).Distinct().OrderByDescending(x => x))
        {
            long acc = 0;
            for (int i = 0; i < per.Length; i++)
            {
                var b = u.C.Batteries[i];
                if (b.Arc == arc && b.Reach >= r) acc += TacticalMath.GunsActive(b, u.Hits[1]) * per[i];
            }
            if (acc * 100 >= (long)_p.ReachDpsSharePercent * total) { best = r; break; }
        }
        return best;
    }

    /// <summary>The target's tile nearest the given tile (smallest dx² + dy², ties tile order). rule: m7-battle-tactical §10.3</summary>
    private static Tile AimTile(Tile from, U t)
    {
        Tile best = t.Anchor; long bd = long.MaxValue;
        foreach (var x in t.Tiles.OrderBy(Field.Order))
        {
            long d = Field.Dist2(from, x);
            if (d < bd) { bd = d; best = x; }
        }
        return best;
    }

    /// <summary>
    /// The nearest pair of tiles between two footprints (smallest dx² + dy²) among the pairs that pass <paramref name="clear"/>; the same pair
    /// whichever footprint comes first (ties: the lower unit id's tile in tile order, then the other's). Every distance between two units is
    /// measured on this pair, and a firing side is taken from its bearing, so a ship of several tiles reaches, sees and is reached the same
    /// way in both directions (QA-151). Null when no pair passes. rule: m7-battle-tactical §4.5
    /// </summary>
    private static (Tile From, Tile To)? NearPair(IReadOnlyList<Tile> a, int aId, IReadOnlyList<Tile> b, int bId, Func<Tile, Tile, bool>? clear)
    {
        (Tile, Tile)? best = null; long bd = long.MaxValue; (long, long) bk = default;
        foreach (var x in a)
            foreach (var y in b)
            {
                long d = Field.Dist2(x, y);
                if (d > bd) continue;
                // the tie key in a fixed order of the two units, so A to B and B to A pick the same pair
                var (lo, hi) = aId <= bId ? (x, y) : (y, x);
                var k = (Field.Order(lo), Field.Order(hi));
                if (d == bd && k.CompareTo(bk) >= 0) continue;
                if (clear != null && !clear(x, y)) continue;
                best = (x, y); bd = d; bk = k;
            }
        return best;
    }

    /// <summary>The planning pair for unit u standing on anchor p (facing as it will turn there to show <paramref name="arc"/>) against t, on the
    /// debris side s knows. rule: m7-battle-tactical §4.5, §11 (Attack)</summary>
    private (Tile From, Tile To)? PlanPair(U u, Tile p, U t, Arc arc)
    {
        IReadOnlyList<Tile> foot = new[] { p };
        if (u.C.Footprint != Footprint.Single)
        {
            int f = CanTurn(u) ? FacingFor(arc, p, AimTile(p, t), u.Facing) : u.Facing;
            foot = p == u.Anchor && f == u.Facing ? u.Tiles : Foot(u.C, p, f);
        }
        return NearPair(foot, u.Id, t.Tiles, t.Id, (x, y) => KnownClear(u.S, x, y));
    }

    /// <summary>A clear line as side s knows the debris (for planning: no peeking at unknown debris).</summary>
    private bool KnownClear(int s, Tile a, Tile b)
    {
        if (!_field.In(a) || !_field.In(b)) return false;
        long key = ((long)_field.Idx(a) << 32) | (uint)_field.Idx(b);
        var cache = _knownLines[s];
        if (cache.TryGetValue(key, out var v)) return v;
        var k = _knownDebris[s];
        v = _field.ClearBy(a, b, x => _field.In(x) && k[_field.Idx(x)]);
        cache[key] = v;
        return v;
    }

    // per side: lines as the side knows the debris; emptied whenever the side learns a debris tile. Lookup only, never iterated.
    private readonly Dictionary<long, bool>[] _knownLines = { new(), new() };

    // ================================================================== sight. rule: m7-battle-tactical §6

    private int SightOn(U viewer, U target)
    {
        int r = viewer.C.Sight;
        // passive and quiet for QuietTicks: seen only within max(1, sight - StealthTiles). rule: m7-battle-tactical §6.3
        if (target.Beh == Behaviour.Passive && Tick - target.LastShot >= _p.QuietTicks) r = Math.Max(1, r - _p.StealthTiles);
        return r;
    }

    /// <summary>Sight between footprints: any own tile to any of the target's tiles, adjacent or within sight with a clear line (the nearest such
    /// pair decides; QA-151). rule: m7-battle-tactical §4.5, §6.4</summary>
    private bool Sees(U v, U e)
    {
        int r = SightOn(v, e);
        foreach (var o in v.Tiles)
            foreach (var t in e.Tiles)
            {
                // adjacent is always seen. rule: m7-battle-tactical §6.4
                if (Field.Steps(t, o) <= 1) return true;
                if (Field.Within(o, t, r) && _field.Clear(o, t)) return true;
            }
        return false;
    }

    private void UpdateSight()
    {
        for (int s = 0; s < 2; s++)
        {
            bool learned = false;
            // debris knowledge: within sight radius with a clear line (the debris tile does not block its own line). rule: m7-battle-tactical §6.6
            foreach (var v in _u)
            {
                if (v.S != s || !v.OnField || (v.SightAnchor == v.Anchor && v.SightFacing == v.Facing)) continue;
                v.SightAnchor = v.Anchor; v.SightFacing = v.Facing;
                foreach (var d in _field.DebrisTiles)
                {
                    int i = _field.Idx(d);
                    if (_knownDebris[s][i]) continue;
                    foreach (var o in v.Tiles)
                        if (Field.Within(o, d, v.C.Sight) && _field.Clear(o, d)) { _knownDebris[s][i] = true; learned = true; break; } // from every own tile (QA-151)
                }
            }
            if (learned) _knownLines[s].Clear();
            if (learned)
                foreach (var v in _u)
                    if (v.S == s && v.OnField && v.PathIdx < v.Path.Count)
                        for (int k = v.PathIdx; k < v.Path.Count; k++)
                            if (_knownDebris[s][_field.Idx(v.Path[k])]) { v.NeedReplan = true; break; }

            foreach (var e in _u)
            {
                if (e.S == s || !e.OnField) continue;
                bool now = _hidingEnded; // after hiding ends everyone on the field is seen. rule: m7-battle-tactical §17.2a
                if (!now) foreach (var v in _u) if (v.S == s && v.OnField && Sees(v, e)) { now = true; break; }
                if (!now && Tick <= e.RevealUntil) now = true; // a unit that fired is seen by the side it fired at, on its tile, for a while. rule: m7-battle-tactical §6.7
                bool was = _seen[s][e.Id];
                if (now) _lastSeen[s][e.Id] = (e.Anchor, e.Facing, e.Hull, e.Shield, Tick);
                if (now == was) continue;
                _seen[s][e.Id] = now;
                if (now)
                {
                    _everSeen[s][e.Id] = true;
                    _markers[s].Remove(e.Id);
                    if (_firstSight < 0) _firstSight = Tick;
                    if (Tick < _clockFrom[s]) _clockFrom[s] = Tick; // the quiet clock starts at the side's first sighting. rule: m7-battle-tactical §17.2
                    Emit(new EnemySighted(Tick, e.Id), MaskOf(s));
                }
                else
                {
                    if (_p.LastSeenMarkers) _markers[s][e.Id] = LastSeenMarker(s, e);
                    Emit(new EnemyLost(Tick, e.Id), MaskOf(s));
                }
            }
            // a marker goes when a unit of the side comes onto or next to its tile and the unit is not there (draft 2 said "sees the tile empty":
            // that removed every marker the tick it was made, since a ship leaving sight leaves from a tile still in sight). rule: m7-battle-tactical §6.5
            if (_markers[s].Count > 0)
            {
                List<int>? drop = null;
                foreach (var m in _markers[s].Values)
                {
                    if (_seen[s][m.Id]) { (drop ??= new()).Add(m.Id); continue; }
                    foreach (var v in _u)
                        if (v.S == s && v.OnField && Field.Steps(v.Anchor, m.Anchor) <= 1) { (drop ??= new()).Add(m.Id); break; }
                }
                if (drop != null) foreach (int id in drop) _markers[s].Remove(id);
            }
        }
    }

    // per side, per unit: where and how it was the last tick the side saw it
    private (Tile Anchor, int Facing, long Hull, long Shield, int Tick)[][] _lastSeen = { Array.Empty<(Tile, int, long, long, int)>(), Array.Empty<(Tile, int, long, long, int)>() };

    private MarkerView LastSeenMarker(int s, U u)
    {
        var l = _lastSeen[s][u.Id];
        return new(u.Id, u.C.Name, SideOf(u.S), l.Anchor, l.Facing, Foot(u.C, l.Anchor, l.Facing), l.Tick, l.Hull, u.HullMax, l.Shield, ShieldMaxOf(u));
    }

    private MarkerView Marker(U u, int tick) => new(u.Id, u.C.Name, SideOf(u.S), u.Anchor, u.Facing, u.Tiles.ToList(), tick, u.Hull, u.HullMax, u.Shield, ShieldMaxOf(u));

    // ================================================================== the combat beat. rule: m7-battle-tactical §10

    /// <summary>
    /// The arc that engages a target at offset d (true geometry, integers): fore a &gt; |b|, aft -a &gt; |b|, starboard b &gt; |a|, port -b &gt; |a|;
    /// on a boundary (or the same tile) the side with the higher dps against it, ties fore, port, starboard, aft. rule: m7-battle-tactical §8.1 to §8.3
    /// </summary>
    private Arc ArcOf(U u, Tile from, Tile aim, U t)
    {
        // hexes: dot = a2 / 2, cross = √3 / 2 x c, so |dot| against |cross| compares a2² with 3 c² (never equal unless both are 0)
        var fv = new Tile(Dirs.Dq[u.Facing], Dirs.Dr[u.Facing]);
        var dv = aim - from;
        if (Dirs.SideOf(u.Facing, dv) is Arc side) return side;
        long a = Dirs.Dot2(fv, dv), b = Dirs.Cross(fv, dv);
        long dx = dv.X, dy = dv.Y;
        bool up = t.Shield > 0;
        Arc best = Arc.Fore; long bv = -1;
        foreach (var arc in TieOrder)
        {
            if (dx != 0 || dy != 0)
            {
                bool ok = arc switch { Arc.Fore => a > 0, Arc.Aft => a < 0, Arc.Starboard => b > 0, _ => b < 0 };
                if (!ok) continue;
            }
            long v = _m.ArcDps(u.C, u.Hits[1], arc, t.C, up);
            if (v > bv) { bv = v; best = arc; }
        }
        return best;
    }

    /// <summary>This arc's laser dps (milli) against t, lasers that reach the aim tile only. rule: m7-battle-tactical §10.5 (LasersPreferSquadrons)</summary>
    private long LaserDpsAt(U u, Arc arc, U t, Tile from, Tile aim)
    {
        var per = _m.PerBattery(u.C, t.C, t.Shield > 0);
        long sum = 0;
        for (int i = 0; i < per.Length; i++)
        {
            var b = u.C.Batteries[i];
            if (b.Arc != arc || b.Weapon != WeaponKind.LaserCannon || per[i] <= 0 || !Field.Within(from, aim, b.Reach)) continue;
            sum += TacticalMath.GunsActive(b, u.Hits[1]) * per[i];
        }
        return sum;
    }

    /// <summary>This arc's dps (milli, hit chance in, no hull ratio) against t counting only batteries that reach the aim tile.</summary>
    private long ArcDpsAt(U u, Arc arc, U t, Tile from, Tile aim)
    {
        var per = _m.PerBattery(u.C, t.C, t.Shield > 0);
        long sum = 0;
        for (int i = 0; i < per.Length; i++)
        {
            var b = u.C.Batteries[i];
            if (b.Arc != arc || per[i] <= 0 || !Field.Within(from, aim, b.Reach)) continue;
            sum += TacticalMath.GunsActive(b, u.Hits[1]) * per[i];
        }
        return sum;
    }

    private Fighting Fight(U u) => new(u.C, u.HullRatio, u.Shield, u.Hits[1]);

    private void CombatBeat(int beat)
    {
        // threat[u]: cost-weighted mean over the other side's live units of facingDps(u, them). rule: m4-battle-new §7 (today), m7-battle-tactical §10.5
        var threat = new long[_u.Count];
        for (int s = 0; s < 2; s++)
        {
            var them = _u.Where(x => x.S != s && x.OnField).ToList();
            long w = them.Sum(x => (long)x.C.Cost);
            if (w <= 0) continue;
            // group the other side by class and shield state (today's grouping)
            var groups = new List<(Fighting Rep, long Cost)>();
            foreach (var x in them)
            {
                int g = groups.FindIndex(q => q.Rep.Class.Index == x.C.Index && q.Rep.ShieldUp == (x.Shield > 0));
                if (g < 0) groups.Add((Fight(x), x.C.Cost)); else groups[g] = (groups[g].Rep, groups[g].Cost + x.C.Cost);
            }
            foreach (var u in _u)
            {
                if (u.S != s || !u.OnField) continue;
                var me = Fight(u);
                long d = 0;
                foreach (var (rep, cost) in groups) d += cost * _m.FacingDps(me, rep);
                threat[u.Id] = d / w;
            }
        }

        // 10.4 to 10.8: target choice per arc, then fire; units in id order, batteries in file order
        var chosen = new int[4];
        var aims = new Tile[4];
        var froms = new Tile[4];
        // LasersPreferSquadrons: per side, the lasers' own pick, and the best squadron kept aside for the other guns
        var lPick = new int[4]; var lAims = new Tile[4]; var lFroms = new Tile[4]; var lKey = new (int, long)[4];
        var sqPick = new int[4]; var sqAims = new Tile[4]; var sqFroms = new Tile[4]; var sqScore = new long[4];
        bool lps = _p.LasersPreferSquadrons;
        foreach (var u in _u)
        {
            if (!u.OnField) continue;
            if (u.C.IsSquadron) { SquadronFire(u, beat, threat); continue; } // rule: m7-battle-tactical §10.7
            if (u.C.Batteries.Count == 0) continue;
            int s = u.S;
            for (int a = 0; a < 4; a++) { chosen[a] = -1; lPick[a] = -1; sqPick[a] = -1; sqScore[a] = -1; }
            bool passive = u.Beh == Behaviour.Passive;
            int ordered = HasOrderedTarget(u) ? u.Target : -1;
            var bestScore = new long[] { -1, -1, -1, -1 };
            var cand = new bool[4]; // arc has the commit target among candidates
            // candidates: seen enemies on the field, in this arc, within reach of a battery of the arc that can hurt them now, clear line
            foreach (var e in _u)
            {
                if (e.S == s || !e.OnField || !_seen[s][e.Id]) continue;
                // the nearest pair of tiles with a clear line: distance, line and firing side all come from it (QA-151). rule: m7-battle-tactical §4.5, §10.3
                var pair = NearPair(u.Tiles, u.Id, e.Tiles, e.Id, (x, y) => _p.ShipsBlockFire ? _field.Clear(x, y, z => ShipOn(z, u, e)) : _field.Clear(x, y));
                if (pair is not (Tile from, Tile aim) || !Field.Within(from, aim, LongestArcReach(u))) continue;
                var arc = ArcOf(u, from, aim, e);
                int ai = (int)arc;
                long dps = ArcDpsAt(u, arc, e, from, aim);
                if (dps <= 0) continue;
                // i: the attack target
                if (e.Id == ordered) { chosen[ai] = e.Id; aims[ai] = aim; froms[ai] = from; bestScore[ai] = long.MaxValue; continue; }
                if (passive) continue;
                if (lps && e.C.IsSquadron)
                {
                    // lasers: an enemy squadron in reach first, the one attacking this ship, else the nearest (ties lowest id); the other guns take
                    // a squadron only when no capital ship is in reach of the side. rule: m7-battle-tactical §10.5 (LasersPreferSquadrons)
                    if (LaserDpsAt(u, arc, e, from, aim) > 0)
                    {
                        var key = (e.Kind == OrderKind.Attack && e.Target == u.Id ? 0 : 1, Field.Dist2(from, aim));
                        if (lPick[ai] < 0 || key.CompareTo(lKey[ai]) < 0) { lPick[ai] = e.Id; lAims[ai] = aim; lFroms[ai] = from; lKey[ai] = key; }
                    }
                    long sc = e.Id == u.ArcTarget[ai] && beat - u.ArcBeat[ai] < _p.CommitBeats ? long.MaxValue - 1
                        : threat[e.Id] * Math.Min(1000, dps * _p.ExpectedHorizon * 1000 / Math.Max(1, e.Hull + e.Shield));
                    if (sc > sqScore[ai]) { sqScore[ai] = sc; sqPick[ai] = e.Id; sqAims[ai] = aim; sqFroms[ai] = from; }
                    continue;
                }
                if (bestScore[ai] == long.MaxValue) continue;
                // ii: last beat's target of this arc while committed
                if (e.Id == u.ArcTarget[ai] && beat - u.ArcBeat[ai] < _p.CommitBeats)
                {
                    chosen[ai] = e.Id; aims[ai] = aim; froms[ai] = from; bestScore[ai] = long.MaxValue - 1; cand[ai] = true; continue;
                }
                if (cand[ai]) continue;
                // iii: threat x min(1000, expected x 1000 / (hull + shield))
                long expected = dps * _p.ExpectedHorizon;
                long remaining = Math.Max(1, e.Hull + e.Shield);
                long score = threat[e.Id] * Math.Min(1000, expected * 1000 / remaining);
                if (score > bestScore[ai]) { bestScore[ai] = score; chosen[ai] = e.Id; aims[ai] = aim; froms[ai] = from; }
            }
            if (lps)
                for (int ai = 0; ai < 4; ai++)
                    if (chosen[ai] < 0 && sqPick[ai] >= 0) { chosen[ai] = sqPick[ai]; aims[ai] = sqAims[ai]; froms[ai] = sqFroms[ai]; }
            int strong = -1;
            if (_p.StrongestSideOnly || _p.SecondarySidePercent != 100)
            {
                // the strongest firing side: the highest dps against its own pick (the attack target first). rule: m7-battle-tactical §8.4
                long kv = -1;
                foreach (var arc in TieOrder)
                {
                    int ai = (int)arc;
                    if (chosen[ai] < 0) continue;
                    long v = ArcDpsAt(u, arc, _u[chosen[ai]], froms[ai], aims[ai]);
                    if (chosen[ai] == ordered) v = long.MaxValue;
                    if (v > kv) { kv = v; strong = ai; }
                }
                // the alternative for comparison (g), and SecondarySidePercent 0: only that side fires
                if (_p.StrongestSideOnly || _p.SecondarySidePercent <= 0) for (int ai = 0; ai < 4; ai++) if (ai != strong) chosen[ai] = -1;
            }
            for (int ai = 0; ai < 4; ai++)
            {
                if (chosen[ai] >= 0 && chosen[ai] != u.ArcTarget[ai]) { u.ArcTarget[ai] = chosen[ai]; u.ArcBeat[ai] = beat; }
                if (chosen[ai] < 0) u.ArcTarget[ai] = -1;
            }
            Fire(u, chosen, froms, aims, strong, lps ? lPick : null, lFroms, lAims);
        }

        ApplyDamage(beat);

        // 10.9 cooldowns and shields (docked squadrons too: their shields regenerate as normal, 13.4)
        foreach (var u in _u)
        {
            if (!u.InBattle) continue;
            for (int i = 0; i < u.Cool.Length; i++) u.Cool[i] = Math.Max(0, u.Cool[i] - 1);
            if (beat - u.LastHitBeat < _p.ShieldRegenPause) continue;
            long hr = u.HullRatio, cap = u.C.ShieldPoolMilli * hr / Milli.One;
            if (u.Shield >= cap) continue;
            int gh = Math.Min(u.Hits[0], 4);
            long inc = u.C.RegenMilli * hr / Milli.One * (4 - gh) / 4 * _p.ShieldRegenPercent / 100; // pace lever. rule: m7-battle-tactical §10.9
            u.Shield = Math.Min(cap, u.Shield + Math.Max(0, inc));
        }
    }

    /// <summary>The shooter's tile lies in the target's aft quarter (strictly; a boundary is not aft). rule: m7-battle-tactical §8.1, §10.8 (Step 2b)</summary>
    private static bool OnAft(U t, Tile from)
    {
        var fv = new Tile(Dirs.Dq[t.Facing], Dirs.Dr[t.Facing]);
        var dv = from - t.Anchor;
        long a = Dirs.Dot2(fv, dv), b = Dirs.Cross(fv, dv);
        return a < 0 && a * a > 3 * b * b;
    }

    private static int LongestArcReach(U u)
    {
        int r = 0;
        foreach (var b in u.C.Batteries) r = Math.Max(r, b.Reach);
        return r;
    }

    private bool ShipOn(Tile x, U shooter, U target)
    {
        if (!_field.In(x)) return false;
        int o = _occ[_field.Idx(x)];
        return o != 0 && o - 1 != shooter.Id && o - 1 != target.Id;
    }

    /// <summary>One hit draw per active gun of every battery that fires (deflected or not). rule: m7-battle-tactical §10.8, §Random draws (a)</summary>
    /// <summary>Fires every loaded battery of an arc with a target. <paramref name="strong"/>: the strongest firing side when
    /// SecondarySidePercent is not 100 (the other sides fire at that percent), else -1. rule: m7-battle-tactical §8.4, §10.8</summary>
    private void Fire(U u, int[] chosen, Tile[] froms, Tile[] aims, int strong, int[]? lPick = null, Tile[]? lFroms = null, Tile[]? lAims = null)
    {
        long hr = u.HullRatio;
        for (int bi = 0; bi < u.C.Batteries.Count; bi++)
        {
            var b = u.C.Batteries[bi];
            int ai = (int)b.Arc;
            // lasers take their own pick when they have one (LasersPreferSquadrons). rule: m7-battle-tactical §10.5
            // (an ordered attack target still takes every gun: step i comes first)
            bool own = lPick != null && b.Weapon == WeaponKind.LaserCannon && lPick[ai] >= 0 && !(HasOrderedTarget(u) && chosen[ai] == u.Target);
            int tid = own ? lPick![ai] : chosen[ai];
            if (tid < 0 || u.Cool[bi] > 0) continue;
            var t = _u[tid];
            var (bf, ba) = own ? (lFroms![ai], lAims![ai]) : (froms[ai], aims[ai]);
            int guns = TacticalMath.GunsActive(b, u.Hits[1]);
            if (guns <= 0 || !Field.Within(bf, ba, b.Reach)) continue;
            if (_m.ShotValue(b.Weapon, b.ShotMilli, u.C, t.C, t.Shield > 0) <= 0) continue; // holds fire, cooldown stays 0
            u.Cool[bi] = b.Reload;
            uint thr = _d.Weapon(b.Weapon).Threshold[(int)t.C.Size];
            long dmg = b.ShotMilli * hr / Milli.One;
            // the played-battle scale and the aft lever apply to what gets through, after the deflection test on the full shot. rule: m7-battle-tactical §10.8
            long pct = _p.TacticalDamagePercent;
            if (_p.AftHitDamagePercent != 100 && OnAft(t, u.Anchor)) pct = pct * _p.AftHitDamagePercent / 100;
            if (strong >= 0 && ai != strong) pct = pct * _p.SecondarySidePercent / 100; // round 2c: a secondary firing side. rule: m7-battle-tactical §8.4
            int hits = 0;
            for (int g = 0; g < guns; g++)
                if (_rng.NextUInt() < thr) { hits++; t.Recs.Add(new Rec { A = u, W = b.Weapon, Dmg = dmg, Pct = pct }); }
            u.Shots += guns; u.ShotsHit += hits;
            u.LastShot = Tick;
            if (_p.FiringRevealsTicks > 0) u.RevealUntil = Tick + _p.FiringRevealsTicks; // rule: m7-battle-tactical §6.7
            _lastShot[u.S] = Tick;
            if (_firstShot < 0) _firstShot = Tick;
            if (_setup.KeepEvents)
            {
                int other = 1 - u.S;
                if (_seen[other][u.Id]) Emit(new Salvo(Tick, u.Id, b.Arc, b.Weapon, t.Id, guns, hits), 7);
                else
                {
                    Emit(new Salvo(Tick, u.Id, b.Arc, b.Weapon, t.Id, guns, hits), MaskOf(u.S));
                    Emit(new Salvo(Tick, -1, b.Arc, b.Weapon, t.Id, guns, hits), 1 << other); // an unseen shooter is unknown to the target's side
                }
            }
        }
    }

    /// <summary>Today's damage step in milli: per target in id order deflection, shield, break-through, hull; subsystem rolls; deaths after all records. rule: m7-battle-tactical §10.8</summary>
    private void ApplyDamage(int beat)
    {
        List<(U V, int By)>? died = null;
        foreach (var v in _u)
        {
            if (v.Recs.Count == 0) continue;
            v.LastHitBeat = beat;
            if (!v.C.IsSquadron)
            {
                // who hit it hardest this beat among the enemy capital ships its side sees or that firing reveals (ties lowest id): its
                // self-defence target; an unseen shooter is never one (Ponytail on #609). rule: m7-battle-tactical §12
                U? hardest = null; long most = 0;
                foreach (var r in v.Recs.Where(r => !r.A.C.IsSquadron && r.A.S != v.S && (_seen[v.S][r.A.Id] || r.A.RevealUntil >= Tick)).GroupBy(r => r.A.Id).OrderBy(g => g.Key))
                {
                    long d = r.Sum(x => x.Dmg);
                    if (d > most) { most = d; hardest = r.First().A; }
                }
                if (hardest != null) { v.Assailant = hardest.Id; v.AssailedTick = Tick; }
            }
            long shieldLost = 0, hullLost = 0; int deflected = 0; int by = -1;
            int craftBefore = v.C.IsSquadron ? Craft(v) : 0;
            if (v.C.IsSquadron)
            {
                // a squadron: the fighter multiplier (times the maneuver ratio where the weapon has it), the shield soaks first, no deflection,
                // no subsystems. rule: m7-battle-tactical §10.8 (today's m4-battle-new §8 step 4b, squadron targets)
                foreach (var r in v.Recs)
                {
                    var row = _d.Weapon(r.W);
                    long dmg = r.Dmg * row.VsFighter / Milli.One;
                    if (row.FighterUsesManeuverRatio) dmg = dmg * TacticalMath.ManeuverRatio(r.A.C, v.C) / Milli.One;
                    dmg = dmg * r.Pct / 100;
                    if (dmg <= 0) continue;
                    long all = dmg; // for the result's split by who hit whom (balance tables only)
                    if (v.Shield > 0) { long take = Math.Min(v.Shield, dmg); v.Shield -= take; shieldLost += take; r.A.DealtShield += take; v.TakenShield += take; dmg -= take; }
                    if (dmg > 0)
                    {
                        if (by < 0 && v.Hull - hullLost > 0 && v.Hull - hullLost - dmg <= 0) by = r.A.Id;
                        hullLost += dmg; r.A.DealtHull += dmg; v.TakenHull += dmg;
                    }
                    r.A.DealtToSquadrons += all;
                    if (!r.A.C.IsSquadron) v.TakenFromShips += all;
                }
                v.Recs.Clear();
            }
            foreach (var r in v.Recs)
            {
                var row = _d.Weapon(r.W);
                long h = 0;
                if (v.Shield > 0)
                {
                    bool laserBlocked = r.W == WeaponKind.LaserCannon && !_p.LaserPenetratesShield;
                    long x = r.Dmg * row.VsShield / Milli.One;
                    if (laserBlocked || x <= v.C.DeflectionMilli) { deflected++; r.A.Deflected++; continue; }
                    x = x * r.Pct / 100; // scaled after deflection (TacticalDamagePercent, AftHitDamagePercent). rule: m7-battle-tactical §10.8
                    if (x <= v.Shield) { v.Shield -= x; shieldLost += x; r.A.DealtShield += x; v.TakenShield += x; }
                    else
                    {
                        // the share of the shot that continues to the hull: (x - shield) / x
                        h = r.Dmg * row.VsHull / Milli.One * r.Pct / 100 * (x - v.Shield) / x;
                        shieldLost += v.Shield; r.A.DealtShield += v.Shield; v.TakenShield += v.Shield; v.Shield = 0;
                    }
                }
                else h = r.Dmg * row.VsHull / Milli.One * r.Pct / 100;
                if (h > 0)
                {
                    if (by < 0 && v.Hull - hullLost > 0 && v.Hull - hullLost - h <= 0) by = r.A.Id; // the record that finished it
                    hullLost += h; r.A.DealtHull += h; v.TakenHull += h;
                }
            }
            v.Hull -= hullLost;
            v.Recs.Clear();
            bool dead = v.Hull <= 0;
            if (_bp.SubsystemRolls && !v.C.IsSquadron) // capital ships only (today)
            {
                // rule: m4-battle-new §8 step 4b.6 in integers: shield draw i < max(1, 100 x lost / pool); hull score n + 100 x lost / hullMax vs 50/65/80/90/95
                if (shieldLost > 0)
                {
                    int i = _rng.NextInt(0, _np.ShieldRollSides - 1);
                    long pool = v.C.ShieldPoolMilli;
                    if (i < ShieldGeneratorMinPercent || (pool > 0 && (long)i * pool < 100 * shieldLost)) Bump(v, 0);
                }
                if (hullLost > 0 && !dead)
                {
                    long n = _rng.NextInt(0, _np.HullRollSides - 1);
                    long hm = Math.Max(1, v.HullMax);
                    long score = n * hm + 100 * hullLost; // score x hullMax
                    if (score > _bp.SubsystemScoreAbove * hm)
                    {
                        int idx = score <= _bp.ShieldGeneratorUpTo * hm ? 0 : score <= _bp.WeaponsUpTo * hm ? 1 : score <= _bp.HoldBeamUpTo * hm ? 2 : score <= _bp.SubLightUpTo * hm ? 3 : ObjectRegistry.HyperdriveCounter;
                        Bump(v, idx);
                    }
                }
            }
            Emit(new Damage(Tick, v.Id, shieldLost, hullLost, deflected, v.C.IsSquadron ? craftBefore - Craft(v) : 0), 7);
            if (dead) (died ??= new()).Add((v, by));
        }
        if (died != null) foreach (var (v, by) in died) Kill(v, by);
    }

    private void Bump(U v, int idx)
    {
        int cap = idx == ObjectRegistry.HyperdriveCounter ? Math.Max(1, v.C.HyperdriveComponents) : _bp.SubsystemCap;
        if (v.Hits[idx] < cap) { v.Hits[idx]++; Emit(new SubsystemHit(Tick, v.Id, idx), MaskOf(v.S)); }
    }

    private void Kill(U v, int by)
    {
        if (!v.OnField) return;
        if (by >= 0) _u[by].Kills++;
        // each side that saw it die is told by whom only if it sees the killer (its own ship, or a seen enemy): an unseen killer is -1, as an
        // unseen shooter's salvo is (Ponytail on #607: a "destroyed by" line must never name an unseen ship). rule: m7-battle-tactical §18.4
        var to = new (int Mask, int By)[2];
        for (int s = 0; s < 2; s++)
            if (s == v.S || _seen[s][v.Id]) { to[s] = (1 << s, by < 0 || _u[by].S == s || _seen[s][by] ? by : -1); if (s != v.S) _sawDestroyed[s][v.Id] = true; }
        Gone(v, UnitEnd.Destroyed);
        Emit(new UnitDestroyed(Tick, v.Id, by), ObserverBit);
        for (int s = 0; s < 2; s++) if (to[s].Mask != 0) Emit(new UnitDestroyed(Tick, v.Id, to[s].By), to[s].Mask);
    }

    /// <summary>Takes a unit off the field: tiles freed, seen flags and markers dropped for sides that saw it go, flagship moved.</summary>
    private void Gone(U v, UnitEnd end)
    {
        for (int s = 0; s < 2; s++)
            if (s != v.S && _seen[s][v.Id]) { _seen[s][v.Id] = false; _markers[s].Remove(v.Id); }
        v.End = end; v.LeftTick = Tick; v.Countdown = -1; v.HasClaim = false;
        v.Stepping = v.Turning = false;
        Unmark(v);
        if (IsCarrier(v)) CarrierGone(v, end); // rule: m7-battle-tactical §13.5, §13.6
        if (_flagship.TryGetValue((v.S, v.Fleet), out int f) && f == v.Id) PickFlagship(v.S, v.Fleet, v.Id);
    }

    // ================================================================== retreat. rule: m7-battle-tactical §14

    private void RetreatTick()
    {
        foreach (var u in _u)
        {
            if (!u.OnField || u.Kind != OrderKind.Retreat) continue;
            bool started = false;
            if (u.Countdown < 0)
            {
                // on an edge tile and standing: the jump countdown starts
                if (u.Stepping || u.Turning || !_field.IsEdge(u.Anchor) || !AtExit(u)) continue; // a chosen edge: on arrival
                u.Countdown = _p.JumpTicks; u.Path.Clear(); u.PathIdx = 0; u.CountBlocked = false;
                Emit(new CountdownStarted(Tick, u.Id), MaskOf(u.S));
                started = true;
            }
            // an enemy interdiction field or a Hold beam keeps the countdown reset to full and stopped; it runs again from full when the block
            // ends. rule: m7-battle-tactical §14.4 (Admiral Q5)
            bool field = InterdictedNow(u.S), held = HeldNow(u);
            if (field || held)
            {
                u.Countdown = _p.JumpTicks; u.JumpWait = 0;
                if (field) _blockedByInterdiction[u.S] = true;
                if (!u.CountBlocked)
                {
                    u.CountBlocked = true;
                    Emit(new CountdownBlocked(Tick, u.Id, field ? BlockCause.Interdiction : BlockCause.Held), MaskOf(u.S));
                }
                continue;
            }
            u.CountBlocked = false;
            if (started) continue;
            if (u.Countdown > 0 && --u.Countdown > 0) continue;
            // a carrier's jump waits for its recalled squadrons still flying to it within JumpWaitTiles, at most JumpWaitTicks; a second
            // Retreat order jumps at once (Admiral on QA-152). rule: m7-battle-tactical §14.3
            if (!u.JumpNow && u.JumpWait < _p.JumpWaitTicks && WingComing(u)) { u.JumpWait++; continue; }
            int mask = MaskOf(u.S) | (_seen[1 - u.S][u.Id] ? 1 << (1 - u.S) : 0);
            Gone(u, UnitEnd.Retreated);
            Emit(new UnitRetreated(Tick, u.Id), mask);
        }
    }

    /// <summary>Recalled squadrons of this carrier still flying to it within JumpWaitTiles steps of its tiles. rule: m7-battle-tactical §14.3 (QA-152)</summary>
    private bool WingComing(U c)
    {
        if (!IsCarrier(c)) return false;
        foreach (var q in _u)
            if (q.Carrier == c.Id && q.OnField && q.C.IsSquadron && q.Kind == OrderKind.Recall && c.Tiles.Any(t => Field.Steps(t, q.Anchor) <= _p.JumpWaitTiles)) return true;
        return false;
    }

    // ================================================================== the closing field. rule: m7-battle-tactical §17.2

    private void ClosingTick()
    {
        if (!_p.ClosingField) return;
        int R = _field.Radius;
        for (int s = 0; s < 2; s++)
        {
            if (!_attacker[s]) continue;
            // an enemy interdiction field stops this side's closing clock: no new row, nobody forced out; the 90 s count starts again from zero
            // when the last field goes off (ClosingPausedByInterdiction). rule: m7-battle-tactical §17.2
            bool trapped = _p.ClosingPausedByInterdiction && InterdictedNow(s);
            if (trapped) _quietFloor[s] = Tick + 1; // quiet reads 0 at the first tick without a field
            int quiet = QuietOf(s);
            if (_closingActive[s] && quiet < _p.ClosingQuietTicks)
            {
                _closingActive[s] = false;
                Emit(new ClosingStopped(Tick, SideOf(s)), MaskOf(s)); // own side only: the enemy would learn the quiet clock and that a field holds it (Dev lead on #583)
            }
            if (_closed[s] < R)
            {
                int left = _p.ClosingQuietTicks - quiet;
                // the warning also goes to the other side when one of its units stands on the row that closes next (Admiral, QA-154)
                if (left == 300 || left == 100) Emit(new ClosingWarning(Tick, SideOf(s), left), MaskOf(s) | (OnNextRow(1 - s, s) ? MaskOf(1 - s) : 0));
                if (quiet >= _p.ClosingQuietTicks && (quiet - _p.ClosingQuietTicks) % _p.ClosingStepTicks == 0)
                {
                    _closingActive[s] = true;
                    _closed[s]++;
                    int row = _north[s] ? -R + _closed[s] - 1 : R - _closed[s] + 1;
                    Emit(new RowClosed(Tick, SideOf(s), row), 7);
                }
            }
            if (_closed[s] == 0 || trapped) continue;
            // a closed row is out of bounds for everyone: a unit of either side standing on it is forced out (capital ships, counted as
            // retreated) or lost (launched squadrons) (Admiral, QA-154). rule: m7-battle-tactical §17.2
            foreach (var u in _u)
            {
                if (!u.OnField || !ClosedIn(s, u.Anchor)) continue;
                if (u.C.IsSquadron)
                {
                    // launched squadrons on closed rows are lost. rule: m7-battle-tactical §17.2
                    int m2 = MaskOf(u.S) | (_seen[1 - u.S][u.Id] ? 1 << (1 - u.S) : 0);
                    Gone(u, UnitEnd.LostNoBerth);
                    Emit(new SquadronLost(Tick, u.Id, UnitEnd.LostNoBerth), m2);
                    continue;
                }
                int mask = MaskOf(u.S) | (_seen[1 - u.S][u.Id] ? 1 << (1 - u.S) : 0);
                Gone(u, UnitEnd.ForcedOut);
                _forcedOut++;
                Emit(new ForcedOut(Tick, u.Id), mask);
            }
        }
        // hiding ends: every attacker half closed to the centre line and no shot by anyone for ClosingQuietTicks. rule: m7-battle-tactical §17.2a
        if (_p.HidingEndsAfterClosing && !_hidingEnded)
        {
            bool allClosed = true;
            for (int s = 0; s < 2; s++) if (_attacker[s] && _closed[s] < R) allClosed = false;
            if (allClosed && Tick - Math.Max(_lastShot[0], _lastShot[1]) >= _p.ClosingQuietTicks)
            {
                _hidingEnded = true;
                Emit(new HidingEnded(Tick), 7);
            }
        }
    }

    /// <summary>Ticks since the side's quiet clock last restarted: its last shot, or the clock start (first sighting or travel allowance);
    /// negative before the clock starts. rule: m7-battle-tactical §17.2</summary>
    private int QuietOf(int s) => Tick - Math.Max(Math.Max(_lastShot[s], _clockFrom[s]), _quietFloor[s]);

    /// <summary>The ticks the side's slowest deployed ship needs for a straight run from its anchor to the centre tile (diagonal steps first,
    /// turns not counted), plus ClosingTravelExtraTicks. Capital ships only; a side of squadrons only uses its squadrons. rule: m7-battle-tactical §17.2</summary>
    private int TravelAllowance(int s)
    {
        bool caps = _u.Any(x => x.S == s && !x.C.IsSquadron);
        int worst = 0;
        foreach (var u in _u)
        {
            if (u.S != s || !u.OnField || (caps && u.C.IsSquadron)) continue;
            int cost = Field.Steps(u.Anchor, new Tile(0, 0)) * _p.StepOrtho; // hex steps to the centre, every step the same cost
            int speed = Math.Max(1, SpeedOf(u));
            worst = Math.Max(worst, (cost + speed - 1) / speed);
        }
        return worst + _p.ClosingTravelExtraTicks;
    }

    // ================================================================== flagships. rule: m7-battle-tactical §17.1

    private void PickFlagship(int s, int fleet, int from)
    {
        var fl = _fleets.First(x => x.Side == s && x.Fleet == fleet);
        if (fl.Leadership < 0) return;
        U? best = null;
        foreach (var u in _u)
        {
            if (u.S != s || u.Fleet != fleet || !u.OnField || u.C.IsSquadron) continue;
            if (best == null || u.C.Cost > best.C.Cost) best = u; // ties: lowest id (id order)
        }
        if (best == null) _flagship.Remove((s, fleet)); else _flagship[(s, fleet)] = best.Id;
        if (from >= 0) Emit(new FlagshipChanged(Tick, SideOf(s), fleet, from, best?.Id ?? -1), MaskOf(s));
    }

    // ================================================================== the end. rule: m7-battle-tactical §17.3, §17.4

    private static bool Lost(U x) => x.End is UnitEnd.Destroyed or UnitEnd.LostNoBerth or UnitEnd.LostWithCarrier;

    private bool Out(int s) => _startedWithShips[s] ? !_u.Any(x => x.S == s && x.OnField && !x.C.IsSquadron) : !_u.Any(x => x.S == s && x.OnField);

    private void EndCheck()
    {
        bool outH = Out(Hand), outC = Out(Coll);
        if (outH || outC) { Finish(false); return; }
        // nobody can hurt anybody: after NoFightTicks the battle ends indecisive, both sides told why (Admiral on QA-154 B). rule: §17.3
        if (Tick % _p.BeatTicks == 0)
        {
            if (AnyCanHurt()) _noFightFrom = -1;
            else if (_noFightFrom < 0) _noFightFrom = Tick;
            else if (Tick - _noFightFrom >= _p.NoFightTicks) { Emit(new NoFightLeft(Tick), 7); Finish(false, true); return; }
            // a side with only hulks left that the other side can hurt loses after HulkTicks; its hulks count as destroyed (Admiral on QA-155)
            if (_p.HulksEndBattle)
            {
                int hs = HulkSide(Hand) ? Hand : HulkSide(Coll) ? Coll : -1;
                if (hs < 0 || !CanHurtSide(1 - hs)) { _hulksFrom = -1; _hulkSide = -1; }
                else if (_hulksFrom < 0 || _hulkSide != hs) { _hulksFrom = Tick; _hulkSide = hs; }
                else if (Tick - _hulksFrom >= _p.HulkTicks)
                {
                    Emit(new HulksLost(Tick, SideOf(hs)), 7);
                    foreach (var v in _u) if (v.S == hs && v.OnField) Kill(v, -1);
                    Finish(false, false, true);
                    return;
                }
            }
        }
        if (Tick + 1 >= _p.TickCap) Finish(true);
    }

    /// <summary>Some unit can damage some enemy unit on the field: a working weapon whose shot hurts it with its shield as it is now, or a
    /// squadron's torpedoes left. Docked squadrons of a carrier on the field count (they can launch). rule: m7-battle-tactical §17.3</summary>
    private bool AnyCanHurt() => CanHurtSide(Hand) || CanHurtSide(Coll);

    /// <summary>A hulk: a capital ship with no working weapon that can neither move nor jump out: no working engines, or no working hyperdrive
    /// (it can only run about the field until it is killed or the battle ends; deploy-closer PR, a 20-minute grind of a gunless Grudge with
    /// engines and a shot-out hyperdrive). A ship whose jump countdown runs, or a carrier waiting for its wing after it, is leaving, not a hulk;
    /// it is one again while an interdiction field or a Hold beam keeps the countdown stopped, and the hulk clock then starts over (Admiral on
    /// Ponytail's #601 finding). rule: §17.3 (QA-155)</summary>
    private bool Hulk(U u) => !u.C.IsSquadron && (u.Countdown < 0 || u.CountBlocked) && (SublightNow(u) <= 0 || !HyperdriveOk(u))
        && !u.C.Batteries.Where((b, i) => Guns(u, b) > 0).Any() && (u.Torps <= 0 || u.Hits[1] >= 4);

    /// <summary>Side s has units in the battle and every one of them is a hulk (a squadron out or docked aboard a carrier on the field is not).</summary>
    private bool HulkSide(int s)
    {
        bool any = false;
        foreach (var u in _u)
        {
            if (u.S != s || u.End != UnitEnd.OnField) continue;
            bool present = u.OnField || (u.Docked && u.Carrier >= 0 && _u[u.Carrier].OnField);
            if (!present) continue;
            if (u.C.IsSquadron || !Hulk(u)) return false;
            any = true;
        }
        return any;
    }

    /// <summary>Side s can hurt some enemy unit on the field now (as <see cref="AnyCanHurt"/>, one side only).</summary>
    private bool CanHurtSide(int s)
    {
        foreach (var u in _u)
        {
            if (u.S != s) continue;
            bool present = u.OnField || (u.Docked && u.Carrier >= 0 && _u[u.Carrier].OnField);
            if (!present || u.End != UnitEnd.OnField) continue;
            foreach (var t in _u)
            {
                if (t.S == u.S || !t.OnField) continue;
                bool up = t.Shield > 0;
                var per = _m.PerBattery(u.C, t.C, up);
                for (int i = 0; i < per.Length; i++) if (per[i] > 0 && Guns(u, u.C.Batteries[i]) > 0) return true;
                if (u.C.IsSquadron && u.Torps > 0 && !t.C.IsSquadron && _m.ShotValue(WeaponKind.Torpedo, u.C.TorpedoMilli, u.C, t.C, up) > 0) return true;
            }
        }
        return false;
    }

    private void Finish(bool cap, bool noFight = false, bool hulks = false)
    {
        _endedByCap = cap;
        bool aliveH = !Out(Hand), aliveC = !Out(Coll);
        FinishSquadrons(); // launched squadrons dock or are lost. rule: m7-battle-tactical §13.5, §13.6, §17.3
        // a side that refused but hit something on its way out did not refuse battle (Admiral 2026-12-13). rule: m7-battle-tactical §16.5.8
        var retold = new bool[2]; // told Refused during play, FiredAndLeft now: told again at the end (Ponytail on #611)
        for (int s = 0; s < 2; s++) if (_breakReason[s] == BreakOffReason.Refused && HasHit(s)) { _breakReason[s] = BreakOffReason.FiredAndLeft; retold[s] = true; }
        Phase = Phase.Ended;
        bool Left(int s) => _u.Any(x => x.S == s && (x.End == UnitEnd.Retreated || x.End == UnitEnd.ForcedOut));
        BattleOutcome O(int s, bool alive, bool otherAlive) =>
            cap || noFight ? BattleOutcome.Indecisive
            : alive && !otherAlive ? BattleOutcome.Victorious
            : !alive ? (Left(s) ? BattleOutcome.Retreated : BattleOutcome.Annihilated)
            : BattleOutcome.Indecisive;
        // the outcome by cost (Admiral 2026-12-13): destroyed units and hulks left on the field count as lost. rule: m7-battle-tactical §17.4
        var start = new long[2]; var lost = new long[2];
        foreach (var x in _u)
        {
            start[x.S] += x.C.Cost;
            if (Lost(x) || (x.End == UnitEnd.OnField && x.OnField && Hulk(x))) lost[x.S] += x.C.Cost;
        }
        var outcome = new[] { TacticalOutcome.Indecisive, TacticalOutcome.Indecisive };
        int holder = cap || noFight ? -1 : aliveH && !aliveC ? Hand : aliveC && !aliveH ? Coll : -1;
        if (holder >= 0)
        {
            int e = 1 - holder;
            bool refused = _breakReason[e] == BreakOffReason.Refused || _firstShot < 0;
            outcome[holder] = TacticalOutcomes.ForHolder(lost[holder], start[e], lost[e], Left(e), refused, _p.ExchangeEvenPercent);
            outcome[e] = TacticalOutcomes.Mirror(outcome[holder]);
        }
        int ticks = Tick + 1;
        var summary = new ClassicBattleResult
        {
            Seconds = (ticks + _p.BeatTicks - 1) / _p.BeatTicks,
            CollectiveOutcome = O(Coll, aliveC, aliveH), HandOutcome = O(Hand, aliveH, aliveC),
            CollectiveLosses = _u.Count(x => x.S == Coll && Lost(x)),
            HandLosses = _u.Count(x => x.S == Hand && Lost(x)),
            CollectiveSurvivors = _u.Count(x => x.S == Coll && !Lost(x)),
            HandSurvivors = _u.Count(x => x.S == Hand && !Lost(x)),
            CollectiveRetreated = Left(Coll), HandRetreated = Left(Hand),
            Draws = _rng.Draws,
        };
        var units = _u.Select(x => new UnitRecord
        {
            Id = x.Id, Side = SideOf(x.S), ClassName = x.C.Name, End = x.End, Hull = Math.Max(0, x.Hull), Hits = x.Hits.ToArray(),
            DealtShield = x.DealtShield, DealtHull = x.DealtHull, TakenShield = x.TakenShield, TakenHull = x.TakenHull,
            DealtToSquadrons = x.DealtToSquadrons, TakenFromShips = x.TakenFromShips,
            Shots = x.Shots, ShotsHit = x.ShotsHit, Deflected = x.Deflected, Kills = x.Kills,
            SecondsOnField = ((x.LeftTick >= 0 ? x.LeftTick : Tick) + 1 + _p.BeatTicks - 1) / _p.BeatTicks,
        }).ToList();
        Result = new TacticalResult
        {
            Summary = summary, Units = units, Ticks = ticks, D = _field.D, FieldSeed = _setup.FieldSeed, BattleSeed = _setup.BattleSeed,
            Hash = StateHash(), FirstSightTick = _firstSight, FirstShotTick = _firstShot, ClosedRowsMax = Math.Max(_closed[0], _closed[1]),
            EndedByCap = cap, EndedNoFight = noFight, EndedHulks = hulks, ForcedOutCount = _forcedOut, BlockedByInterdiction = new[] { _blockedByInterdiction[Hand], _blockedByInterdiction[Coll] },
            BreakOff = new[] { _breakReason[Hand], _breakReason[Coll] },
            BreakOffHit = new[] { _breakHit[Hand], _breakHit[Coll] },
            BreakOffHitClass = new[] { _breakHit[Hand] >= 0 ? _u[_breakHit[Hand]].C.Name : null, _breakHit[Coll] >= 0 ? _u[_breakHit[Coll]].C.Name : null },
            Cause = cap ? EndCause.Cap : noFight ? EndCause.NoFight : hulks ? EndCause.Hulks : EndCause.SideOut,
            Outcome = outcome, CostStart = start, CostLost = lost,
        };
        // a battle never ends silently (Admiral on #610): a break-off the enemy never saw during play is told to it now, with its true reason
        for (int s = 0; s < 2; s++)
        {
            if (_brokeOff[s] && !_breakSeen[s]) { _breakSeen[s] = true; Emit(Notice(s, 1 - s, atEnd: true), 1 << (1 - s)); }
            else if (retold[s]) Emit(Notice(s, 1 - s, atEnd: true), 1 << (1 - s));
            if (retold[s]) Emit(Notice(s, s, atEnd: true), MaskOf(s));
        }
        Emit(new BattleEnded(Tick, Result), 7);
    }
}
