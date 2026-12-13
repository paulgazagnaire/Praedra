using System;
using Godot;
using Praedra.Core.Map;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

// Lanes you hold (Paul 2026-12-13: "a controlled lane segment must visually represent its state ... dots transferring between the 2 systems,
// like a very high point of view of the commercial traffic ... a small change of color"; then "so be subtle with it").
// A great-route link that pays you a toll is drawn in your colour, a little wider, and carries traffic: one-pixel dots of your colour going both ways, one
// stream on each side of the line. A link of yours a raider has cut turns amber and its traffic stops. Pointing at a great-route link lights it,
// and the screen shows what it gains you (GameScreen.Lanes.cs). rule: m6-lane-tolls §T-7 (own side only; the enemy's tolls are never shown).
public partial class GalaxyView
{
    /// <summary>Traffic from the opening zoom (on), or only from NameZoom, where names and everything that moves come in (off; map declutter
    /// 2026-11-18, pick 2). DEFAULT off, for Paul's A/B.</summary>
    public static bool TrafficAtEveryZoom = false;
    /// <summary>True for a great-route link of yours that a raider has cut: amber, no traffic. Set by the owner. rule: m6-lane-tolls §T-5, §T-7.</summary>
    public Func<Lane, bool> IsCutLane;
    /// <summary>The great-route link under the mouse (its index in Galaxy.Lanes), or -1. Only when no system is under it.</summary>
    public int HoveredLane { get; private set; } = -1;

    // a paying link in your full colour and a cut one in amber, both a little wider than a plain great route, so a held lane reads at the
    // opening zoom (Paul 2026-12-13 card: "A, plus a stronger tint"; a 0.45 tint at the old width hardly showed)
    const float PayingAlpha = 1f, CutTint = 0.85f, CutRouteAlpha = 0.9f;
    const float HeldLaneWidth = 1.5f;        // layout px; plain great routes 1, the focused system's links 1.6
    const float LaneHoverPx = 5f;            // layout px from a link that still points at it
    const float TrafficSpacing = 28f;        // layout px between two dots of one stream, on average
    const float TrafficSpeed = 8f;           // layout px per second: slow, seen from very high up
    const float TrafficOffset = 2.5f;        // each stream this far off the line (a hair of space between), so the two directions read
    const float TrafficAlpha = 0.9f;

    TrafficLayer _traffic;

    void InitTraffic()
    {
        _traffic?.QueueFree();
        _traffic = new TrafficLayer(this);
        AddChild(_traffic);
        int after = _halos != null ? _halos.GetIndex() + 1 : _zones != null ? _zones.GetIndex() + 1 : 0;
        MoveChild(_traffic, after);
    }

    bool TrafficShown => _showRoutes && (TrafficAtEveryZoom || _zoom >= NameZoom);

    /// <summary>A great-route link's colour: the quiet grey, yours while it pays, amber while a raider has it cut.</summary>
    Color GreatLaneColor(Lane lane)
    {
        if (IsCutLane?.Invoke(lane) == true) return new Color(MajorRouteColor.Lerp(Ui.Warn, CutTint), CutRouteAlpha);
        if (IsPayingLane?.Invoke(lane) == true) return new Color(SideColor(Player ?? Side.Hand), PayingAlpha);
        return new Color(MajorRouteColor, GreatRouteAlpha);
    }

    /// <summary>A great-route link's width: a held link (paying or cut) a little wider than a plain one.</summary>
    float GreatLaneWidth(Lane lane) => IsPayingLane?.Invoke(lane) == true || IsCutLane?.Invoke(lane) == true ? HeldLaneWidth : GreatRouteWidth;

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

    /// <summary>A small fixed scatter per link and dot, so the streams don't march in step. Screen only: no game state, no draws.</summary>
    static float Scatter(int lane, int dot, int dir)
    {
        uint h = (uint)(lane * 73856093) ^ (uint)(dot * 19349663) ^ (uint)((dir + 2) * 83492791);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 1023) / 1023f;
    }

    sealed partial class TrafficLayer : Node2D
    {
        readonly GalaxyView _v;

        public TrafficLayer(GalaxyView v)
        {
            _v = v;
            ShowBehindParent = true;   // under the lines, the worlds and the names: a dot reaching a world goes in behind it
        }

        public override void _Process(double delta)
        {
            if (_v.TrafficShown && _v.IsPayingLane != null) QueueRedraw();
        }

        public override void _Draw()
        {
            if (!_v.TrafficShown || _v.IsPayingLane == null || _v.Galaxy == null) return;
            float t = Time.GetTicksMsec() / 1000f;
            var screen = new Rect2(Vector2.Zero, _v.Size).Grow(20);
            var col = new Color(_v.SideColor(_v.Player ?? Side.Hand).Lightened(0.35f), TrafficAlpha);
            float clear = _v.SystemRadius + 1f;
            for (int k = 0; k < _v.Galaxy.Lanes.Count; k++)
            {
                var lane = _v.Galaxy.Lanes[k];
                if (lane.Tier != 1 || !_v.IsPayingLane(lane)) continue;
                var a = _v.SystemScreen(lane.A); var b = _v.SystemScreen(lane.B);
                if (!screen.HasPoint(a) && !screen.HasPoint(b) && !_v.SegmentMayCross(a, b)) continue;
                var d = b - a;
                float len = d.Length(), run = len - 2 * clear;
                if (run < 6f) continue;
                var dir = d / len;
                var side = new Vector2(-dir.Y, dir.X) * TrafficOffset;
                int n = Math.Max(1, (int)(run / TrafficSpacing));
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < n; i++)
                    {
                        float along = Mathf.PosMod(t * TrafficSpeed + (i + Scatter(k, i, s) * 0.6f) * run / n + k * 7.3f, run);
                        var p = (s > 0 ? a + dir * (clear + along) : b - dir * (clear + along)) + side * s;
                        DrawRect(new Rect2(p.Floor(), Vector2.One), col);   // one layout pixel, on the pixel grid
                    }
            }
        }
    }
}
