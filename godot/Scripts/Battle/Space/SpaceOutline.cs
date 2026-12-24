using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The outline of a hull as the camera sees it, laid on the field: for the white edge of a chosen ship, the thin one of a ship under the pointer, a ship at its goal, and to find out what a click hits.</summary>
public static class SpaceOutline
{
    const int Cuts = 34, Round = 10; // cuts across the hull from bow to stern, and how many of its outermost points each keeps
    static readonly Dictionary<string, Vector3[]> _ribs = new(StringComparer.Ordinal);

    /// <summary>Worked out beside the window, before the ship is seen for the first time.</summary>
    public static void Prepare(SpaceShips.Kind k) => Ribs(k);

    static Vector3[] Ribs(SpaceShips.Kind k)
    {
        lock (_ribs)
        {
            if (_ribs.TryGetValue(k.Name, out var known)) return known; var all = new Vector3[Cuts * Round]; var best = new float[Cuts * Round]; Array.Fill(best, float.NegativeInfinity); float low = -k.Length * 0.498f, step = k.Length * 0.996f / (Cuts - 1); var ways = new Vector2[Round];
            for (int i = 0; i < Round; i++) ways[i] = Vector2.FromAngle(i * Mathf.Tau / Round);
            void Put(int cut, Vector3 p) { for (int i = 0; i < Round; i++) { float far = ways[i].X * p.X + ways[i].Y * p.Y; if (far > best[cut * Round + i]) { best[cut * Round + i] = far; all[cut * Round + i] = p; } } }
            for (int t = 0; t < k.Skin.Length; t += 3) for (int e = 0; e < 3; e++)
            {
                Vector3 a = k.Skin[t + e], b = k.Skin[t + (e + 1) % 3]; if (a.Z > b.Z) (a, b) = (b, a); int from = Math.Max(0, (int)MathF.Ceiling((a.Z - low) / step)), to = Math.Min(Cuts - 1, (int)MathF.Floor((b.Z - low) / step));
                for (int c = from; c <= to; c++) { float z = low + c * step; Put(c, b.Z - a.Z < 1e-3f ? a : a.Lerp(b, (z - a.Z) / (b.Z - a.Z))); }
            }
            for (int c = 0; c < Cuts; c++) if (best[c * Round] == float.NegativeInfinity) for (int i = 0; i < Round; i++) all[c * Round + i] = new Vector3(0, 0, low + c * step); // a gap in the hull: it hangs together there
            return _ribs[k.Name] = all;
        }
    }

    /// <summary>A closed line around the hull in this pose, on the field, as a camera there (metres from the ship) sees it. grow: metres wider all round.</summary>
    public static Vector3[] Of(SpaceShips.Kind k, Transform3D pose, Vector3 camera, float grow = 0)
    {
        var ribs = Ribs(k); var line = new Vector3[Cuts * 2]; var bow = -pose.Basis.Z; bow.Y = 0; bow = bow.Normalized(); var side = new Vector3(-bow.Z, 0, bow.X); camera += pose.Origin;
        for (int c = 0; c < Cuts; c++)
        {
            float least = 1e9f, most = -1e9f; Vector3 left = default, right = default;
            for (int i = 0; i < Round; i++) { var p = pose * ribs[c * Round + i]; p = camera + (p - camera) * (camera.Y / Math.Max(1, camera.Y - p.Y)); float x = p.Dot(side); if (x < least) { least = x; left = p; } if (x > most) { most = x; right = p; } }
            float end = grow * (c == 0 ? 1 : c == Cuts - 1 ? -1 : 0); line[c] = left - side * grow + bow * end; line[Cuts * 2 - 1 - c] = right + side * grow + bow * end;
        }
        return line;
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
