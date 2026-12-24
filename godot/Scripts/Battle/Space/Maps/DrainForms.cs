using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space;

/// <summary>Rock that a black hole pulls apart: drawn out along its length, its fibres open, torn across in places, and glowing where it tears.</summary>
public static class DrainForms
{
    /// <summary>One long rock, 1 from its middle to either end; the thin end lies at -Z, towards the hole. thick: its radius beside that. tears: where it is torn across (-1 to 1) and how far the pieces have come apart (0: a crack that glows, 0.1: a gap one sees through).</summary>
    public static SpaceForm Torn(int seed, float fine, float thick, params (float At, float Gap)[] tears)
    {
        var r = SpaceLook.Rng(seed * 7 + 1); int s = seed * 23; var off = Vector3.One * (seed * 1.37f); float bow = 0.30f * ((float)r() - 0.5f), flat = 0.62f + 0.3f * (float)r();
        var cuts = Enumerable.Range(0, 13).Select(_ => { var n = Toward(r); n.Z *= 0.35f; return (N: n.Normalized(), D: 0.52f + 0.42f * (float)r()); }).ToArray(); // flat breaks, nearly all along its length
        var bites = Enumerable.Range(0, 6).Select(_ => { var n = Toward(r); return (At: new Vector3(n.X * 0.95f, n.Y * 0.9f, ((float)r() * 1.7f - 0.75f) / thick), R: 0.22f + 0.40f * (float)(r() * r())); }).ToArray();
        float Tear(Vector3 q, float at) { var (a, b, who) = Cells(new Vector3(q.X * 1.9f, q.Y * 1.9f, 0) + off, s + 5); return q.Z * thick - at - 0.10f * Wave(q * 0.8f + off, s + 6) - 0.13f * ((who & 255) / 255f - 0.5f) * Soft(0, 0.10f, b - a) - 0.03f * Wave(q * 3.1f, s + 7); } // how far along from a tear: splintered, never a clean cut
        float F(Vector3 p)
        {
            var q = p / thick; q.X -= bow * (p.Z * p.Z) / thick * 0.5f; q.Y /= flat; float z = Math.Clamp(p.Z, -1, 1), wide = MathF.Pow(Math.Max(1 - MathF.Pow(MathF.Abs(z), 2.6f), 0), 0.62f) * (0.80f + 0.26f * z) + 0.05f * Wave(new Vector3(0, seed, z * 2.6f), s + 9);
            var side = new Vector3(q.X, q.Y, 0) + new Vector3(Wave(new Vector3(q.X, q.Y, q.Z * 0.45f) * 1.1f + off, s), Wave(new Vector3(q.X, q.Y, q.Z * 0.45f) * 1.1f + off, s + 1), 0) * 0.16f; float d = side.Length() - wide * 0.96f; d = Math.Max(d, (MathF.Abs(p.Z) - 1) / thick); if (d > 0.8f) return d * thick * 0.6f;
            var bent = side + new Vector3(0, 0, q.Z); foreach (var (n, at) in cuts) d = Most(d, new Vector3(bent.X, bent.Y, 0).Dot(n) - at * Math.Max(wide, 0.05f) + bent.Z * n.Z * 0.25f, 0.02f);
            foreach (var (at, w) in bites) d = Most(d, w - (bent - at).Length(), 0.05f);
            var (first, second, who) = Cells(new Vector3(bent.X * 3.6f, bent.Y * 3.6f, bent.Z * 0.75f) + off, s + 3); d += ((who & 255) / 255f - 0.5f) * 0.17f * Soft(0, 0.16f, second - first); // long splinters, some gone, some standing out
            var (f2, s2, w2) = Cells(new Vector3(bent.X * 7.5f, bent.Y * 7.5f, bent.Z * 1.9f) + off, s + 4); d += ((w2 & 255) / 255f - 0.5f) * 0.075f * Soft(0, 0.2f, s2 - f2);
            d -= 0.07f * (Crests(new Vector3(bent.X * 2.4f, bent.Y * 2.4f, bent.Z * 1.1f) + off, 4, s + 8) - 0.45f); d *= thick;
            foreach (var (at, gap) in tears) { float t = MathF.Abs(Tear(q, at)); if (gap > 0) d = Most(d, gap / 2 - t, 0.008f); else d = Most(d, Math.Min(0.020f - t, d + 0.35f * thick), 0.006f); }
            return d * 0.62f;
        }
        (float, float) Own(Vector3 p, Vector3 n)
        {
            var q = p / thick; q.X -= bow * (p.Z * p.Z) / thick * 0.5f; q.Y /= flat; float hot = 0; foreach (var (at, gap) in tears) hot = Math.Max(hot, Soft(0.055f, 0.0f, Math.Max(MathF.Abs(Tear(q, at)) - gap / 2, 0)) * Soft(-0.25f, 0.45f, Wave(q * 1.6f + off, s + 13)) * (0.6f + 0.4f * MathF.Abs(n.Z)));
            float end = Soft(-0.62f, -1.0f, p.Z) * 0.55f, fibre = Soft(0.09f, 0, MathF.Abs(Wave(new Vector3(q.X * 2.2f, q.Y * 2.2f, q.Z * 0.5f) + off, s + 12))) * Soft(0.35f, -0.55f, p.Z) * 0.6f; return (0.5f, Math.Clamp(Math.Max(hot, end + fibre), 0, 1));
        }
        return Make(F, new Vector3(thick * 1.35f + 0.05f, thick * 1.25f, 1.05f), 1 / fine, 0.24f, 0.05f, Own);
    }
}
