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
    /// <summary>One cloud. The rules know its three big circles; it is drawn from twenty smaller heads that fill them (nowhere out of them, at most 95 m short of their rim), warm where the sun meets it, dark at its feet, torn by a wind that blows from the sun.</summary>
    public override IEnumerable<CloudLook> Clouds()
    {
        yield return new CloudLook((-4030, 1960, 1100), (-3030, 1560, 900), (-4630, 1160, 800))
        {
            Heads = [(-4139, 2099, 600), (-2902, 1379, 600), (-4667, 970, 600), (-3617, 2212, 600), (-3906, 1385, 480), (-4644, 2052, 480), (-2779, 1894, 480), (-4163, 2567, 480), (-4868, 1356, 480), (-3218, 1135, 430), (-2626, 1686, 480), (-4510, 2499, 380), (-3686, 2592, 380), (-4220, 924, 330), (-5097, 1124, 330), (-2537, 1385, 380), (-3000, 1038, 380), (-2711, 1088, 330), (-4998, 879, 330), (-4005, 2735, 330)],
            Form = CloudLook.Shape.Heap, Sky = 0.85f, Seed = 4, Wind = new(0.73f, 0.35f), Coarse = 0.95f, Grain = 0.45f, High = 430, Uneven = 0.6f, Hard = 2.6f, Facing = 0.85f,
            Lit = new(0.275f, 0.372f, 0.268f), Edge = new(0.070f, 0.190f, 0.150f), Body = new(0.0153f, 0.0486f, 0.0441f), Deep = new(0.0018f, 0.0063f, 0.0072f),
        };
    }

    /// <summary>The cloud is the thick spot of what the wind takes off the reef (order 155): thin veils come from the west, thicken into it, and trail off behind it before they reach the open water in the middle.</summary>
    public override IEnumerable<VeilLook> Veils() =>
    [
        new((-9400, -1500, 1500), (-7600, -500, 1200), (-6000, 500, 900), (-4300, 1500, 1000)) { Seed = 21, Folds = 0.7f, From = 0.2f, To = 0.7f, HueTo = 1 },
        new((-9000, 2300, 1300), (-7000, 2300, 1000), (-5400, 2100, 800), (-3900, 2000, 900)) { Seed = 22, Folds = 0.7f, From = 0.2f, To = 0.7f, HueTo = 1 },
        new((-3300, 1500, 1000), (-1900, 2100, 900), (-400, 2900, 1000), (1000, 3700, 1300)) { Seed = 23, Folds = 0.8f, HueFrom = 1, To = 0.05f },
        new((-4300, 2300, 900), (-3000, 3100, 800), (-1600, 4000, 900), (-300, 5000, 1300)) { Seed = 24, Folds = 0.7f, HueFrom = 1, To = 0.2f },
    ];
    public override VeilInk Veiled => new(new(0.135f, 0.225f, 0.165f), new(0.23f, 0.32f, 0.235f), new(0.0015f, 0.0060f, 0.0062f), 0.6f, 0.2f, 0.6f);

    /// <summary>A hard sun: what it meets stands out, and the gas under a fight gets no brighter (its own Sunlight takes back what the sun has more).</summary>
    public override SunLook Sun => new() { Strength = 1.15f };
    /// <summary>A lagoon (the Admiral, 2026-12-26: from far a place has to say at once what it is): a reef of bright gas lies like a horseshoe round the field, the big rock and the cloud stand on it, its ground goes down in two blue shelves,
    /// and in the middle, where one fights, and towards the planet the water is deep, dark and open.</summary>
    public override GasLook Gas => new() { Deep = new(0.0016f, 0.0072f, 0.0080f), Middle = new(0.0085f, 0.0300f, 0.0285f), Bright = new(0.128f, 0.236f, 0.176f), VeilColour = new(0.0075f, 0.0200f, 0.0180f), Veils = 0.45f, Sunlight = 1.90f, Open = 0.62f, Fade = 0.0029f, Shore = 0.018f, Surf = 1.1f, Shoals = 0.062f, Sunk = new(0.15f, 0.40f, 0.56f), Shape = [(700, 900, 5600, -0.42f), (7600, 3600, 6400, -0.55f), (-4600, 5200, 2700, 0.26f), (-6400, 2200, 2700, 0.26f), (-6500, -1300, 2700, 0.26f), (-4900, -4400, 2700, 0.26f), (-2000, -6300, 2700, 0.26f), (1500, -6600, 2700, 0.26f), (4700, -5100, 2700, 0.26f), (6600, -2700, 2500, 0.26f)] };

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

    public override void Sky(SpaceSky sky)
    {
        sky.Add(SpaceHome.Over("Fathom", new SpacePlanet
        {
            Home = true, HomeBright = 0.35f, Torn = 0.7f, At = new Vector3(37500, -64000, -31000), Radius = 33000, Kind = PlanetKind.Dry, Seed = 11, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.42f, Craters = 0.2f,
            Colours = [Ink.Of("#33272b"), Ink.Of("#694a42"), Ink.Of("#957364"), Ink.Of("#bca796"), Ink.Of("#ddd4cb")], CloudColour = Ink.Of("#d2c8c0"), Air = Ink.Of("#e2b8b0", 1.5f), Dusk = Ink.Of("#76434e"), Bright = 0.62f, NightLost = 0.35f, // ground under a fight: calm and dark, only its edge is bright
        }));
        sky.Add(new SpaceMoon { Home = true, At = new Vector3(-41000, -70000, -78000), Radius = 4600, Seed = 7, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#33353a"), Ink.Of("#6f7274"), Ink.Of("#b0b1ae")] }); // far away, across from the planet: seen from the attacker's side it hangs in the open water on the left, clear of the rocks
        sky.Add(new SpaceMoon { At = new Vector3(-52000, -78000, 40000), Radius = 5200, Seed = 5, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#33353a"), Ink.Of("#6f7274"), Ink.Of("#b0b1ae")] });
        sky.Add(new SpaceMoon { At = new Vector3(118000, -128000, 34000), Radius = 5000, Seed = 9, Relief = true, Fullest = -0.2f, Craters = 1.7f, Bright = 1.1f, Colours = [Ink.Of("#35363a"), Ink.Of("#737474"), Ink.Of("#b4b2ac")] });
        // across from the planet, to the south-east: a warm cloud far away with dark lanes in it, and three smaller ones under the open water to the west, to the north-west and to the east, so that every side has a second colour
        var (plain, seen) = SpaceSky.Plain(Gas.Middle * 0.55f, new Vector3(0.020f, 0.012f, 0.017f), 3, 0.5f); Vector3 deep = Ink.Of("#5a2c46"), pale = Ink.Of("#dcb8b4");
        (Vector3 At, float Wide, float Bright, float Seed, float Lanes)[] warm = [(new Vector3(0.40f, -0.80f, 0.45f).Normalized(), 0.17f, 1, 51, 71), (new Vector3(-0.60f, -0.79f, 0.10f).Normalized(), 0.10f, 0.55f, 83, 71), (new Vector3(-0.44f, -0.66f, -0.60f).Normalized(), 0.12f, 0.48f, 29, 131), (new Vector3(0.64f, -0.76f, 0.06f).Normalized(), 0.13f, 0.6f, 97, 131)];
        float Dark(Vector3 d, float lanes) => SpaceNoise.Step(0.50f, 0.66f, SpaceNoise.Cloud(d * 5.2f + Vector3.One * lanes, 5)); // the lanes
        sky.Far = d =>
        {
            var c = plain(d);
            foreach (var w in warm)
            {
                float off = 1 - d.Dot(w.At); if (off > w.Wide + 0.13f) continue; float bent = SpaceNoise.Cloud(d * 2.6f + Vector3.One * w.Seed, 4) - 0.5f, body = SpaceNoise.Step(w.Wide, 0.0f, off + 0.32f * bent); if (body <= 0) continue;
                float folds = SpaceNoise.Cloud(d * 7.5f + Vector3.One * (w.Seed + 10 + 2 * bent), 6), bright = w.Bright * body * (0.20f + 1.5f * SpaceNoise.Step(0.40f, 0.72f, folds)); c = c * (1 - 0.6f * body) + deep.Lerp(pale, SpaceNoise.Step(0.25f, 1.1f, bright)) * (0.16f * bright * (1 - 0.88f * Dark(d, w.Lanes)));
            }
            return c;
        };
        sky.StarsSeen = d => { foreach (var w in warm) if (1 - d.Dot(w.At) < w.Wide - 0.01f) return seen(d) * (1 - 0.8f * Dark(d, w.Lanes)); return seen(d); };
    }
}
