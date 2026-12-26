using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>At the outer shore of a pale giant's ring: a river of stones from side to side, two fords, and the small moon that keeps the shore clean.</summary>
public sealed class Rings : SpaceMap
{
    public override string Id => "rings";
    public override string Title => "The Rings";
    public override string Words => "Two fords through a river of stones. Hold one.";
    public override SunLook Sun => new() { From = 236, Up = 19, Colour = new(1.0f, 0.955f, 0.88f), Strength = 1.35f, Above = new(0.080f, 0.082f, 0.105f), Below = new(0.115f, 0.092f, 0.078f) };
    public override GasLook Gas => null;

    // the giant, in kilometres: where it stands, how large it is; the ring lies in one plane with its middle
    static readonly float Side = Mathf.DegToRad(-9), Down = Mathf.DegToRad(27); const float Far = 92, Wide = 31.5f, Dark = 25; // and how wide its shadow still is where it meets the ring: the sun is no point, so it narrows
    static readonly Vector3 To = new(Mathf.Sin(Side) * Mathf.Cos(Down), -Mathf.Sin(Down), -Mathf.Cos(Side) * Mathf.Cos(Down)), Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side));
    static readonly Vector3 Moon = new(5750, -60, -650); const float MoonSize = 1250;

    /// <summary>The way the giant's shadow falls over the ring, and how it lies there: a round tongue, so many kilometres long from the giant's middle, that ends just before the river. Whoever comes from the north comes out of the Deep in the giant's night.</summary>
    static readonly Vector3 Falls = -To * MathF.Cos(Aside) + Along * MathF.Sin(Aside), Beside = Along * MathF.Cos(Aside) + To * MathF.Sin(Aside); const float Aside = 0.075f, Tongue = 89.4f, Soft = 1.2f;
    /// <summary>A ship goes dark where the ring behind it is dark for the player: the ring sinks away to the north, so he sees farther ring past a ship than lies under it. A little sun is left, or one would lose the ship.</summary>
    public override Func<Vector3, float> Night(Basis sky)
    {
        var back = sky.Transposed(); var north = new Vector3(-Along.Z, 0, Along.X); if (north.Z > 0) north = -north; const float Past = 1.86f;
        return p =>
        {
            p = back * p / 1000; var q = -To * (Far - Past * p.Dot(north)) + Along * p.Dot(Along); var at = new Vector2(q.Dot(Beside) / Dark, q.Dot(Falls) / Tongue); float far = at.Length();
            float over = (far - 1) * far / new Vector2(at.X / Dark, at.Y / Tongue).Length(); return Mathf.Lerp(0.14f, 1, Mathf.SmoothStep(-Soft, Soft, over)); // kilometres past the edge of the tongue
        };
    }
    /// <summary>A direction as the player sees it at 0 degrees: to the right, up the picture, towards him.</summary>
    static Vector3 SeenFrom(float right, float up, float near) { float a = Mathf.DegToRad(SpaceLook.Slant), c = MathF.Cos(a), s = MathF.Sin(a); return new Vector3(right, up * c + near * s, near * c - up * s).Normalized(); }

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, NoRing = true, HomeBright = 0.42f, Day = SeenFrom(-0.86f, 0.40f, 0.10f), Shone = new(0.0085f, 0.0130f, 0.0230f), ShoneFrom = SeenFrom(0.10f, -0.95f, 0.30f), At = To * Far * 1000, Radius = Wide * 1000, Kind = PlanetKind.Gas, Seed = 31, Belts = 24, Stirred = 0.24f, Storms = 1, Clouds = 0, Lean = -9, Bright = 0.36f, DuskWide = 0.20f, AirWide = 0.8f,
            Colours = [Ink.Of("#6e4f4c"), Ink.Of("#a07c68"), Ink.Of("#cdb291"), Ink.Of("#efe0c4"), Ink.Of("#b0675a")], Air = Ink.Of("#f0cdb8"), Dusk = Ink.Of("#5c4348"),
        });
        sky.Add(new SpaceMoon { At = new Vector3(-15000, -62000, 55000), Radius = 6400, Seed = 12, Colours = [Ink.Of("#4a4650"), Ink.Of("#8a8288"), Ink.Of("#c2b6ae")] });
        sky.Far = SpaceSky.Plain(new Vector3(0.004f, 0.004f, 0.009f), new Vector3(0.0038f, 0.0046f, 0.0085f), 21, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.4f, Many = 18000 };
    }

    // ---------------------------------------------------------------- the ring

    const float From = 44, Till = 116;
    /// <summary>The thin rings outside the river: how far from the giant, half their width, how dense.</summary>
    static readonly (float At, float Half, float Dense)[] Threads = [(95.35f, 0.10f, 0.55f), (97.3f, 0.34f, 0.40f), (97.95f, 0.07f, 0.70f), (100.6f, 0.16f, 0.50f), (101.15f, 0.05f, 0.75f), (104.9f, 0.62f, 0.26f), (106.1f, 0.08f, 0.60f), (110.8f, 0.22f, 0.35f)];
    /// <summary>The ring from the giant outward: red how much there is, green how light, blue how warm, alpha how clumped.</summary>
    static ImageTexture Bands()
    {
        const int N = 4096; var d = new byte[N * 4];
        float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
        float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, broad = Line(r, 2.3f, 1), mid = Line(r, 0.62f, 2), fine = Line(r, 0.17f, 3), hair = Line(r, 0.052f, 4), all = 0.30f * broad + 0.30f * mid + 0.24f * fine + 0.16f * hair, much, light = all, clump = 0.25f, warm = 0.15f + 0.7f * Line(r, 3.7f, 7) + 0.3f * (fine - 0.5f);
            if (r > 93.3f) { // outside the shore: a breath of dust, and in it a handful of thin rings, sharp as threads
                float threads = 0; foreach (var (at, half, dense) in Threads) threads = Math.Max(threads, dense * S(half, half * 0.55f, MathF.Abs(r - at)) * (0.55f + 0.9f * hair)); bool thread = threads > 0.05f;
                much = 0.12f * MathF.Exp(-(r - 93.3f) / 1.1f) * S(0.35f, 0.75f, mid * 0.5f + fine * 0.5f) + S(115.5f, 97, r) * (0.006f + 0.10f * S(0.46f, 0.78f, 0.45f * broad + 0.35f * mid + 0.2f * fine)) + threads; clump = thread ? 0.35f : 0.55f; light = thread ? 0.45f + 0.5f * hair : 0.06f + 0.45f * all; warm = thread ? 0.75f : 0;
            }
            else if (r > 90.75f) { float shore = S(90.70f, 90.95f, r) * S(93.4f, 92.9f, r); much = shore * (0.16f + 0.44f * all); clump = 0.9f; light = 0.2f + 0.8f * all; } // the river
            else if (r > 89.65f) much = 0.35f; // the moon's gap is cut out in the shader
            else if (r > 83.2f) { much = 0.75f + 0.85f * S(0.25f, 0.55f, all); float thin(float at, float half) => S(half, half * 0.55f, MathF.Abs(r - at)); much *= 1 - 0.95f * Math.Max(thin(86.1f, 0.16f), Math.Max(thin(84.4f, 0.06f), thin(88.3f, 0.05f))); light = S(0.30f, 0.70f, 0.42f * mid + 0.34f * fine + 0.24f * hair) * (0.55f + 0.75f * broad); }
            else if (r > 81.7f) { much = 0.02f + 0.50f * S(0.09f, 0.03f, MathF.Abs(r - 82.3f)); light = 0.8f; } // the great division, with one thin ring in it
            else if (r > 62) { much = 0.05f + 0.34f * S(0.42f, 0.78f, 0.25f * broad + 0.35f * mid + 0.4f * fine); light = 0.25f + 0.6f * all; }
            else much = 0.09f * S(47, 60, r) * S(0.40f, 0.8f, 0.5f * mid + 0.5f * fine);
            d[i * 4] = B(much / 1.6f); d[i * 4 + 1] = B(light); d[i * 4 + 2] = B(warm); d[i * 4 + 3] = B(clump);
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }

    static readonly Vector3 Cold = new(0.0030f, 0.0046f, 0.0090f); // what still reaches the ring in the giant's night
    /// <summary>The ring of a system's own planet: its two colours, how light it is, and in the planet's shadow the planet's own light.</summary>
    static void Stuff(ShaderMaterial m, PlanetLook l)
    {
        static float Light(Vector3 c) => c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)); Vector3 pale = Ink.Of(l.R.On ? l.R.C1 : l.Pal[1]), dim = Ink.Of(l.R.On ? l.R.C2 : l.Pal[2]), own = Ink.Of(l.Pal[l.Kind is "gas" or "ocean" ? 0 : 2]);
        m.Put("pale", SpaceHome.Tone(pale, 0.22f + 0.40f * Math.Min(1, Light(pale) / 0.55f), 0.5f)); m.Put("dim", SpaceHome.Tone(dim, 0.06f + 0.06f * Math.Min(1, Light(dim) / 0.16f), 0.45f)); m.Put("shine", Cold.Lerp(SpaceHome.Tone(own, 0.0060f, 0.5f), 0.25f)); m.Put("edge_shine", SpaceHome.Tone(own, 0.12f, 0.35f));
    }
    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_view") }; 
        m.Put("bands", Bands()); m.Put("bands_from", new Vector2(From, Till)); m.Put("giant", seen.Sky * To * Far); m.Put("shadow", new Vector3(Dark, Tongue, Soft)); m.Put("beside", seen.Sky * Beside); m.Put("along", seen.Sky * Along); float P = seen.Wide ? WidePlaces : 1, S = seen.Wide ? WideSizes : 1; m.Put("moon", new Vector4(Moon.X * P, 0, Moon.Z * P, MoonSize * S) / 1000);
        float way = seen.Sky.X.X; m.Put("fords", new Vector4(way * West * P, way * (seen.Wide ? WideEast : East), WideFord * P + 40, seen.Wide ? WideRoom : Ford + 20) / 1000); // the dust is open where the stones leave room
        m.Put("falls", seen.Sky * Falls); seen.Dress(m); if (seen.Over is { } l) Stuff(m, l);
        var dots = new SpaceDots(seen, m, 2); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture());
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(240000, 240000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }

    // ---------------------------------------------------------------- the river

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Rubble) with { Sooty = 1, Dark = new(0.052f, 0.045f, 0.045f), Pale = new(0.140f, 0.115f, 0.095f), Dust = new(0.175f, 0.150f, 0.128f), Dusty = 0.4f, Bump = 0.9f, Tile = 330 }, Hard = BodyLook.Of(BodyStuff.Stone) with { Sooty = 1, Dark = new(0.034f, 0.030f, 0.032f), Pale = new(0.112f, 0.092f, 0.083f), Dust = new(0.160f, 0.138f, 0.118f), Dusty = 0.35f }, Old = BodyLook.Of(BodyStuff.Stone) with { Sooty = 1, Dark = new(0.028f, 0.024f, 0.027f), Pale = new(0.088f, 0.071f, 0.063f), Dust = new(0.122f, 0.100f, 0.084f), Dusty = 0.65f, Bump = 1.25f, Tile = 760 };
    /// <summary>The middle of the river at so many metres along it.</summary>
    static Vector3 River(float s, float off) { float sag = s * s / (2 * Far * 1000); return Along * s + new Vector3(Along.Z, 0, -Along.X) * (sag - off); }

    // two fords, so many metres along the river
    const float West = -3150, East = 1900, WideFord = 1080, Ford = 600; // the west one is wide enough for an Edict (2.1 km)
    // the east one is narrow; in the wide field its shores stand back until an Edict gets through: so far from its middle (metres of that field) nothing solid stands. rule: order 103
    const float WideEast = 2700, WideRoom = 1720;
    static Vector3? Back(Vector3 at, float size)
    {
        const float P = WidePlaces; float s = at.Dot(Along) * P, reach = size * WideSizes * 1.05f, off = s - WideEast, need = WideRoom + reach; if (MathF.Abs(off) >= need) return null;
        // the nearer it stood to the middle, the farther back into the bank: they do not pile up in one line
        float to = need + 0.45f * (need - MathF.Abs(off)); return new Vector3(at.X * P, at.Y * WideSizes, at.Z * P) + Along * (MathF.Sign(off) * to - off);
    }
    static bool Open(float s, float room) => MathF.Abs(s - West) < WideFord + room || MathF.Abs(s - East) < Ford + room;

    public override IEnumerable<SpaceBody> Bodies()
    {
        SpaceForm moon = null; var few = new SpaceForm[20]; // the first ten for the stones, the same ten with fewer triangles for the little ones
        System.Threading.Tasks.Parallel.For(0, 21, i =>
        {
            if (i == 20) { moon = RingForms.Shepherd(2, 66); return; } float fine = i < 10 ? 18 : 8;
            few[i] = (i % 10) switch // slabs, splinters, pairs that touch, lumps: no two alike
            {
                0 => SpaceForms.Rubble(50, fine, new Vector3(1.25f, 0.65f, 0.85f)), 1 => SpaceForms.Rock(51, fine, new Vector3(1.20f, 0.30f, 0.95f), 0.8f), 2 => SpaceForms.Rock(52, fine, new Vector3(1.55f, 0.42f, 0.44f), 0.9f), 3 => SpaceForms.Metal(53, fine, new Vector3(1.1f, 0.7f, 0.8f)), 4 => BeltForms.Twins(54, fine),
                5 => IceForms.Berg(55, fine, new Vector3(1.4f, 0.45f, 0.7f)), 6 => SpaceForms.Rock(56, fine, new Vector3(1.0f, 0.75f, 0.85f), 0.8f), 7 => MoonForms.Slab(7, fine, 0.26f), 8 => SpaceForms.Rock(58, fine, new Vector3(1.7f, 0.36f, 0.55f), 0.9f), _ => SpaceForms.Rubble(59, fine, new Vector3(0.95f, 0.8f, 0.9f)),
            };
        });
        yield return new SpaceBody(moon, BodyStuff.Stone, Moon, MoonSize, new Vector3(0.10f, 0.4f, -0.08f)) { Kind = "large", Look = Old };
        // stones from side to side, thick in the middle of the river, and two fords without any
        var r = SpaceLook.Rng(2027); var taken = new List<(Vector2 At, float R)> { (new(Moon.X, Moon.Z), MoonSize * 1.15f) }; int k = 0;
        foreach (var (many, low, high, room) in new[] { (12, 190f, 340f, 330f), (20, 90f, 175f, 210f), (34, 32f, 75f, 160f) })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 600; tries++)
            {
                float s = (float)(r() * 2 - 1) * 7100, off = (float)(r() + r() - 1) * 1150, size = Mathf.Lerp(low, high, (float)Math.Pow(r(), 1.5)); if (Open(s, size)) continue; var p = River(s, off); var q = new Vector2(p.X, p.Z);
                if (q.Length() > 7200 || taken.Any(t => (t.At - q).Length() < t.R + size + room)) continue; taken.Add((q, size)); int f = (k * 3 + i) % 10; bool pale = f is 0 or 5 or 9;
                yield return new SpaceBody(few[size > 110 ? f : f + 10], pale ? BodyStuff.Rubble : BodyStuff.Stone, new Vector3(p.X, -0.1f * size, p.Z), size, new Vector3(k * 1.1f, k * 2.3f, k * 0.8f)) { Kind = size > 180 ? "medium" : "small", Look = pale ? Stone : Hard, InWide = Back(new Vector3(p.X, -0.1f * size, p.Z), size) }; k++; break;
            }
    }

    public override bool Mixed => true;
    public override float Furrow => 20;
    public override (Vector3 Colour, float Dense)? High => (new(0.072f, 0.060f, 0.050f), 26);
    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float by) => l with { Dark = l.Dark * by, Pale = l.Pale * by, Dust = l.Dust * by }; var drift = -Along * 6; SpaceForm a = SpaceForms.Rubble(61, 3.2f), b = SpaceForms.Rock(62, 3, null, 0.8f), c = SpaceForms.Rock(63, 1.4f), d = SpaceForms.Rock(64, 1.8f);
        (Vector3, float) In(Func<double> r, float deep, float low, float high, float spread) { float s, off; do { s = (float)(r() * 2 - 1) * 17000 + 1500; off = (float)(r() + r() + r() - 1.5) / 1.5f * spread; } while (Open(s, 0)); var p = River(s, off); float size = low + (high - low) * (float)Math.Pow(r(), 3.4); return (new Vector3(p.X, -deep - size * 0.8f - (float)(r() * r()) * 260, p.Z), size); }
        yield return new StrewnLook(a, BodyStuff.Rubble, StrewnLook.Strew(300, 71, r => In(r, 100, 20, 110, 1500))) { Look = Dim(Stone, 0.6f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(420, 72, r => In(r, 100, 16, 95, 1600))) { Look = Dim(Hard, 0.7f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(c, BodyStuff.Rubble, StrewnLook.Strew(6500, 73, r => In(r, 60, 4, 22, 1900))) { Look = Dim(Stone, 0.8f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1400, 74, r => { var (p, size) = In(r, 0, 3, 14, 1800); return (p with { Y = (float)(r() * 2 - 1) * 60 }, size); })) { Look = Stone, Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        // farther out: single stones in the slope of the ring and in the veil south of the river
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1500, 75, r => { float s = (float)(r() * 2 - 1) * 16000, off = -(float)(r() * 13000) - 1500; var p = River(s, off); return (new Vector3(p.X, -170 - 500 * (float)(r() * r()), p.Z), 5 + 45 * (float)Math.Pow(r(), 6)); })) { Look = Dim(Hard, 0.8f), Drift = drift, Haze = (900, 9000) };
    }
}
