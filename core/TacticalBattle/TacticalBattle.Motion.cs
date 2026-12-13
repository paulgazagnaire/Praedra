using Praedra.Core.Battle;
namespace Praedra.Core.TacticalBattle;

// Paths, steps, turns. rule: m7-battle-tactical §7 (movement and paths), §3 (speed and turn tables), §4.3 (multi-tile ships)
public sealed partial class TacticalBattle
{
    private int SublightNow(U u) => u.C.Sublight * (4 - Math.Min(u.Hits[3], 4)) / 4; // rule: m7-battle-tactical §3 (today's sublight damage, integer)

    /// <summary>Progress per tick = SpeedBase + SpeedPerSublight x sublight now; a group moves at its slowest member's. rule: m7-battle-tactical §3, §7.7</summary>
    private int SpeedOf(U u) => _p.SpeedBase + _p.SpeedPerSublight * SublightNow(u);

    private int Speed(U u)
    {
        int s = SpeedOf(u);
        return u.SpeedCap > 0 ? Math.Min(s, u.SpeedCap) : s;
    }

    private bool CanTurn(U u) => u.C.Maneuver > 0 && u.C.Footprint != Footprint.Ring7;

    /// <summary>One 60 degree turn: ceil(ceil(TurnTicks45 / maneuver) x 4 / 3), the octagon grid's rate per degree (Admiral, hex rulings). rule: m7-battle-tactical §3 (turn)</summary>
    private int TurnTicks(U u) => TurnTicksOf(u.C, _p);

    internal static int TurnTicksOf(TClass c, TacticalParams p)
    {
        int t45 = (p.TurnTicks45 + c.Maneuver - 1) / c.Maneuver;
        int t = (t45 * 4 + 2) / 3;
        var u = c;
        // Step 2b facing lever: big hulls turn slower (DEFAULT 100 percent). rule: m7-battle-tactical §3
        int pct = u.Size == SizeClass.Huge ? p.TurnTicksPercentHuge : u.Size == SizeClass.Large ? p.TurnTicksPercentLarge : 100;
        return Math.Max(1, (t * pct + 99) / 100);
    }

    private void MoveTick(U u)
    {
        if (u.Countdown >= 0) return; // counting down to jump: stays put
        if (u.NeedReplan && !u.Stepping && !u.Turning) { u.NeedReplan = false; Emit(new DebrisFound(Tick, u.Id), MaskOf(u.S)); Replan(u, false); } // newly known debris on the path (tick step 5)
        int gain = SublightNow(u) > 0 ? Speed(u) : 0;
        // engines shot to sublight 0 during a step: the step is called off, the ship stays on the tile it was leaving and frees the tile it had
        // claimed (a frozen half-step held that tile for good and walled a retreating ship in: step 6 marks, row 1d seed 69). rule: §3, §7.3
        if (u.Stepping && gain == 0) { CancelStep(u); return; }
        if (u.Stepping)
        {
            u.Progress += gain;
            if (u.Progress < u.StepCost) return;
            int carry = u.Progress - u.StepCost; // leftover progress carries into the next step. rule: m7-battle-tactical §3 (speed)
            CompleteStep(u);
            NextAction(u, carry, 0);
            return;
        }
        if (u.Turning)
        {
            if (--u.TurnLeft > 0) return;
            CompleteTurn(u);
            NextAction(u, 0, 0);
            return;
        }
        NextAction(u, gain, 0, true); // idle at the start of the tick: an action started now uses this tick
    }

    private void CompleteStep(U u)
    {
        foreach (var t in u.Tiles) if (_occ[_field.Idx(t)] == u.Id + 1) _occ[_field.Idx(t)] = 0;
        u.Anchor = u.StepTo;
        u.Tiles = Foot(u.C, u.Anchor, u.Facing);
        Unreserve(u);
        Mark(u);
        u.Stepping = false; u.Progress = 0;
        if (u.Backing) { u.Backing = false; u.ReplanAfterBack = true; u.PathIdx = u.Path.Count; return; }
        // the step was the path's next tile, unless the path was replaced during the step (a squadron's new order): then the new path is
        // walked from here, and a first tile that is not next to it re-plans (Ponytail-style guard; screen lead's Recall repro)
        if (u.PathIdx < u.Path.Count && u.Path[u.PathIdx] == u.Anchor) u.PathIdx++;
    }

    private void CancelStep(U u)
    {
        Unreserve(u);
        u.Stepping = false; u.Progress = 0; u.Backing = false;
        u.StepTo = u.Anchor;
    }

    private void CompleteTurn(U u)
    {
        foreach (var t in u.Tiles) if (_occ[_field.Idx(t)] == u.Id + 1) _occ[_field.Idx(t)] = 0;
        u.Facing = u.TurnTo;
        u.Tiles = Foot(u.C, u.Anchor, u.Facing);
        Unreserve(u);
        Mark(u);
        u.Turning = false;
    }

    private void NextAction(U u, int progress, int depth, bool fresh = false)
    {
        if (depth > 3) return;
        if (HeldNow(u)) return; // a held ship starts no step or turn by itself; one already started finishes. rule: m7-battle-tactical §15.2
        // after a hex astern the ship looks again for a forward path (it backs again only while it is still boxed in). rule: m7-battle-tactical §7.8
        if (u.ReplanAfterBack && u.PathIdx >= u.Path.Count && !u.Stepping) { u.ReplanAfterBack = false; Replan(u, false); }
        if (u.Backing && u.PathIdx < u.Path.Count && u.Path[u.PathIdx] == u.Anchor.Step(Dirs.Opposite(u.Facing)))
        {
            var bn = u.Path[u.PathIdx];
            var bfoot = Foot(u.C, bn, u.Facing);
            if (bfoot.Any(t => !_field.Open(t))) { Learn(u.S, bfoot); Emit(new DebrisFound(Tick, u.Id), MaskOf(u.S)); u.Backing = false; u.Path.Clear(); u.PathIdx = 0; return; }
            if (SublightNow(u) <= 0) return; // no engines, no step (it may still turn). rule: m7-battle-tactical §3
            if (!bfoot.All(t => FreeFor(u, t))) { Blocked(u); return; }
            u.Wait = 0; u.BlockedNoted = false;
            Reserve(u, bfoot.Where(t => !u.Tiles.Contains(t)).ToList());
            u.Stepping = true; u.StepFrom = u.Anchor; u.StepTo = bn;
            u.StepCost = _p.StepOrtho * Math.Max(1, _p.BackStepFactor); // half speed astern. rule: m7-battle-tactical §7.8
            u.Progress = progress;
            Emit(new BackingOut(Tick, u.Id), MaskOf(u.S));
            return;
        }
        if (u.PathIdx < u.Path.Count)
        {
            var n = u.Path[u.PathIdx];
            int d = Dirs.Of(u.Anchor, n);
            if (d < 0) { Replan(u, false); return; }
            bool sq = u.C.IsSquadron;
            if (sq) u.Facing = d; // squadrons turn instantly. rule: m7-battle-tactical §13.3
            bool turns = CanTurn(u);
            // ships face where they go: turn first, 60 degrees at a time. rule: m7-battle-tactical §7.3
            if (!sq && turns && u.Facing != d) { TryTurn(u, Dirs.TurnStep(u.Facing, d), fresh); return; }
            int fac = turns ? d : u.Facing;
            var foot = Foot(u.C, n, fac);
            // debris met on the way (the footprint): the side learns it, gets a notice, and the ship re-plans at once. rule: m7-battle-tactical §7.5
            if (foot.Any(t => !_field.Open(t)))
            {
                Learn(u.S, foot);
                Emit(new DebrisFound(Tick, u.Id), MaskOf(u.S));
                Replan(u, false);
                return;
            }
            // squadrons ignore other units (only debris and closed rows stop them). rule: m7-battle-tactical §4.7, §13.3
            if (SublightNow(u) <= 0) return; // no engines, no step: the ship stays and claims nothing (step 6 marks, row 1d seed 69). rule: §3
            bool ok = sq ? !Closed(n) : foot.All(t => FreeFor(u, t));
            if (!ok) { Blocked(u); return; }
            u.Wait = 0; u.BlockedNoted = false;
            if (!sq) Reserve(u, foot.Where(t => !u.Tiles.Contains(t)).ToList());
            u.Stepping = true; u.StepFrom = u.Anchor; u.StepTo = n;
            u.StepCost = _p.StepOrtho; // every hex step costs the same. rule: m7-battle-tactical §2.3
            u.Progress = progress;
            if (u.Progress >= u.StepCost) { int c = u.Progress - u.StepCost; CompleteStep(u); NextAction(u, c, depth + 1); }
            return;
        }
        if (u.Kind == OrderKind.Move)
        {
            if (u.Waypoints.Count > 0 && u.LegPlanned)
            {
                // short of its last goal because a ship of its own side is passing over it: wait and plan again, do not end beside it (Admiral
                // on #610: an order outranks what the engine arranges; the screen's Writ ended one hex off while an attacking Mandate crossed
                // its tile). A goal held by a parked ship or an enemy still ends at the nearest tile. rule: m7-battle-tactical §7.5
                if (u.Waypoints.Count == 1 && !u.C.IsSquadron && u.Anchor != u.Waypoints[0])
                {
                    if (GoalPassing(u, u.Waypoints[0])) { u.WaitedForGoal = true; Blocked(u); return; }
                    if (u.WaitedForGoal)
                    {
                        // it waited and the goal has cleared: plan the leg again and go on if it now leads somewhere
                        u.WaitedForGoal = false;
                        PlanLeg(u, false);
                        if (u.PathIdx < u.Path.Count) { NextAction(u, progress, depth + 1, fresh); return; }
                    }
                }
                u.Waypoints.RemoveAt(0); u.LegPlanned = false;
            }
            if (u.Waypoints.Count > 0)
            {
                PlanLeg(u, false);
                NextAction(u, progress, depth + 1, fresh);
                return;
            }
        }
        // at the last waypoint: turn to the ordered facing. rule: m7-battle-tactical §7.6
        if (!u.C.IsSquadron && u.FinalFacing >= 0 && u.FinalFacing != u.Facing && CanTurn(u)) { TryTurn(u, Dirs.TurnStep(u.Facing, u.FinalFacing), fresh); return; }
        if (u.Kind == OrderKind.Move) { u.Kind = OrderKind.None; u.SpeedCap = 0; u.FinalFacing = -1; }
    }

    /// <summary>The goal's footprint holds a capital ship of the unit's own side that is on its way somewhere else (moving, turning or with path
    /// left) and is not itself waiting for its own goal: of two ships waiting on each other one goes on (T118b, Ponytail on #609).
    /// rule: m7-battle-tactical §7.5</summary>
    private bool GoalPassing(U u, Tile goal)
    {
        var foot = Foot(u.C, goal, u.FinalFacing >= 0 ? u.FinalFacing : u.Facing);
        foreach (var o in _u)
            if (o != u && o.S == u.S && o.OnField && !o.C.IsSquadron && !o.WaitedForGoal && (o.Moving || o.Turning || o.PathIdx < o.Path.Count) && o.Tiles.Any(foot.Contains))
                return true;
        return false;
    }

    /// <summary>Starts a 60 degree turn; a turn started by a unit that was idle at the start of the tick counts this tick (as a step does). rule: m7-battle-tactical §3 (turn)</summary>
    private void TryTurn(U u, int nf, bool fresh)
    {
        var foot = Foot(u.C, u.Anchor, nf);
        // an Edict pivots on its middle tile: the two new end tiles must be free. rule: m7-battle-tactical §4.3
        if (!foot.All(t => FreeFor(u, t))) { Blocked(u); return; }
        u.Wait = 0; u.BlockedNoted = false;
        Reserve(u, foot.Where(t => !u.Tiles.Contains(t)).ToList());
        u.Turning = true; u.TurnFrom = u.Facing; u.TurnTo = nf; u.TurnTotal = u.TurnLeft = TurnTicks(u);
        if (fresh) u.TurnLeft--;
    }

    /// <summary>Waits; after WaitTicks plans again treating every seen capital ship as blocking; if no way, holds and tries every WaitTicks. rule: m7-battle-tactical §7.5</summary>
    private void Blocked(U u)
    {
        if (++u.Wait < _p.WaitTicks) return;
        u.Wait = 0;
        Replan(u, true);
        if (u.PathIdx >= u.Path.Count && !u.BlockedNoted && u.Kind != OrderKind.None)
        {
            u.BlockedNoted = true;
            Emit(new PathBlocked(Tick, u.Id), MaskOf(u.S));
        }
    }

    private void Replan(U u, bool blockAll)
    {
        // a squadron's Attack, Defend and Recall re-plan through their own planners (the destination is dropped so they choose afresh); without
        // this a squadron whose path broke kept a destination it never reached (screen lead's Recall repro). rule: m7-battle-tactical §13.3, §13.4
        if (u.C.IsSquadron && u.Kind is OrderKind.Attack or OrderKind.Defend or OrderKind.Recall)
        {
            u.Path.Clear(); u.PathIdx = 0;
            u.Dest = u.Stepping ? u.StepTo : u.Anchor;
            PlanSquadron(u);
            return;
        }
        switch (u.Kind)
        {
            case OrderKind.Move: if (u.Waypoints.Count > 0) PlanLeg(u, blockAll); else { u.Path.Clear(); u.PathIdx = 0; } break;
            case OrderKind.Attack: u.Path.Clear(); u.PathIdx = 0; u.HasPlanAim = false; AttackPlan(u, blockAll); break;
            case OrderKind.Retreat: PlanRetreat(u, blockAll); break;
            default: u.Path.Clear(); u.PathIdx = 0; break;
        }
    }

    private void PlanLeg(U u, bool blockAll)
    {
        u.LegPlanned = true;
        // a squadron's last leg ends on a tile with room for its side (taken since the order: the nearest with room). rule: m7-battle-tactical §4.6
        if (u.C.IsSquadron && u.Waypoints.Count == 1 && !HasRoom(u, u.Waypoints[0])) u.Waypoints[0] = RoomTile(u, u.Waypoints[0]);
        var goal = u.Waypoints[0];
        var direct = FindPath(u, t => t == goal, goal, blockAll);
        var path = direct ?? Nearest(u, goal, blockAll);
        if (direct is { Count: > 0 } && u.Waypoints.Count == 1 && u.FinalFacing >= 0 && _p.ArriveTurned && CanTurn(u))
        {
            // the last leg of a move with an arrival facing: end with a step in that facing where the path allows, so the ship arrives turned.
            // rule: m7-battle-tactical §7.6 (arrive turned, round 2c)
            int f = u.FinalFacing;
            var turned = TurnedPath(u, t => t == goal, _ => f, null, blockAll, goal.Step(Dirs.Opposite(f)));
            // on hexes the comparison counts turns too: a turned path that only adds turns (a zigzag to end on the right step) is not taken.
            // Taken when its steps and turns take no longer than the direct path's plus its final turn, plus the detour allowance.
            if (turned != null && PathTime(u, turned, f) <= PathTime(u, direct, f) + (long)_p.ArriveTurnedDetourSteps * StepTicks(u)) path = turned;
        }
        SetPath(u, path);
        if (direct == null && u.Anchor != goal) BackPlan(u, t => t == goal, goal);
    }

    /// <summary>The escape hatch (Admiral on QA-154 A): a ship that needs to move and has no forward path to its goal looks for one that may
    /// also back straight astern (at half speed, facing kept). When that path starts with a hex astern, the ship backs that one hex, then plans
    /// again; when it starts forward, the ship goes forward up to where it would back, then plans again. Never when a forward path exists.
    /// Player and computer alike, automatically, with the notice BackingOut. rule: m7-battle-tactical §7.8</summary>
    private void BackPlan(U u, Func<Tile, bool> isGoal, Tile? heur)
    {
        if (u.C.IsSquadron || u.C.Footprint == Footprint.Ring7 || SublightNow(u) <= 0) return;
        var ext = FindPathBack(u, isGoal, heur);
        if (ext == null || ext.Count == 0) return;
        if (ext[0].Back)
        {
            SetPath(u, new List<Tile> { ext[0].T });
            u.Backing = true;
            return;
        }
        var fwd = ext.TakeWhile(x => !x.Back).Select(x => x.T).ToList();
        if (fwd.Count == ext.Count) return; // all forward: a forward path existed after all
        SetPath(u, fwd);
        u.ReplanAfterBack = true; // at the end of the forward part, plan again (and back from there)
    }

    /// <summary>As <see cref="FindPath"/> on the side's knowledge, with one more move: a hex straight astern, facing kept, costing
    /// BackStepFactor forward steps. Each step of the result says whether it is astern. rule: m7-battle-tactical §7.8</summary>
    private List<(Tile T, bool Back)>? FindPathBack(U u, Func<Tile, bool> isGoal, Tile? heur)
    {
        PathSearches++;
        var ships = ShipBlocks(u, false);
        int n = _occ.Length, D = Dirs.Count;
        var memo = new sbyte[n]; // the goal test once per tile, as in FindPath
        bool Goal(Tile t) { int i = _field.Idx(t); if (memo[i] == 0) { PathGoalTests++; memo[i] = isGoal(t) ? (sbyte)1 : (sbyte)2; } return memo[i] == 1; }
        var gs = new long[n * D]; Array.Fill(gs, long.MaxValue);
        var parent = new int[n * D]; Array.Fill(parent, -1);
        var back = new bool[n * D];
        var closed = new bool[n * D];
        var q = new PriorityQueue<int, (long, long, int, int)>();
        int si = _field.Idx(u.Anchor), s0 = si * D + u.Facing;
        gs[s0] = 0;
        q.Enqueue(s0, (H(u.Anchor, heur), H(u.Anchor, heur), SIdx(u.S, si), 0));
        long backCost = (long)_p.StepOrtho * Math.Max(1, _p.BackStepFactor);
        while (q.Count > 0)
        {
            int st = q.Dequeue();
            if (closed[st]) continue;
            closed[st] = true; PathStates++;
            int pi = st / D, hd = st % D;
            var p = _field.At(pi);
            if (pi != si && Goal(p))
            {
                var res = new List<(Tile, bool)>();
                for (int k = st; k != s0; k = parent[k]) res.Add((_field.At(k / D), back[k]));
                res.Reverse();
                return res;
            }
            for (int k = 0; k <= D; k++)
            {
                int d; Tile nt; long cost; bool bk = k == D;
                if (bk)
                {
                    d = hd; nt = p.Step(Dirs.Opposite(hd)); cost = backCost;
                    if (!_field.In(nt) || !Foot(u.C, nt, hd).All(t => t == p || Foot(u.C, p, hd).Contains(t) || Passable(u, t, ships))) continue;
                }
                else
                {
                    d = SDir(u.S, k); nt = p.Step(d); cost = _p.StepOrtho;
                    if (!_field.In(nt) || !EdgeOk(u, p, nt, d, ships) || !SweepOk(u, p, hd, d, ships)) continue;
                    if (DeadEnd(u, nt, d) && !Goal(nt)) continue;
                    cost += (long)Dirs.TurnsBetween(hd, d) * TurnTicks(u) * Math.Max(1, Speed(u)); // a turn costs its time in progress points
                }
                int ns = _field.Idx(nt) * D + d;
                if (closed[ns]) continue;
                long ng = gs[st] + cost;
                if (ng >= gs[ns]) continue;
                gs[ns] = ng; parent[ns] = st; back[ns] = bk;
                long h = H(nt, heur);
                q.Enqueue(ns, (ng + h, h, SIdx(u.S, _field.Idx(nt)), k));
            }
        }
        return null;
    }

    /// <summary>
    /// Arrive turned: the cheapest path that ends with one step into a goal tile g in the direction facingAt(g), from a tile p that is not
    /// inReach (when given). Null when there is none. Ties as <see cref="FindPath"/>; the step out of p is the first direction N to NW that fits.
    /// rule: m7-battle-tactical §7.6, §11 (Attack, arrive turned; round 2c)
    /// </summary>
    private List<Tile>? TurnedPath(U u, Func<Tile, bool> goal, Func<Tile, int> facingAt, Func<Tile, bool>? inReach, bool blockAll, Tile? heur = null)
    {
        var ships = ShipBlocks(u, blockAll);
        var memo = new sbyte[_occ.Length]; // goal(g) once per tile: each tile is a neighbour of six others
        bool Goal(Tile g) { int i = _field.Idx(g); if (memo[i] == 0) { PathGoalTests++; memo[i] = goal(g) ? (sbyte)1 : (sbyte)2; } return memo[i] == 1; }
        int Into(Tile p)
        {
            if (inReach != null && inReach(p)) return -1;
            for (int k = 0; k < Dirs.Count; k++)
            {
                int d = SDir(u.S, k);
                var g = p.Step(d);
                if (_field.In(g) && Goal(g) && facingAt(g) == d && EdgeOk(u, p, g, d, ships)) return d;
            }
            return -1;
        }
        // the approach never passes through a goal tile before its last step (on hexes the cheapest turned path could otherwise run through the
        // goal, step past it and come back). rule: m7-battle-tactical §7.6
        List<Tile>? path = Into(u.Anchor) >= 0 ? new List<Tile>() : FindPath(u, p => Into(p) >= 0, heur, blockAll, goal);
        if (path == null) return null;
        var last = path.Count > 0 ? path[^1] : u.Anchor;
        path.Add(last.Step(Into(last)));
        return path;
    }

    /// <summary>Ticks for one hex step at the unit's speed now (the planner's estimate; at least 1).</summary>
    private long StepTicks(U u) => Math.Max(1, ((long)_p.StepOrtho + Math.Max(1, SpeedOf(u)) - 1) / Math.Max(1, SpeedOf(u)));

    /// <summary>The planner's time for a path: its steps at today's speed plus every turn on the way (into each step's direction, then to
    /// <paramref name="final"/> at the end). rule: m7-battle-tactical §7.6 (hexes)</summary>
    private long PathTime(U u, List<Tile> path, int final)
    {
        long t = 0; int f = u.Facing; var at = u.Anchor;
        foreach (var nt in path)
        {
            int d = Dirs.Of(at, nt);
            t += (long)Dirs.TurnsBetween(f, d) * TurnTicks(u) + StepTicks(u);
            f = d; at = nt;
        }
        return t + (long)Dirs.TurnsBetween(f, final) * TurnTicks(u);
    }

    /// <summary>Path cost from the unit's anchor: 1,200 a hex step. rule: m7-battle-tactical §2.3</summary>
    private long PathCost(U u, List<Tile> path) => (long)path.Count * _p.StepOrtho;

    private void SetPath(U u, List<Tile>? path)
    {
        u.Backing = false; u.ReplanAfterBack = false;
        u.Path = path ?? new List<Tile>();
        u.PathIdx = 0;
        // a squadron's room is counted where its move ends. rule: m7-battle-tactical §4.6
        if (u.C.IsSquadron)
            u.Dest = u.Kind == OrderKind.Move && u.Waypoints.Count > 0 ? u.Waypoints[^1] : u.Path.Count > 0 ? u.Path[^1] : u.Stepping ? u.StepTo : u.Anchor;
    }

    private void Learn(int s, IEnumerable<Tile> tiles)
    {
        foreach (var t in tiles) if (_field.IsDebris(t)) _knownDebris[s][_field.Idx(t)] = true;
    }

    // ------------------------------------------------------------------ path search. rule: m7-battle-tactical §7.1

    /// <summary>Tiles a planner must avoid for u: capital ships it can see (own always), only stationary ones unless blockAll.</summary>
    private bool[] ShipBlocks(U u, bool blockAll)
    {
        var b = new bool[_occ.Length];
        if (u.C.IsSquadron) return b; // squadrons ignore other units. rule: m7-battle-tactical §4.7
        foreach (var o in _u)
        {
            if (o == u || !o.OnField || o.C.IsSquadron) continue;
            if (o.S != u.S && !_seen[u.S][o.Id]) continue;
            if (!blockAll && o.Moving) continue;
            foreach (var t in o.Tiles) if (_field.In(t)) b[_field.Idx(t)] = true;
        }
        return b;
    }

    private bool Passable(U u, Tile t, bool[] ships) =>
        _field.In(t) && !_knownDebris[u.S][_field.Idx(t)] && !ships[_field.Idx(t)] && !Closed(t);

    /// <summary>Can u's anchor go from p to n (direction d) as far as the side knows. Edict: n, n + d and p − d (its pivot when turning to d); harvester: the 7 hexes at n. rule: m7-battle-tactical §7.1, §4.3</summary>
    private bool EdgeOk(U u, Tile p, Tile n, int d, bool[] ships)
    {
        if (!Passable(u, n, ships)) return false;
        switch (u.C.Footprint)
        {
            case Footprint.Line3:
                return Passable(u, n.Step(d), ships) && Passable(u, p.Step(Dirs.Opposite(d)), ships);
            case Footprint.Ring7:
                for (int k = 0; k < Dirs.Count; k++) if (!Passable(u, n.Step(k), ships)) return false;
                return true;
            default: return true;
        }
    }

    /// <summary>An Edict turning on p from heading `from` to `to` passes every 60 degree facing between them (the shorter way, 180 clockwise):
    /// each pose's two end tiles must be passable, not only the last one's (the planner must not plan a turn the ship cannot make: an Edict
    /// nose-in at the field's edge planned a 180 degree turn through an off-field pose and waited for it for 15 minutes, QA-154).
    /// rule: m7-battle-tactical §4.3, §7.1</summary>
    private bool SweepOk(U u, Tile p, int from, int to, bool[] ships)
    {
        if (u.C.Footprint != Footprint.Line3) return true;
        for (int f = Dirs.TurnStep(from, to); f != to; f = Dirs.TurnStep(f, to))
            if (!Passable(u, p.Step(f), ships) || !Passable(u, p.Step(Dirs.Opposite(f)), ships)) return false;
        return true;
    }

    /// <summary>An Edict pose that the field's shape alone leaves no way out of: its next tile ahead and both 60 degree turns need tiles off the
    /// field (28 such poses on a 30 field). A path never passes through one and ends in one only on its goal tile (QA-154: an Edict driven
    /// nose-in into the edge could never move again). rule: m7-battle-tactical §4.3, §7.1</summary>
    private bool DeadEnd(U u, Tile a, int f)
    {
        if (u.C.Footprint != Footprint.Line3) return false;
        bool Pose(Tile c, int g) => _field.In(c) && _field.In(c.Step(g)) && _field.In(c.Step(Dirs.Opposite(g)));
        return !Pose(a.Step(f), f) && !Pose(a, (f + 1) % Dirs.Count) && !Pose(a, (f + Dirs.Count - 1) % Dirs.Count);
    }

    /// <summary>
    /// Cheapest chain of hex steps (1,200 each) to a goal tile; A* with the exact heuristic (hex steps x 1,200) when a goal tile is given, else
    /// Dijkstra; ties: cost, heuristic, storage index; neighbours N, NE, SE, S, SW, NW. Null when none. rule: m7-battle-tactical §7.1
    /// </summary>
    private List<Tile>? FindPath(U u, Func<Tile, bool> isGoal, Tile? heur, bool blockAll, Func<Tile, bool>? avoid = null)
    {
        if (isGoal(u.Anchor)) return new List<Tile>();
        PathSearches++;
        var ships = ShipBlocks(u, blockAll);
        // the fewest steps; among those the fewest 60-degree turns (a hex field has many shortest paths, and every zigzag costs a large ship
        // two turns); then the side-relative tile and direction order. A state is a tile and the heading the ship arrives with.
        // rule: m7-battle-tactical §7.1 (hexes)
        int n = _occ.Length, D = Dirs.Count;
        // the goal test depends on the tile only and is dear (an attack's reach and line tests): asked once per tile, not once per heading
        var memo = new sbyte[n];
        bool Goal(Tile t) { int i = _field.Idx(t); if (memo[i] == 0) { PathGoalTests++; memo[i] = isGoal(t) ? (sbyte)1 : (sbyte)2; } return memo[i] == 1; }
        var gs = new long[n * D]; Array.Fill(gs, long.MaxValue);
        var gt = new int[n * D];
        var parent = new int[n * D]; Array.Fill(parent, -1);
        var closed = new bool[n * D];
        var q = new PriorityQueue<int, (long, int, long, int, int)>();
        int si = _field.Idx(u.Anchor);
        int s0 = si * D + u.Facing;
        gs[s0] = 0;
        q.Enqueue(s0, (H(u.Anchor, heur), 0, H(u.Anchor, heur), SIdx(u.S, si), 0));
        while (q.Count > 0)
        {
            int st = q.Dequeue();
            if (closed[st]) continue;
            closed[st] = true; PathStates++;
            int pi = st / D, hd = st % D;
            var p = _field.At(pi);
            if (pi != si && Goal(p)) return TraceStates(parent, st, s0);
            for (int k = 0; k < D; k++)
            {
                int d = SDir(u.S, k);
                var nt = p.Step(d);
                if (!_field.In(nt)) continue;
                int ni = _field.Idx(nt), ns = ni * D + d;
                if (closed[ns] || (avoid != null && avoid(nt)) || !EdgeOk(u, p, nt, d, ships) || !SweepOk(u, p, hd, d, ships)) continue;
                if (DeadEnd(u, nt, d) && !Goal(nt)) continue; // DeadEnd first: false at once for every ship but an Edict
                long ng = gs[st] + _p.StepOrtho;
                int nturn = gt[st] + Dirs.TurnsBetween(hd, d);
                if (ng > gs[ns] || (ng == gs[ns] && nturn >= gt[ns])) continue;
                gs[ns] = ng; gt[ns] = nturn; parent[ns] = st;
                long h = H(nt, heur);
                q.Enqueue(ns, (ng + h, nturn, h, SIdx(u.S, ni), k));
            }
        }
        return null;
    }

    private List<Tile> TraceStates(int[] parent, int gs, int s0)
    {
        var idx = new List<int>();
        for (int i = gs; i != s0; i = parent[i]) idx.Add(i / Dirs.Count);
        idx.Reverse();
        return idx.Select(_field.At).ToList();
    }

    // ---- side-relative tie-breaks: every tie between equal choices is broken the same way for both sides, seen from each side's own edge
    // (the south side's choices are the north side's turned 180 degrees), so a mirror battle is a mirror. rule: m7-battle-tactical §7.1 (hexes)

    /// <summary>A tile index as side s ranks it in ties: the north side's own order, the south side's turned 180 degrees.</summary>
    private int SIdx(int s, int idx) => _north[s] ? idx : _field.Size - 1 - idx;

    /// <summary>The k-th direction side s tries in ties: N first for the north side, S first for the south side.</summary>
    private int SDir(int s, int k) => _north[s] ? k : (k + 3) % Dirs.Count;

    /// <summary>Tile order as side s ranks it in ties (see <see cref="SIdx"/>).</summary>
    private long SOrder(int s, Tile t) => Field.Order(_north[s] ? t : -t);

    private long H(Tile t, Tile? goal) => goal is Tile gl ? (long)_p.StepOrtho * Field.Steps(t, gl) : 0;

    /// <summary>When the goal cannot be reached: the reachable tile nearest it (distance, then path cost, then tile order), searched over tile and
    /// heading like <see cref="FindPath"/> so an Edict's turns are ones it can make (QA-154). rule: m7-battle-tactical §7.1 (T11)</summary>
    private List<Tile>? Nearest(U u, Tile goal, bool blockAll)
    {
        PathSearches++;
        var ships = ShipBlocks(u, blockAll);
        int n = _occ.Length, D = Dirs.Count;
        var g = new long[n * D]; Array.Fill(g, long.MaxValue);
        var parent = new int[n * D]; Array.Fill(parent, -1);
        var closed = new bool[n * D];
        var q = new PriorityQueue<int, (long, int)>();
        int si = _field.Idx(u.Anchor), s0 = si * D + u.Facing;
        g[s0] = 0; q.Enqueue(s0, (0, SIdx(u.S, si)));
        int best = s0; long bd = Field.Dist2(u.Anchor, goal), bg = 0;
        while (q.Count > 0)
        {
            int st = q.Dequeue();
            if (closed[st]) continue;
            closed[st] = true; PathStates++;
            int pi = st / D, hd = st % D;
            var p = _field.At(pi);
            long dd = Field.Dist2(p, goal);
            if (dd < bd || (dd == bd && g[st] < bg)) { best = st; bd = dd; bg = g[st]; }
            for (int k = 0; k < D; k++)
            {
                int d = SDir(u.S, k);
                var nt = p.Step(d);
                if (!_field.In(nt)) continue;
                int ni = _field.Idx(nt), ns = ni * D + d;
                if (closed[ns] || !EdgeOk(u, p, nt, d, ships) || !SweepOk(u, p, hd, d, ships) || DeadEnd(u, nt, d)) continue;
                long ng = g[st] + _p.StepOrtho;
                if (ng >= g[ns]) continue;
                g[ns] = ng; parent[ns] = st; q.Enqueue(ns, (ng, SIdx(u.S, ni)));
            }
        }
        return best / D == si ? new List<Tile>() : TraceStates(parent, best, s0);
    }

    private void PlanRetreat(U u, bool blockAll)
    {
        // the chosen edge tile, else the nearest edge tile by path cost (also when the chosen one cannot be reached). rule: m7-battle-tactical §14.3
        List<Tile>? p = null;
        // known debris on the chosen tile drops it at once; a way blocked by ships is retried: the ship goes as near as it can and plans again on
        // each beat, and only after EdgeRetryBeats failed plans leaves by any edge (Ponytail on #585: one parked ship used to drop it for good)
        if (u.HasEdge && _knownDebris[u.S][_field.Idx(u.Edge)]) u.HasEdge = false;
        if (u.HasEdge) p = FindPath(u, t => t == u.Edge, u.Edge, blockAll);
        if (u.HasEdge && p == null && !blockAll)
        {
            if (++u.EdgeTries >= _p.EdgeRetryBeats) u.HasEdge = false; // no way to the chosen edge for long: any edge
            else { SetPath(u, Nearest(u, u.Edge, blockAll)); return; }
        }
        if (p != null) u.EdgeTries = 0;
        SetPath(u, p ?? FindPath(u, t => _field.IsEdge(t), null, blockAll) ?? new List<Tile>());
        if (p == null && u.Path.Count == 0 && !AtExit(u)) BackPlan(u, t => _field.IsEdge(t) && (!u.HasEdge || t == u.Edge), u.HasEdge ? u.Edge : null);
    }
}
