using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A world the Hand has eaten. Five slices of its crust stand side by side like ribs, with what was built on them; a ship sees along its own lane only, and changes it through a gap under fire. Under them the planet, cut open across half its face.</summary>
public sealed class Harvested : SpaceMap
{
    public override string Id => "harvested";
    public override string Title => "The Harvested World";
    public override string Words => "Ribs of a dead world make long lanes. You see along your own; every gap to the next lies under fire.";

    public override SunLook Sun { get; } = new() { From = 62, Up = 23, Colour = new(1.0f, 0.94f, 0.88f), Strength = 1.16f, Above = new(0.070f, 0.074f, 0.084f), Below = new(0.088f, 0.050f, 0.044f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0040f, 0.0038f, 0.0046f), Middle = new(0.0230f, 0.0212f, 0.0218f), Bright = new(0.105f, 0.098f, 0.095f), Amount = 0.7f, Open = 0.68f, Banks = 0.75f, Shore = 0.16f, Seed = 47, Veils = 0.6f, VeilColour = new(0.020f, 0.013f, 0.014f) };

    static readonly Vector3 Across = new Vector3(0.82f, 0.30f, -0.48f).Normalized(); // the machines went round the planet at right angles to this
    /// <summary>What the machines have left: seven cuts side by side, half round the globe, with steps down to a floor that still glows.</summary>
    static (Vector3, float) Cut(Vector3 q, Vector3 c, float high)
    {
        float wob = SpaceNoise.Cloud(q * 9, 4) - 0.5f, slow = SpaceNoise.Cloud(q * 2.2f + Vector3.One * 7, 3) - 0.5f; var ash = Ash(q, c); (Vector3, float)? best = null;
        // eight long cuts, no two of one width, and three younger ones across them
        for (int i = 0; i < Cuts.Length; i++)
        {
            var (way, at, half, from, to) = Cuts[i]; float s = q.Dot(way) - at + 0.012f * wob + 0.03f * slow; if (MathF.Abs(s) > half * 1.6f) continue; var along = way.Cross(Vector3.Up).Normalized(); float a = MathF.Atan2(q.Dot(along.Cross(way)), q.Dot(along)), end = Math.Min(a - from, to - a) * 5; if (end < -0.4f) continue;
            float d = Math.Min((half - MathF.Abs(s)) / half, end); if (d <= 0) { ash *= 1 - 0.35f * SpaceNoise.Step(-0.4f, 0, d); high += 0.10f * SpaceNoise.Step(-0.4f, 0, d); continue; }
            // steps down to a floor of broken rock, tracks along it, and here and there what still glows
            float f = MathF.Pow(d, 0.8f) * Steps; int step = (int)f; float edge = f - step, track = 0.5f + 0.5f * MathF.Sin(s * 900), torn = SpaceNoise.Cloud(q * 40, 3), vein = SpaceNoise.Ridge(q * 21 + Vector3.One * i, 4), where = SpaceNoise.Step(0.50f, 0.66f, SpaceNoise.Cloud(q * 5 + Vector3.One * 3, 3));
            var rock = new Vector3(0.070f, 0.058f, 0.055f) * (1.35f - 0.14f * step + 0.9f * (torn - 0.5f)) * (0.45f + 0.55f * SpaceNoise.Step(0, 0.3f, edge)); if (step >= Steps - 2) rock *= 0.72f + 0.3f * track; float glow = SpaceNoise.Step(0.66f, 0.86f, vein) * where * SpaceNoise.Step(0.60f, 0.95f, d);
            best = (rock.Lerp(new Vector3(0.30f, 0.026f, 0.014f), glow), high - 0.60f * (step + SpaceNoise.Step(0, 0.3f, edge)) / Steps - 0.1f + 0.05f * torn);
        }
        return best ?? (ash, high);
    }
    const int Steps = 6;
    static readonly (Vector3 Way, float At, float Half, float From, float To)[] Cuts = Many();
    static (Vector3, float, float, float, float)[] Many()
    {
        var all = new List<(Vector3, float, float, float, float)>(); var r = SpaceLook.Rng(19); float R() => (float)r(); float at = -0.70f; for (int i = 0; i < 8; i++) { float half = 0.030f + 0.042f * R(); at += half; all.Add(((Across + new Vector3(0.05f, 0, 0.09f) * (R() - 0.5f)).Normalized(), at, half, 0.2f + 0.95f * R(), 1.85f + 1.1f * R())); at += half + 0.045f + 0.06f * R(); }
        var other = new Vector3(0.35f, 0.55f, 0.76f).Normalized(); all.Add((other, 0.52f, 0.040f, 1.0f, 2.3f)); all.Add((other, 0.70f, 0.026f, 0.7f, 1.9f)); all.Add((other, 0.24f, 0.022f, 1.3f, 2.6f)); return all.ToArray();
    }
    static Vector3 Ash(Vector3 q, Vector3 c) => c.Lerp(new Vector3(0.125f, 0.119f, 0.117f) * (0.45f + 1.1f * SpaceNoise.Cloud(q * 12, 5)), 0.60f);

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.016f, 0.015f, 0.018f), new Vector3(0.026f, 0.010f, 0.010f), 53, 0.8f); sky.Far = far; sky.StarsSeen = seen; sky.Stars = new StarsLook { Many = 9000, Bright = 0.8f };
        sky.Add(new SpacePlanet { At = new Vector3(-5000, -53000, -14000), Radius = 39500, Kind = PlanetKind.Dry, Seed = 61, Scale = 1.8f, Mountains = 0.9f, Craters = 0.1f, Clouds = 0, Air = Ink.Of("#6b5a56"), AirWide = 1.5f, Dusk = Ink.Of("#5a2a26"), Bright = 1.15f, Colours = [Ink.Of("#26201d"), Ink.Of("#57493e"), Ink.Of("#83725f"), Ink.Of("#a3937c"), Ink.Of("#c2b59e")], Marked = Cut, Embers = 0.55f });
    }

    static readonly BuiltLook Ruin = new() { Mix = 1, RustB = new(0.09f, 0.062f, 0.050f), Dust = new(0.27f, 0.26f, 0.25f), Dusty = 0.8f, Fill = 0.1f, Sun = 4.6f }; static readonly Func<ShaderMaterial> Walls = Ruin.Material, Ground = SpaceBuilt.Crust;

    static readonly SpaceCrust[] Slices =
    [
        new() { Seed = 1, Ground = 1, Length = 2700, Wide = 370, Bow = 90 }, new() { Seed = 2, Ground = 0, Length = 1500, Wide = 340, Bow = -40 }, new() { Seed = 3, Ground = 1, Length = 900, Wide = 330, Bow = 20 }, new() { Seed = 4, Ground = 2, Length = 2500, Wide = 350, Bow = -120 }, new() { Seed = 5, Ground = 0, Length = 760, Wide = 280, Bow = 30, Deep = 500 }, new() { Seed = 6, Ground = 1, Length = 620, Wide = 300, Bow = -20, Deep = 620 },
    ];
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(Slices.SelectMany(s => new Func<SpaceForm>[] { s.Form, () => SpaceBuilt.Form(s.Seed, s.Ruins) }).ToArray()));
    /// <summary>Which slice, east, north, heading. The upper half of the place is the lower one turned round.</summary>
    static readonly (int Which, float East, float North, float Heading)[] Ribs = [(0, 0, 0, 3), (1, -1850, 1150, 2), (1, 1850, -1150, 182), (2, -1800, -720, 356), (2, 1800, 720, 176), (3, -3700, -500, 5), (3, 3700, 500, 185), (4, -2750, 3350, 24), (4, 2750, -3350, 204), (5, 4900, 3000, 338), (5, -4900, -3000, 158)];

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; foreach (var (w, e, n, h) in Ribs) { yield return SpaceBuilt.Body(f[w * 2], Ground, e, n, h, 0, 0, 0, false); if (Slices[w].Ground != 2) yield return SpaceBuilt.Body(f[w * 2 + 1], Walls, e, n, h); }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        SpaceBuilt.Motes(root, seen, 6500, 6, new Vector3(0.27f, 0.255f, 0.245f), new Vector3(3, 26, 2), (-1300, 420), (2, 11), new Vector3(1.6f, 0.16f, 0.06f), 0.05f); // the ash falls upwards
        var f = Shapes.Value; var haze = new Vector3(0.010f, 0.0085f, 0.0090f); float P = seen.Wide ? WidePlaces : 1;
        foreach (var (w, e, n, deep, size, h, roll) in new[] { (3, -7200f, 4600f, 2600f, 1.5f, 50f, 20f), (0, 7000f, -5600f, 2200f, 1.4f, 230f, -26f), (1, 6200f, 5200f, 3400f, 1.9f, 320f, 34f), (4, -4700f, -4800f, 1700f, 1.4f, 110f, 14f), (3, -2600f, 5200f, 4700f, 2.2f, 75f, -30f), (4, 900f, -5200f, 2400f, 1.8f, 200f, 30f), (2, 3000f, 3900f, 1900f, 1.3f, 15f, -34f), (0, -9500f, -1500f, 5200f, 2.4f, 5f, 38f) })
            SpaceBuilt.Below(root, seen, f[w * 2], Ground(), haze, 0.5f, 500, 6500, SpaceBuilt.Under(e * P, n * P, deep, size, h, roll));
    }

    static readonly BodyLook Crumbs = new() { Dark = new(0.045f, 0.041f, 0.040f), Pale = new(0.16f, 0.145f, 0.135f), Dust = new(0.20f, 0.19f, 0.185f), Dusty = 0.7f, Edge = 0.35f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(90, 7), BodyStuff.Stone, StrewnLook.Strew(420, 77, r => { float a = (float)(r() * 6.2832), far = 9000 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -120 - 1500 * (float)(r() * r()), far * Mathf.Sin(a)), 6 + 60 * (float)(r() * r() * r() * r())); })) { Look = Crumbs, Drift = new Vector3(0.3f, 0, 0.4f) };
        yield return new StrewnLook(SpaceForms.Rock(91, 5), BodyStuff.Stone, StrewnLook.Strew(700, 78, r => { var (w, e, n, h) = Ribs[(int)(r() * Ribs.Length)]; float along = (float)(r() - 0.5) * Slices[w].Length, off = (Slices[w].Wide / 2 + 20 + 320 * (float)(r() * r())) * (r() < 0.75 ? -1 : 1), t = Mathf.DegToRad(h); return (new Vector3(e + along * Mathf.Sin(t) + off * Mathf.Cos(t), 130 * (float)(r() - 0.6), -(n + along * Mathf.Cos(t) - off * Mathf.Sin(t))), 1.5f + 12 * (float)(r() * r() * r())); })) { Look = Crumbs };
    }
}
