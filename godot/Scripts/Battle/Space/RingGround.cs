using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The ring one fights in (Paul, 2026-12-27: "the fight should happen here, not above the planet"): the ground of every place in a ring. One flat ring close below the ships, small enough that a picture shows it bend; everything in a place goes round its ONE middle,
/// or the stones are a patch of things to play with on top of a picture. The planet is out of sight, its shadow lies across the field as one long edge (Paul, 21:16: "the main thing I want to keep is the planet's shadow").
/// The great stones do in it what they would do in a real one (Paul, 21:31: "pay attention to accretion"): each sweeps a lane that closes behind it, and wears what it has swept. Looks only: rocks and starts know nothing of it.
/// What differs from place to place are numbers: which way it runs, its pieces, its colours. ring_ground.gdshaderinc draws it. Kilometres in here.
/// </summary>
public sealed record RingGround
{
    /// <summary>Degrees the ring runs aslant under the field; from the planet's middle to the middle of the field along the ring.</summary>
    public float Side { get; init; } = -18; public float Far { get; init; } = 26;
    /// <summary>The radius of the planet as its shadow has it, and as its ball is drawn: smaller, or a pale lid lies at the upper edge of the widest picture.</summary>
    public float Large { get; init; } = 12; public float Ball { get; init; } = 7.6f;
    /// <summary>Over how many kilometres it thins out at its outer edge.</summary>
    public float Rim { get; init; } = 2;
    /// <summary>How deep under the ships it lies.</summary>
    public float Low { get; init; } = 0.25f;
    /// <summary>The shadow: how many degrees its axis is turned from the way from the planet to the field; how soft its edge is.</summary>
    public float Shade { get; init; } = 14; public float Soft { get; init; } = 1;
    /// <summary>1: near the field its streams swing in and out as the banks of The Dust Ring do that lie in them (DustRing.Swing). 0: clean circles.</summary>
    public float Swing { get; init; }

    /// <summary>The lane a great stone has swept: how broad beside it, in halves of its own breadth, and how many of those it takes to close, on the side where it reaches far and on the other. Nearer to the planet the ring runs faster than the stone: there the lane reaches ahead of it, on the outer side it trails behind.</summary>
    public Vector3 Lane { get; init; } = new(1.25f, 6, 1.5f);
    /// <summary>1: a lane does not end at an edge, it fills up again little by little along its way and towards the side where it is short. 0: it is as clean at its end as beside the stone.</summary>
    public float Thins { get; init; }
    /// <summary>How far the streams give way to it: 1 they run round it as water round a stone, 0 they are cut off at its lane.</summary>
    public float Bends { get; init; } = 0.8f;
    /// <summary>Which way everything goes round: 1 with <see cref="Side"/>, -1 against it.</summary>
    public float Goes { get; init; } = -1;

    /// <summary>The same in the field of an Edict, where everything stands 22/15 farther out.</summary>
    public RingGround In(bool wide) => wide ? this with { Grown = SpaceMap.WidePlaces, Far = Far * SpaceMap.WidePlaces, Large = Large * SpaceMap.WidePlaces, Ball = Ball * SpaceMap.WidePlaces } : this;
    float Grown { get; init; } = 1;

    Vector3 Along => new(MathF.Cos(Mathf.DegToRad(Side)), 0, MathF.Sin(Mathf.DegToRad(Side))); Vector3 To => new(MathF.Sin(Mathf.DegToRad(Side)), 0, -MathF.Cos(Mathf.DegToRad(Side)));
    /// <summary>The planet's middle: in the ring's own plane.</summary>
    public Vector3 World => To * Far + Vector3.Down * Low;
    /// <summary>Where the planet's day comes from. True to its shadow one would see nearly all of its night, a black disc with a bright rim, and that is a hole and no planet: so its sun stands farther to the side.</summary>
    public Vector3 Day => (Along * -0.80f * MathF.Sign(Shade) + Vector3.Up * 0.30f - To * 0.25f).Normalized();

    /// <summary>A place on the ring in kilometres, unturned (<see cref="SpaceSeen.Sky"/> turns it): so far along it, so far outward from the middle of the field (minus: towards the planet).</summary>
    public Vector3 On(float run, float off) { float a = run / Far; return Along * (Far + off) * MathF.Sin(a) + To * (Far - (Far + off) * MathF.Cos(a)) + Vector3.Down * Low; }

    /// <summary>How much of the sun gets past the planet to a spot of the field (metres), as the ring under it has it (rg_sun): for <see cref="SpaceMap.Night"/> (ships too) or <see cref="SpaceMap.Dusk"/> (only stones). Never less than <paramref name="least"/>: rocks in the shadow keep their shape.</summary>
    public Func<Vector3, float> Night(Basis sky, float least)
    {
        var along = sky * Along; var to = sky * To; float a = Mathf.DegToRad(Shade); return p => { float x = p.Dot(along) / 1000, y = Far - p.Dot(to) / 1000, beyond = x * MathF.Sin(a) + y * MathF.Cos(a), aside = x * MathF.Cos(a) - y * MathF.Sin(a), soft = Soft * (0.20f + 0.010f * beyond); return Mathf.Lerp(least, 1, SpaceForm.Soft(-soft, soft, MathF.Abs(aside) - Large)); };
    }

    /// <summary>Where a spot of the field (kilometres east and south) lies along the ring and outward from the field's middle.</summary>
    public Vector2 Lies(float east, float south) { float x = east * Along.X + south * Along.Z, y = Far - (east * To.X + south * To.Z); return new(MathF.Atan2(x, y) * Far, MathF.Sqrt(x * x + y * y) - Far); }
    /// <summary>The same picture for the small chart, coarser: how far from the planet's middle the stream comes from that lies there, whether a great stone has swept the spot (0) or not (1), and how much sun it has. stones: along the ring, outward, half as broad across it, half as long along it.</summary>
    public (float From, float Lane, float Sun) OnChart(float east, float south, Vector4[] stones)
    {
        var at = Lies(east, south); float off = at.Y, lane = 1; static float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        foreach (var k in stones)
        {
            float x = (at.X - k.X) * (Far + at.Y) / Far, y = at.Y - k.Y, z = k.Z, blade = S(-0.9f - 0.8f * Thins, 0.9f + 0.8f * Thins, -MathF.Sign(x * Goes) * y / z), past = Math.Max(MathF.Abs(x) - 0.6f * k.W, 0) / z / Mathf.Lerp(Lane.Z, Lane.Y, blade), shut = Math.Max(1 - past * past, 0), w = z * Lane.X * shut * shut;
            off -= MathF.Sign(y) * Bends * Math.Min(w * MathF.Exp(-Math.Max(MathF.Abs(y) - w, 0) / (1.3f * z)), MathF.Abs(y)); lane = Math.Min(lane, Mathf.Lerp(S(-0.1f, 0.2f, (MathF.Abs(y) - w) / z + 0.6f * S(0.45f, 0, shut)), 1, Thins * S(0.85f, 0.05f, shut)));
        }
        return (Far + off, lane, Night(Basis.Identity, 0)(new Vector3(east, 0, south) * 1000));
    }

    /// <summary>One piece of the ring, in kilometres outward from the planet's middle: how dense (1 hides what lies behind it), how light, how warm (0 to 1).</summary>
    public readonly record struct Piece(float From, float Till, float Dense, float Light, float Warm);
    /// <summary>The ring from its inner edge outward: its pieces, laid from streams of every width down to thirty metres, and dark clean cuts between them. The many fine lines that run into one another towards the edge are what says how large it is; evenly spaced they would be a gramophone record. Red how much there is, green how light, blue how warm, alpha how clumped. soft: how soft a piece's own edge is; grooved: how unlike its streams are, 0 not at all.</summary>
    public static ImageTexture Bands(float from, float till, int seed, float soft, float grooved, params Piece[] all)
    {
        const int N = 16384; var d = new byte[N * 4]; float S(float a, float b, float v) => SpaceForm.Soft(a, b, v); static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
        float Line(float r, float each, int k) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed + k), SpaceForm.Hash(i + 1, 0, 0, seed + k), f); }
        // plateaus with a clean edge somewhere between them: soft from one to the next they are planed wood
        float Step(float r, float each, int k) { float x = r / each; int i = (int)MathF.Floor(x); float at = 0.15f + 0.7f * SpaceForm.Hash(i, 1, 0, seed + k), w = 0.004f / each; return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed + k), SpaceForm.Hash(i + 1, 0, 0, seed + k), S(at - w, at + w, x - i)); }
        float Groove(float r, float each, float many, int k) { float x = r / each; int i = (int)MathF.Floor(x); float a = SpaceForm.Hash(i, 2, 0, seed + k), wide = 0.10f + 0.22f * a * a, off = MathF.Abs(x - i - 0.25f - 0.5f * SpaceForm.Hash(i, 3, 0, seed + k)); return SpaceForm.Hash(i, 4, 0, seed + k) > many ? 0 : S(wide + 0.03f, wide - 0.03f, off) * (0.6f + 0.4f * SpaceForm.Hash(i, 5, 0, seed + k)); }
        for (int i = 0; i < N; i++)
        {
            float r = from + (till - from) * (i + 0.5f) / N, mix = 0.14f * Line(r, 2.1f, 1) + 0.13f * Step(r, 0.43f, 2) + 0.21f * Step(r, 0.12f, 3) + 0.27f * Step(r, 0.055f, 4) + 0.25f * Step(r, 0.033f, 5), many = grooved * (0.35f + 0.60f * S(0.3f, 0.7f, Line(r, 1.7f, 6))), much = 0, light = 0.5f, warm = 0.5f, clump = 0.25f + 0.35f * Line(r, 3.1f, 10); float lined = 0.18f + 0.82f * S(0.32f, 0.60f, Line(r, 1.5f, 12)); mix = Mathf.Lerp(0.5f, mix, grooved * lined); many *= lined; // broad calm streams beside finely lined ones: lines of the same fineness everywhere are a gramophone record again
            foreach (var p in all) { float here = S(p.From - soft, p.From + soft, r) * S(p.Till + soft, p.Till - soft, r); if (p.Dense * here > much) much = p.Dense * here; light = Mathf.Lerp(light, p.Light, here); warm = Mathf.Lerp(warm, p.Warm, here); if (p.Till - p.From < 1) clump = Mathf.Lerp(clump, 1, here); }
            float open = (1 - 0.85f * Groove(r, 0.19f, many, 7)) * (1 - 0.6f * Groove(r, 0.075f, many, 8));
            d[i * 4] = B(much * (0.40f + 0.60f * S(0.30f, 0.55f, mix)) * open); d[i * 4 + 1] = B(Math.Clamp(light + 3.0f * (mix - 0.5f) + 0.45f * grooved * (Line(r, 5.3f, 11) - 0.5f), 0.02f, 1) * (0.3f + 0.7f * open)); d[i * 4 + 2] = B(warm + 0.6f * (Line(r, 3.7f, 9) - 0.5f) + 0.25f * (Step(r, 0.43f, 2) - 0.5f)); d[i * 4 + 3] = B(clump);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }

    /// <summary>The long shadows of the stones past the field's edge: what is worked out for the field (SpaceBake.Span) ends ten kilometres from its middle, and stones without a shadow out there would be a painted edge. One coarse picture of the ring from above, a stroke for every stone.
    /// stones: where they stand (metres, as the place draws them), their half breadth and half height.</summary>
    public void Beyond(ShaderMaterial m, SpaceSeen seen, IEnumerable<(Vector3 At, float Broad, float High)> stones)
    {
        const int N = 1024; float wide = 48000 * Grown, dot = wide / N; var light = new byte[N * N]; Array.Fill(light, (byte)255); var sun = seen.Sun.Way; var away = -new Vector2(sun.X, sun.Z).Normalized(); float flat = new Vector2(sun.X, sun.Z).Length() / sun.Y;
        foreach (var (at, broad, high) in stones)
        {
            // a stone that goes through the ring throws no shadow with what lies below it: on the sunny side of its middle only its own foot is dark, or it stands on a grey plate
            float over = at.Y + Low * 1000, foot = over < high ? broad * MathF.Sqrt(1 - over * over / (high * high)) : -1; var mid = new Vector2(at.X, at.Z) + away * over * flat; float half = MathF.Sqrt(broad * broad + high * high * flat * flat); int x0 = (int)((mid.X - half) / dot) + N / 2 - 1, x1 = (int)((mid.X + half) / dot) + N / 2 + 2, y0 = (int)((mid.Y - half) / dot) + N / 2 - 1, y1 = (int)((mid.Y + half) / dot) + N / 2 + 2;
            for (int y = Math.Max(0, y0); y < Math.Min(N, y1); y++) for (int x = Math.Max(0, x0); x < Math.Min(N, x1); x++)
            {
                var q = new Vector2((x + 0.5f - N / 2) * dot, (y + 0.5f - N / 2) * dot) - mid; float a = q.Dot(away) / half, b = (q.X * away.Y - q.Y * away.X) / broad, off = (MathF.Sqrt(a * a + b * b) - 1) * broad / dot; // in dots from its edge
                if (foot >= 0 && q.Dot(away) + over * flat < 0) off = ((q + away * over * flat).Length() - foot) / dot;
                byte here = (byte)(255 * Math.Clamp(0.5f + off * 0.7f, 0, 1)); if (here < light[y * N + x]) light[y * N + x] = here;
            }
        }
        m.Put("rg_beyond", ImageTexture.CreateFromImage(Image.CreateFromData(N, N, false, Image.Format.R8, light))); m.Put("rg_beyond_wide", wide / 1000);
    }

    /// <summary>All of it for a shader that draws it. blocks: the great stones of the field; more: others far off, where they stand (along the ring, outward), half as broad across it, half as long along it.</summary>
    public void Put(ShaderMaterial m, SpaceSeen seen, Func<float, float, ImageTexture> bands, float from, float till, SpaceBody[] blocks, params Vector4[] more)
    {
        var w = seen.Sky * World; m.Put("rg_along", seen.Sky * Along); m.Put("rg_to", seen.Sky * To); m.Put("rg_low", -Low); m.Put("rg_far", Far); m.Put("rg_world", new Vector4(w.X, w.Y, w.Z, Ball)); m.Put("rg_shade", new Vector3(Mathf.DegToRad(Shade), Soft, Large)); m.Put("rg_bands", bands(from, till)); m.Put("rg_from", new Vector2(from, till) * Grown);
        var at = new Vector4[16]; var foot = new Vector4[16]; int n = Math.Min(16, blocks.Length); var along = seen.Sky * Along; var to = seen.Sky * To;
        for (int i = 0; i < n; i++)
        {
            // its breadth across the ring and its length along it; and where it goes through the ring the ellipse that it fills there: half its length, half its breadth, the way it lies
            var all = new List<Vector2>(); var feet = new List<Vector2>(); var turn = blocks[i].Place;
            foreach (var v in blocks[i].Form.V) { var q = turn * v / 1000; float x = q.Dot(along), y = Far - q.Dot(to); var l = new Vector2(MathF.Atan2(x, y) * Far, MathF.Sqrt(x * x + y * y) - Far); all.Add(l); if (MathF.Abs(q.Y + Low) < 0.10f) feet.Add(l); }
            var (low, high) = Box(all, Vector2.Right); at[i] = new((low.X + high.X) / 2, (low.Y + high.Y) / 2, (high.Y - low.Y) / 2, (high.X - low.X) / 2); if (at[i].Z < 0.5f || feet.Count < 8) continue; // a small one floats over the ring and only grazes it
            var best = Vector2.Right; float least = float.MaxValue; for (int k = 0; k < 24; k++) { var way = Vector2.Right.Rotated(Mathf.Pi * k / 24); var (a, b) = Box(feet, way); float area = (b.X - a.X) * (b.Y - a.Y); if (area < least) { least = area; best = way; } }
            var (from1, till1) = Box(feet, best); foot[i] = new((till1.X - from1.X) / 2, (till1.Y - from1.Y) / 2, best.X, best.Y);
        }
        static (Vector2, Vector2) Box(List<Vector2> all, Vector2 way) { var low = Vector2.One * 1e9f; var high = -low; var aside = new Vector2(-way.Y, way.X); foreach (var p in all) { var q = new Vector2(p.Dot(way), p.Dot(aside)); low = low.Min(q); high = high.Max(q); } return (low, high); }
        for (int i = 0; i < more.Length && n < 16; i++) { foot[n] = new(more[i].W * 0.9f, more[i].Z * 0.9f, 1, 0); at[n++] = more[i]; }
        m.SetShaderParameter("rg_blocks", Variant.From(at)); m.SetShaderParameter("rg_feet", Variant.From(foot)); m.Put("rg_block_n", n); m.Put("rg_noise", SpaceLook.Noise); m.Put("rg_rim", Rim); m.Put("rg_swing", Swing); m.Put("rg_thins", Thins); m.Put("rg_lane", new Vector4(Lane.X, Lane.Y, Lane.Z, Bends)); m.Put("rg_goes", Goes);
    }
}
