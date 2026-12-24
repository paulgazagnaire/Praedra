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
            var at = b.Place; var (rounds, wide, within) = Fit(b.Form.V.Select(v => at * v).ToArray(), b.Form.Ix);
            if (wide < 40) { said.Add($"a {b.Kind} at {b.At.X:0}, {-b.At.Z:0} is {wide:0} m wide at the height of the ships: not in the rules"); continue; }
            foreach (var (x, z, r) in rounds) { rows.Add(string.Create(C, $"{id},rock,{n},{b.Kind},{x:0},{-z:0},{r:0},,{from}{within:0} m\"")); all++; } n++;
        }
        int g = 0; foreach (var c in place.Clouds) { foreach (var (x, z, r) in c.Rounds) rows.Add(string.Create(C, $"{id},gas,{g},,{x:0},{-z:0},{r:0},,\"drawn: {map.GetType().Name}.cs\"")); g++; }
        Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.WriteAllText(to, string.Join("\n", rows) + "\n"); said.Add($"{map.Title}: {n} bodies in {all} circles{(all > 150 ? " (TOO MANY: 150 at most)" : "")}, {g} clouds, written to {to}"); return string.Join("\n", said);
    }

    /// <summary>Lays circles over a cut: everything solid lies in a circle or within the tolerance of one, and no circle reaches farther than half of it into free space.</summary>
    static (List<(float X, float Z, float R)> Rounds, float Wide, float Within) Fit(Vector3[] v, int[] ix)
    {
        var cuts = new List<(Vector2 A, Vector2 B)>(); for (int t = 0; t + 2 < ix.Length; t += 3)
        {
            Span<Vector3> p = [v[ix[t]], v[ix[t + 1]], v[ix[t + 2]]]; Vector2? into = null, outof = null; for (int i = 0; i < 3; i++) { Vector3 a = p[i], b = p[(i + 1) % 3]; if (a.Y > 0 == b.Y > 0) continue; var q = a.Lerp(b, -a.Y / (b.Y - a.Y)); if (a.Y > 0) into = new Vector2(q.X, q.Z); else outof = new Vector2(q.X, q.Z); }
            if (into is Vector2 s && outof is Vector2 e) cuts.Add((s, e));
        }
        if (cuts.Count == 0) return ([], 0, 0); Vector2 low = cuts[0].A, high = low; foreach (var (a, b) in cuts) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); }
        float wide = Math.Max(high.X - low.X, high.Y - low.Y), within = wide > 2200 ? 110 : wide > 1000 ? 80 : wide > 400 ? 50 : 32, cell = Math.Max(wide / 180, 2); low -= Vector2.One * (cell * 2 + 50); int w = (int)((high.X - low.X + 50) / cell) + 4, h = (int)((high.Y - low.Y + 50) / cell) + 4; var solid = new bool[w * h];
        for (int y = 0; y < h; y++) // inside is where the outlines go round it, however many pieces the thing is made of
        {
            float z = low.Y + (y + 0.5f) * cell; var hits = new List<(float X, int Way)>(); foreach (var (a, b) in cuts) if (a.Y > z != b.Y > z) hits.Add((a.X + (z - a.Y) / (b.Y - a.Y) * (b.X - a.X), b.Y > a.Y ? 1 : -1)); hits.Sort((a, b) => a.X.CompareTo(b.X)); int round = 0;
            for (int i = 0; i + 1 < hits.Count; i++) { round += hits[i].Way; if (round == 0) continue; int x0 = Math.Max(0, (int)MathF.Ceiling((hits[i].X - low.X) / cell - 0.5f)), x1 = Math.Min(w - 1, (int)MathF.Floor((hits[i + 1].X - low.X) / cell - 0.5f)); for (int x = x0; x <= x1; x++) solid[y * w + x] = true; }
        }
        // free is where a small ship gets to from outside: a hollow with no way in is solid, and so is a crack narrower than 90 m
        int thick = wide > 400 ? (int)MathF.Ceiling(45 / cell) : 0; bool[] Wider(bool[] of) { if (thick == 0) return of; var to = new bool[w * h]; System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) for (int dy = -thick; dy <= thick && !to[y * w + x]; dy++) for (int dx = -thick; dx <= thick; dx++) { int qx = x + dx, qy = y + dy; if (dx * dx + dy * dy > thick * thick || qx < 0 || qy < 0 || qx >= w || qy >= h || !of[qy * w + qx]) continue; to[y * w + x] = true; break; } }); return to; }
        var shut = Wider(solid); var free = new bool[w * h]; var next = new Stack<int>(); for (int i = 0; i < w * h; i++) if ((i % w == 0 || i % w == w - 1 || i < w || i >= w * (h - 1)) && !solid[i]) { free[i] = true; next.Push(i); }
        while (next.Count > 0) { int i = next.Pop(), x = i % w, y = i / w; void Go(int q, bool there) { if (there && !free[q] && !shut[q]) { free[q] = true; next.Push(q); } } Go(i - 1, x > 0); Go(i + 1, x < w - 1); Go(i - w, y > 0); Go(i + w, y < h - 1); }
        free = Wider(free); for (int i = 0; i < w * h; i++) if (solid[i]) free[i] = false;
        var inside = Enumerable.Range(0, w * h).Where(i => !free[i]).ToList(); if (inside.Count == 0) return ([], 0, within); var shore = Enumerable.Range(0, w * h).Where(i => free[i] && (i % w > 0 && !free[i - 1] || i % w < w - 1 && !free[i + 1] || i >= w && !free[i - w] || i < w * (h - 1) && !free[i + w])).Select(i => new Vector2(i % w, i / w)).ToArray();
        var deep = new float[w * h]; System.Threading.Tasks.Parallel.ForEach(inside, i => { var p = new Vector2(i % w, i / w); float best = 1e9f; foreach (var s in shore) best = Math.Min(best, p.DistanceSquaredTo(s)); deep[i] = MathF.Sqrt(best) * cell; });
        // always the circle that covers the most of what is still bare; a circle may stand anywhere inside, as large as its place allows
        var rounds = new List<(float, float, float)>(); var open = inside.Select(i => new Vector2(i % w, i / w)).ToList(); int each = Math.Max(1, inside.Count / 2400); var may = inside.Where((_, n) => n % each == 0).Select(i => (At: new Vector2(i % w, i / w), R: deep[i] + within * 0.45f)).ToArray(); var covers = new int[may.Length];
        while (open.Count > 0)
        {
            var bare = open.ToArray(); System.Threading.Tasks.Parallel.For(0, may.Length, c => { float reach = (may[c].R + within * 0.5f) / cell; reach *= reach; int n = 0; foreach (var q in bare) if (q.DistanceSquaredTo(may[c].At) <= reach) n++; covers[c] = n; });
            int best = 0; for (int c = 1; c < covers.Length; c++) if (covers[c] > covers[best] || covers[c] == covers[best] && may[c].R > may[best].R) best = c; var (m, r) = may[best]; if (covers[best] == 0) { m = bare[0]; r = deep[(int)m.Y * w + (int)m.X] + within * 0.45f; }
            rounds.Add((low.X + (m.X + 0.5f) * cell, low.Y + (m.Y + 0.5f) * cell, r)); float far = (r + within * 0.5f) / cell; open.RemoveAll(q => q.DistanceTo(m) <= far);
        }
        // what the others cover anyway, to the full tolerance, goes: the smallest first
        var each_ = inside.Select(i => new Vector2(i % w, i / w)).ToArray(); int[] On((float X, float Z, float R) c) { var m = new Vector2((c.X - low.X) / cell - 0.5f, (c.Z - low.Y) / cell - 0.5f); float far = (c.R + within * 0.95f) / cell; far *= far; return Enumerable.Range(0, each_.Length).Where(i => each_[i].DistanceSquaredTo(m) <= far).ToArray(); }
        var on = rounds.AsParallel().AsOrdered().Select(On).ToArray(); var times = new int[each_.Length]; foreach (var o in on) foreach (int i in o) times[i]++; var stays = new bool[rounds.Count]; Array.Fill(stays, true);
        foreach (int c in Enumerable.Range(0, rounds.Count).OrderBy(c => rounds[c].Item3).ThenByDescending(c => c)) { if (on[c].Any(i => times[i] < 2)) continue; stays[c] = false; foreach (int i in on[c]) times[i]--; }
        return (rounds.Where((_, c) => stays[c]).ToList(), wide, within);
    }
}
