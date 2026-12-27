using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What stays in sight where shells strike something solid that is no ship (order 164): the marks (<see cref="SpaceScars"/>), which glow and cool to black, and the lumps that break off, all under 100 m. The flash, the dust and the chips are drawn by
/// <see cref="SpaceScene"/>. Forty marks at most, one small mesh each; all lumps of one kind are one draw call, and nothing is drawn while no shell strikes.
/// </summary>
public partial class SpaceStruck : Node3D
{
    /// <summary>Seconds a mark takes to fade away when there are too many.</summary>
    const float Fades = 3;
    /// <summary>Lumps of one kind at once.</summary>
    const int MostLumps = 48;

    sealed class Mark { public Task<SpaceScars.Piece> Piece; public MeshInstance3D Node; public Vector2 Told = new(-1, -1); }
    sealed class Lumps { public MultiMeshInstance3D Node; public float[] Buffer = new float[MostLumps * 12]; public int Many; public float Scale; }

    readonly SpaceScars _stones; readonly SpaceBodies _bodies; readonly List<Mark> _marks = new(); readonly List<float> _born = new(); readonly Dictionary<SolidKind, ShaderMaterial> _over = new();
    readonly Dictionary<object, Lumps> _lumps = new(); readonly Dictionary<int, (SolidKind What, Lumps Lumps, Vector3 Dust)> _of = new();

    static readonly BodyLook Steel = BodyLook.Of(BodyStuff.Metal) with { Pale = new(0.20f, 0.195f, 0.19f) }, Soil = BodyLook.Of(BodyStuff.Rubble) with { Dark = new(0.050f, 0.036f, 0.020f), Pale = new(0.24f, 0.175f, 0.095f), Dust = new(0.22f, 0.175f, 0.105f) };
    static readonly Lazy<SpaceForm> Lump = new(() => SpaceForms.Rock(31, 3.4f)), Shard = new(() => SpaceForms.Rock(77, 3.0f, new Vector3(1.35f, 0.62f, 0.9f), 0.9f)), Plate = new(() => SpaceBuilt.Scrap(0, 171));
    /// <summary>Works the shapes and the grain of the lumps out beside the window.</summary>
    public static void Prepare() { _ = Lump.Value; _ = Shard.Value; _ = Plate.Value; foreach (var s in new[] { BodyStuff.Stone, BodyStuff.Metal, BodyStuff.Rubble }) SpaceGrain.Of(s); }

    public SpaceStruck(SpaceScars stones, SpaceBodies bodies, SpaceSeen seen)
    {
        _stones = stones; _bodies = bodies;
        // one of each lies deep inside a rock from the start, a hand's breadth in size, so that its shader is ready before the first shell
        foreach (var (stone, what, middle) in stones.All) { Of(stone, what, middle); if (_bodies?.Grain(stone) == null && !_over.ContainsKey(what)) { Over(what); AddChild(new MeshInstance3D { Mesh = SpaceStump.Seed(), Position = middle, Scale = Vector3.One * 0.3f, MaterialOverride = _over[what], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); } }

        Of(-1, stones.All.Select(s => s.What).FirstOrDefault(), Vector3.Zero); // nothing drawn stands where the rules end it: as most things of this place

        void Over(SolidKind what) { var m = seen.Dress(new ShaderMaterial { Shader = SpaceLook.Shader("space_scar", what switch { SolidKind.Steel => ["STEEL"], SolidKind.Soil => ["SOIL"], _ => [] }), RenderPriority = 1 }); m.Put("steel", SpaceLook.Noise); _over[what] = m; }
        void Of(int stone, SolidKind what, Vector3 middle)
        {
            var grain = _bodies?.Grain(stone); var look = grain?.Look ?? what switch { SolidKind.Steel => Steel, SolidKind.Soil => Soil, _ => BodyLook.Of(BodyStuff.Stone) }; object key = grain is { } g ? (g.Stuff, g.Look) : what;
            if (!_lumps.TryGetValue(key, out var lumps))
            {
                var stuff = grain?.Stuff ?? what switch { SolidKind.Steel => BodyStuff.Metal, SolidKind.Soil => BodyStuff.Rubble, _ => BodyStuff.Stone }; var form = (what switch { SolidKind.Steel => Plate, SolidKind.Ice => Shard, _ => Lump }).Value;
                var mat = seen.Dress(SpaceBodies.Paint(stuff, look with { Glow = Vector3.Zero, Ember = null, Layers = 0, Tile = 140 }, "STREWN")); var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = form.Mesh, InstanceCount = MostLumps };
                lumps = _lumps[key] = new Lumps { Scale = what == SolidKind.Steel ? 0.01f : 1, Node = new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-Vector3.One * 60000, Vector3.One * 120000), LodBias = 200 } }; AddChild(lumps.Node);
                Put(lumps, new Transform3D(Basis.FromScale(Vector3.One * 0.3f), middle)); Hand(lumps);
            }
            _of[stone] = (what, lumps, what switch { SolidKind.Ice => new(0.40f, 0.53f, 0.60f), SolidKind.Steel => new(0.105f, 0.103f, 0.105f), SolidKind.Soil => new(0.205f, 0.128f, 0.055f), _ => Rich(look.Pale * 1.7f) * (seen.Sun.Colour / Math.Max(seen.Sun.Colour.X, Math.Max(seen.Sun.Colour.Y, seen.Sun.Colour.Z))) });
        }
        // a cloud of dust shows less colour than the stone it comes from: it gets more
        static Vector3 Rich(Vector3 c) { float plain = 0.3f * c.X + 0.6f * c.Y + 0.1f * c.Z; return (Vector3.One * plain).Lerp(c, 1.7f).Clamp(Vector3.One * 0.02f, Vector3.One); }
    }

    /// <summary>What a shell struck there, and the colour of the dust it beats out of it.</summary>
    public (SolidKind What, Vector3 Dust) At(int stone) { var (what, _, dust) = _of[stone]; return (what, dust); }

    /// <summary>How hot a mark still is, so many seconds after the shell: 1 white, 0 cold and black. Ice does not burn: for a moment light stands in it.</summary>
    static float Hot(SolidKind what, float since) => what switch { SolidKind.Ice => Cools(since, 1.3f, 2), SolidKind.Steel => Cools(since, 19, 1.7f), SolidKind.Soil => 0.62f * Cools(since, 8, 1.6f), _ => Cools(since, 14, 1.8f) };
    static float Cools(float since, float takes, float how) => MathF.Pow(Math.Clamp(1 - since / takes, 0, 1), how);

    /// <summary>The marks at this moment. They are cut out beside the game, a little before the shell arrives; when the battle is wound back they are gone again.</summary>
    public void Marks(List<SpaceScars.Scar> all, float t)
    {
        if (all.Count == 0) return; _born.Clear(); foreach (var s in all) if (s.At <= t) _born.Add(s.At); _born.Sort();
        for (int i = 0; i < all.Count; i++)
        {
            if (_marks.Count == i) _marks.Add(new()); var m = _marks[i]; var s = all[i]; if (t < s.At - 3) { if (m.Node != null) m.Node.Visible = false; continue; } m.Piece ??= Task.Run(() => _stones.Cut(s)); if (t < s.At) { if (m.Node != null) m.Node.Visible = false; continue; }
            int newer = _born.BinarySearch(s.At); while (newer + 1 < _born.Count && _born[newer + 1] == s.At) newer++; newer += SpaceScars.Most; float there = newer < _born.Count ? 1 - (t - _born[newer]) / Fades : 1; // so many have come since
            if (there <= 0) { m.Node?.QueueFree(); m.Node = null; continue; }
            if (m.Node == null)
            {
                if (!m.Piece.IsCompleted && t - s.At < 0.3f || m.Piece.Result is not { } made) continue; var grain = _bodies?.Grain(s.Stone); m.Told = new(-1, -1);
                AddChild(m.Node = new MeshInstance3D { Mesh = made.Mesh(), Transform = grain?.Place ?? new Transform3D(Basis.Identity, s.Middle), MaterialOverride = grain?.Mark ?? _over[_of[s.Stone].What], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }); m.Node.SetInstanceShaderParameter(SpaceNames.Of("mark_face"), s.Face);
            }
            m.Node.Visible = true; var now = new Vector2(Hot(_of[s.Stone].What, s.Since(t)), there); if (now.DistanceTo(m.Told) < 0.004f) continue; m.Told = now; m.Node.SetInstanceShaderParameter(SpaceNames.Of("mark_now"), now);
        }
    }

    /// <summary>One lump that broke off there, for this picture. size: half its length in metres.</summary>
    public void Add(int stone, Vector3 at, Basis turned, float size) { var l = _of[stone].Lumps; Put(l, new Transform3D(turned.Scaled(Vector3.One * (size * l.Scale)), at)); }
    static void Put(Lumps l, Transform3D t)
    {
        if (l.Many >= MostLumps) return; int o = l.Many++ * 12; for (int row = 0; row < 3; row++) { l.Buffer[o + row * 4] = t.Basis.X[row]; l.Buffer[o + row * 4 + 1] = t.Basis.Y[row]; l.Buffer[o + row * 4 + 2] = t.Basis.Z[row]; l.Buffer[o + row * 4 + 3] = t.Origin[row]; }
    }
    static void Hand(Lumps l) { l.Node.Visible = l.Many > 0; if (l.Many == 0) return; l.Node.Multimesh.Buffer = l.Buffer; l.Node.Multimesh.VisibleInstanceCount = l.Many; l.Many = 0; }

    bool _any = true;
    /// <summary>All lumps of this picture are there.</summary>
    public void Done() { bool any = _lumps.Values.Any(l => l.Many > 0); if (!any && !_any) return; _any = any; foreach (var l in _lumps.Values) Hand(l); }
}
