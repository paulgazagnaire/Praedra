using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A place whose whole sky is a picture of its own: a nebula, a storm, a black hole, a world at night. Its pictures are painted beside the window while the battle loads (<see cref="Paint"/>) and laid behind everything as one
/// full-screen shader (<see cref="Whole"/>), which looks them up in layers at depths of their own, so that they slide under the field (Maps/sky_common.gdshaderinc).
/// </summary>
public abstract class SkyPlace : SpaceMap
{
    static SkyPlace _held; ImageTexture[] _pictures;
    /// <summary>Its finished pictures. Only the place of the last battle keeps them: they are big.</summary>
    protected IReadOnlyList<ImageTexture> Pictures => _pictures;
    /// <summary>Works its pictures out: 3 to 10 seconds on all cores, beside the window.</summary>
    protected abstract ImageTexture[] Paint();
    public sealed override void Sky(SpaceSky sky) { sky.Own = true; if (_held != null && _held != this) _held._pictures = null; _held = this; _pictures ??= Paint(); Far(sky); }
    /// <summary>What hangs in front of its picture: the planet of the system one fights at.</summary>
    protected virtual void Far(SpaceSky sky) { }

    /// <summary>Three lights that flash in this sky (place in kilometres, brightness). The shader gets them only while one of them burns, and once more when the last has gone out.</summary>
    protected static void Flashes(ShaderMaterial sky, SpaceSeen seen, Func<int, float, Vector3> light)
    {
        var now = new Vector3[3]; bool burns = true;
        seen.Each += q =>
        {
            bool before = burns; burns = false;
            for (int k = 0; k < now.Length; k++) { now[k] = light(k, q.Now); burns |= now[k].Z != 0; }
            if (burns || before) sky.Put("flashes", now);
        };
    }

    /// <summary>The picture behind everything: a shader of this folder over the whole screen, drawn at half size on a fine one (<see cref="SpaceHalf"/>). It is told the battle's clock (now) and everything the shared includes ask for.</summary>
    protected static ShaderMaterial Whole(Node3D root, SpaceSeen seen, string shader)
    {
        var half = new SpaceHalf(seen.Cam, false); root.AddChild(half); var m = Told(seen, half.Layer(SpaceLook.Shader(shader))); m.Put("gas_map", SpaceLook.GasMap); m.Put("sky_from", seen.Sky.Transposed());
        var show = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_half_sky"), RenderPriority = -100 }); show.Put("half_map", half.GetTexture());
        root.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = show, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2 }); return m;
    }
    /// <summary>A material that hears the battle's clock.</summary>
    protected static ShaderMaterial Told(SpaceSeen seen, ShaderMaterial m) { seen.Dress(m); m.Put("now", seen.Now); seen.Each += s => m.Put("now", s.Now); return m; }

    /// <summary>The way to something in the sky or to a sun: degrees as on a compass (0 away from a camera at 0 degrees, 90 to the right), degrees over the field.</summary>
    protected static Vector3 Towards(float from, float up) { float a = Mathf.DegToRad(from), u = Mathf.DegToRad(up); return new Vector3(Mathf.Sin(a) * Mathf.Cos(u), Mathf.Sin(u), -Mathf.Cos(a) * Mathf.Cos(u)); }

    /// <summary>How a flash dies away: a few strokes within a moment, each weaker or stronger than the last. age: seconds since the first; roll: numbers 0 to 1 that belong to this flash.</summary>
    protected static float Strokes(float age, Func<int, float> roll) { float b = 0; for (int i = 0; i < 2 + (int)(2.99f * roll(2)); i++) { float a = age - i * (0.06f + 0.11f * roll(3 + i)); if (a >= 0) b = Math.Max(b, MathF.Exp(-a * 8.5f) * (0.45f + 0.55f * roll(9 + i))); } return b; }
}
