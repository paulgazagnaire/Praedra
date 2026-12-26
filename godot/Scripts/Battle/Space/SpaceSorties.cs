using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The squadrons of a battle as the picture flies them: one <see cref="SpaceSquadron"/> for every time a squadron is out. The rules know one way out of a ship and one way home, over its bow; here it leaves through a
/// hangar door of its own ship (<see cref="SpaceHangars"/>) and is on the way of the rules two and a half seconds later, and for the last 600 metres home it swings over to that door again.
/// </summary>
public sealed class SpaceSorties
{
    /// <summary>Seconds from the door to the way of the rules; metres of the last stretch home (m7-space-battle §14.3).</summary>
    const float Out = 2.5f, Stretch = 600;

    sealed class Sortie { public int Unit, Carrier; public SpaceSquadron Q; public float Dock = float.PositiveInfinity; public (Vector3 At, Vector3 Way)? Door; public readonly List<SpaceSquadron.Burst> Bursts = []; }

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
            if (state == SpaceLog.Berth.Launching || state == SpaceLog.Berth.Flying && now == null) { if (now == null) Leaves(unit, at, state == SpaceLog.Berth.Launching); } else if (now == null) continue; else if (state == SpaceLog.Berth.Docking) now.Dock = at; else if (state == SpaceLog.Berth.Flying) now.Dock = float.PositiveInfinity; else { now.Q.Home = at; now = null; }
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
        o.Q = new SpaceSquadron(u.Class, u.Hand, unit) { Since = at, Way = t => Way(o, t), Health = f.Hull, Shield = f.Shield, Seen = t => u.Hand || f.There(t) && f.Seen(t), Heads = f.Heading, Fired = t => o.Bursts.Where(b => t >= b.At && t < b.At + 1.6f) };
        _out[unit - _ships] = o; _all.Add(o); _enters(o.Q);
    }

    Vector3 Way(Sortie o, float t)
    {
        var p = _f[o.Unit].Place(t); if (o.Door is not { } door) return p; float age = t - o.Q.Since;
        if (age < Out) { var ship = _f[o.Carrier].Pose(t); p = (ship * (door.At + door.Way * (_f[o.Unit].Speed(o.Q.Since + 0.1f).Length() * Math.Max(0, age)))).Lerp(p, Mathf.SmoothStep(0, Out, age)); }
        if (t > o.Dock) { var ship = _f[o.Carrier].Pose(t); float left = Left(o, ship, p); p = p.Lerp(ship * (door.At + door.Way * left * Stretch * 0.8f), 1 - Mathf.SmoothStep(0.12f, 0.9f, left)); }
        return p;
    }
    /// <summary>How much of the last stretch home lies before it, 1 to 0.</summary>
    float Left(Sortie o, Transform3D ship, Vector3 p) => Math.Clamp((-ship.Basis.Z.Normalized().Dot(p - ship.Origin) - _log.Ships[o.Carrier].Length / 2 * SpaceShipSize.Share) / Stretch, 0, 1);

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
        foreach (var o in _all)
        {
            if (o.Door is not { } door || !_f[o.Carrier].There(t) || t < o.Q.Since - 0.1f || !s.Ships[o.Carrier].Node.Visible) continue; float leaving = Math.Clamp(1 - (t - o.Q.Since - 1.4f) / 0.8f, 0, 1), coming = t < o.Dock ? 0 : Math.Clamp((t - o.Dock) / 0.4f, 0, 1) * Math.Clamp(1 - (t - o.Q.Home) / 0.9f, 0, 1), on = Math.Max(leaving, coming);
            if (on > 0) SpaceHangars.Lights(s, s.Ships[o.Carrier], door, t, on, coming > leaving);
        }
    }
}
