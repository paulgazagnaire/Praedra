using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The ships: one model per unit (the Ship Designer's hull, true size in metres, lower-detail versions far away), placed between its last two
// engine ticks; a side marker over each (blue you, orange the enemy, sized by class: the Admiral's "readable at every zoom"); shots spread over
// the second after each salvo (the engine fires once a beat, m7-battle-tactical §18.4); flashes and wrecks.
public partial class TacticalScreen
{
    sealed class Draw
    {
        public int Id; public string Cls; public Side Side; public TClass C; public Node3D Node;
        public Vector3 Prev, Cur, Shown; public float PrevF, CurF, ShownF;
        public bool Visible, Gone; public float Height, Length;
    }

    readonly Dictionary<int, Draw> _draw = new();
    Node3D _ships;

    void BuildUnits()
    {
        _ships = new Node3D { Name = "Ships" };
        _world.AddChild(_ships);
        BuildEffects();
    }

    void SyncUnits()
    {
        var seen = new HashSet<int>();
        foreach (var u in AllUnits.OrderBy(x => x.Id))
        {
            seen.Add(u.Id);
            NameNew(u);
            _lastSide[u.Id] = u.Side;
            if (!_draw.TryGetValue(u.Id, out var d))
            {
                var model = ShipModels.Get(u.ClassName);
                var size = model?.Size ?? ShipModels.StandInSize(u.ClassName);
                d = new Draw { Id = u.Id, Cls = u.ClassName, Side = u.Side, C = Class(u.ClassName), Node = ShipModels.Spawn(u.ClassName, far: true), Height = size.Y, Length = size.Z };
                _ships.AddChild(d.Node);
                _draw[u.Id] = d;
            }
            if (d.Gone) continue;
            var pos = u.StepFrom == u.StepTo ? TacticalLook.World(u.Anchor)
                : TacticalLook.World(u.StepFrom).Lerp(TacticalLook.World(u.StepTo), u.StepPermille / 1000f);
            // a multi-tile ship's model centre is its anchor tile (m7-battle-tactical §18.5); while stepping all its tiles slide together
            float f = u.TurnFrom == u.TurnTo ? u.Facing : TacticalLook.FacingBetween(u.TurnFrom, u.TurnTo, u.TurnPermille / 1000f);
            if (d.Visible) { while (f - d.CurF > 4) f -= 8; while (f - d.CurF < -4) f += 8; }
            d.Cur = pos; d.CurF = f;
            if (!d.Visible) { d.Prev = pos; d.PrevF = f; d.Shown = pos; d.ShownF = f; }
            d.Visible = true;
            d.Node.Visible = true;
        }
        foreach (var d in _draw.Values)
            if (!seen.Contains(d.Id) && d.Visible) { d.Visible = false; d.Node.Visible = false; }
    }

    void SnapshotPrev()
    {
        foreach (var d in _draw.Values) { d.Prev = d.Cur; d.PrevF = d.CurF; }
    }

    void PlaceUnits(float frac)
    {
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone) continue;
            d.Shown = d.Prev.Lerp(d.Cur, frac);
            d.ShownF = Mathf.Lerp(d.PrevF, d.CurF, frac);
            d.Node.Position = d.Shown;
            d.Node.Rotation = new Vector3(0, TacticalLook.Yaw(d.ShownF), 0);
        }
    }

    // ---------------------------------------------------------------- shots and flashes (decoration: the engine already decided every hit)

    sealed class Bolt { public Vector3 From, To; public float Delay, T, Life; public Color C; public float W; public bool Hit; public float HitSize; public WeaponKind Kind; }
    sealed class Flash { public Vector3 At; public float Delay, T, Life, Size; public Color C; }
    readonly List<Bolt> _bolts = new();
    readonly List<Flash> _flashes = new();
    MultiMeshInstance3D _boltMesh, _flashMesh;
    float[] _boltBuf, _flashBuf;
    /// <summary>Shots in flight, and the drawn pieces they make (a heavy or torpedo shot draws 2, an ion shot 3): the piece pool is sized
    /// for the worst case so the newest shots never vanish in a big fight.</summary>
    const int BoltPool = 6000, BoltPieces = BoltPool * 3, FlashPool = 2000;
    readonly RandomNumberGenerator _fx = new() { Seed = 11 }; // decoration only: never the engine's generator

    void BuildEffects()
    {
        _boltMesh = Instances(BoltMesh(), BoltPieces);   // mixed, not added: a bolt keeps its side's colour over another bolt or a hull
        _flashMesh = Instances(FlashMesh(true), FlashPool);
        _boltBuf = new float[BoltPieces * 16];
        _flashBuf = new float[FlashPool * 16];
    }

    MultiMeshInstance3D Instances(Mesh mesh, int n)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = n, VisibleInstanceCount = 0 };
        var mi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 100000 };
        _world.AddChild(mi);
        return mi;
    }

    static ArrayMesh BoltMesh()
    {
        float w = 1, l = 1; // unit bolt along -Z, scaled per shot
        var v = new[] { new Vector3(-w, 0, -l), new Vector3(w, 0, -l), new Vector3(w, 0, 0), new Vector3(-w, 0, 0),
                        new Vector3(0, -w, -l), new Vector3(0, w, -l), new Vector3(0, w, 0), new Vector3(0, -w, 0) };
        return Simple(v, new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }, false);
    }

    static ArrayMesh FlashMesh(bool add)
    {
        // an eight-pointed burst in the camera plane
        var v = new List<Vector3> { Vector3.Zero };
        for (int i = 0; i < 16; i++) { float a = i * Mathf.Tau / 16, r = i % 2 == 0 ? 1f : 0.45f; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0)); }
        var idx = new List<int>();
        for (int i = 1; i <= 16; i++) { idx.Add(0); idx.Add(i); idx.Add(i % 16 + 1); }
        return Simple(v.ToArray(), idx.ToArray(), add);
    }

    static ArrayMesh Simple(Vector3[] v, int[] idx, bool add)
    {
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        };
        m.SurfaceSetMaterial(0, mat);
        return m;
    }

    Vector3 Jitter(float r) => new(_fx.RandfRange(-r, r), _fx.RandfRange(-r * 0.3f, r * 0.3f), _fx.RandfRange(-r, r));

    void OnSalvo(Salvo s)
    {
        if (!_draw.TryGetValue(s.Target, out var tgt) || !tgt.Visible) return;
        Side shooterSide = tgt.Side == Side.Hand ? Side.Collective : Side.Hand;
        var light = Blue(shooterSide) ? TacticalLook.YouLight : TacticalLook.EnemyLight;
        var deep = SideColor(shooterSide);
        Vector3 origin; float spreadFrom;
        if (s.Shooter >= 0 && _draw.TryGetValue(s.Shooter, out var sh) && sh.Visible) { origin = sh.Shown; spreadFrom = sh.Length * 0.35f; }
        else
        {
            // a shooter you cannot see: the shots come out of the dark toward the target
            float a = _fx.Randf() * Mathf.Tau;
            origin = tgt.Shown + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5000; spreadFrom = 400;
        }
        int n = Math.Min(s.Guns, 10);
        int hits = s.Guns <= 0 ? 0 : (int)Math.Round((double)s.Hits * n / s.Guns);
        if (s.Hits > 0 && hits == 0) hits = 1;
        var (w, speed, colour) = s.Weapon switch
        {
            // the shooter's side colour first (who fires at whom must read at a glance); the weapon by its weight
            // shape tells the weapon (EffectsProcess): laser a long thin beam, heavy cannon a fat short slug with a glow, ion a chain of
            // violet-tinged dashes, torpedo a bright slow head with a smoky trail
            WeaponKind.HeavyCannon => (18f, 5000f, light),
            WeaponKind.IonCannon => (9f, 6000f, deep.Lerp(new Color("c9b8ff"), 0.45f)),
            WeaponKind.Torpedo => (14f, 2600f, light.Lerp(Colors.White, 0.35f)),
            _ => (5f, 8000f, deep),
        };
        for (int i = 0; i < n; i++)
        {
            bool hit = i < hits;
            var from = origin + Jitter(spreadFrom);
            var aim = tgt.Shown + Jitter(tgt.Length * 0.3f);
            var dir = (aim - from).Normalized();
            var to = hit ? aim : aim + dir * _fx.RandfRange(1500, 3000) + new Vector3(-dir.Z, 0, dir.X) * _fx.RandfRange(-500, 500);
            float life = Math.Max(0.15f, (to - from).Length() / speed);
            _bolts.Add(new Bolt { From = from, To = to, Delay = _fx.Randf() * 0.95f, Life = life, C = colour, W = w, Hit = hit, HitSize = s.Weapon switch { WeaponKind.HeavyCannon => 170, WeaponKind.Torpedo => 220, _ => 90 }, Kind = s.Weapon });
        }
        if (_bolts.Count > BoltPool) _bolts.RemoveRange(0, _bolts.Count - BoltPool);
    }

    void OnDamage(Damage d) { }

    void OnDestroyed(int id)
    {
        if (!_draw.TryGetValue(id, out var d)) return;
        float L = Math.Max(150, d.Length);
        for (int i = 0; i < 14; i++)
            _flashes.Add(new Flash { At = d.Shown + Jitter(L * 0.4f), Delay = i * 0.08f + _fx.Randf() * 0.1f, Life = 0.9f, Size = L * _fx.RandfRange(0.25f, 0.6f), C = new Color("ffd9a0") });
        _flashes.Add(new Flash { At = d.Shown, Delay = 0.05f, Life = 1.6f, Size = L * 1.1f, C = new Color("fff2dc") });
        d.Gone = true;
        d.Node.Visible = false;
        d.Visible = false;
    }

    void OnLeft(int id)
    {
        if (!_draw.TryGetValue(id, out var d)) return;
        _flashes.Add(new Flash { At = d.Shown, Life = 0.7f, Size = Math.Max(300, d.Length) * 0.8f, C = new Color("e8f2ff") });
        d.Gone = true; d.Node.Visible = false; d.Visible = false;
    }

    void EffectsProcess(float dt)
    {
        int nb = 0;
        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i];
            if (b.Delay > 0) { b.Delay -= dt; continue; }
            b.T += dt;
            if (b.T >= b.Life)
            {
                if (b.Hit) _flashes.Add(new Flash { At = b.To, Life = 0.25f, Size = b.HitSize, C = b.C.Lerp(Colors.White, 0.5f) });
                _bolts.RemoveAt(i);
            }
        }
        // the bolts: a streak 300 m long (heavy) behind the head
        foreach (var b in _bolts)
        {
            if (b.Delay > 0 || nb >= BoltPieces) continue;
            var dir = b.To - b.From;
            float len = dir.Length();
            if (len < 1) continue;
            var head = b.From + dir * (b.T / b.Life);
            var f = dir / len;
            float flown = len * b.T / b.Life;
            var look = Basis.LookingAt(f, Mathf.Abs(f.Y) > 0.99f ? Vector3.Right : Vector3.Up);
            void Seg(Vector3 end, float w, float l, Color c)
            {
                if (nb >= BoltPieces || l < 1) return;
                Put(_boltBuf, nb++, new Transform3D(look * Basis.FromScale(new Vector3(w, w, l)), end - f * l), c);
            }
            switch (b.Kind)
            {
                case WeaponKind.HeavyCannon:
                    Seg(head, b.W * 1.6f, Math.Min(flown, 280), new Color(b.C, 0.14f)); // glow
                    Seg(head, b.W, Math.Min(flown, 190), b.C);
                    break;
                case WeaponKind.IonCannon:
                    for (int k = 0; k < 3; k++) Seg(head - f * (k * 230), b.W, Math.Min(Math.Max(0, flown - k * 230), 120), new Color(b.C, 1f - k * 0.25f));
                    break;
                case WeaponKind.Torpedo:
                    Seg(head, b.W * 0.3f, Math.Min(flown, 1600), new Color(b.C, 0.28f)); // trail
                    Seg(head, b.W, Math.Min(flown, 70), b.C);
                    break;
                default:
                    Seg(head, b.W, Math.Min(flown, 900), b.C);
                    break;
            }
        }
        Push(_boltMesh, _boltBuf, nb);

        int nf = 0;
        var camBasis = _cam.GlobalTransform.Basis;
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            var f = _flashes[i];
            if (f.Delay > 0) { f.Delay -= dt; continue; }
            f.T += dt;
            if (f.T >= f.Life) _flashes.RemoveAt(i);
        }
        foreach (var f in _flashes)
        {
            if (f.Delay > 0 || nf >= FlashPool) continue;
            float k = f.T / f.Life;
            float s = f.Size * (0.5f + k);
            var c = new Color(f.C, 1 - k);
            Put(_flashBuf, nf++, new Transform3D(camBasis.Scaled(new Vector3(s, s, s)), f.At), c);
        }
        Push(_flashMesh, _flashBuf, nf);
    }

    static void Put(float[] buf, int i, Transform3D t, Color c)
    {
        int o = i * 16;
        buf[o] = t.Basis.X.X; buf[o + 1] = t.Basis.Y.X; buf[o + 2] = t.Basis.Z.X; buf[o + 3] = t.Origin.X;
        buf[o + 4] = t.Basis.X.Y; buf[o + 5] = t.Basis.Y.Y; buf[o + 6] = t.Basis.Z.Y; buf[o + 7] = t.Origin.Y;
        buf[o + 8] = t.Basis.X.Z; buf[o + 9] = t.Basis.Y.Z; buf[o + 10] = t.Basis.Z.Z; buf[o + 11] = t.Origin.Z;
        buf[o + 12] = c.R; buf[o + 13] = c.G; buf[o + 14] = c.B; buf[o + 15] = c.A;
    }

    static void Push(MultiMeshInstance3D mi, float[] buf, int n)
    {
        mi.Multimesh.Buffer = buf;
        mi.Multimesh.VisibleInstanceCount = n;
    }

    // ---------------------------------------------------------------- side markers and labels (2D, over the picture)

    /// <summary>Where a unit's marker sits on screen: over its hull, or null when behind the camera.</summary>
    Vector2? MarkerAt(Draw d)
    {
        var p = d.Shown + Vector3.Up * (d.Height * 0.5f + 60);
        if (_cam.IsPositionBehind(p)) return null;
        return _cam.UnprojectPosition(p);
    }

    void PaintMarkers(CanvasItem ci)
    {
        var font = Ui.WinFace ?? ThemeDB.FallbackFont;
        bool names = Input.IsKeyPressed(Key.Alt);
        var edge = new Color(0, 0, 0, 0.85f);
        PaintArcLabels(ci, font);
        // last-seen markers: a hollow diamond where the enemy was, with how long ago
        foreach (var m in _view.Markers)
        {
            var p3 = TacticalLook.World(m.Anchor) + Vector3.Up * 120;
            if (_cam.IsPositionBehind(p3)) continue;
            var p = _cam.UnprojectPosition(p3);
            float r = TacticalLook.MarkerSize(Class(m.ClassName)?.Size ?? SizeClass.Medium);
            var col = new Color(SideColor(m.Side), 0.7f);
            Diamond(ci, p, r + 1, edge, false, 3);
            Diamond(ci, p, r, col, false, 1.5f);
            if (names || _hover == m.Anchor)
                Text(ci, font, p + new Vector2(r + 6, 5), $"{m.ClassName}, seen {TacticalLook.Clock(_view.Tick - m.LastSeenTick)} ago", col);
        }
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone || MarkerAt(d) is not Vector2 p) continue;
            var u = Unit(d.Id);
            if (u == null) continue;
            float r = TacticalLook.MarkerSize(d.C?.Size ?? SizeClass.Medium);
            var col = SideColor(d.Side);
            bool sel = _sel.Contains(d.Id) || _inspect == d.Id;
            bool hov = _hoverUnit == d.Id;
            // the facing tick: which way the bow points, readable at the whole-field zoom
            var tip3 = d.Shown + TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF) & 7).Normalized() * Math.Max(500, d.Length * 0.6f) + Vector3.Up * (d.Height * 0.5f + 60);
            if (!_cam.IsPositionBehind(tip3))
            {
                var dir = (_cam.UnprojectPosition(tip3) - p).Normalized();
                ci.DrawLine(p + dir * r, p + dir * (r + 7), edge, 4);
                ci.DrawLine(p + dir * r, p + dir * (r + 6), col, 2);
            }
            Diamond(ci, p, r + 1.5f, edge, true);
            Diamond(ci, p, r, col, true);
            if (d.C?.Size == SizeClass.Huge) Diamond(ci, p, r * 0.5f, edge, true); // the huge ships: a hollow centre
            if (u.IsFlagship) ci.DrawRect(new Rect2(p.X - r * 0.6f, p.Y - r - 6, r * 1.2f, 3), Ui.Gold);
            if (sel)
            {
                float b = r + 6, k = 5;
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                {
                    var c = p + new Vector2(sx * b, sy * b);
                    ci.DrawLine(c, c - new Vector2(sx * k, 0), Colors.White, 2);
                    ci.DrawLine(c, c - new Vector2(0, sy * k), Colors.White, 2);
                }
            }
            bool hurt = u.Hull < u.HullMax || u.Shield < u.ShieldMax;
            if (sel || hov || hurt)
            {
                float w = 30, x0 = p.X - w / 2, y0 = p.Y + r + 5;
                float hs = u.HullMax <= 0 ? 0 : (float)u.Hull / u.HullMax;
                float ss = u.ShieldMax <= 0 ? 0 : (float)u.Shield / u.ShieldMax;
                ci.DrawRect(new Rect2(x0 - 1, y0 - 1, w + 2, 8), edge);
                ci.DrawRect(new Rect2(x0, y0, w * ss, 2), new Color("9fd8ff"));
                ci.DrawRect(new Rect2(x0, y0 + 3, w * hs, 3), hs > 0.6f ? Ui.Good : hs > 0.3f ? Ui.Warn : Ui.Danger);
            }
            if (names || hov || (sel && _dist < 9000))
                Text(ci, font, p + new Vector2(r + 8, 5), NameOf(d.Id) + (u.IsFlagship ? " (flagship)" : ""), col.Lerp(Colors.White, 0.35f));
        }
        // waypoint numbers of the picked ships
        foreach (var u in PickedOwn())
            if (u.Waypoints != null && u.Waypoints.Count > 1)
                for (int i = 0; i < u.Waypoints.Count; i++)
                {
                    var p3 = TacticalLook.World(u.Waypoints[i]) + Vector3.Up * 10;
                    if (!_cam.IsPositionBehind(p3)) Text(ci, font, _cam.UnprojectPosition(p3) + new Vector2(-4, 5), (i + 1).ToString(), TacticalLook.YouLight);
                }
        // the box being dragged
        if (_box is Rect2 box) { ci.DrawRect(box, new Color(TacticalLook.You, 0.08f)); ci.DrawRect(box, new Color(TacticalLook.You, 0.8f), false, 1); }
    }

    static void Diamond(CanvasItem ci, Vector2 p, float r, Color c, bool filled, float width = 1)
    {
        var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) };
        if (filled) ci.DrawColoredPolygon(pts, c);
        else ci.DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, c, width);
    }

    static void Text(CanvasItem ci, Font font, Vector2 at, string s, Color c)
    {
        ci.DrawStringOutline(font, at, s, HorizontalAlignment.Left, -1, 16, 4, new Color(0, 0, 0, 0.9f));
        ci.DrawString(font, at, s, HorizontalAlignment.Left, -1, 16, c);
    }
}

/// <summary>The 2D layer over the battle picture: side markers, names, bars, the selection box. Paints whatever the screen gives it.</summary>
public partial class TacticalOverlay : Control
{
    public Action<CanvasItem> Paint;
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() => Paint?.Invoke(this);
}
