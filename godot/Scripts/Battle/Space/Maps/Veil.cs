using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Veil: inside a coloured nebula. A young star has blown it hollow; round the hollow stands the wall of cloud with pillars that point at the star, and in its wind drift six thick clouds to hide in.</summary>
public sealed class Veil : SkyPlace
{
    public override string Id => "veil";
    public override string Title => "The Veil";
    public override string Words => "Six thick clouds to hide in. Firing gives you away.";
    public override SunLook Sun => new() { From = 322, Up = 24, Colour = new(1.0f, 0.76f, 0.79f), Above = new(0.085f, 0.062f, 0.115f), Below = new(0.120f, 0.040f, 0.080f), Fill = new(0.08f, 0.44f, 0.41f) }; // rose from the sun's side, teal from the other
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture
    public override bool Pebbles => false;

    static readonly Vector3 Rose = new(1.0f, 0.30f, 0.46f), Teal = new(0.22f, 0.95f, 0.88f), Violet = new(0.62f, 0.34f, 1.0f), White = new(1.0f, 0.86f, 0.84f);
    // All six are pieces of the wall round the hollow, so they have its colours: in the star's light pale rose near it and mauve far from it, dark plum behind. Only the tower, which stands in the star's own green gas, has green shade.
    static CloudLook Rosy(params (float X, float Z, float R)[] rounds) => new(rounds) { Heads = Blowing(rounds), Haze = 0.5f, Form = CloudLook.Shape.Heap, Wind = Away(rounds), Sky = 0.85f, Facing = 0.9f, Lit = new(1.02f, 0.235f, 0.500f), Edge = new(0.140f, 0.030f, 0.125f), Body = new(0.0120f, 0.0034f, 0.0185f), Deep = new(0.0016f, 0.0006f, 0.0030f), Coarse = 0.95f, Grain = 0.45f, Hard = 2.6f, Thick = 1.2f };
    static CloudLook Mauve(params (float X, float Z, float R)[] rounds) => Rosy(rounds) with { Lit = new(0.70f, 0.235f, 0.640f), Edge = new(0.075f, 0.030f, 0.105f), Body = new(0.0090f, 0.0036f, 0.0160f), Deep = new(0.0013f, 0.0007f, 0.0034f) };
    static readonly Vector2 Wind = new Vector2(0.84f, 0.45f); // the wind that blew the hollow open and drew them out
    /// <summary>Which way a cloud is torn: half with that wind, half straight away from the star, as it hangs over the field for whoever looks from far.</summary>
    static Vector2 Away((float X, float Z, float R)[] rounds) { var star = new Vector2(-4700, -5000); var mid = new Vector2(rounds.Average(r => r.X), rounds.Average(r => r.Z)); return ((mid - star).Normalized() + 0.6f * Wind).Normalized() * 0.95f; }
    /// <summary>The heads of a cloud the wind has torn: big rounds filled as elsewhere, and where it thins out to small ones, crumbs in rows along the wind instead of balls on a string.</summary>
    static (float X, float Z, float R)[] Blowing((float X, float Z, float R)[] rounds)
    {
        var all = new List<(float X, float Z, float R)>(CloudLook.Filled([.. rounds.Where(r => r.R >= 300)])); var way = Wind.Normalized(); int n = 0;
        foreach (var (x, z, r) in rounds.Where(r => r.R < 300)) for (int k = 0; k < 9; k++)
        {
            float along = (-0.80f + 0.20f * k) * r, across = ((k % 3) - 1) * (0.45f + 0.25f * SpaceLook.Hash(n, k, 661)) * r * (1 - 0.35f * Math.Abs(along / r)), size = (0.22f + 0.24f * SpaceLook.Hash(n++, k + 9, 661)) * r; all.Add((x + way.X * along - way.Y * across, z + way.Y * along + way.X * across, size));
        }
        return all.ToArray();
    }
    public override IEnumerable<CloudLook> Clouds() =>
    [
        // the bank: two strands with holes between them, across the way in from the south; the lower one trails off over 3 km
        Rosy((-3500, 1050, 420), (-2850, 820, 560), (-2080, 900, 500), (-1380, 800, 400), (-820, 1000, 280), (-3050, 1950, 340), (-2350, 2060, 430), (-1600, 1960, 380), (-1000, 1880, 420), (-300, 1960, 330), (350, 2220, 250), (900, 2490, 180), (1420, 2740, 120)) with { Seed = 1, High = 230, Uneven = 0.5f, Lightning = 4 },
        // the horseshoe: open to the east, one can lie in it
        Mauve((2050, -2350, 370), (1400, -2480, 500), (740, -2000, 540), (430, -1300, 480), (760, -620, 460), (1400, -260, 400), (2020, -60, 270), (2680, -2050, 230), (3200, -1780, 150)) with { Seed = 2, High = 330, Lightning = 5 },
        // the tower: high, steep and dense
        Rosy((-4550, -3150, 560), (-3900, -2800, 700), (-4550, -2350, 420), (-3350, -2250, 400), (-3900, -3520, 380), (-2820, -1980, 240)) with { Haze = 0.45f, Lit = new(1.60f, 0.66f, 1.02f), Edge = new(0.070f, 0.060f, 0.120f), Body = new(0.0050f, 0.0170f, 0.0190f), Deep = new(0.0008f, 0.0020f, 0.0034f), Heads = [], Seed = 3, High = 560, Coarse = 0.75f, Hard = 2.6f, Uneven = 0.35f },
        // the torn one, with a hole in it
        Mauve((4080, 1200, 470), (4720, 1480, 430), (5150, 2100, 520), (4950, 2850, 420), (4180, 3300, 260), (3420, 1560, 330), (3080, 2060, 210), (5760, 2560, 300), (6260, 2880, 190)) with { Seed = 9, High = 300, Uneven = 0.5f },
        // a small dense one, and its paler sister that the wind has drawn out to a tail
        Rosy((-720, 4120, 500), (-1180, 4340, 310), (-260, 4020, 350), (180, 4300, 210)) with { Seed = 5, High = 380, Hard = 3, Thick = 1.5f, Coarse = 0.9f },
        Mauve((1000, 4700, 420), (1500, 4860, 390), (2020, 5060, 330), (2520, 5300, 260), (3020, 5560, 190), (3500, 5820, 130)) with { Seed = 6, High = 260 },
    ];

    /// <summary>One nebula with six knots: torn veils run from cloud to cloud and from the clouds out to the wall, all of them away from the star.</summary>
    public override IEnumerable<VeilLook> Veils() =>
    [
        new((-3500, -2400, 980), (-2000, -2450, 860), (-500, -1900, 840), (900, -1500, 1260)) { Seed = 1, HueTo = 1 }, // the tower to the horseshoe
        new((-4200, -2500, 840), (-4500, -1000, 720), (-3900, 200, 980), (-2900, 1150, 1260)) { Seed = 2, Folds = 0.35f }, // the tower to the bank
        new((-1900, 900, 980), (-300, 1000, 780), (1300, 1250, 720), (2800, 1500, 900), (4300, 1700, 1260)) { Seed = 3, HueTo = 1 }, // the bank to the torn one
        new((1200, -300, 840), (2300, 100, 680), (3300, 700, 720), (4400, 1400, 1120)) { Seed = 4, HueFrom = 1, HueTo = 1 }, // the horseshoe to the torn one
        new((-300, 2000, 840), (1200, 2600, 720), (2700, 3050, 780), (4300, 3300, 1120), (6600, 4300, 1680), (9800, 6000, 2380)) { Seed = 5, Folds = 0.7f, HueTo = 1, To = 0.4f }, // the bank past the torn one and out
        new((-2700, 1900, 980), (-2050, 2900, 780), (-1000, 3900, 980), (200, 4250, 840), (1500, 4800, 980), (3400, 5700, 1120), (5600, 7000, 1680), (8000, 9200, 2380)) { Seed = 6, Folds = 0.7f, HueTo = 1, To = 0.4f }, // the bank to the small one, its sister, and out
        new((4800, 1900, 1400), (6400, 2700, 1400), (8200, 3400, 1820), (10500, 4200, 2380)) { Seed = 7, HueFrom = 1, HueTo = 1, To = 0.4f },
        new((1700, -2100, 1120), (3400, -1700, 980), (5400, -900, 1400), (7600, -200, 1960), (10500, 600, 2520)) { Seed = 8, Folds = 0.7f, HueFrom = 1, HueTo = 1, To = 0.4f },
        new((-3500, -3000, 1120), (-1900, -3700, 980), (500, -4300, 1260), (3400, -4300, 1680), (6800, -3700, 2100), (10500, -2900, 2660)) { Seed = 9, Folds = 0.6f, HueTo = 1, From = 0.8f, To = 0.3f, Torn = 0.55f },
        new((-3100, 1700, 1500), (-4300, 3000, 1500), (-5700, 4700, 1900), (-7200, 7000, 2300), (-8700, 9800, 2700)) { Seed = 10, Folds = 0.16f, From = 0.7f, To = 0.15f, Torn = 0.6f },
    ];
    public override VeilInk Veiled => new(new(0.82f, 0.150f, 0.370f), new(0.52f, 0.145f, 0.510f), new(0.0040f, 0.0014f, 0.0075f), 0.66f, 0.18f, 0.6f);

    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= [.. Four()];
    static IEnumerable<SpaceBody> Four()
    {
        yield return new SpaceBody(SpaceForms.Rock(41, 44, new Vector3(1.2f, 0.75f, 0.85f)), BodyStuff.Stone, new Vector3(-2450, -60, -950), 420, new Vector3(0.2f, 0.7f, 0.15f));
        yield return new SpaceBody(SpaceForms.Rubble(12, 36), BodyStuff.Rubble, new Vector3(2700, -40, 650), 300, new Vector3(-0.1f, 2.1f, 0.3f)) { Kind = "medium" };
        yield return new SpaceBody(SpaceForms.Rock(55, 32, new Vector3(1.0f, 0.8f, 0.9f)), BodyStuff.Stone, new Vector3(450, -20, 700), 170, new Vector3(0.6f, 1.2f, 0)) { Kind = "small" };
        yield return new SpaceBody(SpaceForms.Rock(73, 32, new Vector3(1.3f, 0.7f, 0.8f)), BodyStuff.Stone, new Vector3(-1500, -30, -4300), 210, new Vector3(0.1f, 2.6f, 0.4f)) { Kind = "small" };
    }

    const float Reach = 1.9f; // the painting reaches so many times its depth out from the point straight below
    // The young star that was born in here, and how far it has blown the cloud away in every direction (from the east, turning to the south, every 45 degrees): it stands close to the wall in the north-west, and its wind goes to the south-east, over the fight.
    static readonly Vector2 Born = new(-0.28f, -1.13f); static readonly float[] Blown = [0.92f, 1.06f, 0.96f, 0.86f, 0.54f, 0.36f, 0.27f, 0.50f];
    static float Hollow(float turn) { float a = Mathf.PosMod(turn / Mathf.Tau, 1) * 8; int k = (int)a & 7; float s = a - MathF.Floor(a); s = s * s * (3 - 2 * s); return Blown[k] + (Blown[(k + 1) & 7] - Blown[k]) * s; }
    // What stood in the wind's way stayed as pillars, and all of them point at the star: which way from it (degrees from the east over the south), how far away its head is, how wide it is there.
    static readonly (float Way, float Head, float Wide)[] Pillars = [(6, 0.68f, 0.028f), (24, 0.92f, 0.024f), (70, 0.86f, 0.030f), (104, 0.68f, 0.026f), (124, 0.66f, 0.018f), (156, 0.40f, 0.024f), (-50, 0.38f, 0.018f), (-84, 0.20f, 0.016f)];

    /// <summary>The cloud round the hollow, painted as ridges behind one another, each nearer to us and farther from the star, each with its edge in the star's light and dark behind it.
    /// r: how much cloud, g: the lit edges, b: the light on the folds behind them, a: what boils off into the hollow.</summary>
    static ImageTexture Cloud()
    {
        const int N = 2560, Ridges = 7; const float Bottom = 0.45f; /* so deep in a ridge no light gets */ float[] ground = new float[N * N], deep = new float[N * N]; var made = new Vector4[N * N]; float one = 2 * Reach / N;
        void All(Action<int, int, int, float, float> what) => System.Threading.Tasks.Parallel.For(0, N, b => { for (int a = 0; a < N; a++) what(b * N + a, a, b, (a + 0.5f) * one - Reach, (b + 0.5f) * one - Reach); });
        All((i, a, b, x, y) =>
        {
            float wx = SkyNoise.Layers(x * 2.1f, y * 2.1f, 1.3f, 4) - 0.5f, wy = SkyNoise.Layers(x * 2.1f, y * 2.1f, 9.3f, 4) - 0.5f, ex = x + 0.26f * wx - Born.X, ey = y + 0.26f * wy - Born.Y, far = MathF.Sqrt(ex * ex + ey * ey), h = far - Hollow(MathF.Atan2(ey, ex));
            foreach (var (way, head, wide) in Pillars)
            {
                var to = Vector2.Right.Rotated(Mathf.DegToRad(way)); float along = ex * to.X + ey * to.Y - head, across = MathF.Abs(ey * to.X - ex * to.Y), at = wide + 0.20f * Math.Max(along, 0); float p = along > 0 ? at - across : wide - MathF.Sqrt(along * along + across * across);
                float k = Math.Clamp(0.5f + (p - h) / 0.12f, 0, 1); h = h + (p - h) * k + 0.06f * k * (1 - k); // they grow out of the wall
            }
            ground[i] = h;
        });
        for (int ridge = 0; ridge < Ridges; ridge++)
        {
            float back = 0.055f * ridge + 0.014f * ridge * ridge, z = 5.1f * ridge, rough = 0.10f + 0.020f * ridge;
            All((i, a, b, x, y) =>
            {
                float g = ground[i] - back; if (g is < -0.35f or > Bottom) { deep[i] = g; return; }
                float ex = x - Born.X, ey = y - Born.Y, far = MathF.Sqrt(ex * ex + ey * ey) + 1e-4f, cx = ex / far, cy = ey / far, heaps = MathF.Abs(2 * SkyNoise.Layers(cx * 5.5f + z, cy * 5.5f + 3, MathF.Log(far) * 2.6f + z, 2) - 1), fine = SkyNoise.Layers(x * 6.5f + z, y * 6.5f, 17.7f + z, 7, 0.56f) - 0.5f;
                deep[i] = g + rough * (0.9f - 2.4f * heaps) * 0.8f + 0.17f * fine;
            });
            All((i, a, b, x, y) =>
            {
                float h = deep[i]; if (h > Bottom) { made[i] = new(1, 0, 0, 0); return; } var to = Born - new Vector2(x, y); float far = to.Length() + 1e-4f; to /= far; float light = Math.Clamp(MathF.Pow(0.62f / far, 1.1f), 0.30f, 1.25f);
                if (h <= 0)
                {
                    if (ridge > 0 || h < -0.35f) return; // wide and soft where the wall looks at the star, nothing where it stands sideways to it or lies in the lee, and broken off here and there
                    int p = Math.Clamp((int)(a - to.X * 0.05f / one), 0, N - 1), q = Math.Clamp((int)(b - to.Y * 0.05f / one), 0, N - 1); float faces = SkyNoise.Step(0.25f, 1.05f, (ground[q * N + p] - ground[i]) / 0.05f), here = SkyNoise.Step(0.40f, 0.62f, SkyNoise.Layers(x * 2.6f + 4, y * 2.6f, 41.7f, 3));
                    made[i] = new(0, 0, 0, Math.Min(1, MathF.Exp(h / (0.018f + 0.085f * faces * here)) * faces * (0.15f + 0.85f * here) * (0.10f + 1.3f * SkyNoise.Threads(to.X * 8 + 3, to.Y * 8, MathF.Log(far) * 1.6f, 4)) * Math.Min(1.1f, light + 0.25f))); return;
                }
                float Slope(float step) { int p = Math.Clamp((int)(a + to.X * step / one + 0.5f), 0, N - 1), q = Math.Clamp((int)(b + to.Y * step / one + 0.5f), 0, N - 1); return (h - deep[q * N + p]) / step; }
                float small = Math.Clamp(Slope(0.006f) * 0.42f, 0, 1), large = Math.Clamp(Slope(0.030f) * 0.55f, 0, 1), much = SkyNoise.Step(0, 0.012f, h) * 0.96f;
                float edge = MathF.Exp(-h / 0.016f) * (0.25f + 0.75f * small) * light, fold = MathF.Exp(-h / 0.10f) * (0.02f + 0.75f * large * large + 0.62f * small * (0.25f + 0.75f * large)) * light; var was = made[i];
                made[i] = new(was.X + (1 - was.X) * much, was.Y * (1 - much) + edge * much, was.Z * (1 - much) + fold * much, was.W * (1 - much));
            });
        }
        var bytes = new byte[N * N * 4]; System.Threading.Tasks.Parallel.For(0, N * N, i => { var m = made[i]; for (int k = 0; k < 4; k++) bytes[i * 4 + k] = (byte)(Math.Clamp(m[k], 0, 1) * 255 + 0.5f); });
        var im = Image.CreateFromData(N, N, false, Image.Format.Rgba8, bytes); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }

    /// <summary>What is left in the hollow and far behind it. r: thin threads of the old cloud, g: the gas that the star makes glow round itself, b: nothing, a: violet far away.</summary>
    static Vector4 Behind(float u, float v)
    {
        float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach, ex = x - Born.X, ey = y - Born.Y, far = MathF.Sqrt(ex * ex + ey * ey) + 1e-4f, wx = SkyNoise.Layers(x * 1.7f, y * 1.7f, 1.3f, 4) - 0.5f, wy = SkyNoise.Layers(x * 1.7f, y * 1.7f, 9.3f, 4) - 0.5f;
        float thread = SkyNoise.Threads(ex / far * 2.2f + 0.7f * wx, ey / far * 2.2f + 0.7f * wy, MathF.Log(far) * 1.1f + 4, 6), broad = SkyNoise.Layers(x * 1.5f + wx, y * 1.5f + wy, 3.1f, 5);
        return new(Math.Min(1, thread * (0.35f + 0.9f * broad)), Math.Min(1, MathF.Exp(-far / 0.17f) * (0.45f + 1.0f * thread)), 0, Math.Clamp(broad * 1.5f - 0.35f, 0, 1));
    }

    /// <summary>Over a system its planet stands far down in the hollow, before the wall of cloud, its day on the side of the star.</summary>
    protected override void Far(SpaceSky sky) { if (sky.Over != null) sky.Add(new SpacePlanet { Home = true, HomeBright = 0.32f, At = new Vector3(22500, -70000, -35000), Radius = 12500, NightLost = 1, Drowned = 0.25f }); }
    protected override ImageTexture[] Paint() => [SkyNoise.Paint(1536, 1536, false, Behind), Cloud()];
    public override void More(Node3D root, SpaceSeen seen) { var sky = Whole(root, seen, "Maps/veil_sky"); sky.Put("paint_map", Pictures[0]); sky.Put("wall_map", Pictures[1]); sky.Put("reach", Reach); sky.Put("born", Born); }
}
