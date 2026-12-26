using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;


/// <summary>`sim space quick`: whole battles on the sand table against the same battles fought in earnest. rule: m7-space-battle §34</summary>
internal static partial class SpaceCmd
{
    /// <summary>A battle between two fleets on a place: one line of a file.</summary>
    private sealed record Match(string Kind, string Ground, string Hand, string Coll, int Attacker, ulong Number)
    {
        public string Line => $"{Kind};{Ground};{Hand};{Coll};{Attacker};{Number}";
        public static Match Of(string line) { var q = line.Split(';'); return new(q[0], q[1], q[2], q[3], int.Parse(q[4]), ulong.Parse(q[5])); }

        public SpaceScene Scene(string design, SpaceData data)
        {
            var (hand, coll) = (Full(SpaceFleet.Parse(Hand), data), Full(SpaceFleet.Parse(Coll), data));
            var ground = SpaceGround.Load(design, Ground);
            return Attacker == 0 || Attacker < 0 && Number % 2 == 0 ? SpaceScene.Of(ground, hand, coll, Attacker, Number, data) : SpaceScene.Of(ground, coll, hand, Attacker, Number, data);
        }

        private static SpaceFleet Full(SpaceFleet f, SpaceData data) => new(f.Ships.Select(s => s.Squadrons.IsEmpty ? s with { Squadrons = SpaceFleet.Wing(data[s.Class]) } : s).ToImmutableArray());
    }

    private static int Quick(string[] a)
    {
        var o = Options(a, "--draw", "--campaign", "--out", "--battles", "--seed", "--threads", "--data", "--fight", "--truth", "--leads", "--dice", "--list", "--plays", "--set", "--tally");
        string dir = o.GetValueOrDefault("--data", Path.GetDirectoryName(DesignDir)!), design = Path.Combine(dir, "design");
        var data = SpaceData.Load(dir);
        ulong first = Seed(o);
        var threads = new ParallelOptions { MaxDegreeOfParallelism = Whole(o, "--threads", Environment.ProcessorCount) };
        if (o.TryGetValue("--draw", out var kinds))
        {
            // so many battles between fleets of the same worth, and so many between fleets of which one is worth 30 to 75 percent of the other; and those of a campaign, as they were counted
            var places = SpaceGround.All(design).Select(g => g.Id).Where(g => g != "five-wasps").ToArray();
            using var lines = new StreamWriter(o["--out"]);
            ulong n = first;
            foreach (string k in kinds.Split(','))
            {
                int many = int.Parse(k.Split(':')[1]);
                for (int i = 0; i < many; i++, n++)
                {
                    var rng = new GameRng(n * 7919);
                    var (h, c) = Drawn(data, n, 1, 100, null)[0];
                    if (!k.StartsWith("even", StringComparison.Ordinal))
                    {
                        // one of the two has lost ships, any of them, until it is worth so many percent of the other
                        var (weak, whole) = rng.NextInt(0, 1) == 0 ? (h, c) : (c, h);
                        int least = SpaceFleet.Parse(whole).Worth(data) * rng.NextInt(30, 75) / 100;
                        var left = SpaceFleet.Parse(weak);
                        while (left.Ships.Length > 1 && left.Worth(data) > least) left = new(left.Ships.RemoveAt(rng.NextInt(0, left.Ships.Length - 1)));
                        (h, c) = weak == h ? (left.Line, c) : (h, left.Line);
                    }
                    lines.WriteLine(new Match(k.Split(':')[0], places[n % (ulong)places.Length], h, c, rng.NextInt(0, 1), n).Line);
                }
            }
            if (o.TryGetValue("--campaign", out var file))
                foreach (string row in File.ReadLines(file)) { var q = row.Split(';'); lines.WriteLine(new Match("campaign", places[n % (ulong)places.Length], q[0], q[1], int.Parse(q[2]), n++).Line); }
            return 0;
        }
        if (o.TryGetValue("--fight", out var from))
        {
            // the same battle as often as there are dice, two computers of the same grade
            int dice = Whole(o, "--dice", 1); var led = o.GetValueOrDefault("--leads", "normal:normal").Split(':');
            var all = File.ReadAllLines(from).SelectMany(l => Enumerable.Range(0, dice).Select(d => (Match: Match.Of(l), Dice: d))).ToArray();
            var had = File.Exists(o["--out"]) ? File.ReadLines(o["--out"]).Select(l => string.Join(';', l.Split(';').Take(7))).ToHashSet() : new();
            using var lines = new StreamWriter(o["--out"], true);
            Parallel.ForEach(Partitioner.Create(0, all.Length, 1), threads, range =>
            {
                var (m, d) = all[range.Item1];
                if (had.Contains($"{m.Line};{d}")) return;
                ulong seed = m.Number + (ulong)d * 5_000_011;
                var scene = m.Scene(design, data);
                var b = SpaceBattle.Create(scene, data, seed, false, true);
                var heads = new[] { Lead(led[0], 0, seed, data), Lead(led[1], 1, seed + 1_000_003, data) };
                while (b.Result == null) { b.Step(); b.DrainEvents(); if (o.ContainsKey("--list") && b.Tick % 200 == 0) Console.WriteLine($"{b.Tick / 10} s: " + string.Join("; ", b.Ships.Where(s => s.Out).Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000},{s.Motion.Ymm / 1000} {s.CurrentOrder?.Kind} {(s.CurrentOrder is { Points.IsDefaultOrEmpty: false } w ? $"{w.Points[0].X / 1000000},{w.Points[0].Y / 1000000}" : "")}")) + " | " + string.Join(" ", heads.Select(h => (h as IPlansAloud)?.Story))); for (int side = 0; side < 2; side++) if (heads[side] is { } h) foreach (var order in h.Think(b.View(side))) b.Submit(order); }
                if (o.TryGetValue("--tally", out var tally)) lock (lines) File.AppendAllLines(tally, b.Ships.Concat(b.Fighters).Select(s => Tally(m, s.Id, s.Class, s.Tally.ShieldDone + s.Tally.HullDone, (s.Tally.GoneAt < 0 ? b.Tick : s.Tally.GoneAt) / 10, Enumerable.Range(0, 5).Select(q => s.Hits((SpaceSystem)q)))));
                string fates = string.Join(' ', b.Ships.Select(s => $"{s.Class.Name.Replace(' ', '_')}:{s.Side}:{(int)s.Fate}:{s.Hull * 100 / s.Class.HullMilli}"));
                lock (lines) { lines.WriteLine($"{m.Line};{d};{b.Result.Winner};{b.Result.Reason};{b.Result.Tick / 10};{fates}"); lines.Flush(); }
            });
            return 0;
        }
        if (o.TryGetValue("--truth", out var truth))
        {
            // each battle on the table against the same battle in earnest, and the one in earnest against itself with other dice: nothing on the table can be nearer to it than that
            int plays = Whole(o, "--plays", 21); var dials = Set(data.Table, o.GetValueOrDefault("--set", ""));
            var all = File.ReadAllLines(truth).Select(l => l.Split(';')).GroupBy(q => string.Join(';', q.Take(6))).ToArray();
            var rows = new (string Kind, int Chance, int First, int Mostly, int[] Real, double Ms, long[] Kept, long[] RealKept, int Seconds, int RealSeconds)[all.Length];
            Parallel.For(0, all.Length, threads, i =>
            {
                var m = Match.Of(all[i].Key); var scene = m.Scene(design, data);
                long from = Stopwatch.GetTimestamp();
                var runs = Enumerable.Range(0, plays).Select(k => TableBattle.Fight(scene, data, m.Number * 1000 + (ulong)k, null, dials)).ToArray();
                if (o.TryGetValue("--tally", out var tally)) lock (all) File.AppendAllLines(tally, runs.SelectMany(r => r.Ships.Select((s, id) => Tally(m, id, s.Class, s.Done, s.GoneAt < 0 ? r.Seconds : s.GoneAt, s.Hits))));
                double ms = Stopwatch.GetElapsedTime(from).TotalMilliseconds / plays;
                long Kept(int side) => (long)runs.Average(r => r.Ships.Where(s => s.Class.Side == side && s.Fate != ShipFate.Destroyed).Sum(s => s.Class.Cost));
                long RealKept(int side) => (long)all[i].Average(q => q[10].Split(' ').Select(s => s.Split(':')).Where(s => int.Parse(s[1]) == side && s[2] != "1").Sum(s => data[s[0].Replace('_', ' ')].Cost));
                rows[i] = (m.Kind, runs.Sum(r => r.Winner == 0 ? 2 : r.Winner < 0 ? 1 : 0) * 50 / plays, runs[0].Winner, runs.GroupBy(r => r.Winner).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key, all[i].Select(q => int.Parse(q[7])).ToArray(), ms, new[] { Kept(0), Kept(1) }, new[] { RealKept(0), RealKept(1) }, (int)runs.Average(r => r.Seconds), (int)all[i].Average(q => int.Parse(q[9])));
                if (o.ContainsKey("--list")) lock (all) Console.WriteLine($"{all[i].Key}: {rows[i].Chance}% v {string.Join('/', rows[i].Real)}, kept {string.Join('/', rows[i].Kept)} v {string.Join('/', rows[i].RealKept)}, {rows[i].Seconds} v {rows[i].RealSeconds} s");
            });
            foreach (var g in rows.GroupBy(r => r.Kind).Concat(new[] { rows.GroupBy(_ => "ALL").First() }))
            {
                var r = g.ToArray(); int battles = r.Sum(q => q.Real.Length);
                var twice = r.Where(q => q.Real.Length > 1).ToArray();
                Console.WriteLine($"{g.Key,-9} {r.Length} scenes: the likelier winner is right in {r.Sum(q => q.Real.Count(w => w == q.Mostly)) * 100.0 / battles:F1}, one play in {r.Sum(q => q.Real.Count(w => w == q.First)) * 100.0 / battles:F1}, the real battle agrees with itself in {(twice.Length == 0 ? 0 : twice.Count(q => q.Real[0] == q.Real[1]) * 100.0 / twice.Length):F1}; "
                    + $"off {r.Sum(q => q.Real.Sum(w => Math.Pow(q.Chance / 100.0 - (w == 0 ? 1 : w < 0 ? 0.5 : 0), 2))) / battles:F3}; Hand {r.Average(q => (double)q.Chance):F0} v {r.Sum(q => q.Real.Count(w => w == 0)) * 100.0 / battles:F0}; kept {r.Sum(q => q.Kept[0])}/{r.Sum(q => q.Kept[1])} v {r.Sum(q => q.RealKept[0])}/{r.Sum(q => q.RealKept[1])}; {r.Average(q => q.Seconds):F0} v {r.Average(q => q.RealSeconds):F0} s; {r.Average(q => q.Ms):F1} ms, longest {r.Max(q => q.Ms):F1}");
            }
            Console.WriteLine("says so many of 100 for the Hand -> it wins so many: " + string.Join(", ", rows.GroupBy(q => Math.Min(4, q.Chance / 20)).OrderBy(q => q.Key).Select(q => $"{q.Key * 20}-{q.Key * 20 + 20}: {q.Sum(x => x.Real.Count(w => w == 0)) * 100 / q.Sum(x => x.Real.Length)} of {q.Sum(x => x.Real.Length)}")));
            return 0;
        }
        throw new ArgumentException("--draw, --fight or --truth");
    }

    /// <summary>What one ship did in one battle, for the fit of the table's numbers: battle, id, class, damage done in points, seconds it was there, hits on its five systems.</summary>
    private static string Tally(Match m, int id, SpaceClass c, long done, int seconds, IEnumerable<int> hits) => $"{m.Number};{id};{c.Name};{done / 1000};{seconds};{string.Join('/', hits)}";

    private static TableDials Set(TableDials given, string text)
    {
        var d = given with { };
        foreach (string kv in text.Split(',', StringSplitOptions.RemoveEmptyEntries)) typeof(TableDials).GetProperty(kv.Split('=')[0])!.SetValue(d, int.Parse(kv.Split('=')[1]));
        return d;
    }
}
