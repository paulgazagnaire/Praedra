using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The close-in guns (check K1 as changed by order 60, after Paul: "straight lines that curve when the gun adapts the firing direction"). Every gun has ONE aim that moves smoothly and leads its target; each slug leaves the way
// the gun points at that moment and flies dead straight. Nothing else bends the stream. The turns of the log only say when the gun fires, at whom, and whether it hits.
public sealed partial class SpaceWar
{
    /// <summary>Metres a second; metres; the bell curve of the spread, each way, in radians: 80% of the slugs within a circle of 8 thousandths of the distance.</summary>
    public const float SlugSpeed = 1100, SlugLong = 16, SlugSpread = 0.0022f;
    const float WalksFor = 0.45f, WalksFrom = 5, Swaps = 0.35f, Lasts = 1.05f, Joins = 1.6f, Every = 0.1f; // seconds and degrees a new stream takes onto its target; seconds without fire from one target to the next; seconds a turn lasts if none follows; seconds between two turns of one stream; seconds between two moments the aim is worked out for
    const float SparksEach = 0.2f; readonly float _rate; readonly int _sparks; // seconds between two slugs of a gun that make sparks on the hull: as many a second as before

    /// <summary>One turn of a gun as a piece of its stream. Began: when the stream began. Over: this turn misses, the stream passes over the hull; Was: so did the turn before.</summary>
    internal sealed class Burst { public int Id, Turn, Target; public float At, Ends, Began; public bool Over, Was; public (Vector3 From, Vector3 Way)[] Aim; }
    readonly Dictionary<(int Ship, int Gun), List<Burst>> _bursts = new(); // a shooter nobody sees has no gun: each of its turns stands alone

    /// <summary>One more turn of a gun. It goes on where the last one ends, or begins a new stream.</summary>
    Burst Begin(SpaceLog.Shot s)
    {
        bool seen = s.From >= 0; var key = seen ? (s.From, _guns[s.From].TryGetValue(s.Mount ?? "", out int g) ? g : -1) : (-1, s.N); if (!_bursts.TryGetValue(key, out var l)) _bursts[key] = l = new(); var last = l.Count > 0 ? l[^1] : null; bool same = last != null && last.Target == s.At && s.Fired - last.At < Joins;
        if (last != null) Cut(last, same || s.Turned < 0 ? s.Fired : s.Turned); float at = last == null || same ? s.Fired : Math.Max(s.Fired, last.Ends + Swaps); var q = s.Shells[0]; bool over = !q.Hit || s.End is SpaceLog.End.Gone or SpaceLog.End.Missed;
        var b = new Burst { Id = seen ? s.From * 64 + key.Item2 + 2 : -s.N, Turn = Turns.Count, Target = s.At, At = at, Ends = at + (seen ? Lasts : 0.6f), Began = same ? last.Began : seen ? at : -99, Over = over, Was = same ? last.Over : over }; l.Add(b); return b;
    }

    /// <summary>The gun stops firing at that moment, or its next turn goes on from there. What is in the air flies on.</summary>
    void Cut(Burst b, float at)
    {
        if (at >= b.Ends) return; b.Ends = Math.Max(at, b.At); if (b.Turn < Turns.Count) Turns[b.Turn] = Turns[b.Turn] with { Rounds = Turns[b.Turn].Rounds.Where(r => r.Leaves < b.Ends).ToArray() };
    }

    /// <summary>Where the gun aims at a target: a spot on the side it sees, wandering slowly along the hull; over: so high above it that nothing touches.</summary>
    Vector3 Aimed(int target, int id, Vector3 from, float t, float over)
    {
        var size = _k[target].Size; float nose = -Mathf.DegToRad(_f[target].Nose(t)), along = (0.20f * MathF.Sin(MathF.Tau * (t / 6 + H(id, 1))) + 0.04f * MathF.Sin(MathF.Tau * (t / 2.3f + H(id, 2)))) * _k[target].Length; var place = Drifts(target, t); var side = (from - place).Rotated(Vector3.Up, -nose).Normalized();
        return place + new Vector3(side.X * size.X * 0.3f, size.Y * 0.2f + over * (size.Y * 0.4f + 14), along).Rotated(Vector3.Up, nose);
    }
    Vector3 Drifts(int ship, float t) => t > _f[ship].Dead ? _f[ship].Pose(t).Origin : _f[ship].Place(t);

    /// <summary>The muzzle and the way it points at that moment.</summary>
    (Vector3 From, Vector3 Way) Points(SpaceLog.Shot s, SpaceGuns.Gun gun, Burst b, float t)
    {
        bool seen = s.From >= 0; var ship = seen ? _f[s.From].Pose(t) : new Transform3D(Basis.Identity, s.Out); var from = ship * gun.Pivot; float over = Mathf.Lerp(b.Was ? 1 : 0, b.Over ? 1 : 0, Mathf.SmoothStep(0, 0.3f, t - b.At)), lands = t; Vector3 aim = default;
        for (int i = 0; i < 3; i++) { aim = Aimed(s.At, b.Id, from, lands, over); lands = t + from.DistanceTo(aim) / Speed(s, from.DistanceTo(aim)); }
        float left = 1 - (t - b.Began) / WalksFor, off = left > 0 ? Mathf.DegToRad(WalksFrom) * left * left * (H(s.From * 9 + s.At, (int)(b.Began / 10)) < 0.5f ? -1 : 1) : 0; // a new stream comes in from ahead or from behind, those of one ship from the same side
        if (seen) from = ship * gun.Muzzle(gun.Turn(ship.Basis.Transposed() * (aim - from).Rotated(Vector3.Up, off))); return (from, (aim - from).Normalized().Rotated(Vector3.Up, off));
    }
    /// <summary>As soon as the log names a flight time, the slugs take it.</summary>
    static float Speed(SpaceLog.Shot s, float far) => s.Lands > s.Fired + 0.15f ? far / (s.Lands - s.Fired) : SlugSpeed;

    /// <summary>The slugs of one turn. before: the same turn as it was laid out a tick ago; what has left the gun by now keeps its way, only where it ends is looked up again.</summary>
    Round[] Slugs(SpaceLog.Shot s, SpaceGuns.Gun gun, Burst b, Round[] before, float now)
    {
        if (b.Aim == null || b.Ends > now) { b.Aim = new (Vector3, Vector3)[(int)MathF.Ceiling((b.Ends - b.At) / Every) + 1]; for (int i = 0; i < b.Aim.Length; i++) b.Aim[i] = Points(s, gun, b, b.At + i * Every); }
        var all = new List<Round>(33); var hull = _k[s.At]; float wide = hull.Size.X * 0.36f, half = hull.Length * 0.48f;
        for (int j = (int)MathF.Ceiling(b.At * _rate) - 1; ; j++)
        {
            float leaves = (j + 0.85f * H(b.Id * 31 + 7, j)) / _rate; if (leaves < b.At) continue; if (leaves >= b.Ends) break; // at a loose moment inside its thirtieth of a second: even gaps would stand still at 30 or 60 pictures a second
            var old = before != null && all.Count < before.Length ? before[all.Count] : default; if (old.Leaves > 0 && old.Lands <= now) { all.Add(old); continue; }
            Vector3 from, d; int seed = unchecked(b.Id * 100003 + j * 7); if (old.Leaves > 0 && leaves <= now) { from = old.From; d = (old.To - old.From).Normalized(); }
            else { (from, d) = Along(b, leaves); var side = d.Cross(Vector3.Up).Normalized(); d = (d + (side * Bell(seed, 11) + side.Cross(d) * Bell(seed, 21)) * SlugSpread).Normalized(); }
            float far = from.DistanceTo(Drifts(s.At, leaves)), speed = Speed(s, far); far = from.DistanceTo(Drifts(s.At, leaves + far / speed)); float lands = leaves + far / speed;
            // the hull it meets, seen from above, where the ship is when it arrives
            float nose = -Mathf.DegToRad(_f[s.At].Nose(lands)); var o = (from - Drifts(s.At, lands)).Rotated(Vector3.Up, -nose); var w = d.Rotated(Vector3.Up, -nose); var (inX, outX) = Slab(o.X, w.X, wide); var (inZ, outZ) = Slab(o.Z, w.Z, half); float meets = Math.Max(inX, inZ);
            if (b.Over || meets <= 0 || meets > Math.Min(outX, outZ)) { all.Add(new Round(from, from + d * far, default, leaves, lands, leaves + Math.Max(far * 1.2f, far + 250) / speed, false, seed)); continue; }
            lands = leaves + meets / speed; bool sparks = j % _sparks == 0 && Known(s.At, lands); all.Add(new Round(from, from + d * meets, sparks ? hull.Strike(o.Z + w.Z * meets, -w + Vector3.Up * 0.7f, true) : default, leaves, lands, lands, sparks, seed));
        }
        return all.ToArray();
        static (float, float) Slab(float o, float d, float half) { if (Math.Abs(d) < 1e-5f) return Math.Abs(o) < half ? (-1e9f, 1e9f) : (1e9f, -1e9f); float a = (-half - o) / d, b = (half - o) / d; return (Math.Min(a, b), Math.Max(a, b)); }
    }
    /// <summary>A bell curve around 0.</summary>
    static float Bell(int a, int b) => MathF.Sqrt(-2 * MathF.Log(Math.Max(1e-6f, H(a, b)))) * MathF.Cos(MathF.Tau * H(a, b + 1));

    static (Vector3 From, Vector3 Way) Along(Burst b, float t) { float x = Math.Clamp((t - b.At) / Every, 0, b.Aim.Length - 1.001f); int k = (int)x; var (p, u) = b.Aim[k]; var (q, v) = b.Aim[Math.Min(k + 1, b.Aim.Length - 1)]; return (p.Lerp(q, x - k), u.Lerp(v, x - k).Normalized()); }

    /// <summary>A new stream: the turret swings to where it begins. rule of the picture only: when nothing follows for some seconds it goes back to its rest.</summary>
    void SwingsTo(SpaceLog.Shot s, int g, Burst b)
    {
        if (b.Began != b.At) return; var l = _swings[s.From][g]; var all = _bursts[(s.From, g)]; float last = all.Count > 1 ? all[^2].Ends : -99, begins = Math.Max(last, s.Turned >= 0 && s.Turned < s.Fired ? s.Turned : s.Fired - 0.5f); if (last > 0 && begins - last > 8) l.Add(new Swing(last + 5, 2.5f, Vector3.Zero, last));
        l.Add(new Swing(begins, Math.Clamp(b.At - begins - 0.05f, 0.15f, 1.35f), b.Aim[0].Way with { Y = 0 }, b.At));
    }

    /// <summary>How far a close-in gun has turned: along its stream while it fires, then it stays there until it swings to the next target or to its rest.</summary>
    float Follows(int ship, int gun, List<Burst> all, float t)
    {
        var g = _k[ship].Turrets[gun]; var back = _f[ship].Pose(t).Basis.Transposed(); int i = all.Count - 1; while (i >= 0 && all[i].At > t) i--; float from = i < 0 ? 0 : g.Turn(back * Along(all[i], Math.Min(t, all[i].Ends)).Way); if (i >= 0 && t < all[i].Ends) return from;
        var l = _swings[ship][gun]; int k = l.Count - 1; while (k >= 0 && l[k].At > t) k--; if (k < 0 || i >= 0 && l[k].At < all[i].Ends - 0.01f) return from; return from + Mathf.AngleDifference(from, l[k].Way == Vector3.Zero ? 0 : g.Turn(back * l[k].Way)) * Mathf.SmoothStep(0, 1, Math.Clamp((t - l[k].At) / l[k].Takes, 0, 1));
    }

    /// <summary>For the check (order 60): how wide 80% of so many slugs lie a kilometre away from a gun and a target that stand still, the largest jump of an aim from one tick to the next while a gun keeps its target (once it has walked onto it), in degrees, and the longest time two turns of one gun fire at once.</summary>
    public (float Circle, float Jump, float Twice, int Many) Streams()
    {
        var off = Enumerable.Range(0, 1000).Select(i => new Vector2(Bell(i * 7, 11), Bell(i * 7, 21)).Length() * SlugSpread * 1000).Order().ToArray(); float jump = 0, twice = 0;
        foreach (var l in _bursts.Values) for (int i = 0; i < l.Count; i++) { for (float t = Math.Max(l[i].At, l[i].Began + WalksFor); t + 0.1f <= l[i].Ends; t += 0.1f) jump = Math.Max(jump, Along(l[i], t).Way.AngleTo(Along(l[i], t + 0.1f).Way)); if (i > 0) { twice = Math.Max(twice, l[i - 1].Ends - l[i].At); if (l[i].Began == l[i - 1].Began && l[i].At - l[i - 1].Ends < 0.01f) jump = Math.Max(jump, Along(l[i - 1], l[i - 1].Ends).Way.AngleTo(Along(l[i], l[i].At).Way)); } }
        return (off[800] * 2, Mathf.RadToDeg(jump), twice, _bursts.Values.Sum(l => l.Count(b => b.Began == b.At)));
    }
}
