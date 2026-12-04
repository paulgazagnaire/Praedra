using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>How the map colours a sector by the side that holds it (Paul 2026-12-03: "sectors outlines and background to change color to
/// reflect the faction controling them", and "something that allows sectors to be visually linked"). Of the three looks he was shown he
/// picked 2, One territory (2026-12-03 20:57Z); Tiles + bridges and Territory glow were dropped.</summary>
public enum SectorLook
{
    /// <summary>Every sector a quiet grey tile, as before 2026-12-03.</summary>
    Off,
    /// <summary>Neighbouring sectors of one side become one territory: one outer edge, an even fill, the sector lines inside faint.</summary>
    Territory,
}

// Sector colours by holder. Display only: no game rule reads it (the rule sheets have no "sector control"). As your side knows the map
// (unexplored and destroyed worlds count as held by nobody), the side with more of a sector's worlds colours it (Paul 2026-12-03: "a
// sector changes color depending on the number of controlled systems"). A tie, or nobody holding any, stays grey ("if a sector is
// contested, then it stays grey, no need for fancy colors or pattern here. KISS"). HoldOf still tells leading from holding (half or
// more) for the summary; both look the same.
public partial class GalaxyView
{
    /// <summary>The look in use: DEFAULT Territory (Paul's pick, 2026-12-03). `--sectorlook off|territory` for shots.</summary>
    public static SectorLook Look = SectorLook.Territory;
    public enum HoldKind { Neutral, Leads, Holds, Contested }
    public readonly record struct SectorHold(HoldKind Kind, Side? Side, int Yours, int Theirs, int Worlds);

    // two sectors are neighbours when two of their worlds are this close on the drawn map (map units, after SectorPull): the sectors
    // that flow into one territory when one side has both
    const float NearUnits = 50f;
    (int a, int b)[] _near = Array.Empty<(int, int)>();
    TerritoryGroup _territory;

    /// <summary>Who holds a sector, as your side knows it.</summary>
    public SectorHold HoldOf(int k)
    {
        var player = Player ?? Side.Hand;
        int you = 0, them = 0, worlds = 0;
        foreach (int m in _sectors[k].members)
        {
            if (DrawsDestroyed(m)) continue;
            worlds++;
            if (IsUnknown?.Invoke(m) == true) continue;
            var o = OwnerOf?.Invoke(m);
            if (o == null) continue;
            if (o == player) you++; else them++;
        }
        if (you == 0 && them == 0) return new(HoldKind.Neutral, null, 0, 0, worlds);
        if (you == them) return new(HoldKind.Contested, null, you, them, worlds);
        var side = you > them ? player : player == Side.Hand ? Side.Collective : Side.Hand;
        int most = Math.Max(you, them);
        return new(most * 2 >= worlds ? HoldKind.Holds : HoldKind.Leads, side, you, them, worlds);
    }

    /// <summary>How many sectors the map has, and the systems (by index) in one, for the playtest.</summary>
    public int SectorCount => _sectors.Count;
    public IReadOnlyList<int> SectorWorlds(int k) => _sectors[k].members;

    /// <summary>Whether a sector takes its holder's colour: a side has more of its worlds than the other (it leads or holds it).</summary>
    static bool Tinted(SectorHold h) => h.Kind is HoldKind.Leads or HoldKind.Holds;

    /// <summary>Counts of sectors by hold, for shots and the playtest.</summary>
    public string HoldSummary()
    {
        var c = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int k = 0; k < _sectors.Count; k++)
        {
            var h = HoldOf(k);
            string key = h.Kind + (h.Side == null ? "" : h.Side == (Player ?? Side.Hand) ? " you" : " enemy");
            c[key] = c.GetValueOrDefault(key) + 1;
        }
        return string.Join(", ", c.Select(x => $"{x.Key} {x.Value}"));
    }

    /// <summary>A sector's shape in map units (as <see cref="SectorOutline"/>, which works on screen), padded by <paramref name="pad"/> map units.</summary>
    Vector2[] WorldOutline(int sector, float pad)
    {
        var cloud = new List<Vector2>(_sectors[sector].members.Length * 12);
        foreach (int m in _sectors[sector].members)
            for (int k = 0; k < 12; k++) cloud.Add(_pos[m] + Vector2.FromAngle(k * Mathf.Tau / 12f) * pad);
        var hull = Geometry2D.ConvexHull(cloud.ToArray());
        return hull.Length >= 4 ? hull[..^1] : null;
    }

    /// <summary>A hovered or opened sector nobody colours: the map's neutral grey while sectors take their holder's colour (UI review 1
    /// on #500: the old blue-grey flashed pale blue under the mouse), else the old blue-grey.</summary>
    Color QuietSectorColour => Look == SectorLook.Off ? SectorColor : NeutralColor;

    /// <summary>The colour a held sector is drawn in, or null for neutral and contested ones.</summary>
    Color? HolderColour(int k) => Look != SectorLook.Off && HoldOf(k) is { Side: Side s } h && Tinted(h) ? SideColor(s) : null;

    void InitTerritory()
    {
        // neighbours, once: the drawn positions do not move after Init
        var near = new List<(int, int)>();
        for (int a = 0; a < _sectors.Count; a++)
            for (int b = a + 1; b < _sectors.Count; b++)
            {
                if (!_sectorBox[a].Grow(NearUnits).Intersects(_sectorBox[b])) continue;
                bool close = false;
                foreach (int i in _sectors[a].members)
                {
                    foreach (int j in _sectors[b].members)
                        if (_pos[i].DistanceSquaredTo(_pos[j]) < NearUnits * NearUnits) { close = true; break; }
                    if (close) break;
                }
                if (close) near.Add((a, b));
            }
        _near = near.ToArray();
        _territory?.QueueFree();
        _territory = new TerritoryGroup(this);
        AddChild(_territory);
        MoveChild(_territory, _backdrop != null ? _backdrop.GetIndex() + 1 : 0);
    }

    /// <summary>The quiet tile of a sector that is not hovered or open, in the look in use. False: draw the old grey tile.</summary>
    bool DrawHeldTile(int k, Vector2[] shape)
    {
        if (Look == SectorLook.Off) return false;
        var h = HoldOf(k);
        if (Tinted(h))
        {
            // one strength for every tinted sector (review 1: a fill step between "leads" and "holds" was too faint to read)
            // the faint sector line inside the territory; the fill and the territory's outer edge are the territory layer's
            DrawPolyline(Closed(shape), new Color(SideColor(h.Side!.Value), 0.16f), SectorEdgeWidth);
            return true;
        }
        // nobody's, or a tie: the map's neutral grey, so a faint blue never reads as neutral (the old tile is blue-grey)
        DrawColoredPolygon(shape, new Color(NeutralColor, 0.025f));
        DrawPolyline(Closed(shape), new Color(NeutralColor, 0.16f), SectorEdgeWidth);
        return true;
    }

    /// <summary>
    /// The coloured territory under the map's lanes and worlds. Its pieces (the tinted sectors' shapes and the waists joining neighbours of
    /// one side) are drawn opaque into this group, then the group's shader lays them on the map in the side's colour: an even fill (one
    /// strength for every tinted sector) and one 1 px edge round the whole joined shape (the shader
    /// finds it where the pieces end, so pieces that overlap never show a seam).
    /// It draws after the galaxy picture and its veil, before the map (both are drawn behind the map).
    /// </summary>
    sealed partial class TerritoryGroup : CanvasGroup
    {
        readonly GalaxyView _v;
        readonly ShaderMaterial _mat;
        readonly Paint _paint;

        public TerritoryGroup(GalaxyView v)
        {
            _v = v;
            ShowBehindParent = true;
            FitMargin = 0; ClearMargin = 0;
            _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/SectorTerritory.gdshader") };
            Material = _mat;
            _paint = new Paint(v);
            AddChild(_paint);
        }

        public override void _Process(double delta)
        {
            var look = Look;
            Visible = look != SectorLook.Off && !_v.ZonesOn;   // influence zones replace sectors
            if (!Visible) return;
            var player = _v.Player ?? Side.Hand;
            _mat.SetShaderParameter("you_col", _v.SideColor(player));
            _mat.SetShaderParameter("enemy_col", _v.SideColor(player == Side.Hand ? Side.Collective : Side.Hand));
            _paint.Refresh();
        }

        /// <summary>Draws the pieces, opaque: red = your territory, green = the enemy's.
        /// The pieces are worked out in map units, and drawn again, only when the zoom or the holders change; as the map pans or zooms, only
        /// this node's position and scale follow the view (UI review 1 on #500: no redraw every frame).</summary>
        sealed partial class Paint : Node2D
        {
            readonly GalaxyView _v;
            public Paint(GalaxyView v) { _v = v; }
            readonly List<(Vector2[] poly, Color ink)> _pieces = new();
            string _key;

            public void Refresh()
            {
                var v = _v;
                if (v.Galaxy == null) return;
                int n = v._sectors.Count;
                var holds = new SectorHold[n];
                for (int k = 0; k < n; k++) holds[k] = v.HoldOf(k);
                float ppu = v.PxPerUnit;
                // the shapes are rebuilt on the CPU only when the zoom moves a step of 5% (Ponytail on #500): a smooth zoom would
                // otherwise rebuild them every frame; within a step the pad and the waists are at most 5% off, under a pixel
                float step = Mathf.Pow(ZoomStep, Mathf.Round(Mathf.Log(ppu) / Mathf.Log(ZoomStep)));
                string key = $"{Look}|{step:F5}|" + string.Concat(holds.Select(h => Tinted(h) ? (h.Side == (v.Player ?? Side.Hand) ? 'Y' : 'E') : '.'));
                if (key != _key) { _key = key; Build(holds, step); QueueRedraw(); }
                // pieces are in map units: the view's transform puts them on screen
                Position = v.Size / 2f - v.ViewCenter * ppu;
                Scale = new Vector2(ppu, ppu);
            }

            public override void _Draw()
            {
                foreach (var (poly, ink) in _pieces) DrawColoredPolygon(poly, ink);
            }

            const float ZoomStep = 1.05f;

            void Build(SectorHold[] holds, float ppu)
            {
                var v = _v;
                _pieces.Clear();
                int n = holds.Length;
                float pad = (v.SystemRadius + SectorPadPx) / ppu;   // the sector shape's pad, in map units at this zoom
                var player = v.Player ?? Side.Hand;
                bool Held(int k) => Tinted(holds[k]);
                Color Ink(int k) => holds[k].Side == player ? new Color(1, 0, 0) : new Color(0, 1, 0);
                var shapes = new Vector2[n][];
                for (int k = 0; k < n; k++) if (Held(k)) shapes[k] = v.WorldOutline(k, pad);
                var pairs = v._near.Where(p => shapes[p.a] != null && shapes[p.b] != null && holds[p.a].Side == holds[p.b].Side).ToList();
                // a waist never paints over a sector that is not this side's (grey, or the other side's) lying in the gap (Ponytail on
                // #500): it is cut back to that sector's edge, and dropped if the sector lies wholly inside it
                var others = new Vector2[n][];
                void AddWaist(List<Vector2[]> polys, int a)
                {
                    foreach (var poly in polys)
                    {
                        var box = new Rect2(poly[0], Vector2.Zero);
                        foreach (var q in poly) box = box.Expand(q);
                        var cut = new List<Vector2[]> { poly };
                        for (int k = 0; k < n && cut.Count > 0; k++)
                        {
                            if (holds[k].Side == holds[a].Side && Held(k)) continue;
                            if (!v._sectorBox[k].Grow(pad).Intersects(box)) continue;
                            var other = others[k] ??= v.WorldOutline(k, pad);
                            if (other == null) continue;
                            var next = new List<Vector2[]>();
                            foreach (var c in cut)
                            {
                                var left = Geometry2D.ClipPolygons(c, other);
                                if (left.Any(Geometry2D.IsPolygonClockwise)) continue;   // the sector lies inside the waist: no waist here
                                next.AddRange(left);
                            }
                            cut = next;
                        }
                        foreach (var c in cut) _pieces.Add((c, Ink(a)));
                    }
                }
                // neighbours of one side flow into one shape: each pair (and each three that touch) is "closed" (grown, joined, shrunk
                // back), which fills the gap between them with a smooth waist and leaves their outer sides as they were
                foreach (var (a, b) in pairs)
                    AddWaist(Closing(new[] { shapes[a], shapes[b] }, GapOf(shapes[a], shapes[b]) * 0.5f + 12f / ppu), a);
                var near = new HashSet<(int, int)>(pairs);
                foreach (var (a, b) in pairs)
                    foreach (var (c, d) in pairs)
                    {
                        if (c != b || !near.Contains((a, d))) continue;   // a < b < d, all three neighbours
                        float r = Mathf.Max(GapOf(shapes[a], shapes[b]), Mathf.Max(GapOf(shapes[b], shapes[d]), GapOf(shapes[a], shapes[d]))) * 0.5f + 12f / ppu;
                        AddWaist(Closing(new[] { shapes[a], shapes[b], shapes[d] }, r), a);
                    }
                FillPockets(holds, shapes, player);
                // the tinted sectors themselves on top
                for (int k = 0; k < n; k++)
                    if (shapes[k] != null) _pieces.Add((shapes[k], Ink(k)));
            }

            /// <summary>
            /// Where four or more sectors of one side meet round a gap, the joined pieces can close round a small pocket of empty map that
            /// no pair or three fills: it would show as a stray dark hole with an edge. A pocket with no other sector's world in it is
            /// filled; one with someone else's world in it stays open.
            /// </summary>
            void FillPockets(SectorHold[] holds, Vector2[][] shapes, Side player)
            {
                var v = _v;
                var fills = new List<(Vector2[] poly, Color ink)>();
                foreach (bool mine in new[] { true, false })
                {
                    bool Ours(int k) => shapes[k] != null && (holds[k].Side == player) == mine;
                    var pieces = _pieces.Where(p => (mine ? p.ink.R : p.ink.G) > 0).Select(p => p.poly)
                        .Concat(Enumerable.Range(0, holds.Length).Where(Ours).Select(k => shapes[k]));
                    var outers = new List<Vector2[]>();
                    var pockets = new List<Vector2[]>();
                    foreach (var piece in pieces)
                    {
                        var cur = piece;
                        var rest = new List<Vector2[]>();
                        foreach (var o in outers)
                        {
                            var m = Geometry2D.MergePolygons(o, cur);
                            var outs = m.Where(x => !Geometry2D.IsPolygonClockwise(x)).ToList();
                            if (outs.Count == 1) { cur = outs[0]; pockets.AddRange(m.Where(Geometry2D.IsPolygonClockwise)); }
                            else rest.Add(o);
                        }
                        rest.Add(cur);
                        outers = rest;
                    }
                    foreach (var pocket in pockets)
                    {
                        bool someoneElse = false;
                        for (int k = 0; k < holds.Length && !someoneElse; k++)
                        {
                            if (Ours(k)) continue;
                            foreach (int w in v._sectors[k].members)
                                if (Geometry2D.IsPointInPolygon(v._pos[w], pocket)) { someoneElse = true; break; }
                        }
                        if (someoneElse) continue;
                        var poly = (Vector2[])pocket.Clone();
                        Array.Reverse(poly);
                        fills.Add((poly, mine ? new Color(1, 0, 0) : new Color(0, 1, 0)));
                    }
                }
                _pieces.AddRange(fills);
            }

            static float GapOf(Vector2[] a, Vector2[] b)
            {
                float best = float.MaxValue;
                foreach (var p in a) foreach (var q in b) best = Mathf.Min(best, p.DistanceSquaredTo(q));
                return Mathf.Sqrt(best);
            }

            /// <summary>The shapes grown by r, joined, and shrunk back by r: the gaps narrower than 2r between them filled with a smooth waist.
            /// Only outer outlines come back; a result with a hole in it is dropped (it would paint over what lies inside).</summary>
            static List<Vector2[]> Closing(Vector2[][] shapes, float r)
            {
                var o = new List<Vector2[]>();
                var grown = new List<Vector2[]>();
                foreach (var s in shapes) foreach (var g in Geometry2D.OffsetPolygon(s, r, Geometry2D.PolyJoinType.Round)) grown.Add(g);
                if (grown.Count == 0) return o;
                var joined = new List<Vector2[]> { grown[0] };
                for (int i = 1; i < grown.Count; i++)
                {
                    var next = new List<Vector2[]>();
                    var cur = grown[i];
                    foreach (var j in joined)
                    {
                        var m = Geometry2D.MergePolygons(j, cur);
                        if (m.Count == 1) cur = m[0]; else next.Add(j);
                    }
                    next.Add(cur);
                    joined = next;
                }
                if (joined.Any(Geometry2D.IsPolygonClockwise)) return o;
                foreach (var j in joined)
                    foreach (var back in Geometry2D.OffsetPolygon(j, -r, Geometry2D.PolyJoinType.Round))
                    {
                        if (Geometry2D.IsPolygonClockwise(back)) return new List<Vector2[]>();
                        o.Add(back);
                    }
                return o;
            }
        }
    }
}
