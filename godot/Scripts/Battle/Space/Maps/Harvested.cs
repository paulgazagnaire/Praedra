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
    public override SunLook Sun { get; } = new() { From = 62, Up = 20, Colour = new(1.0f, 0.90f, 0.62f), Strength = 1.25f, Above = new(0.062f, 0.060f, 0.056f), Below = new(0.085f, 0.064f, 0.030f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0044f, 0.0038f, 0.0030f), Middle = new(0.0220f, 0.0180f, 0.0090f), Bright = new(0.160f, 0.128f, 0.042f), Amount = 0.35f, Open = 0.92f, Banks = 0.75f, Shore = 0.18f, Seed = 47, Veils = 0 };

    static readonly Vector3 World = new(-5000, -62000, -3000); const float Radius = 46000; static readonly Vector2 Across = new Vector2(0.86f, -0.51f).Normalized(); // on the world's map: from one cut to the next
    /// <summary>The cuts: middle (kilometres across), half the width, from and to (kilometres along). They lie side by side, right under the battle; the last is where the machine still works.</summary>
    static readonly Vector4[] Cuts = Many();
    static Vector4[] Many() { var all = new List<Vector4>(); var r = SpaceLook.Rng(19); float R() => (float)r(); float at = -24; while (at < 13.5f && all.Count < 12) { float half = 1.25f + 0.85f * R(); at += half; all.Add(new Vector4(at, half, -34 + 12 * R() * R(), 34 - 26 * R() * R())); at += half + 0.7f + 1.1f * R(); } int last = 0; for (int i = 1; i < all.Count; i++) if (Math.Abs(all[i].X - Works.X) < Math.Abs(all[last].X - Works.X)) last = i; Works.X = all[last].X; all[last] = new Vector4(Works.X, 1.45f, Works.Y + 1.0f, 34); return all.ToArray(); }
    /// <summary>Where the machine works: across and along, kilometres.</summary>
    static Vector2 Works = new(14.5f, -10);

    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.020f, 0.016f, 0.0075f), new Vector3(0.014f, 0.009f, 0.007f), 53, 0.8f); sky.Far = far; sky.StarsSeen = seen; sky.Stars = new StarsLook { Many = 7000, Bright = 0.7f };
    }

    static readonly BuiltLook Ruin = new() { Mix = 1, RustB = new(0.10f, 0.070f, 0.045f), Dust = new(0.17f, 0.15f, 0.115f), Dusty = 0.7f, Fill = 0.1f, Sun = 4.4f, Rooms = 0.9f }; static readonly Func<ShaderMaterial> Walls = Ruin.Material, Ground = SpaceBuilt.Crust;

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
    static readonly (int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)[] Half = [(0, 70, 1010, 4, -10, 5, -3), (1, -3080, 950, -3, 0, -6, 2), (2, -3180, -1230, 9, -40, 7, -6), (3, -5650, -900, 5, -10, 4, 3), (4, 1980, 4080, 38, -20, -9, 5), (5, -4350, 2950, -24, -30, 11, -6), (6, 3000, 2750, 62, 10, -14, 9)];
    static IEnumerable<(int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)> All => Half.Concat(Half.Select(h => h with { East = -h.East, North = -h.North, Heading = h.Heading + 180 }));

    static readonly Lazy<SpaceForm> Machine = new(() => SpaceBuilt.Form(71, SpaceHarvester.Build));

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; foreach (var (w, e, n, h, lift, roll, tip) in All) { yield return SpaceBuilt.Body(f[w * 2], Ground, e, n, h, lift, roll, tip, false, w < 4 ? "large" : "medium"); yield return SpaceBuilt.Body(f[w * 2 + 1], Walls, e, n, h, lift, roll, tip, true, "small"); }
    }

    ImageTexture _land;
    public override void More(Node3D root, SpaceSeen seen)
    {
        var world = SpaceWorld.Under(root, seen, "Maps/harvested_world", World, Radius, SpaceWorld.Way(Sun.From, 24)); world.Put("across", Across); world.Put("cuts", Cuts); world.Put("cut_n", Cuts.Length); world.Put("land", _land ??= SpaceWorld.Drained(1536, 5, 0.42f, new Vector2(MathF.Sin(Mathf.DegToRad(Sun.From)), -MathF.Cos(Mathf.DegToRad(Sun.From)))));
        // the machine, still at work at the end of its cut, far below
        var way = new Vector2(-Across.Y, Across.X); var at = Across * Works.X + way * Works.Y; world.Put("machine", Works); float heading = Mathf.RadToDeg(MathF.Atan2(-way.X, way.Y)); var stands = new Transform3D(seen.Sky, Vector3.Zero) * SpaceWorld.On(World, Radius, at, 350, heading); stands.Basis = stands.Basis.Scaled(Vector3.One * 4.6f);
        SpaceBuilt.Below(root, seen, Machine.Value, Ruin.Material(), new Vector3(0.090f, 0.070f, 0.022f), 0.62f, 40000, 90000, stands); SpaceGlow.Lamps(root, seen, SpaceGlow.In(Machine.Value, stands), 0.8f);
        SpaceGlow.Cones(root, seen, Enumerable.Range(0, 5).Select(i => new SpaceCone(stands * new Vector3((i - 2) * 96, 16, -160), stands.Basis * new Vector3((i - 2) * 0.12f, -0.75f, -1), 2400, 440, new Vector3(0.40f, 0.34f, 0.20f))));
        root.AddChild(new SpaceShafts(seen, new Vector3(0.170f, 0.132f, 0.034f), 0.07f, 130, 1f, 1700, 0.10f));
        SpaceBuilt.Motes(root, seen, 6500, 6, new Vector3(0.27f, 0.235f, 0.15f), new Vector3(3, 26, 2), (-1300, 420), (2, 11), new Vector3(1.6f, 0.16f, 0.06f), 0.05f); // the ash falls upwards
        var f = Coarse.Value; var haze = new Vector3(0.050f, 0.040f, 0.017f); float P = seen.Wide ? WidePlaces : 1; var mid = seen.Sky * World / SpaceLook.Unit; var under = new Vector4(mid.X, mid.Y, mid.Z, Radius / SpaceLook.Unit);
        foreach (var (w, e, n, deep, size, h, roll) in new[] { (3, -7200f, 4600f, 2600f, 1.5f, 50f, 20f), (0, 7000f, -5600f, 2200f, 1.4f, 230f, -26f), (1, 6200f, 5200f, 3400f, 1.9f, 320f, 34f), (4, -4700f, -4800f, 1700f, 1.4f, 110f, 14f), (4, 900f, -5200f, 2400f, 1.8f, 200f, 30f), (2, 3000f, 3900f, 1900f, 1.3f, 15f, -34f), (2, -9000f, -1500f, 4200f, 2.0f, 5f, 38f) })
            SpaceBuilt.Below(root, seen, f[w], Ground(), haze, 0.5f, 500, 6500, SpaceBuilt.Under(e * P, n * P, deep, size, h, roll)).Put("deep_world", under);
    }

    static readonly BodyLook Crumbs = new() { Dark = new(0.045f, 0.041f, 0.040f), Pale = new(0.16f, 0.145f, 0.135f), Dust = new(0.20f, 0.19f, 0.185f), Dusty = 0.7f, Edge = 0.35f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        yield return new StrewnLook(SpaceForms.Rock(90, 4), BodyStuff.Stone, StrewnLook.Strew(420, 77, r => { float a = (float)(r() * 6.2832), far = 9000 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -120 - 1500 * (float)(r() * r()), far * Mathf.Sin(a)), 6 + 60 * (float)(r() * r() * r() * r())); })) { Look = Crumbs, Drift = new Vector3(0.3f, 0, 0.4f) };
        yield return new StrewnLook(SpaceForms.Rock(91, 2.6f), BodyStuff.Stone, StrewnLook.Strew(900, 78, r => { var b = Near[(int)(r() * Near.Length)]; float along = (float)(r() - 0.5) * Plates[b.Which].Length * 1.1f, off = (Plates[b.Which].Wide / 2 + 20 + 340 * (float)(r() * r())) * (r() < 0.7 ? -1 : 1), t = Mathf.DegToRad(b.Heading); return (new Vector3(b.East + along * Mathf.Sin(t) + off * Mathf.Cos(t), 130 * (float)(r() - 0.7), -(b.North + along * Mathf.Cos(t) - off * Mathf.Sin(t))), 1.5f + 13 * (float)(r() * r() * r())); })) { Look = Crumbs };
    }
    static readonly (int Which, float East, float North, float Heading, float Lift, float Roll, float Tip)[] Near = All.ToArray();
}
