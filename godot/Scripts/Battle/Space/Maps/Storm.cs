using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Storm: over the cloud tops of a giant, and the sun goes down over it. Two rings of cloud turn round the eye of a storm, day on the left, a last rose light, night with lightning on the right; the dark of the eye stands behind the fight, thunderheads stand up through the ships' plane in two long walls.</summary>
public sealed class Storm : SkyPlace
{
    public override string Id => "storm";
    public override string Title => "The Storm";
    public override string Words => "Two cloud walls, one channel, and lightning far below.";
    public override SunLook Sun => new() { From = 302, Up = 21, Colour = new(1.0f, 0.91f, 0.80f), Strength = 1.1f, Above = new(0.150f, 0.155f, 0.215f), Below = new(0.200f, 0.150f, 0.150f) };
    public override GasLook Gas => null; // the sky under it says it all; the sheet cost a third of the picture
    public override bool Pebbles => false;

    static CloudLook Head(int seed, float high, params (float X, float Z, float R)[] rounds) => new(rounds) { Form = CloudLook.Shape.Heap, Heads = CloudLook.Filled(rounds).Select(r => (r.X, r.Z, r.R * 1.05f)).ToArray(), Seed = seed, High = high, Hard = 2.5f, Coarse = 0.78f, Grain = 0.42f, Thick = 1.5f, Uneven = 0.55f, Sky = 1, Facing = 0.85f, Wind = new(0.24f, 0.30f), Loose = 1, Lightning = 4, Bolt = new(0.66f, 0.72f, 1.20f), Lit = new(0.80f, 0.67f, 0.58f), Edge = new(0.22f, 0.19f, 0.42f), Body = new(0.036f, 0.030f, 0.105f), Deep = new(0.0050f, 0.0048f, 0.0220f) };
    /// <summary>No pair: the west wall stands in the last sun, broken up into thunderheads of every height; the east wall lies behind it in the dusk, one long low bank that bends round the eye, dark, with a thin rose edge where some of that light still comes over. Each is torn the way the storm turns there.</summary>
    public override IEnumerable<CloudLook> Clouds() =>
    [
        Day(11, 620, (-3500, -3000, 480), (-2950, -2350, 760)), Day(19, 1050, (-2350, -1250, 900), (-2700, -500, 520)), Day(23, 360, (-2350, 150, 430), (-1850, 650, 560), (-1500, 1250, 400)), Day(31, 800, (-1500, 2250, 660), (-1950, 2850, 380)),
        Dusky(12, 400, (900, -2900, 380), (1500, -2350, 560), (2150, -1700, 640), (2600, -850, 700), (2800, 100, 640), (2700, 1000, 720), (2350, 1850, 560), (1950, 2600, 430)) with { Tops = [1.4f, 1.7f, 0.9f, 0.6f, 1.1f, 0.8f, 0.55f, 0.4f], Uneven = 0.35f, Lightning = 5 },
    ];
    static CloudLook Day(int seed, float high, params (float X, float Z, float R)[] rounds) => Head(seed, high, rounds) with { Lit = new(1.10f, 0.84f, 0.62f), Edge = new(0.255f, 0.180f, 0.300f), Body = new(0.0300f, 0.0265f, 0.0950f), Deep = new(0.0042f, 0.0042f, 0.0200f), Coarse = 0.82f, Hard = 1.9f, Rim = 0.45f, Ragged = 2.0f, Wind = new(0.60f, -0.62f) };
    static CloudLook Dusky(int seed, float high, params (float X, float Z, float R)[] rounds) => Head(seed, high, rounds) with { Lit = new(0.56f, 0.27f, 0.46f), Edge = new(0.060f, 0.046f, 0.145f), Body = new(0.0150f, 0.0180f, 0.0660f), Deep = new(0.0022f, 0.0028f, 0.0140f), Coarse = 0.95f, Hard = 1.9f, Rim = 1, Ragged = 2.4f, Sky = 0.7f, Wind = new(-0.50f, 0.70f) };

    /// <summary>The two walls are the thick spots of the storm round them: from the outer side of each, two arms wind out into the ring, as the storm turns. None crosses the channel: under the ships lies only the dark of the eye.</summary>
    public override IEnumerable<VeilLook> Veils() =>
    [
        Arm(1, 0, 0.2f, (-10500, 1500, 1900), (-7600, -2100, 1500), (-4700, -3500, 1150), (-2900, -3300, 800)) with { From = 0.7f, To = 1.8f }, // from the west to the head of the west wall
        Arm(2, 0.2f, 0, (-1900, 2500, 800), (-3300, 3600, 1000), (-5600, 3900, 1300), (-8200, 2400, 1700), (-10500, -1500, 1900)) with { From = 1.8f, To = 0.7f }, // out of its foot and back to the west
        Arm(3, 1, 0.3f, (10500, 1200, 1900), (7600, 4400, 1600), (4900, 4500, 1200), (2500, 2300, 850)) with { From = 0.7f, To = 1.8f }, // from the east into the foot of the east wall
        Arm(4, 0.4f, 1, (1500, -2700, 800), (2700, -4600, 1000), (5000, -5200, 1300), (7800, -4000, 1700), (10500, -900, 1900)) with { From = 1.8f, To = 0.7f }, // off its head and back to the east
    ];
    static VeilLook Arm(int seed, float hue, float hueTo, params (float X, float Z, float Wide)[] way) => new(way) { Seed = seed, HueFrom = hue, HueTo = hueTo, Folds = 0.22f, Torn = 0.45f };
    public override VeilInk Veiled => new(new(0.54f, 0.51f, 0.64f), new(0.42f, 0.27f, 0.50f), new(0.014f, 0.018f, 0.058f), 0.54f, 0.05f, 1);

    // ---------------------------------------------------------------- the deck of cloud: kilometres, x right, z towards a camera at 0 degrees
    static readonly Vector2 Under = new(0, -4.5f); /* the deck lies so far below that one sees it shifted: moved away from the camera so much that the dark of the eye stands behind the fight */
    const float Dusk = 17; /* so many kilometres beyond the middle the sun touches the horizon */
    const float Span = 88, Tall = 9.0f, Wide = 15.0f, Wall = 7.2f; const int Flow = 704; public static readonly Vector2 Eye = new(1.2f, -0.9f); // the eye lies under the whole field: how far it is to its rim, and from the rim to its floor
    static readonly (Vector2 At, float R, float Turn)[] Whirls = [(new(-13.5f, 9.5f), 1.7f, -1.0f), (new(-7.2f, 11.2f), 1.5f, -1.0f), (new(-1.0f, 10.4f), 1.9f, -1.1f), (new(5.6f, 11.8f), 1.4f, -0.9f), (new(11.8f, 10.6f), 1.7f, -1.0f), (new(18.5f, 1.0f), 2.8f, 0.9f), (new(-17.5f, -3.0f), 2.4f, 1.0f), (new(-21, -17), 3.2f, -0.9f), (new(20, -21), 3.0f, 0.9f), (new(-9, 24), 3.4f, 1.0f), (new(16, 24), 2.6f, -1.0f), (new(27, 12), 2.4f, -1.0f), (new(-27, 14), 2.8f, 0.9f)];

    static Vector2[] Winds()
    {
        var psi = new float[(Flow + 1) * (Flow + 1)]; var v = new Vector2[Flow * Flow]; float cell = Span / Flow;
        Parallel.For(0, Flow + 1, j => { for (int i = 0; i <= Flow; i++) { float x = i * cell - Span / 2, z = j * cell - Span / 2; psi[j * (Flow + 1) + i] = 7.5f * SkyNoise.Layers(x * 0.13f, z * 0.17f, 4.4f, 3) + 1.9f * SkyNoise.Layers(x * 0.55f, z * 0.62f, 8.8f, 3); } });
        Parallel.For(0, Flow, j =>
        {
            for (int i = 0; i < Flow; i++)
            {
                int k = j * (Flow + 1) + i; var p = new Vector2((i + 0.5f) * cell - Span / 2, (j + 0.5f) * cell - Span / 2); float far = (p - Eye).Length(), calm = 1 - MathF.Exp(-far * far / 260);
                var w = new Vector2((psi[k + Flow + 1] - psi[k]) / cell, -(psi[k + 1] - psi[k]) / cell) * (0.25f + 0.75f * calm); w.X += calm * (1.15f * MathF.Sin(p.Y * 0.27f + 0.9f) + 0.55f * MathF.Sin(p.Y * 0.66f + 2.0f));
                void Spin(Vector2 at, float r0, float turn, float reach) { var e = p - at; float r = e.Length(), u = r / r0; float s = turn * 2 * u / (1 + u * u) * (1 - SkyNoise.Step(reach * 0.45f, reach, r)); if (r > 1e-3f) w += new Vector2(-e.Y, e.X) / r * s; }
                Spin(Eye, 9.5f, 3.6f, 38); foreach (var (at, r, turn) in Whirls) Spin(at, r, turn * 1.5f, r * 4.2f); v[j * Flow + i] = w;
            }
        });
        return v;
    }
    static Vector2 Wind(Vector2[] v, float x, float z) { float a = Math.Clamp((x / Span + 0.5f) * Flow - 0.5f, 0, Flow - 1.01f), b = Math.Clamp((z / Span + 0.5f) * Flow - 0.5f, 0, Flow - 1.01f); int i = (int)a, j = (int)b; a -= i; b -= j; int k = j * Flow + i; var p = v[k] + (v[k + 1] - v[k]) * a; var q = v[k + Flow] + (v[k + Flow + 1] - v[k + Flow]) * a; return p + (q - p) * b; }

    /// <summary>Round heads side by side, 0 to 1: how a cloud looks that boils up.</summary>
    static float Puff(float x, float z, int seed)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z); float best = 0; for (int b = j - 1; b <= j + 1; b++) for (int a = i - 1; a <= i + 1; a++) { uint h = (uint)(a * 73856093 ^ b * 19349663 ^ seed * 83492791); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; float dx = a + 0.15f + 0.7f * (h & 255) / 255f - x, dz = b + 0.15f + 0.7f * (h >> 8 & 255) / 255f - z, r = 0.55f + 0.45f * (h >> 16 & 255) / 255f, d = 1 - (dx * dx + dz * dz) / (r * r); if (d > 0) best = Math.Max(best, MathF.Sqrt(d) * r); }
        return best;
    }

    static (ImageTexture Deck, ImageTexture Flow) Bake(Vector3 sun, int n)
    {
        var winds = Winds(); float[] high = new float[n * n], tone = new float[n * n], tint = new float[n * n];
        int c = n / 3 + 1; var from = new Vector2[c * c]; Parallel.For(0, c, j => { for (int i = 0; i < c; i++) { var q = new Vector2((float)i / (c - 1) - 0.5f, (float)j / (c - 1) - 0.5f) * Span; const float dt = 0.17f; for (int s = 0; s < 44; s++) { var w = Wind(winds, q.X, q.Y); q -= Wind(winds, q.X - w.X * dt * 0.5f, q.Y - w.Y * dt * 0.5f) * dt; } from[j * c + i] = q; } }); // where every cloud came from
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                float x = ((i + 0.5f) / n - 0.5f) * Span, z = ((j + 0.5f) / n - 0.5f) * Span, ci = (i + 0.5f) / n * (c - 1), cj = (j + 0.5f) / n * (c - 1); int i0 = Math.Min((int)ci, c - 2), j0 = Math.Min((int)cj, c - 2), k0 = j0 * c + i0; ci -= i0; cj -= j0; var q = from[k0].Lerp(from[k0 + 1], ci).Lerp(from[k0 + c].Lerp(from[k0 + c + 1], ci), cj);
                var e = new Vector2(x, z) - Eye; float far = e.Length(), round = MathF.Atan2(e.Y, e.X) / Mathf.Tau;
                float bend = SkyNoise.Layers(q.X * 0.11f, q.Y * 0.16f, 1.1f, 4) - 0.5f, band = 0.5f + 0.36f * MathF.Sin(q.Y * 0.47f + 5 * bend + 0.6f) + 0.24f * MathF.Sin(q.Y * 1.13f + 7 * bend), broad = SkyNoise.Layers(q.X * 0.34f, q.Y * 0.50f, 7.3f, 3), rough = SkyNoise.Layers(q.X * 0.55f, q.Y * 0.75f, 2.3f, 6, 0.55f), hair = SkyNoise.Threads(q.X * 0.7f, q.Y * 1.0f, 6.1f, 6, 0.55f);
                float cool = SkyNoise.Step(0.33f, 0.70f, 0.55f * SkyNoise.Layers(q.X * 0.10f, q.Y * 0.21f, 9.4f, 3) + 0.35f * band + 0.35f * (rough - 0.35f) - 0.02f); // whole rivers of cold air between the warm ones
                float herd = SkyNoise.Step(0.40f, 0.66f, SkyNoise.Layers(x * 0.13f, z * 0.13f, 3.7f, 3) + 0.10f * MathF.Exp(-(far - Wide - 2.5f) * (far - Wide - 2.5f) / 9)), heap = 0; { float a = Puff(x * 0.42f + 0.5f * rough, z * 0.42f + 0.5f * broad, 1), b2 = Puff(x * 1.05f + 0.5f * rough, z * 1.05f, 2), c3 = Puff(x * 2.6f + 0.3f * rough, z * 2.6f, 3); heap = Math.Clamp((0.72f + 0.60f * herd) * (0.60f * a + 0.34f * b2 * (0.4f + 0.6f * a) + 0.10f * c3) - 0.12f, 0, 1); } // herds of round heads, everywhere some
                float t = Math.Clamp(0.34f * band + 0.30f * (rough - 0.5f) + 0.05f * (hair - 0.25f) + 0.22f + 0.62f * heap, 0, 1), h = 0.70f + 0.10f * (SkyNoise.Layers(x * 0.24f, z * 0.24f, 8.1f, 4) - 0.5f) + 0.20f * heap; cool *= 1 - 0.5f * SkyNoise.Step(0.10f, 0.55f, heap); // what has been drawn out into bands has colour but no edges: with edges it would be stone
                float ox = 0.5f * (SkyNoise.Layers(x * 0.12f, z * 0.12f, 4.9f, 2) - 0.5f), oz = 0.5f * (SkyNoise.Layers(x * 0.12f, z * 0.12f, 6.7f, 2) - 0.5f), wide_ = Puff(x * 0.11f + ox, z * 0.11f + oz, 21), heads = Puff(x * 0.60f + 2 * ox, z * 0.60f + 2 * oz, 23);
                float lumps = 0.17f * Puff(x * 0.26f + ox, z * 0.26f + oz, 22) + 0.085f * heads + 0.040f * Puff(x * 1.4f + 3 * ox, z * 1.4f + 3 * oz, 24) + 0.018f * Puff(x * 3.1f + 5 * ox, z * 3.1f + 5 * oz, 25); // heads on heads, each as high as it is wide
                // the eye: a well that goes down in ledges which wind round it, torn at every rim; its floor lies in the dark and turns
                float into = Math.Clamp((Wide - far + 2.6f * (SkyNoise.Layers(x * 0.17f, z * 0.17f, 5.2f, 2) - 0.5f) - 1.6f * (heads - 0.45f)) / Wall, 0, 1), turn = into * 4 + 2 * round + 0.8f * (broad - 0.5f), part = turn - MathF.Floor(turn), ledge = Math.Clamp(into + (SkyNoise.Step(0.40f, 1.0f, part) - part) / 4 * SkyNoise.Step(0, 0.15f, into) * SkyNoise.Step(1, 0.8f, into), 0, 1), rim = MathF.Exp(-(far - Wide - 0.8f) * (far - Wide - 0.8f) / 3.5f);
                if (far > Wide - 4)
                { // outside the wall round the eye the storm turns in two long arms: along them stand towers, big ones with smaller ones on their shoulders; between them the cloud lies low, small and in the shadow of the others
                    float sweep = 2 * round - 2.3f * MathF.Log(Math.Max(far, 8) / Wide) + 0.55f * (SkyNoise.Layers(x * 0.07f, z * 0.07f, 12.7f, 2) - 0.5f) + 0.10f, along = sweep - MathF.Floor(sweep), arm = SkyNoise.Step(0.02f, 0.50f, along) * SkyNoise.Step(1.0f, 0.55f, along);
                    float shoulder = MathF.Exp(-(far - Wide) * (far - Wide) / (10 + 26 * arm)), grown = SkyNoise.Step(0.36f, 0.60f, SkyNoise.Layers(x * 0.08f, z * 0.08f, 15.1f, 2)), much = Math.Max(arm, shoulder * (0.55f + 0.45f * grown));
                    float low = 0.27f + 0.35f * lumps, there = Math.Max(low, 0.10f + 0.40f * much + 0.08f * shoulder + 0.30f * arm * grown * wide_ + 1.15f * lumps), near = SkyNoise.Step(Wide + 0.5f, Wide - 3, far);
                    h = h * near + there * (1 - near); t = t * near + (1 - near) * Math.Clamp(0.16f + 0.12f * band + 0.30f * arm * grown * wide_ + 1.5f * lumps * (0.3f + 0.7f * much) + 0.10f * shoulder, 0, 1);
                }
                h += 0.08f * rim; h = Math.Max(h * (1 - ledge) + ledge * (0.03f + 0.07f * rough + 0.05f * heap) + 0.55f * ledge * (1 - ledge) * (heap - 0.30f), 0.01f); t = t * (1 - 0.45f * ledge) + 0.30f * ledge * SkyNoise.Step(0.35f, 0.75f, rough) + 0.10f * rim;
                int k = j * n + i; high[k] = h < 0.75f ? Math.Max(h, 0) : 0.75f + 0.25f * (1 - MathF.Exp((0.75f - h) / 0.25f)); tone[k] = Math.Clamp(t, 0, 1); tint[k] = Math.Clamp(cool + ledge * 1.4f, 0, 1);
            }
        });
        // the sun in it: a cloud is no stone. Light goes into it and grows less with every kilometre of cloud it has come through, so heads glow on the sun's side and grow dark away from it, and thin edges shine
        float px = Span / n, run = 1 / MathF.Sqrt(sun.X * sun.X + sun.Z * sun.Z), dx = sun.X * run, dz = sun.Z * run, rise = sun.Y * run * 0.80f; var lit = new float[n * n];
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                float climb = rise * Math.Clamp(1 + (((i + 0.5f) * px - Span / 2) * dx + ((j + 0.5f) * px - Span / 2) * dz) / Dusk, -0.10f, 1.5f), from0 = high[j * n + i] * Tall - 0.20f, through = 0, was = 0; // the giant is round: the farther from the sun, the lower it stands, and there it has gone down
                for (int s = 1; s <= 26 && through < 7; s++) { float d = 0.07f * s * (1 + s * 0.16f); int a = Math.Clamp(i + (int)(dx * d / px), 0, n - 1), b = Math.Clamp(j + (int)(dz * d / px), 0, n - 1); through += (d - was) * Math.Clamp((high[b * n + a] * Tall - from0 - climb * d) / 0.45f, 0, 1); was = d; }
                lit[j * n + i] = 0.72f * MathF.Exp(-1.15f * through) + 0.28f * MathF.Exp(-0.28f * through);
            }
        });
        int At(float u, float v) => Math.Clamp((int)(v * n), 0, n - 1) * n + Math.Clamp((int)(u * n), 0, n - 1);
        return (SkyNoise.Paint(n, n, false, (u, v) => { int k = At(u, v); return new(high[k], tone[k], lit[k], tint[k]); }), SkyNoise.Paint(Flow, Flow, true, (u, v) => { var w = winds[Math.Clamp((int)(v * Flow), 0, Flow - 1) * Flow + Math.Clamp((int)(u * Flow), 0, Flow - 1)]; return new(w.X, w.Y, 0, 0); }));
    }

    /// <summary>The storm of a system's own giant: each step from shade to crest stays as dark as it is, its colour comes from the giant's belts; the shade leans to blue, as shade does. The floor of the eye takes what lies farthest from the belts' colour,
    /// so that it still reads as another depth. A world that is no giant has white weather, and its sea or its ground in the eye.</summary>
    static void Deck(ShaderMaterial sky, PlanetLook l)
    {
        Vector3 C(int i) => Ink.Of(l.Pal[i]); static Vector3 To(Vector3 a, Vector3 b, float t) => SpaceHome.Tone(SpaceHome.Calm(a, 0.42f), 1).Lerp(SpaceHome.Tone(b, 1), t); var blue = new Vector3(0.22f, 0.26f, 1.0f); var haze = Ink.Of(l.HazeCol); bool gas = l.Kind == "gas";
        Vector3 belt = gas ? C(0) : haze, dark = gas ? C(2) : haze, light = gas ? C(3) : Vector3.One, other = gas ? C(1) : Vector3.One;
        sky.Put("warm_0", SpaceHome.Tone(To(dark, blue, 0.50f), 0.021f)); sky.Put("warm_1", SpaceHome.Tone(To(dark, blue, 0.22f), 0.095f)); sky.Put("warm_2", SpaceHome.Tone(To(belt, light, 0.25f), 0.32f)); sky.Put("warm_3", SpaceHome.Tone(To(light, new Vector3(1.02f, 0.86f, 0.66f), 0.35f), 0.86f, 0.40f));
        sky.Put("cold_0", SpaceHome.Tone(To(dark, blue, 0.70f), 0.0155f)); sky.Put("cold_1", SpaceHome.Tone(To(haze, blue, 0.45f), 0.067f)); sky.Put("cold_2", SpaceHome.Tone(To(other, blue, 0.20f), 0.25f)); sky.Put("cold_3", SpaceHome.Tone(To(light, Vector3.One, 0.5f), 0.80f, 0.35f));
        var teal = new Vector3(0.014f, 0.090f, 0.104f); Vector3 deep = teal; if (gas) { float Off(Vector3 c) { var a = SpaceHome.Tone(c, 1, 1); var b = SpaceHome.Tone(belt, 1, 1); return (a - b).Length(); } deep = new[] { C(4), dark, haze, teal }.MaxBy(Off); } else deep = C(l.Sea > 0.2 ? 0 : 1);
        var floor = To(deep, teal, gas ? 0.35f : 0.1f); sky.Put("floor_0", SpaceHome.Tone(floor, 0.0052f, 0.88f)); sky.Put("floor_1", SpaceHome.Tone(floor, 0.075f, 0.86f));
    }
    protected override ImageTexture[] Paint() { var (deck, flow) = Bake(Sun.Way, 2560); return [deck, flow]; }
    public override void More(Node3D root, SpaceSeen seen)
    {
        var sky = Whole(root, seen, "Maps/storm_sky"); sky.Put("deck_map", Pictures[0]); sky.Put("flow_map", Pictures[1]); sky.Put("span", Span); sky.Put("tall", Tall); sky.Put("dusk", Dusk); sky.Put("deck_at", Under);
        var walls = Clouds().SelectMany(c => (seen.Wide ? c.Wide() : c).Rounds).Select(c => { var at = seen.Sky.Transposed() * new Vector3(c.X, 0, c.Z); return new Vector3(at.X, at.Z, c.R) / 1000; }).ToArray(); sky.Put("walls_map", Around(walls)); sky.Put("walls_span", Round); if (seen.Over is { } giant) Deck(sky, giant);
        Flashes(sky, seen, Deep);
    }

    const float Round = 24;
    /// <summary>How far every place under the field lies outside the thick clouds, in kilometres: their towers' shadow goes down into the eye by it.</summary>
    static ImageTexture Around(Vector3[] walls) => SkyNoise.Paint(192, 192, true, (u, v) =>
    {
        var p = new Vector2(u - 0.5f, v - 0.5f) * Round; float best = 1e3f;
        foreach (var w in walls) { float e = (p - new Vector2(w.X, w.Y)).Length() - 0.86f * w.Z, k = Math.Clamp(0.5f + (best - e) * 2, 0, 1); best += (e - best) * k - k * (1 - k) * 0.25f; }
        return new(best, 0, 0, 0);
    });

    /// <summary>Lightning far down in the clouds: up to three places that light up from below at a moment (kilometres, brightness).</summary>
    public static Vector3 Deep(int k, float t)
    {
        float every = k == 0 ? 4.7f : 9 + 3.7f * k; int n = (int)MathF.Floor(t / every); float R(int i) => SpaceLook.Hash(n, i, 700 + k); float age = t - (n + 0.7f * R(1)) * every; if (age < 0 || age > 2.4f) return default;
        float b = k == 0 ? Strokes(age, R) : SkyNoise.Step(0, 0.35f, age) * MathF.Exp(-2.6f * MathF.Max(0, age - 0.35f)) * (0.70f + 0.30f * MathF.Sin(age * 23 + 9 * R(2))); // in the night it wakes slowly inside a cloud, so that nobody takes it for a shot
        float w = k == 0 ? R(20) * Mathf.Tau : 0.05f + 1.5f * (R(20) - 0.5f), r = k == 0 ? 8.5f * MathF.Sqrt(R(21)) : 14 + 6 * R(21); return new(Eye.X + r * MathF.Cos(w), Eye.Y + r * MathF.Sin(w), b); // one in the eye, two out in the towers on the night's side
    }
}
