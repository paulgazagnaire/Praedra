using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>A world the Hand has eaten. Five slices of its crust stand side by side like ribs, with what was built on them; a ship sees along its own lane only, and changes it through a gap under fire. Under them the planet, cut open across half its face.</summary>
public sealed class Harvested : SpaceMap
{
    public override string Id => "harvested"; public override bool KeepsWorld => true;
    public override string Title => "The Harvested World";
    public override string Words => "Long lanes between dead ribs. Every gap lies under fire.";
    public override Color ChartGas => new("#8c8040"); public override Color ChartSolid => new("#b5a880");

    /// <summary>Low, through sulphur dust.</summary>
    public override SunLook Sun { get; } = new() { From = 62, Up = 20, Colour = new(1.0f, 0.90f, 0.62f), Strength = 2.5f, Above = new(0.062f, 0.060f, 0.056f), Below = new(0.085f, 0.064f, 0.030f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0040f, 0.0037f, 0.0034f), Middle = new(0.0165f, 0.0148f, 0.0112f), Bright = new(0.118f, 0.104f, 0.066f), Amount = 0.35f, Open = 0.92f, Banks = 0.75f, Shore = 0.18f, Seed = 47, Veils = 0 };

    public override float Quieter => 0.5f; // the machine, its lamps and the sunlit steps under it: once the ships have their names, a ship that fights before them wins
    static readonly Vector3 World = new(-5000, -50000, -3000); const float Radius = 32000;
    /// <summary>What the machine has taken: like a quarry, flat floors, sheer walls and hard corners, never anything round. The compass a cut goes on by, how far its floors lean that way (degrees; so far that the cut runs out through the horizon), and the steps of its stair: across, how deep, where along the cut each begins, and where the steep side stands opposite (kilometres from the plane through the middle of the ball). The stair goes down towards the sun, so that its light lies on every step; the steep side stands opposite, in its own shadow, stepped too: one plane through a ball ends in an arc. The largest has gone out through the horizon that the player sees as a fight begins.</summary>
    static readonly (float Goes, float Leans, (float Across, float Deep, float On, float Wall)[] Steps)[] Cuts =
    [
        (18, 42, [(-15.5f, 4.2f, -14, 9.4f), (-8.2f, 7.4f, -14, 9.35f), (-4.6f, 10.2f, -13, 9.3f), (-1.2f, 13, -12, 8), (2.2f, 16, -11, 7)]),
        (158, 40, [(-12, 3.8f, -10.5f, 8.6f), (-7.5f, 5.8f, -10.5f, 8.55f), (-4.2f, 8.4f, -10, 8.5f), (0.3f, 13, -9, 7.2f)]),
        (272, 42, [(-11, 3.6f, -9, 8.2f), (-7.5f, 6.8f, -9, 8.15f), (-3.5f, 10, -8, 6.8f)]),
    ];
    /// <summary>Where the machine stands on the uppermost step, as wide as it: it comes back from the horizon and eats its way towards the fight, its drums ahead: across and along the largest cut (kilometres), and how large it is.</summary>
    static readonly Vector3 Works = new(-11.8f, -8.0f, 16);

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.0150f, 0.0134f, 0.0095f), new Vector3(0.012f, 0.0085f, 0.0075f), 53, 0.8f); sky.Far = far; sky.StarsSeen = seen; sky.Stars = new StarsLook { Many = 7000, Bright = 0.7f };
    }

    static readonly BuiltLook Ruin = new() { Mix = 1, RustB = new(0.10f, 0.070f, 0.045f), Dust = new(0.17f, 0.15f, 0.115f), Dusty = 0.7f, Fill = 0.1f, Sun = 1.8f, Rooms = 0.9f }; static readonly Func<ShaderMaterial> Walls = Ruin.Material, Ground = () => { var m = SpaceBuilt.Crust(); m.Put("sun_strength", 5.5f); m.Put("ember", new Vector3(0.80f, 0.085f, 0.025f)); m.Put("seams", 0.06f); m.Put("glows", 0.12f); m.Put("ash", new Vector3(0.088f, 0.079f, 0.064f)); m.Put("pale", new Vector3(0.27f, 0.23f, 0.15f)); m.Put("clay", new Vector3(0.16f, 0.125f, 0.075f)); m.Put("straw", new Vector3(0.27f, 0.215f, 0.095f)); return m; }; // the sun is strong for the ships; what is dead takes less of it, so that they stand out before it

    /// <summary>The plates. The town lay across the first one: it broke in the middle of its streets, and its other half is the same plate turned round.</summary>
    static readonly SpacePlate[] Plates =
    [
        new() { Seed = 1, Ground = 1, Length = 1750, Wide = 760, Deep = 640, South = (SpacePlate.Side.Split, 40), Corners = [new(60, 90), new(-40, -60), Vector2.Zero, Vector2.Zero], Was = new(0, -875) },
        new() { Seed = 2, Ground = 0, Length = 2300, Wide = 600, Deep = 560, South = (SpacePlate.Side.Split, 41), North = (SpacePlate.Side.Torn, 12), West = (SpacePlate.Side.Torn, 13), Corners = [new(40, 160), new(-90, -40), new(0, 60), new(30, -60)], Was = new(-2900, -1000) },
        new() { Seed = 3, Ground = 0, Length = 1050, Wide = 610, Deep = 430, North = (SpacePlate.Side.Split, 41), West = (SpacePlate.Side.Torn, 14), South = (SpacePlate.Side.Torn, 15), Corners = [new(30, -60), new(0, 60), new(-120, -70), new(110, 90)], Was = new(-2900, 675) },
        new() { Seed = 4, Ground = 2, Length = 2100, Wide = 520, Deep = 620, West = (SpacePlate.Side.Torn, 16), North = (SpacePlate.Side.Torn, 17), South = (SpacePlate.Side.Torn, 18), Corners = [new(-60, 130), new(70, -90), new(-150, 60), new(40, -120)], Was = new(-5400, -400) },
        new() { Seed = 5, Ground = 2, Length = 780, Wide = 520, Deep = 460, West = (SpacePlate.Side.Torn, 19), East = (SpacePlate.Side.Torn, 20), North = (SpacePlate.Side.Cut, 21), South = (SpacePlate.Side.Torn, 22), Corners = [new(110, 40), new(-60, -40), new(-130, 90), new(50, -60)], Was = new(2600, 3600) },
        new() { Seed = 6, Ground = 0, Length = 640, Wide = 460, Deep = 360, West = (SpacePlate.Side.Torn, 23), North = (SpacePlate.Side.Torn, 24), South = (SpacePlate.Side.Torn, 25), Corners = [new(60, 60), new(-90, 30), new(30, -110), new(0, 40)], Was = new(-4600, 2600) },
        new() { Seed = 7, Ground = 1, Length = 420, Wide = 330, Deep = 300, East = (SpacePlate.Side.Torn, 26), West = (SpacePlate.Side.Torn, 27), North = (SpacePlate.Side.Torn, 28), South = (SpacePlate.Side.Torn, 29), Corners = [new(70, 20), new(-30, 60), new(-80, -30), new(20, 0)], Was = new(700, 1800) },
    ];
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(Plates.SelectMany(s => new Func<SpaceForm>[] { s.Form, () => SpaceBuilt.Form(s.Seed, s.Ruins) }).ToArray()));
    static readonly Lazy<SpaceForm[]> Coarse = new(() => SpaceBuilt.Forms(Plates.Select(s => (Func<SpaceForm>)s.Coarse(38).Form).ToArray()));
    /// <summary>Which plate, east, north, heading, lift, roll, tip: the lower half of the place, the upper is the same turned round.</summary>
    static readonly (int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)[] Half = [(0, 2850, 900, 4, -10, 5, -3), (1, -5720, 700, -3, 0, -6, 2), (2, -5800, -1610, 9, -40, 7, -6), (3, -2890, 2060, 5, -10, 4, 3), (4, 4280, 4280, 38, -20, -9, 5), (5, -6150, 3250, -24, -30, 11, -6), (6, 4900, 2800, 62, 10, -14, 9)];
    static IEnumerable<(int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)> All => Half.Concat(Half.Select(h => h with { East = -h.East, North = -h.North, Heading = h.Heading + 180 }));

    const int Risen = 26; // blocks that rise out of the great cut
    static readonly Lazy<SpaceForm> Machine = new(() => SpaceBuilt.Form(71, k => SpaceHarvester.Build(k, true)));

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; foreach (var (w, e, n, h, lift, roll, tip) in All) { yield return SpaceBuilt.Body(f[w * 2], Ground, e, n, h, lift, roll, tip, false, w < 4 ? "large" : "medium") with { Stuff = BodyStuff.Crust }; yield return SpaceBuilt.Body(f[w * 2 + 1], Walls, e, n, h, lift, roll, tip, true, "small"); }
    }

    ImageTexture _land;
    public override void More(Node3D root, SpaceSeen seen)
    {
        var world = SpaceWorld.Under(root, seen, "Maps/harvested_world", World, Radius, SpaceWorld.Way(Sun.From + 22, 16)); var up = -World.Normalized(); var turn = new Basis(new Quaternion(Vector3.Up, up)); var as_ = new List<Basis>(); var from_ = new List<Vector4>(); var to_ = new List<Vector2>(); var more_ = new List<Vector4>(); foreach (var (goes, leans, steps) in Cuts)
        {
            float to = Mathf.DegToRad(goes), l = Mathf.DegToRad(leans); var flat = new Vector3(MathF.Sin(to), 0, -MathF.Cos(to)); Vector3 y = Vector3.Up * MathF.Cos(l) + flat * MathF.Sin(l), z = flat * MathF.Cos(l) - Vector3.Up * MathF.Sin(l), x = y.Cross(z); if (x.X * MathF.Sin(Mathf.DegToRad(Sun.From)) - x.Z * MathF.Cos(Mathf.DegToRad(Sun.From)) < 0) x = -x;
            for (int i = 0; i < steps.Length; i++) { var s = steps[i]; from_.Add(new(s.Across, Radius / 1000 - s.Deep, s.On, as_.Count)); to_.Add(new(s.Wall, 99)); more_.Add(i + 1 < steps.Length ? new(steps[i + 1].Across, i > 0 ? Radius / 1000 - steps[i - 1].Deep : 99, steps[i + 1].Wall, 0) : new(99, Radius / 1000 - steps[Math.Max(0, i - 1)].Deep, 99, 0)); } var b = seen.Sky * turn; as_.Add(new Basis(b * x, b * y, b * z));
        }
        // every steep side is one closed wall that comes forward in long steps, the nearest the widest: their ends look at the fight. One plane there ends in an arc; steps the other way round turn their backs, and the wall falls apart into dark wedges
        foreach (var (cut, to, deep, on, end) in new[] { (0, 10.3f, 10.2f, -14f, 9f), (0, 11.2f, 10.2f, -14f, 2.5f), (0, 12.8f, 7.4f, -14f, -6f), (1, 9.7f, 8.4f, -10.5f, 4f), (1, 11.6f, 8.4f, -10.5f, -4f), (2, 9.3f, 6.8f, -9f, 5f), (2, 10.8f, 6.8f, -9f, -2.5f) }) { from_.Add(new(cut == 0 ? 8 : 2, Radius / 1000 - deep, on, cut)); to_.Add(new(to, end)); more_.Add(new(99, 99, 99, 0)); }
        // one corner of the largest stair has broken off, askew: nothing the machine did
        {
            var a = as_[0]; float cx = Cuts[0].Steps[2].Across, cy = Radius / 1000 - Cuts[0].Steps[1].Deep, cz = MathF.Sqrt(Radius / 1000 * Radius / 1000 - cx * cx - cy * cy) - 1.2f, s = Mathf.DegToRad(38), tip = Mathf.DegToRad(16); Vector3 at0 = a.X * cx + a.Y * cy + a.Z * cz, side = a.X * MathF.Cos(s) + a.Z * MathF.Sin(s), on = a.Z * MathF.Cos(s) - a.X * MathF.Sin(s), x = side * MathF.Cos(tip) - a.Y * MathF.Sin(tip), y = a.Y * MathF.Cos(tip) + side * MathF.Sin(tip);
            from_.Add(new(at0.Dot(x) - 1.0f, at0.Dot(y) - 1.9f, at0.Dot(on) - 2.4f, as_.Count)); to_.Add(new(at0.Dot(x) + 5, at0.Dot(on) + 2.4f)); more_.Add(new(99, 99, 99, 0)); as_.Add(new Basis(x, y, on));
        }
        world.Put("cut_as", new Godot.Collections.Array<Basis>(as_)); world.Put("box_from", from_.ToArray()); world.Put("box_to", to_.ToArray()); world.Put("box_more", more_.ToArray()); world.Put("box_n", from_.Count); world.Put("deepest", Cuts.Max(c => c.Steps.Max(s => s.Deep))); world.Put("field", seen.Wide ? 9 * WidePlaces : 9); world.Put("land", _land ??= SpaceWorld.Drained(1536, 5, 0.42f, new Vector2(MathF.Sin(Mathf.DegToRad(Sun.From)), -MathF.Cos(Mathf.DegToRad(Sun.From)))));
        // the machine, still at work, far below: as wide as the step it leaves behind, its drums ahead
        var sits = as_[0]; var stands = new Transform3D(new Basis(sits.X, sits.Y, sits.Z), Vector3.Zero); if (stands.Basis.Determinant() < 0) stands.Basis = new Basis(-sits.X, sits.Y, sits.Z); stands.Origin = seen.Sky * World + (sits.X * Works.X + sits.Y * (Radius / 1000 - Cuts[0].Steps[0].Deep + SpaceHarvester.Feet * Works.Z / 1000) + sits.Z * Works.Y) * 1000; stands.Basis = stands.Basis.Scaled(Vector3.One * Works.Z); world.Put("machine_at", new Vector4(Works.X, Works.Y, 0.235f * Works.Z, 0.165f * Works.Z));
        var body = (Ruin with { Sun = 0.9f }).Material(); Vector3 hearth = stands * new Vector3(0, -80, -235) / SpaceLook.Unit; body.Put("hearth", new Vector4(hearth.X, hearth.Y, hearth.Z, 1500 / SpaceLook.Unit)); body.Put("hearth_along", stands.Basis * new Vector3(200, 0, 0) / SpaceLook.Unit); body.Put("hearth_ink", new Vector3(9, 0.75f, 0.24f));
        SpaceBuilt.Below(root, seen, Machine.Value, body, new Vector3(0.034f, 0.027f, 0.012f), 0.45f, 40000, 90000, stands); SpaceGlow.Lamps(root, seen, SpaceGlow.In(Machine.Value, stands), 1.5f);
        SpaceGlow.Cones(root, seen, Enumerable.Range(0, 5).Select(i => new SpaceCone(stands * new Vector3((i - 2) * 96, 16, -160), stands.Basis * new Vector3((i - 2) * 0.12f, -0.75f, -1), 2400, 440, new Vector3(0.40f, 0.34f, 0.20f))));
        root.AddChild(new SpaceShafts(seen, new Vector3(0.140f, 0.120f, 0.064f), 0.036f, 130, 1f, 1700, 0.10f, low: 0.1f));
        SpaceBuilt.Motes(root, seen, 6500, 6, new Vector3(0.27f, 0.235f, 0.15f), new Vector3(3, 26, 2), (-1300, 420), (2, 11), new Vector3(1.6f, 0.16f, 0.06f), 0.05f); // the ash falls upwards
        static ShaderMaterial Bright() { var m = Ground(); m.Put("sun_strength", 1.5f); return m; } // far below they stay darker than what stops a ship
        var f = Coarse.Value; var haze = new Vector3(0.013f, 0.0115f, 0.0085f); float P = seen.Wide ? WidePlaces : 1; var mid = seen.Sky * World / SpaceLook.Unit; var under = new Vector4(mid.X, mid.Y, mid.Z, Radius / SpaceLook.Unit);
        var low = new Node3D(); root.AddChild(low); // ground, not things: all of it is worked out in the small picture behind the battle, one pixel for every dot (SpaceBehind)
        // what it has bitten off rises out of the great cut towards the fight: blocks as large as counties below, houses near by
        var mouth = SpaceWorld.On(World, Radius, new Vector2(4.6f, -20f), -5500, 0).Origin; var above = new Vector3(1500, -2600, -4200);
        for (int k = 0; k < 4; k++) SpaceBuilt.Below(low, seen, f[3 + k], Bright(), haze, 0.35f, 3000, 60000, [.. Enumerable.Range(0, Risen).Where(i => i % 4 == k).Select(i => new Transform3D(seen.Sky, Vector3.Zero) * Lump(i))]).Put("deep_world", under);
        Transform3D Lump(int i) { float R(int c) => SpaceLook.Hash(i, c, 93) * 2 - 1; float t = (i + 0.5f + 0.45f * R(0)) / Risen; var spread = new Vector3(R(1) * 1.5f, R(2) * 0.6f, R(3)) * Mathf.Lerp(4600, 2600, t); return new Transform3D(new Basis(new Vector3(R(4), R(5), R(6)).Normalized(), 3 * R(7)).Scaled(Vector3.One * Mathf.Lerp(3.4f, 0.7f, MathF.Sqrt(t)) * (0.62f + 0.38f * R(8))), mouth.Lerp(above, t) + spread); }
        seen.Behind(low);
    }

    static readonly BodyLook Crumbs = new() { Dark = new(0.045f, 0.041f, 0.040f), Pale = new(0.16f, 0.145f, 0.135f), Dust = new(0.20f, 0.19f, 0.185f), Dusty = 0.7f, Edge = 0.35f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(90, 4), BodyStuff.Stone, StrewnLook.Strew(420, 77, r => { float a = (float)(r() * 6.2832), far = 9000 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -120 - 1500 * (float)(r() * r()), far * Mathf.Sin(a)), 6 + 60 * (float)(r() * r() * r() * r())); })) { Look = Crumbs, Drift = new Vector3(0.3f, 0, 0.4f) };
        yield return new StrewnLook(SpaceForms.Rock(91, 2.6f), BodyStuff.Stone, StrewnLook.Strew(900, 78, r => { var b = Near[(int)(r() * Near.Length)]; float along = (float)(r() - 0.5) * Plates[b.Which].Length * 1.1f, off = (Plates[b.Which].Wide / 2 + 20 + 340 * (float)(r() * r())) * (r() < 0.7 ? -1 : 1), t = Mathf.DegToRad(b.Heading); return (new Vector3(b.East + along * Mathf.Sin(t) + off * Mathf.Cos(t), 130 * (float)(r() - 0.7), -(b.North + along * Mathf.Cos(t) - off * Mathf.Sin(t))), 1.5f + 13 * (float)(r() * r() * r())); })) { Look = Crumbs };
    }
    static readonly (int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)[] Near = All.ToArray();
}
