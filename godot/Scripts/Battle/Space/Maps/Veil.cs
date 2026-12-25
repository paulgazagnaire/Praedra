using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Veil: inside a coloured nebula. Thick clouds of every shape, lit from within by the stars that are being born in them.</summary>
public sealed class Veil : SkyPlace
{
    public override string Id => "veil";
    public override string Title => "The Veil";
    public override string Words => "Six thick clouds to hide in. Firing gives you away.";
    public override SunLook Sun => new() { From = 322, Up = 24, Colour = new(1.0f, 0.76f, 0.79f), Above = new(0.085f, 0.062f, 0.115f), Below = new(0.120f, 0.040f, 0.080f), Fill = new(0.08f, 0.44f, 0.41f) }; // rose from the sun's side, teal from the other
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture
    public override bool Pebbles => false;

    static readonly Vector3 Rose = new(1.0f, 0.30f, 0.46f), Teal = new(0.22f, 0.95f, 0.88f), Violet = new(0.62f, 0.34f, 1.0f), White = new(1.0f, 0.86f, 0.84f);
    static CloudLook Pink(params (float X, float Z, float R)[] rounds) => new(rounds) { Heads = CloudLook.Filled(rounds), Form = CloudLook.Shape.Heap, Wind = Wind, Lit = new(0.40f, 0.110f, 0.195f), Edge = new(0.30f, 0.10f, 0.26f), Body = new(0.051f, 0.0145f, 0.0374f), Deep = new(0.0075f, 0.0027f, 0.0098f), Coarse = 0.95f, Grain = 0.35f, Hard = 2.4f, Thick = 1.2f };
    static CloudLook Purple(params (float X, float Z, float R)[] rounds) => Pink(rounds) with { Lit = new(0.25f, 0.105f, 0.30f), Edge = new(0.10f, 0.17f, 0.30f), Body = new(0.029f, 0.0145f, 0.0544f), Deep = new(0.0053f, 0.0030f, 0.0135f) };
    static CloudLook Green(params (float X, float Z, float R)[] rounds) => Pink(rounds) with { Lit = new(0.13f, 0.27f, 0.23f), Edge = new(0.15f, 0.12f, 0.27f), Body = new(0.0119f, 0.0374f, 0.0408f), Deep = new(0.0027f, 0.0078f, 0.0120f) };
    static readonly Vector2 Wind = new Vector2(0.71f, 0.38f); // one wind for all of them: it blew the hollows open and tears at the clouds
    public override IEnumerable<CloudLook> Clouds() =>
    [
        // the bank: two strands with holes between them, across the way in from the south; the lower one trails off over 3 km
        Pink((-3500, 1050, 420), (-2850, 820, 560), (-2080, 900, 500), (-1380, 800, 400), (-820, 1000, 280), (-3050, 1950, 340), (-2350, 2060, 430), (-1600, 1960, 380), (-1000, 1880, 420), (-300, 1960, 330), (350, 2220, 250), (900, 2490, 180), (1420, 2740, 120)) with { Seed = 1, High = 230, Uneven = 0.5f, Stars = [new(-2300, 1200, 60, White, 1100)], Lightning = 4 },
        // the horseshoe: open to the east, one can lie in it
        Purple((2050, -2350, 370), (1400, -2480, 500), (740, -2000, 540), (430, -1300, 480), (760, -620, 460), (1400, -260, 400), (2020, -60, 270), (2680, -2050, 230), (3200, -1780, 150)) with { Seed = 2, High = 330, Stars = [new(760, -1500, 40, Violet, 1000)], Lightning = 5 },
        // the tower: high, steep and dense
        Green((-4550, -3150, 560), (-3900, -2800, 700), (-4550, -2350, 420), (-3350, -2250, 400), (-3900, -3520, 380), (-2820, -1980, 240)) with { Heads = [], Seed = 3, High = 560, Coarse = 0.75f, Hard = 2.6f, Uneven = 0.35f, Stars = [new(-4000, -2750, 180, Teal, 1300, 0.6f)] },
        // the torn one, with a hole in it
        Pink((4080, 1200, 470), (4720, 1480, 430), (5150, 2100, 520), (4950, 2850, 420), (4180, 3300, 260), (3420, 1560, 330), (3080, 2060, 210), (5760, 2560, 300), (6260, 2880, 190)) with { Seed = 4, High = 300, Hard = 2.1f, Thick = 0.9f, Uneven = 0.5f, Stars = [new(4250, 2250, -120, White, 1500, 1)] },
        // a small dense one, and its paler sister that the wind has drawn out to a tail
        Purple((-720, 4120, 500), (-1180, 4340, 310), (-260, 4020, 350), (180, 4300, 210)) with { Seed = 5, High = 380, Hard = 3, Thick = 1.5f, Coarse = 0.9f, Stars = [new(-600, 4200, 100, Rose, 700)] },
        Green((1000, 4700, 420), (1500, 4860, 390), (2020, 5060, 330), (2520, 5300, 260), (3020, 5560, 190), (3500, 5820, 130)) with { Seed = 6, High = 260 },
    ];

    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= [.. Four()];
    static IEnumerable<SpaceBody> Four()
    {
        yield return new SpaceBody(SpaceForms.Rock(41, 44, new Vector3(1.2f, 0.75f, 0.85f)), BodyStuff.Stone, new Vector3(-2450, -60, -950), 420, new Vector3(0.2f, 0.7f, 0.15f));
        yield return new SpaceBody(SpaceForms.Rubble(12, 36), BodyStuff.Rubble, new Vector3(2700, -40, 650), 300, new Vector3(-0.1f, 2.1f, 0.3f)) { Kind = "medium" };
        yield return new SpaceBody(SpaceForms.Rock(55, 32, new Vector3(1.0f, 0.8f, 0.9f)), BodyStuff.Stone, new Vector3(450, -20, 700), 170, new Vector3(0.6f, 1.2f, 0)) { Kind = "small" };
        yield return new SpaceBody(SpaceForms.Rock(73, 32, new Vector3(1.3f, 0.7f, 0.8f)), BodyStuff.Stone, new Vector3(-1500, -30, -4300), 210, new Vector3(0.1f, 2.6f, 0.4f)) { Kind = "small" };
    }

    const float Reach = 1.9f; // the painting reaches so many times its depth out from the point straight below
    // the hollows: where (in shares of the depth), how wide, how bright
    static readonly (Vector2 At, float R, float Bright)[] Hollows = [(new(-0.30f, -1.02f), 0.34f, 1), (new(0.62f, -0.50f), 0.16f, 0.7f), (new(-1.02f, 0.10f), 0.30f, 0.8f), (new(0.12f, 0.98f), 0.38f, 0.9f), (new(1.05f, 0.18f), 0.26f, 0.75f)];

    static Vector4 Nebula(float u, float v)
    {
        float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach; if (x * x + y * y > Reach * Reach * 1.3f) return Vector4.Zero;
        float wx = SkyNoise.Layers(x * 1.7f, y * 1.7f, 1.3f, 5) - 0.5f, wy = SkyNoise.Layers(x * 1.7f, y * 1.7f, 9.3f, 5) - 0.5f, px = x + 0.75f * wx, py = y + 0.75f * wy;
        float broad = SkyNoise.Layers(px * 1.5f, py * 1.5f, 3.1f, 5), fold = SkyNoise.Threads(px * 2.6f + 3, py * 2.6f, 6.2f, 6), fine = SkyNoise.Threads(px * 6.5f, py * 6.5f + 5, 2.2f, 5);
        float Dust(float a, float b) { float k = SkyNoise.Layers(a * 2.1f + 1.4f * wx, b * 2.1f + 1.4f * wy, 12.7f, 6, 0.55f); return SkyNoise.Step(0.50f, 0.66f, k); }
        float dust = Dust(px, py), rose = 0, teal = 0, open = 0, rim = 0;
        foreach (var (at, r0, bright) in Hollows)
        {
            float ex = px - at.X, ey = py - at.Y, far = MathF.Sqrt(ex * ex + ey * ey), r = far / r0; if (r > 4) continue; float near = MathF.Exp(-r * r * 0.55f) * bright;
            teal += near * (0.35f + 0.9f * broad); float s = (r - 1.05f) / 0.42f; rose += MathF.Exp(-s * s) * bright * (0.25f + 1.3f * fold); open = Math.Max(open, MathF.Exp(-r * r * 0.8f));
            float k = 0.03f / Math.Max(far, 0.03f); rim += Math.Clamp(dust - Dust(px - ex * k, py - ey * k), 0, 1) * bright / (0.6f + 0.5f * r * r);
        }
        rose += 0.55f * SkyNoise.Step(0.42f, 0.72f, broad) * (0.3f + 1.1f * fold); rose += 0.18f * fine * fold; dust *= 1 - 0.85f * open; rose = rose * (1 - 0.4f * open) + rim * 1.6f;
        return new(Math.Min(1, rose * 0.85f), Math.Min(1, teal), dust, Math.Clamp(broad * 1.3f - 0.25f, 0, 1));
    }

    /// <summary>The far wall: dust so thick that nothing shines through, over the whole east. r: how much, g: its rim in the light of the hollows, b: folds on it, a: which of the two colours the rim has.</summary>
    static Vector4 Wall(float u, float v)
    {
        float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach; if (x < -0.25f) return Vector4.Zero;
        float High(float a, float b) // how far one stands behind the wall's edge: great bays, and pillars that point at the light
        {
            float wx = SkyNoise.Layers(a * 2.2f, b * 2.2f, 21.3f, 4) - 0.5f, wy = SkyNoise.Layers(a * 2.2f, b * 2.2f, 27.1f, 4) - 0.5f, bay = SkyNoise.Layers(b * 0.9f + 3, 1.7f, 5.5f, 3) - 0.5f, pillar = SkyNoise.Threads(a * 0.55f + 0.5f * wx, b * 1.9f + 0.7f * wy, 14.2f, 3), fine = SkyNoise.Layers(a * 7 + 2 * wx, b * 7 + 2 * wy, 17.7f, 5) - 0.5f;
            return a - 0.40f + 0.55f * bay + 0.42f * (pillar - 0.30f) + 0.16f * fine + 0.10f * b;
        }
        float h = High(x, y); if (h < -0.06f) return Vector4.Zero; var to = (new Vector2(0.30f, -0.15f) - new Vector2(x, y)).Normalized() * 0.012f; float lit = Math.Clamp((h - High(x + to.X, y + to.Y)) / 0.012f * 0.45f, 0, 1), much = SkyNoise.Step(-0.015f, 0.05f, h);
        float rim = MathF.Exp(-Math.Max(h, 0) / 0.055f) * much * (0.45f + 0.75f * lit), fold = lit * MathF.Exp(-Math.Max(h, 0) / 0.30f); return new(much, Math.Min(1, rim), Math.Min(1, fold), SkyNoise.Step(-0.55f, 0.20f, y + 0.5f * (SkyNoise.Layers(x * 1.5f, y * 1.5f, 31.3f, 3) - 0.5f)));
    }

    /// <summary>Over a system its planet stands far down in the hollow, half drowned in the glow.</summary>
    protected override void Far(SpaceSky sky) { if (sky.Over != null) sky.Add(new SpacePlanet { Home = true, HomeBright = 0.32f, At = new Vector3(31000, -70000, -36000), Radius = 17500, NightLost = 1, Drowned = 0.8f }); }
    protected override ImageTexture[] Paint() => [SkyNoise.Paint(2560, 2560, false, Nebula), SkyNoise.Paint(1792, 1792, false, Wall)];
    public override void More(Node3D root, SpaceSeen seen) { var sky = Whole(root, seen, "Maps/veil_sky"); sky.Put("paint_map", Pictures[0]); sky.Put("wall_map", Pictures[1]); sky.Put("reach", Reach); }
}
