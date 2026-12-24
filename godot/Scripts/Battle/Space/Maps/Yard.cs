using System.Collections.Generic;
using Godot;
using static PraedraViewer.Battle.Space.SpaceYardParts;

namespace PraedraViewer.Battle.Space;

/// <summary>A shipyard of the Hand in orbit: a spine three kilometres long with two openings, four docks with one open side, stacks of containers between them; under it a world of smog. The upper half is the lower one turned round.</summary>
public sealed class Yard : SpaceMap
{
    public override string Id => "yard";
    public override string Title => "The Yard";
    public override string Words => "A dock covers a big ship on three sides, and is its grave when somebody stands in the door.";

    public override SunLook Sun { get; } = new() { From = 238, Up = 27, Colour = new(1.0f, 0.95f, 0.86f), Strength = 1.0f, Above = new(0.090f, 0.092f, 0.100f), Below = new(0.105f, 0.078f, 0.052f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0110f, 0.0088f, 0.0080f), Middle = new(0.0420f, 0.0310f, 0.0240f), Bright = new(0.165f, 0.128f, 0.075f), Amount = 0.72f, Open = 0.62f, Banks = 0.7f, Shore = 0.18f, Seed = 33, Low = 150, Veils = 0.5f, VeilColour = new(0.034f, 0.020f, 0.022f) };

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.026f, 0.017f, 0.016f), new Vector3(0.012f, 0.018f, 0.024f), 29); sky.Far = far; sky.StarsSeen = seen;
        sky.Add(new SpacePlanet { At = new Vector3(9000, -56000, -30000), Radius = 36000, Kind = PlanetKind.Sea, Seed = 41, Scale = 1.7f, Sea = 0.36f, Mountains = 0.5f, Clouds = 0.66f, Towns = 1, Bright = 0.85f, Colours = [Ink.Of("#14100f"), Ink.Of("#3a2b25"), Ink.Of("#6d5040"), Ink.Of("#97775a"), Ink.Of("#b99c78")], CloudColour = Ink.Of("#cdb488"), Air = Ink.Of("#d99a84"), AirWide = 1.7f, Dusk = Ink.Of("#9a4038") });
        sky.Add(new SpaceMoon { At = new Vector3(-56000, -80000, 26000), Radius = 5200, Seed = 14 });
    }

    static readonly BuiltLook Steel = new() { Mix = 0.95f, Dust = new(0.11f, 0.10f, 0.09f), Dusty = 0.25f, Fill = 0.12f, Sun = 5.2f }; static readonly System.Func<ShaderMaterial> Skin = Steel.Material;

    static SpaceHulk OnTheSlip(int seed, float length, float wide) => new()
    {
        Seed = seed, Building = true, Shape = [new(0, wide * 0.3f, 30), new(length * 0.2f, wide * 0.8f, 72), new(length * 0.55f, wide, 86), new(length * 0.56f, wide * 0.86f, 80), new(length * 0.86f, wide * 0.95f, 92), new(length, wide * 0.9f, 84)],
        Sound = 0.45f, Bare = [(-200, length * 0.36f, 0.05f), (length * 0.70f, length + 200, 1f)], Guns = 2, Skin = Light with { Rust = 0.05f, Colour = Light.Colour * 0.8f }, Second = SpaceYardParts.Steel, Bone = Red with { Rust = 0.1f },
    };

    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(
        () => SpaceBuilt.Form(1, k => Dock(k)),
        () => SpaceBuilt.Form(2, k => { Dock(k, 700, 1600, -190, 130, false); }),
        () => SpaceBuilt.Form(3, k => OnTheSlip(4, 1180, 118).Build(k)),
        () => SpaceBuilt.Form(4, k => Spine(k, -475, 475)),
        () => SpaceBuilt.Form(5, k => { Spine(k, -170, 170, 270); k.Wedge(new Vector3(0, 110, 0), new Vector3(150, 90, 130), new(0.8f, 0.8f), Light); k.Wedge(new Vector3(0, 200, 0), new Vector3(210, 34, 170), new(0.95f, 0.95f), Dark); for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; k.Block(new Vector3(105.5f * Mathf.Cos(a) * 1.0f, 216, 85.5f * Mathf.Sin(a)), new Vector3(9, 8, 9), new SpaceKit.Paint(new Color(1f, 0.9f, 0.68f), 0, 0, 0.35f, 0)); } Mast(k, 234, 420); k.Lamp(new Vector3(0, 432, 0), Vector3.Up, 10, new Color(1, 0.1f, 0.05f), 1); }),
        () => SpaceBuilt.Form(6, k => Stack(k, 9, 6, 5)),
        () => SpaceBuilt.Form(7, k => Stack(k, 6, 5, 7, 0.7f)),
        () => SpaceBuilt.Form(8, k => Tanks(k, 5, 2, 52)),
        () => SpaceBuilt.Form(9, k => Gantry(k)),
        () => SpaceBuilt.Form(10, k => Gantry(k, 700, 130, -0.25f, false)),
        () => SpaceBuilt.Form(11, k => Arm(k, 360)),
        () => SpaceBuilt.Form(12, k => Mast(k, -120, 210))));

    /// <summary>The docks: which shape, east, north, heading of the mouth.</summary>
    static readonly (int Which, float East, float North, float Heading)[] Docks = [(0, -1040, 1005, 0), (0, 1040, -1005, 180), (1, 3650, 950, 196), (1, -3650, -950, 16)];

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; SpaceBody Put(int which, float east, float north, float heading, float lift = 0, string kind = "medium") => SpaceBuilt.Body(f[which], Skin, east, north, heading, lift, 0, 0, true, kind);
        foreach (var (w, e, n, h) in Docks) yield return Put(w, e, n, h, 0, "large");
        yield return Put(3, -1025, 0, 0, 0, "large"); yield return Put(3, 1025, 0, 180, 0, "large"); yield return Put(4, 0, 0, 0);
        foreach (int s in new[] { 1, -1 })
        {
            float turn = s > 0 ? 0 : 180; Vector2 At(float x, float y, float a, float dx, float dy) { float r = Mathf.DegToRad(a); return new(x + dx * Mathf.Cos(r) + dy * Mathf.Sin(r), y - dx * Mathf.Sin(r) + dy * Mathf.Cos(r)); }
            var slip = At(3650, 950, 196, 0, -130); yield return SpaceBuilt.Body(f[2], Skin, s * slip.X, s * slip.Y, 196 + turn, -20, 0, 0, true, "large");
            yield return Put(5, s * -3150, s * 2500, 24 + turn); yield return Put(6, s * -3560, s * 2840, 24 + turn, -10); yield return Put(5, s * -5150, s * 700, 100 + turn, 6); yield return Put(6, s * 1500, s * 3050, 70 + turn); yield return Put(7, s * 1950, s * 3330, 70 + turn, -14); yield return Put(6, s * 5650, s * 2700, 130 + turn, 10);
        }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var f = Shapes.Value; var skin = seen.Dress(Steel.Material()); float P = seen.Wide ? WidePlaces : 1, S = seen.Wide ? WideSizes : 1; var runs = new List<(Node3D Node, Transform3D At, float From, float To, float Pace)>(); var arms = new List<(Node3D Node, float Pace, float From)>();
        MeshInstance3D Add(SpaceForm form, Transform3D at) { var n = new MeshInstance3D { Mesh = form.Mesh, Transform = at, MaterialOverride = skin, CastShadow = GeometryInstance3D.ShadowCastingSetting.On }; root.AddChild(n); return n; }
        int i = 0; foreach (var (w, e, n, h) in Docks)
        {
            var at = new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(h)).Scaled(Vector3.One * S), new Vector3(e * P, 0, -n * P));
            for (int g = 0; g < 2; g++) runs.Add((Add(f[8 + g], at), at, g == 0 ? -560 : 120, g == 0 ? 0 : 600, 0.021f + 0.006f * ((i * 3 + g) % 4)));
            foreach (int s in new[] { -1, 1 }) { var foot = at * new Transform3D(Basis.Identity, new Vector3(s * 520, 0, s * 300)); Add(f[11], foot); arms.Add((Add(f[10], foot * new Transform3D(Basis.Identity, new Vector3(0, 214, 0))), 0.035f + 0.012f * i, i * 1.7f + s)); } i++;
        }
        var still = arms.ConvertAll(a => a.Node.Transform);
        seen.Each += s =>
        {
            foreach (var (node, at, from, to, pace) in runs) { float t = 0.5f - 0.5f * Mathf.Cos(s.Now * pace + from); node.Transform = at * new Transform3D(Basis.Identity, new Vector3(0, 0, Mathf.Lerp(from, to, t))); }
            for (int q = 0; q < arms.Count; q++) arms[q].Node.Transform = still[q] * new Transform3D(new Basis(Vector3.Up, arms[q].From + 0.9f * Mathf.Sin(s.Now * arms[q].Pace)), Vector3.Zero);
        };
    }

    static readonly BodyLook Bits = new() { Dark = new(0.040f, 0.038f, 0.036f), Pale = new(0.24f, 0.21f, 0.17f), Dust = new(0.14f, 0.12f, 0.10f), Dusty = 0.2f, Edge = 0.9f, Bump = 0.5f, Shine = 0.5f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        for (int i = 0; i < 4; i++) yield return new StrewnLook(SpaceBuilt.Scrap(i, 40 + i), BodyStuff.Metal, StrewnLook.Strew(i == 2 ? 150 : 90, 900 + i, r => { float a = (float)(r() * 6.2832), far = 8500 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -130 - 700 * (float)(r() * r()), far * Mathf.Sin(a)), (8 + 30 * (float)(r() * r() * r())) / 100); })) { Look = Bits, Drift = new Vector3(-0.4f, 0, 0.5f) };
    }
}
