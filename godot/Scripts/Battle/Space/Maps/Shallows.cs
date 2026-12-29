using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The first place: two big rocks, open water between them, one cloud. Its ground is the first battle's, circle for circle.</summary>
public sealed class Shallows : SpaceMap
{
    public override string Id => First;
    public override string Title => "The Shallows";
    public override string Words => "Open space, two great rocks, one cloud to hide in.";
    public override IReadOnlyList<SpaceRocks.Rock> Rocks { get; } = SpaceRocks.Field();
    /// <summary>One stone stands elsewhere in the first fight, which has its own list: no pebble may lie under it there either (order 104).</summary>
    static readonly SpaceRocks.Rock InTheFirstFight = new(23, new Vector3(6, -2.4f, -66), 9.5f, Vector3.One, Vector3.Zero, SpaceRocks.Size.Medium);
    /// <summary>One cloud. The rules know its three big circles; it is drawn from twenty smaller heads that fill them (nowhere out of them, at most 95 m short of their rim), torn by a wind that blows from the sun. It is the lamp of the place (order 235): green light wells up from deep between its heads.</summary>
    public override IEnumerable<CloudLook> Clouds()
    {
        yield return new CloudLook((-4030, 1960, 1100), (-3030, 1560, 900), (-4630, 1160, 800))
        {
            Heads = [(-4139, 2099, 600), (-2902, 1379, 600), (-4667, 970, 600), (-3617, 2212, 600), (-3906, 1385, 480), (-4644, 2052, 480), (-2779, 1894, 480), (-4163, 2567, 480), (-4868, 1356, 480), (-3218, 1135, 430), (-2626, 1686, 480), (-4510, 2499, 380), (-3686, 2592, 380), (-4220, 924, 330), (-5097, 1124, 330), (-2537, 1385, 380), (-3000, 1038, 380), (-2711, 1088, 330), (-4998, 879, 330), (-4005, 2735, 330)],
            Form = CloudLook.Shape.Heap, Sky = 0.85f, Seed = 4, Wind = new(0.73f, 0.35f), Coarse = 0.95f, Grain = 0.45f, High = 430, Uneven = 0.6f, Hard = 2.6f, Facing = 0.85f,
            Lit = new(0.085f, 0.130f, 0.100f), Edge = new(0.026f, 0.090f, 0.068f), Body = new(0.0080f, 0.0330f, 0.0270f), Deep = new(0.0010f, 0.0050f, 0.0050f),
            Bolt = Glow, Within = new(-3700, 60, 1780, 0.60f), // it shines from inside: the lamp of this place
        };
    }

    /// <summary>The light in the cloud, cold and green, as the sea shines at night.</summary>
    static readonly Vector3 Glow = new(0.16f, 1.00f, 0.55f);
    /// <summary>The cloud is the thick spot of what the wind brings (order 155): thin veils come from the west and thicken into it. Behind it none: there the ships and the planet stand before black.</summary>
    public override IEnumerable<VeilLook> Veils() =>
    [
        new((-9400, -1500, 1500), (-7600, -500, 1200), (-6000, 500, 900), (-4300, 1500, 1000)) { Seed = 21, Folds = 0.7f, From = 0.2f, To = 0.7f, HueTo = 1 },
        new((-9000, 2300, 1300), (-7000, 2300, 1000), (-5400, 2100, 800), (-3900, 2000, 900)) { Seed = 22, Folds = 0.7f, From = 0.2f, To = 0.7f, HueTo = 1 },
    ];
    public override VeilInk Veiled => new(new(0.135f, 0.225f, 0.165f), new(0.23f, 0.32f, 0.235f), new(0.0015f, 0.0060f, 0.0062f), 0.6f, 0.2f, 0.6f);

    /// <summary>A hard sun: what it meets stands out, and the gas under a fight gets no brighter (its own Sunlight takes back what the sun has more).</summary>
    public override SunLook Sun => new() { Strength = 1.15f };
    /// <summary>One planet, one bank of cloud, black between them (order 180: a stranger called the reef of gas that lay round the whole field "four places at once", and it lay over the planet and under the ships).
    /// The gas is the foot of the one cloud and nothing else: thickest under it, thinning out over a kilometre and more, in the west in torn wisps. No surf and no shelves: with a bright rim it was a plate the cloud lies on. Everywhere else it is kept away.</summary>
    public override GasLook Gas => new() { Deep = new(0.0016f, 0.0072f, 0.0080f), Middle = new(0.0085f, 0.0300f, 0.0285f), Bright = new(0.128f, 0.236f, 0.176f), VeilColour = new(0.0075f, 0.0200f, 0.0180f), Veils = 0.15f, Sunlight = 1.90f, Open = 0.93f, Fade = 0.0029f, Shore = 0.30f, Surf = 0.15f, Shoals = 0, Sunk = new(0.15f, 0.40f, 0.56f), Shape = [(-5000, 2200, 3300, 0.50f), (-4030, 1960, 2600, 0.35f), (-5800, -300, 2400, 0.30f), (2500, -1500, 7500, -0.8f), (6500, 4500, 8000, -0.8f), (-1500, -7000, 6500, -0.8f), (3000, 9500, 5500, -1.6f), (-9000, 3500, 3000, -1.6f), (-7500, 7000, 4500, -1.6f)] };

    /// <summary>Big pebbles under the ships, half sunk in the gas, a little darker and greener than the rocks one can hide behind. None reaches higher than 60 m below the ships, none lies within 300 m of a rock (order 66 point 1).</summary>
    public override IEnumerable<StrewnLook> Strewn()
    {
        const float U = SpaceLook.Unit; var r = SpaceLook.Rng(66); var all = new List<Transform3D>[4]; for (int i = 0; i < 4; i++) all[i] = new();
        for (int i = 0; i < 160; i++)
        {
            float a = (float)(r() * Math.Tau), far = 9200 * MathF.Sqrt((float)r()), size = 11 + 77 * MathF.Pow((float)r(), 4), deep = 100 + 70 * (float)r(); var p = new Vector3(far * MathF.Cos(a), -Math.Max(deep, 62 + size * 1.25f), far * MathF.Sin(a)); var turn = new Vector3((float)r(), (float)r(), (float)r()) * 6.28f;
            if (Rocks.Append(InTheFirstFight).Any(q => new Vector2(p.X - q.At.X * U, p.Z - q.At.Z * U).Length() < q.R * U + size + 300)) continue; all[i % 4].Add(new Transform3D(Basis.FromEuler(turn) * Basis.FromScale(Vector3.One * size), p));
        }
        for (int i = 0; i < 4; i++) yield return new StrewnLook(SpaceForms.Rock(61 + i, 7), BodyStuff.Stone, all[i].ToArray()) { Look = Pebble };
    }
    public override float Dust => 1; public override bool Mixed => true;
    public override (Vector3 Colour, float Dense)? High => (new(0.125f, 0.135f, 0.125f), 40);
    public override Color ChartGas => new("#5f9079"); public override Color ChartSolid => new("#b5a493");
    static readonly BodyLook Pebble = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.030f, 0.040f, 0.036f), Pale = new(0.100f, 0.118f, 0.104f), Dust = new(0.085f, 0.105f, 0.092f), Tile = 210 };

    /// <summary>
    /// What is left of the gas behind the black round the ships (Paul: "I love the layering of space stuff"): one thin torn sheet of it 48 km down, which begins past the cloud (with an arm on both sides of it the cloud was the middle of a pinwheel), swings round the planet in a bow, dives under its edge and comes out on the other side, and, in the far sky, one long
    /// quiet band past the dark moon. Both at most half as bright as the gas was when it lay everywhere, both with holes that stars shine through, so that the cloud bank stays the one thing here to hide in.
    /// </summary>
    static readonly Vector2 Wind = new(0.829f, -0.559f), From = new(-0.60f, -0.80f);
    static readonly StreamLook Torn = new(48000, (0, 4.4f, 1.2f)) { Seed = 24, At = new(5.9f, -48.1f), Bow = 12.3f, Holes = 0.6f, Begins = -22, Lit = new(0.045f, 0.112f, 0.098f), Shade = new(0.0012f, 0.0050f, 0.0050f), Most = 0.7f, Pace = 5, Shadow = 3 }; // colder than the bank of the cloud, so that nobody takes it for a place to hide
    ImageTexture _torn;
    public override void More(Node3D root, SpaceSeen seen)
    {
        SpaceStreams.Behind(root, seen, Wind, From, (Torn, _torn));
        var lamp = (seen.Wide ? Clouds().First().Wide() : Clouds().First()).Within; // the cloud's light on the rocks and hulls round about, paler than in the cloud: in full green a grey rock is painted
        root.AddChild(new OmniLight3D { Position = new Vector3(lamp.X, lamp.Y + 240, lamp.Z), OmniRange = seen.Wide ? 14000 : 10500, OmniAttenuation = 0, LightEnergy = 3.4f, LightColor = new Color(0.50f, 1.0f, 0.80f), ShadowEnabled = false, LightCullMask = 1 });
    }

    /// <summary>The far band, a great circle through the dark moon and the black above the planet: how much light, and how much its lanes of dust hide (both 0 to 1).</summary>
    static (float Light, float Dust) Band(Vector3 d)
    {
        var across = new Vector3(0.2701f, -0.7658f, 0.5836f); float off = d.Dot(across); if (Math.Abs(off) > 0.22f) return (0, 0); // the way that lies square to it
        off += 0.085f * (SpaceNoise.Cloud(d * 3.1f + Vector3.One * 5, 4) - 0.5f); float wide = 0.042f * (0.55f + 0.9f * SpaceNoise.Cloud(d * 2.5f + Vector3.One * 11, 2)), body = MathF.Exp(-off * off / (wide * wide)); if (body < 0.02f) return (0, 0);
        float dust = body * SpaceNoise.Step(0.50f, 0.78f, SpaceNoise.Ridge(d * 6 + Vector3.One * 45, 4)); return (body * (0.20f + 0.80f * SpaceNoise.Step(0.30f, 0.80f, SpaceNoise.Cloud(d * 11 + Vector3.One * 25, 6))) * (1 - 0.8f * dust), dust);
    }

    static readonly Vector3 Sunward = new(-0.564f, 0.342f, -0.752f); // the way to this place's sun
    public override void Sky(SpaceSky sky)
    {
        _torn ??= SpaceStreams.Paint(Torn, Wind, From);
        sky.Add(SpaceHome.Over("Empty Reef", new SpacePlanet
        {
            Home = true, HomeBright = 0.22f, Torn = 1.4f, Shoals = 1, At = new Vector3(37500, -64000, -31000), Radius = 33000, Kind = PlanetKind.Dry, Seed = 11, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.42f, Craters = 0.2f,
            Colours = [Ink.Of("#33272b"), Ink.Of("#694a42"), Ink.Of("#957364"), Ink.Of("#bca796"), Ink.Of("#ddd4cb")], CloudColour = Ink.Of("#d2c8c0"), Air = Ink.Of("#e2b8b0", 1.5f), Dusk = Ink.Of("#76434e"), Bright = 0.62f, NightLost = 0.35f, // ground under a fight: calm and dark, only its edge is bright
        }));
        sky.Add(new SpaceMoon { Home = true, At = new Vector3(-41000, -70000, -78000), Radius = 4600, Seed = 7, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#33353a"), Ink.Of("#6f7274"), Ink.Of("#b0b1ae")] }); // far away, across from the planet: seen from the attacker's side it hangs in the open water on the left, clear of the rocks
        sky.Add(new SpaceMoon { At = new Vector3(-52000, -78000, 40000), Radius = 5200, Seed = 5, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#33353a"), Ink.Of("#6f7274"), Ink.Of("#b0b1ae")] });
        sky.Add(new SpaceMoon { At = new Vector3(118000, -128000, 34000), Radius = 5000, Seed = 9, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#35363a"), Ink.Of("#737474"), Ink.Of("#b4b2ac")] });
        // across from the planet, to the south-east: a violet cloud far away with dark lanes in it, of the colour of the far band, and three smaller ones under the open water to the west, to the north-west and to the east, so that every side has a second colour
        var (plain, seen) = SpaceSky.Plain(Gas.Middle * 0.55f, new Vector3(0.020f, 0.012f, 0.017f), 3, 0.5f); Vector3 deep = Ink.Of("#2b2150"), pale = Ink.Of("#9684cf");
        (Vector3 At, float Wide, float Bright, float Seed, float Lanes)[] far = [(new Vector3(0.40f, -0.80f, 0.45f).Normalized(), 0.17f, 1, 51, 71), (new Vector3(-0.60f, -0.79f, 0.10f).Normalized(), 0.10f, 0.55f, 83, 71), (new Vector3(-0.44f, -0.66f, -0.60f).Normalized(), 0.12f, 0.26f, 29, 131), (new Vector3(0.64f, -0.76f, 0.06f).Normalized(), 0.13f, 0.6f, 97, 131)];
        float Dark(Vector3 d, float lanes) => SpaceNoise.Step(0.50f, 0.66f, SpaceNoise.Cloud(d * 5.2f + Vector3.One * lanes, 5)); // the lanes
        sky.Far = d =>
        {
            var c = plain(d);
            foreach (var w in far)
            {
                float off = 1 - d.Dot(w.At); if (off > w.Wide + 0.13f) continue; float bent = SpaceNoise.Cloud(d * 2.6f + Vector3.One * w.Seed, 4) - 0.5f, body = SpaceNoise.Step(w.Wide, 0.0f, off + 0.32f * bent); if (body <= 0) continue;
                var at = d * 7.5f + Vector3.One * (w.Seed + 10 + 2 * bent); float folds = SpaceNoise.Cloud(at, 6), side = SpaceNoise.Step(-0.15f, 0.15f, SpaceNoise.Cloud(at, 3) - SpaceNoise.Cloud(at + Sunward * 0.45f, 3)); // the side of each fold that looks at the sun is bright, the other dark: without it the cloud was a brown stain right behind the ships
                float bright = w.Bright * body * (0.20f + 1.5f * SpaceNoise.Step(0.34f, 0.9f, folds)) * (0.45f + 0.95f * side); c = c * (1 - 0.6f * body) + deep.Lerp(pale, SpaceNoise.Step(0.25f, 1.1f, bright)) * (0.10f * bright * (1 - 0.88f * Dark(d, w.Lanes)));
            }
            var band = Band(d); return c * (1 - 0.7f * band.Dust) + new Vector3(0.032f, 0.036f, 0.056f) * band.Light;
        };
        sky.StarsSeen = d => { foreach (var w in far) if (1 - d.Dot(w.At) < w.Wide - 0.01f) return seen(d) * (1 - 0.8f * Dark(d, w.Lanes)); return seen(d); };
    }
}
