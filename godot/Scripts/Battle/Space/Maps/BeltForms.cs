using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The three great rocks of the belt, each a landmark of its own.</summary>
public static class BeltForms
{
    static float Rough(Vector3 p, int s, float chunks, float crests) { var (a, b, who) = Cells(p * 2.9f + Vector3.One * (s & 15), s + 3); return ((who & 255) / 255f - 0.5f) * chunks * Soft(0, 0.14f, b - a) - crests * (Crests(p * 2.1f, 5, s + 4) - 0.45f); }

    /// <summary>Two worlds in small that fell on each other so slowly that they stuck: a big lobe, a smaller one, a neck full of gravel. About 1 long each way from the middle.</summary>
    public static SpaceForm Twins(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 41; Vector3 big = new(-0.38f, 0, 0.02f), small = new(0.62f, 0.04f, -0.05f); var pits = Enumerable.Range(0, 18).Select(_ => (N: Toward(r), R: 0.08f + 0.42f * (float)Math.Pow(r(), 2.4), Small: r() < 0.35)).ToArray(); var cuts = Enumerable.Range(0, 10).Select(_ => (N: Toward(r), D: 0.80f + 0.22f * (float)r())).ToArray();
        float F(Vector3 p)
        {
            var bent = p + new Vector3(Wave(p * 1.6f, s), Wave(p * 1.6f, s + 1), Wave(p * 1.6f, s + 2)) * 0.07f; float A(Vector3 at, float w, Vector3 shape, bool sm) { var q = (bent - at) / (w * shape); float d = q.Length() - 1; if (d > 1) return d * w * 0.6f; var way = q / Math.Max(q.Length(), 1e-3f); foreach (var (n, c) in cuts) d = Most(d, q.Dot(sm ? new Vector3(n.Y, n.Z, n.X) : n) - c, 0.05f); foreach (var (n, c, of) in pits) { if (of != sm) continue; float a = (way - n).Length() / c; if (a < 1.5f) d += c * (a < 1 ? 0.32f * (1 - a * a) - 0.05f : -0.05f * Soft(1.5f, 1, a)); } return d * w * 0.75f; }
            float one = A(big, 0.62f, new Vector3(1, 0.80f, 0.92f), false), two = A(small, 0.40f, new Vector3(1.05f, 0.9f, 0.95f), true), d2 = Least(one, two, 0.10f); if (d2 > 0.3f || d2 < -0.3f) return d2 * 0.8f; return (d2 + Rough(bent * 1.4f, s, 0.05f, 0.05f)) * 0.78f;
        }
        return Make(F, new Vector3(1.22f, 0.72f, 0.80f), 1 / fine, 0.30f, 0.08f);
    }

    /// <summary>A rock with a gate in it: something went straight through, long ago. Ships that are small enough can go the same way.</summary>
    public static SpaceForm Gate(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed * 5 + 3); int s = seed * 43; var cuts = Enumerable.Range(0, 16).Select(_ => (N: Toward(r), D: 0.66f + 0.30f * (float)r())).ToArray(); var shape = new Vector3(1.08f, 0.62f, 0.82f);
        float F(Vector3 p)
        {
            var bent = p + new Vector3(Wave(p * 1.4f, s), Wave(p * 1.4f, s + 1), Wave(p * 1.4f, s + 2)) * 0.10f; var q = bent / shape; float d = (q.Length() - 1) * 0.72f; if (d > 0.5f) return d; foreach (var (n, at) in cuts) d = Most(d, (q.Dot(n) - at) * 0.72f, 0.03f);
            var h = bent - new Vector3(0.26f, 0.02f, 0); float hole = new Vector2(h.X + 0.10f * h.Z, h.Y * 0.55f).Length() - 0.24f - 0.10f * MathF.Abs(h.Z) - 0.05f * Wave(p * 3, s + 6); d = Most(d, -hole, 0.05f); return (d + Rough(bent * 1.3f, s, 0.06f, 0.06f)) * 0.75f;
        }
        return Make(F, new Vector3(1.25f, 0.80f, 1.02f), 1 / fine, 0.32f, 0.10f);
    }
}
