using System;
using System.Collections.Generic;
using Godot;
using PraedraViewer.Battle.Space;

namespace PraedraViewer.Home;

/// <summary>First light: low over a world of cities at night, the dawn along its edge, a Mandate and two Writs gliding on in front of the game's name. The ships, their engines and the lamps below are those of the battles.
/// Only ships whose models Paul approved by name belong here.</summary>
public partial class FirstLight : DotPicture
{
    // the world: its radius, how high the camera is over it (kilometres), how far under the camera's middle its edge lies and how far to the right the sun waits below it (degrees)
    const float Radius = 168, High = 26, Under = -4, SunRight = 20, SunBelow = 0.8f;
    /// <summary>Where on the map the picture begins, and how fast the ground goes by (kilometres, a second): against the way the ships fly.</summary>
    static readonly Vector2 From = new(-90, -60), Way = new(0.149f, 0.134f);
    static readonly Vector3 KeyWay = new Vector3(0.85f, 0.42f, 0.12f).Normalized(), KeyLight = Light("fff2e0") * 1.7f; // what lights the ships: the sun over the picture's right shoulder

    /// <summary>One of the ships: where it rests (metres from the camera), where it looks (degrees: heading, pitch), how far behind that place it comes from, how far it drifts about it along its way, and how slowly.</summary>
    sealed record Place(string Class, Vector3 At, Vector2 Look, float Behind, float Drift, float Slow);
    static readonly Place[] Places = [new("Mandate", new(60, 105, -950), new(-132, -14), 70, 12, 31), new("Writ", new(-1300, -60, -3600), new(-124, -10), 160, 60, 47), new("Writ", new(350, -330, -2800), new(-124, -10), 120, 45, 39)];
    const float Arrives = 14; // seconds until they are there

    sealed record Ship(Place Place, SpaceShips.Kind Kind, Node3D Node);
    readonly List<Ship> _ships = new(); ShaderMaterial _sky; SpaceFx _fx; ImageTexture _name;
    static ImageTexture[] _maps; // kept: the way back to the home screen is short

    static Vector3 Light(string hex) { var c = new Color(hex).SrgbToLinear(); return new(c.R, c.G, c.B); }

    protected override void Shaders() { foreach (string s in new[] { "space_hull", "space_lit", "space_fx" }) SpaceLook.Shader(s); SpaceLook.Shader("space_hull", "NO_SHADE"); }

    protected override void Prepare()
    {
        foreach (var p in Places) SpaceShips.Get(p.Class); _ = SpaceLook.GasMap; _ = SpaceLook.Noise; _maps ??= [NightLights.World(1024), NightLights.Lamps(1024), NightLights.Weather(768)];
    }

    protected override void Build()
    {
        World.AddChild(Air(0.5f)); World.AddChild(new Camera3D { Near = 20, Far = 60000, Fov = 50, Current = true, Basis = Basis.FromEuler(new Vector3(0, 0, Mathf.DegToRad(5))) });
        _sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Home/first_light.gdshader") }; _sky.Put("world_map", _maps[0]); _sky.Put("city_map", _maps[1]); _sky.Put("weather_map", _maps[2]); _sky.Put("gas_map", SpaceLook.GasMap);
        World.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _sky, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(Vector3.One * -1e6f, Vector3.One * 2e6f) });
        float far = Radius + High, dip = MathF.Asin(Radius / far) + Mathf.DegToRad(Under), right = Mathf.DegToRad(SunRight), low = Mathf.DegToRad(-Under - SunBelow);
        _sky.Put("radius", Radius); _sky.Put("middle", new Vector3(0, -MathF.Sin(dip), -MathF.Cos(dip)) * far); _sky.Put("sun_at", new Vector3(MathF.Sin(right) * MathF.Cos(low), MathF.Sin(low), -MathF.Cos(right) * MathF.Cos(low)));
        // the sun, and two soft lamps that keep the dark side of the hulls readable: blue from the left, violet from below
        World.AddChild(new DirectionalLight3D { Basis = Basis.LookingAt(-KeyWay, Vector3.Up), ShadowEnabled = true, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 8000, ShadowBias = 0.06f, ShadowNormalBias = 0.8f, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
        World.AddChild(new OmniLight3D { Position = new(-900, 200, -300), LightColor = new Color("5a7cc8"), LightEnergy = 4, OmniRange = 3500, OmniAttenuation = 0 }); World.AddChild(new OmniLight3D { Position = new(200, -900, -700), LightColor = new Color("8a86c8"), LightEnergy = 2, OmniRange = 3500, OmniAttenuation = 0 });
        foreach (var p in Places)
        {
            var k = SpaceShips.Get(p.Class); var hull = (ShaderMaterial)k.Hull.Duplicate(); hull.Shader = SpaceLook.Shader("space_hull", "NO_SHADE"); var lit = (ShaderMaterial)k.Lit.Duplicate(); var node = SpaceShips.Spawn(k, hull, lit); World.AddChild(node); _ships.Add(new Ship(p, k, node));
            hull.Put("sun_dir", KeyWay); hull.Put("sun_colour", KeyLight); hull.Put("sky_light", new Vector3(0.05f, 0.075f, 0.12f) * 2.1f); hull.Put("gas_light", Light("3c4a66") * 1.05f); hull.Put("fog_far", 0f); hull.Put("engines_on", 1f); lit.Put("power", 9f);
        }
        World.AddChild(_fx = new SpaceFx(new SunLook())); Paper.Put("contrast", 1.21f); Paper.Put("shade", 0.85f); Shade(false);
    }

    /// <summary>The picture is darker under the words at its lower left; for a long list it is darker higher up.</summary>
    public void Shade(bool tall) => Paper.Put("shade_at", tall ? new Vector4(0.20f, 0.42f, 0.52f, 0.22f) : new Vector4(0.06f, 0.70f, 0.36f, 0.52f));

    protected override void Fit()
    {
        int high = Math.Max(24, (int)Math.Min(Dots.X * 0.123f, Dots.Y * 0.197f)); if (_name?.GetHeight() != high) { _name = ImageTexture.CreateFromImage(Lettering.Draw(high)); _sky.Put("title_map", _name); }
        _sky.Put("title_at", new Vector2I((Dots.X - _name.GetWidth()) / 2, (int)(Dots.Y * 0.085f)));
    }

    protected override void Move(float seconds)
    {
        _sky.Put("now", Clock); _sky.Put("flown", From + Way * Clock); _fx.Begin(Clock + 3); float left = MathF.Pow(Math.Max(0, 1 - Clock / Arrives), 3);
        foreach (var s in _ships)
        {
            var p = s.Place; float turn = Clock * Mathf.Tau / p.Slow, roll = 0.6f * MathF.Sin(turn * 0.7f); var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(p.Look.Y), Mathf.DegToRad(p.Look.X), Mathf.DegToRad(roll))); var ahead = -basis.Z;
            s.Node.Transform = new Transform3D(basis, p.At + ahead * (p.Drift * MathF.Sin(turn) - p.Behind * left) + Vector3.Up * (p.Drift * 0.3f * MathF.Sin(turn * 0.8f)));
            var k = s.Kind; const float U = SpaceLook.Unit; var (length, _, glare) = SpaceShips.Burn(k);
            for (int i = 0; i < k.Engines.Length; i++)
            {
                var q = s.Node.Transform * k.Engines[i]; float half = k.Wide[i]; _fx.Flame(q + ahead * Math.Min(0.12f * U, k.Length * 0.02f), q - ahead * length * 1.6f * k.Reach[i] * U, half * U * 1.2f, SpaceLook.Engine * glare, 0.13f * i + 0.31f); _fx.Glow(q - ahead * 0.15f * U, half * 3.6f * U, SpaceLook.Engine * glare * 0.5f, 0.9f, 27);
            }
        }
        _fx.End();
    }
}
