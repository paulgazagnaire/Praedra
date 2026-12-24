using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Stand-ins with the names agreed with the stones lead (2026-12-24, 23:30): what is here goes when SpaceBody.cs, SpaceBodies.cs and StrewnLook.cs are there; CloudLook goes when the skies lead's clouds are there.

/// <summary>A thick cloud that hides ships: rounds that run into one another, in metres (x to the right, z towards a camera at 0 degrees, radius).</summary>
public sealed record CloudLook(params (float X, float Z, float R)[] Rounds)
{
    /// <summary>How high it stands over its middle, which lies in the gas.</summary>
    public float High { get; init; } = 337.5f;
    /// <summary>The size of its bulges (smaller number, bigger bulges) and how hard its edge is.</summary>
    public float Coarse { get; init; } = 0.62f; public float Hard { get; init; } = 1.7f;
    /// <summary>Its own colour; null: between the middle and the bright colour of the gas.</summary>
    public Vector3? Colour { get; init; }
    public bool Same(CloudLook o) => High == o.High && Coarse == o.Coarse && Hard == o.Hard && Colour == o.Colour && Rounds.SequenceEqual(o.Rounds);
    public CloudLook Wide() => this with { Rounds = Rounds.Select(r => (r.X * SpaceMap.WidePlaces, r.Z * SpaceMap.WidePlaces, r.R * SpaceMap.WideSizes)).ToArray() };
}

/// <summary>A shape, worked out once and shared: radius about 1.</summary>
public sealed record SpaceForm(ArrayMesh Mesh) { public static SpaceForm Of(ArrayMesh m) => new(m); }
/// <summary>What a body is made of.</summary>
public sealed record BodyStuff(Vector3 Colour);
/// <summary>One solid thing at the height of the ships, in metres.</summary>
public sealed record SpaceBody(SpaceForm Form, BodyStuff Stuff, Vector3 At, float Size, Vector3 Turn)
{
    public Vector3 Stretch { get; init; } = Vector3.One; public string Kind { get; init; } = "medium";
    public Transform3D Place => new(Basis.FromEuler(Turn, EulerOrder.Xyz) * Basis.FromScale(Stretch * Size), At);
}
/// <summary>Many small things of one shape.</summary>
public sealed record StrewnLook(SpaceForm Form, BodyStuff Stuff, Transform3D[] At) { public Vector3 Drift { get; init; } }

/// <summary>Draws the bodies of a place in one flat stuff each.</summary>
public sealed partial class SpaceBodies : Node3D
{
    public sealed record Prepared(SpaceBody[] Bodies, StrewnLook[] Strewn, SpaceBake.Shade Shade);
    public static Prepared Prepare(IEnumerable<SpaceBody> bodies, IEnumerable<StrewnLook> strewn, SunLook sun)
    {
        var all = bodies.ToArray(); return new(all, strewn.ToArray(), SpaceBake.OnGas(all.Select(b => { var a = b.Form.Mesh.SurfaceGetArrays(0); var place = b.Place; return (a[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(p => place * p / SpaceLook.Unit).ToArray(), a[(int)Mesh.ArrayType.Index].AsInt32Array()); })));
    }
    public List<ShaderMaterial> Mats { get; } = new();
    public SpaceBodies(Prepared p)
    {
        ShaderMaterial Of(BodyStuff s) { var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_plain") }; m.SetShaderParameter("stone", s.Colour); Mats.Add(m); return m; }
        foreach (var b in p.Bodies) AddChild(new MeshInstance3D { Mesh = b.Form.Mesh, Transform = b.Place, MaterialOverride = Of(b.Stuff), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        foreach (var s in p.Strewn)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = s.Form.Mesh, InstanceCount = s.At.Length }; for (int i = 0; i < s.At.Length; i++) mm.SetInstanceTransform(i, s.At[i]);
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Of(s.Stuff), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }
}
