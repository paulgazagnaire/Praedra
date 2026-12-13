using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

// The map layers' halos as a fine ordered dither (Paul 2026-12-13, reference picture: "a fine dithered gradient"): each marked system gets a
// round field of one-layout-pixel dots that thin out from the system to the rim, on a dot grid tied to the map. Drawn over the galaxy
// picture and the influence zones, under the lanes and the worlds. A ring mark stays a drawn ring (GalaxyView._Draw).
public partial class GalaxyView
{
    /// <summary>The halos as dots (on) or as the soft stacked discs they were (off). DEFAULT on.</summary>
    public static bool DitherHalos = true;
    /// <summary>A dot field fades out over its whole radius, so it reaches a little further than the stacked discs did.</summary>
    const float DitherHaloReach = 1.35f;
    /// <summary>Layout px of empty space between the sphere and its halo (Paul 2026-12-13: "a 2 px void margin between the sphere and the halo").</summary>
    const float HaloGap = 2f;
    const int HaloSegments = 40;

    /// <summary>The radius of the sphere drawn for a system (unknown and neutral smaller, at least MinSphere across, whole pixels). _Draw
    /// sizes the spheres with it and the halos start HaloGap outside it, so the gap holds if sphere sizes change.</summary>
    internal float SphereRadius(int i)
    {
        float r = SystemRadius;
        if (!DrawsDestroyed(i))
        {
            if (IsUnknown?.Invoke(i) == true) r *= UnknownSize;
            else if (OwnerOf?.Invoke(i) == null) r *= NeutralSize;
        }
        return Math.Max(MinSphere, Mathf.RoundToInt(2 * r)) / 2f;
    }

    HaloLayer _halos;

    void InitHalos()
    {
        _halos?.QueueFree();
        _halos = new HaloLayer(this);
        AddChild(_halos);
        MoveChild(_halos, _zones != null ? _zones.GetIndex() + 1 : _backdrop != null ? _backdrop.GetIndex() + 1 : 0);
    }

    /// <summary>Screen pixels per layout pixel, as the window counts them (2 on a Retina screen), rounded to whole pixels.</summary>
    internal float LayoutPx()
    {
        float screenPx = GetWindow().Size.X / Mathf.Max(1f, GetViewportRect().Size.X) * GetGlobalTransformWithCanvas().Scale.X;
        return Mathf.Max(1f, Mathf.Round(screenPx));
    }

    /// <summary>The dot grid's origin in screen pixels, tied to the map's origin so the dots do not crawl as it pans (period: 8 dots).</summary>
    internal Vector2 DotGridOrigin(float unit)
    {
        float screenPx = GetWindow().Size.X / Mathf.Max(1f, GetViewportRect().Size.X) * GetGlobalTransformWithCanvas().Scale.X;
        var o = GetGlobalTransformWithCanvas() * WorldToScreen(Vector2.Zero) * screenPx;
        float period = 8 * unit;
        return new Vector2(Mathf.PosMod(o.X, period), Mathf.PosMod(o.Y, period));
    }

    sealed partial class HaloLayer : Node2D
    {
        readonly GalaxyView _v;
        readonly ShaderMaterial _mat;

        public HaloLayer(GalaxyView v)
        {
            _v = v;
            ShowBehindParent = true;
            _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/MapHalo.gdshader") };
            Material = _mat;
        }

        (Vector2, float, Vector2, float, Vector2) _key;
        // reused between draws, so a redraw allocates only the arrays it hands over
        readonly List<Vector2> _pts = new(), _uvs = new();
        readonly List<Color> _cols = new();
        readonly List<int> _idx = new();

        // the map redraws this layer whenever it draws (its marks may have changed); here only the dot grid's scale and origin follow it
        public override void _Process(double delta)
        {
            float unit = _v.LayoutPx();
            var origin = _v.DotGridOrigin(unit);
            var key = (_v._center, _v._zoom, _v.Size, unit, origin);
            if (key == _key) return;
            _key = key;
            _mat.SetShaderParameter("unit_px", unit);
            _mat.SetShaderParameter("grid_origin", origin);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!DitherHalos || _v.Mark == null || _v.Galaxy == null) return;
            var screen = new Rect2(Vector2.Zero, _v.Size).Grow(80);
            float radius = _v.SystemRadius;
            // one ring per halo, from HaloGap outside the sphere to its reach, all in one draw: UV.x runs 0 at the inner edge to 1 at the rim,
            // so every halo starts at the same density whatever its sphere's size (Paul 2026-12-13)
            var pts = _pts; var cols = _cols; var uvs = _uvs; var idx = _idx;
            pts.Clear(); cols.Clear(); uvs.Clear(); idx.Clear();
            for (int i = 0; i < _v._pos.Length; i++)
            {
                if (_v.Mark(i) is not { } m || m.Ring) continue;
                var p = _v.SystemScreen(i);
                if (!screen.HasPoint(p)) continue;
                float outer = radius * m.Size * DitherHaloReach, inner = _v.SphereRadius(i) + HaloGap;
                if (outer <= inner + 1f) continue;
                int b = pts.Count;
                for (int k = 0; k < HaloSegments; k++)
                {
                    var d = Vector2.FromAngle(k * Mathf.Tau / HaloSegments);
                    pts.Add(p + d * inner); cols.Add(m.Color); uvs.Add(new Vector2(0, 0));
                    pts.Add(p + d * outer); cols.Add(m.Color); uvs.Add(new Vector2(1, 0));
                    int a0 = b + 2 * k, a1 = a0 + 1, n0 = b + 2 * ((k + 1) % HaloSegments), n1 = n0 + 1;
                    idx.Add(a0); idx.Add(a1); idx.Add(n1); idx.Add(a0); idx.Add(n1); idx.Add(n0);
                }
            }
            if (idx.Count == 0) return;
            RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), idx.ToArray(), pts.ToArray(), cols.ToArray(), uvs.ToArray());
        }
    }
}
