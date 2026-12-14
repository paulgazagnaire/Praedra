using System;
using System.Collections.Generic;
using Godot;
using Praedra.Core.Map;

namespace PraedraViewer;

// Lanes you hold (Paul 2026-12-13/14, after two rejected looks: a tinted line, then dense dashes). A great-route link that pays you a toll is
// a solid line 2 game px wide (two 1 px lanes side by side) in the darkest tone of your spheres, with empty pixels sliding along it, one lane
// each way: "a 2-pixel wide game size solid line, and here and there a void pixel moving in both directions"; then "a connected lane becomes
// blue (use the darkest tint you have on the system spheres)" and gaps of "two (1 and 3 px)". Like every route it stops SphereMargin short of
// the spheres. A link a raider has cut is a plain line again: its traffic has stopped. Pointing at a great-route link lights it, and the
// screen shows what it gains you (GameScreen.Lanes.cs). The dense-dash look stays behind TrafficVoids off, the single-screen-pixel one behind
// TrafficInGamePixels off. rule: m6-lane-tolls §T-7 (own side only; the enemy's tolls are never shown).
public partial class GalaxyView
{
    /// <summary>True for a great-route link of yours that a raider has cut: no traffic. Set by the owner. rule: m6-lane-tolls §T-5, §T-7.</summary>
    public Func<Lane, bool> IsCutLane;
    /// <summary>The great-route link under the mouse (its index in Galaxy.Lanes), or -1. Only when no system is under it.</summary>
    public int HoveredLane { get; private set; } = -1;

    const float LaneHoverPx = 5f;              // layout px from a link that still points at it
    const float TrafficPixelsPerSecond = 12f;  // screen pixels per second, each lane its own way
    const int TrafficPeriod = 4096;            // length of the dash pattern before it repeats (screen pixels), far longer than any link

    TrafficLayer _traffic;

    void InitTraffic()
    {
        _traffic?.QueueFree();
        _traffic = new TrafficLayer(this);
        AddChild(_traffic);
        int after = _halos != null ? _halos.GetIndex() + 1 : _zones != null ? _zones.GetIndex() + 1 : 0;
        MoveChild(_traffic, after);
    }

    /// <summary>True for a great-route link drawn as traffic instead of a line: it pays you a toll today and no raider has cut it.</summary>
    bool CarriesTraffic(Lane lane) => lane.Tier == 1 && IsPayingLane?.Invoke(lane) == true && IsCutLane?.Invoke(lane) != true;

    /// <summary>The great-route link nearest the point within LaneHoverPx, away from the dots at its ends, or -1.</summary>
    int LaneAt(Vector2 at)
    {
        if (!_showRoutes || Galaxy == null) return -1;
        int best = -1;
        float bestD = LaneHoverPx, clear = SystemRadius + 3f;
        for (int k = 0; k < Galaxy.Lanes.Count; k++)
        {
            var lane = Galaxy.Lanes[k];
            if (lane.Tier != 1) continue;
            var a = SystemScreen(lane.A); var b = SystemScreen(lane.B);
            if (at.DistanceTo(a) < clear || at.DistanceTo(b) < clear) continue;
            float d = at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, a, b));
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }

    /// <summary>For a screenshot: point at the link between two systems, as the mouse does.</summary>
    public void ShotHoverLane(int lane) { Hovered = -1; HoveredSector = -1; HoveredLane = lane; StateChanged?.Invoke(); QueueRedraw(); }

    /// <summary>The middle of a link on screen (a screenshot puts the card there).</summary>
    public Vector2 LaneMid(int lane) => (SystemScreen(Galaxy.Lanes[lane].A) + SystemScreen(Galaxy.Lanes[lane].B)) / 2f;

    /// <summary>A link's direction on screen (unit length), so its card can sit beside it instead of over it.</summary>
    public Vector2 LaneDir(int lane) => (SystemScreen(Galaxy.Lanes[lane].B) - SystemScreen(Galaxy.Lanes[lane].A)).Normalized();

    // the dash pattern of one lane: dashes 1, 2 or 3 pixels long, mostly 1-pixel gaps, now and then 2 or 3 (very dense, Paul).
    // Fixed at start from a hash: screen only, no game state, no draws from the game's dice.
    static readonly bool[] DashesOut = DashPattern(0x9E3779B9u), DashesBack = DashPattern(0x85EBCA6Bu);

    /// <summary>The inverse look (Paul 2026-12-14: "a 2-pixel wide game size solid line, and here and there a void pixel moving in both
    /// directions"): each lane is lit all along, with a single empty pixel every VoidMinGap to VoidMaxGap pixels, travelling its way.
    /// Off: the dense dashes above.</summary>
    public static bool TrafficVoids = true;
    const int VoidMinGap = 6, VoidMaxGap = 20;   // lit pixels between two voids
    const int VoidLongEvery = 3;                  // one void in this many is 3 px long, the rest 1 px (Paul 2026-12-14: "two (1 and 3 px)")
    static readonly bool[] VoidsOut = VoidPattern(0x27D4EB2Fu), VoidsBack = VoidPattern(0x165667B1u);

    static bool[] VoidPattern(uint seed)
    {
        var on = new bool[TrafficPeriod];
        Array.Fill(on, true);
        uint h = seed;
        int i = 0;
        while (i < TrafficPeriod)
        {
            h = Hash(h);
            i += VoidMinGap + (int)(h % (VoidMaxGap - VoidMinGap + 1));
            int len = (h >> 20) % VoidLongEvery == 0 ? 3 : 1;
            for (int k = 0; k < len && i < TrafficPeriod; k++) on[i++] = false;
        }
        return on;
    }

    static bool[] DashPattern(uint seed)
    {
        var on = new bool[TrafficPeriod];
        uint h = seed;
        int i = 0;
        while (i < TrafficPeriod)
        {
            h = Hash(h);
            int dash = 1 + (int)(h % 3);
            int g = (int)((h >> 8) % 10), gap = g < 6 ? 1 : g < 9 ? 2 : 3;
            for (int k = 0; k < dash && i < TrafficPeriod; k++) on[i++] = true;
            i += gap;
        }
        return on;
    }

    static uint Hash(uint h)
    {
        h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
        return h + 0x9E3779B9u;
    }

    /// <summary>Lanes and dashes in game pixels (1 layout px, 2 screen px on Retina; Paul 22:08 "I kinda think that would look better"), or in
    /// single screen pixels (off).</summary>
    public static bool TrafficInGamePixels = true;
    static float TrafficCell(GalaxyView v) => TrafficInGamePixels ? v.LayoutPx() : 1f;   // screen pixels per traffic pixel

    sealed partial class TrafficLayer : Node2D
    {
        readonly GalaxyView _v;
        readonly List<Vector2> _pts = new();
        readonly List<int> _idx = new();
        int _shift = int.MinValue;

        public TrafficLayer(GalaxyView v)
        {
            _v = v;
            ShowBehindParent = true;   // under the worlds and the names: traffic reaching a world goes in behind it
        }

        // the map redraws this layer whenever it draws; here it moves the traffic on by whole pixels
        public override void _Process(double delta)
        {
            if (!_v._showRoutes || _v.IsPayingLane == null) return;
            int shift = Mathf.FloorToInt(MapClock * TrafficPixelsPerSecond / TrafficCell(_v));
            if (shift == _shift) return;
            _shift = shift;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!_v._showRoutes || _v.IsPayingLane == null || _v.Galaxy == null) return;
            float unit = _v.LayoutPx() / TrafficCell(_v);   // traffic pixels per layout pixel (2 for single screen pixels on a Retina screen, else 1)
            var screen = new Rect2(Vector2.Zero, _v.Size * unit).Grow(4);   // in traffic pixels, from the map's own origin
            var col = SystemSphere.DarkTone(_v.SideColor(_v.Player ?? Praedra.Core.Clock.Side.Hand));   // the darkest tone of your spheres (Paul 2026-12-14)
            int shift = Mathf.FloorToInt(MapClock * TrafficPixelsPerSecond / TrafficCell(_v));
            _pts.Clear(); _idx.Clear();
            for (int k = 0; k < _v.Galaxy.Lanes.Count; k++)
            {
                var lane = _v.Galaxy.Lanes[k];
                if (!_v.CarriesTraffic(lane)) continue;
                var a = _v.SphereCentre(lane.A) * unit; var b = _v.SphereCentre(lane.B) * unit;
                var d = b - a;
                bool xMajor = Mathf.Abs(d.X) >= Mathf.Abs(d.Y);
                float run = xMajor ? Mathf.Abs(d.X) : Mathf.Abs(d.Y);
                if (run < 2f) continue;
                int sgn = (xMajor ? d.X : d.Y) >= 0 ? 1 : -1;
                float slope = xMajor ? d.Y / d.X : d.X / d.Y;
                float major0 = xMajor ? a.X : a.Y, minor0 = xMajor ? a.Y : a.X;
                int start = Mathf.FloorToInt(major0), n = (int)run;
                float perMajor = run / d.Length();   // major-axis pixels per pixel along the link
                var u = d.Normalized();   // a seal's clear follows its outline (GalaxyView.Seal.cs)
                int from = Mathf.CeilToInt(_v.ClearToward(lane.A, u) * unit * perMajor), to = n - Mathf.CeilToInt(_v.ClearToward(lane.B, -u) * unit * perMajor);
                uint lh = Hash((uint)k * 2654435761u);
                int outAt = (int)(lh % TrafficPeriod), backAt = (int)((lh >> 12) % TrafficPeriod);
                // one pixel column at a time along the link's long axis: the true line passes between the two lanes' pixels
                var vis = _v.Visible(_v.SphereCentre(lane.A), _v.SphereCentre(lane.B));   // CutLanesAround: clear of names, rings, halos, fleets
                for (int s = from; s <= to; s++)
                {
                    float tt = s / run; bool shown = false;
                    foreach (var (va, vb) in vis) if (tt >= va && tt <= vb) { shown = true; break; }
                    if (!shown) continue;
                    int maj = start + s * sgn;
                    int mi = Mathf.FloorToInt(minor0 + (maj + 0.5f - major0) * slope - 0.5f);
                    bool outLit = (TrafficVoids ? VoidsOut : DashesOut)[(s - shift + outAt) & (TrafficPeriod - 1)];   // from A to B
                    bool backLit = (TrafficVoids ? VoidsBack : DashesBack)[(s + shift + backAt) & (TrafficPeriod - 1)];   // from B to A
                    if (outLit) Pixel(xMajor ? new Vector2(maj, mi) : new Vector2(mi, maj), screen, unit);
                    if (backLit) Pixel(xMajor ? new Vector2(maj, mi + 1) : new Vector2(mi + 1, maj), screen, unit);
                }
            }
            if (_idx.Count == 0) return;
            var cols = new Color[_pts.Count];
            Array.Fill(cols, col);
            RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), _idx.ToArray(), _pts.ToArray(), cols);
        }

        /// <summary>One screen pixel at (x, y) in screen pixels from the map's origin, as two triangles in layout px.</summary>
        void Pixel(Vector2 p, Rect2 screen, float unit)
        {
            if (!screen.HasPoint(p)) return;
            int b = _pts.Count;
            var o = p / unit; float w = 1f / unit;
            _pts.Add(o); _pts.Add(o + new Vector2(w, 0)); _pts.Add(o + new Vector2(w, w)); _pts.Add(o + new Vector2(0, w));
            _idx.Add(b); _idx.Add(b + 1); _idx.Add(b + 2); _idx.Add(b); _idx.Add(b + 2); _idx.Add(b + 3);
        }
    }
}
