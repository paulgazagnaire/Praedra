using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The moon that keeps the ring in its place.</summary>
public static class RingForms
{
    /// <summary>A small moon that has swept up the ring for ages: a lump with old craters, and round its middle a smooth thick brim of what fell on it. About 1 in radius, the brim lies level.</summary>
    public static SpaceForm Shepherd(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 37; var pits = Enumerable.Range(0, 26).Select(_ => (N: Toward(r), R: 0.05f + 0.40f * (float)Math.Pow(r(), 3))).ToArray(); var shape = new Vector3(0.86f, 0.66f, 0.76f);
        float F(Vector3 p)
        {
            float far = p.Length(); if (far > 1.5f) return (far - 1.1f) * 0.7f; var q = p / shape; float ball = (q.Length() - 1) * 0.72f; if (ball < -0.4f) return ball; var way = q / Math.Max(q.Length(), 1e-3f);
            foreach (var (n, w) in pits) { float a = (way - n).Length() / w; if (a < 1.6f) ball += 0.8f * w * (a < 1 ? 0.24f * (1 - a * a) - 0.05f : -0.05f * Soft(1.6f, 1, a)); }
            ball -= 0.05f * (Crests(way * 3 + Vector3.One * seed, 5, s) - 0.45f); float round = MathF.Atan2(p.Z, p.X);
            float wide = MathF.Sqrt(p.X * p.X + p.Z * p.Z), rim = 1.10f + 0.05f * Wave(new Vector3(MathF.Cos(round), 0, MathF.Sin(round)) * 2.3f, s + 9), thick = 0.17f * MathF.Sqrt(Math.Clamp((rim - wide) / 0.45f, 0, 1)) * (0.9f + 0.18f * Wave(p * 4, s + 10)); // the brim: thin outside, thick where it meets the lump
            float brim = Math.Max(MathF.Abs(p.Y) - thick, wide - rim) * 0.8f - 0.006f * Wave(p * 14, s + 11) - 0.012f * Crests(new Vector3(MathF.Cos(round) * 9, 0, MathF.Sin(round) * 9), 2, s + 12); return Least(ball, brim, 0.07f) * 0.75f;
        }
        // how much of the ring's own dust lies on a spot: all over the brim, in tongues up the foot of the lump
        (float, float) Own(Vector3 p, Vector3 n) { float wide = MathF.Sqrt(p.X * p.X + p.Z * p.Z), tongue = 0.26f * (Wave(p * 3.1f, s + 13) + 0.5f * Wave(p * 8.3f, s + 14)); return (Soft(0.58f, 0.98f, wide + tongue) * Soft(0.50f, 0.14f, MathF.Abs(p.Y) - 0.5f * tongue), 0); }
        return Make(F, new Vector3(1.28f, 0.95f, 1.28f), 1 / fine, 0.35f, 0.06f, Own);
    }
}
