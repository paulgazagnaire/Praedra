using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

namespace PraedraViewer.Battle;

// Feel pass B (Admiral's ranked list, items 2 and 3): hits with weight and deaths that leave something. Decoration only: the engine already
// decided every hit and every loss; this draws them. Its random numbers come from the screen's own decoration generator (_fx), never the engine's.
// - soft puffs: glowing (added light: fire, flares, sparks) and smoky (mixed: smoke, vapour), camera-facing, growing and fading;
// - a shot landing on a shield lights the shield where it lands (a flare on the side facing the shooter, and the bubble glows faintly);
//   a shot landing on bare hull throws sparks, a small fire and a puff of smoke;
// - a ship under half its hull burns (fires on its hull, smoke rising), under a quarter it vents (a jet of vapour) and lists to one side;
// - a destroyed ship blows up (a core flash, fireballs along the hull, smoke) and breaks into two or three charred pieces that drift apart and
//   tumble slowly, smoulder for a while, and shrink away after WreckSeconds.
public partial class TacticalScreen
{
    sealed class Puff { public Vector3 At, Vel; public float Delay, T, Life, S0, S1; public Color C0, C1; }
    sealed class Wreck { public Node3D Node; public Vector3 Vel, Spin; public float T, L; public Vector3 Ember; public List<(Vector3 a, Vector3 b)> Rims = new(); }

    readonly List<Puff> _glow = new(), _smoke = new();
    readonly List<Wreck> _wrecks = new();
    MultiMeshInstance3D _glowMesh, _smokeMesh;
    float[] _glowBuf, _smokeBuf;
    const int PuffPool = 4000;

    /// <summary>How long a wreck stays before it shrinks away (seconds of battle time). A drawing setting, DEFAULT 30 (Admiral's item 3).</summary>
    public static float WreckSeconds = 30f;

    /// <summary>The drawing test's feel case only: every third ship is drawn as if under a fifth of its hull (fires, smoke, vapour). Set on the
    /// drawing test's own screen and dies with it; never set in play (it was static once and leaked into the next real battle).</summary>
    public bool BenchBurnThird;
    /// <summary>Ships drawn burning last frame only because of <see cref="BenchBurnThird"/> (the script check: zero in a real battle).</summary>
    internal int ForcedBurning { get; private set; }
    internal int BoltsInFlight => _bolts.Count;
    internal int SquadronsShown => _draw.Values.Count(d => d.Squad && d.Visible && !d.Gone);
    internal void BenchSpeed(float speed) => _speed = speed;

    /// <summary>Wrecks drawn now (the scripted run checks them).</summary>
    public int WrecksShown => _wrecks.Count;
    /// <summary>Puffs drawn now, glowing and smoky.</summary>
    public int PuffsShown => _glow.Count + _smoke.Count;

    /// <summary>The last shield hit, bare-hull hit and break-up drawn (unit, place): the feel script frames its pictures on them.</summary>
    internal (int unit, Vector3 at) LastShieldHit = (-1, default), LastHullHit = (-1, default), LastBreakUp = (-1, default);

    static readonly Color ShieldGlow = new("9fd8ff"), Fire = new("ff9a3c"), FireHot = new("ffe2a8"), Smoke = new("3a3a3e"), Vapour = new("c8d0d8");

    void BuildWrecks()
    {
        _glowMesh = Instances(PuffMesh(true), PuffPool);
        _smokeMesh = Instances(PuffMesh(false), PuffPool);
        _glowBuf = new float[PuffPool * 16];
        _smokeBuf = new float[PuffPool * 16];
    }

    static Mesh PuffMesh(bool add) => new QuadMesh { Size = new Vector2(1, 1), Material = new ShaderMaterial { Shader = PuffShader(add) } };
    internal static Shader PuffShader(bool add) => new()
        {
            Code = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never, " + (add ? "blend_add" : "blend_mix") + ";\n" +
                   // Mobile blends in linear light, where a faint puff looks much stronger (tactical_line.gdshader): colour and strength are turned too
                   "#if CURRENT_RENDERER == RENDERER_COMPATIBILITY\n#define LIN(x) (x)\n#else\n#define LIN(x) pow(x, 2.2)\n#endif\n" +
                   "void fragment() {\n\tfloat d = length(UV - vec2(0.5)) * 2.0;\n\tfloat a = clamp(1.0 - d, 0.0, 1.0);\n" +
                   (add ? "\tvec3 c = COLOR.rgb * (0.8 + 1.4 * a * a);\n\tALBEDO = vec3(LIN(c.r), LIN(c.g), LIN(c.b));\n\tALPHA = LIN(COLOR.a * a);\n}\n"
                        : "\tALBEDO = vec3(LIN(COLOR.r), LIN(COLOR.g), LIN(COLOR.b));\n\tALPHA = LIN(COLOR.a * smoothstep(0.0, 0.7, a));\n}\n"),
        };

    void AddGlow(Vector3 at, float s0, float s1, float life, Color c0, Color c1, Vector3 vel = default, float delay = 0)
    {
        if (_glow.Count < PuffPool) _glow.Add(new Puff { At = at, Vel = vel, S0 = s0, S1 = s1, Life = life, C0 = c0, C1 = c1, Delay = delay });
    }

    void AddSmoke(Vector3 at, float s0, float s1, float life, Color c0, Vector3 vel = default, float delay = 0)
    {
        if (_smoke.Count < PuffPool) _smoke.Add(new Puff { At = at, Vel = vel, S0 = s0, S1 = s1, Life = life, C0 = c0, C1 = new Color(c0, 0), Delay = delay });
    }

    /// <summary>A point on a ship's hull (roughly: along its length, a little to the side and up), for fires and vents.</summary>
    Vector3 HullPoint(Draw d, float along, float side, float up)
    {
        var f = TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF));
        var s = new Vector3(-f.Z, 0, f.X);
        float L = Math.Max(d.Length, 80);
        return d.Shown + f * (along * L) + s * (side * L * 0.22f) + Vector3.Up * (up * Math.Max(d.Height, 30));
    }

    /// <summary>A point moved toward the camera: a fire or a spark drawn on a hull sits in front of the plates, not half buried in them.</summary>
    Vector3 Out(Vector3 p, float by) => p + (_cam.GlobalPosition - p).Normalized() * by;

    // ---------------------------------------------------------------- hits

    /// <summary>A shot lands: on a shield that still holds, a flare where it lands (the side facing the shooter); on bare hull, sparks, fire, smoke.</summary>
    void HitEffect(int target, Vector3 at, Vector3 from, float size)
    {
        // Admiral (group C ask): a hit must read at play zoom too, so it grows as the camera pulls back (x1 at 7 km, up to x2.5)
        size *= Mathf.Clamp(_dist / 7000f, 1f, 2.5f);
        if (!_draw.TryGetValue(target, out var d) || !d.Visible || d.Gone) { AddGlow(at, size * 0.4f, size, 0.25f, FireHot, new Color(Fire, 0)); return; }
        var u = Unit(target);
        float L = d.Squad ? 120 : Math.Max(d.Length, 80);
        if (u != null && u.Shield > 0 && !d.Squad)
        {
            var dir = from - d.Shown; dir.Y = 0;
            dir = dir.LengthSquared() < 1 ? Vector3.Forward : dir.Normalized();
            // the flare sits on the shield's skin toward the shooter: the hull's own ellipse (a long ship's beam is far less than its length,
            // so a broadside hit lands at its flank, not out in space), and it is sized by the ship's breadth, not its length
            var fwd = TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF)); var beamDir = new Vector3(-fwd.Z, 0, fwd.X);
            float B = Math.Max(d.Beam > 0 ? d.Beam : L * 0.3f, 60);
            var p = d.Shown + fwd * (dir.Dot(fwd) * L * 0.5f) + beamDir * (dir.Dot(beamDir) * B * 0.6f) + Vector3.Up * (d.Height * 0.3f);
            L = Math.Min(L, B * 2.2f);
            var sideTint = Blue(d.Side) ? ShieldGlow : ShieldGlow.Lerp(TacticalLook.EnemyLight, 0.35f);
            // never bigger than the ship it lands on (Admiral, after the film strips: at play zoom a flare hid its ship)
            AddGlow(p, Math.Min(L * 0.12f + size * 0.5f, L * 0.3f), Math.Min(L * 0.4f + size, L * 0.5f), 0.45f, new Color(sideTint, 1f), new Color(sideTint, 0));
            AddGlow(p, Math.Min(size * 0.3f, L * 0.12f), Math.Min(size * 0.9f, L * 0.3f), 0.18f, new Color(1, 1, 1, 1), new Color(sideTint, 0)); // the white point where it lands
            AddGlow(d.Shown, L * 0.5f, L * 0.6f, 0.35f, new Color(sideTint, 0.12f), new Color(sideTint, 0)); // the bubble lights up, faintly
            LastShieldHit = (target, p);
            return;
        }
        // bare hull: a hot spark burst, a short fire, a puff of smoke drifting off
        if (!d.Squad) { at = Out(at, size); LastHullHit = (target, at); }
        AddGlow(at, size * 0.5f, size * 1.6f, 0.25f, FireHot, new Color(Fire, 0));
        int n = d.Squad ? 2 : 6;
        for (int i = 0; i < n; i++)
        {
            var v = new Vector3(_fx.RandfRange(-1, 1), _fx.RandfRange(0.1f, 1), _fx.RandfRange(-1, 1)).Normalized() * _fx.RandfRange(250, 700);
            AddGlow(at, size * 0.18f, size * 0.06f, _fx.RandfRange(0.3f, 0.6f), FireHot, new Color(Fire, 0), v);
        }
        if (!d.Squad)
        {
            AddGlow(at, size * 0.8f, size * 1.4f, 0.8f, new Color(Fire, 0.85f), new Color(Fire, 0), delay: 0.05f);
            AddSmoke(at + Vector3.Up * 20, size * 0.6f, size * 2.2f, 2.5f, new Color(Smoke, 0.6f), new Vector3(0, 40, 0) + Jitter(30));
        }
    }

    // ---------------------------------------------------------------- damage over time: burning, venting, listing

    readonly Dictionary<int, float> _burnClock = new();

    void DamageEffects(float dt)
    {
        if (dt <= 0) return;
        int forced = 0;
        foreach (var d in _draw.Values)
        {
            if (!d.Visible || d.Gone || d.Squad) continue;
            var u = Unit(d.Id);
            if (u == null || u.HullMax <= 0) continue;
            float h = (float)u.Hull / u.HullMax;
            if (BenchBurnThird && d.Id % 3 == 0) { if (h > 0.18f) forced++; h = Math.Min(h, 0.18f); } // the drawing test's feel case: a third of the ships drawn burning
            if (h >= 0.5f) continue;
            float L = Math.Max(d.Length, 80);
            // fires burn in fixed spots on the hull (placed by the ship's id): one under half hull, two under a third, three under a fifth,
            // each flickering about eight times a second with smoke rising; under a quarter one spot vents vapour sideways as well
            int spots = h < 0.2f ? 3 : h < 0.34f ? 2 : 1;
            float clock = _burnClock.GetValueOrDefault(d.Id) + dt * 8f;
            var f = TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF));
            while (clock >= 1f)
            {
                clock -= 1f;
                for (int k = 0; k < spots; k++)
                {
                    int key = d.Id * 7 + k * 13;
                    var p = Out(HullPoint(d, ((key * 37) % 80 - 40) / 100f, (key % 3 - 1) * 0.6f, 0.5f), L * 0.12f) + Jitter(L * 0.02f);
                    AddGlow(p, L * 0.06f, L * _fx.RandfRange(0.12f, 0.2f), _fx.RandfRange(0.35f, 0.6f), new Color(_fx.Randf() < 0.3f ? FireHot : Fire, 0.9f), new Color(Fire, 0), new Vector3(0, 60, 0));
                    if (_fx.Randf() < 0.3f)
                        AddSmoke(p + Vector3.Up * 30, L * 0.06f, L * 0.28f, _fx.RandfRange(2.5f, 4f), new Color(Smoke, 0.5f), new Vector3(0, 70, 0) + Jitter(25));
                }
                if (h < 0.25f && _fx.Randf() < 0.5f)
                {
                    float along = ((d.Id * 37) % 60 - 30) / 100f, side = d.Id % 2 == 0 ? 1 : -1;
                    var vp = HullPoint(d, along, side, 0.4f);
                    var out3 = new Vector3(-f.Z, 0, f.X) * side;
                    AddSmoke(vp, L * 0.03f, L * 0.2f, 1.4f, new Color(Vapour, 0.55f), out3 * _fx.RandfRange(250, 420) + Vector3.Up * 20);
                }
            }
            _burnClock[d.Id] = clock;
        }
        ForcedBurning = forced;
    }

    /// <summary>The roll of a badly hurt ship: none above a quarter hull, up to 9 degrees near nothing, its side picked by its id.</summary>
    float ListAngle(Draw d)
    {
        if (d.Squad) return 0;
        var u = Unit(d.Id);
        if (u == null || u.HullMax <= 0) return 0;
        float h = (float)u.Hull / u.HullMax;
        if (h >= 0.25f) return 0;
        return Mathf.DegToRad(9f) * (0.25f - h) / 0.25f * (d.Id % 2 == 0 ? 1 : -1);
    }

    // ---------------------------------------------------------------- deaths: a blast, then a wreck in pieces

    static readonly Dictionary<string, ArrayMesh[]> _pieces = new();
    static ShaderMaterial _charred;
    static ShaderMaterial Charred
    {
        get
        {
            if (_charred != null) return _charred;
            _charred = (ShaderMaterial)ShipModels.HullMaterial.Duplicate();
            _charred.SetShaderParameter("tint", new Color(0.09f, 0.075f, 0.065f, 0.62f));
            return _charred;
        }
    }

    /// <summary>A class's hull cut into pieces across its length (two or three, the same cut every time for a class): each triangle goes to the
    /// piece its centre lies in. Engine glows are left out: the drives are dead. Null when the class has no model.</summary>
    static ArrayMesh[] Pieces(string cls)
    {
        if (_pieces.TryGetValue(cls, out var have)) return have;
        var m = ShipModels.Get(cls);
        if (m == null) return _pieces[cls] = null;
        var src = m.Far.Length > 0 ? m.Far[0] : m.Mesh;
        float zMin = float.MaxValue, zMax = float.MinValue;
        var tris = new List<(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)>();
        for (int s = 0; s < src.GetSurfaceCount(); s++)
        {
            if (src.SurfaceGetMaterial(s) == ShipModels.GlowMaterial) continue;
            var arr = src.SurfaceGetArrays(s);
            var v = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var col = arr[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : arr[(int)Mesh.ArrayType.Color].AsColorArray();
            var idx = arr[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil ? null : arr[(int)Mesh.ArrayType.Index].AsInt32Array();
            int n = idx?.Length ?? v.Length;
            Color C(int i) => col != null && i < col.Length ? col[i] : new Color("6b6f78");
            for (int i = 0; i + 2 < n; i += 3)
            {
                int i0 = idx?[i] ?? i, i1 = idx?[i + 1] ?? i + 1, i2 = idx?[i + 2] ?? i + 2;
                tris.Add((v[i0], v[i1], v[i2], C(i0), C(i1), C(i2)));
                zMin = Math.Min(zMin, v[i0].Z); zMax = Math.Max(zMax, v[i0].Z);
            }
        }
        if (tris.Count == 0) return _pieces[cls] = null;
        // the cuts: two for a long hull, one for a short one, at places fixed by the class name (not random per battle)
        int h = cls.Aggregate(17, (a, ch) => a * 31 + ch) & 0x7fffffff;
        float len = zMax - zMin;
        var cuts = len > 400 ? new[] { zMin + len * (0.30f + (h % 10) / 100f), zMin + len * (0.62f + (h / 10 % 10) / 100f) } : new[] { zMin + len * (0.42f + (h % 15) / 100f) };
        var parts = new List<(Vector3, Vector3, Vector3, Color, Color, Color)>[cuts.Length + 1];
        for (int i = 0; i < parts.Length; i++) parts[i] = new();
        foreach (var t in tris)
        {
            float z = (t.a.Z + t.b.Z + t.c.Z) / 3f;
            int k = 0; while (k < cuts.Length && z > cuts[k]) k++;
            parts[k].Add(t);
        }
        var meshes = new List<ArrayMesh>();
        foreach (var p in parts)
        {
            if (p.Count == 0) continue;
            var vv = new Vector3[p.Count * 3]; var cc = new Color[p.Count * 3];
            for (int i = 0; i < p.Count; i++)
            {
                vv[i * 3] = p[i].Item1; vv[i * 3 + 1] = p[i].Item2; vv[i * 3 + 2] = p[i].Item3;
                cc[i * 3] = p[i].Item4; cc[i * 3 + 1] = p[i].Item5; cc[i * 3 + 2] = p[i].Item6;
            }
            var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = vv; a[(int)Mesh.ArrayType.Color] = cc;
            var am = new ArrayMesh(); am.Fill(Mesh.PrimitiveType.Triangles, a);
            am.SurfaceSetMaterial(0, Charred);
            meshes.Add(am);
        }
        return _pieces[cls] = meshes.ToArray();
    }

    /// <summary>A ship destroyed: the blast, then its hull in pieces that drift apart (a squadron: a cluster of small blasts, no wreck).</summary>
    void BreakUp(Draw d)
    {
        float L = d.Squad ? 220 : Math.Max(150, d.Length);
        if (!d.Squad) LastBreakUp = (d.Id, d.Shown);
        var f = TacticalLook.FacingVector(Mathf.RoundToInt(d.ShownF));
        // the blast: a white core, fireballs along the hull one after another, then smoke
        AddGlow(d.Shown, L * 0.4f, L * 1.6f, 0.9f, new Color(1, 0.97f, 0.9f, 1), new Color(FireHot, 0));
        AddGlow(d.Shown, L * 0.15f, L * 0.5f, 0.35f, new Color(1, 1, 1, 1), new Color(1, 1, 1, 0)); // the white heart of it
        int balls = d.Squad ? 4 : 6;
        for (int i = 0; i < balls; i++)
        {
            var p = d.Squad ? d.Shown + Jitter(L * 0.4f) : Out(HullPoint(d, _fx.RandfRange(-0.45f, 0.45f), _fx.RandfRange(-1, 1), _fx.RandfRange(0, 0.6f)), L * 0.1f);
            float delay = i * 0.12f + _fx.Randf() * 0.1f;
            AddGlow(p, L * 0.15f, L * _fx.RandfRange(0.4f, 0.65f), _fx.RandfRange(1.2f, 1.8f), new Color(FireHot, 1), new Color(Fire, 0), Jitter(60), delay);
            if (!d.Squad) AddSmoke(p, L * 0.15f, L * _fx.RandfRange(0.6f, 0.9f), _fx.RandfRange(4f, 6f), new Color(Smoke, 0.6f), new Vector3(0, 50, 0) + Jitter(40), delay + 0.3f);
        }
        // sparks and small debris thrown out
        for (int i = 0; i < (d.Squad ? 6 : 24); i++)
        {
            var v = new Vector3(_fx.RandfRange(-1, 1), _fx.RandfRange(-0.2f, 0.8f), _fx.RandfRange(-1, 1)).Normalized() * _fx.RandfRange(300, 1100);
            AddGlow(d.Shown + Jitter(L * 0.2f), L * 0.025f, L * 0.01f, _fx.RandfRange(0.6f, 1.4f), FireHot, new Color(Fire, 0), v, _fx.Randf() * 0.3f);
        }
        if (d.Squad) return;
        var pieces = Pieces(d.Cls);
        if (pieces == null || pieces.Length == 0) return;
        var basis = new Basis(Vector3.Up, TacticalLook.Yaw(d.ShownF));
        for (int i = 0; i < pieces.Length; i++)
        {
            var node = new Node3D { Name = "Wreck", Position = d.Shown, Basis = basis };
            node.AddChild(new MeshInstance3D { Mesh = pieces[i], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _ships.AddChild(node);
            // the pieces part along the hull: the bow forward, the stern back, a middle piece sideways; slow tumbles
            float along = pieces.Length == 1 ? 0 : (i / (float)(pieces.Length - 1)) * 2 - 1; // -1 bow .. +1 stern in mesh z
            // the torn edges: each end of the piece that was cut (not the bow's or the stern's own end), across its beam, glowing
            var box = pieces[i].GetAabb();
            var rims = new List<(Vector3, Vector3)>();
            float yRim = box.Position.Y + box.Size.Y * 0.6f, x0 = box.Position.X + box.Size.X * 0.15f, x1 = box.End.X - box.Size.X * 0.15f;
            if (i > 0) rims.Add((new Vector3(x0, yRim, box.Position.Z), new Vector3(x1, yRim, box.Position.Z)));
            if (i < pieces.Length - 1) rims.Add((new Vector3(x0, yRim, box.End.Z), new Vector3(x1, yRim, box.End.Z)));
            var away = -f * along * _fx.RandfRange(40, 60) + new Vector3(-f.Z, 0, f.X) * _fx.RandfRange(-10, 10) + new Vector3(0, -_fx.RandfRange(18, 26), 0); // and sinking below the plane
            var spin = new Vector3(_fx.RandfRange(-0.06f, 0.06f), _fx.RandfRange(-0.05f, 0.05f), _fx.RandfRange(-0.09f, 0.09f));
            _wrecks.Add(new Wreck { Node = node, Vel = away, Spin = spin, L = L / pieces.Length, Ember = new Vector3(0, 0, along * L * 0.15f), Rims = rims });
        }
    }

    void WrecksProcess(float dt)
    {
        DamageEffects(dt);
        // at play zoom a wreck goes dark grey (Admiral, after the film strips: whole hulls of the dead read as live ships at that distance);
        // close in, the charred hull keeps some of its colour
        if (_wrecks.Count > 0)
        {
            float k = Mathf.Clamp((_dist - 7000f) / 6000f, 0f, 1f);
            Charred.SetShaderParameter("tint", new Color(0.09f, 0.075f, 0.065f).Lerp(new Color(0.05f, 0.05f, 0.055f), k) with { A = Mathf.Lerp(0.62f, 0.9f, k) });
        }
        for (int i = _wrecks.Count - 1; i >= 0; i--)
        {
            var w = _wrecks[i];
            if (dt <= 0) break;
            w.T += dt;
            w.Node.Position += w.Vel * dt;
            var sink = w.Vel.Y; w.Vel *= Mathf.Pow(0.92f, dt); w.Vel.Y = sink; // a slow drag: they part by a few hundred metres, and keep sinking
            // Admiral (group C ask): a wreck must not read as a live ship: its torn edges glow like embers its whole life, dimmer as it cools
            float heat = Mathf.Clamp(1 - w.T / WreckSeconds, 0.25f, 1);
            foreach (var (ra, rb) in w.Rims)
                if (_fx.Randf() < dt * 22f)
                {
                    var lp = ra.Lerp(rb, _fx.Randf());
                    AddGlow(Out(w.Node.Position + w.Node.Basis * lp, w.L * 0.05f), w.L * 0.08f, w.L * 0.16f, 0.5f, new Color(_fx.Randf() < 0.3f ? FireHot : Fire, 0.9f * heat), new Color(Fire, 0));
                }
            w.Node.Basis = (w.Node.Basis * new Basis(Vector3.Right, w.Spin.X * dt) * new Basis(Vector3.Up, w.Spin.Y * dt) * new Basis(Vector3.Forward, w.Spin.Z * dt)).Orthonormalized();
            // smoulder: embers at the torn end for the first seconds, thin smoke after
            if (w.T < 12f && _fx.Randf() < dt * 10f * (1 - w.T / 12f))
                AddGlow(w.Node.Position + w.Node.Basis * w.Ember + Jitter(w.L * 0.08f), w.L * 0.06f, w.L * 0.18f, 0.6f, new Color(_fx.Randf() < 0.3f ? FireHot : Fire, 0.9f), new Color(Fire, 0));
            if (w.T < 20f && _fx.Randf() < dt * 2f)
                AddSmoke(w.Node.Position + w.Node.Basis * w.Ember, w.L * 0.05f, w.L * 0.3f, 3f, new Color(Smoke, 0.35f), new Vector3(0, 40, 0));
            float left = WreckSeconds - w.T;
            if (left < 3f) w.Node.Scale = Vector3.One * Mathf.Max(0.001f, left / 3f);
            if (left <= 0) { w.Node.QueueFree(); _wrecks.RemoveAt(i); }
        }
        var cam = _cam.GlobalTransform.Basis;
        DrawPuffs(_glow, _glowMesh, _glowBuf, dt, cam);
        DrawPuffs(_smoke, _smokeMesh, _smokeBuf, dt, cam);
    }

    static void DrawPuffs(List<Puff> list, MultiMeshInstance3D mi, float[] buf, float dt, Basis cam)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            if (p.Delay > 0) { p.Delay -= dt; continue; }
            p.T += dt;
            p.At += p.Vel * dt;
            p.Vel *= Mathf.Pow(0.4f, dt);
            if (p.T >= p.Life) list.RemoveAt(i);
        }
        int n = 0;
        foreach (var p in list)
        {
            if (p.Delay > 0 || n >= PuffPool) continue;
            float k = p.T / p.Life, e = 1 - (1 - k) * (1 - k);
            float s = Mathf.Lerp(p.S0, p.S1, e);
            Put(buf, n++, new Transform3D(cam.Scaled(new Vector3(s, s, s)), p.At), p.C0.Lerp(p.C1, k));
        }
        Push(mi, buf, n);
    }
}
