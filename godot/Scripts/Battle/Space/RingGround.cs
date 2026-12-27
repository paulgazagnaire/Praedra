using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The ring one fights in (Paul, 2026-12-27: "the fight should happen here, not above the planet ... I want to feel the HUGE scale of the rings. And in the background, the planet"): the ground of every place in a ring. Under the field it lies level, close below the ships; to the
/// north it leans away, ever steeper, and runs up the picture to its planet, which stands half risen behind it. The planet's shadow comes across the field as one long soft edge. Looks only: rocks and starts know nothing of it.
/// What differs from place to place are numbers: which way it runs, its pieces, its colours. ring_ground.gdshaderinc draws it. Kilometres in here.
/// </summary>
public sealed record RingGround
{
    /// <summary>Degrees the ring runs aslant under the field; from the planet's middle to the middle of the field along the ring; the planet's radius.</summary>
    public float Side { get; init; } = -18; public float Far { get; init; } = 70; public float Large { get; init; } = 14;
    /// <summary>How far along the ring the planet stands aside from the middle its bands run round, in kilometres (minus: to the left): so that the picture's side cuts it off.</summary>
    public float Aside { get; init; }
    /// <summary>How deep under the ships it lies; from where northward it leans away, till where ever steeper, how steep then.</summary>
    public float Low { get; init; } = 0.35f; public float From { get; init; } = -1; public float Till { get; init; } = 7; public float Steep { get; init; } = 0.75f;
    /// <summary>The shadow: how many degrees its axis is turned from the line between the planet and the field; how soft its edge is.</summary>
    public float Shade { get; init; } = 14; public float Soft { get; init; } = 1;

    /// <summary>The gap a great stone has swept: how broad, in halves of its own breadth, and how long it takes to close behind it.</summary>
    public Vector2 Cut { get; init; } = new(1.25f, 1.7f);

    Vector3 Along => new(MathF.Cos(Mathf.DegToRad(Side)), 0, MathF.Sin(Mathf.DegToRad(Side))); Vector3 To => new(MathF.Sin(Mathf.DegToRad(Side)), 0, -MathF.Cos(Mathf.DegToRad(Side)));
    float Sink(float n) { float each = Steep / (Till - From), u = Math.Clamp(n - From, 0, Till - From); return each * u * u / 2 + Steep * Math.Max(n - Till, 0); }
    float Way(float n) { float each = Steep / (Till - From), u = Math.Clamp(n - From, 0, Till - From); return Math.Min(n, Till) + each * each * u * u * u / 6 + Math.Max(n - Till, 0) * MathF.Sqrt(1 + Steep * Steep); }
    /// <summary>The planet's middle: in the ring's own face, so many kilometres along it.</summary>
    public Vector3 World { get { float n = Till + (Far - Way(Till)) / MathF.Sqrt(1 + Steep * Steep); return To * n + Along * Aside + Vector3.Down * (Low + Sink(n)); } }
    /// <summary>Straight up from the ring where it holds the planet: the planet's axis.</summary>
    public Vector3 Pole => (Vector3.Up + To * Steep).Normalized();
    /// <summary>Where the planet's day comes from. True to its shadow one would see nearly all of its night, a black disc with a bright rim, and that is a hole and no planet: so its sun stands farther to the side.</summary>
    public Vector3 Day { get { var face = (-To + Vector3.Up * Steep).Normalized(); return (Along * -0.80f * MathF.Sign(Shade) + Pole * 0.30f + face * 0.25f).Normalized(); } }

    /// <summary>How the planet's axis leans as one sees it, in degrees (<see cref="SpacePlanet.Lean"/>): so that its belts lie as the ring does.</summary>
    public float Lean { get { var z = (-World).Normalized(); var up = (Vector3.Up - z * z.Y).Normalized(); return Mathf.RadToDeg(MathF.Atan2(Pole.Dot(up.Cross(z)), Pole.Dot(up))); } }

    /// <summary>A place on the ring in kilometres, unturned (<see cref="SpaceSeen.Sky"/> turns it): so far along it, so far outward from the middle of the field (minus: towards the planet).</summary>
    public Vector3 On(float run, float off)
    {
        float x = (Far + off) * MathF.Sin(run / Far), left = Far - (Far + off) * MathF.Cos(run / Far), low = Math.Min(left, 0) - 1, high = Math.Max(left, 0) + 1; for (int i = 0; i < 40; i++) { float mid = (low + high) / 2; if (Way(mid) < left) low = mid; else high = mid; }
        return Along * x + To * low + Vector3.Down * (Low + Sink(low));
    }

    /// <summary>How much of the sun gets past the planet to a spot of the field (metres), as the ring under it has it (rg_sun): for <see cref="SpaceMap.Night"/> (ships too) or <see cref="SpaceMap.Dusk"/> (only stones). Never less than <paramref name="least"/>: rocks in the shadow keep their shape.</summary>
    public Func<Vector3, float> Night(Basis sky, float least)
    {
        var along = sky * Along; var to = sky * To; float a = Mathf.DegToRad(Shade); return p => { float x = p.Dot(along) / 1000 - Aside, y = Far - Way(p.Dot(to) / 1000), beyond = x * MathF.Sin(a) + y * MathF.Cos(a), aside = x * MathF.Cos(a) - y * MathF.Sin(a), soft = Soft * (0.20f + 0.010f * beyond); return Mathf.Lerp(least, 1, SpaceForm.Soft(-soft, soft, MathF.Abs(aside) - Large)); };
    }

    /// <summary>One piece of the ring, in kilometres outward from the planet's middle: how dense (1 hides what lies behind it), how light, how warm (0 to 1).</summary>
    public readonly record struct Piece(float From, float Till, float Dense, float Light, float Warm);
    /// <summary>The ring from its inner edge outward: its pieces, and in each of them bands and ringlets of every width, from many kilometres down to a hundred metres. Red how much there is, green how light, blue how warm, alpha how clumped. No groove repeats: evenly spaced they are a gramophone record. grooved: how many bands and ringlets there are in a piece, 0 none.</summary>
    public static ImageTexture Bands(float from, float till, int seed, float soft, float grooved, params Piece[] all)
    {
        const int N = 8192; var d = new byte[N * 4]; float S(float a, float b, float v) => SpaceForm.Soft(a, b, v); static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
        float Line(float r, float each, int k) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed + k), SpaceForm.Hash(i + 1, 0, 0, seed + k), f); }
        // plateaus with a clean edge somewhere between them: soft from one to the next they are planed wood
        float Step(float r, float each, int k) { float x = r / each; int i = (int)MathF.Floor(x); float at = 0.2f + 0.6f * SpaceForm.Hash(i, 1, 0, seed + k), w = 0.012f / each; return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed + k), SpaceForm.Hash(i + 1, 0, 0, seed + k), S(at - w, at + w, x - i)); }
        for (int i = 0; i < N; i++)
        {
            float r = from + (till - from) * (i + 0.5f) / N, broad = Line(r, 5.3f, 1), mid = Step(r, 1.9f, 2), small = Step(r, 0.55f, 3), fine = Step(r, 0.19f, 4), hair = Step(r, 0.065f, 5), mix = 0.20f * broad + 0.24f * mid + 0.24f * small + 0.18f * fine + 0.14f * hair; mix = Mathf.Lerp(0.58f, mix, grooved); float much = 0, light = 0.5f, warm = 0.5f, clump = 0.35f + 0.5f * Line(r, 3.1f, 6);
            foreach (var p in all) { float here = S(p.From - soft, p.From + soft, r) * S(p.Till + soft, p.Till - soft, r); if (p.Dense * here > much) much = p.Dense * here; light = Mathf.Lerp(light, p.Light, here); warm = Mathf.Lerp(warm, p.Warm, here); if (p.Till - p.From < 1) clump = Mathf.Lerp(clump, 1, here); }
            much *= 0.30f + 0.90f * S(0.25f, 0.62f, mix); much *= 1 - 0.9f * S(0.86f, 0.93f, small) * S(0.45f, 0.6f, mid); // and here and there a clean cut
            d[i * 4] = B(much); d[i * 4 + 1] = B(light + 1.6f * (mix - 0.5f) + 0.30f * (hair - 0.5f)); d[i * 4 + 2] = B(warm + 0.5f * (broad - 0.5f) + 0.25f * (small - 0.5f)); d[i * 4 + 3] = B(clump);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
    }

    /// <summary>All of it for a shader that draws it. blocks: the great stones of the field; more: others far off, where they stand (along the ring, outward), half as broad across it, half as long along it.</summary>
    public void Put(ShaderMaterial m, SpaceSeen seen, ImageTexture bands, float from, float till, SpaceBody[] blocks, params Vector4[] more)
    {
        var w = seen.Sky * World; m.Put("rg_along", seen.Sky * Along); m.Put("rg_to", seen.Sky * To); m.Put("rg_bend", new Vector4(-Low, From, Till, Steep)); m.Put("rg_far", Far); m.Put("rg_world", new Vector4(w.X, w.Y, w.Z, Large)); m.Put("rg_shade", new Vector2(Mathf.DegToRad(Shade), Soft)); m.Put("rg_bands", bands); m.Put("rg_from", new Vector2(from, till)); m.Put("rg_aside", Aside);
        var at = new Vector4[16]; int n = Math.Min(16, blocks.Length); var along = seen.Sky * Along; var to = seen.Sky * To;
        for (int i = 0; i < n; i++)
        {
            var p = blocks[i].At / 1000; var l = new Vector2(p.Dot(along), Far - Way(p.Dot(to))); float broad = 0, wide = 0; var turn = Basis.FromEuler(blocks[i].Turn);
            foreach (var v in blocks[i].Form.V) { var q = turn * v * blocks[i].Size / 1000; broad = Math.Max(broad, MathF.Abs(q.Dot(to))); wide = Math.Max(wide, MathF.Abs(q.Dot(along))); }
            at[i] = new(MathF.Atan2(l.X, l.Y) * Far, l.Length() - Far, broad, wide);
        }
        for (int i = 0; i < more.Length && n < 16; i++) at[n++] = more[i];
        m.SetShaderParameter("rg_blocks", Variant.From(at)); m.Put("rg_block_n", n); m.Put("rg_cut", Cut);
    }
}
