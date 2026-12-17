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
        public bool Visible, Gone; public float Height, Length, Beam;
        // a squadron: its craft (shown as many as still fly), its place among the squadrons sharing its tile, and whether a ship is there too
        public bool Squad; public MeshInstance3D[] Craft; public int Slot, SlotN; public bool WithShip;
        // a Hold beam pull moves the anchor one tile in one tick: the screen slides it from where it was shown (SlideAt -1 = no slide)
        public Vector3 SlideFrom; public double SlideAt = -1;
        // feel pass C: the drawn place follows the engine's place with a short ease (starts and stops are not instant), and the drawn speed
        // lights the drives (Drive 0 idle .. 1 full speed)
        public bool Eased; public Vector3 Vel; public float Drive;
        // a squadron's craft at the last view, and the last drop of it (the count flashes "-3" on its marker)
        public int CraftNow = -1, CraftDrop; public double CraftDropAt = -99;
    }

    /// <summary>Craft drawn per squadron (weapons.csv: a squadron's batteries have 12 guns, one a craft).</summary>
    const int CraftShown = 12;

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
        var slots = SquadSlots();
        foreach (var u in AllUnits.OrderBy(x => x.Id))
        {
            seen.Add(u.Id);
            NameNew(u);
            _lastSide[u.Id] = u.Side;
            if (!_draw.TryGetValue(u.Id, out var d))
            {
                d = u.IsSquadron ? NewSquadron(u) : NewShip(u);
                _ships.AddChild(d.Node);
                _draw[u.Id] = d;
            }
            if (d.Gone) continue;
            var pos = u.StepFrom == u.StepTo ? TacticalLook.World(u.Anchor)
                : TacticalLook.World(u.StepFrom).Lerp(TacticalLook.World(u.StepTo), u.StepPermille / 1000f);
            if (d.Squad)
            {
                (d.Slot, d.SlotN, d.WithShip) = slots.GetValueOrDefault(u.Id, (0, 1, false));
                pos += SquadOffset(d);
                int craft = CraftOf(u);
                if (d.CraftNow >= 0 && craft < d.CraftNow)
                {
                    double now = Time.GetTicksMsec() / 1000.0;
                    d.CraftDrop = (now - d.CraftDropAt < 1.5 ? d.CraftDrop : 0) + d.CraftNow - craft;
                    d.CraftDropAt = now;
                }
                d.CraftNow = craft;
                for (int i = 0; i < d.Craft.Length; i++) d.Craft[i].Visible = CraftClose && i < craft;
            }
            // a multi-tile ship's model centre is its anchor tile (m7-battle-tactical §18.5); while stepping all its tiles slide together
            float f = u.TurnFrom == u.TurnTo ? u.Facing : TacticalLook.FacingBetween(u.TurnFrom, u.TurnTo, u.TurnPermille / 1000f);
            if (d.Visible) { while (f - d.CurF > 3) f -= 6; while (f - d.CurF < -3) f += 6; } // the short way round the six facings
            if (d.Visible && u.HeldBy != -1 && u.StepFrom == u.StepTo && (pos - d.Cur).LengthSquared() > 300f * 300f)
            { d.SlideFrom = d.Shown; d.SlideAt = Time.GetTicksMsec() / 1000.0; } // rule: m7-battle-tactical §15.2 (pulled one tile)
            d.Cur = pos; d.CurF = f;
            if (!d.Visible) { d.Prev = pos; d.PrevF = f; d.Shown = pos; d.ShownF = f; d.Eased = false; }
            d.Visible = true;
            d.Node.Visible = true;
        }
        foreach (var d in _draw.Values)
            if (!seen.Contains(d.Id) && d.Visible) { d.Visible = false; d.Node.Visible = false; }
    }

    Draw NewShip(UnitView u)
    {
        var model = ShipModels.Get(u.ClassName);
        var size = model?.Size ?? ShipModels.StandInSize(u.ClassName);
        var node = ShipModels.Spawn(u.ClassName, far: true);
        TintSide(node, u.Side);
        return new Draw { Id = u.Id, Cls = u.ClassName, Side = u.Side, C = Class(u.ClassName), Node = node, Height = size.Y, Length = size.Z, Beam = size.X };
    }

    /// <summary>A squadron: twelve craft in three loose fours, drawn FighterScale times true size (Admiral: 6x, a 10 m craft reads as a speck
    /// at battle zoom; the marker carries it), 110 m apart whatever the scale so the squadron keeps its true spread inside its tile.</summary>
    Draw NewSquadron(UnitView u)
    {
        var root = new Node3D { Name = u.ClassName.Replace(' ', '_') + "_squadron" };
        var m = ShipModels.Get(u.ClassName);
        Mesh mesh = m == null ? new BoxMesh { Size = new Vector3(6, 2, 10) } : m.Far.Length > 0 ? m.Far[0] : m.Mesh;
        var craft = new MeshInstance3D[CraftShown];
        const float gap = 110f;
        for (int g = 0; g < 3; g++)
            for (int k = 0; k < 4; k++)
            {
                // the lead four in the middle, the other two fours behind it to the sides
                var lead = new Vector3((g - 1) * gap * 2.4f, g * 30, Math.Abs(g - 1) * gap * 1.2f);
                var off = k == 0 ? Vector3.Zero : new Vector3((k % 2 == 0 ? 1 : -1) * gap * 0.6f * ((k + 1) / 2), 0, gap * 0.7f * ((k + 1) / 2) + (k == 3 ? gap * 0.7f : 0));
                // index order = the order craft are lost: the wings of the formation go first, the lead four last
                int i = g == 1 ? k : g == 0 ? 4 + k : 8 + k;
                craft[11 - i] = new MeshInstance3D { Mesh = mesh, Position = lead + off, Scale = Vector3.One * TacticalLook.FighterScale };
                root.AddChild(craft[11 - i]);
            }
        TintSide(root, u.Side);
        float len = (m?.Size.Z ?? 10) * TacticalLook.FighterScale;
        return new Draw { Id = u.Id, Cls = u.ClassName, Side = u.Side, C = Class(u.ClassName), Node = root, Height = 60, Length = Math.Max(len, 400), Squad = true, Craft = craft };
    }

    /// <summary>Craft still flying, from the view (own and seen enemy squadrons alike, m7-battle-tactical §18.2).</summary>
    static int CraftOf(UnitView u) => u.Craft;

    /// <summary>
    /// Squadrons sharing a tile (up to 4 beside a ship, 8 alone, per side; m7-battle-tactical §4.5) are drawn apart so each stays readable:
    /// round the tile centre, outside the ship's hull when one stands there. Their markers are spread the same way on screen (MarkerAt).
    /// </summary>
    Dictionary<int, (int Slot, int N, bool WithShip)> SquadSlots()
    {
        var slots = new Dictionary<int, (int, int, bool)>();
        var squads = AllUnits.Where(u => u.IsSquadron).OrderBy(u => u.Side != _eyes).ThenBy(u => u.Id).GroupBy(u => u.Anchor);
        var ships = new HashSet<Tile>(AllUnits.Where(u => !u.IsSquadron).SelectMany(u => u.Tiles));
        foreach (var g in squads)
        {
            var list = g.ToList();
            for (int i = 0; i < list.Count; i++) slots[list[i].Id] = (i, list.Count, ships.Contains(g.Key));
        }
        return slots;
    }

    static Vector3 SquadOffset(Draw d)
    {
        if (d.SlotN <= 1 && !d.WithShip) return Vector3.Zero;
        float r = d.WithShip ? 330f : 260f;
        float a = (d.Slot + 0.5f) * Mathf.Tau / Math.Max(d.SlotN, 2) + (d.WithShip ? Mathf.Pi / 2 : 0);
        return new Vector3(Mathf.Cos(a) * r, d.WithShip ? 120 : 0, Mathf.Sin(a) * r);
    }

    void SnapshotPrev()
    {
        foreach (var d in _draw.Values) { d.Prev = d.Cur; d.PrevF = d.CurF; }
    }

    /// <param name="gameDt">Battle seconds since the last frame (0 when paused or not running: the drawing then snaps to the engine's place).</param>
    void PlaceUnits(float frac, float gameDt)
    {
        float kMove = 1 - Mathf.Exp(-gameDt / Math.Max(0.01f, TacticalLook.EaseSeconds));
        float kTurn = 1 - Mathf.Exp(-gameDt / Math.Max(0.01f, TacticalLook.TurnEaseSeconds));
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone) continue;
            var goal = d.Prev.Lerp(d.Cur, frac);
            if (d.SlideAt >= 0)
            {
                float k = (float)((Time.GetTicksMsec() / 1000.0 - d.SlideAt) * Math.Max(1f, _speed) / SlideSeconds);
                if (k >= 1) d.SlideAt = -1;
                else goal = d.SlideFrom.Lerp(d.Cur, k * k * (3 - 2 * k));
            }
            float goalF = Mathf.Lerp(d.PrevF, d.CurF, frac);
            // feel pass C (Admiral item 6): a ship eases into a move and out of it (a first-order follow: the drawn speed rises from zero and
            // falls back to zero, never jumps); it trails the engine's place by EaseSeconds of travel, tens of metres. A jump of more than
            // a tile and a half (placing, a squadron launching) snaps, and so does everything while paused, so a paused picture is exact.
            if (gameDt <= 0 || !d.Eased || (goal - d.Shown).Length() > 1.5f * TacticalLook.T)
            {
                if (gameDt > 0 || !d.Eased) d.Vel = Vector3.Zero;
                d.Shown = goal; d.ShownF = goalF;
            }
            else
            {
                var next = d.Shown.Lerp(goal, kMove);
                d.Vel = d.Vel.Lerp((next - d.Shown) / gameDt, Math.Min(1f, gameDt * 8f));
                d.Shown = next;
                d.ShownF = Mathf.Lerp(d.ShownF, goalF, kTurn);
            }
            d.Eased = true;
            // the drives: full at a tile every four battle seconds or faster, a little while turning, a low idle glow otherwise
            float want = Mathf.Clamp(d.Vel.Length() / (TacticalLook.T / 4f), 0, 1);
            if (Math.Abs(goalF - d.ShownF) > 0.02f) want = Math.Max(want, 0.35f);
            d.Drive = gameDt > 0 ? Mathf.Lerp(d.Drive, want, 1 - Mathf.Exp(-gameDt * 3f)) : d.Drive;
            d.Node.Position = d.Shown;
            d.Node.Rotation = new Vector3(0, TacticalLook.Yaw(d.ShownF), ListAngle(d)); // a badly hurt ship lists (feel pass B)
        }
    }

    // ---------------------------------------------------------------- shots and flashes (decoration: the engine already decided every hit)

    sealed class Bolt { public Vector3 From, To; public float Delay, T, Life; public Color C; public float W; public bool Hit; public float HitSize; public WeaponKind Kind; public int Target; public Vector3 Off; }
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
        BuildWrecks();
        BuildDrives();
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
            // a shooter you cannot see: the shots fall out of the dark from above; the view gives no bearing, and a made-up side would lie
            origin = tgt.Shown + Vector3.Up * 4500 + Jitter(500); spreadFrom = 300;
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
            _bolts.Add(new Bolt { From = from, To = to, Delay = _fx.Randf() * 0.95f, Life = life, C = colour, W = w, Hit = hit, HitSize = s.Weapon switch { WeaponKind.HeavyCannon => 240, WeaponKind.Torpedo => 280, WeaponKind.IonCannon => 130, _ => 80 }, Kind = s.Weapon, Target = s.Target, Off = to - tgt.Shown });
        }
        if (_bolts.Count > BoltPool) _bolts.RemoveRange(0, _bolts.Count - BoltPool);
    }

    void OnDamage(Damage d) { }

    /// <summary>Deaths the screen has shown, and the last one (the film strip takes a picture at each).</summary>
    public int KillsSeen;
    public (string Name, Side Side, bool Squad) LastKill;

    void OnDestroyed(int id)
    {
        if (!_draw.TryGetValue(id, out var d)) return;
        KillsSeen++; LastKill = (NameOf(id), d.Side, d.Squad);
        if (d.Squad) SquadronBurst(d);
        BreakUp(d); // feel pass B: a blast, then the hull in charred pieces that drift for WreckSeconds (a squadron: small bursts only)
        d.Gone = true;
        d.Node.Visible = false;
        d.Visible = false;
    }

    /// <summary>A unit leaves the field: a jump flash, or none (<paramref name="quiet"/>) for a squadron that docks or is lost. A docked squadron
    /// may launch again later: it comes back as a new drawing.</summary>
    void OnLeft(int id, bool quiet = false)
    {
        if (!_draw.TryGetValue(id, out var d)) return;
        if (!quiet) _flashes.Add(new Flash { At = d.Shown, Life = 0.7f, Size = Math.Max(300, d.Length) * 0.8f, C = new Color("e8f2ff") });
        d.Node.QueueFree();
        _draw.Remove(id);
    }

    void EffectsProcess(float dt)
    {
        int nb = 0;
        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i];
            if (b.Delay > 0) { b.Delay -= dt; continue; }
            b.T += dt;
            // a shot that hits follows its target, so it lands on the hull where the ship is now, not where it was when fired
            if (b.Hit && _draw.TryGetValue(b.Target, out var td) && td.Visible && !td.Gone) b.To = td.Shown + b.Off;
            if (b.T >= b.Life)
            {
                if (b.Hit) HitEffect(b.Target, b.To, b.From, b.HitSize); // feel pass B: a shield flare, or sparks, fire and smoke on bare hull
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
        WrecksProcess(dt);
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
    // ---------------------------------------------------------------- order pings (feel pass, Admiral item 7): a ring opens on the tile or
    // the ship an order names, so you see at once that it was taken and where it goes. Drawn, not a rule.
    readonly List<(Vector3 at, int unit, double t0, Color col)> _pings = new();
    const double PingSeconds = 0.8;
    /// <summary>The pings drawn now (the scripted run checks them).</summary>
    public int PingsShown { get; private set; }

    void Ping(TacticalOrder o)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        switch (o)
        {
            case MoveOrder m when m.Waypoints.Count > 0: _pings.Add((TacticalLook.World(m.Waypoints[^1]), -1, now, TacticalLook.YouLight)); break;
            case PlaceOrder pl: _pings.Add((TacticalLook.World(pl.Anchor), -1, now, TacticalLook.YouLight)); break;
            case AttackOrder a: _pings.Add((Vector3.Zero, a.Target, now, TacticalLook.Enemy)); break;
            case HoldBeamOrder h when h.Target >= 0: _pings.Add((Vector3.Zero, h.Target, now, Beam)); break;
            case DefendOrder df: _pings.Add((Vector3.Zero, df.Ship, now, TacticalLook.YouLight)); break;
        }
    }

    void PaintPings(CanvasItem ci)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        _pings.RemoveAll(x => now - x.t0 > PingSeconds);
        PingsShown = 0;
        foreach (var (at, unit, t0, col) in _pings)
        {
            Vector2 p;
            if (unit >= 0) { if (!_draw.TryGetValue(unit, out var d) || !d.Visible || MarkerAt(d) is not Vector2 mp) continue; p = mp; }
            else { if (_cam.IsPositionBehind(at)) continue; p = _cam.UnprojectPosition(at); }
            float k = (float)((now - t0) / PingSeconds), e = 1 - (1 - k) * (1 - k);
            float r = 8 + 30 * e;
            ci.DrawArc(p, r, 0, Mathf.Tau, 40, new Color(0, 0, 0, 0.6f * (1 - k)), 5);
            ci.DrawArc(p, r, 0, Mathf.Tau, 40, new Color(col, 1 - k * k), 3);
            PingsShown++;
        }
    }

    /// <summary>How long a hull looks on screen now, in pixels (bow to stern along its facing).</summary>
    float HullPixels(Draw d)
    {
        var f = TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF)) * (Math.Max(d.Length, 50f) * 0.5f);
        var a = d.Shown + f; var b = d.Shown - f;
        if (_cam.IsPositionBehind(a) || _cam.IsPositionBehind(b)) return 0;
        return (_cam.UnprojectPosition(a) - _cam.UnprojectPosition(b)).Length();
    }

    Vector2? MarkerAt(Draw d)
    {
        var p = d.Shown + Vector3.Up * (d.Height * 0.5f + 60);
        if (_cam.IsPositionBehind(p)) return null;
        var at = _cam.UnprojectPosition(p);
        if (!d.Squad || (d.SlotN <= 1 && !d.WithShip)) return at;
        // squadrons sharing a tile: over their craft when the camera is close enough to keep the markers apart, else in a row under the
        // tile's centre (under the ship's marker when a ship is there), so every squadron keeps a marker you can click at every zoom
        var c3 = d.Shown - SquadOffset(d) + Vector3.Up * 120;
        if (_cam.IsPositionBehind(c3)) return at;
        var centre = _cam.UnprojectPosition(c3);
        if ((at - centre).Length() >= 16) return at;
        if (CraftClose) return centre + new Vector2((d.Slot - (d.SlotN - 1) / 2f) * 11, d.WithShip ? 18 : 0);
        // at play zoom each squadron's marker carries its count: rows of four, 34 px apart; the enemy's row under yours
        int perRow = Math.Min(4, d.SlotN);
        return centre + new Vector2((d.Slot % 4 - (perRow - 1) / 2f) * 34, (d.WithShip ? 20 : 0) + d.Slot / 4 * 18 + (Blue(d.Side) ? 0 : 22));
    }

    void PaintMarkers(CanvasItem ci)
    {
        var font = Ui.WinFace ?? ThemeDB.FallbackFont;
        bool names = Input.IsKeyPressed(Key.Alt);
        var edge = new Color(0, 0, 0, 0.85f);
        PaintArcLabels(ci, font);
        PaintSpecials(ci, font);
        PaintPings(ci);
        PaintDarkFire(ci);
        PaintSquadBursts(ci);
        PaintGhostNames(ci, font);
        PaintOffscreenAttackers(ci, font);
        PaintPaused(ci, font);
        PaintEnemySide(ci, font);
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
            if (d.Squad) { PaintSquadron(ci, font, d, u, p, col, edge, sel, hov, names); continue; }
            // a hull long enough on screen to read by itself: the marker steps back (smaller, fainter), unless picked or under the mouse
            float big = sel || hov ? 0f : RingWeight(d);
            // the ring on the plane carries the unit at play zoom (TacticalScreen.Rings.cs): the diamond fades out with it, back when
            // picked or under the mouse
            r *= 1f - 0.4f * big;
            col.A = 1f - big;
            var markEdge = new Color(edge, edge.A * col.A);
            // the facing tick: which way the bow points, readable at the whole-field zoom
            var tip3 = d.Shown + TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF)) * Math.Max(500, d.Length * 0.6f) + Vector3.Up * (d.Height * 0.5f + 60);
            if (!_cam.IsPositionBehind(tip3))
            {
                var dir = (_cam.UnprojectPosition(tip3) - p).Normalized();
                ci.DrawLine(p + dir * r, p + dir * (r + 7), markEdge, 4);
                ci.DrawLine(p + dir * r, p + dir * (r + 6), col, 2);
            }
            Diamond(ci, p, r + 1.5f, markEdge, true);
            Diamond(ci, p, r, col, true);
            if (d.C?.Size == SizeClass.Huge) Diamond(ci, p, r * 0.5f, markEdge, true); // the huge ships: a hollow centre
            if (u.IsFlagship) ci.DrawRect(new Rect2(p.X - r * 0.6f, p.Y - r - 6, r * 1.2f, 3), Ui.Gold);
            if (sel && _sel.Contains(d.Id)) PickPulse(ci, p, r + 12);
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

    /// <summary>A squadron's marker: an arrowhead in its side's colour pointing where it flies (a ship's is a diamond), the same size at every
    /// zoom; brackets when picked, its bars and "Sickle, 9 craft" when picked or under the mouse.</summary>
    void PaintSquadron(CanvasItem ci, Font font, Draw d, UnitView u, Vector2 p, Color col, Color edge, bool sel, bool hov, bool names)
    {
        bool far = !CraftClose;
        float r = far ? 7.5f : 6;
        var dir = new Vector2(0, -1);
        var tip3 = d.Shown + TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF)) * 600 + Vector3.Up * (d.Height * 0.5f + 60);
        var base3 = d.Shown + Vector3.Up * (d.Height * 0.5f + 60);
        if (!_cam.IsPositionBehind(tip3) && !_cam.IsPositionBehind(base3))
        {
            var dd = _cam.UnprojectPosition(tip3) - _cam.UnprojectPosition(base3);
            if (dd.LengthSquared() > 0.01f) dir = dd.Normalized();
        }
        var side = new Vector2(-dir.Y, dir.X);
        Vector2[] Arrow(float k) => new[] { p + dir * r * 1.3f * k, p - dir * r * 0.9f * k + side * r * k, p - dir * r * 0.3f * k, p - dir * r * 0.9f * k - side * r * k };
        var outer = Arrow(1.35f);
        ci.DrawColoredPolygon(outer, edge);
        ci.DrawColoredPolygon(Arrow(1f), col);
        if (sel && _sel.Contains(d.Id)) PickPulse(ci, p, r + 8);
        if (sel)
        {
            float b = r + 5, k = 4;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
            {
                var c = p + new Vector2(sx * b, sy * b);
                ci.DrawLine(c, c - new Vector2(sx * k, 0), Colors.White, 2);
                ci.DrawLine(c, c - new Vector2(0, sy * k), Colors.White, 2);
            }
        }
        bool bomber = d.C?.Torpedoes > 0;
        // a bomber (torpedoes) carries a bar across its arrow: the type at a glance
        if (bomber) { ci.DrawLine(p - side * r * 1.1f, p + side * r * 1.1f, edge, 4); ci.DrawLine(p - side * r, p + side * r, col.Lerp(Colors.White, 0.5f), 2); }
        if (far)
        {
            // at play zoom the marker is the squadron: its craft count beside it (red with the drop for a moment after a loss), its bar under it
            double since = Time.GetTicksMsec() / 1000.0 - d.CraftDropAt;
            bool dropped = since < 1.5 && d.CraftDrop > 0;
            string count = dropped ? $"{CraftOf(u)} -{d.CraftDrop}" : CraftOf(u).ToString();
            Text(ci, font, p + new Vector2(r + 4, 5), count, dropped ? TacticalLook.Danger.Lerp(Colors.White, 0.2f) : col.Lerp(Colors.White, 0.45f));
            float bw = 18, bx = p.X - bw / 2, by = p.Y + r + 4;
            float hs = u.HullMax <= 0 ? 0 : (float)u.Hull / u.HullMax;
            ci.DrawRect(new Rect2(bx - 1, by - 1, bw + 2, 4), edge);
            ci.DrawRect(new Rect2(bx, by, bw * hs, 2), hs > 0.6f ? Ui.Good : hs > 0.3f ? Ui.Warn : Ui.Danger);
        }
        if (sel || hov)
        {
            float w = 22, x0 = p.X - w / 2, y0 = p.Y + r + (far ? 10 : 6);
            float hs = u.HullMax <= 0 ? 0 : (float)u.Hull / u.HullMax;
            float ss = u.ShieldMax <= 0 ? 0 : (float)u.Shield / u.ShieldMax;
            ci.DrawRect(new Rect2(x0 - 1, y0 - 1, w + 2, u.ShieldMax > 0 ? 8 : 5), edge);
            if (u.ShieldMax > 0) { ci.DrawRect(new Rect2(x0, y0, w * ss, 2), new Color("9fd8ff")); y0 += 3; }
            ci.DrawRect(new Rect2(x0, y0, w * hs, 3), hs > 0.6f ? Ui.Good : hs > 0.3f ? Ui.Warn : Ui.Danger);
        }
        if (names || hov)
            Text(ci, font, p + new Vector2(r + 8, 5), $"{NameOf(d.Id)}, {CraftOf(u)} craft", col.Lerp(Colors.White, 0.35f));
    }

    static void Diamond(CanvasItem ci, Vector2 p, float r, Color c, bool filled, float width = 1)
    {
        // off screen (a ship near the horizon at close zoom projects tens of thousands of pixels away, where a small diamond cannot be
        // triangulated in floats): nothing to draw
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(r) || r < 0.5f || !ci.GetViewportRect().Grow(200).HasPoint(p)) return;
        var pts = new[] { p + new Vector2(0, -r), p + new Vector2(r, 0), p + new Vector2(0, r), p + new Vector2(-r, 0) };
        if (filled) ci.DrawColoredPolygon(pts, c);
        else ci.DrawPolyline(new[] { pts[0], pts[1], pts[2], pts[3], pts[0] }, c, width);
    }

    static void Text(CanvasItem ci, Font font, Vector2 at, string s, Color c, int size = 16)
    {
        ci.DrawStringOutline(font, at, s, HorizontalAlignment.Left, -1, size, 4, new Color(0, 0, 0, 0.9f));
        ci.DrawString(font, at, s, HorizontalAlignment.Left, -1, size, c);
    }
}

/// <summary>The 2D layer over the battle picture: side markers, names, bars, the selection box. Paints whatever the screen gives it.</summary>
public partial class TacticalOverlay : Control
{
    public Action<CanvasItem> Paint;
    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() => Paint?.Invoke(this);
}
