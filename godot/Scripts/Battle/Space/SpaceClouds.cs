using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One thick cloud of a place, the kind that hides ships (check L3): rounds that run into one another, in metres (x to the right, z towards a camera at 0 degrees, radius). They are the ones the rules know: the cloud
/// covers them and its edge stays within about 100 m of them, so that a player sees at a glance whether a ship is hidden. Colours are light (linear), not picture colours; what is not said comes from the place's gas.
/// </summary>
public sealed record CloudLook(params (float X, float Z, float R)[] Rounds)
{
    public enum Shape { /// <summary>Round heaps, as in the first battle.</summary>
        Billow, /// <summary>Drawn out in threads, as a nebula is.</summary>
        Wisp, /// <summary>A thunderhead: steep, hard-edged, with a flat dark foot.</summary>
        Tower, /// <summary>Big heads with smaller ones on them, clear at the edge, here smooth and there rough: weather a wind drives along.</summary>
        Heap, /// <summary>Dust in the ring of a world: long soft strands, no heads.</summary>
        Dust }
    /// <summary>A light that stands in the cloud: metres (x right, z towards the camera, height over the ships' plane), its colour, how far it reaches; Point: how bright the star itself is seen in it (0: only its light).</summary>
    public sealed record Star(float X, float Z, float Up, Vector3 Colour, float Reach, float Point = 0);

    public Shape Form { get; init; } = Shape.Billow;
    /// <summary>The heads it is drawn from, where the circles of the rules are too few and too big to look like a cloud: smaller rounds that fill these circles and reach nowhere out of them. Empty: the circles themselves.</summary>
    public (float X, float Z, float R)[] Heads { get; init; } = [];
    /// <summary>Heads for a chain of the rules' circles, which would stand there as balls on a string: in each circle its body and three smaller ones to the sides, and between two circles that touch one that fills the notch.
    /// None reaches more than 95 m out of the circles.</summary>
    public static (float X, float Z, float R)[] Filled((float X, float Z, float R)[] rounds)
    {
        var all = new List<(float X, float Z, float R)>();
        for (int i = 0; i < rounds.Length; i++)
        {
            var (x, z, r) = rounds[i]; float from = SpaceLook.Hash(i, 1, 660) * Mathf.Tau; all.Add((x, z, r * 0.68f));
            for (int k = 0; k < 3; k++) { float a = from + (k + 0.5f * SpaceLook.Hash(i, 2 + k, 660)) * Mathf.Tau / 3, small = 0.42f + 0.20f * SpaceLook.Hash(i, 5 + k, 660), rim = (1.04f - small) * r; all.Add((x + rim * MathF.Cos(a), z + rim * MathF.Sin(a), r * small)); }
            for (int j = 0; j < i; j++)
            {
                var (X, Z, R) = rounds[j]; float far = new Vector2(X - x, Z - z).Length(); if (far >= r + R || far < Math.Abs(R - r) + 1) continue;
                float at = (far * far + r * r - R * R) / (2 * far), half = MathF.Sqrt(Math.Max(0, r * r - at * at)); all.Add((x + (X - x) * at / far, z + (Z - z) * at / far, Math.Min(half + 95, Math.Min(r, R) * 0.9f)));
            }
        }
        return all.ToArray();
    }
    internal (float X, float Z, float R)[] Drawn => Heads.Length > 0 ? Heads : Rounds;
    /// <summary>How far it stands up over the ships' plane, how far down it reaches (metres), and how much its heads differ in height (0 to 1).</summary>
    public float High { get; init; } = 337.5f; public float Down { get; init; } = 290; public float Uneven { get; init; } = 0.3f;
    /// <summary>A bank that is a tower here and a low, ragged rest there: how high it stands over each of its rounds, as a share of High. Empty: everywhere the same, but for Uneven.</summary>
    public float[] Tops { get; init; } = [];
    internal float Top(float x, float z) => Tops.Length == 0 ? 1 : Tops[Enumerable.Range(0, Rounds.Length).MinBy(i => new Vector2(Rounds[i].X - x, Rounds[i].Z - z).Length() / Rounds[i].R)];
    /// <summary>How far down its foot dissolves into the haze under the field: 0 not at all, 1 up to the ships' plane.</summary>
    public float Loose { get; init; }
    /// <summary>How much its shaded side shows its heads: 0 the old way, 1 each spot is as light as the piece of sky it sees, so that the clefts lie dark. Only for a cloud without stars of its own.</summary>
    public float Sky { get; init; }
    /// <summary>How much more light falls on what faces the sun than on what lies along its rays or turns away: 0 every head the sun reaches is as bright, 1 only the side towards it burns and its back lies in the dark, as on a cloud beside a star.</summary>
    public float Facing { get; init; }
    /// <summary>How little of the sun gets over the edge that faces it: 0 its tops are light too, 1 they lie in the dusk, and what light there is comes in broad streaks along the wind, through the gas that stands before the sun.</summary>
    public float Rim { get; init; }
    /// <summary>How much of the sun its windward end keeps for itself: 0 its heads are as bright from end to end, 1 behind the first third it lies in its own shade. A thick bank is one body with one light edge, not many balls with a light each.</summary>
    public float Shades { get; init; }
    /// <summary>What colour is left of it where no sun gets: golden dust in a planet's shadow would be olive, so it turns brown violet there as the ring under it does.</summary>
    public Vector3 InShade { get; init; } = Vector3.One;
    /// <summary>How far its outline is torn into tongues along its wind: 0 round heads, 1 gaps between them of 100 m. Only with a wind.</summary>
    public float Ragged { get; init; }
    /// <summary>In full sun where it is thick, and where it is thin; the body in its own shade; what is left in the deepest folds.</summary>
    public Vector3? Lit { get; init; } public Vector3? Edge { get; init; } public Vector3? Body { get; init; } public Vector3? Deep { get; init; }
    public Star[] Stars { get; init; } = [];
    /// <summary>How much of its colour the light of guns and fires loses on it: 0 none, 1 all. Warm light on a cloud of sand is orange, and orange is the enemy.</summary>
    public float Pale { get; init; }
    /// <summary>Flashes a minute; 0: no lightning. And their colour.</summary>
    public float Lightning { get; init; } public Vector3 Bolt { get; init; } = new(0.85f, 0.80f, 1.0f);
    /// <summary>A light that never goes out, deep in the cloud, in the colour of its bolts: where (metres) and how bright (W, 0 to 1). It breathes slowly. A cloud has either this or lightning.</summary>
    public Vector4 Within { get; init; }
    /// <summary>The size of its bulges (smaller number, bigger bulges) and how hard its edge is.</summary>
    public float Coarse { get; init; } = 0.62f; public float Hard { get; init; } = 1.7f;
    /// <summary>How much of the nearest detail it shows: 1 crisp small heads, less: softer.</summary>
    public float Grain { get; init; } = 1;
    /// <summary>How much of what lies behind it 45 m of it hide; how much of the sun it takes from what lies behind it (0 to 1).</summary>
    public float Thick { get; init; } = 1.35f; public float Shade { get; init; } = 0.75f;
    /// <summary>The wind that tears it (x right, z towards the camera; its length how much, 0 to 1): its bulges are drawn out along it, thin veils blow off on the lee side. They hide nothing.</summary>
    public Vector2 Wind { get; init; }
    /// <summary>How far that wind draws its bulges out: 0.62 two and a half times as long as wide, 0.9 long strands, as dust lies in a ring.</summary>
    public float Long { get; init; } = 0.62f;
    /// <summary>For each of the <see cref="Heads"/> how far it is torn into threads that run along the wind: 0 whole, 1 hardly anything left of it. Empty: all of them whole. Only for <see cref="Shape.Dust"/>: a bank that ends in a round head looks like a loaf.</summary>
    public float[] Frays { get; init; } = [];
    /// <summary>How much loose haze hangs round it.</summary>
    public float Haze { get; init; } = 1;
    /// <summary>Another number, other bulges.</summary>
    public int Seed { get; init; }
    /// <summary>It lies outside the field, where no ship gets, and the rules know nothing of it: what a cloud of the field runs on in, or the field would lie on its ground as a patch. In the field of an Edict it grows as its ground does.</summary>
    public bool Beyond { get; init; }

    /// <summary>The same cloud, whatever its colours: what is worked out for one is right for the other.</summary>
    public bool SameShape(CloudLook o) => (this with { Lit = o.Lit, Edge = o.Edge, Body = o.Body, Deep = o.Deep, Pale = o.Pale }).Same(o);
    public bool Same(CloudLook o) => Rounds.SequenceEqual(o.Rounds) && Heads.SequenceEqual(o.Heads) && Tops.SequenceEqual(o.Tops) && Stars.SequenceEqual(o.Stars) && Frays.SequenceEqual(o.Frays) && this with { Rounds = o.Rounds, Heads = o.Heads, Tops = o.Tops, Stars = o.Stars, Frays = o.Frays } == o;
    /// <summary>The same cloud in the field of an Edict: the middle of its rounds goes farther out and it grows as one body round that, as the rules move it. rule: m7-space-battle §20.2</summary>
    public CloudLook Wide()
    {
        const float P = SpaceMap.WidePlaces; float S = Beyond ? P : SpaceMap.WideSizes, x = (Rounds.Min(r => r.X - r.R) + Rounds.Max(r => r.X + r.R)) / 2, z = (Rounds.Min(r => r.Z - r.R) + Rounds.Max(r => r.Z + r.R)) / 2; float X(float v) => x * P + (v - x) * S; float Z(float v) => z * P + (v - z) * S;
        (float, float, float)[] Out((float X, float Z, float R)[] all) => all.Select(r => (X(r.X), Z(r.Z), r.R * S)).ToArray(); return this with { Rounds = Out(Rounds), Heads = Out(Heads), Stars = Stars.Select(s => s with { X = X(s.X), Z = Z(s.Z), Reach = s.Reach * S }).ToArray(), Within = Within.W > 0 ? new(X(Within.X), Within.Y, Z(Within.Z), Within.W) : Within };
    }
    /// <summary>With the colours it does not name taken from the gas it stands in.</summary>
    internal CloudLook In(GasLook gas) { gas ??= new(); var c = gas.Middle.Lerp(gas.Bright, 0.72f); return this with { Lit = Lit ?? c * 4.2f + Vector3.One * 0.015f, Edge = Edge ?? c * 2.6f, Body = Body ?? c * 0.62f, Deep = Deep ?? c * 0.16f }; }
}

/// <summary>
/// The thick clouds of a place, up to eight. Shape, sunlight and the light of the stars inside are worked out once, when the battle loads (the sun never moves); a picture only walks through the finished
/// blocks, and jumps over the empty parts of them. Units of 45 m inside, metres outside.
/// </summary>
public partial class SpaceClouds : Node3D
{
    const float U = SpaceLook.Unit, Rim = 4.9f, Voxels = 1.0e6f, SkipMost = 16f;
    /// <summary>What lies thinner than this never shows, whatever the nearest detail adds to it: a line of sight passes there without asking for that detail.</summary>
    static float Thin(CloudLook l) => Math.Max(-0.15f, -0.135f * l.Grain * (l.Form is CloudLook.Shape.Wisp or CloudLook.Shape.Dust ? 2 : 1));
    public sealed record Block(CloudLook Look, ImageTexture3D Fog, Vector3 At, Vector3 Half, float[] Thick, Vector3I Size);
    static float Gas => SpaceLook.GasY / U;
    readonly List<(Block Block, ShaderMaterial Mat, ShaderMaterial Half)> _clouds = new(); readonly SpaceHalf _half; readonly ShaderMaterial _show; readonly MeshInstance3D _sheet;

    // ---------------------------------------------------------------- worked out once

    /// <summary>All clouds of a place, finished; Haze: the loose haze round them as seen from above (colour, how much), Glow: the light their stars throw on it, Sheet: what it is drawn on; Veils: what ties the clouds to one another (<see cref="SpaceVeils"/>).</summary>
    public sealed record Prepared(Block[] Blocks, ImageTexture Haze, ImageTexture Glow, ArrayMesh Sheet, SpaceVeils.Prepared Veils = null);
    /// <summary>Beside the window, under the bake's lock. had: the clouds of the battle before, under the same sun; those that differ from it only in their colours are not worked out again.</summary>
    public static Prepared Prepare(IEnumerable<CloudLook> looks, Vector3 sun, GasLook gas, SpaceVeils.Prepared veils = null, Prepared had = null, Func<Vector3, float> dusk = null) { var all = looks.Select(l => l.In(gas)).ToArray(); var (haze, glow, some) = all.Length == 0 ? default : Around(all, dusk); return new(all.Select((l, i) => had?.Blocks.ElementAtOrDefault(i) is { } b && l.SameShape(b.Look) ? b with { Look = l } : Make(l, sun, dusk)).ToArray(), haze, glow, all.Length == 0 ? null : SpaceVeils.Net(some, 1), veils); }

    /// <summary>What hangs loose round the clouds: thick at their feet, torn into wisps farther out, gone some 900 m from them. It hides nothing: ships are seen through it.</summary>
    static (ImageTexture Haze, ImageTexture Glow, bool[] Some) Around(CloudLook[] looks, Func<Vector3, float> dusk)
    {
        const int N = 768; float span = SpaceBake.Span * U; var glow = new Vector4[N * N]; const int Cells = SpaceVeils.Cells; var some = new bool[Cells * Cells]; const float Lost = 2400; // so far outside of a round nothing of it is left: a spot there need not ask for it, and most spots lie so far from most clouds
        var boxes = looks.Select(l => (West: l.Rounds.Min(r => r.X - r.R) - Lost, East: l.Rounds.Max(r => r.X + r.R) + Lost, North: l.Rounds.Min(r => r.Z - r.R) - Lost, South: l.Rounds.Max(r => r.Z + r.R) + Lost)).ToArray();
        float Far(int i, float x, float z)
        {
            var b = boxes[i]; if (x < b.West || x > b.East || z < b.North || z > b.South) return 1e6f;
            float s = 0; foreach (var r in looks[i].Rounds) { float dx = x - r.X, dz = z - r.Z, most = r.R + Lost, d = dx * dx + dz * dz; if (d < most * most) s += MathF.Exp(-(MathF.Sqrt(d) - r.R) / 160); } return -160 * MathF.Log(s + 1e-9f);
        }
        var haze = SkyNoise.Paint(N, N, false, (u, v) =>
        {
            float x = (u - 0.5f) * span, z = (v - 0.5f) * span, a = x / 900, b = z / 900, wx = SkyNoise.Layers(a, b, 1.3f, 4) - 0.5f, wz = SkyNoise.Layers(a, b, 8.3f, 4) - 0.5f; x += 1100 * wx; z += 1100 * wz; float all = 0, mist = 0; Vector3 colour = Vector3.Zero, light = Vector3.Zero; float weight = 1e-5f;
            for (int i = 0; i < looks.Length; i++)
            {
                var l = looks[i]; float far = Far(i, x, z), much = MathF.Exp(-Math.Max(far + 60, 0) / (330 - 130 * l.Loose)) * Math.Min(1, l.Thick) * (1 + 0.7f * l.Loose) * l.Haze;
                if (l.Wind != Vector2.Zero) // what the wind has carried off it; its threads are the dear part, and asked for only where there is anything to tear
                {
                    var d = l.Wind * 420; float lee = 0; for (int k = 1; k <= 7; k++) lee = Math.Max(lee, MathF.Exp(-Math.Max(Far(i, x - d.X * k, z - d.Y * k) + 200, 0) / 200) * (1 - k / 8f));
                    if (lee * l.Haze > Math.Max(much, 0.004f)) { float along = (x * l.Wind.X + z * l.Wind.Y) / 2600, across = (x * l.Wind.Y - z * l.Wind.X) / 420; much = Math.Max(much, lee * Math.Min(1, 1.6f * SkyNoise.Threads(along, across, 7.7f, 4)) * l.Haze); }
                }
                if (much > 0.004f) { all = Math.Max(all, much); mist = Math.Max(mist, l.Loose * much); colour += (l.Edge!.Value * 0.7f + l.Lit!.Value * (0.3f - 0.20f * l.Loose)) * much; weight += much; }
                foreach (var s in l.Stars) { float r = new Vector2(x - s.X, z - s.Z).Length() / s.Reach; light += s.Colour * (Math.Clamp(1.9f - r, 0, 1) / (1 + 5 * r * r)); }
            }
            int at = (int)(v * N) * N + (int)(u * N); glow[at] = new(light.X, light.Y, light.Z, 0); if (all == 0) return Vector4.Zero; float thread = SkyNoise.Threads(x / 620, z / 620, 4.1f, 5); colour /= weight; if (dusk != null) colour *= 0.12f + 0.88f * dusk(new Vector3((u - 0.5f) * span, 0, (v - 0.5f) * span)); float here = Math.Clamp(all * Mathf.Lerp(0.25f + 1.5f * thread, 0.62f + 0.5f * thread, Math.Min(1, mist)) * (0.55f + 0.9f * SkyNoise.Layers(a * 1.7f, b * 1.7f, 6.6f, 4)), 0, 1); if (here > 0.006f) some[(int)(v * Cells) * Cells + (int)(u * Cells)] = true; return new(MathF.Sqrt(colour.X), MathF.Sqrt(colour.Y), MathF.Sqrt(colour.Z), here);
        });
        return (haze, SkyNoise.Paint(N, N, false, (u, v) => glow[(int)(v * N) * N + (int)(u * N)] * 0.5f), some);
    }

    static Vector3 Place(float x, float z, float up) => new(x / U, up / U, z / U);

    static Block Make(CloudLook look, Vector3 sun, Func<Vector3, float> dusk)
    {
        var balls = look.Drawn.Select((c, i) => (At: new Vector2(c.X / U, c.Z / U), R: c.R / U, Tall: look.Top(c.X, c.Z) * (1 + look.Uneven * (2 * SpaceLook.Hash(i, 5, 620 + look.Seed) - 1.1f)), Fray: i < look.Frays.Length ? look.Frays[i] : 0)).ToArray(); float up = look.High / U, down = Math.Min(look.Down / U, -Gas + 3), room = Rim + 2.5f;
        var low = new Vector3(balls.Min(b => b.At.X - b.R) - room, -down, balls.Min(b => b.At.Y - b.R) - room); var high = new Vector3(balls.Max(b => b.At.X + b.R) + room, up * Math.Max(1.45f, balls.Max(b => b.Tall) * 1.3f) + 1, balls.Max(b => b.At.Y + b.R) + room);
        { var w = look.Wind * Veils; foreach (var b in balls) { var e = b.At + w * b.R; low.X = Math.Min(low.X, e.X - b.R * 0.8f); low.Z = Math.Min(low.Z, e.Y - b.R * 0.8f); high.X = Math.Max(high.X, e.X + b.R * 0.8f); high.Z = Math.Max(high.Z, e.Y + b.R * 0.8f); } }
        Vector3 at = (low + high) / 2, half = (high - low) / 2; float cell = Math.Max(0.45f, MathF.Pow(half.X * half.Y * half.Z * 8 / (look.Form == CloudLook.Shape.Heap ? 2 * Voxels : Voxels), 1 / 3f)); int nx = (int)MathF.Ceiling(half.X * 2 / cell), ny = (int)MathF.Ceiling(half.Y * 2 / cell), nz = (int)MathF.Ceiling(half.Z * 2 / cell);
        var d = new float[nx * ny * nz]; Vector3 Spot(int x, int y, int z) => low + new Vector3((x + 0.5f) / nx, (y + 0.5f) / ny, (z + 0.5f) / nz) * (high - low); var turned = Turned(look.Seed); var stars = look.Stars.Select(s => (At: Place(s.X, s.Z, s.Up), s.Colour, Reach: s.Reach / U)).ToArray();
        Parallel.For(0, nz, z => { for (int x = 0; x < nx; x++) { var over = Above(Spot(x, 0, z), balls, look); for (int y = 0; y < ny; y++) d[(z * ny + y) * nx + x] = Thick(Spot(x, y, z), over, look, up, down, turned); } });
        float Read(Vector3 p) { int x = (int)((p.X - low.X) / (high.X - low.X) * nx), y = (int)((p.Y - low.Y) / (high.Y - low.Y) * ny), z = (int)((p.Z - low.Z) / (high.Z - low.Z) * nz); return p.X < low.X || p.Y < low.Y || p.Z < low.Z || x >= nx || y >= ny || z >= nz ? 0 : Math.Clamp(d[(z * ny + y) * nx + x] * look.Hard, 0, 1); }
        float Raw(Vector3 p) // how thick between the spots: a ray that grazes a slope would find stairs in it, and their shadows look like the grain of wood
        {
            float fx = Math.Clamp((p.X - low.X) / (high.X - low.X) * nx - 0.5f, 0, nx - 1.01f), fy = Math.Clamp((p.Y - low.Y) / (high.Y - low.Y) * ny - 0.5f, 0, ny - 1.01f), fz = Math.Clamp((p.Z - low.Z) / (high.Z - low.Z) * nz - 0.5f, 0, nz - 1.01f); int x = (int)fx, y = (int)fy, z = (int)fz, i = (z * ny + y) * nx + x, up1 = nx, far1 = nx * ny; fx -= x; fy -= y; fz -= z;
            float a = d[i] + (d[i + 1] - d[i]) * fx, b = d[i + up1] + (d[i + up1 + 1] - d[i + up1]) * fx, c = d[i + far1] + (d[i + far1 + 1] - d[i + far1]) * fx, e = d[i + far1 + up1] + (d[i + far1 + up1 + 1] - d[i + far1 + up1]) * fx; a += (b - a) * fy; c += (e - c) * fy; return a + (c - a) * fz;
        }
        float Between(Vector3 p) => Math.Clamp(Raw(p) * look.Hard, 0, 1);
        float Faces(Vector3 p) // how squarely the cloud's face looks at the sun here: once over a big head, once over a small one
        {
            float all = 0; for (int k = 0; k < 2; k++) { float e = k == 0 ? 3.6f : 1.3f; var out1 = new Vector3(Raw(p - new Vector3(e, 0, 0)) - Raw(p + new Vector3(e, 0, 0)), Raw(p - new Vector3(0, e, 0)) - Raw(p + new Vector3(0, e, 0)), Raw(p - new Vector3(0, 0, e)) - Raw(p + new Vector3(0, 0, e))); all += out1.Normalized().Dot(sun) * (k == 0 ? 0.6f : 0.4f); }
            return (0.10f - 0.05f * look.Rim + 1.35f * SkyNoise.Step(0.05f + 0.25f * look.Rim, 0.90f, all)) * (look.Rim > 0 ? Mathf.Lerp(Streak(p), 1.25f, SkyNoise.Step(0.62f, 0.95f, all)) : 1); // the edge itself is always light
        }
        var down1 = look.Wind.Normalized(); float first = balls.Min(b => b.At.Dot(down1) - b.R), length = balls.Max(b => b.At.Dot(down1) + b.R) - first;
        float Behind(Vector3 p) => 1 - look.Shades * SkyNoise.Step(0.04f, 0.30f, (p.X * down1.X + p.Z * down1.Y - first) / length + 0.16f * (SkyNoise.N3(new Vector3(p.X * 0.045f, look.Seed * 1.9f, p.Z * 0.045f)) - 0.5f));
        float Streak(Vector3 p) { var w = look.Wind.Normalized(); return 1 + look.Rim * (1.05f * SkyNoise.Step(0.36f, 0.62f, SkyNoise.N3(new Vector3((p.X * w.X + p.Z * w.Y) * 0.030f, look.Seed * 2.3f, (p.X * w.Y - p.Z * w.X) * 0.075f))) - 0.75f); }
        var skip = Skip(d, nx, ny, nz, cell, Thin(look)); var slices = new byte[nz][];
        Parallel.For(0, nz, z =>
        {
            var b = slices[z] = new byte[nx * ny * 4];
            for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
            {
                int i = (z * ny + y) * nx + x, o = (y * nx + x) * 4; b[o] = (byte)Math.Clamp((d[i] * 0.4f + 0.5f) * 255 + 0.5f, 0, 255); b[o + 3] = (byte)Math.Clamp(skip[i] / SkipMost * 255, 0, 255); if (d[i] < -0.5f) continue;
                var p = Spot(x, y, z); float od = 0; for (int k = 0; k < 10; k++) { var q = p + sun * (0.4f + 0.95f * k); od += (k < 5 && d[i] < 0.8f ? Between(q) : Read(q)) * 0.95f; }
                float sees = MathF.Exp(-od * 0.95f) * 0.78f + MathF.Exp(-od * 0.24f) * 0.22f; if (look.Facing > 0 && d[i] < 0.8f) sees *= 1 + look.Facing * (Faces(p) - 1); else if (look.Rim > 0) sees *= Streak(p); if (look.Shades > 0) sees *= Behind(p); if (dusk != null) sees *= MathF.Pow(dusk(p * U), 2 / 3f); /* the walk takes it to the power of three halves */ b[o + 1] = (byte)Math.Clamp(sees * 255, 0, 255);
                if (look.Sky > 0 && stars.Length == 0) { if (d[i] > 0.75f) continue; float open = 0; foreach (var way in Ways) { float o2 = 0; for (int k = 0; k < 5; k++) o2 += Read(p + way * (1.9f + 2.1f * k)) * 2.1f; open += MathF.Exp(-o2 * 0.30f); } if (dusk != null) open *= 0.55f + 0.45f * dusk(p * U); b[o + 2] = (byte)Math.Clamp(open / Ways.Length * 255 + 0.5f, 0, 255); continue; }
                float glow = 0; foreach (var s in stars)
                {
                    var e = s.At - p; float far = e.Length(); if (far > s.Reach * 2.2f) continue; float thick = 0; for (int k = 0; k < 7; k++) thick += Read(p + e * ((k + 0.5f) / 7)); thick *= far / 7; float r = far / s.Reach;
                    glow += (MathF.Exp(-thick * 0.45f) * 0.7f + MathF.Exp(-thick * 0.10f) * 0.3f) / (1 + 14 * r * r) * Math.Clamp(2.2f - r, 0, 1);
                }
                b[o + 2] = (byte)Math.Clamp(MathF.Sqrt(Math.Min(1, glow)) * 255 + 0.5f, 0, 255);
            }
        });
        Smooth(slices, d, nx, ny, nz); var a = new Godot.Collections.Array<Image>(); foreach (var s in slices) a.Add(Image.CreateFromData(nx, ny, false, Image.Format.Rgba8, s)); var fog = new ImageTexture3D(); fog.Create(Image.Format.Rgba8, nx, ny, nz, false, a); return new Block(look, fog, at, half, d, new(nx, ny, nz));
    }

    /// <summary>The finished light, evened out with its neighbours, or a slope shows the grid it was worked out on.</summary>
    static void Smooth(byte[][] slices, float[] d, int nx, int ny, int nz)
    {
        for (int way = 0; way < 3; way++)
        {
            var from = slices.Select(s => (byte[])s.Clone()).ToArray(); int w = way;
            Parallel.For(0, nz, z =>
            {
                for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                {
                    int i = (z * ny + y) * nx + x, o = (y * nx + x) * 4; if (d[i] < -0.5f) continue; int g = 2 * from[z][o + 1], b = 2 * from[z][o + 2], n = 2;
                    for (int by = -1; by <= 1; by += 2) { int X = x + (w == 0 ? by : 0), Y = y + (w == 1 ? by : 0), Z = z + (w == 2 ? by : 0); if (X < 0 || Y < 0 || Z < 0 || X >= nx || Y >= ny || Z >= nz || d[(Z * ny + Y) * nx + X] < -0.5f) continue; int q = (Y * nx + X) * 4; g += from[Z][q + 1]; b += from[Z][q + 2]; n++; }
                    slices[z][o + 1] = (byte)((g + n / 2) / n); slices[z][o + 2] = (byte)((b + n / 2) / n);
                }
            });
        }
    }
    static readonly Vector3[] Ways = [Vector3.Up, new Vector3(0.80f, 0.55f, 0.24f).Normalized(), new Vector3(-0.24f, 0.55f, 0.80f).Normalized(), new Vector3(-0.80f, 0.55f, -0.24f).Normalized(), new Vector3(0.24f, 0.55f, -0.80f).Normalized()];
    /// <summary>For every spot how far it is to the nearest one with cloud in it (units, a little less): the picture may jump that far.</summary>
    static float[] Skip(float[] d, int nx, int ny, int nz, float cell, float thin)
    {
        var s = new float[d.Length]; for (int i = 0; i < d.Length; i++) s[i] = d[i] > thin ? 0 : 1e6f; float c1 = cell, c2 = cell * 1.4142f, c3 = cell * 1.7320f;
        void Pass(int from, int to, int by)
        {
            for (int z = by > 0 ? 0 : nz - 1; z >= 0 && z < nz; z += by) for (int y = by > 0 ? 0 : ny - 1; y >= 0 && y < ny; y += by) for (int x = by > 0 ? 0 : nx - 1; x >= 0 && x < nx; x += by)
            {
                int i = (z * ny + y) * nx + x; float v = s[i]; if (v == 0) continue;
                for (int dz = -1; dz <= 0; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dz == 0 && (dy > 0 || dy == 0 && dx >= 0)) continue; int X = x + dx * by, Y = y + dy * by, Z = z + dz * by; if (X < 0 || Y < 0 || Z < 0 || X >= nx || Y >= ny || Z >= nz) continue;
                    int k = Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz); v = Math.Min(v, s[(Z * ny + Y) * nx + X] + (k == 1 ? c1 : k == 2 ? c2 : c3));
                }
                s[i] = v;
            }
        }
        Pass(0, 0, 1); Pass(0, 0, -1); for (int i = 0; i < s.Length; i++) s[i] = Math.Max(0, s[i] * 0.94f - cell * 0.9f); return s;
    }

    /// <summary>Every layer of the noise lies at an angle of its own. On one lattice the bulges line up in rows, and from above the cloud looks like a box.</summary>
    static Basis[] Turned(int seed) => Enumerable.Range(0, 8).Select(i => new Basis(new Vector3(SpaceLook.Hash(i, 1, 640 + seed) - 0.5f, 0.8f, SpaceLook.Hash(i, 2, 640 + seed) - 0.5f).Normalized(), 0.4f + i * 2.4f + seed) * new Basis(Vector3.Right, 0.5f + i * 1.3f)).ToArray();
    static float Puffs(Vector3 p) => Math.Min(MathF.Abs(2 * SkyNoise.N3(p) - 1) * 1.75f, 1);
    static float Thread(Vector3 p) { float v = 1 - MathF.Abs(2 * SkyNoise.N3(p) - 1); return v * v; }

    /// <summary>How thick the cloud is at a place, before it is cut off at 0: a body as wide as its circles, flat below and domed above, with a structure of its kind on it. The structure moves its edge by no
    /// more than about 100 m.</summary>
    const float Veils = 2.6f; // so many times its radius a round's veil blows off
    /// <summary>What all spots over one place of the ground share: how deep it lies in the rounds (Sum), the nearest middle (in shares of its radius), how tall they are, how far it lies in the lee of one, how torn they are.</summary>
    static (float Sum, float Mid, float Tall, float Lee, float Fray) Above(Vector3 p, (Vector2 At, float R, float Tall, float Fray)[] balls, CloudLook look)
    {
        float sum = 0, mid = 9, tall = 0, lee = 0, fray = 0, torn = look.Wind.Length(); foreach (var (at, r0, t0, f0) in balls) { float u = new Vector2(p.X - at.X, p.Z - at.Y).Length() / r0, w0 = MathF.Exp(Math.Min((1 - u) * r0, 40)); mid = Math.Min(mid, u); sum += w0; tall += w0 * t0; fray += w0 * f0; }
        if (torn > 0) { var way = look.Wind / torn; foreach (var (at, r0, _, f0) in balls) { var e = (new Vector2(p.X, p.Z) - at) / r0; float along = e.Dot(way), across = e.Cross(way); if (along <= 0 || along > Veils) continue; float wide = 0.92f - 0.26f * along; lee = Math.Max(lee, MathF.Exp(-across * across / (wide * wide) * 1.6f) * (1 - along / Veils) * (f0 > 0 ? SkyNoise.Step(0, 0.9f, along) : 1)); } } // it begins at the round's middle: a torn round is too thin to hide a sharp beginning
        return (sum, mid, tall, lee, sum > 1e-12f ? fray / sum : 0);
    }
    static float Thick(Vector3 p, (float Sum, float Mid, float Tall, float Lee, float Fray) over, CloudLook look, float up, float down, Basis[] turned)
    {
        var (sum, mid, tall, lee, fray) = over; var spot = p; float torn = look.Wind.Length(), veil = -1.2f; var way = torn > 0 ? look.Wind / torn : Vector2.Zero;
        if (lee > 0.02f && Math.Abs(p.Y) < 9) { float a = p.X * way.X + p.Z * way.Y, c = p.X * way.Y - p.Z * way.X; var s = new Vector3(a * 0.020f, p.Y * 0.11f, c * 0.115f + 0.5f * SkyNoise.N3(new Vector3(a * 0.05f, 3, c * 0.05f))) + Vector3.One * look.Seed * 3.7f; float t = 0.55f * Thread(s) + 0.45f * Thread(s * 2.3f + Vector3.One * 5); veil = -0.30f + torn * lee * (0.10f + 0.62f * t) - p.Y * p.Y * 0.006f; }
        float rag = 0; if (torn > 0 && look.Ragged > 0) { float a = p.X * way.X + p.Z * way.Y, c = p.X * way.Y - p.Z * way.X; var s = new Vector3(a * 0.022f, p.Y * 0.07f, c * 0.13f + 0.6f * SkyNoise.N3(new Vector3(a * 0.05f, 7, c * 0.05f))) + Vector3.One * (look.Seed * 2.9f); rag = look.Ragged * (0.6f * Thread(s) + 0.4f * Thread(s * 2.3f + Vector3.One * 5) - 0.52f); }
        up *= sum > 1e-12f ? tall / sum : 1;
        float outside = -MathF.Log(sum + 1e-30f), edge = Math.Max(0, 1 + outside / Rim - (p.Y < 0 ? look.Loose * 0.45f * SkyNoise.Step(0, 0.7f, -p.Y / down) : 0)), y = p.Y > 0 ? p.Y / up : p.Y / down * 0.7f; bool tower = look.Form == CloudLook.Shape.Tower;
        float dome = tower ? 0.05f : 0.12f, r = MathF.Sqrt(edge * edge + dome * mid * mid + y * y); if (r > 1.9f) return Math.Max(veil, -1.2f);
        p = (p + new Vector3(look.Seed * 7.3f, 0, look.Seed * 3.1f)) * (look.Coarse * 0.15f); if (torn > 0) { var w3 = new Vector3(way.X, 0, way.Y); p -= w3 * (p.Dot(w3) * look.Long * torn); } if (look.Form == CloudLook.Shape.Wisp) p.Y *= 0.8f; Vector3 T(int i) => turned[i] * p; var one = Vector3.One;
        var w = 0.5f * new Vector3(SkyNoise.N3(T(0) * 1.4f), SkyNoise.N3(T(1) * 1.4f + one * 3), SkyNoise.N3(T(2) * 1.4f + one * 7)); p += look.Form == CloudLook.Shape.Wisp ? w * 1.5f : look.Form == CloudLook.Shape.Heap ? w * 1.6f : w; float rough = look.Form == CloudLook.Shape.Heap ? 0.4f + 1.4f * SkyNoise.Step(0.32f, 0.68f, SkyNoise.N3(T(7) * 0.9f + one * 21)) : 1; // many small heads here, few there: the same size of them everywhere looks like coral
        float k = Math.Min(edge, 1); float W(float inside, float rim) => inside + (rim - inside) * k; // large round domes on the body, smaller bulges round its edge: the same bulges on the body would stand up like fingers
        float n = look.Form switch
        {
            CloudLook.Shape.Wisp => SkyNoise.N3(T(0) * 0.7f + one * 11) * W(0.40f, 0.26f) + Puffs(T(3) * 1.2f) * W(0.30f, 0.22f) + Thread(T(4) * 1.9f + one * 4) * W(0.16f, 0.26f) + Puffs(T(5) * 4.6f + one * 9) * W(0.12f, 0.20f) + Puffs(T(6) * 10.5f + one * 2) * W(0.04f, 0.08f),
            CloudLook.Shape.Heap => SkyNoise.N3(T(0) * 0.6f + one * 11) * W(0.36f, 0.22f) + Puffs(T(3) * 1.15f) * W(0.32f, 0.28f) + rough * (Puffs(T(4) * 2.7f + one * 4) * W(0.15f, 0.26f) + Puffs(T(5) * 6 + one * 9) * W(0.08f, 0.14f) + Puffs(T(6) * 12.3f + one * 2) * W(0.03f, 0.05f)) + (1 - rough) * W(0.12f, 0.20f) + W(0.05f, 0),
            CloudLook.Shape.Dust => -0.31f + SkyNoise.N3(T(0) * 0.8f + one * 11) * W(0.52f, 0.46f) + SkyNoise.N3(T(3) * 1.9f) * W(0.46f, 0.44f) + Thread(T(4) * 2.4f + one * 4) * W(0.22f, 0.30f) + SkyNoise.N3(T(5) * 4.6f + one * 9) * W(0.30f, 0.32f) + Thread(T(6) * 8.5f + one * 2) * W(0.13f, 0.16f),
            _ => SkyNoise.N3(T(0) * 0.8f + one * 11) * W(0.34f, 0.18f) + Puffs(T(3) * 1.5f) * W(0.30f, 0.24f) + Puffs(T(4) * 3.4f + one * 4) * W(0.13f, 0.34f) + Puffs(T(5) * 7 + one * 9) * W(0.06f, 0.18f) + Puffs(T(6) * 12.3f + one * 2) * W(0.03f, 0.05f) + W(0.06f, 0),
        };
        float low = look.Tops.Length > 0 && sum > 1e-12f ? Math.Clamp(1 - tall / sum, 0, 0.6f) : 0; /* a head is as big on a tower as elsewhere: measured by the tower's height it would come off its top in crumbs */ float bulge = (n - 0.50f) * (1.75f + 1.2f * low) * (1 + (Math.Min(1, 12.5f / up) - 1) * y * y / Math.Max(r * r, 0.01f)), v = 1.14f - r + W(bulge, Math.Clamp(bulge * (1 + 0.5f * torn), -0.34f - 0.22f * torn, 0.42f));
        if (fray > 0.01f && torn > 0) // torn into threads along the wind, finer and finer towards its end
        {
            float a = spot.X * way.X + spot.Z * way.Y, c = spot.X * way.Y - spot.Z * way.X, seed = look.Seed * 5.3f; var s = new Vector3(a * 0.011f + seed, spot.Y * 0.08f, c * 0.19f + 1.1f * SkyNoise.N3(new Vector3(a * 0.030f, 5, c * 0.04f + seed)));
            float t = 0.62f * SkyNoise.N3(s) + 0.38f * SkyNoise.N3(new Vector3(s.X * 1.9f, s.Y * 2, s.Z * 2.3f) + one * 3); v -= 5.5f * Math.Max(0, 0.27f + 0.40f * fray - t) * Math.Min(1, fray * 3) + 0.10f * fray; v = Math.Min(v, Mathf.Lerp(1.4f, 0.05f, MathF.Sqrt(SkyNoise.Step(0.25f, 0.95f, fray)))); // and ever thinner: one sees through its end
        }
        return Math.Max(v + (rag > 0 ? 0.2f : 1) * rag * k * k, veil); /* more is torn out of it than hangs out: long tongues stand up like claws */
    }

    /// <summary>The finished pictures of the place's shadows with those of its clouds laid over them.</summary>
    public static SpaceBake.Shade Shadows(Prepared all, Vector3 sun, SpaceBake.Shade shade)
    {
        var clouds = all.Blocks; if (clouds.Length == 0) return shade; var li = shade.Light.GetImage(); li.ClearMipmaps(); int n = li.GetWidth(); var light = li.GetData();
        var alone = Shadows(clouds, sun, light, n, SpaceBake.Span, SpaceBake.TopHigh); li = Image.CreateFromData(n, n, false, Image.Format.R8, light); li.GenerateMipmaps(); return new(ImageTexture.CreateFromImage(li), shade.Top) { Clouds = ImageTexture.CreateFromImage(Image.CreateFromData(ShadeCells, ShadeCells, false, Image.Format.Rgh, alone)) };
    }

    const int ShadeCells = 512;
    /// <summary>The clouds' shadows, laid over the picture of what every spot of the gas sees of the sun, and once more alone (two half numbers a cell: how much of the sun they take, and how high the shadow reaches; tall: 1.0 of that, units).
    /// Alone, because a solid thing asks for solid shadows with a sharp edge, and the edge of a cloud's shadow is soft: asked for in the same way it lay on a rock as a row of teeth.</summary>
    static byte[] Shadows(IReadOnlyList<Block> clouds, Vector3 sun, byte[] light, int n, float span, float tall)
    {
        const int M = ShadeCells; var alone = new byte[M * M * 4]; var rough = new float[M * M]; var high = new float[M * M]; float step = span / M; Array.Fill(rough, 1);
        foreach (var c in clouds)
        {
            var (nx, ny, nz) = (c.Size.X, c.Size.Y, c.Size.Z); Vector3 lo = c.At - c.Half, hi = c.At + c.Half; float run = (hi.Y - Gas) / sun.Y; int x0 = (int)((Math.Min(lo.X, lo.X - sun.X * run) + span / 2) / step) - 1, x1 = (int)((Math.Max(hi.X, hi.X - sun.X * run) + span / 2) / step) + 1, z0 = (int)((Math.Min(lo.Z, lo.Z - sun.Z * run) + span / 2) / step) - 1, z1 = (int)((Math.Max(hi.Z, hi.Z - sun.Z * run) + span / 2) / step) + 1;
            Parallel.For(Math.Max(0, z0), Math.Min(M, z1 + 1), z =>
            {
                for (int x = Math.Max(0, x0); x < Math.Min(M, x1 + 1); x++)
                {
                    var p = new Vector3((x + 0.5f) * step - span / 2, Gas, (z + 0.5f) * step - span / 2); float od = 0, last = 0;
                    for (float t = 0.5f; t < run; t += 1.1f) { var q = p + sun * t; if (q.X <= lo.X || q.Z <= lo.Z || q.Y <= lo.Y || q.X >= hi.X || q.Y >= hi.Y || q.Z >= hi.Z) continue; float v = c.Thick[((int)((q.Z - lo.Z) / (hi.Z - lo.Z) * nz) * ny + (int)((q.Y - lo.Y) / (hi.Y - lo.Y) * ny)) * nx + (int)((q.X - lo.X) / (hi.X - lo.X) * nx)]; if (v > 0) { od += Math.Min(1, v * c.Look.Hard) * 1.1f; last = t * sun.Y; } }
                    if (od <= 0) continue; int i = z * M + x; rough[i] *= 1 - c.Look.Shade * (1 - MathF.Exp(-od * 0.45f)); high[i] = Math.Max(high[i], last);
                }
            });
        }
        Parallel.For(0, n, y =>
        {
            float v = (y + 0.5f) / n * M - 0.5f; int yi = Math.Clamp((int)v, 0, M - 2); v = Math.Clamp(v - yi, 0, 1);
            for (int x = 0; x < n; x++) { float u = (x + 0.5f) / n * M - 0.5f; int xi = Math.Clamp((int)u, 0, M - 2), i = yi * M + xi; u = Math.Clamp(u - xi, 0, 1); float a = rough[i] + (rough[i + 1] - rough[i]) * u, b = rough[i + M] + (rough[i + M + 1] - rough[i + M]) * u; a += (b - a) * v; if (a < 0.999f) light[y * n + x] = (byte)(light[y * n + x] * a + 0.5f); }
        });
        var cells = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Half>(alone.AsSpan()); for (int i = 0; i < M * M; i++) { cells[2 * i] = (Half)(1 - rough[i]); cells[2 * i + 1] = (Half)(high[i] / tall); } return alone;
    }

    // ---------------------------------------------------------------- in the picture

    public IReadOnlyList<ShaderMaterial> Mats => _mats; readonly List<ShaderMaterial> _mats = new();
    /// <summary>What each covers: the middle and half the size of the box round its rounds (units, x and z).</summary>
    public IEnumerable<Vector4> Over => _clouds.Select(c => { var r = c.Block.Look.Rounds; float x0 = r.Min(q => q.X - q.R), x1 = r.Max(q => q.X + q.R), z0 = r.Min(q => q.Z - q.R), z1 = r.Max(q => q.Z + q.R); return new Vector4(x0 + x1, z0 + z1, x1 - x0, z1 - z0) / (2 * U); });

    /// <summary>What the scene tells about the gas, the shadows and the light of fire: the clouds, and the haze round them.</summary>
    public IEnumerable<ShaderMaterial> Told => _haze == null ? _mats : _mats.Concat(_clouds.Select(c => c.Half)).Append(_show).Append(_haze).Concat(_veils == null ? [] : [_veils]); readonly ShaderMaterial _haze, _veils; readonly float _most; readonly MeshInstance3D _drapes;

    public SpaceClouds(Prepared all, Camera3D cam, SpaceBehind behind, (float Much, Vector3 Shines) under = default)
    {
        var blocks = all.Blocks; if (blocks.Length > 0)
        {
            AddChild(_half = new SpaceHalf(cam, true)); _half.Before += Order; _show = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud_show"), RenderPriority = 1 }; _half.Show(_show);
            AddChild(_sheet = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _show, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2 });
            _haze = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud_haze"), RenderPriority = -60 }; _haze.Put("haze_map", all.Haze); _haze.Put("glow_map", all.Glow); _haze.Put("shines", under.Shines); _haze.Put("pale", blocks[0].Look.Pale);
            AddChild(new MeshInstance3D { Mesh = all.Sheet, Position = Vector3.Down * 75, MaterialOverride = _haze, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2, IgnoreOcclusionCulling = true });
            if (all.Veils is var (ink, map, sheet, deep))
            {
                _veils = new ShaderMaterial { Shader = SpaceLook.Shader("space_veils"), RenderPriority = 100 /* last of all that lies behind the battle */ }; _veils.Put("veil_map", map); _veils.Put("deeper", deep); _veils.Put("wind", ink.Wind); _veils.Put("veils", _most = ink.Most); _veils.Put("lit", ink.Lit); _veils.Put("other", ink.Other); _veils.Put("shade", ink.Shade); _veils.Put("pale", ink.Pale); _veils.Put("under", under.Much); _veils.Put("shines", under.Shines);
                _drapes = new MeshInstance3D { Mesh = sheet, Position = Vector3.Down * 75, MaterialOverride = _veils, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true }; AddChild(_drapes); behind.Take(_drapes);
            }
        }
        foreach (var b in blocks)
        {
            var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_clouds"), RenderPriority = 1 }; var half = _half.Layer(SpaceLook.Shader("space_clouds_half")); var l = b.Look; foreach (var q in new[] { m, half }) Dye(q, b);
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = b.Half * 2 * U }, Position = b.At * U, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2 }); _clouds.Add((b, m, half)); _mats.Add(m); Light(l);
        }
        var at = new Vector3[8]; var size = new Vector3[8]; for (int i = 0; i < blocks.Length; i++) { at[i] = blocks[i].At; size[i] = blocks[i].Half; } foreach (var m in _mats.Append(_show).Where(m => m != null)) { m.Put("all_at", at); m.Put("all_half", size); m.Put("all_n", blocks.Length); }
    }

    static void Dye(ShaderMaterial m, Block b)
    {
        var l = b.Look; m.Put("block", b.Fog); m.Put("fine_map", SkyNoise.Fine); m.Put("at", b.At); m.Put("half_size", b.Half); m.Put("hard", l.Hard); m.Put("grain", l.Grain); m.Put("wind", l.Wind); m.Put("thick", l.Thick); m.Put("thin", Thin(l));
        m.Put("lit", l.Lit!.Value); m.Put("edge", l.Edge!.Value); m.Put("body", l.Body!.Value); m.Put("deep", l.Deep!.Value); m.Put("in_shade", l.InShade); m.Put("bolt", l.Bolt); m.Put("pale", l.Pale); m.Put("within", l.Within.W > 0 ? 1f : 0f); m.Put("threads", l.Form is CloudLook.Shape.Wisp or CloudLook.Shape.Dust ? 1f : 0f);
        var glow = l.Stars.Length == 0 ? Vector3.Zero : l.Stars.Aggregate(Vector3.Zero, (a, s) => a + s.Colour) / l.Stars.Length; m.Put("glow", glow); m.Put("up", l.High / U); m.Put("loose", l.Loose); m.Put("sky", l.Stars.Length == 0 ? l.Sky : 0f); m.Put("down", Math.Min(l.Down / U, -Gas + 3));
    }

    /// <summary>Which parts are on (<see cref="SpaceLook.Shader"/>).</summary>
    public void Set(params string[] without) { foreach (var (_, m, half) in _clouds) { m.Shader = SpaceLook.Shader("space_clouds", without); half.Shader = SpaceLook.Shader("space_clouds_half", without); } if (_show != null) { _show.Shader = SpaceLook.Shader("space_cloud_show", without); _sheet.Visible = true; } }
    /// <summary>When a battle gets slow (<see cref="SpacePace"/>), 0 to 1: at 1 the clouds are drawn at two thirds of their size, on a fine screen that is a third of it, and in longer steps, and the veils between them are gone.</summary>
    public void Simpler(float much) { if (_half == null) return; if (_drapes != null) { _veils.Put("veils", _most * (1 - much)); _drapes.Visible = much < 1; } _half.Share = 1 - much / 3; foreach (var (_, m, half) in _clouds) { m.Put("rough", much); half.Put("rough", much); } }
    /// <summary>The same for the haze round them: only its broad shapes.</summary>
    public void Thinner(float much) => _haze?.Put("rough", much);
    /// <summary>For measuring: every cloud walked through in the scene, white where it hides.</summary>
    public void White() { foreach (var m in _mats) m.Shader = SpaceLook.Shader("space_clouds", "NO_DOTS", "NO_FIRE_LIGHT", "WHITE"); if (_sheet != null) _sheet.Visible = false; }

    /// <summary>Before every picture: the farthest cloud lowest, and each only where its block lies in the picture.</summary>
    void Order(Vector3 eye)
    {
        _half.Sort(i => -(eye / U - _clouds[i].Block.At).LengthSquared()); foreach (var (b, _, half) in _clouds) half.Put("window", _half.Window(b.At * U, b.Half * U));
    }

    /// <summary>The stars themselves: a hard point in a soft light, drawn over the cloud they stand in.</summary>
    void Light(CloudLook look)
    {
        foreach (var s in look.Stars.Where(s => s.Point > 0))
        {
            var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_cloud_star"), RenderPriority = 2 }; m.Put("colour", s.Colour * s.Point); float wide = Math.Clamp(s.Reach * 0.55f, 200, 900);
            AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * wide * 2 }, Position = new Vector3(s.X, s.Up, s.Z), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = 2, ExtraCullMargin = wide });
        }
    }

    static float Roll(int n, int k, int seed) => SpaceLook.Hash(n, k, seed);
    /// <summary>The lightning of a cloud at a moment: where (units) and how bright, 0 to 1. A bolt flickers two to four times within half a second.</summary>
    public static (Vector3 At, float Bright) Bolt(Block b, int cloud, float t)
    {
        var l = b.Look; if (l.Lightning <= 0) return default; float every = 60 / l.Lightning; int n = (int)MathF.Floor(t / every); float from = (n + 0.75f * Roll(n, 1, 900 + cloud)) * every, age = t - from; if (age < 0 || age > 0.7f) return default;
        float bright = 0; int strokes = 2 + (int)(2.99f * Roll(n, 2, 900 + cloud)); for (int i = 0; i < strokes; i++) { float a = age - i * (0.07f + 0.09f * Roll(n, 3 + i, 900 + cloud)); if (a >= 0) bright = Math.Max(bright, MathF.Exp(-a * 11) * (0.55f + 0.45f * Roll(n, 9 + i, 900 + cloud))); }
        var c = l.Rounds[(int)(Roll(n, 20, 900 + cloud) * 0.999f * l.Rounds.Length)]; float w = Roll(n, 21, 900 + cloud) * Mathf.Tau, r = 0.6f * MathF.Sqrt(Roll(n, 22, 900 + cloud)) * c.R; return (Place(c.X + r * MathF.Cos(w), c.Z + r * MathF.Sin(w), (0.62f + 0.33f * Roll(n, 23, 900 + cloud)) * l.High * l.Top(c.X, c.Z)), bright);
    }

    readonly Vector4[] _ships = new Vector4[24];
    /// <summary>The ships the player sees, his own and the enemy's (metres, and how far round each): a cloud thins out over them so that their hulls can be read. Never told about one he does not see: the hole would give it away.</summary>
    public void Uncover(IEnumerable<(Vector3 At, float Round)> ships)
    {
        var all = ships.ToArray(); int i = 0; foreach (var (b, m, half) in _clouds) // each cloud hears only of the ships in it or close by
        {
            int n = 0; foreach (var (at, round) in all) if (n < _ships.Length && MathF.Abs(at.X / U - b.At.X) < b.Half.X + 20 && MathF.Abs(at.Z / U - b.At.Z) < b.Half.Z + 20) _ships[n++] = new Vector4(at.X, at.Y, at.Z, round) / U;
            foreach (var q in new[] { m, half }) { q.Put("ships", _ships); q.Put("ship_count", n); q.Put("furrows", _cut[i]); } _cut[i++] = Nowhere;
        }
    }

    static readonly Vector4 Nowhere = new(1e5f, 1e5f, -1e5f, -1e5f); readonly Vector4[] _cut = Enumerable.Repeat(Nowhere, 32).ToArray(); // from x, z to x, z, units
    /// <summary>A ship the player sees was here a moment ago (metres, and how wide its furrow is): only that piece of the clouds it went through looks for furrows in this picture.</summary>
    public void Cut(Vector3 at, float wide) { for (int i = 0; i < _clouds.Count; i++) { var b = _clouds[i].Block; if (MathF.Abs(at.X - b.At.X * U) < b.Half.X * U + wide && MathF.Abs(at.Z - b.At.Z * U) < b.Half.Z * U + wide) { var c = _cut[i]; float x = at.X / U, z = at.Z / U, w = wide / U + 9; _cut[i] = new(Math.Min(c.X, x - w), Math.Min(c.Y, z - w), Math.Max(c.Z, x + w), Math.Max(c.W, z + w)); } } }

    readonly Vector4[] _holes = new Vector4[6]; readonly float[] _torn = new float[6];
    /// <summary>The blast of a ship tears a cloud open, and it closes again slowly (QA-209: the last kill of a battle was hidden in one). metres, how far round, how much is gone. Only for a death the player sees.</summary>
    public void Tear(IEnumerable<(Vector3 At, float Round, float Gone)> blasts)
    {
        var all = blasts.Where(b => b.Gone > 0).OrderByDescending(b => b.Gone * b.Round).ToArray(); if (all.Length == 0 && !_tears) return; _tears = all.Length > 0;
        foreach (var (b, m, half) in _clouds) // each cloud hears only of its own holes
        {
            int n = 0; foreach (var (at, round, gone) in all) if (n < _holes.Length && MathF.Abs(at.X / U - b.At.X) < b.Half.X + round / U && MathF.Abs(at.Z / U - b.At.Z) < b.Half.Z + round / U) { _holes[n] = new Vector4(at.X, at.Y, at.Z, round) / U; _torn[n++] = gone; }
            foreach (var q in new[] { m, half }) { q.Put("holes", _holes); q.Put("torn", _torn); q.Put("hole_count", n); }
        }
    }
    bool _tears;

    /// <summary>Which cloud a spot of the ships' plane lies in (metres; -1: none).</summary>
    public int At(Vector3 p)
    {
        for (int i = 0; i < _clouds.Count; i++) { var b = _clouds[i].Block; if (MathF.Abs(p.X / U - b.At.X) < b.Half.X && MathF.Abs(p.Z / U - b.At.Z) < b.Half.Z) foreach (var (x, z, r) in b.Look.Rounds) if ((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < r * r) return i; }
        return -1;
    }
    /// <summary>How much of a spot (metres) the clouds hide from the eye, 0 to 1: it walks through each block towards the eye, 100 to 200 m a step, and asks what the cloud is made of there. Furrows and torn holes do not count.
    /// The Storm's walls stand a kilometre and more high: from low down they also cover what lies far behind them. In plain numbers, for it is asked hundreds of times a picture.</summary>
    public float Deep(Vector3 p, Vector3 eye)
    {
        float px = p.X / U, py = p.Y / U, pz = p.Z / U, wx = eye.X / U - px, wy = eye.Y / U - py, wz = eye.Z / U - pz, far = MathF.Sqrt(wx * wx + wy * wy + wz * wz), hidden = 0; if (far < 1) return 0; wx /= far; wy /= far; wz /= far;
        for (int c = 0; c < _clouds.Count; c++)
        {
            var b = _clouds[c].Block; float ex = px - b.At.X, ey = py - b.At.Y, ez = pz - b.At.Z, from = 0, to = far; Inside(ex, wx, b.Half.X, ref from, ref to); Inside(ey, wy, b.Half.Y, ref from, ref to); Inside(ez, wz, b.Half.Z, ref from, ref to); if (to <= from) continue;
            int nx = b.Size.X, ny = b.Size.Y, nz = b.Size.Z; float cx = nx / (2 * b.Half.X), cy = ny / (2 * b.Half.Y), cz = nz / (2 * b.Half.Z), step = Math.Clamp((to - from) / 14, 2.2f, 4.4f), much = step * b.Look.Thick * 1.6f, hard = b.Look.Hard; var cells = b.Thick;
            for (float t = from + step * 0.5f; t < to; t += step)
            {
                int x = (int)((ex + wx * t + b.Half.X) * cx), y = (int)((ey + wy * t + b.Half.Y) * cy), z = (int)((ez + wz * t + b.Half.Z) * cz); if ((uint)x >= (uint)nx || (uint)y >= (uint)ny || (uint)z >= (uint)nz) continue;
                float thick = cells[(z * ny + y) * nx + x] * hard; if (thick <= 0) continue; hidden += (thick < 1 ? thick : 1) * much; if (hidden > 4) return 1;
            }
        }
        return 1 - MathF.Exp(-hidden);
    }
    /// <summary>The piece of a way (from, to) that lies between two sheets, so far on either side of the middle.</summary>
    static void Inside(float at, float way, float half, ref float from, ref float to) { if (MathF.Abs(way) < 1e-5f) { if (MathF.Abs(at) > half) to = -1; return; } float a = (-half - at) / way, b = (half - at) / way; from = Math.Max(from, Math.Min(a, b)); to = Math.Min(to, Math.Max(a, b)); }
    public CloudLook Look(int cloud) => _clouds[cloud].Block.Look;

    /// <summary>One picture: its moment. light: told where a flash lights the gas and the hulls (metres, colour, reach). haze: the same for a light that never goes out; the gas only, its rocks and hulls have a lamp that stands there (<see cref="SpaceMap.More"/>).</summary>
    public void Show(float t, Action<Vector3, Vector3, float> light = null, Action<Vector3, Vector3, float> haze = null)
    {
        for (int i = 0; i < _clouds.Count; i++)
        {
            var (b, m, half) = _clouds[i]; var (at, bright) = Bolt(b, i, t); var flash = new Vector4(at.X, at.Y, at.Z, bright); if (b.Look.Within is { W: > 0 } own) { float now = own.W * (1 + 0.07f * MathF.Sin(t * 0.7f)); flash = new(own.X / U, own.Y / U, own.Z / U, now); haze?.Invoke(new(own.X, own.Y, own.Z), b.Look.Bolt * (1.15f * now), 3600); } m.Put("flash", flash); half.Put("flash", flash); if (bright > 0.02f) light?.Invoke(at * U, b.Look.Bolt * (3.2f * bright), 1500);
        }
    }
}
