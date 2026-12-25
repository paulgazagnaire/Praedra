using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What sticks out of a hull that has broken in two (order 91): its own plates, torn off in strips and bent, the edges of its decks, beams, and behind them a dark wall, so that nobody looks through an empty shell.
/// All of it grows out of the very outline that the hull has at the place of the break. Metres, in the ship's own axes; the mesh hangs on the half it belongs to and takes the hull's material, whose shader knows
/// it by UV.y = 1; UV.x: 0 inside the hull, 1 at the torn end, which glows.
/// </summary>
public static class SpaceStump
{
    public sealed record Made(Vector3[] V, Vector3[] N, Color[] C, Vector2[] Tip, int[] Ix)
    {
        public ArrayMesh Mesh()
        {
            var a = new Godot.Collections.Array(); a.Resize((int)Godot.Mesh.ArrayType.Max); a[(int)Godot.Mesh.ArrayType.Vertex] = V; a[(int)Godot.Mesh.ArrayType.Normal] = N; a[(int)Godot.Mesh.ArrayType.Color] = C; a[(int)Godot.Mesh.ArrayType.TexUV] = Tip; a[(int)Godot.Mesh.ArrayType.Index] = Ix;
            var m = new ArrayMesh(); m.Fill(Godot.Mesh.PrimitiveType.Triangles, a); return m;
        }
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, float), (float Left, float Right)> _spans = new();
    /// <summary>From where to where the hull reaches at the place of the break, metres to starboard of its middle.</summary>
    public static (float Left, float Right) Span(SpaceShips.Kind k, float cut) => _spans.GetOrAdd((k.Name, cut), _ =>
    {
        float left = 1e9f, right = -1e9f; var s = k.Skin;
        for (int t = 0; t + 2 < s.Length; t += 3) for (int e = 0; e < 3; e++) { Vector3 p = s[t + e], q = s[t + (e + 1) % 3]; float u = p.Z - cut, v = q.Z - cut; if (u > 0 == v > 0) continue; float x = Mathf.Lerp(p.X, q.X, u / (u - v)); left = Math.Min(left, x); right = Math.Max(right, x); }
        return right > left ? (left, right) : (-k.Size.X * 0.5f, k.Size.X * 0.5f);
    });

    /// <summary>How deep a hull is torn: from the plane of the break into the hull and out of it. By how wide it is there, not by its widest place: a Homeward has a neck, and guns far out.</summary>
    public static float Deep(SpaceShips.Kind k, float cut) { var (left, right) = Span(k, cut); return Math.Clamp((right - left) * 0.27f, 18, 165); }

    sealed class Sheet
    {
        public readonly List<Vector3> V = [], N = []; public readonly List<Color> C = []; public readonly List<Vector2> T = []; public readonly List<int> I = [];
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float near, float far, Color ink, Vector3 face) // a and b on the hull's side, c and d (beside b and a) on the torn side; face: the way its outside looks. Without it the bow's half had every plate inside out, and black
        {
            var n = (b - a).Cross(d - a); if (n.LengthSquared() < 1e-6f) n = (c - b).Cross(d - b); if (n.LengthSquared() < 1e-6f) return; n = n.Normalized(); if (n.Dot(face) < 0) n = -n; int at = V.Count;
            V.AddRange([a, b, c, d]); for (int i = 0; i < 4; i++) { N.Add(n); C.Add(ink); } T.AddRange([new(near, 1), new(near, 1), new(far, 1), new(far, 1)]); I.AddRange([at, at + 1, at + 2, at, at + 2, at + 3]);
        }
        public Made Done() => new(V.ToArray(), N.ToArray(), C.ToArray(), T.ToArray(), I.ToArray());
    }

    /// <summary>One small piece deep inside a hull, of the same make as all of them.</summary>
    public static ArrayMesh Seed() { var m = new Sheet(); m.Quad(new(-1, 0, -1), new(1, 0, -1), new(1, 0, 1), new(-1, 0, 1), 0, 0, new Color(0.05f, 0.05f, 0.05f), Vector3.Up); return m.Done().Mesh(); }

    /// <summary>0: what stays on the bow, 1: on the stern. Both are cut off z metres astern of the ship's middle.</summary>
    public static Made[] Of(SpaceShips.Kind k, float cut)
    {
        // the outline: where the hull's faces pass through the plane of the break
        var line = new List<(Vector3 A, Vector3 B)>(); var s = k.Skin;
        for (int t = 0; t + 2 < s.Length; t += 3)
        {
            float a = s[t].Z - cut, b = s[t + 1].Z - cut, c = s[t + 2].Z - cut; if (a > 0 == b > 0 && b > 0 == c > 0) continue; Span<Vector3> two = stackalloc Vector3[3]; int n = 0;
            for (int e = 0; e < 3; e++) { Vector3 p = s[t + e], q = s[t + (e + 1) % 3]; float u = p.Z - cut, v = q.Z - cut; if (u > 0 != v > 0) two[n++] = p.Lerp(q, u / (u - v)); }
            if (n != 2 || two[0].DistanceTo(two[1]) < 0.3f) continue; line.Add((two[0], two[1]));
        }
        var none = new Made([], [], [], [], []); if (line.Count < 6) return [none, none];
        float deep = Deep(k, cut), low = line.Min(l => Math.Min(l.A.Y, l.B.Y)), high = line.Max(l => Math.Max(l.A.Y, l.B.Y)), step = deep * 0.26f; int seed = (int)k.Length * 7 + (int)cut;
        // the hull from wall to wall at a height
        (float From, float To)? Across(float y) { float from = 1e9f, to = -1e9f; foreach (var (a, b) in line) if (a.Y > y != b.Y > y) { float x = Mathf.Lerp(a.X, b.X, (y - a.Y) / (b.Y - a.Y)); from = Math.Min(from, x); to = Math.Max(to, x); } return to - from > deep * 0.1f ? (from, to) : null; }
        // the outer skin, cut into strips: roof and belly from side to side, then both sides from the belly up
        var skin = new List<(Vector3 A, Vector3 B, Vector3 Up)>(); float left = line.Min(l => Math.Min(l.A.X, l.B.X)), right = line.Max(l => Math.Max(l.A.X, l.B.X));
        void Strips(Func<Vector3, float> on, Func<Vector3, float> high0, float from, float to, float sign, Func<float, float, Vector3> at, Vector3 up)
        {
            float? Edge(float x) { float? best = null; foreach (var (a, b) in line) { float p = on(a), q = on(b); if (p > x == q > x) continue; float y = Mathf.Lerp(high0(a), high0(b), (x - p) / (q - p)); if (best == null || (y - best) * sign > 0) best = y; } return best; }
            int many = Math.Max(3, (int)MathF.Round((to - from) / step)); float wide = (to - from) / many; for (int i = 0; i < many; i++) { float x0 = from + wide * i, x1 = x0 + wide; if (Edge(x0 + wide * 0.12f) is not { } y0 || Edge(x1 - wide * 0.12f) is not { } y1) continue; if (Math.Abs(y0 - y1) > wide * 1.6f) { if (Edge((x0 + x1) / 2) is not { } half) continue; y0 = y1 = half; } skin.Add((at(x0, y0), at(x1, y1), up)); }
        }
        foreach (float sign in new[] { 1f, -1f }) { Strips(v => v.X, v => v.Y, left, right, sign, (x, y) => new Vector3(x, y, cut), Vector3.Up * sign); Strips(v => v.Y, v => v.X, low, high, sign, (y, x) => new Vector3(x, y, cut), Vector3.Right * sign); }
        static float H(int a, int b) => SpaceScene.H(a, b); var plate = new Color(k.Mean.R * 0.8f, k.Mean.G * 0.8f, k.Mean.B * 0.8f); Color Ink(float light, int id) => new(0.052f * light * (0.7f + 0.6f * H(id, 1)), 0.050f * light * (0.7f + 0.6f * H(id, 1)), 0.047f * light * (0.7f + 0.6f * H(id, 1)));
        var made = new Made[2];
        for (int half = 0; half < 2; half++)
        {
            var m = new Sheet(); var gap = new Vector3(0, 0, half == 0 ? 1 : -1); int id = seed + half * 5000;
            // its plates, in strips as wide as they were rolled: they run on out of the hull, then bend outwards or in, each as far as it likes, and tear off at a slant
            foreach (var (p, q, up) in skin)
            {
                id++; if (H(id, 2) < 0.12f) continue; var side = q - p; float far = deep * Math.Min(0.95f, 0.18f + 1.10f * H(id, 3) * H(id, 4)), bend = far * (-0.30f + 1.05f * H(id, 5) * H(id, 5)), slim = 0.35f + 0.6f * H(id, 6), slew = (H(id, 7) - 0.5f) * 0.7f; Vector3 low0 = p - up * 0.8f, low1 = q - up * 0.8f, back = gap * -deep * 0.75f;
                Vector3 p1 = low0 + gap * far * 0.5f + up * bend * 0.30f + side * (1 - slim) * 0.15f, q1 = low1 + gap * far * 0.5f + up * bend * 0.30f - side * (1 - slim) * 0.15f, end = (low0 + low1) / 2 + gap * far + up * bend + side * slew, p2 = end - side * slim * 0.5f, q2 = end + side * slim * 0.5f - gap * far * 0.4f * H(id, 8);
                m.Quad(low0 + back, low1 + back, low1, low0, 0, 0.45f, plate, up); m.Quad(low0, low1, q1, p1, 0.45f, 0.75f, plate, up); m.Quad(p1, q1, q2, p2, 0.75f, 1, plate, up);
                if (H(id, 9) < 0.45f) { var rib = low0.Lerp(low1, 0.3f + 0.4f * H(id, 10)) - up * deep * 0.05f; float on = deep * (0.25f + 0.75f * H(id, 11)); Vector3 thick = up * deep * 0.05f; m.Quad(rib + back, rib + back - thick, rib + gap * on - thick * 0.6f + up * bend * 0.2f, rib + gap * on + up * bend * 0.2f, 0, 1, Ink(1.8f, id), side); } // the rib it was riveted to
            }
            // decks: every one ends somewhere else, some well inside
            int decks = Math.Clamp((int)((high - low) / (deep * 0.34f)), 2, 8); for (int d = 0; d < decks; d++)
            {
                float y = Mathf.Lerp(low, high, (d + 0.6f) / (decks + 0.2f)); if (Across(y) is not var (from, to)) continue; from += (to - from) * 0.03f; to -= (to - from) * 0.03f; int columns = Math.Clamp((int)((to - from) / (deep * 0.22f)), 3, 18); float was = deep * (H(id + d, 20) - 0.4f);
                for (int c = 0; c < columns; c++)
                {
                    id++; float x0 = Mathf.Lerp(from, to, c / (float)columns), x1 = Mathf.Lerp(from, to, (c + 1f) / columns), next = deep * (-0.45f + 1.05f * H(id, 21)), sag = -deep * 0.10f * H(id, 22) * Math.Max(0, next / deep); var ink = Ink(1.1f, id);
                    Vector3 a = new Vector3(x0, y, cut) - gap * deep * 0.95f, b = new Vector3(x1, y, cut) - gap * deep * 0.95f, e = new Vector3(x1, y + sag, cut) + gap * next, f = new Vector3(x0, y + sag, cut) + gap * (H(id, 23) < 0.4f ? was : next), at = Vector3.Down * deep * 0.045f; m.Quad(a, b, e, f, 0, 1, ink, Vector3.Up); m.Quad(f, e, e + at, f + at, 1, 1, Ink(1.6f, id), gap); was = next;
                }
            }
            // beams
            int beams = Math.Clamp((int)(k.Size.X / 9), 8, 34); for (int i = 0; i < beams; i++)
            {
                id++; float y = Mathf.Lerp(low, high, 0.08f + 0.84f * H(id, 30)); if (Across(y) is not var (from, to)) continue; float x = Mathf.Lerp(from, to, 0.05f + 0.9f * H(id, 31)), thick = deep * (0.016f + 0.020f * H(id, 32)), far = deep * (0.15f + 1.0f * H(id, 33) * H(id, 34));
                Vector3 a = new Vector3(x, y, cut) - gap * deep * 0.95f, b = new Vector3(x + (H(id, 35) - 0.5f) * far * 0.5f, y + (H(id, 36) - 0.6f) * far * 0.45f, cut) + gap * far; var ink = Ink(1.9f, id); Vector3[] ring = [new(-thick, -thick, 0), new(thick, -thick, 0), new(thick, thick, 0), new(-thick, thick, 0)];
                for (int e = 0; e < 4; e++) m.Quad(a + ring[e], a + ring[(e + 1) % 4], b + ring[(e + 1) % 4] * 0.7f, b + ring[e] * 0.7f, 0, 1, ink, ring[e] + ring[(e + 1) % 4]);
            }
            // the wall behind
            const int Rows = 14; for (int i = 0; i < Rows; i++) { float y0 = Mathf.Lerp(low, high, i / (float)Rows), y1 = Mathf.Lerp(low, high, (i + 1f) / Rows); if (Across((y0 + y1) / 2) is not var (from, to)) continue; var z = new Vector3(0, 0, cut) - gap * deep * 0.95f; m.Quad(new Vector3(from, y0, 0) + z, new Vector3(to, y0, 0) + z, new Vector3(to, y1, 0) + z, new Vector3(from, y1, 0) + z, 0, 0, Ink(0.35f, id + i), gap); }
            made[half] = m.Done();
        }
        return made;
    }
}
