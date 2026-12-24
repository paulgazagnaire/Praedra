using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The fight of a battle log, made ready for the eye: from which barrel every shell leaves, which spot of which hull it strikes, what a ship looks like after it. All of it comes from the log's events
/// (fire, land, shield, destroyed); nothing here hits, hurts or kills. Nothing remembers the picture before: SpaceScene.War.cs draws any moment from these lists.
/// Places in metres, moments in seconds of the battle's clock.
/// </summary>
public sealed class SpaceWar
{
    /// <summary>One shell or one slug on its way. Strikes: it ends at To; if not, To is where it passes and it flies on until Ends. Local: the spot on the hull it strikes, in the ship's own axes.</summary>
    public readonly record struct Round(Vector3 From, Vector3 To, Vector3 Local, float Leaves, float Lands, float Ends, bool Strikes, int Seed);
    /// <summary>One turn of a turret with its shells. Muzzle: the end of its barrels in the ship's own axes. Until: when nothing of it is left to see.</summary>
    public sealed record Turn(SpaceLog.Shot Shot, Vector3 Muzzle, Vector3 Way, Round[] Rounds, float Until);
    /// <summary>A spot where a heavy shell tore a hull open.</summary>
    public readonly record struct Wound(float At, Vector3 Local, float Wide);

    public const float ShellSpeed = 1100, SlugSpeed = 2000, ShellLong = 170, FliesOn = 2; // checks G4, K1, G8
    const float Fan = 15; // degrees (check K1)

    public readonly List<Turn> Turns = new();
    /// <summary>By ship: its wounds in the order they came; the moment its hull fell below two thirds, below one third and below a sixth; how it dies.</summary>
    public readonly List<Wound>[] Wounds; public readonly float[] Hurt, Broken, Lost; public readonly Vector3[][] Fires; public readonly Death[] Dies;
    /// <summary>By ship: when the Hand began to see it and when it lost it.</summary>
    public readonly List<(float From, float To)>[] Sight;
    float _longest = 1;

    /// <summary>How a ship dies, by its size (the table under check L20): how long fires run along it, how many pods leave, how wide the burst is, in how many seconds the hole in the gas closes. Cut: where it breaks, metres astern of its middle.</summary>
    public sealed record Death(float At, float Burn, int Pods, float Wide, float Closes, float Cut) { public float Bursts => At + Burn; }

    readonly SpaceFlight[] _f; readonly SpaceShips.Kind[] _k;

    public SpaceWar(SpaceLog log, SpaceFlight[] flights, SpaceShips.Kind[] kinds)
    {
        _f = flights; _k = kinds; int n = kinds.Length; Wounds = Enumerable.Range(0, n).Select(_ => new List<Wound>()).ToArray(); Hurt = new float[n]; Broken = new float[n]; Lost = new float[n]; Fires = new Vector3[n][]; Dies = new Death[n]; Sight = new List<(float, float)>[n];
        foreach (var s in log.Shots) Turns.Add(Make(log, s));
        for (int i = 0; i < n; i++) Judge(log, i);
    }

    static float H(int a, int b = 0) => SpaceScene.H(a, b);

    Turn Make(SpaceLog log, SpaceLog.Shot s)
    {
        var kind = _k[s.From]; var mount = Mount(log.Ships[s.From], kind, s.Mount); var at = _f[s.From].Pose(s.Fired); var foe = _f[s.At].Pose(s.Lands); int seed = s.N * 17 + 3;
        var aim = (s.Gun == SpaceLog.Gun.Heavy ? s.To : foe.Origin) - at * mount; aim.Y = 0; aim = aim.Normalized(); var muzzle = mount + at.Basis.Transposed() * aim * (s.Gun == SpaceLog.Gun.Heavy ? 24 : 7);
        Round[] rounds; float until;
        if (s.Gun == SpaceLog.Gun.Ciws) { rounds = Slugs(s, muzzle, seed); until = rounds.Max(r => r.Ends) + 0.5f; }
        else
        {
            rounds = new Round[s.Shells.Length]; var side = aim.Cross(Vector3.Up) * (s.Gun == SpaceLog.Gun.Heavy ? 9 : 0);
            for (int k = 0; k < rounds.Length; k++)
            {
                var q = s.Shells[k]; var from = at * muzzle + side * (k - (rounds.Length - 1) * 0.5f); bool rock = s.End == SpaceLog.End.Rock, strikes = rock || q.Hit && s.End is not (SpaceLog.End.Gone or SpaceLog.End.Missed); Vector3 local = default, to;
                if (rock) to = s.RockAt + side * (k - (rounds.Length - 1) * 0.5f);
                else if (strikes) { local = _k[s.At].Strike(-q.Along * _k[s.At].Length, foe.Basis.Transposed() * (from - foe.Origin)); to = foe * local; }
                else { float half = _k[s.At].Length * 0.5f, off = q.Miss != 0 ? q.Miss : (H(seed, k) < 0.5f ? -1 : 1) * 90; to = foe * new Vector3(0, 0, off > 0 ? -half - off : half - off); }
                rounds[k] = new Round(from, to, local, s.Fired, s.Lands, strikes ? s.Lands : s.Lands + FliesOn, strikes, seed + k * 7);
                if (strikes && s.Gun == SpaceLog.Gun.Heavy && s.End == SpaceLog.End.Hull) Wounds[s.At].Add(new Wound(s.Lands, local, SpaceScene.BurstWide(_k[s.At].Length)));
            }
            until = s.Lands + (s.Gun == SpaceLog.Gun.Heavy ? 6.5f : 3);
        }
        _longest = Math.Max(_longest, until - s.Fired); return new Turn(s, muzzle, aim, rounds, until);
    }

    /// <summary>One second of a gun: ten slugs, fanned out (check K1). When the burst hits, every third one meets the hull around the spot the rules name; the others fly on past it.</summary>
    Round[] Slugs(SpaceLog.Shot s, Vector3 muzzle, int seed)
    {
        var all = new Round[10]; var foe = _f[s.At]; var q = s.Shells[0]; bool hits = q.Hit && s.End is not (SpaceLog.End.Gone or SpaceLog.End.Missed); float half = Mathf.DegToRad(Fan / 2);
        for (int i = 0; i < all.Length; i++)
        {
            float leaves = s.Fired + i * 0.1f; var from = _f[s.From].Pose(leaves) * muzzle; float far = from.DistanceTo(foe.Place(leaves)), lands = leaves + far / SlugSpeed; var then = foe.Pose(lands); int own = seed + i * 5;
            if (hits && i % 3 == 0)
            {
                var local = _k[s.At].Strike(-(q.Along + (H(own, 1) - 0.5f) * 0.10f) * _k[s.At].Length, then.Basis.Transposed() * (from - then.Origin), true); all[i] = new Round(from, then * local, local, leaves, lands, lands, true, own); continue;
            }
            float off = q.Hit ? 0 : (q.Miss > 0 ? -1 : 1) * (_k[s.At].Length * 0.5f + Math.Abs(q.Miss)); var d = (then * new Vector3(0, 0, off) - from).Normalized().Rotated(Vector3.Up, (H(own, 2) + H(own, 3) - 1) * half * 1.25f); d.Y += (H(own, 4) - 0.5f) * half * 0.8f;
            float runs = Math.Max(far * 1.2f, far + 250); all[i] = new Round(from, from + d.Normalized() * far, default, leaves, lands, leaves + runs / SlugSpeed, false, own);
        }
        return all;
    }

    /// <summary>Where a turret stands on the drawn hull: the one of the model nearest to the log's.</summary>
    static Vector3 Mount(SpaceLog.Ship ship, SpaceShips.Kind k, string id)
    {
        if (!ship.Turrets.TryGetValue(id, out var t)) return new Vector3(0, k.Size.Y * 0.4f, 0);
        return k.Turrets.Select(q => q.At).MinBy(p => new Vector2(p.X - t.Across, p.Z + t.Along).Length() + ((p.Y < 0) == t.Belly ? 0 : 20));
    }

    void Judge(SpaceLog log, int i)
    {
        var f = _f[i]; var k = _k[i]; float below(float part) { for (int t = 0; t <= log.Last; t++) if (f.There(t * log.Tick) && f.Hull(t * log.Tick) < part) return t * log.Tick; return float.PositiveInfinity; }
        Hurt[i] = below(2 / 3f); Broken[i] = below(1 / 3f); Lost[i] = below(1 / 6f);
        // it burns where it was hit: the smoke comes from the wound that took it below two thirds, the fires from that one and from another a good way off
        var by = Wounds[i].Where(w => w.At <= Math.Min(Hurt[i], 1e6f) + 0.05f).ToList(); var first = by.Count > 0 ? by[^1].Local : k.Strike(k.Length * 0.12f, Vector3.Right); var later = Wounds[i].Where(w => w.At <= Broken[i] + 0.05f && Math.Abs(w.Local.Z - first.Z) > k.Length * 0.18f).ToList();
        var second = later.Count > 0 ? later[^1].Local : k.Strike(first.Z > 0 ? first.Z - k.Length * 0.35f : first.Z + k.Length * 0.35f, first.X > 0 ? Vector3.Left : Vector3.Right);
        // two more places at the very end: the middles of the two longest stretches that do not burn yet
        float[] ends = [-k.Length * 0.46f, Math.Min(first.Z, second.Z), Math.Max(first.Z, second.Z), k.Length * 0.46f]; var free = Enumerable.Range(0, 3).OrderByDescending(q => ends[q + 1] - ends[q]).Take(2).Select(q => (ends[q] + ends[q + 1]) / 2).ToArray();
        Fires[i] = [first, second, k.Strike(free[0], first.X > 0 ? Vector3.Left : Vector3.Right), k.Strike(free[1], first.X > 0 ? Vector3.Right : Vector3.Left)];
        foreach (var d in log.Deaths) if (d.Ship == i)
        {
            float l = k.Length; var (burn, pods, wide, closes) = l > 1500 ? (20f, 12, 1200f, 15f) : l > 600 ? (6f, 6, 700f, 10f) : l > 350 ? (3f, 4, l, 7f) : (1.5f, 2, l, 5f); // Mandate and Jubilee are large, Rake and Warrant medium, Writ and Wasp small
            Dies[i] = new Death(d.At, burn, pods, wide, closes, Math.Clamp(first.Z, -l * 0.12f, l * 0.16f));
        }
        var seen = Sight[i] = new List<(float, float)>(); if (log.Ships[i].Hand) { seen.Add((-10, float.PositiveInfinity)); return; }
        for (int t = 0; t <= log.Last; t++)
        {
            float at = t * log.Tick; bool now = f.There(at) && f.Seen(at); if (at > f.Dead) break; bool was = seen.Count > 0 && float.IsPositiveInfinity(seen[^1].Item2);
            if (now && !was) seen.Add((t == 0 ? -10 : at, float.PositiveInfinity)); else if (!now && was) seen[^1] = (seen[^1].Item1, at);
        }
    }

    /// <summary>How much of a ship the Hand sees at this moment: it fades in within a second and out again (0 to 1).</summary>
    public float Shown(int ship, float t)
    {
        float best = 0; foreach (var (from, to) in Sight[ship]) { if (from > t) break; best = Math.Max(Math.Min(1, t - from), 0) * (t < to ? 1 : 0) + (t >= to ? Math.Clamp(1 - (t - to), 0, 1) * Math.Min(1, to - from) : 0); } return best;
    }

    /// <summary>Every turn of a turret of which something can still be seen at this moment.</summary>
    public IEnumerable<Turn> Now(float t)
    {
        int lo = 0, hi = Turns.Count; float from = t - _longest; while (lo < hi) { int m = (lo + hi) / 2; if (Turns[m].Shot.Fired < from) lo = m + 1; else hi = m; }
        for (int i = lo; i < Turns.Count && Turns[i].Shot.Fired <= t; i++) if (Turns[i].Until >= t) yield return Turns[i];
    }
}
