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

    public override SunLook Sun { get; } = new() { From = 62, Up = 23, Colour = new(1.0f, 0.94f, 0.88f), Strength = 0.98f, Above = new(0.070f, 0.074f, 0.084f), Below = new(0.088f, 0.050f, 0.044f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0065f, 0.0060f, 0.0068f), Middle = new(0.0230f, 0.0212f, 0.0218f), Bright = new(0.105f, 0.098f, 0.095f), Amount = 0.8f, Open = 0.55f, Banks = 0.75f, Shore = 0.16f, Seed = 47, Veils = 0.6f, VeilColour = new(0.020f, 0.013f, 0.014f) };

    static readonly Vector3 Across = new Vector3(0.82f, 0.30f, -0.48f).Normalized(); // the machines went round the planet at right angles to this
    /// <summary>What the machines have left: seven cuts side by side, half round the globe, with steps down to a floor that still glows.</summary>
    static (Vector3, float) Cut(Vector3 q, Vector3 c, float high)
    {
        float wob = (SpaceNoise.Cloud(q * 9, 4) - 0.5f), s = q.Dot(Across) + 0.010f * wob, l = (s + 0.62f) / 0.155f, f = l - MathF.Floor(l); int id = (int)MathF.Floor(l); if (id is < 0 or > 7) return (Ash(q, c), high);
        var along = Across.Cross(Vector3.Up).Normalized(); var third = along.Cross(Across); float a = MathF.Atan2(q.Dot(third), q.Dot(along)), from = -2.5f + 1.1f * SpaceLook.Hash(id, 3, 5), to = 1.0f + 1.5f * SpaceLook.Hash(id, 4, 5), end = Math.Min(a - from, to - a) * 6;
        float half = 0.36f * Math.Clamp(end, 0, 1) * (0.8f + 0.3f * SpaceLook.Hash(id, 6, 5)), d = (half - MathF.Abs(f - 0.5f)) / 0.36f; if (d <= 0) return (Ash(q, c) * (1 - 0.35f * SpaceNoise.Step(-0.25f, 0, d)), high + 0.10f * SpaceNoise.Step(-0.3f, 0, d));
        int step = (int)(d * 4); float edge = d * 4 - step, glow = SpaceNoise.Step(0.52f, 0.74f, SpaceNoise.Ridge(q * 13, 4)) * SpaceNoise.Step(0.62f, 0.95f, d); var rock = new Vector3(0.050f, 0.042f, 0.042f) * (1.5f - 0.35f * step + 0.5f * wob) * (0.6f + 0.4f * SpaceNoise.Step(0, 0.2f, edge));
        return (rock.Lerp(new Vector3(0.62f, 0.055f, 0.030f), glow * 0.85f), high - 0.55f * (step + SpaceNoise.Step(0, 0.25f, edge)) / 4 - 0.1f);
    }
    static Vector3 Ash(Vector3 q, Vector3 c) => c.Lerp(new Vector3(0.150f, 0.142f, 0.138f) * (0.6f + 0.8f * SpaceNoise.Cloud(q * 12, 4)), 0.62f);

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.016f, 0.015f, 0.018f), new Vector3(0.026f, 0.010f, 0.010f), 53, 0.8f); sky.Far = far; sky.StarsSeen = seen; sky.Stars = new StarsLook { Many = 9000, Bright = 0.8f };
        sky.Add(new SpacePlanet { At = new Vector3(-12000, -64000, -34000), Radius = 38000, Kind = PlanetKind.Dry, Seed = 61, Scale = 1.4f, Mountains = 0.7f, Craters = 0.1f, Clouds = 0, Air = Ink.Of("#6b5a56"), AirWide = 1.5f, Dusk = Ink.Of("#5a2a26"), Bright = 0.9f, Colours = [Ink.Of("#26201d"), Ink.Of("#57493e"), Ink.Of("#83725f"), Ink.Of("#a3937c"), Ink.Of("#c2b59e")], Marked = Cut, Embers = 1.1f });
    }

    static readonly BuiltLook Ruin = new() { Mix = 1, RustB = new(0.09f, 0.062f, 0.050f), Dust = new(0.27f, 0.26f, 0.25f), Dusty = 0.8f, Fill = 0.1f, Sun = 4.6f }; static readonly Func<ShaderMaterial> Walls = Ruin.Material, Ground = SpaceBuilt.Crust;

    static readonly SpaceCrust[] Slices =
    [
        new() { Seed = 1, Ground = 1, Length = 2700, Wide = 370, Bow = 90 }, new() { Seed = 2, Ground = 0, Length = 1500, Wide = 340, Bow = -40 }, new() { Seed = 3, Ground = 1, Length = 900, Wide = 330, Bow = 20 }, new() { Seed = 4, Ground = 2, Length = 2500, Wide = 350, Bow = -120 }, new() { Seed = 5, Ground = 0, Length = 760, Wide = 280, Bow = 10, Deep = 500 },
    ];
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(Slices.SelectMany(s => new Func<SpaceForm>[] { s.Form, () => SpaceBuilt.Form(s.Seed, s.Ruins) }).ToArray()));
    /// <summary>Which slice, east, north, heading. The upper half of the place is the lower one turned round.</summary>
    static readonly (int Which, float East, float North, float Heading)[] Ribs = [(0, 0, 0, 3), (1, -1850, 1150, 2), (1, 1850, -1150, 182), (2, -1800, -720, 356), (2, 1800, 720, 176), (3, -3700, -500, 5), (3, 3700, 500, 185)];

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; foreach (var (w, e, n, h) in Ribs) { yield return SpaceBuilt.Body(f[w * 2], Ground, e, n, h, 0, 0, 0, false); if (Slices[w].Ground != 2) yield return SpaceBuilt.Body(f[w * 2 + 1], Walls, e, n, h); }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var f = Shapes.Value; var haze = new Vector3(0.010f, 0.0085f, 0.0090f); float P = seen.Wide ? WidePlaces : 1;
        foreach (var (w, e, n, deep, size, h, roll) in new[] { (3, -6500f, 5200f, 1500f, 1.3f, 50f, 20f), (0, 6300f, -4800f, 1900f, 1.5f, 230f, -26f), (1, 5200f, 5600f, 2600f, 1.8f, 320f, 34f), (4, -5600f, -4200f, 1300f, 1.4f, 110f, 14f), (3, -900f, 3900f, 3600f, 2.0f, 95f, -38f), (4, 1500f, -3700f, 1500f, 1.6f, 200f, 30f), (2, 2800f, 3400f, 2200f, 1.5f, 15f, -44f), (0, -9000f, 500f, 4200f, 2.2f, 5f, 48f) })
            SpaceBuilt.Below(root, seen, f[w * 2], Ground(), haze, 500, 6500, SpaceBuilt.Under(e * P, n * P, deep, size, h, roll));
    }

    static readonly BodyLook Crumbs = new() { Dark = new(0.045f, 0.041f, 0.040f), Pale = new(0.16f, 0.145f, 0.135f), Dust = new(0.20f, 0.19f, 0.185f), Dusty = 0.7f, Edge = 0.35f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(90, 14), BodyStuff.Stone, StrewnLook.Strew(420, 77, r => { float a = (float)(r() * 6.2832), far = 9000 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -120 - 1500 * (float)(r() * r()), far * Mathf.Sin(a)), 6 + 60 * (float)(r() * r() * r() * r())); })) { Look = Crumbs, Drift = new Vector3(0.3f, 0, 0.4f) };
        yield return new StrewnLook(SpaceForms.Rock(91, 10), BodyStuff.Stone, StrewnLook.Strew(700, 78, r => { var (w, e, n, h) = Ribs[(int)(r() * Ribs.Length)]; float along = (float)(r() - 0.5) * Slices[w].Length, off = (Slices[w].Wide / 2 + 20 + 320 * (float)(r() * r())) * (r() < 0.75 ? -1 : 1), t = Mathf.DegToRad(h); return (new Vector3(e + along * Mathf.Sin(t) + off * Mathf.Cos(t), 130 * (float)(r() - 0.6), -(n + along * Mathf.Cos(t) - off * Mathf.Sin(t))), 1.5f + 12 * (float)(r() * r() * r())); })) { Look = Crumbs };
    }
}
