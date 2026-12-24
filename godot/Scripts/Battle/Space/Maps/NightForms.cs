using System;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space;

/// <summary>Old satellites, dead but for one lamp. All about 1 from the middle to the end of a wing; the lamp sits at <see cref="LampAt"/>.</summary>
public static class NightForms
{
    public static readonly Vector3[] LampAt = [new(0.02f, 0.36f, 0), new(0, 0.40f, 0.44f), new(-0.62f, 0.24f, 0)];

    static float Box(Vector3 p, Vector3 at, Vector3 half) { var q = (p - at).Abs() - half; return new Vector3(Math.Max(q.X, 0), Math.Max(q.Y, 0), Math.Max(q.Z, 0)).Length() + Math.Min(Math.Max(q.X, Math.Max(q.Y, q.Z)), 0); }
    static float Rod(Vector3 p, Vector3 a, Vector3 b, float r) { var w = b - a; float t = Math.Clamp((p - a).Dot(w) / w.LengthSquared(), 0, 1); return (p - a - w * t).Length() - r; }
    static float Drum(Vector3 p, float r, float half) { float a = new Vector2(p.Y, p.Z).Length() - r, b = MathF.Abs(p.X) - half; return new Vector2(Math.Max(a, 0), Math.Max(b, 0)).Length() + Math.Min(Math.Max(a, b), 0); } // along x
    static Vector3 Bent(Vector3 p, float at, float by) { float x = p.X - at; if (x * MathF.Sign(at) <= 0) return p; float c = MathF.Cos(by), s = MathF.Sin(by); return new(at + x * c - p.Y * s, x * s + p.Y * c, p.Z); }

    /// <summary>A drum with two wings: one whole, the other torn off after its first field and bent.</summary>
    static float Winged(Vector3 p)
    {
        float d = Drum(new(p.Z, p.Y, p.X), 0.15f, 0.30f); d = Math.Min(d, Drum(new(p.Z - 0.02f, p.Y, p.X), 0.19f, 0.045f)); d = Math.Min(d, Drum(new(p.Z + 0.34f, p.Y, p.X), 0.085f, 0.09f)); d = Math.Min(d, Box(p, new(0.10f, 0.13f, -0.12f), new(0.06f, 0.05f, 0.09f)));
        d = Math.Min(d, Rod(p, new(-0.94f, 0, 0), new(0.60f, 0, 0), 0.018f)); d = Math.Min(d, Rod(p, new(0.02f, 0.1f, 0), new(0.02f, 0.34f, 0), 0.013f));
        for (int i = 0; i < 3; i++) d = Math.Min(d, Box(p, new(-0.36f - 0.24f * i, 0, 0), new(0.108f, 0.014f, 0.27f)));
        var q = Bent(p, 0.42f, 0.45f); d = Math.Min(d, Math.Max(Box(q, new(0.36f, 0, 0), new(0.108f, 0.014f, 0.27f)), 0.03f * Wave(p * 9, 3) - (0.44f - p.X + 0.5f * p.Z))); d = Math.Min(d, Box(q, new(0.62f, 0, -0.10f), new(0.10f, 0.014f, 0.13f)));
        return d * 0.9f;
    }

    /// <summary>A great dish that still listens, on a box with a mast.</summary>
    static float Dish(Vector3 p)
    {
        var q = p - new Vector3(0, 0.02f, 0.30f); float r = new Vector2(q.X, q.Y).Length(), bowl = MathF.Abs(q.Z - 0.55f * r * r + 0.06f) - 0.018f; bowl = Math.Max(bowl, r - 0.56f); bowl = Math.Max(bowl, 0.13f + 0.04f * Wave(p * 7, 5) - new Vector2(q.X - 0.40f, q.Y - 0.36f).Length()); // a bite out of its rim
        float d = Math.Min(bowl, Box(p, new(0, 0, -0.10f), new(0.17f, 0.15f, 0.24f))); d = Math.Min(d, Drum(new(p.Z + 0.42f, p.Y, p.X), 0.10f, 0.12f)); for (int i = 0; i < 3; i++) { float a = i * 2.094f + 0.5f; d = Math.Min(d, Rod(p, new(0.50f * MathF.Cos(a), 0.02f + 0.50f * MathF.Sin(a), 0.38f), new(0, 0.02f, 0.62f), 0.011f)); }
        d = Math.Min(d, Box(p, new(0, 0.02f, 0.63f), Vector3.One * 0.035f)); d = Math.Min(d, Box(p, new(-0.46f, -0.02f, -0.16f), new(0.26f, 0.013f, 0.15f))); d = Math.Min(d, Box(p, new(0.46f, -0.02f, -0.16f), new(0.26f, 0.013f, 0.15f))); return Math.Min(d, Rod(p, new(0, 0.1f, 0.1f), new(0, 0.38f, 0.44f), 0.012f)) * 0.85f;
    }

    /// <summary>A piece of a station: a lattice beam with modules on it, one end torn off.</summary>
    static float Beam(Vector3 p)
    {
        float d = 9; for (int i = 0; i < 4; i++) { float y = (i & 1) * 0.16f - 0.08f, z = (i >> 1) * 0.16f - 0.08f; d = Math.Min(d, Rod(p, new(-0.92f, y, z), new(0.86f - 0.13f * i, y + 0.02f * i, z), 0.014f)); }
        float x = Math.Clamp(MathF.Round(p.X / 0.16f), -5, 4) * 0.16f; foreach (float at in new[] { x, x + 0.16f }) { d = Math.Min(d, Rod(p, new(at, -0.08f, -0.08f), new(at, 0.08f, -0.08f), 0.010f)); d = Math.Min(d, Rod(p, new(at, -0.08f, 0.08f), new(at, 0.08f, 0.08f), 0.010f)); d = Math.Min(d, Rod(p, new(at - 0.16f, -0.08f, -0.08f), new(at, 0.08f, -0.08f), 0.009f)); d = Math.Min(d, Rod(p, new(at - 0.16f, 0.08f, 0.08f), new(at, -0.08f, 0.08f), 0.009f)); d = Math.Min(d, Rod(p, new(at - 0.16f, 0.08f, -0.08f), new(at, 0.08f, 0.08f), 0.009f)); }
        d = Math.Min(d, Drum(p - new Vector3(-0.52f, 0, 0), 0.15f, 0.20f)); d = Math.Min(d, Drum(new(p.Z - 0.22f, p.Y, p.X + 0.10f), 0.105f, 0.17f)); d = Math.Min(d, Drum(new(p.Z + 0.24f, p.Y, p.X + 0.10f), 0.105f, 0.19f)); d = Math.Min(d, Box(p, new(0.26f, 0, 0), new(0.12f, 0.12f, 0.12f)));
        d = Math.Min(d, Box(p, new(-0.80f, 0, 0.30f), new(0.07f, 0.013f, 0.24f))); d = Math.Min(d, Box(p, new(-0.80f, 0, -0.30f), new(0.07f, 0.013f, 0.24f))); return Math.Min(d, Rod(p, new(-0.62f, 0.1f, 0), new(-0.62f, 0.22f, 0), 0.012f)) * 0.9f;
    }

    public static SpaceForm Satellite(int which) => which switch { 0 => Make(Winged, new Vector3(1.02f, 0.46f, 0.52f), 1 / 84f, 0.12f, 0.02f), 1 => Make(Dish, new Vector3(0.80f, 0.66f, 0.74f), 1 / 80f, 0.14f, 0.02f), _ => Make(Beam, new Vector3(1.0f, 0.30f, 0.62f), 1 / 88f, 0.12f, 0.02f) };
}
