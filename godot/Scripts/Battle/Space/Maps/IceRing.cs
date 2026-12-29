using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>In the ring of an ice world: eight giants of ice, one of them broken in two, each large enough to hide a fleet. The ring is the ground: white bands of splinters and grains, and each giant has cut open water of its own into them.</summary>
public sealed class IceRing : SpaceMap
{
    public override string Id => "icering";
    public override string Title => "The Ice Ring";
    public override string Words => "Every chunk hides a whole fleet. You meet at the corners.";
    /// <summary>The ring bends round its stones and its shadow runs over them: neither may turn without them.</summary>
    public override bool Stands => true;
    public override SunLook Sun => new() { From = 41.5f, Up = 17, Colour = new(0.95f, 0.985f, 1.02f), Strength = 1.48f, Above = new(0.070f, 0.122f, 0.150f), Below = new(0.018f, 0.038f, 0.048f), Back = new(1.00f, 1.42f, 1.68f) };
    public override GasLook Gas => null;
    public override float StepsBack => 0.44f;

    /// <summary>The ring one fights in: it runs up to the left, its world stands to the right behind it, and the world's shadow falls over it as sharp as a cut.</summary>
    static readonly RingGround Ground = new() { Side = 12, Far = 26, Large = 11.35f, Low = 0.35f, Shade = -29.5f, Soft = 0.25f, Lane = new(1.02f, 3.0f, 0.7f), Bends = 0.22f };
    const float RingFrom = 8.7f, RingTill = 46;
    /// <summary>Few pieces, broad and bright, and clean black gaps between them.</summary>
    static ImageTexture Bands(float from, float till) => RingGround.Bands(from, till, 91, 0.06f, 0.75f, new(8.8f, 11.0f, 0.7f, 0.46f, 0.7f), new(11.3f, 13.6f, 1, 0.58f, 0.8f), new(13.6f, 14.8f, 1, 0.32f, 0.4f), new(14.8f, 17.3f, 1, 0.56f, 0.75f), new(17.8f, 18.1f, 0.6f, 0.6f, 0.8f), new(18.5f, 19.9f, 1, 0.34f, 0.5f), new(19.9f, 22.1f, 1, 0.54f, 0.7f), new(23.05f, 24.9f, 1, 0.52f, 0.75f), new(24.9f, 26.6f, 1, 0.38f, 0.30f), new(26.5f, 29.5f, 0.95f, 0.50f, 0.80f), 
        new(30.8f, 31.6f, 1, 0.32f, 0.5f), new(31.6f, 34.8f, 1, 0.52f, 0.7f), new(35.4f, 38.5f, 1, 0.56f, 0.8f), new(38.5f, 39.9f, 1, 0.30f, 0.4f), new(39.9f, 43.2f, 0.9f, 0.52f, 0.8f), new(43.7f, 45.6f, 0.45f, 0.48f, 0.7f));
    static RingGround Here => Ground.In(SpaceLook.Span > 20000);

    /// <summary>For the small chart: the streams, the lanes of the giants and the shadow (RingGround.OnChart).</summary>
    internal static (float From, float Lane, float Sun) OnChart(float east, float south) => Ground.OnChart(east, south, Swept.Value);
    static readonly Lazy<Vector4[]> Swept = new(() => [.. Giants.Select(g =>
    {
        var at = Ground.Lies(g.East, -g.North); float a = g.Turn + Mathf.DegToRad(Ground.Side) + at.X / Ground.Far, c = MathF.Cos(a), s = MathF.Sin(a); return new Vector4(at.X, at.Y, MathF.Sqrt(g.Long * g.Long * s * s + g.Broad * g.Broad * c * c), MathF.Sqrt(g.Long * g.Long * c * c + g.Broad * g.Broad * s * s));
    })]);

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet { Home = true, NoRing = true, HomeBright = 0.21f, Shone = new Vector3(0.010f, 0.022f, 0.026f), ShoneFrom = new Vector3(0.10f, 0.30f, 0.95f).Normalized(), Day = Here.Day, At = Here.World * 1000, Radius = Here.Ball * 1000, Lean = 0, Tip = 0, Kind = PlanetKind.Ice, Ice = 0.45f, Scale = 1.4f, Bright = 0.21f, Colours = [Ink.Of("#5a7480"), Ink.Of("#8ba4b0"), Ink.Of("#b9ccd6"), Ink.Of("#ccdbe4"), Ink.Of("#dfeaf1")], Air = Ink.Of("#b4ccd6"), CloudColour = Ink.Of("#d0dfe8"), Dusk = Ink.Of("#4a6068"), Clouds = 0.3f, DuskWide = 0.2f, AirWide = 1.5f });
        sky.Horizon = true; sky.Far = _ => new Vector3(0.0004f, 0.0006f, 0.0009f); sky.Stars = new StarsLook { Bright = 1.3f, Many = 16000 }; sky.StarsSeen = _ => 1;
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/icering_view") }; Ground.In(seen.Wide).Put(m, seen, Bands, RingFrom, RingTill, seen.Bodies.ToArray(), Far.Select(f => new Vector4(f.Run * (seen.Wide ? WidePlaces : 1), f.Off * (seen.Wide ? WidePlaces : 1), f.Size * 0.62f, f.Size * 0.9f)).ToArray());
        m.Put("rg_pale", new Vector3(0.70f, 1.05f, 1.26f)); m.Put("rg_dim", new Vector3(0.026f, 0.082f, 0.084f)); m.Put("rg_night", new Vector3(0.0018f, 0.0044f, 0.0054f)); m.Put("rg_cold", new Vector3(0.66f, 0.95f, 0.90f)); m.Put("rg_warm", new Vector3(0.94f, 1, 1.04f)); m.Put("rg_stony", new Vector2(1, 1.4f)); m.Put("rg_depth", new Vector3(0.0004f, 0.0006f, 0.0009f)); m.Put("rg_calm", 0.36f); m.Put("rg_quiet", new Vector2(9, 30)); m.Put("rg_day", 0.72f); m.Put("rg_grain", RingGrain.Ice); m.Put("rg_grainy", 1); m.Put("rg_veil", 0.40f); m.Put("rg_thin", 0.34f); m.Put("rg_even", 5f); { float P = seen.Wide ? WidePlaces : 1; Ground.In(seen.Wide).Beyond(m, seen, Far.Select(f => (Ground.On(f.Run, f.Off) * 1000 * new Vector3(P, 1, P), f.Size * 780, f.Size * 420))); } m.Put("rg_hair", 0.3f);
        seen.Dress(m); var dots = new SpaceDots(seen, m); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture()); sheet.Put("in_shade", 0.30f);
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(160000, 160000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -220, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }
    /// <summary>Only stones and ice lie in the world's shadow, never the ships.</summary>
    public override Func<Vector3, float> Dusk(Basis sky) => Here.Night(sky, 0.06f);

    // ---------------------------------------------------------------- the giants

    /// <summary>In kilometres: where it stands (east, north), half its length and half its breadth at the height of the ships, the way it lies (radians from the east over the north), how high it stands over the ships, how far it lies over on its side (radians); Aside: how far it stands aside in the wide field, so that an
    /// Edict finds its two ways (east, north).</summary>
    sealed record Giant(float East, float North, float Long, float Broad, float Turn, float High, int Seed, float Tip = 0, int Part = 0, float AsideEast = 0, float AsideNorth = 0, IceForms.Broke Broke = IceForms.Broke.Slab, float Low = 1);
    /// <summary>The same from north and south, as in a mirror, so that the tight way is the tight way for both sides. Across the middle: one giant, the tight way, one that broke in two (a Writ gets through, a Mandate does not), and east of it, round the two smaller ones that stand too near to it for a Mandate, a quarter farther, open water where everybody sees whoever comes. No two pieces are the same shape.</summary>
    static readonly Giant[] Giants =
    [
        new(-2.05f, 0, 1.16f, 0.64f, 1.42f, 0.58f, 2, AsideEast: -0.30f), new(2.44f, 0, 1.95f, 0.95f, 0.03f, 0.52f, 3, 0, -1, 0.30f, Broke: IceForms.Broke.Whole), new(2.44f, 0, 1.95f, 0.95f, -0.04f, 0.46f, 3, 0, 1, 0.30f, Broke: IceForms.Broke.Whole),
        new(-4.95f, 2.33f, 1.69f, 1.10f, 0.55f, 0.66f, 6, -0.50f, Broke: IceForms.Broke.Corner), new(-5.20f, -2.40f, 1.45f, 0.98f, -1.45f, 0.50f, 7, 0.30f, Broke: IceForms.Broke.Stairs), new(-0.50f, 3.80f, 1.35f, 0.74f, 0.45f, 0.55f, 1, Broke: IceForms.Broke.Corner), new(-0.55f, -3.80f, 1.35f, 0.74f, -0.45f, 0.66f, 8, 1.05f),
        new(4.04f, 2.56f, 1.08f, 0.78f, -0.60f, 0.42f, 9, 0.45f, Broke: IceForms.Broke.Whole), new(4.10f, -2.81f, 1.08f, 0.78f, 0.60f, 0.54f, 10, -0.95f, Broke: IceForms.Broke.Stairs),
    ];
    const float Crack = 0.33f; // half of what lies between the two halves
    static readonly BodyLook Look = BodyLook.Of(BodyStuff.Ice) with { Burst = true, Dark = new Vector3(0.054f, 0.106f, 0.144f), Pale = new Vector3(0.255f, 0.387f, 0.484f), Dust = new Vector3(0.395f, 0.541f, 0.640f), Dusty = 0.7f, Edge = 1.1f, Inside = new Vector3(0.029f, 0.112f, 0.155f), Glow = new(0.05f, 0.30f, 0.42f), Shine = 1.4f, Bump = 0.8f, Tile = 640 };

    /// <summary>No two neighbours are the same ice: some lie white with frost, some are old clear ice one looks down into, deep blue green, and one is dirty.</summary>
    static readonly BodyLook Clear = Look with { Dark = new Vector3(0.018f, 0.062f, 0.082f), Pale = new Vector3(0.085f, 0.215f, 0.262f), Dust = Look.Dust * 0.9f, Dusty = 0.30f, Inside = new Vector3(0.029f, 0.204f, 0.269f) }, Old = Look with { Dark = Look.Dark * 0.55f, Pale = Look.Pale * 0.55f, Dust = Look.Dust * 0.6f };
    /// <summary>The one before the player's own start: old, dark and clear, for the brightest thing in the picture must not be a block of ice.</summary>
    static readonly BodyLook Quiet = Clear with { Dust = Look.Dust * 0.30f, Dusty = 0.16f, Pale = new Vector3(0.036f, 0.092f, 0.113f), Dark = new Vector3(0.012f, 0.040f, 0.052f), Inside = new Vector3(0.016f, 0.112f, 0.148f), Shine = 0.8f };
    static BodyLook Of(int seed) => seed is 8 ? Quiet : seed is 2 or 7 or 1 or 10 ? Clear : seed is 9 ? Old : Look;

    public override IEnumerable<SpaceBody> Bodies()
    {
        float from = Mathf.DegToRad(Sun.From), up = Mathf.DegToRad(Sun.Up); var sun = new Vector3(MathF.Sin(from) * MathF.Cos(up), MathF.Sin(up), -MathF.Cos(from) * MathF.Cos(up));
        var forms = new SpaceForm[Giants.Length]; System.Threading.Tasks.Parallel.For(0, forms.Length, i => { var g = Giants[i]; forms[i] = IceForms.Giant(g.Seed, g.Long, g.Broad, g.High, 0.55f, sun.Rotated(Vector3.Up, -g.Turn), 26, g.Tip, g.Part, Crack, g.Broke, g.Low); });
        for (int i = 0; i < forms.Length; i++) { var g = Giants[i]; var at = new Vector3(g.East, 0, -g.North) * 1000; yield return new SpaceBody(forms[i], BodyStuff.Ice, at, 1000, new Vector3(0, g.Turn, 0)) { Kind = "large", Look = Of(g.Seed), InWide = g.AsideEast == 0 && g.AsideNorth == 0 ? null : at * WidePlaces + new Vector3(g.AsideEast, 0, -g.AsideNorth) * 1000 }; }
    }
    // what came off them: a handful of splinters round each and in the break, and crumbs by the thousand close to the walls. Between the giants nothing: a crumb says how big the wall behind it is
    static (Vector3, float) Near(Func<double> r, float low, float high, float farthest)
    {
        var g = Giants[(int)(r() * Giants.Length)]; float a = (float)(r() * Math.Tau), off = 1.06f + farthest * MathF.Pow((float)r(), 2.2f), x = g.Long * MathF.Cos(a) * off, y = g.Broad * MathF.Sin(a) * off, c = MathF.Cos(g.Turn), s = MathF.Sin(g.Turn), size = low + (high - low) * MathF.Pow((float)r(), 4); if (g.Part != 0) { x = g.Part * MathF.Abs(x); if (r() < 0.35) { x = (float)(r() * 2 - 1) * 0.2f; y = (float)(r() * 2 - 1) * g.Broad * 1.3f; } }
        return (new Vector3((g.East + x * c - y * s) * 1000, -60 - size - 260 * (float)(r() * r()), -(g.North + x * s + y * c) * 1000), size);
    }
    /// <summary>In the wide field a splinter stays with its giant, wherever that one stands there.</summary>
    static Vector3? Beside(Vector3 at)
    {
        var g = Giants.MinBy(g => (new Vector2(at.X, at.Z) / 1000 - new Vector2(g.East, -g.North)).Length() / g.Long); var was = new Vector3(g.East, 0, -g.North) * 1000;
        return was * WidePlaces + new Vector3(g.AsideEast, 0, -g.AsideNorth) * 1000 + (at - was) * WideSizes;
    }
    public override IEnumerable<StrewnLook> Strewn()
    {
        var dark = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.8f, Pale = Look.Pale * 0.8f, Dust = Look.Dust * 0.7f }; var ink = new Vector3(0.004f, 0.006f, 0.008f);
        yield return new StrewnLook(IceForms.Berg(21, 3.2f, new Vector3(1.5f, 0.5f, 0.7f)), BodyStuff.Ice, StrewnLook.Strew(260, 81, r => Near(r, 22, 95, 0.45f))) { Look = dark, Haze = (900, 9000), HazeInk = ink, InWide = Beside };
        yield return new StrewnLook(IceForms.Berg(22, 1.7f), BodyStuff.Ice, StrewnLook.Strew(4600, 82, r => Near(r, 5, 26, 0.38f))) { Look = dark, Haze = (900, 9000), HazeInk = ink, InWide = Beside };
        // the ring goes on: more giants, far outside the field, each in open water of its own, and single bergs over all of it
        // each its own shape, and each broken on the side where the sun stands, as those of the field are: one shape turned nine ways had its white side in the shade and its dark side in the sun, and the line between looked like an edge of the world's shadow where none is
        float from = Mathf.DegToRad(Sun.From), up = Mathf.DegToRad(Sun.Up); var sun = new Vector3(MathF.Sin(from) * MathF.Cos(up), MathF.Sin(up), -MathF.Cos(from) * MathF.Cos(up)); var far = new SpaceForm[Far.Length];
        System.Threading.Tasks.Parallel.For(0, far.Length, i => far[i] = IceForms.Giant(31 + i, 1, 0.58f + 0.05f * (i % 4), 0.32f + 0.05f * (i % 3), 0.35f, sun.Rotated(Vector3.Up, -Far[i].Turn), 26, (i % 3) switch { 0 => 0.22f, 1 => 0, _ => -0.4f }, 0, 0, (IceForms.Broke)(i % 4)));
        for (int i = 0; i < far.Length; i++) { var f = Far[i]; yield return new StrewnLook(far[i], BodyStuff.Ice, [new Transform3D(new Basis(Vector3.Up, f.Turn).Scaled(Vector3.One * f.Size * 1000), Ground.On(f.Run, f.Off) * 1000)]) { InSky = true, Look = (i % 3 == 0 && i < 6 ? Look : Clear) with { Glow = Vector3.Zero, Shine = Clear.Shine * 0.5f, Dust = Look.Dust * 0.6f }, Haze = (9000, 60000), HazeInk = ink, Shades = true }; }
        yield return new StrewnLook(IceForms.Berg(23, 3.0f, new Vector3(1.4f, 0.8f, 0.9f)), BodyStuff.Ice, StrewnLook.Strew(2000, 83, r => { float run = (float)(r() * 2 - 1) * 20, off = 13 - 40 * (float)r(); return ((Ground.On(run, off) + Vector3.Up * 0.25f * (float)r()) * 1000, 8 + 130 * MathF.Pow((float)r(), 7)); })) { InSky = true, Look = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.8f, Pale = Look.Pale * 0.8f, Dust = Look.Dust * 0.8f }, Haze = (9000, 60000), HazeInk = ink };
    }
    /// <summary>Giants outside the field: kilometres along the ring, outward (minus: towards the world), half their length. On the diagonals, so nobody takes them for walls.</summary>
    static readonly (float Run, float Off, float Size, float Turn)[] Far = [(-12.5f, -1.5f, 1.7f, 0.7f), (-10, 5.5f, 1.2f, 2.1f), (-11.5f, -7, 1.3f, 1.2f), (3, -8.3f, 1.5f, 0.3f), (12, -4, 1.8f, 2.6f), (10.5f, 3.5f, 1.4f, 1.9f), (17, 1, 2.0f, 0.4f), (-18, 2.5f, 2.0f, 1.0f), (1, 8.2f, 1.6f, 0.2f)];
    public override bool Mixed => true;
    public override (Vector3 Colour, float Dense)? High => (new(0.070f, 0.080f, 0.080f), 24);
}
