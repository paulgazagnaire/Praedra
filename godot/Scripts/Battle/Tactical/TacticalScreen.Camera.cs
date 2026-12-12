using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle;

// The battle camera: X-COM's fixed slant (the pitch never changes), turns all the way round, zooms and slides (design brief: camera; Paul's doc
// comment 2026-12-12 15:12: "YES camera zoom and slide"). Keys: W A S D or arrows slide, Q and E turn by 45 degrees, the wheel zooms, the middle
// button drags to turn freely, F centres on the picked ships, Home shows the whole field. The mouse at a window edge slides too.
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
        var mine = _view.Own.Where(u => u.Side == _eyes).ToList();
        var centre = mine.Count == 0 ? Vector3.Zero : mine.Select(u => TacticalLook.World(u.Anchor)).Aggregate(Vector3.Zero, (a, b) => a + b) / mine.Count;
        float spread = mine.Count == 0 ? 0 : mine.Max(u => (TacticalLook.World(u.Anchor) - centre).Length());
        _pivot = _pivotGoal = centre + new Vector3(0, 0, north ? 1 : -1) * TacticalLook.T * 4;
        _dist = _distGoal = Math.Clamp(spread * 2.2f + 12000f, MinDist, MaxDist);
        CameraApply();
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
            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y += 1;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y -= 1;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1;
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1;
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

    void Zoom(float steps, Vector2 at)
    {
        float before = _distGoal;
        _distGoal = Math.Clamp(_distGoal * Mathf.Pow(0.85f, steps), MinDist, MaxDist);
        // zoom toward the point under the mouse
        if (Ground(at) is Vector3 g && steps > 0) _pivotGoal = _pivotGoal.Lerp(g, 1 - _distGoal / before);
    }

    void Turn(int eighths) => _yawGoal += eighths * Mathf.Pi / 4;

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
