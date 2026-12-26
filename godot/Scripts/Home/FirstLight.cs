using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>First light: Charter, one city from pole to pole, with the dawn along its edge and its ring round its middle. It turns slowly; in the middle of the window stands a Mandate at full burn with a Writ on either side; the game's name stands a little behind the globe's edge (Paul 2026-12-25:
/// "draw Charter, and make the Mandate fly full burner but not move forward. Make sure the planet behind slowly rotates."; "Center the ship in the frame. Move the planet a little bit higher and display the game title just a teeny tiny bit behind the planet."; "Make the planet rotate in the same direction as the ship"; "The angle is good, now invert the planet rotation"). The ships are those of the battles; Charter, its ring and its lifts are built as under the battle over it.
/// Only ships whose models Paul approved by name belong here.</summary>
public partial class FirstLight : DotPicture
{
    // the globe: how much of the sky it fills (from its middle to its edge), how far over the picture's middle its edge stands, how far to the right of it and how high the sun waits; how it lies: its ring runs so far beside the
    // point under the window, in that direction (0 is away from us, right is more), so that ground and ring go by along the Mandate's line, back under it as if it flew on, and the ring stays clear of the name; how far it turns in a second: once round in fifteen minutes; and where it begins: two old seas come by. All in degrees.
    const float Fills = 46, Edge = 12.4f, SunRight = 20, SunHigh = 8.1f, Beside = -3.4f, Way = -156.8f, Turns = -0.4f, Starts = 40;
    const float NameFoot = 0.27f; // where the name's feet stand, as a share of the window's height: a touch lower than the edge of the globe comes up, so that the globe hides a little of them
    const float Sees = 50, Tilt = 5; // how far the camera sees up and down, and how it is tilted (degrees)
    static readonly Vector3 Middle = new Vector3(0, -MathF.Sin(Mathf.DegToRad(Fills - Edge)), -MathF.Cos(Mathf.DegToRad(Fills - Edge))) * (CharterGlobe.Radius / MathF.Sin(Mathf.DegToRad(Fills))); // of the globe, in kilometres from the eye
    static readonly Vector3 SunAt = new(MathF.Sin(Mathf.DegToRad(SunRight)) * MathF.Cos(Mathf.DegToRad(SunHigh)), MathF.Sin(Mathf.DegToRad(SunHigh)), -MathF.Cos(Mathf.DegToRad(SunRight)) * MathF.Cos(Mathf.DegToRad(SunHigh)));
    const float Dawn = 100; // while the picture is made, the dawn runs along the edge to its place; it sets out so many degrees before it, left of the window
    // the ring: its size (1: three kilometres across), how high over the middle of the world (kilometres), and how many lifts go up to it
    const float RingThin = 1.2f, RingHigh = 150; const int Lifts = 24;
    static readonly Vector3 KeyWay = new Vector3(0.85f, 0.42f, 0.12f).Normalized(), KeyLight = Light("fff2e0") * 1.7f; // what lights the ships: the sun over the picture's right shoulder

    /// <summary>One of the ships: where it stands (metres from the camera), where it looks (degrees: heading, pitch), how far it bobs up and down, how slowly, and whether its engines burn as hard as they can.</summary>
    sealed record Place(string Class, Vector3 At, Vector2 Look, float Bobs, float Slow, bool Full);
    static readonly Place[] Places = [new("Mandate", new(-92, 34, -950), new(-132, -8), 0, 31, true), new("Writ", new(-2170, -173, -3600), new(-124, -4), 12, 47, false), new("Writ", new(2330, 777, -3600), new(-124, -4), 12, 39, false)];

    sealed record Ship(Place Place, SpaceShips.Kind Kind, Node3D Node, ShaderMaterial[] Burners);
    readonly List<Ship> _ships = new(); ShaderMaterial _sky, _lifts; SpaceFx _fx; ImageTexture _name; Node3D _globe; Basis _lies;
    static (ImageTexture Avenues, ImageTexture Ground)? _charter; static ArrayMesh _ring, _rope; static SpaceForm _head; // kept: the way back to the home screen is short

    static Vector3 Light(string hex) { var c = new Color(hex).SrgbToLinear(); return new(c.R, c.G, c.B); }

    protected override void Shaders()
    {
        foreach (string s in new[] { "space_hull", "space_lit", "space_fx" }) SpaceLook.Shader(s); SpaceLook.Shader("space_hull", "NO_SHADE"); foreach (string s in new[] { "Maps/charter_ring", "Maps/charter_hull" }) SpaceLook.Shader(s, "NO_DOTS");
    }

    volatile bool _noise, _hulls, _rings; // what is made beside the window, as far as something can be drawn with it before the rest is there
    protected override void Prepare()
    {
        const float A = 25 * MathF.PI / 180; // the oldest district lies so far north of the ring
        Parallel.Invoke(Part(0.02f, () => { _ = SpaceLook.Noise; _noise = true; }), Part(0.12f, () => { foreach (var p in Places) SpaceShips.Get(p.Class); _hulls = true; }), Part(0.16f, () => _ = SpaceLook.GasMap), () => _charter ??= CharterGlobe.Grow(new Vector3(MathF.Cos(A), MathF.Sin(A), 0), share => Made(share * 0.8f)),
            Part(0.10f, () => { _ring ??= Charter.Ring(Vector3.Zero, (Vector3.Right, Vector3.Back, Vector3.Up), RingThin, Mathf.Pi, 720); _rope ??= Charter.Cable(new Vector3(Charter.RingHigh, 0, 0), new Vector3(CharterGlobe.Radius * 1000, 0, 0)); _head ??= SpaceBuilt.Form(41, CharterParts.RingHead); _rings = true; }));
    }

    protected override IEnumerable<bool> Build()
    {
        World.AddChild(Air(0.5f)); World.AddChild(new Camera3D { Near = 20, Far = 60000, Fov = Sees, Current = true, Basis = Basis.FromEuler(new Vector3(0, 0, Mathf.DegToRad(Tilt))) });
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/first_light.gdshader"), RenderPriority = -100 }; // before the lifts, which leave no depth
        _sky.Put("belt", Mathf.DegToRad(CharterGlobe.Belt)); _sky.Put("radius", CharterGlobe.Radius); _sky.Put("middle", Middle); _sky.Put("sun_at", SunAt);
        World.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _sky, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(Vector3.One * -1e6f, Vector3.One * 2e6f) });
        Early(); Paper.Put("shade", 0.85f); Paper.Put("shade_corner", 0.9f); Shade(false); yield return Shown();
        // the sun, and two soft lamps that keep the dark side of the hulls readable: blue from the left, violet from below
        World.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-KeyWay, Vector3.Up), ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 8000, ShadowBias = 0.06f, ShadowNormalBias = 0.8f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
        World.AddChild(new OmniLight3D { Position = new(-900, 200, -300), LightColor = new Color("5a7cc8"), LightEnergy = 4, OmniRange = 3500, OmniAttenuation = 0 }); World.AddChild(new OmniLight3D { Position = new(200, -900, -700), LightColor = new Color("8a86c8"), LightEnergy = 2, OmniRange = 3500, OmniAttenuation = 0 });
        while (!_noise) yield return false;
        World.AddChild(_fx = new SpaceFx(new SunLook())); Sail(); yield return Shown();
        while (!_hulls) yield return false;
        foreach (var p in Places)
        {
            var k = SpaceShips.Get(p.Class); var hull = (ShaderMaterial)k.Hull.Duplicate(); hull.Shader = SpaceLook.Shader("space_hull", "NO_SHADE"); var lit = (ShaderMaterial)k.Lit.Duplicate(); var node = SpaceShips.Spawn(k, hull, lit); World.AddChild(node);
            hull.Put("sun_dir", KeyWay); hull.Put("sun_colour", KeyLight); hull.Put("sky_light", new Vector3(0.05f, 0.075f, 0.12f) * 2.1f); hull.Put("gas_light", Light("3c4a66") * 1.05f); hull.Put("fog_far", 0f); hull.Put("engines_on", p.Full ? 2.2f : 1f); lit.Put("power", 9f);
            _ships.Add(new Ship(p, k, node, p.Full ? [.. k.Engines.Select((_, i) => Burner(0.13f * i + 0.31f))] : null)); Sail(); yield return Shown();
        }
        while (!_rings) yield return false;
        foreach (bool piece in BuildRing(Middle)) yield return Shown();
        while (!Ready) yield return false;
        _sky.Put("avenue_map", _charter.Value.Avenues); _sky.Put("ground_map", _charter.Value.Ground); _sky.Put("gas_map", SpaceLook.GasMap);
    }
    /// <summary>One more piece stands in the picture.</summary>
    bool Shown() { Made(0.025f); return true; }

    /// <summary>The ring, the stations on it and the lifts that go up to them: one piece with the globe, so that they turn with it.</summary>
    IEnumerable<bool> BuildRing(Vector3 middle)
    {
        var up = -middle.Normalized(); float way = Mathf.DegToRad(Way), beside = Mathf.DegToRad(Beside); var there = new Vector3(MathF.Sin(way), 0, -MathF.Cos(way)); there = (there - up * there.Dot(up)).Normalized(); // the direction, flat on the ground
        var near = up * MathF.Cos(beside) + there * MathF.Sin(beside); var pole = up * MathF.Sin(beside) - there * MathF.Cos(beside); _lies = new Basis(near, pole, near.Cross(pole)); World.AddChild(_globe = new Node3D { Position = middle * 1000 }); Turn();
        void Far(GeometryInstance3D n, ShaderMaterial skin) { n.MaterialOverride = skin; n.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; n.IgnoreOcclusionCulling = true; n.CustomAabb = new Aabb(Vector3.One * -9e5f, Vector3.One * 18e5f); _globe.AddChild(n); }
        ShaderMaterial Skin(string shader, int order, float shadow) { var m = new ShaderMaterial { Shader = SpaceLook.Shader(shader, "NO_DOTS"), RenderPriority = order }; m.Put("middle", middle); m.Put("radius", CharterGlobe.Radius); m.Put("day_from", KeyWay); m.Put("sun_dir", KeyWay); m.Put("sun_colour", Light("fff2e0") * 4.5f); m.Put("sky_light", new Vector3(0.050f, 0.062f, 0.084f) * shadow); m.Put("dot_size", 1f); return m; }
        MultiMesh Row(Mesh mesh, Func<Vector3, float, Transform3D> at) { var m = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = Lifts }; for (int i = 0; i < Lifts; i++) { float w = i * Mathf.Tau / Lifts; m.SetInstanceTransform(i, at(new Vector3(MathF.Cos(w), 0, MathF.Sin(w)), w)); } return m; }
        var ring = Skin("Maps/charter_ring", -84, 1); ring.Put("grain", SpaceLook.Noise); Far(new MeshInstance3D { Mesh = _ring }, ring); yield return true;
        Far(new MultiMeshInstance3D { Multimesh = Row(_head.Mesh, (u, _) => new Transform3D(new Basis(Vector3.Up, u, Vector3.Up.Cross(u)).Scaled(Vector3.One * RingThin), u * Charter.RingHigh)) }, Skin("Maps/charter_hull", -83, 5)); yield return true;
        _lifts = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/lift.gdshader"), RenderPriority = -85 }; _lifts.Put("middle", middle); _lifts.Put("radius", CharterGlobe.Radius); Far(new MultiMeshInstance3D { Multimesh = Row(_rope, (_, w) => new Transform3D(new Basis(Vector3.Up, -w), Vector3.Zero)) }, _lifts); yield return true;
    }

    ShaderMaterial Burner(float seed)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/burner.gdshader"), RenderPriority = 11 }; m.Put("noise", SpaceLook.Noise); m.Put("seed", seed);
        World.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(Vector3.One * -1e5f, Vector3.One * 2e5f) }); return m;
    }

    /// <summary>The picture is darker under the words at its lower left; for a long list it is darker higher up.</summary>
    public void Shade(bool tall) => Paper.Put("shade_at", tall ? new Vector4(0.20f, 0.50f, 0.52f, 0.38f) : new Vector4(0.06f, 0.70f, 0.36f, 0.52f));

    /// <summary>The dawn is as far along the edge of the world as the picture is made. </summary>
    protected override void Wait() => Paper.Put("sun_at", SunAt.Rotated(Middle.Normalized(), Mathf.DegToRad(Dawn * (Done - 1))));
    protected override float SaysAt => 0.33f; // under the edge of the world

    /// <summary>The very first moment, without words, a point for a dot: what the engine shows before the game is there, so that nothing jumps when it comes.</summary>
    public static async void TakeFirst(Node root, string path)
    {
        var light = new FirstLight(); root.AddChild(light); light.SetProcess(false); for (int i = 0; i < 4; i++) await light.ToSignal(light.GetTree(), SceneTree.SignalName.ProcessFrame);
        var seen = light.GetViewport().GetTexture().GetImage(); seen.Resize(light.Dots.X, light.Dots.Y, Image.Interpolation.Nearest); seen.SavePng(path); light.GetTree().Quit();
    }

    /// <summary>The game's name stands there from the first moment, the world comes up behind it.</summary>
    protected override void Early()
    {
        Paper.Put("waits", 1f); Paper.Put("middle", Middle); Paper.Put("radius", CharterGlobe.Radius); Paper.Put("lens", new Vector2(MathF.Tan(Mathf.DegToRad(Sees / 2)), Mathf.DegToRad(Tilt))); Wait();
        int high = Math.Max(24, (int)Math.Min(Dots.X * 0.123f, Dots.Y * 0.197f)); if (_name?.GetHeight() != high) _name = ImageTexture.CreateFromImage(Lettering.Draw(high)); Paper.Put("contrast", 1.21f);
        foreach (var m in new[] { Paper, _sky }) if (m != null) { m.Put("name_map", _name); m.Put("name_at", new Vector4I((Dots.X - _name.GetWidth()) / 2, (int)(Dots.Y * NameFoot) - high, _name.GetWidth(), high)); }
    }

    protected override void Move(float seconds) { Turn(); _sky.Put("now", Clock); _lifts.Put("now", Clock); Sail(); }

    /// <summary>The globe, and all that stands on it, as far round as it is by now.</summary>
    void Turn() { var lies = _lies * new Basis(Vector3.Up, Mathf.DegToRad(Starts + Turns * Clock)); _globe.Basis = lies.Scaled(Vector3.One * (RingHigh * 1000 / Charter.RingHigh)); _sky.Put("turn", lies.Transposed()); }

    /// <summary>The ships in their places, and their engines.</summary>
    void Sail()
    {
        _fx.Begin(Clock + 3);
        foreach (var s in _ships)
        {
            var p = s.Place; float turn = Clock * Mathf.Tau / p.Slow; var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(p.Look.Y), Mathf.DegToRad(p.Look.X), Mathf.DegToRad(0.6f * MathF.Sin(turn * 0.7f)))); s.Node.Transform = new Transform3D(basis, p.At + Vector3.Up * (p.Bobs * MathF.Sin(turn))); Burn(s, -basis.Z);
        }
        _fx.End();
    }

    void Burn(Ship s, Vector3 ahead)
    {
        const float U = SpaceLook.Unit; var k = s.Kind; var (length, _, glare) = SpaceShips.Burn(k); var hot = SpaceLook.Engine * glare; float live = 1 + 0.10f * MathF.Sin(Clock * 31) + 0.08f * MathF.Sin(Clock * 47.3f + 1) + 0.07f * MathF.Sin(Clock * 19.1f + 2); // it wavers, fast and unevenly
        for (int i = 0; i < k.Engines.Length; i++)
        {
            var q = s.Node.Transform * k.Engines[i]; float half = k.Wide[i] * U, reach = length * k.Reach[i] * U;
            if (!s.Place.Full) { _fx.Flame(q + ahead * Math.Min(0.12f * U, k.Length * 0.02f), q - ahead * reach * 2.2f, half * 1.2f, hot, 0.13f * i + 0.31f); _fx.Glow(q - ahead * 0.15f * U, half * 3.6f, hot * 0.5f, 0.9f, 27); continue; }
            var m = s.Burners[i]; m.Put("now", Clock); m.Put("mouth", q); m.Put("end", q - ahead * reach * 9 * (0.94f + 0.06f * live)); m.Put("half_wide", half * 2.4f); m.Put("strong", 0.4f + 0.1f * live);
            _fx.Glow(q - ahead * 0.15f * U, half * 4.5f, hot * 0.8f * live, 0.9f, 27); _fx.Glow(q - ahead * 0.6f * U, half * 9, hot * 0.5f * live, 0.3f, 27);
        }
    }
}
