using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What the years have done to the things that somebody built in a place: the colours of its rust and of the dust on them (as light, 0 to 1).</summary>
public sealed record BuiltLook
{
    /// <summary>Two kinds of rust, and how much of the second: 0 only the first, 1 only the second.</summary>
    public Vector3 RustA { get; init; } = new(0.115f, 0.185f, 0.145f); public Vector3 RustB { get; init; } = new(0.115f, 0.062f, 0.036f); public float Mix { get; init; } = 0.5f;
    /// <summary>Its walls have rows of empty windows, so dark (0 to 1). Only what has no plates (<see cref="SpaceKit.Paint.Plate"/>).</summary>
    public float Rooms { get; init; }
    /// <summary>What lies on everything that looks up, and how much of it.</summary>
    public Vector3 Dust { get; init; } = new(0.20f, 0.19f, 0.16f); public float Dusty { get; init; } = 0.6f;
    /// <summary>How bright the sun is on it, and how much weak light reaches its darkest corner.</summary>
    public float Sun { get; init; } = 5.4f; public float Fill { get; init; } = 0.10f;
    /// <summary>The weak light of a moon on the side that the sun does not reach, strongest where a hull turns away from the eye; and where that moon stands (metres).</summary>
    public Vector3 Moon { get; init; } public Vector3 MoonAt { get; init; } = Vector3.Down;
    /// <summary>How much of its own light it keeps while the battle stands still (0 to 1). Less than all of it for something lit up right beside the player's ships.</summary>
    public float Rests { get; init; } = 1;
    /// <summary>How much it takes part in <see cref="SpaceMap.DeadSteel"/> (0 to 1). 0: not at all, it keeps its paint and its lamps (a dock one hides in).</summary>
    public float Dies { get; init; } = 1;
    /// <summary>How fast it fades into the gas below its surface.</summary>
    public float Sink { get; init; } = 0.12f;

    public ShaderMaterial Material()
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_built") }; m.SetMeta("shader", "space_built"); m.Put("steel", SpaceLook.Noise); m.Put("rust_a", RustA); m.Put("rust_b", RustB); m.Put("rust_mix", Mix); m.Put("dust", new Vector4(Dust.X, Dust.Y, Dust.Z, Dusty));
        m.Put("sun_strength", Sun); m.Put("fill", Fill); m.Put("sink", Sink); m.Put("rooms", Rooms); m.Put("rests", Rests); m.Put("dies", Dies); m.Put("moon_ink", Moon); m.Put("moon_way", MoonAt.Normalized()); return m;
    }
}

/// <summary>Puts things made of code parts (<see cref="SpaceKit"/>, <see cref="SpaceHulk"/>, <see cref="SpaceYardParts"/>, <see cref="SpacePlate"/>) into a place.</summary>
public static class SpaceBuilt
{
    /// <summary>Works several shapes out side by side; the order stays.</summary>
    public static SpaceForm[] Forms(params Func<SpaceForm>[] make) { var all = new SpaceForm[make.Length]; Parallel.For(0, make.Length, i => all[i] = make[i]()); return all; }
    /// <summary>One shape from the kit. seed: another number, other dents and colours; least: for one that is only seen from far away (<see cref="SpaceKit.Least"/>).</summary>
    public static SpaceForm Form(int seed, Action<SpaceKit> build, float least = 0) { var k = new SpaceKit(seed) { Least = least }; build(k); return k.Form(); }

    /// <summary>A thing at the height of the ships. east, north: metres from the middle of the field; heading: where its bow (or its mouth) points, degrees as on a compass; lift: metres over the ships; roll and tip: degrees round its long axis and nose down.</summary>
    public static SpaceBody Body(SpaceForm form, Func<ShaderMaterial> skin, float east, float north, float heading, float lift = 0, float roll = 0, float tip = 0, bool hollow = true, string kind = "large", float size = 1)
        => new(form, BodyStuff.Metal, new Vector3(east, lift, -north), size, (new Basis(Vector3.Up, -Mathf.DegToRad(heading)) * new Basis(Vector3.Right, Mathf.DegToRad(tip)) * new Basis(Vector3.Back, Mathf.DegToRad(roll))).GetEuler(EulerOrder.Xyz)) { Skin = skin, Hollow = hollow, Kind = kind };

    /// <summary>The same things as scenery far below the ships, many at once: they fade into the haze of the place with their depth. least: how much of them the haze has taken already where it begins (0 to 1); from, gone: metres under the ships.</summary>
    public static ShaderMaterial Below(Node3D root, SpaceSeen seen, SpaceForm form, ShaderMaterial skin, Vector3 haze, float least, float from, float gone, params Transform3D[] at)
    {
        var m = Deep(seen, skin, haze, least, from, gone);
        foreach (var t in at) root.AddChild(new MeshInstance3D { Mesh = form.Mesh, Transform = t, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
        return m;
    }
    /// <summary>The same, worked out in the small picture of what lies behind the battle (<see cref="SpaceBehind"/>), one pixel for every dot: for whatever lies under the ships all the time. It is dotted like the ground and costs a fraction. In the big
    /// picture stands only its shape, which hides the stars.</summary>
    public static ShaderMaterial Deeper(Node3D root, SpaceSeen seen, SpaceForm form, ShaderMaterial skin, Vector3 haze, float least, float from, float gone, params Transform3D[] at)
    {
        var low = new Node3D(); root.AddChild(low); var m = Below(low, seen, form, skin, haze, least, from, gone, at); seen.Behind(low); Shape(root, seen, form, at); return m;
    }
    static void Shape(Node3D root, SpaceSeen seen, SpaceForm form, params Transform3D[] at)
    {
        var shape = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_gas", "SOLID") }); seen.Each += s => { shape.Put("behind_view", s.Small.GetTexture()); shape.Put("behind_px", (Vector2)s.Small.Size * s.Dot); };
        foreach (var t in at) root.AddChild(new MeshInstance3D { Mesh = form.Mesh, Transform = t, MaterialOverride = shape, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }
    /// <summary>The same for something so large that it is ground and not a thing: it is worked out in the small picture of what lies behind the battle (<see cref="SpaceBehind"/>), one pixel for every dot, and so it is dotted like a planet. In the
    /// big picture stands only its shape, which hides the stars. veil: streaks of dust over it, as light, and how thick (0 to 1). grain: how many times its own size it lies there.</summary>
    public static void Ground(Node3D root, SpaceSeen seen, SpaceForm form, ShaderMaterial skin, Vector3 haze, float least, float from, float gone, Vector4 veil, float grain, Transform3D at)
    {
        MeshInstance3D Lie(ShaderMaterial m) { var n = new MeshInstance3D { Mesh = form.Mesh, Transform = at, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true }; root.AddChild(n); return n; }
        var far = Deep(seen, skin, haze, least, from, gone); far.Put("veil", veil); far.Put("grain", grain); seen.Behind(Lie(far)); seen.Small.Msaa3D = Viewport.Msaa.Msaa4X; // its ribs are thinner than a dot
        var shape = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_gas", "SOLID") }); Lie(shape); seen.Each += s => { shape.Put("behind_view", s.Small.GetTexture()); shape.Put("behind_px", (Vector2)s.Small.Size * s.Dot); };
    }
    static ShaderMaterial Deep(SpaceSeen seen, ShaderMaterial skin, Vector3 haze, float least, float from, float gone)
    {
        const float U = SpaceLook.Unit; var file = (string)skin.GetMeta("shader"); var m = (ShaderMaterial)skin.Duplicate(); m.Shader = SpaceLook.Shader(file, "DEEP"); m.Put("deep_from", from / U); m.Put("deep_gone", gone / U); m.Put("deep_ink", haze); m.Put("deep_least", least); return seen.Dress(m);
    }
    /// <summary>A place for <see cref="Below"/>: metres to the east and north, metres under the ships, how large, turned to a heading and rolled (degrees).</summary>
    public static Transform3D Under(float east, float north, float deep, float size, float heading, float roll, float tip = 0) => new((new Basis(Vector3.Up, -Mathf.DegToRad(heading)) * new Basis(Vector3.Right, Mathf.DegToRad(tip)) * new Basis(Vector3.Back, Mathf.DegToRad(roll))).Scaled(Vector3.One * size), new Vector3(east, -deep, -north));

    /// <summary>Ash, dust or sparks that drift through the place by themselves: many points, metres wide, strewn over the field between two heights. going: metres a second. They stop nothing, so they stay small.</summary>
    public static void Motes(Node3D root, SpaceSeen seen, int many, int seed, Vector3 ink, Vector3 going, (float From, float To) heights, (float Least, float Most) size, Vector3 hot = default, float hotShare = 0)
    {
        var quad = new ArrayMesh(); var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0) }; a[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 0, 2, 3 }; quad.Fill(Mesh.PrimitiveType.Triangles, a);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = quad, InstanceCount = many }; var buf = new float[many * 12]; var r = SpaceLook.Rng(seed);
        for (int i = 0; i < many; i++) { float w = (float)(r() * Math.Tau), far = seen.Radius * 1.25f * MathF.Sqrt((float)r()), s = size.Least + (size.Most - size.Least) * MathF.Pow((float)r(), 4); buf[i * 12] = buf[i * 12 + 5] = buf[i * 12 + 10] = s; buf[i * 12 + 3] = far * MathF.Cos(w); buf[i * 12 + 7] = heights.From + (heights.To - heights.From) * (float)r(); buf[i * 12 + 11] = far * MathF.Sin(w); }
        mm.Buffer = buf; var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_mote"), RenderPriority = 2 }); m.Put("ink", ink); m.Put("hot", hot); m.Put("hot_share", hotShare); m.Put("going", going); m.Put("heights", new Vector2(heights.From, heights.To));
        root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-40000, -9000, -40000), new Vector3(80000, 12000, 80000)) });
    }

    /// <summary>The material of <see cref="SpacePlate"/>.</summary>
    public static ShaderMaterial Crust() { var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_crust") }; m.SetMeta("shader", "space_crust"); m.Put("steel", SpaceLook.Noise); return m; }

    /// <summary>Small wreckage for the strewn things of a place, 100 m in radius so that a size in metres is divided by 100: 0 a torn plate with its ribs, 1 a bent beam, 2 a burst box, 3 a piece of pipe work.</summary>
    public static SpaceForm Scrap(int which, int seed)
    {
        var k = new SpaceKit(seed); var p = new SpaceKit.Paint(0.1f, 0.1f, 0.1f);
        switch (which)
        {
            case 0: for (int i = 0; i < 5; i++) for (int j = 0; j < 4; j++) { if (k.Chance(0.18f)) continue; float x = (i - 2) * 38, z = (j - 1.5f) * 38; k.Block(new Vector3(x, x * x * 0.0025f + k.R(-3, 3), z), new Vector3(1, x * 0.004f, 0).Normalized(), Vector3.Up, Vector3.Back, new Vector3(k.R(12, 20), 2.5f, k.R(14, 20)), p); } for (int i = 0; i < 4; i++) k.Beam(new Vector3((i - 1.5f) * 44, -8, -76), new Vector3((i - 1.5f) * 44 + k.R(-14, 14), k.R(-20, 0), k.R(40, 90)), 6, 12, Vector3.Up, p); break;
            case 1: { var at = new Vector3(-96, 0, 0); var way = new Vector3(1, 0, 0); for (int i = 0; i < 5; i++) { var to = at + way * 38; Girder(at, to); at = to; way = (way + new Vector3(0, k.R(-0.3f, 0.3f), k.R(-0.25f, 0.45f))).Normalized(); } break; }
            case 2: k.Container(Vector3.Zero, Vector3.Back, Vector3.Up, new Vector3(56, 56, 150), p, true); k.Block(new Vector3(18, 34, 62), new Vector3(0.8f, 0.6f, 0).Normalized(), new Vector3(-0.6f, 0.8f, 0).Normalized(), Vector3.Back, new Vector3(26, 2, 24), p); break;
            default: for (int i = 0; i < 4; i++) k.Pipe(new Vector3(-90 + i * 8, (i - 1.5f) * 16, 0), new Vector3(k.R(50, 95), (i - 1.5f) * 16 + k.R(-20, 20), k.R(-30, 30)), 6, p, 7); k.Pipe(new Vector3(-20, -40, 0), new Vector3(-20, 40, 0), 9, p, 8); k.Block(new Vector3(-70, 0, 0), new Vector3(20, 84, 34), p); break;
        }
        return k.Bits();
        void Girder(Vector3 a, Vector3 b) // a few pixels long: four beams and a slant on each side
        {
            var z = (b - a).Normalized(); var x = Vector3.Up.Cross(z).Normalized() * 8.5f; var y = z.Cross(x); var c = new[] { x + y, y - x, -x - y, x - y }; for (int i = 0; i < 4; i++) { k.Beam(a + c[i], b + c[i], 5, 5, y, p, false); k.Beam(a + c[i], b + c[(i + 1) % 4], 3.4f, 3.4f, z.Cross(c[i]), p, false); }
        }
    }
}
