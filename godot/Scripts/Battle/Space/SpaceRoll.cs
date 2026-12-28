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
    static readonly Color Warm = new(1.00f, 0.60f, 0.24f); const float Wide = 22, Bright = 1.9f, Waits = 0.12f, Unread = 0.015f, Flares = 2.0f, Comes = 0.7f, Fades = 1.6f, Goes = 1.2f; // metres; how bright a lamp burns, how much of that while nobody stands there: all of them glow a little, so that one sees which wreck it is; how much while others are being read: next to nothing, so that whoever counts the lamps counts the names; how much brighter it is in the moment it is lit; seconds of the battle: it is lit, it settles, it goes out
    const float Least = 7, PerMetre = 0.008f; // metres; of the way to the camera: close by a lamp of 32 m was a ball of fog as big as an engine, over the wreck and behind the words of the card
    MultiMesh _lamps; Vector3[] _at; Func<int> _read; float[] _burns, _since; float _was = -1, _ember = Waits;
    /// <summary>For the check: so many burn, and where they hang.</summary>
    public int Lit => _burns.Count(b => b > 0.5f); public Vector3[] At => _at;

    /// <summary>The lamps on the wreck that lies nearest to this place. read: so many are to burn now.</summary>
    public static SpaceRoll On(SpaceSeen seen, Vector3 place, int names, Func<int> read)
    {
        if (seen.Bodies.Count == 0) return null; var wreck = seen.Bodies.MinBy(b => new Vector2(b.Place.Origin.X - place.X, b.Place.Origin.Z - place.Z).LengthSquared()); var at = Along(wreck, names); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = SpaceGlow.Halo(), InstanceCount = names };
        for (int i = 0; i < names; i++) { mm.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Wide), at[i])); mm.SetInstanceColor(i, new Color(0, 0, 0, 0)); } // dark until the first picture
        var roll = new SpaceRoll { _lamps = mm, _at = at, _read = read, _burns = new float[names], _since = new float[names] };
        roll.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_glow"), RenderPriority = 3 }), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(wreck.Place.Origin - Vector3.One * 4000, Vector3.One * 8000) }); seen.Each += roll.Burn; return roll;
    }

    /// <summary>One row along its keel, evenly from the bow to the stern, each on the highest thing at that point: from above no hull hides one of them, and no two hang on the same mast (of 24 on two sides one could count 14).</summary>
    static Vector3[] Along(SpaceBody wreck, int names)
    {
        var place = wreck.Place; var along = wreck.Form.V.Select(v => v.Z).Order().ToArray(); var across = wreck.Form.V.Select(v => MathF.Abs(v.X)).Order().ToArray(); float bow = along[along.Length / 40], stern = along[along.Length - 1 - along.Length / 40], wide = across[across.Length * 3 / 4], each = (stern - bow) / names; // the hull itself, without the pieces that drift beside it: a lamp on one of those hung in empty space
        var all = wreck.Form.V.Where(v => MathF.Abs(v.X) <= wide).Select(v => (Own: v, At: place * v)).ToArray();
        return [.. Enumerable.Range(0, names).Select(i => { float z = bow + (i + 0.5f) * each; var here = all.Where(p => MathF.Abs(p.Own.Z - z) < each * 0.5f).ToArray(); var top = here.Length > 0 ? here.MaxBy(p => p.At.Y) : all.MinBy(p => MathF.Abs(p.Own.Z - z)); return top.At + place.Basis * new Vector3(0, 0, z - top.Own.Z) + Vector3.Up * 12; })];
    }

    void Burn(SpaceSeen seen)
    {
        float dt = _was < 0 ? 0 : Math.Clamp(seen.Now - _was, 0, 5); _was = seen.Now; int read = _read(); _ember = Mathf.MoveToward(_ember, read == 0 ? Waits : Unread, dt * (Waits - Unread) / Goes);
        for (int i = 0; i < _burns.Length; i++)
        {
            _lamps.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Math.Clamp(seen.Cam.GlobalPosition.DistanceTo(_at[i]) * PerMetre, Least, Wide)), _at[i]));
            bool on = i < read; _burns[i] = Mathf.MoveToward(_burns[i], on ? 1 : 0, dt / (on ? Comes : Goes)); _since[i] = on ? _since[i] + dt : 0; float much = Bright * (_ember + (1 - _ember) * _burns[i]) * (1 + Flares * MathF.Exp(-_since[i] / Fades) * (on ? 1 : 0)); _lamps.SetInstanceColor(i, new Color(Warm.R * much, Warm.G * much, Warm.B * much, 0));
        }
    }
}
