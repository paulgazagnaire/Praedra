using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The turrets of a hull, found in its model and swung to their targets (check G1), with barrels that kick back when they fire (check G3). The model files stay as they were approved: a turret is every piece of
/// the hull that lies wholly inside the box its builder noted (convert.js). Its corners carry its number in the alpha of their colour, and the hull's shader turns them (space_guns.gdshaderinc).
/// Places in metres, in the ship's own axes from its middle (bow -Z, up +Y, starboard +X).
/// </summary>
public static class SpaceGuns
{
    public const int Most = 20; // turrets a hull can have (the Edict has 18); the length of the lists in space_guns.gdshaderinc

    /// <summary>At: the middle of its box. Pivot: what it turns around, at the height of its barrels. Ahead: where the barrels point in the model. Long: from the pivot to the end of the barrels. Widest: how far it can turn from there (degrees).
    /// Id: its name in data/design/space-turrets.csv, null for the first four. Rise: how much higher the end of its barrels lies than their middle. Apart: metres between two shells that leave together. Size: how big its shell, its flash and its trail are beside those of the first four ships (74-every-ship §C: an Edict's shell is not a Rake's).</summary>
    public readonly record struct Gun(string Kind, Vector3 At, Vector3 Pivot, Vector3 Ahead, float Long, float Widest, string Id = null, float Rise = 0, float Apart = 9, float Size = 1)
    {
        /// <summary>How far it has to turn to point there (radians, to the left seen from above).</summary>
        public float Turn(Vector3 way) => Math.Clamp(MathF.Atan2(way.X * Ahead.Z - way.Z * Ahead.X, way.X * Ahead.X + way.Z * Ahead.Z), -Mathf.DegToRad(Widest), Mathf.DegToRad(Widest));
        public Vector3 Muzzle(float turn) => Pivot + Ahead.Rotated(Vector3.Up, turn) * Long + Vector3.Up * Rise;
    }

    /// <summary>A turret as convert.js lists it: its box, and for the later models what it turns around, where it points (level, length 1) and whether it is built into the hull. Metres, in the ship's own axes from its middle.</summary>
    internal readonly record struct Box(string Id, string Kind, Vector3 Low, Vector3 High, Vector3? Pivot, Vector3? Ahead, bool Fixed, int Barrels);

    const byte None = 255; const float OfAMandate = 60, MiddlePulse = 40; // metres: its forward turret, barrels and all; a pulse gun of middle size (they go from 28 to 68)

    /// <summary>Finds the turrets. marks: for every part, for every corner, 2 x turret, one more on a barrel, or 255.</summary>
    internal static Gun[] Find(List<ShipModels.Part> parts, Box[] boxes, Vector3 mid, out byte[][] marks)
    {
        marks = parts.Select(p => { var m = new byte[p.V.Length]; Array.Fill(m, None); return m; }).ToArray(); var guns = new Gun[boxes.Length]; var pieces = parts.SelectMany((p, i) => Pieces(p).Select(q => (Part: i, q.Corners, Low: q.Low - mid, High: q.High - mid))).ToList();
        for (int g = 0; g < boxes.Length; g++)
        {
            var (id, kind, low, high, turns, points, built, many) = boxes[g]; var give = Vector3.One * 0.7f; var own = g < Most ? pieces.Where(q => Inside(q.Low, q.High, low - give, high + give)).ToList() : new(); var at = (low + high) / 2;
            if (points is Vector3 way) { guns[g] = Known(parts, boxes[g], own, way, turns ?? at, mid, marks, g); continue; }
            // the housing is as long as it is wide, and all the rest of the box is barrel; the heavier end is the housing
            bool along = high.Z - low.Z >= high.X - low.X; float wide = along ? high.X - low.X : high.Z - low.Z, length = along ? high.Z - low.Z : high.X - low.X; Vector3 heavy = Vector3.Zero; float weight = 1e-6f;
            foreach (var q in own) { var size = q.High - q.Low; float w = size.X * size.Y * size.Z; heavy += (q.Low + q.High) / 2 * w; weight += w; }
            heavy /= weight; float sign = own.Count == 0 ? (along ? -1 : MathF.Sign(at.X)) : MathF.Sign(along ? at.Z - heavy.Z : at.X - heavy.X); var ahead = along ? new Vector3(0, 0, sign) : new Vector3(sign, 0, 0); bool only = built || wide < 0.35f * length; // barrels that stick out of the bow: they move a little, no more
            float Along(Vector3 p) => p.Dot(ahead); float end = Math.Max(Along(low), Along(high)), back = end - length; var pivot = turns ?? at + ahead * (back + wide * 0.5f - Along(at)); float y = 0; int n = 0;
            foreach (var q in own)
            {
                bool barrel = only || Math.Min(Along(q.Low), Along(q.High)) > back + wide * 0.86f; if (barrel) { y += (q.Low.Y + q.High.Y) / 2; n++; }
                foreach (int c in q.Corners) marks[q.Part][c] = (byte)(g * 2 + (barrel ? 1 : 0));
            }
            pivot.Y = n > 0 ? y / n : at.Y; guns[g] = new Gun(kind, at, pivot, ahead, end - Along(pivot), only ? 12 : 180, id);
        }
        return guns;
    }

    /// <summary>A turret whose builder says what it turns around and where it points: its barrels are the pieces that begin in front of its middle. One that is built into the hull only moves a little.</summary>
    static Gun Known(List<ShipModels.Part> parts, Box b, List<(int Part, List<int> Corners, Vector3 Low, Vector3 High)> own, Vector3 ahead, Vector3 pivot, Vector3 mid, byte[][] marks, int g)
    {
        var side = ahead.Cross(Vector3.Up); var size = b.High - b.Low; float wide = Math.Abs(side.X) * size.X + Math.Abs(side.Z) * size.Z, end = 0; var ends = new List<Vector3>();
        foreach (var q in own)
        {
            float from = 1e9f, to = -1e9f; foreach (int c in q.Corners) { float x = (parts[q.Part].V[c] - mid - pivot).Dot(ahead); from = Math.Min(from, x); to = Math.Max(to, x); } bool barrel = b.Fixed || from > wide * 0.15f && to > wide * 0.45f;
            foreach (int c in q.Corners) { marks[q.Part][c] = (byte)(g * 2 + (barrel ? 1 : 0)); if (barrel) ends.Add(parts[q.Part].V[c] - mid - pivot); } if (barrel) end = Math.Max(end, to);
        }
        if (ends.Count == 0) { var far = (b.Low + b.High) / 2 - pivot; end = Math.Abs(ahead.X) * size.X * 0.5f + Math.Abs(ahead.Z) * size.Z * 0.5f + far.Dot(ahead); ends.Add(far); }
        var last = ends.Where(p => p.Dot(ahead) > end * 0.9f).ToList(); if (last.Count == 0) last = ends; float left = last.Min(p => p.Dot(side)), right = last.Max(p => p.Dot(side));
        return new Gun(b.Kind, (b.Low + b.High) / 2, pivot + (b.Fixed ? side * ((left + right) / 2) : Vector3.Zero), ahead, end, b.Fixed ? 12 : 180, b.Id, last.Average(p => p.Y), b.Barrels > 1 ? Math.Clamp((right - left) / (b.Barrels - 0.6f), 5, 26) : 9, b.Kind switch { "heavy" => Math.Clamp(MathF.Pow(Math.Max(size.X, size.Z) / OfAMandate, 0.6f), 0.72f, 1.8f), "pulse" => Math.Clamp(MathF.Pow(Math.Max(size.X, size.Z) / MiddlePulse, 0.6f), 0.8f, 1.45f), _ => 1 });
    }

    static bool Inside(Vector3 a, Vector3 b, Vector3 low, Vector3 high) => a.X >= low.X && a.Y >= low.Y && a.Z >= low.Z && b.X <= high.X && b.Y <= high.Y && b.Z <= high.Z;

    /// <summary>The pieces a part is made of: faces that hang together.</summary>
    static IEnumerable<(List<int> Corners, Vector3 Low, Vector3 High)> Pieces(ShipModels.Part p)
    {
        var same = new Dictionary<Vector3I, int>(); var up = new int[p.V.Length]; for (int i = 0; i < up.Length; i++) { var key = (Vector3I)(p.V[i] * 20).Round(); if (!same.TryGetValue(key, out int k)) same[key] = k = i; up[i] = k; }
        int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        for (int t = 0; t < p.Idx.Length; t += 3) { int a = Top(p.Idx[t]), b = Top(p.Idx[t + 1]), c = Top(p.Idx[t + 2]); up[b] = a; up[Top(c)] = a; }
        var found = new Dictionary<int, (List<int> Corners, Vector3 Low, Vector3 High)>();
        for (int i = 0; i < up.Length; i++) { int k = Top(i); var v = p.V[i]; if (!found.TryGetValue(k, out var q)) q = (new List<int>(), v, v); q.Corners.Add(i); found[k] = (q.Corners, q.Low.Min(v), q.High.Max(v)); }
        return found.Values;
    }
}
