using System;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceForm;

namespace PraedraViewer.Battle.Space.Maps;

/// <summary>
/// The small ice world the floes broke out of, far below the ships: half in night, a hole in its shell that has the floes' own outline, and out of the hole stands one fountain, which freezes and streams off past the fight, away from the sun.
/// All of it is ground and no cover, so it is drawn in the small picture of what lies behind the battle (<see cref="SpaceBehind"/>), a clear step darker than the floes.
/// </summary>
public static class IceWorld
{
    /// <summary>Metres: its radius, and where the hole lies for a player at 0 degrees: under the street to the north, so that he sees it between two floes from the whole field and from the fight.</summary>
    const float Radius = 16500; static readonly Vector3 Hole = new(700, -30000, -38600);
    const float Shell = 0.092f; // how thick its shell is; the world's radius is 1
    /// <summary>A direction as the player sees it at 0 degrees: to the right, up the picture, towards him.</summary>
    static Vector3 Seen(float right, float up, float near) { float a = Mathf.DegToRad(SpaceLook.Slant), c = MathF.Cos(a), s = MathF.Sin(a); return new Vector3(right, up * c + near * s, near * c - up * s).Normalized(); }
    static readonly Vector3 Up = Seen(-0.40f, 0.16f, 0.90f), East = (Vector3.Right - Up * Up.X).Normalized(), North = Up.Cross(East); // out of the hole; the plate's own east and north, there
    static readonly Vector3 Day = Seen(-0.66f, 0.72f, 0.12f), Middle = Hole - Up * Radius;

    /// <summary>Its shape. The shadows it throws on itself never change, so they come finished with it.</summary>
    public static SpaceForm Form(int seed, float fine)
    {
        var r = SpaceLook.Rng(seed); int s = seed * 53; const float Km = Radius / 1000;
        var pits = Enumerable.Range(0, 70).Select(_ => (N: Toward(r), R: 0.022f + 0.13f * (float)Math.Pow(r(), 3.0))).Where(k => k.N.Dot(Up) < 0.93f).ToArray();
        // long cracks run from the hole over the shell and end somewhere, no two alike
        var cracks = Enumerable.Range(0, 7).Select(i => { float a = (i + 0.7f * (float)r()) / 7 * Mathf.Tau; var to = East * MathF.Cos(a) + North * MathF.Sin(a); return (To: to, N: Up.Cross(to), Long: 0.45f + 1.0f * (float)r(), Wide: 0.013f + 0.012f * (float)r()); }).ToArray();
        float Rim(Vector3 p) { var q = new Vector2(p.Dot(East), p.Dot(North)) * Km; return p.Dot(Up) < 0 ? 9 : (q.Length() - Ice.Rim(MathF.Atan2(q.Y, q.X))) / Km; } // below 0: in the hole
        float F(Vector3 p)
        {
            float far = p.Length(); if (far > 1.2f) return far - 1.05f; var way = p / Math.Max(far, 1e-3f); float d = far - 1;
            foreach (var (n, w) in pits) { float a = (way - n).LengthSquared(); if (a < 2.56f * w * w) { a = MathF.Sqrt(a) / w; d += w * (a < 1 ? 0.16f * (1.1f - a * a * a) - 0.05f : -0.030f * Soft(1.6f, 1, a)); } }
            float rim = Rim(p), lip = MathF.Exp(-MathF.Pow((rim - 0.024f) / 0.034f, 2)); d -= 0.020f * Waves(way * 4 + Vector3.One * seed, 4, s) + lip * (0.008f + 0.015f * Crests(p * 13, 3, s + 5));
            foreach (var (to, n, reach, wide) in cracks)
            {
                float along = MathF.Atan2(way.Dot(to), way.Dot(Up)); if (along < 0.13f || along > reach) continue;
                float open = wide * MathF.Pow(1 - along / reach, 0.45f); if (open < 0.0065f) continue; float off = MathF.Abs(way.Dot(n) + 0.09f * Wave(p * 2.2f, s + 30) + 0.025f * Wave(p * 8, s + 31)); d = Most(d, Math.Min(open * Soft(0.93f, 1.0f, far) - off, far - 0.93f), 0.006f); d -= 0.012f * MathF.Exp(-MathF.Pow((off - open * 1.8f) / (open * 0.8f + 0.004f), 2));
            }
            float bed = MathF.Floor(Math.Clamp((far - (1 - Shell)) / Shell, 0, 0.99f) * 3) / 3; float hole = -(rim + 0.020f * (1 - bed) + 0.008f * Crests(p * 20, 3, s + 7)); d = Most(d, hole, 0.006f); // the wall goes down in three steps
            return Least(d, far - (1 - Shell) - 0.006f * Waves(p * 9, 3, s + 8), 0.01f) * 0.75f; // black water under it
        }
        (float, float) Own(Vector3 p, Vector3 n)
        {
            float far = p.Length(), rim = Rim(p), lit = n.Dot(Day) < -0.1f ? 0 : 1, t = 0.02f; float Bulk(Vector3 q) { float f = q.Length(); return Math.Max(f - 0.995f, Math.Min(-Rim(q), 1)) is var shell && f > 1 - Shell ? shell : f - (1 - Shell); }
            for (int i = 0; i < 24 && t < 1.4f && lit > 0.02f; i++) { float d = Bulk(p + n * 0.01f + Day * t); lit = Math.Min(lit, 0.5f + 0.5f * d / (0.05f * t + 0.004f)); t += Math.Clamp(d, 0.015f, 0.3f); }
            return (rim < 0.03f ? 0.9f * Math.Clamp((far - (1 - Shell)) / Shell, 0, 1) : 0.95f, Math.Clamp(lit, 0, 1)); // 0: the water, up to 0.9: the wall, 0.95: the shell
        }
        var eye = Seen(0, 0, 1); return Make(F, Vector3.One * 1.12f, 1 / fine, 0.10f, 0.025f, Own, p => p.Dot(eye) > -0.25f); // nobody ever sees its far side
    }

    /// <summary>The world as one sees it from here (metres): the way there, and the cosine of half its width.</summary>
    public static Vector4 From(SpaceSeen seen) { var to = seen.Sky * Middle - seen.Cam.GlobalPosition; float far = to.Length(), k = Radius / far; to /= far; return new Vector4(to.X, to.Y, to.Z, MathF.Sqrt(Math.Max(0, 1 - k * k))); }

    /// <summary>Puts it into the place. It hangs where the player sees it, however the place lies (<see cref="SpaceSeen.Sky"/>).</summary>
    public static void Lie(Node3D root, SpaceSeen seen, SpaceForm form)
    {
        var skin = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/ice_world") }; skin.Put("grain", SpaceGrain.Of(BodyStuff.Ice)); skin.Put("day", seen.Sky * Day); seen.Dress(skin);
        root.AddChild(seen.Behind(new MeshInstance3D { Mesh = form.Mesh, Transform = new Transform3D(seen.Sky.Scaled(Vector3.One * Radius), seen.Sky * Middle), MaterialOverride = skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, ExtraCullMargin = 2000 }));
        var steam = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/ice_fountain") }; seen.Dress(steam);
        root.AddChild(seen.Behind(new MeshInstance3D { Mesh = Fountain(), Transform = new Transform3D(seen.Sky, seen.Sky * Hole), MaterialOverride = steam, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, ExtraCullMargin = 60000 }));
        seen.Small.Msaa3D = Viewport.Msaa.Msaa4X; seen.Ball(seen.Sky * Middle, Radius * 0.99f);
    }

    /// <summary>
    /// The way of the fountain: out of the hole, round the floes on the right, off to the lower right, away from the sun. A band of corners that the shader spreads to both sides of it, always across the line of sight: UV is how far along (0 to 1) and which side
    /// (-1 to 1), the normal is the way it goes, UV2 how many half widths it has come and half its width there, in metres.
    /// </summary>
    static ArrayMesh Fountain()
    {
        const int Long = 72, Across = 10; const float Km = 1000; Vector3 V(float right, float up, float near) => Seen(1, 0, 0) * right + Seen(0, 1, 0) * up + Seen(0, 0, 1) * near; Vector3[] by = [V(-2.4f, -2.2f, -3), V(-0.7f, -0.8f, -1.2f), V(1.9f, 1.5f, 1.5f), V(5.2f, 4.0f, 3.5f), V(10.2f, 5.6f, 5), V(16.5f, 4.6f, 6), V(24, 1.5f, 6), V(30.5f, -5, 6), V(36, -14, 6), V(43, -26, 6), V(52, -40, 6)];
        var v = new Vector3[(Long + 1) * (Across + 1)]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var uv2 = new Vector2[v.Length]; var ix = new int[Long * Across * 6]; float gone = 0; var last = Way(0);
        Vector3 Way(float t) { float at = Math.Clamp(t, 0, 0.9999f) * (by.Length - 3) + 1; int i = (int)at; return by[i].CubicInterpolate(by[i + 1], by[i - 1], by[i + 2], at - i) * Km; }
        for (int i = 0; i <= Long; i++)
        {
            float t = i / (float)Long; var p = Way(t); var on = (Way(t + 0.01f) - Way(t - 0.01f)).Normalized(); float half = Km * (0.80f + 0.9f * t + 7.0f * MathF.Pow(t, 1.7f)); if (i > 0) gone += p.DistanceTo(last) / half; last = p;
            for (int k = 0; k <= Across; k++) { int c = i * (Across + 1) + k; v[c] = p; n[c] = on; uv[c] = new Vector2(t, k * 2f / Across - 1); uv2[c] = new Vector2(gone, half); if (i < Long && k < Across) { int q = (i * Across + k) * 6; ix[q] = c; ix[q + 1] = c + 1; ix[q + 2] = c + Across + 1; ix[q + 3] = c + 1; ix[q + 4] = c + Across + 2; ix[q + 5] = c + Across + 1; } }
        }
        var a = HeldLists.New(); a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = n; a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.TexUV2] = uv2; a[(int)Mesh.ArrayType.Index] = ix;
        var mesh = new ArrayMesh(); mesh.Fill(Mesh.PrimitiveType.Triangles, a); return mesh;
    }
}
