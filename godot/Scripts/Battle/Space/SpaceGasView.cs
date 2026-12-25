using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The gas as the camera sees it, one pixel for every dot of the picture: drawn before every picture, twice side by side (in the ships' shadow and in the sun). The sheet is drawn from it, the rocks and stones fade into it, the planet and the
/// sky ask it whether they can be seen at all. On a screen 3,024 points wide a dot is 3 by 3, so the dearest part of the picture is worked out for two ninths of the pixels, and only once.
/// </summary>
public partial class SpaceGasView : SubViewport
{
    public ShaderMaterial Mat { get; } = new(); readonly ColorRect _all; Vector2 _dots = new(-1, -1);

    public SpaceGasView() { UseHdr2D = true; Disable3D = true; TransparentBg = true; RenderTargetClearMode = ClearMode.Always; RenderTargetUpdateMode = UpdateMode.Always; Size = new Vector2I(64, 32); AddChild(_all = new ColorRect { Material = Mat, Size = new Vector2(64, 32) }); }

    /// <summary>Before every picture, once the camera stands. px: the picture's pixels, dot: pixels in a dot; those: every material that looks into it.</summary>
    public void Follow(Camera3D cam, Vector2 px, float dot, IEnumerable<ShaderMaterial> those)
    {
        var n = new Vector2(MathF.Ceiling(px.X / dot), MathF.Ceiling(px.Y / dot)); if (n != _dots) { _dots = n; Size = new Vector2I((int)n.X * 2, (int)n.Y); _all.Size = Size; Mat.SetShaderParameter("half_wide", n.X); Tell(those); }
        float up = Mathf.Tan(Mathf.DegToRad(cam.Fov / 2)), across = up * px.X / px.Y; var b = cam.GlobalTransform.Basis;
        Mat.SetShaderParameter("eye", cam.GlobalPosition / SpaceLook.Unit); Mat.SetShaderParameter("ray_0", -b.Z - b.X * across + b.Y * up); Mat.SetShaderParameter("ray_x", b.X * (2 * across * dot / px.X)); Mat.SetShaderParameter("ray_y", -b.Y * (2 * up * dot / px.Y));
    }

    public void Tell(IEnumerable<ShaderMaterial> those) { var t = GetTexture(); foreach (var m in those) { m.SetShaderParameter("gas_view", t); m.SetShaderParameter("gas_view_soft", t); m.SetShaderParameter("gas_dots", _dots); } }
}
