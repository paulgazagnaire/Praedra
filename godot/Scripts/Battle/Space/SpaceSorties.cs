using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The squadrons of a battle as the picture flies them: one <see cref="SpaceSquadron"/> for every time a squadron is out. The rules know one way out of a ship and one way home, over its bow; here it leaves through a
/// hangar door of its own ship (<see cref="SpaceHangars"/>) and is on the way of the rules two and a half seconds later. It comes home from the side that is away from the enemy, and for the last 600 metres it swings over
/// to the door that looks that way, or down to the deck when none does.
/// </summary>
public sealed class SpaceSorties
{
    /// <summary>Seconds from the door to the way of the rules; metres of the last stretch home (m7-space-battle §14.3).</summary>
    const float Out = 2.5f, Stretch = 600;

    sealed class Sortie { public int Unit, Carrier, On = -1; public SpaceSquadron Q; public float Dock = float.PositiveInfinity, In = float.PositiveInfinity, Takes; public Vector3 From; public (Vector3 At, Vector3 Way)? Door, Lands; public float Spot; public readonly List<SpaceSquadron.Burst> Bursts = []; }

    readonly SpaceLog _log; readonly SpaceFlight[] _f; readonly SpaceShips.Kind[] _k; readonly SpaceWar _war; readonly int _ships; readonly int[] _nth; readonly Sortie[] _out; readonly List<Sortie> _all = []; readonly Action<SpaceSquadron> _enters; int _berths, _shots, _downs;

    /// <summary>flights and kinds: of all units. enters: is told about every new sortie.</summary>
    public SpaceSorties(SpaceLog log, SpaceFlight[] flights, SpaceShips.Kind[] kinds, SpaceWar war, Action<SpaceSquadron> enters)
    {
        _log = log; _f = flights; _k = kinds; _war = war; _enters = enters; _ships = log.Ships.Length; _out = new Sortie[log.Crafts.Length]; _nth = new int[log.Crafts.Length]; var many = new Dictionary<int, int>();
        for (int i = 0; i < log.Crafts.Length; i++) { int c = log.Crafts[i].Carrier; _nth[i] = many[c] = many.GetValueOrDefault(c, -1) + 1; if (c < 0) Leaves(_ships + i, float.NegativeInfinity, false); } // whoever has no carrier is out from the start
        Grow();
    }

    /// <summary>The log has grown: who left, came home, fired or was shot down since.</summary>
    public void Grow()
    {
        for (; _berths < _log.Berths.Count; _berths++)
        {
            var (at, unit, state) = _log.Berths[_berths]; ref var now = ref _out[unit - _ships];
            if (state == SpaceLog.Berth.Launching || state == SpaceLog.Berth.Flying && now == null) { if (now == null) Leaves(unit, at, state == SpaceLog.Berth.Launching); } else if (now == null) continue; else if (state == SpaceLog.Berth.Docking) Docks(now, at); else if (state == SpaceLog.Berth.Flying) now.Dock = float.PositiveInfinity; else { Enters(now, at); now = null; }
        }
        for (; _shots < _log.WingShots.Count; _shots++) if (_log.WingShots[_shots] is { From: >= 0 } s && _log.IsCraft(s.From)) Fires(s);
        for (; _downs < _log.Downs.Count; _downs++) { var (at, unit) = _log.Downs[_downs]; if (_out[unit - _ships] is { } now) { now.Q.Dead = at; _out[unit - _ships] = null; } }
    }

    /// <summary>The squadron as it is drawn now, null while it is aboard: where it is in the picture (Way) is not where the rules have it while it leaves a door or comes home.</summary>
    public SpaceSquadron Of(int unit) => _out[unit - _ships]?.Q;

    void Leaves(int unit, float at, bool door)
    {
        var u = _log.Units[unit]; var f = _f[unit]; var o = new Sortie { Unit = unit, Carrier = u.Carrier }; if (door && u.Carrier >= 0 && _k[u.Carrier].Doors is { Length: > 0 } doors) o.Door = doors[_nth[unit - _ships] % doors.Length];
        f.High = 90 + 16 * (unit % 3); // over the decks and the turrets of ships, and not all in one sheet
        o.Q = new SpaceSquadron(u.Class, u.Hand, unit) { Since = at, Way = t => Way(o, t), Health = t => f.Hull(Math.Min(t, o.In)), Shield = t => f.Shield(Math.Min(t, o.In)), Seen = t => u.Hand || t > o.In || f.There(t) && f.Seen(t), Heads = t => f.Heading(Math.Min(t, o.In)), Fired = t => o.Bursts.Where(b => t >= b.At && t < b.At + 1.6f) };
        _out[unit - _ships] = o; _all.Add(o); _enters(o.Q);
    }

    const float Ahead = 0.1f; // seconds the picture is on already when it hears of it: from then on it grows smaller, without a jump
    /// <summary>
    /// For the rules it is in as soon as it is near enough to the hull, and that can be 150 metres before the bow or beside the ship. It does not vanish there: at the speed it has it flies on to its door or its place on the deck. Nobody can hit it any more, and it is
    /// a second at most. rule: m7-space-battle §14.3 (Recall)
    /// </summary>
    void Enters(Sortie o, float at)
    {
        o.Q.Home = at; float last = at - _log.Tick; if (o.Lands is not { } lands || !_f[o.On].There(last) || last <= o.Q.Since) return;
        o.From = _f[o.On].Pose(last).AffineInverse() * Way(o, last); o.Takes = Math.Min(o.From.DistanceTo(lands.At) * SpaceShipSize.Share / Math.Max(120, o.Q.Speed(last)), 1); o.In = last; o.Q.Home = Math.Max(at, last + o.Takes); o.Q.Shrinks = Math.Clamp(o.Q.Home - at - Ahead, 0, 0.6f);
    }

    Vector3 Way(Sortie o, float t)
    {
        if (t > o.In && o.Lands is { } at) return _f[o.On].Pose(t) * o.From.Lerp(at.At, o.Takes > 0 ? Math.Min(1, (t - o.In) / o.Takes) : 1);
        var p = _f[o.Unit].Place(t); float age = t - o.Q.Since;
        if (o.Door is { } door && age < Out) { var ship = _f[o.Carrier].Pose(t); p = (ship * (door.At + door.Way * (_f[o.Unit].Speed(o.Q.Since + 0.1f).Length() * Math.Max(0, age)))).Lerp(p, Mathf.SmoothStep(0, Out, age)); }
        if (t > o.Dock && o.Lands is { } lands) { var ship = _f[o.On].Pose(t); float left = Left(o, ship, p); p = p.Lerp(ship * (lands.At + lands.Way * left * Stretch * 0.8f), 1 - Mathf.SmoothStep(0.12f, 0.9f, left)); }
        return p;
    }

    /// <summary>It turns into its last stretch: where on the ship will it land? Through a door that looks to where it comes from, else on the deck under its way. rule: m7-space-battle §14.3 (Recall)</summary>
    void Docks(Sortie o, float at)
    {
        o.Dock = at; o.Lands = null; var place = _f[o.Unit].Place(at); var into = place + _f[o.Unit].Speed(at).Normalized() * Stretch * 0.9f; o.On = -1; float near = Stretch;
        for (int i = 0; i < _ships; i++) if (_log.Units[i].Hand == _log.Units[o.Unit].Hand && _f[i].There(at) && at < _f[i].Dead) { var pose = _f[i].Pose(at); var q = pose.AffineInverse() * into; float half = _k[i].Length / 2, off = new Vector2(q.X, q.Z - Math.Clamp(q.Z, -half, half)).Length(); if (off < near) { near = off; o.On = i; } } // it flies at the ship that takes it in: the log does not name it
        if (o.On < 0) return;
        var k = _k[o.On]; var p = _f[o.On].Pose(at).AffineInverse() * place; o.Spot = 0; for (int i = 0; i < 4; i++) o.Spot = k.Length * LandsAt * (p.Z - o.Spot) / Math.Max(1, new Vector2(p.X, p.Z - o.Spot).Length()); // as the rules have it: the nearer to an end, the more it comes from there
        var from = new Vector3(p.X, 0, p.Z - o.Spot).Normalized(); o.Lands = null; float best = 0.35f; int nth = _nth[o.Unit - _ships];
        for (int i = 0; i < k.Doors.Length; i++) { var d = k.Doors[(i + nth) % k.Doors.Length]; float looks = d.Way.Dot(from); if (looks > best + 0.01f) { best = looks; o.Lands = d; } }
        if (o.Lands == null) { float side = Mathf.Round(Mathf.RadToDeg(MathF.Atan2(from.X, from.Z)) / 45) * Mathf.Pi / 4; var way = new Vector3(MathF.Sin(side), 0, MathF.Cos(side)); float z = Mathf.Round(o.Spot / 40) * 40; o.Lands = (k.Above(0, z) + Vector3.Up * 4, (way + Vector3.Up * 0.25f).Normalized()); }
    }

    /// <summary>Where the rules let it land, as a share of the length from the middle of the ship: SpaceBattle.LandsAt.</summary>
    const float LandsAt = 0.4f;

    /// <summary>How much of the last stretch home lies before it, 1 to 0.</summary>
    float Left(Sortie o, Transform3D ship, Vector3 p) { var q = ship.AffineInverse() * p; return Math.Clamp((new Vector2(q.X, q.Z - o.Spot).Length() * SpaceShipSize.Share - 25) / Stretch, 0, 1); }

    void Fires(SpaceLog.Shot s)
    {
        if (_all.LastOrDefault(q => q.Unit == s.From && q.Q.Since <= s.Fired) is not { } o) return;
        if (s.Gun != SpaceLog.Gun.Torpedo) { var from = o.Q.Way(s.Fired); o.Bursts.Add(new(s.Fired, s.Shells.Length, Math.Max(60, from.DistanceTo(_f[s.At].Place(s.Lands)) - (_log.IsCraft(s.At) ? 40 : 70)), s.Shells.Any(q => q.Hit))); return; }
        if (_log.IsCraft(s.At)) return; var spots = _war.Spots(s); var foe = _f[s.At]; float wide = SpaceScene.BurstWide(_k[s.At].Length) * 0.62f;
        for (int k = 0; k < spots.Length; k++) { var spot = spots[k]; bool hits = s.Shells[k].Hit; float lands = s.Lands; o.Q.Torpedoes.Add(new(s.Fired, k % 2 == 0 ? -1 : 1, lands, age => foe.Pose(lands + age) * spot + (hits ? default : new Vector3(0, 60, 0)), wide) { Misses = !hits, On = _k[s.At].Name }); }
    }

    /// <summary>The doors that somebody uses now: lights run out along the deck to them, and light falls out of them.</summary>
    public void Draw(SpaceScene s, float t)
    {
        _lit.Clear();
        foreach (var o in _all)
        {
            if (t < o.Q.Since - 0.1f) continue;
            if (o.Door is { } door && _f[o.Carrier].There(t) && s.Ships[o.Carrier].Node.Visible && Math.Clamp(1 - (t - o.Q.Since - 1.4f) / 0.8f, 0, 1) is > 0 and var leaving) SpaceHangars.Lights(s, s.Ships[o.Carrier], door, t, leaving, false);
            if (o.Lands is { } lands && t >= o.Dock && _f[o.On].There(t) && s.Ships[o.On].Node.Visible && Math.Clamp((t - o.Dock) / 0.4f, 0, 1) * Math.Clamp(1 - (t - o.Q.Home) / 0.9f, 0, 1) is > 0 and var coming && coming > _lit.GetValueOrDefault((o.On, lands))) _lit[(o.On, lands)] = coming; // several land one behind the other: one light
        }
        foreach (var ((on, lands), light) in _lit) SpaceHangars.Lights(s, s.Ships[on], lands, t, light, true);
    }
    readonly Dictionary<(int On, (Vector3 At, Vector3 Way) Lands), float> _lit = new();
}
