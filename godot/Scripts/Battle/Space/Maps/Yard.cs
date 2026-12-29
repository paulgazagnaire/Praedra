using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static PraedraViewer.Battle.Space.SpaceYardParts;

namespace PraedraViewer.Battle.Space;

/// <summary>A shipyard of the Hand in orbit: a spine three kilometres long with two openings, four docks with one open side, stacks of containers between them; under it a world of smog. The upper half is the lower one turned round.</summary>
public sealed class Yard : SpaceMap
{
    public override string Id => "yard";
    public override string Title => "The Yard";
    public override string Words => "A dock covers you on three sides, and traps you.";
    public override Color ChartGas => new("#5a6f94"); public override Color ChartSolid => new("#cdb67c");
    public override float Quieter => 0.6f; public override float DeadSteel => 0.7f;

    /// <summary>A small white sun, low behind the yard; what one sees by are the lamps.</summary>
    public override SunLook Sun { get; } = new() { From = 318, Up = 17, Colour = new(0.92f, 0.96f, 1.0f), Strength = 1.35f, Above = new(0.040f, 0.056f, 0.088f), Below = new(0.060f, 0.052f, 0.048f) };
    public override GasLook Gas { get; } = new() { Deep = new(0.0030f, 0.0048f, 0.0095f), Middle = new(0.0085f, 0.0135f, 0.0240f), Bright = new(0.050f, 0.070f, 0.105f), Amount = 0.40f, Open = 0.84f, Banks = 0.7f, Shore = 0.18f, Seed = 33, Low = 150, Fade = 0.0022f, Veils = 0 };

    static readonly Vector3 World = new(6000, -64000, 4000); const float Radius = 47000, Reach = 42;
    ImageTexture _world, _works, _land, _high, _middle, _low;
    /// <summary>Three sheets of thin night cloud between the yard and its world, all along one wind that runs aslant for whoever looks from any of the four sides. One or two streams of each are in the picture, and wide gaps between them.</summary>
    static readonly Vector2 Wind = new(0.80f, -0.60f), From = new(-0.67f, -0.74f);
    static readonly StreamLook High = new(4200, (-15, 1.0f, 0.9f), (-3.2f, 0.7f, 0.8f), (11, 0.9f, 0.9f)) { Seed = 3, Pace = 14, Shadow = 1.1f }, Middle = new(8200, (-31, 2.0f, 1), (-11, 1.7f, 0.9f), (6, 1.3f, 0.9f), (27, 2.0f, 1)) { Seed = 5, Pace = 9 }, Low = new(12500, (-44, 3, 1), (-21, 2.4f, 0.9f), (-3, 1.7f, 0.9f), (18, 2.3f, 0.9f), (42, 3, 1)) { Seed = 8, Pace = 5, Shadow = 2.4f };
    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.010f, 0.017f, 0.034f), new Vector3(0.016f, 0.011f, 0.020f), 29); sky.Far = far; sky.StarsSeen = seen;
        if (sky.Over != null) sky.Add(new SpacePlanet { Home = true, HomeBright = 0.46f, At = World, Radius = Radius, Day = SpaceWorld.Way(Sun.From, -21), NightLost = 0.6f });
        _works ??= SpaceWorld.Works(1024, 5); _world ??= Built(1024); _high ??= SpaceStreams.Paint(High, Wind, From); _middle ??= SpaceStreams.Paint(Middle, Wind, From); _low ??= SpaceStreams.Paint(Low, Wind, From);
    }
    /// <summary>The world below: r how densely it is built, g land over sea, b smoke. Kilometres, x to the east, y to the south.</summary>
    static ImageTexture Built(int n)
    {
        var r = SpaceLook.Rng(77); float R() => (float)r(); static float Noise(Vector2 p, float z, int l) => SpaceNoise.Cloud(new Vector3(p.X, p.Y, z), l);
        float Land(Vector2 p) { var w = new Vector2(Noise(p * 0.05f, 3, 4), Noise(p * 0.05f, 9, 4)) - Vector2.One * 0.5f; return 0.5f + 5 * (Noise(p * 0.034f + w * 1.1f, 21, 6) - 0.445f); }
        var works = new List<(Vector2 At, float Wide, float Much)>(); for (int i = 0; i < 4000 && works.Count < 150; i++) { var p = new Vector2(R() * 2 - 1, R() * 2 - 1) * Reach; if (Land(p) < 0.55f) continue; float wide = works.Count < 16 ? 5 + 5 * R() : 1.4f + 3.2f * R(); bool free = true; foreach (var q in works) if (q.At.DistanceTo(p) < 0.8f * (q.Wide + wide)) { free = false; break; } if (free) works.Add((p, wide, 0.55f + 0.45f * R())); }
        var stacks = new List<(Vector2 At, float Long)>(); foreach (var w in works) for (int i = 0; i < (w.Wide > 4 ? 6 : 1); i++) stacks.Add((w.At + new Vector2(R() - 0.5f, R() - 0.5f) * w.Wide * 1.3f, 4 + 9 * R())); var wind = new Vector2(0.95f, 0.31f).Normalized(); var side = new Vector2(-wind.Y, wind.X);
        return SpaceWorld.Paint(n, (u, v) =>
        {
            var p = new Vector2(u * 2 - 1, v * 2 - 1) * Reach; float land = Math.Clamp(Land(p), 0, 1), much = 0, warp = Noise(p * 0.22f, 5, 5) - 0.5f, smoke = 0; foreach (var (at, wide, m) in works) { float d = p.DistanceTo(at) / wide; if (d > 2.4f) continue; d += 1.5f * warp; much = Math.Max(much, m * SpaceNoise.Step(1.35f, 0.25f, d)); }
            much = Math.Max(much, 0.50f * SpaceNoise.Step(0.46f, 0.58f, Noise(p * 0.09f, 31, 5))); foreach (var (at, far) in stacks) { var o = p - at; float x = o.Dot(wind); if (x < 0 || x > far) continue; float y = o.Dot(side) + 0.5f * (Noise(new Vector2(x * 0.5f, at.X), at.Y, 3) - 0.5f) * x * 0.5f, w = 0.10f + 0.11f * x; if (Math.Abs(y) > w * 2) continue; smoke = Math.Max(smoke, MathF.Exp(-y * y / (w * w)) * (1 - x / far) * Math.Min(1, x * 5)); }
            return new Color(much, land, smoke);
        });
    }

    static readonly BuiltLook Steel = new() { Mix = 0.95f, Dust = new(0.11f, 0.10f, 0.09f), Dusty = 0.25f, Fill = 0.12f, Sun = 5.2f, Dies = 0 }, Far = Steel with { Dies = 1 }; /* what stops nothing goes dull and dark once the ships have their names; what one hides behind keeps paint and lamps */ static readonly System.Func<ShaderMaterial> Skin = Steel.Material;

    static SpaceHulk OnTheSlip(int seed, float length, float wide) => new()
    {
        Seed = seed, Building = true, Shape = [new(0, wide * 0.3f, 30), new(length * 0.2f, wide * 0.8f, 72), new(length * 0.55f, wide, 86), new(length * 0.56f, wide * 0.86f, 80), new(length * 0.86f, wide * 0.95f, 92), new(length, wide * 0.9f, 84)],
        Sound = 0.45f, Bare = [(-200, length * 0.36f, 0.05f), (length * 0.70f, length + 200, 1f)], Guns = 2, Skin = Light with { Rust = 0.05f, Colour = Light.Colour * 0.8f }, Second = SpaceYardParts.Steel, Bone = Red with { Rust = 0.1f },
    };

    static readonly System.Action<SpaceKit>[] Plans =
    [
        k => Dock(k),
        k => { Dock(k, 700, 1600, -190, 130, false); },
        k => OnTheSlip(4, 1180, 118).Build(k),
        k => Spine(k, -475, 475),
        k => { Spine(k, -170, 170, 270); k.Wedge(new Vector3(0, 110, 0), new Vector3(150, 90, 130), new(0.8f, 0.8f), Light); k.Wedge(new Vector3(0, 200, 0), new Vector3(210, 34, 170), new(0.95f, 0.95f), Dark); for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 24; k.Block(new Vector3(105.5f * Mathf.Cos(a) * 1.0f, 216, 85.5f * Mathf.Sin(a)), new Vector3(9, 8, 9), new SpaceKit.Paint(new Color(1f, 0.9f, 0.68f), 0, 0, 0.35f, 0)); } Mast(k, 234, 420); k.Lamp(new Vector3(0, 432, 0), Vector3.Up, 10, new Color(1, 0.1f, 0.05f), 1); },
        k => Terminal(k),
        k => Stack(k, 6, 5, 7, 0.7f),
        k => Tanks(k, 5, 2, 52),
        k => Gantry(k),
        k => Gantry(k, 700, 130, -0.25f, false),
        k => Arm(k, 360),
        k => Mast(k, -120, 210),
    ];
    static readonly System.Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms([.. Plans.Select((p, i) => (System.Func<SpaceForm>)(() => SpaceBuilt.Form(i + 1, p)))]));
    /// <summary>The same for the lower levels, kilometres under the ships and four fifths haze: without the parts nobody can see from there.</summary>
    static readonly System.Lazy<SpaceForm[]> Distant = new(() => SpaceBuilt.Forms([.. Plans.Select((p, i) => (System.Func<SpaceForm>)(() => Lower.Any(l => l.Item1 == i) ? SpaceBuilt.Form(i + 1, k => { k.Pieces = 900; p(k); }, 9) : null))]));

    /// <summary>The docks: which shape, east, north, heading of the mouth.</summary>
    static readonly (int Which, float East, float North, float Heading)[] Docks = [(0, -1040, 1005, 0), (0, 1040, -1005, 180), (1, 4300, 950, 196), (1, -4300, -950, 16)];

    public override IEnumerable<SpaceBody> Bodies()
    {
        var f = Shapes.Value; SpaceBody Put(int which, float east, float north, float heading, float lift = 0, string kind = "medium") => SpaceBuilt.Body(f[which], Skin, east, north, heading, lift, 0, 0, true, kind);
        foreach (var (w, e, n, h) in Docks) yield return Put(w, e, n, h, 0, "large");
        yield return Put(3, -1025, 0, 0, 0, "large"); yield return Put(3, 1025, 0, 180, 0, "large"); yield return Put(4, 0, 0, 0);
        foreach (int s in new[] { 1, -1 })
        {
            float turn = s > 0 ? 0 : 180; Vector2 At(float x, float y, float a, float dx, float dy) { float r = Mathf.DegToRad(a); return new(x + dx * Mathf.Cos(r) + dy * Mathf.Sin(r), y - dx * Mathf.Sin(r) + dy * Mathf.Cos(r)); }
            var slip = At(4300, 950, 196, 0, -130); yield return SpaceBuilt.Body(f[2], Skin, s * slip.X, s * slip.Y, 196 + turn, -20, 0, 0, true, "large");
            yield return Put(5, s * -4050, s * 3550, 124 + turn, -20, "large"); yield return Put(6, s * -5750, s * 900, 100 + turn, 6); yield return Put(6, s * 1500, s * 3050, 70 + turn); yield return Put(7, s * 1950, s * 3330, 70 + turn, -14); yield return Put(6, s * 5650, s * 2700, 130 + turn, 10);
        }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        if (seen.Over == null) { var world = SpaceWorld.Under(root, seen, "Maps/yard_world", World, Radius, SpaceWorld.Way(Sun.From, -21)); world.Put("world_map", _world); world.Put("works_map", _works); world.Put("reach", Reach); world.Put("land_map", _land ??= SpaceWorld.Drained(1536, 9, 0.44f, new Vector2(MathF.Sin(Mathf.DegToRad(Sun.From)), -MathF.Cos(Mathf.DegToRad(Sun.From))))); }
        SpaceStreams.Under(root, seen, Wind, From, (High, _high), (Middle, _middle), (Low, _low));
        SpaceGlow.Lamps(root, seen, AsBuilt.Bodies.SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.6f, 1); SpaceGlow.Cones(root, seen, Floods(seen), 0.6f); // the docks keep their lamps; the floodlight in the air before the ships gives up half of its light
        var f = Shapes.Value; var skin = seen.Dress(Steel.Material()); float P = seen.Wide ? WidePlaces : 1; var runs = new List<(Node3D Node, Transform3D At, float From, float To, float Pace)>(); var arms = new List<(Node3D Node, float Pace, float From)>();
        MeshInstance3D Add(SpaceForm form, Transform3D at, bool shades = true, float keeps = 1) { var n = new MeshInstance3D { Mesh = form.Mesh, Transform = at, MaterialOverride = skin, CastShadow = shades ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; root.AddChild(n); SpaceGlow.Lamps(n, seen, SpaceGlow.In(form), 1, keeps); return n; }
        int i = 0; foreach (var at in Stands(seen))
        {
            for (int g = 0; g < 2; g++) runs.Add((Add(f[8 + g], at), at, g == 0 ? -560 : 120, g == 0 ? 0 : 600, 0.021f + 0.006f * ((i * 3 + g) % 4)));
            foreach (int s in new[] { -1, 1 }) { var foot = at * new Transform3D(Basis.Identity, new Vector3(s * 520, 0, s * 300)); Add(f[11], foot); arms.Add((Add(f[10], foot * new Transform3D(Basis.Identity, new Vector3(0, 214, 0))), 0.035f + 0.012f * i, i * 1.7f + s)); } i++;
        }
        // the lower levels of the yard, and the cable down to the ground
        var haze = new Vector3(0.0050f, 0.0085f, 0.0165f); foreach (var (w, e, n, deep, size, h) in Lower) SpaceBuilt.Deeper(root, seen, Distant.Value[w], Far.Material(), haze, 0.80f, 1500, 9000, SpaceBuilt.Under(e * P, n * P, deep, size, h, 0));
        var down = new Transform3D(seen.Sky, Vector3.Zero); SpaceBuilt.Below(root, seen, Rope.Value[0], Far.Material(), haze, 0.1f, 300, 14000, down); SpaceBuilt.Deeper(root, seen, Rope.Value[1], Far.Material(), haze, 0.1f, 300, 14000, down); // it goes where the planet is; from two and a half kilometres on it is ground, and the clouds lie before it
        for (int half = 0; half < 2; half++) { var at = new Transform3D((seen.Sky * new Basis(Vector3.Up, half * Mathf.Pi)).Scaled(Vector3.One * Tiny), Vector3.Zero); SpaceBuilt.Ground(root, seen, Streets.Value[half], Far.Material(), new Vector3(0.0050f, 0.0085f, 0.0165f), half == 0 ? 0.30f : 0.74f, 8000, 70000, default, Tiny, at); SpaceGlow.Lamps(root, seen, SpaceGlow.In(Streets.Value[half], at), 0.7f); }
        SpaceBuilt.Motes(root, seen, 1500, 7, new Vector3(0.34f, 0.28f, 0.18f), new Vector3(5, 3, -3), (-600, 200), (1.5f, 5));
        // tugs on their rounds, under the ships
        var tugs = new List<(Node3D Node, Vector2 A, Vector2 B, float Deep, float Pace, float From)>(); var r = SpaceLook.Rng(88); Vector2 Any() { float a = (float)(r() * 6.2832), far = 900 + 5200 * Mathf.Sqrt((float)r()); return new Vector2(far * Mathf.Cos(a), far * Mathf.Sin(a)) * P; }
        var small = seen.Dress((Far with { Sun = 2.6f }).Material()); /* as bright as the ships they were taken for small craft */ MeshInstance3D Boat() { var n = Add(Tug.Value, Transform3D.Identity, false, 0); n.MaterialOverride = small; return n; }
        for (int t = 0; t < 36; t++) tugs.Add((Boat(), Any(), Any(), 125 + 420 * (float)r(), 26 + 30 * (float)r(), (float)r()));
        var still = arms.ConvertAll(a => a.Node.Transform);
        seen.Each += s =>
        {
            foreach (var (node, a, b, deep, pace, from) in tugs) { float long2 = a.DistanceTo(b), t = Mathf.PosMod(s.Now * pace / long2 + from * 2, 2); bool back = t > 1; if (back) t = 2 - t; var p = a.Lerp(b, t); var way = (b - a) / long2 * (back ? -1 : 1); node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(-way.X, -way.Y)), new Vector3(p.X, -deep, p.Y)); }
            foreach (var (node, at, from, to, pace) in runs) { float t = 0.5f - 0.5f * Mathf.Cos(s.Now * pace + from); node.Transform = at * new Transform3D(Basis.Identity, new Vector3(0, 0, Mathf.Lerp(from, to, t))); }
            for (int q = 0; q < arms.Count; q++) arms[q].Node.Transform = still[q] * new Transform3D(new Basis(Vector3.Up, arms[q].From + 0.9f * Mathf.Sin(s.Now * arms[q].Pace)), Vector3.Zero);
        };
    }

    /// <summary>Where the docks stand in this field, for all that hangs on them: they are the first of the bodies.</summary>
    IEnumerable<Transform3D> Stands(SpaceSeen seen) => AsBuilt.Bodies.Take(Docks.Length).Select(b => SpaceGlow.Place(b, seen));
    /// <summary>The cones of light over the docks: from the towers beside the mouth and from the closed end.</summary>
    IEnumerable<SpaceCone> Floods(SpaceSeen seen)
    {
        float S = seen.Wide ? WideSizes : 1; var white = new Vector3(0.42f, 0.46f, 0.50f); foreach (var at in Stands(seen))
        {
            foreach (int s in new[] { -1, 1 }) { yield return new(at * new Vector3(s * 370, 300, -860), at.Basis * new Vector3(-s * 0.62f, -0.75f, 0.62f), 760 * S, 150 * S, white); yield return new(at * new Vector3(s * 290, 122, 750), at.Basis * new Vector3(-s * 0.35f, -0.62f, -1), 700 * S, 130 * S, white * 0.8f); for (int i = 0; i < 3; i++) yield return new(at * new Vector3(s * 344, 120, -480 + i * 420), at.Basis * new Vector3(-s * 0.55f, -1, 0.12f * (i - 1)), 400 * S, 105 * S, white * 0.8f); }
        }
    }

    /// <summary>Which shape, east, north, how deep, how large, heading.</summary>
    static readonly (int, float, float, float, float, float)[] Lower =
    [
        (0, -4700, 4100, 2850, 1.1f, 62), (1, 5600, -2600, 3450, 1.2f, 330), (3, 2500, 5200, 2550, 1.5f, 40), (3, 3300, 5900, 2550, 1.5f, 40), (5, 700, -4900, 2700, 1.1f, 15), (6, 1300, -5200, 2250, 1.4f, 15), (5, -6800, -3600, 3150, 1.6f, 75), (0, -2300, -6100, 4950, 1.3f, 200), (1, 1900, 6900, 5550, 1.3f, 110),
        (7, -3900, -3400, 2550, 1.8f, 130), (3, -7600, 1400, 4350, 1.8f, 95), (4, -7600, 300, 4350, 1.8f, 95), (6, 7300, 1200, 3750, 2f, 20), (5, 7900, 700, 3750, 2f, 20), (0, 7600, 5200, 6450, 1.5f, 250),
    ];
    /// <summary>The rest of the yard, far away over the planet's edge: one long street of slips that bends with the world and goes down behind it, with an Edict, a Mandate or a freighter on nearly every one, from ships all but done at this end to bare keels at the
    /// other. A thing of this size is drawn as ground is. The way: where it begins, where it is drawn to, where it ends, each in degrees to the right and down and in km as the whole field is seen from the near side. light: how pale it is, for the sun is behind one of them.</summary>
    static readonly System.Lazy<SpaceForm[]> Streets = new(() => SpaceBuilt.Forms(() => Street(23, 2.1f, (-46, 50, 60), (4, 32, 108), (30, 47, 185)), () => Street(24, 0.75f, (-44, 45, 92), (0, 32, 130), (30, 44, 200))));
    const float Tiny = 30; // built so much smaller: a long face is cut into pieces of 75 m
    static SpaceForm Street(int seed, float light, params (float Right, float Down, float Km)[] by) => SpaceBuilt.Form(seed, k =>
    {
        Vector3 At((float Right, float Down, float Km) q) { float a = Mathf.DegToRad(q.Right), b = Mathf.DegToRad(q.Down); return (new Vector3(0, 22, 18.4f) + q.Km * new Vector3(Mathf.Sin(a) * Mathf.Cos(b), -Mathf.Sin(b), -Mathf.Cos(a) * Mathf.Cos(b))) * 1000 / Tiny; }
        Vector3 from = At(by[0]), over = At(by[1]), to = At(by[2]); Vector3 Way(float t) => from.Lerp(over, t).Lerp(over.Lerp(to, t), t); const float Pitch = 3300 / Tiny; var tilt = new Vector3(0, 0.9f, 0.43f);
        var stops = new List<Vector3> { from }; for (float t = 0; t < 1; t += 0.0005f) if (Way(t).DistanceTo(stops[^1]) >= Pitch) stops.Add(Way(t)); int many = stops.Count - 1; // one stop for every pair of slips
        SpaceKit.Paint lamp = new(new Color(1f, 0.80f, 0.52f), 0, 0, 0.22f, 0), red = new(new Color(1f, 0.10f, 0.05f), 0, 0, 0.3f, 0), jet = new(new Color(0.75f, 0.88f, 1f), 0, 0, 0.9f, 0), plate = new(0.46f * light, 0.465f * light, 0.46f * light, 0), grey = new(0.27f * light, 0.28f * light, 0.29f * light, 0), crane = new(0.17f * light, 0.125f * light, 0.03f * light, 0), steel = SpaceYardParts.Steel with { Colour = SpaceYardParts.Steel.Colour * light * 0.75f, Rust = 0 }, floor = SpaceYardParts.Dark with { Rust = 0 }, rib = new(0.24f * light, 0.05f * light, 0.03f * light, 0), primer = new(0.34f * light, 0.125f * light, 0.075f * light, 0), band = new(0.50f * light, 0.045f * light, 0.030f * light, 0), box = new(0.42f * light, 0.30f * light, 0.15f * light, 0), glass = new(new Color(1f, 0.86f, 0.62f), 0, 0, 0.13f, 0);
        for (int i = 0; i < many; i++)
        {
            var way = (stops[i + 1] - stops[i]).Normalized(); var side = way.Cross(tilt).Normalized(); var up = side.Cross(way); var mid = (stops[i] + stops[i + 1]) / 2; bool near = i < many * 0.45f, busy = SpaceNoise.Cloud(new Vector3(i * 0.31f, seed, 0), 2) > 0.54f;
            k.Beam(stops[i], stops[i + 1], 420 / Tiny, 300 / Tiny, up, steel); foreach (int s in new[] { -1, 1 }) for (int q = 0; q < 3; q++) k.Block(stops[i].Lerp(stops[i + 1], q / 3f) + (side * (s * 230) + up * 165) / Tiny, way, up, side, new Vector3(34, 15, 15) / Tiny, lamp);
            foreach (int s in new[] { -1, 1 })
            {
                var x = side * s; void Part(float out0, float out1, float off, float wide, float high, float thick, SpaceKit.Paint p) => k.Block(mid + (x * ((out0 + out1) / 2) + way * off + up * high) / Tiny, x, up, way, new Vector3((out1 - out0) / 2, thick / 2, wide / 2) / Tiny, p, 8); // nobody sees it from below
                bool leaves = i == 9 && s < 0; if (!leaves && k.Chance(0.10f)) continue; // a gap in the row
                bool empty = !leaves && k.Chance(0.12f); float done = leaves ? 1 : Math.Clamp(1.12f - 1.25f * i / many + k.R(-0.16f, 0.16f), 0.10f, 1), off = leaves ? 3100 : 0;
                for (int q = 0; q < (near ? 8 : 4); q++) Part(420 + q * (near ? 500 : 1000), 520 + q * (near ? 500 : 1000), 0, 1720, -430, 70, floor); foreach (int e in new[] { -1, 1 }) { Part(200, 4100, e * 900, 120, -400, 170, steel); for (int q = near ? 0 : 1; q < 4; q += near ? 1 : 2) Part(900 + q * 1000, 936 + q * 1000, e * 900, 36, -300, 36, lamp); } // the slip: an open frame, so that one sees the ship in it and not a plate, and two rails with lamps
                for (int g = 0; g < 2; g++) { float o = 1250 + g * 1750 + k.R(-300, 300); foreach (int e in new[] { -1, 1 }) { if (near) Part(o - 32, o + 32, e * 900, 64, 40, 900, crane); if (near || e > 0) Part(o + e * 62 - 14, o + e * 62 + 14, 0, 1860, 500, 44, crane); } float crab = k.R(-600, 600); Part(o - 80, o + 80, crab, 130, 440, 70, steel); if (k.Chance(0.4f)) Part(o - 18, o + 18, crab, 36, 545, 36, red); } // cranes across it
                if (empty) continue;
                // the hull grows from the street outwards: engines and tower first, then plate, then bare ribs, then only the keel
                float end = off + 560 + 3150 * done, start = off + 560, skin = start + (end - start) * Mathf.Lerp(0.45f, 1, done); int kind = leaves ? 0 : k.Chance(0.42f) ? 0 : k.Chance(0.55f) ? 1 : 2; var coat = done < 0.55f && k.Chance(0.6f) ? primer : k.Chance(0.35f) ? grey : plate;
                Part(start, end, 0, 150, -250, 160, rib); Part(start, skin, 0, kind == 2 ? 260 : 560, -120, 260, steel);
                for (float o = start; o < skin - 60; o += 800)
                {
                    float to2 = Math.Min(o + 755, skin), out_ = o - off; bool window = near && coat != primer;
                    if (kind == 0 && out_ > 2100) foreach (int e in new[] { -1, 1 }) { Part(o, to2, e * 290, out_ > 2900 ? 210 : 270, 60, 230, coat); if (window) Part(o + 80, to2 - 60, e * 290, 26, 180, 14, glass); } // an Edict: a broad stern and a fork
                    else if (kind == 2) { Part(o, to2, 0, 210, 60, 150, steel); for (int c = 0; c < 3; c++) foreach (int e in new[] { -1, 1 }) if (k.Chance(0.8f)) Part(o + 20 + c * 250, Math.Min(o + 240 + c * 250, to2), e * 290, 330, 70 + k.R(-30, 60), 230, k.Chance(0.45f) ? box : k.Chance(0.4f) ? primer : grey); } // a freighter: a spine and its boxes
                    else { float wide = kind == 0 ? 900 : out_ > 2900 ? 560 : 760; Part(o, to2, 0, wide, 70, 170, coat); foreach (int e in new[] { -1, 1 }) Part(o + 60, to2, e * wide * 0.32f, 110, 185, 70, coat); if (window) Part(o + 80, to2 - 60, wide * 0.18f, 24, 165, 14, glass); if (kind == 1 && out_ is > 1300 and < 2100 && done > 0.8f) Part(o + 220, o + 400, 0, wide + 24, 78, 182, band); } // a Mandate: straight, with its red band
                }
                if (done > 0.25f) { Part(start + 80, start + 680, 0, 420, 240, 170, coat); Part(start + 140, start + 340, 0, 240, 390, 150, coat); }
                for (float o = skin + 70; o < end; o += near ? 170 : 340) { Part(o - 16, o + 16, 0, 860, -140, 40, rib); foreach (int e in new[] { -1, 1 }) Part(o - 16, o + 16, e * 430, 40, 0, 300, rib); }
                if (leaves) for (int q = -1; q < 2; q++) Part(start - 260, start, q * 250, 110, -40, 110, jet); // the one that is done leaves
                else if (busy && done < 0.95f && k.Chance(0.55f)) k.Weld(mid + (x * (skin + k.R(-60, 160)) + way * k.R(-420, 420) + up * 190) / Tiny, 140 / Tiny); // where they weld
            }
        }
    });
    /// <summary>The cable from the middle of the yard down to the planet, with its cars.</summary>
    static readonly System.Lazy<SpaceForm[]> Rope = new(() => SpaceBuilt.Forms(() => Cable(0, 4), () => Cable(4, 24)));
    static SpaceForm Cable(int from, int to) => SpaceBuilt.Form(21, k =>
    {
        var way = new Vector3(0.10f, -1, -0.22f).Normalized(); foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) for (int i = from; i < to; i++) k.Pipe(new Vector3(s * 34, -100, e * 34) + way * (i * 620), new Vector3(s * 34, -100, e * 34) + way * ((i + 1) * 620), 5, Light, 6, -1, false);
        for (int i = 1; i < 70; i++) { if (i * 210 < from * 620 || i * 210 >= to * 620) continue; var at = new Vector3(0, -100, 0) + way * (i * 210); if (i % 3 == 0) k.Block(at, new Vector3(96, 9, 96), Dark); if (i % 7 == 2) { k.Block(at, new Vector3(58, 110, 58), i % 2 == 0 ? Yellow : Bone); k.Lamp(at + new Vector3(0, 60, 34), Vector3.Up, 16, new Color(1, 0.93f, 0.8f), 1); } k.Lamp(at + new Vector3(38, 6, 38), Vector3.Up, 10, i % 3 == 0 ? new Color(1, 0.1f, 0.05f) : new Color(1, 0.93f, 0.8f), 1); }
    });
    static readonly System.Lazy<SpaceForm> Tug = new(() => SpaceBuilt.Form(22, k => { k.Block(new Vector3(0, 0, 4), new Vector3(16, 12, 26), Yellow); k.Wedge(new Vector3(0, 6, -4), new Vector3(12, 8, 12), new(0.8f, 0.7f), Light); k.Container(new Vector3(0, -20, 6), Vector3.Back, Vector3.Up, new Vector3(27, 27, 82), Bone); k.Lamp(new Vector3(0, 16, -6), Vector3.Up, 9, new Color(1, 0.95f, 0.85f), 1); k.Lamp(new Vector3(0, 4, 20), Vector3.Back, 8, new Color(1, 0.2f, 0.1f), 1); }));

    static readonly BodyLook Bits = new() { Dark = new(0.040f, 0.038f, 0.036f), Pale = new(0.24f, 0.21f, 0.17f), Dust = new(0.14f, 0.12f, 0.10f), Dusty = 0.2f, Edge = 0.9f, Bump = 0.5f, Shine = 0.5f };
    public override IEnumerable<StrewnLook> Strewn()
    {
        for (int i = 0; i < 4; i++) yield return new StrewnLook(SpaceBuilt.Scrap(i, 40 + i), BodyStuff.Metal, StrewnLook.Strew(i == 2 ? 150 : 90, 900 + i, r => { float a = (float)(r() * 6.2832), far = 8500 * Mathf.Sqrt((float)r()); return (new Vector3(far * Mathf.Cos(a), -130 - 700 * (float)(r() * r()), far * Mathf.Sin(a)), (8 + 30 * (float)(r() * r() * r())) / 100); })) { Look = Bits, Drift = new Vector3(-0.4f, 0, 0.5f) };
    }
}
