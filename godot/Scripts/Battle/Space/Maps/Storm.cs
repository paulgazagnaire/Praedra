using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The Storm: over the cloud tops of a giant. The eye of a storm turns under the field, bands rush by, thunderheads stand up through the ships' plane in two long walls.</summary>
public sealed class Storm : SkyPlace
{
    public override string Id => "storm";
    public override string Title => "The Storm";
    public override string Words => "Two walls of thundercloud with a channel between them. They hide a ship; they do not stop a shell.";
    public override SunLook Sun => new() { From = 302, Up = 21, Colour = new(1.0f, 0.90f, 0.78f), Above = new(0.105f, 0.092f, 0.120f), Below = new(0.150f, 0.100f, 0.090f) };
    public override GasLook Gas => new() { Deep = new(0.0100f, 0.0068f, 0.0078f), Middle = new(0.040f, 0.028f, 0.028f), Bright = new(0.150f, 0.108f, 0.092f), Open = 0.70f, Amount = 0.65f, Shore = 0.17f, Veils = 0, Seed = 7, Drift = 9 };
    public override bool Pebbles => false;

    static CloudLook Wall(params (float X, float Z, float R)[] rounds) => new(rounds) { Form = CloudLook.Shape.Tower, High = 470, Hard = 1.9f, Thick = 1.5f, Uneven = 0.45f, Lightning = 7, Bolt = new(0.86f, 0.80f, 1.0f), Lit = new(0.72f, 0.56f, 0.44f), Edge = new(0.42f, 0.27f, 0.24f), Body = new(0.040f, 0.024f, 0.032f), Deep = new(0.007f, 0.0042f, 0.0075f) };
    public override IEnumerable<CloudLook> Clouds() =>
    [
        Wall((-3350, -2950, 560), (-2850, -2250, 780), (-2600, -1350, 620), (-2050, -500, 900), (-1900, 500, 560), (-1350, 1350, 740), (-1150, 2150, 470)) with { Seed = 11 },
        Wall((1250, -2250, 500), (1500, -1450, 760), (1950, -550, 560), (2050, 350, 880), (2650, 1300, 640), (2850, 2250, 800), (3400, 3000, 520)) with { Seed = 12 },
    ];

    // ---------------------------------------------------------------- the deck of cloud: kilometres, x right, z towards a camera at 0 degrees
    const float Span = 88, Tall = 2.8f; const int Flow = 704; public static readonly Vector2 Eye = new(2.6f, -9.6f);
    static readonly (Vector2 At, float R, float Turn)[] Whirls = [(new(-13.5f, 9.5f), 1.7f, -1.0f), (new(-7.2f, 11.2f), 1.5f, -1.0f), (new(-1.0f, 10.4f), 1.9f, -1.1f), (new(5.6f, 11.8f), 1.4f, -0.9f), (new(11.8f, 10.6f), 1.7f, -1.0f), (new(18.5f, 1.0f), 2.8f, 0.9f), (new(-17.5f, -3.0f), 2.4f, 1.0f), (new(-21, -17), 3.2f, -0.9f), (new(20, -21), 3.0f, 0.9f), (new(-9, 24), 3.4f, 1.0f), (new(16, 24), 2.6f, -1.0f), (new(27, 12), 2.4f, -1.0f), (new(-27, 14), 2.8f, 0.9f)];

    static Vector2[] Winds()
    {
        var psi = new float[(Flow + 1) * (Flow + 1)]; var v = new Vector2[Flow * Flow]; float cell = Span / Flow;
        Parallel.For(0, Flow + 1, j => { for (int i = 0; i <= Flow; i++) { float x = i * cell - Span / 2, z = j * cell - Span / 2; psi[j * (Flow + 1) + i] = 7.5f * SkyNoise.Layers(x * 0.13f, z * 0.17f, 4.4f, 3) + 1.9f * SkyNoise.Layers(x * 0.55f, z * 0.62f, 8.8f, 3); } });
        Parallel.For(0, Flow, j =>
        {
            for (int i = 0; i < Flow; i++)
            {
                int k = j * (Flow + 1) + i; var p = new Vector2((i + 0.5f) * cell - Span / 2, (j + 0.5f) * cell - Span / 2); float far = (p - Eye).Length(), calm = 1 - MathF.Exp(-far * far / 110);
                var w = new Vector2((psi[k + Flow + 1] - psi[k]) / cell, -(psi[k + 1] - psi[k]) / cell) * (0.25f + 0.75f * calm); w.X += calm * (1.15f * MathF.Sin(p.Y * 0.27f + 0.9f) + 0.55f * MathF.Sin(p.Y * 0.66f + 2.0f));
                void Spin(Vector2 at, float r0, float turn, float reach) { var e = p - at; float r = e.Length(), u = r / r0; float s = turn * 2 * u / (1 + u * u) * (1 - SkyNoise.Step(reach * 0.45f, reach, r)); if (r > 1e-3f) w += new Vector2(-e.Y, e.X) / r * s; }
                Spin(Eye, 4.2f, 2.5f, 17); foreach (var (at, r, turn) in Whirls) Spin(at, r, turn * 1.5f, r * 4.2f); v[j * Flow + i] = w;
            }
        });
        return v;
    }
    static Vector2 Wind(Vector2[] v, float x, float z) { float a = Math.Clamp((x / Span + 0.5f) * Flow - 0.5f, 0, Flow - 1.01f), b = Math.Clamp((z / Span + 0.5f) * Flow - 0.5f, 0, Flow - 1.01f); int i = (int)a, j = (int)b; a -= i; b -= j; int k = j * Flow + i; var p = v[k] + (v[k + 1] - v[k]) * a; var q = v[k + Flow] + (v[k + Flow + 1] - v[k + Flow]) * a; return p + (q - p) * b; }

    static (ImageTexture Deck, ImageTexture Flow) Bake(Vector3 sun, int n)
    {
        var winds = Winds(); float[] high = new float[n * n], tone = new float[n * n], tint = new float[n * n];
        int c = n / 3 + 1; var from = new Vector2[c * c]; Parallel.For(0, c, j => { for (int i = 0; i < c; i++) { var q = new Vector2((float)i / (c - 1) - 0.5f, (float)j / (c - 1) - 0.5f) * Span; const float dt = 0.17f; for (int s = 0; s < 44; s++) { var w = Wind(winds, q.X, q.Y); q -= Wind(winds, q.X - w.X * dt * 0.5f, q.Y - w.Y * dt * 0.5f) * dt; } from[j * c + i] = q; } }); // where every cloud came from
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                float x = ((i + 0.5f) / n - 0.5f) * Span, z = ((j + 0.5f) / n - 0.5f) * Span, ci = (i + 0.5f) / n * (c - 1), cj = (j + 0.5f) / n * (c - 1); int i0 = Math.Min((int)ci, c - 2), j0 = Math.Min((int)cj, c - 2), k0 = j0 * c + i0; ci -= i0; cj -= j0; var q = from[k0].Lerp(from[k0 + 1], ci).Lerp(from[k0 + c].Lerp(from[k0 + c + 1], ci), cj);
                float far = new Vector2(x - Eye.X, z - Eye.Y).Length(), storm = MathF.Exp(-far * far / 70);
                float bend = SkyNoise.Layers(q.X * 0.11f, q.Y * 0.16f, 1.1f, 4) - 0.5f, band = 0.5f + 0.36f * MathF.Sin(q.Y * 0.47f + 5 * bend + 0.6f) + 0.24f * MathF.Sin(q.Y * 1.13f + 7 * bend), broad = SkyNoise.Layers(q.X * 0.34f, q.Y * 0.50f, 7.3f, 3), rough = SkyNoise.Layers(q.X * 0.55f, q.Y * 0.75f, 2.3f, 6, 0.55f), hair = SkyNoise.Threads(q.X * 0.7f, q.Y * 1.0f, 6.1f, 6, 0.55f);
                float heap = SkyNoise.Step(0.52f, 0.66f, SkyNoise.Layers(x * 0.22f, z * 0.22f, 3.7f, 3) + 0.06f * storm), puff = 1 - SkyNoise.Threads(x * 0.9f + 0.8f * rough, z * 0.9f, 5.5f, 4, 0.5f); // heaps that boil up
                float t = Math.Clamp(0.62f * band + 0.75f * (rough - 0.5f) + 0.40f * (hair - 0.25f) + 0.16f, 0, 1), h = 0.22f + 0.26f * SkyNoise.Step(0.1f, 0.9f, 0.62f * band + 0.75f * (broad - 0.5f) + 0.2f) + 0.10f * (rough - 0.5f) + 0.05f * hair;
                h += heap * (0.06f + 0.26f * SkyNoise.Step(0.40f, 0.95f, puff)); t = Math.Clamp(t + 0.30f * heap * puff, 0, 1);
                float ring = MathF.Exp(-(far - 4.3f) * (far - 4.3f) / 2.6f), pit = SkyNoise.Step(3.7f, 2.0f, far + 1.2f * (broad - 0.5f)); h += 0.34f * ring; h = h * (1 - pit) + pit * (0.02f + 0.08f * hair); t = Math.Clamp(t + 0.30f * ring, 0, 1);
                int k = j * n + i; high[k] = Math.Clamp(h, 0, 1); tone[k] = t; tint[k] = Math.Clamp(pit + 0.6f * SkyNoise.Step(0.36f, 0.05f, t), 0, 1);
            }
        });
        // the sun on it: what stands in the way casts a long soft shadow
        float px = Span / n, run = 1 / MathF.Sqrt(sun.X * sun.X + sun.Z * sun.Z), dx = sun.X * run, dz = sun.Z * run, climb = sun.Y * run; var lit = new float[n * n];
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++) { float h = high[j * n + i] * Tall, block = 0; for (int s = 1; s <= 26; s++) { float d = 0.07f * s * (1 + s * 0.09f); int a = Math.Clamp(i + (int)(dx * d / px), 0, n - 1), b = Math.Clamp(j + (int)(dz * d / px), 0, n - 1); block = Math.Max(block, (high[b * n + a] * Tall - h - climb * d) / (0.10f + 0.24f * d)); } lit[j * n + i] = 1 - Math.Clamp(block, 0, 1); } });
        int At(float u, float v) => Math.Clamp((int)(v * n), 0, n - 1) * n + Math.Clamp((int)(u * n), 0, n - 1);
        return (SkyNoise.Paint(n, n, false, (u, v) => { int k = At(u, v); return new(high[k], tone[k], lit[k], tint[k]); }), SkyNoise.Paint(Flow, Flow, true, (u, v) => { var w = winds[Math.Clamp((int)(v * Flow), 0, Flow - 1) * Flow + Math.Clamp((int)(u * Flow), 0, Flow - 1)]; return new(w.X, w.Y, 0, 0); }));
    }

    protected override ImageTexture[] Paint() { var (deck, flow) = Bake(Sun.Way, 2560); return [deck, flow]; }
    public override void More(Node3D root, SpaceSeen seen)
    {
        var sky = Whole(root, seen, "Maps/storm_sky"); sky.SetShaderParameter("deck_map", Pictures[0]); sky.SetShaderParameter("flow_map", Pictures[1]); sky.SetShaderParameter("span", Span); sky.SetShaderParameter("tall", Tall); float p = seen.Wide ? WidePlaces : 1, s = seen.Wide ? WideSizes : 1;
        var walls = Clouds().SelectMany(c => c.Rounds).Select(c => new Vector3(c.X * p, c.Z * p, c.R * s) / 1000).ToArray(); sky.SetShaderParameter("walls", walls); sky.SetShaderParameter("wall_count", walls.Length);
        seen.Each += q => sky.SetShaderParameter("flashes", new[] { Deep(0, q.Now), Deep(1, q.Now), Deep(2, q.Now) });
    }

    /// <summary>Lightning far down in the clouds: up to three places that light up from below at a moment (kilometres, brightness).</summary>
    public static Vector3 Deep(int k, float t)
    {
        float every = 5.3f + 2.9f * k; int n = (int)MathF.Floor(t / every); float R(int i) => SpaceLook.Hash(n, i, 700 + k); float age = t - (n + 0.8f * R(1)) * every; if (age < 0 || age > 0.9f) return default;
        float b = Strokes(age, R);
        float w = R(20) * Mathf.Tau, r = 4 + 14 * MathF.Sqrt(R(21)); return k == 0 ? new(Eye.X + 2.6f * MathF.Cos(w), Eye.Y + 2.6f * MathF.Sin(w), b) : new(r * MathF.Cos(w), r * MathF.Sin(w), b);
    }
}
