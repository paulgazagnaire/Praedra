using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The ice of a comet that broke: great flat floes and the bergs that came off them. Shapes in kilometres.</summary>
public static class IceForms
{
    /// <summary>One piece of a plate that broke. How far a place lies outside the piece (below 0: inside), seen from above in the plate as it was, whole: so the shores of two neighbours fit into each other.</summary>
    public delegate float Outline(Vector2 whole);

    /// <summary>A crack that runs from the middle of the plate outward at so many degrees (from the east over the north): how far a place lies on the one side of it. Both neighbours ask the same one.</summary>
    public static float Crack(Vector2 whole, float degrees, int seed)
    {
        float a = Mathf.DegToRad(degrees); var out_ = new Vector2(MathF.Cos(a), MathF.Sin(a)); float along = whole.Dot(out_), beside = out_.Cross(whole);
        return beside + 0.30f * Wave(new Vector3(along * 0.8f, seed, 3.3f), 401) + 0.13f * Wave(new Vector3(along * 2.3f, seed, 7.1f), 402) + 0.045f * Wave(new Vector3(along * 7, seed, 1.7f), 403);
    }

    /// <summary>
    /// A floe: a piece of the plate, its middle, half its size, its top and its foot, all in kilometres. It is built of smaller plates that froze together: each stands a little higher or lower, ridges where they push, open cracks where they part,
    /// clear old ice where the wind has swept the snow away.
    /// </summary>
    public static SpaceForm Floe(int seed, Outline piece, Vector2 middle, Vector2 half, float top, float foot, float fine, float peaks = 0)
    {
        int s = seed * 23; var off = new Vector3(seed * 1.31f, 0, seed * 0.77f);
        (float D, float Crack, float Up, float In) At(Vector3 p)
        {
            var bent = new Vector2(p.X + 0.09f * Wave(new Vector3(p.X, 0, p.Z) * 1.7f + off, s), p.Z + 0.09f * Wave(new Vector3(p.X, 0, p.Z) * 1.7f + off, s + 1)); var flat = new Vector3(bent.X, 0.5f, bent.Y);
            var (a, b, who) = Cells(new Vector3(flat.X * 0.95f, 0.5f, flat.Z * 1.25f) + off, s + 2); var (a2, b2, who2) = Cells(new Vector3(flat.X * 5.2f, 0.5f, flat.Z * 5.2f) + off, s + 3); float gap = (b - a) / 1.1f, gap2 = (b2 - a2) / 5.2f; uint pair = who >> 3 & 7;
            float edge = piece(new Vector2(p.X + middle.X, -p.Z + middle.Y)) + 0.05f * ((who2 & 255) / 255f - 0.4f); // small plates have come off the rim
            float under = Math.Max(0, top - p.Y), wall = edge + 0.02f + under * 0.10f - 0.045f * Soft(0.10f, 0.22f, under) + 0.030f * Crests(new Vector3(flat.X * 6, p.Y * 2.2f, flat.Z * 6), 3, s + 6) + 0.035f * Soft(0.0f, 0.05f, gap2) * ((who2 >> 9 & 255) / 255f - 0.5f); // a foot that stands out under the top edge, and flutes
            float wide = 0.5f + 0.5f * Wave(new Vector3(p.X, 0, p.Z) * 1.3f + off, s + 5), open = Soft(0.012f + 0.070f * wide * wide, 0.004f + 0.02f * wide, gap) * Soft(0.30f, 0.50f, wide), ridge = Soft(0.13f, 0.0f, gap) * Soft(0.42f, 0.25f, wide);
            float up = top + 0.045f * ((who >> 9 & 255) / 255f - 0.5f) + 0.012f * ((who2 >> 17 & 255) / 255f - 0.5f) * Soft(0, 0.02f, gap2) * ((who2 >> 5 & 3) == 0 ? 2.5f : 0.4f) + 0.075f * ridge * (0.4f + Crests(new Vector3(p.X * 8, 0, p.Z * 8), 2, s + 8)) + 0.016f * Waves(new Vector3(p.X * 1.7f, 0, p.Z * 3.6f), 4, s + 9) + peaks * Soft(0.10f, 0.45f, Waves(new Vector3(p.X * 0.8f + 0.5f * p.Z, 0, p.Z * 0.8f) + off, 3, s + 18)) * (0.25f + Crests(new Vector3(p.X * 3.1f, 0, p.Z * 3.1f), 3, s + 19) + 0.6f * ((who2 >> 21 & 255) / 255f - 0.5f)) * Soft(0.0f, -0.25f, edge) - 0.26f * open - 0.016f * Soft(0.010f, 0, gap2) * ((who2 & 3) == 0 ? 1 : 0.15f) - 0.05f * Soft(-0.07f, 0.02f, edge);
            return (Most(Most(wall, p.Y - up, 0.008f), foot + 0.10f * Wave(p * 2 + off, s + 12) - p.Y, 0.03f) * 0.7f, open, up, -edge);
        }
        return Make(p => At(p).D, new Vector3(half.X + 0.1f, Math.Max(top + peaks * 1.6f, -foot) + 0.12f, half.Y + 0.1f), 1 / fine, 0.12f, 0.09f, (p, n) =>
        {
            var a = At(p); float deep = Soft(0.02f, 0.16f, a.Up + 0.24f * a.Crack - p.Y), swept = Soft(0.0f, 0.20f, Waves(new Vector3(p.X * 0.9f, 0, p.Z * 2.1f) + off, 4, s + 15)) * Soft(0.75f, 0.95f, n.Y);
            return (swept, Math.Max(a.Crack * deep, deep * 0.45f * Soft(0.4f, 0.0f, MathF.Abs(n.Y))));
        });
    }

    /// <summary>A berg: a block that broke along flat faces, melted into hollows on one side. About 1 in radius.</summary>
    public static SpaceForm Berg(int seed, float fine = 40, Vector3? stretch = null)
    {
        var r = SpaceLook.Rng(seed * 7 + 2); var long3 = stretch ?? new Vector3(1.2f, 0.75f, 0.85f); var cuts = Enumerable.Range(0, 13).Select(_ => (N: Toward(r), D: 0.50f + 0.38f * (float)r())).ToArray(); int s = seed * 29;
        float F(Vector3 q)
        {
            var p = q / long3; float d = p.Length() - 1; if (d > 0.6f) return d * 0.7f; var bent = p + new Vector3(Wave(p * 1.7f, s), Wave(p * 1.7f, s + 1), Wave(p * 1.7f, s + 2)) * 0.07f; foreach (var (n, at) in cuts) d = Most(d, bent.Dot(n) - at, 0.012f);
            var (a, b, who) = Cells(bent * new Vector3(3.2f, 1.8f, 3.2f) + Vector3.One * seed, s + 3); d += ((who & 255) / 255f - 0.5f) * 0.09f * Soft(0, 0.06f, b - a) + 0.05f * Soft(0.07f, 0, b - a); d += 0.10f * Soft(-0.2f, 0.6f, p.X) * Math.Max(0, Wave(bent * 3.1f, s + 4)); return (d - 0.012f * Wave(p * 11, s + 5)) * 0.7f;
        }
        return Make(F, long3 * 1.15f, 1 / fine, 0.30f, 0.32f, (p, n) => (0, 0));
    }
}
