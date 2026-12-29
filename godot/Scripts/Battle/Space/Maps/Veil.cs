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
    public override SunLook Sun => new() { From = 322, Up = 24, Colour = new(1.0f, 0.76f, 0.79f), Above = new(0.085f, 0.062f, 0.115f), Below = new(0.120f, 0.040f, 0.080f), Fill = new(0.740f, 0.230f, 0.640f), FillUp = -0.55f }; // rose from the side of the sun; Fill: the glow of the gas the rocks stand in, from below: it draws their lower edge and leaves the middle dark
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture
    public override bool Pebbles => false;

    static readonly Vector3 Rose = new(1.0f, 0.30f, 0.46f), Teal = new(0.22f, 0.95f, 0.88f), Violet = new(0.62f, 0.34f, 1.0f), White = new(1.0f, 0.86f, 0.84f);
    // All six are pieces of the wall round the hollow, so they have its colours: in the star's light pale rose near it and mauve far from it, dark plum behind. Only the tower, which stands in the star's own green gas, has green shade.
    static CloudLook Rosy(params (float X, float Z, float R)[] rounds) => new(rounds) { Heads = Blowing(rounds), Haze = 1.0f, Loose = 1, Rim = 1, Ragged = 1.5f, Form = CloudLook.Shape.Heap, Wind = Away(rounds), Sky = 0.5f, Facing = 0.9f, Lit = new(1.02f, 0.235f, 0.500f), Edge = new(0.140f, 0.030f, 0.125f), Body = new(0.0250f, 0.0075f, 0.0380f), Deep = new(0.0050f, 0.0018f, 0.0090f), Coarse = 0.95f, Grain = 0.45f, Hard = 2.6f, Thick = 1.2f };
    static CloudLook Mauve(params (float X, float Z, float R)[] rounds) => Rosy(rounds) with { Lit = new(0.70f, 0.235f, 0.640f), Edge = new(0.075f, 0.030f, 0.105f), Body = new(0.0210f, 0.0092f, 0.0390f), Deep = new(0.0048f, 0.0023f, 0.0104f) };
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
        // the tower: high, steep and dense; the wind takes hold of it harder than of the others, or its edge stands there like cut stone
        Rosy((-4550, -3150, 560), (-3900, -2800, 700), (-4550, -2350, 420), (-3350, -2250, 400), (-3900, -3520, 380), (-2820, -1980, 240)) with { Haze = 0.6f, Lit = new(1.25f, 0.38f, 0.70f), Edge = new(0.110f, 0.050f, 0.130f), Body = new(0.0170f, 0.0170f, 0.0410f), Deep = new(0.0016f, 0.0028f, 0.0070f), Sky = 0.8f, Wind = Wind.Normalized(), Ragged = 3.2f, Seed = 8, High = 480, Coarse = 0.80f, Hard = 2.6f, Uneven = 0.4f },
        // the torn one, with a hole in it
        Mauve((4080, 1200, 470), (4720, 1480, 430), (5150, 2100, 520), (4950, 2850, 420), (4180, 3300, 260), (3420, 1560, 330), (3080, 2060, 210), (5760, 2560, 300), (6260, 2880, 190)) with { Seed = 9, High = 300, Uneven = 0.5f },
        // a small dense one, and its paler sister that the wind has drawn out to a tail
        Rosy((-720, 4120, 500), (-1180, 4340, 310), (-260, 4020, 350), (180, 4300, 210)) with { Seed = 5, High = 380, Hard = 3, Thick = 1.5f, Coarse = 0.9f },
        Mauve((1000, 4700, 420), (1500, 4860, 390), (2020, 5060, 330), (2520, 5300, 260), (3020, 5560, 190), (3500, 5820, 130)) with { Seed = 6, High = 260 },
    ];

    /// <summary>One nebula with six knots: four broad veils of gas, each thick at the cloud it comes from and thinning out down the star's wind. They cross at the horseshoe, at the bank and at the torn one; none goes right across the field.</summary>
    public override IEnumerable<VeilLook> Veils() =>
    [
        Mist(1, 0, 1, (-4100, -2900, 1000), (-1900, -2600, 1100), (600, -1800, 1400), (3600, -1300, 1700), (6200, -900, 1900)), // the tower to the horseshoe, and behind it
        Mist(2, 0, 1, (-3900, -2700, 1000), (-3500, -300, 1300), (-2500, 1700, 1400), (-700, 3900, 1300), (2000, 5200, 1400), (4600, 6600, 1700)) with { From = 0.85f }, // the tower to the bank, the small one and its sister
        Mist(3, 0, 1, (-2700, 1200, 1100), (-300, 1700, 1100), (2300, 2300, 1200), (4800, 2400, 1500), (7600, 3300, 1900)), // the bank to the torn one, and behind it
        Mist(4, 1, 1, (900, -1700, 1000), (2400, -200, 1100), (4300, 1700, 1300), (6200, 4000, 1700)), // the horseshoe to the torn one
    ];
    static VeilLook Mist(int seed, float hue, float hueTo, params (float X, float Z, float Wide)[] way) => new(way) { Seed = seed, HueFrom = hue, HueTo = hueTo, Gas = 1, Folds = 0.3f, Torn = 0.50f, From = 1.15f, To = 0.12f };
    public override VeilInk Veiled => new(new(0.82f, 0.150f, 0.370f), new(0.52f, 0.145f, 0.510f), new(0.0040f, 0.0014f, 0.0075f), 0.66f, 0.06f, 1.5f, Wind.Normalized());
    /// <summary>Its clouds stand in the gas and not on it: their shadow goes down into it, but the young star shines through.</summary>
    public override (float Much, Vector3 Shines) Under => (1.3f, new Vector3(Born.X, -1, Born.Y) * 2600);

    // The dust of the cloud has lain on these rocks since before the star was there: they are its colour, wine red in the shade and rose where the light strikes them.
    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.060f, 0.025f, 0.045f), Pale = new(0.260f, 0.115f, 0.172f), Dust = new(0.225f, 0.090f, 0.142f), Dusty = 0.5f, Edge = 1.1f },
        Loose = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.066f, 0.028f, 0.048f), Pale = new(0.275f, 0.125f, 0.180f), Dust = new(0.235f, 0.096f, 0.148f), Edge = 0.6f };
    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= [.. Four()];
    static IEnumerable<SpaceBody> Four()
    {
        yield return new SpaceBody(SpaceForms.Rock(41, 44, new Vector3(1.2f, 0.75f, 0.85f)), BodyStuff.Stone, new Vector3(-2450, -60, -950), 420, new Vector3(0.2f, 0.7f, 0.15f)) { Look = Stone };
        yield return new SpaceBody(SpaceForms.Rubble(12, 36), BodyStuff.Rubble, new Vector3(2700, -40, 650), 300, new Vector3(-0.1f, 2.1f, 0.3f)) { Kind = "medium", Look = Loose };
        yield return new SpaceBody(SpaceForms.Rock(55, 32, new Vector3(1.0f, 0.8f, 0.9f)), BodyStuff.Stone, new Vector3(450, -20, 700), 170, new Vector3(0.6f, 1.2f, 0)) { Kind = "small", Look = Stone };
        yield return new SpaceBody(SpaceForms.Rock(73, 32, new Vector3(1.3f, 0.7f, 0.8f)), BodyStuff.Stone, new Vector3(-1500, -30, -4300), 210, new Vector3(0.1f, 2.6f, 0.4f)) { Kind = "small", Look = Stone };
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
    static readonly Vector3 Rosiest = new(1.02f, 0.235f, 0.500f), Violets = new(0.0250f, 0.0075f, 0.0380f), Teals = new(0.034f, 0.235f, 0.225f);
    /// <summary>Over a desert world its rosy clouds are sand and its violet ones bone, and what the sun does not reach is slate: with a brown shade light and dark were one brown and every cloud flat. Over a swamp world all of it is grey-green haze, over a warm gas giant the giant's own haze, paler, over a cool one the same haze, stronger.
    /// The colour is the haze of that very world and at most an eighth lighter than it was drawn: the ships have to win. A world whose own haze is violet or rose (Needlepeak, Lowlight, Kunavari) keeps the clouds as they were drawn, for they are of that colour already, and so does every other kind of world.</summary>
    public override Basis Dye(PlanetLook world)
    {
        var haze = Ink.Of(world.HazeCol); if (world.Kind is not ("desert" or "swamp" or "gas") || haze.Y < Math.Min(haze.X, haze.Z)) return Basis.Identity;
        return world.Kind == "swamp" ? Swamp(haze) : world.Kind == "desert" ? Sand(Warm(haze) ? haze : Ink.Of(world.Pal[1])) : Warm(haze) ? Cream(haze) : Cool(haze, Ink.Of(world.Pal[2]), SpaceDye.Strong(Ink.Of(world.Pal[0])));
    }
    static bool Warm(Vector3 c) => c.X >= c.Y && c.Y >= c.Z;
    static float Light(Vector3 c) => c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f));
    static Vector3 To(Vector3 was, float much, float r, float g, float b, float top = 0.5f) => SpaceHome.Tone(new Vector3(r, g, b), much * Light(was), top);
    /// <summary>The hue of a warm one is held between two others: nearer to red it is the enemy's, nearer to green a swamp's.</summary>
    static Vector3 Held(Vector3 c) => c with { Y = c.Z + Math.Clamp(c.Y - c.Z, 0.50f * (c.X - c.Z), 0.74f * (c.X - c.Z)) };
    /// <summary>What the sun falls on, what it does not reach, and the gas round the star. A darker haze gives darker clouds.</summary>
    static Basis Clouds(Vector3 haze, Vector3 lit, Vector3 shade, Vector3 star, float dim = 1) => SpaceDye.Of((Rosiest, lit * (dim * (0.72f + 0.40f * Math.Min(1, Light(haze) / 0.70f)) * Light(Rosiest) / Light(lit))), (Violets, shade), (Teals, star));
    static Basis Warmly(Vector3 haze, Vector3 lit) => Clouds(haze, Held(lit), To(Violets, 1.15f, 0.37f, 0.388f, 0.435f), To(Teals, 0.55f, 0.62f, 0.80f, 0.78f)); // slate in the shade
    static Basis Cream(Vector3 haze) => Warmly(haze, SpaceHome.Tone(haze, 1, 0.44f));
    static Basis Sand(Vector3 haze) { var plain = new Vector3(1, 0.80f, 0.42f); var own = SpaceHome.Calm(haze, 0.66f); /* not Tone: it lets no warm colour be stronger than 0.5 */ return Warmly(haze, (plain / Light(plain)).Lerp(own / Light(own), 0.72f)); }
    static Basis Swamp(Vector3 haze) => SpaceDye.Of((Rosiest, SpaceHome.Tone(haze, 1, 0.5f).Lerp(SpaceHome.Tone(new Vector3(0.52f, 0.80f, 0.50f), 1, 0.58f), 0.6f) * 0.76f * Light(Rosiest)), (Violets, To(Violets, 1.05f, 0.22f, 0.40f, 0.36f)), (Teals, To(Teals, 0.55f, 0.80f, 0.86f, 0.50f)));
    /// <summary>A cool giant stays a coloured nebula. It needs two hues, as the first drawing has rose and violet, or lit and shaded cloud are one grey: the lit side is the giant's own haze with a little of its bands, made stronger; the shade is petrol under a green one or a pale blue one and indigo under a deep blue one, so that no two of them look alike.</summary>
    static Basis Cool(Vector3 haze, Vector3 bands, float deep)
    {
        float blue = Mathf.SmoothStep(-0.10f, 0.20f, (haze.Z - haze.Y) / Math.Max(haze.X, Math.Max(haze.Y, haze.Z))), indigo = blue * Mathf.SmoothStep(0.54f, 0.77f, deep);
        var own = (haze / Light(haze)).Lerp(bands / Light(bands), 0.35f); own = SpaceHome.Tone(SpaceDye.Stronger(own, 1.3f * SpaceDye.Strong(own)), 1, Mathf.Lerp(0.44f, 0.58f, blue)); // a green as strong as the blue is lime
        var shade = new Vector3(0.10f, 0.34f, 0.36f + 0.06f * blue).Lerp(new Vector3(0.28f, 0.25f, 0.85f), indigo);
        return Clouds(haze, own, SpaceHome.Tone(shade, 1.10f * Light(Violets), 0.68f), To(Teals, 0.85f, 0.80f, 0.78f, 0.80f), 0.85f);
    }
    /// <summary>What the gas round the star has of its own beside the dye: it is blue over sand and over a cream giant, a dusty rose over a cool one (gas is dark, and every dark yellow is brown). It must not go through <see cref="Dye"/>: the sun, the rocks, the planet, the skin of the walls and the pale clouds all hold a share of the star's ink; a blue one takes the warmth out of the sand and a rose one makes the stones pink.</summary>
    static Vector3 Star(PlanetLook world, Basis dye) => dye == Basis.Identity || world.Kind == "swamp" ? Vector3.Zero : (world.Kind == "gas" && !Warm(Ink.Of(world.HazeCol)) ? To(Teals, 0.85f, 0.80f, 0.42f, 0.78f) : To(Teals, 0.72f, 0.34f, 0.72f, 0.88f, 0.60f)) - dye * Teals;
    /// <summary>On the chart the star has its own colour too.</summary>
    public override Basis ChartDye(PlanetLook world) { var dye = Dye(world); var own = Star(world, dye); return own == Vector3.Zero ? dye : SpaceDye.Of((Rosiest, dye * Rosiest), (Violets, dye * Violets), (Teals, dye * Teals + own)); }
    /// <summary>Sand looks like sand where the sun falls on it; a world of ash stays ash.</summary>
    public override float Sunny(PlanetLook world) => world.Kind == "desert" ? Mathf.SmoothStep(0.28f, 0.46f, SpaceDye.Strong(Dye(world) * Rosiest)) : 0;
    protected override ImageTexture[] Paint() => [SkyNoise.Paint(1536, 1536, false, Behind), Cloud()];
    public override void More(Node3D root, SpaceSeen seen) { var sky = Whole(root, seen, "Maps/veil_sky"); sky.Put("paint_map", Pictures[0]); sky.Put("wall_map", Pictures[1]); sky.Put("reach", Reach); sky.Put("born", Born); if (seen.Over is { } world) { var dye = Dye(world); sky.Put("dye", dye); sky.Put("star_own", Star(world, dye)); } }
}
