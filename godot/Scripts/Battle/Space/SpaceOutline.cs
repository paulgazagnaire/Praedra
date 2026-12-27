using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The outline of a hull as the camera sees it, laid on the field: for the white edge of a chosen ship, the thin one of a ship under the pointer, a ship at its goal, and to find out what a click hits.</summary>
public static class SpaceOutline
{
    const int Fine = 136, Rough = 34, Round = 10; // cuts across the hull from bow to stern, and how many of its outermost points each keeps. Fine for the line round a ship that is large in the picture: with 34 there is a cut every 30 m of the Ark, the drums of its engines begin between two of them, and the line ran straight across their corners (the critic, QA-251). Everything else, a click above all, is rough: fine takes four times as long (450 against 110 millionths of a second on the cloud machine)
    static readonly Dictionary<(string, int), Vector3[]> _ribs = new();

    /// <summary>Worked out beside the window, before the ship is seen for the first time.</summary>
    public static void Prepare(SpaceShips.Kind k) { Ribs(k, Rough); Ribs(k, Fine); }

    static Vector3[] Ribs(SpaceShips.Kind k, int Cuts)
    {
        lock (_ribs)
        {
            if (_ribs.TryGetValue((k.Name, Cuts), out var known)) return known; var all = new Vector3[Cuts * Round]; var best = new float[Cuts * Round]; Array.Fill(best, float.NegativeInfinity); float low = -k.Length * 0.498f, step = k.Length * 0.996f / (Cuts - 1); var ways = new Vector2[Round];
            for (int i = 0; i < Round; i++) ways[i] = Vector2.FromAngle(i * Mathf.Tau / Round);
            void Put(int cut, Vector3 p) { for (int i = 0; i < Round; i++) { float far = ways[i].X * p.X + ways[i].Y * p.Y; if (far > best[cut * Round + i]) { best[cut * Round + i] = far; all[cut * Round + i] = p; } } }
            for (int t = 0; t < k.Skin.Length; t += 3) for (int e = 0; e < 3; e++)
            {
                Vector3 a = k.Skin[t + e], b = k.Skin[t + (e + 1) % 3]; if (a.Z > b.Z) (a, b) = (b, a); int from = Math.Max(0, (int)MathF.Ceiling((a.Z - low) / step)), to = Math.Min(Cuts - 1, (int)MathF.Floor((b.Z - low) / step));
                for (int c = from; c <= to; c++) { float z = low + c * step; Put(c, b.Z - a.Z < 1e-3f ? a : a.Lerp(b, (z - a.Z) / (b.Z - a.Z))); }
            }
            for (int c = 0; c < Cuts; c++) if (best[c * Round] == float.NegativeInfinity) for (int i = 0; i < Round; i++) all[c * Round + i] = new Vector3(0, 0, low + c * step); // a gap in the hull: it hangs together there
            return _ribs[(k.Name, Cuts)] = all;
        }
    }

    /// <summary>A closed line around the hull in this pose, on the field, as a camera there (metres from the ship) sees it. grow: metres wider all round.
    /// Not cut by cut: from close by the deck of a cut stands further along the ship than its keel, and a line from one to the other ran across the bow (QA-251). So all edges of the ribs are laid on the field first, and then it is asked at each place along the ship how far out they reach.</summary>
    public static Vector3[] Of(SpaceShips.Kind k, Transform3D pose, Vector3 camera, float grow = 0, bool fine = false)
    {
        int Cuts = fine ? Fine : Rough; var ribs = Ribs(k, Cuts); var line = new Vector3[Cuts * 2]; var bow = -pose.Basis.Z; bow.Y = 0; bow = bow.Normalized(); var side = new Vector3(-bow.Z, 0, bow.X); camera += pose.Origin;
        Span<Vector2> laid = stackalloc Vector2[Cuts * Round]; float front = float.MinValue, back = float.MaxValue; // x along the ship, y to its side
        for (int n = 0; n < laid.Length; n++) { var p = pose * ribs[n]; p = camera + (p - camera) * (camera.Y / Math.Max(1, camera.Y - p.Y)); float u = p.Dot(bow); laid[n] = new(u, p.Dot(side)); front = Math.Max(front, u); back = Math.Min(back, u); }
        Span<float> least = stackalloc float[Cuts], most = stackalloc float[Cuts]; least.Fill(float.MaxValue); most.Fill(float.MinValue); float hair = (front - back) * 1e-3f, step = (front - back - 2 * hair) / (Cuts - 1); front -= hair;
        for (int c = 0; c < Cuts; c++) for (int i = 0; i < Round; i++) { var a = laid[c * Round + i]; Lay(a, laid[c * Round + (i + 1) % Round], least, most); if (c + 1 < Cuts) Lay(a, laid[(c + 1) * Round + i], least, most); }
        for (int c = 0; c < Cuts; c++) { float u = front - c * step + (c == 0 ? grow : c == Cuts - 1 ? -grow : 0); line[c] = bow * u + side * (least[c] - grow); line[Cuts * 2 - 1 - c] = bow * u + side * (most[c] + grow); }
        return line;
        void Lay(Vector2 a, Vector2 b, Span<float> least, Span<float> most)
        {
            if (a.X < b.X) (a, b) = (b, a); int from = Math.Max(0, (int)MathF.Ceiling((front - a.X) / step)), to = Math.Min(Cuts - 1, (int)MathF.Floor((front - b.X) / step)); float slope = a.X - b.X < 1e-4f ? 0 : (b.Y - a.Y) / (a.X - b.X);
            for (int c = from; c <= to; c++) { float x = a.Y + (a.X - (front - c * step)) * slope; if (x < least[c]) least[c] = x; if (x > most[c]) most[c] = x; }
        }
    }

    /// <summary>How far it is from a place inside a closed line to the line itself, in this direction (metres on the field).</summary>
    public static float Reach(ReadOnlySpan<Vector3> line, Vector3 from, Vector3 way)
    {
        float far = 0; for (int i = 0, j = line.Length - 1; i < line.Length; j = i++)
        {
            Vector3 a = line[j] - from, d = line[i] - line[j]; float cross = way.X * d.Z - way.Z * d.X; if (Math.Abs(cross) < 1e-6f) continue; float t = (a.X * d.Z - a.Z * d.X) / cross, u = (a.X * way.Z - a.Z * way.X) / cross; if (u is >= 0 and <= 1 && t > far) far = t;
        }
        return far;
    }

    /// <summary>How far a point is from a closed line, in the line's own measure; 0 inside.</summary>
    public static float Off(ReadOnlySpan<Vector2> line, Vector2 p)
    {
        bool inside = false; float best = float.PositiveInfinity;
        for (int i = 0, j = line.Length - 1; i < line.Length; j = i++)
        {
            Vector2 a = line[j], b = line[i], d = b - a; if (a.Y > p.Y != b.Y > p.Y && p.X < a.X + (p.Y - a.Y) / (b.Y - a.Y) * d.X) inside = !inside;
            float l = d.LengthSquared(), t = l < 1e-9f ? 0 : Math.Clamp((p - a).Dot(d) / l, 0, 1); best = Math.Min(best, p.DistanceSquaredTo(a + d * t));
        }
        return inside ? 0 : MathF.Sqrt(best);
    }
}
