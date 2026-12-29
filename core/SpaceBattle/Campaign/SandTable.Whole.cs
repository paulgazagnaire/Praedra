using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

// a whole battle on the table, both sides led by what is plain. rule: m7-space-battle §34
internal sealed partial class SandTable
{
    /// <summary>A squadron on the table: no place, only what it can do and whether it is still there.</summary>
    private struct Wing { public int Side, Carrier, GoneAt; public long Load, Hunts; }

    private bool _whole, _met; // _met: the first shell has hit
    private int[] _taste = Array.Empty<int>();     // percent: how much each ship likes each target
    private Wing[] _wings = Array.Empty<Wing>();

    /// <summary>Plays the scene to its end. <paramref name="leaving"/>: these ships do nothing but leave.</summary>
    public Piece[] Whole(SpaceScene scene, ulong number, TableDials dials, ImmutableSortedSet<int> leaving, out int seconds, out ImmutableArray<int> wingsGone)
    {
        var rng = new GameRng(number); var rules = _data.Params;
        // the day one admiral has, and the other one has not
        int day = rng.NextInt(-dials.Day, dials.Day) + rng.NextInt(-dials.Day, dials.Day);
        _whole = true; Onward = true; _bite = _bite / Math.Max(1, dials.Bite) * 100;
        _n = scene.Ships.Length;
        foreach (var s in scene.Ships) KindOf(_data[s.Class]);
        _start = new Piece[_n]; _now = new Piece[_n]; _loss = new int[_n]; _clear = new bool[_n * _n];
        int[] idle = new int[2], ready = new int[2]; var able = new bool[2]; int[] hulls = new int[_n], shields = new int[_n];
        for (int i = 0; i < _n; i++)
        {
            var s = scene.Ships[i]; var c = _data[s.Class]; bool cold = scene.ComesCold(c.Side, rules); // rule: m7-space-battle §12.12
            int Hit(SpaceSystem q) => s.Hits.IsDefaultOrEmpty ? 0 : s.Hits[(int)q];
            var m = new Motion { X = s.X * 1000, Y = s.Y * 1000, H = s.Heading };
            _now[i] = Of(i, c.Side, c, m, s.HullMilli < 0 ? c.HullMilli : s.HullMilli, cold ? c.ShieldMilli * rules.ColdShieldPercent / 100 : c.ShieldMilli, Hit(SpaceSystem.Engines), Hit(SpaceSystem.Weapons), Hit(SpaceSystem.ShieldGen), cold ? -1 : 0);
            _now[i].Luck = Math.Max(10, 100 + (rng.NextInt(-dials.Luck, dials.Luck) + rng.NextInt(-dials.Luck, dials.Luck)) / 2 + (c.Side == 0 ? day : -day) / 2) * dials.FireOf(c) / 100;
            _now[i].Waits = scene.Attacker >= 0 && scene.Runs < 0 && c.Side != scene.Attacker; /* nobody waits for one that only runs */ _now[i].Deep = _now[i].Gone = s.Waits;
            (_now[i].BeamHits, _now[i].JumpHits) = (Hit(SpaceSystem.HoldBeam), Hit(SpaceSystem.Jump));
        }
        _wings = scene.AllSquadrons.Select(q => WingOf(_data[q.Class], q.Carrier)).ToArray();
        for (int i = 0; i < _n; i++) _now[i].Threat = ThreatOf(i);
        _taste = new int[_n * _n];
        for (int i = 0; i < _taste.Length; i++) _taste[i] = Math.Max(5, 100 + rng.NextInt(-dials.Taste, dials.Taste));
        foreach (int i in leaving) Home(ref _now[i]);
        Array.Copy(_now, _start, _n);
        int cap = rules.TickCap / 10, quiet = 0, t = 0; var due = new[] { new List<int>(), new List<int>() };
        for (; t < cap; t++)
        {
            Relieve(t, due);
            if (t % LookS == 0) { Wake(t, dials); GoHome(dials); Look(t == 0); Rounds(); }
            for (int i = 0; i < _n; i++) if (!_now[i].Gone) Fly(ref _now[i]);
            Apart();
            for (int i = 0; i < _n; i++) (hulls[i], shields[i]) = (_now[i].Hull, _now[i].Shield);
            FireAll();
            for (int i = 0; i < _n; i++) if (!_now[i].Gone && _loss[i] > 0) Breaks(ref _now[i], shields[i] - _now[i].Shield, hulls[i] - _now[i].Hull, dials, rng);
            for (int i = 0; i < _n && !_met; i++) _met = _loss[i] > 0;
            Wings(t, ready, dials, rng);
            for (int i = 0; i < _n; i++)
            {
                ref var p = ref _now[i];
                // whom an enemy's field keeps here waits at the edge, and so does a drive that is hot from the flight. rule: m7-space-battle §19.2, §21.1; m7-pursuit §C4
                if (!p.Gone && p.Leaves && p.JumpHits < SpaceDamage.Broken && Far(p.X, p.Y) >= _radius - EdgeDm && t * 10 >= scene.HotUntil(p.Side, rules) && !Kept(p.Side) && ++p.AtEdge * 10 > rules.JumpTicks) p.Gone = p.Away = true;
                if (p.Gone && !p.Deep && p.GoneAt < 0) p.GoneAt = t;
            }
            Work += _n;
            bool hand = Any(0) || Comes(0), coll = Any(1) || Comes(1);
            if (!hand || !coll) break;
            // whoever can hurt nobody any more gets away, and when that is both of them it is over. rule: m7-space-battle §15.2, §15.3
            if (t % LookS == 0)
            {
                for (int side = 0; side < 2; side++) { able[side] = Able(side) || Comes(side) || Bared(1 - side) && Array.Exists(_wings, w => Flies(w) && w.Side == side && w.Load > 0); idle[side] = able[side] ? 0 : idle[side] + LookS; }
                if (!able[0] && !able[1]) { if (Math.Min(idle[0], idle[1]) * 10 >= rules.NoFightTicks) break; }
                else for (int side = 0; side < 2; side++)
                    if (rules.HelplessTicks > 0 && side != scene.HotSide && side != scene.Runs && idle[side] * 10 >= rules.HelplessTicks && !Kept(side)) for (int i = 0; i < _n; i++) if (!_now[i].Gone && _now[i].Side == side) { _now[i].Gone = _now[i].Away = true; _now[i].GoneAt = t; }
                if (!Any(0) && !Comes(0) || !Any(1) && !Comes(1)) break;
            }
            // nobody has lost anything for minutes: they do not find each other any more
            bool hurt = false; for (int i = 0; i < _n; i++) hurt |= _loss[i] > 0;
            quiet = hurt || Comes(0) && !Any(0) || Comes(1) && !Any(1) ? 0 : quiet + 1;
            if (quiet > QuietS) break;
        }
        seconds = t; wingsGone = _wings.Select(w => w.GoneAt).ToImmutableArray();
        return _now;

        bool Any(int side) { for (int i = 0; i < _n; i++) if (!_now[i].Gone && _now[i].Side == side) return true; return false; }
        Wing WingOf(SpaceClass q, int carrier) => new() { Side = q.Side, Carrier = carrier, GoneAt = -1, Load = q.Fighter is { Tube: { } tube } kind ? (long)kind.Torpedoes * SpaceDamage.Dialled(_data, tube.ShotMilli, GunKind.Torpedo) * dials.Wing / 100 : 0, Hunts = q.Fighter is { Tube: { } } ? 0 : q.Worth * 1000L };
    }

    /// <summary>
    /// Those that wait in the Deep: a side that has fewer than eight ships there, and has not given the field up, gets the next one after so many seconds, in the middle of where its fleet started. On the table they
    /// come one after the other as in the battle, but nobody looks for a place without an enemy near it. rule: m7-space-battle §32.2, §34.2
    /// </summary>
    private void Relieve(int t, List<int>[] due)
    {
        for (int side = 0; side < 2; side++)
        {
            int next = Array.FindIndex(_now, 0, _n, p => p.Deep && p.Side == side);
            if (next < 0) continue;
            int there = 0, waiting = 0; long x = 0, y = 0; int began = 0;
            for (int i = 0; i < _n; i++)
            {
                if (_now[i].Side != side) continue;
                if (_now[i].Deep) waiting++; else if (!_now[i].Gone) there++;
                if (!_start[i].Deep) { x += _start[i].X; y += _start[i].Y; began++; }
            }
            while (there + due[side].Count < SpaceFleet.MostShips && due[side].Count < waiting) due[side].Add(t + _data.Params.ReliefTicks / 10);
            if (ShutOut(side)) for (int i = 0; i < due[side].Count; i++) due[side][i]++;
            if (due[side].Count == 0 || due[side][0] > t || !Comes(side)) continue;
            due[side].RemoveAt(0);
            ref var p = ref _now[next];
            (p.X, p.Y, p.Waits, p.Gone, p.Deep) = ((int)(x / began), (int)(y / began), false, false, false);
        }
    }

    /// <summary>Somebody of this side is still to come: it has not given the field up. rule: m7-space-battle §32.4</summary>
    private bool Comes(int side)
    {
        bool waits = false, any = false, stays = false; int last = -1;
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Side != side) continue;
            if (p.Deep) { waits = true; continue; }
            if (!p.Gone) { any = true; stays |= !p.Leaves; }
            else if (last < 0 || p.GoneAt >= _now[last].GoneAt) last = i;
        }
        return waits && (any ? stays : (last < 0 || !_now[last].Away) && !ShutOut(side));
    }

    /// <summary>An enemy field keeps those of this side in the Deep that still wait. Nobody switches his on while his own ships wait. rule: m7-space-battle §21.6, §34.2</summary>
    private bool ShutOut(int side)
    {
        bool field = false;
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Side == side) continue;
            if (p.Deep) return false;
            field |= !p.Gone && _kinds[p.Kind].Class.HasField && p.BeamHits < SpaceDamage.Broken;
        }
        return field;
    }

    /// <summary>It is there: not lost, and not aboard a ship that waits in the Deep.</summary>
    private bool Flies(in Wing w) => w.GoneAt < 0 && (w.Carrier < 0 || !_now[w.Carrier].Deep);

    private const int LookS = 5, QuietS = 240;
    private const int PerWing = 4;                 // a squadron shoots down squadrons as well as so many ships do

    /// <summary>What breaks inside a ship that is hit: the rolls of the battle, those for the shield generator taken together for a second. rule: m7-space-battle §12.8</summary>
    private void Breaks(ref Piece p, int shield, int hull, TableDials dials, GameRng rng)
    {
        var k = _kinds[p.Kind];
        if (shield > 0 && rng.NextInt(0, 999) < Math.Max(dials.ShieldRoll, shield * 1000L / k.Shield)) p.GeneratorHits = Math.Min(SpaceDamage.Broken, p.GeneratorHits + 1);
        p.Since += hull;
        int percent = _data.Params.SystemRollHullPercent, step = Math.Max(1, (int)((long)k.Hull * percent / 100));
        for (; p.Since >= step; p.Since -= step)
            switch (SpaceBattle.Breaks(rng.NextInt(0, SpaceBattle.HullSides - 1) + percent))
            {
                case SpaceSystem.ShieldGen: p.GeneratorHits = Math.Min(SpaceDamage.Broken, p.GeneratorHits + 1); break;
                case SpaceSystem.Weapons: p.WeaponHits = Math.Min(SpaceDamage.Broken, p.WeaponHits + 1); break;
                case SpaceSystem.HoldBeam: p.BeamHits = Math.Min(SpaceDamage.Broken, p.BeamHits + 1); break;
                case SpaceSystem.Engines: p.EngineHits = Math.Min(SpaceDamage.Broken, p.EngineHits + 1); break;
                case SpaceSystem.Jump: p.JumpHits = Math.Min(SpaceDamage.Broken, p.JumpHits + 1); break;
            }
    }

    /// <summary>An enemy ship with an interdiction field that works keeps this side here, once it sees somebody leave. rule: m7-space-battle §21.1, §21.2</summary>
    private bool Kept(int side)
    {
        for (int i = 0; i < _n; i++)
        {
            ref var t = ref _now[i]; var c = _kinds[t.Kind].Class;
            if (t.Gone || t.Side == side || !c.HasField || t.BeamHits >= SpaceDamage.Broken) continue;
            for (int j = 0; j < _n; j++) if (!_now[j].Gone && _now[j].Side == side && Far(_now[j].X - t.X, _now[j].Y - t.Y) < c.SightMm / 100) return true;
        }
        return false;
    }

    /// <summary>
    /// The squadrons of both sides: the bombers fly when somebody big lies open, lose some, and are there again after a while; the hunters keep a part of the other side's from it, and cost it some; and
    /// whoever is aboard when its ship breaks is lost with it.
    /// </summary>
    private void Wings(int t, int[] ready, TableDials dials, GameRng rng)
    {
        if (_wings.Length == 0) return;
        Span<long> load = stackalloc long[2], hunts = stackalloc long[2];
        foreach (var w in _wings) if (Flies(w)) { load[w.Side] += w.Load; hunts[w.Side] += w.Hunts; }
        for (int side = 0; side < 2; side++)
        {
            _strike[side] = t >= ready[side] ? Math.Max(0, load[side] - hunts[1 - side] * dials.Hunters / 100) : 0;
            if (_strike[side] == 0) _open[side] = 0;
        }
        Strike();
        for (int side = 0; side < 2; side++)
            if (_open[side] >= StrikeAfterS)
            {
                _open[side] = 0; ready[side] = t + dials.RearmS;
                for (int i = 0; i < _wings.Length; i++) if (Flies(_wings[i]) && _wings[i].Side == side && _wings[i].Load > 0 && rng.NextInt(0, 99) < dials.StrikeLoss) _wings[i].GoneAt = t;
            }
        // from the first shell on they shoot each other down, and the ships' close-in guns shoot at both. rule: m7-space-battle §14
        Span<int> many = stackalloc int[2];
        foreach (var w in _wings) if (Flies(w)) many[w.Side] += PerWing;
        int hand = many[0], coll = many[1];
        for (int i = 0; i < _n; i++) if (!_now[i].Gone) { if (_now[i].Side == 0) hand++; else coll++; }
        if (_met) for (int i = 0; i < _wings.Length; i++)
        {
            ref var w = ref _wings[i];
            if (Flies(w) && rng.NextInt(0, 9999) < (long)dials.WingLoss * Math.Min(100, 100 * (w.Side == 0 ? coll : hand) / many[w.Side]) / 100) w.GoneAt = t;
        }
        for (int i = 0; i < _wings.Length; i++)
            if (Flies(_wings[i]) && _wings[i].Carrier is >= 0 and var c && _now[c].Gone && !_now[c].Away && _now[c].GoneAt < 0 && rng.NextInt(0, 99) < dials.AboardLoss) _wings[i].GoneAt = t;
    }

    /// <summary>Whose straight way leads into a rock flies past it first, on the side on which the way past all of them is shorter. Asked anew at every look.</summary>
    private void Rounds()
    {
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            int had = p.Round ? p.RoundSide : 0;
            p.Round = false;
            if (p.Gone || p.Job.Do == Errand.Hold) continue;
            int gx = p.Job.X, gy = p.Job.Y, room = _kinds[p.Kind].Room;
            if (p.Job.Do != Errand.Go) { ref var g = ref _now[p.Job.Who]; (gx, gy) = (g.X, g.Y); }
            if (!Past(p.X, p.Y, gx, gy, room, 1, out int x, out int y)) continue;
            long least = long.MaxValue;
            for (int side = -1; side <= 1; side += 2)
            {
                long way = 0; int fx = p.X, fy = p.Y, k = 0, bx = 0, by = 0;
                for (; k < Bends && Past(fx, fy, gx, gy, room, side, out x, out y); k++)
                {
                    way += Far(x - fx, y - fy); (fx, fy) = (x, y);
                    if (k == 0) (bx, by) = (x, y);
                }
                way += k == Bends ? 4L * _radius : Far(gx - fx, gy - fy);
                if (side == had) way = way * 3 / 4;
                if (way < least) { least = way; p.RoundSide = side; (p.RoundX, p.RoundY) = (bx, by); }
            }
            p.Round = true;
        }
    }

    private const int Bends = 5;

    /// <summary>The first rock on the straight way from one place to the other, and the place beside it, on this side, that leads past it.</summary>
    private bool Past(int fx, int fy, int gx, int gy, int room, int side, out int x, out int y)
    {
        long dx = gx - fx, dy = gy - fy, len = Math.Max(1, Far((int)dx, (int)dy)), first = len; bool any = false; x = y = 0;
        foreach (var (cx, cy, r) in _rocks)
        {
            long ex = cx - fx, ey = cy - fy, along = (ex * dx + ey * dy) / len, off = (ex * dy - ey * dx) / len; int keep = r + room;
            if (along <= 0 || along >= first || Math.Abs(off) >= keep) continue;
            first = along; any = true;
            x = (int)(cx + dy * side * (keep + SpareDm) / len); y = (int)(cy - dx * side * (keep + SpareDm) / len);
        }
        return any;
    }

    private const int SpareDm = 2000;              // so much more room than it needs it takes beside a rock
    private const int EdgeDm = 5000;               // so near to the edge a jump drive counts down

    /// <summary>A big ship that has had enough goes home, the nearest way to the edge, when others of its side stay to cover it. rule: m7-space-battle §30.8</summary>
    private void GoHome(TableDials dials)
    {
        for (int i = 0; i < _n; i++)
        {
            ref var p = ref _now[i];
            if (p.Gone || p.Leaves || p.JumpHits >= SpaceDamage.Broken || _kinds[p.Kind].Small || p.EngineHits > 1 || p.Hull * 100L >= _kinds[p.Kind].Hull * (long)dials.LeavePercent) continue;
            bool covered = false;
            for (int j = 0; j < _n; j++) covered |= j != i && !_now[j].Gone && !_now[j].Leaves && _now[j].Side == p.Side && !_kinds[_now[j].Kind].Small;
            if (!covered) continue;
            Home(ref p);
        }
    }

    /// <summary>It flies to the edge and jumps: the way that is short and leads off from the enemies. rule: m7-space-battle §19.1</summary>
    private void Home(ref Piece p)
    {
        if (p.JumpHits >= SpaceDamage.Broken || p.EngineHits >= SpaceDamage.Broken) return;
        long least = long.MaxValue; int x = 0, y = 0;
        for (int i = 0; i < Ways; i++)
        {
            int way = i * Parts / Ways, ex = (int)((long)_radius * Sine[way] >> SinShift), ey = (int)((long)_radius * Sine[(way + Quarter) & (Parts - 1)] >> SinShift);
            long cost = Far(ex - p.X, ey - p.Y);
            for (int j = 0; j < _n; j++) if (!_now[j].Gone && _now[j].Side != p.Side) cost += Math.Max(0, _kinds[_now[j].Kind].Long - Far(ex - _now[j].X, ey - _now[j].Y));
            if (cost < least) (least, x, y) = (cost, ex, ey);
        }
        p.Leaves = true; p.Waits = false; p.Job = new(Errand.Go, -1, x, y);
    }

    private const int Ways = 24;                   // so many directions to the edge are weighed

    /// <summary>One of its ships has a gun that does something to an enemy as that one is now.</summary>
    private bool Able(int side)
    {
        for (int i = 0; i < _n; i++)
            for (int j = 0; j < _n; j++)
                if (!_now[i].Gone && !_now[j].Gone && _now[i].Side == side && _now[j].Side != side && _now[i].WeaponHits < 4)
                    for (int arc = 0; arc < 4; arc++) for (int band = 0; band < Bands; band += 4) if (Fire(_now[i].Kind, arc, _now[j].Kind, _now[j].Shield > 0 ? 1 : 0, band, 3, 0) > 0) return true;
        return false;
    }

    private bool Bared(int side)
    {
        for (int i = 0; i < _n; i++) if (!_now[i].Gone && _now[i].Side == side && _now[i].Shield == 0) return true;
        return false;
    }

    private int ThreatOf(int a)
    {
        ref var p = ref _now[a];
        long sum = 0; int count = 0;
        for (int b = 0; b < _n; b++)
        {
            if (_now[b].Side == p.Side) continue;
            int k = _now[b].Kind, best = 0;
            for (int arc = 0; arc < 2; arc++) best = Math.Max(best, Fire(p.Kind, arc, k, 1) + Fire(p.Kind, arc, k, 0));
            sum += best; count++;
        }
        return count == 0 ? 1 : (int)(sum / count / 2) + 1;
    }

    /// <summary>Who waits looks up when an enemy is near or its side is under fire.</summary>
    private void Wake(int t, TableDials dials)
    {
        for (int side = 0; side < 2; side++)
        {
            bool wakes = t >= dials.WaitS;
            for (int i = 0; i < _n && !wakes; i++)
            {
                ref var p = ref _now[i];
                if (p.Gone || p.Side != side) continue;
                if (_loss[i] > 0) { wakes = true; break; }
                for (int j = 0; j < _n && !wakes; j++) wakes = _now[j].Side != side && !_now[j].Gone && Far(_now[j].X - p.X, _now[j].Y - p.Y) < dials.MeetDm;
            }
            if (wakes) for (int i = 0; i < _n; i++) if (_now[i].Side == side) _now[i].Waits = false;
        }
    }
}
