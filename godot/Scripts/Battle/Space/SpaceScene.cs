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
    /// <summary>How strong its flames, its jets and one piece of its trail are in this picture, and the moment of it: for the check (--space-trial steady).</summary>
    public (float At, float Flame, float Jet, (int Piece, float Strong) Trail) Burns;
    public int Index = -1; public bool InSight = true; public float Shown = 1, Flames = 1 /* as Shown, but a ship that dies lets its engines die down, not go out */, Thin = 1 /* it hangs on the pointer where it may not stand */, Power = 1, Least; /* it is shown at least so much: for an enemy that came into sight just before the battle stopped */
    /// <summary>At the beginning of a battle: it is shown standing here, not where its flight has it; so many seconds since its ring began to open; how much of it is left when it goes again.</summary>
    public Transform3D? Stands; public float Comes, Goes = 1; /// <summary>It is on its way through the ring of light, out of the battle or into it.</summary>
    public bool Leaves;
    /// <summary>How long it is drawn: metres.</summary>
    public float Long => Kind.Length * (Flight?.Scale ?? SpaceShipSize.Share);
    public Vector3 Forward => -Node.Basis.Z.Normalized();
    public Vector3 World(Vector3 local) => Node.Transform * local;
    /// <summary>Pose at a moment: it slides forward and back again at no more than its speed, so that everything in the scene moves and nothing leaves it.</summary>
    public void Pose(float t, float sway)
    {
        if (Flight != null) { Node.Visible = Flight.There(t); Node.Transform = Flight.Pose(t); return; }
        var b = Basis.FromEuler(new Vector3(0, Mathf.DegToRad(Yaw - 90 + sway * 6 * Mathf.Sin(t * 0.11f + Phase)), 0)) * new Basis(Vector3.Back, Mathf.DegToRad(-Bank - sway * 4 * Mathf.Sin(t * 0.17f + Phase * 2)));
        Node.Transform = new Transform3D(b.Scaled(Vector3.One * SpaceShipSize.Share), Home - b.Z * (sway * 600 * Mathf.Sin(t * 0.13f + Phase)));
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
    public SpaceWing Wing { get; } = new(); SpaceSorties _sorties; SpaceFlight[] _flights; public SpaceFlight[] Flights => _flights;
    public SpaceParts Parts { get; private set; } = new();
    /// <summary>Camera: degrees round the field (0 = as in the target pictures), and metres across the picture at its middle; 0 = the whole field in the picture.</summary>
    public float Turn, Across = 10000;
    /// <summary>1 in the order view: fire that stands still glows less, it would only cover the ship.</summary>
    public float Calm;
    /// <summary>How steep it looks down, in degrees: always the same in a battle, straight down only for measuring.</summary>
    public float Slant = SpaceLook.Slant;
    /// <summary>How strongly the names and the rings of the ships stand there, 0 to 1.</summary>
    public float NamedBy = 1;
    const float NearKm = 6, HighKm = 14; // how high the camera stands when the ground begins to step back (SpaceMap.StepsBack), and when it has: the fight fills the picture below the one, and above the other one sees the whole field
    /// <summary>The place on the field the camera looks at (metres; the middle at first).</summary>
    public Vector3 Look;
    public bool Painted { get; private set; }
    /// <summary>Only the place itself: no ships, lines or fire (to measure its colours).</summary>
    public void MakeBare() { _firstShips.Visible = _moreShips.Visible = _lines.Visible = _linesAll.Visible = _rim.Visible = Fx.Visible = Bursts.Visible = false; Ships.Clear(); _bare = true; } // for good: the ships do not come back
    bool _bare;
    /// <summary>Seconds of the scene's own clock.</summary>
    public float Now = 30;

    DirectionalLight3D _sun; Godot.Environment _env; MeshInstance3D _gas; SpaceBackdrop _back; SpaceBodies _bodies; Node3D _rockRoot, _speckRoot, _firstShips, _moreShips, _cloudRoot; SpaceLines _lines, _linesAll; SpaceClouds _clouds; SpaceRim _rim; SpaceSeen _seen; Node3D _more;
    readonly List<OmniLight3D> _lamps = new(); readonly List<ShaderMaterial> _rockMats = new(); SpaceBake.Shade _shade; ShaderMaterial _gasMat, _speckMat, _highMat, _dustMat; SpaceGasView _view; SpaceBehind _behind; MeshInstance3D _under; ShaderMaterial _underMat; SpacePlace _place; SpaceLog _log; float _far = 1;
    readonly List<SpaceShip> _all = new();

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
    /// <summary>One of the places as its class describes it (<see cref="SpaceMap"/>), with the four ships of the target picture.</summary>
    public void Build(string map, bool wide, string over = null, int lies = 0, string wrecks = null) => Build(Bake(SpacePlace.Field(map, wide, lies, over) with { Wrecks = string.IsNullOrEmpty(wrecks) ? [] : WreckLook.In(map, wide, wrecks) }, null), Lying(First, lies));
    /// <summary>The ships of a still where the player sees them, whichever side he comes from (<see cref="SpacePlace.Lies"/>).</summary>
    static (string, bool, float, float, float, float)[] Lying((string cls, bool you, float x, float z, float yaw, float bank)[] all, int lies) { var on = new Basis(Vector3.Up, Mathf.DegToRad(lies)); return lies == 0 ? all : all.Select(s => on * new Vector3(s.x, 0, s.z) is var at ? (s.cls, s.you, at.X, at.Z, s.yaw + lies, s.bank) : default).ToArray(); }
    /// <summary>The light test's battle, from what was worked out before.</summary>
    public void Build(Baked baked) => Build(baked, baked.Log == null ? First : null);
    /// <summary>The battle of a log; the scene's clock is the log's.</summary>
    public void Build(SpaceLog log) => Build(Bake(SpacePlace.Of(log), log), null);

    /// <summary>For the review sheet: these classes over open gas without rocks, all in one place and as the Mandate lies in the target picture; one is shown at a time (<see cref="Only"/>). No names, no lines.</summary>
    public void Build(IReadOnlyList<string> classes)
    {
        _sheet = true; foreach (string c in classes) SpaceShips.Get(c);
        Build(Bake(SpacePlace.Field() with { Rocks = [], Clouds = [], Crowd = false }, null), classes.Select(c => (c, SpaceShips.Get(c).Hand, -46f, 17f, 24f, 2f)).ToArray()); _lines.Visible = _linesAll.Visible = false;
    }
    bool _sheet; /// <summary>The card lies over the field: no ring and no name shines through it, for good.</summary>
    public void NoNames() => Named(false); /// <summary>Names, rings and bars of all ships, in or out.</summary>
    public void Named(bool on) => _lines.Visible = _linesAll.Visible = on;
    public void Only(SpaceShip one) { foreach (var s in _all) s.Node.Visible = s == one; }
    /// <summary>For the review sheet: every turret of every class turned so far from where it rests (degrees), to see that each moves as one piece and about its own middle.</summary>
    public void Swing(float degrees)
    {
        foreach (var s in _all)
        {
            var guns = s.Kind.Turrets; int n = Math.Min(guns.Length, SpaceGuns.Most); for (int g = 0; g < n; g++) { float a = Mathf.DegToRad(Math.Min(degrees, guns[g].Widest)); _gunAt[g] = new Vector4(guns[g].Pivot.X, guns[g].Pivot.Z, MathF.Cos(a), MathF.Sin(a)); _gunKick[g] = default; }
            s.Hull.Shader = SpaceLook.Shader("space_hull", "WAR"); s.Lit.Shader = SpaceLook.Shader("space_lit", "WAR"); s.Lit.Put("lamps", Enumerable.Repeat(1f, 8).ToArray()); foreach (var m in new[] { s.Hull, s.Lit }) { m.Put("gun_at", _gunAt); m.Put("gun_kick", _gunKick); m.Put("gun_n", n); }
        }
    }

    /// <summary>All of a battle's scene that takes long to work out: shadows, stone, clouds, gas, ship models.</summary>
    public sealed record Baked(SpacePlace Place, SpaceLog Log, SpaceBake.Shade Shade, SpaceBake.Skin[] Skins, SpaceBodies.Prepared Bodies, SpaceClouds.Prepared Clouds, SpaceBackdrop.Prepared Back, Vector4 Banks, Vector2 Open, ImageTexture BankMap, float BankSpan, SpaceFlight[] Flights, SpaceWar War) { public SpaceOldWrecks.Prepared Old { get; init; } }
    static readonly object OneBake = new();
    /// <summary>The place of the last battle: "Again" is the same one, and it takes ten of its twelve seconds.</summary>
    static Baked _last;
    /// <summary>How far the work on the other thread is, 0 to 1: for a loading picture.</summary>
    public static volatile float Baking;

    /// <summary>Works it out without holding the window up: the screen can say that the battle is being made ready, and builds the scene when this is done.</summary>
    public static System.Threading.Tasks.Task<Baked> BakeAway(SpaceLog log = null) => System.Threading.Tasks.Task.Run(() => SpaceWork.Works(() => Bake(() => log == null ? SpacePlace.Field() : SpacePlace.Of(log), log)));
    /// <summary>The same for a battle that has not begun yet, on the thread that asks: only what is kept, the place and the shapes of the ships. wanted: is it still? Asked between two steps; when nobody waits for this place any more, the work ends there (OperationCanceledException).</summary>
    internal static Baked BakeAhead(SpaceLog log, Func<bool> wanted) => Bake(() => SpacePlace.Of(log), log, wanted);
    /// <summary>The place a battle waits for: what is built ahead for another one ends at its next step, what is built ahead for this one goes on, whoever called it off.</summary>
    static volatile SpacePlace _needed;
    static Baked Bake(SpacePlace place, SpaceLog log) => Bake(() => place, log);
    static Baked Bake(Func<SpacePlace> lay, SpaceLog log, Func<bool> wanted = null)
    {
        bool ahead = wanted != null; SpacePlace place = null; void GoOn() { SpaceWork.GoesOn(); if (ahead && !(place != null && _needed is { } needed ? needed.Same(place) : wanted())) throw new OperationCanceledException(); }
        try {
        GoOn(); var clock = System.Diagnostics.Stopwatch.StartNew(); if (!ahead) Baking = 0; place = lay(); if (!ahead) _needed = place; long laid = clock.ElapsedMilliseconds;
        lock (OneBake) // what every battle shares is kept, and one bake at a time fills it
        {
            GoOn(); var said = new System.Text.StringBuilder($"{place.Map.Title} ready after stones {laid}"); void Say(string what) { said.Append($" {what} {clock.ElapsedMilliseconds}"); GoOn(); Baking = what switch { "gas" => 0.2f, "sky" => 0.3f, "ships" => 0.4f, "rocks" => 0.9f, "clouds" => 0.97f, _ => 1 }; }
            SpaceLook.Under(place.Sun, place.Gas, place.Radius); _ = SpaceLook.GasMap; _ = SpaceLook.Noise; _ = SpaceBurst.Billows; Say("gas"); var kept = _last != null && _last.Place.Same(place) ? _last : null;
            if (kept == null)
            {
                var back = Sky(null); Say("sky"); SpaceRocks.Prepare(place.Rocks); SpaceBake.Shade shade; SpaceBake.Skin[] skins = []; SpaceBodies.Prepared bodies = null;
                if (place.Rocks.Count > 0) (shade, skins) = SpaceBake.Rocks(place.Rocks); else shade = null; if (shade == null || place.Strewn.Any()) { bodies = SpaceBodies.Prepare(place.Bodies, place.Strewn); shade ??= bodies.Shade; } Say("rocks");
                var gas = place.Gas ?? new GasLook { Open = 1 }; float size = 0.0014f / Math.Max(0.1f, gas.Banks); var piece = new Vector2(gas.Seed * 0.377f % 1, gas.Seed * 0.713f % 1);
                var had = _last is { } l && l.Place.Map.Id == place.Map.Id && l.Place.Wide == place.Wide && l.Place.Sun.Way == place.Sun.Way ? l.Clouds : null; var ink = place.Map.Veiled.Dyed(place.Dye); // the same place over another world: only its colours are new
                var dusk = place.Map.Dusk(place.Sky); var clouds = SpaceClouds.Prepare(place.Clouds, place.Sun.Way, place.Gas, had?.Veils is { } veils ? veils with { Ink = ink } : SpaceVeils.Paint([.. place.Map.Veils()], ink, place.Sun.Way, place.Wide), had, place.Map.DuskOnClouds(place.Sky)); shade = SpaceBake.Night(SpaceClouds.Shadows(clouds, place.Sun.Way, shade), place.Map.Night(place.Sky), place.Sun.Way); shade = SpaceBake.Dusk(shade, dusk, place.Sun.Way);
                var lies = SpaceLook.Banks(gas, size, piece, place.Radius); kept = new Baked(place, null, shade, skins, bodies, clouds, back, new Vector4(size, piece.X, piece.Y, 0), new Vector2(lies.Open, Math.Max(0.01f, gas.Shore)), lies.Map, lies.Span, null, null); Say("clouds"); _last = kept;
            }
            else if (kept.Place.Over != place.Over) { _last = kept = kept with { Place = place, Back = Sky(kept.Back) }; Say("sky"); }
            SpaceBackdrop.Prepared Sky(SpaceBackdrop.Prepared had) { var sky = new SpaceSky(place.Sun.Over(-place.SkyLies)) { Gas = place.Gas, Over = place.Over }; place.Map.Sky(sky); SpaceHome.Dress(sky, place.Over); sky.Turn(place.SkyLies); return SpaceBackdrop.Prepare(sky, had); }
            foreach (string c in (log != null ? log.Units.Select(s => s.Class) : First.Concat(More).Select(s => s.cls)).Concat(place.Wrecks.Select(w => w.Class))) SpaceShips.Get(c); var old = SpaceOldWrecks.Prepare(place.Wrecks); if (log != null) SpaceStruck.Prepare(); Say("ships"); if (ahead) { GD.Print($"{said} ms, ahead of the battle"); return kept; }
            var flights = log?.Units.Select((_, i) => new SpaceFlight(log, i)).ToArray(); if (log != null) _ = new SpaceLevels(log, flights, log.Units.Select(s => SpaceShips.Get(s.Class).Size).ToArray(), place.Top); var war = log == null ? null : new SpaceWar(log, flights, log.Units.Select(s => SpaceShips.Get(s.Class)).ToArray(), (kept.Bodies?.Scars ?? new SpaceScars([])).With(SpaceRocks.Solid(place.Rocks).Concat(SpaceOldWrecks.Plates(place.Wrecks, place.Sun.Way)))); Say("fight"); GD.Print(said + " ms");
            return kept with { Place = place, Log = log, Flights = flights, War = war, Old = old };
        }
        } finally { if (!ahead) _needed = null; }
    }

    void Build(Baked baked, (string cls, bool you, float x, float z, float yaw, float bank)[] first) { foreach (string _ in Raise(baked, first)) { } }

    /// <summary>The same piece by piece, for a screen that must not stand still meanwhile: between two pieces it can draw a picture of its own.</summary>
    public IEnumerable<string> Raise(Baked baked, SpaceParts parts) => Raise(baked, baked.Log == null ? First : null, parts);
    /// <summary>Every shader a battle draws with: each takes the graphics driver a tenth of a second or more the first time, so a loading screen asks for them one by one.</summary>
    public static readonly (string Name, string[] Without)[] Shaders = [("space_hull", []), ("space_lit", []), ("space_hull", ["WAR"]), ("space_lit", ["WAR"]), ("space_hull", ["WAR", "WRECK"]), ("space_lit", ["WRECK"]), ("space_sky", []), ("space_star", []), ("space_planet", ["CLOUDS", "AIR"]), ("space_planet", []), ("space_gas", []), ("space_rock", []), ("space_speck", []), ("space_speck", ["HIGH"]), ("space_rim", []), ("space_front", []), ("space_clouds", []), ("space_clouds_half", []), ("space_cloud_show", []), ("space_half_sky", []), ("space_field", []), ("space_wake", []), ("space_burst", []), ("space_fx", []), ("space_line", []), ("space_word", []), ("space_ink", [])];
    static RenderingServer.ShadowQuality? _soft;
    /// <summary>How soft the engine draws shadows. Said only when it changes: Godot 4.7.1 throws away whatever the graphics chip has made ready for any shader each time it is told, the same thing again too, and the second battle of an evening waited for all of it once more.</summary>
    internal static void SoftShadows(RenderingServer.ShadowQuality quality) { if (_soft == quality) return; _soft = quality; RenderingServer.DirectionalSoftShadowFilterSetQuality(quality); }
    IEnumerable<string> Raise(Baked baked, (string cls, bool you, float x, float z, float yaw, float bank)[] first, SpaceParts parts = null)
    {
        var place = _place = baked.Place; Planets = [.. baked.Back.Globes.Select(g => (g.Planet.At, g.Planet.Radius))]; var log = _log = baked.Log; if (log != null) Now = 0;
        Cam = new Camera3D { Fov = SpaceLook.Fov, Current = true, CullMask = ~SpaceBehind.Layer & 0xFFFFF }; AddChild(Cam);
        bool compat = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility"; // the other modes get the tone curve from the shaders (space_common.gdshaderinc, STORE)
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Disabled, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = compat ? Godot.Environment.ToneMapper.Reinhardt : Godot.Environment.ToneMapper.Linear, TonemapWhite = SpaceLook.White, TonemapExposure = compat ? 0.94f : 0.5f,
        };
        AddChild(new WorldEnvironment { Environment = _env });
        _sun = new DirectionalLight3D { LightEnergy = 1, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, ShadowBias = 0.06f, ShadowNormalBias = 0.8f, ShadowBlur = 4f, DirectionalShadowFadeStart = 1, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly };
        AddChild(Wing); AddChild(_sun); _sun.LookAtFromPosition(Vector3.Zero, -place.Sun.Way, Vector3.Up);
        SoftShadows(RenderingServer.ShadowQuality.SoftMedium); RenderingServer.DirectionalShadowAtlasSetSize(4096, true);
        AddChild(Field = new SpaceField(SpaceLook.SpanOf(place.Radius), place.Map.Furrow > 0) { Low = GasY }); AddChild(_back = new SpaceBackdrop(baked.Back)); AddChild(_behind = new SpaceBehind()); _back.Hang(_behind, place.Gas != null); yield return "sky";

        AddChild(_view = new SpaceGasView()); _gasMat = new ShaderMaterial { RenderPriority = -70 };
        _gas = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(120000, 120000), SubdivideDepth = 24, SubdivideWidth = 24 }, Layers = 2, MaterialOverride = _gasMat, Position = new Vector3(0, GasY, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true };
        AddChild(_gas); _under = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 2 }, MaterialOverride = _underMat = new ShaderMaterial { RenderPriority = -72 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, IgnoreOcclusionCulling = true, CustomAabb = new Aabb(Vector3.One * -4e5f, Vector3.One * 8e5f) }; AddChild(_under);

        AddChild(_rockRoot = new Node3D()); var rocks = place.Rocks; var skins = baked.Skins; _shade = baked.Shade; _banks = baked.Banks; _open = baked.Open; _bankMap = baked.BankMap; _bankSpan = baked.BankSpan;
        for (int i = 0; i < rocks.Count; i++)
        {
            var m = new ShaderMaterial(); _rockMats.Add(m); m.Put("stone_map", skins[i].Stone); m.Put("stone_light", skins[i].Light); m.Put("stone_px", skins[i].Stone.GetWidth()); m.Put("middle", rocks[i].At); m.Put("stone", SpaceRocks.Tone(rocks[i].Size));
            _rockRoot.AddChild(new MeshInstance3D { Mesh = SpaceRocks.Mesh(rocks[i]), Transform = SpaceRocks.Place(rocks[i]), MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); // its shadows are finished
            yield return "a rock";
        }
        if (baked.Bodies != null) { AddChild(_bodies = new SpaceBodies(baked.Bodies)); if (place.Map.Furrow > 0) foreach (var m in _bodies.Mats) m.Put("furrow", 1f); yield return "bodies"; }
        foreach (string piece in Remember(place.Wrecks, baked.Old)) yield return piece;
        AddChild(_firstShips = new Node3D()); AddChild(_moreShips = new Node3D());
        AddChild(_lines = new SpaceLines()); AddChild(_linesAll = new SpaceLines());
        if (log != null) { _war = baked.War; if (log.Crafts.Length > 0) { _flights = baked.Flights; _sorties = new SpaceSorties(log, _flights, log.Units.Select(s => SpaceShips.Get(s.Class)).ToArray(), _war, Wing.All.Add); Wing.Extra = t => _sorties.Draw(this, t); } for (int i = 0; i < log.Ships.Length; i++) { Enter(log, i, baked.Flights[i]); yield return "ship " + log.Ships[i].Class; } }
        else
        {
            foreach (var s in first) Enter(s, _firstShips, _lines);
            if (place.Crowd) foreach (var s in More) Enter(s, _moreShips, _linesAll);
        }
        if (log is not { Live: true } && _all.Find(s => s.You && s.Kind.Name == "Writ") is SpaceShip writ) _lines.Reach(writ.Node, "CIWS", true, 1700);

        _speckMat = new ShaderMaterial(); AddChild(_speckRoot = new Node3D());
        float deck = log == null ? 0 : _all.Max(s => s.Kind.Size.Y) / 2 + 40; // ships fly through here: a pebble lies over or under their way, never on it
        bool Taken(Vector3 p) => log != null ? Math.Abs(p.Y) < deck || rocks.Any(q => new Vector2(p.X - q.At.X * SpaceLook.Unit, p.Z - q.At.Z * SpaceLook.Unit).Length() < q.R * SpaceLook.Unit * 0.8f) : _all.Any(s => { var e = p - s.Home; float a = Math.Clamp(e.Dot(s.Forward), -s.Kind.Length * 0.55f, s.Kind.Length * 0.55f); return (e - s.Forward * a).Length() < s.Kind.Length * 0.16f + 160; });
        var few = place.Specks; if ((place.Strewn.Count == 0 || place.Map.Rocks.Count > 0) && place.Map.Pebbles) foreach (var m in SpaceRocks.Specks(_speckMat, Taken, GasY, few.near, few.reach, place.Map.High == null ? few.dense : few.dense * 0.85f, few.upTo, few.scale, place.Map.Mixed)) { _pebbles.Add(m); _speckRoot.AddChild(m.Node); }
        _highMat = new ShaderMaterial(); if (place.Map.High is { } high) { foreach (var m in SpaceRocks.High(_highMat, place.Radius, high.Dense, place.Map.Mixed)) { _pebbles.Add(m); _speckRoot.AddChild(m.Node); } _highMat.Put("stone", high.Colour); _highMat.Put("night", place.Map.Night(place.Sky) != null ? 1f : 0f); }
        _speckRoot.AddChild(new SpaceDust(_dustMat = new ShaderMaterial { RenderPriority = 2 }, place.Radius, place.Map.Dust));
        yield return "specks";

        AddChild(_cloudRoot = _clouds = new SpaceClouds(baked.Clouds, Cam, _behind, (place.Map.Under.Much, place.Sky * place.Map.Under.Shines))); _clouds.Over.ToArray().CopyTo(_cloudAt, 0); if (place.Map.Furrow > 0) foreach (var m in _clouds.Told) m.Put("roads", 1f); yield return "clouds";
        AddChild(_rim = new SpaceRim(place.Radius)); AddChild(Bursts = new SpaceBurst(place.Sun)); AddChild(Fx = new SpaceFx(place.Sun)); if (_clouds.Mats.Count > 0) Bursts.Deep = Fx.Deep = p => _clouds.Deep(p, Cam.GlobalPosition); yield return "fire";
        for (int i = 0; i < 8; i++) { var l = new OmniLight3D { Visible = false, ShadowEnabled = false, OmniAttenuation = 0, LightCullMask = 1 }; _lamps.Add(l); AddChild(l); } // without a fall-off of their own (lamp_falls makes it); they do not reach the gas (layer 2): it hears of fire through SpaceField, and asking every spot of it about eight lamps costs time
        _seen = new SpaceSeen { Cam = Cam, Sky = place.Sky, Sun = place.Sun, Gas = place.Gas, Radius = place.Radius, Wide = place.Wide, Small = _behind, Ball = _back.Ball, Bodies = place.Bodies, Over = PlanetLook.Of(place.Over) }; AddChild(_more = new Node3D()); place.Map.More(_more, _seen); if (_bodies != null && place.Map.Silted(_seen.Over) is { } silt) foreach (var m in _bodies.Mats) m.Put("silt", silt); if (_bodies != null && _seen.Films.Count > 0) _bodies.Film(_seen.Films); if (_behind.Used) _behind.TakeLow(_more); if (log == null) Fight = new SpaceFight(this, _moreShips);
        if (_war != null) { AddChild(_struck = new SpaceStruck(_war.Stones, _bodies, _seen)); yield return "marks"; }
        yield return "lamps"; Set(parts ?? new SpaceParts());
    }
    readonly Vector4[] _cloudAt = new Vector4[8]; Vector4 _banks; Vector2 _open; ImageTexture _bankMap; float _bankSpan;
    /// <summary>Lamps for the dead on the wreck that lies nearest to this place.</summary>
    public void Roll(Vector3 place, int names, System.Func<int> read) { if (SpaceRoll.On(_seen, place, names, read) is { } roll) _more.AddChild(Rolled = roll); } /// <summary>For the check: the lamps on the wreck of the dead.</summary>
    public SpaceRoll Rolled { get; private set; }
    float GasY => -(_place.Gas?.Low ?? 150);
    /// <summary>The field's radius in metres.</summary>
    public float Radius => _place.Radius;
    /// <summary>The place this battle is fought in.</summary>
    public SpaceMap Map => _place.Map; /// <summary>The planets far below, as real balls: where, and how big.</summary>
    public (Vector3 At, float Radius)[] Planets { get; private set; } = [];
    /// <summary>Every material that asks the shared includes for the gas, the shadows or the light of fire.</summary>
    IEnumerable<ShaderMaterial> Grounded => _rockMats.Concat(_bodies?.Mats ?? []).Append(_gasMat).Append(_view.Mat).Append(_speckMat).Append(_highMat).Append(_dustMat).Concat(_clouds.Told).Concat(_seen.Dressed);

    const string Beside = "made ready beside";
    /// <summary>After this piece of the loading a picture has to be drawn, before the next one is done.</summary>
    public static bool Draws(string piece) => piece is Beside or "the empty picture" or "nothing drawn" || piece.StartsWith("first: ", StringComparison.Ordinal) || piece.StartsWith("again: ", StringComparison.Ordinal);

    /// <summary>Draws everything the battle will ever draw once, in few pieces a picture and very small, so that no picture of the battle has to wait until the graphics chip is ready for something new. The caller hides it behind its own picture.</summary>
    public IEnumerable<string> Warm()
    {
        var vp = GetViewport(); Advance(0); vp.Scaling3DScale = 0.1f; var pieces = _wreckage.SelectMany(w => w.Half).Concat(_all.Select(s => s.Node)).Concat(_back.Pieces.Select(p => p.Node)).Concat(new Node3D[] { _gas, _under, _rim, _rockRoot, _oldRoot, _bodies, _struck, _more, _speckRoot, _cloudRoot, _lines, Fx, Bursts }.Where(n => n != null)).Select(n => (Node: n, Was: n.Visible)).ToArray();
        // first everything is there but nothing in the picture: then the engine makes ready what it needs for each piece on other threads, and the loading picture goes on meanwhile; where nothing is new to the chip (the second battle of an evening) nobody waits for it
        foreach (var (n, _) in pieces) n.Visible = false; var pose = Cam.Transform; Cam.Position = Vector3.Up * 1e6f; Cam.LookAt(Vector3.Up * 2e6f, Vector3.Right); Visible = true; ulong had = New(); yield return "the empty picture";
        for (int i = 0; i < pieces.Length; i++) { pieces[i].Node.Visible = true; if (i % 4 == 3) yield return Beside; } for (int i = 0; i < 30 && (i < 3 || New() != had); i++) yield return Beside;
        Cam.Transform = pose; foreach (var (n, _) in pieces) n.Visible = false; yield return "nothing drawn";
        // then drawn: twice as many in the next picture as in the last one, as long as nothing was new to the chip; one by one where something is
        for (int from = 0, many = 1; from < pieces.Length;)
        {
            var now = pieces.Skip(from).Take(many).ToArray(); had = New();
            foreach (var (n, _) in now)
            {
                if (n == Fx) { Fx.Begin(Now); var a = Look + Vector3.Up * 50; Fx.Trail(a, a + Vector3.Right * 500, 15, 6, Vector3.One, 1, 0.5f, 1); Fx.Streak(a, a + Vector3.Right * 300, 3, 5, Vector3.One); Fx.Glow(a, 200, Vector3.One, 1, 0); Fx.Puff(a, 100, Vector3.One, 1, 0.5f, 1, 1, 8); Fx.End(); }
                if (n == Bursts) { Bursts.Begin(); Bursts.Ball(Look + Vector3.Up * 50, 200, Vector3.One, 1, 1, 0.5f); Bursts.End(Cam.GlobalPosition, 1080 / (2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)))); }
                n.Visible = true;
            }
            string what = string.Join(", ", now.Select(p => What(p.Node)).Distinct()); yield return "first: " + what; bool fresh = New() != had; if (fresh) yield return "again: " + what;
            foreach (var (n, _) in now) n.Visible = false; from += many; many = fresh ? 1 : Math.Min(16, many * 2);
        }
        static ulong New() => RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw) + RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization);
        string What(Node3D n) => n == _gas || n == _under ? "gas" : n == _rim ? "edge" : n == _rockRoot ? "rocks" : n == _oldRoot ? "old wrecks" : n == _speckRoot ? "specks" : n == _cloudRoot ? "cloud" : n == _bodies ? "bodies" : n == _struck ? "marks" : n == _more ? "the place's own" : n.GetParent() == _back ? "sky" : n == _lines ? "lines" : n == Fx ? "fire" : n == Bursts ? "bursts" : "a ship";
        foreach (var (n, was) in pieces) n.Visible = was; vp.Scaling3DScale = Parts.Sharp;
    }

    /// <summary>The nearest place to this one where no body of the place is in a ship's way (stills only: in a battle the rules say where ships are).</summary>
    Vector3 Free(Vector3 at, float length) { for (int i = 0; i < 400; i++) { float a = i * 2.4f, far = 130 * MathF.Sqrt(i); var p = at + new Vector3(far * MathF.Cos(a), 0, far * MathF.Sin(a)); if (_place.Bodies.All(b => new Vector2(p.X - b.At.X, p.Z - b.At.Z).Length() > b.Size * Math.Max(b.Stretch.X, b.Stretch.Z) * (b.Skin == null ? 1 : b.Form.Radius) + length * 0.6f)) return p; } return at; }

    void Enter((string cls, bool you, float x, float z, float yaw, float bank) s, Node3D root, SpaceLines lines)
    {
        var k = SpaceShips.Get(s.cls); var ship = new SpaceShip { Kind = k, You = s.you, Node = SpaceShips.Spawn(k), Yaw = s.yaw, Bank = s.bank, Home = Free(new Vector3(s.x, 0, s.z) * SpaceLook.Unit, k.Length), Phase = _all.Count * 1.7f };
        Join(ship, root, lines);
    }

    /// <summary>In the order view yours are blue, enemies orange (check O3).</summary>
    static Vector3 GreyAs(bool you) => you ? new(0.50f, 0.95f, 1.75f) : new(1.85f, 0.72f, 0.36f);
    /// <summary>How much lighter a hull is while the battle stands still: so much for the longest, up to two and a half times as much for the smallest, which cover the fewest dots.</summary>
    public float StandsLit; float Lighter(SpaceShips.Kind k) => StandsLit * (1 + 1.5f * Math.Clamp(MathF.Log(Big / k.Length) / MathF.Log(Big / Little), 0, 1)); const float Big = 1500, Little = 200; // metres; the biggest ships are longer than that and count as if they were not
    /// <summary>A ship of a log. Its engines burn by themselves, so it needs materials of its own.</summary>
    void Enter(SpaceLog log, int i, SpaceFlight flight)
    {
        var s = log.Ships[i]; var k = SpaceShips.Get(s.Class); var hull = (ShaderMaterial)k.Hull.Duplicate(); var lit = (ShaderMaterial)k.Lit.Duplicate();
        lit.Put("long_half", k.Length / SpaceLook.Unit / 2); SpaceLamps.Fit(k, hull); hull.Put("coil", k.Coil); hull.Put("coil_flat", k.Flat ? 1f : 0f); foreach (var m in new[] { hull, lit }) { m.Put("grey_as", GreyAs(s.Hand)); m.Put("of_ship", 1f); } hull.Put("stands_lit", Lighter(k));
        var ship = new SpaceShip { Kind = k, You = s.Hand, Hull = hull, Lit = lit, Node = SpaceShips.Spawn(k, hull, lit), Flight = flight, Index = i, Phase = i * 1.7f }; Join(ship, _firstShips, _lines); MakeWreckage(ship);
    }

    /// <summary>Metres from a ship's middle to the broken ring round it.</summary>
    public static float SideRing(SpaceShip s) => s.Long * 0.57f + RingOff; public const float RingOff = 70;

    void Join(SpaceShip ship, Node3D root, SpaceLines lines)
    {
        var k = ship.Kind; ship.Hull ??= k.Hull; ship.Lit ??= k.Lit; root.AddChild(ship.Node); ship.Pose(0, 0); _all.Add(ship);
        lines.Ship(ship.Node, k.Name, ship.You, k.Length * 0.57f + RingOff, k.Length > 600 ? 1 : 0.8f, k.Length > 600);
    }

    // ---------------------------------------------------------------- what is on

    public void Set(SpaceParts p)
    {
        Parts = p; int n = p.Step; var vp = GetViewport();
        bool dots = p.Dots, fire = p.FireLight && n >= 4, gas = p.Gas && n >= 2, shade = p.Shadows && n >= 3;
        string[] Off(params (bool off, string name)[] q) => q.Where(x => x.off).Select(x => x.name).ToArray();
        _gasMat.Shader = SpaceLook.Shader("space_gas", Off((!dots, "NO_DOTS"))); _underMat.Shader = SpaceLook.Shader("space_behind", Off((!dots, "NO_DOTS"))); _view.Mat.Shader = SpaceLook.Shader("space_gas_view", Off((!gas, "NO_GAS"), (!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE")));
        foreach (var m in _rockMats) { m.Shader = SpaceLook.Shader("space_rock", Off((!gas, "NO_GAS"), (!dots, "NO_DOTS"), (!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"))); }
        _speckMat.Shader = SpaceLook.Shader("space_speck", Off((!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"))); _highMat.Shader = SpaceLook.Shader("space_speck", Off((!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE"), (true, "HIGH"))); _dustMat.Shader = SpaceLook.Shader("space_dust", Off((!fire, "NO_FIRE_LIGHT"), (!shade, "NO_SHADE")));
        _clouds.Set(Off((!dots, "NO_DOTS"), (!fire, "NO_FIRE_LIGHT")));
        foreach (var q in _all) { bool war = q.Flight != null; q.Hull.Shader = SpaceLook.Shader("space_hull", Off((!shade, "NO_SHADE"), (war, "WAR"))); if (war) q.Lit.Shader = SpaceLook.Shader("space_lit", "WAR"); }
        foreach (var w in _wreckage) for (int h = 0; h < 2; h++) { w.Hull[h].Shader = SpaceLook.Shader("space_hull", Off((!shade, "NO_SHADE"), (true, "WAR"), (true, "WRECK"))); w.Lit[h].Shader = SpaceLook.Shader("space_lit", "WRECK"); }
        DressOld(shade); foreach (var ship in _all) { Suit(ship.Hull, ship.Kind); if (ship.Flight != null && !ship.Kind.Hand && ship.Kind.Name is not ("Rake" or "Wasp")) Faint(ship.Hull, 0.6f); /* the two Paul approved stay as they are */ } foreach (var w in _wreckage) foreach (var h in w.Hull) { Suit(h, w.S.Kind); Faint(h, 1); h.Put("wreck_sky", w.S.Kind.Hand ? 1.35f : 4.6f); /* a living ship of the Collective is dark on purpose (Suit); its wreck, turned out of the sun, was a hole in the picture. Cold, both sides are the same grey */ } foreach (var m in Grounded) Dress(m); _seen.Dresser = Dress;
        // the veils lie far below: there are some even where there is no gas sheet
        var veils = _place.Gas is { } g ? g.VeilColour ?? g.Middle : Vector3.Zero; _view.Tell(_back.Mats); _view.Mat.Put("veil", new Vector4(veils.X, veils.Y, veils.Z, _place.Gas?.Veils ?? 0)); foreach (var m in _back.Mats) { m.Put("sun_dir", _place.Sun.Way); m.Put("sun_colour", _place.Sun.Colour * _place.Sun.Strength); }
        bool told = n >= 4 && (fire || gas); if (!told) { Field.Begin(); Field.End(); } // no ships, no fire: the gas is told once that nothing happens over it
        Field.RenderTargetUpdateMode = told ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Once;
        _speckRoot.Visible = n >= 2 && p.Specks; _rockRoot.Visible = n >= 3; _rim.Visible = n >= 4 && (_place.Crowd || _log != null) && !_sheet; _firstShips.Visible = n >= 4; _lines.Visible = n >= 4 && !_sheet; _moreShips.Visible = _linesAll.Visible = n >= 7; _cloudRoot.Visible = n >= 6; _gas.Visible = _place.Gas != null && gas; _under.Visible = !_gas.Visible && n >= 1 && _behind.Used; _back.Visible = n >= 1; if (_bodies != null) _bodies.Visible = n >= 3; _more.Visible = n >= 3; Fx.Visible = n >= 4;
        _sun.ShadowEnabled = n >= 3 && p.Shadows;
        bool glow = n >= 5 && p.Glow; _env.GlowEnabled = glow;
        Smooth();
        vp.Scaling3DScale = p.Sharp;
        Ships.Clear(); if (n >= 4) Ships.AddRange(n >= 7 || _log != null || _sheet ? _all : _all.Take(4));
        foreach (var l in _lamps) l.Visible = false;
        bool compat = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        // the glow: a tight one round every light and a wide weak one (scene.js: three widths, 0.10, 0.13, 0.16)
        _env.GlowNormalized = false; _env.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive; _env.GlowIntensity = compat ? 0.55f : 0.75f; _env.GlowStrength = 1.0f; _env.GlowBloom = 0; _env.GlowHdrThreshold = compat ? 0.78f : 1.0f; _env.GlowHdrScale = 2; _env.GlowHdrLuminanceCap = 12;
        for (int i = 0; i < 7; i++) _env.SetGlowLevel(i, i switch { 0 => 0.6f, 1 => 0.8f, 2 => 0.9f, 3 => 0.8f, 4 => 0.6f, _ => 0f });
    }

    /// <summary>The drawing software of our test machines knows one look or four, never two. Asked for two it draws, but the picture's depth is lost: clouds are painted over whatever hangs before them. Every graphics chip knows two.</summary>
    static readonly bool NoTwo = RenderingServer.GetVideoAdapterName().Contains("llvmpipe");
    /// <summary>Four looks at every edge; on a screen as fine as 2,560 by 1,440 two are enough, the points are too small to tell, and a place full of stone is drawn a fifth faster.</summary>
    void Smooth() { var px = Size() * Parts.Sharp; var want = Parts.Step < 5 || !Parts.Edges ? Viewport.Msaa.Disabled : px.X * px.Y > 2.5e6f && !NoTwo ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Msaa4X; var vp = GetViewport(); if (vp.Msaa3D != want) vp.Msaa3D = want; }

    /// <summary>What everything that asks the shared includes has to know of this place.</summary>
    void Dress(ShaderMaterial m)
    {
        const float U = SpaceLook.Unit; SpaceLook.Common(m, _place.Sun, _place.Gas); Shaded(m); _view.Tell([m]); m.Put("field_map", Field.GetTexture()); m.Put("field_span", Field.Span / U); m.Put("field_edge", (_place.Crowd || _log != null || !_place.Target ? Radius : 60000) / U);
        m.Put("cloud_at", _cloudAt); m.Put("cloud_n", Parts.Step >= 6 ? _clouds.Mats.Count : 0); m.Put("gas_banks", _banks); m.Put("gas_open", _open); m.Put("gas_shoals", _place.Gas?.Shoals ?? 0); m.Put("gas_surf", _place.Gas?.Surf ?? 0); m.Put("gas_sunk", _place.Gas?.Sunk ?? Vector3.One); m.Put("bank_map", _bankMap); m.Put("bank_span", _bankSpan);
    }
    void Shaded(ShaderMaterial m) { m.Put("shade_map", _shade.Light); m.Put("shade_top", _shade.Top); if (_shade.Clouds != null) m.Put("shade_clouds", _shade.Clouds); m.Put("shade_span", Field.Span / SpaceLook.Unit); m.Put("shade_high", SpaceBake.TopHigh); bool dusky = _place.Map.Dusk(_place.Sky) != null; m.Put("dusky", dusky ? 1f : 0f); m.Put("dark_steps", dusky ? 2f : 1f); var night = _place.Map.StonesAtNight; m.Put("at_night", night.Own); m.Put("sky_at_night", night.Sky); }
    /// <summary>A weak light on the side of a hull that the sun does not reach, most of it along its edges: the place's moon, everywhere else the glow of the place itself. Without it a living ship of the Collective that turned its side to the player was as black as a wreck.</summary>
    void Faint(ShaderMaterial m, float part)
    {
        var (ink, from) = _place.Map.Faint; var sun = _place.Sun; var air = (sun.Above + sun.Below) / 2; bool moon = ink != Vector3.Zero;
        m.Put("moon_ink", part * (moon ? ink : air * (0.34f / (0.3f * air.X + 0.6f * air.Y + 0.1f * air.Z)))); m.Put("moon_way", (moon ? _place.Sky * from : new Vector3(-sun.Way.X, 0.55f, -sun.Way.Z)).Normalized());
    }

    /// <summary>A hull takes the sun of the place, and the weak light from sky and gas as much as its side does in the target pictures.</summary>
    void Suit(ShaderMaterial m, SpaceShips.Kind kind)
    {
        bool hand = kind.Hand; float small = SpaceForm.Soft(560, 300, kind.Length); // in a planet's shadow a small hull has few lamps and few pixels: it needs more of the ring's light than a big one to be found at once
        float sky = 1.25f * (hand ? 2.1f : 0.62f); var sun = _place.Sun; Shaded(m); m.Put("sun_dir", sun.Way); m.Put("sun_colour", sun.Colour * sun.Strength); m.Put("sky_light", (sun.Above + sun.Back * 0.5f) * sky); m.Put("gas_light", (sun.Below + sun.Back) * sky); m.Put("from_ring", hand ? 0.4f + 0.9f * small : 1.5f + 0.9f * small); m.Put("gas_y", GasY / SpaceLook.Unit);
        var air = (sun.Above + sun.Below) / 2; m.Put("fog_colour", air * (0.040f / (0.3f * air.X + 0.6f * air.Y + 0.1f * air.Z))); // far away a hull pales into the light of ITS place, everywhere as bright as in the first one: until now that was the green of The Shallows everywhere
    }

    /// <summary>For the checks: hulls in one flat colour each (red, green, violet, yellow in the order the ships came in), full where the plate faces the sun, a quarter where it is only grazed, a twelfth where it
    /// looks away, and nothing else, on black.</summary>
    public void Paint(bool flames = false)
    {
        Painted = true; Vector3[] c = [new(1, 0, 0), new(0, 1, 0), new(1, 0, 1), new(1, 1, 0)]; _env.GlowEnabled = false; _gas.Visible = _under.Visible = _back.Visible = _more.Visible = _rim.Visible = _rockRoot.Visible = _speckRoot.Visible = _lines.Visible = _linesAll.Visible = _cloudRoot.Visible = Bursts.Visible = false; if (_bodies != null) _bodies.Visible = false; Fx.Visible = flames;
        for (int i = 0; i < _all.Count; i++) { var m = new ShaderMaterial { Shader = SpaceLook.Shader("space_paint") }; m.Put("colour", c[i % c.Length]); foreach (var n in _all[i].Node.GetChildren()) if (n is GeometryInstance3D g) g.MaterialOverride = m; }
    }

    /// <summary>For the checks: only the thick cloud, white where it hides everything, on black.</summary>
    public void PaintCloud() { Paint(); _firstShips.Visible = _moreShips.Visible = false; _cloudRoot.Visible = true; _clouds.White(); }

    /// <summary>When the scene leaves, the screen's own settings go back to what the game had.</summary>
    public override void _ExitTree() { var vp = GetViewport(); vp.Msaa3D = Viewport.Msaa.Disabled; vp.Scaling3DScale = 1; }

    // ---------------------------------------------------------------- every picture

    /// <summary>Lets the scene's clock run and draws the moment. frozen: the ships lie exactly as in the target pictures (stills). eye: seconds since the last picture for the player, when they are not the battle's (it stands still, the camera does not).</summary>
    public void Advance(float dt, bool frozen = false, float eye = -1)
    {
        if (eye < 0) eye = dt; Now += dt; Place(); Smooth(); float t = Now;
        float dot = Math.Max(2, MathF.Round(2 * Wide / 1920f * Parts.Sharp)); foreach (var m in Grounded) { m.Put("dot_size", _behind.Mats.Contains(m) ? 1 : dot); m.Put("drift", t * (_place.Gas?.Drift ?? 1)); } _bodies?.Dots(dot);
        if (_place.Map.Quieter < 1) { float quiet = Mathf.Lerp(1, _place.Map.Quieter, NamedBy); foreach (var m in _back.Mats) m.Put("quiet", quiet); foreach (var m in _seen.Dressed) m.Put("quiet", quiet); }
        if (_place.Map.DeadSteel > 0) { float dead = _place.Map.DeadSteel * NamedBy, near = dead * Mathf.Lerp(0.35f, 1, Mathf.SmoothStep(3, 7, Cam.Position.Y / 1000)); foreach (var m in _seen.Dressed) m.Put("dead", dead); foreach (var m in _bodies?.Mats ?? []) m.Put("dead", near); }
        if (_place.Map.StepsBack < 1) { float back = Mathf.Lerp(1, _place.Map.StepsBack, NamedBy * Mathf.SmoothStep(NearKm, HighKm, Cam.Position.Y / 1000)); foreach (var m in _seen.Dressed.Concat(_bodies?.Mats ?? [])) m.Put("steps_back", back); }
        float point = Math.Max(1, MathF.Round(Size().Y * Parts.Sharp / 950)); foreach (var m in _back.Mats) if (!_behind.Mats.Contains(m)) { m.Put("dot_size", dot); m.Put("point", point); } _back.Follow(Cam.Position); _behind.Follow(Cam, Size() * Parts.Sharp, dot); _underMat.Put("dot_size", dot); foreach (var m in new[] { _gasMat, _underMat }) { m.Put("behind_view", _behind.GetTexture()); m.Put("behind_px", (Vector2)_behind.Size * dot); } _view.Follow(Cam, Size() * Parts.Sharp, dot, Grounded.Concat(_back.Mats)); _dustMat.Put("point", point); _dustMat.Put("focus", _far / SpaceLook.Unit); _seen.Pixels = Size() * Parts.Sharp; _seen.Dot = dot; _seen.Now = t; _seen.Across = Across; _seen.Turn = Turn; _seen.Look = Look; _seen.Tell(); _bodies?.Move(t); _rim.Follow(Across > 0 ? Look : Vector3.Zero, 2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)) * _far / (Size().Y * Parts.Sharp) * point, point, Ships); // a point is one pixel of a picture 1,080 high, two on a double-density screen
        if (Parts.Step < 4) return; if (_bare) { Field.Begin(); Field.End(); return; }
        Fx.Begin(t); Bursts.Begin(); Field.Begin(); _wanted.Clear();
        foreach (var s in Ships) { s.Pose(t, frozen ? 0 : 1); SpaceShips.TurnRing(s.Kind, s.Node, RingTurn(s, t)); }
        if (_war != null) War(t);
        if (Parts.Step >= 7) Fight?.Draw(t); else if (frozen && _place.Target && !_sheet) TargetFire();
        _burning.Clear(); foreach (var s in Ships) if (s.Node.Visible && s.Stands == null && !s.Leaves) { if (s.Flight != null) Fly(s, t); else Engines(s); }
        _bodies?.Flames(_burning);
        if (Parts.Step >= 6) { _clouds.Uncover(Ships.Where(s => s.Node.Visible).Select(s => (s.Node.Position, s.Long * 0.6f + 70))); if (_war != null) _clouds.Tear(Blasts(t)); _clouds.Show(t, (at, colour, reach) => { Field.Light(at, colour, reach); Lamp(at, colour, 1, reach); }, Field.Light); } Wing.Draw(this, t); Hang();
        Fx.End(); Bursts.End(Cam.GlobalPosition, 1080 / (2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)))); Field.End();
        float scale = Wide / 1920f * Parts.Sharp; float metre = Size().Y * Parts.Sharp / (2 * Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)) * _far);
        _lines.Strong = _linesAll.Strong = NamedBy; _lines.Follow(Mathf.DegToRad(Turn), scale, metre, eye, Ships); if (Parts.Step >= 7) _linesAll.Follow(Mathf.DegToRad(Turn), scale, metre, eye, Ships, _lines);
        foreach (var p in _pebbles) p.See(metre); if (_place.Map.High != null) KeepClear();
    }

    readonly List<SpaceRocks.Pebbles> _pebbles = new(); readonly Vector4[] _clear = new Vector4[24];
    /// <summary>No small stone hangs before a ship one sees, its ring or its name (order 107). Nothing is said of a ship that is not in sight: the gap would give it away.</summary>
    void KeepClear()
    {
        int n = 0; foreach (var s in Ships) if (n < _clear.Length && s.Node.Visible && s.Shown > 0) _clear[n++] = new Vector4(s.Node.Position.X, s.Node.Position.Z, Math.Max(_lines.Round(s.Node), _linesAll.Round(s.Node)), 0);
        _highMat.Put("ships", _clear); _highMat.Put("ship_count", n);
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
        Cam.Near = dist * (Slant < 40 ? 0.15f : 0.42f); /* from low down things stand close before the eye: cut open there a rock is a shell */ Cam.Far = Math.Max(dist * 3.2f, 240000); _far = dist; var aim = Across > 0 ? Look : new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * WholeFieldNearer; Cam.Position = aim + new Vector3(Mathf.Sin(a) * Mathf.Cos(s), Mathf.Sin(s), Mathf.Cos(a) * Mathf.Cos(s)) * dist; Cam.LookAt(aim, Vector3.Up);
        _sun.DirectionalShadowMaxDistance = dist * (Across > 0 ? 1.55f : 1.5f);
        float unit = dist / SpaceLook.Unit; // haze: what is far away fades a little (scene.js "composite")
        if (Mathf.Abs(unit - _hazeFor) > 0.5f)
        {
            _hazeFor = unit; foreach (var m in _rockMats.Concat(_bodies?.Mats ?? []).Concat(Hulls)) { m.Put("fog_from", unit * 0.72f); m.Put("fog_far", 0.42f / unit); }
        }
    }
    float _hazeFor = -1;
    /// <summary>The near half of the field takes more of the picture than the far half: seen whole, the camera looks this many metres nearer than its middle, so that its edge shows all round.</summary>
    float WholeFieldNearer => Radius / 6;

    /// <summary>The view of the whole field as any other: where the camera looks and how many metres across it sees there.</summary>
    public (Vector3 Look, float Across) WholeView()
    {
        var size = Size(); float aspect = size.X / Math.Max(1, size.Y), half = Mathf.Tan(Mathf.DegToRad(SpaceLook.Fov / 2)), a = Mathf.DegToRad(Turn); return (new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * WholeFieldNearer, WholeField(aspect, half) * 2 * half * aspect);
    }

    /// <summary>How far away the camera has to be for the whole field to fit into the picture.</summary>
    float WholeField(float aspect, float half)
    {
        float s = Mathf.DegToRad(SpaceLook.Slant), lo = 8000, hi = 90000;
        for (int i = 0; i < 24; i++)
        {
            float d = (lo + hi) / 2; bool fits = true;
            for (int k = 0; k < 36 && fits; k++)
            {
                float a = Mathf.Tau * k / 36, x = Mathf.Sin(a) * Radius, z = Mathf.Cos(a) * Radius, deep = d - z * Mathf.Cos(s), up = -z * Mathf.Sin(s);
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

    /// <summary>For the check: names whose middle stands nearer to another ship's hull than to that of its own ship, measured in the picture itself.</summary>
    public IEnumerable<(int Ship, int Other)> Strays()
    {
        var hulls = Ships.Where(s => s.Node.Visible && s.Index >= 0 && Cam.IsPositionInFrustum(s.Node.GlobalPosition)) /* behind the camera a place in the picture means nothing */.ToDictionary(s => s.Index, s => Geometry2D.ConvexHull(Enumerable.Range(0, 8).Select(i => Cam.UnprojectPosition(s.World(new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f) * s.Kind.Size))).ToArray()));
        foreach (var (ship, spots, _, lit) in Names()) { if (lit < 0.5f || !hulls.TryGetValue(ship, out var own)) continue; var mid = Cam.UnprojectPosition(new Vector3(spots[3].X, 0, spots[3].Y)); float mine = Off(own, mid); foreach (var (other, hull) in hulls) if (other != ship && Off(hull, mid) < mine * 0.9f - 2 && Geometry2D.IntersectPolygons(own, hull).Count == 0) /* two hulls over one another have no side of their own */ { yield return (ship, other); break; } }
        static float Off(Vector2[] hull, Vector2 p) { if (Geometry2D.IsPointInPolygon(p, hull)) return 0; float d = 1e9f; for (int i = 1; i < hull.Length; i++) d = Math.Min(d, Geometry2D.GetClosestPointToSegment(p, hull[i - 1], hull[i]).DistanceTo(p)); return d; }
    }
    /// <summary>For the player's screen: how high a name is at least (see SpaceLines.Least), and which places on the field he can see.</summary>
    public void Readable(float least, Func<Vector3, bool> open, Func<int, float> under, Func<Vector3, bool> stands = null) { _lines.Least = _linesAll.Least = least; _lines.Open = _linesAll.Open = open; _lines.Stands = _linesAll.Stands = stands; _lines.Under = _linesAll.Under = under; }
    /// <summary>The ring of a ship is its shield (70-the-battle-screen, C2): how full it is, 0 to 1, of the ship with this number. Nothing: whole.</summary>
    public void Rings(Func<int, float> full, Func<int, float> cold = null) { _lines.Full = _linesAll.Full = full; _lines.Cold = _linesAll.Cold = cold; }
    public (float Full, float Cold)? RingOf(int ship) => Ships.FirstOrDefault(s => s.Index == ship)?.Node is { } node ? _lines.RingOf(node) : null;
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
        Muzzle(muz, (On(0, 0) - muz).Normalized(), 0.03f);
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

    /// <summary>One of many small rounds: how bright it is and how many times as long. From near they are all the same. From the usual view and from half as far about every second one is drawn, longer and at uneven distances, paler than the shells of the heavy guns: even rows of short ones looked like stitching.
    /// Not fewer: a stream must stay dense, and one must see it bend as the gun follows its target (Paul, 12-24).</summary>
    internal (float Light, float Long) Tracer(int n) { float off = Soft(1200, 4000, Across); return H(n, 77) < 0.5f ? (1 - 0.35f * off, 1 + 1.5f * off) : (Math.Max(0, 1 - 1.15f * off), 1); }

    /// <summary>A CIWS slug in flight (check K1): p is its tip.</summary>
    public void Slug(Vector3 p, Vector3 d, float length = SpaceWar.SlugLong, float light = 1) => Fx.Streak(p - d * length, p, 1.4f, 2.8f, new Vector3(3.6f, 3.7f, 3.4f) * light);

    /// <summary>How long the smoke of a heavy gun stands before its muzzle, and how long its fire lasts.</summary>
    public const float MuzzleSmokes = 1.9f, MuzzleBurns = 0.22f;
    /// <summary>A heavy gun has fired so long ago (check G3): a tongue of white-gold fire out of the barrels, half as long again as the shell, that lights gun, hull and gas; then grey smoke that stays where the gun was and tears.
    /// It was a round blue flash of a tenth of a second: from the usual view the same as that of a pulse gun, and nothing was left of it. fast: how the ship flies, its fire goes with it and the smoke does not. size: 1 for the guns of the first four ships.</summary>
    public void Muzzle(Vector3 at, Vector3 d, float age, float size = 1, Vector3 fast = default)
    {
        if (age < 0 || age >= MuzzleSmokes) return; float U = SpaceLook.Unit * size, burns = Math.Max(0, 1 - age / MuzzleBurns), x = age / MuzzleSmokes, drives = 1 - MathF.Exp(-age * 3.2f); int seed = (int)(at.X * 3 + at.Z * 7);
        // the smoke: one pale puff that grows out of the barrels behind the shell, torn into points; a little larger from far, or it is lost there
        float seen = Math.Clamp(Across / 5500, 1, 1.5f), far = U * (0.5f + 3.4f * drives) * (0.6f + 0.4f * seen); Fx.Smoke(at + d * far * 0.55f + Vector3.Up * (0.4f * U * x), d * (0.55f * far + 0.3f * U), (0.42f + 0.90f * MathF.Sqrt(x)) * U * seen, new Vector3(0.150f, 0.147f, 0.143f), 1.15f * MathF.Pow(1 - x, 1.1f), H(seed, 7), 1 / (200 * size * seen) /* fine enough to tear so small a cloud: at 420 it was a smooth pebble that hung there */, burns);
        if (burns <= 0) return; var p = at + fast * age; for (int i = 0; i < 3; i++) Bursts.Ball(p + d * ((0.5f + 1.1f * i) * U), (0.95f - 0.2f * i) * U * (0.7f + 0.3f * burns), Ash, 1, burns * (1.7f - 0.25f * i), H(seed, i + 17), 0.35f * (1 - burns)); float whole = 7 * U * (0.6f + 0.4f * Soft(0, 0.05f, age)); var gold = new Vector3(1, 0.88f, 0.66f);
        Fx.Leak(p, p + d * whole, whole * 0.24f, Ash, 1, H(seed, 3), 1.5f * MathF.Sqrt(burns), Soft(0.07f, MuzzleBurns, age)); Fx.Glow(p + d * 0.7f * U, 1.7f * U, new Vector3(3.2f, 2.8f, 2.1f) * burns, 2.4f, 30);
        if (Parts.FireLight) Field.Light(p + d * U, gold * 4 * burns, 7 * U); Lamp(p + d * 0.6f * U + Vector3.Up * 0.4f * U, FireLit, 14 * burns, 9 * U);
    }
}
