using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A building set for things that somebody built: plates, beams, trusses, pipes, tanks, cables, containers, lamps. Everything of one wreck or one dock goes into one mesh with one
/// material (space_built.gdshader). Lengths in metres, screens only. At the end <see cref="Finish"/> works out how much of the sky every corner sees, once, so that the inside of a
/// hull is dark and a rib stands off the plate behind it.
/// </summary>
public sealed class SpaceKit
{
    /// <summary>What a part is painted and what has happened to it. Rust: how much of it the years have eaten; Burnt: black from fire; Glow: it shines by itself (a lamp, embers); Plate: how strongly plates and seams show on it.</summary>
    public readonly record struct Paint(Color Colour, float Rust = 0.4f, float Burnt = 0, float Glow = 0, float Plate = 1)
    {
        public Paint(float r, float g, float b, float rust = 0.4f) : this(new Color(r, g, b), rust) { }
    }

    readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<Vector2> _uv = new(), _uv2 = new(); readonly List<byte> _x = new(); readonly List<int> _i = new();
    readonly List<SpaceLit> _lit = new();
    /// <summary>A welder at work: a flame that comes and goes (it is only seen where a place asks for the lamps of the thing, <see cref="SpaceGlow.Lamps"/>).</summary>
    public void Weld(Vector3 at, float size = 7) => _lit.Add(new SpaceLit(At * at, new Vector3(1.5f, 1.65f, 1.9f), size, 2));
    /// <summary>The glow over a slow fire, seen like the welders.</summary>
    public void Burn(Vector3 at, float size, Color colour) => _lit.Add(new SpaceLit(At * at, new Vector3(colour.R, colour.G, colour.B), size, -1));
    readonly Func<double> _rng; int _part; readonly List<(Vector3 At, Vector3 To, Vector3 Colour, float Far, bool Fire)> _lights = new();
    /// <summary>Where the next parts go: the kit's own axes to the thing's.</summary>
    public Transform3D At = Transform3D.Identity;
    /// <summary>For a thing that is only ever seen from far away: a face narrower than this many metres is left out, unless it shines.</summary>
    public float Least;
    /// <summary>How long a piece of a long face may be, in metres. A huge thing far away needs no pieces of 75 m: the 25 heads of the lifts on Charter's ring had 350,000 triangles of them.</summary>
    public float Pieces = 75;
    public SpaceKit(int seed) => _rng = SpaceLook.Rng(seed);
    public float R() => (float)_rng();
    public float R(float a, float b) => a + (b - a) * (float)_rng();
    public bool Chance(float p) => _rng() < p;
    public int Triangles => _i.Count / 3;

    // ---------------------------------------------------------------- faces

    /// <summary>One flat face with four corners, clockwise seen from outside or not: it turns itself so that it looks along "to". wide, high: its size for the wear along its edges; 0: no wear.</summary>
    public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 to, Paint p, bool worn = true)
    {
        a = At * a; b = At * b; c = At * c; d = At * d; to = At.Basis * to; var n = (b - a).Cross(c - a); if (n.LengthSquared() < 1e-6f) n = (c - a).Cross(d - a); float len = n.Length(); if (len < 1e-4f) return; n /= len; if (n.Dot(to) < 0) n = -n; else (b, d) = (d, b); // Godot's front faces run clockwise
        float wide = (a.DistanceTo(b) + d.DistanceTo(c)) / 2, high = (a.DistanceTo(d) + b.DistanceTo(c)) / 2; var size = worn ? new Vector2(wide, high) : new Vector2(1e4f, 1e4f); var off = worn ? Vector2.Zero : new Vector2(5e3f, 5e3f);
        if (Math.Min(wide, high) < Least && p.Glow <= 0) return; float most = Least > 0 ? Pieces * 2 : Pieces;
        int nx = (int)(wide / most) + 1, ny = (int)(high / most) + 1, k = _v.Count; // a long face is cut into pieces: light and dark are known at its corners only
        for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) { float fx = x / (float)nx, fy = y / (float)ny; _v.Add(a.Lerp(b, fx).Lerp(d.Lerp(c, fx), fy)); _uv.Add(off + new Vector2(wide * fx, high * fy)); _n.Add(n); _c.Add(p.Colour); _uv2.Add(size); Mark(p); }
        for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) { int q = k + y * (nx + 1) + x, r = q + nx + 1; _i.Add(q); _i.Add(q + 1); _i.Add(r + 1); _i.Add(q); _i.Add(r + 1); _i.Add(r); }
    }
    /// <summary>A corner with a direction of its own (round things).</summary>
    int Corner(Vector3 a, Vector3 n, Vector2 uv, Vector2 size, Paint p) { _v.Add(At * a); _n.Add((At.Basis * n).Normalized()); _uv.Add(uv); _uv2.Add(size); _c.Add(p.Colour); Mark(p); return _v.Count - 1; }
    void Mark(Paint p) { byte B(float v) => (byte)Math.Clamp((int)(v * 255 + 0.5f), 0, 255); _x.Add(B(p.Rust)); _x.Add(B(p.Burnt)); _x.Add(B(p.Glow)); _x.Add((byte)((_part * 97 & 127) + (p.Plate > 0.5f ? 128 : 0))); }

    /// <summary>A new part: it gets a shade of its own.</summary>
    public SpaceKit Part() { _part++; return this; }

    /// <summary>A block: its middle, its axes and half its size along each.</summary>
    public void Block(Vector3 mid, Vector3 x, Vector3 y, Vector3 z, Vector3 half, Paint p, int without = 0)
    {
        _part++; x *= half.X; y *= half.Y; z *= half.Z;
        void Side(Vector3 o, Vector3 u, Vector3 w) => Face(mid + o - u - w, mid + o + u - w, mid + o + u + w, mid + o - u + w, o, p);
        if ((without & 1) == 0) Side(x, z, y); if ((without & 2) == 0) Side(-x, z, y); if ((without & 4) == 0) Side(y, x, z); if ((without & 8) == 0) Side(-y, x, z); if ((without & 16) == 0) Side(z, x, y); if ((without & 32) == 0) Side(-z, x, y);
    }
    public void Block(Vector3 mid, Vector3 size, Paint p, int without = 0) => Block(mid, Vector3.Right, Vector3.Up, Vector3.Back, size / 2, p, without);
    /// <summary>A block whose top is smaller than its foot: towers, housings, armour with slanted sides.</summary>
    public void Wedge(Vector3 foot, Vector3 size, Vector2 top, Paint p)
    {
        _part++; Vector3 C(float x, float y, float z) => foot + new Vector3(x * size.X / 2 * (y > 0 ? top.X : 1), y * size.Y, z * size.Z / 2 * (y > 0 ? top.Y : 1));
        Face(C(-1, 1, -1), C(1, 1, -1), C(1, 1, 1), C(-1, 1, 1), Vector3.Up, p);
        foreach (int s in new[] { -1, 1 }) { Face(C(s, 0, -1), C(s, 0, 1), C(s, 1, 1), C(s, 1, -1), new Vector3(s, 0.01f, 0), p); Face(C(-1, 0, s), C(1, 0, s), C(1, 1, s), C(-1, 1, s), new Vector3(0, 0.01f, s), p); }
    }

    /// <summary>A beam from a to b. up: which way its high side stands.</summary>
    public void Beam(Vector3 a, Vector3 b, float wide, float high, Vector3 up, Paint p, bool ends = true)
    {
        var z = b - a; float len = z.Length(); if (len < 0.5f) return; z /= len; var x = up.Cross(z); if (x.LengthSquared() < 1e-4f) x = Vector3.Right.Cross(z); if (x.LengthSquared() < 1e-4f) x = Vector3.Up.Cross(z); x = x.Normalized(); var y = z.Cross(x);
        Block((a + b) / 2, x, y, z, new Vector3(wide / 2, high / 2, len / 2), p, ends ? 0 : 48);
    }

    /// <summary>A round pipe, a mast, a tank's body. r1: its other end's radius.</summary>
    public void Pipe(Vector3 a, Vector3 b, float r, Paint p, int sides = 8, float r1 = -1, bool ends = true, bool inside = false)
    {
        _part++; if (r1 < 0) r1 = r; if (Math.Max(r, r1) * 2 < Least && p.Glow <= 0) return; var z = (b - a).Normalized(); var x = MathF.Abs(z.Y) < 0.9f ? Vector3.Up.Cross(z).Normalized() : Vector3.Right.Cross(z).Normalized(); var y = z.Cross(x); float len = a.DistanceTo(b), round = Mathf.Tau * Math.Max(r, r1); int k = _v.Count; float turn = inside ? -1 : 1, slope = (r - r1) / Math.Max(len, 0.1f);
        for (int i = 0; i <= sides; i++) { float w = i * Mathf.Tau / sides; var d = x * MathF.Cos(w) + y * MathF.Sin(w); var n = (d + z * slope) * turn; Corner(a + d * r, n, new Vector2(i * round / sides, 0), new Vector2(1e4f, len), p); Corner(b + d * r1, n, new Vector2(i * round / sides, len), new Vector2(1e4f, len), p); }
        for (int i = 0; i < sides; i++) { int q = k + i * 2; if (inside) _i.AddRange([q, q + 3, q + 1, q, q + 2, q + 3]); else _i.AddRange([q, q + 1, q + 3, q, q + 3, q + 2]); }
        if (ends) { Cap(a, -z, x, y, r, p, sides); Cap(b, z, x, y, r1, p, sides); }
    }
    void Cap(Vector3 at, Vector3 n, Vector3 x, Vector3 y, float r, Paint p, int sides)
    {
        if (r < 0.1f) return; int k = Corner(at, n, new Vector2(r, r), new Vector2(1e4f, 1e4f), p); for (int i = 0; i <= sides; i++) { float w = i * Mathf.Tau / sides; Corner(at + (x * MathF.Cos(w) + y * MathF.Sin(w)) * r, n, new Vector2(r, r) * (1 + MathF.Cos(w)), new Vector2(1e4f, 1e4f), p); }
        bool turn = x.Cross(y).Dot(n) > 0; for (int i = 1; i <= sides; i++) { _i.Add(k); if (turn) { _i.Add(k + i + 1); _i.Add(k + i); } else { _i.Add(k + i); _i.Add(k + i + 1); } }
    }
    /// <summary>A round tank with domed ends and bands around it.</summary>
    public void Tank(Vector3 a, Vector3 b, float r, Paint p, Paint band)
    {
        var z = (b - a).Normalized(); int sides = 18; Pipe(a, b, r, p, sides, -1, false);
        foreach (var (e, d) in new[] { (a, -z), (b, z) }) { Pipe(e, e + d * r * 0.38f, r, p, sides, r * 0.80f, false); Pipe(e + d * r * 0.38f, e + d * r * 0.58f, r * 0.80f, p, sides, r * 0.35f, true); }
        float len = a.DistanceTo(b); int n = Math.Max(2, (int)(len / (r * 0.9f))); for (int i = 0; i <= n; i++) { var m = a.Lerp(b, i / (float)n); Pipe(m - z * r * 0.05f, m + z * r * 0.05f, r * 1.045f, band, sides); }
    }

    /// <summary>A lattice girder: four long beams, posts and slants. wide, high: across; bays along it.</summary>
    public void Truss(Vector3 a, Vector3 b, float wide, float high, Vector3 up, float bar, Paint p, int bays = 0)
    {
        var z = b - a; float len = z.Length(); z /= len; var x = up.Cross(z).Normalized(); var y = z.Cross(x); if (bays == 0) bays = Math.Max(1, (int)MathF.Round(len / Math.Max(wide, high)));
        Vector3 C(int s, int t, float f) => a + z * (len * f) + x * (s * wide / 2) + y * (t * high / 2);
        foreach (int s in new[] { -1, 1 }) foreach (int t in new[] { -1, 1 }) Beam(C(s, t, 0), C(s, t, 1), bar * 1.5f, bar * 1.5f, y, p);
        for (int i = 0; i <= bays; i++)
        {
            float f = i / (float)bays, g = (i + 1) / (float)bays; foreach (int s in new[] { -1, 1 }) { Beam(C(s, -1, f), C(s, 1, f), bar, bar, z, p, false); Beam(C(-1, s, f), C(1, s, f), bar, bar, z, p, false); }
            if (i == bays) break; int o = i % 2 * 2 - 1; foreach (int s in new[] { -1, 1 }) { Beam(C(s, -o, f), C(s, o, g), bar * 0.8f, bar * 0.8f, x, p, false); Beam(C(-o, s, f), C(o, s, g), bar * 0.8f, bar * 0.8f, y, p, false); }
        }
    }

    /// <summary>A cable that hangs or drifts: from a to b, pulled out of the straight line by "bow" in its middle.</summary>
    public void Cable(Vector3 a, Vector3 b, Vector3 bow, float r, Paint p, int pieces = 10)
    {
        Vector3 On(float f) => a.Lerp(b, f) + bow * (4 * f * (1 - f)) + bow.Cross(b - a).Normalized() * (MathF.Sin(f * 7) * bow.Length() * 0.12f); _part++;
        for (int i = 0; i < pieces; i++) { Vector3 q = On(i / (float)pieces), w = On((i + 1f) / pieces); _part--; Pipe(q, w, r, p, 5, -1, false); }
    }

    /// <summary>A work lamp: a small bright box in a dark frame. to: where it shines.</summary>
    public void Lamp(Vector3 at, Vector3 to, float size, Color colour, float strong = 1)
    {
        to = to.Normalized(); bool signal = colour.G < 0.3f; _lit.Add(new SpaceLit(At * (at + to * size * 0.15f), new Vector3(colour.R, colour.G, colour.B) * strong, size, signal ? 0.05f + 0.9f * SpaceLook.Hash(_lit.Count, (int)at.X, (int)at.Z) : 0)); var x = MathF.Abs(to.Y) < 0.9f ? Vector3.Up.Cross(to).Normalized() : Vector3.Right; var y = to.Cross(x); var dark = new Paint(0.02f, 0.02f, 0.022f, 0.1f);
        Block(at - to * size * 0.3f, x, y, to, new Vector3(0.62f, 0.62f, 0.3f) * size, dark, 16); Block(at + to * size * 0.02f, x, y, to, new Vector3(0.5f, 0.5f, 0.08f) * size, new Paint(colour, 0, 0, strong, 0), 32);
    }

    /// <summary>Light that falls on the thing itself, worked out once with everything that stands in its way. to: where it shines (a wide cone); zero: all round. far: metres until nothing of it is left. fire: it flickers slowly, and what it falls on glows.</summary>
    public void Shine(Vector3 at, Vector3 to, Color colour, float strong, float far, bool fire = false) => _lights.Add((At * at, to == Vector3.Zero ? to : (At.Basis * to).Normalized(), new Vector3(colour.R, colour.G, colour.B) * strong, far, fire));

    /// <summary>A ship's container: long box with corner posts and ribs on its sides.</summary>
    public void Container(Vector3 mid, Vector3 along, Vector3 up, Vector3 size, Paint p, bool plain = false)
    {
        var x = up.Cross(along).Normalized(); var h = size / 2; Block(mid, x, up, along, new Vector3(h.X * 0.94f, h.Y * 0.94f, h.Z * 0.985f), p); var frame = p with { Colour = p.Colour * 0.62f, Plate = 0 }; float t = size.Y * 0.09f; if (plain) { foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) Beam(mid + x * s * h.X + along * e * h.Z - up * h.Y, mid + x * s * h.X + along * e * h.Z + up * h.Y, t, t, x, frame, false); return; }
        foreach (int s in new[] { -1, 1 }) foreach (int e in new[] { -1, 1 }) { Beam(mid + x * s * h.X + along * e * h.Z - up * h.Y, mid + x * s * h.X + along * e * h.Z + up * h.Y, t, t, x, frame, false); Beam(mid + x * s * h.X + up * e * h.Y - along * h.Z, mid + x * s * h.X + up * e * h.Y + along * h.Z, t, t, up, frame, false); }
        int n = (int)(size.Z / size.Y * 1.5f); for (int i = 1; i < n; i++) { var q = mid + along * (size.Z * (i / (float)n - 0.5f)); Block(q + up * h.Y * 0.95f, x, up, along, new Vector3(h.X * 0.92f, t * 0.35f, t * 0.3f), frame, 8); }
    }

    // ---------------------------------------------------------------- the finished mesh

    /// <summary>How much of the sky every corner sees (0 to 1), from a coarse block model of the thing itself. cell: how coarse, metres.</summary>
    float[] Openness(byte[] lamps)
    {
        Vector3 lo = Vector3.One * 1e9f, hi = -lo; foreach (var p in _v) { lo = lo.Min(p); hi = hi.Max(p); } var size = hi - lo; float c = Math.Max(4.5f, MathF.Pow(size.X * size.Y * size.Z / 14e6f, 1 / 3f)); lo -= Vector3.One * c * 2; int nx = (int)(size.X / c) + 5, ny = (int)(size.Y / c) + 5, nz = (int)(size.Z / c) + 5; var full = new byte[nx * ny * nz];
        Parallel.For(0, _i.Count / 3, t =>
        {
            Vector3 a = _v[_i[t * 3]], u = _v[_i[t * 3 + 1]] - a, w = _v[_i[t * 3 + 2]] - a; int m = Math.Min(200, (int)(Math.Max(u.Length(), Math.Max(w.Length(), (u - w).Length())) / (c * 0.7f)) + 1);
            for (int i = 0; i <= m; i++) for (int j = 0; j <= m - i; j++) { var p = (a + u * (i / (float)m) + w * (j / (float)m) - lo) / c; full[((int)p.Z * ny + (int)p.Y) * nx + (int)p.X] = 1; }
        });
        const int Rays = 40; var way = new Vector3[Rays]; for (int i = 0; i < Rays; i++) { float z = 1 - (i + 0.5f) / Rays * 2, w = i * 2.39996f, q = MathF.Sqrt(1 - z * z); way[i] = new Vector3(q * MathF.Cos(w), z, q * MathF.Sin(w)); }
        var open = new float[_v.Count]; float far = Math.Clamp(size.Length() * 0.12f, 60, 260);
        Parallel.For(0, _v.Count, i =>
        {
            var n = _n[i]; var from = _v[i] + n * c * 1.45f - lo; float sum = 0, all = 0; int tries = 0; bool Full(Vector3 p) { p /= c; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z; return p.X >= 0 && p.Y >= 0 && p.Z >= 0 && x < nx && y < ny && z < nz && full[(z * ny + y) * nx + x] != 0; }
            while (tries < 3 && Full(from)) { from += n * c * 0.8f; tries++; } // a corner that sticks in its neighbour looks from just outside of it
            foreach (var d in way)
            {
                float k = d.Dot(n); if (k < 0.08f) continue; all += k; float seen = 1;
                for (float s = 0; s < far; s += Math.Max(c * 0.8f, s * 0.22f)) { var p = (from + d * s) / c; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z; if (p.X < 0 || p.Y < 0 || p.Z < 0 || x >= nx || y >= ny || z >= nz) break; if (full[(z * ny + y) * nx + x] != 0) { seen = 0.75f * s / far; break; } }
                sum += k * seen;
            }
            open[i] = tries == 3 ? 0.3f : all > 0 ? sum / all : 1; if (_lights.Count == 0) return; Vector3 light = default, me = _v[i]; float burns = 0;
            foreach (var (at, to, colour, reach, fire) in _lights)
            {
                var d = at - me; float l = d.Length(); if (l > reach || l < 0.1f) continue; d /= l; float k = d.Dot(n) * 0.9f + 0.1f; if (k <= 0) continue; if (to != Vector3.Zero) k *= Mathf.SmoothStep(0.05f, 0.75f, -d.Dot(to)); float f = 1 - l / reach; k *= f * f / (0.12f + l / reach * 1.4f); if (k < 0.002f) continue; bool hidden = false;
                for (float s = c * 0.5f; s < l - c * 3.2f; s += c * 0.9f) { var p = (from + d * s) / c; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z; if (p.X < 0 || p.Y < 0 || p.Z < 0 || x >= nx || y >= ny || z >= nz) break; if (full[(z * ny + y) * nx + x] != 0) { hidden = true; break; } }
                if (hidden) continue; light += colour * k; if (fire) burns += colour.X * k;
            }
            lamps[i * 4] = Root(light.X); lamps[i * 4 + 1] = Root(light.Y); lamps[i * 4 + 2] = Root(light.Z); lamps[i * 4 + 3] = (byte)(light.X > 0 ? 255 * burns / light.X : 0); static byte Root(float v) => (byte)Math.Clamp((int)(MathF.Sqrt(v / 8) * 255 + 0.5f), 0, 255); // space_built squares it again, times 8
        });
        return open;
    }

    public ArrayMesh Finish(bool shaded = true)
    {
        var lamps = new byte[_v.Count * 4]; var open = shaded && _v.Count > 0 ? Openness(lamps) : null; var c = _c.ToArray(); if (open != null) for (int i = 0; i < c.Length; i++) c[i].A = MathF.Pow(Math.Clamp(open[i] * 1.12f, 0, 1), 1.15f);
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray(); arrays[(int)Mesh.ArrayType.Color] = c; arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray(); arrays[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray(); arrays[(int)Mesh.ArrayType.Custom0] = _x.ToArray(); arrays[(int)Mesh.ArrayType.Custom1] = lamps; arrays[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, arrays, (Mesh.ArrayFormat)(((long)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom0Shift) | ((long)Mesh.ArrayCustomFormat.Rgba8Unorm << (int)Mesh.ArrayFormat.FormatCustom1Shift))); return m;
    }

    /// <summary>The same for many small ones (<see cref="StrewnLook"/>): every corner says how open it lies and that it is an edge, in the way space_body.gdshader reads it.</summary>
    public SpaceForm Bits()
    {
        var open = Openness(new byte[_v.Count * 4]); var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = _n.ToArray(); var c = new Color[_v.Count]; for (int i = 0; i < c.Length; i++) c[i] = new Color(Math.Clamp(open[i] * 1.1f, 0, 1), 0.12f, 0, 0);
        arrays[(int)Mesh.ArrayType.Color] = c; arrays[(int)Mesh.ArrayType.Index] = _i.ToArray(); var m = new ArrayMesh(); m.Fill(Mesh.PrimitiveType.Triangles, arrays); return SpaceForm.Of(m, _v.ToArray(), _i.ToArray());
    }

    /// <summary>For a thing far away, which the eye always sees from the same side: leaves out the faces that look away from there.</summary>
    public void Only(Vector3 toEye)
    {
        var all = _i.ToArray(); _i.Clear(); for (int q = 0; q < all.Length; q += 3) if (_n[all[q]].Dot(toEye) > -0.3f) { _i.Add(all[q]); _i.Add(all[q + 1]); _i.Add(all[q + 2]); }
    }

    /// <summary>The finished thing as a shape a place can put down (<see cref="SpaceBody"/>).</summary>
    public SpaceForm Form() => SpaceGlow.Remember(SpaceForm.Of(Finish(), _v.ToArray(), _i.ToArray()), _lit.ToArray());
}
