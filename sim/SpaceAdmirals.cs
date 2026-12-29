using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;

// `sim space admirals`: any two fleets on any place, led by whom you like, many times over from varied starts. Only measures. rule: 75-computer-admiral §Marks
internal static partial class SpaceCmd
{
    private const int StandTicks = 250;           // longer than this at rest with an order: "stands". 75-computer-admiral, Marks

    /// <summary>What one battle came to, for whoever compares heads.</summary>
    private sealed record Bout(int Winner, SpaceEndReason Why, int Ticks, long[] CostLost, long[] CostLeft, int LongestStand, string StandsWho, double[] ThinkMs, double SlowestThink, string[] Plans, int[] Refused, (string Class, long Done, long Taken, int Gone)[] Ships, int[] WingsLost, int[] Wings, int[] ShipsLost, int[] Ghosts, string[] FirstShots, string Task, List<Leaver> Leavers, int First);

    /// <summary>A big ship that turned away to leave: how it ended, and for how long a beam had it or a field kept its drives from jumping. rule: m7-space-battle §19.4, §21, §22</summary>
    private sealed record Leaver(int Side, bool Away, bool Dead, int HeldTicks, int StoppedTicks);
    private static string LeaversOf(IEnumerable<Bout> all, int side)
    {
        var l = all.SelectMany(b => b.Leavers).Where(x => x.Side == side).ToList(); var kept = l.Where(x => x.HeldTicks + x.StoppedTicks > 0).ToList();
        return $"{l.Count} turned away, {l.Count(x => x.Away)} got away, {l.Count(x => x.Dead)} died; {kept.Count} of them held (beam {l.Sum(x => x.HeldTicks) / 10} s, field {l.Sum(x => x.StoppedTicks) / 10} s): {kept.Count(x => x.Away)} got away, {kept.Count(x => x.Dead)} died";
    }

    private static ISpaceCommander? Lead(string who, int side, ulong seed, SpaceData data)
    {
        if (who.StartsWith("away", StringComparison.Ordinal) && who.IndexOf('+') is > 3 and var plus) return new Escorting(side, Lead(who[(plus + 1)..], side, seed, data), int.Parse(who[4..plus]));
        if (who.StartsWith("slip_", StringComparison.Ordinal) && who.IndexOf('+') is > 5 and var off) { var n = who[5..off].Split('_').Select(long.Parse).ToArray(); return new Slips(side, Lead(who[(off + 1)..], side, seed, data), n[0], n[1], (int)n[2]); }
        if (who.StartsWith("dark+", StringComparison.Ordinal)) return new DarkMove(side, Lead(who[5..], side, seed, data));
        if (who.StartsWith("clock+", StringComparison.Ordinal)) return new Clocked(side, Lead(who[6..], side, seed, data));
        if (who.StartsWith("put_", StringComparison.Ordinal) && who.IndexOf('+') is > 4 and var stands) return new Slips(side, Lead(who[(stands + 1)..], side, seed, data), long.MinValue, 0, int.Parse(who[4..stands].Split('_')[2]));
        if (who.StartsWith("lure_", StringComparison.Ordinal) && who.IndexOf('+') is > 5 and var bait) return new Lures(side, Lead(who[(bait + 1)..], side, seed, data), int.Parse(who[5..bait].Split('_')[^1]));
        if (who.StartsWith("lie_", StringComparison.Ordinal) && who.IndexOf('+') is > 4 and var told) { var n = who[4..told].Split('_').Select(long.Parse).ToArray(); return new Lies(side, Lead(who[(told + 1)..], side, seed, data)!, (n[0], n[1]), (int)n[2], (n[3], n[4]), (int)n[5], n.Length > 6 ? (int)n[6] : 0); }
        if (who.StartsWith("far+", StringComparison.Ordinal)) return new FarField(side, Lead(who[4..], side, seed, data)!);
        if (who.StartsWith("herd+", StringComparison.Ordinal)) return new Herds(side, Lead(who[5..], side, seed, data));
        if (who.StartsWith("wait+", StringComparison.Ordinal)) return new Waits(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("bigat", StringComparison.Ordinal) || who.StartsWith("allat", StringComparison.Ordinal)) { var beside = who[5..].Split('/').Select(long.Parse).ToArray(); return new AllThere(side, big: who[0] == 'b', dx: beside[0] * 1000, dy: beside[1] * 1000); } // bigat0/-1500: each big ship by a click of its own so many metres beside the middle; allat: one click there for everybody
        if (who.StartsWith("stand+", StringComparison.Ordinal)) return new Stands(side, Lead(who[6..], side, seed, data));
        if (who.StartsWith("ring", StringComparison.Ordinal) && who.IndexOf('+') is > 3 and var ring) return new Rings(side, Lead(who[(ring + 1)..], side, seed, data), ring == 4 ? 45 : int.Parse(who[4..ring]));
        if (who.StartsWith("relief", StringComparison.Ordinal) && who.IndexOf('+') is > 5 and var rest) return new Relieves(side, Lead(who[(rest + 1)..], side, seed, data)!, rest == 6 ? 0 : int.Parse(who[6..rest]));
        if (who.StartsWith("again+", StringComparison.Ordinal)) return new Again(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("tip+", StringComparison.Ordinal)) return new Tip(side, Lead(who[4..], side, seed, data)!);
        if (who.StartsWith("stern", StringComparison.Ordinal) && who.IndexOf('+') is > 4 and var behind) return new Stern(side, Lead(who[(behind + 1)..], side, seed, data)!, behind == 5 ? 1 : int.Parse(who[5..behind]));
        if (who.StartsWith("past+", StringComparison.Ordinal)) return new Past(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("inside+", StringComparison.Ordinal)) return new Inside(side, Lead(who[7..], side, seed, data)!);
        if (who.StartsWith("aim+", StringComparison.Ordinal)) return new Aims(side, Lead(who[4..], side, seed, data)!);
        if (who.StartsWith("guards+", StringComparison.Ordinal)) return new Guards(side, Lead(who[7..], side, seed, data)!);
        if (who.StartsWith("round+", StringComparison.Ordinal)) return new Rounds(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("keep+", StringComparison.Ordinal)) return new Keeps(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("hold+", StringComparison.Ordinal)) return new Keeps(side, Lead(who[5..], side, seed, data)!, field: true);
        if (who.StartsWith("back+", StringComparison.Ordinal)) return new Backs(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("prey+", StringComparison.Ordinal)) return new Preys(side, Lead(who[5..], side, seed, data)!, guns: true);
        if (who.StartsWith("strike+", StringComparison.Ordinal)) return new Preys(side, Lead(who[7..], side, seed, data)!, guns: false);
        if (who.StartsWith("focus+", StringComparison.Ordinal)) return new Focused(side, Lead(who[6..], side, seed, data)!, small: false);
        if (who.StartsWith("small+", StringComparison.Ordinal)) return new Focused(side, Lead(who[6..], side, seed, data)!, small: true);
        if (who.StartsWith("off+", StringComparison.Ordinal)) return new Mannered(side, Lead(who[4..], side, seed, data)!, AttackManner.KeepAway);
        if (who.StartsWith("behind+", StringComparison.Ordinal)) return new Mannered(side, Lead(who[7..], side, seed, data)!, AttackManner.FromBehind);
        if (who.StartsWith("gather+", StringComparison.Ordinal)) return new Gathers(side, Lead(who[7..], side, seed, data)!);
        if (who.StartsWith("quiet+", StringComparison.Ordinal)) return new Sneaks(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("flank+", StringComparison.Ordinal)) return new Flanks(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("mend+", StringComparison.Ordinal)) return new Mends(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("sweep+", StringComparison.Ordinal)) return new Sweeps(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("gas+", StringComparison.Ordinal)) return new Hides(side, Lead(who[4..], side, seed, data)!);
        if (who == "attentive") return Lead("look+keep+simple", side, seed, data); // looks up when his target is out of reach, and his small ships stay beside his biggest one. The other yardstick is `taptwice`, the lazy one (order 218)
        if (who.StartsWith("look+", StringComparison.Ordinal)) return new Looks(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("scout+", StringComparison.Ordinal)) return new Scouts(side, Lead(who[6..], side, seed, data)!);
        if (who.StartsWith("rush+", StringComparison.Ordinal)) return new Rushed(side, Lead(who[5..], side, seed, data)!);
        if (who.StartsWith("quit", StringComparison.Ordinal) && who.IndexOf('+') is > 4 and var join) return new Quits(side, Lead(who[(join + 1)..], side, seed, data)!, int.Parse(who[4..join]));
        string head = who.Split(';')[0];
        if (Enum.TryParse<AdmiralGrade>(head, true, out var grade)) return new ComputerAdmiral(side, Dials(who, data.Admirals[(int)grade]), seed);
        return head switch
        {
            "idle" => null,
            "simple" => new SimpleEnemy(side),
            "raid" => new RaidEnemy(side),
            "nearest" => new NearestHead(side),
            "once" => new OnceHead(side),
            "tap" => new OnceHead(side, AttackManner.Close),
            "tapaway" => new OnceHead(side, AttackManner.KeepAway),
            "tapbig" => new OnceHead(side, AttackManner.Close, big: true),
            "taptwice" => new OnceHead(side, AttackManner.Close, big: true, meanwhile: new OnceHead(side, AttackManner.Close)),
            "mark" => new MarkHead(side),
            "flee" => new FleeHead(side),
            "there" => new AllThere(side),
            "bigclick" => new AllThere(side, small: false), // the same as "there" for the big ships only: a box round them and one click
            "bigthere" => new AllThere(side, big: true), // each big ship by a click of its own on the middle, the small ones left alone
            _ when head.StartsWith("click", StringComparison.Ordinal) => new ClickHead(side, head[5..]),
            _ when head.StartsWith("onebyone", StringComparison.Ordinal) => new OneByOne(side, head[8..]),
            _ => throw new ArgumentException($"Unknown leader '{who}'."),
        };
    }

    /// <summary>"hard;AheadS=60;Plans=off": a grade with some of its numbers changed.</summary>
    private static AdmiralDials Dials(string who, AdmiralDials of)
    {
        var d = of with { };
        foreach (string set in who.Split(';').Skip(1))
        {
            var kv = set.Split('=');
            var dial = typeof(AdmiralDials).GetProperty(kv[0]) ?? throw new ArgumentException($"No dial '{kv[0]}'.");
            dial.SetValue(d, kv[1] switch { "on" => true, "off" => false, var n => int.Parse(n) });
        }
        return d;
    }

    /// <summary>Pairs that end about even when the simple enemy leads both, measured on the shallows: equal cost is not equal strength.</summary>
    private static readonly (string Hand, string Coll)[] Pairs =
    {
        ("Decree+Decree II+Statute+Warrant*2+Writ", "Rake*2+Grudge+Hauler+Wasp*3"),
        ("Mandate*2+Injunction+Writ*2", "Rake*2+Shiv+Jubilee+Wasp"),
        ("Mandate+Decree*2+Writ*2", "Rake+Shiv+Mender+Wasp*3"),
        ("Mandate II+Decree+Writ", "Homeward+Rake+Dodger*2+Wasp"),
        ("Mandate+Injunction+Writ*2", "Rake*2+Wasp*2"),
        ("Decree+Decree II+Statute*2+Warrant+Writ", "Rake*2+Grudge+Hauler+Wasp*3"),
    };

    /// <summary>
    /// One head against another, each start fought twice with the seats changed, so that it does not matter which fleet is the better one. Only what the first head does better counts. All the
    /// comparisons run at the same time, start by start.
    /// </summary>
    private static void Versus(SpaceData data, string dir, string[] grounds, (string Hand, string Coll)[] pairs, (string First, string Second)[] heads, int battles, ulong seed, int threads, bool each, bool swap, int attacker)
    {
        var watch = Stopwatch.StartNew();
        var done = heads.Select(_ => new Bout?[battles]).ToArray();
        var places = grounds.Select(g => Ground(Path.Combine(dir, "design"), g)).ToArray();
        int Start(int k) => swap ? k / 2 : k; int Seat(int k) => swap ? k % 2 : 0;
        int PairOf(int k) => Start(k) % pairs.Length;
        int PlaceOf(int k) => (Start(k) + Start(k) / pairs.Length) % places.Length;         // every pair comes to every place
        Parallel.ForEach(Partitioner.Create(0, battles * heads.Length, 1), new ParallelOptions { MaxDegreeOfParallelism = threads }, range =>
        {
            int k = range.Item1 / heads.Length, h = range.Item1 % heads.Length, seat = Seat(k); // the first head has the Hand, then the Collective
            var (hand, coll) = pairs[PairOf(k)];
            ulong n = seed + (ulong)Start(k);
            done[h][k] = BoutOf(Meet(places[PlaceOf(k)], data, hand, coll, n, Start(k) / 2 % 2 == 1, attacker == 2 ? 1 - seat : attacker), data, n, Lead(seat == 0 ? heads[h].First : heads[h].Second, 0, n, data), Lead(seat == 0 ? heads[h].Second : heads[h].First, 1, n + 1_000_003, data));
            var b = done[h][k]!;
            Console.Error.WriteLine($"{h} {k} {(b.Winner == seat ? "won" : "lost")} {b.Why} {b.Ticks / 10} s, lost {b.CostLost[seat]} v {b.CostLost[1 - seat]}; {b.Plans[seat]}");
        });
        for (int h = 0; h < heads.Length; h++)
        {
            var all = done[h].Select(b => b!).ToArray();
            var jobs = Enumerable.Range(0, battles).ToArray();
            string Line(IEnumerable<int> ks)
            {
                var q = ks.ToList();
                int won = q.Count(k => all[k].Winner == Seat(k)), lost = q.Count(k => all[k].Winner == 1 - Seat(k));
                return $"wins {won}, loses {lost} of {q.Count} (as the Hand {q.Count(k => Seat(k) == 0 && all[k].Winner == 0)}, as the Collective {q.Count(k => Seat(k) == 1 && all[k].Winner == 1)}); cost lost {q.Average(k => all[k].CostLost[Seat(k)]):F0} v {q.Average(k => all[k].CostLost[1 - Seat(k)]):F0}";
            }
            var t = all.Select(b => b.Ticks).Order().ToList();
            Console.WriteLine($"{heads[h].First} v {heads[h].Second}: {Line(jobs)}; {t[t.Count / 10] / 10}/{t[t.Count / 2] / 10}/{t[t.Count * 9 / 10] / 10} s, no end {all.Count(b => b.Why == SpaceEndReason.Cap)}; stands over 25 s in {all.Count(b => b.LongestStand > StandTicks)}; "
                + $"thinks {jobs.Average(k => all[k].ThinkMs[Seat(k)]):F2} ms a tick, worst {all.Max(b => b.SlowestThink):F0}; refused {jobs.Sum(k => all[k].Refused[Seat(k)])}");
            // what it began with, how often, how often it won with that, and how often it changed its mind
            foreach (var g in jobs.Where(k => all[k].Plans[Seat(k)] != "").GroupBy(k => all[k].Plans[Seat(k)].Split(", ")[0].Split(' ')[^1]).OrderByDescending(g => g.Count()))
                Console.WriteLine($"  {g.Key}: {g.Count()} times, wins {g.Count(k => all[k].Winner == Seat(k))}, changed to another plan in {g.Count(k => all[k].Plans[Seat(k)].Contains(','))}");
            foreach (int k in jobs) if (all[k].Why == SpaceEndReason.Cap) Console.WriteLine($"  NO END: --ground {places[PlaceOf(k)].Id} --hand \"{pairs[PairOf(k)].Hand}\" --coll \"{pairs[PairOf(k)].Coll}\" --seed {seed + (ulong)Start(k)}{(Start(k) / 2 % 2 == 1 ? " --turned 1" : "")}, the first head has the {(Seat(k) == 0 ? "Hand" : "Collective")}; {all[k].Plans[0]} | {all[k].Plans[1]}");
            if (!each) continue;
            for (int p = 0; p < pairs.Length; p++) if (jobs.Any(k => PairOf(k) == p)) Console.WriteLine($"   {pairs[p].Hand} v {pairs[p].Coll} ({Cost(data, pairs[p].Hand)} v {Cost(data, pairs[p].Coll)}): {Line(jobs.Where(k => PairOf(k) == p))}; the Hand wins {jobs.Count(k => PairOf(k) == p && all[k].Winner == 0)}");
            if (places.Length > 1) for (int g = 0; g < places.Length; g++) if (jobs.Any(k => PlaceOf(k) == g)) Console.WriteLine($"   {places[g].Id}: {Line(jobs.Where(k => PlaceOf(k) == g))}");
        }
        Console.WriteLine($"{watch.Elapsed.TotalSeconds:F0} s");
    }

    /// <summary>
    /// `sim space worth`: battles between fleets drawn at random that the data takes for a fair match, one line each, for whoever works out what a class is worth. rule: m7-space-battle §31.3
    /// </summary>
    private static int Worths(string[] a)
    {
        var o = Options(a, "--battles", "--seed", "--threads", "--data", "--ground", "--leads", "--out");
        string dir = o.GetValueOrDefault("--data", Path.GetDirectoryName(DesignDir)!);
        var data = SpaceData.Load(dir);
        int battles = Whole(o, "--battles", 100), done = 0;
        ulong first = Seed(o);
        var places = (o.TryGetValue("--ground", out var g) ? g.Split(',').Select(x => Ground(Path.Combine(dir, "design"), x)) : SpaceGround.All(Path.Combine(dir, "design"))).ToArray();
        var led = o.GetValueOrDefault("--leads", "normal:normal").Split(':');
        using var lines = new StreamWriter(o.GetValueOrDefault("--out", "worth.csv"), true);
        Parallel.ForEach(Partitioner.Create(0, battles, 1), new ParallelOptions { MaxDegreeOfParallelism = Whole(o, "--threads", Environment.ProcessorCount) }, range =>
        {
            ulong n = first + (ulong)range.Item1;
            var rng = new GameRng(n * 7919);
            // a side of any strength between a cruiser and a full fleet, and a match for it
            var seedling = SpaceFleet.Parse("Mandate") with { Ships = ImmutableArray.Create(Enumerable.Range(0, rng.NextInt(1, 5)).Select(_ => new FleetShip("Decree II")).ToArray()) };
            int side = (int)(n % 2);
            var one = SpaceFleet.Against(seedling, side, n * 2, data); var other = SpaceFleet.Against(one, 1 - side, n * 2 + 1, data);
            if (rng.NextInt(0, 2) == 0) one = Bare(one);     // now and then with empty hangars: else nobody could tell what a ship is worth from what its squadrons are
            if (rng.NextInt(0, 2) == 0) other = Bare(other);
            var (hand, coll) = side == 0 ? (one, other) : (other, one);
            var ground = places[(int)(n / 2 % (ulong)places.Length)];
            var scene = rng.NextInt(0, 1) == 0 ? SpaceScene.Of(ground, hand, coll, -1, n, data) : SpaceScene.Of(ground, coll, hand, -1, n, data);
            var b = BoutOf(scene, data, n, Lead(led[0], 0, n, data), Lead(led[1], 1, n + 1_000_003, data));
            lock (lines) { lines.WriteLine($"{ground.Id},{hand.Line},{coll.Line},{b.Winner},{b.Why},{b.Ticks},{b.CostLost[0]},{b.CostLost[1]},{hand.Worth(data)},{coll.Worth(data)}"); lines.Flush(); done++; }
        });
        Console.WriteLine($"{done} battles");
        return 0;

        static SpaceFleet Bare(SpaceFleet f) => new(f.Ships.Select(s => s with { Squadrons = ImmutableArray<string>.Empty }).ToImmutableArray());
    }

    /// <summary>"dark+who": the ships of the task fly to the nearest edge with a plain move in the first second and get the order to leave when their drives are ready: nothing gives them away until then. rule: m7-space-battle §31.7</summary>
    private sealed class DarkMove(int side, ISpaceCommander? ships) : ISpaceCommander
    {
        private readonly HashSet<int> _sent = new();
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => dear.All(s => s.Id != o.Ship)).ToList();
            foreach (var s in dear)
            {
                if (v.Tick >= v.Scene.Task!.Ready) { if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SpaceOrder.Retreat(s.Id)); }
                else if (_sent.Add(s.Id)) { long edge = v.Scene.RadiusMm - 200_000, x = s.Motion.Xmm, y = s.Motion.Ymm, far = Math.Max(1, SpaceMath.Length(x, y)); orders.Add(SpaceOrder.Move(s.Id, (x * edge / far, y * edge / far))); }
            }
            return orders;
        }
    }

    /// <summary>"clock+who": he does what the line under the clock says, R as soon as waiting costs time (SpaceCommand.Ward.cs, BringsHome): the honest player. rule: m7-space-battle §31.7</summary>
    private sealed class Clocked(int side, ISpaceCommander? ships) : ISpaceCommander
    {
        private int _since = -1;
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            if (v.Tick % 10 == 0) { bool costs = dear.Any(s => WayOut.Takes(v, s.Id) is >= 0 and var takes && v.Tick / 10f + takes >= (v.Scene.Task!.Ready + v.Data.Params.JumpTicks) / 10f + 1); _since = !costs ? -1 : _since < 0 ? v.Tick : _since; }
            bool now = dear.Any(s => s.Order?.Kind == SpaceOrderKind.Retreat) || _since >= 0 && v.Tick - _since >= 50;
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => !now || dear.All(s => s.Id != o.Ship)).ToList();
            if (now) foreach (var s in dear) if (s.Order?.Kind != SpaceOrderKind.Retreat) { orders.Add(SpaceOrder.Retreat(s.Id)); }
            return orders;
        }
    }

    /// <summary>With WATCH=1: every 30 s where everybody is, for a look at one battle.</summary>
    private static readonly bool Watching = Environment.GetEnvironmentVariable("WATCH") == "1";
    private static void Traced(SpaceView v, int side, List<ShipView> dear)
    {
        if (Watching && v.Tick % 300 == 1) Console.Error.WriteLine($"at {v.Tick / 10} s bond {string.Join(" ", dear.Select(s => $"{s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}"))} mine {string.Join(" ", v.Ships.Where(s => s.Side == side && !dear.Contains(s)).Select(s => $"{s.Class.Name[..3]} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}"))} foes {string.Join(" ", v.Ships.Where(s => s.Side != side).Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}"))} marks {string.Join(" ", v.Marks.Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}"))}");
    }

    /// <summary>A head that sends the ships of the task into the Deep after so many seconds: "away210+hard".</summary>
    private sealed class Escorting(int side, ISpaceCommander? ships, int after) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => v.Tick < after * 10 || dear.All(s => s.Id != o.Ship)).ToList();
            if (v.Tick >= after * 10) foreach (var s in dear) if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SpaceOrder.Retreat(s.Id));
            Traced(v, side, dear);
            return orders;
        }
    }

    /// <summary>
    /// The lie, seen from where they come: as soon as an enemy is in sight the ships of the task go to a place on the other side of the field (metres, the sign of x is chosen) and leave from there after so many seconds; all others go to a place on
    /// the side of the enemy for so many seconds and are led from then on. rule: m7-space-battle §31.2
    /// </summary>
    private sealed class Lies(int side, ISpaceCommander ships, (long X, long Y) hide, int after, (long X, long Y) lure, int until, int fixedWay) : ISpaceCommander
    {
        private int _way; private bool _goes; private readonly HashSet<int> _sent = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            var orders = ships.Think(v).Where(o => dear.All(s => s.Id != o.Ship && (o.Target != s.Id || o.Kind != SpaceOrderKind.Escort))).ToList();
            var foes = v.Ships.Where(s => s.Side != side).Select(s => s.Motion).Concat(v.Marks.Select(m => m.Motion)).ToList(); var own = v.Ships.Where(s => s.Side == side).ToList();
            if (_way == 0 && foes.Count > 0) { _way = fixedWay != 0 ? fixedWay : foes.Average(m => (double)m.Xmm) > own.Average(s => (double)s.Motion.Xmm) ? 1 : -1; Console.Error.WriteLine($"lie t{v.Tick / 10} they come from {(_way > 0 ? "the right" : "the left")}: " + string.Join(" ", v.Ships.Where(s => s.Side != side).Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}")) + " marks " + string.Join(" ", v.Marks.Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}"))); foreach (var s in dear) orders.Add(SpaceOrder.Move(s.Id, (-_way * hide.X * 1000, hide.Y * 1000))); }
            if (v.Tick < until * 10)
            {
                orders.RemoveAll(o => own.Any(s => s.Id == o.Ship && !dear.Contains(s)));
                if (_way != 0) foreach (var s in own.Where(s => !dear.Contains(s) && _sent.Add(s.Id))) orders.Add(SpaceOrder.Move(s.Id, (_way * lure.X * 1000 + s.Id * 1200_000 - 1200_000, lure.Y * 1000)));
            }
            if (!_goes && v.Tick >= after * 10) { _goes = true; foreach (var s in dear) orders.Add(SpaceOrder.Retreat(s.Id)); }
            return orders;
        }
    }

    /// <summary>
    /// The ships of the task are led by hand: whenever an enemy that is known comes near, they go where nobody is, with a rock between them and him if there is one; when their drives are ready they leave. The others are led as ever. rule: m7-space-battle §31.2
    /// </summary>
    private sealed class Herds(int side, ISpaceCommander? ships) : ISpaceCommander
    {
        private const long NearMm = 6_500_000, RockMm = 1_800_000; private const int EveryTicks = 50, EarlyTicks = 250; // looks every five seconds; an enemy so near is one to go away from; a rock between is worth so much way; sets out for the edge so long before the drives are ready
        private readonly Dictionary<int, bool> _gone = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => dear.All(s => s.Id != o.Ship)).ToList();
            if (v.Tick % EveryTicks != 0) return orders;
            var foes = v.Ships.Where(s => s.Side != side && !s.Class.Small).Select(s => s.Motion).Concat(v.Marks.Where(m => !m.Class.Small).Select(m => m.Motion)).ToList(); if (foes.Count == 0) return orders;
            foreach (var s in dear)
            {
                long x = s.Motion.Xmm, y = s.Motion.Ymm; bool leaves = v.Tick >= v.Scene.Task!.Ready - EarlyTicks;
                if (Safe(x, y) >= NearMm) { if (leaves && !_gone.ContainsKey(s.Id)) { _gone[s.Id] = true; orders.Add(SpaceOrder.Retreat(s.Id)); } continue; }
                if (leaves && v.Scene.RadiusMm - SpaceMath.Length(x, y) < 1_500_000) { if (_gone.TryAdd(s.Id, true)) orders.Add(SpaceOrder.Retreat(s.Id)); continue; }
                var best = (Worth: long.MinValue, X: x, Y: y);
                for (int h = 0; h < 24; h++) foreach (long far in new[] { 0L, 1_200_000, 2_400_000, 4_000_000 })
                {
                    int turn = (int)(SpaceMath.Turn / 24 * (long)h); long px = x + SpaceMath.Scale(far, SpaceMath.Sin(turn)), py = y + SpaceMath.Scale(far, SpaceMath.Cos(turn));
                    if (SpaceMath.Length(px, py) > v.Scene.RadiusMm - 300_000 || !Clear(x, y, px, py)) continue;
                    long worth = Safe(px, py) - (leaves ? 2 * (v.Scene.RadiusMm - SpaceMath.Length(px, py)) : 0) - far / 10; if (worth > best.Worth) best = (worth, px, py);
                }
                _gone.Remove(s.Id); orders.Add(SpaceOrder.Move(s.Id, (best.X, best.Y)));
            }
            return orders;
            bool Clear(long ax, long ay, long bx, long by)
            {
                double dx = bx - ax, dy = by - ay, len = Math.Max(1, dx * dx + dy * dy);
                foreach (var r in v.Scene.RockCircles) { double k = Math.Clamp(((r.X - ax) * dx + (r.Y - ay) * dy) / len, 0, 1), ex = ax + k * dx - r.X, ey = ay + k * dy - r.Y; if (ex * ex + ey * ey < (double)r.R * r.R) return false; }
                return true;
            }
            // so far from the nearest of them, a rock in between counted as way
            long Safe(long px, long py) => foes.Min(m => SpaceMath.Length(px - m.Xmm, py - m.Ymm) + (Clear(px, py, m.Xmm, m.Ymm) ? 0 : RockMm));
        }
    }

    /// <summary>"put_X_Y_T+who": before the clock starts he puts the ships of the task down at that place (metres), as a player who was there first may. rule: m7-space-battle §26</summary>
    private static SpaceScene Placed(string who, SpaceScene scene, int side, SpaceData data)
    {
        bool lure = who.StartsWith("lure_", StringComparison.Ordinal);
        if (!lure && !who.StartsWith("put_", StringComparison.Ordinal) || scene.Task is not { } task || task.Side != side) return scene;
        var n = who[(lure ? 5 : 4)..who.IndexOf('+')].Split('_').Select(long.Parse).ToArray(); if (n.Length < 3) return scene;
        foreach (int i in task.Ships.Skip(lure ? 1 : 0)) scene = scene.NearestPlace(i, n[0] * 1000, n[1] * 1000, data) is var (x, y) ? scene.Put(i, x, y, scene.Ships[i].Heading, data) : throw new ArgumentException($"No room at {n[0]}, {n[1]}: {scene.WhyNot(i, n[0] * 1000, n[1] * 1000, data).Why}.");
        return scene;
    }

    /// <summary>One of the ships of the task leaves at once and is hunted, the others lie still and leave after so many seconds: "lure_250+taptwice"; "lure_X_Y_250+who" puts these others down at that place first (metres). One of them away is enough. rule: m7-space-battle §26, §31.7</summary>
    private sealed class Lures(int side, ISpaceCommander? ships, int after) : ISpaceCommander
    {
        private bool _sent, _goes;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var all = v.Scene.Task is { } t && t.Side == side ? t.Ships : ImmutableArray<int>.Empty; var dear = v.Ships.Where(s => s.Side == side && all.Contains(s.Id)).ToList();
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => !all.Contains(o.Ship) && !(all.Contains(o.Target) && o.Kind == SpaceOrderKind.Escort)).ToList();
            if (!_sent) { _sent = true; if (all.Length > 0) orders.Add(SpaceOrder.Retreat(all[0])); }
            if (!_goes && v.Tick >= after * 10) { _goes = true; foreach (var s in dear.Where(s => s.Id != all[0])) orders.Add(SpaceOrder.Retreat(s.Id)); }
            Traced(v, side, dear);
            return orders;
        }
    }

    /// <summary>The lie: the ships of the task set out at once for a place of their own (metres), away from everybody else, and leave from there after so many seconds; the others are led as ever. rule: m7-space-battle §31.2</summary>
    private sealed class Slips(int side, ISpaceCommander? ships, long x, long y, int after) : ISpaceCommander
    {
        private bool _sent, _goes;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var dear = v.Ships.Where(s => s.Side == side && v.Scene.Task is { } t && t.Side == side && t.Ships.Contains(s.Id)).ToList();
            var orders = (ships?.Think(v) ?? Array.Empty<SpaceOrder>()).Where(o => dear.All(s => s.Id != o.Ship && (o.Target != s.Id || o.Kind != SpaceOrderKind.Escort))).ToList();
            if (!_sent) Console.Error.WriteLine($"start t{v.Tick} " + string.Join(" ", v.Ships.Select(s => $"{s.Class.Name} {s.Motion.Xmm / 1000};{s.Motion.Ymm / 1000}")));
            if (!_sent) { _sent = true; if (x != long.MinValue) foreach (var s in dear) orders.Add(SpaceOrder.Move(s.Id, (x * 1000, y * 1000))); }
            Traced(v, side, dear);
            if (!_goes && v.Tick >= after * 10) { _goes = true; foreach (var s in dear) orders.Add(SpaceOrder.Retreat(s.Id)); }
            return orders;
        }
    }

    /// <summary>
    /// Everybody runs with the ships of the task: these fly straight to the edge that lies farthest from where the enemy came out, all others stay beside them, and they jump as soon as their drives may count. That must not be the easy
    /// way out of a fight about a transport. rule: m7-space-battle §31.2 (the Admiral, board 2026-12-27 19:12)
    /// </summary>
    private sealed class FleeHead(int side) : ISpaceCommander
    {
        private const int EdgePercent = 90;
        private bool _off;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Scene.Task is not { Kind: SpaceTaskKind.Escort } task || task.Side != side) return [];
            var own = v.Ships.Where(s => s.Side == side).ToList(); var dear = own.Where(s => task.Ships.Contains(s.Id)).ToList();
            if (dear.Count == 0) return [];
            var orders = new List<SpaceOrder>();
            if (!_off && v.Marks.FirstOrDefault() is { } from && SpaceMath.Length(from.Motion.Xmm, from.Motion.Ymm) is var far and > 0)
            {
                _off = true; long edge = v.Scene.RadiusMm * EdgePercent / 100;
                foreach (var s in dear) orders.Add(SpaceOrder.Move(s.Id, (-from.Motion.Xmm * edge / far, -from.Motion.Ymm * edge / far)));
                foreach (var s in own.Except(dear)) orders.Add(SpaceOrder.Escort(s.Id, dear[0].Id));
            }
            if (v.Tick >= task.Ready) foreach (var s in dear) if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SpaceOrder.Retreat(s.Id));
            return orders;
        }
    }

    /// <summary>A head whose squadrons all go for the dearest enemy ship in sight at once: what a player does who presses Strike and looks away.</summary>
    private sealed class Rushed(int side, ISpaceCommander ships) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = ships.Think(v).Where(o => v.Fighters.All(f => f.Id != o.Ship)).ToList();
            if (v.Tick % 10 != 0 || v.Ships.Where(s => s.Side != side).OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id).FirstOrDefault() is not { } prey) return orders;
            foreach (var f in v.Fighters.Where(f => f.Side == side && f.State != FighterState.Rearming)) if (f.Order is not { Kind: SpaceOrderKind.Attack } o || v.Ships.All(s => s.Id != o.Target)) orders.Add(SpaceOrder.Attack(f.Id, prey.Id));
            return orders;
        }
    }

    /// <summary>
    /// A head that does not wait too long: `quit40+normal` = a big ship goes home under 40 of 100 hull, `quit130+normal` under 30 of 100 shield, whatever may hold it, one at a time and only while another big one fights on; the nearest big friend
    /// turns to whoever is nearest to it. That is a player who saves his ship under cover, to count what a beam and a field take away from him. rule: board of the big night, orders 86 and 87
    /// </summary>
    private sealed class Quits(int side, ISpaceCommander head, int percent) : ISpaceCommander
    {
        private readonly HashSet<int> _gone = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = head.Think(v).Where(o => !_gone.Contains(o.Ship)).ToList();
            if (v.Tick % 10 != 0) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small && !_gone.Contains(s.Id) && s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => s.Id).ToList();
            if (big.Count < 2 || _gone.Any(g => v.Ship(g) != null) || big.Where(s => s.CannotLeave == null && (percent <= 100 ? s.Hull * 100 < s.Class.HullMilli * percent : s.Shield * 100 < s.Class.ShieldMilli * (percent - 100))).OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id).FirstOrDefault() is not { } hurt) return orders;
            _gone.Add(hurt.Id);
            orders.RemoveAll(o => o.Ship == hurt.Id);
            orders.Add(SpaceOrder.Retreat(hurt.Id));
            long Off(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
            if (v.Ships.Where(s => s.Side != side && !s.Class.Small).OrderBy(s => Off(s, hurt)).ThenBy(s => s.Id).FirstOrDefault() is { } at)
            {
                var friend = big.Where(s => s.Id != hurt.Id).OrderBy(s => Off(s, hurt)).ThenBy(s => s.Id).First();
                orders.RemoveAll(o => o.Ship == friend.Id); orders.Add(SpaceOrder.Attack(friend.Id, at.Id));
            }
            return orders;
        }
    }

    /// <summary>
    /// The careless player of a big fight: everything it has, squadrons too, at the dearest enemy in sight with one click, and then it looks away until that one is gone. With nobody in sight it
    /// goes where they came out of the Deep, or over the middle to the other side. rule: board of the big night, 05:32 (ONE CLICK IS ONE ATTACK)
    /// To find out what of it does the harm, letters behind the name take one mistake away each: w = the squadrons are led as the computer leads them, s = the small ships stay with the big ones,
    /// n = the nearest big enemy, not the dearest one, r = he clicks anew when a dearer one than his target comes into sight,
    /// b = he clicks at no small one before he has seen a big one.
    /// </summary>
    private sealed class ClickHead(int side, string without) : ISpaceCommander
    {
        private readonly WingHead? _wings = without.Contains('w') ? new(side) : null;
        private int _at = -1;
        private bool _bigSeen;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = new List<SpaceOrder>();
            _wings?.Think(v, orders);
            if (v.Tick % 10 != 0) return orders;
            var own = v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
            if (v.Helpless == side) { foreach (var s in own) orders.Add(SpaceOrder.Retreat(s.Id)); return orders; }
            bool dearer = without.Contains('r') && v.Ship(_at) is { } old && v.Ships.Any(s => s.Side != side && s.Class.Cost > old.Class.Cost);
            if (!dearer && (v.Ships.Any(s => s.Id == _at) || v.Marks.Any(m => m.Id == _at))) return orders;
            _bigSeen |= v.Ships.Any(s => s.Side != side && !s.Class.Small);
            var foes = v.Ships.Where(s => s.Side != side && (_bigSeen || !s.Class.Small || !without.Contains('b'))).ToList(); var big = own.Where(s => !s.Class.Small).ToList();
            var prey = without.Contains('n') && big.Count > 0 && foes.Exists(s => !s.Class.Small) ? foes.Where(s => !s.Class.Small).OrderBy(e => big.Min(s => SpaceMath.Length(e.Motion.Xmm - s.Motion.Xmm, e.Motion.Ymm - s.Motion.Ymm))).ThenBy(e => e.Id).First()
                : foes.OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id).FirstOrDefault();
            if (prey != null)
            {
                _at = prey.Id; int nth = 0;
                foreach (var s in own)
                    if (s.Class.Small && big.Count > 0 && without.Contains('s')) { if (s.Order?.Kind != SpaceOrderKind.Escort) orders.Add(SpaceOrder.Escort(s.Id, big[nth++ % big.Count].Id)); }
                    else orders.Add(SpaceOrder.Attack(s.Id, _at));
                if (_wings == null) foreach (var f in v.Fighters.Where(f => f.Side == side)) orders.Add(SpaceOrder.Attack(f.Id, _at));
                return orders;
            }
            _at = -1;
            foreach (var s in own.Where(s => s.Order == null))
                orders.Add(SpaceOrder.Move(s.Id, v.Marks.FirstOrDefault() is { } m ? (m.Motion.Xmm, m.Motion.Ymm) : (-s.Motion.Xmm / 2, -s.Motion.Ymm / 2)));
            return orders;
        }
    }

    /// <summary>Who is attacked sends one small ship to where they come from, lies still with all others, and leads from the moment in which a big enemy is within 9 km of a big ship of his. rule: m7-space-battle §31.2</summary>
    private sealed class Scouts(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long NearMm = 9_000_000;
        private bool _on, _sent;

        /// <summary>Who leads once they are near.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small).ToList();
            _on |= v.Helpless == side || v.Ships.Any(e => e.Side != side && !e.Class.Small && big.Any(o => SpaceMath.Length(o.Motion.Xmm - e.Motion.Xmm, o.Motion.Ymm - e.Motion.Ymm) < NearMm));
            if (_on) return then.Think(v);
            if (_sent || big.Count == 0 || v.Ships.FirstOrDefault(s => s.Side == side && s.Class.Small) is not { } scout) return [];
            _sent = true;
            return [SpaceOrder.Move(scout.Id, (-big.Sum(s => s.Motion.Xmm) / big.Count, -big.Sum(s => s.Motion.Ymm) / big.Count))];
        }
    }

    /// <summary>
    /// Leads as the other one does until the ship that must not get away is in sight; from then on everybody goes for that one, past the guards that shoot at them. Out of sight, or with its engines dead (then it cannot leave), he leads as
    /// before, but the small ships keep the order they have while it is only out of sight. Counted for Out of the Dust. rule: m7-space-battle §31.7, §12.10, §19.3
    /// </summary>
    private sealed class Past(int side, ISpaceCommander then) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0 || v.Scene.Task is not { } task || task.Side == side) return orders;
            int at = task.Ships.Min(); var own = v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => s.Id).ToList(); var prey = v.Ships.FirstOrDefault(s => s.Id == at);
            if (prey == null) return _seen ? orders.Where(o => !own.Exists(s => s.Id == o.Ship && s.Class.Small)).ToList() : orders;
            _seen = true; if (prey.Systems[(int)SpaceSystem.Engines] >= Flight.EnginesOut) return orders;
            return own.Where(s => s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at).Select(s => SpaceOrder.Attack(s.Id, at)).ToList();
        }

        private bool _seen;
    }

    /// <summary>One click for everybody at the ship that must not get away, as the screen gives it, as soon as that ship is seen, and again whenever it comes back into sight. rule: m7-space-battle §19.6</summary>
    private sealed class Tip(int side, ISpaceCommander then) : ISpaceCommander
    {
        private bool _saw;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Helpless == side || v.Scene.Task is not { } task) return then.Think(v);
            int at = task.Ships.Min(); bool sees = v.Ships.Any(s => s.Id == at);
            if (v.Tick % 10 != 0) return _saw ? [] : then.Think(v);
            if (!sees) return _saw && v.Ships.Any(s => s.Side == side && s.Order != null) ? [] : then.Think(v);
            var own = v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => s.Id).ToList();
            bool told = own.TrueForAll(s => s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == at || s.Order is { Kind: SpaceOrderKind.Escort } c && c.Until == at);
            _saw = true; return told ? [] : SpaceBattle.AttackTogether(v, own.Select(s => s.Id), at);
        }
    }

    /// <summary>
    /// The one idea of Out of the Dust: the big ships go for the ship that must not get away, the small ones take places 2.3 km behind it and attack its engines once its shield is under 20%, for with dead engines it cannot leave. With its
    /// engines dead he leads as the other one does; also as long as it is out of sight, and then at the other one's pace. `stern8+simple`: orders only every 8 s, as a hand gives them that looks elsewhere in between. rule: m7-space-battle §12.10, §19.3, §31.7
    /// </summary>
    private sealed class Stern(int side, ISpaceCommander then, int every) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0 || v.Scene.Task is not { } task || task.Side == side) return orders;
            int at = task.Ships.Min(); var prey = v.Ships.FirstOrDefault(s => s.Id == at); var own = v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => s.Id).ToList();
            if (prey == null || prey.Systems[(int)SpaceSystem.Engines] >= Flight.EnginesOut) return orders;
            if (v.Tick % (every * 10) != 0) return [];
            var big = own.Where(s => !s.Class.Small).ToList(); var small = own.Where(s => s.Class.Small).ToList(); var list = new List<SpaceOrder>();
            foreach (var s in big) if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at) list.Add(SpaceOrder.Attack(s.Id, at));
            bool down = prey.Shield * 100 < prey.Class.ShieldMilli * 20; int k = 0;
            foreach (var s in small)
            {
                int turn = k++ is var j && j % 2 == 0 ? j / 2 : -(j + 1) / 2; int h = SpaceMath.Wrap((long)prey.Motion.H + SpaceMath.HalfTurn + turn * 18 * SpaceMath.Degree); long far = 2_300_000;
                (long X, long Y) p = (prey.Motion.Xmm + SpaceMath.Scale(far, SpaceMath.Sin(h)), prey.Motion.Ymm + SpaceMath.Scale(far, SpaceMath.Cos(h)));
                if (down) { if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != at) list.Add(SpaceOrder.Attack(s.Id, at)); }
                else if (s.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - p.X, m.Points[^1].Y - p.Y) > 800_000) list.Add(SpaceOrder.Move(s.Id, p));
            }
            return list;
        }
    }

    /// <summary>Who is attacked lies still, and leads from the moment in which a big enemy is in sight. rule: m7-space-battle §31.2</summary>
    private sealed class Waits(int side, ISpaceCommander then) : ISpaceCommander
    {
        private bool _on;

        /// <summary>Who leads once he has seen them.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v) => (_on |= v.Helpless == side || v.Ships.Any(e => e.Side != side && !e.Class.Small)) ? then.Think(v) : [];
    }

    /// <summary>
    /// First they come together 3 km before the middle of the field, in a line half as wide as the one they started in; when everybody is there, a big enemy is within 6 km of a big ship of his, or 90 s are over, he leads as the other one does.
    /// One idea against the plain leader, who sends the fast ones ahead alone. rule: m7-space-battle §31.8
    /// </summary>
    private sealed class Gathers(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long BeforeMm = 3_000_000, NearMm = 6_000_000, ThereMm = 400_000;
        private const int MostTicks = 900;
        private readonly Dictionary<int, (long X, long Y)> _to = new(); // lookup only
        private bool _on;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var own = v.Ships.Where(s => s.Side == side).OrderBy(s => s.Id).ToList();
            if (_on || own.Count == 0) return then.Think(v);
            if (_to.Count == 0)
            {
                long mx = own.Sum(s => s.Motion.Xmm) / own.Count, my = own.Sum(s => s.Motion.Ymm) / own.Count, far = Math.Max(1, SpaceMath.Length(mx, my)), at = Math.Min(far, BeforeMm);
                foreach (var s in own) _to[s.Id] = (mx * at / far + (s.Motion.Xmm - mx) / 2, my * at / far + (s.Motion.Ymm - my) / 2);
                return own.Select(s => SpaceOrder.Move(s.Id, _to[s.Id])).ToList();
            }
            _on = v.Helpless == side || v.Tick > MostTicks || Close(v, side, NearMm) || own.All(s => _to.TryGetValue(s.Id, out var p) && SpaceMath.Length(s.Motion.Xmm - p.X, s.Motion.Ymm - p.Y) <= ThereMm);
            return _on ? then.Think(v) : [];
        }
    }

    /// <summary>A big enemy in sight is so near to a big ship of this side.</summary>
    private static bool Close(SpaceView v, int side, long nearMm) => v.Ships.Any(e => e.Side != side && !e.Class.Small && v.Ships.Any(o => o.Side == side && !o.Class.Small && SpaceMath.Length(o.Motion.Xmm - e.Motion.Xmm, o.Motion.Ymm - e.Motion.Ymm) <= nearMm));

    /// <summary>
    /// First they all go into the gas that is nearest to them and lie still in it, until a big enemy is within three quarters of the biggest ship's reach or 150 s are over; then he leads as the other one does.
    /// One idea against the plain leader, who fights in the open. rule: m7-space-battle §31.8
    /// </summary>
    private sealed class Hides(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long LeastMm = 600_000;
        private const int MostTicks = 1500;
        private bool _on, _sent;

        /// <summary>Who leads once a big one of theirs is close.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var own = v.Ships.Where(s => s.Side == side).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).ToList();
            if (_on || own.Count == 0) return then.Think(v);
            if (!_sent)
            {
                _sent = true; var m = own[0].Motion;
                var into = v.Scene.Gas.SelectMany(g => g.Circles).Where(c => c.R >= LeastMm).OrderBy(c => SpaceMath.Length(c.X - m.Xmm, c.Y - m.Ymm)).ThenBy(c => c.X).Take(1).ToList();
                if (into.Count > 0) return own.Select((s, i) => SpaceOrder.Move(s.Id, (into[0].X + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * into[0].R / 3, into[0].Y))).ToList();
                _on = true;
            }
            _on |= v.Helpless == side || v.Tick > MostTicks || Close(v, side, own[0].Class.LongReachMm * 3 / 4);
            return _on ? then.Think(v) : [];
        }
    }

    /// <summary>
    /// Leads as the other one does, but a big ship whose shield is down to 15 of 100 breaks off: into the nearest gas, or behind the nearest rock when that is nearer, until its shield is back at 70 of 100 or 90 s are over. Once every two minutes at most.
    /// One idea against the plain leader, whose ships fight on without a shield. rule: m7-space-battle §31.8, §12.7
    /// </summary>
    private sealed class Mends(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const int DownPercent = 15, BackPercent = 70, MostTicks = 900, AgainTicks = 1200;
        private const long LeastMm = 600_000, BesideMm = 400_000;
        private readonly SortedDictionary<int, int> _since = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v).ToList();
            if (v.Helpless == side || v.Tick % 10 != 0) return orders.Where(o => !Away(o.Ship, v)).ToList();
            var foes = v.Ships.Where(e => e.Side != side && !e.Class.Small).ToList();
            foreach (var s in v.Ships.Where(s => s.Side == side && !s.Class.Small && s.Class.ShieldMilli > 0 && s.Order?.Kind != SpaceOrderKind.Retreat).OrderBy(s => s.Id))
            {
                if (_since.TryGetValue(s.Id, out int since) && v.Tick - since < AgainTicks || s.Shield * 100 > s.Class.ShieldMilli * DownPercent || foes.Count == 0) continue;
                long mx = s.Motion.Xmm, my = s.Motion.Ymm;
                var e = foes.OrderBy(e => SpaceMath.Length(e.Motion.Xmm - mx, e.Motion.Ymm - my)).ThenBy(e => e.Id).First().Motion;
                var spots = v.Scene.Gas.SelectMany(g => g.Circles).Where(c => c.R >= LeastMm).Select(c => (c.X, c.Y)).ToList();
                foreach (var c in v.Scene.Rocks.SelectMany(r => r.Circles).Where(c => c.R >= LeastMm))
                {
                    long dx = c.X - e.Xmm, dy = c.Y - e.Ymm, far = Math.Max(1, SpaceMath.Length(dx, dy)), off = c.R + s.Class.LengthMm / 2 + BesideMm;
                    spots.Add((c.X + dx * (off / 1000) / (far / 1000 + 1), c.Y + dy * (off / 1000) / (far / 1000 + 1)));
                }
                spots = spots.Where(p => SpaceMath.Length(p.X, p.Y) < v.Scene.RadiusMm).OrderBy(p => SpaceMath.Length(p.X - mx, p.Y - my)).ToList();
                if (spots.Count == 0) continue;
                _since[s.Id] = v.Tick; orders.Add(SpaceOrder.Move(s.Id, spots[0]));
            }
            return orders.Where(o => o.Kind == SpaceOrderKind.Move && _since.GetValueOrDefault(o.Ship, -1) == v.Tick || !Away(o.Ship, v)).ToList();
        }

        private bool Away(int ship, SpaceView v) => _since.TryGetValue(ship, out int since) && v.Tick - since < MostTicks && v.Ship(ship) is { } s && s.Shield * 100 < s.Class.ShieldMilli * BackPercent;
    }

    /// <summary>
    /// Leads as the other one does, but his squadrons go for the small enemy ship nearest to his biggest one as long as there is one in sight, and leave the big ones to the big guns. rule: m7-space-battle §31.8, §14.10
    /// </summary>
    private sealed class Sweeps(int side, ISpaceCommander ships) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = ships.Think(v);
            if (v.Ships.Where(s => s.Side == side).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } first) return orders;
            if (v.Ships.Where(e => e.Side != side && e.Class.Small).OrderBy(e => SpaceMath.Length(e.Motion.Xmm - first.Motion.Xmm, e.Motion.Ymm - first.Motion.Ymm)).ThenBy(e => e.Id).FirstOrDefault() is not { } prey) return orders;
            var mine = orders.Where(o => v.Fighters.All(f => f.Id != o.Ship)).ToList();
            if (v.Tick % 10 == 0) foreach (var f in v.Fighters.Where(f => f.Side == side && f.State != FighterState.Rearming)) if (f.Order is not { Kind: SpaceOrderKind.Attack } o || v.Ships.All(s => s.Id != o.Target)) mine.Add(SpaceOrder.Attack(f.Id, prey.Id));
            return mine;
        }
    }

    /// <summary>
    /// Leads as the other one does, but his squadrons go for the ship that the battle is about as soon as it is in sight, wherever it lies, and with <c>prey+</c> the big guns too, past everybody who guards it. rule: m7-space-battle §31.7, §14.10
    /// </summary>
    private sealed class Preys(int side, ISpaceCommander then, bool guns) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Scene.Task is not { } task || task.Side == side || v.Ships.Where(e => e.Side != side && task.Ships.Contains(e.Id)).OrderBy(e => e.Id).FirstOrDefault() is not { } prey) return orders;
            var big = guns ? v.Ships.Where(s => s.Side == side && !s.Class.Small && s.Order?.Kind != SpaceOrderKind.Retreat).ToList() : [];
            var mine = orders.Where(o => v.Fighters.All(f => f.Id != o.Ship) && !big.Exists(s => s.Id == o.Ship)).ToList();
            if (v.Tick % 10 != 0) return mine;
            foreach (var f in v.Fighters.Where(f => f.Side == side && f.State != FighterState.Rearming)) if (f.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != prey.Id) mine.Add(SpaceOrder.Attack(f.Id, prey.Id));
            foreach (var s in big) if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != prey.Id) mine.Add(SpaceOrder.Attack(s.Id, prey.Id));
            return mine;
        }
    }

    /// <summary>
    /// Leads as the other one does, but nobody of his shoots before one of his big ships is within half its reach of a big enemy or one of his ships was hit: they come up quietly, and the first salvo is a near one.
    /// One idea against the plain leader, who opens fire as soon as he can. rule: m7-space-battle §31.8, §9
    /// </summary>
    private sealed class Sneaks(int side, ISpaceCommander then) : ISpaceCommander
    {
        private bool _on;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v); if (_on) return orders;
            var own = v.Ships.Where(s => s.Side == side).OrderBy(s => s.Id).ToList();
            _on = v.Helpless == side || own.Exists(s => s.Shield < s.Class.ShieldMilli || s.Hull < s.Class.HullMilli) || own.Exists(o => !o.Class.Small && v.Ships.Any(e => e.Side != side && !e.Class.Small && SpaceMath.Length(o.Motion.Xmm - e.Motion.Xmm, o.Motion.Ymm - e.Motion.Ymm) <= o.Class.LongReachMm / 2));
            var how = _on ? SpaceBehaviour.Defensive : SpaceBehaviour.Passive;
            return own.Where(s => s.Behaviour != how).Select(s => SpaceOrder.Behave(s.Id, how)).Concat(orders).ToList();
        }
    }

    /// <summary>
    /// Leads as the other one does, but his small ships go for the engines of the biggest enemy in sight at once, from behind, and do not wait beside the big one for its shield to fall. rule: m7-space-battle §31.8, §23
    /// </summary>
    private sealed class Flanks(int side, ISpaceCommander then) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Ships.Where(e => e.Side != side && !e.Class.Small).OrderByDescending(e => e.Class.LengthMm).ThenBy(e => e.Id).FirstOrDefault() is not { } prey) return orders;
            var small = v.Ships.Where(s => s.Side == side && s.Class.Small && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
            return orders.Where(o => o.Kind == SpaceOrderKind.Retreat || !small.Exists(s => s.Id == o.Ship)).Concat(small.Where(s => !(s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == prey.Id)).Select(s => SpaceOrder.Attack(s.Id, prey.Id, AttackManner.FromBehind))).ToList();
        }
    }

    /// <summary>
    /// Takes a place 1.8 km ahead, holds it, and leads as the other one does once a big enemy is in sight: the player who is told that they attack, and holds. The plain leader goes to look for them at once
    /// </summary>
    private sealed class Inside(int side, ISpaceCommander then) : ISpaceCommander
    {
        private bool _on, _sent;

        /// <summary>Who leads once he has seen them.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (_on |= v.Helpless == side || v.Ships.Any(e => e.Side != side && !e.Class.Small)) return then.Think(v);
            if (_sent) return [];
            _sent = true;
            return v.Ships.Where(s => s.Side == side).Select(s => SpaceOrder.Move(s.Id, (s.Motion.Xmm, s.Motion.Ymm + (side == 0 ? 1 : -1) * 1_800_000))).ToList();
        }
    }

    /// <summary>Whether this one plays with a click or two, whatever he does before that: then the battle is told that a person leads the side.</summary>
    private static bool Clicks(ISpaceCommander? player) => player switch
    {
        Waits w => Clicks(w.Then),
        Inside i => Clicks(i.Then),
        Scouts s => Clicks(s.Then),
        Relieves r => Clicks(r.Then),
        Hides h => Clicks(h.Then),
        Mannered { Then: OneByOne } => true,
        _ => player is OneByOne or OnceHead or ClickHead or Again or Escorting or Slips or Lies or Herds or AllThere,
    };

    /// <summary>
    /// Leads as the other one does, but knows that only eight ships of his are on the field at once: as long as somebody waits in the Deep he sends his ships without a gun home, all at the start, and each that goes makes room for one that
    /// waits. With a number, `relief40+simple`, later also a big ship that has less than that percent of its hull, one at a time. rule: m7-space-battle §31.8, §32.2
    /// </summary>
    private sealed class Relieves(int side, ISpaceCommander then, int percent) : ISpaceCommander
    {
        /// <summary>Who leads the ships that stay.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var own = v.Ships.Where(s => s.Side == side).OrderBy(s => s.Id).ToList();
            var going = own.Where(s => s.Order?.Kind == SpaceOrderKind.Retreat).Select(s => s.Id).ToHashSet();
            var orders = then.Think(v).Where(o => !going.Contains(o.Ship)).ToList();
            if (v.Helpless == side || v.Tick % 10 != 0 || v.Reserve.IsDefaultOrEmpty) return orders;
            var go = own.Where(s => !going.Contains(s.Id) && s.CannotLeave == null && s.Class.LongReachMm == 0 && s.Class.CiwsReachMm == 0).ToList();
            if (go.Count == 0 && going.Count == 0 && percent > 0) go = own.Where(s => !s.Class.Small && s.CannotLeave == null && s.Hull * 100 < s.Class.HullMilli * percent).OrderBy(s => s.Hull).ThenBy(s => s.Id).Take(1).ToList();
            return orders.Where(o => !go.Exists(s => s.Id == o.Ship)).Concat(go.Select(s => SpaceOrder.Retreat(s.Id))).ToList();
        }
    }

    /// <summary>Whoever plays with one or two clicks still clicks once more for each ship that comes out of the Deep: at the nearest big enemy in sight, else at the nearest one. rule: m7-space-battle §32.2, §31.8</summary>
    private sealed class Again(int side, ISpaceCommander then) : ISpaceCommander
    {
        private readonly HashSet<int> _known = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v); var own = v.Ships.Where(s => s.Side == side).OrderBy(s => s.Id).ToList();
            if (_known.Count == 0) foreach (var s in own) _known.Add(s.Id); // whoever is there when he is asked for the first time
            if (v.Helpless == side || own.Find(s => !_known.Contains(s.Id)) is not { } one) return orders;
            if (v.Ships.Where(e => e.Side != side).OrderBy(e => e.Class.Small).ThenBy(e => SpaceMath.Length(e.Motion.Xmm - one.Motion.Xmm, e.Motion.Ymm - one.Motion.Ymm)).ThenBy(e => e.Id).FirstOrDefault() is not { } at) return orders;
            _known.Add(one.Id); return orders.Where(o => o.Ship != one.Id).Append(SpaceOrder.Attack(one.Id, at.Id)).ToList();
        }
    }

    /// <summary>
    /// Leads as the other one does, but one big ship flies to the place that the battle is about and stays there: where one at a time counts the flagship, else the Hauler, "a wall of rock", else the one with the most hull left. When it is gone the next one goes.
    /// The player who came to take a place and has read what for. rule: m7-space-battle §31.9
    /// </summary>
    private sealed class Stands(int side, ISpaceCommander? then) : ISpaceCommander
    {
        private int _who = -1;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then?.Think(v) ?? Array.Empty<SpaceOrder>(); // stand+idle: only that one ship is sent
            if (v.Helpless == side || v.Scene.Task is not { Kind: SpaceTaskKind.Hold, Place: { } place }) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small).ToList();
            if (v.Scene.Task.OneCount) _who = big.Where(s => s.Flagship).Select(s => s.Id).DefaultIfEmpty(-1).First(); // the names are read to the flagship
            else if (!big.Exists(s => s.Id == _who)) _who = big.OrderByDescending(s => s.Class.Name == "Hauler").ThenByDescending(s => s.Hull).ThenBy(s => s.Id).Select(s => s.Id).DefaultIfEmpty(-1).First();
            if (big.Find(s => s.Id == _who) is not { } one) return orders;
            bool goes = one.Order is { Kind: SpaceOrderKind.Move } now && !now.Points.IsEmpty && now.Points[^1] == (place.X, place.Y), there = place.Has(one.Motion.Xmm, one.Motion.Ymm) && one.Order is null or { Kind: SpaceOrderKind.Move };
            var rest = orders.Where(o => o.Ship != _who);
            return (goes || there ? rest : rest.Append(SpaceOrder.Move(_who, (place.X, place.Y)))).ToList();
        }
    }

    /// <summary>The clever first click where a ship holds the others by a field: before the clock starts it goes to the edge behind its own fleet and stays there. Found by the critic of 2026-12-29. rule: m7-space-battle §21.2, §31.12</summary>
    private sealed class FarField(int side, ISpaceCommander then) : ISpaceCommander
    {
        private int _id = -1; private (long X, long Y) _to;
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (_id < 0 && v.Ships.FirstOrDefault(s => s.Side == side && s.Class.HasField) is { } f)
            {
                _id = f.Id; long far = Math.Max(1, SpaceMath.Length(f.Motion.Xmm, f.Motion.Ymm)), at = v.Scene.RadiusMm - 1_200_000; _to = (f.Motion.Xmm * at / far, f.Motion.Ymm * at / far);
                return orders.Where(o => o.Ship != _id).Append(SpaceOrder.Move(_id, _to)).ToList();
            }
            return orders.Where(o => o.Ship != _id).ToList();
        }
    }

    /// <summary>
    /// First everybody to the place that the battle is about, with one click; and when a big enemy comes within so many hundred metres of it (45), one ship stays there and the others are led as the other one does.
    /// rule: m7-space-battle §31.9
    /// </summary>
    private sealed class Rings(int side, ISpaceCommander? then, int near) : ISpaceCommander
    {
        private readonly AllThere _all = new(side);
        private readonly Stands _one = new(side, then);
        private bool _on;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Scene.Task is not { Kind: SpaceTaskKind.Hold, Place: { } place }) return then?.Think(v) ?? [];
            _on |= v.Helpless == side || v.Ships.Any(e => e.Side != side && !e.Class.Small && SpaceMath.Length(e.Motion.Xmm - place.X, e.Motion.Ymm - place.Y) < near * 100_000L);
            return _on ? _one.Think(v) : _all.Think(v);
        }
    }

    /// <summary>
    /// One box round the whole fleet and one click on the place that the battle is about, as they stand; then he looks on. The laziest player who has read the line.
    /// rule: m7-space-battle §25.7, §31.9
    /// </summary>
    private sealed class AllThere(int side, bool big = false, bool small = true, long dx = 0, long dy = 0) : ISpaceCommander
    {
        private bool _done;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (_done || v.Scene.Task is not { Kind: SpaceTaskKind.Hold, Place: { } place }) return Array.Empty<SpaceOrder>();
            _done = true; if (big) return v.Ships.Where(s => s.Side == side && !s.Class.Small).Select(s => SpaceOrder.Move(s.Id, (place.X + dx, place.Y + dy))).ToList();
            var own = v.Ships.Where(s => s.Side == side && (small || !s.Class.Small)).ToList(); var to = Formation.Around(v, own.Select(s => s.Id).ToList(), own.Select(s => (s.Motion.Xmm, s.Motion.Ymm)).ToList(), (place.X + dx, place.Y + dy));
            return Formation.InTurn(v, own.Select((s, i) => SpaceOrder.Move(s.Id, to[i])).ToList());
        }
    }

    /// <summary>
    /// Leads as the other one does, but his small ships with CIWS never leave his biggest ship: they escort it to the end, one on each side. Or, with <c>hold+</c>, the ship whose field keeps the others here. rule: m7-space-battle §14.19 (order 201), §9
    /// </summary>
    private sealed class Keeps(int side, ISpaceCommander then, bool field = false) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick > 0 && v.Tick % 10 != 0) return orders;
            var own = v.Ships.Where(s => s.Side == side).OrderBy(s => s.Id).ToList();
            if (own.Where(s => !s.Class.Small).OrderByDescending(s => field && s.Class.HasField).ThenByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } ward) return orders;
            var guards = own.Where(s => s.Class.Small && s.Class.CiwsReachMm > 0 && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
            var mine = new List<SpaceOrder>();
            for (int i = 0; i < guards.Count; i++)
            {
                int place = (i % 2 == 0 ? 60 : -60) * SpaceMath.Degree;
                if (guards[i].Order is not { Kind: SpaceOrderKind.Escort } o || o.Target != ward.Id || o.Bearing != place) mine.Add(SpaceOrder.Escort(guards[i].Id, ward.Id, place));
            }
            return orders.Where(o => !guards.Exists(g => g.Id == o.Ship)).Concat(mine).ToList();
        }
    }

    /// <summary>
    /// Leads as the other one does, but looks up now and then: a big ship whose target has been out of the reach of its guns for five seconds, while another big enemy is in reach, takes that one. The plain leader and the two clicks both
    /// chase whoever they took first until it is gone: 88 to 100 of 100 seconds all of their big ships are at one and the same enemy (order 218)
    /// </summary>
    private sealed class Looks(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const int AfterTicks = 50;
        private readonly SortedDictionary<int, int> _out = new(); // by own ship: since when its target is out of reach

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side) return orders;
            var more = new List<SpaceOrder>();
            foreach (var s in v.Ships)
            {
                if (s.Side != side || s.Class.Small || s.Order is not { Kind: SpaceOrderKind.Attack } o) continue;
                long Far(ShipView e) => SpaceMath.Length(e.Motion.Xmm - s.Motion.Xmm, e.Motion.Ymm - s.Motion.Ymm);
                if (v.Ship(o.Target) is { } at && Far(at) <= s.Class.LongReachMm) { _out.Remove(s.Id); continue; }
                if (!_out.TryGetValue(s.Id, out int since)) { _out[s.Id] = v.Tick; continue; }
                if (v.Tick - since < AfterTicks || v.Ships.Where(e => e.Side != side && !e.Class.Small && Far(e) <= s.Class.LongReachMm).OrderBy(Far).ThenBy(e => e.Id).FirstOrDefault() is not { } near) continue;
                _out.Remove(s.Id); more.Add(SpaceOrder.Attack(s.Id, near.Id));
            }
            return more.Count == 0 ? orders : orders.Where(o => !more.Exists(m => m.Ship == o.Ship)).Concat(more).ToList();
        }
    }

    /// <summary>
    /// Leads as the other one does, but knows what the battle is about: every big ship goes for the enemy that has stood longest at the place it guards, for the ship it came to stop or for the one it
    /// came to burn, as soon as it is seen. The plain leader does not look at the task at all. rule: m7-space-battle §31.7 to §31.9
    /// </summary>
    private sealed class Aims(int side, ISpaceCommander then) : ISpaceCommander
    {
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0 || v.Scene.Task is not { } task) return orders;
            int prey = task.Kind == SpaceTaskKind.Hold ? task.Side == side ? v.TaskHeld.Ship : -1 : task.Side == side ? -1 : v.Ships.Where(s => task.Ships.Contains(s.Id)).Select(s => s.Id).DefaultIfEmpty(-1).Min();
            if (prey < 0 || !v.Ships.Any(s => s.Id == prey)) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small).ToList();
            return orders.Where(o => !big.Exists(s => s.Id == o.Ship)).Concat(big.Where(s => !(s.Order is { Kind: SpaceOrderKind.Attack } now && now.Target == prey)).Select(s => SpaceOrder.Attack(s.Id, prey))).ToList();
        }
    }

    /// <summary>
    /// Leads as the other one does, but thinks of his bombers: as long as a small ship with CIWS flies beside the biggest enemy he sees, every big ship of his shoots at that guard, the nearest one first, and only then at the big one.
    /// With CIWS that shoots at torpedoes this is what the torpedoes need. rule: m7-space-battle §14.19 (order 201), §9
    /// </summary>
    private sealed class Guards(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long BesideMm = 3_000_000; // so near to the big one its CIWS can still be in the way of a torpedo when it turns up on that side

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0) return orders;
            var foes = v.Ships.Where(s => s.Side != side).ToList();
            if (foes.Where(s => !s.Class.Small).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } prize) return orders;
            var guards = foes.Where(s => s.Class.Small && s.Class.CiwsReachMm > 0 && Far(s, prize) <= BesideMm).ToList();
            if (guards.Count == 0) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
            var mine = big.Select(s => (Ship: s, At: guards.OrderByDescending(g => s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == g.Id).ThenBy(g => Far(s, g)).ThenBy(g => g.Id).First())).ToList();
            return orders.Where(o => !big.Exists(s => s.Id == o.Ship)).Concat(mine.Where(m => !(m.Ship.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == m.At.Id)).Select(m => SpaceOrder.Attack(m.Ship.Id, m.At.Id))).ToList();
        }

        private static long Far(ShipView a, ShipView b) => SpaceMath.Length(a.Motion.Xmm - b.Motion.Xmm, a.Motion.Ymm - b.Motion.Ymm);
    }

    /// <summary>
    /// Leads as the other one does, but sends his bombers round: those on their way to a ship with a guard beside it fly first to a place 3 km from it on the side away from that guard, and go in from there. One such way for each time
    /// they leave their deck. rule: m7-space-battle §14.19 (order 201), §9
    /// </summary>
    private sealed class Rounds(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long BesideMm = 3_000_000, OffMm = 3_000_000, ThereMm = 700_000;
        private readonly SortedDictionary<int, (int Target, long X, long Y, bool There)> _way = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v).ToList();
            if (v.Helpless == side || v.Tick % 10 != 0) return orders;
            foreach (var f in v.Fighters.Where(f => f.Side == side && f.Class.Fighter!.Bomber).OrderBy(f => f.Id))
            {
                if (f.Motion is not { } m || f.Torpedoes == 0) { _way.Remove(f.Id); continue; }
                if (_way.TryGetValue(f.Id, out var w))
                {
                    orders.RemoveAll(o => o.Ship == f.Id);
                    if (w.There) continue;
                    if (v.Ships.FirstOrDefault(s => s.Id == w.Target) is not { } goal) { _way.Remove(f.Id); continue; }
                    if (SpaceMath.Length(m.Xmm - w.X, m.Ymm - w.Y) > ThereMm) continue;
                    _way[f.Id] = w with { There = true }; orders.Add(SpaceOrder.Attack(f.Id, goal.Id));
                    continue;
                }
                if (f.Order is not { Kind: SpaceOrderKind.Attack } at || v.Ships.FirstOrDefault(s => s.Id == at.Target && !s.Class.Small) is not { } t) continue;
                long tx = t.Motion.Xmm, ty = t.Motion.Ymm;
                if (v.Ships.Where(g => g.Side != side && g.Id != t.Id && g.Class.CiwsReachMm > 0 && SpaceMath.Length(g.Motion.Xmm - tx, g.Motion.Ymm - ty) <= BesideMm).OrderBy(g => SpaceMath.Length(g.Motion.Xmm - m.Xmm, g.Motion.Ymm - m.Ymm)).ThenBy(g => g.Id).FirstOrDefault() is not { } guard) continue;
                long dx = tx - guard.Motion.Xmm, dy = ty - guard.Motion.Ymm, far = Math.Max(1, SpaceMath.Length(dx, dy));
                var p = (X: tx + dx * (OffMm / 1000) / (far / 1000 + 1), Y: ty + dy * (OffMm / 1000) / (far / 1000 + 1));
                if (SpaceMath.Length(m.Xmm - p.X, m.Ymm - p.Y) <= SpaceMath.Length(m.Xmm - guard.Motion.Xmm, m.Ymm - guard.Motion.Ymm)) continue; // he comes from the open side anyway
                orders.RemoveAll(o => o.Ship == f.Id);
                _way[f.Id] = (t.Id, p.X, p.Y, false); orders.Add(SpaceOrder.Move(f.Id, (p.X, p.Y)));
            }
            return orders;
        }
    }

    /// <summary>
    /// Leads as the other one does, but the ship whose field keeps the others here stays out of it: 4 km behind his biggest ship, on the side away from the nearest big enemy, and his small ships with CIWS stay with it. They have to come
    /// for it, past his guns. rule: m7-space-battle §31.7, §21.2
    /// </summary>
    private sealed class Backs(int side, ISpaceCommander then) : ISpaceCommander
    {
        private const long BehindMm = 4_000_000, AnewMm = 1_500_000;
        private readonly Keeps _guards = new(side, then, field: true);

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = _guards.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).ToList();
            if (big.Find(s => s.Class.HasField) is not { } field || big.Find(s => !s.Class.HasField) is not { } front) return orders;
            var rest = orders.Where(o => o.Ship != field.Id).ToList();
            if (v.Ships.Where(s => s.Side != side && !s.Class.Small).OrderBy(e => SpaceMath.Length(e.Motion.Xmm - front.Motion.Xmm, e.Motion.Ymm - front.Motion.Ymm)).ThenBy(e => e.Id).FirstOrDefault() is not { } gun) return orders;
            long dx = front.Motion.Xmm - gun.Motion.Xmm, dy = front.Motion.Ymm - gun.Motion.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
            var to = (X: front.Motion.Xmm + dx * BehindMm / d, Y: front.Motion.Ymm + dy * BehindMm / d);
            if (field.Order is not { Kind: SpaceOrderKind.Move } m || SpaceMath.Length(m.Points[^1].X - to.X, m.Points[^1].Y - to.Y) > AnewMm) rest.Add(SpaceOrder.Move(field.Id, to));
            return rest;
        }
    }

    /// <summary>
    /// Leads as the other one does, but all his big ships shoot at one enemy, the big one that is hurt most, until it is gone. Or first at the small ones, the nearest to his biggest ship, as long as one is within 5 km of it.
    /// One idea against the plain leader, for whom every ship chooses for itself. rule: m7-space-battle §31.8
    /// </summary>
    private sealed class Focused(int side, ISpaceCommander then, bool small) : ISpaceCommander
    {
        private const long NearMm = 5_000_000;
        private int _at = -1;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = then.Think(v);
            if (v.Helpless == side || v.Tick % 10 != 0) return orders;
            var big = v.Ships.Where(s => s.Side == side && !s.Class.Small && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
            if (big.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } first) return orders;
            long Far(ShipView e) => SpaceMath.Length(e.Motion.Xmm - first.Motion.Xmm, e.Motion.Ymm - first.Motion.Ymm);
            var foes = v.Ships.Where(s => s.Side != side && s.Class.Small == small && (!small || Far(s) <= NearMm)).ToList();
            if (foes.Count == 0) { _at = -1; return orders; }
            if (!foes.Exists(s => s.Id == _at)) _at = (small ? foes.OrderBy(Far) : foes.OrderBy(s => (s.Hull + s.Shield) * 1000 / (s.Class.HullMilli + s.Class.ShieldMilli)).ThenBy(Far)).ThenBy(s => s.Id).First().Id;
            return orders.Where(o => !big.Exists(s => s.Id == o.Ship)).Concat(big.Where(s => !(s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == _at)).Select(s => SpaceOrder.Attack(s.Id, _at))).ToList();
        }
    }

    /// <summary>Leads as the other one does, but his big ships fight in this manner: at the end of their own reach, or from behind. rule: m7-space-battle §23</summary>
    private sealed class Mannered(int side, ISpaceCommander then, AttackManner how) : ISpaceCommander
    {
        /// <summary>Who leads.</summary>
        public ISpaceCommander Then => then;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v) => then.Think(v).Select(o => o.Kind == SpaceOrderKind.Attack && v.Ship(o.Ship) is { } s && s.Side == side && !s.Class.Small ? o with { Manner = how } : o).ToList();
    }

    /// <summary>
    /// One click and not one order more: they go and look, every ship and squadron gets one attack order on the enemy nearest to it when the first one comes into sight, and from then on they go on by
    /// themselves. rule: m7-space-battle §9 (order 147)
    /// </summary>
    /// <param name="tap">In this manner, as the game gives that order: all at the enemy nearest to the biggest ship, the small ones beside it until the shield is down, the squadrons by themselves. rule: m7-space-battle §19.6</param>
    /// <param name="big">The click is for the first enemy that is not small: whoever plays without thinking clicks the biggest ship he sees, and the small ones come into sight first. Until then he looks for it as if nobody were there.</param>
    /// <param name="meanwhile">Or he does what this one does until then: a click at whoever is there, and one more at the big one when it comes.</param>
    private sealed class OnceHead(int side, AttackManner? tap = null, bool big = false, ISpaceCommander? meanwhile = null) : ISpaceCommander
    {
        private readonly NearestHead _looks = new(side);
        private bool _told;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Helpless == side) return v.Tick % 10 == 0 ? v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => SpaceOrder.Retreat(s.Id)).ToList() : [];
            if (_told) return [];
            if (big && !v.Ships.Any(e => e.Side != side && !e.Class.Small) && meanwhile != null) return meanwhile.Think(v);
            if (big) v = v with { Ships = v.Ships.RemoveAll(e => e.Side != side && e.Class.Small), Marks = v.Marks.RemoveAll(m => m.Class.Small) };
            if (v.Ships.All(e => e.Side == side)) return _looks.Think(v);
            _told = true;
            SpaceOrder At(int id, Motion m) => SpaceOrder.Attack(id, v.Ships.Where(e => e.Side != side).OrderBy(e => SpaceMath.Length(e.Motion.Xmm - m.Xmm, e.Motion.Ymm - m.Ymm)).ThenBy(e => e.Id).First().Id);
            if (tap is { } how)
            {
                var own = v.Ships.Where(s => s.Side == side).ToList(); var first = own.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First();
                return SpaceBattle.AttackTogether(v, own.Select(s => s.Id), At(first.Id, first.Motion).Target, _ => how);
            }
            return v.Ships.Where(s => s.Side == side).Select(s => At(s.Id, s.Motion)).Concat(v.Fighters.Where(f => f.Side == side).Select(f => At(f.Id, f.Motion ?? v.Ship(f.Carrier)?.Motion ?? default))).ToList();
        }
    }

    /// <summary>
    /// The words "all at one" as somebody plays them who only reads them and knows no mark: one click for everybody at the nearest big enemy in sight until it is gone, then at the next one. The click sends what it sends in the game: the
    /// squadrons are left alone, and who cannot hurt an armoured hull covers. Before a big one is in sight he plays as with two clicks. Letters behind the name: d = the dearest, not the nearest one, r = he clicks anew when a dearer one
    /// comes into sight, b = he clicks at no small one before that. rule: m7-space-battle §31.8, §19.6
    /// </summary>
    private sealed class OneByOne(int side, string how) : ISpaceCommander
    {
        private readonly OnceHead _first = new(side, AttackManner.Close);
        private int _at = -1;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Helpless == side) return _first.Think(v);
            var foes = v.Ships.Where(s => s.Side != side && !s.Class.Small).ToList();
            if (_at < 0 && foes.Count == 0) return _first.Think(how.Contains('b') ? v with { Ships = v.Ships.RemoveAll(s => s.Side != side), Marks = v.Marks.RemoveAll(m => m.Class.Small) } : v);
            if (v.Tick % 10 != 0 || foes.Count == 0) return [];
            bool dearer = how.Contains('r') && v.Ship(_at) is { } old && foes.Exists(s => s.Class.Cost > old.Class.Cost);
            if (!dearer && (v.Ships.Any(s => s.Id == _at) || v.Marks.Any(m => m.Id == _at))) return [];
            var own = v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).ToList(); if (own.Count == 0) return [];
            var first = own.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First().Motion;
            _at = (how.Contains('d') || dearer ? foes.OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id) : foes.OrderBy(s => SpaceMath.Length(s.Motion.Xmm - first.Xmm, s.Motion.Ymm - first.Ymm)).ThenBy(s => s.Id)).First().Id;
            return SpaceBattle.AttackTogether(v, own.Select(s => s.Id), _at, _ => AttackManner.Close);
        }
    }

    /// <summary>
    /// He clicks once at whoever comes first, and from then on, once a second, everybody at the enemy with the mark ("hurts us most") whenever the mark has moved. He follows it and thinks about nothing else; the squadrons are left alone,
    /// as one click leaves them in the game. rule: m7-space-battle §17.7, §31.8
    /// </summary>
    private sealed class MarkHead(int side) : ISpaceCommander
    {
        private readonly OnceHead _first = new(side, AttackManner.Close);
        private int _at = -1;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (v.Helpless == side || v.Worst < 0 && _at < 0) return _first.Think(v);
            if (v.Tick % 10 != 0 || v.Worst < 0 || v.Worst == _at) return [];
            _at = v.Worst;
            return SpaceBattle.AttackTogether(v, v.Ships.Where(s => s.Side == side && s.Order?.Kind != SpaceOrderKind.Retreat).Select(s => s.Id), _at, _ => AttackManner.Close);
        }
    }

    /// <summary>Somebody who plays the game for the first time: everybody forward, everybody at the nearest enemy, the squadrons where a shield is down.</summary>
    private sealed class NearestHead(int side) : ISpaceCommander
    {
        private readonly WingHead _wings = new(side);
        private int _stands = -1; // who came for a place reads what to do: his biggest ship goes there and stays, and nobody asks what waits for it

        private SpaceOrder? Stands(SpaceView v)
        {
            if (v.Scene.Task is not { Kind: SpaceTaskKind.Hold, Place: { } place } task || task.Side == side) return null;
            if (v.Ships.All(s => s.Id != _stands)) _stands = v.Ships.Where(s => s.Side == side && !s.Class.Small && s.Order?.Kind != SpaceOrderKind.Retreat).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).Select(s => s.Id).FirstOrDefault(-1);
            return v.Ship(_stands) is { } own && own.Order?.Kind != SpaceOrderKind.Move ? SpaceOrder.Move(_stands, (place.X, place.Y)) : null;
        }

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = new List<SpaceOrder>();
            if (v.Tick % 10 != 0) return orders;
            var foes = v.Ships.Where(s => s.Side != side).ToList();
            if (v.Helpless != side && Stands(v) is { } there) orders.Add(there);
            foreach (var s in v.Ships.Where(s => s.Side == side))
            {
                if (s.Order?.Kind == SpaceOrderKind.Retreat || s.Id == _stands && v.Helpless != side) continue;
                if (v.Helpless == side) { orders.Add(SpaceOrder.Retreat(s.Id)); continue; }
                var near = foes.OrderBy(e => SpaceMath.Length(e.Motion.Xmm - s.Motion.Xmm, e.Motion.Ymm - s.Motion.Ymm)).ThenBy(e => e.Id).FirstOrDefault();
                if (near != null) { if (s.Order is not { Kind: SpaceOrderKind.Attack } o || foes.All(e => e.Id != o.Target)) orders.Add(SpaceOrder.Attack(s.Id, near.Id)); }
                else if (s.Order == null && v.Marks.FirstOrDefault() is { } m) orders.Add(SpaceOrder.Move(s.Id, (m.Motion.Xmm, m.Motion.Ymm)));
                else if (s.Order == null) orders.Add(SpaceOrder.Move(s.Id, (-s.Motion.Xmm / 2, -s.Motion.Ymm / 2))); // told nothing: over the middle, to the other side
            }
            _wings.Think(v, orders);
            return orders;
        }
    }

    /// <summary>
    /// `sim space admirals --fights all`: the fights of the game, each from many starts, with the player's side led by several players: nobody, the nearest enemy, a sensible one. Their marks:
    /// at most 25, 30 to 55 and 60 to 85 won of 100; half of the battles over in 2 to 4 minutes, none longer than 10. rule: m7-space-battle §31.2
    /// For the simple leader it prints what belongs into the columns counted, counted_on and counted_for of space-fights.csv. rule: m7-space-battle §31.11
    /// </summary>
    private static void OfferedFights(SpaceData data, string dir, string which, string[] players, string enemy, int battles, ulong seed, int threads, string? trace)
    {
        string design = Path.Combine(dir, "design");
        var fights = SpaceFight.All(design).Where(f => which == "all" ? !f.Fleets.IsEmpty || players.Contains("simple") : which.Split(',').Contains(f.Id)).ToArray();
        // a fight under another id (a row for a trial) has nobody aboard: no flagship and no guns that hit a fifth harder on either side, so it is not the fight that the player gets and its number is worth nothing. rule: m7-space-battle §28.5
        if (data.Params.FightAdmirals) { var led = SpaceLeaders.Load(dir); if (fights.FirstOrDefault(f => !f.Fleets.IsEmpty && led.Pair(f.Id) is ("", _) or (_, "")) is { } nobody) throw new ArgumentException($"{nobody.Id} has no Admirals: give it a row in design/{SpaceLeaders.PairsFile}, the same two as the fight it stands for."); }
        var grade = enemy.Split(';')[0].Split('+')[^1] switch { "easy" => AdmiralGrade.Easy, "hard" => AdmiralGrade.Hard, _ => AdmiralGrade.Normal }; // who comes on Hard only, comes here too. rule: m7-space-battle §31.1
        if (trace != null) { var g = fights[0].On(grade); ISpaceCommander? me = Lead(players[0], g.Side, seed, data), they = Lead(enemy, 1 - g.Side, seed + 1_000_003, data); BoutOf(g.Scene(design, data, seed), data, seed, g.Side == 0 ? me : they, g.Side == 0 ? they : me, trace); return; }
        var all = new Bout[fights.Length * players.Length][];
        for (int i = 0; i < all.Length; i++) all[i] = new Bout[battles];
        Parallel.ForEach(Partitioner.Create(0, all.Length * battles, 1), new ParallelOptions { MaxDegreeOfParallelism = threads }, range =>
        {
            int i = range.Item1 % all.Length, k = range.Item1 / all.Length;
            var f = fights[i / players.Length].On(grade); ulong n = seed + (ulong)k;
            ISpaceCommander? player = Lead(players[i % players.Length], f.Side, n, data), foe = Lead(enemy, 1 - f.Side, n + 1_000_003, data); var scene = Placed(players[i % players.Length], f.Scene(design, data, n), f.Side, data);
            if (foe != null) foe = SpaceFight.GoesHome(scene, 1 - f.Side, n + 1_000_003, foe);
            if (f.Fleets.IsEmpty) foe = SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, n + 1_000_003); // a scene has an enemy of its own
            all[i][k] = BoutOf(scene with { Person = Clicks(player) ? f.Side : -1 }, data, n, f.Side == 0 ? player : foe, f.Side == 0 ? foe : player, null, $"{f.Id},{players[i % players.Length]}");
            var one = all[i][k];
            Console.Error.WriteLine($"{f.Id} {players[i % players.Length]} {k} {(one.Winner == f.Side ? "won" : "lost")} {one.Why} {one.Ticks / 10} s, lost {one.CostLost[f.Side]} v {one.CostLost[1 - f.Side]}; {one.Plans[1 - f.Side]}; squadrons {one.WingsLost[f.Side]} of {one.Wings[f.Side]} v {one.WingsLost[1 - f.Side]} of {one.Wings[1 - f.Side]}; ghosts {string.Join(" ", one.Ghosts)}; ships {one.ShipsLost[f.Side]} v {one.ShipsLost[1 - f.Side]}; big ones lost {string.Join(' ', one.Ships.Where(q => q.Gone >= 0 && !data[q.Class].Small).Select(q => $"{q.Class.Replace(' ', '_')}:{q.Gone}"))}; first shots {one.FirstShots[f.Side]}{one.Task}; first shell {one.First / 10}");
        });
        for (int i = 0; i < all.Length; i++)
        {
            var f = fights[i / players.Length]; var b = all[i]; var t = b.Select(x => x.Ticks).Order().ToList();
            if (i % players.Length == 0) Console.WriteLine($"{f.Id} ({f.Ground}, {(f.Side == 0 ? "Hand" : "Collective")}{(f.Fleets.IsEmpty ? "" : $", worth {f.Fleets[f.Side].Worth(data)} v {f.On(grade).Fleets[1 - f.Side].Worth(data)}")})");
            Console.WriteLine($"   big ships that leave: enemy {LeaversOf(b, 1 - f.Side)} | own {LeaversOf(b, f.Side)}");
            Console.WriteLine($"   {players[i % players.Length],-8} wins {b.Count(x => x.Winner == f.Side) * 100 / battles,3}%, lost {b.Average(x => x.CostLost[f.Side]):F0} v {b.Average(x => x.CostLost[1 - f.Side]):F0}, {t[0] / 10}/{t[t.Count / 2] / 10}/{t[^1] / 10} s, "
                + $"{string.Join(" ", b.GroupBy(x => x.Why).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}; stands over 25 s {b.Count(x => x.LongestStand > StandTicks)}; enemy {string.Join(" ", b.SelectMany(x => x.Plans[1 - f.Side].Split('>')).Where(p => p != "").GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}; refused {b.Sum(x => x.Refused[f.Side])}/{b.Sum(x => x.Refused[1 - f.Side])}; "
                + $"after one it does not see {b.Sum(x => x.Ghosts[f.Side * 2])}/{b.Sum(x => x.Ghosts[2 - f.Side * 2])} s in {b.Count(x => x.Ghosts[0] + x.Ghosts[2] > 0)}, after a small one {b.Sum(x => x.Ghosts[f.Side * 2 + 1])}/{b.Sum(x => x.Ghosts[3 - f.Side * 2])} s");
            if (players[i % players.Length] == "simple" && (enemy is "easy" or "normal" or "hard")) Console.WriteLine($"   space-fights.csv, {(enemy == "normal" ? "counted" : $"counted_{enemy}")}: {f.Id} {b.Count(x => x.Winner == f.Side) * 100 / battles},{DateTime.Today:yyyy-MM-dd},{f.Print}");
        }
    }

    private static int Admirals(string[] a)
    {
        var o = Options(a, "--ground", "--pairs", "--hand", "--coll", "--leads", "--battles", "--seed", "--threads", "--data", "--list", "--ships", "--trace", "--versus", "--turned", "--fights", "--attacker", "--percent", "--seats", "--watch", "--has");
        if (o.TryGetValue("--watch", out var file)) _watch = new StreamWriter(file);
        string dir = o.GetValueOrDefault("--data", Path.GetDirectoryName(DesignDir)!);
        var data = SpaceData.Load(dir);
        int battles = Whole(o, "--battles", 40), threads = Whole(o, "--threads", Environment.ProcessorCount);
        ulong first = Seed(o);
        if (o.TryGetValue("--fights", out var which))
        {
            var led = o.GetValueOrDefault("--leads", "idle,nearest,hard:normal").Split(':');
            OfferedFights(data, dir, which, led[0].Split(','), led[1], battles, first, threads, o.GetValueOrDefault("--trace"));
            return 0;
        }
        var pairs = o.ContainsKey("--hand") ? new[] { (Hand: o["--hand"], Coll: o["--coll"]) } : o.TryGetValue("--pairs", out var some) ? some == "drawn" ? Drawn(data, first, 60, Whole(o, "--percent", 100), o.GetValueOrDefault("--has")) : some.Split(',').Select(n => Pairs[int.Parse(n)]).ToArray() : Pairs;
        if (o.TryGetValue("--versus", out var versus))
        {
            Versus(data, dir, o.GetValueOrDefault("--ground", "shallows").Split(','), pairs, versus.Split(',').Select(v => (v.Split(':')[0], v.Split(':')[1])).ToArray(), battles, first, threads, o.ContainsKey("--list"), !o.ContainsKey("--seats"), Whole(o, "--attacker", 0) - 1);
            return 0;
        }
        foreach (string ground in o.GetValueOrDefault("--ground", "shallows").Split(','))
            foreach (string leads in o.GetValueOrDefault("--leads", "simple:simple").Split(','))
            {
                int wins = 0, of = 0;
                foreach (var (hand, coll) in pairs)
                {
                    var g = Ground(Path.Combine(dir, "design"), ground);
                    var led = leads.Split(':');
                    if (o.TryGetValue("--trace", out var trace)) { BoutOf(Meet(g, data, hand, coll, first, o.ContainsKey("--turned")), data, first, Lead(led[0], 0, first, data), Lead(led[1], 1, first + 1_000_003, data), trace); return 0; }
                    var all = new Bout[battles];
                    var watch = Stopwatch.StartNew();
                    Parallel.For(0, battles, new ParallelOptions { MaxDegreeOfParallelism = threads }, k =>
                    {
                        ulong n = first + (ulong)k;
                        all[k] = BoutOf(Meet(g, data, hand, coll, n, k % 2 == 1), data, n, Lead(led[0], 0, n, data), Lead(led[1], 1, n + 1_000_003, data), null, $"{ground},{leads}");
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

    /// <summary>Pairs of fleets as the page before the battle draws them: any size, and an enemy that the data takes for a fair one, with its squadrons. Or the Hand's worth so many percent of the Collective's.</summary>
    /// <param name="has">Only fleets that both have a ship with this power: beam, field, wings; one-beam: just one of the two has it; no-wings: neither. null = any.</param>
    private static (string Hand, string Coll)[] Drawn(SpaceData data, ulong seed, int many, int percent, string? has)
    {
        bool With(string line) => SpaceFleet.Parse(line).Ships.Select(s => data[s.Class]).Any(c => has switch { "beam" => c.HasBeam, "field" => c.HasField, "wings" => c.Hangar > 0, _ => throw new ArgumentException($"No power '{has}'.") });
        bool one = has?.StartsWith("one-", StringComparison.Ordinal) ?? false, none = has?.StartsWith("no-", StringComparison.Ordinal) ?? false; if (one || none) has = has![(has!.IndexOf('-') + 1)..];
        if (has == null) return DrawnBy(data, "Mandate", seed, many, percent);
        return Enumerable.Range(0, 400).SelectMany(k => DrawnBy(data, has == "beam" ? "Edict" : "Mandate", seed + (ulong)(k * many), many, percent)).Where(p => none ? !With(p.Hand) && !With(p.Coll) : one ? With(p.Hand) != With(p.Coll) : With(p.Hand) && With(p.Coll)).Take(many).ToArray();
    }

    private static (string Hand, string Coll)[] DrawnBy(SpaceData data, string big, ulong seed, int many, int percent) => Enumerable.Range(0, many).Select(i =>
    {
        ulong n = seed + (ulong)i; int side = i % 2;
        var like = SpaceFleet.Of(Enumerable.Repeat("Decree II", 1 + new GameRng(n * 7919).NextInt(0, 3)).Prepend(big).ToArray());
        var one = SpaceFleet.Against(like, side, n * 2, data); var other = SpaceFleet.Against(one, 1 - side, n * 2 + 1, data);
        // the Hand's is the smaller one by so much
        for (ulong more = 1; percent != 100 && Math.Abs((side == 0 ? one : other).Worth(data) * 100 / (side == 0 ? other : one).Worth(data) - percent) > 3 && more < 5000; more++)
        {
            one = SpaceFleet.Against(like, side, n * 2 + more * 1000, data);
            var half = SpaceFleet.Of(Enumerable.Repeat("Statute", 1 + (int)(more % 8)).Concat(more % 3 == 0 ? new[] { "Mandate" } : Array.Empty<string>()).Take(8).ToArray());
            other = SpaceFleet.Against(half, 1 - side, n * 2 + 1 + more * 1000, data);
        }
        return side == 0 ? (one.Line, other.Line) : (other.Line, one.Line);
    }).ToArray();

    private static SpaceScene Meet(SpaceGround g, SpaceData data, string hand, string coll, ulong n, bool turned, int attacker = -1)
    {
        SpaceFleet h = Aboard(SpaceFleet.Parse(hand)), c = Aboard(SpaceFleet.Parse(coll));
        // as on the page before the battle: no hangar stays empty
        SpaceFleet Aboard(SpaceFleet f) => new(f.Ships.Select(s => s.Squadrons.IsEmpty ? s with { Squadrons = SpaceFleet.Wing(data[s.Class]) } : s).ToImmutableArray());
        return turned ? SpaceScene.Of(g, c, h, attacker, n, data) : SpaceScene.Of(g, h, c, attacker, n, data);
    }

    private static long Cost(SpaceData data, string fleet) => SpaceFleet.Parse(fleet).Ships.Sum(s => (long)data[s.Class].Cost + s.Squadrons.Sum(q => data[q].Cost));

    private static string Tell(Bout[] all)
    {
        var t = all.Select(b => b.Ticks).Order().ToList();
        string plans(int side) => string.Join(" ", all.SelectMany(b => b.Plans[side].Split('>')).Where(p => p != "").GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
        return $"Hand {all.Count(b => b.Winner == 0)}, Coll {all.Count(b => b.Winner == 1)}, nobody {all.Count(b => b.Winner < 0)} of {all.Length}; cost lost {all.Average(b => b.CostLost[0]):F0} v {all.Average(b => b.CostLost[1]):F0}; "
            + $"{t[t.Count / 10] / 10}/{t[t.Count / 2] / 10}/{t[t.Count * 9 / 10] / 10} s; stands over 25 s in {all.Count(b => b.LongestStand > StandTicks)}, longest {all.Max(b => b.LongestStand) / 10} s ({all.MaxBy(b => b.LongestStand)!.StandsWho}); "
            + $"thinks {all.Average(b => b.ThinkMs[0]):F2}/{all.Average(b => b.ThinkMs[1]):F2} ms a tick, worst {all.Max(b => b.SlowestThink):F0}; refused {all.Sum(b => b.Refused[0])}/{all.Sum(b => b.Refused[1])}; plans {plans(0)} | {plans(1)}";
    }

    private static Bout BoutOf(SpaceScene scene, SpaceData data, ulong seed, ISpaceCommander? hand, ISpaceCommander? coll, string? trace = null, string of = "")
    {
        using var lines = trace == null ? null : new StreamWriter(trace);
        if (lines != null) foreach (var c in scene.RockCircles) lines.WriteLine($"rock,{c.X / 1000},{c.Y / 1000},{c.R / 1000}");
        if (lines != null) foreach (var c in scene.Gas.SelectMany(q => q.Circles)) lines.WriteLine($"gas,{c.X / 1000},{c.Y / 1000},{c.R / 1000}");
        var b = SpaceBattle.Create(scene, data, seed, false, true);
        var watch = _watch == null ? null : new Watcher(b);
        var goes = new SortedDictionary<int, (int Held, int Stopped)>(); // big ships that turned away to leave
        var led = new[] { hand, coll };
        var think = new double[2]; double slowest = 0;
        var still = new int[b.Ships.Count]; int longest = 0; string who = "";
        var refused = new int[2]; var shot = new int[b.Ships.Count]; Array.Fill(shot, -1); // the first of its big guns, by ship
        var after = new int[4]; // seconds in which a ship had better attack another one than the one it took by itself: by side, out of sight and small. rule: m7-space-battle §9 (order 147)
        int held = 0; // the longest that somebody stood at the place, for a battle about one
        while (b.Result == null)
        {
            b.Step(); held = Math.Max(held, b.Ships.Max(s => s.Holds));
            foreach (var e in b.DrainEvents())
            {
                if (watch != null && e is TurnFired fired) watch.Fired(fired);
                if (watch != null && e is BeamChanged beam) watch.Beam(beam);
                if (e is ShipLeaving { On: true } g && g.Ship < b.Ships.Count && !b.Ships[g.Ship].Class.Small) goes.TryAdd(g.Ship, default);
                if (e is TurnFired t && t.Ship < shot.Length && shot[t.Ship] < 0 && t.Gun != GunKind.Ciws) shot[t.Ship] = b.Tick;
                else if (e is OrderRefused r) refused[(r.Order.Ship < b.Ships.Count ? b.Ships[r.Order.Ship] : b.Fighters[r.Order.Ship - b.Ships.Count]).Side]++;
            }
            watch?.Tick();
            if (b.Tick % 10 == 0) foreach (var s in b.Ships) if (!s.Gone && !s.EnginesOut && b.Better(s, out bool ghost) != null) after[s.Side * 2 + (ghost ? 0 : 1)]++;
            foreach (int g in goes.Keys.ToArray())
                if (b.Ships[g] is { Gone: false, CurrentOrder.Kind: SpaceOrderKind.Retreat } s) goes[g] = (goes[g].Held + (s.CaughtBy >= 0 ? 1 : 0), goes[g].Stopped + (s.JumpHeld == JumpHold.Field ? 1 : 0));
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
                foreach (var s in b.Ships.Concat(b.Fighters)) if (s.Out)
                    lines.WriteLine($"ship,{b.Tick / 10},{s.Id},{s.Side},{s.Class.Name},{s.Motion.Xmm / 1000},{s.Motion.Ymm / 1000},{s.Motion.H / SpaceMath.Degree},{s.Motion.Speed / 1000},{s.Shield * 100 / Math.Max(1, s.Class.ShieldMilli)},{s.Hull * 100 / s.Class.HullMilli},{s.CurrentOrder?.Kind},{s.CurrentOrder?.Target ?? -1},{(s.Tally.ShieldDone + s.Tally.HullDone) / 1000},{(led[s.Side] is IPlansAloud p ? p.Story.Split('>').Last() : "")}");
            foreach (var s in b.Ships)
            {
                bool rests = !s.Gone && !s.EnginesOut && s.CurrentOrder is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } && s.Motion.Speed * 100 < Flight.TopSpeed(s.Class, s.EngineHits) * RestPercent;
                still[s.Id] = rests ? still[s.Id] + 1 : 0;
                if (still[s.Id] > longest) (longest, who) = (still[s.Id], $"{s.Class.Name} {s.CurrentOrder?.Kind} until {b.Tick / 10} s");
            }
        }
        watch?.Tell($"{of},{seed}");
        int[] Both(Func<int, int> each) => new[] { each(0), each(1) };
        long Of(int side, bool lost) => b.Ships.Where(s => s.Side == side && lost == (s.Fate == ShipFate.Destroyed)).Sum(s => (long)s.Class.Cost);
        return new(b.Result!.Winner, b.Result.Reason, b.Tick, new[] { Of(0, true), Of(1, true) }, new[] { Of(0, false), Of(1, false) }, longest, who, think.Select(t => t / b.Tick).ToArray(), slowest,
            led.Select(l => l is IPlansAloud p ? p.Story : "").ToArray(), refused, b.Ships.Select(s => (s.Class.Name, (s.Tally.ShieldDone + s.Tally.HullDone) / 1000, (s.Tally.ShieldTaken + s.Tally.HullTaken) / 1000, s.Fate == ShipFate.Destroyed ? s.Tally.GoneAt / 10 : -1)).ToArray(),
            Both(q => b.Fighters.Count(f => f.Side == q && f.Fate == ShipFate.Destroyed)), Both(q => b.Fighters.Count(f => f.Side == q)), Both(q => b.Ships.Count(x => x.Side == q && x.Fate == ShipFate.Destroyed)), after,
            new[] { 0, 1 }.Select(q => string.Join("/", b.Ships.Where(x => x.Side == q && !x.Class.Small).Select(x => shot[x.Id] < 0 ? "-" : $"{shot[x.Id] / 10}"))).ToArray(),
            scene.Task is not { } task ? "" : task.Kind == SpaceTaskKind.Hold ? $"; stood there {held / 10} s" : $"; task: {string.Join(" ", task.Ships.Select(i => $"{b.Ships[i].Class.Name} {(b.Ships[i].Fate == ShipFate.Destroyed ? $"lost at {b.Ships[i].Tally.GoneAt / 10}" : $"alive, shield {b.Ships[i].Shield * 100 / Math.Max(1, b.Ships[i].Class.ShieldMilli)} hull {b.Ships[i].Hull * 100 / b.Ships[i].Class.HullMilli}")} engines {b.Ships[i].EngineHits}"))}",
            goes.Select(g => new Leaver(b.Ships[g.Key].Side, b.Ships[g.Key].Fate == ShipFate.Left, b.Ships[g.Key].Fate == ShipFate.Destroyed, g.Value.Held, g.Value.Stopped)).ToList(), shot.Where(x => x >= 0).DefaultIfEmpty(-1).Min());
    }
}
