using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

// Events out, side views, the observer view, the reach preview and the state hash. rule: m7-battle-tactical §18
public sealed partial class TacticalBattle
{
    // Event masks: bit 0 the Hand, bit 1 the Collective, bit 2 the observer.
    private const int ObserverBit = 4;

    private static int MaskOf(int s) => (1 << s) | ObserverBit;

    private void Emit(TacticalEvent e, int mask)
    {
        if (!_setup.KeepEvents && e is not BattleEnded) return;
        _events.Add((e, mask));
    }

    /// <summary>
    /// The events since the last drain for this reader, in order. With a side: only what that side may know (an unseen shooter shows as -1);
    /// with null: everything (observer). rule: m7-battle-tactical §18.4
    /// </summary>
    public IReadOnlyList<TacticalEvent> DrainEvents(Side? side)
    {
        int c = side is Side s ? Si(s) : 2;
        int bit = side is Side s2 ? 1 << Si(s2) : ObserverBit;
        var list = new List<TacticalEvent>();
        for (int i = _cursor[c]; i < _events.Count; i++) if ((_events[i].Mask & bit) != 0) list.Add(_events[i].E);
        _cursor[c] = _events.Count;
        return list;
    }

    // ------------------------------------------------------------------ views. rule: m7-battle-tactical §18.2, §18.3

    private UnitView ViewOf(U u, bool full, int viewer = -1, bool observer = false)
    {
        bool fs = _flagship.TryGetValue((u.S, u.Fleet), out int f) && f == u.Id;
        var v = new UnitView
        {
            Id = u.Id, ClassName = u.C.Name, Side = SideOf(u.S), IsSquadron = u.C.IsSquadron, Anchor = u.Anchor, Facing = u.Facing,
            Tiles = u.Tiles.ToList(), Hull = u.Hull, HullMax = u.HullMax, Shield = u.Shield, ShieldMax = ShieldMaxOf(u),
            StepFrom = u.Stepping ? u.StepFrom : u.Anchor, StepTo = u.Stepping ? u.StepTo : u.Anchor,
            StepPermille = u.Stepping && u.StepCost > 0 ? Math.Min(999, u.Progress * 1000 / u.StepCost) : 0,
            TurnFrom = u.Turning ? u.TurnFrom : u.Facing, TurnTo = u.Turning ? u.TurnTo : u.Facing,
            TurnPermille = u.Turning && u.TurnTotal > 0 ? Math.Min(999, (u.TurnTotal - u.TurnLeft) * 1000 / u.TurnTotal) : 0,
            IsFlagship = fs,
            // specials, seen by both sides: a field that is on, a jump spooling up, a Hold beam on or off. rule: m7-battle-tactical §15, §18.2
            Interdicting = u.Interdicting, CountdownTicksLeft = u.Countdown,
            WaitingForWing = u.Countdown == 0 && u.JumpWait > 0 && !u.JumpNow,
            HeldBy = u.HeldBy < 0 || !_u[u.HeldBy].OnField ? -1 : observer || u.S != viewer || _seen[viewer][u.HeldBy] ? u.HeldBy : -2,
            Holding = u.Holding,
            // a seen squadron's craft are what the eye counts (Admiral, screen lead's Step 3). rule: m7-battle-tactical §18.2
            Craft = u.C.IsSquadron ? Craft(u) : 0,
        };
        if (!full) return v;
        var reach = new int[4];
        var fire = new long[4];
        foreach (var b in u.C.Batteries)
        {
            int guns = TacticalMath.GunsActive(b, u.Hits[1]);
            if (guns <= 0) continue;
            reach[(int)b.Arc] = Math.Max(reach[(int)b.Arc], b.Reach);
            // the played-battle scale applies, as it does to every shot (TacticalDamagePercent, §10.8)
            fire[(int)b.Arc] += guns * b.ShotMilli * _p.TacticalDamagePercent / 100 / Math.Max(1, b.Reload);
        }
        return v with
        {
            FirepowerMilli = fire,
            Own = true, Hits = u.Hits.ToArray(), Behaviour = u.Beh, Order = u.Kind, OrderTarget = u.Target, SelfDefence = u.SelfDefence || u.HasPost || (u.Auto && u.Kind == OrderKind.Move && !u.C.IsSquadron), OrderAuto = u.Auto && u.Kind != OrderKind.None, Waypoints = u.Waypoints.ToList(),
            Path = u.Path.Skip(u.PathIdx).ToList(), Reach = reach, Sight = u.C.Sight,
            // fighters. rule: m7-battle-tactical §13, §18.2
            Wing = u.C.IsSquadron ? u.Wing : -1, Docked = u.Docked, Carrier = u.Carrier, TorpedoesLeft = u.Torps,
            DockedSquadrons = IsCarrier(u) ? _u.Where(q => q.Docked && q.InBattle && q.Carrier == u.Id).Select(q => q.Id).ToList() : null,
            LaunchTicksLeft = u.LaunchLeft, DockTicksLeft = u.DockLeft,
            StrandedIfLeaves = IsCarrier(u) ? Stranded(u.S, u) : 0,
        };
    }

    /// <summary>Side s is told half h's next-row countdown: its own always; the other's while one of its units stands on the row that closes
    /// next, or while that half is closing (a row every ClosingStepTicks, which anyone sees happen) (Admiral, QA-154). rule: m7-battle-tactical §18.2</summary>
    private bool CloseSeen(int s, int h) => s == h || _closingActive[h] || OnNextRow(s, h);

    private int TicksToClose(int s)
    {
        if (!_attacker[s] || !_p.ClosingField || _closed[s] >= _field.Radius) return -1;
        int quiet = QuietOf(s);
        if (_p.ClosingPausedByInterdiction && InterdictedNow(s)) return _p.ClosingQuietTicks; // held full while an enemy field is on
        if (quiet < _p.ClosingQuietTicks) return _p.ClosingQuietTicks - quiet;
        int k = (quiet - _p.ClosingQuietTicks) % _p.ClosingStepTicks;
        return k == 0 ? _p.ClosingStepTicks : _p.ClosingStepTicks - k;
    }

    private List<Tile> ZoneOf(int s) => _field.Tiles.Where(t => InZone(s, t, _zoneDepth[s])).ToList();

    /// <summary>A snapshot of what one side may know: own units in full, seen enemies (no orders), markers, known debris. rule: m7-battle-tactical §18.2</summary>
    public SideView View(Side side)
    {
        int s = Si(side);
        bool def = _setup.Owner is Side o && Si(o) == s;
        return new SideView
        {
            Side = side, Tick = Tick, Phase = Phase, D = _field.D, IsDefender = def, IsAttacker = _attacker[s], EnemyDefends = !def && _setup.Owner != null, North = _north[s],
            Zone = ZoneOf(s),
            KnownDebris = _field.DebrisTiles.Where(t => _knownDebris[s][_field.Idx(t)]).ToList(),
            Own = _u.Where(u => u.S == s && u.InBattle).Select(u => ViewOf(u, true, s)).ToList(), // docked squadrons included
            StrandedNow = Stranded(s, (HashSet<int>?)null),
            Enemies = _u.Where(u => u.S != s && u.OnField && _seen[s][u.Id]).Select(u => ViewOf(u, false, s)).ToList(),
            Markers = _markers[s].Values.ToList(),
            ClosedRows = new[] { _closed[Hand], _closed[Coll] },
            // only this side's own closing clock: the enemy's quiet time would tell when it last fired (Admiral, screen lead's Step 3)
            TicksToClose = new[] { CloseSeen(s, Hand) ? TicksToClose(Hand) : -1, CloseSeen(s, Coll) ? TicksToClose(Coll) : -1 },
            HidingEnded = _hidingEnded,
            // one entry at most: the nearest live enemy field (TrapHint). rule: m7-battle-tactical §15.4
            Interdicted = _trapUnit[s] < 0 ? Array.Empty<InterdictionHint>()
                : new[] { new InterdictionHint(_seen[s][_trapUnit[s]] ? _trapUnit[s] : -1, _trapHint[s], _trapTick[s]) },
        };
    }

    /// <summary>A ship's shield pool: the class pool scaled by its starting hull ratio. rule: m7-battle-tactical §10.9</summary>
    private static long ShieldMaxOf(U u) => u.C.ShieldPoolMilli * u.HullRatio / Milli.One;

    /// <summary>Everything, both sides, every unit in full under Own (fog off, two computer admirals). Never for an admiral. rule: m7-battle-tactical §18.3</summary>
    public SideView ObserverView() => new()
    {
        Side = null, Tick = Tick, Phase = Phase, D = _field.D, IsDefender = false, IsAttacker = false, North = false,
        Zone = Array.Empty<Tile>(),
        KnownDebris = _field.DebrisTiles.ToList(),
        Own = _u.Where(u => u.InBattle).Select(u => ViewOf(u, true, -1, true)).ToList(),
        Enemies = Array.Empty<UnitView>(),
        Markers = _markers[Hand].Values.Concat(_markers[Coll].Values).ToList(),
        ClosedRows = new[] { _closed[Hand], _closed[Coll] },
        TicksToClose = new[] { TicksToClose(Hand), TicksToClose(Coll) },
        HidingEnded = _hidingEnded,
        Interdicted = _u.Where(u => u.OnField && u.Interdicting && u.FieldLive).Select(u => new InterdictionHint(u.Id, u.Hint, u.HintTick)).ToList(),
    };

    /// <summary>
    /// The tiles this side sees right now: within a unit's sight radius of any tile of its footprint with a line clear of debris, or next to one
    /// of them (§6.4), as <c>Sees</c> measures it (a big ship sees from every tile it covers). An enemy on such a tile is shown unless it hides
    /// (passive and quiet, §6.3); the tiles of every enemy the side sees are in it too (a firer revealed by its shots, §6.7; hiding ended, §17.2a).
    /// For the screen's fog shading; read-only. rule: m7-battle-tactical §6, §18.2
    /// </summary>
    public IReadOnlyList<Tile> SightTiles(Side side)
    {
        int s = Si(side);
        var seen = new bool[_field.Tiles.Max(t => _field.Idx(t)) + 1];
        foreach (var v in _u)
        {
            if (v.S != s || !v.OnField) continue;
            int r = v.C.Sight;
            foreach (var o in v.Tiles) // every footprint tile sees (QA-151 for big ships, main)
                for (int dy = -r - 1; dy <= r + 1; dy++)
                    for (int dx = -r - 1; dx <= r + 1; dx++)
                    {
                        var t = new Tile(o.X + dx, o.Y + dy);
                        if (!_field.In(t)) continue;
                        int i = _field.Idx(t);
                        if (seen[i]) continue;
                        if (Field.Steps(o, t) <= 1 || (Field.Within(o, t, r) && _field.Clear(o, t))) seen[i] = true;
                    }
        }
        // an enemy the side sees outside its sight (revealed by its own gunfire, or after hiding has ended) lights the tiles it stands on. rule: §6.7, §17.2a
        foreach (var e in _u)
            if (e.S != s && e.OnField && _seen[s][e.Id])
                foreach (var t in e.Tiles) if (_field.In(t)) seen[_field.Idx(t)] = true;
        var list = new List<Tile>();
        foreach (var t in _field.Tiles) if (seen[_field.Idx(t)]) list.Add(t);
        return list;
    }

    /// <summary>
    /// For the order help on screen: per side of the ship (fore, aft, port, starboard), the tiles its batteries would reach from that anchor and facing
    /// with a line clear of the debris its side knows, and the known enemies (seen or marked) that would be within sight there. rule: m7-battle-tactical §18.2
    /// </summary>
    public ReachPreview PreviewReach(int unitId, Tile anchor, int facing)
    {
        var u = _u[unitId];
        int s = u.S;
        var reach = new int[4];
        foreach (var b in u.C.Batteries) if (TacticalMath.GunsActive(b, u.Hits[1]) > 0) reach[(int)b.Arc] = Math.Max(reach[(int)b.Arc], b.Reach);
        var arcs = new List<Tile>[] { new(), new(), new(), new() };
        facing = ((facing % Dirs.Count) + Dirs.Count) % Dirs.Count;
        var fv = new Tile(Dirs.Dq[facing], Dirs.Dr[facing]);
        // a ship of several tiles reaches from its tile nearest each field tile (QA-151). rule: m7-battle-tactical §4.5
        var foot = u.C.Footprint == Footprint.Single ? new List<Tile> { anchor } : Foot(u.C, anchor, facing);
        foreach (var t in _field.Tiles)
        {
            if (foot.Contains(t)) continue;
            var (from, _) = NearPair(foot, u.Id, new[] { t }, int.MaxValue, null)!.Value;
            // hexes: compare the dot term squared with 3 x the cross term squared (they are never equal off the ship's own tile)
            var dv = t - from;
            long a = Dirs.Dot2(fv, dv), b = Dirs.Cross(fv, dv), a2 = a * a, b2 = 3 * b * b;
            for (int k = 0; k < 4; k++)
            {
                var arc = (Arc)k;
                bool inArc = arc switch { Arc.Fore => a > 0 && a2 > b2, Arc.Aft => a < 0 && a2 > b2, Arc.Starboard => b > 0 && b2 > a2, _ => b < 0 && b2 > a2 };
                if (!inArc || reach[k] <= 0 || !Field.Within(from, t, reach[k])) continue;
                if (KnownClear(s, from, t)) arcs[k].Add(t);
            }
        }
        var seen = new List<int>();
        foreach (var e in _u)
        {
            if (e.S == s || !e.OnField) continue;
            IReadOnlyList<Tile>? at = _seen[s][e.Id] ? e.Tiles : _markers[s].TryGetValue(e.Id, out var m) ? m.Tiles : null;
            if (at != null && NearPair(foot, u.Id, at, e.Id, (x, y) => Field.Within(x, y, u.C.Sight) && KnownClear(s, x, y)) != null) seen.Add(e.Id);
        }
        return new ReachPreview(arcs.Select(l => (IReadOnlyList<Tile>)l).ToList(), seen);
    }

    // ------------------------------------------------------------------ state hash. rule: m7-battle-tactical §17.4, T50

    /// <summary>FNV-1a 64 over the whole rules state (units, orders, motion, guns, sight, closing, generator).</summary>
    public ulong StateHash()
    {
        ulong h = 14695981039346656037UL;
        void M(long v)
        {
            for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; }
        }
        M(Tick); M((int)Phase);
        var r = _rng.Export();
        M((long)r.State); M((long)r.Increment); M(r.Draws);
        M(_hidingEnded ? 1 : 0); M(_noFightFrom); M(_hulksFrom); M(_hulkSide);
        for (int s = 0; s < 2; s++)
        {
            M(_closed[s]); M(_lastShot[s]); M(_closingActive[s] ? 1 : 0); M(_clockFrom[s]); M(_quietFloor[s]); M(_blockedByInterdiction[s] ? 1 : 0); M(_brokeOff[s] ? 1 : 0); M((int)_breakReason[s]); M(_breakHit[s]); M(_breakHitDead[s] ? 1 : 0); M(_breakSeen[s] ? 1 : 0); M(_trapUnit[s]); M((int)_trapHint[s]); M(_trapTick[s]); M(_trapStart[s]);
            for (int i = 0; i < _u.Count; i++) { M(_seen[s][i] ? 1 : 0); M(_everSeen[s][i] ? 1 : 0); M(_sawDestroyed[s][i] ? 1 : 0); }
            foreach (var m in _markers[s].Values) { M(m.Id); M(m.Anchor.X); M(m.Anchor.Y); M(m.LastSeenTick); }
            int known = 0;
            foreach (var t in _field.DebrisTiles) if (_knownDebris[s][_field.Idx(t)]) known++;
            M(known);
        }
        foreach (var u in _u)
        {
            M(u.Id); M((int)u.End); M(u.Anchor.X); M(u.Anchor.Y); M(u.Facing); M(u.Hull); M(u.Shield);
            foreach (int x in u.Hits) M(x);
            M((int)u.Beh); M((int)u.Kind); M(u.Target); M(u.Stepping ? 1 : 0); M(u.Progress); M(u.Turning ? 1 : 0); M(u.TurnLeft);
            M(u.Countdown); M(u.PathIdx); M(u.Path.Count); M(u.LastShot); M(u.RevealUntil); M(u.LastHitBeat); M(u.Covering ? 1 : 0); M(u.CoverSeen ? 1 : 0);
            M(u.WaitedForGoal ? 1 : 0); M(u.Assailant); M(u.AssailedTick); M(u.SelfDefence ? 1 : 0); M(u.OrderedUnderFire ? 1 : 0); M(u.DefenceFrom.X); M(u.DefenceFrom.Y); M(u.HasPost ? 1 : 0); M(u.Post.X); M(u.Post.Y); M(u.PostFacing); M(u.HasClaim ? 1 : 0); M(u.Claim.X); M(u.Claim.Y); // the firing-tile claim steers other ships' plans (Ponytail on #578)
            foreach (int c in u.Cool) M(c);
            foreach (int t in u.ArcTarget) M(t);
            M(u.Docked ? 1 : 0); M(u.Carrier); M(u.Wing); M(u.Torps); M(u.FireBeat); M(u.LaunchLeft); M(u.DockLeft); M(u.Dest.X); M(u.Dest.Y); M(u.Engage);
            M(u.AutoLaunched ? 1 : 0);
            M(u.HasEdge ? 1 : 0); M(u.Edge.X); M(u.Edge.Y); M(u.EdgeTries); M(u.JumpWait); M(u.JumpNow ? 1 : 0); M(u.Backing ? 1 : 0); M(u.ReplanAfterBack ? 1 : 0);
            M(u.Interdicting ? 1 : 0); M(u.FieldLive ? 1 : 0); M((int)u.Hint); M(u.HintTick); M(u.HeldBy); M(u.Holding); M(u.HoldTick); M(u.CountBlocked ? 1 : 0);
        }
        return h;
    }
}

// Test fixtures only (core.tests sees internals): hand-built positions, debris, shields and hits. Never used by the game or the screen.
public sealed partial class TacticalBattle
{
    /// <summary>Puts a unit on an anchor with a facing (fixture). Throws when the footprint is not free.</summary>
    internal void PutForTest(int id, Tile anchor, int facing)
    {
        var u = _u[id];
        Unmark(u);
        var foot = Foot(u.C, anchor, facing);
        if (foot.Any(t => !_field.Open(t) || (_occ[_field.Idx(t)] != 0 && _occ[_field.Idx(t)] != u.Id + 1))) throw new InvalidOperationException($"fixture: {anchor} not free for #{id}");
        u.Anchor = anchor; u.Facing = facing; u.Tiles = foot; u.SightAnchor = new Tile(int.MinValue, 0);
        if (u.C.IsSquadron) u.Dest = anchor;
        Mark(u);
    }

    /// <summary>Destroys a unit at once (fixture), as a kill with no shooter.</summary>
    internal void KillForTest(int id) => Kill(_u[id], -1);
    internal void SetHullForTest(int id, long hull) => _u[id].Hull = hull;

    /// <summary>Replaces the field's debris with exactly these tiles (fixture, before or during the battle); the owner learns them.</summary>
    internal void SetDebrisForTest(IEnumerable<Tile> tiles)
    {
        _field = new Field(_field.D, tiles.Select((t, i) => (t, i)).ToList());
        for (int s = 0; s < 2; s++)
        {
            Array.Clear(_knownDebris[s]);
            _knownLines[s].Clear();
            if (_setup.Owner is Side o && Si(o) == s) foreach (var t in _field.DebrisTiles) _knownDebris[s][_field.Idx(t)] = true;
        }
        foreach (var u in _u) u.SightAnchor = new Tile(int.MinValue, 0);
    }

    internal void SetShieldForTest(int id, long shield) => _u[id].Shield = shield;
    internal void SetHitsForTest(int id, int counter, int value) => _u[id].Hits[counter] = value;
    internal void SetBehaviourForTest(int id, Behaviour b) => _u[id].Beh = b;
    internal bool SeenForTest(Side by, int id) => _seen[Si(by)][id];
    internal int ClockStartForTest(Side s) => _clockFrom[Si(s)];
    internal int CountdownForTest(int id) => _u[id].Countdown;
    internal int HeldByForTest(int id) => _u[id].HeldBy;
    internal int LastShotForTest(Side s) => _lastShot[Si(s)];
    internal IReadOnlyList<int> TurnOrderForTest() => TurnOrder().Select(u => u.Id).ToList();
}
