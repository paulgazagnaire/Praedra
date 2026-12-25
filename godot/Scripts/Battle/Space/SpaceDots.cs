using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A layer worked out once for every dot of the picture instead of for every pixel, before the picture itself: what we draw in dots loses nothing by it. Its shader is a canvas_item with the uniforms eye, ray_0, ray_x and ray_y
/// (space_shafts_view.gdshader shows how a dot becomes a line of sight); what lays it on reads this picture's point at FRAGCOORD / dot_size.
/// </summary>
public sealed partial class SpaceDots : SubViewport
{
    readonly ShaderMaterial _mat; readonly ColorRect _all;
    public SpaceDots() { }
    public SpaceDots(SpaceSeen seen, ShaderMaterial mat)
    {
        _mat = mat; UseHdr2D = true; Disable3D = true; TransparentBg = true; RenderTargetClearMode = ClearMode.Always; RenderTargetUpdateMode = UpdateMode.Always; Size = new Vector2I(64, 32); AddChild(_all = new ColorRect { Material = mat, Size = Size }); seen.Each += Follow;
    }

    void Follow(SpaceSeen s)
    {
        var n = new Vector2I((int)MathF.Ceiling(s.Pixels.X / s.Dot), (int)MathF.Ceiling(s.Pixels.Y / s.Dot)); if (n != Size) { Size = n; _all.Size = n; }
        float up = Mathf.Tan(Mathf.DegToRad(s.Cam.Fov / 2)), across = up * s.Pixels.X / s.Pixels.Y; var b = s.Cam.GlobalTransform.Basis;
        _mat.SetShaderParameter("eye", s.Cam.GlobalPosition / SpaceLook.Unit); _mat.SetShaderParameter("ray_0", -b.Z - b.X * across + b.Y * up); _mat.SetShaderParameter("ray_x", b.X * (2 * across * s.Dot / s.Pixels.X)); _mat.SetShaderParameter("ray_y", -b.Y * (2 * up * s.Dot / s.Pixels.Y));
    }
}
