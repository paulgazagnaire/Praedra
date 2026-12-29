using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>The crystals of The Belt: they line the broken world from inside (<see cref="BeltWorld"/>). None on the rocks beside the ships: from there they read as flowers and drew the eye from the fight. What colour they are, and whether there are any, goes with the system one fights at. Looks only.</summary>
public static class BeltGems
{
    /// <summary>The kinds of crystal: the dark of the foot, the light of the tip.</summary>
    static readonly (Vector3 Deep, Vector3 Pale)[] Kinds =
    [
        (new(0.026f, 0.007f, 0.055f), new(0.50f, 0.29f, 0.70f)), // violet, as in the place itself
        (new(0.007f, 0.005f, 0.004f), new(0.66f, 0.56f, 0.46f)), // smoke: nearly black at the foot, pale at the tip, or it is gravel on stone
        (new(0.006f, 0.026f, 0.019f), new(0.33f, 0.57f, 0.42f)), // pale green
        (new(0.018f, 0.023f, 0.031f), new(0.60f, 0.65f, 0.72f)), // clear
    ];
    /// <summary>Which of them grew at this system; null: none, only the hollow shell is left. A third of the systems have none, the four kinds share the others.</summary>
    public static (Vector3 Deep, Vector3 Pale)? Of(SpaceSeen seen) { if (seen.Over == null) return Kinds[0]; int lot = (int)((ulong)seen.Over.Seed * 2654435761 % 4294967296 >> 16) % 6; return lot < 4 ? Kinds[lot] : null; }
    /// <summary>The skin of the crystals of this system; null where there are none.</summary>
    public static ShaderMaterial Skin(SpaceSeen seen, Vector3 day)
    {
        if (Of(seen) is not { } kind) return null; var skin = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/belt_gems") }; skin.Put("gem_deep", kind.Deep); skin.Put("gem_pale", kind.Pale); skin.Put("day", day); seen.Dress(skin); return skin;
    }

    /// <summary>Where a crystal stands, which way it grew, how wide and how long.</summary>
    public readonly record struct Gem(Vector3 Foot, Vector3 Way, float Wide, float Long);

    /// <summary>Six flat sides and a point each. In the mesh: the tone of the crystal, how far along it one is, how much sun gets there, and whether it is one of the small ones, which may flash; across each side and where its point begins; and which way it grew and how slim it is, because one looks into it. eye: from where alone it is ever looked at, sides turned away from there are left out.</summary>
    public static Mesh Cut(IReadOnlyList<Gem> gems, Func<double> r, Func<Gem, Vector3, float> lit, Vector3? eye = null)
    {
        float F1() => (float)r(); var v = new List<Vector3>(); var ns = new List<Vector3>(); var c = new List<Color>(); var uv = new List<Vector2>(); var grew = new List<float>();
        float most = gems.Count == 0 ? 0 : gems.Max(g => g.Long);
        foreach (var gem in gems)
        {
            var (foot, way, w, l) = gem;
            var a = way.Cross(MathF.Abs(way.Y) < 0.8f ? Vector3.Up : Vector3.Right).Normalized().Rotated(way, F1() * 2); var b = way.Cross(a); float tone = F1(), tip = Math.Min(w * (1.0f + 0.9f * F1()), l * 0.5f), flat = 0.75f + 0.25f * F1(), neck = l - tip; var top = foot + way * l + a * w * 0.25f * (F1() - 0.5f);
            Vector3 Round(int i, float t) { float g = i * Mathf.Tau / 6; return foot + way * t + (a * MathF.Cos(g) + b * MathF.Sin(g) * flat) * w * (1.08f - 0.10f * t / l); }
            float slim = l / w, joint = neck / l, small = 1 - Mathf.SmoothStep(0.30f, 0.50f, l / most); float[] sun = [lit(gem, foot + way * l * 0.1f), lit(gem, foot + way * neck * 0.5f), lit(gem, foot + way * neck), lit(gem, top)];
            void Corner(Vector3 p, Vector3 n, float along, float across, float sees) { v.Add(p); ns.Add(n); c.Add(new Color(tone, along, sees, small)); uv.Add(new Vector2(across, joint)); grew.Add(way.X); grew.Add(way.Y); grew.Add(way.Z); grew.Add(slim); }
            int parts = l > most * 0.45f ? 2 : 1; if (parts == 1) sun[1] = sun[2]; // the long ones have a joint in the middle, for their shadow
            bool Turned(Vector3 n) => eye is { } e && n.Dot(e) < -0.34f;
            for (int i = 0; i < 6; i++)
            {
                if (!Turned((Round(i, 0) + Round(i + 1, 0) - 2 * foot).Normalized())) for (int s = 0; s < parts; s++) { float t0 = neck * s / parts, t1 = neck * (s + 1) / parts, l0 = t0 / l, l1 = t1 / l; Vector3 p0 = Round(i, t0), p1 = Round(i + 1, t0), p2 = Round(i + 1, t1), p3 = Round(i, t1); var n = (p1 - p0).Cross(p3 - p0).Normalized(); if (n.Dot((p0 + p1) / 2 - foot - way * t0) < 0) n = -n; Corner(p0, n, l0, -1, sun[s]); Corner(p2, n, l1, 1, sun[s + 1]); Corner(p1, n, l0, 1, sun[s]); Corner(p0, n, l0, -1, sun[s]); Corner(p3, n, l1, -1, sun[s + 1]); Corner(p2, n, l1, 1, sun[s + 1]); }
                Vector3 q0 = Round(i, neck), q1 = Round(i + 1, neck); var m = (q1 - q0).Cross(top - q0).Normalized(); if (m.Dot(q0 + q1 - 2 * (foot + way * neck)) < 0) m = -m; if (Turned(m)) continue; Corner(q0, m, neck / l, -1, sun[2]); Corner(top, m, 1, 0, sun[3]); Corner(q1, m, neck / l, 1, sun[2]);
            }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = ns.ToArray(); arrays[(int)Mesh.ArrayType.Color] = c.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Custom0] = grew.ToArray();
        var mesh = new ArrayMesh(); if (v.Count > 0) mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift)); return mesh;
    }
}
