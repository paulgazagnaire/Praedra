using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Everything that burns, flies or glows: one draw for all of it (space_fx.gdshader). Filled anew every frame. Lengths in metres.</summary>
public partial class SpaceFx : MultiMeshInstance3D
{
    const int Most = 6000, Stride = 20;
    readonly float[] _buf = new float[Most * Stride]; int _n; readonly ShaderMaterial _mat;
    public int Count => _n;

    public SpaceFx(SunLook sun)
    {
        _mat = new ShaderMaterial { Shader = SpaceLook.Shader("space_fx"), RenderPriority = 10 }; _mat.Put("noise", SpaceLook.Noise);
        var quad = new QuadMesh { Size = new Vector2(2, 2), Material = _mat };
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = quad, InstanceCount = Most, VisibleInstanceCount = 0 };
        CustomAabb = new Aabb(new Vector3(-60000, -5000, -60000), new Vector3(120000, 10000, 120000)); CastShadow = ShadowCastingSetting.Off;
        _mat.SetShaderParameter("sun_dir", sun.Way); _mat.SetShaderParameter("sun_colour", sun.Colour * sun.Strength); // the plates lie in it
    }

    /// <summary>Everything drawn from now on is only so much there (1: all of it).</summary>
    public float Fade = 1;
    /// <summary>As <see cref="SpaceBurst.Deep"/>, for puffs and trails of smoke.</summary>
    public Func<Vector3, float> Deep; float Seen(Vector3 p, float heat) => Deep == null || heat >= 0.9f ? 1 : 1 - SpaceBurst.Swallowed * Deep(p) * (1 - Math.Max(0, heat) / 0.9f);
    public void Begin(float clock) { _n = 0; Fade = 1; _mat.Put("clock", clock % 1000); }
    public void End() { Multimesh.Buffer = _buf; Multimesh.VisibleInstanceCount = _n; }

    void Put(Vector3 at, Vector3 along, float w0, float w1, Vector3 c, float a, float kind, float seed, float z, float soft)
    {
        if (_n >= Most || Fade <= 0) return; if (kind < 2) c *= Fade; else a *= Fade; int k = _n++ * Stride; var b = _buf;
        b[k] = along.X; b[k + 1] = w0; b[k + 2] = 0; b[k + 3] = at.X; b[k + 4] = along.Y; b[k + 5] = w1; b[k + 6] = 0; b[k + 7] = at.Y; b[k + 8] = along.Z; b[k + 9] = 0; b[k + 10] = 1; b[k + 11] = at.Z;
        b[k + 12] = c.X; b[k + 13] = c.Y; b[k + 14] = c.Z; b[k + 15] = a; b[k + 16] = kind; b[k + 17] = seed; b[k + 18] = z; b[k + 19] = soft;
    }

    /// <summary>An engine's flame, from its mouth backwards.</summary>
    public void Flame(Vector3 from, Vector3 to, float half, Vector3 c, float seed) => Put(from, to - from, half, half * 0.75f, c, 1, 0, seed, 0, 0);
    /// <summary>A soft ball of light.</summary>
    public void Glow(Vector3 p, float r, Vector3 c, float core, float soft = 30) => Put(p, Vector3.Right, r, 0, c, core, 1, 0, 0, soft);
    /// <summary>A hard bright streak, from its tail to its head.</summary>
    public void Streak(Vector3 tail, Vector3 head, float w0, float w1, Vector3 c, float a = 1) => Put(tail, head - tail, w0, w1, c, a, 2, 0, 0, 0);
    /// <summary>A shell in flight: white-hot at its pointed head, and behind it the light runs out, so that four shells of one turret stay four and do not melt into a white slab.</summary>
    public void Shell(Vector3 tail, Vector3 head, float w0, float w1, Vector3 c, float a = 1) => Put(tail, head - tail, w0, w1, c, a, 2, 0, -1, 0);
    /// <summary>One piece of a line made of several: like a streak, but its ends do not fade, so that no gap shows where the next one begins.</summary>
    public void Piece(Vector3 tail, Vector3 head, float w0, float w1, Vector3 c, float a = 1) => Put(tail, head - tail, w0, w1, c, a, 2, 0, 1, 0);
    /// <summary>One piece of a broad band that bends and does not shine equally all along: how bright it is at the one end and at the other, and which way the band runs there (radians, x to z). The next piece begins with the same edge and the same light, so nothing shows where they meet.</summary>
    public void Bend(Vector3 tail, Vector3 head, float w0, float w1, Vector3 c, float a0, float a1, float way0, float way1) { float most = Math.Max(a0, a1); int n = _n; if (most > 0) Put(tail, head - tail, w0, w1, c, most, 2, (a1 - a0) / most, 1, 0); if (_n == n) return; int k = n * Stride; _buf[k + 2] = way0; _buf[k + 6] = way1; _buf[k + 10] = 2; }
    /// <summary>The thin wavering trail of a shell; it is brightest at the shell.</summary>
    public void Trail(Vector3 end, Vector3 shell, float w0, float w1, Vector3 c, float a, float seed, float waver) => Put(end, shell - end, w0, w1, c, a, 3, seed, waver, 0);
    /// <summary>One piece of such a trail, from this part of it to that (0 at its end, 1 at the shell).</summary>
    public void TrailPiece(Vector3 end, Vector3 shell, float w0, float w1, Vector3 c, float a, float seed, float from, float until) => Put(end, shell - end, w0, w1, c, a, 3.25f, seed, from, until);
    /// <summary>Gas that shoots out of a hole and spreads until it is gone; fire: how much of it burns; spent: 0 while the hole blows, 1 when the last of it is rags.</summary>
    public void Leak(Vector3 hole, Vector3 end, float half, Vector3 c, float a, float seed, float fire, float spent = 0) => Put(hole, end - hole, half, half, c, a, 5, seed, fire, spent);
    /// <summary>The blow on a shield: a bow of light round the place where it was struck, bulging towards the gun; its light runs out to both sides. radius: of the bow; run: 0 to 1.</summary>
    public void Brunt(Vector3 at, Vector3 back, float radius, Vector3 c, float a, float seed, float run) { float half = radius / 0.85f; Put(at - back * (radius + half), back * 2 * half, half, half, c, a, 9, seed, run, 0); }
    /// <summary>One cloud of a trail of smoke: its middle, half its length along the trail, half its width. fine: how fine its pattern is (1 over metres).</summary>
    public void Smoke(Vector3 at, Vector3 along, float wide, Vector3 c, float a, float seed, float fine, float fire = 0) => Put(at, along, wide, 0, c, a * Seen(at, 0), 7, seed, fire, fine);
    /// <summary>A strand of a cloud that a ship has dragged along: torn threads from its tail to its head, lit from the side of the sun.</summary>
    public void Wisp(Vector3 tail, Vector3 head, float w0, float w1, Vector3 c, float a, float seed) => Put(tail, head - tail, w0, w1, c, a, 8, seed, 0, 40);
    /// <summary>A piece of hull that tumbles: its middle and its two half sides, as they lie in space at this moment; hot: how much its torn edge still glows.</summary>
    public void Plate(Vector3 at, Vector3 x, Vector3 y, Vector3 c, float a, float seed, float hot) { int n = _n; Put(at, x, y.X, y.Y, c, a, 6, seed, hot, 0); if (_n > n) _buf[n * Stride + 9] = y.Z; }
    /// <summary>A puff of fire (heat 1 and more is white-hot) or, cold, of smoke in the given colour.</summary>
    public void Puff(Vector3 p, float r, Vector3 smoke, float a, float seed, float heat, float turn = 0, float soft = 30) => Put(p, Vector3.Right, r, turn, smoke, a * Seen(p, heat), 4, seed, heat, soft);
}
