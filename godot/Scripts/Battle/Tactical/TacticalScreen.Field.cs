using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The field: the hex grid at 5% (design brief, Battlefield), the field's rim, the debris you know, your deployment zone, the rows the closing
// field has taken, and every frame the marks over it: occupied tiles outlined in their side's colour, the tile under the mouse at 30%, paths
// (100% for the picked ships, 20% for the rest), waypoints, the arrival-facing preview and the reach preview.
public partial class TacticalScreen
{
    MeshInstance3D _grid, _rocks, _staticFill, _fogMesh;
    /// <summary>The grid's own material: its fade steps it back while the battle runs (TacticalScreen.Rings.cs).</summary>
    ShaderMaterial _gridMat;
    ImmediateMesh _occ, _over, _fill;
    int _rocksFor = -1, _fillKey = int.MinValue;
    long _fogKey = long.MinValue;
    /// <summary>The tiles your side sees now (from the engine), or null with fog off.</summary>
    HashSet<Tile> _sight;

    const float GridAlpha = 0.05f, HoverAlpha = 0.30f;

    void BuildField()
    {
        _gridMat = new ShaderMaterial { Shader = TacticalLook.Lines.Shader };
        _grid = new MeshInstance3D { Name = "Grid", Mesh = GridMesh(_b.Field, _gridMat), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _world.AddChild(_grid);
        _rocks = new MeshInstance3D { Name = "Debris" };
        _world.AddChild(_rocks);
        _staticFill = new MeshInstance3D { Name = "Zones", Mesh = new ImmediateMesh() };
        _world.AddChild(_staticFill);
        _fogMesh = new MeshInstance3D { Name = "Fog", Mesh = new ImmediateMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _world.AddChild(_fogMesh);
        _occ = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Outlines", Mesh = _occ });
        _fill = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Preview", Mesh = _fill });
        _over = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Marks", Mesh = _over });
        BuildRings();
    }

    /// <summary>The rim circle's radius: the outer hex centres plus a corner and a little (drawn, not a rule).</summary>
    static float RimRadius(Field f) => f.Radius * TacticalLook.T + TacticalLook.S + 60f;

    static ArrayMesh GridMesh(Field f, Material gridMat)
    {
        var pts = new List<Vector3>();
        var cols = new List<Color>();
        var c = new Color(1, 1, 1, GridAlpha);
        // every edge once (N, NE and SE sides of each hex, plus the outer sides of the rim tiles), so all lines carry the same 5% and none doubles
        foreach (var t in f.Tiles)
        {
            var w = TacticalLook.World(t);
            for (int d = 0; d < Dirs.Count; d++)
            {
                if (d >= 3 && f.In(t + Dirs.Vec(d))) continue;
                var (a, b) = TacticalLook.TileEdge(w, d);
                pts.Add(a); pts.Add(b); cols.Add(c); cols.Add(c);
            }
        }
        var m = new ArrayMesh();
        void Surface(List<Vector3> p, List<Color> c, Material mat)
        {
            var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = p.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = c.ToArray();
            m.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
            m.SurfaceSetMaterial(m.GetSurfaceCount() - 1, mat);
        }
        Surface(pts, cols, gridMat); // the hex lines: fade while the battle runs
        pts = new List<Vector3>(); cols = new List<Color>();
        // the field's rim: a circle just outside the outer hexes' corners, a little stronger than the grid (it never fades: the edge matters)
        float r = RimRadius(f);
        var rim = new Color(1, 1, 1, 0.14f);
        for (int i = 0; i < 128; i++)
        {
            float a0 = i * Mathf.Tau / 128, a1 = (i + 1) * Mathf.Tau / 128;
            pts.Add(new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r)); pts.Add(new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
            cols.Add(rim); cols.Add(rim);
        }
        Surface(pts, cols, TacticalLook.Lines);
        return m;
    }

    /// <summary>After each view: rebuild the debris when you learned of more, and the zone and closed-row fills when they changed.</summary>
    void FieldFromView()
    {
        if (_view.KnownDebris.Count != _rocksFor) { _rocksFor = _view.KnownDebris.Count; _rocks.Mesh = DebrisMesh(_view.KnownDebris); }
        int key = (_view.Phase == Phase.Deployment ? 1 : 0) + 2 * _view.ClosedRows[0] + 200 * _view.ClosedRows[1];
        if (key != _fillKey) { _fillKey = key; StaticFill(); }
        FogFromView();
    }

    // Fog you can see (Admiral, step 2 review: "the top defect"). The engine says which tiles your side sees (TacticalBattle.SightTiles, the same
    // test it uses to show an enemy). Seen tiles get a faint light floor; tiles you do not see stay dark under a veil that also dims the debris
    // you only remember; a light line runs along the edge between the two, so the edge of sight reads at a glance. Drawn, not a rule.
    const float SeenFloorAlpha = 0.05f, VeilAlpha = 0.5f, SightEdgeAlpha = 0.40f, VeilY = 650f;
    static readonly Color SeenFloor = new("8fa6d6"), SightEdge = new("c9d6f2");

    void FogFromView()
    {
        // no veil once hiding has ended: every ship is in sight of both sides until the end (m7-battle-tactical §17.2a)
        bool on = !_fogOff && _view.Phase != Phase.Ended && !_view.HidingEnded;
        long key = on ? 17 : 0;
        if (on) foreach (var u in _own) key = unchecked(key * 1_000_003 + (u.Anchor.X + 500) * 1009 + u.Anchor.Y + 500 + u.Id * 7919L);
        if (on) key = unchecked(key * 31 + _own.Count);
        if (key == _fogKey) return;
        _fogKey = key;
        var im = (ImmediateMesh)_fogMesh.Mesh;
        im.ClearSurfaces();
        if (!on) { _sight = null; return; }
        _sight = _b.SightTiles(_eyes).ToHashSet();
        // a soft edge: the veil thickens over the first tiles past what you see (1: 35%, 2: 65%, 3+: full)
        var near = new Dictionary<Tile, int>();
        var ring = _sight.ToList();
        for (int step = 1; step <= 2 && ring.Count > 0; step++)
        {
            var next = new List<Tile>();
            foreach (var t in ring)
                foreach (var n in TacticalLook.Neighbours(t))
                {
                    if (!_b.Field.In(n) || _sight.Contains(n) || near.ContainsKey(n)) continue;
                    near[n] = step; next.Add(n);
                }
            ring = next;
        }
        im.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        foreach (var t in _b.Field.Tiles)
        {
            var c = TacticalLook.World(t);
            if (_sight.Contains(t)) { TacticalLook.TileFill(im, c, new Color(SeenFloor, SeenFloorAlpha), 1.0f, -3f); continue; }
            // the veil: whole hexes, so they meet with no gap and nothing sticks out of the field
            float veil = VeilAlpha * (near.TryGetValue(t, out int step) ? (step == 1 ? 0.35f : 0.65f) : 1f);
            TacticalLook.TileFill(im, c, new Color(0, 0, 0, veil), 1f, VeilY);
        }
        im.SurfaceEnd();
        // the edge of sight: each seen tile's side that faces a tile you do not see (the rim has its own circle)
        var edge = new List<Vector3>();
        foreach (var t in _sight)
        {
            var c = TacticalLook.World(t);
            for (int d = 0; d < Dirs.Count; d++)
            {
                var n = t + Dirs.Vec(d);
                if (_sight.Contains(n) || !_b.Field.In(n)) continue;
                var (a, b) = TacticalLook.TileEdge(c, d, 1f, 4f);
                edge.Add(a); edge.Add(b);
            }
        }
        if (edge.Count == 0) return;
        im.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Lines);
        im.SurfaceSetColor(new Color(SightEdge, SightEdgeAlpha));
        foreach (var v in edge) im.SurfaceAddVertex(v);
        im.SurfaceEnd();
    }

    void StaticFill()
    {
        var im = (ImmediateMesh)_staticFill.Mesh;
        im.ClearSurfaces();
        var tiles = new List<(Tile t, Color c)>();
        if (_view.Phase == Phase.Deployment) foreach (var t in _b.View(_eyes).Zone) tiles.Add((t, new Color(TacticalLook.You, 0.10f)));
        foreach (var s in new[] { Side.Hand, Side.Collective })
        {
            int k = _view.ClosedRows[(int)s];
            if (k <= 0) continue;
            foreach (var t in _b.ClosingTiles(s, k)) tiles.Add((t, new Color(TacticalLook.Danger, 0.14f))); // the engine's rows (§17.2)
        }
        if (tiles.Count == 0) return;
        im.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        foreach (var (t, c) in tiles) TacticalLook.TileFill(im, TacticalLook.World(t), c, 1f, -2f);
        im.SurfaceEnd();
    }

    /// <summary>Wreck pieces stay inside their hex (feel pass, Admiral item 5): a piece reaching past 90% of the hex's flat-side radius is drawn
    /// toward the centre and smaller, so the pile never spills onto a clear tile.</summary>
    static void KeepInside(List<Vector3> v, int first, Vector3 c)
    {
        float limit = TacticalLook.T * 0.5f * 0.9f, far = 0;
        for (int i = first; i < v.Count; i++) far = Math.Max(far, new Vector2(v[i].X - c.X, v[i].Z - c.Z).Length());
        if (far <= limit) return;
        float f = limit / far;
        for (int i = first; i < v.Count; i++) v[i] = new Vector3(c.X + (v[i].X - c.X) * f, v[i].Y, c.Z + (v[i].Z - c.Z) * f);
    }

    /// <summary>Triangles of a box from its 8 corners (corner i: x by bit 0, y by bit 1, z by bit 2).</summary>
    static readonly int[] BoxIdx = { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };

    /// <summary>Old hull metal: dark greys of both sides' ships, some pieces rusted or scorched.</summary>
    static Color WreckTone(RandomNumberGenerator rng, float rust)
    {
        var metal = new Color("4b5058").Lerp(new Color("6d7078"), rng.Randf());
        if (rng.Randf() < rust) metal = metal.Lerp(new Color("6e4a36"), rng.RandfRange(0.4f, 0.8f));
        return metal.Darkened(rng.RandfRange(0f, 0.3f));
    }

    /// <summary>Known debris: a dark floor on each tile and a heap of wreckage, the same pieces every time for a tile (drawn, not a rule).</summary>
    static ArrayMesh DebrisMesh(IReadOnlyList<Tile> tiles)
    {
        var m = new ArrayMesh();
        if (tiles.Count == 0) return m;
        var v = new List<Vector3>(); var col = new List<Color>();
        var floorV = new List<Vector3>(); var floorC = new List<Color>();
        var rng = new RandomNumberGenerator();
        var ico = Icosahedron();
        foreach (var t in tiles)
        {
            rng.Seed = (ulong)(unchecked((t.X + 1000) * 73856093L) ^ ((t.Y + 1000) * 19349663L)) | 1;
            var c = TacticalLook.World(t);
            // the floor: a dark hex so the tile reads as blocked from far away
            var fc = new Color(TacticalLook.Debris.Darkened(0.55f), 0.85f);
            var fp = TacticalLook.TileCorners(c, 0.98f, -40);
            for (int i = 1; i < 5; i++) foreach (int k in new[] { 0, i, i + 1 }) { floorV.Add(fp[k]); floorC.Add(fc); }
            // wreckage, not a rock field: torn hull plates, broken girders and a hull section or two from old battles, with a few rocks
            // between them; hull greys and some rust, in the ships' own light (look pass, Admiral: "debris that reads as wreckage")
            int n = rng.RandiRange(12, 17);
            for (int r = 0; r < n; r++)
            {
                float ang = rng.Randf() * Mathf.Tau, dist = Mathf.Sqrt(rng.Randf()) * TacticalLook.T * 0.33f;
                var at = c + new Vector3(Mathf.Cos(ang) * dist, rng.RandfRange(-120, 160), Mathf.Sin(ang) * dist);
                var basis = new Basis(new Vector3(rng.Randf() - 0.5f, rng.Randf() * 0.4f + 0.1f, rng.Randf() - 0.5f).Normalized(), rng.Randf() * Mathf.Tau)
                    * new Basis(Vector3.Up, rng.Randf() * Mathf.Tau);
                float pick = rng.Randf();
                Vector3 scale; Color tone;
                if (r < 2) { scale = new Vector3(rng.RandfRange(120, 200), rng.RandfRange(70, 120), rng.RandfRange(380, 560)); tone = WreckTone(rng, 0.15f); } // a hull section
                else if (pick < 0.40f) { scale = new Vector3(rng.RandfRange(110, 260), rng.RandfRange(8, 18), rng.RandfRange(140, 320)); tone = WreckTone(rng, 0.3f); } // a torn plate
                else if (pick < 0.75f) { scale = new Vector3(rng.RandfRange(16, 28), rng.RandfRange(16, 28), rng.RandfRange(220, 480)); tone = WreckTone(rng, 0.5f); } // a girder
                else
                {
                    float size = rng.RandfRange(50, 140);
                    scale = new Vector3(rng.RandfRange(0.7f, 1.3f), rng.RandfRange(0.45f, 0.9f), rng.RandfRange(0.7f, 1.3f)) * size;
                    tone = TacticalLook.Debris.Lerp(new Color("7a7066"), rng.Randf()).Darkened(rng.RandfRange(0, 0.25f));
                    var jitter = new Vector3[ico.v.Length];
                    for (int i = 0; i < jitter.Length; i++) jitter[i] = ico.v[i] * rng.RandfRange(0.8f, 1.15f);
                    int first = v.Count;
                    foreach (int i in ico.idx) { v.Add(at + basis * (jitter[i] * scale)); col.Add(tone); }
                    KeepInside(v, first, c);
                    continue;
                }
                // a box with its corners pushed a little: bent, not machined
                var corner = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    corner[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f)
                        + new Vector3(rng.RandfRange(-0.08f, 0.08f), rng.RandfRange(-0.15f, 0.15f), rng.RandfRange(-0.06f, 0.06f));
                int first2 = v.Count;
                foreach (int i in BoxIdx) { v.Add(at + basis * (corner[i] * scale)); col.Add(tone); }
                KeepInside(v, first2, c);
            }
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = col.ToArray();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        m.SurfaceSetMaterial(0, ShipModels.HullMaterial); // the ships' own lighting, so rocks and hulls sit in one light
        var fa = new Godot.Collections.Array(); fa.Resize((int)Mesh.ArrayType.Max);
        fa[(int)Mesh.ArrayType.Vertex] = floorV.ToArray();
        fa[(int)Mesh.ArrayType.Color] = floorC.ToArray();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, fa);
        m.SurfaceSetMaterial(1, TacticalLook.Lines);
        return m;
    }

    static (Vector3[] v, int[] idx) Icosahedron()
    {
        float t = (1 + Mathf.Sqrt(5)) / 2;
        var v = new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
            new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
        for (int i = 0; i < v.Length; i++) v[i] = v[i].Normalized() * 0.5f;
        int[] idx = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        return (v, idx);
    }

    // ---------------------------------------------------------------- every frame: outlines, hover, paths, previews

    void DrawDynamic()
    {
        _occ.ClearSurfaces();
        _over.ClearSurfaces();
        _occ.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Lines);
        int occLines = 0;
        var shipTiles = new HashSet<Tile>(AllUnits.Where(u => !u.IsSquadron).SelectMany(u => u.Tiles));
        foreach (var u in AllUnits)
        {
            bool sel = _sel.Contains(u.Id);
            var c = SideColor(u.Side);
            if (u.IsSquadron)
            {
                // a squadron's tile: a smaller, fainter hex inside, so a tile shared with a ship still reads as the ship's
                if (shipTiles.Contains(u.Anchor) && !sel) continue;
                TacticalLook.TileOutline(_occ, TacticalLook.World(u.Anchor), new Color(c, sel ? 0.9f : 0.35f), 0.62f, 3f);
                occLines++;
                continue;
            }
            // at play zoom the ship ring is the unit's cue (TacticalScreen.Rings.cs): the hex outlines step back with it
            float keep = _draw.TryGetValue(u.Id, out var rd) ? 1f - RingWeight(rd) : 1f;
            if (keep <= 0.01f) continue;
            Color K(Color x) => new(x, x.A * keep);
            foreach (var t in u.Tiles)
            {
                // picked: a bright line (your colour toward white) and a second one inside (Admiral, after the orders film: the pick was weak)
                TacticalLook.TileOutline(_occ, TacticalLook.World(t), K(sel ? c.Lerp(Colors.White, 0.55f) : new Color(c, 0.5f)), 1f, 3f);
                if (sel) { TacticalLook.TileOutline(_occ, TacticalLook.World(t), K(c.Lerp(Colors.White, 0.3f)), 0.93f, 3f); TacticalLook.TileOutline(_occ, TacticalLook.World(t), K(new Color(c, 0.7f)), 0.86f, 3f); }
                // an enemy's hex carries a double line (Admiral, after the film strips: orange must win over a white hull)
                else if (!Blue(u.Side)) { TacticalLook.TileOutline(_occ, TacticalLook.World(t), K(new Color(c, 0.5f)), 0.96f, 3f); TacticalLook.TileOutline(_occ, TacticalLook.World(t), K(new Color(c, 0.35f)), 0.92f, 3f); }
                occLines++;
            }
        }
        foreach (var m in _view.Markers)
            foreach (var t in m.Tiles) { TacticalLook.TileOutline(_occ, TacticalLook.World(t), new Color(SideColor(m.Side), 0.22f), 0.94f, 3f); occLines++; }
        if (occLines == 0) { _occ.SurfaceSetColor(Colors.Transparent); _occ.SurfaceAddVertex(Vector3.Zero); _occ.SurfaceAddVertex(Vector3.Zero); }
        _occ.SurfaceEnd();

        _over.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Over);
        DashesPainted = 0;
        // the tile under the mouse at 30%
        if (_hover is Tile h && _b.Field.In(h)) TacticalLook.TileOutline(_over, TacticalLook.World(h), new Color(1, 1, 1, HoverAlpha), 1f, 5f);
        // paths and attack lines of your ships: 100% for the picked ones, 20% for the rest (Paul's design)
        foreach (var u in _own)
        {
            if (u.Path == null || !_draw.TryGetValue(u.Id, out var d)) continue;
            bool sel = _sel.Contains(u.Id);
            float a = sel ? 1f : 0.2f;
            var from = d.Shown with { Y = 6 };
            // a path the ship chose itself (self-defence, back to its post, an automatic attack) is DASHED in the own-decision tone (Admiral, 2026-12-13)
            bool auto = DecidedItself(u);
            _over.SurfaceSetColor(new Color(auto ? AutoTone : TacticalLook.You, a));
            foreach (var t in u.Path)
            {
                var to = TacticalLook.World(t) with { Y = 6 };
                if (auto) DashedSegment(from, to); else { _over.SurfaceAddVertex(from); _over.SurfaceAddVertex(to); }
                from = to;
            }
            // waypoints beyond the planned path (the engine plans one leg at a time): straight, fainter
            if (u.Order == OrderKind.Move && u.Waypoints != null)
            {
                int at = u.Path.Count == 0 ? 0 : u.Waypoints.ToList().IndexOf(u.Path[^1]) + 1;
                if (at <= 0 && u.Path.Count > 0) at = u.Waypoints.Count;
                _over.SurfaceSetColor(new Color(TacticalLook.You, a * 0.5f));
                for (int i = at; i < u.Waypoints.Count; i++)
                {
                    var to = TacticalLook.World(u.Waypoints[i]) with { Y = 6 };
                    _over.SurfaceAddVertex(from); _over.SurfaceAddVertex(to);
                    from = to;
                }
            }
            if (sel && u.Waypoints != null)
                foreach (var w in u.Waypoints) TacticalLook.TileOutline(_over, TacticalLook.World(w), new Color(TacticalLook.You, 0.9f), 0.3f, 6f);
            // a target line only for the picked ships: nine ships' lines at once were a web across the screen (Admiral)
            if (sel && u.Order is (OrderKind.Attack or OrderKind.Defend) && u.OrderTarget >= 0 && TargetPoint(u.OrderTarget) is Vector3 tp)
            {
                _over.SurfaceSetColor(u.Order == OrderKind.Defend ? new Color(TacticalLook.YouLight, 0.7f) : new Color(TacticalLook.Enemy, 0.9f));
                _over.SurfaceAddVertex(d.Shown with { Y = 8 }); _over.SurfaceAddVertex(tp with { Y = 8 });
            }
        }
        // the order being given: the ghost of each picked ship at its destination, with a bow chevron when a facing is dragged
        if (_drag is DragOrder g) DrawOrderGhosts(g);
        DrawArrivalFacings();
        DrawOrdered();
        _over.SurfaceSetColor(Colors.Transparent); _over.SurfaceAddVertex(Vector3.Zero); _over.SurfaceAddVertex(Vector3.Zero);
        _over.SurfaceEnd();
        DrawPreviewFill();
    }

    Vector3? TargetPoint(int id) =>
        _draw.TryGetValue(id, out var d) && d.Visible ? d.Shown : Marker(id) is MarkerView m ? TacticalLook.World(m.Anchor) : null;

    IReadOnlyList<(int Unit, Tile Tile)> _ghosts = Array.Empty<(int, Tile)>();
    (Tile, string, int) _ghostFor;

    /// <summary>Dash length and gap of an automatic path, in world units (a tile is TacticalLook.T across).</summary>
    const float DashOn = TacticalLook.T * 0.22f, DashOff = TacticalLook.T * 0.16f;
    /// <summary>Lines counted by the last paint as dashes (for the scripts: the dashed path must be on the screen, not only in the code).</summary>
    internal int DashesPainted;

    void DashedSegment(Vector3 from, Vector3 to)
    {
        float len = from.DistanceTo(to);
        if (len < 1f) return;
        var dir = (to - from) / len;
        for (float s = 0; s < len; s += DashOn + DashOff)
        {
            _over.SurfaceAddVertex(from + dir * s); _over.SurfaceAddVertex(from + dir * Mathf.Min(s + DashOn, len));
            DashesPainted++;
        }
    }

    void DrawOrderGhosts(DragOrder g)
    {
        var picked = PickedOwn().ToList();
        if (picked.Count == 0 || g.Attack >= 0) return;
        if (g.Defend >= 0 && TargetPoint(g.Defend) is Vector3 sp)
        {
            // defend: a line from each picked squadron to the ship, no ghosts (they fly with it)
            _over.SurfaceSetColor(new Color(TacticalLook.YouLight, 0.9f));
            foreach (var u in picked.Where(u => u.IsSquadron))
                if (_draw.TryGetValue(u.Id, out var dq)) { _over.SurfaceAddVertex(dq.Shown with { Y = 8 }); _over.SurfaceAddVertex(sp with { Y = 8 }); }
            return;
        }
        // where the engine will send each member (TacticalBattle.PreviewMove: the same placement the order uses, m7-battle-tactical §7.7), so
        // the ghost never lies about the group's shape or a member pushed off a blocked tile
        if (!_b.Field.In(g.Tile)) return;
        if (_view.KnownDebris.Contains(g.Tile)) { TacticalLook.TileOutline(_over, TacticalLook.World(g.Tile), new Color(TacticalLook.Danger, 0.9f), 0.86f, 8f); return; }
        var ids = picked.Select(u => u.Id).ToList();
        var key = (g.Tile, string.Join(",", ids), _b.Tick);
        if (key != _ghostFor) { _ghostFor = key; _ghosts = _b.PreviewMove(_eyes, ids, g.Tile); }
        foreach (var (id, dest) in _ghosts)
        {
            var c = TacticalLook.World(dest);
            bool ok = !_view.KnownDebris.Contains(dest);
            var col = ok ? new Color(TacticalLook.YouLight, 0.9f) : new Color(TacticalLook.Danger, 0.9f);
            TacticalLook.TileOutline(_over, c, col, 0.86f, 8f);
            // which ship goes where, before the button is let go (Admiral, after the orders film): a thin line from the ship to its ghost, a small
            // inner hex as the ghost itself, its name beside it (PaintGhostNames)
            TacticalLook.TileOutline(_over, c, new Color(col, 0.6f), 0.4f, 8f);
            if (_draw.TryGetValue(id, out var dm)) { _over.SurfaceSetColor(new Color(col, 0.45f)); _over.SurfaceAddVertex(dm.Shown with { Y = 8 }); _over.SurfaceAddVertex(c with { Y = 8 }); }
            if (g.Facing >= 0) TacticalLook.Chevron(_over, c, g.Facing, col, 0.34f, 8f);
        }
    }

    // The four firing sides (Admiral, step 2 review: "show why facing matters"). With one ship picked: the tiles each side of it reaches from where
    // it is (engine's PreviewReach), each side's fill as strong as its firepower against the ship's strongest side, and a label per side with its
    // damage a second and reach (2D overlay, PaintArcLabels). While you drag a single ship's arrival facing: the same from the tile you point at.
    ReachPreview _preview; (int id, Tile t, int f, int tick) _previewFor = (-1, default, -1, -1);
    /// <summary>What the arcs on screen show now: the ship, the tile and facing they are drawn from, and its firepower and reach per side.</summary>
    (int id, Tile at, int facing, IReadOnlyList<long> fire, IReadOnlyList<int> reach)? _arcs;

    /// <summary>One hue for all four firing sides, brightness by strength only, apart from the blue-grey sight floor (Admiral, #575 review).</summary>
    static readonly Color ArcHue = new("5fe0c8");
    /// <summary>The firing sides' outlines this frame (drawn with the other lines in DrawSpecials' line surface).</summary>
    readonly List<(Vector3 a, Vector3 b, Color c)> _arcLines = new();

    void DrawPreviewFill()
    {
        _fill.ClearSurfaces();
        _arcs = null;
        var picked = _own.Where(u => _sel.Contains(u.Id) && !u.IsSquadron).ToList();
        _arcLines.Clear();
        if (picked.Count != 1 || _ended || picked[0].FirepowerMilli == null) { _preview = null; _previewFor = (-1, default, -1, -1); return; }
        var u = picked[0];
        // the firing sides only when asked for (Admiral, after the orders film: a plain pick flooded the view): R held, the mouse on the ship,
        // or a facing being dragged
        if (!(_drag is { Facing: >= 0 } || _hoverUnit == u.Id || ReachKeyHeld)) { _preview = null; _previewFor = (-1, default, -1, -1); return; }
        Tile at = u.Anchor; int facing = u.TurnTo;
        if (_drag is DragOrder g)
        {
            if (g.Attack >= 0 || g.Facing < 0 || !_b.Field.In(g.Tile) || !Mine(u)) { _preview = null; _arcLines.Clear(); return; }
            at = g.Tile; facing = g.Facing;
        }
        // the cache is refreshed each tick: guns lost to hits shorten a side's reach
        var key = (u.Id, at, facing, _b.Tick);
        if (key != _previewFor) { _previewFor = key; _preview = _b.PreviewReach(u.Id, at, facing); }
        if (_preview == null) return;
        _arcs = (u.Id, at, facing, u.FirepowerMilli, u.Reach);
        long max = Math.Max(1, u.FirepowerMilli.Max());
        // Admiral (#589 review): a picked ship must not paint the field. Each firing side is an outline, brighter for a stronger side, over a
        // barely-there fill; the strong fill only while you drag a facing (the moment you are choosing a side)
        bool dragging = _drag is { Facing: >= 0 };
        _fill.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        for (int k = 0; k < 4; k++)
        {
            if (u.FirepowerMilli[k] <= 0) continue;
            float s = (float)u.FirepowerMilli[k] / max;
            var col = new Color(ArcHue, dragging ? 0.04f + 0.24f * s : 0.025f);
            foreach (var t in _preview.ArcTiles[k]) TacticalLook.TileFill(_fill, TacticalLook.World(t), col, 0.96f, 1f);
        }
        _fill.SurfaceSetColor(Colors.Transparent); _fill.SurfaceAddVertex(Vector3.Zero); _fill.SurfaceAddVertex(Vector3.Zero); _fill.SurfaceAddVertex(Vector3.Zero);
        _fill.SurfaceEnd();
        _arcLines.Clear();
        for (int k = 0; k < 4; k++)
        {
            if (u.FirepowerMilli[k] <= 0) continue;
            float s = (float)u.FirepowerMilli[k] / max;
            foreach (var seg in TacticalLook.RegionOutline(_preview.ArcTiles[k], 4f)) _arcLines.Add((seg.a, seg.b, new Color(ArcHue, 0.30f + 0.65f * s)));
        }
    }

    /// <summary>Direction of a firing side on the field for a facing (fore = facing, starboard = two steps clockwise).</summary>
    /// <summary>The middle of firing quarter k (fore, aft, port, starboard): true 90 degree quarters round the facing's bearing (§8).</summary>
    static Vector3 ArcDir(int facing, int k) => TacticalLook.Bearing(facing * 60f + k switch { 0 => 0f, 1 => 180f, 2 => -90f, _ => 90f });

    /// <summary>The label of each firing side: "port 36/s, 6 tiles", placed out along that side, or "port: no guns".</summary>
    void PaintArcLabels(CanvasItem ci, Font font)
    {
        if (_arcs is not var (id, at, facing, fire, reach)) return;
        long max = Math.Max(1, fire.Max());
        // HUD panels a label must never sit under: try spots out along the side, nearest the middle of its reach first
        var hud = new List<Rect2>();
        foreach (Control c in new Control[] { _unitPanel, _rosterPanel, _hoverPanel, _feedBox, _topBar, _keys })
            if (c != null && c.Visible) hud.Add(c.GetGlobalRect().Grow(6));
        var screen = GetViewportRect().Grow(-8);
        var placed = new List<Rect2>();
        // feel pass C (Admiral item 9: the labels read as debug text): each side is a small card in the windows' look, its name over a
        // strength bar (this side against the ship's strongest) and its reach in tiles; the damage per second stays in the unit panel
        var face = Ui.Operator ?? font;
        const int fs = 16;
        float lineH = face.GetHeight(fs);
        for (int k = 0; k < 4; k++)
        {
            string name = TacticalLook.ArcName((Arc)k);
            name = char.ToUpperInvariant(name[0]) + name[1..];
            bool none = fire[k] <= 0;
            float share = none ? 0 : (float)fire[k] / max;
            string right = none ? "no guns" : $"{reach[k]} tiles";
            float nameW = face.GetStringSize(name, HorizontalAlignment.Left, -1, fs).X;
            float rightW = face.GetStringSize(right, HorizontalAlignment.Left, -1, fs).X;
            const float barW = 56, pad = 7;
            var size = new Vector2(Math.Max(nameW, none ? 0 : barW) + 10 + rightW + pad * 2, lineH * (none ? 1 : 1) + (none ? 0 : 8) + 8);
            int r = Math.Max(2, reach?[k] ?? 0);
            Rect2? best = null;
            foreach (float f in new[] { 0.55f, 0.4f, 0.7f, 0.3f, 0.85f, 0.2f, 1.0f })
            {
                var p3 = TacticalLook.World(at) + ArcDir(facing, k) * Math.Max(1.2f, r * f) * TacticalLook.T + Vector3.Up * 60;
                if (_cam.IsPositionBehind(p3)) continue;
                var p = _cam.UnprojectPosition(p3);
                var box = new Rect2((p - size / 2).Round(), size);
                if (!screen.Encloses(box) || hud.Any(h => h.Intersects(box)) || placed.Any(q => q.Intersects(box))) continue;
                best = box; break;
            }
            if (best is not Rect2 b) continue; // nowhere clear on screen: the unit panel still lists all four sides
            placed.Add(b);
            var card = new StyleBoxFlat { BgColor = new Color(Look.Bg, 0.9f), BorderColor = none ? Look.Edge : new Color(ArcHue, 0.25f + 0.5f * share) };
            card.SetBorderWidthAll(1); card.SetCornerRadiusAll(4);
            ci.DrawStyleBox(card, b);
            var ink = none ? Look.Soft : Look.Text;
            float y = b.Position.Y + 4 + face.GetAscent(fs);
            ci.DrawString(face, new Vector2(b.Position.X + pad, y), name, HorizontalAlignment.Left, -1, fs, ink);
            ci.DrawString(face, new Vector2(b.End.X - pad - rightW, y), right, HorizontalAlignment.Left, -1, fs, Look.Soft.Lightened(0.35f));
            if (!none)
            {
                var track = new Rect2(b.Position.X + pad, b.Position.Y + 4 + lineH + 2, barW, 4);
                ci.DrawRect(track, Look.Edge);
                ci.DrawRect(new Rect2(track.Position, new Vector2(Mathf.Max(2, barW * share), 4)), new Color(ArcHue, 0.55f + 0.45f * share));
            }
        }
    }
}
