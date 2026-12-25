using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Map;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The 2D galaxy map. Draws every system and lane from the core's Galaxy, handles zoom, pan,
/// hover and click. Reads the model only; it never changes game state and holds no rules.
/// </summary>
public partial class GalaxyView : Control
{
    // Zoom (1 = whole galaxy fits).
    const float MinZoom = 0.8f, MaxZoom = 16f;
    // Paul 2026-11-18 (map declutter, pick 1): only your own systems are named, from NameZoom; every other name (the enemy's, nobody's,
    // unexplored) shows only while you point at its sector or one of its dots, or select it. Holding Alt names everything (pick 9).
    // The words on fleets and everything that moves come in at the same step (FleetLayer, pick 2).
    public const float NameZoom = 3.4f;
    // Room kept free around every name, so two names never touch: space is part of the label.
    static readonly Vector2 NamePad = new(7, 3);
    /// <summary>The system names' face: Pixel Operator at its own 16 px (Paul 2026-12-14), the Inter face if the font is missing.</summary>
    Font NameFace => Ui.Operator ?? _font;
    const int NameSize = 16;
    const float PickRadiusPx = 11f;
    const float Margin = 40f;

    public Galaxy Galaxy { get; private set; }
    public int Hovered { get; private set; } = -1;
    public int Selected { get; private set; } = -1;
    /// <summary>Fleet id of the selected fleet, or -1.</summary>
    public int SelectedFleet { get; set; } = -1;
    /// <summary>The fleets picked on the map with Shift+click: drawn like the selected fleet, sent together by a right-click (Paul 2026-11-21).</summary>
    public HashSet<int> PickedFleets { get; set; } = new();
    /// <summary>Shift+click on one of your fleets: add it to the fleets picked, or take it out.</summary>
    public event Action<int> FleetShiftClicked;
    /// <summary>A right-click on the map: the system under the mouse (or an enemy marker's system), or -1.</summary>
    public event Action<int> RightClicked;
    /// <summary>Set by the owner: returns the fleet id under a screen point, or -1. Fleets win over systems on click.</summary>
    public Func<Vector2, int> FleetPicker;
    /// <summary>The fleets that share a fleet's marker (several in orbit at one system, Paul 2026-11-22), by id; just the fleet otherwise.</summary>
    public Func<int, IReadOnlyList<int>> FleetGroup;
    /// <summary>A click on a marker several fleets share: the fleets and the click's point (Paul's pick 2026-11-22: a list of them opens).</summary>
    public event Action<IReadOnlyList<int>, Vector2> FleetGroupClicked;
    /// <summary>A Shift+click on a marker several fleets share: they are all picked, or all let go.</summary>
    public event Action<IReadOnlyList<int>> FleetGroupShiftClicked;
    /// <summary>A double-click on the marker of a fleet alone at its place (Paul 2026-11-23: it opens the fleet's window directly).</summary>
    public event Action<int> FleetDoubleClicked;

    public event Action StateChanged;

    // ---- game overlays, set by the owner (the map only draws what it is told)
    // Blue is always the player, orange the enemy, grey nobody (Paul's layout canvas, 2026-10-26): the colour says "mine or theirs", whichever side you play.
    public static readonly Color NeutralColor = Ui.Neutral;
    /// <summary>The colour of a side as the player sees it.</summary>
    public Color SideColor(Side s) => Ui.OwnerColor(s, Player ?? Side.Hand);

    /// <summary>A soft halo behind a system for the map layer being shown (support, trouble, idle yards, intel age, slots). Size is in dot radii.</summary>
    /// <summary>A map layer's mark on a system: a halo of this colour and size (in dot radii), or a ring; Text, when set, is a short count
    /// drawn by the dot in TextColor (the Troops layer's "24/3"), placed before the names so they keep clear of it.</summary>
    public readonly record struct MapMark(Color Color, float Size, bool Ring = false, string Text = null, Color TextColor = default);
    /// <summary>The halo of a system under the current map layer, or null for none. Set by the owner.</summary>
    public Func<int, MapMark?> Mark;
    /// <summary>True for a great-route link that pays the player's side a toll today: drawn a bit brighter. Set by the owner. rule: m6-lane-tolls §T-7.</summary>
    public Func<Lane, bool> IsPayingLane;
    /// <summary>Owner of a system by index (null = neutral).</summary>
    public Func<int, Side?> OwnerOf;
    /// <summary>True for a headquarters / capital system.</summary>
    public Func<int, bool> IsHq;
    /// <summary>Whose headquarters a system is (null for none): picks the seal, which stays the HQ's side's even when another side holds the world.</summary>
    public Func<int, Praedra.Core.Clock.Side?> HqSide;
    /// <summary>True for a system the player's side has never explored (fog of war): drawn dimmed, owner unknown.</summary>
    public Func<int, bool> IsUnknown;
    /// <summary>Set by the owner: returns the system index of an enemy fleet marker under a screen point, or -1 (clicking it selects that system).</summary>
    public Func<Vector2, int> EnemyMarkerPicker;
    /// <summary>True for a system the player's side knows the harvester destroyed: drawn dark grey with an X (also if it was never explored).</summary>
    public Func<int, bool> IsDestroyed;
    /// <summary>Is this system drawn as destroyed right now? (what <see cref="_Draw"/> uses; also read by the playtest)</summary>
    public bool DrawsDestroyed(int i) => IsDestroyed?.Invoke(i) == true;
    /// <summary>The player's side: its systems win the fight for label room.</summary>
    public Side? Player { get; set; }
    /// <summary>Screen rectangles the system names must keep clear of (fleet markers and their names), set by the owner.</summary>
    public Func<IEnumerable<Rect2>> LabelObstacles;
    public Func<int, bool> IsUprising;
    public Func<int, bool> IsBlockaded;
    /// <summary>While true a click on a system raises <see cref="SystemPicked"/> instead of selecting it (used to choose a destination).</summary>
    public bool PickMode { get; set; }
    public event Action<int> SystemPicked;
    /// <summary>A route to draw on top of the lanes (system indices), e.g. the preview of a move order.
    /// Each leg is a straight segment: solid where it rides a route link, dashed where it is a free jump through open space.</summary>
    public IReadOnlyList<int> PathPreview { get; set; }
    /// <summary>A system whose name always shows (where an enemy fled to, while the pursuit card is open), or -1. rule: m7-pursuit §1.</summary>
    public int NamedSystem { get; set; } = -1;
    public Color PathColor { get; set; } = Colors.White;
    /// <summary>Per leg of <see cref="PathPreview"/>: true when it rides a route link (solid), false for a free jump (dashed). Null: worked out from the links.</summary>
    public IReadOnlyList<bool> PathRouteHop { get; set; }
    /// <summary>Systems on the preview where the player's picture shows an enemy gravity-well ship (circled in red).</summary>
    public IReadOnlyList<int> PathTraps { get; set; }
    /// <summary>Waypoints the player added with shift-click, in order (numbered on the map).</summary>
    public IReadOnlyList<int> Waypoints { get; set; }

    /// <summary>Whether the map draws the lanes (Paul 2026-10-16: every route link is visible; L toggles).</summary>
    bool _showRoutes = true;
    public bool ShowRoutes { get => _showRoutes; set { _showRoutes = value; QueueRedraw(); } }

    Vector2[] _pos;                 // world position per system (map_x, map_y)
    int[] _weight;                  // per system, route links weighted by tier (hubs win the fight for label room)
    int[] _drawOrder;               // route links, minor first so the major routes draw on top
    Vector2 _min, _max;
    Vector2 _center;                // world point at the middle of the control
    float _zoom = 1f;
    bool _dragging, _dragMoved;
    Vector2 _pressAt;
    Font _font;
    GalaxyBackdrop _backdrop;       // the galaxy picture, drawn behind this control

    // Sectors (name, member systems), sorted by name; _sectorOf[system] indexes it, -1 outside the sectors.
    readonly List<(string name, int[] members)> _sectors = new();
    int[] _sectorOf;
    Rect2[] _sectorBox;             // world bounds of each sector's systems, to find the sector under the mouse quickly
    // sector edges are one screen pixel at most, hovered or not (Paul 2026-11-11: "Sector hover state outline is too thick, 1px MAX");
    // a negative width is Godot's hairline: one real pixel whatever the zoom or the Retina scale
    const float SectorEdgeWidth = -1f;
    const float SectorPull = 0.7f;  // how tightly a sector is drawn around its centre (1 = as in the galaxy data)
    const float SectorPadPx = 14f;  // the sector's shape reaches this far past its outer systems on screen

    /// <summary>The sector under the mouse when it is not over a system (-1: none). Its whole shape lights up; a click opens it.</summary>
    public int HoveredSector { get; private set; } = -1;
    /// <summary>A click inside a sector, away from its systems: the sector's name.</summary>
    public event Action<string> SectorClicked;
    /// <summary>The sector whose window is open (QA-74): it stays lit on the map, edge and name, so you can tell which shape the window means.</summary>
    public int MarkedSector { get; private set; } = -1;
    public void MarkSector(string name) { int k = name == null ? -1 : _sectors.FindIndex(x => x.name == name); if (k != MarkedSector) { MarkedSector = k; QueueRedraw(); } }
    public string SectorName(int k) => k >= 0 && k < _sectors.Count ? _sectors[k].name : null;

    public float Zoom => _zoom;

    /// <summary>While Alt (Option) is held: every system name and every mover's words, whatever the zoom (Paul 2026-11-18, pick 9).</summary>
    bool _showAllNames;
    public bool ShowAllNames { get => _showAllNames; set { if (_showAllNames == value) return; _showAllNames = value; QueueRedraw(); } }
    /// <summary>The mouse on the map, or null when it is off it: the fleet layer shows the words of the glyph under it.</summary>
    public Vector2? MousePos { get; private set; }

    /// <summary>A dot drawn in a side's colour (yours or the enemy's, as your side knows it): words on the map never cover one.</summary>
    public bool IsHeld(int i) => !DrawsDestroyed(i) && IsUnknown?.Invoke(i) != true && OwnerOf?.Invoke(i) != null;

    /// <summary>How far the outermost state ring of a system (HQ, uprising, blockade) reaches past its dot, in px; 0 for none. Names and
    /// parked fleets start outside it.</summary>
    public float RingOut(int i) =>
        DrawsDestroyed(i) || IsUnknown?.Invoke(i) == true ? 0f
        : IsBlockaded?.Invoke(i) == true ? 15f : IsUprising?.Invoke(i) == true ? (FireUprisings ? FireOuter(i) - SystemRadius : 12.25f) : DrawsSeal(i) ? Math.Max(1.2f, SphereRadius(i) + 1f - SystemRadius) : IsHq?.Invoke(i) == true ? 9f : 1.2f;

    public void Init(Galaxy galaxy)
    {
        Galaxy = galaxy;
        _font = Ui.Medium ?? ThemeDB.FallbackFont;
        ClipContents = true;
        int n = galaxy.Systems.Count;
        _pos = new Vector2[n];
        _weight = new int[n];
        _sectorOf = new int[n];
        Array.Fill(_sectorOf, -1);
        _min = new Vector2(float.MaxValue, float.MaxValue);
        _max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < n; i++)
        {
            var s = galaxy.Systems[i];
            _pos[i] = new Vector2(s.MapX, s.MapY);
            _min = new Vector2(Mathf.Min(_min.X, s.MapX), Mathf.Min(_min.Y, s.MapY));
            _max = new Vector2(Mathf.Max(_max.X, s.MapX), Mathf.Max(_max.Y, s.MapY));
        }
        foreach (var lane in galaxy.Lanes)
        {
            int w = lane.Tier switch { 1 => 3, 2 => 2, _ => 1 };
            _weight[lane.A] += w; _weight[lane.B] += w;
        }
        _drawOrder = Enumerable.Range(0, galaxy.Lanes.Count).OrderByDescending(i => galaxy.Lanes[i].Tier).ThenBy(i => i).ToArray();
        foreach (var sec in galaxy.Sectors.OrderBy(s => s.Name, StringComparer.Ordinal))
        {
            foreach (int m in sec.Members) _sectorOf[m] = _sectors.Count;
            _sectors.Add((sec.Name, sec.Members.ToArray()));
        }
        // Each sector is drawn a little tighter around its own centre, so open space shows between sectors and every sector reads as one
        // group (Paul 2026-10-28). Drawing only: travel and distances use the galaxy's own coordinates.
        _sectorBox = new Rect2[_sectors.Count];
        for (int k = 0; k < _sectors.Count; k++)
        {
            var mem = _sectors[k].members;
            var c = mem.Aggregate(Vector2.Zero, (a, m) => a + _pos[m]) / Math.Max(1, mem.Length);
            // with influence zones there are no sectors on the map: worlds stay at their own map_x / map_y, the units the zones are measured in
            if (!ZonesOn) foreach (int m in mem) _pos[m] = c + (_pos[m] - c) * SectorPull;
            var box = new Rect2(_pos[mem[0]], Vector2.Zero);
            foreach (int m in mem) box = box.Expand(_pos[m]);
            _sectorBox[k] = box;
        }
        // the galaxy picture behind the map, centred on Charter (the disc's centre in the galaxy data), else on the map's middle
        var centre = galaxy.TryFindSystem("Charter", out int capital) ? new Vector2(galaxy.Systems[capital].MapX, galaxy.Systems[capital].MapY) : (_min + _max) / 2f;
        _backdrop?.QueueFree();
        _backdrop = new GalaxyBackdrop(this, centre, _pos) { Veil = BackdropVeil };
        AddChild(_backdrop);
        InitTerritory();
        InitZones();
        InitHalos();
        InitTraffic();
        InitFire();
        InitLanes();
        ResetView();
    }

    public void ResetView()
    {
        _zoom = 1f;
        _center = (_min + _max) / 2f;
        Changed();
    }

    public void FocusOn(int system, float zoom)
    {
        _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
        _center = _pos[system];
        Changed();
    }

    /// <summary>Centre on a system keeping the zoom (zooms in a little if the map is far out).</summary>
    public void Centre(int system) { _center = _pos[system]; if (_zoom < 2.5f) _zoom = 2.5f; Changed(); }
    public void SetZoom(float zoom) { _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom); Changed(); }
    /// <summary>Show these systems in one part of the screen (the sector window covers the rest): pan so they sit in its middle, and
    /// zoom so they fill it well (out if they would not fit, in if they would be a speck).</summary>
    public void FrameIn(IReadOnlyList<int> systems, Rect2 area)
    {
        if (systems.Count == 0 || area.Size.X < 50 || area.Size.Y < 50) return;
        Vector2 min = _pos[systems[0]], max = min;
        foreach (int i in systems) { min = min.Min(_pos[i]); max = max.Max(_pos[i]); }
        var span = (max - min).Max(Vector2.One);
        float fit = Mathf.Min((area.Size.X - 120) / span.X, (area.Size.Y - 140) / span.Y);
        float px = Mathf.Clamp(PxPerUnit, fit * 0.5f, fit);
        _zoom = Mathf.Clamp(px / FitScale(), MinZoom, MaxZoom);
        _center = (min + max) / 2f - (area.GetCenter() - Size / 2f) / PxPerUnit;
        Changed();
    }
    /// <summary>Pretend the mouse is over a system (playtest and screenshots).</summary>
    public void ShotHover(int system) { Hovered = system; HoveredSector = -1; QueueRedraw(); }   // as the mouse does: on a dot, no open space
    /// <summary>Pretend the mouse is over a sector's open space (playtest and screenshots).</summary>
    public void ShotHoverSector(string name) { HoveredSector = _sectors.FindIndex(x => x.name == name); Hovered = -1; QueueRedraw(); }
    /// <summary>Click a sector's open space as the mouse would (playtest).</summary>
    public void ShotClickSector(string name) => SectorClicked?.Invoke(name);
    public void Select(int system) { SelectedFleet = -1; Selected = system; StateChanged?.Invoke(); QueueRedraw(); }

    // ---- transform ----
    float FitScale()
    {
        var span = _max - _min;
        float sx = (Size.X - 2 * Margin) / Mathf.Max(1f, span.X);
        float sy = (Size.Y - 2 * Margin) / Mathf.Max(1f, span.Y);
        return Mathf.Max(0.05f, Mathf.Min(sx, sy));
    }
    public float PxPerUnit => FitScale() * _zoom;
    public Vector2 ViewCenter => _center;
    public Vector2 WorldToScreen(Vector2 w) => Size / 2f + (w - _center) * PxPerUnit;
    public Vector2 ScreenToWorld(Vector2 s) => _center + (s - Size / 2f) / PxPerUnit;
    public Vector2 SystemScreen(int i) => WorldToScreen(_pos[i]);

    /// <summary>The map is not an endless canvas (Paul 2026-11-19): the farthest zoomed-out view, the whole galaxy centred, is the
    /// biggest area the player can reach. At any zoom the view stays inside it, so dragging can never leave the galaxy for empty space.</summary>
    /// <summary>The world area of the farthest zoomed-out view: nothing outside it is ever on screen.</summary>
    public Rect2 MaxView { get { var half = Size / 2f / (FitScale() * MinZoom); return new Rect2((_min + _max) / 2f - half, half * 2f); } }

    void ClampView()
    {
        if (_pos == null || Size.X < 1 || Size.Y < 1) return;
        var home = (_min + _max) / 2f;
        var room = Size / 2f / FitScale() * (1f / MinZoom - 1f / _zoom);   // how far the centre may move from home, per axis
        room = room.Max(Vector2.Zero);
        _center = _center.Clamp(home - room, home + room);
    }

    void Changed()
    {
        ClampView();
        foreach (var child in GetChildren()) if (child is CanvasItem ci) ci.QueueRedraw();
        QueueRedraw();
        RehoverMouse();
    }

    // ---- input ----
    Vector2? _rightAt;

    public override void _GuiInput(InputEvent e)
    {
        if (Galaxy == null) return;
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) ZoomAt(mb.Position, 1.15f);
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) ZoomAt(mb.Position, 1f / 1.15f);
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                if (mb.Pressed) _rightAt = mb.Position;
                else if (_rightAt is Vector2 at && at.DistanceTo(mb.Position) < 6)
                {
                    int pick = Pick(mb.Position);
                    if (pick < 0) pick = EnemyMarkerPicker?.Invoke(mb.Position) ?? -1;
                    RightClicked?.Invoke(pick);
                }
                if (!mb.Pressed) _rightAt = null;
            }
            else if (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Middle)
            {
                // a double-click on a lone fleet's marker opens its window; the press that ends it is not a click any more
                if (mb.Pressed && mb.DoubleClick && mb.ButtonIndex == MouseButton.Left && !mb.ShiftPressed && !PickMode && FleetDoubleClicked != null
                    && (FleetPicker?.Invoke(mb.Position) ?? -1) is int df and >= 0 && (FleetGroup?.Invoke(df)?.Count ?? 1) == 1)
                {
                    _dragging = false;
                    FleetDoubleClicked(df);
                }
                else if (mb.Pressed) { _dragging = true; _dragMoved = false; _pressAt = mb.Position; }
                else
                {
                    if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left && PickMode)
                    {
                        int pick = Pick(mb.Position);
                        if (pick >= 0) SystemPicked?.Invoke(pick);
                    }
                    else if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left && mb.ShiftPressed && (FleetPicker?.Invoke(mb.Position) ?? -1) is int sf and >= 0)
                    {
                        if (FleetGroup?.Invoke(sf) is { Count: > 1 } sg && FleetGroupShiftClicked != null) FleetGroupShiftClicked(sg);
                        else FleetShiftClicked?.Invoke(sf);
                    }
                    else if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left && (FleetPicker?.Invoke(mb.Position) ?? -1) is int gf and >= 0
                        && FleetGroup?.Invoke(gf) is { Count: > 1 } group && FleetGroupClicked != null)
                        FleetGroupClicked(group, mb.Position);
                    else if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left)
                    {
                        int fleet = FleetPicker?.Invoke(mb.Position) ?? -1;
                        SelectedFleet = fleet;
                        int hit = fleet >= 0 ? -1 : Pick(mb.Position);
                        if (fleet < 0 && hit < 0) hit = EnemyMarkerPicker?.Invoke(mb.Position) ?? -1;
                        Selected = hit; // click on empty space clears the selection
                        StateChanged?.Invoke();
                        if (fleet < 0 && hit < 0 && SectorAt(mb.Position) is int sk and >= 0) SectorClicked?.Invoke(_sectors[sk].name);
                        QueueRedraw();
                    }
                    _dragging = false;
                }
            }
        }
        else if (e is InputEventMouseMotion mm)
        {
            if (_dragging)
            {
                if (!_dragMoved && mm.Position.DistanceTo(_pressAt) > 4f) _dragMoved = true;
                if (_dragMoved) { _center -= mm.Relative / PxPerUnit; Changed(); }
            }
            else
            {
                MousePos = mm.Position;
                HoverAt(mm.Position);
            }
        }
        else if (e is InputEventMagnifyGesture mg) ZoomAt(mg.Position, mg.Factor);
        else if (e is InputEventPanGesture pg) { _center += pg.Delta * 6f / PxPerUnit; Changed(); }
    }

    void HoverAt(Vector2 at)
    {
        int h = Pick(at);
        int hl = h >= 0 ? -1 : LaneAt(at);   // a great-route link, when no dot is under the mouse
        int hs = h >= 0 || hl >= 0 ? -1 : SectorAt(at);
        if (h == Hovered && hs == HoveredSector && hl == HoveredLane) return;
        Hovered = h; HoveredSector = hs; HoveredLane = hl;
        MouseDefaultCursorShape = h >= 0 || hs >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        StateChanged?.Invoke(); QueueRedraw();
    }

    /// <summary>The map moved under a still mouse (a zoom, a pan, a jump to where the news is): what it points at now. Without this the hover card of the system
    /// pointed at before stayed over another one (QA playthrough 2026-11-27: "The Shoal · yours" over Charter; QA-211: "Lode's Acre" beside The Rafts for 45 days).</summary>
    void RehoverMouse() { if (MousePos is Vector2 m && !_dragging) HoverAt(m); }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseExit) MousePos = null;
        if (what == NotificationMouseExit && (Hovered != -1 || HoveredSector != -1 || HoveredLane != -1)) { Hovered = -1; HoveredSector = -1; HoveredLane = -1; StateChanged?.Invoke(); QueueRedraw(); }
        if (what == NotificationResized) Changed();
    }

    public void ZoomAt(Vector2 screen, float factor)
    {
        var before = ScreenToWorld(screen);
        _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
        var after = ScreenToWorld(screen);
        _center += before - after;
        Changed();
    }

    public void ZoomCentre(float factor) => ZoomAt(Size / 2f, factor);
    public void PanPixels(Vector2 px) { _center += px / PxPerUnit; Changed(); }

    /// <summary>
    /// The system a click or the mouse means: one whose dot is under it; else a headquarters whose rings are (they read as the place: at
    /// the whole-map zoom a click on Charter's rings picked Hartwell, the dot nearer the click, QA playthrough 2026-11-27); else the nearest
    /// dot within reach.
    /// </summary>
    int Pick(Vector2 screen)
    {
        float r = SystemRadius, onDotR = (r + 1.5f) * (r + 1.5f), ringR = (r + 10f) * (r + 10f);
        int best = -1, onDot = -1, ring = -1; float bestD = PickRadiusPx * PickRadiusPx, dotD = onDotR, ringD = ringR;
        for (int i = 0; i < _pos.Length; i++)
        {
            float d = SystemScreen(i).DistanceSquaredTo(screen);
            if (d < dotD) { dotD = d; onDot = i; }
            if (d < ringD && IsHq?.Invoke(i) == true && OwnerOf?.Invoke(i) != null) { ringD = d; ring = i; }
            if (d < bestD) { bestD = d; best = i; }
        }
        return onDot >= 0 ? onDot : ring >= 0 ? ring : best;
    }

    /// <summary>The sector whose shape holds a screen point (-1: open space).</summary>
    public int SectorAt(Vector2 screen)
    {
        if (_sectorBox == null || ZonesOn) return -1;   // no sectors on the map with influence zones
        var w = ScreenToWorld(screen);
        float pad = (SectorPadPx + 10f) / PxPerUnit;
        int best = -1; float bestD = float.MaxValue;
        for (int k = 0; k < _sectors.Count; k++)
        {
            if (!_sectorBox[k].Grow(pad).HasPoint(w)) continue;
            var shape = SectorOutline(k, SectorPadPx + SystemRadius);
            if (shape == null || !Geometry2D.IsPointInPolygon(screen, shape)) continue;
            // two shapes can overlap at their edges: the sector with the nearest system wins
            float d = _sectors[k].members.Min(m => _pos[m].DistanceSquaredTo(w));
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }

    public float SystemRadius => Mathf.Clamp(3.2f + _zoom * 1.0f, 3.6f, 10f);

    // ---- drawing ----
    // Colours of the map itself. Only the owner of a system gets a strong colour (blue you, orange the enemy);
    // everything else (lanes, sectors, unexplored systems) is drawn in quiet greys and blues so ownership reads first.
    static readonly Color LaneColor = new(0.58f, 0.60f, 0.65f);
    static readonly Color MajorRouteColor = new(0.72f, 0.75f, 0.80f);
    static readonly Color SectorColor = new(0.70f, 0.78f, 0.95f);
    // Route widths and brightness (Paul 2026-11-18, pick 4 "a bit too big": great 1.8 -> 1.0 px, others 1.0 -> 0.6 px, the pointed
    // system's links 2.6 / 1.8 -> 1.6 / 1.0 px). In layout px: the window scale multiplies them (x1.11 at 1600x1000, about x2.1 on Retina).
    const float GreatRouteWidth = 1.0f, GreatRouteAlpha = 0.40f;
    // a great-route link that pays the player a toll is drawn as traffic in your spheres' dark tone (GalaxyView.Traffic.cs; m6-lane-tolls §T-7)
    const float RouteWidth = 0.6f, RouteAlpha = 0.22f;
    const float FocusGreatWidth = 1.6f, FocusRouteWidth = 1.0f;
    // the move preview: solid legs on a route, dashes for a free jump (one dashed style per meaning, map declutter 2026-11-18)
    const float PreviewWidth = 3f, PreviewJumpWidth = 1.6f, PreviewJumpDash = 6f;
    // unexplored systems: a smaller dark grey sphere, so your blue and the grey ones read first (pick 5; Paul 2026-11-24: "dark grey for
    // unexplored systems")
    public static readonly Color UnknownColor = new("4e5159");
    public const float UnknownSize = 0.6f, NeutralSize = 0.72f;
    const int MinSphere = 5;
    // a black veil over the galaxy picture on the game map only (pick 6: 40% darker; the title screen keeps it as tuned)
    const float BackdropVeil = 0.4f;

    public override void _Draw()
    {
        _halos?.QueueRedraw();   // the dotted halos follow the map's marks in the same frame (GalaxyView.Halos.cs)
        _traffic?.QueueRedraw();  // and the lanes' traffic its links (GalaxyView.Traffic.cs)
        _lanes?.QueueRedraw(); _fire?.QueueRedraw();   // the routes (cut around marks) and the fire draw in their own layers
        ClearCuts();
        if (Galaxy == null) return;
        // the backdrop paints the background itself, and its veil, so the sector colours (drawn after it, behind the map) sit over the veil
        if (_backdrop == null) DrawRect(new Rect2(Vector2.Zero, Size), Ui.MapBg);
        int focus = Selected >= 0 ? Selected : Hovered;
        var screenRect = new Rect2(Vector2.Zero, Size).Grow(40);
        float radius = SystemRadius;

        // the sector under the mouse lights up as one block (fill, edge, name): pointing at its open space, or at one of its systems;
        // with nothing under the mouse, the selected system's sector keeps a quiet outline
        bool areaHover = HoveredSector >= 0;
        int hoverSector = areaHover ? HoveredSector : Hovered >= 0 ? _sectorOf[Hovered] : Selected >= 0 ? _sectorOf[Selected] : -1;
        bool lit = areaHover || Hovered >= 0;
        // every sector is a quiet tile of its own (a faint edge, no colour), so the groups read at a glance and the gaps between them show
        for (int k = 0; k < _sectors.Count && !ZonesOn; k++)
        {
            if (k == hoverSector || k == MarkedSector) continue;
            var bw = _sectorBox[k];
            var a = WorldToScreen(bw.Position); var b = WorldToScreen(bw.End);
            if (!new Rect2(a, b - a).Grow(radius + SectorPadPx).Intersects(screenRect)) continue;
            var shape = SectorOutline(k, radius + SectorPadPx);
            if (shape == null) continue;
            if (DrawHeldTile(k, shape)) continue;   // while sectors take their holder's colour (GalaxyView.Territory.cs)
            DrawColoredPolygon(shape, new Color(SectorColor, 0.025f));
            DrawPolyline(Closed(shape), new Color(SectorColor, 0.16f), SectorEdgeWidth);
        }
        Vector2[] markedShape = !ZonesOn && MarkedSector >= 0 && MarkedSector != hoverSector ? SectorOutline(MarkedSector, radius + SectorPadPx) : null;
        if (markedShape != null)
        {
            var mc = HolderColour(MarkedSector) ?? QuietSectorColour;   // a held sector lights up in its holder's colour
            DrawColoredPolygon(markedShape, new Color(mc, 0.07f));
            DrawPolyline(Closed(markedShape), new Color(mc, 0.6f), SectorEdgeWidth);
        }
        Vector2[] sectorShape = !ZonesOn && hoverSector >= 0 ? SectorOutline(hoverSector, radius + SectorPadPx) : null;
        if (hoverSector >= 0 && hoverSector == MarkedSector) lit = true;
        if (sectorShape != null)
        {
            var hc = HolderColour(hoverSector) ?? QuietSectorColour;
            DrawColoredPolygon(sectorShape, new Color(hc, lit ? (areaHover ? 0.12f : 0.08f) : 0.05f));
            DrawPolyline(Closed(sectorShape), new Color(hc, lit ? (areaHover ? 0.75f : 0.5f) : 0.3f), SectorEdgeWidth);
        }

        // the routes, the pointed and focused links and the move preview: DrawRoutes, on the lane layer under the map (GalaxyView.Cuts.cs)
        if (PathPreview is { Count: > 1 })
        {
            for (int k = 1; k + 1 < PathPreview.Count; k++) // the stops on the way
                DrawCircle(SphereCentre(PathPreview[k]), 3.2f, PathColor);
        }
        // known traps on the way: a red ring with a cross-hair, so the player sees where the fleet can be pulled out of the deep
        if (PathTraps != null)
            foreach (int t in PathTraps)
            {
                var p = SystemScreen(t);
                var red = new Color(1f, 0.3f, 0.25f);
                DrawArc(p, radius + 9f, 0, Mathf.Tau, 28, red, 2.5f, true);
                DrawLine(p + new Vector2(-(radius + 14f), 0), p + new Vector2(-(radius + 5f), 0), red, 2f, true);
                DrawLine(p + new Vector2(radius + 5f, 0), p + new Vector2(radius + 14f, 0), red, 2f, true);
                DrawLine(p + new Vector2(0, -(radius + 14f)), p + new Vector2(0, -(radius + 5f)), red, 2f, true);
                DrawLine(p + new Vector2(0, radius + 5f), p + new Vector2(0, radius + 14f), red, 2f, true);
            }
        // waypoints: numbered yellow squares
        if (Waypoints != null)
            for (int k = 0; k < Waypoints.Count; k++)
            {
                var p = SystemScreen(Waypoints[k]) + new Vector2(radius + 6f, -(radius + 16f));
                DrawRect(new Rect2(p, new Vector2(15, 15)), new Color(1f, 0.85f, 0.35f));
                DrawString(_font, p + new Vector2(3.5f, 12.5f), (k + 1).ToString(), HorizontalAlignment.Left, -1, 12, new Color(0.05f, 0.05f, 0.08f));
            }

        // the map layer: a soft halo behind each marked system (drawn under the dots, so the owner colour still reads)
        if (Mark != null)
            for (int i = 0; i < _pos.Length; i++)
            {
                if (Mark(i) is not { } m) continue;
                var p = SphereCentre(i);
                if (!screenRect.HasPoint(p)) continue;
                float r = radius * m.Size;
                if (m.Ring) { DrawArc(p, r, 0, Mathf.Tau, 32, m.Color, 2.5f, true); CutRing(p, r, 2.5f); continue; }
                if (DitherHalos) CutDisc(p, HaloCut(i, HaloOuter(i, r * DitherHaloReach)));
                if (DitherHalos) continue;   // the dotted halos (GalaxyView.Halos.cs)
                for (int k = 4; k >= 1; k--) DrawCircle(p, r * k / 4f, new Color(m.Color, m.Color.A * 0.24f));
            }

        // systems: a pixel sphere in the owner's colour; neutral = a smaller grey one; unexplored = a smaller dark grey one (Paul 2026-11-24).
        // Headquarters = its side's seal (GalaxyView.Seal.cs), red ring = uprising, yellow ring = blockade.
        float focusOut = 0, hoverOut = 0;   // the outermost state ring of the selected and the hovered system, so their marks go outside it
        for (int i = 0; i < _pos.Length; i++)
        {
            var p = SphereCentre(i);
            if (!screenRect.HasPoint(p)) continue;
            if (!DrawsSeal(i)) CutDisc(p, DrawsDestroyed(i) ? radius * 1.5f : SphereRadius(i) + 1f);   // a seal cuts round its own pixels
            if (Burns(i)) CutDisc(p, FireOuter(i));
            if (DrawsDestroyed(i))
            {
                // destroyed by the harvester: a dark grey disc with a red-grey X, no owner, no HQ ring; the lanes through it still work
                DrawCircle(p, radius, new Color(0.16f, 0.16f, 0.18f));
                DrawArc(p, radius, 0, Mathf.Tau, 20, new Color(0.45f, 0.45f, 0.5f), 1.2f, true);
                float k = radius * 1.5f;
                var xc = new Color(0.8f, 0.35f, 0.3f);
                DrawLine(p + new Vector2(-k, -k), p + new Vector2(k, k), xc, 2.2f, true);
                DrawLine(p + new Vector2(-k, k), p + new Vector2(k, -k), xc, 2.2f, true);
                continue;
            }
            if (IsUnknown?.Invoke(i) == true)
            {
                // never explored by the player's side: nothing known about owner or state (fog of war)
                DrawSphere(p, UnknownColor, SphereRadius(i));   // smaller (UnknownSize); the halo's gap is measured from the same radius
                continue;
            }
            var owner = OwnerOf?.Invoke(i);
            if (owner == null)
            {
                DrawSphere(p, NeutralColor, SphereRadius(i));   // smaller (NeutralSize)
                continue;
            }
            var fill = SideColor(owner.Value);
            if (DrawsSeal(i)) DrawSeal(i, fill);   // a headquarters: its side's seal, no rings (Paul 2026-12-14)
            else DrawSphere(p, fill, SphereRadius(i));
            if (IsHq?.Invoke(i) == true && !SealHeadquarters)
            {
                DrawArc(p, radius + 5f, 0, Mathf.Tau, 28, Colors.White, 2f, true);
                DrawArc(p, radius + 8f, 0, Mathf.Tau, 32, fill, 2f, true);
                CutRing(p, radius + 6.5f, 5f);
            }
            if (IsUprising?.Invoke(i) == true && !FireUprisings) DrawArc(p, radius + 11f, 0, Mathf.Tau, 32, Ui.Danger, 2.5f, true);   // else the fire (GalaxyView.Fire.cs)
            bool blockaded = IsBlockaded?.Invoke(i) == true;
            if (blockaded) CutRing(p, radius + 14f, 2f);
            if (blockaded) // dashed, so it differs from the uprising ring by shape too, not only by colour
                for (int k = 0; k < 12; k++) DrawArc(p, radius + 14f, k * Mathf.Tau / 12f, k * Mathf.Tau / 12f + Mathf.Tau / 24f, 4, Ui.Warn, 2f, true);
            if (i == focus || i == Hovered)
            {
                float o = blockaded ? 14f : IsUprising?.Invoke(i) == true ? (FireUprisings ? FireOuter(i) - radius : 11f) : DrawsSeal(i) ? SphereRadius(i) - radius : IsHq?.Invoke(i) == true ? 8f : 0f;
                if (i == focus) focusOut = o; else hoverOut = o;
            }
        }
        // the selection ring sits just outside the system's own rings: on your HQ it used to fall between the HQ's two rings and hardly showed
        // (ui-inspo review 2026-11-14)
        if (focus >= 0) { DrawArc(SphereCentre(focus), radius + (focusOut > 0 ? focusOut + 4f : 4f), 0, Mathf.Tau, 32, Colors.White, 2f, true); CutRing(SphereCentre(focus), radius + (focusOut > 0 ? focusOut + 4f : 4f), 2f); }
        if (Hovered >= 0 && Hovered != focus) { DrawArc(SphereCentre(Hovered), radius + (hoverOut > 0 ? hoverOut + 3.5f : 3f), 0, Mathf.Tau, 32, new Color(1, 1, 1, 0.6f), 1.5f, true); CutRing(SphereCentre(Hovered), radius + (hoverOut > 0 ? hoverOut + 3.5f : 3f), 1.5f); }

        // no capital or HQ tags on the map, for either side (Paul 2026-11-11 "Remove this as well" for your own; 2026-11-14 "Remove it" for
        // the enemy's): the capital ring, the system card and the HQ buttons still show them
        var taken = new LabelSpace();
        var markers = LabelObstacles?.Invoke().ToList() ?? new List<Rect2>(); // fleet markers and the boxes on the map
        foreach (var mk in markers) CutRect(mk);

        // the hovered sector's name, just above its outline (only on hover: for the selected system it would sit on its fleets' names)
        if (markedShape != null) SectorName(markedShape, MarkedSector, taken, markers);
        if (sectorShape != null && lit) SectorName(sectorShape, hoverSector, taken, markers);

        DrawMarkTexts(radius, screenRect, taken);
        DrawSystemNames(focus, radius, screenRect, taken);
    }

    /// <summary>The routes and the move preview, on the lane layer, after _Draw has listed what they must keep clear of.</summary>
    void DrawRoutes(CanvasItem on)
    {
        if (Galaxy == null) return;
        int focus = Selected >= 0 ? Selected : Hovered;
        var screenRect = new Rect2(Vector2.Zero, Size).Grow(40);
        // lanes (planets/15, Paul 2026-10-16): ships fly anywhere, the drawn links are the fast stretches.
        // Major routes (3x) are brighter and thicker than minor routes (1.5x); nothing else is drawn between systems.
        for (int k = 0; _showRoutes && k < _drawOrder.Length; k++)
        {
            var lane = Galaxy.Lanes[_drawOrder[k]];
            var a = SystemScreen(lane.A); var b = SystemScreen(lane.B);
            if (!screenRect.HasPoint(a) && !screenRect.HasPoint(b) && !SegmentMayCross(a, b)) continue;
            if (!Trimmed(lane.A, lane.B, out a, out b)) continue;   // SphereMargin: lanes stop short of the spheres
            if (lane.Tier == 1) { if (!CarriesTraffic(lane)) CutLine(on, a, b, new Color(MajorRouteColor, GreatRouteAlpha), GreatRouteWidth); }   // a paying link of yours is traffic instead (GalaxyView.Traffic.cs)
            else CutLine(on, a, b, new Color(LaneColor, RouteAlpha), RouteWidth);
        }
        // the great-route link under the mouse lights up as the focused system's links do (its card: GameScreen.Lanes.cs)
        if (_showRoutes && HoveredLane >= 0 && HoveredLane < Galaxy.Lanes.Count)
            if (Trimmed(Galaxy.Lanes[HoveredLane].A, Galaxy.Lanes[HoveredLane].B, out var ha, out var hb)) CutLine(on, ha, hb, new Color(1f, 1f, 1f, 0.7f), FocusGreatWidth);
        // route links of the focused system, drawn on top
        if (_showRoutes && focus >= 0)
            foreach (var nb in Galaxy.NeighboursOf(focus))
                if (Trimmed(focus, nb.System, out var fa, out var fb)) CutLine(on, fa, fb, new Color(1f, 1f, 1f, 0.7f), nb.Lane.Tier == 1 ? FocusGreatWidth : FocusRouteWidth);

        // route preview: solid along a route link, dashed for a free jump through open space
        if (PathPreview is { Count: > 1 })
        {
            for (int k = 0; k + 1 < PathPreview.Count; k++)
            {
                if (!Trimmed(PathPreview[k], PathPreview[k + 1], out var a, out var b)) continue;
                bool route = PathRouteHop != null && k < PathRouteHop.Count ? PathRouteHop[k] : Galaxy.FindLane(PathPreview[k], PathPreview[k + 1]) != null;
                if (route) CutLine(on, a, b, PathColor, PreviewWidth);
                else CutLine(on, a, b, PathColor, PreviewJumpWidth, true, PreviewJumpDash);
            }
        }
    }

    /// <summary>A system's pixel sphere (<see cref="SystemSphere"/>), centred on its place and set on whole layout pixels so its pixels stay
    /// square. Never under 5 pixels across: a 4-pixel disc is a square.</summary>
    void DrawSphere(Vector2 p, Color c, float r)
    {
        var tex = SystemSphere.Of(c, Math.Max(MinSphere, Mathf.RoundToInt(2 * r)));
        var size = tex.GetSize();
        DrawTexture(tex, (p - size / 2f).Round());
    }

    /// <summary>A sector's name beside its outline: above it if that spot is free, else below, else at the top corners. Free means off
    /// the fleet markers, the boxes on the map and the sector's own system dots (QA: "CHARTER SECTOR" sat on Fleet 1).</summary>
    void SectorName(Vector2[] sectorShape, int sector, LabelSpace taken, List<Rect2> markers)
    {
        string text = _sectors[sector].name.ToUpperInvariant();
        const int fs = 13;
        var size = _font.GetStringSize(text, HorizontalAlignment.Left, -1, fs);
        float top = sectorShape.Min(v => v.Y), bottom = sectorShape.Max(v => v.Y), cx = sectorShape.Average(v => v.X);
        float minX = sectorShape.Min(v => v.X), maxX = sectorShape.Max(v => v.X);
        var blocked = new List<Rect2>(markers);
        float r = SystemRadius + 3f;
        foreach (int m in _sectors[sector].members) blocked.Add(new Rect2(SystemScreen(m) - new Vector2(r, r), new Vector2(2 * r, 2 * r)));
        var spots = new[]
        {
            new Vector2(cx - size.X / 2f, top - size.Y - 2f), new Vector2(cx - size.X / 2f, bottom + 4f),
            new Vector2(minX, top - size.Y - 2f), new Vector2(maxX - size.X, top - size.Y - 2f),
            new Vector2(minX, bottom + 4f), new Vector2(maxX - size.X, bottom + 4f),
        };
        var box = new Rect2(spots[0], size);
        foreach (var at in spots)
        {
            var b = new Rect2(at, size);
            if (!taken.Hits(b) && !blocked.Any(o => o.Intersects(b))) { box = b; break; }
        }
        DrawStringOutline(_font, box.Position + new Vector2(0, _font.GetAscent(fs)), text, HorizontalAlignment.Left, -1, fs, 4, new Color(0, 0, 0, 0.9f));
        DrawString(_font, box.Position + new Vector2(0, _font.GetAscent(fs)), text, HorizontalAlignment.Left, -1, fs, new Color(SectorColor, 0.95f));
        taken.Add(box); CutRect(box.Grow(2f));
    }

    // ---- system names ----
    // Names never sit on each other, on a system dot, on a capital tag or on a fleet. Each name tries eight spots around its dot
    // and is left out when none is free. Names are placed in order of importance (the focused system, headquarters, your systems,
    // enemy systems, neutral ones; big lane hubs first), so zoomed out you read the key worlds and more names appear as you zoom in.
    static readonly Vector2[] Spots =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(0.7f, -0.7f), new(0.7f, 0.7f), new(-0.7f, -0.7f), new(-0.7f, 0.7f),
    };

    /// <summary>The sector being pointed at: the one under the mouse, or the one of the dot under it (pointing at a dot keeps its
    /// sector's names on: they used to blink off as the mouse crossed a dot). The selected system's sector does not count.
    /// None with influence zones on: sectors are off the map, so pointing at a world names only that world (Paul 2026-12-13:
    /// "hover on a system still displays the old sector systems names. remove this feature").</summary>
    int PointedSector => ZonesOn ? -1 : HoveredSector >= 0 ? HoveredSector : Hovered >= 0 ? _sectorOf[Hovered] : -1;

    /// <summary>Is the name of this system wanted now? Yours from <see cref="NameZoom"/>; any other only while its dot is pointed at (or, on
    /// the sector map, its sector), or it is selected; everything while Alt is held (Paul 2026-11-18, picks 1 and 9).</summary>
    public bool NameWanted(int i)
    {
        if (i == Selected || i == Hovered || i == NamedSystem || _showAllNames) return true;
        int ps = PointedSector;
        if (ps >= 0 && _sectorOf[i] == ps) return true;
        return _zoom >= NameZoom && IsUnknown?.Invoke(i) != true && Player != null && OwnerOf?.Invoke(i) == Player;
    }

    /// <summary>The layer's counts (MapMark.Text): just under the dot, outside its rings, in the pixel face with a black outline, so a pile of
    /// troops reads as a number at a glance (Paul 2026-12-20, the Troops layer). The names then find room around them.</summary>
    void DrawMarkTexts(float radius, Rect2 screenRect, LabelSpace taken)
    {
        if (Mark == null) return;
        var font = NameFace;
        const int fs = NameSize;
        // the biggest marks first, so where counts crowd the biggest pile keeps its number; each tries under, over, right, then left of its
        // dot and is left out where none is free (the halo still shows)
        var list = new List<(int i, MapMark m)>();
        for (int i = 0; i < _pos.Length; i++)
            if (Mark(i) is { Text: { Length: > 0 } } m && screenRect.HasPoint(SystemScreen(i))) list.Add((i, m));
        list.Sort((x, y) => x.m.Size != y.m.Size ? y.m.Size.CompareTo(x.m.Size) : x.i.CompareTo(y.i));
        var view = new Rect2(Vector2.Zero, Size);
        foreach (var (i, m) in list)
        {
            var p = SystemScreen(i);
            var size = font.GetStringSize(m.Text, HorizontalAlignment.Left, -1, fs);
            float gap = radius + RingOut(i) + 2f;
            Rect2? spot = null;
            foreach (var at in new[]
            {
                new Rect2(p + new Vector2(-size.X / 2f, gap), size), new Rect2(p + new Vector2(-size.X / 2f, -gap - size.Y), size),
                new Rect2(p + new Vector2(gap + 1f, -size.Y / 2f), size), new Rect2(p + new Vector2(-gap - 1f - size.X, -size.Y / 2f), size),
            })
                if (view.Encloses(at) && !taken.Hits(at)) { spot = at; break; }
            if (spot is not { } box) continue;
            taken.Add(box.GrowIndividual(NamePad.X, NamePad.Y, NamePad.X, NamePad.Y));
            CutRect(box.Grow(2f));
            var baseLine = (box.Position + new Vector2(0, font.GetAscent(fs))).Round();
            DrawStringOutline(font, baseLine, m.Text, HorizontalAlignment.Left, -1, fs, 4, new Color(0, 0, 0, 0.85f));
            DrawString(font, baseLine, m.Text, HorizontalAlignment.Left, -1, fs, m.TextColor.A > 0 ? m.TextColor : new Color(m.Color, 1f));
        }
    }

    void DrawSystemNames(int focus, float radius, Rect2 screenRect, LabelSpace taken)
    {
        var view = new Rect2(Vector2.Zero, Size);
        var order = new List<(int i, int rank)>();
        int pointed = PointedSector;
        for (int i = 0; i < _pos.Length; i++)
        {
            var p = SystemScreen(i);
            if (!screenRect.HasPoint(p)) continue;
            // every dot keeps its own rings free (HQ, uprising, blockade): "Charter" used to end under its own HQ ring
            float r = radius + Math.Max(1.5f, RingOut(i) + 0.5f);
            taken.Add(new Rect2(p - new Vector2(r, r), new Vector2(2 * r, 2 * r)));
            if (!NameWanted(i)) continue;
            bool unknown = IsUnknown?.Invoke(i) == true;
            int rank = LabelRank(i, focus, unknown);
            if (pointed >= 0 && _sectorOf[i] == pointed) rank = Math.Max(rank, 50); // the pointed sector's names before your names nearby
            order.Add((i, rank));
        }
        if (LabelObstacles != null) foreach (var rect in LabelObstacles()) taken.Add(rect);
        order.Sort((x, y) => x.rank != y.rank ? y.rank.CompareTo(x.rank) : _weight[y.i] != _weight[x.i] ? _weight[y.i].CompareTo(_weight[x.i]) : x.i.CompareTo(y.i));

        foreach (var (i, _) in order)
        {
            bool key = i == focus || i == Hovered || i == NamedSystem;
            // Pixel Operator 16, the windows' pixel face (Paul 2026-12-14: "replace the systems' name font to the Pixel one"): one font pixel
            // to a layout pixel, so one size for every name; the pointed or selected name stands out by full white only
            var font = NameFace;
            const int fs = NameSize;
            string text = Galaxy.Systems[i].Name;
            var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, fs);
            var p = SystemScreen(i);
            float gap = radius + RingOut(i) + (key ? 6f : 3f);   // start outside the system's own rings
            Rect2? spot = null;
            foreach (var d in Spots)
            {
                // the spot's anchor is on a circle around the dot; the text box hangs off it away from the dot
                var anchor = p + d * gap;
                var box = new Rect2(anchor + new Vector2(d.X > 0.1f ? 0 : d.X < -0.1f ? -size.X : -size.X / 2f,
                                                         d.Y > 0.1f ? 0 : d.Y < -0.1f ? -size.Y : -size.Y / 2f), size);
                if (!view.Encloses(box) || taken.Hits(box)) continue;
                spot = box; break;
            }
            if (spot == null && key) spot = new Rect2(p + new Vector2(gap, -size.Y / 2f), size); // the focused name always shows
            if (spot is not { } at) continue;
            taken.Add(at.GrowIndividual(NamePad.X, NamePad.Y, NamePad.X, NamePad.Y)); // the next name keeps its distance
            CutRect(at.Grow(2f));   // its black outline
            var baseLine = (at.Position + new Vector2(0, font.GetAscent(fs))).Round();   // on whole pixels, or the pixel letters blur
            bool unknown = IsUnknown?.Invoke(i) == true;
            float a = key ? 1f : unknown ? 0.45f : OwnerOf?.Invoke(i) == null ? 0.72f : 0.92f;
            DrawStringOutline(font, baseLine, text, HorizontalAlignment.Left, -1, fs, 4, new Color(0, 0, 0, 0.85f));
            DrawString(font, baseLine, text, HorizontalAlignment.Left, -1, fs, new Color(1, 1, 1, a));
        }
    }

    int LabelRank(int i, int focus, bool unknown)
    {
        if (i == focus || i == Hovered || i == NamedSystem) return 100;
        if (unknown) return 0;
        var owner = OwnerOf?.Invoke(i);
        if (owner != null && owner == Player) return 30;
        if (owner != null) return 20;
        return 10;
    }

    /// <summary>Rectangles already used on screen; a coarse grid keeps the overlap test cheap with 360 names. The fleet layer places its
    /// words with it too.</summary>
    internal sealed class LabelSpace
    {
        const float Cell = 64f;
        readonly Dictionary<(int, int), List<Rect2>> _cells = new(); // looked up by key only, never iterated
        public void Add(Rect2 r)
        {
            foreach (var key in Keys(r))
            {
                if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<Rect2>();
                list.Add(r);
            }
        }
        public bool Hits(Rect2 r)
        {
            foreach (var key in Keys(r))
                if (_cells.TryGetValue(key, out var list))
                    foreach (var o in list) if (o.Intersects(r)) return true;
            return false;
        }
        static IEnumerable<(int, int)> Keys(Rect2 r)
        {
            int x0 = Mathf.FloorToInt(r.Position.X / Cell), x1 = Mathf.FloorToInt(r.End.X / Cell);
            int y0 = Mathf.FloorToInt(r.Position.Y / Cell), y1 = Mathf.FloorToInt(r.End.Y / Cell);
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) yield return (x, y);
        }
    }

    // ---- sector outline (shown on hover) ----
    /// <summary>A rounded shape around the systems of a sector on screen, padded by <paramref name="pad"/> pixels.</summary>
    Vector2[] SectorOutline(int sector, float pad)
    {
        var pts = _sectors[sector].members.Select(SystemScreen).ToArray();
        // a small circle around each system, then the hull of all of them: rounded, and never degenerate
        var cloud = new List<Vector2>(pts.Length * 12);
        foreach (var p in pts)
            for (int k = 0; k < 12; k++) cloud.Add(p + Vector2.FromAngle(k * Mathf.Tau / 12f) * pad);
        var hull = Geometry2D.ConvexHull(cloud.ToArray());
        return hull.Length >= 3 ? hull[..^1] : null; // ConvexHull repeats the first point at the end
    }

    static Vector2[] Closed(Vector2[] poly) => poly.Append(poly[0]).ToArray();

    // Cheap test so long lanes crossing the screen from two off-screen ends still draw.
    bool SegmentMayCross(Vector2 a, Vector2 b)
    {
        var r = new Rect2(Vector2.Zero, Size);
        var bb = new Rect2(a, Vector2.Zero).Expand(b);
        return r.Intersects(bb);
    }
}
