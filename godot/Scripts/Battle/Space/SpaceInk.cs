using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What the screen draws on the field for the player, new in every picture: paths, circles, outlines, lines of fire. Smooth and thin, flat at the height of the ships, a fixed number of pixels wide.
/// Two of them lie on one another: one that rocks and hulls hide, and one that shows through everything (over).
/// </summary>
public partial class SpaceInk : MeshInstance3D
{
    readonly ArrayMesh _mesh = new(); readonly ShaderMaterial _mat; readonly List<Vector3> _v = new(), _n = new(); readonly List<Vector2> _uv = new(); readonly List<Color> _c = new(); readonly List<int> _ix = new();
    /// <summary>Metres in one pixel of the screen at the middle of the picture: for dashes, arrow heads and gaps.</summary>
    public float Pixel = 1;

    public SpaceInk(bool over)
    {
        Mesh = _mesh; CastShadow = ShadowCastingSetting.Off; CustomAabb = new Aabb(new Vector3(-60000, -500, -60000), new Vector3(120000, 1000, 120000)); // it is never out of the picture
        _mat = new ShaderMaterial { Shader = over ? Over() : SpaceLook.Shader("space_ink"), RenderPriority = over ? 14 : 6 };
    }
    SpaceInk() : this(false) { }
    internal static Shader Over() => new() { Code = SpaceLook.Shader("space_ink").Code.Replace("depth_draw_never,", "depth_draw_never, depth_test_disabled,") };

    readonly Godot.Collections.Array _lists = HeldLists.New(); // filled anew in every picture
    public void Begin(float scale, float pixel) { _v.Clear(); _n.Clear(); _uv.Clear(); _c.Clear(); _ix.Clear(); Pixel = pixel; _mat.Put("screen_scale", scale); }

    /// <summary>Nothing of it is shown, whatever is drawn into it: while a place shows itself before the fight (order 188).</summary>
    public bool Hides { get; set; }
    public void End()
    {
        _mesh.ClearSurfaces(); Visible = _ix.Count > 0 && !Hides; if (!Visible) return; var a = _lists;
        a[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray(); a[(int)Mesh.ArrayType.TexUV] = _uv.ToArray(); a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.Index] = _ix.ToArray();
        _mesh.Fill(Mesh.PrimitiveType.Triangles, a); _mesh.SurfaceSetMaterial(0, _mat);
    }

    /// <summary>A line through these points. wide: pixels of a picture 1,920 wide. In a corner it is cut, on a bend it runs through.</summary>
    public void Line(ReadOnlySpan<Vector3> p, Vector3 colour, float wide, bool closed = false)
    {
        if (p.Length > 4) p = Needed(p); int n = p.Length; if (n < 2) return; var c = Ink(colour); int start = -1; int many = closed ? n + 1 : n;
        for (int i = 0; i < many; i++)
        {
            Vector3 at = p[i % n], before = i > 0 ? p[i - 1] : closed ? p[n - 1] : at, after = i + 1 < n ? p[i + 1] : closed ? p[(i + 1) % n] : at; var a = Flat(at - before); var b = Flat(after - at); if (a == Vector3.Zero) a = b; if (b == Vector3.Zero) b = a; if (a == Vector3.Zero) continue;
            bool corner = a.Dot(b) < 0.8f; int k = Put(at, Side(corner ? a : (a + b).Normalized()), c, wide); if (start >= 0) Join(start, k); start = k; if (corner && i + 1 < many) start = Put(at, Side(b), c, wide);
        }
    }

    readonly List<Vector3> _needed = new();
    /// <summary>The points a line needs to look the same: one is left out as long as the next one lies within half a pixel of the way the line set out. A way of ten kilometres comes with a point for every step of the battle, and every point costs time in every picture.</summary>
    ReadOnlySpan<Vector3> Needed(ReadOnlySpan<Vector3> p)
    {
        _needed.Clear(); _needed.Add(p[0]); var from = p[0]; var way = Flat(p[1] - from); float near = 0.5f * Pixel;
        for (int i = 1; i + 1 < p.Length; i++) { var on = p[i + 1] - from; if (way != Vector3.Zero && Math.Abs(on.Y) < near && on.X * way.X + on.Z * way.Z > 0 && Math.Abs(on.X * way.Z - on.Z * way.X) < near && Flat(p[i + 1] - p[i]).Dot(way) > 0.8f) continue; _needed.Add(p[i]); from = p[i]; way = Flat(p[i + 1] - from); }
        _needed.Add(p[^1]); return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_needed);
    }

    public void Line(Vector3 a, Vector3 b, Vector3 colour, float wide) { Span<Vector3> two = [a, b]; Line(two, colour, wide); }

    /// <summary>A broken line: so many pixels on, so many off, counted from its beginning (or from there: shift, in pixels).</summary>
    public void Dashes(Vector3 a, Vector3 b, Vector3 colour, float wide, float on, float off, float shift = 0)
    {
        float far = a.DistanceTo(b), step = (on + off) * Pixel; if (far < 1) return; var d = (b - a) / far; for (float x = -Mathf.PosMod(shift, on + off) * Pixel; x < far; x += step) { float from = Math.Max(0, x), to = Math.Min(far, x + on * Pixel); if (to > from) Line(a + d * from, a + d * to, colour, wide); }
    }

    /// <summary>A circle, or a piece of one: from and to in radians, clockwise from north.</summary>
    public void Circle(Vector3 middle, float r, Vector3 colour, float wide, float from = 0, float to = Mathf.Tau)
    {
        int n = Math.Clamp((int)(r / Pixel * (to - from) / 9), 10, 220); Span<Vector3> p = stackalloc Vector3[n + 1]; for (int i = 0; i <= n; i++) { float a = Mathf.Lerp(from, to, i / (float)n); p[i] = middle + new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)) * r; } Line(p, colour, wide);
    }

    static Color Ink(Vector3 c) => new(c.X, c.Y, c.Z);
    static Vector3 Flat(Vector3 d) { d.Y = 0; float l = d.Length(); return l > 1e-3f ? d / l : Vector3.Zero; }
    static Vector3 Side(Vector3 d) => new(-d.Z, 0, d.X);
    int Put(Vector3 at, Vector3 side, Color c, float wide) { int k = _v.Count; _v.Add(at); _v.Add(at); _n.Add(side); _n.Add(side); _uv.Add(new Vector2(-1, wide)); _uv.Add(new Vector2(1, wide)); _c.Add(c); _c.Add(c); return k; }
    void Join(int a, int b) { _ix.Add(a); _ix.Add(a + 1); _ix.Add(b + 1); _ix.Add(a); _ix.Add(b + 1); _ix.Add(b); }
}
