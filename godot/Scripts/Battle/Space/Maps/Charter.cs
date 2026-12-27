using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>Over the capital of the Hand (order 96): a city without a dark side sixty kilometres below, its orbital ring standing over the roofs as an arc, four lift stations with their cables going down into the lights, and the Tabularium, the hollow
/// moon with the books of everybody's debt.</summary>
public sealed class Charter : SpaceMap
{
    public override string Id => "charter"; public override bool KeepsWorld => true;
    public override string Title => "Charter";
    public override string Words => "The moon with the books. Everybody's debt is written there.";
    public override Color ChartGas => new("#8d8672"); public override Color ChartSolid => new("#cfc6b2");

    /// <summary>The day comes up behind the edge of the world: low ivory light; from below the glow of the city.</summary>
    public override SunLook Sun { get; } = new() { From = 312, Up = 19, Colour = new(1.0f, 0.93f, 0.82f), Strength = 1.30f, Above = new(0.050f, 0.062f, 0.084f), Below = new(0.074f, 0.064f, 0.046f) };
    public override GasLook Gas => null;
    public override bool Pebbles => false;

    // kilometres in the shader, metres here
    const float Radius = 140000, High = 60000, Reach = 130; static readonly Vector3 World = new Vector3(0.13f, -1, -0.045f).Normalized() * (Radius + High); static readonly Vector2 Heart = new(-17, -34);
    const float Dust = 1; // how thick the dust lies over it
    ImageTexture _world, _frost; ImageTexture[] _sheets;
    public override void Sky(SpaceSky sky)
    {
        var (far, seen) = SpaceSky.Plain(new Vector3(0.010f, 0.014f, 0.022f), new Vector3(0.017f, 0.014f, 0.011f), 41); sky.Far = d => { var (light, dark, _) = Galaxy(d); return far(d) * (1 - dark) + light; }; sky.StarsSeen = d => { var (_, dark, body) = Galaxy(d); return (0.13f * seen(d) + 0.87f * body) * (1 - 0.95f * dark); }; sky.Stars = new StarsLook { Band = 0 }; _world ??= CharterCity.World(2048, Reach, Heart); _frost ??= CharterCity.Frost(1024); var from = SpaceWorld.Way(Sun.From, 0); _sheets ??= [.. Enumerable.Range(0, 3).Select(i => CharterDust.Sheet(i, 1024, new Vector2(from.X, from.Z)))];
    }

    static readonly Vector3 Pole = new Vector3(-0.06f, 1, 0.09f).Normalized(), Bulge = new Vector3(-0.42f, -0.66f, -0.62f).Normalized(); // the way round which the galaxy lies, and the way to its middle: from the player's side to the upper left, over the edge of the world
    static readonly Vector3 Pole2 = new Vector3(0.30f, 0.92f, -0.24f).Normalized(), Knot = new Vector3(-0.50f, -0.40f, 0.77f).Normalized(); // the other arm: behind the player and over the stations, where the sky was empty
    /// <summary>The galaxy from within, as one sees it from its capital: a band of light round three quarters of the sky, thick and warm towards its middle, thin and cold away from it, torn by dark dust. Its light, how much dust, how much of a band there is.</summary>
    static (Vector3 Light, float Dust, float Body) Galaxy(Vector3 d)
    {
        var a = Arm(d, Pole, Bulge, Warm, 9, 1); var b = Arm(d, Pole2, Knot, Rose, 4.5f, 0.85f); return (a.Light * (1 - b.Dust) + b.Light * (1 - a.Dust), Math.Max(a.Dust, b.Dust), Math.Max(a.Body, 0.8f * b.Body));
    }
    /// <summary>One arm of it: the way round which it lies, the way to its brightest place, the colour there, how quickly it thins out from there, how bright it is.</summary>
    static (Vector3 Light, float Dust, float Body) Arm(Vector3 d, Vector3 pole, Vector3 heart, Vector3 warm, float thins, float bright)
    {
        float bent = SpaceNoise.Cloud(d * 1.7f + Vector3.One * 61, 4) - 0.5f, off = d.Dot(pole) - heart.Dot(pole) + 0.10f * bent, near = MathF.Exp(-(1 - d.Dot(heart)) * thins), wide = 0.045f + 0.060f * near, body = MathF.Exp(-off * off / (wide * wide)); if (body < 0.003f) return default;
        var w = new Vector3(SpaceNoise.Cloud(d * 5 + Vector3.One * 7, 3), SpaceNoise.Cloud(d * 5 + Vector3.One * 19, 3), SpaceNoise.Cloud(d * 5 + Vector3.One * 37, 3)) - Vector3.One * 0.5f; var q = d * 14 + pole * d.Dot(pole) * 20 + w * 2.6f; // drawn out along the band
        float shred = SpaceNoise.Ridge(q + Vector3.One * 83, 6), cloud = SpaceNoise.Cloud(q * 1.7f + Vector3.One * 17, 6), lane = MathF.Exp(-MathF.Pow((off + 0.030f * w.X) / (0.013f + 0.012f * near), 2)); // the dust lies in the middle of the band, in long shreds
        float dust = Math.Clamp(lane * SpaceNoise.Step(0.36f, 0.52f, cloud) + 0.8f * body * SpaceNoise.Step(0.55f, 0.85f, shred), 0, 1), light = body * body * (0.45f + 1.5f * near) * (0.30f + 1.3f * SpaceNoise.Step(0.30f, 0.80f, cloud)) * (0.62f + 1.9f * MathF.Pow(SpaceLook.Hash((int)(d.X * 2600), (int)(d.Y * 2600), (int)(d.Z * 2600)), 6)); // the last: stars too small to be seen one by one
        return (Cold.Lerp(warm, Math.Clamp(1.3f * near * body, 0, 1)) * (0.085f * bright * light * (1 + 0.45f * near) * (1 - 0.96f * dust) * (1 - 0.35f * SpaceNoise.Step(-0.68f, -0.57f, d.Y))), dust * MathF.Sqrt(body), body);
    }
    static readonly Vector3 Cold = Ink.Of("#7f9ad6"), Warm = Ink.Of("#f3dbc0"), Rose = Ink.Of("#e3c3c6");

    static readonly BuiltLook Steel = new() { Mix = 0.9f, RustB = new(0.12f, 0.085f, 0.055f), Dust = new(0.30f, 0.28f, 0.24f), Dusty = 0.12f, Fill = 0.12f, Sun = 5.0f }; static readonly Func<ShaderMaterial> Skin = Steel.Material, Books = (Steel with { Rests = 0.2f }).Material; // the shelves must not outshine the ships in front of the gate while the clock stands
    static readonly Lazy<SpaceForm[]> Shapes = new(() => SpaceBuilt.Forms(() => SpaceBuilt.Form(3, k => CharterParts.Tabularium(k)), () => SpaceBuilt.Form(5, k => CharterParts.Station(k, 1)), () => SpaceBuilt.Form(8, CharterParts.Platform), () => SpaceBuilt.Form(11, CharterParts.RingPiece), () => SpaceBuilt.Form(12, CharterParts.RingPiece), () => SpaceBuilt.Form(13, CharterParts.RingPiece), () => SpaceBuilt.Form(21, CharterParts.Mast), () => SpaceBuilt.Form(31, k => CharterParts.Freighter(k, 1)), () => SpaceBuilt.Form(32, k => CharterParts.Freighter(k, 2)), () => SpaceBuilt.Form(41, CharterParts.RingHead), () => SpaceBuilt.Form(51, CharterParts.Dock), () => SpaceBuilt.Form(52, CharterParts.GunYard)));

    // The ground. South, in the defender's part: the moon with its forts, open to the north. West: the four stations, two and two, a street between them 2.2 km wide. The middle is empty. East: the other moons, small rocks with the
    // beacons on them, a wall with holes; who goes round behind them is seen late.
    static readonly Vector2 Moon = new(400, -5150); static readonly (float East, float North, float Turn)[] Lifts = [(-4950, 2650, 8), (-1850, 2150, 30), (-5050, -850, 20), (-1950, -1050, 3)];
    static readonly (float Way, float Far)[] Guards = [(255, 1750), (302, 1800), (58, 1800), (105, 1750), (180, 1650)];
    static readonly (int Seed, float East, float North, float Lift, float Size, Vector3 Turn, Vector3 Long, string Kind, float Mast)[] Beacons =
    [
        (1, 3350, 3650, -40, 1000, new(0, -0.42f, 0), Vector3.One, "medium", 1), (95, 3150, 1350, -60, 640, new(-0.20f, 1.90f, 0.25f), new(0.85f, 0.75f, 1.15f), "medium", 1), (2, 4050, -1650, -120, 850, new(0, 0.12f, 0), Vector3.One, "medium", 1),
        (183, 2350, 5150, -50, 330, new(0.50f, 5.2f, 0.20f), Vector3.One, "small", 0), (52, 4700, 1050, -40, 260, new(0.10f, 2.2f, 0.40f), Vector3.One, "small", 0), (183, 2350, 2050, -50, 240, new(1.10f, 0.4f, 0.30f), Vector3.One, "small", 0), (52, 5600, -3300, -60, 380, new(0.30f, 4.4f, 0.10f), Vector3.One, "small", 0),
    ];
    static readonly BodyLook Grey = new() { Dark = new(0.040f, 0.041f, 0.045f), Pale = new(0.165f, 0.160f, 0.150f), Dust = new(0.14f, 0.135f, 0.125f), Dusty = 0.30f, Edge = 1.0f, Bump = 1.1f };
    static readonly BodyLook Lamplit = Grey with { Ember = (new Vector3(0, 0.02f, -0.2f), new Vector3(0, 0.02f, 0.45f), new Vector3(9f, 6.6f, 3.6f), 0.34f) }; // the light of the hall on its walls
    static readonly BodyLook Quarried = Grey with { Ember = CharterParts.QuarryLight, Tile = 330, Bump = 1.7f, Dusty = 0.12f };
    static SpaceForm Broken(bool upper) => SpaceForms.Rock(7, 30, new(1.05f, 0.92f, 1), carve: (q, d) => CharterParts.MoonCut(q, d, upper), seen: CharterParts.MoonSeen);
    static readonly Lazy<Dictionary<int, SpaceForm>> Stones = new(() => new() { [1] = SpaceForms.Rock(61, 80, new(1.12f, 0.74f, 0.96f), carve: CharterParts.DockCut), [2] = SpaceForms.Rock(23, 80, new(0.98f, 0.62f, 1.10f), carve: CharterParts.GunCut), [95] = SpaceForms.Rock(95, 56), [183] = SpaceForms.Rock(183, 36), [52] = SpaceForms.Rock(52, 36), [7] = Broken(false), [9] = Broken(true), [8] = SpaceForms.Rock(8, 15) });
    SpaceBody[] _solid; public override IEnumerable<SpaceBody> Bodies() => _solid ??= [.. Built(), .. Beacons.Select(b => new SpaceBody(Stones.Value[b.Seed], BodyStuff.Stone, new Vector3(b.East, b.Lift, -b.North), b.Size, b.Turn) { Stretch = b.Long, Kind = b.Kind, Look = b.Seed == 1 ? Lamplit : Grey }), .. Remains()];
    /// <summary>What is left of the first moon round the library. None of it cuts the height of the ships (CharterParts.MoonCut), so it is no stone of the rules; it stands last, or every number after it would shift.</summary>
    static IEnumerable<SpaceBody> Remains()
    {
        SpaceBody Stone(int seed, Vector3 off, float size, Vector3 turn, BodyLook look) => new(Stones.Value[seed], BodyStuff.Stone, new Vector3(Moon.X, 0, -Moon.Y) + off, size, turn) { Kind = "large", Look = look, InWide = new Vector3(Moon.X * WidePlaces, 0, -Moon.Y * WidePlaces) + off * WideSizes };
        foreach (int half in new[] { 7, 9 }) yield return Stone(half, CharterParts.Leans * CharterParts.MoonAt, CharterParts.MoonSize, CharterParts.Leans.GetEuler(EulerOrder.Xyz), Quarried); yield return Stone(8, new(-1256, -350, 336), 165, new(0.35f, 0.6f, -0.25f), Grey);
    }
    static IEnumerable<SpaceBody> Built()
    {
        var f = Shapes.Value; yield return SpaceBuilt.Body(f[0], Books, Moon.X, Moon.Y, 0, 0, 0, CharterParts.Lean, false, "large"); foreach (var (e, n, t) in Lifts) yield return SpaceBuilt.Body(f[1], Skin, e, n, t, 0, 0, 0, false, "large");
        foreach (var (w, far) in Guards) { float a = Mathf.DegToRad(w); yield return SpaceBuilt.Body(f[2], Skin, Moon.X + far * MathF.Sin(a), Moon.Y + far * MathF.Cos(a), w, 0, 0, 0, false, "medium"); }
    }

    public override void More(Node3D root, SpaceSeen seen)
    {
        var day = SpaceWorld.Way(Sun.From, -28); var city = SpaceWorld.Under(root, seen, "Maps/charter_world", World, Radius, day); city.Put("world_map", _world); city.Put("frost_map", _frost); city.Put("reach", Reach); city.Put("field_half", seen.Radius / 1000);
        SpaceGlow.Lamps(root, seen, Bodies().SelectMany(b => SpaceGlow.In(b.Form, SpaceGlow.Place(b, seen))), 1.3f); float P = seen.Wide ? WidePlaces : 1; var world = seen.Sky * World; var hoop = (seen.Sky * Hoop.Up, seen.Sky * Hoop.Along, Across: seen.Sky * Hoop.Across);
        city.Put("ring_axis", hoop.Across); city.Put("ring_high", RingHigh / 1000); city.Put("ring_half", 1.5f * RingThin);
        // world and ring hang for whoever plays, the stations stand where the rules have them: each lets its rope down to the world under it (SpaceSeen.Sky)
        void Far(Node3D n) { root.AddChild(n); if (n is GeometryInstance3D g) { g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; g.IgnoreOcclusionCulling = true; g.CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f); } }
        ShaderMaterial Hull(string shader, int order) { var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader(shader), RenderPriority = order }); m.Put("middle", world / 1000); m.Put("radius", Radius / 1000); m.Put("day_from", seen.Sky * day); return m; }
        var ring = Hull("Maps/charter_ring", -84); ring.Put("grain", SpaceLook.Noise); Far(new MeshInstance3D { Mesh = Ring(world, hoop, RingThin, 1.36f, 200), MaterialOverride = ring });
        void Row(SpaceForm form, Transform3D[] at) { var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = form.Mesh, InstanceCount = at.Length }; for (int q = 0; q < at.Length; q++) mm.SetInstanceTransform(q, at[q]); Far(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Hull("Maps/charter_hull", -83) }); }
        // houses and docks where it is near enough to see them, all along it the heads of the lifts that hold it
        const float Piece = 1640 * RingThin / RingHigh, Head = 0.105f; for (int w = 0; w < 3; w++) Row(Shapes.Value[3 + w], [.. Enumerable.Range(-24, 48).Where(q => (q + 24) % 3 == w).Select(q => OnRing((q + 0.5f) * Piece, RingThin, seen.Sky))]); var heads = Enumerable.Range(-12, 25).Select(q => OnRing(q * Head, RingThin, seen.Sky)).ToArray(); Row(Shapes.Value[9], heads);
        var ropes = new List<ShaderMaterial>(); int i = 0; foreach (var (e, n, _) in Lifts) { var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("Maps/charter_cable"), RenderPriority = -77 }); m.Put("seed", 0.31f * i++); m.Put("lost", 15000f); ropes.Add(m); var top = new Vector3(e * P, -700, -n * P); Far(new MeshInstance3D { Mesh = Cable(top, world + (top - world).Normalized() * Radius), MaterialOverride = m }); }
        foreach (var h in heads) { var m = Hull("Maps/charter_cable", -85); m.Put("seed", 0.31f * i++); m.Put("hidden", 1f); ropes.Add(m); Far(new MeshInstance3D { Mesh = Cable(h.Origin, world + (h.Origin - world).Normalized() * Radius), MaterialOverride = m }); }
        // dust between the ships and all that: the two lowest layers are painted over the city itself, the other three lie over city and ring
        var dust = Hull("Maps/charter_dust", -79); dust.Put("grain", SpaceLook.Noise); dust.Put("ring_high", RingHigh / 1000); dust.Put("ring_axis", hoop.Across); dust.Put("much", Dust); city.Put("much", Dust); for (int k = 0; k < 3; k++) foreach (var m in new[] { dust, city }) m.Put(k == 0 ? "sheet_a" : k == 1 ? "sheet_b" : "sheet_c", _sheets[k]); foreach (string k in new[] { "pole", "map_x", "map_y" }) dust.Put(k, city.GetShaderParameter(k).AsVector3()); Far(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = dust });
        // and grains one flies past, over the ships, under them and far below: gold and sand
        SpaceBuilt.Motes(root, seen, 900, 9, new Vector3(0.52f, 0.41f, 0.23f), new Vector3(9, 2, -3), (-450, 380), (2.2f, 8)); SpaceBuilt.Motes(root, seen, 700, 10, new Vector3(0.36f, 0.27f, 0.16f), new Vector3(14, 2, -5), (-3600, -700), (4, 16));
        // the masts on the beacon rocks, the dock in one of them, the guns on another
        float S = seen.Wide ? WideSizes : 1; var skin = seen.Dress(Steel.Material()); MeshInstance3D Add(SpaceForm form, Transform3D at, bool shadow) { var n = new MeshInstance3D { Mesh = form.Mesh, Transform = at, MaterialOverride = skin, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }; root.AddChild(n); SpaceGlow.Lamps(n, seen, SpaceGlow.In(form), 1.5f); return n; }
foreach (var b in Solid().Where(b => b.Stuff == BodyStuff.Stone && b.Kind == "medium"))
        {
            var at = SpaceGlow.Place(b, seen); var level = new Basis(Vector3.Up, b.Turn.Y).Scaled(Vector3.One * S); if (b.Form == Stones.Value[1]) Add(Shapes.Value[10], new Transform3D(level, at.Origin), true); else if (b.Form == Stones.Value[2]) Add(Shapes.Value[11], new Transform3D(level, at.Origin), true); Add(Shapes.Value[6], new Transform3D(Basis.FromScale(Vector3.One * S), at * Top(b)), true);
        }
        // whoever is not a warship makes for the ground: in the first seconds from the docks and from the moon, later one here and there
        var run = new List<(MeshInstance3D Node, Vector3 From, Vector3 Way, Vector3 Aside, float Start, float Pace)>(); var r = SpaceLook.Rng(212); float R(float a, float b) => a + (b - a) * (float)r();
        for (int q = 0; q < 26; q++)
        {
            bool early = q < 18; var (e, n) = q % 5 == 4 ? (Moon.X, Moon.Y) : (Lifts[q % 4].East, Lifts[q % 4].North); float a = R(0, Mathf.Tau), off = q % 5 == 4 ? 1050 : 620; var from = new Vector3((e + off * MathF.Sin(a)) * P, R(-190, -120), -(n + off * MathF.Cos(a)) * P); var down = (world - from).Normalized(); var aside = new Vector3(MathF.Sin(a), 0, -MathF.Cos(a));
            run.Add((Add(Shapes.Value[7 + q % 2], Transform3D.Identity, false), from, (down + aside * R(0.35f, 0.9f) + new Vector3(R(-0.3f, 0.3f), 0, R(-0.3f, 0.3f))).Normalized(), aside, early ? R(0, 9) : R(14, 150), R(0.85f, 1.25f)));
        }
        const float Away = 170; seen.Each += s =>
        {
            foreach (var m in ropes) m.Put("now", s.Now);
            foreach (var (node, from, way, aside, start, pace) in run)
            {
                float t = Mathf.PosMod(s.Now - start, Away) * pace, far = 26 * t + 3.4f * t * t; node.Visible = far < 26000 && s.Now >= start - 3; if (!node.Visible) continue; var bend = aside.Lerp(way, Math.Min(1, t / 9)).Normalized(); var at = from + way * far + aside * (90 * (1 - MathF.Exp(-t / 4))); node.Transform = new Transform3D(Basis.LookingAt(bend, MathF.Abs(bend.Y) > 0.97f ? Vector3.Forward : Vector3.Up).Scaled(Vector3.One * S), at);
            }
        };
        IEnumerable<SpaceBody> Solid() => _solid ?? Bodies(); static Vector3 Top(SpaceBody b) { var turn = b.Place.Basis; Vector3 best = default; float high = -1e9f; foreach (var v in b.Form.V) { var p = turn * v; float h = p.Y - 0.25f * new Vector2(p.X, p.Z).Length(); if (h > high) { high = h; best = v; } } return best; }
    }

    /// <summary>The line of a cable, cut into pieces that get longer with the depth; the shader gives it its width.</summary>
    internal static ArrayMesh Cable(Vector3 top, Vector3 foot)
    {
        const int N = 40; var way = (foot - top).Normalized(); float far = top.DistanceTo(foot); var v = new Vector3[(N + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var ix = new List<int>(); for (int i = 0; i <= N; i++) { float f = MathF.Pow(i / (float)N, 2) * far; for (int s = 0; s < 2; s++) { v[i * 2 + s] = top + way * f; n[i * 2 + s] = way; uv[i * 2 + s] = new(s * 2 - 1, f); } if (i < N) ix.AddRange([i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 2, i * 2 + 1, i * 2 + 3]); } return Mesh(v, n, uv, null, ix);
    }

    // The orbital ring, fifteen kilometres over the roofs. The field does not lie in its plane: seen from the south it comes up behind the edge of the world on the left, stands over the city and goes down on the right.
    internal const float RingHigh = 155000, RingThin = 0.78f; static readonly (Vector3 Up, Vector3 Along, Vector3 Across) Hoop = Lay(12, 42);
    /// <summary>beside: degrees from over the field to the nearest point of the ring; way: where that point lies, as on a compass.</summary>
    static (Vector3, Vector3, Vector3) Lay(float beside, float way) { var up = -World.Normalized(); float h = Mathf.DegToRad(way), t = Mathf.DegToRad(beside); var there = new Vector3(MathF.Sin(h), 0, -MathF.Cos(h)); there = (there - up * there.Dot(up)).Normalized(); var near = up * MathF.Cos(t) + there * MathF.Sin(t); var across = up * MathF.Sin(t) - there * MathF.Cos(t); return (near, near.Cross(across), across); }
    static Transform3D OnRing(float w, float size, Basis sky) { var u = Hoop.Up * MathF.Cos(w) + Hoop.Along * MathF.Sin(w); return new Transform3D(sky * new Basis(Hoop.Across, u, Hoop.Across.Cross(u)).Scaled(Vector3.One * size), sky * (World + u * RingHigh)); }

    /// <summary>The ring round a world, or a piece of it: so far to both sides of its nearest point (radians), in so many pieces; thin: its size, 1 is three kilometres across.</summary>
    internal static ArrayMesh Ring(Vector3 world, (Vector3 Up, Vector3 Along, Vector3 Across) hoop, float thin, float far, int pieces)
    {
        (float X, float Y)[] cut = [(-1500, -120), (-1500, 60), (-1440, 60), (-1440, -30), (-1010, -30), (-1010, 90), (-640, 90), (-640, 190), (-300, 190), (-270, -160), (270, -160), (300, 190), (640, 190), (640, 90), (1010, 90), (1010, -30), (1440, -30), (1440, 60), (1500, 60), (1500, -120), (980, -560), (-980, -560)];
        int N = pieces; var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var ix = new List<int>();
        for (int c = 0; c < cut.Length; c++)
        {
            var a = cut[c]; var b = cut[(c + 1) % cut.Length]; var side = new Vector2(b.X - a.X, b.Y - a.Y).Normalized(); var o = new Vector2(-side.Y, side.X); bool top = c < cut.Length - 3 && MathF.Abs(o.Y) > 0.5f; int k = v.Count;
            for (int i = 0; i <= N; i++) { float w = far * (i / (float)N * 2 - 1); var u = hoop.Up * MathF.Cos(w) + hoop.Along * MathF.Sin(w); foreach (var q in new[] { a, b }) { v.Add(world + u * (RingHigh + q.Y * thin) + hoop.Across * q.X * thin); n.Add((u * o.Y + hoop.Across * o.X).Normalized()); uv.Add(new Vector2(top ? q.X : q.Y + q.X * 0.4f, w * RingHigh / thin)); uv2.Add(new Vector2(top ? 0 : 1, 0)); } if (i < N) { int p = k + i * 2; ix.AddRange([p, p + 2, p + 1, p + 1, p + 2, p + 3]); } }
        }
        return Mesh(v.ToArray(), n.ToArray(), uv.ToArray(), uv2.ToArray(), ix);
    }
    static ArrayMesh Mesh(Vector3[] v, Vector3[] n, Vector2[] uv, Vector2[] uv2, List<int> ix) { var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = v; a[(int)Godot.Mesh.ArrayType.Normal] = n; a[(int)Godot.Mesh.ArrayType.TexUV] = uv; if (uv2 != null) a[(int)Godot.Mesh.ArrayType.TexUV2] = uv2; a[(int)Godot.Mesh.ArrayType.Index] = ix.ToArray(); var m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, a); return m; }
}
