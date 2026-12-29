using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>In the ring of a pale giant: a river of stones from side to side, two fords, and the small moon that herds it. The giant itself is out of the picture; its shadow lies across the fight.</summary>
public sealed class Rings : SpaceMap
{
    public override string Id => "rings";
    public override string Title => "The Rings";
    public override string Words => "Two fords through a river of stones. Hold one.";
    /// <summary>The ring bends round its stones and its shadow runs over them: neither may turn without them.</summary>
    public override bool Stands => true;
    public override float StepsBack => 0.44f;
    public override SunLook Sun => new() { From = 17, Up = 37, Colour = new(1.0f, 0.955f, 0.88f), Strength = 1.35f, Above = new(0.135f, 0.132f, 0.150f), Below = new(0.160f, 0.130f, 0.100f), Back = new(0.80f, 0.75f, 0.68f) };
    public override GasLook Gas => null;

    // the river: the way it runs, and how far from its middle it lies, in kilometres (the stones stand on that bow; the rules know their places). River, dust, ring and shadow all go round this ONE middle: with a middle for each the stones were a patch
    // of things to play with on top of a picture (Paul, 2026-12-27 21:13)
    static readonly float Side = Mathf.DegToRad(-9); const float Far = 26;
    static readonly Vector3 Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side));
    static readonly Vector3 Moon = River(5780, 435) + Vector3.Down * 60; const float MoonSize = 1250;

    /// <summary>The giant and its ring, in kilometres: small enough that one sees it bend, and no larger than a picture shows (Paul, 21:13: "reduce the overall size of the rings around the planet, so we display less"). Night lies over the west and leans the other way than in The Dust Ring, the moon stands in the sun: with the same edge aslant strangers took one place for the other.</summary>
    static readonly RingGround Ground = new() { Side = -9, Far = Far, Large = 10.4f, Shade = -26, Soft = 0.7f, Lane = new(1.12f, 5.5f, 2.3f), Thins = 1, Bends = 0.45f };
    const float RingFrom = 8.7f, RingTill = 46;
    // pale: single bright streams; the whole ring is cold, only the river is golden: that, and the moon in the sun, is what one knows this place by. Towards the giant it thins out into gauze, and outward too: no edge is cut
    static ImageTexture GroundBands(float from, float till) => RingGround.Bands(from, till, 57, 0.025f, 0.6f,
new(8.8f, 13.7f, 0.80f, 0.44f, 0.22f), new(13.7f, 13.95f, 0.95f, 0.76f, 0.5f), new(14.9f, 20.7f, 0.95f, 0.50f, 0.24f), new(17.1f, 17.9f, 0.95f, 0.68f, 0.40f), new(20.7f, 21.0f, 0.95f, 0.84f, 0.5f), new(21.72f, 21.80f, 0.7f, 0.6f, 0.4f),
        new(22.4f, 24.6f, 0.95f, 0.50f, 0.14f), new(24.5f, 27.4f, 0.95f, 0.46f, 0.60f), new(27.3f, 27.9f, 0.95f, 0.50f, 0.80f), new(28.05f, 31.3f, 0.95f, 0.52f, 0.16f), new(31.72f, 31.79f, 0.7f, 0.6f, 0.4f), new(32.2f, 32.5f, 0.95f, 0.80f, 0.5f),
        new(32.5f, 37.4f, 0.95f, 0.38f, 0.26f), new(37.4f, 38.0f, 0.95f, 0.72f, 0.5f), new(38.0f, 43.0f, 0.90f, 0.46f, 0.20f), new(43.4f, 45.6f, 0.30f, 0.44f, 0.3f));

    /// <summary>The same in the field that is worked out now: an Edict's is wider.</summary>
    static RingGround Here => Ground.In(SpaceLook.Span > 20000);

    /// <summary>For the small chart: the streams, the moon's lane and the shadow (RingGround.OnChart).</summary>
    internal static (float From, float Lane, float Sun) OnChart(float east, float south) => Ground.OnChart(east, south, [new(5.78f, 0.435f, 1.35f, 1.25f)]);

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            Home = true, NoRing = true, HomeBright = 0.36f, Shone = new(0.0085f, 0.0130f, 0.0230f), ShoneFrom = new Vector3(0.10f, 0.30f, 0.95f).Normalized(), Day = Here.Day, At = Here.World * 1000, Radius = Here.Ball * 1000, Lean = 0, Tip = 0, Kind = PlanetKind.Gas, Seed = 57, Belts = 17, Stirred = 0.58f, Oval = (0.53f, 2.55f, 0.062f, 3.4f), Clouds = 0, Bright = 0.32f, DuskWide = 0.20f, AirWide = 0.8f,
            Colours = [Ink.Of("#6e4f4c"), Ink.Of("#a07c68"), Ink.Of("#cdb291"), Ink.Of("#efe0c4"), Ink.Of("#f3e8d2")], Air = Ink.Of("#f0cdb8"), Dusk = Ink.Of("#5c4348"),
        });
        sky.Horizon = true; sky.Far = SpaceSky.Plain(new Vector3(0.0026f, 0.0028f, 0.0048f), new Vector3(0.0024f, 0.0029f, 0.0046f), 21, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.4f, Many = 18000 };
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

    static readonly Vector3 Cold = new(0.0040f, 0.0046f, 0.0060f); // what still reaches the ring in the giant's night
    /// <summary>The ring of a system's own planet: its two colours, how light it is, and in the planet's shadow the planet's own light.</summary>
    static void Stuff(ShaderMaterial m, PlanetLook l)
    {
        static float Light(Vector3 c) => c.Dot(new Vector3(0.2126f, 0.7152f, 0.0722f)); Vector3 pale = Ink.Of(l.R.On ? l.R.C1 : l.Pal[1]), dim = Ink.Of(l.R.On ? l.R.C2 : l.Pal[2]), own = Ink.Of(l.Pal[l.Kind is "gas" or "ocean" ? 0 : 2]);
        // hardly more than a tinge: a blue ground is the player's colour, an orange one the enemy's
        Vector3 light = SpaceHome.Tone(pale, 0.42f + 0.25f * Math.Min(1, Light(pale) / 0.55f), 0.28f), dark = SpaceHome.Tone(dim, 0.085f + 0.025f * Math.Min(1, Light(dim) / 0.16f), 0.16f);
        m.Put("pale", light); m.Put("dim", dark); m.Put("rg_pale", light); m.Put("rg_dim", dark); m.Put("rg_cold", new Vector3(0.82f, 0.94f, 1.09f)); m.Put("rg_warm", Golden(light)); m.Put("shine", Cold.Lerp(SpaceHome.Tone(own, 0.0060f, 0.5f), 0.25f));
    }
    /// <summary>What the river's stuff does to the ring's own light. This place is known by its one golden river: where a world's ring is blue or grey the river is at least so warm, far from orange.</summary>
    static Vector3 Golden(Vector3 light) { const float Least = 1.42f; var warm = new Vector3(1.07f, 1, 0.89f); float has = light.X * warm.X / Math.Max(light.Z * warm.Z, 1e-4f), lacks = MathF.Max(Least / has, 1); return warm * new Vector3(MathF.Pow(lacks, 0.45f), 1, MathF.Pow(lacks, -0.55f)); }
    /// <summary>The moon's brim is made of the river it has swept up: the ring's colour at this very system, as warm as the river lies in it (rg_warm), a little lighter than the river.</summary>
    internal override Vector3? Silted(PlanetLook own) => own is null ? null : SpaceHome.Tone(Ink.Of(own.R.On ? own.R.C1 : own.Pal[1]), 0.057f, 0.28f) is var ring ? ring * Golden(ring) : null;
    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_view") };
        m.Put("bands", Bands()); m.Put("bands_from", new Vector2(From, Till)); float P = seen.Wide ? WidePlaces : 1, S = seen.Wide ? WideSizes : 1; m.Put("giant", seen.Sky * new Vector3(Along.Z, 0, -Along.X) * Far * P); m.Put("inland", 92 - Far * P); m.Put("rg_grain", RingGrain.Ice); m.Put("rg_grainy", 1); m.Put("rg_veil", 0.30f); Ground.In(seen.Wide).Beyond(m, seen, Onward.Value.Select(o => (o.At.Origin * new Vector3(P, 1, P), o.At.Basis.X.Length() * 0.92f, o.At.Basis.X.Length() * 0.8f))); m.Put("rg_cold", new Vector3(0.74f, 0.92f, 1.16f)); m.Put("rg_warm", new Vector3(1.05f, 1, 0.85f)); m.Put("rg_calm", 0.80f); m.Put("rg_night", new Vector3(0.0080f, 0.0086f, 0.0100f)); m.Put("rg_quiet", new Vector2(9, 30)); m.Put("rg_depth", new Vector3(0.0020f, 0.0024f, 0.0040f)); Ground.In(seen.Wide).Put(m, seen, GroundBands, RingFrom, RingTill, [.. seen.Bodies.OrderByDescending(b => b.Size).Take(4)]); m.Put("along", seen.Sky * Along); m.Put("moon", new Vector4(Moon.X * P, 0, Moon.Z * P, MoonSize * S) / 1000);
        float way = seen.Sky.X.X; m.Put("grown", P); m.Put("fords", new Vector4(way * West * P, way * (seen.Wide ? WideEast : East), WideFord * P + 40, seen.Wide ? WideRoom : Ford + 20) / 1000); // the dust is open where the stones leave room
        seen.Dress(m); if (seen.Over is { } l) Stuff(m, l);
        var dots = new SpaceDots(seen, m); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture()); sheet.Put("in_shade", 0.24f);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(160000, 160000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }

    // ---------------------------------------------------------------- the river

    static readonly BodyLook Stone = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.052f, 0.045f, 0.045f), Pale = new(0.140f, 0.115f, 0.095f), Dust = new(0.175f, 0.150f, 0.128f), Dusty = 0.4f, Bump = 0.9f, Tile = 330 }, Hard = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.034f, 0.030f, 0.032f), Pale = new(0.112f, 0.092f, 0.083f), Dust = new(0.160f, 0.138f, 0.118f), Dusty = 0.35f }, Old = BodyLook.Of(BodyStuff.Stone) with { Dark = new(0.028f, 0.024f, 0.027f), Pale = new(0.088f, 0.071f, 0.063f), Dust = new(0.122f, 0.100f, 0.084f), Dusty = 0.65f, Bump = 1.25f, Tile = 760, Silt = new(0.066f, 0.056f, 0.040f) };
    /// <summary>A place in the river, so many metres along it and so many outward from its middle, and the way back from a place to the two.</summary>
    static Vector3 River(float s, float off) { const float R = Far * 1000; float a = s / R; return Along * ((R + off) * MathF.Sin(a)) + new Vector3(Along.Z, 0, -Along.X) * (R - (R + off) * MathF.Cos(a)); }
    static (float S, float Off) Lies(Vector3 at) { const float R = Far * 1000; float x = at.Dot(Along), y = R - at.Dot(new Vector3(Along.Z, 0, -Along.X)); return (MathF.Atan2(x, y) * R, MathF.Sqrt(x * x + y * y) - R); }

    // two fords, so many metres along the river
    const float West = -3150, East = 1900, WideFord = 1080, Ford = 600; // the west one is wide enough for an Edict (2.1 km)
    // the east one is narrow; in the wide field its shores stand back until an Edict gets through: so far from its middle (metres of that field) nothing solid stands. rule: order 103
    const float WideEast = 2700, WideRoom = 1720;
    static Vector3? Back(Vector3 at, float size)
    {
        const float P = WidePlaces; var (was, aside) = Lies(at); float s = was * P, reach = size * WideSizes * 1.05f, off = s - WideEast, need = WideRoom + reach; if (MathF.Abs(off) >= need) return null;
        // the nearer it stood to the middle, the farther back into the bank: they do not pile up in one line
        float to = need + 0.45f * (need - MathF.Abs(off)); return (River((WideEast + MathF.Sign(off) * to) / P, aside) * P) with { Y = at.Y * WideSizes };
    }
    static bool Open(float s, float room) => MathF.Abs(s - West) < WideFord + room || MathF.Abs(s - East) < Ford + room;

    /// <summary>The first ten for the stones, the same ten with fewer triangles for the little ones: slabs, splinters, pairs that touch, lumps, no two alike. The last is the moon.</summary>
    static readonly Lazy<SpaceForm[]> Forms = new(() =>
    {
        var all = new SpaceForm[21]; System.Threading.Tasks.Parallel.For(0, 21, i =>
        {
            if (i == 20) { all[i] = RingForms.Shepherd(2, 66); return; } float fine = i < 10 ? 18 : 8;
            all[i] = (i % 10) switch
            {
                0 => SpaceForms.Rubble(50, fine, new Vector3(1.25f, 0.65f, 0.85f)), 1 => SpaceForms.Rock(51, fine, new Vector3(1.20f, 0.30f, 0.95f), 0.8f), 2 => SpaceForms.Rock(52, fine, new Vector3(1.55f, 0.42f, 0.44f), 0.9f), 3 => SpaceForms.Metal(53, fine, new Vector3(1.1f, 0.7f, 0.8f)), 4 => BeltForms.Twins(54, fine),
                5 => IceForms.Berg(55, fine, new Vector3(1.4f, 0.45f, 0.7f)), 6 => SpaceForms.Rock(56, fine, new Vector3(1.0f, 0.75f, 0.85f), 0.8f), 7 => MoonForms.Slab(7, fine, 0.26f), 8 => SpaceForms.Rock(58, fine, new Vector3(1.7f, 0.36f, 0.55f), 0.9f), _ => SpaceForms.Rubble(59, fine, new Vector3(0.95f, 0.8f, 0.9f)),
            };
        }); return all;
    });
    /// <summary>One in three is pale.</summary>
    static bool Pale(int form) => form is 0 or 5 or 9;

    public override IEnumerable<SpaceBody> Bodies()
    {
        var few = Forms.Value; yield return new SpaceBody(few[20], BodyStuff.Stone, Moon, MoonSize, new Vector3(0.10f, 0.4f, -0.08f)) { Kind = "large", Look = Old };
        // Stones from side to side, thick in the middle of the river, and two fords without any. They were drawn on a bow of 92 km, and hundreds of battles have weighed the ways between them: so they are still chosen on that one, and then each stands
        // as far along the river of today, and as far from its middle, as it did
        const float Was = 92000; static Vector3 Drawn(float s, float off) => Along * s + new Vector3(Along.Z, 0, -Along.X) * (s * s / (2 * Was) - off);
        var r = SpaceLook.Rng(2027); var taken = new List<(Vector2 At, float R)> { (new(5750, -650), MoonSize * 1.15f) }; int k = 0;
        foreach (var (many, low, high, room) in new[] { (12, 190f, 340f, 330f), (20, 90f, 175f, 210f), (34, 32f, 75f, 160f) })
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 600; tries++)
            {
                float s = (float)(r() * 2 - 1) * 7100, off = (float)(r() + r() - 1) * 1150, size = Mathf.Lerp(low, high, (float)Math.Pow(r(), 1.5)); if (Open(s, size)) continue; var p = Drawn(s, off); var q = new Vector2(p.X, p.Z);
                if (q.Length() > 7200 || taken.Any(t => (t.At - q).Length() < t.R + size + room)) continue; taken.Add((q, size)); int f = (k * 3 + i) % 10; var at = River(s, off) with { Y = -0.1f * size };
                yield return new SpaceBody(few[size > 110 ? f : f + 10], Pale(f) ? BodyStuff.Rubble : BodyStuff.Stone, at, size, new Vector3(k * 1.1f, k * 2.3f, k * 0.8f)) { Kind = size > 180 ? "medium" : "small", Look = Pale(f) ? Stone : Hard, InWide = Back(at, size) }; k++; break;
            }
    }
    /// <summary>The river does not end where the field ends: the same stones go on in it on both sides, as large and as close together, as far as a picture reaches. Nothing flies there, so four shapes of each size are enough.</summary>
    static readonly Lazy<(int Form, Transform3D At)[]> Onward = new(() =>
    {
        var r = SpaceLook.Rng(2028); var all = new List<(int, Transform3D)>(); var taken = new List<(Vector2 At, float R)>(); const float From = 7000, Till = 21000; int k = 0;
        foreach (var (many, low, high, room) in new[] { (34, 190f, 340f, 260f), (58, 90f, 175f, 150f), (80, 32f, 75f, 110f) }) // for every kilometre of river about as many as in the field
            for (int i = 0; i < many; i++) for (int tries = 0; tries < 200; tries++)
            {
                float s = Mathf.Lerp(From, Till, (float)r()) * (r() < 0.5 ? -1 : 1), off = (float)(r() + r() - 1) * 1250, size = Mathf.Lerp(low, high, (float)Math.Pow(r(), 1.5)); var p = River(s, off); var q = new Vector2(p.X, p.Z);
                if (q.Length() < 7560 + size * 1.6f || taken.Any(t => (t.At - q).Length() < t.R + size + room)) continue; taken.Add((q, size)); int f = (k * 3 + i) % 10; k++;
                all.Add((size > 185 ? f % 4 : 10 + f % 4, new Transform3D(Basis.FromEuler(new Vector3(k * 1.1f, k * 2.3f, k * 0.8f)) * Basis.FromScale(Vector3.One * size), p with { Y = -0.1f * size }))); break;
            }
        return [.. all];
    });

    /// <summary>Whether a spot of the river lies in the lane that the moon has swept (ring_ground.gdshaderinc, `lane`): no loose stones there but the few that come off it again.</summary>
    static bool Swept(float s, float off)
    {
        const float Run = 5780, Off = 435, Half = 1.15f * MoonSize; float x = s - Run, y = off - Off, blade = SpaceForm.Soft(-0.9f, 0.9f, MathF.Sign(x) * y / Half), past = Math.Max(MathF.Abs(x) - 0.6f * MoonSize, 0) / Half / Mathf.Lerp(Ground.Lane.Z, Ground.Lane.Y, blade), shut = Math.Max(1 - past * past, 0);
        return MathF.Abs(y) < Half * Ground.Lane.X * shut * shut && SpaceForm.Hash((int)s, (int)off, 0, 5) > 0.12f;
    }

    const float InShade = 0.10f; public override Func<Vector3, float> Dusk(Basis sky) => Here.Night(sky, InShade);
    public override bool Mixed => true;
    public override float Quieter => 0.67f; // the Admiral, order 198
    public override float Furrow => 20;
    public override (Vector3 Colour, float Dense)? High => (new(0.072f, 0.060f, 0.050f), 26);
    public override IEnumerable<StrewnLook> Strewn()
    {
        BodyLook Dim(BodyLook l, float by) => l with { Dark = l.Dark * by, Pale = l.Pale * by, Dust = l.Dust * by }; var drift = -Along * 6; SpaceForm a = SpaceForms.Rubble(61, 3.2f), b = SpaceForms.Rock(62, 3, null, 0.8f), c = SpaceForms.Rock(63, 1.4f), d = SpaceForms.Rock(64, 1.8f);
        (Vector3, float) In(Func<double> r, float deep, float low, float high, float spread) { float s, off; do { s = (float)(r() * 2 - 1) * 17000 + 1500; off = (float)(r() + r() + r() - 1.5) / 1.5f * spread; } while (Open(s, 0) || Swept(s, off)); var p = River(s, off); float size = low + (high - low) * (float)Math.Pow(r(), 3.4); return (new Vector3(p.X, -deep - size * 0.8f - (float)(r() * r()) * 260, p.Z), size); }
        yield return new StrewnLook(a, BodyStuff.Rubble, StrewnLook.Strew(300, 71, r => In(r, 100, 20, 110, 1500))) { Look = Dim(Stone, 0.6f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(420, 72, r => In(r, 100, 16, 95, 1600))) { Look = Dim(Hard, 0.7f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(c, BodyStuff.Rubble, StrewnLook.Strew(6500, 73, r => In(r, 60, 4, 22, 1900))) { Look = Dim(Stone, 0.8f), Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(1400, 74, r => { var (p, size) = In(r, 0, 3, 14, 1800); return (p with { Y = (float)(r() * 2 - 1) * 60 }, size); })) { Look = Stone, Drift = drift, Haze = (900, 9000), InWide = at => Back(at, 0) };
        foreach (var kind in Onward.Value.GroupBy(o => o.Form).OrderBy(g => g.Key)) yield return new StrewnLook(Forms.Value[kind.Key], Pale(kind.Key % 10) ? BodyStuff.Rubble : BodyStuff.Stone, [.. kind.Select(o => o.At)]) { Look = Pale(kind.Key % 10) ? Stone : Hard, Haze = (900, 9000), Shades = true };
        // and it is not the only one: two thinner streams of small stones, in the ring itself and so deep under everything that flies
        foreach (var (off, wide, many, seed) in new[] { (-5300f, 500f, 320, 77), (7300f, 700f, 460, 78) })
            yield return new StrewnLook(b, BodyStuff.Stone, StrewnLook.Strew(many, seed, r => { float size = 9 + 62 * (float)Math.Pow(r(), 4.0); var p = River((float)(r() * 2 - 1) * 19000, off + (float)(r() + r() + r() - 1.5) / 1.5f * wide); return (new Vector3(p.X, -190 - size - 60 * (float)r(), p.Z), size); })) { Look = Dim(Hard, 0.8f), Drift = drift, Haze = (900, 9000), Shades = true };
        // the ring itself: single stones over all of it, under the ships and a little above them
        yield return new StrewnLook(d, BodyStuff.Stone, StrewnLook.Strew(3600, 75, r => { float s = (float)(r() * 2 - 1) * 17000, off = -8500 + (float)r() * 22000; var p = River(s, off); return (new Vector3(p.X, 60 - 400 * (float)r(), p.Z), 6 + 60 * (float)Math.Pow(r(), 7)); })) { Look = Dim(Stone, 0.9f), Drift = drift, Haze = (900, 9000) };
    }
}
