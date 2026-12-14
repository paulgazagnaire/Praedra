using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer;

// Uprisings as a dotted, animated, fiery halo in the info layers' language, in place of the red ring (Paul 2026-12-14: "an animated orangey
// fiery gradient"; then 30% smaller and redder). Switch FireUprisings; off draws the old red ring.
public partial class GalaxyView
{
    public static bool FireUprisings = true;
    const float FireReach = 8.4f;  // layout px of fire beyond the sphere's margin (Paul 2026-12-14: 30% smaller than the first 12)
    internal float FireOuter(int i) => SphereClear(i) + FireReach;
    /// <summary>Seconds since start: the clock the moving map marks (traffic, fire) run on.</summary>
    internal static float MapClock => Time.GetTicksMsec() / 1000f;

    /// <summary>True where the fire is drawn: an uprising on a world held by a side, as the red ring was (never unknown, neutral or harvested).</summary>
    internal bool Burns(int i) => FireUprisings && IsUprising?.Invoke(i) == true && !DrawsDestroyed(i) && IsUnknown?.Invoke(i) != true && OwnerOf?.Invoke(i) != null;

    FireLayer _fire;

    void InitFire()
    {
        _fire?.QueueFree();
        _fire = new FireLayer(this);
        AddChild(_fire);
        MoveChild(_fire, _halos != null ? _halos.GetIndex() + 1 : 0);
    }

    sealed partial class FireLayer : Node2D
    {
        readonly GalaxyView _v;
        readonly ShaderMaterial _mat;
        readonly List<Vector2> _pts = new(), _uvs = new(); readonly List<Color> _cols = new(); readonly List<int> _idx = new();
        public FireLayer(GalaxyView v)
        {
            _v = v; ShowBehindParent = true;
            _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/MapFire.gdshader") };
            Material = _mat;
        }

        public override void _Process(double delta)
        {
            float unit = _v.LayoutPx();
            _mat.SetShaderParameter("unit_px", unit);
            _mat.SetShaderParameter("grid_origin", _v.DotGridOrigin(unit));
            _mat.SetShaderParameter("clock", MapClock);
        }

        public override void _Draw()
        {
            if (!FireUprisings || _v.IsUprising == null || _v.Galaxy == null) return;
            var screen = new Rect2(Vector2.Zero, _v.Size).Grow(60);
            _pts.Clear(); _cols.Clear(); _uvs.Clear(); _idx.Clear();
            var pts = _pts; var cols = _cols; var uvs = _uvs; var idx = _idx;
            const int seg = 48;
            for (int i = 0; i < _v._pos.Length; i++)
            {
                if (!_v.Burns(i)) continue;
                var p = _v.SphereCentre(i);
                if (!screen.HasPoint(p)) continue;
                float inner = _v.SphereClear(i), outer = _v.FireOuter(i);
                float seed = (i * 0.6180339f) % 1f;
                int b = pts.Count;
                for (int k = 0; k < seg; k++)
                {
                    var d = Vector2.FromAngle(k * Mathf.Tau / seg);
                    var c = new Color(0.5f + d.X / 2f, 0.5f + d.Y / 2f, seed, 1f);
                    pts.Add(p + d * inner); cols.Add(c); uvs.Add(new Vector2(0, 0));
                    pts.Add(p + d * outer); cols.Add(c); uvs.Add(new Vector2(1, 0));
                    int a0 = b + 2 * k, a1 = a0 + 1, n0 = b + 2 * ((k + 1) % seg), n1 = n0 + 1;
                    idx.Add(a0); idx.Add(a1); idx.Add(n1); idx.Add(a0); idx.Add(n1); idx.Add(n0);
                }
            }
            if (idx.Count == 0) return;
            RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), idx.ToArray(), pts.ToArray(), cols.ToArray(), uvs.ToArray());
        }
    }
}
