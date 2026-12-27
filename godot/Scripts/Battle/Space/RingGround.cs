using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The ring one fights in (Paul, 2026-12-27: "the fight should happen here, not above the planet ... I want to feel the HUGE scale of the rings. And in the background, the planet"): the ground of every place in a ring. One flat ring close below the ships,
/// and its planet stands in the middle of it, in the same plane (Paul, 18:25: "make sure it's on the same plane"). The planet's shadow lies across the field as one long edge. Looks only: rocks and starts know nothing of it.
/// What differs from place to place are numbers: which way it runs, its pieces, its colours. ring_ground.gdshaderinc draws it. Kilometres in here.
/// </summary>
public sealed record RingGround
{
    /// <summary>Degrees the ring runs aslant under the field; from the planet's middle to the middle of the field along the ring; the planet's radius.</summary>
    public float Side { get; init; } = -18; public float Far { get; init; } = 70; public float Large { get; init; } = 14;
    /// <summary>So far to both sides of the middle of the field the ring has a finer picture of its own (kilometres).</summary>
    const float Near = 32; bool Small => Far < Near + 14; // a small ring's own picture is fine enough
    /// <summary>How deep under the ships it lies.</summary>
    public float Low { get; init; } = 0.25f;
    /// <summary>The shadow: how many degrees its axis is turned from the way from the planet to the field; how soft its edge is.</summary>
    public float Shade { get; init; } = 14; public float Soft { get; init; } = 1;

    /// <summary>The gap a great stone has swept: how broad, in halves of its own breadth, and how long it takes to close behind it.</summary>
    public Vector2 Cut { get; init; } = new(1.25f, 1.7f);

    /// <summary>The same in the field of an Edict, where everything stands 22/15 farther out.</summary>
    public RingGround In(bool wide) => wide ? this with { Grown = SpaceMap.WidePlaces, Far = Far * SpaceMap.WidePlaces, Large = Large * SpaceMap.WidePlaces } : this;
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
            float r = from + (till - from) * (i + 0.5f) / N, mix = 0.14f * Line(r, 2.1f, 1) + 0.13f * Step(r, 0.43f, 2) + 0.21f * Step(r, 0.12f, 3) + 0.27f * Step(r, 0.055f, 4) + 0.25f * Step(r, 0.033f, 5), many = grooved * (0.35f + 0.60f * S(0.3f, 0.7f, Line(r, 1.7f, 6))), much = 0, light = 0.5f, warm = 0.5f, clump = 0.25f + 0.35f * Line(r, 3.1f, 10); mix = Mathf.Lerp(0.5f, mix, grooved);
            foreach (var p in all) { float here = S(p.From - soft, p.From + soft, r) * S(p.Till + soft, p.Till - soft, r); if (p.Dense * here > much) much = p.Dense * here; light = Mathf.Lerp(light, p.Light, here); warm = Mathf.Lerp(warm, p.Warm, here); if (p.Till - p.From < 1) clump = Mathf.Lerp(clump, 1, here); }
            float open = (1 - 0.85f * Groove(r, 0.19f, many, 7)) * (1 - 0.6f * Groove(r, 0.075f, many, 8));
            d[i * 4] = B(much * (0.40f + 0.60f * S(0.30f, 0.55f, mix)) * open); d[i * 4 + 1] = B(Math.Clamp(light + 3.0f * (mix - 0.5f) + 0.45f * grooved * (Line(r, 5.3f, 11) - 0.5f), 0.02f, 1) * (0.3f + 0.7f * open)); d[i * 4 + 2] = B(warm + 0.6f * (Line(r, 3.7f, 9) - 0.5f) + 0.25f * (Step(r, 0.43f, 2) - 0.5f)); d[i * 4 + 3] = B(clump);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }

    /// <summary>All of it for a shader that draws it. blocks: the great stones of the field; more: others far off, where they stand (along the ring, outward), half as broad across it, half as long along it.</summary>
    public void Put(ShaderMaterial m, SpaceSeen seen, Func<float, float, ImageTexture> bands, float from, float till, SpaceBody[] blocks, params Vector4[] more)
    {
        var w = seen.Sky * World; m.Put("rg_along", seen.Sky * Along); m.Put("rg_to", seen.Sky * To); m.Put("rg_low", -Low); m.Put("rg_far", Far); m.Put("rg_world", new Vector4(w.X, w.Y, w.Z, Large)); m.Put("rg_shade", new Vector2(Mathf.DegToRad(Shade), Soft)); m.Put("rg_bands", bands(from, till)); m.Put("rg_from", new Vector2(from, till) * Grown); m.Put("rg_near", Small ? m.GetShaderParameter("rg_bands").As<ImageTexture>() : bands(Far - Near, Far + Near)); m.Put("rg_near_from", Small ? new Vector2(from, till) * Grown : new Vector2(Far - Near, Far + Near));
        var at = new Vector4[16]; int n = Math.Min(16, blocks.Length); var along = seen.Sky * Along; var to = seen.Sky * To;
        for (int i = 0; i < n; i++)
        {
            var p = blocks[i].At / 1000; var l = new Vector2(p.Dot(along), Far - p.Dot(to)); float broad = 0, wide = 0; var turn = Basis.FromEuler(blocks[i].Turn);
            foreach (var v in blocks[i].Form.V) { var q = turn * v * blocks[i].Size / 1000; broad = Math.Max(broad, MathF.Abs(q.Dot(to))); wide = Math.Max(wide, MathF.Abs(q.Dot(along))); }
            at[i] = new(MathF.Atan2(l.X, l.Y) * Far, l.Length() - Far, broad, wide);
        }
        for (int i = 0; i < more.Length && n < 16; i++) at[n++] = more[i];
        m.SetShaderParameter("rg_blocks", Variant.From(at)); m.Put("rg_block_n", n); m.Put("rg_cut", Cut);
    }
}
