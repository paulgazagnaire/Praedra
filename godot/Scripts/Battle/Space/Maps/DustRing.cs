using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>In the ring of a desert world (order 194): level from edge to edge, more dust than stone, its world whole on the horizon and that world's shadow across the fight (order 207). Three of its bands are so thick that a fleet can hide in them; they lie across the way, and each has one thin place.</summary>
public sealed class DustRing : SpaceMap
{
    public override string Id => "dustring";
    public override string Title => "The Dust Ring";
    public override string Words => "Three banks of dust. Who leaves them first is seen first.";
    /// <summary>One stands in the ring, not over it (order 208): so low that its far side and the planet behind it are in every picture, and no lower, for orders come before the planet.</summary>
    public override ViewLook View => ViewLook.InTheRing;
    public override Color ChartGas => new("#c9b083"); public override Color ChartSolid => new("#b5a88f");
    public override SunLook Sun => new() { From = 318, Up = 16, Colour = new(1.0f, 0.945f, 0.855f), Strength = 1.30f, Above = new(0.070f, 0.076f, 0.098f), Below = new(0.092f, 0.074f, 0.052f), Back = new(0.80f, 0.68f, 0.52f) };
    public override GasLook Gas => null;
    public override bool Pebbles => false; public override bool Mixed => true;
    public override float Furrow => 34; // dust closes more slowly than gravel
    public override (Vector3 Colour, float Dense)? High => (new(0.082f, 0.066f, 0.048f), 20);

    /// <summary>The ring one fights in: flat, close under the ships, and so wide that one never sees round it.</summary>
    static readonly RingGround Ground = new() { Side = -10, Low = 0.30f, Far = 120, Large = 35, Shade = 17.26f, Soft = 0.65f };
    const float RingFrom = 35.2f, RingTill = 300;
    static readonly float Side = Mathf.DegToRad(-19); static readonly Vector3 Along = new(Mathf.Cos(Side), 0, Mathf.Sin(Side)), North = new(Mathf.Sin(Side), 0, -Mathf.Cos(Side));
    const float Bend = 21; // kilometres: the banks swing round a middle that is much nearer than the planet, or they would lie there as straight walls
    public override Func<Vector3, float> Dusk(Basis sky) => Ground.Night(sky, 0.07f);

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet // over a system that system's own; over none a desert without a town: two sands, highlands of bone, one long storm of dust
        {
            Home = true, NoRing = true, HomeBright = 0.52f, Shone = new(0.015f, 0.0105f, 0.0115f), ShoneFrom = new Vector3(0.10f, 0.30f, 0.95f).Normalized(), Day = Ground.Day, At = Ground.World * 1000, Radius = Ground.Large * 1000, Lean = 0, Tip = 0, Bright = 0.34f, DuskWide = 0.34f, AirWide = 0.9f, Dusk = Ink.Of("#4c3c34"), Air = Ink.Of("#e8cfa6"),
            Kind = PlanetKind.Dry, Seed = 4, Scale = 1, Mountains = 0.3f, Clouds = 0, Blown = (0.16f, MathF.PI + 0.1f, 1.25f, 0.085f, 0.10f), Colours = [Ink.Of("#5a4a3c"), Ink.Of("#9d8263"), Ink.Of("#cbb088"), Ink.Of("#e2d8c4"), Ink.Of("#eedfc0")],
        });
        sky.Horizon = true; sky.Far = SpaceSky.Plain(new Vector3(0.0070f, 0.0052f, 0.0092f), new Vector3(0.0088f, 0.0060f, 0.0070f), 33, 1.2f).Far; sky.Stars = new StarsLook { Bright = 1.3f, Many = 9000 };
    }

    // ---------------------------------------------------------------- the three banks

    /// <summary>The banks swing in and out of the clean circles of the ring (metres; the same places along it for all three, but not the same way).</summary>
    static float Swing(float s, float off) => 260 * MathF.Sin(s * 0.00050f + off * 0.00042f + 0.6f) + 110 * MathF.Sin(s * 0.00113f - off * 0.00070f + 2.1f);
    /// <summary>A place in the ring: metres along it, and outward (away from the world, so to the south) from the circle that runs through the middle of the field.</summary>
    static Vector3 At(float s, float off, bool swings = true) { float a = s / (Bend * 1000), r = Bend * 1000 + off + (swings ? Swing(s, off) : 0); return Along * r * MathF.Sin(a) - North * (r * MathF.Cos(a) - Bend * 1000); }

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

    /// <summary>The ring's sheets from the planet outward, sand and bone and between them darker ones of brown violet, no two of one width; the narrow gaps of the field lie where the lanes run.</summary>
    static ImageTexture Bands(float from, float till) => RingGround.Bands(from, till, 77, 0.05f, 1, new(35.2f, 41, 0.8f, 0.36f, 0.4f), new(41.6f, 66, 0.9f, 0.46f, 0.5f), new(66, 67, 0.45f, 0.30f, 0.3f), new(79.5f, 82.5f, 0.45f, 0.28f, 0.3f), new(100, 101.3f, 0.45f, 0.30f, 0.3f), new(67, 75, 1, 0.66f, 0.6f), new(75, 79.5f, 1, 0.38f, 0.3f), new(81, 81.4f, 0.5f, 0.6f, 0.4f), new(82.5f, 91, 1, 0.58f, 0.7f), new(91, 95.5f, 1, 0.34f, 0.3f), new(95.5f, 100, 1, 0.70f, 0.5f), new(101.3f, 109, 1, 0.52f, 0.7f), new(109, 112.2f, 0.95f, 0.36f, 0.35f),
        new(113.6f, 113.8f, 0.5f, 0.6f, 0.4f), new(114.6f, 118.2f, 1, 0.60f, 0.6f), new(118.2f, 121.2f, 1, 0.50f, 0.7f), new(121.45f, 124.6f, 0.95f, 0.46f, 0.5f), new(125.6f, 125.75f, 0.5f, 0.5f, 0.4f), new(126.6f, 132, 1, 0.58f, 0.65f), new(132, 134.5f, 1, 0.36f, 0.3f), new(135.4f, 144, 1, 0.62f, 0.55f), new(144, 148, 1, 0.42f, 0.35f), new(150.5f, 165, 1, 0.60f, 0.7f), new(165, 177, 1, 0.44f, 0.4f), new(180, 205, 1, 0.62f, 0.6f), new(205, 219, 0.9f, 0.40f, 0.35f), new(223, 293, 0.85f, 0.56f, 0.6f));
    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/dustring_view") }); Ground.Put(m, seen, Bands, RingFrom, RingTill, []); m.Put("rg_stony", new Vector2(1, 0)); m.Put("rg_dust", 1f); m.Put("rg_lines", 0.8f); m.Put("rg_depth", new Vector3(0.0005f, 0.0005f, 0.0009f)); /* a gap is as dark before the planet as beside it */ m.Put("along", seen.Sky * Along); m.Put("rg_noise", SpaceLook.Noise); m.Put("rg_calm", 0.50f); m.Put("rg_night", new Vector3(0.0066f, 0.0055f, 0.0078f)); m.Put("rg_pale", new Vector3(0.700f, 0.570f, 0.415f)); m.Put("rg_cold", new Vector3(0.95f, 0.97f, 1.02f)); m.Put("rg_warm", new Vector3(1.05f, 1, 0.88f)); m.Put("rg_dim", new Vector3(0.108f, 0.086f, 0.072f)); m.Put("rg_day", 0.45f); m.Put("rg_glow", new Vector3(0.15f, 0.092f, 0.040f)); m.Put("own_along", Along); m.Put("stone_dark", 0.35f); m.Put("veil_light", 0.45f); { float same = (seen.Sky * Along).Dot(Along); m.Put("turned", same > 0.9f ? 0f : same < -0.9f ? 1f : 2f); } m.Put("far", Bend); m.Put("grain", SpaceLook.Noise); m.Put("places", seen.Wide ? WidePlaces : 1f); m.Put("banks", Banks.Select(b => new Vector4(b.Off, b.Half, b.Thin, b.Room) / 1000).ToArray()); m.Put("ends", Banks.Select(b => new Vector2(b.West, b.East) / 1000).ToArray());
        var dots = new SpaceDots(seen, m); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture()); sheet.Put("in_shade", 0.30f);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(1400000, 1400000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -160, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
        SpaceBuilt.Motes(root, seen, 900, 19, new Vector3(0.50f, 0.40f, 0.24f), Along * 9, (-400, 360), (2.2f, 8));
    }
}
