using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What a shell meets that is no ship; each looks its own way when it is struck (order 164). Steel: what somebody built, and the hulls of old wrecks. Soil: the ground of a broken world, with its fields.</summary>
public enum SolidKind { Stone, Ice, Steel, Soil }

/// <summary>
/// What shells do to everything solid that is no ship (orders 142 and 164): where a shell that misses comes to its end, and the scar it leaves there. Only drawn: the rules know nothing of it, no shell is stopped
/// that they let through. A scar is a piece cut out of the thing itself. Stone and ice are drawn once more there, their own corners and their own light, with a pit painted in (space_body, SCAR); on everything that
/// has a skin of its own lies a piece of soot and glow (space_scar). It costs its own few dots and nothing else.
/// </summary>
public sealed class SpaceScars
{
    /// <summary>A mark on a rock. At: since when. Stone: which body. Middle and Face: where and which way the stone looks there (metres, on the field). Way: how the shell came. Wide: its radius.</summary>
    public sealed record Scar(int Stone, Vector3 Middle, Vector3 Face, Vector3 Way, float Wide)
    {
        public float At { get; set; }
        /// <summary>When shells struck there: each heats it again.</summary>
        public List<float> Blows { get; } = [];
        /// <summary>How long ago the newest of them was, at this moment.</summary>
        public float Since(float t) { float newest = At; foreach (float b in Blows) if (b <= t) newest = Math.Max(newest, b); return t - newest; }
    }

    /// <summary>A piece cut out of a rock, its corners in the rock's own measure. The mesh is made where the game draws, not beside it.</summary>
    public sealed record Piece(Vector3[] V, Vector3[] N, Color[] C, Vector2[] T, Vector2[] U, int[] Ix)
    {
        public ArrayMesh Mesh()
        {
            var a = HeldLists.New(); a[(int)Godot.Mesh.ArrayType.Vertex] = V; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Color] = C; a[(int)Godot.Mesh.ArrayType.TexUV] = T; a[(int)Godot.Mesh.ArrayType.TexUV2] = U; a[(int)Godot.Mesh.ArrayType.Index] = Ix;
            var m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, a); return m;
        }
    }

    /// <summary>Something solid that is no body of the place: a rock of The Shallows, a part of an old wreck. Corners: three for each triangle, on the field (metres).</summary>
    public sealed record Thing(SolidKind What, Vector3[] Corners);

    /// <summary>One rock as a shell meets it: the triangles near the height of the ships, each a corner and its two sides, neighbours together in lots of thirty-two with a ball round each lot, so that a shell asks a few hundred of them and not a hundred thousand.</summary>
    sealed record Stone(int Body, SolidKind What, Vector3 Middle, float Reach, Vector3[] A, Vector3[] B, Vector3[] C, Vector4[] Lots);
    const int Lot = 32;

    /// <summary>Guns stand at most this far over or under the middle of the greatest ship (metres).</summary>
    const float Level = 260;
    /// <summary>So many are drawn at once: when one more comes, the oldest fades away (order 164). A second shell on nearly the same spot leaves no second mark, it heats the first one again.</summary>
    public const int Most = 40; const float Beside = 0.75f, Out = 1.45f; // Out: how far the longest splash of dust runs, in radii (the shader fades it out there)

    readonly SpaceBody[] _bodies; readonly Stone[] _stones;

    /// <summary>Whether its mark is drawn with the grain of the stone itself; what somebody built has a skin of its own.</summary>
    public static bool Grained(SpaceBody b) => b.Skin == null;
    static SolidKind Is(SpaceBody b) => b.Stuff switch { BodyStuff.Ice => SolidKind.Ice, BodyStuff.Metal => SolidKind.Steel, BodyStuff.Crust when b.Skin != null => SolidKind.Soil, _ => SolidKind.Stone };

    public SpaceScars(SpaceBody[] bodies)
    {
        _bodies = bodies; _stones = new Stone[bodies.Length];
        Parallel.For(0, bodies.Length, k => { var b = bodies[k]; var place = b.Place; var v = new Vector3[b.Form.V.Length]; for (int i = 0; i < v.Length; i++) v[i] = place * b.Form.V[i]; _stones[k] = Lay(k, Is(b), v, b.Form.Ix); });
    }

    SpaceScars(SpaceScars old, Thing[] more)
    {
        _bodies = old._bodies; _stones = [.. old._stones, .. new Stone[more.Length]]; int first = old._stones.Length; Parallel.For(0, more.Length, k => _stones[first + k] = Lay(_bodies.Length + k, more[k].What, more[k].Corners, null));
    }
    /// <summary>The same, and what else a shell can meet in this battle.</summary>
    public SpaceScars With(IEnumerable<Thing> more) { var all = more.ToArray(); return all.Length == 0 ? this : new(this, all); }

    /// <summary>What there is to strike, each with one place inside it and its number.</summary>
    public IEnumerable<(int Stone, SolidKind What, Vector3 Middle)> All => _stones.Select(s => (s.Body, s.What, s.Middle));
    /// <summary>What it is made of. Below 0: nobody knows.</summary>
    public SolidKind What(int stone) => stone < 0 ? SolidKind.Stone : _stones[stone].What;

    /// <summary>The widest mark it can carry, its radius in metres: on a small rock no more than a third of what one sees of it.</summary>
    public float Fits(int stone) => Math.Max(24, _stones[stone].Reach * 0.36f);

    static Stone Lay(int body, SolidKind what, Vector3[] v, int[] ix)
    {
        List<Vector3> p = [], q = [], r = []; Vector3 low = Vector3.One * 1e9f, high = -low; int n = ix?.Length ?? v.Length;
        for (int t = 0; t + 2 < n; t += 3)
        {
            Vector3 x = v[ix?[t] ?? t], y = v[ix?[t + 1] ?? t + 1], z = v[ix?[t + 2] ?? t + 2]; if (Math.Min(x.Y, Math.Min(y.Y, z.Y)) > Level || Math.Max(x.Y, Math.Max(y.Y, z.Y)) < -Level) continue;
            p.Add(x); q.Add(y - x); r.Add(z - x); low = low.Min(x).Min(y).Min(z); high = high.Max(x).Max(y).Max(z);
        }
        var middle = (low + high) / 2; float cell = Math.Max(20, (high - low).Length() / 24); var where = new long[p.Count]; var order = new int[p.Count]; for (int i = 0; i < p.Count; i++) { var c = (p[i] - low) / cell; where[i] = (long)c.Z << 40 | (long)c.X << 20 | (long)c.Y; order[i] = i; } Array.Sort(where, order);
        Vector3[] One(List<Vector3> l) => order.Select(i => l[i]).ToArray(); Vector3[] a = One(p), sideB = One(q), sideC = One(r); var lots = new Vector4[(a.Length + Lot - 1) / Lot];
        for (int l = 0; l < lots.Length; l++)
        {
            Vector3 lo = Vector3.One * 1e9f, hi = -lo; int end = Math.Min(a.Length, (l + 1) * Lot); for (int i = l * Lot; i < end; i++) { var x = a[i]; var y = x + sideB[i]; var z = x + sideC[i]; lo = lo.Min(x).Min(y).Min(z); hi = hi.Max(x).Max(y).Max(z); }
            var mid = (lo + hi) / 2; float far = 0; for (int i = l * Lot; i < end; i++) far = Math.Max(far, Math.Max(a[i].DistanceSquaredTo(mid), Math.Max((a[i] + sideB[i]).DistanceSquaredTo(mid), (a[i] + sideC[i]).DistanceSquaredTo(mid)))); lots[l] = new Vector4(mid.X, mid.Y, mid.Z, far);
        }
        return new Stone(body, what, middle, p.Count == 0 ? 0 : (high - low).Length() / 2, a, sideB, sideC, lots);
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

    /// <summary>The nearest spot of anything solid, on which one, and which way it looks there. Null: nothing so near.</summary>
    public (Vector3 Spot, int Stone, Vector3 Face)? Near(Vector3 p, float most)
    {
        int on = -1; Vector3 spot = default, face = default;
        foreach (var s in _stones)
        {
            if (s.Middle.DistanceTo(p) > s.Reach + most) continue;
            for (int l = 0; l < s.Lots.Length; l++)
            {
                var lot = s.Lots[l]; float reach = most + MathF.Sqrt(lot.W); if (new Vector3(lot.X, lot.Y, lot.Z).DistanceSquaredTo(p) > reach * reach) continue;
                for (int i = l * Lot, end = Math.Min(s.A.Length, i + Lot); i < end; i++) { var q = On(p - s.A[i], s.B[i], s.C[i]) + s.A[i]; float far = q.DistanceTo(p); if (far >= most) continue; most = far; on = s.Body; spot = q; face = s.B[i].Cross(s.C[i]); }
            }
        }
        if (on < 0) return null; face = face.Normalized(); return (spot, on, face.Dot(p - spot) < 0 ? -face : face);
        // the nearest place of a triangle from the corner 0 with the sides b and c
        static Vector3 On(Vector3 p, Vector3 b, Vector3 c)
        {
            float bb = b.Dot(b), bc = b.Dot(c), cc = c.Dot(c), pb = p.Dot(b), pc = p.Dot(c), all = bb * cc - bc * bc; if (all < 1e-6f) return default; float u = (cc * pb - bc * pc) / all, v = (bb * pc - bc * pb) / all; if (u >= 0 && v >= 0 && u + v <= 1) return b * u + c * v;
            var best = Side(p, default, b); foreach (var q in new[] { Side(p, default, c), Side(p, b, c) }) if (q.DistanceSquaredTo(p) < best.DistanceSquaredTo(p)) best = q; return best;
        }
        static Vector3 Side(Vector3 p, Vector3 a, Vector3 b) { var way = b - a; return a + way * Math.Clamp((p - a).Dot(way) / Math.Max(1e-6f, way.LengthSquared()), 0, 1); }
    }

    /// <summary>Puts a new mark to the others, if there is nothing beside it.</summary>
    public static void Add(List<Scar> all, float at, int stone, Vector3 middle, Vector3 face, Vector3 way, float wide)
    {
        if (all.Find(s => s.Stone == stone && s.Middle.DistanceTo(middle) < Beside * Math.Max(s.Wide, wide)) is { } old) { old.At = Math.Min(old.At, at); old.Blows.Add(at); return; }
        all.Add(new Scar(stone, middle, face, way, wide) { At = at });
    }

    /// <summary>The piece of the rock that shows a mark. It says for each corner how far it lies from the middle, in radii of the mark (second half of the first texture place, and the second one).</summary>
    public Piece Cut(Scar s)
    {
        if (s.Stone >= _bodies.Length || !Grained(_bodies[s.Stone])) return Lies(s); var b = _bodies[s.Stone]; var form = b.Form; var place = b.Place; float far = s.Wide * Out, near = far * far; var ahead = s.Way - s.Face * s.Way.Dot(s.Face); float slant = ahead.Length(); ahead = slant > 0.05f ? ahead / slant : Vector3.Zero; /* a shell that comes aslant throws the dust on ahead of it */ var own = new Dictionary<int, int>(); List<Vector3> v = [], n = []; List<Color> c = []; List<Vector2> t = [], u = []; var ix = new List<int>(); var back = place.AffineInverse() * s.Middle; float reach = far / Math.Max(1e-3f, Math.Min(place.Basis.X.Length(), Math.Min(place.Basis.Y.Length(), place.Basis.Z.Length()))); reach *= reach;
        int Corner(int i) { if (own.TryGetValue(i, out int k)) return k; var d = (place * form.V[i] - s.Middle) / s.Wide; float on = d.Dot(ahead); d -= ahead * on * (1 - 1 / (1 + (on > 0 ? 1.1f : 0.2f) * slant)); v.Add(form.V[i]); n.Add(form.N[i]); c.Add(form.C[i]); t.Add(new Vector2(form.Hot?[i].X ?? 0, d.X)); u.Add(new Vector2(d.Y, d.Z)); return own[i] = v.Count - 1; }
        for (int k = 0; k < form.Ix.Length; k += 3)
        {
            int i = form.Ix[k], j = form.Ix[k + 1], l = form.Ix[k + 2]; if (form.V[i].DistanceSquaredTo(back) > reach && form.V[j].DistanceSquaredTo(back) > reach && form.V[l].DistanceSquaredTo(back) > reach) continue;
            if ((place * form.V[i]).DistanceSquaredTo(s.Middle) > near && (place * form.V[j]).DistanceSquaredTo(s.Middle) > near && (place * form.V[l]).DistanceSquaredTo(s.Middle) > near) continue; ix.Add(Corner(i)); ix.Add(Corner(j)); ix.Add(Corner(l));
        }
        return ix.Count == 0 ? null : new Piece(v.ToArray(), n.ToArray(), c.ToArray(), t.ToArray(), u.ToArray(), ix.ToArray());
    }

    /// <summary>The same for what has a skin of its own, a hull or a wall or a field: only where it lies, in metres from the middle of the mark. Its plates can be far greater than the mark.</summary>
    Piece Lies(Scar s)
    {
        float far = s.Wide * Out; List<Vector3> v = [], n = []; List<Vector2> t = [], u = []; var stone = _stones[s.Stone];
        for (int l = 0; l < stone.Lots.Length; l++)
        {
            var lot = stone.Lots[l]; float reach = far + MathF.Sqrt(lot.W); if (new Vector3(lot.X, lot.Y, lot.Z).DistanceSquaredTo(s.Middle) > reach * reach) continue;
            for (int i = l * Lot, end = Math.Min(stone.A.Length, i + Lot); i < end; i++)
            {
                Vector3 a = stone.A[i] - s.Middle, b = a + stone.B[i], c = a + stone.C[i]; var face = stone.B[i].Cross(stone.C[i]).Normalized(); if (Math.Abs(face.Dot(a)) > far || Off(a.X, b.X, c.X) || Off(a.Y, b.Y, c.Y) || Off(a.Z, b.Z, c.Z)) continue;
                foreach (var p in new[] { a, b, c }) { v.Add(p); n.Add(face); t.Add(new Vector2(0, p.X / s.Wide)); u.Add(new Vector2(p.Y, p.Z) / s.Wide); }
            }
        }
        return v.Count == 0 ? null : new Piece([.. v], [.. n], new Color[v.Count], [.. t], [.. u], [.. Enumerable.Range(0, v.Count)]);
        bool Off(float a, float b, float c) => Math.Min(a, Math.Min(b, c)) > far || Math.Max(a, Math.Max(b, c)) < -far;
    }
}
