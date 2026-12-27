using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PraedraViewer.Battle.Space.Maps;

namespace PraedraViewer.Battle.Space;

/// <summary>In the ring of an ice world: eight giants of ice, one of them broken in two, each large enough to hide a fleet. The ring itself runs round the world far below; round the giants lies a thin sheet of its grains, and each of them has swept its own dark gap into it.</summary>
public sealed class IceRing : SpaceMap
{
    public override string Id => "icering";
    public override string Title => "The Ice Ring";
    public override string Words => "Every chunk hides a whole fleet. You meet at the corners.";
    public override SunLook Sun => new() { From = 250, Up = 17, Colour = new(0.95f, 0.985f, 1.02f), Strength = 1.48f, Above = new(0.070f, 0.122f, 0.150f), Below = new(0.018f, 0.038f, 0.048f) };
    public override GasLook Gas => null;

    /// <summary>The world, in kilometres, and the plane its ring lies in: level, through its middle.</summary>
    static readonly Vector3 World = new(-41, -78, -87); static readonly float Wide = 23;

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet { Home = true, NoRing = true, HomeBright = 0.30f, Shone = new Vector3(0.014f, 0.027f, 0.044f), ShoneFrom = new Vector3(0.10f, 0.30f, 0.95f).Normalized(), At = World * 1000, Radius = Wide * 1000, Kind = PlanetKind.Ice, Ice = 0.45f, Scale = 1.4f, Bright = 0.30f, Colours = [Ink.Of("#4c7088"), Ink.Of("#7fa6bb"), Ink.Of("#b0cfdd"), Ink.Of("#c6deec"), Ink.Of("#dcedf8")], Air = Ink.Of("#a5cbd8"), CloudColour = Ink.Of("#c8e0ee"), Dusk = Ink.Of("#4a6270"), Clouds = 0.3f, DuskWide = 0.2f });
        sky.Far = _ => new Vector3(0.0004f, 0.0006f, 0.0009f); sky.Stars = new StarsLook { Bright = 1.3f, Many = 16000 }; sky.StarsSeen = _ => 1;
    }

    // ---------------------------------------------------------------- the ring

    const float From = 1.1f, Till = 7.1f; // in radii of the world
    /// <summary>From the world outward: red how much there is, green how light, blue how green its ice, alpha how clumped.</summary>
    static ImageTexture Bands()
    {
        const int N = 4096; var d = new byte[N * 4];
        float Line(float r, float each, int seed) { float x = r / each; int i = (int)MathF.Floor(x); float f = x - i; f = f * f * (3 - 2 * f); return Mathf.Lerp(SpaceForm.Hash(i, 0, 0, seed), SpaceForm.Hash(i + 1, 0, 0, seed), f); }
        float S(float a, float b, float v) => SpaceForm.Soft(a, b, v);
        // the broad pieces, from the world outward: from, to, how dense. No two of one width, and black between them
        (float A, float B, float Dense)[] all = [(1.20f, 1.29f, 0.12f), (1.32f, 1.60f, 0.95f), (1.612f, 1.655f, 0.60f), (1.76f, 1.775f, 0.40f), (1.90f, 2.86f, 0.30f), (2.80f, 2.90f, 0.55f), (3.70f, 4.30f, 0.045f), (6.46f, 6.60f, 0.40f), (6.635f, 6.65f, 0.80f)];
        for (int i = 0; i < N; i++)
        {
            float r = From + (Till - From) * (i + 0.5f) / N, broad = Line(r, 0.075f, 1), mid = Line(r, 0.024f, 2), fine = Line(r, 0.008f, 3), mix = 0.68f * broad + 0.26f * mid + 0.06f * fine, much = 0;
            foreach (var (a, b, dense) in all) much = Math.Max(much, dense * S(a - 0.003f, a + 0.006f, r) * S(b + 0.005f, b - 0.003f, r)); much *= r is > 1.85f and < 2.95f ? 0.30f + 1.0f * S(0.30f, 0.72f, 0.80f * Line(r, 0.24f, 6) + 0.20f * broad) : 0.35f + 0.95f * S(0.25f, 0.70f, mix); // under the fight broad and soft, or it is a record
            d[i * 4] = B(much); d[i * 4 + 1] = B(r is > 1.85f and < 2.95f ? 0.35f + 0.5f * S(0.25f, 0.75f, Line(r, 0.23f, 12)) : 0.25f + 0.75f * S(0.2f, 0.8f, 0.6f * mid + 0.4f * broad)); d[i * 4 + 2] = B(S(1.75f, 1.2f, r)); d[i * 4 + 3] = B(0.3f + 0.6f * Line(r, 0.3f, 9));
        }
        var im = Image.CreateFromData(N, 1, false, Image.Format.Rgba8, d); im.GenerateMipmaps(); return ImageTexture.CreateFromImage(im);
        static byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255);
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var m = new ShaderMaterial { Shader = SpaceLook.Shader("Maps/icering_view") }; float P = seen.Wide ? WidePlaces : 1, S = seen.Wide ? WideSizes : 1;
        m.Put("bands", Bands()); m.Put("bands_from", new Vector2(From, Till)); m.Put("world", seen.Sky * World); m.Put("world_r", Wide); m.Put("day", 0.12f); m.Put("sheet_day", 0.42f); m.Put("glint_day", 1.3f); m.Put("mist_much", 0.42f); m.Put("ribbon_at", 2.1f); m.Put("ribbon_much", 0.2f); m.Put("glare", 6.0f); m.Put("around", seen.Sky * Round);
        var at = new Vector4[Giants.Length]; var way = new Vector4[Giants.Length]; float A = seen.Wide ? 1 : 0; for (int i = 0; i < at.Length; i++) { var g = Giants[i]; var p = seen.Sky * new Vector3(g.East * P + A * g.AsideEast, 0, -g.North * P - A * g.AsideNorth); var w = seen.Sky * new Vector3(MathF.Cos(g.Turn), 0, -MathF.Sin(g.Turn)); at[i] = new(p.X, p.Z, g.Long * S, g.Broad * S); way[i] = new(w.X, w.Z, 0, 0); }
        m.SetShaderParameter("giants", Variant.From(at)); m.SetShaderParameter("ways", Variant.From(way)); seen.Dress(m);
        var dots = new SpaceDots(seen, m, 2); root.AddChild(dots); var sheet = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/rings_sheet"), RenderPriority = -69 }); sheet.Put("seen", dots.GetTexture());
        root.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(240000, 240000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = sheet, Position = new Vector3(0, -220, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true });
    }
    /// <summary>The middle the sheet's grains run round, in kilometres: on the world's side, much nearer than the world, or its lines would be straight.</summary>
    static readonly Vector3 Round = new(-30, 0, -20);

    // ---------------------------------------------------------------- the giants

    /// <summary>In kilometres: where it stands (east, north), half its length and half its breadth at the height of the ships, the way it lies (radians from the east over the north), how high it stands over the ships, how far it lies over on its side (radians); Aside: how far it stands aside in the wide field, so that an
    /// Edict finds its two ways (east, north).</summary>
    sealed record Giant(float East, float North, float Long, float Broad, float Turn, float High, int Seed, float Tip = 0, int Part = 0, float AsideEast = 0, float AsideNorth = 0, IceForms.Broke Broke = IceForms.Broke.Slab);
    /// <summary>The same from north and south, as in a mirror, so that the tight way is the tight way for both sides. Across the middle: one giant, the tight way, one that broke in two (a Writ gets through, a Mandate does not), and east of it, round the two smaller ones that stand too near to it for a Mandate, a quarter farther, open water where everybody sees whoever comes. No two pieces are the same shape.</summary>
    static readonly Giant[] Giants =
    [
        new(-2.05f, 0, 1.16f, 0.72f, 1.42f, 0.58f, 2, AsideEast: -0.30f), new(2.34f, 0, 1.95f, 0.95f, 0.03f, 0.52f, 3, 0, -1, 0.30f, Broke: IceForms.Broke.Whole), new(2.34f, 0, 1.95f, 0.95f, -0.04f, 0.46f, 3, 0, 1, 0.30f, Broke: IceForms.Broke.Whole),
        new(-4.95f, 2.33f, 1.69f, 1.10f, 0.55f, 0.66f, 6, -0.50f, Broke: IceForms.Broke.Corner), new(-5.05f, -2.30f, 1.45f, 0.98f, -1.45f, 0.50f, 7, 0.30f, Broke: IceForms.Broke.Stairs), new(-0.50f, 3.80f, 1.35f, 0.74f, 0.45f, 0.55f, 1, Broke: IceForms.Broke.Corner), new(-0.55f, -3.80f, 1.35f, 0.74f, -0.45f, 0.66f, 8, 1.05f),
        new(4.04f, 2.56f, 1.08f, 0.78f, -0.60f, 0.42f, 9, 0.45f, Broke: IceForms.Broke.Whole), new(4.10f, -2.64f, 1.08f, 0.78f, 0.60f, 0.54f, 10, -0.95f, Broke: IceForms.Broke.Stairs),
    ];
    const float Crack = 0.33f; // half of what lies between the two halves
    static readonly BodyLook Look = BodyLook.Of(BodyStuff.Ice) with { Burst = true, Dark = new Vector3(0.054f, 0.106f, 0.144f), Pale = new Vector3(0.255f, 0.387f, 0.484f), Dust = new Vector3(0.395f, 0.541f, 0.640f), Dusty = 0.7f, Edge = 1.1f, Inside = new Vector3(0.029f, 0.112f, 0.155f), Glow = new(0.05f, 0.30f, 0.42f), Shine = 1.4f, Bump = 0.8f, Tile = 640 };

    /// <summary>No two neighbours are the same ice: some lie white with frost, some are old clear ice one looks down into, deep blue green, and one is dirty.</summary>
    static readonly BodyLook Clear = Look with { Dark = new Vector3(0.018f, 0.062f, 0.082f), Pale = new Vector3(0.085f, 0.215f, 0.262f), Dust = Look.Dust * 0.9f, Dusty = 0.30f, Inside = new Vector3(0.029f, 0.204f, 0.269f) }, Old = Look with { Dark = Look.Dark * 0.55f, Pale = Look.Pale * 0.55f, Dust = Look.Dust * 0.6f };
    static BodyLook Of(int seed) => seed is 2 or 7 or 1 or 10 ? Clear : seed is 9 ? Old : Look;

    public override IEnumerable<SpaceBody> Bodies()
    {
        float from = Mathf.DegToRad(Sun.From), up = Mathf.DegToRad(Sun.Up); var sun = new Vector3(MathF.Sin(from) * MathF.Cos(up), MathF.Sin(up), -MathF.Cos(from) * MathF.Cos(up));
        var forms = new SpaceForm[Giants.Length]; System.Threading.Tasks.Parallel.For(0, forms.Length, i => { var g = Giants[i]; forms[i] = IceForms.Giant(g.Seed, g.Long, g.Broad, g.High, 0.55f, sun.Rotated(Vector3.Up, -g.Turn), 26, g.Tip, g.Part, Crack, g.Broke); });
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
        yield return new StrewnLook(IceForms.Berg(22, 1.7f), BodyStuff.Ice, StrewnLook.Strew(5200, 82, r => Near(r, 5, 26, 0.38f))) { Look = dark, Haze = (900, 9000), HazeInk = ink, InWide = Beside };
        // what drifts far below, in heaps with nothing between them: smaller bergs, so deep that nobody takes them for walls. They break the even row of the giants
        yield return new StrewnLook(IceForms.Berg(23, 4.2f, new Vector3(1.4f, 0.8f, 0.9f)), BodyStuff.Ice, StrewnLook.Strew(64, 83, Below)) { Look = Look with { Glow = Vector3.Zero, Dark = Look.Dark * 0.45f, Pale = Look.Pale * 0.45f, Dust = Look.Dust * 0.4f }, Haze = (600, 7500), HazeInk = ink };
        // and three that are larger than all of them, kilometres down in the blue: whoever sees them past the giants knows that the ring goes on, and no longer counts nine stones on a table. They stand on the diagonals: so they are outside the circle of the field however the view is turned, and nobody takes them for walls in the open way
        yield return new StrewnLook(IceForms.Giant(31, 1, 0.66f, 0.45f, 0.35f, new Vector3(-0.6f, 0.3f, 0.7f).Normalized(), 34, 0.22f), BodyStuff.Ice, Deep.Select(d => new Transform3D(new Basis(new Vector3(0.2f, 1, 0.1f).Normalized(), d.Turn).Scaled(Vector3.One * d.Size * 1000), new Vector3(d.East, -d.Down, -d.North) * 1000)).ToArray()) { Look = Clear with { Glow = Vector3.Zero, Dark = Clear.Dark * 0.5f, Pale = Clear.Pale * 0.5f, Dust = Clear.Dust * 0.4f, Inside = Clear.Inside * 0.8f, Shine = Clear.Shine * 0.5f }, Haze = (1500, 10500), HazeInk = new Vector3(0.007f, 0.013f, 0.019f) };
    }
    static readonly (float East, float North, float Down, float Size, float Turn)[] Deep = [(14.0f, 15.0f, 10.5f, 2.6f, 4.0f), (15.5f, -14.5f, 9.0f, 2.7f, 0.4f), (-15.0f, -15.0f, 8.5f, 2.2f, 2.1f)];
    static readonly (float East, float North, float Wide)[] Heaps = [(-3.3f, -1.2f, 0.9f), (0.9f, -2.0f, 0.8f), (1.6f, 2.1f, 1.0f), (6.0f, 0.2f, 1.3f), (-2.2f, -5.9f, 1.2f), (3.2f, -5.6f, 0.9f), (-7.5f, 0.3f, 1.4f)];
    static (Vector3, float) Below(Func<double> r)
    {
        var (east, north, wide) = Heaps[(int)(r() * Heaps.Length)]; float a = (float)(r() * Math.Tau), off = wide * MathF.Sqrt((float)r()), size = 60 + 260 * MathF.Pow((float)r(), 3);
        return (new Vector3((east + off * MathF.Cos(a) * 1.4f) * 1000, -1900 - size - 3800 * (float)r(), -(north + off * MathF.Sin(a) * 0.8f) * 1000), size);
    }
    public override bool Mixed => true;
    public override (Vector3 Colour, float Dense)? High => (new(0.070f, 0.080f, 0.080f), 24);
}
