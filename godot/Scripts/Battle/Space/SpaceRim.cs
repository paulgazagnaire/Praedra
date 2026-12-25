using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The edge of the field (Paul, 2026-12-24: "indicate the edge of the map using a very light 1px dotted line"): dots one point wide, six points apart, at every zoom. Every dot has a place of its own on the
/// circle, so nothing crawls while the camera moves; when it zooms, every second one comes or goes softly. Where a ship comes close, or where one is ordered to leave, a stretch of it is brighter.
/// </summary>
public partial class SpaceRim : MultiMeshInstance3D
{
    const int Most = 6144, Fewest = 96; const float Apart = 6, Near = 1000; // dots drawn at once and the fewest all round; points between two; metres from the edge at which it answers a ship
    readonly ShaderMaterial _mat = new() { Shader = SpaceLook.Shader("space_rim"), RenderPriority = 4 }; readonly Vector4[] _calls = new Vector4[8]; int _n; readonly List<Vector3> _leaving = new();
    /// <summary>Metres from the middle.</summary>
    public float Radius { get; }
    /// <summary>The middle of the circle: that of the field, for the edge. And how bright a dot is that nobody calls.</summary>
    Vector3 _middle; float _strength = 0.32f; SpaceRim _place;
    /// <summary>A place in the field that the battle is about gets a circle of the same dots, a little brighter. rule: m7-space-battle §31.9</summary>
    public void Mark(Vector3 at, float radius) { _place?.QueueFree(); AddChild(_place = new SpaceRim(radius) { _middle = at, _strength = 0.55f }); }

    public SpaceRim(float radius)
    {
        Radius = radius;
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = Vector2.One }, InstanceCount = Most }; for (int i = 0; i < Most; i++) Multimesh.SetInstanceTransform(i, Transform3D.Identity);
        MaterialOverride = _mat; CastShadow = ShadowCastingSetting.Off; CustomAabb = new Aabb(new Vector3(-30000, -10, -30000), new Vector3(60000, 20, 60000));
    }

    /// <summary>Somebody is to leave here (a place on the field or on its edge): that stretch of the edge lights up until the next picture.</summary>
    public void Leaves(Vector3 at) => _leaving.Add(at);

    /// <summary>For every picture: where the camera looks, metres in a point there, pixels in a point, the ships in sight.</summary>
    public void Follow(Vector3 look, float metres, float pixels, IEnumerable<SpaceShip> ships)
    {
        _place?.Follow(look, metres, pixels, ships); look -= _middle;
        float ideal = MathF.Log2(Mathf.Tau * Radius / (Apart * metres * Fewest)), level = MathF.Max(0, MathF.Floor(ideal)), part = ideal - level; int count = Fewest << (int)level + 1;
        int shown = Math.Min(count, Most), first = count <= Most ? 0 : (int)MathF.Round(MathF.Atan2(look.X, -look.Z) / Mathf.Tau * count) - Most / 2; // close up only the piece in front of the camera
        _n = 0; foreach (var s in ships) if (s.Node.Visible) { var p = s.Node.Position - _middle; float far = Radius - new Vector2(p.X, p.Z).Length(); Call(p, Mathf.SmoothStep(Near, Near * 0.6f, Math.Abs(far)) * Math.Min(1, s.Shown)); }
        foreach (var p in _leaving) Call(p, 1); _leaving.Clear();
        Multimesh.VisibleInstanceCount = shown; _mat.Put("radius", Radius); _mat.Put("middle", new Vector2(_middle.X, _middle.Z)); _mat.Put("strength", _strength); _mat.Put("count", (float)count); _mat.Put("first", (float)first); _mat.Put("between", Mathf.SmoothStep(0.3f, 0.7f, part)); _mat.Put("wide", pixels);
        _mat.Put("calls", _calls); _mat.Put("call_n", _n); ShowFront(look, metres, pixels);
    }

    void Call(Vector3 at, float loud) { var q = new Vector2(at.X, at.Z); if (loud <= 0.01f || _n >= _calls.Length || q.Length() < 1) return; q = q.Normalized() * Radius; _calls[_n++] = new Vector4(q.X, q.Y, loud, 0); }
}
