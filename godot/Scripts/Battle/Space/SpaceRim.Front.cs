using System;
using Godot;

namespace PraedraViewer.Battle.Space;

// The attackers' edge when it moves in (nobody hides for ever): a straight row of the same dots across the field, and behind it the old edge is gone. rule: m7-space-battle §27.2
public partial class SpaceRim
{
    const int FrontMost = 1024; // dots drawn at once
    MultiMeshInstance3D _front; readonly ShaderMaterial _frontMat = new() { Shader = SpaceLook.Shader("space_front"), RenderPriority = 4 };
    /// <summary>Where it stands in this picture: a place on it, and the direction in which it moves (length 1). Null: the edge is where it always was. Closes: it is the player's own edge, so the old one behind it counts no more.</summary>
    public (Vector3 At, Vector3 Way, bool Closes)? Front;

    /// <summary>For every picture, after the edge itself: where the camera looks, metres in a point there, pixels in a point.</summary>
    void ShowFront(Vector3 look, float metres, float pixels)
    {
        _mat.SetShaderParameter("closed", Front is { Closes: true } c ? new Vector4(c.At.X, c.At.Z, c.Way.X, c.Way.Z) : Vector4.Zero);
        if (Front is not { } f) { if (_front != null) _front.Visible = false; return; }
        if (_front == null)
        {
            var dots = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new PlaneMesh { Size = Vector2.One }, InstanceCount = FrontMost }; for (int i = 0; i < FrontMost; i++) dots.SetInstanceTransform(i, Transform3D.Identity);
            AddChild(_front = new MultiMeshInstance3D { Multimesh = dots, MaterialOverride = _frontMat, CastShadow = ShadowCastingSetting.Off, CustomAabb = CustomAabb });
        }
        float off = f.At.Dot(f.Way), level = MathF.Log2(Apart * metres), whole = MathF.Floor(level), apart = MathF.Pow(2, whole); var middle = f.Way * off; var along = new Vector3(-f.Way.Z, 0, f.Way.X); // outside the field, where it begins, it is as wide as half of that
        float half = MathF.Sqrt(MathF.Max(Radius * Radius / 4, Radius * Radius - off * off)), first = MathF.Floor(-half / apart), count = 2 * MathF.Ceiling(half / apart) + 1;
        if (count > FrontMost) { first = MathF.Round((look - middle).Dot(along) / apart) - FrontMost / 2; count = FrontMost; } // close up only the piece in front of the camera
        _front.Visible = true; _front.Multimesh.VisibleInstanceCount = (int)count; _frontMat.SetShaderParameter("line", new Vector4(middle.X, middle.Z, along.X, along.Z)); _frontMat.SetShaderParameter("half_long", half);
        _frontMat.SetShaderParameter("apart", apart); _frontMat.SetShaderParameter("first", first); _frontMat.SetShaderParameter("between", 1 - Mathf.SmoothStep(0.3f, 0.7f, level - whole)); _frontMat.SetShaderParameter("wide", 2 * pixels); // twice the dot of the quiet edge: this one takes ships away
    }
}
