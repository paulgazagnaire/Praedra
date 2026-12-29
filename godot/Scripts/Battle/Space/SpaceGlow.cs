using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>One lamp of a thing that somebody built: where it hangs (the thing's own axes, metres), its light, how large it is. Beat: 0 it burns steadily, up to 1 a signal lamp that blinks (its own moment), over 1 a welder's flame, under 0 the glow over a slow fire.</summary>
public readonly record struct SpaceLit(Vector3 At, Vector3 Colour, float Size, float Beat = 0);

/// <summary>A cone of light in dusty air: where it begins, where it points, how long it is and how wide at its end, in metres.</summary>
public readonly record struct SpaceCone(Vector3 At, Vector3 To, float Long, float Wide, Vector3 Colour);

/// <summary>Light one sees in the air: the small halo round every lamp, so that a dock ten kilometres away is still full of lights, welding flames, cones of floodlight. For a place's <see cref="SpaceMap.More"/>. All of it is
/// added to the picture and stops nothing.</summary>
public static class SpaceGlow
{
    static readonly ConditionalWeakTable<SpaceForm, SpaceLit[]> Of = new();
    internal static SpaceForm Remember(SpaceForm form, SpaceLit[] lamps) { if (lamps.Length > 0) Of.AddOrUpdate(form, lamps); return form; }
    /// <summary>The lamps that were built into a shape (<see cref="SpaceKit.Lamp"/>).</summary>
    public static SpaceLit[] In(SpaceForm form) => Of.TryGetValue(form, out var l) ? l : [];
    /// <summary>The same, at a place in the field.</summary>
    public static IEnumerable<SpaceLit> In(SpaceForm form, Transform3D at) { float s = at.Basis.X.Length(); return In(form).Select(l => l with { At = at * l.At, Size = l.Size * s }); }
    /// <summary>Where a body stands in this field, the wide one or the normal one.</summary>
    public static Transform3D Place(SpaceBody b, SpaceSeen seen) => (seen.Wide ? b.Wide() : b).Place;

    static readonly Aabb Everywhere = new(new Vector3(-60000, -60000, -60000), new Vector3(120000, 90000, 120000));
    static MultiMeshInstance3D Many(Node3D root, SpaceSeen seen, Mesh mesh, string shader, int at, (Transform3D At, Color Ink)[] all)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = all.Length }; for (int i = 0; i < all.Length; i++) { mm.SetInstanceTransform(i, all[i].At); mm.SetInstanceColor(i, all[i].Ink); }
        var n = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader(shader), RenderPriority = at }), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = Everywhere }; root.AddChild(n); return n;
    }
    static ArrayMesh Sheet(Vector3[] v, Vector3[] n, Vector2[] uv, int[] ix) { var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v; if (n != null) a[(int)Mesh.ArrayType.Normal] = n; if (uv != null) a[(int)Mesh.ArrayType.TexUV] = uv; a[(int)Mesh.ArrayType.Index] = ix; var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, a); return m; }

    /// <summary>The halos of lamps. strong: 1 for a lamp among many. keeps: how much of <see cref="SpaceMap.Quieter"/> they do not take part in (1: they hang on what one hides behind, and burn on).</summary>
    public static void Lamps(Node3D root, SpaceSeen seen, IEnumerable<SpaceLit> lamps, float strong = 1, float keeps = 0)
    {
        var all = lamps.Select(l => (new Transform3D(Basis.FromScale(Vector3.One * l.Size), l.At), new Color(l.Colour.X * strong, l.Colour.Y * strong, l.Colour.Z * strong, l.Beat))).ToArray(); if (all.Length == 0) return;
        ((ShaderMaterial)Many(root, seen, Halo(), "space_glow", 3, all).MaterialOverride).Put("keeps", keeps);
    }
    /// <summary>One halo, for whoever lights and puts out lamps while the battle runs (<see cref="SpaceRoll"/>).</summary>
    internal static ArrayMesh Halo() => Sheet([new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)], null, null, [0, 1, 2, 0, 2, 3]);

    /// <summary>Cones of floodlight. keeps: as for the lamps.</summary>
    public static void Cones(Node3D root, SpaceSeen seen, IEnumerable<SpaceCone> cones, float keeps = 0)
    {
        const int Sides = 28; var v = new Vector3[(Sides + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new int[Sides * 6];
        for (int i = 0; i <= Sides; i++) { float w = i * Mathf.Tau / Sides; var d = new Vector3(MathF.Cos(w), MathF.Sin(w), 0); v[i * 2] = d * 0.03f; v[i * 2 + 1] = d + Vector3.Back; n[i * 2] = n[i * 2 + 1] = d; uv[i * 2] = new(i / (float)Sides, 0); uv[i * 2 + 1] = new(i / (float)Sides, 1); if (i == Sides) break; int q = i * 6, a = i * 2; (ix[q], ix[q + 1], ix[q + 2], ix[q + 3], ix[q + 4], ix[q + 5]) = (a, a + 1, a + 2, a + 2, a + 1, a + 3); }
        var all = cones.Select(c => { var z = c.To.Normalized(); var x = (MathF.Abs(z.Y) < 0.95f ? Vector3.Up : Vector3.Right).Cross(z).Normalized(); return (new Transform3D(new Basis(x * c.Wide, z.Cross(x) * c.Wide, z * c.Long), c.At), new Color(c.Colour.X, c.Colour.Y, c.Colour.Z)); }).ToArray(); if (all.Length == 0) return;
        var m = (ShaderMaterial)Many(root, seen, Sheet(v, n, uv, ix), "space_cone", 2, all).MaterialOverride; m.Put("dust_map", SpaceLook.Noise); m.Put("keeps", keeps);
    }
}
