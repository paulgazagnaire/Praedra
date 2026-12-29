using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceHulk;
using Paint = PraedraViewer.Battle.Space.SpaceKit.Paint;

namespace PraedraViewer.Battle.Space;

/// <summary>An old battle that nobody cleaned up: three great wrecks and eight pieces of others stand like walls at angles and make rooms with doors; the door in the middle is where the largest of them broke in two. Each says how it died: rammed, burnt out, shot through, burst; and one is being taken apart. Paint and missing plates tell it: how whole a hull is (Sound, Bare, Blasts) makes the outline that the rules know, and stays.</summary>
public sealed class Graveyard : SpaceMap
{
    public override string Id => "graveyard";
    public override string Title => "The Graveyard";
    public override string Words => "Dead ships make walls and doors. Hold a door.";
    public override Color ChartGas => new("#6f8794"); public override Color ChartSolid => new("#a5b3bb");

    public override float Quieter => 0.62f; public override float DeadSteel => 1; // two strangers looked for the ships here and gave 2 of 10: once those have their names, whatever is dead goes cold, dull and dark
    public override SunLook Sun { get; } = new() { From = 284, Up = 12, Colour = new(0.84f, 0.94f, 1.0f), Strength = 1.40f, Above = new(0.072f, 0.105f, 0.138f), Below = new(0.058f, 0.080f, 0.102f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0038f, 0.0062f, 0.0088f), Middle = new(0.0150f, 0.0245f, 0.0335f), Bright = new(0.150f, 0.205f, 0.245f), Amount = 0.45f, Open = 0.93f, Banks = 0.85f, Shore = 0.17f, Seed = 21, Sunlight = 2.0f, Veils = 0.10f, VeilColour = new(0.012f, 0.020f, 0.030f) };

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.018f, 0.034f, 0.050f), new Vector3(0.022f, 0.017f, 0.015f), 17, 1.2f); sky.Far = far; sky.StarsSeen = seen;
        sky.Add(new SpacePlanet { Home = true, HomeBright = 0.42f, At = new Vector3(-24000, -62000, -30000), Radius = 31000, Kind = PlanetKind.Dry, Seed = 23, Scale = 1.9f, Mountains = 1, Craters = 0.8f, Clouds = 0, Air = Vector3.Zero, Bright = 2.4f, Colours = [Ink.Of("#141417"), Ink.Of("#2e2b2b"), Ink.Of("#56493f"), Ink.Of("#7f7264"), Ink.Of("#bdb5a6")], Dusk = Ink.Of("#3a3836"), NightLost = 1 });
        sky.Add(new SpaceMoon { At = new Vector3(-26000, -66000, 40000), Radius = 13000, Seed = 9, Bright = 1.6f, Craters = 1, Colours = [Ink.Of("#23241f"), Ink.Of("#6e6a58"), Ink.Of("#b7ae93")] });
        sky.Add(new SpaceShine { Way = new Vector3(0.45f, -1, 0.62f), Size = 0.5f, Colour = new(1.5f, 1.65f, 1.7f), Reach = 26, Glow = 0.45f, Beams = 0.35f }); // the other sun, small and cold, behind the dust
    }

    static readonly BuiltLook Old = new() { Mix = 0.86f, RustA = new(0.10f, 0.15f, 0.15f), RustB = new(0.190f, 0.074f, 0.030f), Dust = new(0.19f, 0.27f, 0.34f), Dusty = 0.55f, Moon = new(0.20f, 0.25f, 0.30f), MoonAt = new(-26000, -66000, 40000) }; static readonly System.Func<ShaderMaterial> Skin = Old.Material;
    static readonly Paint Grey = new(0.080f, 0.102f, 0.124f, 0.10f), Dark = new(0.042f, 0.053f, 0.066f, 0.10f), Ribs = new(0.110f, 0.100f, 0.090f, 0.50f), Pale = new(0.105f, 0.098f, 0.076f, 0.10f), Ochre = new(0.215f, 0.072f, 0.016f, 0.10f), Bone = new(0.092f, 0.066f, 0.034f, 0.10f), Sand = new(0.062f, 0.041f, 0.019f, 0.10f), Primer = new(0.165f, 0.150f, 0.040f, 0.15f);

    // Every dead ship says how it died. The Hand's are cold grey, the others' bone and ochre; so one sees at once whose it was.
    /// <summary>Steel that has burnt: soot in the middle of the fire, round it red scale, then the thin colours of hot steel, then the paint that is left.</summary>
    static Paint Burnt(Paint p, float heat, float dice)
    {
        heat += 0.20f * (dice - 0.5f); if (heat < 0.10f) return p; Color Mix(Color a, Color b, float t) => a.Lerp(b, Math.Clamp(t, 0, 1)); Color straw = new(0.090f, 0.070f, 0.044f), violet = new(0.058f, 0.050f, 0.074f), scale = new(0.088f, 0.036f, 0.020f), soot = new(0.016f, 0.015f, 0.016f);
        var c = heat < 0.26f ? Mix(p.Colour, straw, (heat - 0.10f) / 0.12f) : heat < 0.40f ? Mix(straw, violet, (heat - 0.26f) / 0.08f) : heat < 0.72f ? Mix(violet, scale, (heat - 0.40f) / 0.08f) : Mix(scale, soot, (heat - 0.72f) / 0.14f); return p with { Colour = c, Rust = heat > 0.4f ? 0.05f : p.Rust, Burnt = heat > 0.72f ? 0.75f : p.Burnt * 0.3f };
    }
    /// <summary>How hot it got beside its holes: soot at the rim, nothing left of it one hole further out.</summary>
    static float Beside(Vector3 p, params Blast[] holes) { float heat = 0; foreach (var b in holes) heat = Math.Max(heat, 0.95f - 1.35f * (p.DistanceTo(b.At) / b.R - 1.05f)); return heat; }
    static float Dice(Vector3 p, float wide, int seed) => SpaceHulk.Noise(p / wide + Vector3.One * (seed * 7.7f));

    static readonly Blast[] FlagHoles = [new(new(130, 90, -930), 150), new(new(-170, 40, -420), 190), new(new(60, 130, 420), 170), new(new(-190, 0, 900), 160)];
    /// <summary>The flagship: 2.7 km, broken in two. Both halves are the same hull.</summary>
    static SpaceHulk Flagship() => new()
    {
        Seed = 3, Shape = [new(0, 70, 46), new(220, 130, 86), new(560, 178, 118), new(575, 200, 132), new(1700, 218, 142), new(1715, 186, 130), new(2200, 200, 150), new(2215, 226, 162), new(2700, 212, 150)], Skin = Grey, Second = Dark, Bone = Ribs, Mark = Dark, Sound = 0.80f, Burnt = 0.2f, Guns = 9, Ragged = 210, Frame = 50, Deck = 42,
        Blasts = FlagHoles, Bare = [(930, 1230, 0.16f), (1480, 1720, 0.12f)], Alive = [new(new(-120, 30, -430), 230), new(new(70, 40, 380), 230)], Fires = [new(new(-150, 20, 900), 130)],
        // a pale band behind the bow, and black where it tore
        Tale = (at, whole, p) => { float z = at.Z + 1350; if (z is > 640 and < 720 || z is > 760 and < 780) p = p with { Colour = new Color(0.23f, 0.25f, 0.26f) }; return Burnt(p, Math.Max(1.05f - MathF.Abs(z - 1355) / 330, Beside(at, FlagHoles)), Dice(at, 90, 3)); },
    };
    /// <summary>The ship that rammed it: some six hundred metres, dived from above into its back, and nobody ever pulled it out.</summary>
    static void Ram(SpaceKit k, Vector3 into, Vector3 way)
    {
        var was = k.At; way = way.Normalized(); var side = way.Cross(Vector3.Up).Normalized(); var h = new SpaceHulk
        {
            Seed = 19, Frame = 38, Deck = 30, Thick = 3, Shape = [new(0, 18, 18), new(60, 48, 44), new(250, 64, 58), new(262, 52, 48), new(430, 54, 50), new(442, 82, 66), new(620, 74, 62)], Ring = Keel, Skin = Sand, Second = Sand, Mark = Ochre, Bone = Ribs, Sound = 0.97f, Guns = 3, Towers = false, Burnt = 0.6f,
            Tale = (at, whole, p) => { float z = at.Z + 310; if (z is > 268 and < 330 || z is > 560 and < 590) p = p with { Colour = Ochre.Colour }; return Burnt(p, 1.0f - z / 190, Dice(at, 50, 4)); },
        };
        k.At = was * new Transform3D(new Basis(side, side.Cross(way), -way), into - way * (310 - 130)); h.Build(k); k.At = was;
    }

    /// <summary>The breakers at work on a freighter: plates gone row by row from its back, the frames in their yellow primer, lamps along the edge of the work, the plates in stacks, two small boats.</summary>
    static bool Stripped(Vector3 at)
    {
        float z = at.Z + 950, row = MathF.Floor((MathF.Atan2(at.X, at.Y) + 2.2f) / 0.30f), step = 50 * MathF.Floor(6 * SpaceHulk.Noise(new Vector3(row * 0.73f, 3.3f, 1.1f))); // each row a little further than the next
        return at.Y > -40 && z > 420 + step && z < 1330 - step * 0.7f;
    }
    static void Breakers(SpaceKit k)
    {
        Vector3 On(float a, float z, float r = 160) => new(MathF.Sin(a) * r, MathF.Cos(a) * r, z - 950); var warm = new Color(1, 0.86f, 0.58f); var cold = new Color(0.86f, 0.95f, 1f); var yellow = new Paint(0.36f, 0.24f, 0.03f, 0.15f);
        for (int i = 0; i < 13; i++) foreach (int s in new[] { -1, 1 }) { var at = On(s * 0.80f, 420 + i * 74, 168); k.Pipe(at, at + new Vector3(s * 16, 24, 0), 1.5f, yellow, 5); k.Lamp(at + new Vector3(s * 17, 26, 0), new Vector3(-s, -0.5f, 0), 9, i % 4 == 1 ? cold : warm, 0.9f); if (i < 12) k.Cable(at + new Vector3(s * 16, 24, 0), On(s * 0.80f, 494 + i * 74, 168) + new Vector3(s * 16, 24, 0), new Vector3(s * 3, -9, 0), 0.8f, Dark, 6); }
        foreach (var (z, a) in new[] { (640f, 0.0f), (1060f, 0.12f) }) { foreach (int s in new[] { -1, 1 }) k.Truss(On(s * 0.86f + a, z, 176), On(s * 0.86f + a, z, 176) + Vector3.Up * 80, 14, 14, Vector3.Back, 2.6f, yellow); k.Truss(On(-0.86f + a, z, 176) + new Vector3(-30, 80, 0), On(0.86f + a, z, 176) + new Vector3(30, 80, 0), 18, 18, Vector3.Up, 3f, yellow); var hook = new Vector3(z % 100 - 30, 176 * MathF.Cos(0.86f) + 72, z - 950); k.Block(hook, new Vector3(26, 14, 30), Dark); k.Cable(hook, hook + Vector3.Down * 60, new Vector3(3, 0, 2), 1f, Dark, 4); k.Block(hook + Vector3.Down * 64, new Vector3(44, 3, 46), Pale); k.Lamp(hook + Vector3.Down * 8, Vector3.Down, 12, cold, 1); k.Shine(hook + Vector3.Down * 10, Vector3.Down, cold, 9, 260); } // two bridges that lift the plates off
        for (int q = 0; q < 5; q++) for (int l = 0; l < 3 + q % 3; l++) k.Block(On(k.R(-0.10f, 0.10f), 1390 + q * 56, 156) + new Vector3(k.R(-5, 5) + (q % 2 == 0 ? -28 : 28), l * 6, 0), new Vector3(46, 4, 44), l % 3 == 1 ? Ochre : Pale); // what they took, in stacks
        foreach (var (z, x) in new[] { (360f, -36f), (1360f, 70f) }) { var at = new Vector3(x, 178, z - 950); k.Block(at, new Vector3(20, 14, 44), yellow); k.Wedge(at + new Vector3(0, 7, -12), new Vector3(15, 9, 15), new(0.8f, 0.7f), Bone); foreach (int s in new[] { -1, 1 }) k.Pipe(at + new Vector3(s * 13, -2, 4), at + new Vector3(s * 13, -2, 26), 5, Dark, 8); k.Lamp(at + new Vector3(0, 6, -26), Vector3.Forward, 10, cold, 1); k.Shine(at + new Vector3(0, 4, -30), new Vector3(0, -0.4f, -1), cold, 7, 220); }
    }

    static readonly Blast[] StripHoles = [new(new(90, 100, -500), 150), new(new(-110, 60, 420), 170)];
    static readonly Blast[] Shots = [.. Enumerable.Range(0, 5).Select(i => new Blast(new(60 - i * 34, 104 + i * 4, -250 + i * 78), 30 + 7 * (i % 3)))];
    /// <summary>All shapes, worked out once for as long as the game runs.</summary>
    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(5, k => { var h = Flagship(); h.To = 1230; h.Build(k); }),
        () => SpaceBuilt.Form(6, k => { var h = Flagship(); h.From = 1480; h.Build(k); Ram(k, new Vector3(96, 128, 420), new Vector3(-0.58f, -0.72f, 0.38f)); }),
        // burnt out from end to end
        () => SpaceBuilt.Form(7, k => new SpaceHulk { Seed = 12, Frame = 50, Deck = 42, Shape = [new(0, 40, 36), new(160, 96, 80), new(420, 140, 110), new(1500, 150, 118), new(1512, 120, 100), new(1900, 150, 124), new(2100, 140, 116)], Ring = Keel, Skin = Bone, Second = Pale, Mark = Ochre, Bone = Ribs with { Colour = new(0.090f, 0.060f, 0.045f) }, Sound = 0.62f, Burnt = 0.9f, Bare = [(380, 1120, 0.10f), (1240, 1400, 0.2f)], Blasts = [new(new(0, 80, 640), 130)], Guns = 5, Fires = [new(new(0, 40, -560), 110), new(new(30, 20, -200), 90)],
            Tale = (at, whole, p) => Burnt(p, 1.12f - MathF.Abs(at.Z + 260) / 1150 - 0.35f * whole, Dice(at, 120, 5)) }.Build(k)),
        // stripped by the breakers
        () => SpaceBuilt.Form(8, k => { new SpaceHulk { Seed = 8, Frame = 50, Deck = 42, Shape = [new(0, 84, 84), new(90, 150, 150), new(700, 160, 160), new(712, 134, 134), new(1000, 134, 134), new(1012, 158, 158), new(1700, 150, 150), new(1900, 96, 96)], Ring = Round, Skin = Pale, Second = Bone, Bone = Primer, Mark = Ochre, Sound = 0.66f, Burnt = 0.1f, Bare = [(660, 1050, 0.12f), (1500, 1650, 0.3f)], Blasts = StripHoles, Guns = 0, Towers = false, Alive = [new(new(0, 0, -200), 330), new(new(0, 0, 200), 330)], Taken = Stripped,
            Tale = (at, whole, p) => { float z = at.Z + 950; if (z is > 110 and < 200 || z is > 1560 and < 1610) p = p with { Colour = Ochre.Colour }; return Burnt(p, Beside(at, StripHoles), Dice(at, 60, 6)); } }.Build(k); Breakers(k); }),
        // a bow, shot through in one broadside
        () => SpaceBuilt.Form(9, k => new SpaceHulk { Seed = 31, Shape = [new(0, 50, 34), new(240, 130, 84), new(620, 168, 110), new(900, 170, 112)], Skin = Grey, Second = Dark, Mark = Dark, Bone = Ribs, Sound = 0.72f, Burnt = 0.2f, To = 690, Bare = [(480, 700, 0.12f)], Guns = 3, Towers = false, Engines = false, Blasts = Shots,
            Tale = (at, whole, p) => { float z = at.Z + 450; if (z is > 300 and < 350) p = p with { Colour = new Color(0.23f, 0.25f, 0.26f) }; return Burnt(p, Beside(at, Shots), Dice(at, 50, 7)); } }.Build(k)),
        // a stern whose engines blew up
        () => SpaceBuilt.Form(10, k => new SpaceHulk { Seed = 44, Shape = [new(0, 170, 120), new(500, 186, 130), new(512, 210, 150), new(900, 196, 140)], Skin = Grey, Second = Dark, Mark = Dark, Bone = Ribs, Sound = 0.72f, Burnt = 0.3f, From = 300, Bare = [(300, 460, 0.1f)], Guns = 1, Towers = false, Blasts = [new(new(90, 130, 330), 70)], Alive = [new(new(0, 0, -60), 170)],
            Tale = (at, whole, p) => Burnt(p, 1.05f - at.DistanceTo(new Vector3(90, 60, 360)) / 330, Dice(at, 70, 8)) }.Build(k)),
        // a tank of a freighter, burst from within
        () => SpaceBuilt.Form(11, k => new SpaceHulk { Seed = 57, Shape = [new(0, 120, 120), new(700, 130, 130)], Ring = Round, Skin = Bone, Second = Pale, Mark = Ochre, Bone = Ribs, Sound = 0.42f, Burnt = 0.2f, From = 90, To = 600, Guns = 0, Towers = false, Engines = false,
            Tale = (at, whole, p) => { float z = at.Z + 350; if (z is > 200 and < 250 || z is > 460 and < 510) p = p with { Colour = Ochre.Colour }; return Burnt(p, Beside(at, new Blast(new(20, 110, 40), 120)), Dice(at, 60, 9)); } }.Build(k)),
        // a flight deck, torn off
        () => SpaceBuilt.Form(12, k => new SpaceHulk { Seed = 68, Shape = [new(0, 190, 60), new(620, 210, 64)], Skin = Dark, Second = Dark, Mark = Dark, Bone = Ribs, Sound = 0.52f, Burnt = 0.2f, From = 40, To = 580, Ragged = 220, Guns = 0, Towers = false, Engines = false,
            Tale = (at, whole, p) => { if (at.Y > 30) { float x = MathF.Abs(at.X), z = Mathf.PosMod(at.Z, 144); if (x < 20 && z < 72) p = p with { Colour = new Color(0.26f, 0.26f, 0.24f), Rust = 0.1f }; else if (x is > 118 and < 152) p = p with { Colour = new Color(0.24f, 0.15f, 0.02f), Rust = 0.1f }; } return Burnt(p, 0.5f - whole * 2.6f, Dice(at, 60, 10)); } }.Build(k))));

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
        root.AddChild(new SpaceShafts(seen, new Vector3(0.125f, 0.172f, 0.205f), 0.21f, 130, 1f, 420, 0.17f, 1)); SpaceGlow.Lamps(root, seen, AsBuilt.Bodies.SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.4f);
        SpaceBuilt.Motes(root, seen, 2600, 5, new Vector3(0.26f, 0.31f, 0.35f), new Vector3(4, 5, 2), (-700, 240), (1.5f, 7));
        // the rest of both fleets, farther and farther down, until the dark takes them
        var f = Few.Value; var haze = new Vector3(0.0040f, 0.0066f, 0.0095f); float P = seen.Wide ? WidePlaces : 1;
        var g = Giant.Value; void Lie(int half, Transform3D at) => SpaceBuilt.Ground(root, seen, g[half], Ancient.Material(), new Vector3(0.0066f, 0.0102f, 0.0136f), 0.50f, 2500, 12500, new Vector4(0.023f, 0.033f, 0.041f, 0.60f), Giants, at);
        Lie(0, SpaceBuilt.Under(3700 * P, 1900 * P, 4600, Giants, 52, 24, -7)); Lie(1, SpaceBuilt.Under(2900 * P, 300 * P, 6600, Giants, 40, 2, 9));
        SpaceBuilt.Ground(root, seen, Wheel.Value, Ancient.Material(), new Vector3(0.0066f, 0.0102f, 0.0136f), 0.36f, 55000, 67000, new Vector4(0.023f, 0.033f, 0.041f, 0.95f), Tiny, new Transform3D((seen.Sky * WheelLies).Scaled(Vector3.One * Tiny), seen.Sky * WheelAt));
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
    const float Giants = 6; static readonly BuiltLook Ancient = Old with { Mix = 0.45f, RustA = new(0.075f, 0.105f, 0.115f), RustB = new(0.120f, 0.075f, 0.050f), Sun = 2.3f, Moon = Vector3.Zero };

    /// <summary>Far behind it all: a city that was a wheel, thirty kilometres across, seen from low over its rim. A third of the rim is gone, the pieces have not come far, and the dust has the farther half.</summary>
    static readonly Vector3 WheelAt = new Vector3(0, 22000, 18400) + 125000 * Way(9, 41.5f); static readonly Basis WheelLies = Basis.LookingAt(new Vector3(0.342f, -0.872f, 0.350f), new Vector3(0.3f, 0, -1)); const float Tiny = 40; // built so much smaller: a long face is cut into pieces of 75 m
    static Vector3 Way(float right, float down) { float a = Mathf.DegToRad(right), b = Mathf.DegToRad(down); return new Vector3(MathF.Sin(a) * MathF.Cos(b), -MathF.Sin(b), -MathF.Cos(a) * MathF.Cos(b)); } // as the whole field is seen from the near side
    static readonly System.Lazy<SpaceForm> Wheel = new(() => SpaceBuilt.Form(77, k =>
    {
        const int N = 72; const float R = 15000 / Tiny, W = 5200 / Tiny, H = 1300 / Tiny; Paint hull = new(0.150f, 0.165f, 0.180f, 0.12f), deep = new(0.060f, 0.070f, 0.080f, 0.10f), rib = new(0.110f, 0.090f, 0.075f, 0.25f), town = new(0.200f, 0.200f, 0.190f, 0.08f);
        Vector3 Up(float i) { float a = i / N * Mathf.Tau; return new Vector3(MathF.Cos(a), MathF.Sin(a), 0); } Vector3 At(float i, float r, float z = 0) => Up(i) * r + Vector3.Back * z;
        bool Gone(float i) => i is >= 8 and < 31; float Left(float i) => Gone(i) ? 0 : Math.Clamp(Math.Min(Mathf.PosMod(i - 31, N), Mathf.PosMod(8 - i, N)) / 6f, 0, 1); // 1 whole, towards 0 at the tear
        for (int i = 0; i < N; i++)
        {
            float left = Left(i + 0.5f); if (Gone(i)) continue; var up = Up(i + 0.5f); var along = up.Cross(Vector3.Back); k.Part(); const int Rows = 8; float row = W / Rows;
            foreach (int s in new[] { -1, 1 }) k.Beam(At(i, R, s * W * 0.48f), At(i + 1, R, s * W * 0.48f), 300 / Tiny, H * (left > 0.5f ? 1.5f : 1.0f), up, rib); // the two edges of the band
            k.Block(At(i, R + H * 0.3f), Vector3.Back, up, along, new Vector3(W * 0.47f, 260 / Tiny, (i % 6 == 0 ? 260 : 90) / Tiny), rib);
            for (int r = 0; r < Rows; r++)
            {
                float z = (r + 0.5f - Rows / 2f) * row; if (k.R(0, 1) > left * 1.5f + 0.02f || left > 0.9f && k.Chance(0.05f)) continue; // torn: only its frames are left here
                k.Beam(At(i, R, z), At(i + 1, R, z), row * 0.95f, H * 0.55f, up, r % 3 == 1 ? deep : hull);
                if (!k.Chance(0.10f + 0.5f * (1 - left))) { float lift = H * k.R(0.40f, 0.52f); k.Beam(At(i, R + lift, z), At(i + 1, R + lift, z), row * k.R(0.80f, 0.97f), H * 0.10f, up, k.Chance(0.25f) ? deep : hull); if (k.Chance(0.3f)) k.Block(At(i + k.R(0.2f, 0.8f), R + lift + 3, z), Vector3.Back, up, along, new Vector3(row * k.R(0.3f, 0.8f), 6, k.R(6, 22)), k.Chance(0.5f) ? hull : deep); } // its skin, and what stands on it
                for (int e = 0; e < 3; e++) if (!k.Chance(0.24f)) { float tall = k.R(5, 13) * (k.Chance(0.16f) ? 2.4f : 1); k.Block(At(i + k.R(0.1f, 0.9f), R - H * 0.27f - tall / 2, z + k.R(-0.25f, 0.25f) * row), Vector3.Back, up, along, new Vector3(k.R(4, 9), tall, k.R(5, 13)), k.Chance(0.3f) ? deep : town); } // houses, their roofs towards the hub
            }
            if (i % 6 == 3) { k.Pipe(At(i, R + H * 0.4f, -W * 0.3f), At(i, R + H * 0.4f, W * 0.3f), 15, deep, 12); k.Truss(At(i, R + H), At(i, R + H * k.R(2.4f, 4.2f)), 10, 10, Vector3.Back, 2.4f, rib); } // tanks and piers outside
        }
        foreach (var (i, to) in new[] { (2f, 0.97f), (20f, 0.42f), (38f, 0.97f), (56f, 0.97f) }) { Vector3 a = At(i, 50), b = At(i, R * to); foreach (int s in new[] { -1, 1 }) k.Truss(a + Vector3.Back * s * 24, b + Vector3.Back * s * 24, 22, 22, Vector3.Back, 4f, rib, to < 0.9f ? 6 : 14); k.Beam(a, a.Lerp(b, to < 0.9f ? 0.7f : 1), 26, 20, Vector3.Back, hull); }
        k.Pipe(Vector3.Forward * 95, Vector3.Back * 95, 52, hull, 24); k.Pipe(Vector3.Forward * 36, Vector3.Back * 36, 70, deep, 24); foreach (int s in new[] { -1, 1 }) { k.Pipe(Vector3.Back * s * 95, Vector3.Back * s * 150, 26, deep, 16, 18); k.Truss(Vector3.Back * s * 150, Vector3.Back * s * 240, 14, 14, Vector3.Up, 2.4f, rib); }
        for (int q = 0; q < 46; q++) // what is left of the rest of the rim
        {
            bool end = k.Chance(0.5f); float i = q % 2 == 0 ? 8 + 8 * MathF.Pow(k.R(0, 1), 1.6f) : 31 - 8 * MathF.Pow(k.R(0, 1), 1.6f), big = q < 9 ? 1 : 0.32f; var at = At(i, R * k.R(0.94f, 1.16f), k.R(-0.7f, 0.7f) * W); var x = new Vector3(k.R(-1, 1), k.R(-1, 1), k.R(-0.4f, 0.4f)).Normalized(); var y = x.Cross(new Vector3(k.R(-1, 1), k.R(-1, 1), 1)).Normalized();
            k.Beam(at - x * 26 * big, at + x * 26 * big, k.R(24, 58) * big, k.R(9, 16) * big, y, end ? hull : rib); if (big == 1) for (int e = 0; e < 4; e++) k.Block(at + x * k.R(-20, 20) + y * 9, x, y, x.Cross(y), new Vector3(9, k.R(6, 16), 8), town);
        }
        k.Only(WheelLies.Inverse() * -Way(9, 41.5f));
    }, 3.5f)); // what is smaller than a dot is left out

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
