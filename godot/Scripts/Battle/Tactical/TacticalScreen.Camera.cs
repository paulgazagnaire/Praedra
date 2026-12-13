using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle;

// The battle camera: X-COM's fixed slant (the pitch never changes), turns all the way round, zooms and slides (design brief: camera; Paul's doc
// comment 2026-12-12 15:12: "YES camera zoom and slide"). Every way of moving it is eased (it glides to its goal, never steps):
// - a Mac trackpad (Paul plays on a laptop, Admiral 2026-12-12): pinch zooms toward the fingers, two-finger scroll slides the view, Option +
//   two-finger scroll turns it;
// - a mouse: the wheel zooms toward the pointer, the middle button drags to turn;
// - keys, by their place on the keyboard (an AZERTY board works the same): W A S D or arrows slide, Q and E turn by 60 degrees (one hex side), F centres on
//   the picked ships (on your fleet when none is picked), Home shows the whole field; - and = zoom;
// - buttons on screen, right edge: zoom in, zoom out, turn left, turn right, centre, whole field (so the camera never depends on a gesture).
// The mouse at a window edge slides too.
public partial class TacticalScreen
{
    /// <summary>The fixed slant: degrees below the horizon. Proposed to the Admiral with a pair of pictures (45 and 60); DEFAULT 55 meanwhile.
    /// `--battle-pitch N` overrides it for the comparison pictures.</summary>
    public static float Pitch = 55f;
    /// <summary>--battle-pitch N: wins over the setup's slant (screenshot runs).</summary>
    public static float? PitchOverride;

    Vector3 _pivot, _pivotGoal;
    float _yaw, _yawGoal, _dist, _distGoal;
    bool _turnDrag;
    bool _mouseSeen; // edge sliding only once the mouse has moved (a headless run has the mouse parked at a corner)

    float MinDist => 1400f;
    float MaxDist => Math.Max(20000f, _view.D * TacticalLook.T * 1.35f);

    void CameraStart()
    {
        // X-COM opens on your squad: look from your own edge toward the enemy (your edge at the bottom of the screen), over your fleet,
        // close enough to read the hulls. Home shows the whole field.
        bool north = _b.View(_eyes).North;
        _yaw = _yawGoal = north ? Mathf.Pi : 0f;
        var mine = _own.Where(u => u.Side == _eyes).ToList();
        var centre = mine.Count == 0 ? Vector3.Zero : mine.Select(u => TacticalLook.World(u.Anchor)).Aggregate(Vector3.Zero, (a, b) => a + b) / mine.Count;
        float spread = mine.Count == 0 ? 0 : mine.Max(u => (TacticalLook.World(u.Anchor) - centre).Length());
        // frame your fleet AND the centre of the field, where the enemy will come from (Admiral, after the first-five film: the first look showed
        // only your own rows at the bottom edge)
        var points = mine.Select(u => TacticalLook.World(u.Anchor)).Append(Vector3.Zero).ToList();
        var mid = centre * 0.55f; // a little nearer your fleet than halfway: the slant shows more ground at the top of the screen
        // a defender deploying sees the attacker arrive: frame it too, or the bar says "enemy seen" over an empty screen (first-five film)
        // (in deployment the attacker is known as markers: where it arrived, film 2 of #607)
        var known = _b.View(_eyes);
        var seen = known.Enemies.Where(e => !e.IsSquadron).Select(e => TacticalLook.World(e.Anchor))
            .Concat(known.Markers.Where(m => m.Side != _eyes && !SquadronClass(m.ClassName)).Select(m => TacticalLook.World(m.Anchor))).ToList();
        if (seen.Count > 0)
        {
            points.AddRange(seen);
            var foes = seen.Aggregate(Vector3.Zero, (a, b) => a + b) / seen.Count;
            mid = centre + (foes - centre) * 0.45f;
        }
        float reach = points.Max(p => (p - mid).Length());
        _pivot = _pivotGoal = mid;
        _dist = _distGoal = Math.Clamp(reach * 2.6f + 6000f, MinDist, MaxDist);
        CameraApply();
        FitOnScreen(points, seen.Count > 0);
    }

    /// <summary>Slides and pulls the opening camera back until every point to frame is in the clear part of the screen: under the fight bar,
    /// right of the roster, left of the camera buttons (and of Begin battle while deploying). First-five film: the attacker's markers sat
    /// under the fight panel at the field's top edge, so the bar said "enemy seen" over an empty screen.</summary>
    void FitOnScreen(List<Vector3> points, bool deploying)
    {
        var size = GetViewportRect().Size;
        if (size.X < 400 || size.Y < 400) return;
        var clear = new Rect2(new Vector2(260, 220), size - new Vector2(260 + (deploying ? 290 : 160), 220 + 40));
        float perPx = 2f * Mathf.Tan(Mathf.DegToRad(_cam.Fov / 2)) / size.Y;
        for (int i = 0; i < 40; i++)
        {
            var ps = points.Select(p => _cam.UnprojectPosition(p)).ToList();
            var box = new Rect2(ps[0], Vector2.Zero);
            foreach (var p in ps) box = box.Expand(p);
            if (clear.Encloses(box)) break;
            // centre the points in the clear part, and back off when they do not fit
            var d = box.GetCenter() - clear.GetCenter();
            float k = perPx * _dist;
            _pivot += Right * d.X * k - Forward * d.Y * k / Mathf.Sin(Mathf.DegToRad(Pitch));
            if (box.Size.X > clear.Size.X || box.Size.Y > clear.Size.Y) _dist = Math.Min(_dist * 1.08f, MaxDist * 1.8f); // the opening may stand further back than a zoom can
            _pivotGoal = _pivot; _distGoal = _dist;
            CameraApply();
        }
    }

    void CameraApply()
    {
        float p = Mathf.DegToRad(Pitch);
        var off = new Vector3(Mathf.Sin(_yaw) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(_yaw) * Mathf.Cos(p)) * _dist;
        _cam.Position = _pivot + off;
        _cam.LookAt(_pivot, Vector3.Up);
    }

    Vector3 Forward => new(-Mathf.Sin(_yaw), 0, -Mathf.Cos(_yaw));
    Vector3 Right => new(Mathf.Cos(_yaw), 0, -Mathf.Sin(_yaw));

    void CameraProcess(float dt)
    {
        var move = Vector2.Zero;
        bool typing = GetViewport().GuiGetFocusOwner() is LineEdit;
        if (!typing)
        {
            // by place on the keyboard: the W A S D keys of a QWERTY board are Z Q S D on Paul's AZERTY one
            if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y += 1;
            if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y -= 1;
            if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
            if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
        }
        if (_mouseSeen && Script == null && DisplayServer.WindowIsFocused())
        {
            var m = GetViewport().GetMousePosition();
            var size = GetViewportRect().Size;
            const float edge = 4;
            if (m.X <= edge) move.X -= 1; else if (m.X >= size.X - edge) move.X += 1;
            if (m.Y <= edge) move.Y += 1; else if (m.Y >= size.Y - edge) move.Y -= 1;
        }
        if (move != Vector2.Zero)
        {
            float speed = _dist * 0.9f;
            _pivotGoal += (Forward * move.Y + Right * move.X) * speed * dt;
        }
        float lim = _view.D * TacticalLook.T * 0.6f;
        var flat = new Vector2(_pivotGoal.X, _pivotGoal.Z);
        if (flat.Length() > lim) { flat = flat.Normalized() * lim; _pivotGoal = new Vector3(flat.X, 0, flat.Y); }
        float k = 1 - Mathf.Exp(-dt * 12);
        _pivot = _pivot.Lerp(_pivotGoal, k);
        _yaw = Mathf.LerpAngle(_yaw, _yawGoal, k);
        _dist = Mathf.Lerp(_dist, _distGoal, k);
        CameraApply();
    }

    void Zoom(float steps, Vector2 at) => ZoomBy(Mathf.Pow(0.85f, steps), at);

    /// <summary>Zoom by a factor of the distance (below 1 = closer), toward the point under the pointer when closing in.</summary>
    void ZoomBy(float factor, Vector2 at)
    {
        float before = _distGoal;
        _distGoal = Math.Clamp(_distGoal * factor, MinDist, MaxDist);
        if (Ground(at) is Vector3 g && _distGoal < before) _pivotGoal = _pivotGoal.Lerp(new Vector3(g.X, 0, g.Z), 1 - _distGoal / before);
    }

    /// <summary>Pinch on a trackpad (macOS magnify gesture): fingers apart = closer.</summary>
    void OnMagnify(InputEventMagnifyGesture mg)
    {
        if (mg.Factor > 0.01f) ZoomBy(1f / mg.Factor, mg.Position);
    }

    /// <summary>Two-finger scroll on a trackpad (macOS pan gesture): slides the view the way the galaxy map does; with Option held it turns it.</summary>
    void OnPan(InputEventPanGesture pg)
    {
        if (pg.AltPressed) { _yawGoal -= pg.Delta.X * PanTurn; return; }
        // about one screen pixel of the ground per pixel of finger travel at any zoom (the galaxy map's 6 px a unit of delta)
        float k = _distGoal * PanSlide;
        _pivotGoal += (Right * pg.Delta.X - Forward * pg.Delta.Y) * k;
    }

    /// <summary>Ground slid per unit of pan delta, as a share of the camera distance; radians turned per unit with Option.</summary>
    const float PanSlide = 0.005f, PanTurn = 0.03f;

    /// <summary>Q / E turn the view by 60 degrees, one hex side, so the grid lies the same way on screen after a turn.</summary>
    void Turn(int sixths) => _yawGoal += sixths * Mathf.Pi / 3;

    /// <summary>F: the picked ships, or the one shown in the panel, or your whole fleet when nothing is picked (Paul: "F did nothing").</summary>
    void CentreKey()
    {
        if (_sel.Count > 0) FocusOn(_sel);
        else if (_inspect >= 0) FocusOn(new[] { _inspect });
        else FocusOn(_view.Own.Where(u => _you == null || u.Side == _you).Select(u => u.Id)); // docked squadrons have no drawing: FocusOn skips them
    }

    void FocusOn(System.Collections.Generic.IEnumerable<int> ids)
    {
        var pts = ids.Select(id => _draw.TryGetValue(id, out var d) ? d.Shown : (Vector3?)null).Where(p => p != null).Select(p => p.Value).ToList();
        if (pts.Count == 0) return;
        var c = pts.Aggregate(Vector3.Zero, (a, b) => a + b) / pts.Count;
        _pivotGoal = new Vector3(c.X, 0, c.Z);
        float spread = pts.Max(p => (p - c).Length());
        _distGoal = Math.Clamp(spread * 2.4f + 6000f, MinDist, MaxDist);
    }

    void ShowWholeField()
    {
        _distGoal = _view.D * TacticalLook.T * 1.05f;
        _pivotGoal = Vector3.Zero;
    }

    /// <summary>The point of the battle plane under a screen point, or null (the sky).</summary>
    Vector3? Ground(Vector2 screen)
    {
        var from = _cam.ProjectRayOrigin(screen);
        var dir = _cam.ProjectRayNormal(screen);
        if (Mathf.Abs(dir.Y) < 1e-4f) return null;
        float t = -from.Y / dir.Y;
        if (t < 0) return null;
        return from + dir * t;
    }
}
