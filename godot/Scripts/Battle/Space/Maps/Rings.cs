using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>High above a pale giant and its ring: a river of stones from side to side, two fords, and the small moon that herds it.</summary>
public sealed class Rings : SpaceMap
{
    public override string Id => "rings";
    public override string Title => "The Rings";
    public override string Words => "Two fords through a river of stones. Hold one.";
    public override SunLook Sun => new() { From = 300, Up = 19, Colour = new(1.0f, 0.955f, 0.88f), Strength = 1.35f, Above = new(0.080f, 0.082f, 0.105f), Below = new(0.115f, 0.092f, 0.078f) };
    public override GasLook Gas => null;

    // the river: the way it runs, and how far from its middle it lies, in kilometres (the stones stand on that bow; the rules know their places)
    static readonly float Side = Mathf.DegToRad(-9); const float Far = 92;
    static readonly Vector3 Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side));
    static readonly Vector3 Moon = new(5750, -60, -650); const float MoonSize = 1250;

    /// <summary>The giant, in kilometres, and the plane of its ring: level, through its middle, and so deep below that one sees all of it bend. From within a ring's own plane its bands are straight lines. The river is a stray thread that runs high above it.</summary>
    static readonly RingGround Ground = new() { Side = -9, Far = 120, Large = 45, Shade = 23.8f, Soft = 0.6f, Cut = new(0.85f, 3.0f) };
    const float RingFrom = 55, RingTill = 300;
    // pale: single bright streams; the bluish ones lie beside the river, so that the stones and the ships stand before cold ground
    static ImageTexture GroundBands(float from, float till) => RingGround.Bands(from, till, 57, 0.04f, 1,
        new(57, 62, 1, 0.46f, 0.15f), new(62, 66, 1, 0.70f, 0.75f), new(66, 71, 1, 0.52f, 0.35f), new(72.2f, 72.8f, 0.6f, 0.6f, 0.4f), new(74.6f, 80, 1, 0.42f, 0.08f), new(80, 83.5f, 1, 0.64f, 0.85f), new(83.5f, 85, 1, 0.88f, 0.5f), new(85, 88, 1, 0.50f, 0.3f),
        new(89.4f, 96, 1, 0.45f, 0.18f), new(96, 99, 0.95f, 0.60f, 0.85f), new(99, 100.4f, 1, 0.90f, 0.5f), new(100.4f, 102.6f, 0.95f, 0.50f, 0.6f), new(104, 104.25f, 0.6f, 0.6f, 0.4f),
        new(105.2f, 108.5f, 0.95f, 0.42f, 0.08f), new(108.5f, 109.6f, 0.95f, 0.82f, 0.5f), new(109.6f, 112.4f, 0.95f, 0.50f, 0.75f), new(113.1f, 113.25f, 0.6f, 0.6f, 0.4f), new(114.2f, 117.8f, 0.95f, 0.47f, 0.12f), new(117.7f, 121.9f, 0.80f, 0.30f, 0.35f),
        new(121.8f, 123.9f, 0.95f, 0.46f, 0.75f), new(124.4f, 126.7f, 0.95f, 0.50f, 0.10f), new(127.3f, 129.6f, 0.95f, 0.52f, 0.85f), new(129.6f, 130.3f, 0.95f, 0.78f, 0.5f), new(130.3f, 134, 0.95f, 0.42f, 0.15f), new(135, 135.12f, 0.5f, 0.6f, 0.4f),
        new(136.6f, 140, 1, 0.58f, 0.85f), new(140, 147, 1, 0.46f, 0.3f), new(147, 156, 1, 0.44f, 0.08f), new(158.5f, 166, 0.95f, 0.60f, 0.8f), new(166, 169, 0.95f, 0.86f, 0.5f), new(169, 180, 0.95f, 0.50f, 0.35f), new(180, 194, 0.95f, 0.43f, 0.1f),
        new(198, 199, 0.5f, 0.6f, 0.4f), new(203, 215, 0.9f, 0.58f, 0.8f), new(215, 236, 0.9f, 0.48f, 0.3f), new(236, 298, 0.8f, 0.46f, 0.12f));
    /// <summary>The middle that the river's dust runs round in the picture, so many kilometres off: much nearer than the giant, or its threads would be straight.</summary>
    const float Bend = 70;

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, NoRing = true, HomeBright = 0.36f, Shone = new(0.0085f, 0.0130f, 0.0230f), ShoneFrom = new Vector3(0.10f, 0.30f, 0.95f).Normalized(), Day = Ground.Day, At = Ground.World * 1000, Radius = Ground.Large * 1000, Lean = 0, Tip = 0, Kind = PlanetKind.Gas, Seed = 57, Belts = 17, Stirred = 0.58f, Oval = (0.53f, 2.55f, 0.062f, 3.4f), Clouds = 0, Bright = 0.32f, DuskWide = 0.20f, AirWide = 0.8f,
            Colours = [Ink.Of("#6e4f4c"), Ink.Of("#a07c68"), Ink.Of("#cdb291"), Ink.Of("#efe0c4"), Ink.Of("#f3e8d2")], Air = Ink.Of("#f0cdb8"), Dusk = Ink.Of("#5c4348"),
        });
        sky.Horizon = true; sky.Far = SpaceSky.Plain(new Vector3(0.004f, 0.004f, 0.009f), new Vector3(0.0038f, 0.0046f, 0.0085f), 21, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.4f, Many = 18000 };
    }

    // ---------------------------------------------------------------- the ring

    const float From = 89, Till = 96;
    /// <summary>The river's dust from its near shore outward: red how much there is, green how light, blue how warm, alpha how clumped.</summary>
    static ImageTexture Bands()
    {
        const int N = 1024; var d = new byte[N * 4];
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, fine = Line(r, 0.17f, 3), all = 0.30f * Line(r, 2.3f, 1) + 0.30f * Line(r, 0.62f, 2) + 0.24f * fine + 0.16f * Line(r, 0.052f, 4);
            d[i * 4] = B(SpaceForm.Soft(90.70f, 90.95f, r) * SpaceForm.Soft(94.6f, 92.9f, r) * (0.10f + 0.275f * all)); d[i * 4 + 1] = B(0.2f + 0.8f * all); d[i * 4 + 2] = B(0.15f + 0.7f * Line(r, 3.7f, 7) + 0.3f * (fine - 0.5f)); d[i * 4 + 3] = B(0.9f);
        }
        return Strip(d);
    }
    /// <summary>A row of dice, so far from one to the next, and a soft way between them.</summary>
    static float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
    static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    static ImageTexture Strip(byte[] d) { var im = Image.CreateFromData(d.Length / 4, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im); }

    const float DeepFrom = 1.1f, DeepTill = 4.6f; // in radii of the giant
    /// <summary>The broad pieces of the ring round the giant, by the kind of ring its system has: from, to, how dense. No two of one width, and black between them. The one under the fight (2.1 to 2.7) lies in all of them.</summary>
    static (float A, float B, float Dense)[] Pieces(string kind) => kind switch
    {
        "narrow" => [(1.31f, 1.35f, 0.45f), (1.47f, 1.49f, 0.60f), (1.58f, 1.67f, 0.95f), (1.80f, 1.82f, 0.50f), (1.93f, 1.955f, 0.60f), (2.20f, 2.52f, 0.42f), (2.60f, 2.66f, 0.75f), (3.02f, 3.06f, 0.35f), (3.44f, 3.47f, 0.25f)], // a few thin hoops far apart
        "dusty" or "moonfed" => [(1.26f, 1.38f, 0.16f), (1.42f, 1.84f, 0.60f), (2.14f, 2.62f, 0.34f)], // two broad soft sheets and black round them: reaching over the whole picture it is a gramophone record
        _ => [(1.17f, 1.27f, 0.14f), (1.31f, 1.36f, 0.50f), (1.42f, 1.78f, 1.00f), (1.793f, 1.83f, 0.55f), (1.945f, 1.96f, 0.45f), (2.08f, 2.66f, 0.42f), (2.62f, 2.68f, 0.70f), (3.30f, 3.95f, 0.05f)],
    };
    /// <summary>The ring round the giant, deep below, from it outward: red how much there is, green how light, blue how warm, alpha how clumped.</summary>
    static ImageTexture Deep(string kind)
    {
        const int N = 4096; var d = new byte[N * 4]; float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        var all = Pieces(kind); float soft = kind is "dusty" or "moonfed" ? 0.07f : 0.004f;
        for (int i = 0; i < N; i++)
        {
            float r = DeepFrom + (DeepTill - DeepFrom) * (i + 0.5f) / N, broad = Line(r, 0.13f, 31), mid = Line(r, 0.026f, 32), fine = Line(r, 0.009f, 33), mix = 0.66f * broad + 0.27f * mid + 0.07f * fine, much = 0;
            foreach (var (a, b, dense) in all) much = Math.Max(much, dense * S(a - soft, a + soft, r) * S(b + soft, b - soft, r)); much *= kind is "dusty" or "moonfed" ? 0.75f + 0.45f * S(0.15f, 0.80f, mix) : 0.35f + 0.95f * S(0.25f, 0.70f, mix); // dust has no grooves
            d[i * 4] = B(much); d[i * 4 + 1] = B(0.20f + 0.75f * S(0.2f, 0.8f, 0.4f * mid + 0.6f * broad)); d[i * 4 + 2] = B(S(0.2f, 0.8f, Line(r, 0.21f, 34))); d[i * 4 + 3] = B(0.3f + 0.6f * Line(r, 0.3f, 39));
        }
        return Strip(d);
    }

    static readonly Vector3 Cold = new(0.0030f, 0.0046f, 0.0090f); // what still reaches the ring in the giant's night
    /// <summary>The ring of a system's own planet: its two colours, how light it is, and in the planet's shadow the planet's own light.</summary>
    static void Stuff(ShaderMaterial m, PlanetLook l)
    {
        static float Light(Vector3 c) => c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)); Vector3 pale = Ink.Of(l.R.On ? l.R.C1 : l.Pal[1]), dim = Ink.Of(l.R.On ? l.R.C2 : l.Pal[2]), own = Ink.Of(l.Pal[l.Kind is "gas" or "ocean" ? 0 : 2]);
        m.Put("pale", SpaceHome.Tone(pale, 0.22f + 0.40f * Math.Min(1, Light(pale) / 0.55f), 0.5f)); m.Put("dim", SpaceHome.Tone(dim, 0.06f + 0.06f * Math.Min(1, Light(dim) / 0.16f), 0.45f)); m.Put("shine", Cold.Lerp(SpaceHome.Tone(own, 0.0060f, 0.5f), 0.25f));
    }
    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_view") };
        m.Put("bands", Bands()); m.Put("bands_from", new Vector2(From, Till)); m.Put("giant", seen.Sky * new Vector3(Along.Z, 0, -Along.X) * Bend); m.Put("inland", Far - Bend); m.Put("rg_grain", RingGrain.Ice); m.Put("rg_grainy", 1); m.Put("rg_cold", new Vector3(0.72f, 0.91f, 1.20f)); m.Put("rg_warm", new Vector3(1.05f, 1, 0.85f)); m.Put("rg_calm", 0.72f); m.Put("rg_depth", new Vector3(0.0024f, 0.0035f, 0.0085f)); Ground.Put(m, seen, GroundBands, RingFrom, RingTill, seen.Bodies.OrderByDescending(b => b.Size).Take(14).ToArray()); m.Put("along", seen.Sky * Along); float P = seen.Wide ? WidePlaces : 1, S = seen.Wide ? WideSizes : 1; m.Put("moon", new Vector4(Moon.X * P, 0, Moon.Z * P, MoonSize * S) / 1000);
        float way = seen.Sky.X.X; m.Put("grown", P); m.Put("fords", new Vector4(way * West * P, way * (seen.Wide ? WideEast : East), WideFord * P + 40, seen.Wide ? WideRoom : Ford + 20) / 1000); // the dust is open where the stones leave room
        seen.Dress(m); if (seen.Over is { } l) Stuff(m, l);
        var dots = new SpaceDots(seen, m); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture()); sheet.Put("in_shade", 0.24f);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(240000, 240000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }

    // ---------------------------------------------------------------- the river

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.052f, 0.045f, 0.045f), Pale = new(0.140f, 0.115f, 0.095f), Dust = new(0.175f, 0.150f, 0.128f), Dusty = 0.4f, Bump = 0.9f, Tile = 330 }, Hard = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.034f, 0.030f, 0.032f), Pale = new(0.112f, 0.092f, 0.083f), Dust = new(0.160f, 0.138f, 0.118f), Dusty = 0.35f }, Old = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.028f, 0.024f, 0.027f), Pale = new(0.088f, 0.071f, 0.063f), Dust = new(0.122f, 0.100f, 0.084f), Dusty = 0.65f, Bump = 1.25f, Tile = 760 };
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

    public override Func<Vector3, float> Dusk(Basis sky) => Ground.Night(sky, 0.26f);
    public override bool Mixed => true;
    public override float Quieter => 0.67f; // the Admiral, order 198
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
        // the ring itself: single stones over all of it, under the ships and a little above them
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(3600, 75, r => { float s = (float)(r() * 2 - 1) * 17000, off = (float)(r() * 2 - 1) * 13000; var p = River(s, off); return (new Vector3(p.X, 60 - 400 * (float)r(), p.Z), 6 + 60 * (float)Math.Pow(r(), 7)); })) { Look = Dim(Stone, 0.9f), Drift = drift, Haze = (900, 9000) };
    }
}
