using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The field: the octagon grid at 5% (design brief, Battlefield), the field's rim, the debris you know, your deployment zone, the rows the closing
// field has taken, and every frame the marks over it: occupied tiles outlined in their side's colour, the tile under the mouse at 30%, paths
// (100% for the picked ships, 20% for the rest), waypoints, the arrival-facing preview and the reach preview.
public partial class TacticalScreen
{
    MeshInstance3D _grid, _rocks, _staticFill;
    ImmediateMesh _occ, _over, _fill;
    int _rocksFor = -1, _fillKey = int.MinValue;
    bool _handNorth;

    const float GridAlpha = 0.05f, HoverAlpha = 0.30f;

    void BuildField()
    {
        _handNorth = _b.View(Side.Hand).North;
        _grid = new MeshInstance3D { Name = "Grid", Mesh = GridMesh(_b.Field), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _world.AddChild(_grid);
        _rocks = new MeshInstance3D { Name = "Debris" };
        _world.AddChild(_rocks);
        _staticFill = new MeshInstance3D { Name = "Zones", Mesh = new ImmediateMesh() };
        _world.AddChild(_staticFill);
        _occ = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Outlines", Mesh = _occ });
        _fill = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Preview", Mesh = _fill });
        _over = new ImmediateMesh();
        _world.AddChild(new MeshInstance3D { Name = "Marks", Mesh = _over });
    }

    static ArrayMesh GridMesh(Field f)
    {
        var pts = new List<Vector3>();
        var cols = new List<Color>();
        var c = new Color(1, 1, 1, GridAlpha);
        foreach (var t in f.Tiles)
        {
            var centre = TacticalLook.World(t);
            for (int i = 0; i < 8; i++)
            {
                float a0 = Mathf.Pi / 8 + i * Mathf.Pi / 4, a1 = a0 + Mathf.Pi / 4;
                pts.Add(centre + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * TacticalLook.OctR);
                pts.Add(centre + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * TacticalLook.OctR);
                cols.Add(c); cols.Add(c);
            }
        }
        // the field's rim: a circle half a tile outside the outer tiles, a little stronger than the grid
        float r = (f.Radius + 0.5f) * TacticalLook.T;
        var rim = new Color(1, 1, 1, 0.14f);
        for (int i = 0; i < 128; i++)
        {
            float a0 = i * Mathf.Tau / 128, a1 = (i + 1) * Mathf.Tau / 128;
            pts.Add(new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r)); pts.Add(new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
            cols.Add(rim); cols.Add(rim);
        }
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = pts.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = cols.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
        m.SurfaceSetMaterial(0, TacticalLook.Lines);
        return m;
    }

    /// <summary>After each view: rebuild the debris when you learned of more, and the zone and closed-row fills when they changed.</summary>
    void FieldFromView()
    {
        if (_view.KnownDebris.Count != _rocksFor) { _rocksFor = _view.KnownDebris.Count; _rocks.Mesh = DebrisMesh(_view.KnownDebris); }
        int key = (_view.Phase == Phase.Deployment ? 1 : 0) + 2 * _view.ClosedRows[0] + 200 * _view.ClosedRows[1];
        if (key != _fillKey) { _fillKey = key; StaticFill(); }
    }

    void StaticFill()
    {
        var im = (ImmediateMesh)_staticFill.Mesh;
        im.ClearSurfaces();
        var tiles = new List<(Tile t, Color c)>();
        if (_view.Phase == Phase.Deployment) foreach (var t in _b.View(_eyes).Zone) tiles.Add((t, new Color(TacticalLook.You, 0.10f)));
        int R = _view.D / 2;
        foreach (var s in new[] { Side.Hand, Side.Collective })
        {
            int k = _view.ClosedRows[(int)s];
            if (k <= 0) continue;
            bool north = s == Side.Hand ? _handNorth : !_handNorth;
            foreach (var t in _b.Field.Tiles)
                if (north ? t.Y <= -R + k - 1 : t.Y >= R - k + 1) tiles.Add((t, new Color(TacticalLook.Danger, 0.14f)));
        }
        if (tiles.Count == 0) return;
        im.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        foreach (var (t, c) in tiles) TacticalLook.OctagonFill(im, TacticalLook.World(t), c, 1f, -2f);
        im.SurfaceEnd();
    }

    /// <summary>Known debris: a dark floor on each tile and a heap of rocks, the same rocks every time for a tile (drawn, not a rule).</summary>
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
            // the floor: a dark octagon so the tile reads as blocked from far away
            var fc = new Color(TacticalLook.Debris.Darkened(0.55f), 0.85f);
            for (int i = 1; i < 7; i++)
            {
                foreach (int k in new[] { 0, i, i + 1 })
                {
                    float a = Mathf.Pi / 8 + k * Mathf.Pi / 4;
                    floorV.Add(c + new Vector3(Mathf.Cos(a) * TacticalLook.OctR * 0.98f, -40, Mathf.Sin(a) * TacticalLook.OctR * 0.98f));
                    floorC.Add(fc);
                }
            }
            int n = rng.RandiRange(6, 10);
            for (int r = 0; r < n; r++)
            {
                float ang = rng.Randf() * Mathf.Tau, dist = Mathf.Sqrt(rng.Randf()) * TacticalLook.T * 0.36f;
                var at = c + new Vector3(Mathf.Cos(ang) * dist, rng.RandfRange(-120, 160), Mathf.Sin(ang) * dist);
                float size = r == 0 ? rng.RandfRange(220, 320) : rng.RandfRange(60, 200);
                var scale = new Vector3(rng.RandfRange(0.7f, 1.3f), rng.RandfRange(0.45f, 0.9f), rng.RandfRange(0.7f, 1.3f)) * size;
                var basis = new Basis(new Vector3(rng.Randf(), rng.Randf(), rng.Randf()).Normalized(), rng.Randf() * Mathf.Tau);
                var tone = TacticalLook.Debris.Lerp(new Color("7a7066"), rng.Randf()).Darkened(rng.RandfRange(0, 0.25f));
                var jitter = new Vector3[ico.v.Length];
                for (int i = 0; i < jitter.Length; i++) jitter[i] = ico.v[i] * rng.RandfRange(0.8f, 1.15f);
                foreach (int i in ico.idx) { v.Add(at + basis * (jitter[i] * scale)); col.Add(tone); }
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
        foreach (var u in AllUnits)
        {
            bool sel = _sel.Contains(u.Id);
            var c = SideColor(u.Side);
            foreach (var t in u.Tiles)
            {
                TacticalLook.Octagon(_occ, TacticalLook.World(t), new Color(c, sel ? 0.95f : 0.5f), 1f, 3f);
                if (sel) TacticalLook.Octagon(_occ, TacticalLook.World(t), new Color(c, 0.6f), 0.9f, 3f);
                occLines++;
            }
        }
        foreach (var m in _view.Markers)
            foreach (var t in m.Tiles) { TacticalLook.Octagon(_occ, TacticalLook.World(t), new Color(SideColor(m.Side), 0.22f), 0.94f, 3f); occLines++; }
        if (occLines == 0) { _occ.SurfaceSetColor(Colors.Transparent); _occ.SurfaceAddVertex(Vector3.Zero); _occ.SurfaceAddVertex(Vector3.Zero); }
        _occ.SurfaceEnd();

        _over.SurfaceBegin(Mesh.PrimitiveType.Lines, TacticalLook.Over);
        // the tile under the mouse at 30%
        if (_hover is Tile h && _b.Field.In(h)) TacticalLook.Octagon(_over, TacticalLook.World(h), new Color(1, 1, 1, HoverAlpha), 1f, 5f);
        // paths and attack lines of your ships: 100% for the picked ones, 20% for the rest (Paul's design)
        foreach (var u in _view.Own)
        {
            if (u.Path == null || !_draw.TryGetValue(u.Id, out var d)) continue;
            bool sel = _sel.Contains(u.Id);
            float a = sel ? 1f : 0.2f;
            var from = d.Shown with { Y = 6 };
            _over.SurfaceSetColor(new Color(TacticalLook.You, a));
            foreach (var t in u.Path)
            {
                var to = TacticalLook.World(t) with { Y = 6 };
                _over.SurfaceAddVertex(from); _over.SurfaceAddVertex(to);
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
                foreach (var w in u.Waypoints) TacticalLook.Octagon(_over, TacticalLook.World(w), new Color(TacticalLook.You, 0.9f), 0.3f, 6f);
            if (u.Order == OrderKind.Attack && u.OrderTarget >= 0 && TargetPoint(u.OrderTarget) is Vector3 tp)
            {
                _over.SurfaceSetColor(new Color(TacticalLook.Enemy, sel ? 0.9f : 0.2f));
                _over.SurfaceAddVertex(d.Shown with { Y = 8 }); _over.SurfaceAddVertex(tp with { Y = 8 });
            }
        }
        // the order being given: the ghost of each picked ship at its destination, with a bow chevron when a facing is dragged
        if (_drag is DragOrder g) DrawOrderGhosts(g);
        _over.SurfaceSetColor(Colors.Transparent); _over.SurfaceAddVertex(Vector3.Zero); _over.SurfaceAddVertex(Vector3.Zero);
        _over.SurfaceEnd();
        DrawPreviewFill();
    }

    Vector3? TargetPoint(int id) =>
        _draw.TryGetValue(id, out var d) && d.Visible ? d.Shown : Marker(id) is MarkerView m ? TacticalLook.World(m.Anchor) : null;

    void DrawOrderGhosts(DragOrder g)
    {
        var picked = PickedOwn().ToList();
        if (picked.Count == 0 || g.Attack >= 0) return;
        // the members keep their shape around the destination, as the engine moves a group (m7-battle-tactical §7.7: offsets from the anchor
        // member); this ghost is only a picture of the order, the engine places them
        var anchor = picked.OrderBy(u => u.Id).First();
        if (picked.Count > 1)
        {
            float mx = (float)picked.Average(u => u.Anchor.X), my = (float)picked.Average(u => u.Anchor.Y);
            anchor = picked.OrderBy(u => (u.Anchor.X - mx) * (u.Anchor.X - mx) + (u.Anchor.Y - my) * (u.Anchor.Y - my)).ThenBy(u => u.Id).First();
        }
        foreach (var u in picked)
        {
            var dest = new Tile(g.Tile.X + u.Anchor.X - anchor.Anchor.X, g.Tile.Y + u.Anchor.Y - anchor.Anchor.Y);
            var c = TacticalLook.World(dest);
            bool ok = _b.Field.In(dest) && !_view.KnownDebris.Contains(dest);
            var col = ok ? new Color(TacticalLook.YouLight, 0.9f) : new Color(TacticalLook.Danger, 0.9f);
            TacticalLook.Octagon(_over, c, col, 0.86f, 8f);
            if (g.Facing >= 0) TacticalLook.Chevron(_over, c, g.Facing, col, 0.34f, 8f);
        }
    }

    // the reach preview: while you drag a single ship's arrival facing, the tiles each side of it would reach from there (engine's PreviewReach)
    ReachPreview _preview; (int id, Tile t, int f) _previewFor = (-1, default, -1);

    void DrawPreviewFill()
    {
        _fill.ClearSurfaces();
        var picked = PickedOwn().ToList();
        if (_drag is not DragOrder g || g.Facing < 0 || g.Attack >= 0 || picked.Count != 1 || !_b.Field.In(g.Tile)) { _preview = null; return; }
        var u = picked[0];
        var key = (u.Id, g.Tile, g.Facing);
        if (key != _previewFor) { _previewFor = key; _preview = _b.PreviewReach(u.Id, g.Tile, g.Facing); }
        if (_preview == null) return;
        // fore light, the broadsides blue, aft grey: where each side's guns reach
        Color[] arcCol = { new(0.92f, 0.92f, 0.92f, 0.10f), new(0.55f, 0.55f, 0.55f, 0.08f), new(TacticalLook.You, 0.12f), new(TacticalLook.You, 0.12f) };
        _fill.SurfaceBegin(Mesh.PrimitiveType.Triangles, TacticalLook.Lines);
        for (int k = 0; k < 4; k++) foreach (var t in _preview.ArcTiles[k]) TacticalLook.OctagonFill(_fill, TacticalLook.World(t), arcCol[k], 0.96f, 1f);
        _fill.SurfaceSetColor(Colors.Transparent); _fill.SurfaceAddVertex(Vector3.Zero); _fill.SurfaceAddVertex(Vector3.Zero); _fill.SurfaceAddVertex(Vector3.Zero);
        _fill.SurfaceEnd();
    }
}
