using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>The Plume: the night edge of a lava world. A mountain has blown up far below, its ash stands up through the ships' plane and the wind has torn it to one side: a broad foot, a long ragged tail. Black glass that was thrown up with it hangs in its lee.</summary>
public sealed class Plume : SkyPlace
{
    public override string Id => "plume";
    public override string Title => "The Plume";
    public override string Words => "Ash fills the middle. Round it, or through it blind.";
    public override Color ChartGas => new("#978d83"); public override Color ChartSolid => new("#8d8a90");
    public override SunLook Sun => new() { From = 262, Up = 16, Colour = new(1.0f, 0.93f, 0.83f), Strength = 1.15f, Above = new(0.060f, 0.064f, 0.080f), Below = new(0.060f, 0.034f, 0.034f), Fill = new(0.10f, 0.020f, 0.014f), FillUp = -0.7f }; // Fill: the last red of the cracks far below, on the undersides
    public override GasLook Gas => null; // the sky under it says it all
    public override bool Pebbles => false;

    // ---------------------------------------------------------------- the ash
    static readonly Vector2 Wind = new Vector2(0.96f, 0.28f), WindWay = Wind.Normalized();
    static CloudLook Ash(int seed, float high, params (float X, float Z, float R)[] rounds) => new(rounds)
    {
        Form = CloudLook.Shape.Heap, Heads = Blowing(rounds), Seed = seed, High = high, Hard = 2.1f, Coarse = 0.76f, Grain = 0.42f, Thick = 1.5f, Uneven = 0.36f, Sky = 0.9f, Facing = 1, Rim = 0.85f, Ragged = 3.2f, Wind = Wind, Loose = 1, Haze = 0.6f,
        Lit = new(0.52f, 0.44f, 0.36f), Edge = new(0.092f, 0.080f, 0.084f), Body = new(0.0140f, 0.0155f, 0.0255f), Deep = new(0.0120f, 0.0036f, 0.0042f), Bolt = new(0.80f, 0.76f, 0.86f),
    };
    /// <summary>A shred that has come off: thin, and in the plume's lee, so that it is never the brightest thing.</summary>
    static CloudLook Torn(int seed, float high, params (float X, float Z, float R)[] rounds) { var a = Ash(seed, high, rounds); return a with { Lit = a.Lit * 0.62f }; }
    /// <summary>In each circle a body on the windward side and smaller heads that trail off down the wind, so that the whole looks blown and not piled up. None reaches out of its circle by more than a twentieth.</summary>
    static (float X, float Z, float R)[] Blowing((float X, float Z, float R)[] rounds)
    {
        var w = Wind.Normalized(); var all = new List<(float, float, float)>(); int n = 0; foreach (var (x, z, r) in rounds) for (int i = 0; i < 6; i++, n++) { float size = r * (i == 0 ? 0.66f : 0.16f + 0.40f * MathF.Pow(SpaceLook.Hash(n, 1, 662), 1.7f)), along = i == 0 ? -0.22f * r : (-0.75f + 0.34f * i) * r, room = MathF.Sqrt(Math.Max(0, (1.05f * r - size) * (1.05f * r - size) - along * along)), across = i == 0 ? 0 : room * (i % 2 * 2 - 1) * (0.45f + 0.55f * SpaceLook.Hash(n, 2, 662)); all.Add((x + w.X * along - w.Y * across, z + w.Y * along + w.X * across, size)); }
        return all.ToArray();
    }
    /// <summary>One cloud from the foot to the end of its tail: the foot broad and high, then ever lower, bent once each way so that neither side has the shorter way round it; and shreds the wind has torn off.</summary>
    public override IEnumerable<CloudLook> Clouds() =>
    [
        Ash(14, 1000, (-2750, -180, 620), (-2350, 640, 640), (-2150, -760, 720), (-1450, 60, 960), (-1250, 1080, 560), (-1050, -1080, 640), (-280, -560, 800), (-120, 480, 680), (620, -760, 640), (820, 120, 600), (1500, -420, 560), (2150, -60, 480), (2780, 160, 400), (3350, 120, 330), (3850, 420, 260)) with { Tops = [0.74f, 0.78f, 0.98f, 1.0f, 0.74f, 0.84f, 0.94f, 0.82f, 0.78f, 0.74f, 0.62f, 0.50f, 0.42f, 0.34f, 0.27f], Lightning = 2, Shades = 0.80f },
        Torn(17, 230, (4450, 520, 230), (4880, 760, 170)), Torn(21, 270, (1500, 1330, 300), (2080, 1480, 240), (2600, 1720, 170)), Torn(29, 280, (2750, -1330, 290), (3330, -1190, 220), (3880, -960, 150)),
    ];

    // ---------------------------------------------------------------- the glass: black splinters and slabs, most of them where the wind has carried them
    static readonly BodyLook Glass = BodyLook.Of(BodyStuff.Metal) with { Dark = new(0.0022f, 0.0022f, 0.0034f), Pale = new(0.0050f, 0.0050f, 0.0074f), Dust = new(0.014f, 0.0125f, 0.012f), Dusty = 0.05f, Edge = 2.6f, Shine = 1.0f, Bump = 0, Mirrored = new(0.62f, 0.52f, 0.47f) };
    static readonly BodyLook Hot = BodyLook.Of(BodyStuff.Crust) with { Dark = Glass.Dark, Pale = Glass.Pale, Dust = Glass.Dust, Dusty = 0.05f, Edge = 2.6f, Shine = 1.0f, Bump = 0, Mirrored = Glass.Mirrored, Glow = new Vector3(0.90f, 0.050f, 0.022f) };
    /// <summary>x, z, size (half its length), form: 0 to 2 splinters, 3 to 5 slabs, 6 a slab whose underside still glows.</summary>
    static readonly (float X, float Z, float Size, int Form)[] Thrown =
    [
        // the lee: a long way round, from cover to cover
        (3700, -1750, 330, 3), (5250, -900, 300, 6), (6350, 300, 250, 4), (5350, 1900, 350, 5), (3750, 2450, 280, 6), (4550, -3050, 260, 0), (2650, -3300, 210, 4), (6250, -2350, 200, 1), (6300, 2350, 170, 2), (4700, 3600, 230, 1), (2950, 3850, 190, 3),
        (3050, -2500, 95, 1), (4500, -2050, 80, 2), (5650, -1750, 110, 0), (5900, -350, 85, 2), (6800, 1250, 95, 0), (4550, 1650, 90, 1), (5900, 3200, 110, 5), (3900, 3250, 75, 0), (2650, 2850, 100, 2), (3550, -4050, 90, 5), (5400, -3650, 105, 2), (6400, -1200, 80, 4), (4050, 4600, 70, 1), (1550, -2900, 85, 0), (1500, 2700, 80, 5),
        // to windward it is open
        (-4900, -1900, 190, 1), (-5450, 1650, 170, 0), (-3700, -3300, 85, 2), (-4300, 3150, 95, 3), (-6300, -350, 75, 5), (-2100, 3300, 60, 1), (-1900, -3100, 65, 0),
    ];
    SpaceBody[] _solid; public override IEnumerable<SpaceBody> Bodies() => _solid ??= [.. Stones()];
    static IEnumerable<SpaceBody> Stones()
    {
        var forms = new SpaceForm[7]; Parallel.For(0, 7, i => forms[i] = i switch { 0 => Splinter(311, 48, new(0.40f, 0.34f, 1.20f)), 1 => Splinter(327, 48, new(0.65f, 0.36f, 1.34f)), 2 => Splinter(345, 48, new(0.43f, 0.72f, 1.30f)), 3 => Splinter(41, 60, new(1.07f, 0.39f, 1.24f)), 4 => Splinter(47, 60, new(0.77f, 0.40f, 1.10f)), 5 => Splinter(53, 60, new(1.13f, 0.43f, 1.08f)), _ => Splinter(67, 60, new(1.08f, 0.55f, 1.34f), true) });
        int k = 0; foreach (var s in Thrown) { k++; yield return new SpaceBody(forms[s.Form], s.Form == 6 ? BodyStuff.Crust : BodyStuff.Metal, new Vector3(s.X, -20, s.Z), s.Size, new Vector3(0.45f * MathF.Sin(k * 1.7f + 1), k * 2.4f, 0.50f * MathF.Cos(k * 2.3f))) { Kind = s.Size > 240 ? "medium" : "small", Look = s.Form == 6 ? Hot : Glass }; }
    }
    /// <summary>A piece of black glass: glass breaks in smooth hollow shells with fine ripples that run out from the blow, and where two of them meet stands a sharp edge.</summary>
    static SpaceForm Splinter(int seed, float fine, Vector3 stretch, bool hot = false)
    {
        var r = SpaceLook.Rng(seed * 5 + 2); var where = SpaceLook.Rng(seed * 5 + 3); var blows = Enumerable.Range(0, 9).Select(i => { float up = Math.Clamp(1 - (2 * i + 1) / 9f + 0.5f * ((float)r() - 0.5f), -1, 1), a = 2.39996f * i + 1.1f * (float)r(), f = MathF.Sqrt(1 - up * up), deep = (float)r(); return Blow(new(f * MathF.Cos(a), up, f * MathF.Sin(a)), 0.34f + 0.46f * deep, 1.0f + 3.2f * (1 - deep) * (float)r()); }).ToArray(); // a few, some deep and long and some shallow: many of one size make a football
        var flakes = Enumerable.Range(0, 60).Select(i => { float up = Math.Clamp(1 - (2 * i + 1) / 60f + 0.3f * ((float)r() - 0.5f), -1, 1), a = 2.39996f * i + 0.7f * (float)r(), f = MathF.Sqrt(1 - up * up), big = (float)r(); return Blow(new(f * MathF.Cos(a), up, f * MathF.Sin(a)), 0.955f - 0.07f * big, 0.22f + 1.5f * big * big); }).ToArray(); // nothing round is left: smaller flakes have come off all over it, none deeper than an eighth
        // the ripples run out from where the blow fell, at the edge of the hollow it left and not in its middle
        (Vector3 Round, float Wide, Vector3 Struck) Blow(Vector3 n, float at, float wide) { var aside = n.Cross(MathF.Abs(n.Y) < 0.8f ? Vector3.Up : Vector3.Right).Normalized().Rotated(n, Mathf.Tau * (float)where()); return (n * (at + wide), wide, n * at + aside * MathF.Sqrt(Math.Max(0, 1 - at * at)) * 0.9f); }
        float F(Vector3 q)
        {
            var p = q / stretch; float d = p.Length() - 1; if (d > 0.6f) return d * 0.4f;
            foreach (var (round, wide, struck) in blows) { float hit = (p - struck).Length(); d = Math.Max(d, wide - (p - round).Length() + 0.005f * MathF.Sin(hit * 26) * MathF.Exp(-hit * 1.3f)); }
            foreach (var (round, wide, struck) in flakes) { float hit = (p - struck).Length(); if (hit < 1) d = Math.Max(d, wide - (p - round).Length() + 0.004f * MathF.Sin(hit * 38) * MathF.Exp(-hit * 2.2f)); }
            return d * 0.4f;
        }
        (float, float) Own(Vector3 p, Vector3 n) => (0.9f, SpaceForm.Soft(0.10f, -0.45f, n.Y) * SpaceForm.Soft(0.10f, 0, MathF.Abs(SpaceForm.Wave(p * 2.6f, seed))) * SpaceForm.Soft(-0.2f, 0.3f, SpaceForm.Wave(p * 1.4f, seed + 1))); // the last fire in it, from below, in a few cracks
        return SpaceForm.Make(F, stretch * 1.08f, 1 / fine, 0.2f, 0.05f, hot ? Own : null);
    }
    /// <summary>Chips of the same glass, thick in the lee and thin to windward, all well below the ships.</summary>
    public override IEnumerable<StrewnLook> Strewn()
    {
        static (Vector3, float) Chip(Func<double> r, float small, float big, float deep) { float x = -6500 + 14500 * MathF.Pow((float)r(), 0.62f), z = ((float)(r() + r()) - 1) * (2600 + 0.55f * Math.Max(0, x + 3000)), size = small + (big - small) * (float)Math.Pow(r(), 5); return (new Vector3(x, -90 - size * 1.3f - deep * (float)(r() * r()), z + 0.10f * x), size); }
        var look = Glass with { Dark = Glass.Dark * 0.8f, Pale = Glass.Pale * 0.9f, Dusty = 0.15f };
        yield return new StrewnLook(SpaceForms.Rock(352, 5, new Vector3(0.5f, 0.4f, 1.2f), 1), BodyStuff.Metal, StrewnLook.Strew(1300, 301, r => Chip(r, 4, 42, 1500))) { Look = look, Drift = new(2.4f, 0, 0.7f) };
        yield return new StrewnLook(MoonForms.Slab(61, 4, 0.2f), BodyStuff.Metal, StrewnLook.Strew(110, 302, r => Chip(r, 30, 130, 2600))) { Look = look, Drift = new(1.6f, 0, 0.5f) };
    }

    // ---------------------------------------------------------------- the world: kilometres. Small and near, so that it slides under the field; its edge stands to the player's right
    const float R = 176, Under = 27, Reach = 120; const int Fine = 3072;
    static readonly Vector3 Middle = new Vector3(-0.17f, -1, 0.27f).Normalized() * (R + Under);
    /// <summary>Where the mountain stood, on the field's own compass (kilometres), so that the column of ash ends in the foot of the plume from whichever side one comes.</summary>
    static readonly Vector2 Root = new(-10.5f, -5.5f), Foot = new(-1.75f, 0.05f);

    /// <summary>The crust. r: how high; g: how hot a crack; b: ash that has come down; a: how dark this sheet of lava is. The cracks are lines that begin and end, of three very different sizes, and most of the ground has none.</summary>
    static ImageTexture Crust(int n)
    {
        float px = 2 * Reach / n; var hot = new float[n * n]; var r = SpaceLook.Rng(9107); float F() => (float)r();
        float Heat(float x, float y) => SkyNoise.Step(0.40f, 0.58f, SkyNoise.Layers(x * 0.030f + 3, y * 0.022f, 5.1f, 4));
        float Way(float x, float y) => 6.5f * SkyNoise.Layers(x * 0.018f, y * 0.018f + 7, 2.7f, 3) + 2.4f * SkyNoise.Layers(x * 0.11f, y * 0.11f, 6.1f, 3);
        void Dot(float x, float y, float wide, float glow)
        {
            float a = (x + Reach) / px, b = (y + Reach) / px, w = Math.Max((wide > 0.16f ? 0.74f : 1) * wide / px, 0.75f); int reach = (int)MathF.Ceiling(w * 2.6f);
            for (int j = (int)b - reach; j <= (int)b + reach; j++) for (int i = (int)a - reach; i <= (int)a + reach; i++) { if (i < 0 || j < 0 || i >= n || j >= n) continue; float dx = i + 0.5f - a, dy = j + 0.5f - b, d = (dx * dx + dy * dy) / (w * w), v = glow * MathF.Exp(-d); if (v > hot[j * n + i]) hot[j * n + i] = v; }
        }
        void Crack(float x, float y, float turn, float length, float wide, float glow, int left)
        {
            float step = Math.Max(px * 0.6f, wide * 0.4f), base_ = turn - Way(x, y); int steps = (int)(length / step), seed = r.Invoke().GetHashCode(); float jag = 0;
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps, taper = MathF.Pow(MathF.Sin(Mathf.Pi * (0.06f + 0.94f * t)), 0.6f), beat = 0.45f + 0.85f * SkyNoise.Layers(x * 0.9f / Math.Max(wide * 4, 0.6f), y * 0.9f / Math.Max(wide * 4, 0.6f), seed % 97, 2); if (s % 9 == 0) jag = (F() - 0.5f) * 1.5f;
                float a = base_ + Way(x, y) + jag; x += MathF.Cos(a) * step; y += MathF.Sin(a) * step; if (Math.Abs(x) > Reach || Math.Abs(y) > Reach) return;
                Dot(x, y, wide * taper * (0.5f + 0.8f * beat), glow * taper * Math.Clamp(beat * 1.25f - 0.18f, 0, 1));
                if (left > 0 && F() < 3.2f * step / length) Crack(x, y, a + (F() < 0.5f ? -1 : 1) * (0.5f + 0.7f * F()), length * (0.18f + 0.30f * F()), wide * 0.55f, glow * 0.8f, left - 1);
            }
        }
        for (int i = 0, made = 0; i < 400 && made < 12; i++) { float x = (F() * 2 - 1) * Reach, y = (F() * 2 - 1) * Reach; if (Heat(x, y) < 0.6f) continue; Crack(x, y, F() * Mathf.Tau, 30 + 45 * F(), 0.31f, 1, 2); made++; }
        for (int i = 0, made = 0; i < 9000 && made < 190; i++) { float x = (F() * 2 - 1) * Reach, y = (F() * 2 - 1) * Reach; if (Heat(x, y) < 0.35f) continue; Crack(x, y, F() * Mathf.Tau, 6 + 16 * F(), 0.15f, 0.80f, 1); made++; }
        for (int i = 0, made = 0; i < 40000 && made < 2600; i++) { float x = (F() * 2 - 1) * Reach, y = (F() * 2 - 1) * Reach; if (Heat(x, y) < 0.12f) continue; Crack(x, y, F() * Mathf.Tau, 1.5f + 5.5f * F(), 0.075f, 0.60f, 0); made++; }
        return SkyNoise.Paint(n, n, false, (u, v) =>
        {
            float x = (u * 2 - 1) * Reach, y = (v * 2 - 1) * Reach, bx = SkyNoise.Layers(x * 0.05f, y * 0.05f, 1.9f, 3) - 0.5f, by = SkyNoise.Layers(x * 0.05f, y * 0.05f, 8.7f, 3) - 0.5f, qx = x + 9 * bx, qy = y + 9 * by;
            float broad = SkyNoise.Layers(qx * 0.035f, qy * 0.035f, 3.3f, 5, 0.55f), rough = SkyNoise.Layers(x * 0.75f, y * 0.75f, 4.7f, 4, 0.55f);
            static float Sheet(float v, float many) => v * many + 0.38f * MathF.Sin(v * many * 2.3f); // some are thick, some thin
            static float Steps(float k, float hard, float many) { float f = k - MathF.Floor(k); return (MathF.Floor(k) + Mathf.Lerp(f, SkyNoise.Step(0.90f, 1, f) + 0.06f * f, hard)) / many; } // lava lies in sheets, one over the other: flat on top, and each ends in a hard, ragged edge that runs out somewhere
            float small = SkyNoise.Layers(qx * 0.13f + 5, qy * 0.13f, 7.1f, 4, 0.55f), torn = SkyNoise.Layers(x * 0.34f, y * 0.34f, 8.3f, 5, 0.62f) - 0.5f, kb = Sheet(broad + 0.075f * torn, 8), ks = Sheet(small + 0.13f * torn, 5), hard = SkyNoise.Step(0.42f, 0.60f, SkyNoise.Layers(x * 0.055f + 9, y * 0.055f, 4.4f, 3)), high = Math.Clamp(0.62f * Steps(kb, hard, 8) + 0.24f * Steps(ks, 1 - hard, 5) + 0.07f * rough, 0, 1), black = 0.65f * SpaceLook.Hash((int)(kb + 0.05f), 3, 681) + 0.35f * SpaceLook.Hash((int)(ks + 0.05f), 4, 681);
            float ax = x * WindWay.X + y * WindWay.Y, ay = y * WindWay.X - x * WindWay.Y + 5 * bx, fell = SkyNoise.Step(0.50f, 0.80f, 0.50f * SkyNoise.Layers(ax * 0.012f + 2, ay * 0.105f, 6.2f, 4) + 0.36f * SkyNoise.Layers(ax * 0.022f, ay * 0.34f, 2.4f, 4) + 0.20f * SkyNoise.Threads(ax * 0.03f, ay * 0.55f, 5.5f, 4)); int i = Math.Clamp((int)(u * n), 0, n - 1), j = Math.Clamp((int)(v * n), 0, n - 1); // ash is soft and lies in long banners down the wind
            return new(high, MathF.Sqrt(Math.Clamp(hot[j * n + i], 0, 1)), fell, black);
        });
    }
    protected override ImageTexture[] Paint() => [Crust(Fine), Heads(512, 1024)];

    /// <summary>The skin of the column, unrolled: once round it, 15 kilometres high, without a seam either way. Round heads on round heads, as ash boils up: a few big ones, on their shoulders smaller ones, on those the smallest.</summary>
    static ImageTexture Heads(int w, int h)
    {
        static float Puff(float u, float v, int across, int up, int seed)
        {
            float x = u * across, y = v * up; double sum = 0; int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); for (int b = j - 1; b <= j + 1; b++) for (int a = i - 1; a <= i + 1; a++) { int n = (a % across + across) % across + across * ((b % up + up) % up); float F(int k) => SpaceLook.Hash(n, k, seed); float dx = a + 0.1f + 0.8f * F(1) - x, dy = b + 0.1f + 0.8f * F(2) - y, r = 0.42f + 0.68f * F(3) * F(3), d = 1 - (dx * dx + dy * dy) / (r * r); if (d > 0) sum += Math.Exp(9 * MathF.Sqrt(d) * r) - 1; }
            return Math.Min((float)Math.Log(1 + sum) / 9, 1); // one head grows out of the other: no sharp notch between them
        }
        return SkyNoise.Paint(w, h, false, (u, v) =>
        {
            float U = Mathf.Tau * u, V = Mathf.Tau * v, bu = 0.050f * MathF.Sin(2 * V + 1.3f * MathF.Sin(U)) + 0.022f * MathF.Sin(3 * U + 5 * V) + 0.012f * MathF.Sin(7 * U - 9 * V + 2), bv = 0.030f * MathF.Sin(2 * U - V) + 0.012f * MathF.Sin(5 * U + 4 * V + 1); // bent, so that no head stands in a row
            float a = Puff(u + bu, v + bv, 2, 5, 671), b = Puff(u + 0.6f * bu, v + 0.6f * bv, 5, 11, 672), c = Puff(u + 0.4f * bu, v + 0.4f * bv, 12, 25, 673), d = Puff(u, v, 29, 60, 674), e = Puff(u, v, 67, 135, 675);
            float high = 0.26f * a + 0.34f * b * (0.5f + 0.5f * a) + 0.27f * c * (0.35f + 0.65f * b) + 0.15f * d * (0.3f + 0.7f * c) + 0.07f * e;
            // between them long folds that climb aslant round the column, as the wind drags at it, and each one torn across into rags: smooth ones look like cloth
            float w = u + v, rag = 0.030f * (c - 0.4f) + 0.012f * (d - 0.4f), x = Puff(w + 0.8f * bu + rag, v + bv, 7, 6, 681), y = Puff(w + 0.5f * bu + 1.4f * rag, v + 0.4f * rag, 18, 20, 682), z = Puff(w + rag, v + 0.5f * rag, 43, 58, 683), folds = 0.26f * a + 0.34f * x * (0.6f + 0.4f * a) + 0.27f * y * (0.15f + 0.85f * x) + 0.10f * z * (0.2f + 0.8f * y) + 0.07f * e;
            return new(Math.Clamp(Mathf.Lerp(high, folds, Mathf.SmoothStep(0.28f, 0.54f, Puff(u - bu + 0.3f, v - bv, 3, 4, 684))), 0, 1), 0, 0, 1);
        });
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        float k = seen.Wide ? WidePlaces : 1; var sky = Whole(root, seen, "Maps/plume_sky"); sky.Put("crust_map", Pictures[0]); sky.Put("heads_map", Pictures[1]); sky.Put("middle", Middle); sky.Put("radius", R); sky.Put("reach", Reach); sky.Put("root_at", Root * k); sky.Put("foot_at", Foot * k); sky.Put("grown", seen.Wide ? WideSizes : 1f); sky.Put("wind", Wind); Flashes(sky, seen, Flash);
    }
    /// <summary>A flash inside the column, small: with those of the cloud one every ten seconds or so: how deep (kilometres), how far to one side of its middle, how bright.</summary>
    static Vector3 Flash(int k, float t)
    {
        float every = 44 + 9 * k; int n = (int)MathF.Floor(t / every); float F(int i) => SpaceLook.Hash(n, i, 940 + k); float age = t - (n + 0.7f * F(1)) * every; if (age < 0 || age > 1.2f) return default; return new(4 + 15 * F(20), 1.6f * (F(21) - 0.5f), Strokes(age, F));
    }
}
