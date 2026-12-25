using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>What is left of the moon: the two halves, round and cratered outside, layered and jagged where they broke, and slabs of its crust.</summary>
public static class MoonForms
{
    const float Core = 0.40f;

    /// <summary>One half of a ball of radius 1, broken along the plane x = 0 (it lies at x below 0). bowl: the core stayed in the other half and left a hollow.</summary>
    public static SpaceForm Half(int seed, bool bowl, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 11; var pits = Enumerable.Range(0, 34).Select(_ => { var n = Toward(r); n.X = -MathF.Abs(n.X); return (N: n, R: 0.045f + 0.36f * (float)Math.Pow(r(), 3.2)); }).ToArray();
        // lava runs in few long rivers, broad here and nothing there, never in a net
        float Rivers(Vector3 p)
        {
            var q = p + new Vector3(Wave(p * 1.6f, s + 50), Wave(p * 1.6f, s + 51), Wave(p * 1.6f, s + 52)) * 0.22f; float wide = 0.030f + 0.150f * Soft(-0.15f, 0.55f, Wave(p * 1.9f + Vector3.One, s + 53));
            return Math.Max(Soft(wide, 0, MathF.Abs(Wave(q * 2.1f, s + 54))) * Soft(-0.35f, 0.05f, Wave(p * 1.3f, s + 55)), 0.75f * Soft(wide * 0.55f, 0, MathF.Abs(Wave(q * 4.3f, s + 56))) * Soft(0.05f, 0.35f, Wave(p * 2.3f, s + 57)));
        }
        float Bed(float far) => Math.Clamp((far - Core) / (1 - Core), 0, 1);
        float F(Vector3 p)
        {
            float far = p.Length(), ball = far - 1; if (ball > 0.35f || p.X > 0.75f) return Math.Max(ball, p.X - 0.45f) * 0.8f; var way = p / Math.Max(far, 1e-3f);
            // outside: old ground full of craters
            if (ball > -0.25f)
            {
                foreach (var (n, w) in pits) { float a = (way - n).Length() / w; if (a < 1.6f) ball += w * (a < 1 ? 0.20f * (1 - a * a) - 0.045f : -0.045f * Soft(1.6f, 1, a)); }
                ball -= 0.030f * Waves(way * 5 + Vector3.One * seed, 4, s) + 0.012f * Crests(p * 12, 3, s + 8);
            }
            // the break: great steps where whole beds came away, splinters between them
            var bent = p + new Vector3(0, Wave(p * 2.2f, s + 20), Wave(p * 2.2f, s + 21)) * 0.10f; var (first, second, who) = Cells(new Vector3(bent.X * 1.2f, bent.Y * 3.0f, bent.Z * 3.0f) + Vector3.One * seed, s + 22);
            float bed = Bed(far) * 9, step = (Soft(0, 0.35f, bed - MathF.Floor(bed)) + MathF.Floor(bed)) / 9; // each bed breaks a little farther in than the one below it
            float face = p.X + 0.02f - 0.24f * (1 - step) * (bowl ? -0.35f : 0.55f) + ((who & 255) / 255f - 0.5f) * 0.20f * Soft(0, 0.12f, second - first) + 0.10f * Wave(p * 2.6f + Vector3.One * 7, s + 25) + 0.05f * Crests(bent * 5, 4, s + 26);
            float d = Most(ball, face, 0.015f);
            if (bowl) d = Most(d, Core * 1.05f - (p - new Vector3(0.10f, 0, 0)).Length() + 0.05f * Crests(p * 6, 3, s + 30), 0.03f);
            else { float core = (p - new Vector3(-0.19f, 0, 0)).Length() - Core * 1.02f; core += 0.055f * Rivers(p) - 0.030f * Waves(p * 6, 3, s + 32); d = Least(d, core, 0.03f); } // the core stuck to this half: a ball under a broken skin
            return d * 0.8f;
        }
        (float, float) Own(Vector3 p, Vector3 n)
        {
            float far = p.Length(), broken = Soft(0.10f, 0.02f, -p.X - 0.55f * Math.Max(0, 1 - far) - 0.22f) * Soft(1.0f, 0.95f, far); bool inner = far < Core * 1.18f;
            float heat = Soft(Core * 2.1f, Core * 0.9f, far); float rivers = Rivers(p), veins = rivers * Soft(0.95f, 0.50f, far);
            float glow = inner ? 0.30f + 0.70f * rivers : Math.Max(heat * 0.38f, veins); return (Math.Clamp(Bed(far) * 0.95f * (1 - 0.47f * broken), 0, 0.95f), glow * broken); // broken stone is darker than the skin
        }
        return Make(F, new Vector3(1.12f, 1.12f, 1.12f), 1 / fine, 0.30f, 0.05f, Own);
    }

    /// <summary>A piece of the crust: bent like the ball it came from, old ground on top, its beds open all round. About 1 long.</summary>
    public static SpaceForm Slab(int seed, float fine, float thick = 0.34f)
    {
        var r = SpaceLook.Rng(seed * 3 + 1); int s = seed * 19; const float Big = 2.6f; float turn = (float)r() * 0.6f; var edges = Enumerable.Range(0, 7).Select(i => { float a = (i + 0.7f * (float)r()) / 7 * Mathf.Tau; var n = new Vector3(MathF.Cos(a), 0.25f * ((float)r() - 0.5f), MathF.Sin(a)); return (N: n.Normalized(), D: (0.62f + 0.40f * (float)r()) * (0.62f + 0.38f * MathF.Abs(MathF.Cos(a)))); }).ToArray();
        var pits = Enumerable.Range(0, 9).Select(_ => (At: new Vector2((float)r() * 2 - 1, (float)r() * 1.4f - 0.7f), R: 0.05f + 0.22f * (float)Math.Pow(r(), 2.5))).ToArray();
        float F(Vector3 p)
        {
            var c = p + new Vector3(0, Big, 0); float far = c.Length() - Big, top = far, d; if (MathF.Abs(p.Y) > 0.7f) return Math.Max(MathF.Abs(far) - thick, p.Length() - 1.2f) * 0.8f;
            foreach (var (at, w) in pits) { float a = (new Vector2(p.X, p.Z) - at).Length() / w; if (a < 1.6f) top += w * (a < 1 ? 0.24f * (1 - a * a) - 0.05f : -0.05f * Soft(1.6f, 1, a)); }
            top -= 0.03f * Waves(p * 4 + Vector3.One * seed, 4, s); float under = -far - thick * (1 + 0.35f * Wave(p * 1.7f, s + 4)) + 0.05f * Crests(p * 5, 3, s + 5); d = Most(top, under, 0.01f);
            float bed = (far + thick) / thick * 7, step = MathF.Floor(bed) + Soft(0.0f, 0.3f, bed - MathF.Floor(bed)); var bent = p + new Vector3(Wave(p * 3, s + 7), 0, Wave(p * 3, s + 8)) * 0.07f; var (first, second, who) = Cells(new Vector3(bent.X * 4, bent.Y * 2, bent.Z * 4), s + 9);
            float rough = ((who & 255) / 255f - 0.5f) * 0.10f * Soft(0, 0.1f, second - first) + 0.17f * (Hash((int)step, seed, 1, 5) - 0.4f) + 0.035f * Crests(p * 7, 3, s + 11);
            foreach (var (n, at) in edges) d = Most(d, bent.Dot(n) - at + rough, 0.012f); return d * 0.8f;
        }
        (float, float) Own(Vector3 p, Vector3 n) { float far = (p + new Vector3(0, Big, 0)).Length() - Big; return (n.Y > 0.75f && far > -0.05f ? 0.975f : Math.Clamp((far + thick) / thick, 0, 1) * 0.35f + 0.60f, Soft(0.5f, 0.0f, (far + thick) / thick) * 0.35f * Soft(0.05f, 0, MathF.Abs(Wave(p * 4, s + 13)))); }
        return Make(F, new Vector3(1.2f, thick * 1.5f + 0.35f, 1.15f), 1 / fine, 0.22f, 0.05f, Own);
    }
}
