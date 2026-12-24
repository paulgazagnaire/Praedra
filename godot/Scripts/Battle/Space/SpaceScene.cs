using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>One ship of the scene and how it lies there. Units of 45 m and degrees, as in the target pictures: yaw 0 looks along +X, counter-clockwise.</summary>
public sealed class SpaceShip
{
    public SpaceShips.Kind Kind; public bool You; public Node3D Node; public Vector3 Home; public float Yaw, Bank, Phase;
    /// <summary>Its own way out of a battle log; null: it lies at Home and sways.</summary>
    public SpaceFlight Flight; public ShaderMaterial Hull, Lit;
    /// <summary>In a battle: its place in the log; how much of its lines and its name is shown; how much of what the log says its engines still give, for the eye.</summary>
    public int Index = -1; public bool InSight = true; public float Shown = 1, Power = 1, Least; /* it is shown at least so much: for an enemy that came into sight just before the battle stopped */
    /// <summary>At the beginning of a battle: it is shown standing here, not where its flight has it; so many seconds since its ring began to open; how much of it is left when it goes again.</summary>
    public Transform3D? Stands; public float Comes, Goes = 1;
    public Vector3 Forward => -Node.Basis.Z.Normalized();
    public Vector3 World(Vector3 local) => Node.Transform * local;
    /// <summary>Pose at a moment: it slides forward and back again at no more than its speed, so that everything in the scene moves and nothing leaves it.</summary>
    public void Pose(float t, float sway)
    {
        if (Flight != null) { Node.Visible = Flight.There(t); Node.Transform = Flight.Pose(t); return; }
        var b = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(Yaw - 90 + sway * 6 * Mathf.Sin(t * 0.11f + Phase)), 0)) * new Basis(Vector3.Back, Mathf.DegToRad(-Bank - sway * 4 * Mathf.Sin(t * 0.17f + Phase * 2)));
        Node.Transform = new Transform3D(b, Home - b.Z * (sway * 600 * Mathf.Sin(t * 0.13f + Phase)));
    }
}

/// <summary>What of the scene is on: the build-up's step and the price list's switches (28-work-order-screen-light-test.md).</summary>
public sealed record SpaceParts(int Step = 7, bool Gas = true, bool Dots = true, bool Specks = true, bool Shadows = true, bool Glow = true, bool Edges = true, bool FireLight = true, float Sharp = 1);

/// <summary>
/// The new space battle's scene (draft for the light test): space with a planet's rim far below, the gas sheet with its dots, specks, one low sun, asteroids, ships that take
/// and throw shadows, a cloud, glow, lines, fire. It stands beside the old battle screen and shares nothing with it but the models of the classes that have no new one yet.
/// Nothing here decides a rule: ships sway about their places and shots are decoration.
/// </summary>
public partial class SpaceScene : Node3D
{
    public Camera3D Cam { get; private set; }
    public readonly List<SpaceShip> Ships = new();
    public SpaceFx Fx { get; private set; }
    public SpaceBurst Bursts { get; private set; }
    /// <summary>How old the hit in the target pictures' moment is (seconds).</summary>
    public float HitAge = 0.30f; public Vector3 HitAt { get; private set; }
    public SpaceField Field { get; private set; }
    public SpaceFight Fight { get; private set; }
    /// <summary>The fighters of a battle.</summary>
    public SpaceWing Wing { get; } = new();
    public SpaceParts Parts { get; private set; } = new();
    /// <summary>Camera: degrees round the field (0 = as in the target pictures), and metres across the picture at its middle; 0 = the whole field in the picture.</summary>
    public float Turn, Across = 10000;
    /// <summary>1 in the order view: fire that stands still glows less, it would only cover the ship.</summary>
    public float Calm;
    /// <summary>How steep it looks down, in degrees: always the same in a battle, straight down only for measuring.</summary>
    public float Slant = SpaceLook.Slant;
    /// <summary>The place on the field the camera looks at (metres; the middle at first).</summary>
    public Vector3 Look;
    public bool Painted { get; private set; }
    /// <summary>Only the place itself: no ships, lines or fire (to measure its colours).</summary>
    public void MakeBare() { _firstShips.Visible = _moreShips.Visible = _lines.Visible = _linesAll.Visible = _rim.Visible = Fx.Visible = Bursts.Visible = false; Ships.Clear(); _bare = true; } // for good: the ships do not come back
    bool _bare;
    /// <summary>Seconds of the scene's own clock.</summary>
    public float Now = 30;

    DirectionalLight3D _sun; Godot.Environment _env; MeshInstance3D _gas; Node3D _rockRoot, _speckRoot, _firstShips, _moreShips; SpaceLines _lines, _linesAll; SpaceCloud _cloud; SpaceRim _rim;
    readonly List<OmniLight3D> _lamps = new(); readonly List<ShaderMaterial> _rockMats = new(); SpaceBake.Shade _shade; ShaderMaterial _gasMat, _speckMat; SpacePlace _place; SpaceLog _log; float _far = 1;
    readonly List<SpaceShip> _all = new(); ShaderMaterial[] _gasSeen; // every material that draws gas

    // where the four ships of the first scene lie in the target pictures: x, z, yaw, bank
    static readonly (string cls, bool you, float x, float z, float yaw, float bank)[] First = { ("Mandate", true, -46, 17, 24, 2), ("Writ", true, -22, 27, 30, -3), ("Rake", false, 30, -14, 112, 3), ("Wasp", false, 14, 9, 192, -16) };
    static readonly (string cls, bool you, float x, float z, float yaw, float bank)[] FirstClose = { ("Mandate", true, -19, 8.5f, 31, 2), ("Writ", true, -3.5f, 15.5f, 37, -3), ("Rake", false, 27, -16.5f, 118, 3), ("Wasp", false, 19.5f, 9.5f, 196, -16) };
    // the other twelve of the worst case: eight a side with an Edict and a Barricade among them; nobody sways into a rock or into another ship
    static readonly (string cls, bool you, float x, float z, float yaw, float bank)[] More =
    {
        ("Edict", true, -49, 57, 25, 0), ("Mandate II", true, -21, -2, 8, 2), ("Decree", true, 14, 46, 52, -2), ("Warrant", true, -44, -12, 12, 4), ("Injunction", true, 2, 26, 40, 0), ("Writ", true, 34, 58, 60, -4),
        ("Barricade", false, 66, -21, 189, 2), ("Homeward", false, 46, -49, 223, -2), ("Jubilee", false, 12, -31, 234, 3), ("Nest", false, 92, -36, 196, 0), ("Rake", false, 52, 3, 162, -3), ("Wasp", false, 34, 14, 205, 12),
    };

    /// <summary>closeUp: the place of the zoomed-in target picture (stills only).</summary>
    public void Build(bool closeUp = false) => Build(Bake(closeUp ? SpacePlace.CloseUp() : SpacePlace.Field(), null), closeUp ? FirstClose : First);
    /// <summary>The light test's battle, from what was worked out before.</summary>
    public void Build(Baked baked) => Build(baked, baked.Log == null ? First : null);
    /// <summary>The battle of a log; the scene's clock is the log's.</summary>
    public void Build(SpaceLog log) => Build(Bake(SpacePlace.Of(log), log), null);

    /// <summary>For the review sheet: these classes over open gas without rocks, all in one place and as the Mandate lies in the target picture; one is shown at a time (<see cref="Only"/>). No names, no lines.</summary>
    public void Build(IReadOnlyList<string> classes)
    {
        _sheet = true; foreach (string c in classes) SpaceShips.Get(c);
        Build(Bake(SpacePlace.Field() with { Rocks = [], Cloud = [], Crowd = false }, null), classes.Select(c => (c, SpaceShips.Get(c).Hand, -46f, 17f, 24f, 2f)).ToArray()); _lines.Visible = _linesAll.Visible = false;
    }
    bool _sheet;
    public void Only(SpaceShip one) { foreach (var s in _all) s.Node.Visible = s == one; }
    /// <summary>For the review sheet: every turret of every class turned so far from where it rests (degrees), to see that each moves as one piece and about its own middle.</summary>
    public void Swing(float degrees)
    {
        foreach (var s in _all)
        {
            var guns = s.Kind.Turrets; int n = Math.Min(guns.Length, SpaceGuns.Most); for (int g = 0; g < n; g++) { float a = Mathf.DegToRad(Math.Min(degrees, guns[g].Widest)); _gunAt[g] = new Vector4(guns[g].Pivot.X, guns[g].Pivot.Z, MathF.Cos(a), MathF.Sin(a)); _gunKick[g] = default; }
            s.Hull.Shader = SpaceLook.Shader("space_hull", "WAR"); s.Lit.Shader = SpaceLook.Shader("space_lit", "WAR"); s.Lit.SetShaderParameter("lamps", Enumerable.Repeat(1f, 8).ToArray()); foreach (var m in new[] { s.Hull, s.Lit }) { m.SetShaderParameter("gun_at", _gunAt); m.SetShaderParameter("gun_kick", _gunKick); m.SetShaderParameter("gun_n", n); }
        }
    }

    /// <summary>All of a battle's scene that takes long to work out: shadows, stone, clouds, gas, ship models.</summary>
    public sealed record Baked(SpacePlace Place, SpaceLog Log, SpaceBake.Shade Shade, SpaceBake.Skin[] Skins, SpaceCloud.Block Cloud, SpaceFlight[] Flights, SpaceWar War);
    static readonly object OneBake = new();
    /// <summary>The field of the last battle: "Again" is the same rocks, and they take ten of its twelve seconds.</summary>
    static (List<SpaceRocks.Rock> Rocks, (Vector3, Vector3)[] Cloud, float Coarse, float Hard, SpaceBake.Shade Shade, SpaceBake.Skin[] Skins, SpaceCloud.Block Block)? _field;
    /// <summary>How far the work on the other thread is, 0 to 1: for a loading picture.</summary>
    public static volatile float Baking;

    /// <summary>Works it out without holding the window up: the screen can say that the battle is being made ready, and builds the scene when this is done.</summary>
    public static System.Threading.Tasks.Task<Baked> BakeAway(SpaceLog log = null) => System.Threading.Tasks.Task.Run(() => Bake(log == null ? SpacePlace.Field() : SpacePlace.Of(log), log));

    static Baked Bake(SpacePlace place, SpaceLog log)
    {
        lock (OneBake) // what every battle shares is kept, and one bake at a time fills it
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var said = new System.Text.StringBuilder("ready after"); Baking = 0; void Say(string what) { said.Append($" {what} {clock.ElapsedMilliseconds}"); Baking = what switch { "gas" => 0.2f, "planet" => 0.25f, "ships" => 0.35f, "rocks" => 0.9f, "cloud" => 0.97f, _ => 1 }; }
            _ = SpaceLook.GasMap; _ = SpaceLook.Noise; _ = SpaceBurst.Billows; Say("gas"); _ = SpaceBake.Planet; Say("planet");
            foreach (string c in log != null ? log.Ships.Select(s => s.Class) : First.Concat(More).Select(s => s.cls)) SpaceShips.Get(c); Say("ships");
            if (log == null || _field is not { } kept || !kept.Rocks.SequenceEqual(place.Rocks) || !kept.Cloud.SequenceEqual(place.Cloud) || kept.Coarse != place.Coarse || kept.Hard != place.Hard)
            {
                SpaceRocks.Prepare(place.Rocks); var made = SpaceBake.Rocks(place.Rocks); Say("rocks"); kept = (place.Rocks, place.Cloud, place.Coarse, place.Hard, made.Item1, made.Item2, place.Cloud.Length == 0 ? null : SpaceCloud.Make(place.Cloud, place.Coarse, place.Hard)); if (log != null) _field = kept;
            }
            var (_, _, _, _, shade, skins, cloud) = kept; Say("cloud");
            var flights = log?.Ships.Select((_, i) => new SpaceFlight(log, i)).ToArray(); var war = log == null ? null : new SpaceWar(log, flights, log.Ships.Select(s => SpaceShips.Get(s.Class)).ToArray()); Say("fight"); GD.Print(said + " ms");
            return new Baked(place, log, shade, skins, cloud, flights, war);
        }
    }

    void Build(Baked baked, (string cls, bool you, float x, float z, float yaw, float bank)[] first) { foreach (string _ in Raise(baked, first)) { } }

    /// <summary>The same piece by piece, for a screen that must not stand still meanwhile: between two pieces it can draw a picture of its own.</summary>
    public IEnumerable<string> Raise(Baked baked, SpaceParts parts) => Raise(baked, baked.Log == null ? First : null, parts);
    /// <summary>Every shader a battle draws with: each takes the graphics driver a tenth of a second or more the first time, so a loading screen asks for them one by one.</summary>
    public static readonly (string Name, string[] Without)[] Shaders = [("space_hull", []), ("space_lit", []), ("space_hull", ["WAR"]), ("space_lit", ["WAR"]), ("space_hull", ["WAR", "WRECK"]), ("space_lit", ["WRECK"]), ("space_gas", []), ("space_rock", []), ("space_speck", []), ("space_rim", []), ("space_cloud", []), ("space_field", []), ("space_wake", []), ("space_burst", []), ("space_fx", []), ("space_line", []), ("space_word", []), ("space_ink", [])];
    IEnumerable<string> Raise(Baked baked, (string cls, bool you, float x, float z, float yaw, float bank)[] first, SpaceParts parts = null)
    {
        var place = _place = baked.Place; var log = _log = baked.Log; if (log != null) Now = 0;
        Cam = new Camera3D { Fov = SpaceLook.Fov, Current = true }; AddChild(Cam);
        bool compat = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility"; // the other modes get the tone curve from the shaders (space_common.gdshaderinc, STORE)
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Disabled, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = compat ? Godot.Environment.ToneMapper.Reinhardt : Godot.Environment.ToneMapper.Linear, TonemapWhite = SpaceLook.White, TonemapExposure = compat ? 0.94f : 0.5f,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        _sun = new DirectionalLight3D { LightEnergy = 1, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, ShadowBias = 0.06f, ShadowNormalBias = 0.8f, ShadowBlur = 4f, DirectionalShadowFadeStart = 1, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly };
        AddChild(Wing); AddChild(_sun); _sun.LookAtFromPosition(Vector3.Zero, -SpaceLook.Sun, Vector3.Up);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftMedium); RenderingServer.DirectionalShadowAtlasSetSize(4096, true);
        AddChild(Field = new SpaceField());

        _gasMat = new ShaderMaterial();
        _gas = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(120000, 120000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = _gasMat, Position = new Vector3(0, SpaceLook.GasY, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true };
        AddChild(_gas);

        AddChild(_rockRoot = new Node3D()); var rocks = place.Rocks; var skins = baked.Skins; _shade = baked.Shade;
        for (int i = 0; i < rocks.Count; i++)
        {
            var m = new ShaderMaterial(); _rockMats.Add(m); m.SetShaderParameter("stone_map", skins[i].Stone); m.SetShaderParameter("stone_light", skins[i].Light); m.SetShaderParameter("stone_px", skins[i].Stone.GetWidth()); m.SetShaderParameter("middle", rocks[i].At);
            _rockRoot.AddChild(new MeshInstance3D { Mesh = SpaceRocks.Mesh(rocks[i]), Transform = SpaceRocks.Place(rocks[i]), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); // its shadows are finished
            yield return "a rock";
        }
        AddChild(_firstShips = new Node3D()); AddChild(_moreShips = new Node3D());
        AddChild(_lines = new SpaceLines()); AddChild(_linesAll = new SpaceLines());
        if (log != null) { _war = baked.War; for (int i = 0; i < log.Ships.Length; i++) { Enter(log, i, baked.Flights[i]); yield return "ship " + log.Ships[i].Class; } }
        else
        {
            foreach (var s in first) Enter(s, _firstShips, _lines);
            if (place.Crowd) foreach (var s in More) Enter(s, _moreShips, _linesAll);
        }
        if (log is not { Live: true } && _all.Find(s => s.You && s.Kind.Name == "Writ") is SpaceShip writ) _lines.Reach(writ.Node, "CIWS", true, 1700);

        _speckMat = new ShaderMaterial(); AddChild(_speckRoot = new Node3D());
        float deck = log == null ? 0 : _all.Max(s => s.Kind.Size.Y) / 2 + 40; // ships fly through here: a pebble lies over or under their way, never on it
        bool Taken(Vector3 p) => log != null ? Math.Abs(p.Y) < deck || rocks.Any(q => new Vector2(p.X - q.At.X * SpaceLook.Unit, p.Z - q.At.Z * SpaceLook.Unit).Length() < q.R * SpaceLook.Unit * 0.8f) : _all.Any(s => { var e = p - s.Home; float a = Math.Clamp(e.Dot(s.Forward), -s.Kind.Length * 0.55f, s.Kind.Length * 0.55f); return (e - s.Forward * a).Length() < s.Kind.Length * 0.16f + 160; });
        var few = place.Specks; foreach (var m in SpaceRocks.Specks(_speckMat, Taken, few.near, few.reach, few.dense, few.upTo, few.scale)) _speckRoot.AddChild(m);
        yield return "specks";

        AddChild(_cloud = new SpaceCloud(baked.Cloud)); _cloudAt = _cloud.Over; yield return "cloud";
        AddChild(_rim = new SpaceRim()); AddChild(Bursts = new SpaceBurst()); AddChild(Fx = new SpaceFx()); yield return "fire";
        for (int i = 0; i < 8; i++) { var l = new OmniLight3D { Visible = false, ShadowEnabled = false, OmniAttenuation = 0, LightCullMask = 1 }; _lamps.Add(l); AddChild(l); } // without a fall-off of their own (lamp_falls makes it); they do not reach the gas (layer 2): it hears of fire through SpaceField, and asking every spot of it about eight lamps costs time
        _gasSeen = _rockMats.Append(_gasMat).Append(_cloud.Mat).ToArray(); if (log == null) Fight = new SpaceFight(this, _moreShips);
        yield return "lamps"; Set(parts ?? new SpaceParts());
    }
    Vector4 _cloudAt;

    /// <summary>Draws everything the battle will ever draw once, one piece a picture and very small, so that no picture of the battle has to wait until the graphics chip is ready for something new. The caller hides it behind its own picture.</summary>
    public IEnumerable<string> Warm()
    {
        var vp = GetViewport(); Advance(0); vp.Scaling3DScale = 0.1f; var pieces = _wreckage.SelectMany(w => w.Half).Concat(_all.Select(s => s.Node)).Concat(new Node3D[] { _gas, _rim, _rockRoot, _speckRoot, _cloud, _lines, Fx, Bursts }).Select(n => (Node: n, Was: n.Visible)).ToArray();
        // first everything is there but nothing in the picture: then the engine makes ready what it needs for each piece on other threads, and the loading picture goes on meanwhile
        foreach (var (n, _) in pieces) n.Visible = false; var pose = Cam.Transform; Cam.Position = Vector3.Up * 1e6f; Cam.LookAt(Vector3.Up * 2e6f, Vector3.Right); Visible = true; yield return "the empty picture"; foreach (var (n, _) in pieces) { n.Visible = true; yield return "made ready beside"; } for (int i = 0; i < 30; i++) yield return "made ready beside";
        Cam.Transform = pose; foreach (var (n, _) in pieces) n.Visible = false; yield return "nothing drawn";
        foreach (var (n, was) in pieces)
        {
            if (n == Fx) { Fx.Begin(Now); var a = Look + Vector3.Up * 50; Fx.Trail(a, a + Vector3.Right * 500, 15, 6, Vector3.One, 1, 0.5f, 1); Fx.Streak(a, a + Vector3.Right * 300, 3, 5, Vector3.One); Fx.Glow(a, 200, Vector3.One, 1, 0); Fx.Puff(a, 100, Vector3.One, 1, 0.5f, 1, 1, 8); Fx.End(); }
            if (n == Bursts) { Bursts.Begin(); Bursts.Ball(Look + Vector3.Up * 50, 200, Vector3.One, 1, 1, 0.5f); Bursts.End(); }
            string what = n == _gas ? "gas" : n == _rim ? "edge" : n == _rockRoot ? "rocks" : n == _speckRoot ? "specks" : n == _cloud ? "cloud" : n == _lines ? "lines" : n == Fx ? "fire" : n == Bursts ? "bursts" : "a ship"; n.Visible = true; yield return "first: " + what; yield return "again: " + what; n.Visible = false;
        }
        foreach (var (n, was) in pieces) n.Visible = was; vp.Scaling3DScale = Parts.Sharp;
    }

    void Enter((string cls, bool you, float x, float z, float yaw, float bank) s, Node3D root, SpaceLines lines)
    {
        var k = SpaceShips.Get(s.cls); var ship = new SpaceShip { Kind = k, You = s.you, Node = SpaceShips.Spawn(k), Yaw = s.yaw, Bank = s.bank, Home = new Vector3(s.x, 0, s.z) * SpaceLook.Unit, Phase = _all.Count * 1.7f };
        Join(ship, root, lines);
    }

    /// <summary>In the order view yours are blue, enemies orange (check O3).</summary>
    static Vector3 GreyAs(bool you) => you ? new(0.50f, 0.95f, 1.75f) : new(1.85f, 0.72f, 0.36f);
    /// <summary>A ship of a log. Its engines burn by themselves, so it needs materials of its own.</summary>
    void Enter(SpaceLog log, int i, SpaceFlight flight)
    {
        var s = log.Ships[i]; var k = SpaceShips.Get(s.Class); var hull = (ShaderMaterial)k.Hull.Duplicate(); var lit = (ShaderMaterial)k.Lit.Duplicate();
        lit.SetShaderParameter("long_half", k.Length / SpaceLook.Unit / 2); foreach (var m in new[] { hull, lit }) m.SetShaderParameter("grey_as", GreyAs(s.Hand));
        var ship = new SpaceShip { Kind = k, You = s.Hand, Hull = hull, Lit = lit, Node = SpaceShips.Spawn(k, hull, lit), Flight = flight, Index = i, Phase = i * 1.7f }; Join(ship, _firstShips, _lines); MakeWreckage(ship);
    }

    void Join(SpaceShip ship, Node3D root, SpaceLines lines)
    {
        var k = ship.Kind; ship.Hull ??= k.Hull; ship.Lit ??= k.Lit; root.AddChild(ship.Node); ship.Pose(0, 0); _all.Add(ship);
        lines.Ship(ship.Node, k.Name, ship.You, k.Length * 0.57f + 70, k.Length > 600 ? 1 : 0.8f, k.Length > 600);
    }

    // ---------------------------------------------------------------- what is on

    public void Set(SpaceParts p)
    {
        Parts = p; int n = p.Step; var vp = GetViewport();
        bool dots = p.Dots, fire = p.FireLight && n >= 4, gas = p.Gas && n >= 2, shade = p.Shadows && n >= 3;
        string[] Off(params (bool off, string name)[] q) => q.Where(x => x.off).Select(x => x.name).ToArray();
        _gasMat.Shader = SpaceLook.Shader("space_gas", Off((!gas, "NO_GAS"), (!dots, "NO_DOTS"), (!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"))); SpaceLook.Common(_gasMat);
        foreach (var m in _rockMats) { m.Shader = SpaceLook.Shader("space_rock", Off((!gas, "NO_GAS"), (!dots, "NO_DOTS"), (!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"))); SpaceLook.Common(m); }
        _speckMat.Shader = SpaceLook.Shader("space_speck", Off((!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"))); SpaceLook.Common(_speckMat);
        _cloud.Mat.Shader = SpaceLook.Shader("space_cloud", Off((!dots, "NO_DOTS"), (!fire, "NO_FIRE_LIGHT")));
        foreach (var q in _all) { bool war = q.Flight != null; q.Hull.Shader = SpaceLook.Shader("space_hull", Off((!shade, "NO_SHADE"), (war, "WAR"))); if (war) q.Lit.Shader = SpaceLook.Shader("space_lit", "WAR"); }
        foreach (var w in _wreckage) for (int h = 0; h < 2; h++) { w.Hull[h].Shader = SpaceLook.Shader("space_hull", Off((!shade, "NO_SHADE"), (true, "WAR"), (true, "WRECK"))); w.Lit[h].Shader = SpaceLook.Shader("space_lit", "WRECK"); }
        foreach (var m in Hulls.Concat(_rockMats).Append(_gasMat).Append(_speckMat)) { m.SetShaderParameter("shade_map", _shade.Light); m.SetShaderParameter("shade_top", _shade.Top); m.SetShaderParameter("shade_span", SpaceBake.Span); m.SetShaderParameter("shade_high", SpaceBake.TopHigh); }
        var light = Field.GetTexture();
        foreach (var m in _rockMats.Append(_gasMat).Append(_speckMat).Append(_cloud.Mat))
        {
            m.SetShaderParameter("planet_map", SpaceBake.Planet);
            m.SetShaderParameter("field_map", light); m.SetShaderParameter("field_span", SpaceField.Span / SpaceLook.Unit);
            m.SetShaderParameter("planet", _place.Planet); m.SetShaderParameter("sun_fade", _place.SunFade); m.SetShaderParameter("sunlight", _place.Sunlight); m.SetShaderParameter("haze", _place.Haze); m.SetShaderParameter("field_edge", (_place.Crowd || _log != null ? SpaceLook.FieldRadius : 60000) / SpaceLook.Unit);
            if (m != _cloud.Mat) m.SetShaderParameter("cloud_at", n >= 6 ? _cloudAt : Vector4.Zero);
        }
        bool told = n >= 4 && (fire || gas); if (!told) { Field.Begin(); Field.End(); } // no ships, no fire: the gas is told once that nothing happens over it
        Field.RenderTargetUpdateMode = told ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Once;
        _speckRoot.Visible = n >= 2 && p.Specks; _rockRoot.Visible = n >= 3; _rim.Visible = n >= 4 && (_place.Crowd || _log != null) && !_sheet; _firstShips.Visible = n >= 4; _lines.Visible = n >= 4 && !_sheet; _moreShips.Visible = _linesAll.Visible = n >= 7; _cloud.Visible = n >= 6; Fx.Visible = n >= 4;
        _sun.ShadowEnabled = n >= 3 && p.Shadows;
        bool glow = n >= 5 && p.Glow; _env.GlowEnabled = glow;
        vp.Msaa3D = n >= 5 && p.Edges ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled;
        vp.Scaling3DScale = p.Sharp;
        Ships.Clear(); if (n >= 4) Ships.AddRange(n >= 7 || _log != null || _sheet ? _all : _all.Take(4));
        foreach (var l in _lamps) l.Visible = false;
        bool compat = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        // the glow: a tight one round every light and a wide weak one (scene.js: three widths, 0.10, 0.13, 0.16)
        _env.GlowNormalized = false; _env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive; _env.GlowIntensity = compat ? 0.55f : 0.75f; _env.GlowStrength = 1.0f; _env.GlowBloom = 0; _env.GlowHdrThreshold = compat ? 0.78f : 1.0f; _env.GlowHdrScale = 2; _env.GlowHdrLuminanceCap = 12;
        for (int i = 0; i < 7; i++) _env.SetGlowLevel(i, i switch { 0 => 0.6f, 1 => 0.8f, 2 => 0.9f, 3 => 0.8f, 4 => 0.6f, _ => 0f });
    }

    /// <summary>For the checks: hulls in one flat colour each (red, green, violet, yellow in the order the ships came in), full where the plate faces the sun, a quarter where it is only grazed, a twelfth where it
    /// looks away, and nothing else, on black.</summary>
    public void Paint(bool flames = false)
    {
        Painted = true; Vector3[] c = [new(1, 0, 0), new(0, 1, 0), new(1, 0, 1), new(1, 1, 0)]; _env.GlowEnabled = false; _gas.Visible = _rim.Visible = _rockRoot.Visible = _speckRoot.Visible = _lines.Visible = _linesAll.Visible = _cloud.Visible = Bursts.Visible = false; Fx.Visible = flames;
        for (int i = 0; i < _all.Count; i++) { var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_paint") }; m.SetShaderParameter("colour", c[i % c.Length]); foreach (var n in _all[i].Node.GetChildren()) if (n is GeometryInstance3D g) g.MaterialOverride = m; }
    }

    /// <summary>For the checks: only the thick cloud, white where it hides everything, on black.</summary>
    public void PaintCloud() { Paint(); _firstShips.Visible = _moreShips.Visible = false; _cloud.Visible = true; _cloud.Mat.Shader = SpaceLook.Shader("space_cloud", "NO_DOTS", "NO_FIRE_LIGHT", "WHITE"); }

    /// <summary>When the scene leaves, the screen's own settings go back to what the game had.</summary>
    public override void _ExitTree() { var vp = GetViewport(); vp.Msaa3D = Viewport.Msaa.Disabled; vp.Scaling3DScale = 1; }

    // ---------------------------------------------------------------- every picture

    /// <summary>Lets the scene's clock run and draws the moment. frozen: the ships lie exactly as in the target pictures (stills). eye: seconds since the last picture for the player, when they are not the battle's (it stands still, the camera does not).</summary>
    public void Advance(float dt, bool frozen = false, float eye = -1)
    {
        if (eye < 0) eye = dt; Now += dt; Place(); float t = Now;
        float dot = Math.Max(2, MathF.Round(2 * Wide / 1920f * Parts.Sharp)); foreach (var m in _gasSeen) { m.SetShaderParameter("dot_size", dot); m.SetShaderParameter("drift", t); }
        float point = Math.Max(1, MathF.Round(Size().Y * Parts.Sharp / 950)); _rim.Follow(Across > 0 ? Look : Vector3.Zero, 2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)) * _far / (Size().Y * Parts.Sharp) * point, point, Ships); // a point is one pixel of a picture 1,080 high, two on a double-density screen
        if (Parts.Step < 4) return; if (_bare) { Field.Begin(); Field.End(); return; }
        Fx.Begin(t); Bursts.Begin(); Field.Begin(); _wanted.Clear();
        foreach (var s in Ships) { s.Pose(t, frozen ? 0 : 1); SpaceShips.TurnRing(s.Kind, s.Node, RingTurn(s, t)); }
        if (_war != null) War(t);
        if (Parts.Step >= 7) Fight?.Draw(t); else if (frozen && _place.Target && !_sheet) TargetFire();
        foreach (var s in Ships) if (s.Node.Visible && s.Stands == null) { if (s.Flight != null) Fly(s, t); else Engines(s); }
        Wing.Draw(this, t); Hang();
        Fx.End(); Bursts.End(); Field.End();
        float scale = Wide / 1920f * Parts.Sharp; float metre = Size().Y * Parts.Sharp / (2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)) * _far);
        _lines.Follow(Mathf.DegToRad(Turn), scale, metre, eye, Ships); if (Parts.Step >= 7) _linesAll.Follow(Mathf.DegToRad(Turn), scale, metre, eye, Ships, _lines);
    }

    /// <summary>The dotted line round the field.</summary>
    public SpaceRim Rim => _rim;
    /// <summary>Metres in a pixel of a picture 1,080 high, in its middle.</summary>
    public float Metre => 2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)) * _far / 1080;
    /// <summary>For stills that are only a cut from a bigger picture: how many pixels wide that one is, so that lines and dots are as thick as there (0: the picture is whole).</summary>
    public float CutFrom;
    float Wide => CutFrom > 0 ? CutFrom : Size().X;

    Vector2 Size() { var vp = GetViewport(); return vp is Window w ? w.Size : vp.GetVisibleRect().Size; }

    /// <summary>The camera: slant 52 degrees, turning about the middle of the field.</summary>
    void Place()
    {
        var size = Size(); float aspect = size.X / Math.Max(1, size.Y), half = Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)), dist = Across > 0 ? Across / (2 * half * aspect) : WholeField(aspect, half);
        float s = Mathf.DegToRad(Slant), a = Mathf.DegToRad(Turn);
        Cam.Near = dist * 0.42f; Cam.Far = dist * 3.2f; _far = dist; var aim = Across > 0 ? Look : new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * WholeFieldNearer; Cam.Position = aim + new Vector3(Mathf.Sin(a) * Mathf.Cos(s), Mathf.Sin(s), Mathf.Cos(a) * Mathf.Cos(s)) * dist; Cam.LookAt(aim, Vector3.Up);
        _sun.DirectionalShadowMaxDistance = dist * (Across > 0 ? 1.55f : 1.5f);
        float unit = dist / SpaceLook.Unit; // haze: what is far away fades a little (scene.js "composite")
        if (Mathf.Abs(unit - _hazeFor) > 0.5f)
        {
            _hazeFor = unit; foreach (var m in _rockMats.Concat(Hulls)) { m.SetShaderParameter("fog_from", unit * 0.72f); m.SetShaderParameter("fog_far", 0.42f / unit); }
        }
    }
    float _hazeFor = -1;
    /// <summary>The near half of the field takes more of the picture than the far half: seen whole, the camera looks this many metres nearer than its middle, so that its edge shows all round.</summary>
    const float WholeFieldNearer = 1250;

    /// <summary>The view of the whole field as any other: where the camera looks and how many metres across it sees there.</summary>
    public (Vector3 Look, float Across) WholeView()
    {
        var size = Size(); float aspect = size.X / Math.Max(1, size.Y), half = Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)), a = Mathf.DegToRad(Turn); return (new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * WholeFieldNearer, WholeField(aspect, half) * 2 * half * aspect);
    }

    /// <summary>How far away the camera has to be for the whole field to fit into the picture.</summary>
    static float WholeField(float aspect, float half)
    {
        float s = Mathf.DegToRad(SpaceLook.Slant), lo = 8000, hi = 90000;
        for (int i = 0; i < 24; i++)
        {
            float d = (lo + hi) / 2; bool fits = true;
            for (int k = 0; k < 36 && fits; k++)
            {
                float a = Mathf.Tau * k / 36, x = Mathf.Sin(a) * SpaceLook.FieldRadius, z = Mathf.Cos(a) * SpaceLook.FieldRadius, deep = d - z * Mathf.Cos(s), up = -z * Mathf.Sin(s);
                fits = Math.Abs(x) < deep * half * aspect * 0.97f && Math.Abs(up) < deep * half * 0.97f;
            }
            if (fits) hi = d; else lo = d;
        }
        return hi;
    }

    /// <summary>Middle and widest radius of every rock at the height of the ships, in metres.</summary>
    public IEnumerable<(Vector3 At, float R)> Rocks() => _place.Rocks.Select(r => (new Vector3(r.At.X, 0, r.At.Z) * SpaceLook.Unit, SpaceRocks.Outline(r).Max()));

    /// <summary>The outline of every rock where it cuts the height of the ships, 32 points each, as a table: metres from the middle of the field, x to the right, y away from a camera at 0 degrees.</summary>
    public string Outlines()
    {
        var c = System.Globalization.CultureInfo.InvariantCulture; var t = new System.Text.StringBuilder("rock,size,point,x,y\n"); int n = 0;
        foreach (var r in _place.Rocks) { var far = SpaceRocks.Outline(r); for (int k = 0; k < far.Length; k++) { var p = new Vector2(r.At.X, -r.At.Z) * SpaceLook.Unit + Vector2.FromAngle(k * Mathf.Tau / far.Length) * far[k]; t.Append(c, $"{n},{r.Size.ToString().ToLowerInvariant()},{k},{p.X:0},{p.Y:0}\n"); } n++; }
        return t.ToString();
    }

    /// <summary>How every rock is drawn, one line each, as a battle log may carry it with the rock ("look", see SpaceLog): metres, x to the right, y away from a camera at 0 degrees, height over the ships' plane; turns in radians.</summary>
    public string Looks()
    {
        var c = System.Globalization.CultureInfo.InvariantCulture; string V(Vector3 v) => string.Create(c, $"[{v.X:0.###},{v.Y:0.###},{v.Z:0.###}]");
        return "[\n" + string.Join(",\n", _place.Rocks.Select((r, n) => string.Create(c, $"{{\"rock\":{n},\"size\":\"{r.Size.ToString().ToLowerInvariant()}\",\"look\":{{\"shape\":{r.Shape},\"at\":[{r.At.X * SpaceLook.Unit:0},{-r.At.Z * SpaceLook.Unit:0},{r.At.Y * SpaceLook.Unit:0}],\"r\":{r.R * SpaceLook.Unit:0},\"stretch\":{V(r.Stretch)},\"turn\":{V(r.Turn)}}}}}"))) + "\n]\n";
    }

    /// <summary>What checks L3, L4 and L5 ask, read off the finished scene: how deep the gas lies, how high the sun stands, how long each rock's shadow on the gas is beside the rock's own width.</summary>
    public string Measured()
    {
        var to = _sun.GlobalBasis.Z.Normalized(); var flat = new Vector3(to.X, 0, to.Z).Normalized(); var side = flat.Cross(Vector3.Up); var all = new List<string>(); float gas = _gas.GlobalPosition.Y;
        foreach (var r in _rockRoot.GetChildren().OfType<MeshInstance3D>())
        {
            float left = 1e9f, right = -1e9f, foot = 1e9f, tip = 1e9f; // along the ground, away from the sun is negative
            foreach (var v in ((ArrayMesh)r.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            {
                var p = r.GlobalTransform * v; if (p.Y < gas) continue; float s = p.Dot(side), f = p.Dot(flat); left = Math.Min(left, s); right = Math.Max(right, s); foot = Math.Min(foot, f); tip = Math.Min(tip, f - (p.Y - gas) / to.Y * new Vector2(to.X, to.Z).Length());
            }
            if (right > left) all.Add($"{right - left:0} m wide, shadow {foot - tip:0} m ({(foot - tip) / (right - left):0.0})");
        }
        return $"L3 gas {-gas:0} m below the ships. L4 sun {Mathf.RadToDeg(Mathf.Asin(to.Y)):0.0} degrees up. L5 " + all.Count + " of " + _rockRoot.GetChildCount() + " rocks stand out of the gas: " + string.Join("; ", all);
    }

    /// <summary>Check of the names, measured in the picture itself: how many of them touch a hull or another name. Every corner of every ship's box and every spot of a name is looked at where it lies on the screen.</summary>
    public string NamesOver()
    {
        var names = _lines.Laid().Concat(Parts.Step >= 7 ? _linesAll.Laid() : []).Select(n => (n.ship, on: n.spots.SelectMany(p => new[] { new Vector2(1, 0), new(-1, 0), new(0, 1), new(0, -1) }.Select(o => Cam.UnprojectPosition(new Vector3(p.X, 0, p.Y) + new Vector3(o.X, 0, o.Y) * n.half))).ToArray())).ToArray(); int over = 0;
        var hulls = Ships.Where(s => s.Node.Visible).Select(s => Geometry2D.ConvexHull(Enumerable.Range(0, 8).Select(i => Cam.UnprojectPosition(s.World(new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f) * s.Kind.Size))).ToArray())).ToArray();
        foreach (var (_, on) in names) { var mine = Geometry2D.ConvexHull(on); if (hulls.Any(h => Geometry2D.IntersectPolygons(mine, h).Count > 0) || names.Any(o => o.on != on && Geometry2D.IntersectPolygons(mine, Geometry2D.ConvexHull(o.on)).Count > 0)) over++; }
        return $"{names.Length} shown, {over} over a hull or a name";
    }

    /// <summary>For the player's screen: how high a name is at least (see SpaceLines.Least), and which places on the field he can see.</summary>
    public void Readable(float least, Func<Vector3, bool> open, Func<int, float> under) { _lines.Least = _linesAll.Least = least; _lines.Open = _linesAll.Open = open; _lines.Under = _linesAll.Under = under; }
    /// <summary>The names in this picture: whose, where they lie on the field (x, z), with half their height, and how far they have faded in (0 to 1).</summary>
    public IEnumerable<(int Ship, Vector2[] Spots, float Half, float Lit)> Names() { foreach (var (node, spots, half, lit) in _lines.Laid()) yield return (_all.First(s => s.Node == node).Index, spots, half, lit); }

    readonly List<(float Worth, Vector3 At, Vector3 Colour, float Power, float Range)> _wanted = new();
    /// <summary>Real light on the hulls near a fire. The eight most important ones of the moment get one; the gas hears of all of them (SpaceField).</summary>
    public void Lamp(Vector3 p, Vector3 colour, float power, float range)
    {
        if (Parts.FireLight && power > 0.01f) _wanted.Add((power * range, p, colour, power, range));
    }

    void Hang()
    {
        _wanted.Sort((a, b) => b.Worth.CompareTo(a.Worth));
        for (int i = 0; i < _lamps.Count; i++) { var l = _lamps[i]; l.Visible = i < _wanted.Count; if (!l.Visible) continue; var w = _wanted[i]; l.Position = w.At; l.LightColor = new Color(w.Colour.X, w.Colour.Y, w.Colour.Z); l.LightEnergy = (1 - Calm) * w.Power; l.OmniRange = w.Range; }
    }

    /// <summary>Engines (check L15): a thin wavering flame each, blue-white for both sides, their light on the gas, and the wake the ship leaves in it (L20).</summary>
    void Engines(SpaceShip s)
    {
        const float U = SpaceLook.Unit; var k = s.Kind; var f = s.Forward;
        var (len, _, b) = SpaceShips.Burn(k);
        for (int i = 0; i < k.Engines.Length; i++)
        {
            var p = s.World(k.Engines[i]); float half = k.Wide[i];
            Fx.Flame(p + f * Math.Min(0.12f * U, k.Length * 0.02f), p - f * len * k.Reach[i] * U, half * U, SpaceLook.Engine * b * 0.7f, 0.13f * i + 0.31f + s.Phase); Fx.Glow(p - f * 0.15f * U, half * 3.0f * U, SpaceLook.Engine * b * 0.36f, 0.9f, 27);
        }
        var stern = s.World(new Vector3(0, 0, k.Length * 0.5f)); float w = k.Wake;
        if (Parts.FireLight) Field.Light(stern - f * len * 0.3f * U, new Vector3(0.12f, 0.46f, 1.0f) * (k.Length > 600 ? 6.0f : k.Length > 350 ? 3.2f : 4.0f), Math.Max(4.5f, w * 2.1f) * U);
        Field.Wake(s.Node.Position - f * k.Length * 0.3f, f, w * U, k.Name == "Rake" ? 0.4f : 1);
    }

    // ---------------------------------------------------------------- the target pictures' own moment (stills)

    /// <summary>The very moment of the target pictures: shells in the air, the Writ's CIWS, a muzzle flash, the hit on the Rake and her older wound (scene.js "effects"). Only the stills we lay beside them use it.</summary>
    void TargetFire()
    {
        const float U = SpaceLook.Unit; var r = SpaceLook.Rng(77); float R() => (float)r(); SpaceShip m = Ships[0], wr = Ships[1], rk = Ships[2], ws = Ships[3];
        // a place on a ship in the canvas's units: bow, up, starboard
        Vector3 At(SpaceShip s, float x, float y, float z) => s.World(new Vector3(z, y, -x) * U);
        Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * U;
        var hit = At(rk, -1.6f, 1.0f, -3.3f); var muz = At(m, 8.3f, 1.96f, -0.72f);
        void Shell(Vector3 a, Vector3 b, float t, Vector3 tint, float seed, float al = 1)
        {
            var d = (b - a).Normalized(); Vector3 p = a.Lerp(b, t), tail = a.Lerp(b, Math.Max(0, t - 0.62f));
            Fx.Trail(tail, p, 0.42f * U, 0.16f * U, tint * 0.55f + Vector3.One * 0.05f, 0.85f * al, seed, 0.55f); Fx.Streak(p - d * 3.7f * U, p, 0.05f * U, 0.115f * U, new(7.5f, 7.4f, 7.0f), al); Fx.Glow(p - d * 0.25f * U, 0.85f * U, new(0.55f, 0.55f, 0.50f), 0.5f, 0);
        }
        Vector3 On(float x, float z) => At(rk, x, 1, z); var you = SpaceLook.You; var foe = SpaceLook.Foe;
        Shell(muz, On(-2.2f, -3), 0.17f, you, 0.21f); Shell(At(m, 8.3f, 1.96f, 0.8f), On(2.6f, -3), 0.46f, you, 0.53f); Shell(At(m, 5.5f, 1.8f, -2), On(1.2f, -3.4f), 0.72f, you, 0.87f);
        Shell(At(rk, 3.77f, 0.9f, -2.9f), At(m, 4, 1.6f, 0.6f), 0.36f, foe, 0.36f); Shell(At(rk, -0.25f, 0.9f, -2.9f), At(m, -2, 1.6f, 2), 0.62f, foe, 0.64f);
        { var a = At(rk, 1.76f, 0.9f, -2.9f); Shell(a, a.Lerp(At(m, 9.5f, 0.5f, -6.5f), 1.26f), 0.93f, foe, 0.12f, 0.8f); }
        Muzzle(muz, (On(0, 0) - muz).Normalized(), 1, 1);
        { // the Writ's CIWS at the Wasp running past
            var to = ws.Node.Position; float[][] guns = { new[] { 1.9f, 0.7f, 0.6f }, new[] { -1.9f, 0.7f, 0.6f }, new[] { 1.9f, 0.7f, -0.6f } };
            foreach (var g in guns)
            {
                var a = At(wr, g[0], g[1], g[2]); var d0 = (to - a).Normalized(); float far = a.DistanceTo(to);
                for (int i = 0; i < 44; i++) { float t = (i + 0.85f * R()) / 44 * 1.12f; var d = (d0 + new Vector3(R() + R() - 1, (R() + R() - 1) * 0.6f, R() + R() - 1) * 0.0055f).Normalized(); Slug(a + d * (U + t * far), d); }
                Fx.Glow(a + d0 * 0.35f * U, 0.30f * U, new(1.5f, 1.5f, 1.35f), 1, 13); Fx.Streak(a + d0 * 0.1f * U, a + d0 * 0.75f * U, 0.09f * U, 0.02f * U, new(4, 4, 3.4f));
            }
        }
        { // the hit on the Rake
            HitAt = hit;
            HullHit(_ => hit, (m.Node.Position - hit).Normalized(), BurstWide(rk.Kind.Length), HitAge, 5);
        }
        { // an older wound on the Rake that still smokes
            var w = At(rk, -5.0f, 1.2f, -2.2f); var dr = (-rk.Forward + new Vector3(0.15f, 0.25f, 0.1f)).Normalized();
            for (int i = 0; i < 11; i++) Fx.Puff(w + dr * i * 1.05f * U + V((R() - 0.5f) * 0.175f * i, 0.12f * i, (R() - 0.5f) * 0.175f * i), (0.65f + 0.17f * i) * U, new(0.020f, 0.022f, 0.023f), 0.62f * (1 - i / 12.5f), R(), 0, 0, 27);
            Burning(w - dr * 0.2f * U, 17, 3 + HitAge, 4);
        }
    }

    /// <summary>A CIWS slug in flight (check K1): p is its tip.</summary>
    public void Slug(Vector3 p, Vector3 d, float length = SpaceWar.SlugLong, float light = 1) => Fx.Streak(p - d * length, p, 1.4f, 2.8f, new Vector3(3.6f, 3.7f, 3.4f) * light);

    /// <summary>A heavy gun has just fired (check G3): a blue-white flash of 0.15 seconds that lights gun, hull and gas, then torn grey smoke along the shot that is gone after half a second. flash 1 to 0, puff 1 to 0; size: 1 for the guns of the first four ships.</summary>
    public void Muzzle(Vector3 at, Vector3 d, float flash, float puff, float size = 1)
    {
        float U = SpaceLook.Unit * size; var p = at + d * 0.35f * U;
        if (flash > 0)
        {
            Fx.Glow(p, 2.3f * U, new Vector3(1.6f, 2.3f, 3.2f) * flash, 2.2f, 36); Fx.Streak(p, p + d * 3 * U * (0.4f + 0.6f * flash), 0.55f * U, 0.10f * U, new Vector3(5, 6, 7.5f) * flash);
            if (Parts.FireLight) Field.Light(p, new Vector3(0.62f, 0.8f, 1.0f) * 4 * flash, 6.5f * U); Lamp(p, new(0.62f, 0.8f, 1.0f), 9 * flash, 8.5f * U);
        }
        for (int i = 0; i < 5 && puff > 0; i++) // smoke, torn and drawn out along the shot, lit by the flash at first
        {
            float x = 1 - puff, run = (0.4f + 0.62f * i) * U * (0.5f + 0.8f * MathF.Sqrt(x)); int seed = (int)(at.X * 3 + at.Z * 7); var o = p + d * run + HV(seed, i) * (0.5f * U * (0.3f + x)); float r = (0.86f - 0.11f * i) * U * (0.55f + 0.6f * MathF.Sqrt(x));
            Bursts.Ball(o, r, new Vector3(0.13f, 0.135f, 0.14f) + new Vector3(0.5f, 0.68f, 0.9f) * flash, 0.8f * puff, 0, H(seed, i + 7), 0.16f + 0.55f * x, x * 0.3f);
        }
    }
}
