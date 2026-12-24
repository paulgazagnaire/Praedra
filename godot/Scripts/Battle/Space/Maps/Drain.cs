using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Drain: over the disc of a black hole that eats a star. Three curved arms of torn rock run from the edge into the middle of the field, and every stone is drawn out towards the hole.</summary>
public sealed class Drain : SkyPlace
{
    public override string Id => "drain";
    public override string Title => "The Drain";
    public override string Words => "Three arms of torn rock lead into the middle. Nobody sees far, and everybody meets in the same place.";
    public override SunLook Sun => new() { From = 346, Up = 22, Colour = new(1.0f, 0.86f, 0.80f), Above = new(0.055f, 0.060f, 0.085f), Below = new(0.160f, 0.045f, 0.045f) };
    public override GasLook Gas => new() { Deep = new(0.0040f, 0.0030f, 0.0062f), Middle = new(0.0150f, 0.0105f, 0.0200f), Bright = new(0.085f, 0.055f, 0.080f), Open = 0.66f, Amount = 0.7f, Shore = 0.12f, Veils = 0, Seed = 2, Drift = 2 };

    const float HoleFrom = -13, HoleDown = 44, Tilt = 19, Roll = -17; // where the hole lies in the sky (degrees), how the disc leans to us and to its side
    const float From = 36, Turns = 3 * MathF.PI; const int Across = 1024, Rows = 768; static readonly float Edge = MathF.Asin(1.5f * MathF.Sqrt(3) / From * MathF.Sqrt(1 - 1 / From)); // how far away we are (radii of the hole), and at which angle beside its middle light no longer comes back

    SpaceBody[] _arms; public override IEnumerable<SpaceBody> Bodies() => _arms ??= Arms().ToArray();
    static IEnumerable<SpaceBody> Arms()
    {
        var forms = new[] { SpaceForms.Rock(11, 44, new(0.62f, 0.62f, 1.7f)), SpaceForms.Rock(23, 40, new(0.75f, 0.55f, 1.35f)), SpaceForms.Metal(37, 40, new(0.55f, 0.60f, 1.9f)), SpaceForms.Rock(81, 36, new(0.85f, 0.7f, 1.15f)), SpaceForms.Rubble(41, 34, new(0.8f, 0.6f, 1.3f)), SpaceForms.Metal(95, 36, new(0.7f, 0.5f, 1.5f)) };
        var stuff = new[] { BodyStuff.Stone, BodyStuff.Stone, BodyStuff.Metal, BodyStuff.Stone, BodyStuff.Rubble, BodyStuff.Metal }; var r = SpaceLook.Rng(88); float R() => (float)r();
        for (int arm = 0; arm < 3; arm++) for (int i = 0; i < 9; i++)
        {
            float k = i / 8f, far = Mathf.Lerp(900, 6700, k) + (R() - 0.5f) * 260, a = Mathf.DegToRad(arm * 120 + 25 + 105 * k), size = (i % 3 == 1 ? 390 : i % 3 == 0 ? 210 : 125) * (0.7f + 0.6f * R()), off = (R() - 0.5f) * 480; float x = MathF.Cos(a) * far - MathF.Sin(a) * off, z = -MathF.Sin(a) * far - MathF.Cos(a) * off; int f = (arm * 5 + i * 7) % forms.Length;
            yield return new SpaceBody(forms[f], stuff[f], new Vector3(x, -size * 0.12f, z), size, new Vector3(0.2f * (R() - 0.5f), Mathf.DegToRad(-HoleFrom + 44 * (R() - 0.5f)) + (R() < 0.5f ? 0 : MathF.PI), 6.28f * R())) { Kind = size > 260 ? "medium" : "small" };
        }
    }

    /// <summary>How light bends round the hole: for every angle at which a line of sight passes beside it (across, closest together where it only just escapes), one over its distance from the hole after so much of the way round (down).
    /// The top row: how far round it gets before it is out again. Lengths in radii of the hole.</summary>
    static ImageTexture Bends()
    {
        var d = new byte[Across * Rows * 4]; void Put(int x, int y, float v) => BitConverter.TryWriteBytes(d.AsSpan((y * Across + x) * 4, 4), v);
        Parallel.For(0, Across, x =>
        {
            float s = (x + 0.5f) / Across, k = s > 0.3f ? (s - 0.3f) / 0.7f : (0.3f - s) / 0.3f, a = s > 0.3f ? Edge + k * k * (MathF.PI - Edge) : Edge - k * k * Edge; a = Math.Clamp(a, 1e-4f, MathF.PI - 1e-3f);
            double u = 1.0 / From, v = u / Math.Tan(a) * Math.Sqrt(1 - 1 / From), step = Turns / (Rows - 2) / 8, gone = Turns; bool stop = false; static double Pull(double u) => -u + 1.5 * u * u;
            for (int y = 1; y < Rows; y++)
            {
                Put(x, y, (float)Math.Clamp(u, -0.5, 1.5)); if (stop) continue;
                for (int i = 0; i < 8 && !stop; i++)
                {
                    double k1 = v, l1 = Pull(u), k2 = v + l1 * step / 2, l2 = Pull(u + k1 * step / 2), k3 = v + l2 * step / 2, l3 = Pull(u + k2 * step / 2), k4 = v + l3 * step, l4 = Pull(u + k3 * step), was = u; u += step / 6 * (k1 + 2 * k2 + 2 * k3 + k4); v += step / 6 * (l1 + 2 * l2 + 2 * l3 + l4);
                    if (u <= 0) { gone = ((y - 1) * 8 + i + was / (was - u)) * step; stop = true; u = -0.5; } else if (u > 1.2) { stop = true; u = 1.5; }
                }
            }
            Put(x, 0, (float)gone);
        });
        return ImageTexture.CreateFromImage(Image.CreateFromData(Across, Rows, false, Image.Format.Rf, d));
    }

    protected override ImageTexture[] Paint() => [Bends()];
    public override void More(Node3D root, SpaceSeen seen)
    {
        var hole = Towards(HoleFrom, -HoleDown); var level = hole.Cross(Vector3.Up).Normalized(); var above = level.Cross(hole).Normalized(); // the picture's right and up at the hole
        float tilt = Mathf.DegToRad(Tilt); var up = (above * MathF.Cos(tilt) - hole * MathF.Sin(tilt)).Normalized().Rotated(hole, Mathf.DegToRad(Roll));
        var sky = Whole(root, seen, "Maps/drain_sky"); sky.SetShaderParameter("bends", Pictures[0]); sky.SetShaderParameter("hole", hole); sky.SetShaderParameter("up_disc", up); sky.SetShaderParameter("from", From); sky.SetShaderParameter("edge", Edge); sky.SetShaderParameter("turns", Turns);
    }
}
