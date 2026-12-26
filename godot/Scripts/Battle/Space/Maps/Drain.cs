using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Drain: over the disc of a black hole that eats a star. Three curved arms of torn rock run from the edge into the middle of the field, and every stone is drawn out towards the hole.</summary>
public sealed class Drain : SkyPlace
{
    public override string Id => "drain"; public override bool KeepsWorld => true;
    public override string Title => "The Drain";
    public override bool Pebbles => false;
    public override string Words => "A black hole eats a star. Its fire lights everything.";
    public override SunLook Sun => new() { From = 338, Up = 17, Colour = new(1.0f, 0.90f, 0.84f), Strength = 1.7f, Above = new(0.030f, 0.040f, 0.070f), Below = new(0.060f, 0.022f, 0.026f), Fill = new(0.17f, 0.62f, 0.52f) }; // on the side away from the ring the star shines on them
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture

    const float HoleFrom = -13; // the way every rock is drawn out (degrees): it belongs to the rules
    const float SkyFrom = -20, HoleDown = 41, Tilt = 19, Roll = -17; // where the hole lies in the sky, a little farther off, so that its white ring is not where the enemy comes out; how the disc leans to us and to its side
    const float From = 40, Turns = 3 * MathF.PI; const int Across = 1024, Rows = 768; static readonly float Edge = MathF.Asin(1.5f * MathF.Sqrt(3) / From * MathF.Sqrt(1 - 1 / From)); // how far away we are (radii of the hole), and at which angle beside its middle light no longer comes back

    // Each arm from its inner end to the rim: where (metres, y as in the ground file), from its middle to its end, how far it is turned off the pull (degrees), rolled round its length (lying flat, give or take 30: it is widest at the height of the ships then), and which shape.
    // Two ways lead through between them, 3.6 km wide in the wide field: the longest ship there is, an Edict, keeps 1,532 m from its middle to every rock. Whoever moves a rock measures them again.
    // A gate in the left arm, under (-2920, -200), leads to its far side: without it an Edict sent there from the south turns its back and flies three minutes round the arm's lower end (T271).
    static readonly (float X, float Y, float Size, float Off, float Roll, int Form)[] Arms =
    [
        (1420, 330, 330, 8, 13, 1), (2020, 1240, 640, -6, 187, 0), (1520, 2330, 290, 24, 150, 5), (1330, 3700, 940, 14, 3, 2), (-1420, 4660, 250, -20, 340, 5), (-2230, 4720, 480, 32, 170, 3), (-3720, 4560, 960, 12, 197, 4), (-5230, 4080, 350, -8, 7, 5),
        (-1620, 760, 540, -14, 160, 3), (-2480, 1220, 200, 20, 0, 5), (-2920, -200, 720, -26, 350, 0), (-3230, 830, 430, 6, 23, 1), (-3560, -3520, 1380, -14, 173, 2), (-3480, -4760, 240, 10, 203, 5), (-2320, -5130, 590, -36, 10, 0),
        (860, -640, 270, 30, 343, 5), (640, -1640, 510, -12, 7, 1), (740, -2790, 960, 4, 153, 4), (3480, -1700, 320, -32, 183, 5), (3990, -2480, 700, 17, 333, 0), (4880, -1180, 380, -6, 20, 3), (5680, -40, 1180, 8, 163, 2), (6010, 2150, 420, 27, 193, 1),
    ];
    static readonly BodyLook Torn = new() { Dark = new(0.026f, 0.022f, 0.026f), Pale = new(0.20f, 0.172f, 0.168f), Dust = new(0.105f, 0.078f, 0.076f), Dusty = 0.25f, Edge = 1.5f, Bump = 1.15f, Tile = 620, Glow = new(0.62f, 0.060f, 0.066f) }; // dark stone, red where it tears

    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= Rocks();
    static SpaceBody[] Rocks()
    {
        var made = new Func<SpaceForm>[] { () => DrainForms.Torn(3, 62, 0.45f, (-0.30f, 0), (0.42f, 0.04f)), () => DrainForms.Torn(8, 44, 0.50f, (0.10f, 0)), () => DrainForms.Torn(14, 78, 0.42f, (-0.55f, 0.08f), (0.12f, 0)), () => DrainForms.Torn(21, 52, 0.47f, (-0.35f, 0.09f)), () => DrainForms.Torn(29, 76, 0.44f, (-0.52f, 0), (0.30f, 0.05f)), () => DrainForms.Torn(35, 30, 0.54f) };
        var forms = new SpaceForm[made.Length]; Parallel.For(0, made.Length, i => forms[i] = made[i]());
        return Arms.Select(a => new SpaceBody(forms[a.Form], BodyStuff.Stone, new Vector3(a.X, -a.Size * 0.05f, -a.Y), a.Size, new Vector3(0, Mathf.DegToRad(-HoleFrom - a.Off), Mathf.DegToRad(a.Roll))) { Kind = a.Size > 450 ? "medium" : "small", Look = Torn }).ToArray();
    }

    /// <summary>What crumbles off the rocks: a trail from the thin end of each towards the hole, fine and mostly below the ships; and splinters far down, on their way in.</summary>
    public override (Vector3 Colour, float Dense)? High => (new(0.062f, 0.050f, 0.052f), 18);
    public override IEnumerable<StrewnLook> Strewn() => Strewn(Basis.Identity);
    /// <summary>Whoever plays has the hole before him, so in a place turned half round every rock crumbles at its other end.</summary>
    public override IEnumerable<StrewnLook> Strewn(Basis sky)
    {
        var chip = SpaceForms.Rock(52, 5, new(0.55f, 0.45f, 1.2f), 0.9f); var pull = sky * Towards(HoleFrom, 0); var side = new Vector3(-pull.Z, 0, pull.X);
        yield return new StrewnLook(chip, BodyStuff.Stone, StrewnLook.Strew(2600, 881, r =>
        {
            var a = Arms[(int)(r() * Arms.Length * 0.999)]; float far = (float)Math.Pow(r(), 1.9), off = ((float)(r() + r() + r()) - 1.5f) * (0.10f + 0.34f * far), up = -(float)(r() * r()) * 420 * (0.15f + far) + 14; var end = Towards(HoleFrom + a.Off, 0); var from = new Vector3(a.X, 0, -a.Y) + end * (end.Dot(pull) < 0 ? -1 : 1) * a.Size * 0.72f;
            return (from + pull * far * a.Size * 2.3f + side * off * a.Size + Vector3.Up * up, up > -45 ? 4 + 9 * (float)Math.Pow(r(), 3) : 5 + 20 * (float)Math.Pow(r(), 4));
        })) { Look = Torn with { Glow = Vector3.Zero }, Drift = pull * 5 };
        yield return new StrewnLook(chip, BodyStuff.Stone, StrewnLook.Strew(1500, 882, r => (new Vector3((float)(r() * 2 - 1) * 15000, -700 - 5200 * (float)Math.Pow(r(), 1.4), (float)(r() * 2 - 1) * 15000), 6 + 60 * (float)Math.Pow(r(), 6)))) { Look = Torn with { Glow = Vector3.Zero }, Drift = pull * 9, Haze = (400, 7000) };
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
        var hole = Towards(SkyFrom, -HoleDown); var level = hole.Cross(Vector3.Up).Normalized(); var above = level.Cross(hole).Normalized(); // the picture's right and up at the hole
        float tilt = Mathf.DegToRad(Tilt); var up = (above * MathF.Cos(tilt) - hole * MathF.Sin(tilt)).Normalized().Rotated(hole, Mathf.DegToRad(Roll));
        var sky = Whole(root, seen, "Maps/drain_sky"); sky.Put("bends", Pictures[0]); sky.Put("hole", hole); sky.Put("up_disc", up); sky.Put("from", From); sky.Put("edge", Edge); sky.Put("turns", Turns);
    }
}
