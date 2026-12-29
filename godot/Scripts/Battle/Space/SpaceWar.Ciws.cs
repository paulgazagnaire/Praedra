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
    /// <summary>At torpedoes the slugs fly faster and closer together (metres a second; times as many): at 1,100 they met every pair in its last tenth of a second, 30 to 100 m from the hull, and a pair that was shot down looked like one that had struck (order 201).</summary>
    public const float PairSpeed = 3200; const float PairRate = 2, PairWalks = 0.15f, PairSwaps = 0.08f; // the last: from one pair to the next, or from a ship to a pair, the gun only flicks over. With the 0.35 s it takes from ship to ship one pair in five that was shot at from 700 m away still went out within 100 m of the hull
    const float WalksFor = 0.45f, WalksFrom = 5, Swaps = 0.35f, Lasts = 1.25f /* a turn comes every second, and is known up to a fifth of a second after the picture needs it (order 161): the stream would have gaps */, Joins = 1.6f, Every = 0.1f; // seconds and degrees a new stream takes onto its target; seconds without fire from one target to the next; seconds a turn lasts if none follows; seconds between two turns of one stream; seconds between two moments the aim is worked out for
    readonly float _rate;

    /// <summary>What the slugs of a turn do where they arrive (order 61): they fly past over the hull; break on the shield; glance off armour; tear a thin hull; go into the bare engines of an armoured ship.</summary>
    internal enum Ending { Past, Shield, Glance, Bite, Engines }

    /// <summary>One turn of a gun as a piece of its stream. Began: when the stream began. Bare and Over: how far the aim had moved to the stern of a ship without a shield, and up over the hull for slugs that miss, when it began: turns can be a tenth of a second short, and the aim goes on from where it is.</summary>
    internal sealed class Burst { public int Id, Turn, Target; public float At, Ends, Began, Bare, Over; public float OverAt(float t) => Mathf.MoveToward(Over, End == Ending.Past ? 1 : 0, Math.Max(0, t - At) / 0.9f); public float BareAt(float t) => Mathf.MoveToward(Bare, End == Ending.Shield ? 0 : 1, Math.Max(0, t - At) * 0.35f); public Ending End; public (Vector3 From, Vector3 Way)[] Aim; public Burst Before; /* the turn it goes on from */ }
    readonly Dictionary<(int Ship, int Gun), List<Burst>> _bursts = new(); // a shooter nobody sees has no gun: each of its turns stands alone

    /// <summary>One more turn of a gun. It goes on where the last one ends, or begins a new stream.</summary>
    Burst Begin(SpaceLog.Shot s)
    {
        bool seen = s.From >= 0; var key = seen ? (s.From, _guns[s.From].TryGetValue(s.Mount ?? "", out int g) ? g : -1) : (-1, s.N); if (!_bursts.TryGetValue(key, out var l)) _bursts[key] = l = new(); var last = l.Count > 0 ? l[^1] : null; bool same = last != null && last.Target == s.Aims && s.Fired - last.At < Joins;
        if (last != null) Cut(last, same || s.Turned < 0 ? s.Fired : s.Turned); float at = last == null || same ? s.Fired : Math.Max(s.Fired, last.Ends + (s.Toward != null ? PairSwaps : Swaps)); var end = Ends(s);
        var b = new Burst { Id = seen ? s.From * 64 + key.Item2 + 2 : -s.N, Turn = Turns.Count, Target = s.Aims, At = at, Ends = at + (seen ? Lasts : 0.6f), Began = same ? last.Began : seen ? at : -99, End = end, Over = same ? last.OverAt(at) : end == Ending.Past ? 1 : 0, Bare = same ? last.BareAt(at) : end == Ending.Shield ? 0 : 1, Before = same ? last : null }; l.Add(b); return b;
    }

    /// <summary>One turn of a gun at a pair of torpedoes on its way, whose place at every moment is given. Back comes when the slugs meet it. Then the gun stops, whether that pair is down or flies on: what it still has in the air goes past. by: whose torpedoes they are.</summary>
    public float At(SpaceLog.PairShot met, int by, Func<float, Vector3> where)
    {
        if (!_guns[met.Ship].TryGetValue(met.Mount ?? "", out int g)) return met.At; var s = new SpaceLog.Shot { N = met.N, From = met.Ship, At = by, Fired = met.At, Lands = met.At, Gun = SpaceLog.Gun.Ciws, Mount = met.Mount, Arc = "", To = where(met.At), Shells = [new(false, 0, 0, false)], End = SpaceLog.End.Missed, Toward = where };
        Unaim(met.Ship, met.Mount, g); Turns.Add(Make(s)); _open.Add(Turns.Count - 1); Swings(Turns[^1]); var b = Turns[^1].Stream; float begins = b.Began == b.At ? b.At + PairWalks * 0.7f : b.At, meets = begins; for (int i = 0; i < 3; i++) meets = begins + _f[met.Ship].Place(begins).DistanceTo(where(meets)) / PairSpeed;
        Cut(b, begins + 0.15f); /* also when that pair flies on: one shot in ten misses, the gun has had its turn at it, and a stream that goes on beside it looks as if it hit nothing for seconds (Rules lead, 18:20) */ return meets;
    }

    /// <summary>What becomes of a burst, as the rules have settled it: armour stops everything but what comes from behind into bare engines. rule: m7-space-battle §12.10</summary>
    Ending Ends(SpaceLog.Shot s) => !s.Shells[0].Hit || s.End is SpaceLog.End.Gone or SpaceLog.End.Missed ? Ending.Past : s.End switch { SpaceLog.End.Shield or SpaceLog.End.Bounced => Ending.Shield, SpaceLog.End.Engines => Ending.Engines, _ => _ships[s.At].Armoured ? Ending.Glance : Ending.Bite };

    /// <summary>The gun stops firing at that moment, or its next turn goes on from there. What is in the air flies on.</summary>
    void Cut(Burst b, float at)
    {
        if (at >= b.Ends) return; b.Ends = Math.Max(at, b.At); if (b.Turn < Turns.Count) Turns[b.Turn] = Turns[b.Turn] with { Rounds = Turns[b.Turn].Rounds.Where(r => r.Leaves < b.Ends).ToArray() };
    }

    /// <summary>Where the gun aims at a target: a spot on the side it sees, wandering slowly along the hull (near by over fewer metres: the gun would have to whip round); over: so high above it that nothing touches; bare: it has armour and no shield, so whoever comes round behind it aims more and more at the stern, where the engines are.</summary>
    Vector3 Aimed(int target, int id, Vector3 from, float t, float over, float bare)
    {
        var size = Body(target); float nose = -Mathf.DegToRad(_f[target].Nose(t)), sway = 0.20f * MathF.Sin(MathF.Tau * (t / 6 + H(id, 1))) + 0.04f * MathF.Sin(MathF.Tau * (t / 2.3f + H(id, 2))), length = size.Z; var place = Drifts(target, t); sway *= Math.Clamp(from.DistanceTo(place) / 2500, 0.3f, 1); var side = (from - place).Rotated(Vector3.Up, -nose).Normalized(); float stern = bare * (1 - Mathf.SmoothStep(Mathf.Pi / 4, Mathf.Pi * 0.62f, side.AngleTo(Vector3.Back)));
        return place + new Vector3(Mathf.Lerp(side.X * 0.3f, sway, stern) * size.X, size.Y * 0.2f * (1 - stern) + over * (size.Y * 0.4f + 14), Mathf.Lerp(sway, 0.49f, stern) * length).Rotated(Vector3.Up, nose);
    }
    /// <summary>Where the thing is that it fires at.</summary>
    Vector3 There(SpaceLog.Shot s, float t) => s.Toward?.Invoke(t) ?? Drifts(s.At, t);
    Vector3 Drifts(int ship, float t) => t > _f[ship].Dead ? _f[ship].Pose(t).Origin : _f[ship].Place(t);

    /// <summary>The muzzle and the way it points at that moment.</summary>
    (Vector3 From, Vector3 Way) Points(SpaceLog.Shot s, SpaceGuns.Gun gun, Burst b, float t)
    {
        bool seen = s.From >= 0; var ship = seen ? _f[s.From].Pose(t) : new Transform3D(Basis.Identity, s.Out); var from = ship * gun.Pivot; float over = Mathf.SmoothStep(0, 1, b.OverAt(t)), bare = s.Toward == null && _ships[s.At].Armoured ? b.BareAt(t) : 0, lands = t; Vector3 aim = default;
        for (int i = 0; i < 3; i++) { aim = s.Toward?.Invoke(lands) ?? Aimed(s.At, b.Id, from, lands, over, bare); lands = t + from.DistanceTo(aim) / Speed(s, from.DistanceTo(aim)); }
        float left = 1 - (t - b.Began) / (s.Toward != null ? PairWalks : WalksFor), off = left > 0 ? Mathf.DegToRad(WalksFrom) * left * left * (H(s.From * 9 + s.At, (int)(b.Began / 10)) < 0.5f ? -1 : 1) : 0; // a new stream comes in from ahead or from behind, those of one ship from the same side
        if (seen) from = ship * gun.Muzzle(gun.Turn(ship.Basis.Transposed() * (aim - from).Rotated(Vector3.Up, off))); return (from, (aim - from).Normalized().Rotated(Vector3.Up, off));
    }
    /// <summary>As soon as the log names a flight time, the slugs take it.</summary>
    static float Speed(SpaceLog.Shot s, float far) => s.Toward != null ? PairSpeed : s.Lands > s.Fired + 0.15f ? far / (s.Lands - s.Fired) : SlugSpeed;

    /// <summary>Every turn of a gun works out anew how long its slugs fly, and with that how far ahead it aims: after a miss the stream sprang by 2.5 degrees onto a Wasp 1.8 km away. So a turn begins where the last one aimed and swings from there to its own aim.</summary>
    static void Joined(Burst b)
    {
        if (b.Before is not { Aim: { } } last || b.At - last.Ends > 0.01f) return; var hop = new Quaternion(b.Aim[0].Way, Along(last, b.At).Way); for (int i = 0; i * Every < WalksFor && i < b.Aim.Length; i++) { float left = 1 - i * Every / WalksFor; b.Aim[i].Way = (Quaternion.Identity.Slerp(hop, left * left) * b.Aim[i].Way).Normalized(); }
    }

    /// <summary>The slugs of one turn. before: the same turn as it was laid out a tick ago; what has left the gun by now keeps its way, only where it ends is looked up again.</summary>
    Round[] Slugs(SpaceLog.Shot s, SpaceGuns.Gun gun, Burst b, Round[] before, float now)
    {
        if (b.Aim == null || b.Ends > now) { b.Aim = new (Vector3, Vector3)[(int)MathF.Ceiling((b.Ends - b.At) / Every) + 1]; for (int i = 0; i < b.Aim.Length; i++) b.Aim[i] = Points(s, gun, b, b.At + i * Every); Joined(b); }
        var all = new List<Round>(33); var hull = _k[s.At]; float wide = Body(s.At).X * 0.45f, half = Body(s.At).Z * 0.48f;
        float rate = s.Toward != null ? _rate * PairRate : _rate; for (int j = (int)MathF.Ceiling(b.At * rate) - 1; ; j++)
        {
            float leaves = (j + 0.85f * H(b.Id * 31 + 7, j)) / rate; if (leaves < b.At) continue; if (leaves >= b.Ends) break; // at a loose moment inside its thirtieth of a second: even gaps would stand still at 30 or 60 pictures a second
            var old = before != null && all.Count < before.Length ? before[all.Count] : default; if (old.Leaves > 0 && old.Lands <= now) { all.Add(old); continue; }
            Vector3 from, d; int seed = unchecked(b.Id * 100003 + j * 7); if (old.Leaves > 0 && leaves <= now) { from = old.From; d = (old.To - old.From).Normalized(); }
            else { (from, d) = Along(b, leaves); var side = d.Cross(Vector3.Up).Normalized(); d = (d + (side * Bell(seed, 11) + side.Cross(d) * Bell(seed, 21)) * SlugSpread).Normalized(); }
            float far = from.DistanceTo(There(s, leaves)), speed = Speed(s, far); far = from.DistanceTo(There(s, leaves + far / speed)); float lands = leaves + far / speed;
            // the hull it meets, seen from above, where the ship is when it arrives
            float nose = -Mathf.DegToRad(_f[s.At].Nose(lands)); var o = (from - Drifts(s.At, lands)).Rotated(Vector3.Up, -nose); var w = d.Rotated(Vector3.Up, -nose); var (inX, outX) = Slab(o.X, w.X, wide); var (inZ, outZ) = Slab(o.Z, w.Z, half); float meets = Math.Max(inX, inZ);
            if (b.End == Ending.Past || meets <= 0 || meets > Math.Min(outX, outZ)) { all.Add(new Round(from, from + d * far, default, leaves, lands, leaves + Math.Max(far * 1.2f, far + 250) / speed, false, seed)); continue; }
            lands = leaves + meets / speed; if (!Known(s.At, lands)) { all.Add(new Round(from, from + d * meets, default, leaves, lands, lands, false, seed)); continue; }
            var spot = o + w * meets; Vector3 local, off = default; if (b.End == Ending.Engines && hull.Engines.Length > 0) local = hull.Engines.MinBy(e => Math.Abs(e.X - spot.X)) + new Vector3(H(seed, 31) - 0.5f, H(seed, 32) - 0.5f, 0) * hull.Size.X * 0.12f; else if (Craft(s.At)) local = spot; else local = hull.Strike(spot.Z, -w + Vector3.Up * 0.7f, true);
            if (b.End == Ending.Glance) // it leaves at a flat angle, along the plates, and on the side it came from
            {
                bool flank = inX > inZ; float slides = flank ? w.Z : w.X, way = Math.Abs(slides) > 0.35f * H(seed, 33) ? MathF.Sign(slides) : H(seed, 34) < 0.5f ? -1 : 1, outwards = 0.25f + 0.75f * H(seed, 35), up = 0.08f + 0.35f * H(seed, 36);
                local = spot; off = (flank ? new Vector3(-MathF.Sign(w.X) * outwards, up, way) : new Vector3(way, up, -MathF.Sign(w.Z) * outwards)).Rotated(Vector3.Up, nose).Normalized();
            }
            all.Add(new Round(from, from + d * meets, local, leaves, lands, lands, true, seed, false, off));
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
        var g = _k[ship].Turrets[gun]; var back = _f[ship].Pose(t).Basis.Inverse(); int i = all.Count - 1; while (i >= 0 && all[i].At > t) i--; float from = i < 0 ? 0 : g.Turn(back * Along(all[i], Math.Min(t, all[i].Ends)).Way); if (i >= 0 && t < all[i].Ends) return from;
        var l = _swings[ship][gun]; int k = l.Count - 1; while (k >= 0 && l[k].At > t) k--; if (k < 0 || i >= 0 && l[k].At < all[i].Ends - 0.01f) return from; return from + Mathf.AngleDifference(from, l[k].Way == Vector3.Zero ? 0 : g.Turn(back * l[k].Way)) * Mathf.SmoothStep(0, 1, Math.Clamp((t - l[k].At) / l[k].Takes, 0, 1));
    }

    /// <summary>For the check (order 60): how wide 80% of so many slugs lie a kilometre away from a gun and a target that stand still, the largest jump of an aim from one tick to the next while a gun keeps its target (once it has walked onto it), in degrees, and the longest time two turns of one gun fire at once.</summary>
    public string Worst { get; private set; } = ""; // where the largest jump was
    public (float Circle, float Jump, float Twice, int Many) Streams()
    {
        var off = Enumerable.Range(0, 1000).Select(i => new Vector2(Bell(i * 7, 11), Bell(i * 7, 21)).Length() * SlugSpread * 1000).Order().ToArray(); float jump = 0, twice = 0;
        foreach (var ((ship, _), l) in _bursts) for (int i = 0; i < l.Count; i++)
        {
            for (float t = Math.Max(l[i].At, l[i].Began + WalksFor); t + 0.1f <= l[i].Ends; t += 0.1f) Turned(l[i], l[i], t, t + 0.1f); if (i == 0) continue; twice = Math.Max(twice, l[i - 1].Ends - l[i].At); if (l[i].Began == l[i - 1].Began && l[i].At - l[i - 1].Ends < 0.01f) Turned(l[i - 1], l[i], l[i - 1].Ends, l[i].At);
            void Turned(Burst a, Burst b, float from, float to) { float off = Along(a, from).Way.AngleTo(Along(b, to).Way); if (off <= jump) return; jump = off; Worst = b.Target < 0 ? $"{(ship < 0 ? "?" : _k[ship].Name)} on torpedoes at {to:0.00} s" : $"{(ship < 0 ? "?" : _k[ship].Name)} on {_k[b.Target].Name} at {to:0.00} s, {(to > _f[b.Target].Dead ? "dead, " : "")}{(ship < 0 ? 0 : _f[ship].Place(to).DistanceTo(_f[b.Target].Place(to))):0} m away, {a.End} then {b.End}"; }
        }
        return (off[800] * 2, Mathf.RadToDeg(jump), twice, _bursts.Values.Sum(l => l.Count(b => b.Began == b.At)));
    }
}
