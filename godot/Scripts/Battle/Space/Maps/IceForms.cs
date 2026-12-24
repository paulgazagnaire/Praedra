using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The ice of a comet that broke: great flat floes and the bergs that came off them. Shapes in kilometres.</summary>
public static class IceForms
{
    /// <summary>A floe: outline (corners in order, kilometres, seen from above), its top and its foot in kilometres over the ships' height. It is built of plates that froze together: each stands a little higher or lower, ridges where they push, open cracks where they part.</summary>
    public static SpaceForm Floe(int seed, Vector2[] outline, float top, float foot, float fine)
    {
        int s = seed * 23, n = outline.Length; var mid = outline.Aggregate((a, b) => a + b) / n; float turn = 0; for (int i = 0; i < n; i++) turn += outline[i].Cross(outline[(i + 1) % n]); // which way round the corners go
        var sides = Enumerable.Range(0, n).Select(i => { var a = outline[i]; var e = (outline[(i + 1) % n] - a).Normalized(); var o = new Vector2(e.Y, -e.X) * MathF.Sign(turn); return (N: o, D: o.Dot(a)); }).ToArray(); var off = new Vector3(seed * 1.31f, 0, seed * 0.77f);
        float Edge(Vector2 q) { float d = -9; foreach (var (o, at) in sides) d = Most(d, q.Dot(o) - at, 0.05f); return d; }
        (float D, float Crack, float Up, float In) At(Vector3 p)
        {
            var bent = new Vector2(p.X + 0.10f * Wave(new Vector3(p.X, 0, p.Z) * 1.9f + off, s), p.Z + 0.10f * Wave(new Vector3(p.X, 0, p.Z) * 1.9f + off, s + 1)); var flat = new Vector3(bent.X, 0.5f, bent.Y);
            var (a, b, who) = Cells(new Vector3(flat.X * 2.3f, 0.5f, flat.Z * 2.3f) + off, s + 2); var (a2, b2, who2) = Cells(new Vector3(flat.X * 6.5f, 0.5f, flat.Z * 6.5f) + off, s + 3); float gap = b - a, gap2 = b2 - a2; uint pair = who >> 3 & 7;
            float edge = Edge(bent) + 0.15f * ((who & 255) / 255f - 0.35f) + 0.055f * ((who2 & 255) / 255f - 0.5f); // whole plates have come off the rim, and small ones off those
            float under = Math.Max(0, top - p.Y); float wall = edge + 0.02f + under * 0.10f - 0.045f * Soft(0.10f, 0.22f, under) + 0.030f * Crests(new Vector3(flat.X * 6, p.Y * 2.2f, flat.Z * 6), 3, s + 6) + 0.035f * Soft(0.0f, 0.25f, gap2) * ((who2 >> 9 & 255) / 255f - 0.5f); // a foot that stands out under the top edge, and flutes
            float open = Soft(0.10f, 0.02f, gap) * (pair < 3 ? 1 : 0), ridge = Soft(0.16f, 0.0f, gap) * (pair >= 5 ? 1 : 0);
            float up = top + 0.030f * ((who >> 9 & 255) / 255f - 0.5f) + 0.014f * ((who2 >> 17 & 255) / 255f - 0.5f) * Soft(0, 0.1f, gap2) + 0.028f * ridge * (0.5f + Crests(new Vector3(p.X * 9, 0, p.Z * 9), 2, s + 8)) + 0.012f * Waves(new Vector3(p.X * 2.4f, 0, p.Z * 5), 3, s + 9) - 0.24f * open - 0.030f * Soft(0.06f, 0, gap2) - 0.05f * Soft(-0.07f, 0.02f, edge);
            return (Most(Most(wall, p.Y - up, 0.008f), foot + 0.10f * Wave(p * 2 + off, s + 12) - p.Y, 0.03f) * 0.7f, open, up, -edge);
        }
        float reachX = outline.Max(o => MathF.Abs(o.X)) + 0.16f, reachZ = outline.Max(o => MathF.Abs(o.Y)) + 0.16f, reachY = Math.Max(top, -foot) + 0.12f;
        return Make(p => At(p).D, new Vector3(reachX, reachY, reachZ), 1 / fine, 0.12f, 0.09f, (p, n) => { var a = At(p); float deep = Soft(0.02f, 0.16f, a.Up + 0.24f * a.Crack - p.Y); return (0, Math.Max(a.Crack * deep, deep * 0.45f * Soft(0.4f, 0.0f, MathF.Abs(n.Y)))); });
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
