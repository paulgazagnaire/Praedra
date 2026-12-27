using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>In the ring of a desert world (order 194): old and thin, more dust than stone, and one sees the world through it. Three of its bands are so thick that a fleet can hide in them; they lie across the way, and each has one thin place.</summary>
public sealed class DustRing : SpaceMap
{
    public override string Id => "dustring";
    public override string Title => "The Dust Ring";
    public override string Words => "Three banks of dust. Who leaves them first is seen first.";
    public override Color ChartGas => new("#c9b083"); public override Color ChartSolid => new("#b5a88f");
    /// <summary>One stands in the ring, not over it (order 208): so low that its far side and the planet behind it are in every picture, and no lower, for orders come before the planet.</summary>
    public override ViewLook View => ViewLook.InTheRing;
    public override SunLook Sun => new() { From = 304, Up = 16, Colour = new(1.0f, 0.945f, 0.855f), Strength = 1.30f, Above = new(0.070f, 0.076f, 0.098f), Below = new(0.092f, 0.074f, 0.052f) };
    public override GasLook Gas => null;
    public override bool Pebbles => false; public override bool Mixed => true;
    public override float Furrow => 34; // dust closes more slowly than gravel
    public override (Vector3 Colour, float Dense)? High => (new(0.082f, 0.066f, 0.048f), 20);

    // the world, in kilometres: small and near, so that its ring visibly bends round it. Under the field the ring lies flat; northward it sinks away, ever steeper (Sink), down to the plane through the world's middle
    const float Far = 21, Wide = 9.6f, Low = -1.10f, Falls = -1, Even = 6, Steep = 0.62f; static readonly float Side = Mathf.DegToRad(-19);
    static readonly Vector3 Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side)), North = new(Mathf.Sin(Side), 0, -Mathf.Cos(Side));
    /// <summary>How far under its flat part the ring lies so far to the north (kilometres; dustring_view.gdshader does the same).</summary>
    static float Sink(float north) { float u = Math.Clamp(north - Falls, 0, Even - Falls), each = Steep / (Even - Falls); return each * u * u / 2 + Steep * Math.Max(north - Even, 0); }
    /// <summary>The way along the ring's face from the middle of the field so far to the north.</summary>
    static float Way(float north) { float each = Steep / (Even - Falls); float Bend(float u) => each * each * u * u * u / 6; float u = Math.Clamp(north - Falls, 0, Even - Falls); return Math.Min(north, Even) + Bend(u) - Bend(-Falls) + Math.Max(north - Even, 0) * MathF.Sqrt(1 + Steep * Steep); }
    static readonly Vector3 World = Middle(); static Vector3 Middle() { float n = Even; while (Way(n) < Far) n += 0.01f; return North * n + Vector3.Up * (Low - Sink(n)); }
    /// <summary>A direction as the player sees it at 0 degrees: to the right, up the picture, towards him.</summary>
    static Vector3 SeenFrom(float right, float up, float near) { float a = Mathf.DegToRad(SpaceLook.Slant), c = MathF.Cos(a), s = MathF.Sin(a); return new Vector3(right, up * c + near * s, near * c - up * s).Normalized(); }

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, NoRing = true, HomeBright = 0.25f, Shone = new(0.042f, 0.027f, 0.024f), ShoneFrom = SeenFrom(0.85f, -0.10f, 0.25f), Day = SeenFrom(-0.60f, -0.42f, 0.68f), At = World * 1000, Radius = Wide * 1000, Kind = PlanetKind.Dry, Seed = 77, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.52f, CloudColour = Ink.Of("#cdb68e"), Lean = -13, Bright = 0.21f, DuskWide = 0.34f, AirWide = 0.9f,
            Colours = [Ink.Of("#5a4a38"), Ink.Of("#8f7a5c"), Ink.Of("#b49e78"), Ink.Of("#cfbf9c"), Ink.Of("#e6dcc6")], Air = Ink.Of("#e6cfa2"), Dusk = Ink.Of("#4c3c34"),
        });
        sky.Far = SpaceSky.Plain(new Vector3(0.0070f, 0.0052f, 0.0092f), new Vector3(0.0088f, 0.0060f, 0.0070f), 33, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.3f, Many = 16000 };
    }

    // ---------------------------------------------------------------- the three banks

    /// <summary>The banks swing in and out of the clean circles of the ring (metres; the same places along it for all three, but not the same way).</summary>
    static float Swing(float s, float off) => 260 * MathF.Sin(s * 0.00050f + off * 0.00042f + 0.6f) + 110 * MathF.Sin(s * 0.00113f - off * 0.00070f + 2.1f);
    /// <summary>A place in the ring: metres along it, and outward (away from the world, so to the south) from the circle that runs through the middle of the field.</summary>
    static Vector3 At(float s, float off, bool swings = true) { float a = s / (Far * 1000), r = Far * 1000 + off + (swings ? Swing(s, off) : 0); return Along * r * MathF.Sin(a) - North * (r * MathF.Cos(a) - Far * 1000); }

    /// <summary>One bank: how far outward its middle lies, how broad half of it is, where along it its thin place is and half its length, where its two ends are. High, Thick: how high it stands and how much of a ship behind it shows; the middle one is a wall, the northern one a veil. The three thin places never lie opposite one another. rule: order 194</summary>
    readonly record struct Bank(float Off, float Half, float Thin, float Room, float West, float East, int Seed, float High, float Thick);
    static readonly Bank[] Banks = [new(3350, 460, 2250, 620, -6500, 6200, 1, 120, 0.9f), new(330, 860, -1500, 700, -6500, 6500, 2, 190, 1.2f), new(-2700, 330, 1500, 620, -6600, 6900, 3, 75, 0.40f)];
    /// <summary>The circles of one half of a bank, close together: the rules know these.</summary>
    static IEnumerable<(float X, float Z, float R)> Rounds(Bank b, bool east)
    {
        float from = east ? b.Thin + b.Room : b.West, to = east ? b.East : b.Thin - b.Room; float s = from; int k = 0;
        while (true)
        {
            float end = Math.Min(s - b.West, b.East - s), h = SpaceLook.Hash(k, b.Seed, 911), r = b.Half * (0.80f + 0.42f * h) * (0.42f + 0.58f * Mathf.SmoothStep(0, 2300, end)) * (0.62f + 0.38f * Mathf.SmoothStep(0, 1300, east ? s - from : to - s)); // towards its ends it frays out
            if (s == from) s += r; if (s + r > to + 1) { if (to - s > 90) r = to - s; else break; }
            float aside = b.Half * 0.55f * (SpaceLook.Hash(k, b.Seed, 912) - 0.5f); var p = At(s, b.Off + aside); if (new Vector2(p.X, p.Z).Length() < 7300 - r * 0.4f) yield return (p.X, p.Z, r); s += r * 0.98f; k++;
        }
    }
    static CloudLook Dusty(Bank b, bool east) { var rounds = Rounds(b, east).ToArray(); int seed = b.Seed * 2 + (east ? 1 : 0); return new(rounds)
    {
        Form = CloudLook.Shape.Dust, Heads = Strands(rounds, seed), Frays = Frays(rounds), Tops = Tops(rounds), Seed = seed, High = b.High, Down = 40 + b.High, Uneven = 0.25f, Long = 0.95f, Hard = 1.05f, Coarse = 0.70f, Grain = 1.0f, Thick = b.Thick, Wind = new Vector2(Along.X, Along.Z) * 0.95f, Loose = 0.8f, Haze = 0.28f, Sky = 0.7f, Facing = 0.8f,
        Lit = new(1.04f, 0.655f, 0.291f), Edge = new(0.215f, 0.134f, 0.058f), Body = new(0.030f, 0.020f, 0.012f), Deep = new(0.0075f, 0.0052f, 0.0036f),
    }; }
    /// <summary>A bank lies highest in its middle and runs out low at both ends.</summary>
    static float[] Tops((float X, float Z, float R)[] rounds) => [.. Enumerable.Range(0, rounds.Length).Select(i => 0.42f + 0.68f * MathF.Pow(MathF.Sin(Mathf.Pi * (i + 0.5f) / rounds.Length), 0.7f))];
    /// <summary>Over its last two kilometres a bank tears into threads, for each head of <see cref="Strands"/>.</summary>
    static float[] Frays((float X, float Z, float R)[] rounds)
    {
        var way = new float[rounds.Length]; for (int i = 1; i < way.Length; i++) way[i] = way[i - 1] + new Vector2(rounds[i].X - rounds[i - 1].X, rounds[i].Z - rounds[i - 1].Z).Length();
        return [.. Enumerable.Range(0, (rounds.Length - 1) * Steps + 1).SelectMany(n => { int i = Math.Min(n / Steps, Math.Max(rounds.Length - 2, 0)), j = Math.Min(i + 1, rounds.Length - 1); float at = Mathf.Lerp(way[i], way[j], n / (float)Steps - i), left = Math.Min(at, way[^1] - at); return Enumerable.Repeat(0.16f + 0.84f * Mathf.SmoothStep(2100, 0, left), 3); })];
    }
    const int Steps = 6; // so many heads from one round to the next
    /// <summary>What a bank is drawn from: three strands that wind about one another through its circles, thick here and thin there, so that it reads as drawn-out dust and not as balls on a string. None reaches more than 90 m out of the circles.</summary>
    static (float X, float Z, float R)[] Strands((float X, float Z, float R)[] rounds, int seed)
    {
        var all = new List<(float, float, float)>(); for (int n = 0; n <= (rounds.Length - 1) * Steps; n++) for (int strand = 0; strand < 3; strand++)
        {
            int i = Math.Min(n / Steps, Math.Max(rounds.Length - 2, 0)), j = Math.Min(i + 1, rounds.Length - 1); float t = n / (float)Steps - i, at = i + t, x = Mathf.Lerp(rounds[i].X, rounds[j].X, t), z = Mathf.Lerp(rounds[i].Z, rounds[j].Z, t), r = Mathf.Lerp(rounds[i].R, rounds[j].R, t) * (1 - 0.52f * t * (1 - t)), own = strand * Mathf.Tau / 3 + seed * 1.7f, end = Mathf.SmoothStep(0, 1.8f, Math.Min(at, rounds.Length - 1 - at)); // at both ends the three run together
            float size = Mathf.Lerp(0.74f, 0.46f + 0.14f * MathF.Sin(at * 1.3f + own * 2), end) * r, most = Math.Max(r + 60 - size, 0), across = Math.Clamp(0.62f * end * MathF.Sin(at * 0.55f + own) * r, -most, most); all.Add((x - North.X * across, z - North.Z * across, size));
        }
        return all.ToArray();
    }
    public override IEnumerable<CloudLook> Clouds() => Banks.SelectMany(b => new[] { Dusty(b, false), Dusty(b, true) });

    // ---------------------------------------------------------------- stones

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.052f, 0.043f, 0.034f), Pale = new(0.170f, 0.142f, 0.108f), Dust = new(0.225f, 0.185f, 0.130f), Dusty = 0.55f, Bump = 1.1f, Tile = 240 }, Loose = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.070f, 0.052f, 0.034f), Pale = new(0.178f, 0.132f, 0.082f), Dust = new(0.200f, 0.146f, 0.088f), Dusty = 0.5f, Tile = 240 };
    /// <summary>The only things here that stop a shell: ten boulders that hide a Wasp and nothing larger. Metres along the ring and outward, metres from the middle to the edge.</summary>
    static readonly (float S, float Off, float Size)[] Boulders = [(-4300, 1650, 112), (-1150, 1420, 84), (1700, 1750, 124), (4650, 1300, 72), (-5200, -1350, 92), (-900, -1650, 120), (2500, -1250, 66), (5100, -1700, 104), (-2550, 4700, 78), (2350, -4650, 96)];
    SpaceBody[] _rocks; public override IEnumerable<SpaceBody> Bodies() => _rocks ??= [.. Ten()];
    static IEnumerable<SpaceBody> Ten()
    {
        var forms = new SpaceForm[Boulders.Length]; System.Threading.Tasks.Parallel.For(0, forms.Length, i => forms[i] = (i % 3) switch { 0 => SpaceForms.Rock(310 + i, 22, new Vector3(1.25f, 0.75f, 0.85f), 0.7f), 1 => SpaceForms.Rubble(310 + i, 22, new Vector3(1.05f, 0.8f, 0.95f)), _ => SpaceForms.Rock(310 + i, 22, new Vector3(1.4f, 0.62f, 0.72f), 0.8f) });
        for (int i = 0; i < forms.Length; i++) { var (s, off, size) = Boulders[i]; yield return new SpaceBody(forms[i], i % 3 == 1 ? BodyStuff.Rubble : BodyStuff.Stone, At(s, off) + Vector3.Down * size * 0.1f, size, new Vector3(i * 1.1f, i * 2.3f, i * 0.8f)) { Kind = "small", Look = i % 3 == 1 ? Loose : Stone }; }
    }
    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float by) => l with { Dark = l.Dark * by, Pale = l.Pale * by, Dust = l.Dust * by }; var drift = -Along * 6; SpaceForm a = SpaceForms.Rubble(341, 3), b = SpaceForms.Rock(342, 3, null, 0.8f), c = SpaceForms.Rock(343, 1.5f), d = SpaceForms.Rock(344, 1.8f);
        // swarms: dense along both sides of every bank, thin in the middle of a lane, and here and there knotted
        (float S, float Off) Swarm(Func<double> r, float spread)
        {
            const float Each = 2300; float s = (float)(r() * 2 - 1) * 13000; int k = (int)(r() * Sides.Length * 1.10f); bool stray = r() > 0.84;
            for (int tries = 0; !stray && tries < 8; tries++) // a third of the knots is missing and the others are very unlike in number and size, or they stand in a row like lamp posts
            {
                int n = (int)MathF.Floor(s / Each + k * 0.37f); float many = SpaceLook.Hash(n, k, 932); if (many < 0.34f || r() > many * many) { s = (float)(r() * 2 - 1) * 13000; continue; }
                s = Mathf.Lerp(s, (n + SpaceLook.Hash(n, k, 931) - k * 0.37f) * Each, 0.35f + 0.50f * SpaceLook.Hash(n, k, 933)); break;
            }
            return (s, k < Sides.Length ? Sides[k] + spread * (float)(r() + r() + r() - 1.5) : (float)(r() * 2 - 1) * 6500);
        }
        (Vector3, float) In(Func<double> r, float deep, float low, float high, float spread) { var (s, off) = Swarm(r, spread); float size = low + (high - low) * (float)Math.Pow(r(), 2.4); var p = At(s, off); return (new Vector3(p.X, -deep - size - (float)(r() * r()) * 260, p.Z), size); }
        yield return new StrewnLook(a, BodyStuff.Rubble, StrewnLook.Strew(1700, 81, r => In(r, 80, 17, 50, 420))) { Look = Dim(Loose, 0.95f), Drift = drift, Haze = (1500, 9000) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(2100, 82, r => In(r, 80, 13, 42, 480))) { Look = Dim(Stone, 1.10f), Drift = drift, Haze = (1500, 9000) };
        yield return new StrewnLook(c, BodyStuff.Rubble, StrewnLook.Strew(6500, 83, r => In(r, 45, 4, 14, 560))) { Look = Dim(Loose, 0.95f), Drift = drift, Haze = (1500, 9000) };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1800, 84, r => { var (p, size) = In(r, 0, 3, 12, 520); return (p with { Y = (float)(r() * 2 - 1) * 70 }, size); })) { Look = Loose, Drift = drift, Haze = (1500, 9000) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(260, 85, r => (new Vector3((float)(r() * 2 - 1) * 9500, 700 + 5200 * (float)(r() * r()), (float)(r() * 2 - 1) * 9500 + 2500), 5 + 9 * (float)(r() * r())))) { Look = Dim(Stone, 0.8f), Drift = drift }; // between the camera and the field: they slide past when it moves
    }
    /// <summary>Where the swarms run: metres outward, just off both sides of each bank.</summary>
    static readonly float[] Sides = [.. Banks.SelectMany(b => new[] { b.Off - b.Half - 60, b.Off + b.Half + 60 }), 5300, -4300];

    // ---------------------------------------------------------------- the ring itself

    const float From = 10, Till = 48;
    /// <summary>The ring from the world outward: red how much there is, green how light, blue how golden, alpha how torn. No band is as broad as its neighbour, and what lies between the banks is all but empty.</summary>
    static ImageTexture Bands()
    {
        const int N = 2048; var d = new byte[N * 4]; float S(float a, float b, float v) => SpaceForm.Soft(a, b, v); float Hill(float v, float at, float half) => MathF.Exp(-(v - at) * (v - at) / (half * half));
        float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
        (float At, float Half, float Much, float Gold)[] broad = [(-10.4f, 0.75f, 0.22f, 0.8f), (-9.15f, 0.42f, 0.34f, 0.4f), (-7.9f, 0.60f, 0.40f, 0.1f), (-6.1f, 0.70f, 0.60f, 0.35f), (5.9f, 0.45f, 0.30f, 0.5f), (8.3f, 1.35f, 0.80f, 0.2f), (11.2f, 0.45f, 0.45f, 0.8f), (13.6f, 1.1f, 0.55f, 0.4f), (17.5f, 1.8f, 0.42f, 0.2f), (22.5f, 1.2f, 0.20f, 0.6f)];
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, off = r - Far, mid = Line(r, 0.62f, 2), fine = Line(r, 0.19f, 3), hair = Line(r, 0.06f, 4), all = 0.45f * mid + 0.33f * fine + 0.22f * hair, under = Math.Max(Hill(off, 3.35f, 0.60f), Math.Max(Hill(off, 0.33f, 0.80f), Hill(off, -2.7f, 0.55f)));
            float much = 0.004f + 0.06f * under * (0.15f + 1.2f * all), gold = 0.75f, most = 0; foreach (var b in broad) { float h = S(1.25f, 0.85f, MathF.Abs(off - b.At) / b.Half); much += h * b.Much * (0.25f + 1.2f * all); if (h > most) { most = h; gold = b.Gold; } }
            much *= S(Wide + 0.1f, Wide + 1.0f, r); /* it begins close over the world: a wide empty gap there looks like a black hole */ d[i * 4] = B(much / 1.2f); d[i * 4 + 1] = B(0.25f + 0.70f * all); d[i * 4 + 2] = B(gold); d[i * 4 + 3] = B(0.30f + 0.65f * under);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }
    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/dustring_view") }); m.Put("bands", Bands()); m.Put("bands_from", new Vector2(From, Till)); m.Put("world", seen.Sky * World); m.Put("world_wide", Wide); m.Put("along", seen.Sky * Along); m.Put("own_along", Along); { float same = (seen.Sky * Along).Dot(Along); m.Put("turned", same > 0.9f ? 0f : same < -0.9f ? 1f : 2f); } m.Put("far", Far); m.Put("bend", new Vector4(Low, Falls, Even, Steep)); m.Put("grain", SpaceLook.Noise); m.Put("places", seen.Wide ? WidePlaces : 1f); m.Put("banks", Banks.Select(b => new Vector4(b.Off, b.Half, b.Thin, b.Room) / 1000).ToArray()); m.Put("ends", Banks.Select(b => new Vector2(b.West, b.East) / 1000).ToArray());
        var dots = new SpaceDots(seen, m); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture()); sheet.Put("in_shade", 0.30f);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(240000, 240000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
        SpaceBuilt.Motes(root, seen, 900, 19, new Vector3(0.50f, 0.40f, 0.24f), Along * 9, (-400, 360), (2.2f, 8));
    }
}
