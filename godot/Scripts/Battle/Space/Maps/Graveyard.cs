using System.Collections.Generic;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceHulk;
using Paint = PraedraViewer.Battle.Space.SpaceKit.Paint;

namespace PraedraViewer.Battle.Space;

/// <summary>An old battle that nobody cleaned up: three great wrecks and eight pieces of others stand like walls at angles and make rooms with doors; the door in the middle is where the largest of them broke in two.</summary>
public sealed class Graveyard : SpaceMap
{
    public override string Id => "graveyard";
    public override string Title => "The Graveyard";
    public override string Words => "Dead ships stand like walls and make rooms. Hold a door, or go round and take them from behind.";

    public override SunLook Sun { get; } = new() { From = 305, Up = 21, Colour = new(0.86f, 0.95f, 1.0f), Strength = 1.35f, Above = new(0.058f, 0.084f, 0.110f), Below = new(0.046f, 0.064f, 0.082f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0038f, 0.0062f, 0.0088f), Middle = new(0.0150f, 0.0245f, 0.0335f), Bright = new(0.150f, 0.205f, 0.245f), Amount = 0.60f, Open = 0.74f, Banks = 0.85f, Shore = 0.17f, Seed = 21, Sunlight = 2.0f, Veils = 0.45f, VeilColour = new(0.014f, 0.024f, 0.034f) };

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.018f, 0.034f, 0.050f), new Vector3(0.050f, 0.026f, 0.015f), 17, 1.2f); sky.Far = far; sky.StarsSeen = seen;
        sky.Add(new SpacePlanet { At = new Vector3(-24000, -62000, -30000), Radius = 31000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.9f, Mountains = 1, Craters = 0.8f, Clouds = 0, Air = Vector3.Zero, Bright = 0.8f, Colours = [Ink.Of("#1a1210"), Ink.Of("#42281d"), Ink.Of("#74452e"), Ink.Of("#96694a"), Ink.Of("#bba488")], Dusk = Ink.Of("#4a2f24") });
        sky.Add(new SpaceMoon { At = new Vector3(-46000, -64000, 36000), Radius = 11000, Seed = 9, Bright = 1.3f, Craters = 1, Colours = [Ink.Of("#23241f"), Ink.Of("#6e6a58"), Ink.Of("#b7ae93")] });
        sky.Add(new SpaceShine { Way = new Vector3(0.45f, -1, 0.62f), Size = 0.5f, Colour = new(1.5f, 1.65f, 1.7f), Reach = 26, Glow = 0.35f, Beams = 0.35f }); // the other sun, small and cold, behind the dust
    }

    static readonly BuiltLook Old = new() { Mix = 0.86f, RustA = new(0.10f, 0.15f, 0.15f), RustB = new(0.155f, 0.066f, 0.030f), Dust = new(0.40f, 0.49f, 0.56f), Dusty = 0.80f }; static readonly System.Func<ShaderMaterial> Skin = Old.Material;
    static readonly Paint Grey = new(0.098f, 0.122f, 0.142f, 0.50f), Dark = new(0.050f, 0.062f, 0.074f, 0.42f), Ribs = new(0.110f, 0.100f, 0.090f, 0.80f), Pale = new(0.24f, 0.265f, 0.275f, 0.42f), Ochre = new(0.23f, 0.125f, 0.060f, 0.60f);

    /// <summary>The flagship: 2.7 km, broken in two. Both halves are the same hull.</summary>
    static SpaceHulk Flagship() => new()
    {
        Seed = 3, Shape = [new(0, 70, 46), new(220, 130, 86), new(560, 178, 118), new(575, 200, 132), new(1700, 218, 142), new(1715, 186, 130), new(2200, 200, 150), new(2215, 226, 162), new(2700, 212, 150)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.80f, Guns = 9, Ragged = 210,
        Blasts = [new(new(130, 90, -930), 150), new(new(-170, 40, -420), 190), new(new(60, 130, 420), 170), new(new(-190, 0, 900), 160)], Bare = [(930, 1230, 0.16f), (1480, 1720, 0.12f)], Alive = [new(new(-120, 30, -430), 230), new(new(70, 40, 380), 230)], Fires = [new(new(-150, 20, 900), 130)],
    };

    /// <summary>All shapes, worked out once for as long as the game runs.</summary>
    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(5, k => { var h = Flagship(); h.To = 1230; h.Build(k); }),
        () => SpaceBuilt.Form(6, k => { var h = Flagship(); h.From = 1480; h.Build(k); }),
        () => SpaceBuilt.Form(7, k => new SpaceHulk { Seed = 12, Shape = [new(0, 40, 36), new(160, 96, 80), new(420, 140, 110), new(1500, 150, 118), new(1512, 120, 100), new(1900, 150, 124), new(2100, 140, 116)], Ring = Keel, Skin = Grey with { Colour = Grey.Colour * 0.9f, Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.62f, Bare = [(380, 1120, 0.10f), (1240, 1400, 0.2f)], Blasts = [new(new(0, 80, 640), 130)], Guns = 5, Alive = [new(new(0, 0, 420), 200)], Fires = [new(new(0, 40, -560), 110)] }.Build(k)),
        () => SpaceBuilt.Form(8, k => new SpaceHulk { Seed = 8, Shape = [new(0, 84, 84), new(90, 150, 150), new(700, 160, 160), new(712, 134, 134), new(1000, 134, 134), new(1012, 158, 158), new(1700, 150, 150), new(1900, 96, 96)], Ring = Round, Skin = Pale, Second = Ochre, Bone = Ribs, Mark = Ochre, Sound = 0.66f, Bare = [(660, 1050, 0.12f), (1500, 1650, 0.3f)], Blasts = [new(new(90, 100, -500), 150), new(new(-110, 60, 420), 170)], Guns = 0, Towers = false, Alive = [new(new(30, 30, -470), 220)] }.Build(k)),
        () => SpaceBuilt.Form(9, k => new SpaceHulk { Seed = 31, Shape = [new(0, 50, 34), new(240, 130, 84), new(620, 168, 110), new(900, 170, 112)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.72f, To = 690, Bare = [(480, 700, 0.12f)], Guns = 3, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(10, k => new SpaceHulk { Seed = 44, Shape = [new(0, 170, 120), new(500, 186, 130), new(512, 210, 150), new(900, 196, 140)], Skin = Dark with { Colour = Dark.Colour * 1.4f }, Second = Grey, Bone = Ribs, Sound = 0.72f, From = 300, Bare = [(300, 460, 0.1f)], Guns = 1, Towers = false, Alive = [new(new(0, 0, -60), 170)] }.Build(k)),
        () => SpaceBuilt.Form(11, k => new SpaceHulk { Seed = 57, Shape = [new(0, 120, 120), new(700, 130, 130)], Ring = Round, Skin = Pale with { Rust = 0.6f }, Second = Ochre, Bone = Ribs, Sound = 0.42f, From = 90, To = 600, Guns = 0, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(12, k => new SpaceHulk { Seed = 68, Shape = [new(0, 190, 60), new(620, 210, 64)], Skin = Grey with { Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.52f, From = 40, To = 580, Ragged = 220, Guns = 2, Towers = false, Engines = false }.Build(k))));

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; SpaceBody Put(int which, float east, float north, float heading, float lift, float roll, float tip, string kind = "medium") => SpaceBuilt.Body(f[which], Skin, east, north, heading, lift, roll, tip, true, kind);
        yield return Put(0, 98, 24, 76, -26, 9, 2, "large"); yield return Put(1, -98, -24, 80, -34, -13, -3, "large");
        yield return Put(2, -3350, 1500, 22, -20, 74, 0, "large"); yield return Put(3, 3350, -1500, 200, -24, 20, 1, "large");
        yield return Put(4, 1000, 2950, 118, -12, -24, 5); yield return Put(5, -1000, -2950, 300, -16, 18, -4);
        yield return Put(5, 4500, 2050, 160, -20, 31, 3); yield return Put(4, -4500, -2050, 342, -14, 40, -3);
        yield return Put(6, -1900, 4300, 60, -10, 12, 6); yield return Put(6, 1900, -4300, 236, -8, 130, -4);
        yield return Put(7, 6050, 100, 14, -6, 28, 0); yield return Put(7, -6050, -100, 196, -10, -22, 2);
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        root.AddChild(new SpaceShafts(seen, new Vector3(0.050f, 0.072f, 0.092f), 0.55f)); SpaceGlow.Lamps(root, seen, Bodies().SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.4f);
        SpaceBuilt.Motes(root, seen, 2600, 5, new Vector3(0.26f, 0.31f, 0.35f), new Vector3(4, 5, 2), (-700, 240), (1.5f, 7));
        // the rest of both fleets, farther and farther down in the haze
        var f = Shapes.Value; var haze = new Vector3(0.0085f, 0.0135f, 0.0185f); float P = seen.Wide ? WidePlaces : 1;
        foreach (var (w, e, n, deep, size, h, roll, tip) in Lost) SpaceBuilt.Below(root, seen, f[w], Old.Material(), haze, 0.5f, 300, 6800, SpaceBuilt.Under(e * P, n * P, deep, size, h, roll, tip));
    }
    /// <summary>Which shape, east, north, how deep, how large, heading, roll, tip.</summary>
    static readonly (int, float, float, float, float, float, float, float)[] Lost =
    [
        (6, -5200, 4300, 900, 1.3f, 35, 60, 10), (7, 2700, 900, 1100, 1.1f, 100, 160, -12), (4, -2000, -900, 1500, 1.2f, 250, 25, 14), (5, 5600, 4400, 1300, 1.4f, 80, 70, 8), (6, 300, -4700, 1000, 1.2f, 150, 10, -20), (7, -5400, -4700, 1800, 1.5f, 310, 35, 9),
        (4, 3300, 5200, 2300, 1.7f, 205, 110, -9), (5, -7300, 1500, 2600, 1.6f, 15, 40, 12), (6, 7200, -3600, 2200, 1.6f, 65, 80, 0), (3, -1300, 2300, 3400, 1.6f, 290, 60, 6), (2, 5200, -300, 4200, 1.8f, 130, 30, -7), (7, 1500, -7300, 2900, 1.9f, 20, 140, 10), (4, -8300, -2500, 3900, 2.1f, 95, 15, -6),
    ];

    static readonly BodyLook Bits = new() { Dark = new(0.030f, 0.036f, 0.042f), Pale = new(0.15f, 0.17f, 0.18f), Dust = new(0.30f, 0.37f, 0.42f), Dusty = 0.4f, Edge = 0.9f, Bump = 0.6f, Shine = 0.5f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        for (int i = 0; i < 4; i++)
        {
            yield return new StrewnLook(SpaceBuilt.Scrap(i, 70 + i), BodyStuff.Metal, StrewnLook.Strew(150, 500 + i, r => { float a = (float)(r() * 6.2832), far = 9500 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -130 - 900 * (float)(r() * r()), far * Mathf.Sin(a)), (12 + 60 * (float)(r() * r() * r())) / 100); })) { Look = Bits, Drift = new Vector3(0.6f, 0, 0.3f) };
            yield return new StrewnLook(SpaceBuilt.Scrap(i, 80 + i), BodyStuff.Metal, StrewnLook.Strew(170, 600 + i, r => { var b = Near[(int)(r() * Near.Length)]; float a = (float)(r() * 6.2832), far = 200 + 700 * (float)(r() * r()); return (new Vector3(b.X + far * Mathf.Cos(a), 60 * (float)(r() - 0.6), b.Y + far * Mathf.Sin(a)), (3 + 14 * (float)(r() * r())) / 100); })) { Look = Bits };
        }
    }
    static readonly Vector2[] Near = [new(700, -180), new(-700, 180), new(-3350, -1500), new(3350, 1500), new(1000, -2950), new(-1000, 2950), new(4500, -2050), new(-4500, 2050)]; // the wrecks' places, x and z
}
