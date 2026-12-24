using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Veil: inside a coloured nebula. Thick clouds of every shape, lit from within by the stars that are being born in them.</summary>
public sealed class Veil : SkyPlace
{
    public override string Id => "veil";
    public override string Title => "The Veil";
    public override string Words => "Six thick clouds and hardly a rock. Who hides sees nothing; who fires first is seen.";
    public override SunLook Sun => new() { From = 322, Up = 24, Colour = new(1.0f, 0.93f, 0.92f), Above = new(0.085f, 0.070f, 0.115f), Below = new(0.120f, 0.045f, 0.080f) };
    public override GasLook Gas => new() { Deep = new(0.0060f, 0.0022f, 0.0060f), Middle = new(0.022f, 0.0070f, 0.0190f), Bright = new(0.120f, 0.036f, 0.070f), Open = 0.90f, Amount = 0.32f, Shore = 0.10f, Veils = 0, Seed = 4 };
    public override bool Pebbles => false;

    static readonly Vector3 Rose = new(1.0f, 0.30f, 0.46f), Teal = new(0.22f, 0.95f, 0.88f), Violet = new(0.62f, 0.34f, 1.0f), White = new(1.0f, 0.86f, 0.84f);
    static CloudLook Pink(params (float X, float Z, float R)[] rounds) => new(rounds) { Form = CloudLook.Shape.Wisp, Lit = new(0.42f, 0.105f, 0.13f), Edge = new(0.30f, 0.10f, 0.26f), Body = new(0.030f, 0.0085f, 0.022f), Deep = new(0.005f, 0.0018f, 0.0065f), Coarse = 0.40f, Hard = 0.95f, Thick = 0.75f };
    static CloudLook Purple(params (float X, float Z, float R)[] rounds) => Pink(rounds) with { Lit = new(0.25f, 0.105f, 0.30f), Edge = new(0.10f, 0.17f, 0.30f), Body = new(0.017f, 0.0085f, 0.032f), Deep = new(0.0035f, 0.0020f, 0.0090f) };
    static CloudLook Green(params (float X, float Z, float R)[] rounds) => Pink(rounds) with { Lit = new(0.13f, 0.27f, 0.23f), Edge = new(0.15f, 0.12f, 0.27f), Body = new(0.0070f, 0.022f, 0.024f), Deep = new(0.0018f, 0.0052f, 0.0080f) };
    public override IEnumerable<CloudLook> Clouds() =>
    [
        // the bank: long and low, across the way in from the south
        Pink((-3350, 1500, 520), (-2550, 1250, 700), (-1700, 1350, 620), (-950, 1050, 560), (-250, 1200, 400)) with { Seed = 1, High = 230, Uneven = 0.5f, Stars = [new(-2300, 1200, 60, White, 1100)], Lightning = 4 },
        // the horseshoe: open to the east, one can lie in it
        Purple((2050, -2250, 480), (1250, -2350, 620), (620, -1700, 640), (640, -900, 560), (1300, -420, 480), (1980, -560, 330)) with { Seed = 2, High = 330, Stars = [new(760, -1500, 40, Violet, 1000)], Lightning = 5 },
        // the tower: high, steep and dense
        Green((-4150, -2700, 980), (-3650, -3350, 640), (-4700, -3250, 560)) with { Seed = 3, High = 560, Coarse = 0.5f, Hard = 1.3f, Uneven = 0.15f, Stars = [new(-4100, -2750, 180, Teal, 1300, 0.6f)] },
        // the torn one, with a hole in it
        Pink((4300, 1250, 620), (4950, 1900, 560), (4800, 2800, 640), (3950, 3200, 560), (3250, 2750, 480), (3350, 1850, 420)) with { Seed = 4, High = 300, Hard = 0.8f, Thick = 0.62f, Uneven = 0.5f, Stars = [new(4120, 2250, -120, White, 1500, 1)] },
        // two that nearly touch: a small dense one and its paler sister
        Purple((-650, 4250, 640), (-150, 3850, 420)) with { Seed = 5, High = 380, Hard = 1.6f, Thick = 1.2f, Coarse = 0.55f, Stars = [new(-600, 4200, 100, Rose, 700)] },
        Green((1150, 4650, 520), (1750, 4950, 440), (2250, 5350, 300)) with { Seed = 6, High = 260 },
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

    protected override ImageTexture[] Paint() => [SkyNoise.Paint(2560, 2560, false, Nebula)];
    public override void More(Node3D root, SpaceSeen seen) { var sky = Whole(root, seen, "Maps/veil_sky"); sky.SetShaderParameter("paint_map", Pictures[0]); sky.SetShaderParameter("reach", Reach); }
}
