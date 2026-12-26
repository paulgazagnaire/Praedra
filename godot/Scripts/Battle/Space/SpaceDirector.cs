using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Leads the camera through a stretch of a battle log for a film (`--space-still ... lead=whole`): the whole field for three seconds, one quick move in to ten kilometres (check C4), then two slow moves at most, no cuts.
/// Where it looks and when it moves comes out of the log alone: of all ways to cut the stretch into two or three parts it takes the one in which most of what happens is in the picture. A ship that dies must be in it.
/// </summary>
public sealed class SpaceDirector
{
    public const float Open = 3, Quick = 1.4f, Slow = 5, Wide = 10000, Near = 7000; // seconds and metres
    const float Tall = 0.5625f / 0.788f, Edge = 0.84f; // how deep the picture is on the field, seen from 52 degrees, beside its width; and how much of it counts as inside

    /// <summary>One place the camera stands still at, from this moment on (seconds after the start of the film).</summary>
    public readonly record struct Stand(float From, Vector3 Look, float Across);
    /// <summary>So many metres farther south it looks when it has just moved in, and drifts back until the next move: room under a ship at the lower edge for its flame and its name.</summary>
    public float Lower;
    public readonly List<Stand> Stands = new(); readonly (Vector3 Look, float Across) _whole;

    readonly record struct Thing(float T, Vector3 At, float Weight);

    /// <summary>whole: the view that shows the whole field.</summary>
    public SpaceDirector(SpaceLog log, SpaceFlight[] flights, float start, float length, (Vector3 Look, float Across) whole)
    {
        _whole = whole; var things = new List<Thing>();
        foreach (var s in log.Shots)
        {
            float heavy = s.Gun == SpaceLog.Gun.Heavy ? 1 : s.Gun == SpaceLog.Gun.Pulse ? 0.3f : 0.05f;
            things.Add(new(s.Fired - start, flights[s.From].Place(s.Fired), heavy * 0.7f)); if (s.End is not (SpaceLog.End.Gone or SpaceLog.End.Own)) things.Add(new(s.Lands - start, flights[s.At].Place(s.Lands), heavy));
        }
        foreach (var d in log.Deaths) for (float t = -1; t <= 6; t += 1) things.Add(new(d.At - start + t, flights[d.Ship].Place(d.At), 60));
        for (float t = 0; t < length; t += 1) foreach (var f in flights) if (f.There(t + start)) { float at = t + start; if (f.Ship.Hand || f.Seen(at)) things.Add(new(t, f.Place(at), 1.2f)); // no ship of the fight is cut off by the edge
                else for (float ago = 1; ago <= 10; ago++) if (f.Seen(at - ago)) { things.Add(new(t, f.Place(at - ago), 0.5f)); break; } } // an enemy that got lost: the place where it was seen last
        things = things.Where(q => q.T >= Open && q.T < length).OrderBy(q => q.T).ToList();
        float best = float.PositiveInfinity; const float Step = 2, Least = 12; // a stand of less than twelve seconds would be a restless film
        for (float a = Open + Least; a <= length; a += Step) for (float b = a + Least; b <= length + Least; b += Step)
        {
            float[] cuts = a > length - Least ? [Open] : b > length - Least ? [Open, a] : [Open, a, b]; var way = new List<Stand>(); float cost = 0.6f * cuts.Length;
            for (int i = 0; i < cuts.Length; i++) { float to = i + 1 < cuts.Length ? cuts[i + 1] : length; var part = things.Where(q => q.T >= cuts[i] && q.T < to).ToList(); var (look, across, lost) = Frame(part, i == 0); way.Add(new(cuts[i], look, across)); cost += lost + (across - Near) / 1000 * (to - cuts[i]) * 0.06f; }
            if (cost < best - 1e-4f) { best = cost; Stands.Clear(); Stands.AddRange(way); }
            if (cuts.Length < 3) break;
        }
    }

    /// <summary>The best place to stand for these things: where the least of them is outside the picture; closer than ten kilometres only when nothing gets lost by it.</summary>
    static (Vector3 Look, float Across, float Lost) Frame(List<Thing> part, bool first)
    {
        (Vector3, float, float) found = (Vector3.Zero, Wide, float.PositiveInfinity); if (part.Count == 0) return (Vector3.Zero, Wide, 0);
        float x0 = part.Min(q => q.At.X), x1 = part.Max(q => q.At.X), z0 = part.Min(q => q.At.Z), z1 = part.Max(q => q.At.Z);
        foreach (float across in first ? [Wide] : new[] { Near, 8000f, 9000f, Wide })
            for (int i = 0; i <= 12; i++) for (int k = 0; k <= 12; k++)
            {
                var look = new Vector3(Mathf.Lerp(x0, x1, i / 12f), 0, Mathf.Lerp(z0, z1, k / 12f)); float lost = 0;
                foreach (var q in part) { float dx = Math.Abs(q.At.X - look.X) / (across * 0.5f * Edge), dz = Math.Abs(q.At.Z - look.Z) / (across * 0.5f * Tall * Edge), far = Math.Max(dx, dz); lost += q.Weight * (far > 1 ? 1 : far > 0.6f ? 0.5f * (far - 0.6f) * (far - 0.6f) : 0); } // well inside, not at the edge
                lost += (across - Near) / 1000 * 0.01f * part.Count; if (lost < found.Item3) found = (look, across, lost);
            }
        return found;
    }

    public static float Soft(float x) { x = Math.Clamp(x, 0, 1); return x * x * x * (x * (x * 6 - 15) + 10); }

    /// <summary>Where the camera looks and how many metres it sees across, so many seconds after the start.</summary>
    public (Vector3 Look, float Across) At(float t)
    {
        var (look, across) = _whole;
        for (int i = 0; i < Stands.Count; i++) { float x = Soft((t - Stands[i].From) / (i == 0 ? Quick : Slow)); var to = Stands[i].Look; if (i == 0 && Lower != 0 && Stands.Count > 1) to.Z += Lower * (1 - Soft((t - Open - Quick) / (Stands[1].From - Open - Quick))); look = look.Lerp(to, x); across = MathF.Exp(Mathf.Lerp(MathF.Log(across), MathF.Log(Stands[i].Across), x)); }
        return (look, across);
    }

    public override string ToString() => string.Join("; ", Stands.Select(s => $"from {s.From:0} s: {s.Look.X:0} east, {-s.Look.Z:0} north, {s.Across / 1000:0} km"));
}
