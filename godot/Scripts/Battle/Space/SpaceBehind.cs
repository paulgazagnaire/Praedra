using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What lies behind the battle and has a place in the world, drawn into a small picture with one pixel for every dot: planets, suns, sheets, shafts, far wreckage. The dots fall on it at full size when it is laid behind the ships (space_gas.gdshader,
/// or space_behind.gdshader where there is no gas), so nobody sees the difference, and on Paul's screen it is worked out for one pixel in nine.
/// A place hangs a piece in with one line: <c>seen.Behind(node)</c>. The piece's shader stays as it is as long as it writes its light through dots_stored() or stored(): here these hand the light on as it is (BEHIND in
/// space_common.gdshaderinc). It may be asked for depth, but the ships and rocks are not in this picture: only what lies under the field belongs here.
/// A sky or a cloud that is one long sum for every line of sight goes into SpaceHalf instead.
/// </summary>
public partial class SpaceBehind : SubViewport
{
    public const uint Layer = 1u << 18;
    readonly Camera3D _cam = new() { CullMask = Layer, Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Disabled, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled, TonemapMode = Godot.Environment.ToneMapper.Linear } };
    /// <summary>The materials of all pieces: for them a dot is a pixel.</summary>
    public HashSet<ShaderMaterial> Mats { get; } = new();

    public SpaceBehind() { UseHdr2D = true; TransparentBg = true; RenderTargetUpdateMode = UpdateMode.Always; PositionalShadowAtlasSize = 0; Size = new Vector2I(64, 64); AddChild(_cam); }

    /// <summary>This piece and everything under it is drawn here and no longer in the big picture.</summary>
    public void Take(Node node)
    {
        if (node is GeometryInstance3D g) { g.Layers = Layer; if (g.MaterialOverride is ShaderMaterial m && Mats.Add(m)) { m.Shader = SpaceLook.With(m.Shader, "BEHIND"); m.SetShaderParameter("dot_size", 1f); m.SetShaderParameter("point", 1f); } }
        foreach (var c in node.GetChildren()) Take(c);
    }

    /// <summary>What a place itself draws lower than the gas (-70) would be covered by the finished picture, so it goes into it by itself. A sheet at -70 is drawn over the picture and stays where it is: the ships' shadows fall on it (The Rings).</summary>
    public void TakeLow(Node node)
    {
        if (node is GeometryInstance3D { MaterialOverride: ShaderMaterial { RenderPriority: < -70 } }) { Take(node); return; }
        foreach (var c in node.GetChildren()) TakeLow(c);
    }

    /// <summary>A place without planets that hangs nothing in pays nothing.</summary>
    public bool Used => Mats.Count > 0;
    /// <summary>Before every picture, once the camera stands. px: the big picture's pixels, dot: pixels in a dot. The small picture may reach a pixel or two over the right and lower edge, so that its dots lie exactly under the big one's.</summary>
    public void Follow(Camera3D cam, Vector2 px, float dot)
    {
        RenderTargetUpdateMode = Used ? UpdateMode.Always : UpdateMode.Disabled; if (!Used) return;
        var n = new Vector2I((int)MathF.Ceiling(px.X / dot), (int)MathF.Ceiling(px.Y / dot)); if (n != Size) Size = n; float high = 2 * cam.Near * Mathf.Tan(Mathf.DegToRad(cam.Fov / 2)), pixel = high / px.Y; var over = new Vector2(n.X * dot - px.X, n.Y * dot - px.Y) * pixel / 2;
        _cam.GlobalTransform = cam.GlobalTransform; _cam.SetFrustum(high + over.Y * 2, new Vector2(over.X, -over.Y), cam.Near, cam.Far);
    }
}
