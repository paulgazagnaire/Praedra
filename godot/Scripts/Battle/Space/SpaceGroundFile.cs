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

    /// <summary>A fight of space-fights.csv by its id; "map:rings" is that place with the first battle's ships at its two starts, "map:rings@180" the same turned half round; "map:rings+Ark:0:100:200:100,..." the same with old wrecks there, as they lie in the place's own file (order 108); any other name is a set-up of space-scenes.csv.</summary>
    public static Rules.SpaceScene Scene(string design, string setup, Rules.SpaceData rules = null)
    {
        if (rules != null && Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == setup) is { } fight) return fight.On(Rules.AdmiralGrade.Normal).Scene(design, rules); // the enemy without a page is Normal: with the ship that comes from there on
        if (!setup.StartsWith("map:", StringComparison.Ordinal)) return Rules.SpaceScene.Load(design, setup);
        if (setup.Split('+', 2) is [_, var wrecks]) return Rules.SpaceScene.Of(Rules.SpaceGround.Load(design, Named(setup).Id).Turned(Named(setup).Lies, false) with { Wrecks = [.. wrecks.Split(',').Select(Rules.OldWreck.Parse)] }, Rules.SpaceFleet.Of("Mandate", "Writ"), Rules.SpaceFleet.Of("Rake", "Wasp"), -1, 0, rules);
        var first = Rules.SpaceScene.Load(design, "first"); var (id, lies) = Named(setup); var ground = Rules.SpaceGround.Load(design, id).Turned(lies, false); if (ground.Id == SpaceMap.First && lies == 0) return first with { Name = ground.Id };
        // the four ships as they stand to each other in the first battle, turned to where this side looks
        Rules.SpaceStart Stand(Rules.SpaceStart s)
        {
            int side = s.Y < 0 ? 0 : 1; var (x, y, h) = ground.Sides[side]; double a = Rules.SpaceMath.Wrap(h - side * 180L * Rules.SpaceMath.Degree) / (double)Rules.SpaceMath.Degree * Math.PI / 180, dx = s.X, dy = s.Y - (side == 0 ? -6300000 : 6300000); return s with { X = x + (long)(dx * Math.Cos(a) + dy * Math.Sin(a)), Y = y + (long)(-dx * Math.Sin(a) + dy * Math.Cos(a)), Heading = h };
        }
        return new Rules.SpaceScene(ground.Id, ground.RadiusMm, ground.Rocks, ground.Gas, first.Ships.Select(Stand).ToImmutableArray()) { Ground = ground };
    }
    /// <summary>The place of "map:storm@90", and how far it is turned.</summary>
    public static (string Id, int Lies) Named(string setup) { var p = setup[4..].Split('+')[0].Split('@'); return (p[0], p.Length > 1 ? int.Parse(p[1], C) : 0); }

    // ---------------------------------------------------------------- writing: what is drawn becomes what stops a ship

    /// <summary>Cuts every body of a place at the height of the ships, lays circles over the cuts and writes the ground file. Starts and marks that are in it already stay; whoever moves the body under a mark moves the mark. Returns what it did, in words.</summary>
    public static string Write(SpaceMap map, string to = null)
    {
        if (map.Id == SpaceMap.First) return "The Shallows keeps its ground as it is: not one circle may move."; to ??= Path.Combine(Kept, map.Id + ".csv"); var place = SpacePlace.Field(map.Id); var said = new List<string>(); var rows = new List<string> { Head };
        string from = $"\"drawn: {map.GetType().Name}.cs, cut at the height of the ships, circles fitted within ", id = map.Id; rows.Add(string.Create(C, $"{id},field,0,,0,0,{place.Radius:0},,\"72-space-itself.md B\""));
        var kept = File.Exists(to) ? File.ReadAllLines(to).Where(l => l.StartsWith(id + ",side,", StringComparison.Ordinal)).ToArray() : []; if (File.Exists(to)) rows.AddRange(File.ReadAllLines(to).Where(l => l.StartsWith(id + ",near,", StringComparison.Ordinal))); rows.AddRange(kept.Length == 2 ? kept : [$"{id},side,0,,0,-6300,,0,\"72-space-itself.md B (as in the first battle)\"", $"{id},side,1,,0,6300,,180,\"72-space-itself.md B (as in the first battle)\""]); if (File.Exists(to)) rows.AddRange(File.ReadAllLines(to).Where(l => l.StartsWith(id + ",mark,", StringComparison.Ordinal)));
        int n = 0, all = 0; foreach (var b in place.Bodies)
        {
            var at = b.Place; var (rounds, wide, within) = Fit(b.Form.V.Select(v => at * v).ToArray(), b.Form.Ix, b.Hollow);
            if (wide < 40) { said.Add($"a {b.Kind} at {b.At.X:0}, {-b.At.Z:0} is {wide:0} m wide at the height of the ships: not in the rules"); continue; }
            foreach (var (x, z, r) in rounds) { rows.Add(string.Create(C, $"{id},rock,{n},{b.Kind},{x:0},{-z:0},{r:0},,{from}{within:0} m\"")); all++; }
            if (b.InWide is { } far) rows.Add(Far(b, rounds, far)); n++;
        }
        // where the middle of its circles stands in the wide field, as the rules move them: a row `wide`
        string Far(SpaceBody b, List<(float X, float Z, float R)> rounds, Vector3 to)
        {
            float x = (rounds.Min(c => c.X - c.R) + rounds.Max(c => c.X + c.R)) / 2, z = (rounds.Min(c => c.Z - c.R) + rounds.Max(c => c.Z + c.R)) / 2;
            return string.Create(C, $"{id},wide,{n},,{to.X + (x - b.At.X) * SpaceMap.WideSizes:0},{-(to.Z + (z - b.At.Z) * SpaceMap.WideSizes):0},,,\"drawn: {map.GetType().Name}.cs: in the wide field it stands elsewhere\"");
        }
        int g = 0; foreach (var c in place.Clouds.Where(c => !c.Beyond)) { foreach (var (x, z, r) in c.Rounds) rows.Add(string.Create(C, $"{id},gas,{g},,{x:0},{-z:0},{r:0},,\"drawn: {map.GetType().Name}.cs\"")); g++; }
        Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.WriteAllText(to, string.Join("\n", rows) + "\n"); said.Add($"{map.Title}: {n} bodies in {all} circles{(all > 150 ? " (TOO MANY: 150 at most)" : "")}, {g} clouds, written to {to}"); return string.Join("\n", said);
    }

    /// <summary>
    /// Is every body still the one that the rules know? What is drawn is cut anew at the height of the ships and laid over its circles in the ground file. The circles were never exact (<see cref="Fit"/>: half of its tolerance either way), so only what goes beyond that counts:
    /// how much is drawn outside of them, as a part of the whole (there a player flies through a hull that he sees), how far out the farthest of it is in metres, and how much of the circles has nothing drawn near it (a wall that he does not see).
    /// </summary>
    public static IEnumerable<(string What, float Outside, float Farthest, float Empty)> Compare(SpaceMap map, string design)
    {
        if (map.Id == SpaceMap.First) yield break; // its ground was laid by hand
        var told = File.ReadAllLines(Path.Combine(design, "space-maps", map.Id + ".csv")).Select(l => l.Split(',')).Where(l => l.Length > 6 && l[1] == "rock").GroupBy(l => int.Parse(l[2], C)).ToDictionary(g => g.Key, g => g.Select(l => (At: new Vector2(float.Parse(l[4], C), -float.Parse(l[5], C)), R: float.Parse(l[6], C))).ToArray());
        int n = 0; foreach (var b in SpacePlace.Field(map.Id).Bodies)
        {
            var at = b.Place; var v = b.Form.V.Select(q => at * q).ToArray(); var cuts = Cuts(v, b.Form.Ix); if (cuts.Count == 0) continue; string what = string.Create(C, $"{b.Kind} {n} at {b.At.X:0}, {-b.At.Z:0}"); var rounds = told.GetValueOrDefault(n) ?? [];
            var g = Solid(cuts, b.Hollow, rounds.Length == 0 ? 0 : rounds.Max(c => c.R)); if (g.Wide < 40) continue; if (!told.Remove(n++)) { yield return (what + ", which the file does not have", 1, g.Wide, 0); continue; }
            float slack = g.Within * 0.5f + 10; int by = (int)MathF.Ceiling(slack / g.Cell), all = 0, outside = 0, empty = 0; float far = 0; var solid = g.Free.Select(f => !f).ToArray(); var near = Wider(solid, g.W, g.H, by);
            int thin = (int)MathF.Round(20 / g.Cell); var thick = Wider(Wider(g.Free, g.W, g.H, thin).Select(f => !f).ToArray(), g.W, g.H, thin); if (!thick.Contains(true)) thick = solid; // what is thinner than 40 m stops nobody and has no circle
            for (int i = 0; i < g.W * g.H; i++) { var p = g.Low + new Vector2(i % g.W + 0.5f, i / g.W + 0.5f) * g.Cell; float off = rounds.Min(c => p.DistanceTo(c.At) - c.R); if (off < 0 || thick[i]) all++; if (thick[i]) { far = Math.Max(far, off); if (off > slack) outside++; } else if (off < 0 && !near[i]) empty++; }
            float Part(int cells) => cells * g.Cell * g.Cell < 2500 ? 0 : cells / (float)all; // a spot smaller than 50 by 50 m is no wall, however small the body is
            yield return (what, Part(outside), far, Part(empty));
        }
        foreach (int left in told.Keys.Order()) yield return (string.Create(C, $"body {left} of the file, which is not drawn"), 0, 0, 1);
    }

    /// <summary>
    /// What the player sees of a rock beyond its circles, for ships that lie right beside it (order 216): the circles are laid within up to 110 m, and below the ships a rock may be wider than at their height. Every body is cut at the height of the ships and every 25 m up to
    /// <paramref name="deep"/> m below and above; over all of that together circles are laid within 40 m. count: only say how far it goes. Rows for data/design/space-rims.csv.
    /// </summary>
    public static (List<string> Rows, string Said) Rims(string id, string design, Rules.SpaceData rules, SpaceScreen screen, int deep, bool count)
    {
        var scene = Rules.SpaceScene.Of(Rules.SpaceGround.Load(design, id), Rules.SpaceFleet.Of("Mandate", "Writ"), Rules.SpaceFleet.Of("Rake", "Wasp"), -1, 1, rules); var place = SpacePlace.Of(SpaceLog.Start(scene, rules, Rules.SpaceBattle.Create(scene, rules, 1).View(0), screen));
        var rounds = scene.Rocks.SelectMany(r => r.Circles.Select(c => (r.Id, At: new Vector2(c.X / 1000f, -c.Y / 1000f), R: c.R / 1000f))).ToArray(); var rows = new List<string>(); var far = new SortedDictionary<int, float>(); if (rounds.Length == 0) return (rows, $"{id}: no rocks");
        foreach (var (v, ix, hollow) in place.Bodies.Select(b => (V: b.Form.V.Select(q => b.Place * q).ToArray(), b.Form.Ix, b.Hollow)).Concat(SpaceTurnCheck.Drawn(place).Skip(place.Bodies.Count()).Select(b => (b.V, b.Ix, false))))
        {
            var level = Cuts(v, ix); if (level.Count == 0) continue; Vector2 low = level[0].A, high = low; foreach (var (a, b) in level) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); } if (Math.Max(high.X - low.X, high.Y - low.Y) < 40) continue; // not in the rules
            var levels = new List<(bool[] Free, int W, int H, Vector2 Low, float Cell)>(); int rock = rounds.MinBy(c => (c.At - (low + high) / 2).Length() - c.R).Id;
            for (int y = -deep; y <= deep; y += 25)
            {
                var cuts = Cuts(v.Select(q => q with { Y = q.Y - y }).ToArray(), ix); if (cuts.Count == 0) continue; var g = Solid(cuts, hollow); levels.Add((g.Free, g.W, g.H, g.Low, g.Cell)); float most = 0; low = low.Min(g.Low); high = high.Max(g.Low + new Vector2(g.W, g.H) * g.Cell);
                for (int i = 0; i < g.W * g.H; i++) if (!g.Free[i]) { var p = g.Low + new Vector2(i % g.W + 0.5f, i / g.W + 0.5f) * g.Cell; most = Math.Max(most, rounds.Min(c => p.DistanceTo(c.At) - c.R)); }
                far[y] = Math.Max(far.GetValueOrDefault(y), most);
            }
            if (count) continue;
            // all heights in one picture from above, and circles over that
            float cell = Math.Max(Math.Max(high.X - low.X, high.Y - low.Y) / 200, 3); low -= Vector2.One * cell * 2; int w = (int)((high.X - low.X) / cell) + 4, h = (int)((high.Y - low.Y) / cell) + 4; var free = new bool[w * h];
            for (int i = 0; i < w * h; i++) { var p = low + new Vector2(i % w + 0.5f, i / w + 0.5f) * cell; free[i] = levels.All(g => { var q = (p - g.Low) / g.Cell; int x = (int)MathF.Floor(q.X), y = (int)MathF.Floor(q.Y); return x < 0 || y < 0 || x >= g.W || y >= g.H || g.Free[y * g.W + x]; }); }
            foreach (var (x, z, r) in Lay(free, w, h, low, cell, 40)) rows.Add(string.Create(C, $"{id},{rock},{x:0},{-z:0},{r:0}"));
        }
        return (rows, string.Create(C, $"{id}: {rounds.Length} circles, {rows.Count} of their own for the rim; drawn beyond the circles by height: {string.Join(", ", far.Select(f => $"{f.Key}: {f.Value:0}"))}"));
    }

    /// <summary>The lines in which a thing cuts the height of the ships.</summary>
    public static List<(Vector2 A, Vector2 B)> Cuts(Vector3[] v, int[] ix)
    {
        var cuts = new List<(Vector2 A, Vector2 B)>(); for (int t = 0; t + 2 < ix.Length; t += 3)
        {
            Span<Vector3> p = [v[ix[t]], v[ix[t + 1]], v[ix[t + 2]]]; Vector2? into = null, outof = null; for (int i = 0; i < 3; i++) { Vector3 a = p[i], b = p[(i + 1) % 3]; if (a.Y > 0 == b.Y > 0) continue; var q = a.Lerp(b, -a.Y / (b.Y - a.Y)); if (a.Y > 0) into = new Vector2(q.X, q.Z); else outof = new Vector2(q.X, q.Z); }
            if (into is Vector2 s && outof is Vector2 e) cuts.Add((s, e));
        }
        return cuts;
    }

    /// <summary>What of a cut is solid, on a grid: everything a small ship cannot get to from outside. Within: how exactly circles are laid over a thing of this size. room: so many metres of free space round it at least.</summary>
    static (bool[] Free, int W, int H, Vector2 Low, float Cell, float Wide, float Within) Solid(List<(Vector2 A, Vector2 B)> cuts, bool hollow, float room = 0)
    {
        Vector2 low = cuts[0].A, high = low; foreach (var (a, b) in cuts) { low = low.Min(a).Min(b); high = high.Max(a).Max(b); }
        float wide = Math.Max(high.X - low.X, high.Y - low.Y), within = hollow ? wide > 1000 ? 105 : wide > 400 ? 80 : 30 : wide > 2200 ? 110 : wide > 1000 ? 80 : wide > 600 ? 66 : wide > 400 ? 50 : wide > 200 ? 38 : 30, cell = Math.Max(wide / 180, 2), reach = hollow ? 75 : 45, round_ = Math.Max(reach, room); low -= Vector2.One * (cell * 2 + round_ + 5); int w = (int)((high.X - low.X + round_ + 5) / cell) + 4, h = (int)((high.Y - low.Y + round_ + 5) / cell) + 4; var solid = new bool[w * h];
        for (int y = 0; y < h; y++) // inside is where the outlines go round it, however many pieces the thing is made of
        {
            float z = low.Y + (y + 0.5f) * cell; var hits = new List<(float X, int Way)>(); foreach (var (a, b) in cuts) if (a.Y > z != b.Y > z) hits.Add((a.X + (z - a.Y) / (b.Y - a.Y) * (b.X - a.X), b.Y > a.Y ? 1 : -1)); hits.Sort((a, b) => a.X.CompareTo(b.X)); int round = 0;
            for (int i = 0; i + 1 < hits.Count; i++) { round += hits[i].Way; if (round == 0) continue; int x0 = Math.Max(0, (int)MathF.Ceiling((hits[i].X - low.X) / cell - 0.5f)), x1 = Math.Min(w - 1, (int)MathF.Floor((hits[i + 1].X - low.X) / cell - 0.5f)); for (int x = x0; x <= x1; x++) solid[y * w + x] = true; }
        }
        // a thing built of girders and plates: only its walls are solid, not what they go round
        if (hollow) { solid = new bool[w * h]; foreach (var (a, b) in cuts) { int n = (int)(a.DistanceTo(b) / cell * 1.5f) + 1; for (int i = 0; i <= n; i++) { var p = (a.Lerp(b, i / (float)n) - low) / cell; solid[Math.Clamp((int)p.Y, 0, h - 1) * w + Math.Clamp((int)p.X, 0, w - 1)] = true; } } }
        // free is where a small ship gets to from outside: a hollow with no way in is solid, and so is a crack narrower than 90 m (150 m between girders)
        int narrow = hollow || wide > 400 ? (int)MathF.Ceiling(reach / cell) : 0;
        var shut = Wider(solid, w, h, narrow); var free = new bool[w * h]; var next = new Stack<int>(); for (int i = 0; i < w * h; i++) if ((i % w == 0 || i % w == w - 1 || i < w || i >= w * (h - 1)) && !solid[i]) { free[i] = true; next.Push(i); }
        while (next.Count > 0) { int i = next.Pop(), x = i % w, y = i / w; void Go(int q, bool there) { if (there && !free[q] && !shut[q]) { free[q] = true; next.Push(q); } } Go(i - 1, x > 0); Go(i + 1, x < w - 1); Go(i - w, y > 0); Go(i + w, y < h - 1); }
        free = Wider(free, w, h, narrow); for (int i = 0; i < w * h; i++) if (solid[i]) free[i] = false;
        return (free, w, h, low, cell, wide, within);
    }
    /// <summary>The cells of a grid and all that lie so many cells beside them.</summary>
    static bool[] Wider(bool[] of, int w, int h, int by)
    {
        if (by == 0) return of; var to = new bool[w * h];
        System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) for (int dy = -by; dy <= by && !to[y * w + x]; dy++) for (int dx = -by; dx <= by; dx++) { int qx = x + dx, qy = y + dy; if (dx * dx + dy * dy > by * by || qx < 0 || qy < 0 || qx >= w || qy >= h || !of[qy * w + qx]) continue; to[y * w + x] = true; break; } }); return to;
    }

    /// <summary>Lays circles over a cut: everything solid lies in a circle or within the tolerance of one, and no circle reaches farther than half of it into free space.</summary>
    static (List<(float X, float Z, float R)> Rounds, float Wide, float Within) Fit(Vector3[] v, int[] ix, bool hollow = false)
    {
        var cuts = Cuts(v, ix); if (cuts.Count == 0) return ([], 0, 0); var (free, w, h, low, cell, wide, within) = Solid(cuts, hollow); var rounds = Lay(free, w, h, low, cell, within); return (rounds, rounds.Count == 0 ? 0 : wide, within);
    }
    static List<(float X, float Z, float R)> Lay(bool[] free, int w, int h, Vector2 low, float cell, float within)
    {
        var inside = Enumerable.Range(0, w * h).Where(i => !free[i]).ToList(); if (inside.Count == 0) return []; var shore = Enumerable.Range(0, w * h).Where(i => free[i] && (i % w > 0 && !free[i - 1] || i % w < w - 1 && !free[i + 1] || i >= w && !free[i - w] || i < w * (h - 1) && !free[i + w])).Select(i => new Vector2(i % w, i / w)).ToArray();
        var deep = new float[w * h]; System.Threading.Tasks.Parallel.ForEach(inside, i => { var p = new Vector2(i % w, i / w); float best = 1e9f; foreach (var s in shore) best = Math.Min(best, p.DistanceSquaredTo(s)); deep[i] = MathF.Sqrt(best) * cell; });
        // from one end of its length to the other: the outermost place that still lies open, and of all circles that cover it the one that covers most. Half as many as with the deepest place first.
        var rounds = new List<(float, float, float)>(); var tries = inside.Where(i => i % w % 2 == 0 && i / w % 2 == 0).ToArray(); double mx = inside.Average(i => i % w), my = inside.Average(i => i / w), xx = 0, xy = 0, yy = 0; foreach (int i in inside) { double x = i % w - mx, y = i / w - my; xx += x * x; xy += x * y; yy += y * y; }
        double lean = 0.5 * Math.Atan2(2 * xy, xx - yy); float ax = (float)Math.Cos(lean), ay = (float)Math.Sin(lean); var thick = inside.Where(i => deep[i] >= 20).ToArray(); if (thick.Length == 0) thick = inside.ToArray(); // what is thinner than 40 m stops nobody: the tips of splinters need no circle
        var open = inside.AsParallel().Where(i => thick.Any(j => { int x = i % w - j % w, y = i / w - j / w; return (x * x + y * y) * cell * cell <= deep[j] * deep[j]; })).OrderBy(i => i % w * ax + i / w * ay).ThenBy(i => i).ToList();
        bool Covers(int at, int i) { float far = (deep[at] + within * 0.95f) / cell; int x = i % w - at % w, y = i / w - at / w; return x * x + y * y <= far * far; }
        // three ways to choose, from either end or simply the one that covers most; then out goes what the others cover without it, and the shortest list wins
        var lists = new List<int>[3]; System.Threading.Tasks.Parallel.For(0, 3, way =>
        {
            var left = new List<int>(open); var took = new List<int>(); if (way == 1) left.Reverse();
            while (left.Count > 0) { int first = left[0]; int best = tries.Where(k => way == 2 || Covers(k, first)).Append(first).AsParallel().Select(k => { int n = 0; foreach (int i in left) if (Covers(k, i)) n++; return (Gain: n, Deep: deep[k], Not: -k); }).Max().Not * -1; took.Add(best); left.RemoveAll(i => Covers(best, i)); }
            var by = open.Select(i => took.Count(k => Covers(k, i))).ToArray(); foreach (int k in took.OrderBy(k => deep[k]).ToArray()) { bool needed = false; for (int q = 0; q < by.Length && !needed; q++) needed = by[q] == 1 && Covers(k, open[q]); if (needed) continue; took.Remove(k); for (int q = 0; q < by.Length; q++) if (Covers(k, open[q])) by[q]--; }
            lists[way] = took;
        });
        foreach (int k in lists.OrderBy(l => l.Count).First()) rounds.Add((low.X + (k % w + 0.5f) * cell, low.Y + (k / w + 0.5f) * cell, deep[k] + within * 0.45f));
        return rounds;
    }
}
