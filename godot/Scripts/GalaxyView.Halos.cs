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
    /// <summary>How far into a halo the routes stop, from its inner edge to its rim: where its dots fall to a quarter of the field (peak 0.9,
    /// falloff 2.4 in MapHalo.gdshader: 1 - (0.25 / 0.9)^(1 / 2.4)). Cut at the rim, the faint outer dots took nearly every route away on a
    /// layer that marks many worlds (Ponytail on #620).</summary>
    const float HaloCutAt = 0.41f;
    /// <summary>A halo's outer radius: a seal's halo keeps the dotted band a sphere's would have, pushed out past the seal.</summary>
    internal float HaloOuter(int i, float outer) => DrawsSeal(i) ? outer + SphereClear(i) - (PlainSphereRadius(i) + 1f + SphereMargin) : outer;
    /// <summary>The radius routes keep clear of around a dotted halo of this outer radius.</summary>
    internal float HaloCut(int i, float outer) => SphereClear(i) + Math.Max(0f, outer - SphereClear(i)) * HaloCutAt;
    /// <summary>Layout px of empty space kept around every sphere's outline: no lane, halo or traffic touches a sphere (Paul 2026-12-14: "a 3px margin around the system spheres. So nothing visually touches the spheres"; it replaces the halos' 2 px gap of 2026-12-13).</summary>
    internal const float SphereMargin = 2f;   // Paul 2026-12-14: 3 px, then "Make it 2px", for lanes against halos, rings and names too
    /// <summary>How far from a system's centre other marks must stop: its sphere, its 1 px outline, then SphereMargin.</summary>
    /// <summary>The centre of the sphere as drawn: the sprite sits on whole layout pixels, so its middle can be half a pixel off the system's
    /// exact spot. Rings, halos, fire and lane ends centre here, or the gap around the sphere looks lopsided (Paul 2026-12-14).</summary>
    internal Vector2 SphereCentre(int i)
    {
        if (DrawsSeal(i)) return SealCentre(i);   // a headquarters' seal (GalaxyView.Seal.cs)
        float w = 2 * SphereRadius(i) + 2;
        var half = new Vector2(w, w) / 2f;
        return (SystemScreen(i) - half).Round() + half;
    }
    internal float SphereClear(int i) => SphereRadius(i) + 1f + SphereMargin;
    /// <summary>A link between two systems shortened so it stops SphereClear short of each; false when nothing is left.</summary>
    internal bool Trimmed(int i, int j, out Vector2 a, out Vector2 b)
    {
        a = SphereCentre(i); b = SphereCentre(j);
        var d = b - a; float len = d.Length();
        if (len < 1f) return false;
        var u = d / len; float ca = ClearToward(i, u), cb = ClearToward(j, -u);   // a seal's clear follows its outline
        if (len <= ca + cb + 1f) return false;
        a += u * ca; b -= u * cb;
        return true;
    }
    const int HaloSegments = 40;

    /// <summary>The radius of the sphere drawn for a system (unknown and neutral smaller, at least MinSphere across, whole pixels). _Draw
    /// sizes the spheres with it and the halos start SphereClear from its centre, so the gap holds if sphere sizes change.</summary>
    internal float SphereRadius(int i)
    {
        if (DrawsSeal(i)) return SealReach(i) - 1f;   // its farthest pixel stands where a sphere's outline would
        return PlainSphereRadius(i);
    }
    float PlainSphereRadius(int i)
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
        // the dots sit on whole layout pixels from the view's corner, like the sphere sprites, so a ring of dots is even around them
        var corner = GetGlobalTransformWithCanvas().Origin * screenPx;
        var o = GetGlobalTransformWithCanvas() * WorldToScreen(Vector2.Zero) * screenPx;
        o = corner + ((o - corner) / unit).Round() * unit;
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
            // one ring per halo, from SphereMargin outside the sphere to its reach, all in one draw: UV.x runs 0 at the inner edge to 1 at the rim,
            // so every halo starts at the same density whatever its sphere's size (Paul 2026-12-13)
            var pts = _pts; var cols = _cols; var uvs = _uvs; var idx = _idx;
            pts.Clear(); cols.Clear(); uvs.Clear(); idx.Clear();
            for (int i = 0; i < _v._pos.Length; i++)
            {
                if (_v.Mark(i) is not { } m || m.Ring) continue;
                var p = _v.SphereCentre(i);
                if (!screen.HasPoint(p)) continue;
                float outer = _v.HaloOuter(i, radius * m.Size * DitherHaloReach), inner = _v.SphereClear(i);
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
