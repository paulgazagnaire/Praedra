using System;
using System.Collections.Generic;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

/// <summary>
/// The played space battle's look in one place: tile geometry on screen, colours, the line material, the mouse cursors (drawn in code,
/// no picture files) and the fighter scale. Screens only: nothing here decides a rule; tiles, facings and sizes come from the engine.
/// rule: m7-battle-tactical §18.5 (coordinates for drawing)
/// </summary>
public static class TacticalLook
{
    /// <summary>Metres a tile on screen: "1 tile = 7.5 range units = about 1,000 m" (m7-battle-tactical §3). Ship models are true size in metres.</summary>
    public const float T = 1000f;

    /// <summary>The hex's corner radius on screen: one tile step (centre to centre, flat side to flat side) is <see cref="T"/>, so a hex is
    /// T / sqrt 3 from centre to corner (1,155 m point to point). Flat sides face 12 and 6 o'clock. rule: m7-battle-tactical §2.1, §18.5</summary>
    public static readonly float S = T / Mathf.Sqrt(3f);

    /// <summary>How many times their true size fighters are drawn, so a 10 m craft shows from the battle camera. A named setting (Admiral's review
    /// of step 1, 2026-12-12); 1, 3 and 6 compared in the step 2 picture. DEFAULT 6 (Admiral, step 2 review), with squadron markers; final call
    /// when squadrons fly.</summary>
    public static float FighterScale = 6f;
    /// <summary>Feel pass C (Admiral item 6): how long, in battle seconds, a drawn ship takes to catch up with its engine place (a short
    /// ease at starts and stops; DEFAULT 0.35), and its facing (DEFAULT 0.3). Drawing settings, 0 = none.</summary>
    public static float EaseSeconds = 0.35f, TurnEaseSeconds = 0.3f;
    /// <summary>Camera distance (m) under which a squadron shows its single craft; farther, its marker alone stands for it (Admiral, after the
    /// film strips: the fighter furball read as one blob at play zoom).</summary>
    public static float SquadCraftDist = 9000f;
    /// <summary>How much of the side's colour is mixed into the hulls (Admiral, after the film strips: a hull must tell its side with the
    /// outlines off; the Collective's near-white hulls read as "yours" otherwise, so orange is mixed in more).</summary>
    public static float YouHullTint = 0.16f, EnemyHullTint = 0.32f;

    /// <summary>A tile's centre on the battle plane: hex (q, r) at (1.5 q S, 0, sqrt3 (r + q/2) S), north is -z. rule: m7-battle-tactical §18.5</summary>
    public static Vector3 World(Tile t) => World((float)t.X, t.Y);
    /// <summary>The same for a point between tiles, in axial (q, r) numbers (labels and camera aims).</summary>
    public static Vector3 World(float q, float r) => new(1.5f * q * S, 0, Mathf.Sqrt(3f) * (r + q / 2f) * S);

    /// <summary>The tile under a point of the battle plane (the hex whose centre is nearest; hexes leave no gaps). Cube rounding.</summary>
    public static Tile TileAt(Vector3 p)
    {
        float q = p.X * 2f / 3f / S, r = (-p.X / 3f + Mathf.Sqrt(3f) / 3f * p.Z) / S, c = -q - r;
        float rq = Mathf.Round(q), rr = Mathf.Round(r), rc = Mathf.Round(c);
        float dq = Mathf.Abs(rq - q), dr = Mathf.Abs(rr - r), dc = Mathf.Abs(rc - c);
        if (dq > dr && dq > dc) rq = -rr - rc;
        else if (dr > dc) rr = -rq - rc;
        return new((int)rq, (int)rr);
    }

    /// <summary>The 6 tiles next to a tile (the engine's directions, N first, clockwise). rule: m7-battle-tactical §2.2</summary>
    public static IEnumerable<Tile> Neighbours(Tile t) { for (int d = 0; d < Dirs.Count; d++) yield return t + Dirs.Vec(d); }

    /// <summary>The model's turn for facing k (0 north, clockwise in 60 degree steps; models have their bow along -Z, north is -Z). rule: m7-battle-tactical §2.2</summary>
    public static float Yaw(float facing) => -facing * Mathf.Pi / 3;

    /// <summary>A facing between two facings (the short way, as the engine turns), for drawing a turn in progress.</summary>
    public static float FacingBetween(int from, int to, float t)
    {
        int d = ((to - from) % Dirs.Count + Dirs.Count) % Dirs.Count;
        float delta = d > 3 ? d - 6 : d; // 180 degrees turns clockwise (m7-battle-tactical §7.3)
        return from + delta * t;
    }

    /// <summary>The facing (0..5) nearest a direction on the plane: for the arrival facing a right-drag sets.</summary>
    public static int FacingOf(Vector3 dir)
    {
        float a = Mathf.Atan2(dir.X, -dir.Z); // 0 = north (-z), clockwise
        int k = Mathf.RoundToInt(a / (Mathf.Pi / 3));
        return ((k % 6) + 6) % 6;
    }

    /// <summary>Unit vector of facing k on the plane (toward the centre of the next hex that way).</summary>
    public static Vector3 FacingVector(int k) => World(Dirs.Vec(((k % 6) + 6) % 6)) / T;

    /// <summary>A unit vector at a bearing in degrees (0 north, clockwise): for the firing quarters, which keep true 90 degree bearings (§8).</summary>
    public static Vector3 Bearing(float degrees) { float a = Mathf.DegToRad(degrees); return new(Mathf.Sin(a), 0, -Mathf.Cos(a)); }

    // ---------------------------------------------------------------- colours (blue = you, orange = the enemy, everywhere)
    public static Color You => Ui.You;
    public static Color Enemy => Ui.Enemy;
    public static readonly Color YouLight = new("a9d3fa"), EnemyLight = new("ffc09a");
    public static readonly Color Debris = new("5c5650");
    public static readonly Color Warn = Ui.Warn, Danger = Ui.Danger;

    // ---------------------------------------------------------------- line material

    static ShaderMaterial _lines, _fills;
    /// <summary>Lines and flat fills with vertex colours. Alpha is corrected for the renderer (sRGB blending in Compatibility, linear in Mobile)
    /// so "5%" looks like 5% in both (step 1 finding: the grid looked much stronger in Mobile).</summary>
    public static ShaderMaterial Lines => _lines ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/Tactical/tactical_line.gdshader") };
    /// <summary>Same as <see cref="Lines"/> but drawn over ships (no depth test): paths, previews, the hover outline.</summary>
    public static ShaderMaterial Over => _fills ??= MakeOver();

    static ShaderMaterial MakeOver()
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/Tactical/tactical_line_over.gdshader") };
        m.RenderPriority = 10;
        return m;
    }

    /// <summary>A tile's six corners round its centre, clockwise from the east point (corner i at i x 60 degrees; flat sides top and bottom).</summary>
    public static Vector3[] TileCorners(Vector3 c, float scale = 1f, float y = 0f)
    {
        float r = S * scale;
        var p = new Vector3[6];
        for (int i = 0; i < 6; i++) { float a = i * Mathf.Pi / 3; p[i] = c + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
        return p;
    }

    /// <summary>The side of a tile that faces direction d (the edge it shares with tile + Dirs.Vec(d)): corners (4 + d) and (5 + d).</summary>
    public static (Vector3 a, Vector3 b) TileEdge(Vector3 c, int d, float scale = 1f, float y = 0f)
    {
        var p = TileCorners(c, scale, y);
        return (p[(4 + d) % 6], p[(5 + d) % 6]);
    }

    /// <summary>The outline of a set of tiles: each tile edge whose neighbour across it (the tile whose centre mirrors this one's in the edge)
    /// is not in the set. Shape-neutral: it reads the corners and finds neighbours by position. Returns line segment pairs.</summary>
    public static List<(Vector3 a, Vector3 b)> RegionOutline(IEnumerable<Tile> tiles, float y = 0f)
    {
        var set = new HashSet<Tile>(tiles);
        var segs = new List<(Vector3, Vector3)>();
        foreach (var t in set)
        {
            var c = World(t);
            var p = TileCorners(c, 1f, y);
            for (int i = 0; i < p.Length; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Length];
                var mid = (a + b) / 2; mid.Y = 0;
                var across = TileAt(c + (mid - c) * 2f);
                if (!set.Contains(across)) segs.Add((a, b));
            }
        }
        return segs;
    }

    /// <summary>A tile's outline (6 line segments) on an ImmediateMesh surface of lines.</summary>
    public static void TileOutline(ImmediateMesh im, Vector3 c, Color col, float scale = 1f, float y = 0f)
    {
        var p = TileCorners(c, scale, y);
        im.SurfaceSetColor(col);
        for (int i = 0; i < 6; i++) { im.SurfaceAddVertex(p[i]); im.SurfaceAddVertex(p[(i + 1) % 6]); }
    }

    /// <summary>A tile filled (4 triangles) on an ImmediateMesh surface of triangles.</summary>
    public static void TileFill(ImmediateMesh im, Vector3 c, Color col, float scale = 1f, float y = 0f)
    {
        var p = TileCorners(c, scale, y);
        im.SurfaceSetColor(col);
        for (int i = 1; i < 5; i++) { im.SurfaceAddVertex(p[0]); im.SurfaceAddVertex(p[i]); im.SurfaceAddVertex(p[i + 1]); }
    }

    /// <summary>A bow chevron on a tile, pointing along a facing: the arrival-facing preview (Paul's doc comment: "ship outline with a bow chevron").</summary>
    public static void Chevron(ImmediateMesh im, Vector3 c, int facing, Color col, float size = 0.32f, float y = 0f)
    {
        var f = FacingVector(facing);
        var side = new Vector3(-f.Z, 0, f.X);
        var tip = c + f * (T * size) + Vector3.Up * y;
        var back = c + f * (T * size * 0.1f) + Vector3.Up * y;
        im.SurfaceSetColor(col);
        im.SurfaceAddVertex(back - side * (T * size * 0.75f)); im.SurfaceAddVertex(tip);
        im.SurfaceAddVertex(tip); im.SurfaceAddVertex(back + side * (T * size * 0.75f));
    }

    // ---------------------------------------------------------------- key names

    /// <summary>The letter printed on the key in this place on the player's keyboard (camera keys work by place: Paul's AZERTY Mac shows Z Q S D
    /// for the slide and A E for the turn). Falls back to the QWERTY name when the system gives no label.</summary>
    public static string KeyLabel(Key physical)
    {
        // asked in every picture for every button, and the system takes its time with it (one seventh of all the new battle's screen did): it is asked once a second, so that another keyboard still counts
        ulong now = Time.GetTicksMsec(); if (now - _labelsOf > 1000) { _labels.Clear(); _labelsOf = now; } if (_labels.TryGetValue(physical, out string said)) return said;
        var k = DisplayServer.GetName() == "headless" ? Key.None : DisplayServer.KeyboardGetLabelFromPhysical(physical); // a check without a screen: it would write forty lines about it every second
        return _labels[physical] = k == Key.None ? OS.GetKeycodeString(physical) : OS.GetKeycodeString(k);
    }
    static readonly System.Collections.Generic.Dictionary<Key, string> _labels = new(); static ulong _labelsOf;

    /// <summary>"W A S D" in the player's layout (Z Q S D on AZERTY).</summary>
    public static string SlideKeys => $"{KeyLabel(Key.W)} {KeyLabel(Key.A)} {KeyLabel(Key.S)} {KeyLabel(Key.D)}";
    /// <summary>"Q E" in the player's layout (A E on AZERTY).</summary>
    public static string TurnKeys => $"{KeyLabel(Key.Q)} {KeyLabel(Key.E)}";

    // ---------------------------------------------------------------- the size cue of a side marker
    /// <summary>Half-size in pixels of a unit's side marker by its class size: the class-size cue the Admiral asked for (review of step 1).</summary>
    public static float MarkerSize(SizeClass s) => MarkerScale * (s switch { SizeClass.Fighter => 6f, SizeClass.Small => 5f, SizeClass.Medium => 7f, SizeClass.Large => 9f, _ => 12f });

    /// <summary>Side markers a third smaller than the first builds, so the hull is what you see at play zoom (feel pass, Admiral item 1).
    /// DEFAULT 0.67; 1 gives the old size (the A/B pictures).</summary>
    public static float MarkerScale = 0.67f;

    /// <summary>Markers fade and shrink as a hull grows on screen (it reads by itself); picked and hovered ones stay full. DEFAULT on.</summary>
    public static bool MarkerFade = true;

    /// <summary>The opening view is this much closer than the first builds' (one + button step), so hulls read at once. DEFAULT 0.7; 1 = old.</summary>
    public static float PlayZoomScale = 0.7f;

    // ---------------------------------------------------------------- cursors (drawn in code)
    public enum Cursor { Arrow, Move, Attack, Blocked, Place, Defend }
    static readonly Dictionary<Cursor, ImageTexture> _cursors = new();
    static Cursor _current = Cursor.Arrow;

    public static void SetCursor(Cursor c)
    {
        if (c == _current) return;
        _current = c;
        if (c == Cursor.Arrow) { Input.SetCustomMouseCursor(null); return; }
        if (!_cursors.TryGetValue(c, out var tex)) _cursors[c] = tex = DrawCursor(c);
        Input.SetCustomMouseCursor(tex, Input.CursorShape.Arrow, new Vector2(16, 16));
    }

    /// <summary>The picture of a cursor (null for the plain arrow): the orders film draws it where the script's mouse is.</summary>
    public static Texture2D CursorTexture(Cursor c)
    {
        if (c == Cursor.Arrow) return null;
        if (!_cursors.TryGetValue(c, out var tex)) _cursors[c] = tex = DrawCursor(c);
        return tex;
    }

    /// <summary>The cursor shown now (the scripted run checks it).</summary>
    public static Cursor Current => _current;

    public static void ResetCursor() { _current = Cursor.Move; SetCursor(Cursor.Arrow); }

    /// <summary>32 x 32 cursors: move = a blue ring with a centre dot, place = the same with a cross, attack = an orange cross-hair,
    /// blocked = a red ring with a bar, defend = a blue shield (picked squadrons over a ship of yours: Paul's design). Each has a dark edge so it reads on the grid and on a hull.</summary>
    static ImageTexture DrawCursor(Cursor c)
    {
        var img = Image.CreateEmpty(32, 32, false, Image.Format.Rgba8);
        var ink = c switch { Cursor.Attack => Enemy, Cursor.Blocked => Danger, _ => You };
        var edge = new Color(0, 0, 0, 0.85f);
        void Dot(int x, int y, Color col) { if (x >= 0 && y >= 0 && x < 32 && y < 32) img.SetPixel(x, y, col); }
        void Thick(int x, int y) { for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) if (img.GetPixel(Math.Clamp(x + dx, 0, 31), Math.Clamp(y + dy, 0, 31)).A < 0.5f) Dot(x + dx, y + dy, edge); }
        var pts = new List<(int, int)>();
        void Ring(float r) { for (int i = 0; i < 160; i++) { float a = i * Mathf.Tau / 160; pts.Add((16 + Mathf.RoundToInt(Mathf.Cos(a) * r), 16 + Mathf.RoundToInt(Mathf.Sin(a) * r))); } }
        void Line(int x0, int y0, int x1, int y1) { int n = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)); for (int i = 0; i <= n; i++) pts.Add((x0 + (x1 - x0) * i / Math.Max(1, n), y0 + (y1 - y0) * i / Math.Max(1, n))); }
        switch (c)
        {
            case Cursor.Move: Ring(9); pts.Add((16, 16)); pts.Add((15, 16)); pts.Add((16, 15)); pts.Add((15, 15)); break;
            case Cursor.Place: Ring(9); Line(16, 10, 16, 22); Line(10, 16, 22, 16); break;
            case Cursor.Attack: Ring(8); Line(16, 2, 16, 11); Line(16, 21, 16, 30); Line(2, 16, 11, 16); Line(21, 16, 30, 16); break;
            case Cursor.Blocked: Ring(10); Line(9, 23, 23, 9); break;
            case Cursor.Defend:
                // a heater shield: flat top, straight sides, a point at the bottom, a bar across the middle
                Line(8, 6, 24, 6); Line(8, 6, 8, 16); Line(24, 6, 24, 16); Line(8, 16, 16, 27); Line(24, 16, 16, 27); Line(16, 9, 16, 22); Line(11, 13, 21, 13);
                break;
        }
        foreach (var (x, y) in pts) Thick(x, y);
        foreach (var (x, y) in pts) Dot(x, y, ink);
        return ImageTexture.CreateFromImage(img);
    }

    // ---------------------------------------------------------------- words
    public static string SideName(Praedra.Core.Clock.Side s) => s == Praedra.Core.Clock.Side.Hand ? "the Hand" : "the Collective";
    public static string ArcName(Arc a) => a switch { Arc.Fore => "fore", Arc.Aft => "aft", Arc.Port => "port", _ => "starboard" };
    /// <summary>Damage a second from thousandths: "36", "4.5", "0.8".</summary>
    public static string PerSecond(long milli) => milli >= 10_000 ? $"{milli / 1000}" : $"{milli / 1000}.{milli % 1000 / 100}";
    public static string Clock(int ticks) { int s = Math.Max(0, ticks) / 10; return $"{s / 60}:{s % 60:00}"; }

    /// <summary>A refused order in plain words (reject names of m7-battle-tactical §11).</summary>
    public static string RejectWords(string reason) => reason switch
    {
        Reject.NotYours => "that unit is not yours",
        Reject.Gone => "that unit is gone",
        Reject.Docked => "the squadron is in its hangar",
        Reject.OffField => "that place is off the field",
        Reject.KnownDebris => "debris is in the way there",
        Reject.CannotMove => "its engines are out",
        Reject.Held => "a Hold beam holds it",
        Reject.TargetFriendly => "that ship is on your side",
        Reject.TargetUnknown => "nobody on your side can see that target",
        Reject.NoWeapon => "it has no guns",
        Reject.NoHyperdrive => "its jump drive is out",
        Reject.Squadron => "squadrons leave only inside a carrier",
        Reject.NotDeployment => "deployment is over",
        Reject.NotDefender => "only the defender places ships",
        Reject.OutsideZone => "that tile is outside your zone",
        Reject.Overlaps => "another ship is there",
        Reject.Ended => "the battle is over",
        Reject.Deploying => "the battle has not started",
        Reject.NotInThisSlice => "this order comes in a later step",
        Reject.NoUnits => "no unit picked",
        Reject.BadFacing => "bad facing",
        Reject.NotSquadron => "only squadrons take that order",
        Reject.NotFriendlyCapital => "squadrons defend a ship of yours on the field",
        Reject.NotCarrier => "that ship carries no squadrons",
        Reject.NoneOut => "none of its squadrons is out",
        Reject.NoneDocked => "no squadron is aboard",
        Reject.NoGravityWell => "it has no gravity well",
        Reject.PowerTooLow => "its Hold beam is too weak to hold a ship",
        Reject.BeamDamaged => "its Hold beam is damaged",
        Reject.TargetSquadron => "a Hold beam cannot hold a squadron",
        Reject.TargetNotSmaller => "a Hold beam holds only a smaller ship",
        Reject.NotEdge => "that tile is not a free edge tile",
        _ => reason,
    };
}
