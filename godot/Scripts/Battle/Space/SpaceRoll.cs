using System;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The Roll Call: a lamp on the great wreck for each of those who died in it. It is lit when the name is read, one after the other from the bow to the stern, and when nobody stands there any more all of them sink back to an ember.
/// So one also sees which of all these dark wrecks it is about, and from far away how far the reading has got. rule: m7-space-battle §31.9
/// </summary>
public sealed partial class SpaceRoll : Node3D
{
    static readonly Color Warm = new(1.00f, 0.60f, 0.24f); const float Wide = 32, Bright = 1.9f, Waits = 0.14f, Flares = 2.0f, Comes = 0.7f, Fades = 1.6f, Goes = 1.2f; // metres; how bright a lamp burns, how much of that while its name has not been read, and how much brighter it is in the moment it is lit; seconds of the battle: it is lit, it settles, it goes out
    const float Least = 7, PerMetre = 0.008f; // metres; of the way to the camera: close by a lamp of 32 m was a ball of fog as big as an engine, over the wreck and behind the words of the card
    MultiMesh _lamps; Vector3[] _at; Func<int> _read; float[] _burns, _since; float _was = -1;

    /// <summary>The lamps on the wreck that lies nearest to this place. read: so many are to burn now.</summary>
    public static SpaceRoll On(SpaceSeen seen, Vector3 place, int names, Func<int> read)
    {
        if (seen.Bodies.Count == 0) return null; var wreck = seen.Bodies.MinBy(b => new Vector2(b.Place.Origin.X - place.X, b.Place.Origin.Z - place.Z).LengthSquared()); var at = Along(wreck, names); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = SpaceGlow.Halo(), InstanceCount = names };
        for (int i = 0; i < names; i++) { mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Wide), at[i])); mm.SetInstanceColor(i, new Color(0, 0, 0, 0)); } // dark until the first picture
        var roll = new SpaceRoll { _lamps = mm, _at = at, _read = read, _burns = new float[names], _since = new float[names] };
        roll.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_glow"), RenderPriority = 3 }), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(wreck.Place.Origin - Vector3.One * 4000, Vector3.One * 8000) }); seen.Each += roll.Burn; return roll;
    }

    /// <summary>Along its keel, by turns on the one side and on the other, each on the highest thing that stands there.</summary>
    static Vector3[] Along(SpaceBody wreck, int names)
    {
        var place = wreck.Place; float bow = wreck.Form.V.Min(v => v.Z), stern = wreck.Form.V.Max(v => v.Z), each = (stern - bow) * 0.94f / names, wide = wreck.Form.V.Max(v => MathF.Abs(v.X)); var all = wreck.Form.V.Select(v => (Own: v, At: place * v)).ToArray(); var over = place.Basis.Inverse() * Vector3.Up; float side = MathF.Sign(over.Y == 0 ? 1 : over.Y);
        return [.. Enumerable.Range(0, names).Select(i => { float z = bow + (stern - bow) * 0.03f + (i + 0.5f) * each, x = (i % 2 == 0 ? 0.35f : -0.35f) * wide * side; return all.MaxBy(p => p.At.Y - 2.5f * wreck.Size * MathF.Max(0, MathF.Abs(p.Own.Z - z) - each * 0.3f) - 1.1f * wreck.Size * MathF.Abs(p.Own.X - x)).At + Vector3.Up * 7; })];
    }

    void Burn(SpaceSeen seen)
    {
        float dt = _was < 0 ? 0 : Math.Clamp(seen.Now - _was, 0, 5); _was = seen.Now; int read = _read();
        for (int i = 0; i < _burns.Length; i++)
        {
            _lamps.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Math.Clamp(seen.Cam.GlobalPosition.DistanceTo(_at[i]) * PerMetre, Least, Wide)), _at[i]));
            bool on = i < read; _burns[i] = Mathf.MoveToward(_burns[i], on ? 1 : 0, dt / (on ? Comes : Goes)); _since[i] = on ? _since[i] + dt : 0; float much = Bright * (Waits + (1 - Waits) * _burns[i]) * (1 + Flares * MathF.Exp(-_since[i] / Fades) * (on ? 1 : 0)); _lamps.SetInstanceColor(i, new Color(Warm.R * much, Warm.G * much, Warm.B * much, 0));
        }
    }
}
