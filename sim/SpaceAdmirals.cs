using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;

// `sim space admirals`: any two fleets on any place, led by whom you like, many times over from varied starts. Only measures. rule: 75-computer-admiral §Marks
internal static partial class SpaceCmd
{
    private const int StandTicks = 250;           // longer than this at rest with an order: "stands". 75-computer-admiral, Marks

    /// <summary>What one battle came to, for whoever compares heads.</summary>
    private sealed record Bout(int Winner, SpaceEndReason Why, int Ticks, long[] CostLost, long[] CostLeft, int LongestStand, string StandsWho, double[] ThinkMs, double SlowestThink, string[] Plans, int[] Refused, (string Class, long Done, long Taken, int Gone)[] Ships);

    private static ISpaceCommander? Lead(string who, int side, ulong seed) => who switch
    {
        "idle" => null,
        "simple" => new SimpleEnemy(side),
        "raid" => new RaidEnemy(side),
        _ when who.StartsWith("adm") => new ComputerAdmiral(side, seed, Dials(who)),
        _ => throw new ArgumentException($"Unknown leader '{who}'."),
    };

    private static AdmiralDials Dials(string who)
    {
        var d = new AdmiralDials();
        foreach (string set in who.Split(';').Skip(1))
        {
            var kv = set.Split('=');
            (typeof(AdmiralDials).GetProperty(kv[0]) ?? throw new ArgumentException($"No dial '{kv[0]}'.")).SetValue(d, int.Parse(kv[1]));
        }
        return d;
    }

    // "Mandate*2+Writ" as classes
    private static List<string> Classes(string fleet) => fleet.Split('+').SelectMany(f => f.Split('*') is [var c, var n] ? Enumerable.Repeat(c, int.Parse(n)) : new[] { f }).ToList();

    private static readonly (string Hand, string Coll)[] Pairs =
    {
        ("Mandate+Injunction+Writ*2", "Rake*2+Shiv+Wasp*3"),
        ("Mandate*2+Writ*2+Warrant", "Ark+Homeward+Dodger*2+Wasp*2"),
        ("Decree+Decree II+Statute+Warrant+Writ", "Rake*2+Grudge+Hauler+Wasp*3"),
        ("Mandate II+Mandate+Writ*2", "Barricade+Mender+Wasp"),
    };

    private static int Admirals(string[] a)
    {
        var o = Options(a, "--ground", "--pairs", "--hand", "--coll", "--leads", "--battles", "--seed", "--threads", "--data", "--list", "--ships", "--trace");
        string dir = o.GetValueOrDefault("--data", Path.GetDirectoryName(DesignDir)!);
        var data = SpaceData.Load(dir);
        int battles = Whole(o, "--battles", 40), threads = Whole(o, "--threads", Environment.ProcessorCount);
        ulong first = Seed(o);
        var pairs = o.ContainsKey("--hand") ? new[] { (Hand: o["--hand"], Coll: o["--coll"]) } : o.TryGetValue("--pairs", out var some) ? some.Split(',').Select(n => Pairs[int.Parse(n)]).ToArray() : Pairs;
        foreach (string ground in o.GetValueOrDefault("--ground", "first").Split(','))
            foreach (string leads in o.GetValueOrDefault("--leads", "simple:simple").Split(','))
            {
                int wins = 0, of = 0;
                foreach (var (hand, coll) in pairs)
                {
                    var g = SpaceScene.Load(Path.Combine(dir, "design"), ground);
                    var led = leads.Split(':');
                    if (o.TryGetValue("--trace", out var trace)) { BoutOf(Put(g, data, Classes(hand), Classes(coll), first, first % 2 == 1), data, first, Lead(led[0], 0, first), Lead(led[1], 1, first + 1_000_003), trace); return 0; }
                    var all = new Bout[battles];
                    var watch = Stopwatch.StartNew();
                    Parallel.For(0, battles, new ParallelOptions { MaxDegreeOfParallelism = threads }, k =>
                    {
                        ulong n = first + (ulong)k;
                        all[k] = BoutOf(Put(g, data, Classes(hand), Classes(coll), n, k % 2 == 1), data, n, Lead(led[0], 0, n), Lead(led[1], 1, n + 1_000_003));
                    });
                    Console.WriteLine($"{ground} {hand} v {coll} ({Cost(data, hand)} v {Cost(data, coll)}), {leads}: {Tell(all)}; {watch.Elapsed.TotalSeconds:F0} s");
                    if (o.ContainsKey("--ships")) Console.WriteLine("   " + string.Join(", ", all.SelectMany(b => b.Ships).GroupBy(s => s.Class).Select(q => $"{q.Key} x{q.Count() / all.Length}: does {q.Average(s => s.Done):F0}, takes {q.Average(s => s.Taken):F0}, lost {q.Count(s => s.Gone >= 0) * 100 / q.Count()}%")));
                    if (o.ContainsKey("--list")) for (int k = 0; k < all.Length; k++) Console.WriteLine($"   {first + (ulong)k}: {all[k].Winner} {all[k].Why} {all[k].Ticks / 10} s, lost {all[k].CostLost[0]} v {all[k].CostLost[1]}, plans {all[k].Plans[0]} v {all[k].Plans[1]}, longest stand {all[k].LongestStand / 10} s {all[k].StandsWho}");
                    wins += all.Count(b => b.Winner == 0); of += all.Length;
                }
                if (pairs.Length > 1) Console.WriteLine($"== {ground}, {leads}: Hand {wins} of {of}");
            }
        return 0;
    }

    private static long Cost(SpaceData data, string fleet) => Classes(fleet).Sum(c => (long)data[c].Cost);

    private static string Tell(Bout[] all)
    {
        var t = all.Select(b => b.Ticks).Order().ToList();
        string plans(int side) => string.Join(" ", all.SelectMany(b => b.Plans[side].Split('>')).Where(p => p != "").GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
        return $"Hand {all.Count(b => b.Winner == 0)}, Coll {all.Count(b => b.Winner == 1)}, nobody {all.Count(b => b.Winner < 0)} of {all.Length}; cost lost {all.Average(b => b.CostLost[0]):F0} v {all.Average(b => b.CostLost[1]):F0}; "
            + $"{t[t.Count / 10] / 10}/{t[t.Count / 2] / 10}/{t[t.Count * 9 / 10] / 10} s; stands over 25 s in {all.Count(b => b.LongestStand > StandTicks)}, longest {all.Max(b => b.LongestStand) / 10} s ({all.MaxBy(b => b.LongestStand)!.StandsWho}); "
            + $"thinks {all.Average(b => b.ThinkMs[0]):F2}/{all.Average(b => b.ThinkMs[1]):F2} ms a tick, worst {all.Max(b => b.SlowestThink):F0}; refused {all.Sum(b => b.Refused[0])}/{all.Sum(b => b.Refused[1])}; plans {plans(0)} | {plans(1)}";
    }

    private static Bout BoutOf(SpaceScene scene, SpaceData data, ulong seed, ISpaceCommander? hand, ISpaceCommander? coll, string? trace = null)
    {
        using var lines = trace == null ? null : new StreamWriter(trace);
        if (lines != null) foreach (var c in scene.RockCircles) lines.WriteLine($"rock,{c.X / 1000},{c.Y / 1000},{c.R / 1000}");
        if (lines != null) foreach (var c in scene.Gas.SelectMany(q => q.Circles)) lines.WriteLine($"gas,{c.X / 1000},{c.Y / 1000},{c.R / 1000}");
        var b = SpaceBattle.Create(scene, data, seed, false, true);
        var led = new[] { hand, coll };
        var think = new double[2]; double slowest = 0;
        var still = new int[b.Ships.Count]; int longest = 0; string who = "";
        var refused = new int[2];
        while (b.Result == null)
        {
            b.Step();
            foreach (var e in b.DrainEvents()) if (e is OrderRefused r) refused[b.Ships[r.Order.Ship].Side]++;
            for (int side = 0; side < 2; side++)
            {
                if (led[side] is not { } leader) continue;
                var view = b.View(side);
                long from = Stopwatch.GetTimestamp();
                var orders = leader.Think(view);
                double ms = Stopwatch.GetElapsedTime(from).TotalMilliseconds;
                think[side] += ms; if (b.Tick > WarmUpTicks) slowest = Math.Max(slowest, ms);
                foreach (var order in orders) b.Submit(order);
            }
            if (lines != null && b.Tick % 10 == 0)
                foreach (var s in b.Ships) if (!s.Gone)
                    lines.WriteLine($"ship,{b.Tick / 10},{s.Id},{s.Side},{s.Class.Name},{s.Motion.Xmm / 1000},{s.Motion.Ymm / 1000},{s.Motion.H / SpaceMath.Degree},{s.Motion.Speed / 1000},{s.Shield * 100 / Math.Max(1, s.Class.ShieldMilli)},{s.Hull * 100 / s.Class.HullMilli},{s.CurrentOrder?.Kind},{s.CurrentOrder?.Target ?? -1},{(s.Tally.ShieldDone + s.Tally.HullDone) / 1000},{(led[s.Side] is IPlansAloud p ? p.Story.Split('>').Last() : "")}");
            foreach (var s in b.Ships)
            {
                bool rests = !s.Gone && !s.EnginesOut && s.CurrentOrder is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } && s.Motion.Speed * 100 < Flight.TopSpeed(s.Class, s.EngineHits) * RestPercent;
                still[s.Id] = rests ? still[s.Id] + 1 : 0;
                if (still[s.Id] > longest) (longest, who) = (still[s.Id], $"{s.Class.Name} {s.CurrentOrder?.Kind} until {b.Tick / 10} s");
            }
        }
        long Of(int side, bool lost) => b.Ships.Where(s => s.Side == side && lost == (s.Fate == ShipFate.Destroyed)).Sum(s => (long)s.Class.Cost);
        return new(b.Result!.Winner, b.Result.Reason, b.Tick, new[] { Of(0, true), Of(1, true) }, new[] { Of(0, false), Of(1, false) }, longest, who, think.Select(t => t / b.Tick).ToArray(), slowest,
            led.Select(l => l is IPlansAloud p ? p.Story : "").ToArray(), refused, b.Ships.Select(s => (s.Class.Name, (s.Tally.ShieldDone + s.Tally.HullDone) / 1000, (s.Tally.ShieldTaken + s.Tally.HullTaken) / 1000, s.Fate == ShipFate.Destroyed ? s.Tally.GoneAt / 10 : -1)).ToArray());
    }

    /// <summary>Until SpaceScene.Of is there: two fleets on the field of a scene, big ones side by side, escorts between and ahead. Turned: the Hand comes from the north.</summary>
    private static SpaceScene Put(SpaceScene ground, SpaceData data, List<string> hand, List<string> coll, ulong number, bool turned)
    {
        var at = new List<SpaceStart>();
        var rng = new GameRng(number * 7919 + 13);
        foreach (var (fleet, side) in new[] { (hand, 0), (coll, 1) })
        {
            int up = (side == 0) != turned ? 1 : -1; // 1: starts in the south and looks north
            var big = fleet.Where(c => !data[c].Small).OrderByDescending(c => data[c].LengthMm).ToList();
            var small = fleet.Where(c => data[c].Small).ToList();
            int n = 0;
            foreach (string c in big) Add(c, Place(n++, 1300), -5500);
            n = 0;
            foreach (string c in small) Add(c, Place(n++, 1200), -4000);
            static int Place(int n, int step) => (n + 1) / 2 * step * (n % 2 == 1 ? 1 : -1);
            void Add(string c, int across, int along)
            {
                var k = data[c];
                for (int off = 0; ; off++)
                {
                    long x = (across + rng.NextInt(-250 - off * 30, 250 + off * 30)) * 1000L, y = up * (along + rng.NextInt(-250 - off * 15, 250 + off * 15)) * 1000L;
                    if (SpaceMath.Length(x, y) + k.RockRoomMm > ground.RadiusMm - 100_000) continue;
                    if (ground.RockCircles.Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + k.RockRoomMm + 50_000)) continue;
                    if (ground.Gas.SelectMany(q => q.Circles).Any(r => SpaceMath.Length(x - r.X, y - r.Y) < r.R + 100_000)) continue;
                    if (at.Any(s => SpaceMath.Length(x - s.X, y - s.Y) < 1_050_000)) continue;
                    at.Add(new SpaceStart(c, x, y, SpaceMath.Wrap((up == 1 ? 0 : 180) * (long)SpaceMath.Degree + rng.NextInt(-10, 10) * (long)SpaceMath.Degree)));
                    break;
                }
            }
        }
        return ground with { Ships = at.ToImmutableArray(), About = ImmutableArray<SpaceStart>.Empty, Number = number };
    }
}
