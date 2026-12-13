using System.Diagnostics;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;

// `sim tactical positioning --only M`: the computer admiral's marks (Admiral's spec 10-computer-admiral-spec.md, "Marks"). Reads results, views and
// the admirals' own read-only records; the runtime is the runner's own clock (the speed mark times Think only).
internal static class TacticalMarks
{
    private sealed record Case(string Name, string[] Coll, string[] Hand, int Debris, Commander C, Commander H, Side? Owner, ComputerAdmiralParams? A = null, Side? CStyle = null);

    private sealed class Timed : ITacticalAdmiral
    {
        public readonly ComputerAdmiral Inner; public readonly Stopwatch Sw = new();
        public Timed(ComputerAdmiral a) { Inner = a; }
        public void Think(SideView view, IOrderSink orders) { Sw.Start(); Inner.Think(view, orders); Sw.Stop(); }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => Inner.Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => Inner.Deploy(view, orders);
    }

    private sealed class Out
    {
        public required TacticalResult R;
        public ComputerAdmiral? C, H;
        public bool Hiding;
        public double ThinkMs;
    }

    private static SideSetup SideOf(string[] ships, Commander c) =>
        new(new[] { new FleetSetup(ships.SelectMany(x =>
        {
            var p = x.Split(':');
            IReadOnlyList<string>? sq = null;
            if (p.Length > 2) { var k = p[2].Split('*'); sq = Enumerable.Repeat(k[0], k.Length > 1 ? int.Parse(k[1]) : 1).ToList(); }
            return Enumerable.Repeat(new ShipSetup(p[0], 1000, sq), int.Parse(p[1]));
        }).ToList(), 40) }, c);

    public static long TraceSeed = long.TryParse(Environment.GetEnvironmentVariable("MARKS_TRACE"), out var t) ? t : -1;

    private static Out One(Case k, ulong seed)
    {
        // TACTICAL_SET=Key=Value,... runs the marks under other rule values (the home-ground and pace levers)
        var p = TacticalPace.With(new TacticalParams(), Environment.GetEnvironmentVariable("TACTICAL_SET")); var data = TacticalData.Default;
        var setup = new TacticalSetup
        {
            Collective = SideOf(k.Coll, k.C), Hand = SideOf(k.Hand, k.H), Owner = k.Owner,
            FieldSeed = seed, BattleSeed = seed, DebrisPercent = k.Debris, KeepEvents = true,
        };
        Timed? tc = k.C == Commander.Computer ? new Timed(new ComputerAdmiral(data, p, Side.Collective, k.A, k.CStyle)) : null;
        Timed? th = k.H == Commander.Computer ? new Timed(new ComputerAdmiral(data, p, Side.Hand, k.A)) : null;
        var b = TacticalBattle.Create(setup, data, p, th, tc);
        b.Begin();
        bool hiding = false;
        while (b.Phase == Phase.Running)
        {
            b.Step();
            if (b.Tick % 50 == 0) hiding |= b.DrainEvents(null).OfType<HidingEnded>().Any();
            if (TraceSeed == (long)seed && b.Tick % 100 == 0)
            {
                var ov = b.ObserverView();
                Console.WriteLine($"   t={b.Tick / 10}s C[{tc?.Inner.Left}] H[{th?.Inner.Left} sprang {th?.Inner.SprangAt}] closed {string.Join("/", ov.ClosedRows)} " + string.Join(" ", ov.Own.Where(u => !u.IsSquadron).OrderBy(u => u.Side).ThenBy(u => u.Id)
                    .Select(u => $"{(u.Side == Side.Hand ? "H" : "C")}{u.Id}{u.ClassName[..2]}({u.Anchor.X},{u.Anchor.Y}){u.Order.ToString()[..2]}{u.OrderTarget}:{100 * u.Hull / u.HullMax}")));
            }
        }
        hiding |= b.DrainEvents(null).OfType<HidingEnded>().Any();
        double ms = (tc?.Sw.Elapsed.TotalMilliseconds ?? 0) + (th?.Sw.Elapsed.TotalMilliseconds ?? 0);
        return new Out { R = b.Result!, C = tc?.Inner, H = th?.Inner, Hiding = hiding, ThinkMs = ms };
    }

    private static int Lost(TacticalResult r, Side sd) => r.Units.Where(u => u.Side == sd && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated)
        .Sum(u => TacticalData.Default.Class(u.ClassName).Cost);

    private static double CostLost(List<TacticalResult> rs, Side sd) => rs.Average(r => r.Units.Where(u => u.Side == sd && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated)
        .Sum(u => (double)TacticalData.Default.Class(u.ClassName).Cost));

    private static double Median(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? -1 : l[l.Count / 2];
    }

    private static readonly List<Out> AllC = new();

    private static List<Out> Row(Case k, int n, string filter)
    {
        if (filter != "" && !k.Name.Contains(filter)) return new();
        var outs = Enumerable.Range(1, n).Select(s => One(k, (ulong)s)).ToList();
        var rs = outs.Select(o => o.R).ToList();
        int cw = rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Victorious), hw = rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Victorious);
        int cl = outs.Count(o => o.C?.Left > LeaveCase.None), hl = outs.Count(o => o.H?.Left > LeaveCase.None);
        int cap = rs.Count(r => r.EndedByCap), hid = outs.Count(o => o.Hiding);
        double med = Median(rs.Select(r => (double)r.Summary.Seconds));
        double first = Median(rs.Where(r => r.FirstShotTick >= 0).Select(r => r.FirstShotTick / 10.0));
        double ms = outs.Sum(o => o.ThinkMs) / Math.Max(1, rs.Sum(r => r.Ticks / 10.0));
        Console.WriteLine($"| {k.Name,-58} | {rs.Count,3} | {cw,5} | {hw,5} | {cl,6} | {hl,6} | {cap,3} | {hid,6} | {med,8:F0} | {first,10:F0} | {rs.Average(r => r.Summary.CollectiveLosses),6:F1} | {rs.Average(r => r.Summary.HandLosses),6:F1} | {ms,9:F3} | {CostLost(rs, Side.Collective),6:F0}/{CostLost(rs, Side.Hand),-6:F0} | {rs.Count(r => Lost(r, Side.Collective) < Lost(r, Side.Hand)),11} |");
        if (cap > 0) Console.WriteLine("      capped seeds: " + string.Join(", ", outs.Select((o, i) => (o, i)).Where(x => x.o.R.EndedByCap).Select(x => x.i + 1)));
        AllC.AddRange(outs);
        return outs;
    }

    public static int Run(int n, string filter)
    {
        var sw = Stopwatch.StartNew();
        var dec8 = new[] { "Decree:8" };
        var mainC = new[] { "Ark:2", "Rake:2", "Grudge:2", "Wasp:2" }; var mainH = new[] { "Mandate:2", "Decree:3", "Writ:4" };
        var bigC = new[] { "Ark:4", "Rake:6", "Grudge:6", "Wasp:4" }; var bigH = new[] { "Mandate:4", "Decree:8", "Writ:8" };
        Console.WriteLine($"M. Computer admiral marks, {n} seeds a row (battle seed = field seed = row seed). C/H left = the computer admiral ordered its fleet out. ms/s = its Think time per battle second (both admirals summed).");
        Console.WriteLine($"| {"case",-58} | {"n",3} | {"C win",5} | {"H win",5} | {"C left",6} | {"H left",6} | {"cap",3} | {"hiding",6} | {"median s",8} | {"first shot",10} | {"C lost",6} | {"H lost",6} | {"ms/s",9} | {"cost lost C/H",13} | {"C trade won",11} |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        var S = Commander.Scripted; var M = Commander.Computer;
        Row(new Case("1a Collective computer attacks v scripted, Decree 8, open", dec8, dec8, 0, M, S, Side.Hand), n, filter);
        Row(new Case("1b Hand computer attacks v scripted, Decree 8, open", dec8, dec8, 0, S, M, Side.Collective), n, filter);
        Row(new Case("1c Collective computer attacks v scripted, main, open", mainC, mainH, 0, M, S, Side.Hand), n, filter);
        Row(new Case("1d Hand computer attacks v scripted, main mirror, open", mainH, mainH, 0, S, M, Side.Collective), n, filter);
        Row(new Case("2 Decree 8 mirror, Hand home 8%, both computer", dec8, dec8, 8, M, M, Side.Hand), n, filter);
        Row(new Case("2b Decree 8 mirror, open neutral, both computer", dec8, dec8, 0, M, M, null), n, filter);
        Row(new Case("3 main matchup, Hand home 8%, both computer", mainC, mainH, 8, M, M, Side.Hand), n, filter);
        Row(new Case("3b main matchup, open neutral, both computer", mainC, mainH, 0, M, M, null), n, filter);
        // the same admiral on both sides (the Collective fleet fights in the Hand's style): the field alone, for the grid checks
        Row(new Case("2c Decree 8 mirror, open neutral, Hand style both", dec8, dec8, 0, M, M, null, null, Side.Hand), n, filter);
        Row(new Case("2d Decree 8 mirror, open neutral, scripted both", dec8, dec8, 0, S, S, null), n, filter);
        Row(new Case("2e Decree 8 mirror, Hand home 8%, Hand style both", dec8, dec8, 8, M, M, Side.Hand, null, Side.Hand), n, filter);
        Row(new Case("3c main matchup, open neutral, Hand style both", mainC, mainH, 0, M, M, null, null, Side.Hand), n, filter);
        // interdiction measured (Admiral, Step 6 (a)): the main matchup with one interdictor on one side
        var mainHS = mainH.Append("Subpoena:1").ToArray(); var mainCS = mainC.Append("Snare:1").ToArray();
        Row(new Case("3s main + Subpoena (Hand), open neutral, both computer", mainC, mainHS, 0, M, M, null), n, filter);
        Row(new Case("3t main + Subpoena (Hand), Hand home 8%, both computer", mainC, mainHS, 8, M, M, Side.Hand), n, filter);
        Row(new Case("3u main + Snare (Collective), open neutral, both computer", mainCS, mainH, 0, M, M, null), n, filter);
        Row(new Case("3v main + Snare (Collective), Hand home 8%, both computer", mainCS, mainH, 8, M, M, Side.Hand), n, filter);
        var any = new ComputerAdmiralParams { CollectiveHitDropPoints = 0 };
        Row(new Case("X2 = 1c, Collective leaves after any hit (draft 1)", mainC, mainH, 0, M, S, Side.Hand, any), n, filter);
        Row(new Case("X4 = 3b, Collective leaves after any hit (draft 1)", mainC, mainH, 0, M, M, null, any), n, filter);
        var speed = Row(new Case("6 speed: 20 v 20, Hand home 8%, both computer", bigC, bigH, 8, M, M, Side.Hand), Math.Min(n, 10), filter);

        // leave cases over every battle above with a Collective computer admiral
        var cl = AllC.Where(o => o.C?.Left > LeaveCase.None).ToList();
        if (cl.Count > 0)
        {
            int a = cl.Count(o => o.C!.Left == LeaveCase.CollectiveAfterHit), b = cl.Count(o => o.C!.Left == LeaveCase.CollectiveOutmatched), c = cl.Count(o => o.C!.Left == LeaveCase.CollectiveLate);
            double tail = Median(cl.Select(o => (o.R.Ticks - o.C!.LeaveTick) / 10.0));
            Console.WriteLine($"Collective leaves: {cl.Count} (a after a hit {a}, b outmatched {b}, c late {c}); (a)+(c) = {100.0 * (a + c) / cl.Count:F0}%; median leave order to battle end {tail:F0} s");
        }
        var hl = AllC.Where(o => o.H?.Left > LeaveCase.None).ToList();
        if (hl.Count > 0)
            Console.WriteLine($"Hand leaves: {hl.Count} (all under ratio {new ComputerAdmiralParams().HandLeaveRatio}); highest ratio at a leave {hl.Max(o => o.H!.LeaveRatio)}");
        var holds = AllC.Where(o => o.H != null && o.H.HoldShift != default).Select(o => o.H!.HoldShift).Distinct().Count();
        var routes = AllC.Where(o => o.C != null).GroupBy(o => o.C!.Route).Select(g => $"{g.Key}:{g.Count()}");
        Console.WriteLine($"variety: Collective routes {string.Join(" ", routes)}; Hand hold positions {holds} different shifts");
        Console.WriteLine($"runtime {sw.Elapsed.TotalSeconds:F0} s");
        return 0;
    }
}
