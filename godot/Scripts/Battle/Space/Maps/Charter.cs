using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Over the capital of the Hand (order 96): a city without a dark side sixty kilometres below, its orbital ring passing under the field, four lift stations with their cables going down into the lights, and the Tabularium, the hollow
/// moon with the books of everybody's debt.</summary>
public sealed class Charter : SpaceMap
{
    public override string Id => "charter";
    public override string Title => "Charter";
    public override string Words => "The moon with the books. Everybody's debt is written there.";
    public override Color ChartGas => new("#8d8672"); public override Color ChartSolid => new("#cfc6b2");

    /// <summary>The day comes up behind the edge of the world: low ivory light; from below the glow of the city.</summary>
    public override SunLook Sun { get; } = new() { From = 312, Up = 19, Colour = new(1.0f, 0.93f, 0.82f), Strength = 1.30f, Above = new(0.050f, 0.062f, 0.084f), Below = new(0.074f, 0.064f, 0.046f) };
    public override GasLook Gas => null;
    public override bool Pebbles => false;

    // kilometres in the shader, metres here
    const float Radius = 140000, High = 60000, Reach = 130; static readonly Vector3 World = new Vector3(0.13f, -1, -0.045f).Normalized() * (Radius + High); static readonly Vector2 Heart = new(-17, -34);
    ImageTexture _world, _frost;
    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.010f, 0.014f, 0.022f), new Vector3(0.017f, 0.014f, 0.011f), 41); sky.Far = far; sky.StarsSeen = seen; _world ??= CharterCity.World(2048, Reach, Heart); _frost ??= CharterCity.Frost(1024);
    }

    static readonly BuiltLook Steel = new() { Mix = 0.9f, RustB = new(0.12f, 0.085f, 0.055f), Dust = new(0.30f, 0.28f, 0.24f), Dusty = 0.12f, Fill = 0.12f, Sun = 5.0f }; static readonly Func<ShaderMaterial> Skin = Steel.Material;
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(() => SpaceBuilt.Form(3, k => CharterParts.Tabularium(k)), () => SpaceBuilt.Form(5, k => CharterParts.Station(k, 1)), () => SpaceBuilt.Form(8, CharterParts.Platform), () => SpaceBuilt.Form(11, CharterParts.RingPiece), () => SpaceBuilt.Form(12, CharterParts.RingPiece), () => SpaceBuilt.Form(13, CharterParts.RingPiece)));

    static readonly Vector2 Moon = new(700, -2500); static readonly (float East, float North, float Turn)[] Lifts = [(-3650, -2900, 12), (-3000, 250, 30), (-3700, 3300, 3), (2350, 2950, 20)];
    static readonly (float Way, float Far)[] Guards = [(300, 1900), (18, 1850), (78, 1950), (150, 1900), (228, 1950)];
    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; yield return SpaceBuilt.Body(f[0], Skin, Moon.X, Moon.Y, 0, 0, 0, -13, false, "large"); foreach (var (e, n, t) in Lifts) yield return SpaceBuilt.Body(f[1], Skin, e, n, t, 0, 0, 0, false, "large");
        foreach (var (w, far) in Guards) { float a = Mathf.DegToRad(w); yield return SpaceBuilt.Body(f[2], Skin, Moon.X + far * MathF.Sin(a), Moon.Y + far * MathF.Cos(a), w, 0, 0, 0, false); }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var day = SpaceWorld.Way(Sun.From, -31); var city = SpaceWorld.Under(root, seen, "Maps/charter_world", World, Radius, day); city.Put("world_map", _world); city.Put("frost_map", _frost); city.Put("reach", Reach);
        SpaceGlow.Lamps(root, seen, Bodies().SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.3f); float P = seen.Wide ? WidePlaces : 1;
        var ring = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/charter_ring"), RenderPriority = -84 }); ring.Put("middle", World / 1000); ring.Put("radius", Radius / 1000); ring.Put("day_from", day); ring.Put("grain", SpaceLook.Noise);
        root.AddChild(new MeshInstance3D { Mesh = Ring(RingUnder, RingWay), MaterialOverride = ring, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f) });
        for (int w = 0; w < 3; w++) { var at = Pieces(RingUnder, RingWay, 1640, 34).Where((_, q) => q % 3 == w).ToArray(); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Shapes.Value[3 + w].Mesh, InstanceCount = at.Length }; for (int q = 0; q < at.Length; q++) mm.SetInstanceTransform(q, at[q]); root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/charter_hull"), RenderPriority = -83 }), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f) }); }
        var ropes = new List<ShaderMaterial>(); int i = 0; foreach (var (e, n, _) in Lifts) { var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/charter_cable"), RenderPriority = -80 }); m.Put("seed", 0.31f * i++); ropes.Add(m); var top = new Vector3(e * P, -700, -n * P); root.AddChild(new MeshInstance3D { Mesh = Cable(top, World + (top - World).Normalized() * Radius), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f) }); }
        seen.Each += s => { foreach (var m in ropes) m.Put("now", s.Now); };
    }

    /// <summary>The line of a cable, cut into pieces that get longer with the depth; the shader gives it its width.</summary>
    static ArrayMesh Cable(Vector3 top, Vector3 foot)
    {
        const int N = 40; var way = (foot - top).Normalized(); float far = top.DistanceTo(foot); var v = new Vector3[(N + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new List<int>(); for (int i = 0; i <= N; i++) { float f = MathF.Pow(i / (float)N, 2) * far; for (int s = 0; s < 2; s++) { v[i * 2 + s] = top + way * f; n[i * 2 + s] = way; uv[i * 2 + s] = new(s * 2 - 1, f); } if (i < N) ix.AddRange([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 2, i * 2 + 1, i * 2 + 3]); } return Mesh(v, n, uv, null, ix);
    }

    static readonly Vector3 RingUnder = new(5200, -13000, 0); const float RingWay = 334;
    /// <summary>Where the pieces of the ring stand that are near enough to be more than a stripe: many to either side of the nearest one.</summary>
    static IEnumerable<Transform3D> Pieces(Vector3 under, float heading, float length, int many)
    {
        var up = (under - World).Normalized(); float r = under.DistanceTo(World), h = Mathf.DegToRad(heading); var along = new Vector3(MathF.Sin(h), 0, -MathF.Cos(h)); along = (along - up * along.Dot(up)).Normalized(); var across = along.Cross(up);
        for (int i = -many / 2; i < many * 2; i++) { float w = (i + 0.5f) * length / r; var u = up * MathF.Cos(w) + along * MathF.Sin(w); yield return new Transform3D(new Basis(across, u, across.Cross(u)), World + u * r); }
    }

    /// <summary>The ring round the world. under: where it passes closest to the field; heading: which way it runs there, degrees as on a compass.</summary>
    static ArrayMesh Ring(Vector3 under, float heading)
    {
        var up = (under - World).Normalized(); float r = under.DistanceTo(World), h = Mathf.DegToRad(heading); var along = new Vector3(MathF.Sin(h), 0, -MathF.Cos(h)); along = (along - up * along.Dot(up)).Normalized(); var across = along.Cross(up);
        (float X, float Y)[] cut = [(-1500, -120), (-1500, 60), (-1440, 60), (-1440, -30), (-1010, -30), (-1010, 90), (-640, 90), (-640, 190), (-300, 190), (-270, -160), (270, -160), (300, 190), (640, 190), (640, 90), (1010, 90), (1010, -30), (1440, -30), (1440, 60), (1500, 60), (1500, -120), (980, -560), (-980, -560)];
        const int N = 520; const float Far = Mathf.Pi; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var ix = new List<int>();
        for (int c = 0; c < cut.Length; c++)
        {
            var a = cut[c]; var b = cut[(c + 1) % cut.Length]; var side = new Vector2(b.X - a.X, b.Y - a.Y).Normalized(); var o = new Vector2(-side.Y, side.X); bool top = c < cut.Length - 3 && MathF.Abs(o.Y) > 0.5f; int k = v.Count;
            for (int i = 0; i <= N; i++) { float t = i / (float)N * 2 - 1, w = Far * MathF.Sign(t) * MathF.Pow(MathF.Abs(t), 1.8f); var u = up * MathF.Cos(w) + along * MathF.Sin(w); foreach (var q in new[] { a, b }) { v.Add(World + u * (r + q.Y) + across * q.X); n.Add((u * o.Y + across * o.X).Normalized()); uv.Add(new Vector2(top ? q.X : q.Y + q.X * 0.4f, w * r)); uv2.Add(new Vector2(top ? 0 : 1, 0)); } if (i < N) { int p = k + i * 2; ix.AddRange([p, p + 2, p + 1, p + 1, p + 2, p + 3]); } }
        }
        return Mesh(v.ToArray(), n.ToArray(), uv.ToArray(), uv2.ToArray(), ix);
    }
    static ArrayMesh Mesh(Vector3[] v, Vector3[] n, Vector2[] uv, Vector2[] uv2, List<int> ix) { var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = v; a[(int)Godot.Mesh.ArrayType.Normal] = n; a[(int)Godot.Mesh.ArrayType.TexUV] = uv; if (uv2 != null) a[(int)Godot.Mesh.ArrayType.TexUV2] = uv2; a[(int)Godot.Mesh.ArrayType.Index] = ix.ToArray(); var m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, a); return m; }
}
