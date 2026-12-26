using System;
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
    public override string Words => "Dead ships make walls and doors. Hold a door.";
    public override Color ChartGas => new("#6f8794"); public override Color ChartSolid => new("#a5b3bb");

    public override SunLook Sun { get; } = new() { From = 305, Up = 21, Colour = new(0.86f, 0.95f, 1.0f), Strength = 1.35f, Above = new(0.058f, 0.084f, 0.110f), Below = new(0.046f, 0.064f, 0.082f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0038f, 0.0062f, 0.0088f), Middle = new(0.0150f, 0.0245f, 0.0335f), Bright = new(0.150f, 0.205f, 0.245f), Amount = 0.45f, Open = 0.93f, Banks = 0.85f, Shore = 0.17f, Seed = 21, Sunlight = 2.0f, Veils = 0.10f, VeilColour = new(0.012f, 0.020f, 0.030f) };

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.018f, 0.034f, 0.050f), new Vector3(0.022f, 0.017f, 0.015f), 17, 1.2f); sky.Far = far; sky.StarsSeen = seen;
        sky.Add(new SpacePlanet { Home = true, HomeBright = 0.42f, At = new Vector3(-24000, -62000, -30000), Radius = 31000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.9f, Mountains = 1, Craters = 0.8f, Clouds = 0, Air = Vector3.Zero, Bright = 2.4f, Colours = [Ink.Of("#141417"), Ink.Of("#2e2b2b"), Ink.Of("#56493f"), Ink.Of("#7f7264"), Ink.Of("#bdb5a6")], Dusk = Ink.Of("#3a3836"), NightLost = 1 });
        sky.Add(new SpaceMoon { At = new Vector3(-26000, -66000, 40000), Radius = 13000, Seed = 9, Bright = 1.6f, Craters = 1, Colours = [Ink.Of("#23241f"), Ink.Of("#6e6a58"), Ink.Of("#b7ae93")] });
        sky.Add(new SpaceShine { Way = new Vector3(0.45f, -1, 0.62f), Size = 0.5f, Colour = new(1.5f, 1.65f, 1.7f), Reach = 26, Glow = 0.45f, Beams = 0.35f }); // the other sun, small and cold, behind the dust
    }

    static readonly BuiltLook Old = new() { Mix = 0.86f, RustA = new(0.10f, 0.15f, 0.15f), RustB = new(0.190f, 0.074f, 0.030f), Dust = new(0.19f, 0.27f, 0.34f), Dusty = 0.55f }; static readonly System.Func<ShaderMaterial> Skin = Old.Material;
    static readonly Paint Grey = new(0.098f, 0.122f, 0.142f, 0.50f), Dark = new(0.050f, 0.062f, 0.074f, 0.42f), Ribs = new(0.110f, 0.100f, 0.090f, 0.80f), Pale = new(0.135f, 0.155f, 0.165f, 0.55f), Ochre = new(0.23f, 0.125f, 0.060f, 0.60f);

    /// <summary>The flagship: 2.7 km, broken in two. Both halves are the same hull.</summary>
    static SpaceHulk Flagship() => new()
    {
        Seed = 3, Shape = [new(0, 70, 46), new(220, 130, 86), new(560, 178, 118), new(575, 200, 132), new(1700, 218, 142), new(1715, 186, 130), new(2200, 200, 150), new(2215, 226, 162), new(2700, 212, 150)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.80f, Guns = 9, Ragged = 210, Frame = 50, Deck = 42,
        Blasts = [new(new(130, 90, -930), 150), new(new(-170, 40, -420), 190), new(new(60, 130, 420), 170), new(new(-190, 0, 900), 160)], Bare = [(930, 1230, 0.16f), (1480, 1720, 0.12f)], Alive = [new(new(-120, 30, -430), 230), new(new(70, 40, 380), 230)], Fires = [new(new(-150, 20, 900), 130)],
    };

    /// <summary>All shapes, worked out once for as long as the game runs.</summary>
    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(5, k => { var h = Flagship(); h.To = 1230; h.Build(k); }),
        () => SpaceBuilt.Form(6, k => { var h = Flagship(); h.From = 1480; h.Build(k); }),
        () => SpaceBuilt.Form(7, k => new SpaceHulk { Seed = 12, Frame = 50, Deck = 42, Shape = [new(0, 40, 36), new(160, 96, 80), new(420, 140, 110), new(1500, 150, 118), new(1512, 120, 100), new(1900, 150, 124), new(2100, 140, 116)], Ring = Keel, Skin = Grey with { Colour = Grey.Colour * 0.9f, Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.62f, Bare = [(380, 1120, 0.10f), (1240, 1400, 0.2f)], Blasts = [new(new(0, 80, 640), 130)], Guns = 5, Alive = [new(new(0, 0, 420), 200)], Fires = [new(new(0, 40, -560), 110)] }.Build(k)),
        () => SpaceBuilt.Form(8, k => new SpaceHulk { Seed = 8, Frame = 50, Deck = 42, Shape = [new(0, 84, 84), new(90, 150, 150), new(700, 160, 160), new(712, 134, 134), new(1000, 134, 134), new(1012, 158, 158), new(1700, 150, 150), new(1900, 96, 96)], Ring = Round, Skin = Pale, Second = Ochre, Bone = Ribs, Mark = Ochre, Sound = 0.66f, Bare = [(660, 1050, 0.12f), (1500, 1650, 0.3f)], Blasts = [new(new(90, 100, -500), 150), new(new(-110, 60, 420), 170)], Guns = 0, Towers = false, Alive = [new(new(30, 30, -470), 220)] }.Build(k)),
        () => SpaceBuilt.Form(9, k => new SpaceHulk { Seed = 31, Shape = [new(0, 50, 34), new(240, 130, 84), new(620, 168, 110), new(900, 170, 112)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.72f, To = 690, Bare = [(480, 700, 0.12f)], Guns = 3, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(10, k => new SpaceHulk { Seed = 44, Shape = [new(0, 170, 120), new(500, 186, 130), new(512, 210, 150), new(900, 196, 140)], Skin = Dark with { Colour = Dark.Colour * 1.4f }, Second = Grey, Bone = Ribs, Sound = 0.72f, From = 300, Bare = [(300, 460, 0.1f)], Guns = 1, Towers = false, Alive = [new(new(0, 0, -60), 170)] }.Build(k)),
        () => SpaceBuilt.Form(11, k => new SpaceHulk { Seed = 57, Shape = [new(0, 120, 120), new(700, 130, 130)], Ring = Round, Skin = Pale with { Rust = 0.6f }, Second = Ochre, Bone = Ribs, Sound = 0.42f, From = 90, To = 600, Guns = 0, Towers = false, Engines = false }.Build(k)),
        () => SpaceBuilt.Form(12, k => new SpaceHulk { Seed = 68, Shape = [new(0, 190, 60), new(620, 210, 64)], Skin = Grey with { Rust = 0.7f }, Second = Dark, Bone = Ribs, Sound = 0.52f, From = 40, To = 580, Ragged = 220, Guns = 2, Towers = false, Engines = false }.Build(k))));

    const float Great = 1.28f; // the great wrecks are larger than any ship that still flies
    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; SpaceBody Put(int which, float east, float north, float heading, float lift, float roll, float tip, string kind = "medium", float size = 1.45f) => SpaceBuilt.Body(f[which], Skin, east, north, heading, lift, roll, tip, true, kind, size);
        yield return Put(0, 122, 60, 74, -30, 9, 2, "large", Great); yield return Put(1, -122, -60, 81, -40, -13, -3, "large", Great);
        yield return Put(2, -4150, 1350, 24, -20, 74, 0, "large", Great); yield return Put(3, 4150, -1350, 202, -24, 20, 1, "large", Great);
        yield return Put(4, 1000, 2950, 118, -12, -24, 5); yield return Put(5, -1000, -2950, 300, -16, 18, -4);
        yield return Put(5, 4500, 2050, 160, -20, 31, 3); yield return Put(4, -4500, -2050, 342, -14, 40, -3);
        yield return Put(6, -1900, 4300, 60, -10, 12, 6); yield return Put(6, 1900, -4300, 236, -8, 130, -4);
        yield return Put(7, 6050, 100, 14, -6, 28, 0); yield return Put(7, -6050, -100, 196, -10, -22, 2);
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        root.AddChild(new SpaceShafts(seen, new Vector3(0.125f, 0.172f, 0.205f), 0.30f, 130, 1f, 1500, 0.07f, 1)); SpaceGlow.Lamps(root, seen, Bodies().SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.4f);
        SpaceBuilt.Motes(root, seen, 2600, 5, new Vector3(0.26f, 0.31f, 0.35f), new Vector3(4, 5, 2), (-700, 240), (1.5f, 7));
        // the rest of both fleets, farther and farther down, until the dark takes them
        var f = Few.Value; var haze = new Vector3(0.0040f, 0.0066f, 0.0095f); float P = seen.Wide ? WidePlaces : 1;
        var g = Giant.Value; void Lie(int half, Transform3D at) => SpaceBuilt.Ground(root, seen, g[half], Ancient.Material(), new Vector3(0.0066f, 0.0102f, 0.0136f), 0.50f, 2500, 12500, new Vector4(0.023f, 0.033f, 0.041f, 0.60f), Giants, at);
        Lie(0, SpaceBuilt.Under(3700 * P, 1900 * P, 4600, Giants, 52, 24, -7)); Lie(1, SpaceBuilt.Under(2900 * P, 300 * P, 6600, Giants, 40, 2, 9));
        foreach (var many in Lost.GroupBy(l => l.Which)) SpaceBuilt.Below(root, seen, f[many.Key], Old.Material(), haze, 0.58f, 500, 8500, many.Select(l => SpaceBuilt.Under(l.East * P, l.North * P, l.Deep, l.Size, l.Heading, l.Roll, l.Tip)).ToArray());
    }

    /// <summary>The giant under them all: a hull of a kind nobody builds any more, 16 km long, broken in two long before this battle. Its small self is 2.7 km; <see cref="Giants"/> is how much larger it lies there.</summary>
    static readonly System.Lazy<SpaceForm[]> Giant = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(35, k => { var h = Hull(); h.To = 1420; h.Build(k); Camp(k, h, 110, 134, 960, 90); Camp(k, h, 100, 107, 560, 55); }),
        () => SpaceBuilt.Form(36, k => { var h = Hull(); h.From = 1500; h.Build(k); Camp(k, h, -120, 149, 2060, 80); })));
    /// <summary>Somebody lives in it: a few dozen lit windows on its back, crowded in the middle and thin at the edge.</summary>
    static void Camp(SpaceKit k, SpaceHulk hull, float x, float roof, float z, float wide)
    {
        for (int i = 0; i < 160; i++)
        {
            float a = k.R(0, Mathf.Tau), far = wide * k.R() * k.R(), s = k.R(0.8f, 1.9f); var at = new Vector3(x + far * MathF.Sin(a), roof + k.R(0, 4), z - 1350 + far * MathF.Cos(a) * 1.7f); if (hull.Whole(at) < 0.2f) continue; // not over a hole
            k.Part(); k.Block(at, new Vector3(s, s * 0.8f, s), new Paint(new Color(1f, 0.78f, 0.46f), 0, 0, k.R(0.2f, 0.9f), 0));
        }
    }
    static SpaceHulk Hull() => new()
    {
        Seed = 91, Shape = [new(0, 60, 40), new(180, 150, 70), new(700, 235, 110), new(712, 262, 128), new(1500, 290, 140), new(1512, 240, 120), new(1900, 250, 128), new(1912, 300, 150), new(2700, 270, 140)], Skin = new(0.120f, 0.140f, 0.152f, 0.45f), Second = new(0.070f, 0.084f, 0.096f, 0.40f), Bone = new(0.100f, 0.104f, 0.104f, 0.55f), Sound = 0.72f, Guns = 0, Towers = true, Ragged = 260, Burnt = 0.8f, Frame = 60, Deck = 72,
        Blasts = [new(new(-150, 90, -700), 210), new(new(160, 60, -140), 170), new(new(90, 110, 700), 240)], Bare = [(1050, 1420, 0.12f), (1500, 1760, 0.14f), (260, 420, 0.2f), (2250, 2420, 0.22f)],
    };
    const float Giants = 6; static readonly BuiltLook Ancient = Old with { Mix = 0.45f, RustA = new(0.075f, 0.105f, 0.115f), RustB = new(0.120f, 0.075f, 0.050f), Sun = 2.3f };

    /// <summary>The same kinds of hulls with few, large plates: nobody comes near them. The first five for those one still sees well, then five for the deep.</summary>
    static readonly System.Lazy<SpaceForm[]> Few = new(() => SpaceBuilt.Forms([.. Rough(100, 130, 2), .. Rough(190, 320, 0)]));
    static IEnumerable<System.Func<SpaceForm>> Rough(float frame, float deck, int guns)
    {
        SpaceHulk Coarse(SpaceHulk h) { h.Frame = frame; h.Deck = deck; h.Guns = guns; h.Towers = guns > 0; return h; } System.Func<SpaceForm> One(int seed, System.Func<SpaceHulk> hull) => () => SpaceBuilt.Form(seed, k => Coarse(hull()).Build(k));
        yield return One(25, () => { var h = Flagship(); h.To = 1350; return h; }); yield return One(26, () => { var h = Flagship(); h.Seed = 5; h.From = 1300; h.Sound = 0.6f; return h; });
        yield return One(27, () => new SpaceHulk { Seed = 82, Shape = [new(0, 40, 36), new(160, 96, 80), new(420, 140, 110), new(1500, 150, 118), new(1900, 150, 124), new(2100, 140, 116)], Ring = Keel, Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.55f, Bare = [(300, 900, 0.1f)] });
        yield return One(28, () => new SpaceHulk { Seed = 83, Shape = [new(0, 84, 84), new(90, 150, 150), new(700, 160, 160), new(1700, 150, 150), new(1900, 96, 96)], Ring = Round, Skin = Pale, Second = Ochre, Bone = Ribs, Sound = 0.58f, Bare = [(900, 1300, 0.1f)] });
        yield return One(29, () => new SpaceHulk { Seed = 84, Shape = [new(0, 50, 34), new(240, 130, 84), new(900, 170, 112)], Skin = Grey, Second = Dark, Bone = Ribs, Sound = 0.6f, To = 720, Engines = false });
    }
    /// <summary>Which shape, east, north, how deep, how large, heading, roll, tip: a few near ones, then the whole fleet, all drifting the way the battle went.</summary>
    static readonly (int Which, float East, float North, float Deep, float Size, float Heading, float Roll, float Tip)[] Lost = Fleet();
    static (int, float, float, float, float, float, float, float)[] Fleet()
    {
        var all = new List<(int, float, float, float, float, float, float, float)> { (4, -5200, 4300, 900, 0.9f, 35, 60, 10), (3, 2500, 900, 1300, 1.0f, 100, 160, -12), (2, -2100, -900, 1700, 1.0f, 250, 25, 14), (4, 5600, 4400, 1300, 1.3f, 80, 70, 8), (0, 300, -4700, 2300, 1.1f, 150, 10, -20), (1, -5600, -4700, 1900, 1.0f, 310, 35, 9) }; var r = SpaceLook.Rng(43); float R() => (float)r();
        for (int i = 0; i < 34; i++) { float t = i / 33f, deep = 2600 + 11500 * MathF.Pow(t, 1.3f), wide = 6500 + deep * 1.1f; float a = i * 2.39996f, far = wide * MathF.Sqrt((i % 13 + 0.5f) / 13); all.Add(((i * 7 + 2) % 5 + 5, far * MathF.Cos(a), far * MathF.Sin(a), deep, 0.9f + 1.0f * R() * R() + t * 0.5f, 60 + 70 * (R() - 0.5f) + (R() < 0.25f ? 180 * R() : 0), 360 * R(), 40 * (R() - 0.5f))); }
        return all.ToArray();
    }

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
