using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A picture of something far away or soft, seen by the scene's camera and laid into the scene afterwards: a sky, the thick clouds. On a fine screen it is drawn at half size, so its long sums are done for a quarter of
/// the points; up to 900 lines it is as fine as the window. Its shaders are flat ones (canvas_item) that ask space_half.gdshaderinc for the line of sight and hand back finished light (tone) from 0 to 1.
/// <c>--space-whole</c> on the command line draws it in full size everywhere (to compare).
/// </summary>
public sealed partial class SpaceHalf : SubViewport
{
    const int Fine = 900; static readonly bool Whole = OS.GetCmdlineUserArgs().Contains("--space-whole");
    readonly Camera3D _cam; readonly List<(ShaderMaterial Mat, ColorRect Rect)> _layers = new();
    /// <summary>How much of its own size it uses, 1 or less: only that corner of it is drawn, so that it can shrink softly in the middle of a battle (<see cref="SpacePace"/>).</summary>
    public float Share = 1; readonly List<ShaderMaterial> _shown = new();
    /// <summary>The material that lays it into the scene (half_map, half_share, half_most).</summary>
    public ShaderMaterial Show(ShaderMaterial m) { m.Put("half_map", GetTexture()); _shown.Add(m); return m; }
    /// <summary>Told before every picture, once the camera stands where it will stand in it: its place in metres.</summary>
    public event Action<Vector3> Before;

    /// <param name="open">Whether one may see through it (the clouds), or it covers everything (a sky).</param>
    public SpaceHalf(Camera3D cam, bool open) { _cam = cam; UseHdr2D = true; Disable3D = true; TransparentBg = open; RenderTargetClearMode = ClearMode.Always; RenderTargetUpdateMode = UpdateMode.Always; Size = new Vector2I(64, 36); }

    /// <summary>One more layer over those that are there.</summary>
    public ShaderMaterial Layer(Shader shader) { var m = new ShaderMaterial { Shader = shader }; var r = new ColorRect { Size = Vector2.One, Material = m, MouseFilter = Control.MouseFilterEnum.Ignore }; RenderingServer.CanvasItemSetCustomRect(r.GetCanvasItem(), true, new Rect2(-1e5f, -1e5f, 2e5f, 2e5f)); AddChild(r); _layers.Add((m, r)); return m; }
    /// <summary>Lays them over one another anew: the smallest number lowest.</summary>
    public void Sort(Func<int, float> key) { int k = 0; foreach (int i in Enumerable.Range(0, _layers.Count).OrderBy(key)) _layers[i].Rect.ZIndex = k++; }

    /// <summary>Where in the picture a box lies (metres: its middle, half its size), from 0 to 1: left, top, right, bottom.</summary>
    public Vector4 Window(Vector3 at, Vector3 half)
    {
        float x0 = 1, y0 = 1, x1 = 0, y1 = 0; for (int i = 0; i < 8; i++)
        {
            var p = at + half * new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1) - _from; float far = -p.Dot(_look.Column2); if (far < 1) return new(0, 0, 1, 1);
            float x = 0.5f + 0.5f * p.Dot(_look.Column0) / _look.Column0.LengthSquared() / far, y = 0.5f - 0.5f * p.Dot(_look.Column1) / _look.Column1.LengthSquared() / far; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
        }
        return x1 <= 0 || y1 <= 0 || x0 >= 1 || y0 >= 1 ? new(0, 0, 0, 0) : new(Math.Max(x0, 0), Math.Max(y0, 0), Math.Min(x1, 1), Math.Min(y1, 1));
    }
    Vector3 _from; Basis _look = Basis.Identity;

    public override void _EnterTree() => RenderingServer.FramePreDraw += Tell;
    public override void _ExitTree() => RenderingServer.FramePreDraw -= Tell;

    void Tell()
    {
        if (!IsInstanceValid(_cam) || !_cam.IsInsideTree()) return; var vp = _cam.GetViewport(); Vector2 full = vp is Window w ? w.Size : ((SubViewport)vp).Size; if (full.X < 2 || full.Y < 2) return;
        float share = Whole ? 1 : Math.Max(0.5f, Math.Min(1, Fine / full.Y)); var size = new Vector2I((int)MathF.Ceiling(full.X * share), (int)MathF.Ceiling(full.Y * share)); if (Size != size) Size = size;
        var see = _cam.GlobalTransform; float up = MathF.Tan(Mathf.DegToRad(_cam.Fov) / 2); var look = new Basis(see.Basis.X.Normalized() * up * full.X / full.Y, see.Basis.Y.Normalized() * up, see.Basis.Z.Normalized()); (_from, _look) = (see.Origin, look);
        foreach (var (m, _) in _layers) { m.Put("look_from", see.Origin); m.Put("look_way", look); m.Put("look_size", (Vector2)size * Share); m.Put("look_share", Share); }
        foreach (var m in _shown) { m.Put("half_share", Share); m.Put("half_most", Share >= 1 ? Vector2.One : Vector2.One * Share - Vector2.One / size); }
        Before?.Invoke(see.Origin);
    }
}
