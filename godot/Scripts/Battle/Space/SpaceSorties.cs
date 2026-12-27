using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The squadrons of a battle as the picture flies them: one <see cref="SpaceSquadron"/> for every time a squadron is out. The rules know one way out of a ship and one way home, over its bow; here it leaves through a
/// hangar door of its own ship (<see cref="SpaceHangars"/>) and is on the way of the rules two and a half seconds later. It comes home from the side that is away from the enemy, and for the last 600 metres it swings over
/// to the door that looks that way, or down to the deck when none does. For the rules it is in as soon as it is near enough to the hull; the picture flies it on into its door from there.
/// </summary>
public sealed class SpaceSorties
{
    /// <summary>Seconds from the door to the way of the rules; metres of the last stretch home (m7-space-battle §14.3).</summary>
    const float Out = 2.5f, Stretch = 600;

    /// <summary>Dock: when it turned into its last stretch; Off: when it turned away from it again. Spot: where the rules let it land, metres astern of the middle; Pulls: how much of the way from there to its door it swings before it is in, and Turns: the moment from which it does. In: the last moment the rules had it out there, as it was then (Last); Heard: the moment from which the picture flies it into its door (Then); Climbs: metres it goes higher on that way; Late: seconds it left its door after the rules let it out; Over: how high it flies on its last stretch, over the plates of its ship.</summary>
    sealed class Sortie { public int Unit, Carrier, On = -1; public SpaceSquadron Q; public float Dock = float.PositiveInfinity, Off = float.PositiveInfinity, In = float.PositiveInfinity, Heard, Takes, Climbs, Late, Over, Spot, Pulls, Turns; public Lies Last, Then; public (Vector3 At, Vector3 Way)? Door, Lands; public readonly List<SpaceSquadron.Burst> Bursts = []; }
    /// <summary>A squadron at a moment, in the axes of the ship on which it lands: where it is, how it moves over that ship in a second, and which way it points.</summary>
    readonly record struct Lies(float T, Vector3 At, Vector3 Speed, Vector3 Nose);

    readonly SpaceLog _log; readonly SpaceFlight[] _f; readonly SpaceShips.Kind[] _k; readonly SpaceWar _war; readonly int _ships; readonly int[] _nth; readonly Sortie[] _out, _in; readonly List<Sortie> _all = []; readonly Action<SpaceSquadron> _enters; int _berths, _shots, _downs, _pairs;

    /// <summary>flights and kinds: of all units. enters: is told about every new sortie.</summary>
    public SpaceSorties(SpaceLog log, SpaceFlight[] flights, SpaceShips.Kind[] kinds, SpaceWar war, Action<SpaceSquadron> enters)
    {
        _log = log; _f = flights; _k = kinds; _war = war; _enters = enters; _ships = log.Ships.Length; _out = new Sortie[log.Crafts.Length]; _in = new Sortie[log.Crafts.Length]; _nth = new int[log.Crafts.Length]; var many = new Dictionary<int, int>();
        for (int i = 0; i < log.Crafts.Length; i++) { int c = log.Crafts[i].Carrier; _nth[i] = many[c] = many.GetValueOrDefault(c, -1) + 1; if (c < 0) Leaves(_ships + i, float.NegativeInfinity, false); } // whoever has no carrier is out from the start
        Grow();
    }

    /// <summary>The log has grown: who left, came home, fired or was shot down since.</summary>
    public void Grow()
    {
        for (; _berths < _log.Berths.Count; _berths++)
        {
            var (at, unit, state) = _log.Berths[_berths]; ref var now = ref _out[unit - _ships];
            if (state == SpaceLog.Berth.Launching || state == SpaceLog.Berth.Flying && now == null) { if (now == null) Leaves(unit, at, state == SpaceLog.Berth.Launching); } else if (now == null) continue; else if (state == SpaceLog.Berth.Docking) Docks(now, at); else if (state == SpaceLog.Berth.Flying) { if (now.Off > at) now.Off = Math.Max(at, now.Q.Shown.T); } else { Enters(now, at); _in[unit - _ships] = now; now = null; }
        }
        for (; _shots < _log.WingShots.Count; _shots++) if (_log.WingShots[_shots] is { From: >= 0 } s && _log.IsCraft(s.From)) Fires(s);
        for (; _downs < _log.Downs.Count; _downs++) { var (at, unit) = _log.Downs[_downs]; if (_out[unit - _ships] is { } now) { now.Q.Dead = at; _out[unit - _ships] = null; } }
        for (; _pairs < _log.PairShots.Count; _pairs++) MetBy(_log.PairShots[_pairs]);
    }

    /// <summary>The squadron as it is drawn now, null while it is aboard: where it is in the picture (Way) is not where the rules have it while it leaves a door or comes home.</summary>
    public SpaceSquadron Of(int unit) => _out[unit - _ships]?.Q;

    void Leaves(int unit, float at, bool door)
    {
        var u = _log.Units[unit]; var f = _f[unit]; var o = new Sortie { Unit = unit, Carrier = u.Carrier }; if (door && u.Carrier >= 0 && _k[u.Carrier].Doors is { Length: > 0 } doors) o.Door = doors[_nth[unit - _ships] % doors.Length];
        f.High = 90 + 16 * (unit % 3); // over the decks and the turrets of ships, and not all in one sheet
        if (_in[unit - _ships] is { } before && before.Q.Home > at) { o.Late = before.Q.Home - at; at = before.Q.Home; } // sent out again at once: first it is in, then it comes out, and it is never in the picture twice
        o.Q = new SpaceSquadron(u.Class, u.Hand, unit) { Since = at, Way = t => Way(o, t), Health = t => f.Hull(Math.Min(t, o.In)), Shield = t => f.Shield(Math.Min(t, o.In)), Seen = t => t > o.In ? (_f[o.On].There(t) || t >= _f[o.On].Dead /* its ship dies right then: it flies on into the burning hull */) && (u.Hand || _f[o.On].Seen(t) && t < _log.TheyLeave) : u.Hand || t < _log.TheyLeave && f.There(t) && f.Seen(t), Points = t => Points(o, t), Heads = t => f.Heading(Math.Min(t, o.In)), Fired = t => o.Bursts.Where(b => t >= b.At && t < b.At + 1.6f) };
        _out[unit - _ships] = o; _all.Add(o); _enters(o.Q);
    }

    /// <summary>Metres a second a squadron flies at least on its way into its door, seconds that takes at least and at most, seconds until one that turned off is on the way of the rules again, metres a second below which its way no longer says where it points, and metres it may swing over to its door while the rules still have it out there.</summary>
    const float Glides = 250, Least = 0.45f, Most = 3, Off = 1.5f, Creeps = 150, Swing = 250;

    /// <summary>
    /// For the rules it is in as soon as it is near enough to the hull, and that can be 200 metres before the bow or beside the ship, on an Edict a kilometre from its dock. It does not vanish there: from where the picture had it, with the speed it had, it flies
    /// on into its door or down to the deck, and grows smaller at the end. Nobody can hit it any more. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    void Enters(Sortie o, float at)
    {
        o.Q.Home = at; float last = at - _log.Tick; if (last <= o.Q.Since) return; if (o.Lands == null) Docks(o, last); if (o.Lands is not { } lands || !_f[o.On].There(last)) return;
        o.Last = o.Then = Sees(o, last); o.In = last; if (o.Q.Shown.T > last && o.Q.Shown.T < at + 1) { var ship = _f[o.On].Pose(o.Q.Shown.T); o.Then = new(o.Q.Shown.T, ship.AffineInverse() * o.Q.Shown.At, o.Last.Speed, (ship.Basis.Inverse() * o.Q.Shown.Nose).Normalized()); } o.Heard = o.Then.T; // the picture runs ahead of the battle: it goes on from what was drawn, not from what the rules had
        o.Takes = Math.Clamp(1.1f * o.Then.At.DistanceTo(lands.At) * SpaceShipSize.Share / Math.Max(Glides, o.Then.Speed.Length() * SpaceShipSize.Share), Least, Most); Clears(o); o.Q.Home = o.Heard + o.Takes; o.Q.Shrinks = Math.Min(0.6f, o.Takes);
    }

    /// <summary>Over what lies before its door, not through it: an Edict's dock is between two arms higher than the way of a squadron. It climbs just so much that whoever goes under the plates of the ship does not come out of them again.</summary>
    void Clears(Sortie o)
    {
        const int N = 40; const float Rises = 400; var k = _k[o.On]; o.Climbs = 0;
        for (int again = 0; again < 3; again++)
        {
            float more = 0, so = 0; for (int i = N / 8; i <= N - 2; i++) { float x = i / (float)N; var p = Into(o, o.Heard + o.Takes * x).At; float top = k.Above(p.X, p.Z).Y; if (top == 0 || top < p.Y) more = so; else so = Math.Max(so, (top + 15 - p.Y) / (4 * x * (1 - x))); } // so: for all up to here; more: up to the last place where it is in the open
            if (o.Lands.Value.At.Y >= k.Above(o.Lands.Value.At.X, o.Lands.Value.At.Z).Y) more = so; // down to the deck: it is in the open to the end
            if (more <= 0) return; o.Climbs = Math.Min(Highest, o.Climbs + more); o.Takes = Math.Min(Most, Math.Max(o.Takes, 4 * o.Climbs / Rises)); // no faster up than so many metres a second
        }
    }

    Lies Sees(Sortie o, float t) { Vector3 On(float t) => _f[o.On].Pose(t).AffineInverse() * Way(o, t); var p = On(t); return new(t, p, (p - On(t - 0.05f)) / 0.05f, (_f[o.On].Pose(t).Basis.Inverse() * o.Q.Nose(t)).Normalized()); }

    /// <summary>On its way into its door, in the axes of its ship: where it is, and how it moves.</summary>
    static (Vector3 At, Vector3 Speed) Into(Sortie o, float t)
    {
        if (t < o.Heard) return Curve(o.Last.At, o.Last.Speed, o.Then.At, o.Then.Speed, o.Heard - o.In, t - o.In);
        var (at, way) = o.Lands.Value; float far = o.Then.At.DistanceTo(at); return Curve(o.Then.At, o.Then.Speed.LimitLength(1.5f * far / o.Takes), at, -way * (0.7f * far / o.Takes), o.Takes, Math.Min(t - o.Heard, o.Takes), o.Climbs);
    }

    /// <summary>The smooth way from a place and a speed to another place and speed in so many seconds, at a moment of it; climbs: so much higher in the middle.</summary>
    static (Vector3, Vector3) Curve(Vector3 a, Vector3 u, Vector3 b, Vector3 v, float takes, float t, float climbs = 0)
    {
        float x = t / takes, y = 1 - x; u *= takes; v *= takes;
        return (a * (y * y * (1 + 2 * x)) + u * (x * y * y) + b * (x * x * (3 - 2 * x)) - v * (x * x * y) + Vector3.Up * (4 * climbs * x * y), ((b - a) * (6 * x * y) + u * (y * (1 - 3 * x)) + v * (x * (3 * x - 2)) + Vector3.Up * (4 * climbs * (y - x))) / takes);
    }

    /// <summary>
    /// Which way it points on its way into its door: from where it pointed over to where it flies, seen from its ship, and never steeper than 25 degrees. On the last stretch before that it can stand nearly still over the field while its ship comes towards it,
    /// and which way it creeps then says nothing: the slower it is, the more it keeps the heading the rules know.
    /// </summary>
    Vector3? Points(Sortie o, float t)
    {
        if (t <= o.In && (o.Lands == null || t <= o.Dock || t >= o.Off + Off)) return null;
        if (t <= o.In)
        {
            // slow, or drawn sideways over the deck: from where the rules have its nose towards where it moves, the more the faster it is, and not at all when it drifts backwards
            var on = (Way(o, t) - Way(o, t - 0.05f)) / 0.05f; var nose = _f[o.Unit].Heading(t); float fast = new Vector2(on.X, on.Z).Length() / Creeps, off = Mathf.Wrap(MathF.Atan2(on.X, on.Z) - MathF.Atan2(nose.X, nose.Z), -Mathf.Pi, Mathf.Pi), back = Mathf.SmoothStep(1, 2, MathF.Abs(off));
            return fast >= 2 || fast >= 1 && back == 0 ? null : nose.Rotated(Vector3.Up, off * Mathf.SmoothStep(0.4f, 1, fast) * (1 - back * (1 - Mathf.SmoothStep(1, 2, fast))));
        }
        var ship = _f[o.On].Pose(t).Basis; if (t < o.Heard) return (ship * o.Last.Nose.Lerp(o.Then.Nose, (t - o.In) / (o.Heard - o.In))).Normalized();
        var way = Into(o, t).Speed; float flat = new Vector2(way.X, way.Z).Length(); var from = o.Then.Nose; if (flat < 1) return (ship * from).Normalized(); way.Y = Math.Clamp(way.Y, -0.47f * flat, 0.47f * flat);
        float turns = Mathf.Wrap(MathF.Atan2(way.X, way.Z) - MathF.Atan2(from.X, from.Z), -Mathf.Pi, Mathf.Pi), part = Mathf.SmoothStep(0, Math.Min(o.Takes, 0.8f), t - o.Heard), goes = flat * SpaceShipSize.Share / Creeps;
        turns *= Mathf.SmoothStep(0.4f, 1, goes) * (1 - Mathf.SmoothStep(1, 2, MathF.Abs(turns)) * (1 - Mathf.SmoothStep(1, 2, goes))); // the last metres it drifts onto its place, and drifting is no way to point
        return (ship * (from.Rotated(Vector3.Up, turns * part) with { Y = Mathf.Lerp(from.Y, way.Normalized().Y, part) })).Normalized();
    }

    Vector3 Way(Sortie o, float t)
    {
        if (t > o.In) return _f[o.On].Pose(t) * Into(o, t).At;
        var p = _f[o.Unit].Place(t); float age = t - o.Q.Since;
        float takes = Out + 2 * o.Late; /* the rules are that much ahead of it: it does not race after them */ if (o.Door is { } door && age < takes) { var ship = _f[o.Carrier].Pose(t); p = (ship * (door.At + door.Way * (_f[o.Unit].Speed(o.Q.Since + 0.1f).Length() * Math.Max(0, age)))).Lerp(p, Mathf.SmoothStep(0, takes, age)); }
        if (t > o.Dock && t < o.Off + Off && o.Lands is { } lands) { var ship = _f[o.On].Pose(t); float left = Left(o, ship, p); p = p.Lerp(ship * (lands.At + lands.Way * left * Stretch * 0.8f), o.Pulls * Mathf.SmoothStep(0, 0.8f, t - o.Turns) * (1 - Mathf.SmoothStep(0.12f, 0.9f, left)) * (1 - Mathf.SmoothStep(0, Off, t - o.Off)));
            var over = ship.AffineInverse() * p; if (over.Y < o.Over) p = ship * (over with { Y = Mathf.Lerp(over.Y, o.Over, Mathf.SmoothStep(0, 0.8f, t - o.Turns) * (1 - Mathf.SmoothStep(0, Off, t - o.Off))) }); }
        return p;
    }

    /// <summary>It turns into its last stretch: where on the ship will it land? Through a door that looks to where it comes from, else on the deck under its way. rule: m7-space-battle §14.3 (Recall)</summary>
    void Docks(Sortie o, float at)
    {
        o.Dock = at; o.Turns = Math.Max(at, o.Q.Shown.T < at + 1 ? o.Q.Shown.T : at); o.Off = float.PositiveInfinity; o.Lands = null; var place = _f[o.Unit].Place(at); var into = place + _f[o.Unit].Speed(at).Normalized() * Stretch * 0.9f; o.On = -1; float near = Stretch;
        for (int i = 0; i < _ships; i++) if (_log.Units[i].Hand == _log.Units[o.Unit].Hand && _f[i].There(at) && at < _f[i].Dead) { var q = Real(i, at, into); float half = _k[i].Length / 2, off = new Vector2(q.X, q.Z - Math.Clamp(q.Z, -half, half)).Length(); if (off < near) { near = off; o.On = i; } } // it flies at the ship that takes it in: the log does not name it
        if (o.On < 0) return;
        var k = _k[o.On]; var p = Real(o.On, at, place); o.Spot = 0; for (int i = 0; i < 4; i++) o.Spot = k.Length * LandsAt * (p.Z - o.Spot) / Math.Max(1, new Vector2(p.X, p.Z - o.Spot).Length()); // as the rules have it: the nearer to an end, the more it comes from there
        var from = new Vector3(p.X, 0, p.Z - o.Spot).Normalized(); var before = new Vector3(0, 100, o.Spot) + from * 120; float best = 0.35f; int nth = _nth[o.Unit - _ships];
        for (int i = 0; i < k.Doors.Length; i++) { var d = k.Doors[(i + nth) % k.Doors.Length]; float looks = d.Way.Dot(from); if (looks > best + 0.01f && Free(k, before, d.At)) { best = looks; o.Lands = d; } }
        if (o.Lands == null) { float side = Mathf.Round(Mathf.RadToDeg(MathF.Atan2(from.X, from.Z)) / 45) * Mathf.Pi / 4; var way = new Vector3(MathF.Sin(side), 0, MathF.Cos(side)); o.Lands = (Deck(k, Mathf.Round(o.Spot / 40) * 40 + (nth % 3 - 1) * 70) + Vector3.Up * 4, (way + Vector3.Up * 0.25f).Normalized()); }
        // it comes down onto the deck and over the arms of a ship, never out of its plates
        o.Over = 0; foreach (var start in new[] { p, before + from * (Stretch - 120) }) for (int i = 0; i <= 24; i++)
        {
            var q = start.Lerp(o.Lands.Value.At, i / 24f); if (o.Lands.Value.Way.Y < 0.2f && new Vector2(q.X - o.Lands.Value.At.X, q.Z - o.Lands.Value.At.Z).Length() < Mouth) break;
            for (int aside = -1; aside <= 1; aside++) o.Over = Math.Max(o.Over, Math.Min(Highest, k.Above(q.X + aside * 60 * from.Z, q.Z - aside * 60 * from.X).Y + 12));
        }
        o.Pulls = Math.Min(1, Swing / Math.Max(1, new Vector2(o.Lands.Value.At.X, o.Lands.Value.At.Z - o.Spot).Length()));
    }

    /// <summary>A place in the axes of a ship as the rules have it, at its true size: the picture may draw it smaller (SpaceShipSize).</summary>
    Vector3 Real(int ship, float t, Vector3 p) => _f[ship].Pose(t).AffineInverse() * p * _f[ship].Scale;

    /// <summary>Whether it gets from here to a door without flying through the ship: an Edict's dock lies between its two arms. The last metres before the door may lie under its roof.</summary>
    static bool Free(SpaceShips.Kind k, Vector3 from, Vector3 door) { for (int i = 0; i < 12; i++) { var p = from.Lerp(door, i / 12f); if (new Vector2(p.X - door.X, p.Z - door.Z).Length() < Mouth) break; if (k.Above(p.X, p.Z).Y is not 0 and var top && top > p.Y) return false; } return true; }
    const float Mouth = 90, Highest = 260;

    /// <summary>The place on the deck nearest to this one on the middle line: some ships have a gap there, or nothing. Then the middle of what lies there, not its edge.</summary>
    static Vector3 Deck(SpaceShips.Kind k, float z)
    {
        for (float r = 0; r <= 240; r += 12) for (int i = 0, n = r == 0 ? 1 : 16; i < n; i++) { var p = k.Above(r * MathF.Sin(i * Mathf.Tau / n), z - r * MathF.Sign(z) * MathF.Cos(i * Mathf.Tau / n)); if (p.Y == 0) continue; if (r == 0) return p; float to = r; while (to < r + 240 && At(to + 12).Y != 0) to += 12; return At((r + to) / 2) is { Y: not 0 } middle ? middle : p; Vector3 At(float r) => k.Above(r * MathF.Sin(i * Mathf.Tau / n), z - r * MathF.Sign(z) * MathF.Cos(i * Mathf.Tau / n)); }
        return k.Above(0, z);
    }

    /// <summary>Where the rules let it land, as a share of the length from the middle of the ship: SpaceBattle.LandsAt.</summary>
    const float LandsAt = 0.4f;

    /// <summary>How much of the last stretch home lies before it, 1 to 0.</summary>
    float Left(Sortie o, Transform3D ship, Vector3 p) { var q = ship.AffineInverse() * p * _f[o.On].Scale; return Math.Clamp((new Vector2(q.X, q.Z - o.Spot).Length() - 25) / Stretch, 0, 1); }

    void Fires(SpaceLog.Shot s)
    {
        if (_all.LastOrDefault(q => q.Unit == s.From && q.Q.Since <= s.Fired) is not { } o) return;
        if (s.Gun != SpaceLog.Gun.Torpedo) { var from = o.Q.Way(s.Fired); o.Bursts.Add(new(s.Fired, s.Shells.Length, Math.Max(60, from.DistanceTo(_f[s.At].Place(s.Lands)) - (_log.IsCraft(s.At) ? 40 : 70)), s.Shells.Any(q => q.Hit))); return; }
        if (_log.IsCraft(s.At)) return; var spots = _war.Spots(s); var foe = _f[s.At]; float wide = SpaceScene.BurstWide(_k[s.At].Length) * 0.62f;
        for (int k = 0; k < spots.Length; k++) { var spot = spots[k]; bool hits = s.Shells[k].Hit; float lands = s.Lands; o.Q.Torpedoes.Add(new(s.Fired, k % 2 == 0 ? -1 : 1, lands, age => foe.Pose(lands + age) * spot + (hits ? default : new Vector3(0, 60, 0)), wide) { Misses = !hits, On = _k[s.At].Name, N = s.N }); }
    }

    /// <summary>A close-in gun fires at a pair of torpedoes on its way (rule: m7-space-battle §14.19). The stream goes at the pair as it is drawn here, and one that is shot down ends where the slugs meet it: for the rules it was gone when the gun fired, for the eye it takes the time the slugs fly.</summary>
    /// <summary>For the check: every such turn, when its slugs meet the pair, and the way of that pair.</summary>
    public readonly List<(SpaceLog.PairShot Shot, float Meets, float Lands, Func<float, Vector3> Pair)> Met = [];
    void MetBy(SpaceLog.PairShot met)
    {
        SpaceSquadron q = null; for (int i = _all.Count - 1; i >= 0 && q == null; i--) if (_all[i].Q.Torpedoes.Any(o => o.N == met.N)) q = _all[i].Q; if (q == null) return; var pair = q.Torpedoes.Where(o => o.N == met.N).ToArray(); var ways = pair.Select(q.Runs).ToArray(); float lands = pair[0].Lands, drops = pair[0].At;
        Vector3 Pair(float t) { float age = Math.Clamp(t, drops, lands) - drops; var sum = Vector3.Zero; foreach (var w in ways) sum += w.At(age); return sum / ways.Length; }
        float at = met.At; if (met.Ship >= 0 && _log.Live) at = _war.At(met, q.Id, Pair); if (met.Down) at = Math.Clamp(at, met.At, Math.Max(met.At, lands - 0.1f)); Met.Add((met, at, lands, Pair)); if (!met.Down) return; for (int k = 0; k < q.Torpedoes.Count; k++) if (q.Torpedoes[k].N == met.N) q.Torpedoes[k] = q.Torpedoes[k] with { Down = at };
    }

    /// <summary>The doors that somebody uses now: lights run out along the deck to them, and light falls out of them.</summary>
    public void Draw(SpaceScene s, float t)
    {
        _lit.Clear();
        foreach (var o in _all)
        {
            if (t < o.Q.Since - 0.1f) continue;
            if (o.Door is { } door && _f[o.Carrier].There(t) && s.Ships[o.Carrier].Node.Visible && Math.Clamp(1 - (t - o.Q.Since - 1.4f) / 0.8f, 0, 1) is > 0 and var leaving) SpaceHangars.Lights(s, s.Ships[o.Carrier], door, t, leaving, false);
            if (o.Lands is { } lands && t >= o.Dock && _f[o.On].There(t) && s.Ships[o.On].Node.Visible && Math.Clamp((t - o.Dock) / 0.4f, 0, 1) * Math.Clamp(1 - (t - Math.Min(o.Q.Home, o.Off)) / 0.9f, 0, 1) is > 0 and var coming && coming > _lit.GetValueOrDefault((o.On, lands))) _lit[(o.On, lands)] = coming; // several land one behind the other: one light
        }
        foreach (var ((on, lands), light) in _lit) SpaceHangars.Lights(s, s.Ships[on], lands, t, light, true);
    }
    readonly Dictionary<(int On, (Vector3 At, Vector3 Way) Lands), float> _lit = new();
}
