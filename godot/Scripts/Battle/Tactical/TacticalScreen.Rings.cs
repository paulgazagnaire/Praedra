using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

/// <summary>
/// Ship rings and damage on the ground (Admiral, 2026-12-17, after Paul's reference reel; our own drawing, nothing copied):
/// 1. a thin ring in the side's colour on the plane under every capital ship, a little wider than its footprint (one ring round a ship of
///    several tiles). On it four segments for the firing sides, as bright as the share of that side's firepower still working; a side whose
///    guns are all shot away goes dark. Inside it a thin arc for the shield left. Picked: brighter, and the screen's pulse. At play zoom the
///    ring is the "this is a unit" cue: the hex outline and the diamond step back.
/// 2. short labels in capitals pinned to the plane under the ship, for lasting damage the engine reports to your side about your own ships:
///    the parts that are out ("GUNS OUT", "GUNS PORT OUT", "ENGINES OUT", "JUMP DRIVE OUT"), or "DEAD IN SPACE" when it has no working gun
///    and no engines. Two at most, the most serious first; bright for 6 s of play, then calmer while the state lasts; gone with it. A label
///    never covers another ship's ring: under the ring, else above it, else only while that ship is picked or under the pointer. The engine
///    tells a side nothing of an enemy ship's guns or engines (§18.2), so enemy ships carry no labels and their ring segments are even.
///    "Cannot reply" is a moment, not damage: the ring pulses red, and the feed says it (Admiral on #630).
/// 3. the hex grid fades from 5% to 2% while the battle runs, back to 5% while paused or while an order is being given.
/// Drawn, not a rule.
/// </summary>
public partial class TacticalScreen
{
    Node3D _ringsRoot;
    readonly List<Vector3> _rv = new();
    readonly List<Color> _rc = new();
    /// <summary>The most firepower each own ship has shown on each firing side (the battle starts with every gun working).</summary>
    readonly Dictionary<int, long[]> _fpMax = new();
    /// <summary>The ring's radius per ship (its footprint and hull, measured once).</summary>
    readonly Dictionary<int, float> _ringR = new();
    /// <summary>Rings drawn at the last frame (for the scripts: on the screen, not only in the code).</summary>
    internal int RingsDrawn;
    internal readonly Dictionary<int, string[]> GroundLabelsShown = new();
    /// <summary>The engine tick the labels on screen were read at (scripts compare like with like).</summary>
    internal int GroundLabelsTick;

    const float RingY = 4f, RingW = 16f, SegW = 46f, SegGap = 0.17f, ShieldW = 12f;
    const float LabelBright = 6f, LabelRest = 0.6f, LabelMinPixels = 14f;

    void BuildRings()
    {
        _ringsRoot = new Node3D { Name = "Rings" };
        _world.AddChild(_ringsRoot);
    }

    float RingRadius(UnitView u, Draw d)
    {
        if (_ringR.TryGetValue(u.Id, out var r)) return r;
        var tiles = u.Tiles.Select(TacticalLook.World).ToList();
        var c = tiles.Aggregate(Vector3.Zero, (a, b) => a + b) / tiles.Count;
        float ext = tiles.Max(t => (t - c).Length()) + TacticalLook.S * 0.92f;
        r = Math.Max(ext, d.Length * 0.5f + 70f);
        _ringR[u.Id] = r;
        return r;
    }

    /// <summary>How much of a ship is a marker on screen at this zoom: 0 = far (diamond and hex), 1 = the hull reads by itself (ring).</summary>
    float RingWeight(Draw d) => !TacticalLook.MarkerFade || BenchRingsOff ? 0f : Mathf.Clamp((HullPixels(d) - 30f) / 70f, 0f, 1f);

    /// <summary>The bow on the plane at the drawn facing (between two of the six directions while it turns).</summary>
    static Vector3 Bow(float f)
    {
        int k = Mathf.FloorToInt(f);
        var a = TacticalLook.FacingVector(k); var b = TacticalLook.FacingVector(k + 1);
        float a0 = Mathf.Atan2(a.Z, a.X), a1 = Mathf.Atan2(b.Z, b.X);
        float ang = Mathf.LerpAngle(a0, a1, f - k);
        return new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
    }

    /// <summary>A band of the ring between radii r0 and r1 from angle t0 to t1 (radians from the bow, toward port).</summary>
    void Band(Vector3 c, Vector3 bow, float r0, float r1, float t0, float t1, Color col)
    {
        // 40 steps a full turn: round at play zoom (a ring is about 100 px across), half the vertices of 72
        int n = Math.Max(2, (int)Math.Ceiling((t1 - t0) / (Mathf.Tau / 40)));
        var side = bow.Rotated(Vector3.Up, Mathf.Pi / 2); // the direction at +90 degrees: dir(t) = bow cos t + side sin t
        var da = bow * Mathf.Cos(t0) + side * Mathf.Sin(t0);
        for (int i = 0; i < n; i++)
        {
            float t = t0 + (t1 - t0) * (i + 1) / n;
            var db = bow * Mathf.Cos(t) + side * Mathf.Sin(t);
            Vector3 p0 = c + da * r0, p1 = c + da * r1, p2 = c + db * r1, p3 = c + db * r0;
            _rv.Add(p0); _rv.Add(p1); _rv.Add(p2); _rv.Add(p0); _rv.Add(p2); _rv.Add(p3);
            for (int k = 0; k < 6; k++) _rc.Add(col);
            da = db;
        }
    }

    // the firing sides round the ring, from the bow toward port: fore, port, aft, starboard (Arc order: fore 0, aft 1, port 2, starboard 3)
    static readonly (int Arc, float Mid)[] RingSides = { (0, 0f), (2, Mathf.Pi / 2), (1, Mathf.Pi), (3, -Mathf.Pi / 2) };

    /// <summary>The drawing test's "rings off" row: the screen as it was before the rings (hex outlines and markers, no rings, no ground words).</summary>
    internal bool BenchRingsOff;
    /// <summary>Milliseconds the last frame spent building the rings and ground words (the drawing test's "test ms" on its play rows).</summary>
    internal double RingsMs;
    internal int GroundLabelsCount => GroundLabelsShown.Values.Sum(x => x.Length);

    /// <summary>The drawing test's play zoom: 14 km over the last shot (or the centre).</summary>
    internal void BenchPlayZoom()
    {
        var at = _lastFire ?? Vector3.Zero;
        _pivotGoal = _pivot = new Vector3(at.X, 0, at.Z);
        _distGoal = _dist = 14000;
    }

    /// <summary>One ring mesh per ship, built round its own centre with the bow along +Z; rebuilt only when what it shows changes (radius,
    /// selection, a firing side's share, the shield), moved and turned every frame. Building every ring every frame cost about 1 ms at 20 v 20.</summary>
    readonly Dictionary<int, (MeshInstance3D Node, ArrayMesh Mesh, RingKey Key)> _ringOf = new();

    readonly record struct RingKey(int R, Color Col, int Sel, int S0, int S1, int S2, int S3, int Shield, int Red);

    /// <summary>Steps of the red pulse under a ship that cannot reply (the ring is rebuilt per step, only while it pulses).</summary>
    const int RedSteps = 6;

    void DrawRings()
    {
        var drawn = new HashSet<int>();
        RingsDrawn = 0;
        CannotReplyShown.Clear();
        float beat = 0.5f + 0.5f * Mathf.Sin((float)Time.GetTicksMsec() / 1000f * 6f);
        if (!BenchRingsOff)
            foreach (var u in AllUnits)
            {
                if (u.IsSquadron || !_draw.TryGetValue(u.Id, out var d) || !d.Visible || d.Gone) continue;
                bool own = u.Own && u.FirepowerMilli != null;
                long[] max = null;
                if (own)
                {
                    max = _fpMax.TryGetValue(u.Id, out var m) ? m : _fpMax[u.Id] = new long[4];
                    for (int k = 0; k < 4; k++) max[k] = Math.Max(max[k], u.FirepowerMilli[k]);
                }
                // what the ring shows, in steps: a side's share in 32nds (-1 no guns ever, 0 all gone), the shield in 48ths
                int Share(int arc) => !own ? 99 : max[arc] <= 0 ? -1 : (int)Math.Ceiling(32.0 * u.FirepowerMilli[arc] / max[arc]);
                int sel = _sel.Contains(u.Id) || _inspect == u.Id ? 2 : _hoverUnit == u.Id ? 1 : 0;
                // under fire and cannot reply (TacticalScreen.UnderFire.cs): the ring pulses red while it lasts
                int red = 0;
                if (own && _fire.TryGetValue(u.Id, out var f) && CannotReply(u.Id, f)) { red = 1 + (int)Math.Round(beat * (RedSteps - 1)); CannotReplyShown.Add(NameOf(u.Id)); }
                var key = new RingKey((int)RingRadius(u, d), SideColor(u.Side), sel, Share(0), Share(1), Share(2), Share(3),
                    u.ShieldMax > 0 ? (int)Math.Ceiling(48.0 * Math.Max(0, u.Shield) / u.ShieldMax) : 0, red);
                if (!_ringOf.TryGetValue(u.Id, out var ring))
                {
                    var mesh = new ArrayMesh();
                    var node = new MeshInstance3D { Name = $"Ring{u.Id}", Mesh = mesh, MaterialOverride = TacticalLook.Lines, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                    _ringsRoot.AddChild(node);
                    ring = (node, mesh, default);
                    BuildRing(mesh, key);
                    _ringOf[u.Id] = ring = (node, mesh, key);
                }
                else if (ring.Key != key) { BuildRing(ring.Mesh, key); _ringOf[u.Id] = ring = (ring.Node, ring.Mesh, key); }
                var bow = Bow(d.ShownF);
                ring.Node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(bow.X, bow.Z)), d.Shown with { Y = RingY });
                ring.Node.Visible = true;
                drawn.Add(u.Id);
                RingsDrawn++;
            }
        foreach (var (id, ring) in _ringOf) if (!drawn.Contains(id)) ring.Node.Visible = false;
        if (BenchRingsOff) { GroundLabelsShown.Clear(); foreach (var ls in _groundLabels.Values) foreach (var l in ls) l.Visible = false; }
        else GroundLabels();
        GridFade();
    }

    void BuildRing(ArrayMesh mesh, RingKey k)
    {
        _rv.Clear(); _rc.Clear();
        var bow = Vector3.Back; // +Z: the node turns it to the ship's bow
        float r = k.R, lift = k.Sel == 2 ? 0.3f : k.Sel == 1 ? 0.15f : 0f;
        bool sel = k.Sel == 2;
        var col = k.Col;
        // the thin ring, all round: the unit; red and wider while it cannot reply, beating between half and full
        if (k.Red > 0)
        {
            float b = (k.Red - 1) / (float)(RedSteps - 1);
            Band(Vector3.Zero, bow, r - RingW * 1.2f, r + RingW * 1.2f, 0, Mathf.Tau, new Color(TacticalLook.Danger, 0.45f + 0.5f * b));
        }
        else Band(Vector3.Zero, bow, r - RingW * 0.5f, r + RingW * 0.5f, 0, Mathf.Tau, new Color(col.Lerp(Colors.White, sel ? 0.45f : 0f), 0.55f + lift));
        // the firing sides outside it: lit by the share of that side's guns still working (yours); even for the enemy (not told)
        int[] shares = { k.S0, k.S1, k.S2, k.S3 };
        foreach (var (arc, mid) in RingSides)
        {
            int sh = shares[arc];
            if (sh < 0) continue; // a side that never had guns: no segment
            float t0 = mid - Mathf.Pi / 4 + SegGap, t1 = mid + Mathf.Pi / 4 - SegGap;
            var sc = sh == 99 ? new Color(col, 0.38f + lift)
                : sh == 0 ? new Color(col.Darkened(0.72f), 0.8f) // every gun of that side gone: a dark slot
                : new Color(col.Lerp(Colors.White, sel ? 0.3f : 0f), 0.22f + 0.68f * sh / 32f + lift * 0.3f);
            Band(Vector3.Zero, bow, r + RingW * 0.5f + 4, r + RingW * 0.5f + 4 + SegW, t0, t1, sc);
        }
        // the shield left: a thin arc inside, from the bow round toward port
        if (k.Shield > 0)
            Band(Vector3.Zero, bow, r - RingW * 0.5f - 10 - ShieldW, r - RingW * 0.5f - 10, 0, Mathf.Tau * k.Shield / 48f, new Color("9fd8ff", 0.55f + lift));
        mesh.ClearSurfaces();
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _rv.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _rc.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    // ---------------------------------------------------------------- damage on the ground

    readonly Dictionary<int, Label3D[]> _groundLabels = new();
    /// <summary>When each (ship, label) began, in seconds of play (_labelClock): bright for its first 6 s.</summary>
    readonly Dictionary<(int, string), double> _labelSince = new();

    readonly Dictionary<int, List<string>> _statesNow = new();
    int _statesTick = -1;

    /// <summary>The states the engine reports to your side about your own ship, most serious first, read once per engine tick. rule: m7-battle-tactical §18.2 (own view)</summary>
    List<string> GroundStates(UnitView u)
    {
        if (_statesTick != _view.Tick) { _statesNow.Clear(); _statesTick = _view.Tick; }
        if (_statesNow.TryGetValue(u.Id, out var known)) return known;
        return _statesNow[u.Id] = ReadGroundStates(u);
    }

    List<string> ReadGroundStates(UnitView u)
    {
        var s = new List<string>();
        if (!u.Own || u.Hits == null || u.FirepowerMilli == null || !_fpMax.TryGetValue(u.Id, out var max)) return s;
        bool engines = u.Hits.Count > 3 && u.Hits[3] >= 4; // sublight x (4 - hits) / 4 (m7-battle-tactical §3)
        bool jump = u.Hits.Count > 4 && u.Hits[4] > 0 && _b.WouldReject(u.Side, new RetreatOrder(new[] { u.Id })) == Reject.NoHyperdrive;
        var armed = Enumerable.Range(0, 4).Where(k => max[k] > 0).ToList();
        var dark = armed.Where(k => u.FirepowerMilli[k] <= 0).ToList();
        bool gunless = armed.Count > 0 && dark.Count == armed.Count && (u.TorpedoesLeft <= 0 || u.Hits[1] >= 4);
        // "dead in space" only for no working weapon AND no engines (Admiral on #630); otherwise the labels name the parts that are out, the
        // most serious first. (The engine's hulk, §17.3, also counts a gunless ship whose jump drive is out: it can still move, so it says so.)
        if (gunless && engines && u.CountdownTicksLeft < 0) { s.Add("DEAD IN SPACE"); return s; }
        if (gunless) s.Add("GUNS OUT");
        if (engines) s.Add("ENGINES OUT");
        if (jump) s.Add("JUMP DRIVE OUT");
        if (!gunless && dark.Count > 0) s.Add("GUNS " + string.Join(" ", dark.Select(k => TacticalLook.ArcName((Arc)k).ToUpperInvariant())) + " OUT");
        return s;
    }

    /// <summary>Seconds of play for the labels' bright spell: it stops while the game is paused (Ponytail on #630).</summary>
    double _labelClock;
    /// <summary>Screen rectangles of the rings and of the labels shown this frame (for the overlap rule and the scripts).</summary>
    internal readonly Dictionary<int, Rect2> RingRects = new();
    internal readonly Dictionary<int, Rect2> GroundLabelRects = new();
    /// <summary>Labels held back this frame because both places would cover another ship's ring (shown on pick or hover).</summary>
    internal int GroundLabelsCrowded;
    /// <summary>Where each own ship's labels went this frame: -1 under its ring, 1 above, 0 crowded but shown (picked or under the pointer),
    /// 2 crowded and held back.</summary>
    internal readonly Dictionary<int, int> GroundLabelPlace = new();

    /// <summary>A flat rectangle on the plane (centre, half widths along right and away) as the screen sees it.</summary>
    Rect2 ScreenRect(Vector3 c, Vector3 right, Vector3 away, float halfW, float halfH)
    {
        var r = new Rect2(_cam.UnprojectPosition(c + right * halfW + away * halfH), Vector2.Zero);
        r = r.Expand(_cam.UnprojectPosition(c - right * halfW + away * halfH));
        r = r.Expand(_cam.UnprojectPosition(c + right * halfW - away * halfH));
        return r.Expand(_cam.UnprojectPosition(c - right * halfW - away * halfH));
    }

    void GroundLabels()
    {
        if (!_paused && !_ended) _labelClock += GetProcessDeltaTime();
        double now = _labelClock;
        GroundLabelsShown.Clear(); GroundLabelRects.Clear(); RingRects.Clear(); GroundLabelsCrowded = 0; GroundLabelPlace.Clear();
        var camRight = _cam.GlobalBasis.X with { Y = 0 };
        if (camRight.LengthSquared() < 1e-6f) camRight = Vector3.Right;
        camRight = camRight.Normalized();
        var away = -camRight.Cross(Vector3.Up); // on the plane, away from the camera (screen up)
        var basis = new Basis(camRight, away, Vector3.Up);
        // every ring on screen is something a label must not cover (its firing sides included)
        foreach (var u in AllUnits)
        {
            if (u.IsSquadron || !_draw.TryGetValue(u.Id, out var rd) || !rd.Visible || rd.Gone || _cam.IsPositionBehind(rd.Shown)) continue;
            float rr = RingRadius(u, rd) + RingW * 0.5f + 4 + SegW;
            RingRects[u.Id] = ScreenRect(rd.Shown with { Y = RingY }, camRight, away, rr, rr);
        }
        var live = new HashSet<int>();
        var all = new Dictionary<int, List<string>>();
        GroundLabelsTick = _view.Tick;
        float k = Math.Max(1f, _dist / 8000f); // the words keep a readable size on screen as the camera pulls back (play zoom is about 14 km)
        float pix = 3.0f * k, line = 200 * k;
        foreach (var u in _own.OrderBy(x => x.Id))
        {
            if (u.IsSquadron) continue;
            var states = all[u.Id] = GroundStates(u);
            if (!_draw.TryGetValue(u.Id, out var d) || !d.Visible || d.Gone) continue;
            foreach (var st in states) _labelSince.TryAdd((u.Id, st), now);
            if (states.Count == 0 || BenchRingsOff || !TacticalLook.MarkerFade || HullPixels(d) < LabelMinPixels) continue; // shown from the opening camera in, not at whole-field zoom
            var shown = states.Take(2).ToArray();
            float r0 = RingRadius(u, d) + RingW * 0.5f + 4 + SegW + 90 * k;
            float halfW = shown.Max(t => Ui.WinFace.GetStringSize(t, HorizontalAlignment.Left, -1, 52).X) * pix * 0.5f + 20 * k;
            float halfH = (shown.Length - 1) * line * 0.5f + 52 * pix * 0.5f;
            var c = d.Shown with { Y = RingY + 2 };
            // where the block may go: under the ring (toward the camera), else above it; never over another ship's ring, nor over a label
            // already placed this frame; if both are taken, only while this ship is picked or under the pointer
            bool Clear(Rect2 rect) => !RingRects.Any(o => o.Key != u.Id && o.Value.Intersects(rect)) && !GroundLabelRects.Values.Any(o => o.Intersects(rect));
            float mid = r0 + (shown.Length - 1) * line * 0.5f;
            var under = ScreenRect(c - away * mid, camRight, away, halfW, halfH);
            var over = ScreenRect(c + away * mid, camRight, away, halfW, halfH);
            int place = Clear(under) ? -1 : Clear(over) ? 1 : 0;
            bool picked = _sel.Contains(u.Id) || _inspect == u.Id || _hoverUnit == u.Id;
            if (place == 0 && !picked) { GroundLabelsCrowded++; GroundLabelPlace[u.Id] = 2; continue; }
            GroundLabelPlace[u.Id] = place;
            if (place == 0) place = -1;
            live.Add(u.Id);
            if (!_groundLabels.TryGetValue(u.Id, out var ls)) _groundLabels[u.Id] = ls = new[] { NewGroundLabel(), NewGroundLabel() };
            for (int i = 0; i < 2; i++)
            {
                var l = ls[i];
                l.Visible = i < shown.Length;
                if (!l.Visible) continue;
                l.Text = shown[i];
                float a = now - _labelSince[(u.Id, shown[i])] < LabelBright ? 1f : LabelRest;
                l.Modulate = new Color(SideColor(u.Side).Lerp(Colors.White, 0.4f), a);
                l.OutlineModulate = new Color(0, 0, 0, 0.85f * a);
                l.PixelSize = pix;
                // the most serious word nearest the ring under it, on top above it: read top to bottom either way
                float at = place < 0 ? -(r0 + i * line) : r0 + (shown.Length - 1 - i) * line;
                l.GlobalTransform = new Transform3D(basis, c + away * at);
            }
            GroundLabelsShown[u.Id] = shown;
            GroundLabelRects[u.Id] = place < 0 ? under : over;
        }
        foreach (var (id, ls) in _groundLabels) if (!live.Contains(id)) foreach (var l in ls) l.Visible = false;
        // a state that ended starts over if it comes back
        foreach (var key in _labelSince.Keys.ToList())
            if (!all.TryGetValue(key.Item1, out var st) || !st.Contains(key.Item2)) _labelSince.Remove(key);
    }

    /// <summary>For the scripts: seconds of play since a label's state began.</summary>
    internal double LabelAge(int id, string state) => _labelSince.TryGetValue((id, state), out var t) ? _labelClock - t : -1;

    Label3D NewGroundLabel()
    {
        var l = new Label3D
        {
            Font = Ui.WinFace, FontSize = 52, PixelSize = 2.2f, OutlineSize = 12, Billboard = BaseMaterial3D.BillboardModeEnum.Disabled,
            Shaded = false, DoubleSided = true, NoDepthTest = false, HorizontalAlignment = HorizontalAlignment.Center, Visible = false,
            RenderPriority = 5, OutlineRenderPriority = 4,
        };
        _world.AddChild(l);
        return l;
    }

    // ---------------------------------------------------------------- the grid steps back while the battle runs

    float _gridFade = 1f;
    internal float GridAlphaNow => GridAlpha * _gridFade;
    const float GridFadeRunning = 0.4f; // 5% x 0.4 = 2%

    void GridFade()
    {
        bool giving = _drag != null || _retreatArmed || _holdArmed || _box != null;
        float goal = !_paused && !_ended && _b.Phase == Phase.Running && !giving ? GridFadeRunning : 1f;
        _gridFade = Mathf.MoveToward(_gridFade, goal, (float)GetProcessDeltaTime() * 2.5f);
        _gridMat?.SetShaderParameter("fade", _gridFade);
    }
}
