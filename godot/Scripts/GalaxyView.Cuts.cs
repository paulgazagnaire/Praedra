using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

// Paul 2026-12-14: routes keep SphereMargin of empty space from everything they would cross: spheres, halos, rings, names and fleet
// marks, "so everything is visually separated and clear to read". The map registers what it draws; the routes are drawn after, in pieces.
public partial class GalaxyView
{
    public static bool CutLanesAround = true;
    readonly List<(Vector2 c, float r)> _cutDiscs = new();
    readonly List<(Vector2 c, float r0, float r1)> _cutRings = new();
    readonly List<Rect2> _cutRects = new();

    void ClearCuts() { _cutDiscs.Clear(); _cutRings.Clear(); _cutRects.Clear(); }
    void CutDisc(Vector2 c, float r) => _cutDiscs.Add((c, r + SphereMargin));
    void CutRing(Vector2 c, float r, float width) => _cutRings.Add((c, Math.Max(0, r - width / 2f - SphereMargin), r + width / 2f + SphereMargin));
    void CutRect(Rect2 r) => _cutRects.Add(r.Grow(SphereMargin));

    // the parts of [0, 1] along a to b that stay visible; the list is reused, so read it before the next call
    readonly List<(float, float)> _blocked = new();
    readonly List<(float a, float b)> _keep = new();
    internal List<(float a, float b)> Visible(Vector2 a, Vector2 b)
    {
        var keep = _keep;
        keep.Clear();
        if (!CutLanesAround) { keep.Add((0f, 1f)); return keep; }
        _blocked.Clear();
        var d = b - a;
        var box = new Rect2(a, Vector2.Zero).Expand(b).Grow(1f);
        foreach (var (c, r) in _cutDiscs) if (box.Grow(r).HasPoint(c) && Inside(a, d, c, r, out var t0, out var t1)) _blocked.Add((t0, t1));
        foreach (var (c, r0, r1) in _cutRings)
        {
            if (!box.Grow(r1).HasPoint(c) || !Inside(a, d, c, r1, out var o0, out var o1)) continue;
            if (r0 > 0 && Inside(a, d, c, r0, out var i0, out var i1)) { _blocked.Add((o0, i0)); _blocked.Add((i1, o1)); }
            else _blocked.Add((o0, o1));
        }
        foreach (var r in _cutRects) if (box.Intersects(r) && Through(a, d, r, out var t0, out var t1)) _blocked.Add((t0, t1));
        _blocked.Sort((x, y) => x.Item1.CompareTo(y.Item1));
        float at = 0f;
        foreach (var (s, e) in _blocked)
        {
            if (s > at) keep.Add((at, Math.Min(s, 1f)));
            at = Math.Max(at, e);
            if (at >= 1f) break;
        }
        if (at < 1f) keep.Add((at, 1f));
        return keep;
    }

    static bool Inside(Vector2 a, Vector2 d, Vector2 c, float r, out float t0, out float t1)
    {
        t0 = t1 = 0;
        var f = a - c;
        float A = d.Dot(d), B = 2 * f.Dot(d), C = f.Dot(f) - r * r;
        float disc = B * B - 4 * A * C;
        if (A < 1e-6f || disc <= 0) return false;
        float s = Mathf.Sqrt(disc);
        t0 = (-B - s) / (2 * A); t1 = (-B + s) / (2 * A);
        return t1 > 0 && t0 < 1;
    }

    static bool Through(Vector2 a, Vector2 d, Rect2 r, out float t0, out float t1)
    {
        t0 = float.NegativeInfinity; t1 = float.PositiveInfinity;
        for (int k = 0; k < 2; k++)
        {
            float p = k == 0 ? a.X : a.Y, v = k == 0 ? d.X : d.Y, lo = k == 0 ? r.Position.X : r.Position.Y, hi = k == 0 ? r.End.X : r.End.Y;
            if (Mathf.Abs(v) < 1e-6f) { if (p < lo || p > hi) return false; continue; }
            float u0 = (lo - p) / v, u1 = (hi - p) / v;
            if (u0 > u1) (u0, u1) = (u1, u0);
            t0 = Math.Max(t0, u0); t1 = Math.Min(t1, u1);
        }
        return t0 < t1 && t1 > 0 && t0 < 1;
    }

    /// <summary>A route line in the pieces that stay clear of everything around it.</summary>
    void CutLine(CanvasItem on, Vector2 a, Vector2 b, Color col, float width, bool dashed = false, float dash = 0)
    {
        foreach (var (s, e) in Visible(a, b))
        {
            if (e - s <= 1e-4f) continue;
            var p = a.Lerp(b, s); var q = a.Lerp(b, e);
            if (p.DistanceTo(q) < 1f) continue;
            if (dashed) on.DrawDashedLine(p, q, col, width, dash, true, true); else on.DrawLine(p, q, col, width, true);
        }
    }

    LaneLayer _lanes;

    void InitLanes()
    {
        _lanes?.QueueFree();
        _lanes = new LaneLayer(this);
        AddChild(_lanes);
        MoveChild(_lanes, _traffic != null ? _traffic.GetIndex() + 1 : 0);
    }

    /// <summary>The routes, the pointed link and the focused system's links, and the move preview, drawn under the map after it has said
    /// what they must keep clear of.</summary>
    sealed partial class LaneLayer : Node2D
    {
        readonly GalaxyView _v;
        public LaneLayer(GalaxyView v) { _v = v; ShowBehindParent = true; }
        public override void _Draw() => _v.DrawRoutes(this);
    }
}
