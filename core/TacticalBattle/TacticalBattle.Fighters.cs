using Praedra.Core.Battle;

namespace Praedra.Core.TacticalBattle;

// Fighters, carriers and wings: launch, room per tile, squadron orders and behaviour, squadron fire, recall and docking, docked repair,
// carriers lost or gone, stranded squadrons, the end. rule: m7-battle-tactical §4.5, §4.6, §10.7, §11 (Defend, Recall, Launch, SetWing), §12, §13
public sealed partial class TacticalBattle
{
    /// <summary>Living craft: hull / craft hull, rounded up. rule: m7-battle-tactical §10.8 (today)</summary>
    private int Craft(U u) => u.Hull <= 0 ? 0 : (int)((u.Hull + _p.CraftHullMilli - 1) / _p.CraftHullMilli);

    /// <summary>Guns that fire: a squadron one per living craft, a ship guns x (4 - weapons hits) / 4. rule: m7-battle-tactical §10.2</summary>
    private int Guns(U u, TBattery b) => u.C.IsSquadron ? Craft(u) : TacticalMath.GunsActive(b, u.Hits[1]);

    private static bool IsCarrier(U u) => !u.C.IsSquadron && u.C.FighterSquadrons > 0;

    /// <summary>A carrier that can take squadrons: on the field and not counting down to jump. rule: m7-battle-tactical §13.6</summary>
    private static bool CarrierUp(U c) => IsCarrier(c) && c.OnField && c.Countdown < 0;

    /// <summary>A carrier that still takes squadrons aboard: on the field, retreating and counting down or not (its own recalled wing; every
    /// berth at the end). rule: m7-battle-tactical §13.4, §17.3 (QA-152, QA-153)</summary>
    private static bool Takes(U c) => IsCarrier(c) && c.OnField;

    /// <summary>Berths taken on a carrier: its squadrons still in the battle, docked or out. rule: m7-battle-tactical §13.6</summary>
    private int BerthsUsed(U c)
    {
        int n = 0;
        foreach (var q in _u) if (q.Carrier == c.Id && q.InBattle) n++;
        return n;
    }

    private int FreeBerths(U c) => c.C.FighterSquadrons - BerthsUsed(c);

    /// <summary>The fighter bonus of a squadron's fleet Admiral while the fleet has a flagship: 100 + leadership / AdmiralFighterStep (percent). rule: m7-battle-tactical §10.8, §17.1</summary>
    private int Boost(U u)
    {
        if (!_flagship.ContainsKey((u.S, u.Fleet))) return 100;
        foreach (var f in _fleets) if (f.Side == u.S && f.Fleet == u.Fleet && f.Leadership > 0) return 100 + f.Leadership / Math.Max(1, _p.AdmiralFighterStep);
        return 100;
    }

    // ------------------------------------------------------------------ room per tile. rule: m7-battle-tactical §4.5, §4.6

    private int RoomOf(Tile t) => _occ[_field.Idx(t)] != 0 ? _p.SquadronsWithCapital : _p.SquadronsAlone;

    /// <summary>Squadrons of side s standing on or heading for tile t (their move's end), other than <paramref name="except"/>.</summary>
    private int SquadsAt(int s, Tile t, U? except)
    {
        int n = 0;
        foreach (var q in _u) if (q != except && q.S == s && q.OnField && q.C.IsSquadron && q.Dest == t) n++;
        return n;
    }

    private bool HasRoom(U q, Tile t) => _field.In(t) && !_knownDebris[q.S][_field.Idx(t)] && !Closed(t) && SquadsAt(q.S, t, q) < RoomOf(t);

    /// <summary>The tile a squadron's move ends on: the wanted tile if it has room for its side, else the nearest tile with room by path cost from
    /// the wanted tile (known debris only), then tile order. rule: m7-battle-tactical §4.6</summary>
    private Tile RoomTile(U q, Tile want)
    {
        if (HasRoom(q, want)) return want;
        if (!_field.In(want)) return q.Anchor;
        int n = _occ.Length;
        var g = new long[n]; Array.Fill(g, long.MaxValue);
        var closed = new bool[n];
        var pq = new PriorityQueue<Tile, (long, long)>();
        g[_field.Idx(want)] = 0; pq.Enqueue(want, (0, SOrder(q.S, want)));
        while (pq.Count > 0)
        {
            var p = pq.Dequeue();
            int pi = _field.Idx(p);
            if (closed[pi]) continue;
            closed[pi] = true;
            if (HasRoom(q, p)) return p;
            for (int k = 0; k < Dirs.Count; k++)
            {
                int d = SDir(q.S, k);
                var nt = p.Step(d);
                if (!_field.In(nt) || _knownDebris[q.S][_field.Idx(nt)]) continue;
                int ni = _field.Idx(nt);
                long ng = g[pi] + _p.StepOrtho;
                if (closed[ni] || ng >= g[ni]) continue;
                g[ni] = ng; pq.Enqueue(nt, (ng, SOrder(q.S, nt)));
            }
        }
        return q.Anchor;
    }

    /// <summary>Sends a squadron to a tile (with room, unless <paramref name="anyRoom"/>); keeps the current way when it already ends there.</summary>
    private void SquadGo(U q, Tile want, bool anyRoom = false)
    {
        var dest = anyRoom ? want : RoomTile(q, want);
        if (q.Dest == dest && (q.Anchor == dest || (q.PathIdx < q.Path.Count && q.Path[^1] == dest) || (q.Stepping && q.StepTo == dest))) return;
        if (q.Anchor == dest && !q.Stepping) { q.Path.Clear(); q.PathIdx = 0; q.Dest = dest; return; }
        SetPath(q, FindPath(q, x => x == dest, dest, false) ?? Nearest(q, dest, false));
        q.Dest = q.Path.Count > 0 ? q.Path[^1] : q.Stepping ? q.StepTo : q.Anchor;
    }

    // ------------------------------------------------------------------ launch, docking, repair (tick step 3). rule: m7-battle-tactical §13

    private void FighterTick(bool beat)
    {
        // automatic launch: a carrier that is not passive launches as soon as its side sees an enemy, once. rule: m7-battle-tactical §12
        for (int s = 0; s < 2; s++)
        {
            bool sees = false;
            for (int i = 0; i < _u.Count && !sees; i++) sees = _seen[s][i];
            if (!sees) continue;
            foreach (var c in _u)
                if (c.S == s && CarrierUp(c) && !c.AutoLaunched && c.Beh != Behaviour.Passive && c.LaunchLeft < 0)
                {
                    c.AutoLaunched = true;
                    if (_u.Any(q => q.Docked && q.InBattle && q.Carrier == c.Id)) c.LaunchLeft = _p.LaunchTicks;
                }
        }
        foreach (var c in _u)
        {
            if (c.LaunchLeft < 0) continue;
            if (!c.OnField) { c.LaunchLeft = -1; continue; }
            if (--c.LaunchLeft > 0) continue;
            c.LaunchLeft = -1;
            Launch(c);
        }
        foreach (var q in _u)
        {
            if (!q.C.IsSquadron || !q.InBattle) continue;
            if (q.Docked)
            {
                var c = _u[q.Carrier];
                q.Anchor = c.Anchor; q.Tiles = new List<Tile> { c.Anchor }; q.Dest = c.Anchor;
                if (beat)
                {
                    // docked repair: up to the living craft's full hull (lost craft are not replaced unless DockReplacesCraft). rule: m7-battle-tactical §13.4
                    long cap = _p.DockReplacesCraft ? q.HullMax : Math.Min(q.HullMax, (long)Craft(q) * _p.CraftHullMilli);
                    q.Hull = Math.Min(cap, q.Hull + _p.DockRepairPerBeat);
                }
                continue;
            }
            if (q.Kind != OrderKind.Recall || q.Carrier < 0) { q.DockLeft = -1; continue; }
            var cr = _u[q.Carrier];
            // on the carrier or a step from it, moving or not: a squadron docks on a carrier under way (Admiral on QA-152). rule: m7-battle-tactical §13.4
            bool on = Takes(cr) && NearShip(cr, q.Anchor);
            if (!on) { q.DockLeft = -1; continue; }
            if (q.DockLeft < 0) q.DockLeft = _p.DockTicks;
            if (--q.DockLeft > 0) continue;
            Dock(q, cr);
        }
    }

    /// <summary>A carrier's docked squadrons appear on its tiles (overflow 4.6) as one wing and may fire from the next beat. rule: m7-battle-tactical §13.1, §13.2</summary>
    private void Launch(U c)
    {
        foreach (var q in _u)
        {
            if (!q.Docked || !q.InBattle || q.Carrier != c.Id) continue;
            q.Docked = false; q.DockLeft = -1;
            Tile at = c.Anchor; bool found = false;
            foreach (var t in c.Tiles.OrderBy(Field.Order)) if (HasRoom(q, t)) { at = t; found = true; break; }
            if (!found) at = RoomTile(q, c.Anchor);
            q.Anchor = at; q.Tiles = new List<Tile> { at }; q.Dest = at; q.Facing = c.Facing;
            q.Wing = c.Id; q.FireBeat = Tick / _p.BeatTicks + 1;
            q.SightAnchor = new Tile(int.MinValue, 0);
            ClearOrder(q);
            Emit(new SquadronLaunched(Tick, q.Id, c.Id), MaskOf(q.S));
        }
    }

    private void Dock(U q, U c)
    {
        ClearOrder(q);
        q.Docked = true; q.DockLeft = -1; q.Carrier = c.Id; q.HadCarrier = true;
        q.Anchor = c.Anchor; q.Tiles = new List<Tile> { c.Anchor }; q.Dest = c.Anchor; q.Stepping = false;
        if (_p.DockRearmsTorpedoes) q.Torps = q.C.Torpedoes;
        for (int s = 0; s < 2; s++)
            if (s != q.S && _seen[s][q.Id]) { _seen[s][q.Id] = false; _markers[s].Remove(q.Id); }
        Emit(new SquadronDocked(Tick, q.Id, c.Id), MaskOf(q.S));
    }

    /// <summary>At the end: the lowest-id carrier of side s still on the field (counting down or not) with a free berth, or null. rule: §17.3 (QA-153)</summary>
    private U? BerthAtEnd(int s)
    {
        foreach (var c in _u) if (c.S == s && Takes(c) && FreeBerths(c) > 0) return c;
        return null;
    }

    /// <summary>The lowest-id carrier of side s that is up with a free berth, or null.</summary>
    private U? BerthFor(int s)
    {
        foreach (var c in _u) if (c.S == s && CarrierUp(c) && FreeBerths(c) > 0) return c;
        return null;
    }

    /// <summary>A carrier left the field: docked squadrons go with it (lost if it was destroyed); launched ones lose their carrier. rule: m7-battle-tactical §13.5, §13.6</summary>
    private void CarrierGone(U c, UnitEnd end)
    {
        foreach (var q in _u)
        {
            if (q.Carrier != c.Id || !q.InBattle) continue;
            if (q.Docked)
            {
                var e = end == UnitEnd.Destroyed ? UnitEnd.LostWithCarrier : end;
                q.Docked = false;
                q.End = e; q.LeftTick = Tick;
                if (e == UnitEnd.LostWithCarrier) Emit(new SquadronLost(Tick, q.Id, e), MaskOf(q.S));
                else Emit(new UnitRetreated(Tick, q.Id), MaskOf(q.S));
            }
            else
            {
                q.Carrier = -1; // stranded unless another carrier takes it (Recall, or at the end)
                if (q.Kind == OrderKind.Recall) ClearOrder(q);
            }
        }
    }

    // ------------------------------------------------------------------ squadron planning on beats. rule: m7-battle-tactical §11, §12

    private void PlanSquadron(U q)
    {
        switch (q.Kind)
        {
            case OrderKind.Attack: PlanSquadAttack(q); break;
            case OrderKind.Defend: PlanDefend(q); break;
            case OrderKind.Recall: PlanRecall(q); break;
            case OrderKind.None: BehaveSquadron(q); break;
        }
    }

    /// <summary>Attack: onto the target's tile nearest the squadron (or the nearest tile with room), following it; the last-seen tile when unseen.</summary>
    private void PlanSquadAttack(U q)
    {
        var t = _u[q.Target];
        // gone unseen: the squadron flies on to the marker (no fog leak, Dev lead on #581). rule: m7-battle-tactical §13.7 (Attack), §6.5
        if (!t.OnField && !_markers[q.S].ContainsKey(t.Id))
        {
            if (q.Chase && !q.Auto) Emit(new TargetLost(Tick, q.Id), MaskOf(q.S)); // its marker went stale or was found empty
            ClearOrder(q); return;
        }
        if (_seen[q.S][t.Id])
        {
            q.Chase = false;
            if (t.Tiles.Contains(q.Dest) || (q.Dest != q.Anchor && Field.Within(q.Dest, AimTile(q.Dest, t), 1) && !HasRoomOnTarget(q, t))) return;
            SquadGo(q, AimTile(q.Anchor, t));
            return;
        }
        if (_markers[q.S].TryGetValue(t.Id, out var m))
        {
            if (q.PathIdx < q.Path.Count || q.Stepping) return;
            if (q.Anchor == m.Anchor || q.Chase)
            {
                if (!q.Auto) Emit(new TargetLost(Tick, q.Id), MaskOf(q.S));
                ClearOrder(q);
                return;
            }
            q.Chase = true;
            SquadGo(q, m.Anchor, true);
            return;
        }
        if (!q.Auto) Emit(new TargetLost(Tick, q.Id), MaskOf(q.S));
        ClearOrder(q);
    }

    private bool HasRoomOnTarget(U q, U t)
    {
        foreach (var x in t.Tiles) if (HasRoom(q, x)) return true;
        return false;
    }

    /// <summary>Defend: stay on the ship's tiles; attack any seen enemy squadron on them or next to them; come back when none is left. rule: m7-battle-tactical §11 (Defend)</summary>
    private void PlanDefend(U q)
    {
        var ship = _u[q.Target];
        if (!ship.OnField) { ClearOrder(q); return; }
        U? best = null; long bd = long.MaxValue;
        if (q.Engage >= 0 && !(_u[q.Engage].OnField && _seen[q.S][q.Engage] && NearShip(ship, _u[q.Engage].Anchor))) q.Engage = -1;
        if (q.Engage < 0)
            foreach (var e in _u)
            {
                if (e.S == q.S || !e.OnField || !e.C.IsSquadron || !_seen[q.S][e.Id] || !NearShip(ship, e.Anchor)) continue;
                long d = Field.Dist2(q.Anchor, e.Anchor);
                if (d < bd) { bd = d; best = e; }
            }
        else best = _u[q.Engage];
        if (best != null)
        {
            q.Engage = best.Id;
            if (q.Dest != best.Anchor) SquadGo(q, best.Anchor);
            return;
        }
        if (ship.Tiles.Contains(q.Dest) && (q.Anchor == q.Dest || q.Moving)) return;
        Tile near = AimTile(q.Anchor, ship);
        SquadGo(q, near);
    }

    private static bool NearShip(U ship, Tile t)
    {
        foreach (var x in ship.Tiles) if (Field.Steps(x, t) <= 1) return true;
        return false;
    }

    /// <summary>Recall: fly to the carrier (a stranded squadron to the lowest-id carrier with a free berth); dock on any of its tiles. rule: m7-battle-tactical §13.4, §13.5</summary>
    private void PlanRecall(U q)
    {
        if (q.Carrier < 0 || !Takes(_u[q.Carrier]))
        {
            var c = BerthFor(q.S);
            if (c == null) { q.Carrier = -1; ClearOrder(q); return; }
            q.Carrier = c.Id; q.HadCarrier = true;
        }
        var cr = _u[q.Carrier];
        if (NearShip(cr, q.Anchor) && !q.Stepping) { q.Path.Clear(); q.PathIdx = 0; q.Dest = q.Anchor; return; } // docking (a step from it is enough)
        if (cr.Tiles.Contains(q.Dest) && (q.PathIdx < q.Path.Count || q.Stepping)) return; // on its way
        SquadGo(q, AimTile(q.Anchor, cr), true);
    }

    /// <summary>A squadron with no order. rule: m7-battle-tactical §12</summary>
    private void BehaveSquadron(U q)
    {
        switch (q.Beh)
        {
            case Behaviour.Aggressive:
                {
                    // the nearest seen enemy, squadrons first, else the nearest last-seen marker
                    U? best = null; long bd = long.MaxValue; bool sq = false;
                    foreach (var e in _u)
                    {
                        if (e.S == q.S || !e.OnField || !_seen[q.S][e.Id]) continue;
                        long d = Field.Dist2(q.Anchor, e.Anchor);
                        bool es = e.C.IsSquadron;
                        if ((es && !sq) || (es == sq && d < bd)) { best = e; bd = d; sq = es; }
                    }
                    if (best == null)
                        foreach (var m in _markers[q.S].Values)
                        {
                            long d = Field.Dist2(q.Anchor, m.Anchor);
                            if (d < bd) { bd = d; best = _u[m.Id]; }
                        }
                    if (best == null) return;
                    ClearOrder(q);
                    q.Kind = OrderKind.Attack; q.Target = best.Id; q.Auto = true;
                    PlanSquadAttack(q);
                    return;
                }
            case Behaviour.Defensive:
                if (q.Carrier >= 0 && _u[q.Carrier].OnField)
                {
                    ClearOrder(q);
                    q.Kind = OrderKind.Defend; q.Target = q.Carrier; q.Auto = true;
                    PlanDefend(q);
                }
                return;
            default: return;
        }
    }

    // ------------------------------------------------------------------ squadron fire. rule: m7-battle-tactical §10.7, §10.8

    /// <summary>Can squadron u hurt e from where it stands (some battery or its torpedoes in reach with a value above 0, clear line)? Out: the aim tile.</summary>
    private bool SquadCan(U u, U e, out Tile aim, out long dps)
    {
        aim = AimTile(u.Anchor, e); dps = 0;
        if (!_field.Clear(u.Anchor, aim)) return false;
        bool up = e.Shield > 0;
        var per = _m.PerBattery(u.C, e.C, up);
        int craft = Craft(u);
        bool any = false;
        for (int i = 0; i < per.Length; i++)
            if (per[i] > 0 && Field.Within(u.Anchor, aim, u.C.Batteries[i].Reach)) { any = true; dps += craft * per[i]; }
        if (u.Torps > 0 && !e.C.IsSquadron && Field.Within(u.Anchor, aim, u.C.TorpedoReach))
        {
            long v = _m.ShotValue(WeaponKind.Torpedo, u.C.TorpedoMilli, u.C, e.C, up);
            if (v > 0) { any = true; dps += u.Torps * v * _d.Weapon(WeaponKind.Torpedo).HitMilli[(int)e.C.Size] / Milli.One; }
        }
        return any;
    }

    /// <summary>
    /// One target for all its weapons: its attack target (or the squadron it defends against) if in reach, else the lowest-id enemy squadron in
    /// reach, else the capital ship in reach with the best score (torpedoes counted). Each weapon checks its own reach; torpedoes go once, all
    /// together. rule: m7-battle-tactical §10.7
    /// </summary>
    private void SquadronFire(U u, int beat, long[] threat)
    {
        if (beat < u.FireBeat || Craft(u) <= 0) return;
        int ordered = u.Kind == OrderKind.Attack ? u.Target : u.Kind == OrderKind.Defend ? u.Engage : -1;
        bool passive = u.Beh == Behaviour.Passive;
        U? pick = null; Tile pa = default; long bestScore = -1;
        foreach (var e in _u)
        {
            if (e.S == u.S || !e.OnField || !_seen[u.S][e.Id]) continue;
            if (!SquadCan(u, e, out var aim, out long dps)) continue;
            if (e.Id == ordered) { pick = e; pa = aim; break; }
            if (passive) continue;
            if (e.C.IsSquadron)
            {
                if (pick == null || !pick.C.IsSquadron) { pick = e; pa = aim; bestScore = long.MaxValue; }
                continue;
            }
            if (pick != null && pick.C.IsSquadron) continue;
            long remaining = Math.Max(1, e.Hull + e.Shield);
            long score = threat[e.Id] * Math.Min(1000, dps * _p.ExpectedHorizon * 1000 / remaining);
            if (score > bestScore) { bestScore = score; pick = e; pa = aim; }
        }
        if (pick == null) return;
        var t = pick;
        long hr = u.HullRatio;
        int boost = Boost(u);
        bool up = t.Shield > 0;
        int fired = 0;
        void Shots(WeaponKind w, long shot, int n, Arc arc)
        {
            uint thr = _d.Weapon(w).Threshold[(int)t.C.Size];
            long dmg = shot * hr / Milli.One * boost / 100;
            int hits = 0;
            for (int g = 0; g < n; g++)
                if (_rng.NextUInt() < thr) { hits++; t.Recs.Add(new Rec { A = u, W = w, Dmg = dmg, Pct = _p.TacticalDamagePercent }); }
            u.Shots += n; u.ShotsHit += hits; fired += n;
            if (_setup.KeepEvents)
            {
                int other = 1 - u.S;
                if (_seen[other][u.Id]) Emit(new Salvo(Tick, u.Id, arc, w, t.Id, n, hits), 7);
                else
                {
                    Emit(new Salvo(Tick, u.Id, arc, w, t.Id, n, hits), MaskOf(u.S));
                    Emit(new Salvo(Tick, -1, arc, w, t.Id, n, hits), 1 << other);
                }
            }
        }
        int craft = Craft(u);
        for (int bi = 0; bi < u.C.Batteries.Count; bi++)
        {
            var b = u.C.Batteries[bi];
            if (u.Cool[bi] > 0 || !Field.Within(u.Anchor, pa, b.Reach)) continue;
            if (_m.ShotValue(b.Weapon, b.ShotMilli, u.C, t.C, up) <= 0) continue;
            u.Cool[bi] = b.Reload;
            Shots(b.Weapon, b.ShotMilli, craft, b.Arc);
        }
        if (u.Torps > 0 && !t.C.IsSquadron && Field.Within(u.Anchor, pa, u.C.TorpedoReach)
            && _m.ShotValue(WeaponKind.Torpedo, u.C.TorpedoMilli, u.C, t.C, up) > 0)
        {
            int n = u.Torps; u.Torps = 0;
            Shots(WeaponKind.Torpedo, u.C.TorpedoMilli, n, Arc.Fore);
        }
        if (fired == 0) return;
        u.LastShot = Tick;
        if (_p.FiringRevealsTicks > 0) u.RevealUntil = Tick + _p.FiringRevealsTicks; // rule: m7-battle-tactical §6.7
        _lastShot[u.S] = Tick;
        if (_firstShot < 0) _firstShot = Tick;
    }

    // ------------------------------------------------------------------ stranded squadrons and the end. rule: m7-battle-tactical §13.6, §17.3

    /// <summary>Launched squadrons of side s that would have no berth if <paramref name="leaving"/> left now (null: as things stand). rule: m7-battle-tactical §13.6</summary>
    private int Stranded(int s, U? leaving) => Stranded(s, leaving == null ? null : new HashSet<int> { leaving.Id });

    /// <summary>Launched squadrons of side s left without a berth if the given ships all left now (their carriers gone, the rest's free berths
    /// counted once). rule: m7-battle-tactical §13.6, §18.2</summary>
    private int Stranded(int s, HashSet<int>? leaving)
    {
        int need = 0, free = 0;
        foreach (var q in _u)
            if (q.S == s && q.C.IsSquadron && q.OnField && (q.Carrier < 0 || !CarrierUp(_u[q.Carrier]) || (leaving?.Contains(q.Carrier) ?? false))) need++;
        foreach (var c in _u)
            if (c.S == s && !(leaving?.Contains(c.Id) ?? false) && CarrierUp(c)) free += Math.Max(0, FreeBerths(c));
        return Math.Max(0, need - free);
    }

    /// <summary>For the screen's retreat warning: how many of the side's launched squadrons would be stranded if these ships all retreated
    /// together (several carriers counted once, unlike the per-carrier StrandedIfLeaves). Read-only. rule: m7-battle-tactical §13.6, §18.2</summary>
    public int StrandedIfTheseLeave(Praedra.Core.Clock.Side side, IReadOnlyList<int> ships) => Stranded(Si(side), new HashSet<int>(ships));

    /// <summary>At the end: launched squadrons of a side with ships dock on their carrier, else on the lowest-id carrier with a free berth, else are
    /// lost (no berth); a side with no ship left loses them; squadrons that never had a carrier stay as they are. rule: m7-battle-tactical §13.5, §13.6, §17.3</summary>
    private void FinishSquadrons()
    {
        for (int s = 0; s < 2; s++)
        {
            bool ships = _u.Any(x => x.S == s && x.OnField && !x.C.IsSquadron);
            foreach (var q in _u)
            {
                if (q.S != s || !q.C.IsSquadron || !q.OnField) continue;
                if (!q.HadCarrier && !_startedWithShips[s]) continue; // a side of squadrons only: they are based, nothing to dock on
                if (ships)
                {
                    // a carrier still on the field is a berth, counting down or not; only ships that jumped took squadrons away (QA-153)
                    var c = q.Carrier >= 0 && Takes(_u[q.Carrier]) ? _u[q.Carrier] : BerthAtEnd(s);
                    if (c != null) { Dock(q, c); continue; }
                }
                q.End = UnitEnd.LostNoBerth; q.LeftTick = Tick;
                Emit(new SquadronLost(Tick, q.Id, UnitEnd.LostNoBerth), MaskOf(s));
            }
        }
    }
}
