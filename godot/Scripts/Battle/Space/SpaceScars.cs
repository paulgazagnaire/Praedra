using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What shells do to the great rocks (order 142): where a shell that misses comes to its end, and the scar it leaves there for the rest of the battle. Only drawn: the rules know nothing of it, no shell is stopped
/// that they let through. A scar is a piece cut out of the rock itself, its own corners and its own light, with a pit and bare stone painted over (space_body, SCAR); it costs its own few dots and nothing else.
/// </summary>
public sealed class SpaceScars
{
    /// <summary>A mark on a rock. At: since when. Stone: which body. Middle and Face: where and which way the stone looks there (metres, on the field). Way: how the shell came. Wide: its radius.</summary>
    public sealed record Scar(int Stone, Vector3 Middle, Vector3 Face, Vector3 Way, float Wide) { public float At { get; set; } }

    /// <summary>A piece cut out of a rock, its corners in the rock's own measure. The mesh is made where the game draws, not beside it.</summary>
    public sealed record Piece(Vector3[] V, Vector3[] N, Color[] C, Vector2[] T, Vector2[] U, int[] Ix)
    {
        public ArrayMesh Mesh()
        {
            var a = HeldLists.New(); a[(int)Godot.Mesh.ArrayType.Vertex] = V; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Color] = C; a[(int)Godot.Mesh.ArrayType.TexUV] = T; a[(int)Godot.Mesh.ArrayType.TexUV2] = U; a[(int)Godot.Mesh.ArrayType.Index] = Ix;
            var m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, a); return m;
        }
    }

    /// <summary>One rock as a shell meets it: the triangles near the height of the ships, each a corner and its two sides, neighbours together in lots of thirty-two with a ball round each lot, so that a shell asks a few hundred of them and not a hundred thousand.</summary>
    sealed record Stone(int Body, Vector3 Middle, float Reach, Vector3[] A, Vector3[] B, Vector3[] C, Vector4[] Lots);
    const int Lot = 32;

    /// <summary>Guns stand at most this far over or under the middle of the greatest ship (metres).</summary>
    const float Level = 260;
    /// <summary>More are not drawn; a second shell on nearly the same spot leaves no second mark.</summary>
    public const int Most = 40; const float Beside = 0.75f, Out = 1.45f; // Out: how far the longest splash of dust runs, in radii (the shader fades it out there)

    readonly SpaceBody[] _bodies; readonly Stone[] _stones;

    /// <summary>Which bodies a shell can mark: the great ones of stone, rubble, metal or ice, not what somebody built.</summary>
    public static bool Marks(SpaceBody b) => b.Skin == null && b.Kind != "small" && b.Form.N != null;

    public SpaceScars(SpaceBody[] bodies)
    {
        _bodies = bodies; var great = Enumerable.Range(0, bodies.Length).Where(i => Marks(bodies[i])).ToArray(); _stones = new Stone[great.Length];
        Parallel.For(0, great.Length, k =>
        {
            var b = bodies[great[k]]; var place = b.Place; var v = new Vector3[b.Form.V.Length]; for (int i = 0; i < v.Length; i++) v[i] = place * b.Form.V[i]; var ix = b.Form.Ix; List<Vector3> p = [], q = [], r = []; Vector3 low = Vector3.One * 1e9f, high = -low;
            for (int t = 0; t < ix.Length; t += 3)
            {
                Vector3 x = v[ix[t]], y = v[ix[t + 1]], z = v[ix[t + 2]]; if (Math.Min(x.Y, Math.Min(y.Y, z.Y)) > Level || Math.Max(x.Y, Math.Max(y.Y, z.Y)) < -Level) continue;
                p.Add(x); q.Add(y - x); r.Add(z - x); low = low.Min(x).Min(y).Min(z); high = high.Max(x).Max(y).Max(z);
            }
            var middle = (low + high) / 2; float cell = Math.Max(20, (high - low).Length() / 24); var where = new long[p.Count]; var order = new int[p.Count]; for (int i = 0; i < p.Count; i++) { var c = (p[i] - low) / cell; where[i] = (long)c.Z << 40 | (long)c.X << 20 | (long)c.Y; order[i] = i; } Array.Sort(where, order);
            Vector3[] One(List<Vector3> l) => order.Select(i => l[i]).ToArray(); Vector3[] a = One(p), sideB = One(q), sideC = One(r); var lots = new Vector4[(a.Length + Lot - 1) / Lot];
            for (int l = 0; l < lots.Length; l++)
            {
                Vector3 lo = Vector3.One * 1e9f, hi = -lo; int end = Math.Min(a.Length, (l + 1) * Lot); for (int i = l * Lot; i < end; i++) { var x = a[i]; var y = x + sideB[i]; var z = x + sideC[i]; lo = lo.Min(x).Min(y).Min(z); hi = hi.Max(x).Max(y).Max(z); }
                var mid = (lo + hi) / 2; float far = 0; for (int i = l * Lot; i < end; i++) far = Math.Max(far, Math.Max(a[i].DistanceSquaredTo(mid), Math.Max((a[i] + sideB[i]).DistanceSquaredTo(mid), (a[i] + sideC[i]).DistanceSquaredTo(mid)))); lots[l] = new Vector4(mid.X, mid.Y, mid.Z, far);
            }
            _stones[k] = new Stone(great[k], middle, p.Count == 0 ? 0 : (high - low).Length() / 2, a, sideB, sideC, lots);
        });
    }

    /// <summary>The first great rock on a way: how far off, which one, and which way it looks there. Null: nothing in the way.</summary>
    public (float Far, int Stone, Vector3 Face)? Meets(Vector3 from, Vector3 way, float most)
    {
        float best = most; int on = -1; var face = Vector3.Zero;
        foreach (var s in _stones)
        {
            var to = s.Middle - from; float along = to.Dot(way); if (along < -s.Reach || along - s.Reach > best || (to - way * along).LengthSquared() > s.Reach * s.Reach) continue;
            for (int l = 0; l < s.Lots.Length; l++)
            {
                var lot = s.Lots[l]; var off = new Vector3(lot.X - from.X, lot.Y - from.Y, lot.Z - from.Z); float by = off.Dot(way); if (off.LengthSquared() - by * by > lot.W) continue;
                for (int i = l * Lot, end = Math.Min(s.A.Length, i + Lot); i < end; i++)
                {
                    var c = s.C[i]; var p = way.Cross(c); var b = s.B[i]; float det = b.Dot(p); if (Math.Abs(det) < 1e-6f) continue; var o = from - s.A[i]; float u = o.Dot(p) / det; if (u < 0 || u > 1) continue;
                    var q = o.Cross(b); float v = way.Dot(q) / det; if (v < 0 || u + v > 1) continue; float far = c.Dot(q) / det; if (far <= 0 || far >= best) continue; best = far; on = s.Body; face = b.Cross(c);
                }
            }
        }
        if (on < 0) return null; face = face.Normalized(); return (best, on, face.Dot(way) > 0 ? -face : face);
    }

    /// <summary>Soot lies wider than bare stone.</summary>
    public float Wider(int stone) => 1 + 0.35f * (_bodies[stone].Look?.Sooty ?? 0);

    /// <summary>Puts a new mark to the others, if there is still room and nothing beside it.</summary>
    public static void Add(List<Scar> all, float at, int stone, Vector3 middle, Vector3 face, Vector3 way, float wide)
    {
        if (all.Find(s => s.Stone == stone && s.Middle.DistanceTo(middle) < Beside * Math.Max(s.Wide, wide)) is { } old) { old.At = Math.Min(old.At, at); return; }
        if (all.Count < Most) all.Add(new Scar(stone, middle, face, way, wide) { At = at });
    }

    /// <summary>The piece of the rock that shows a mark. It says for each corner how far it lies from the middle, in radii of the mark (second half of the first texture place, and the second one).</summary>
    public Piece Cut(Scar s)
    {
        var b = _bodies[s.Stone]; var form = b.Form; var place = b.Place; float far = s.Wide * Out, near = far * far; var ahead = s.Way - s.Face * s.Way.Dot(s.Face); float slant = ahead.Length(); ahead = slant > 0.05f ? ahead / slant : Vector3.Zero; /* a shell that comes aslant throws the dust on ahead of it */ var own = new Dictionary<int, int>(); List<Vector3> v = [], n = []; List<Color> c = []; List<Vector2> t = [], u = []; var ix = new List<int>(); var back = place.AffineInverse() * s.Middle; float reach = far / Math.Max(1e-3f, Math.Min(place.Basis.X.Length(), Math.Min(place.Basis.Y.Length(), place.Basis.Z.Length()))); reach *= reach;
        int Corner(int i) { if (own.TryGetValue(i, out int k)) return k; var d = (place * form.V[i] - s.Middle) / s.Wide; float on = d.Dot(ahead); d -= ahead * on * (1 - 1 / (1 + (on > 0 ? 1.1f : 0.2f) * slant)); v.Add(form.V[i]); n.Add(form.N[i]); c.Add(form.C[i]); t.Add(new Vector2(form.Hot?[i].X ?? 0, d.X)); u.Add(new Vector2(d.Y, d.Z)); return own[i] = v.Count - 1; }
        for (int k = 0; k < form.Ix.Length; k += 3)
        {
            int i = form.Ix[k], j = form.Ix[k + 1], l = form.Ix[k + 2]; if (form.V[i].DistanceSquaredTo(back) > reach && form.V[j].DistanceSquaredTo(back) > reach && form.V[l].DistanceSquaredTo(back) > reach) continue;
            if ((place * form.V[i]).DistanceSquaredTo(s.Middle) > near && (place * form.V[j]).DistanceSquaredTo(s.Middle) > near && (place * form.V[l]).DistanceSquaredTo(s.Middle) > near) continue; ix.Add(Corner(i)); ix.Add(Corner(j)); ix.Add(Corner(l));
        }
        return ix.Count == 0 ? null : new Piece(v.ToArray(), n.ToArray(), c.ToArray(), t.ToArray(), u.ToArray(), ix.ToArray());
    }
}
