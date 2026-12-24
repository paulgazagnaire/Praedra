using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using Praedra.Core.Data;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The ground of a place as the rules read it, data/design/space-maps/ID.csv: written from what is drawn (what you see is what stops a ship), and read for a first try-out of the place with the four ships of the first battle.
/// Until the rules' own loader is there (order 77 A); then the reading here goes.
/// </summary>
public static class SpaceGroundFile
{
    const string Head = "scene,kind,id,name,x_m,y_m,radius_m,heading_deg,source"; static readonly CultureInfo C = CultureInfo.InvariantCulture;
    /// <summary>The folder the drawings of the ground are kept in: beside the game's project (only while we build it).</summary>
    static string Kept => Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data", "design", "space-maps"));

    // ---------------------------------------------------------------- reading

    /// <summary>"map:rings" is that place with the first battle's ships at its two starts; any other name is a set-up of space-scenes.csv.</summary>
    public static Rules.SpaceScene Scene(string design, string setup)
    {
        if (!setup.StartsWith("map:", StringComparison.Ordinal)) return Rules.SpaceScene.Load(design, setup);
        string id = setup[4..], file = Path.Combine(design, "space-maps", id + ".csv"); var first = Rules.SpaceScene.Load(design, "first"); if (!File.Exists(file)) file = Path.Combine(Kept, id + ".csv");
        if (!File.Exists(file)) return id == SpaceMap.First ? first with { Name = id } : throw new FileNotFoundException($"no ground for the place {id}: write it with --space-still x outlines={id}", file);
        var t = CsvTable.Load(file); long radius = 7500000; var rocks = new SortedDictionary<int, (string Kind, List<Rules.Circle> C)>(); var gas = new SortedDictionary<int, (string Kind, List<Rules.Circle> C)>(); var looks = new Dictionary<int, string>(); var sides = new (long X, long Y, int H)[] { (0, -6300000, 0), (0, 6300000, 180) };
        for (int r = 0; r < t.RowCount; r++)
        {
            string kind = t.Get(r, "kind").Trim(), name = t.Get(r, "name").Trim(); int n = t.GetInt(r, "id"); if (kind == "look") { looks[n] = name; continue; } if (kind == "field") { radius = t.GetInt(r, "radius_m") * 1000L; continue; } long x = t.GetInt(r, "x_m") * 1000L, y = t.GetInt(r, "y_m") * 1000L;
            if (kind == "side") { sides[n] = (x, y, t.GetInt(r, "heading_deg")); continue; } var d = kind == "gas" ? gas : rocks; if (!d.TryGetValue(n, out var s)) d[n] = s = (name, new()); s.C.Add(new Rules.Circle(x, y, t.GetInt(r, "radius_m") * 1000L));
        }
        static ImmutableArray<Rules.SpaceShape> Shapes(SortedDictionary<int, (string Kind, List<Rules.Circle> C)> d, Dictionary<int, string> looks) => d.Select(k => new Rules.SpaceShape(k.Key, k.Value.Kind, k.Value.C.ToImmutableArray()) { Look = looks?.GetValueOrDefault(k.Key) }).ToImmutableArray();
        // the four ships as they stand to each other in the first battle, turned to where this side looks
        Rules.SpaceStart Stand(Rules.SpaceStart s)
        {
            int side = s.Y < 0 ? 0 : 1; var (x, y, h) = sides[side]; double a = (h - side * 180) * Math.PI / 180, dx = s.X, dy = s.Y - (side == 0 ? -6300000 : 6300000); return s with { X = x + (long)(dx * Math.Cos(a) + dy * Math.Sin(a)), Y = y + (long)(-dx * Math.Sin(a) + dy * Math.Cos(a)), Heading = Rules.SpaceMath.Wrap(h * (long)Rules.SpaceMath.Degree) };
        }
        return new Rules.SpaceScene(id, radius, Shapes(rocks, looks), Shapes(gas, null), first.Ships.Select(Stand).ToImmutableArray());
    }

    // ---------------------------------------------------------------- writing: what is drawn becomes what stops a ship

    /// <summary>Cuts every body of a place at the height of the ships, lays circles over the cuts and writes the ground file. Starts that are in it already stay. Returns what it did, in words.</summary>
    public static string Write(SpaceMap map, string to = null)
    {
        if (map.Id == SpaceMap.First) return "The Shallows keeps its ground as it is: not one circle may move."; to ??= Path.Combine(Kept, map.Id + ".csv"); var place = SpacePlace.Field(map.Id); var said = new List<string>(); var rows = new List<string> { Head };
        string from = $"\"drawn: {map.GetType().Name}.cs, cut at the height of the ships, circles fitted within ", id = map.Id; rows.Add(string.Create(C, $"{id},field,0,,0,0,{place.Radius:0},,\"72-space-itself.md B\""));
        var kept = File.Exists(to) ? File.ReadAllLines(to).Where(l => l.StartsWith(id + ",side,", StringComparison.Ordinal)).ToArray() : []; rows.AddRange(kept.Length == 2 ? kept : [$"{id},side,0,,0,-6300,,0,\"72-space-itself.md B (as in the first battle)\"", $"{id},side,1,,0,6300,,180,\"72-space-itself.md B (as in the first battle)\""]);

        int n = 0, all = 0; foreach (var b in place.Bodies)
        {
            var at = b.Place; var (rounds, wide, within) = Fit(b.Form.V.Select(v => at * v).ToArray(), b.Form.Ix, b.Hollow);
            if (wide < 40) { said.Add($"a {b.Kind} at {b.At.X:0}, {-b.At.Z:0} is {wide:0} m wide at the height of the ships: not in the rules"); continue; }
            foreach (var (x, z, r) in rounds) { rows.Add(string.Create(C, $"{id},rock,{n},{b.Kind},{x:0},{-z:0},{r:0},,{from}{within:0} m\"")); all++; } n++;
        }
        int g = 0; foreach (var c in place.Clouds) { foreach (var (x, z, r) in c.Rounds) rows.Add(string.Create(C, $"{id},gas,{g},,{x:0},{-z:0},{r:0},,\"drawn: {map.GetType().Name}.cs\"")); g++; }
        Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.WriteAllText(to, string.Join("\n", rows) + "\n"); said.Add($"{map.Title}: {n} bodies in {all} circles{(all > 150 ? " (TOO MANY: 150 at most)" : "")}, {g} clouds, written to {to}"); return string.Join("\n", said);
    }

    /// <summary>Gaps up to twice as wide as reach are filled: first everything grows by it, then all of it shrinks again.</summary>
    static bool[] Closed(bool[] s, int w, int h, int reach)
    {
        bool[] Grown(bool[] from, bool what, bool edge) { var to = (bool[])from.Clone(); System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { if (from[y * w + x] == what) continue; bool near = false; for (int dy = -reach; dy <= reach && !near; dy++) for (int dx = -reach; dx <= reach && !near; dx++) { if (dx * dx + dy * dy > reach * reach) continue; int a = x + dx, b = y + dy; near = a < 0 || b < 0 || a >= w || b >= h ? edge : from[b * w + a] == what; } if (near) to[y * w + x] = what; } }); return to; }
        return Grown(Grown(s, true, false), false, true);
    }

    /// <summary>Lays circles over a cut: everything solid lies in a circle or within the tolerance of one, and no circle reaches farther than half of it into free space.</summary>
    static (List<(float X, float Z, float R)> Rounds, float Wide, float Within) Fit(Vector3[] v, int[] ix, bool hollow = false)
    {
        var cuts = new List<(Vector2 A, Vector2 B)>(); for (int t = 0; t + 2 < ix.Length; t += 3)
        {
            Span<Vector3> p = [v[ix[t]], v[ix[t + 1]], v[ix[t + 2]]]; Vector2? into = null, outof = null; for (int i = 0; i < 3; i++) { Vector3 a = p[i], b = p[(i + 1) % 3]; if (a.Y > 0 == b.Y > 0) continue; var q = a.Lerp(b, -a.Y / (b.Y - a.Y)); if (a.Y > 0) into = new Vector2(q.X, q.Z); else outof = new Vector2(q.X, q.Z); }
            if (into is Vector2 s && outof is Vector2 e) cuts.Add((s, e));
        }
        if (cuts.Count == 0) return ([], 0, 0); Vector2 low = cuts[0].A, high = low; foreach (var (a, b) in cuts) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); }
        float wide = Math.Max(high.X - low.X, high.Y - low.Y), within = wide > 1000 ? hollow ? 105 : 75 : wide > 400 ? hollow ? 80 : 50 : 30, cell = Math.Max(wide / 180, 2); int reach = hollow ? (int)MathF.Ceiling(75 / cell) : 0, rim = reach + 2; low -= Vector2.One * cell * rim; int w = (int)((high.X - low.X) / cell) + 2 + rim, h = (int)((high.Y - low.Y) / cell) + 2 + rim; var solid = new bool[w * h];
        for (int y = 0; y < h; y++) // inside is where the outlines go round it, however many pieces the thing is made of
        {
            float z = low.Y + (y + 0.5f) * cell; var hits = new List<(float X, int Way)>(); foreach (var (a, b) in cuts) if (a.Y > z != b.Y > z) hits.Add((a.X + (z - a.Y) / (b.Y - a.Y) * (b.X - a.X), b.Y > a.Y ? 1 : -1)); hits.Sort((a, b) => a.X.CompareTo(b.X)); int round = 0;
            for (int i = 0; i + 1 < hits.Count; i++) { round += hits[i].Way; if (round == 0) continue; int x0 = Math.Max(0, (int)MathF.Ceiling((hits[i].X - low.X) / cell - 0.5f)), x1 = Math.Min(w - 1, (int)MathF.Floor((hits[i + 1].X - low.X) / cell - 0.5f)); for (int x = x0; x <= x1; x++) solid[y * w + x] = true; }
        }
        if (hollow) { solid = new bool[w * h]; foreach (var (a, b) in cuts) { int n = (int)(a.DistanceTo(b) / cell * 1.5f) + 1; for (int i = 0; i <= n; i++) { var p = (a.Lerp(b, i / (float)n) - low) / cell; solid[Math.Clamp((int)p.Y, 0, h - 1) * w + Math.Clamp((int)p.X, 0, w - 1)] = true; } } solid = Closed(solid, w, h, reach); }
        var free = new bool[w * h]; var next = new Stack<int>(); next.Push(0); free[0] = true; while (next.Count > 0) { int i = next.Pop(), x = i % w, y = i / w; void Go(int q, bool there) { if (there && !free[q] && !solid[q]) { free[q] = true; next.Push(q); } } Go(i - 1, x > 0); Go(i + 1, x < w - 1); Go(i - w, y > 0); Go(i + w, y < h - 1); } // a hollow nobody can fly into is solid
        var inside = Enumerable.Range(0, w * h).Where(i => !free[i]).ToList(); if (inside.Count == 0) return ([], 0, within); var shore = Enumerable.Range(0, w * h).Where(i => free[i] && (i % w > 0 && !free[i - 1] || i % w < w - 1 && !free[i + 1] || i >= w && !free[i - w] || i < w * (h - 1) && !free[i + w])).Select(i => new Vector2(i % w, i / w)).ToArray();
        var deep = new float[w * h]; System.Threading.Tasks.Parallel.ForEach(inside, i => { var p = new Vector2(i % w, i / w); float best = 1e9f; foreach (var s in shore) best = Math.Min(best, p.DistanceSquaredTo(s)); deep[i] = MathF.Sqrt(best) * cell; });
        // from one end of its length to the other: the outermost place that still lies open, and of all circles that cover it the one that covers most. Half as many as with the deepest place first.
        var rounds = new List<(float, float, float)>(); var tries = inside.Where(i => i % w % 2 == 0 && i / w % 2 == 0).ToArray(); double mx = inside.Average(i => i % w), my = inside.Average(i => i / w), xx = 0, xy = 0, yy = 0; foreach (int i in inside) { double x = i % w - mx, y = i / w - my; xx += x * x; xy += x * y; yy += y * y; }
        double lean = 0.5 * Math.Atan2(2 * xy, xx - yy); float ax = (float)Math.Cos(lean), ay = (float)Math.Sin(lean); var thick = inside.Where(i => deep[i] >= 20).ToArray(); if (thick.Length == 0) thick = inside.ToArray(); // what is thinner than 40 m stops nobody: the tips of splinters need no circle
        var open = inside.AsParallel().Where(i => thick.Any(j => { int x = i % w - j % w, y = i / w - j / w; return (x * x + y * y) * cell * cell <= deep[j] * deep[j]; })).OrderBy(i => i % w * ax + i / w * ay).ThenBy(i => i).ToList();
        bool Covers(int at, int i) { float far = (deep[at] + within * 0.95f) / cell; int x = i % w - at % w, y = i / w - at / w; return x * x + y * y <= far * far; }
        while (open.Count > 0)
        {
            int first = open[0]; var can = tries.Where(k => Covers(k, first)).Append(first).ToArray(); var gain = new int[can.Length]; System.Threading.Tasks.Parallel.For(0, can.Length, k => { int n = 0; foreach (int i in open) if (Covers(can[k], i)) n++; gain[k] = n; });
            int best = can[Enumerable.Range(0, can.Length).MaxBy(k => (gain[k], deep[can[k]], -k))]; rounds.Add((low.X + (best % w + 0.5f) * cell, low.Y + (best / w + 0.5f) * cell, deep[best] + within * 0.45f)); open.RemoveAll(i => Covers(best, i));
        }
        return (rounds, wide, within);
    }
}
