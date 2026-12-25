using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A layer worked out once for every dot of the picture instead of for every pixel, before the picture itself: what we draw in dots loses nothing by it. Its shader is a canvas_item with the uniforms eye, ray_0, ray_x and ray_y
/// (space_shafts.gdshader shows how a dot becomes a line of sight); what lays it on reads this picture's point at FRAGCOORD / dot_size.
/// </summary>
public sealed partial class SpaceDots : SubViewport
{
    readonly ShaderMaterial _mat; readonly ColorRect _all; readonly int _many;
    public SpaceDots() { }
    /// <summary>many: so many pictures side by side (the shader finds half_wide, the dots across one of them).</summary>
    public SpaceDots(SpaceSeen seen, ShaderMaterial mat, int many = 1)
    {
        _many = many; _mat = mat; UseHdr2D = true; Disable3D = true; TransparentBg = true; RenderTargetClearMode = ClearMode.Always; RenderTargetUpdateMode = UpdateMode.Always; Size = new Vector2I(64, 32); AddChild(_all = new ColorRect { Material = mat, Size = Size }); seen.Each += Follow;
    }

    /// <summary>For a layer that is only light: the material of a sheet under the ships that adds it to the picture. The layer itself hangs on the sheet.</summary>
    public static ShaderMaterial Lay(Node sheet, SpaceSeen seen, ShaderMaterial layer, int priority)
    {
        var dots = new SpaceDots(seen, layer); sheet.AddChild(dots); var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_dots_lay"), RenderPriority = priority }); m.SetShaderParameter("seen", dots.GetTexture()); return m;
    }

    void Follow(SpaceSeen s)
    {
        int wide = (int)MathF.Ceiling(s.Pixels.X / s.Dot); var n = new Vector2I(wide * _many, (int)MathF.Ceiling(s.Pixels.Y / s.Dot)); if (n != Size) { Size = n; _all.Size = n; if (_many > 1) _mat.SetShaderParameter("half_wide", (float)wide); }
        float up = Mathf.Tan(Mathf.DegToRad(s.Cam.Fov / 2)), across = up * s.Pixels.X / s.Pixels.Y; var b = s.Cam.GlobalTransform.Basis;
        _mat.SetShaderParameter("eye", s.Cam.GlobalPosition / SpaceLook.Unit); _mat.SetShaderParameter("ray_0", -b.Z - b.X * across + b.Y * up); _mat.SetShaderParameter("ray_x", b.X * (2 * across * s.Dot / s.Pixels.X)); _mat.SetShaderParameter("ray_y", -b.Y * (2 * up * s.Dot / s.Pixels.Y));
    }
}
