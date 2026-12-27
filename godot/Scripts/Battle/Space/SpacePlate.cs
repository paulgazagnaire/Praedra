using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A plate of a harvested world's crust, as it was torn out of the ground: four sides, each cut clean by the machine, torn off, or split from a neighbour along a line that both still share; its layers stand back from
/// each other like stairs; on its back lies the old ground with what was built there. A place on the old ground (<see cref="Was"/>) says where on the unbroken land it lay, so that fields and streets still run on
/// from one plate to the next. It lies along Z (north is -Z), its ground up; metres from its middle at the height of the ships; screens only.
/// </summary>
public sealed class SpacePlate
{
    /// <summary>How a side came to be: cut by the machine, torn, or split from the plate beside it (both use the same number).</summary>
    public enum Side { Cut, Torn, Split }
    public int Seed = 1; public float Length = 2000, Wide = 560, Top = 130, Deep = 520;
    public (Side How, int Number) West = (Side.Torn, 1), East = (Side.Cut, 2), North = (Side.Torn, 3), South = (Side.Torn, 4);
    /// <summary>How far its four corners lie from those of a rectangle: north west, north east, south east, south west.</summary>
    public Vector2[] Corners = [Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero];
    /// <summary>Where it lay in the unbroken land, metres.</summary>
    public Vector2 Was;
    /// <summary>What stood on it: 0 fields and farms, 1 a town, 2 bare hills.</summary>
    public int Ground;

    /// <summary>The same plate with fewer corners, for one that lies far below.</summary>
    public SpacePlate Coarse(float cell) { var p = (SpacePlate)MemberwiseClone(); p.Cell = cell; p._rim = null; p._loop = null; return p; }
    float N(float x, float y, float z, float wide) => SpaceHulk.Noise(new Vector3(x, y, z) / wide + Vector3.One * (Seed * 17.3f + 40)) - 0.5f;
    static float Old(Vector2 p, float y, float wide) => SpaceHulk.Noise(new Vector3(p.X, y, p.Y) / wide + Vector3.One * 57) - 0.5f;
    /// <summary>How high the old ground lies there, over the height of the ships: low hills, and a step where it broke but did not part.</summary>
    public float Height(float x, float z) { var p = Was + new Vector2(x, z); float bare = Ground == 2 ? 1 : 0.32f, broke = z * 0.36f + x + N(x, 3, z, 160) * 120 - (Seed % 3 - 1) * Wide * 0.4f; return Top + Old(p, 0, 520) * 60 + Old(p, 9, 150) * (14 + 40 * bare) + Old(p, 5, 45) * (3 + 16 * bare) - (Ground == 1 ? 14 : 34) * SpaceNoise.Step(-7, 7, broke); }

    /// <summary>A side's own line: how far it lies beside the straight one, "at" metres from its middle. A split one looks the same from both of its ends, so that two plates turned against each other still fit.</summary>
    static float Jag((Side How, int Number) side, float at)
    {
        if (side.How == Side.Cut) return 2.5f * MathF.Sin(at / 9); if (side.How == Side.Split) return MathF.Sign(at) * Zig(MathF.Abs(at), side.Number); return Zig(at + 5000, side.Number);
        static float Zig(float s, int number)
        {
            float Knot(int i, int level) => SpaceLook.Hash(i, number, 300 + level) * 2 - 1; float Broken(float every, int level) { float f = s / every; int i = (int)MathF.Floor(f); f -= i; return Mathf.Lerp(Knot(i, level), Knot(i + 1, level), f); }
            return 105 * Broken(235, 0) + 46 * Broken(88, 1) + 13 * Broken(31, 2) - (s < 5000 ? 105 * Broken0(235, 0) + 46 * Broken0(88, 1) + 13 * Broken0(31, 2) : 0); float Broken0(float every, int level) => Knot(0, level) * Math.Max(0, 1 - s / every);
        }
    }

    Vector2[] _rim; float[] _long; Vector2[] _in; (Side How, int Number)[] _of; int _u, _v; /// <summary>How fine it is: metres from one corner to the next.</summary>
    public float Cell = 20;
    /// <summary>Its outline, once round, clockwise from its north west corner as one sees it from above. Its ground, its ruins and its houses are built at the same time on several threads, and each asks for it: _rim is set last, so that whoever sees it finds all the rest there too.</summary>
    void Outline()
    {
        if (System.Threading.Volatile.Read(ref _rim) != null) return; _u = Math.Max(6, (int)(Wide / Cell)); _v = Math.Max(8, (int)(Length / Cell)); float w = Wide / 2, l = Length / 2; Vector2 nw = new Vector2(-w, -l) + Corners[0], ne = new Vector2(w, -l) + Corners[1], se = new Vector2(w, l) + Corners[2], sw = new Vector2(-w, l) + Corners[3]; var p = new List<Vector2>(); var of = new List<(Side, int)>();
        void Run(Vector2 a, Vector2 b, int n, (Side How, int Number) how, bool back) { var way = (b - a).Normalized(); var out2 = new Vector2(-way.Y, way.X) * (back ? -1 : 1); if (MathF.Abs(out2.X) > MathF.Abs(out2.Y) ? out2.X < 0 : out2.Y < 0) out2 = -out2; float len = a.DistanceTo(b); for (int i = 0; i < n; i++) { float t = i / (float)n, at = (t - 0.5f) * len * (back ? -1 : 1), near = Math.Min(t, 1 - t) * len; p.Add(a.Lerp(b, t) + out2 * Jag(how, at) * Math.Clamp(near / 60, 0, 1)); of.Add(how); } }
        Run(nw, ne, _u, North, false); Run(ne, se, _v, East, false); Run(se, sw, _u, South, true); Run(sw, nw, _v, West, true); var rim = p.ToArray(); _of = of.ToArray(); int m = rim.Length; var far = new float[m]; for (int i = 1; i < m; i++) far[i] = far[i - 1] + rim[i].DistanceTo(rim[i - 1]);
        var into = new Vector2[m]; for (int i = 0; i < m; i++) { var d = rim[(i + 4) % m] - rim[(i + m - 4) % m]; into[i] = new Vector2(-d.Y, d.X).Normalized(); }
        _long = far; _in = into; System.Threading.Volatile.Write(ref _rim, rim);
    }
    /// <summary>The outline of the whole it was one half of, once round, metres from the middle of the line it split along: its south side is left out, and the other half is the same plate turned round.</summary>
    public Vector2[] Whole() { Outline(); int m = _rim.Length, from = 2 * _u + _v, n = m - _u; var half = Enumerable.Range(0, n).Select(i => _rim[(from + i) % m] - new Vector2(0, Length / 2)).ToArray(); return [.. half, .. half.Select(p => -p)]; }
    /// <summary>How far a layer stands back from the outline there: whole blocks of the upper ones have broken away.</summary>
    float Back(int layer, int i)
    {
        var how = _of[i].How; if (how == Side.Cut) return layer == 0 ? 0 : MathF.Abs(MathF.Sin(_long[i] / 26)) * 5 - 3 + (layer % 3 == 1 ? 6 : 0); float wide = 95 + 90 * SpaceLook.Hash(layer, Seed, 41), f = _long[i] / wide + SpaceLook.Hash(layer, Seed, 42) * 7; int block = (int)MathF.Floor(f); float h = SpaceLook.Hash(block, layer * 31 + Seed, 43), most = layer switch { 0 => 120, 1 => 92, 2 => 60, 3 => 40, _ => 46 }; if (how == Side.Split) most *= 0.35f;
        return most * h * h - (layer > 3 ? 26 * SpaceLook.Hash(block, layer, 44) : 0) + 9 * (SpaceLook.Hash(i / 2, layer, 45) - 0.5f);
    }
    float Room(int i) { int m = _rim.Length; float n = i < _u ? i : i < _u + _v ? _u + (i - _u) : 0; return Math.Clamp(Math.Min(Wide, Length) * 0.5f, 60, 400); }
    Vector2 Rim(int layer, int i) => _rim[i] + _in[i] * Math.Min(Back(layer, i), Room(i) * 0.6f);

    /// <summary>The plate itself. Colour: red how deep under the old ground (0 the ground, 1 the very bottom), green 0.85 on a cut side, 1 if a town lay over it, 0.2 on another side under a town, blue 1 on the ground, alpha how open the place is. Green on the ground: 0.6 fields, 0.4 none. UV: where it lay in the old land; on a side how far along it, and how deep under the ground.</summary>
    public SpaceForm Form()
    {
        Outline(); int m = _rim.Length; const int Layers = 11; var thick = new float[Layers + 1]; for (int l = 0; l < Layers; l++) thick[l + 1] = thick[l] + (0.45f + 1.1f * SpaceLook.Hash(l, Seed, 46)) * (l < 4 ? 0.75f : 1.15f); float whole = thick[Layers]; int rows = Layers * 2, top = (_u + 1) * (_v + 1); var v = new Vector3[top + m * rows + 1]; var col = new Color[v.Length]; var uv = new Vector2[v.Length];
        // the ground: a net stretched between the four sides
        Vector2 Edge(int side, int i) => Rim(0, side switch { 0 => i, 1 => (_u + i) % m, 2 => (_u + _v + (_u - i)) % m, _ => (2 * _u + _v + (_v - i)) % m }); Vector2 c00 = Edge(0, 0), c10 = Edge(1, 0), c11 = Edge(1, _v) , c01 = Edge(3, _v);
        c10 = Rim(0, _u); c11 = Rim(0, _u + _v); c01 = Rim(0, 2 * _u + _v);
        Parallel.For(0, _v + 1, j => { for (int i = 0; i <= _u; i++) { float a = i / (float)_u, b = j / (float)_v; Vector2 n = i == _u ? c10 : Edge(0, i), s = i == 0 ? c01 : Edge(2, i), w = j == 0 ? c00 : Edge(3, j), e = j == _v ? c11 : Edge(1, j); var p = w.Lerp(e, a) + n.Lerp(s, b) - c00.Lerp(c10, a).Lerp(c01.Lerp(c11, a), b); int k = j * (_u + 1) + i; v[k] = new Vector3(p.X, Height(p.X, p.Y), p.Y); col[k] = new Color(0, Ground == 0 ? 0.6f : 0.4f, 1, 1); uv[k] = (p + Was) / SpaceLook.Unit; } });
        // its sides, layer under layer; from the fifth on it narrows towards its keel
        Parallel.For(0, m, i =>
        {
            var r0 = Rim(0, i); float y0 = Height(r0.X, r0.Y), axis = Math.Clamp(_rim[i].Y, -Length * 0.33f, Length * 0.33f), deep = Deep * (0.55f + 0.95f * (N(axis * 0.6f, 80, 0, 300) + 0.5f)) * (0.75f + 0.5f * (N(_rim[i].X, 81, _rim[i].Y, 120) + 0.5f));
            for (int q = 0; q < rows; q++) { int l = q / 2; float f = thick[l + (q & 1)] / whole, y = y0 - deep * f - 14 * (N(_rim[i].X, l * 9, _rim[i].Y, 60)); if (q == 0) y = y0; var p = Rim(l, i); if ((q & 1) == 1) p += _in[i] * 7 * SpaceLook.Hash(i / 2, l, 47); float narrow = 0.86f * SpaceNoise.Step(0.30f, 1.08f, f); narrow = Math.Clamp(narrow + narrow * 0.7f * N(_rim[i].X, 60 + l, _rim[i].Y, 170), 0, 0.95f); p = p.Lerp(new Vector2(0, axis), narrow); int k = top + q * m + i; v[k] = new Vector3(p.X, y, p.Y); col[k] = new Color(Math.Max(0.02f, f), _of[i].How == Side.Cut ? Ground == 1 ? 1 : 0.85f : Ground == 1 ? 0.2f : 0, 0, 1); uv[k] = new Vector2(_long[i], y0 - y) / SpaceLook.Unit; }
        });
        int last = v.Length - 1; v[last] = new Vector3(0, Top - Deep * 1.05f, 0); col[last] = new Color(1, Ground == 1 ? 0.2f : 0, 0, 0.1f); uv[last] = new Vector2(0, Deep * 1.05f / SpaceLook.Unit); var ix = new List<int>((_u * _v + m * rows) * 6); void Four(int a, int b, int c, int d) { ix.Add(a); ix.Add(b); ix.Add(c); ix.Add(b); ix.Add(d); ix.Add(c); }
        for (int j = 0; j < _v; j++) for (int i = 0; i < _u; i++) { int a = j * (_u + 1) + i; Four(a, a + 1, a + _u + 1, a + _u + 2); } for (int q = 0; q < rows - 1; q++) for (int i = 0; i < m; i++) { int a = top + q * m + i, b = top + q * m + (i + 1) % m; Four(b, a, b + m, a + m); } for (int i = 0; i < m; i++) { ix.Add(top + (rows - 1) * m + (i + 1) % m); ix.Add(top + (rows - 1) * m + i); ix.Add(last); }
        var x = ix.ToArray(); var n = new Vector3[v.Length]; for (int t = 0; t < x.Length; t += 3) { var o = (v[x[t + 2]] - v[x[t]]).Cross(v[x[t + 1]] - v[x[t]]); n[x[t]] += o; n[x[t + 1]] += o; n[x[t + 2]] += o; } for (int i = 0; i < n.Length; i++) n[i] = n[i].LengthSquared() > 1e-6f ? n[i].Normalized() : Vector3.Up;
        Parallel.For(0, m * rows, k => { int q = k / m, i = k % m; float sum = 0; int c = 0; foreach (var (di, dq) in Round) { int a = q + dq; if (a < 0 || a >= rows) continue; var d = v[top + a * m + ((i + di) % m + m) % m] - v[top + k]; float len = d.Length(); if (len < 1) continue; sum += Math.Clamp(d.Dot(n[top + k]) / len * 1.6f, 0, 1); c++; } col[top + k].A = Math.Clamp(1.08f - 1.5f * sum / Math.Max(1, c), 0.10f, 1); });
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v; arrays[(int)Mesh.ArrayType.Normal] = n; arrays[(int)Mesh.ArrayType.Color] = col; arrays[(int)Mesh.ArrayType.TexUV] = uv; arrays[(int)Mesh.ArrayType.Index] = x; var mesh = new ArrayMesh(); mesh.Fill(Mesh.PrimitiveType.Triangles, arrays); return SpaceForm.Of(mesh, v, x);
    }
    /// <summary>A crumb of such a plate, about 460 m across, for a far trail of them: old ground on top, two layers, a point below; some seventy triangles, coloured as <see cref="Form"/> does.</summary>
    public static SpaceForm Crumb(int seed)
    {
        const int M = 9; (float High, float Far, float Deep)[] rings = [(60, 1, 0), (60, 1, 0.06f), (-30, 0.96f, 0.35f), (-150, 0.62f, 0.8f)]; var v = new List<Vector3> { new(0, 66, 0) }; var col = new List<Color> { new(0, 0.6f, 1, 1) }; var uv = new List<Vector2> { Vector2.Zero }; var x = new List<int>();
        for (int q = 0; q < rings.Length; q++) for (int i = 0; i < M; i++) { var (high, far, deep) = rings[q]; float a = (i + 0.7f * SpaceLook.Hash(i, seed, 60)) * Mathf.Tau / M, r = 230 * far * (0.62f + 0.55f * SpaceLook.Hash(i, seed, 61)) * (q < 2 ? 1 : 0.85f + 0.3f * SpaceLook.Hash(i, seed, 60 + q)); var p = new Vector3(r * MathF.Cos(a), high + (q < 2 ? 0 : 50 * (SpaceLook.Hash(i, seed, 70 + q) - 0.5f)), r * MathF.Sin(a) * 1.3f); v.Add(p); col.Add(new Color(deep, q == 0 ? 0.6f : 0, q == 0 ? 1 : 0, 1)); uv.Add((q == 0 ? new Vector2(p.X, p.Z) : new Vector2(a * 230, 60 - high)) / SpaceLook.Unit); }
        v.Add(new Vector3(30, -270, -20)); col.Add(new Color(1, 0, 0, 1)); uv.Add(new Vector2(0, 330 / SpaceLook.Unit));
        for (int i = 0; i < M; i++) { int j = (i + 1) % M; x.AddRange([0, 1 + i, 1 + j]); for (int q = 1; q < rings.Length - 1; q++) { int a = 1 + q * M + i, b = 1 + q * M + j; x.AddRange([b, a, b + M, a, a + M, b + M]); } int low = 1 + (rings.Length - 1) * M; x.AddRange([low + j, low + i, v.Count - 1]); }
        var n = new Vector3[v.Count]; for (int t = 0; t < x.Count; t += 3) { var o = (v[x[t + 2]] - v[x[t]]).Cross(v[x[t + 1]] - v[x[t]]); n[x[t]] += o; n[x[t + 1]] += o; n[x[t + 2]] += o; } var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arrays[(int)Mesh.ArrayType.Normal] = n.Select(o => o.Normalized()).ToArray(); arrays[(int)Mesh.ArrayType.Color] = col.ToArray(); arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); arrays[(int)Mesh.ArrayType.Index] = x.ToArray(); var mesh = new ArrayMesh(); mesh.Fill(Mesh.PrimitiveType.Triangles, arrays); return SpaceForm.Of(mesh, v.ToArray(), x.ToArray());
    }
    static readonly (int, int)[] Round = [(0, -1), (0, 1), (0, -2), (0, 2), (0, -4), (-1, 0), (1, 0), (-3, 0), (3, 0), (-3, -2), (3, -2), (-7, 0), (7, 0), (-5, -3), (5, -3)];

    // ---------------------------------------------------------------- what still stands on it

    Vector2[] _loop;
    /// <summary>Whether a place lies on the old ground, at least so far from its rim.</summary>
    bool On(Vector2 p, float room)
    {
        if (_loop == null) { Outline(); _loop = Enumerable.Range(0, _rim.Length).Select(i => Rim(0, i)).ToArray(); }
        bool inside = false; float near = 1e9f; for (int i = 0, j = _loop.Length - 1; i < _loop.Length; j = i++) { var a = _loop[i]; var b = _loop[j]; if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside; near = Math.Min(near, a.DistanceSquaredTo(p)); } return inside && near > room * room;
    }

    const float Turned = 0.21f; // the old streets do not run along the plates
    static Vector2 Street(Vector2 p) => new(p.X * MathF.Cos(Turned) + p.Y * MathF.Sin(Turned), -p.X * MathF.Sin(Turned) + p.Y * MathF.Cos(Turned)); static Vector2 Land(Vector2 s) => new(s.X * MathF.Cos(Turned) - s.Y * MathF.Sin(Turned), s.X * MathF.Sin(Turned) + s.Y * MathF.Cos(Turned));

    /// <summary>Ruins: houses without roofs in blocks between straight streets, burnt out towers, mains that end in the air; farms, silos, pylons. Built with the kit, at the kit's place.</summary>
    public void Ruins(SpaceKit k)
    {
        var wall = new SpaceKit.Paint(0.36f, 0.33f, 0.26f, 0.1f) { Plate = 0, Burnt = 0.2f }; var dark = new SpaceKit.Paint(0.11f, 0.10f, 0.085f, 0.3f) { Plate = 0, Burnt = 0.4f }; var iron = new SpaceKit.Paint(0.10f, 0.085f, 0.07f, 0.6f) { Plate = 0 }; var ax = Land(Vector2.Right); var ay = Land(Vector2.Down); Vector3 X = new(ax.X, 0, ax.Y), Z = new(ay.X, 0, ay.Y); float far = Math.Max(Length, Wide) * 0.75f; var mid = Street(Was);
        Vector3 G(Vector2 p, float up = 0) => new(p.X, Height(p.X, p.Y) + up, p.Y); void Box(Vector2 p, float y, Vector3 size, SpaceKit.Paint c) => k.Block(G(p, y + size.Y / 2), X, Vector3.Up, Z, size / 2, c, 8);
        if (Ground == 1)
        {
            const float Bx = 118, By = 92; for (float sx = MathF.Floor((mid.X - far) / Bx) * Bx; sx < mid.X + far; sx += Bx) for (float sy = MathF.Floor((mid.Y - far) / By) * By; sy < mid.Y + far; sy += By)
            {
                var at = Land(new Vector2(sx + Bx / 2, sy + By / 2)) - Was; if (!On(at, 34)) continue; int ix = (int)MathF.Round(sx / Bx), iy = (int)MathF.Round(sy / By); if (ix % 5 == 0) continue; float R(int i) => SpaceLook.Hash(ix, iy, 500 + i); float busy = Old(at + Was, 40, 620) + 0.62f - at.Length() / (Length * 0.9f); if (R(0) > 0.20f + busy) continue;
                if (busy > 0.32f && R(1) < 0.30f) { float h = 70 + 210 * R(2) * R(3) + 60 * busy, w = 48 + 26 * R(6), l = 36 + 22 * R(7); Box(at, 0, new Vector3(w, h, l), wall with { Colour = wall.Colour * (0.6f + 0.4f * R(4)) }); for (int q = 1; q * 24 < h; q++) k.Block(G(at, q * 24), X, Vector3.Up, Z, new Vector3(w / 2 + 1.4f, 2.6f, l / 2 + 1.4f), dark); if (R(8) < 0.5f) Box(at - ax * (w * 0.5f + 10), 0, new Vector3(30, h * (0.25f + 0.3f * R(9)), l * 0.9f), wall); Box(at + ax * 8, h, new Vector3(w * 0.45f, 18 * R(5), l * 0.55f), dark); continue; } // a tower
                if (R(1) > 0.60f && R(1) <= 0.86f)
                { // one great hall over the whole block, open to the sky, ribs where the roof was
                    float w = 78 + 14 * R(2), l = 50 + 16 * R(3), h = 20 + 26 * R(4), t = 4; Box(at, -3, new Vector3(w, 5, l), dark); Box(at - ax * w / 2, -2, new Vector3(t, h, l), wall); Box(at + ax * w / 2, -2, new Vector3(t, h * (0.4f + 0.6f * R(5)), l), wall); Box(at - ay * l / 2, -2, new Vector3(w, h, t), wall); if (R(6) < 0.7f) Box(at + ay * l / 2, -2, new Vector3(w * 0.6f, h * 0.8f, t), wall);
                    for (int q = 1; q < 5; q++) if (SpaceLook.Hash(ix * 5 + q, iy, 524) < 0.7f) { var p = at + ax * (w * (q / 5f - 0.5f)); k.Block(G(p, h - 4), X, Vector3.Up, Z, new Vector3(1.6f, 1.8f, l / 2), iron); } continue;
                }
                if (R(1) > 0.92f) { Box(at, -2, new Vector3(64, 5, 44), dark); continue; }
                for (int c = 0; c < 4; c++) // four houses round a yard: four walls, some fallen
                {
                    float hx = 19, hy = 16, h = (10 + 26 * SpaceLook.Hash(ix * 4 + c, iy, 520)) * (0.4f + 0.9f * SpaceLook.Hash(c, ix * 7 + iy, 521)); if (SpaceLook.Hash(ix + c, iy * 5, 522) < 0.30f) continue; var p = at + ax * (c % 2 == 0 ? -23 : 23) + ay * (c < 2 ? -20 : 20); float t = 3; int gone = (int)(SpaceLook.Hash(ix, iy + c, 523) * 5);
                    if (gone != 0) Box(p - ax * hx, -2, new Vector3(t, h, hy * 2), wall); if (gone != 1) Box(p + ax * hx, -2, new Vector3(t, h * 0.8f, hy * 2), wall); if (gone != 2) Box(p - ay * hy, -2, new Vector3(hx * 2, h * 0.9f, t), wall); if (gone != 3) Box(p + ay * hy, -2, new Vector3(hx * 2, h, t), wall);
                }
            }
        }
        else for (int i = 0; i < 9; i++)
        {
            var p = new Vector2(k.R(-0.4f, 0.4f) * Wide, k.R(-0.45f, 0.45f) * Length); if (!On(p, 50)) continue; if (Ground == 0) { Box(p, -2, new Vector3(16, 12, 44), wall); Box(p + ax * 34, -2, new Vector3(20, 9, 26), dark); for (int q = 0; q < 3; q++) if (k.Chance(0.75f)) { var s = p + ax * (52 + q * 1.5f) + ay * (q * 21 - 20); k.Pipe(G(s, -2), G(s, k.R(16, 34)), 8.5f, wall, 12); } } else Box(p, -4, new Vector3(k.R(10, 30), k.R(6, 16), k.R(10, 30)), dark);
        }
        // the long road and the pylons beside it
        Vector2? was = null; for (float s = -far; s < far; s += 26) { var p = Land(new Vector2(MathF.Round(mid.X / 420) * 420 + 6, mid.Y + s)) - Was; if (!On(p, 12)) { was = null; continue; } if (was is { } q) k.Beam(G(q, 0.6f), G(p, 0.6f), 15, 2.4f, Vector3.Up, iron, true); was = p; } Vector3? line = null; if (Ground != 1) for (float s = -far; s < far; s += 190) { var p = Land(new Vector2(MathF.Round(mid.X / 420) * 420 + 30, mid.Y + s)) - Was; if (!On(p, 14)) { line = null; continue; } if (k.Chance(0.2f)) { line = null; continue; } var g = G(p); k.Truss(g, g + new Vector3(0, 62, 0), 8, 8, Z, 1.3f, iron, 5); k.Beam(g + new Vector3(0, 56, 0) - X * 17, g + new Vector3(0, 56, 0) + X * 17, 2, 2, Vector3.Up, iron); var t = g + new Vector3(0, 55, 0); if (line is { } w) foreach (int e in new[] { -1, 1 }) k.Cable(w + X * e * 16, t + X * e * 16, new Vector3(0, -11, 0), 0.5f, iron, 6); line = t; }
        // mains, cut through
        Outline(); for (int i = 0; i < _rim.Length; i += 5) if (_of[i].How == Side.Cut && k.Chance(0.35f)) { var p = Rim(1, i); float y = Height(_rim[i].X, _rim[i].Y) - k.R(14, 60); var o = new Vector3(-_in[i].X, 0, -_in[i].Y); k.Pipe(new Vector3(p.X, y, p.Y) - o * 20, new Vector3(p.X, y, p.Y) + o * k.R(8, 34), k.R(1.8f, 5), iron, 8); }
    }
}
