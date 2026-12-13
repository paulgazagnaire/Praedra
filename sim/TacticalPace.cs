using System.Reflection;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;

// `sim tactical pace`: the pace and fairness report (specs/space-combat/tactical/14-pace-edict-report.md). Both sides computer admirals.
// Per matchup: wins, time to first sight / first shot / decided (a side under half its starting capital strength) / end, shot distances
// against reach, line separation after the first shot, unseen fire, refused admiral orders. Reads results, the observer view and events only.
// Options: --battles N, --only <text>, --set Key=Value[,Key=Value] (TacticalParams), --aset (ComputerAdmiralParams), --d <diameter>,
// --field1 (field seed 1 as test mode opens; battle seed still varies), --hand "..." --coll "..." --owner hand|collective|neutral --debris N (a custom row).
// Env (Admiral, the cliff and skill check 2026-12-13): PACE_ENDS=1 how battles end and the cost trade; PACE_SNOW=1 one SNOW line per battle
// (winner, strength at start and first shot + 30/60/120 s, early salvoes); PACE_FOCUS=Hand:Rake sends each ship that can hurt a seen Rake at the weakest one.
internal static class TacticalPace
{
    public sealed record Case(string Name, string Coll, string Hand, int Debris, Side? Owner, Side? CStyle = null);

    // the test mode's preset fleets (godot BattleTestSetup.Presets) and the report's matchups
    public static readonly Case[] Cases =
    {
        new("main open neutral", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 0, null),
        new("main Hand home 8%", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 8, Side.Hand),
        new("Normal 10 v 7 (preset), Collective home 8%", "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2",
            "Mandate:2,Decree:2,Warrant:2,Writ:2,Injunction,Statute,Sickle:4,Gleaner:3,Thresher:1", 8, Side.Collective),
        new("Edict film, Hand home 8%", "Barricade,Homeward,Rake:3,Shiv:2,Wasp,Dodger", "Edict,Mandate:2,Decree:2,Warrant:2,Writ:2", 8, Side.Hand),
        new("Decree 8 mirror, Hand home 8%, Hand style both", "Decree:8", "Decree:8", 8, Side.Hand, Side.Hand),
        new("Decree 8 mirror, open neutral, Hand style both", "Decree:8", "Decree:8", 0, null, Side.Hand),
        // the Admiral's 1.35x-cost rows (2026-12-13: the Hand fights with more until Paul answers): the fair preset and the main matchup at 1.35x
        new("fair preset (H 1.36x), open neutral", "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2",
            "Mandate:3,Decree:3,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", 8, null),
        new("fair preset (H 1.36x), Collective home 8%", "Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2",
            "Mandate:3,Decree:3,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", 8, Side.Collective),
        new("main at H 1.34x, open neutral", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:4,Writ:4", 0, null),
        new("main at H 1.34x, Hand home 8%", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:4,Writ:4", 8, Side.Hand),
        // interdiction (Admiral, Step 6 (a)): the main matchup with one interdictor on one side
        new("main + Subpoena (Hand), open neutral", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4,Subpoena", 0, null),
        new("main + Subpoena (Hand), Hand home 8%", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4,Subpoena", 8, Side.Hand),
        new("main + Snare (Collective), open neutral", "Ark:2,Rake:2,Grudge:2,Wasp:2,Snare", "Mandate:2,Decree:3,Writ:4", 0, null),
        new("main + Snare (Collective), Hand home 8%", "Ark:2,Rake:2,Grudge:2,Wasp:2,Snare", "Mandate:2,Decree:3,Writ:4", 8, Side.Hand),
        // the marks' 3c at 1.34x (Admiral, Step 6: does the 1.35x ruling still give an even fight on the smaller field?)
        new("main open neutral, Hand style both", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 0, null, Side.Hand),
        new("main at H 1.34x, open neutral, Hand style both", "Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:4,Writ:4", 0, null, Side.Hand),
    };

    /// <summary>The setup screen's loadout: carriers in fleet order filled up to their room with the squadrons in list order; the rest start launched.</summary>
    public static SideSetup SideOf(string text, Commander cmd)
    {
        var d = TacticalData.Default;
        var list = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p =>
        {
            int c = p.LastIndexOf(':');
            return c < 0 ? (Cls: p, N: 1) : (Cls: p[..c], N: int.Parse(p[(c + 1)..]));
        }).ToList();
        var ships = new List<(string Cls, List<string> Sq, int Room)>();
        foreach (var (cls, n) in list)
            if (!d.Class(cls).IsSquadron)
                for (int i = 0; i < n; i++) ships.Add((cls, new List<string>(), d.Class(cls).FighterSquadrons));
        var launched = new List<string>();
        int b = 0;
        foreach (var (cls, n) in list)
            if (d.Class(cls).IsSquadron)
                for (int i = 0; i < n; i++)
                {
                    while (b < ships.Count && ships[b].Sq.Count >= ships[b].Room) b++;
                    if (b < ships.Count) ships[b].Sq.Add(cls); else launched.Add(cls);
                }
        var setups = ships.Select(s => new ShipSetup(s.Cls, 1000, s.Sq.Count > 0 ? s.Sq : null)).Concat(launched.Select(q => new ShipSetup(q))).ToList();
        return new SideSetup(new[] { new FleetSetup(setups, 40) }, cmd);
    }

    public static int Cost(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Sum(p =>
    {
        int c = p.LastIndexOf(':');
        return c < 0 ? TacticalData.Default.Class(p).Cost : TacticalData.Default.Class(p[..c]).Cost * int.Parse(p[(c + 1)..]);
    });

    /// <summary>Records every order of a computer admiral by its sequence number, so a refusal can be traced to the order.</summary>
    private sealed class Rec : ITacticalAdmiral
    {
        public readonly ComputerAdmiral Inner; public TacticalBattle? B; public readonly Side S;
        public readonly Dictionary<long, TacticalOrder> Seq = new();
        public int BreakTick = -1; // the tick its admiral broke off (ordered the fleet out)
        public Rec(ComputerAdmiral a, Side s) { Inner = a; S = s; }
        private sealed class Sink : IOrderSink
        {
            private readonly Rec _r; public Sink(Rec r) { _r = r; }
            public void Submit(TacticalOrder o)
            {
                if (o is BreakOffOrder && _r.BreakTick < 0) _r.BreakTick = _r.B!.Tick;
                if (o is AttackOrder ao && _r.Focus(ao) is { } split) { foreach (var x in split) _r.Seq[_r.B!.Submit(_r.S, x)] = x; return; }
                _r.Seq[_r.B!.Submit(_r.S, o)] = o;
            }
        }
        private SideView? _view;
        private static readonly string? FocusClass = Environment.GetEnvironmentVariable("PACE_FOCUS"); // e.g. "Hand:Rake" (skill check, Admiral 2026-12-13)
        private static TacticalMath? _math;
        /// <summary>Skill check (i): a player's "focus the Rakes first". Each ship in an attack order that can hurt a seen ship of that class (its shield
        /// as seen) is sent at the weakest such ship instead (hull + shield, then lowest id); others keep their target. Null: unchanged.</summary>
        public List<TacticalOrder>? Focus(AttackOrder o)
        {
            if (FocusClass is not { } f || _view is not { } v || !f.StartsWith(S + ":") || Inner.Left > LeaveCase.None) return null;
            string cls = f[(f.IndexOf(':') + 1)..];
            var d = TacticalData.Default; _math ??= new TacticalMath(d, new TacticalParams());
            var pool = v.Enemies.Where(e => e.ClassName == cls).OrderBy(e => e.Hull + e.Shield).ThenBy(e => e.Id).ToList();
            if (pool.Count == 0) return null;
            var outl = new List<TacticalOrder>();
            foreach (int id in o.Units)
            {
                var u = v.Own.FirstOrDefault(x => x.Id == id);
                var t = u == null ? null : pool.FirstOrDefault(e => _math.PerBattery(d.Class(u.ClassName), d.Class(e.ClassName), e.Shield > 0).Any(x => x > 0));
                int target = t?.Id ?? o.Target;
                if (u != null && u.Order == OrderKind.Attack && u.OrderTarget == target) continue;
                outl.Add(o with { Units = new[] { id }, Target = target });
            }
            return outl;
        }
        public void Think(SideView view, IOrderSink orders) { _view = view; Inner.Think(view, new Sink(this)); }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => Inner.Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => Inner.Deploy(view, new Sink(this));
    }

    public sealed class Out
    {
        public required TacticalResult R;
        public int Decided = -1;            // tick a side first fell under half its starting capital strength
        public Side? DecidedLoser;
        public readonly List<(Side S, int Dist, int Reach, string Cls)> Shots = new(); // capital salvoes: nearest footprint distance and the battery's reach
        public readonly long[] SnapH = { -1, -1, -1, -1 }, SnapC = { -1, -1, -1, -1 }; // capital strength (cost x hull share) at start, first shot + 30 / 60 / 120 s
        public int WritEarly, SalvoH60, SalvoC60;  // salvoes in the first 60 s after the first shot: Writs', the Hand's, the Collective's
        public readonly int[] Sep = { -1, -1, -1 }; // median nearest-enemy distance of capital ships at first shot + 10 / 30 / 60 s
        public readonly int[] Salvoes = new int[2], Unseen = new int[2]; // salvoes against side s, and those whose shooter s could not see
        public readonly List<(Side S, string Why, string Order)> Refused = new();
        public bool HandLeft, CollLeft;
        // catchability (Admiral, Step 6): per side that broke off, the cost of its units on the field (or docked aboard) at the break, the share
        // of that which jumped out, what it lost after the break, and what the other side lost after it
        public readonly int[] Break = { -1, -1 };
        public readonly double[] AtBreak = new double[2], Escaped = new double[2], LostAfter = new double[2], OtherLostAfter = new double[2];
        public readonly HashSet<int>[] AliveAtBreak = { new(), new() }; // both sides' units alive at side s's break (membership only)
        public readonly HashSet<int>[] OtherAtBreak = { new(), new() };
        public readonly HashSet<int> Cover = new(); // ships that covered their fleet's withdrawal (membership only)
        public readonly int[] FiredAfter = new int[2], FiredBefore = new int[2]; // salvoes side s fired after its own break-off / before it
    }

    public static T With<T>(T o, string? set) where T : class
    {
        if (string.IsNullOrEmpty(set)) return o;
        foreach (var kv in set.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = kv.Split('=');
            var pr = typeof(T).GetProperty(p[0], BindingFlags.Public | BindingFlags.Instance) ?? throw new ArgumentException($"no {typeof(T).Name}.{p[0]}");
            object v = pr.PropertyType == typeof(bool) ? (p[1] is "on" or "true" or "1") : Convert.ChangeType(p[1], pr.PropertyType);
            pr.SetValue(o, v);
        }
        return o;
    }

    private static long Strength(SideView ov, Side s) =>
        ov.Own.Where(u => u.Side == s && !u.IsSquadron).Sum(u => (long)TacticalData.Default.Class(u.ClassName).Cost * u.Hull / Math.Max(1, u.HullMax));

    private static int Dist(UnitView a, UnitView b)
    {
        int m = int.MaxValue;
        foreach (var x in a.Tiles) foreach (var y in b.Tiles) m = Math.Min(m, Field.Steps(x, y));
        return m;
    }

    private static int Separation(SideView ov)
    {
        var caps = ov.Own.Where(u => !u.IsSquadron).ToList();
        var ds = caps.Select(u => caps.Where(e => e.Side != u.Side).Select(e => Dist(u, e)).DefaultIfEmpty(-1).Min()).Where(x => x >= 0).OrderBy(x => x).ToList();
        return ds.Count == 0 ? -1 : ds[ds.Count / 2];
    }

    /// <summary>PACE_TGT=1: salvoes and hits by shooter class and target class, over the run (diagnostic).</summary>
    public static readonly SortedDictionary<string, (int S, int H)> Tgt = new(StringComparer.Ordinal);

    public static Out One(Case k, ulong seed, TacticalParams p, ComputerAdmiralParams? a, int diameter, bool field1)
    {
        var data = TacticalData.Default;
        var setup = new TacticalSetup
        {
            Collective = SideOf(k.Coll, Commander.Computer), Hand = SideOf(k.Hand, Commander.Computer), Owner = k.Owner,
            FieldSeed = field1 ? 1 : seed, BattleSeed = seed, DebrisPercent = k.Debris, KeepEvents = true, Diameter = diameter,
        };
        var rc = new Rec(new ComputerAdmiral(data, p, Side.Collective, a, k.CStyle), Side.Collective);
        var rh = new Rec(new ComputerAdmiral(data, p, Side.Hand, a), Side.Hand);
        var b = TacticalBattle.Create(setup, data, p, rh, rc);
        rc.B = b; rh.B = b;
        b.Begin();
        var o = new Out { R = null! };
        long[] start = { -1, -1 };
        int first = -1;
        while (b.Phase == Phase.Running)
        {
            b.Step();
            if (Environment.GetEnvironmentVariable("PACE_RATIO") == seed.ToString() && b.Tick % 10 == 1 && b.Tick > 100 && rc.Inner.LeaveTick < 0)
            {
                var ovr = b.ObserverView();
                Console.WriteLine($"      t{b.Tick} C ratio {rc.Inner.Ratio} contact {rc.Inner.ContactRatio} H ratio {rh.Inner.Ratio} | " + string.Join(" ", ovr.Own.Where(u => !u.IsSquadron).Select(u => $"{u.Side.ToString()[0]}{u.Id}{u.ClassName[..2]}:{u.Hull * 100 / Math.Max(1, u.HullMax)}/{u.Shield * 100 / Math.Max(1, u.ShieldMax)}@{u.Anchor.X},{u.Anchor.Y}f{u.Facing}{u.Order.ToString()[..2]}{u.OrderTarget}")));
            }
            var ev = b.DrainEvents(null);
            SideView? ov = null;
            foreach (var e in ev.OfType<CoveringWithdrawal>()) o.Cover.Add(e.Unit);
            foreach (var e in ev.OfType<Salvo>())
            {
                if (e.Shooter < 0) continue;
                ov ??= b.ObserverView();
                var sh = ov.Own.FirstOrDefault(u => u.Id == e.Shooter); var tg = ov.Own.FirstOrDefault(u => u.Id == e.Target);
                if (first < 0) first = e.Tick;
                if (tg != null) o.Salvoes[(int)tg.Side]++;
                if (sh != null && e.Tick <= first + 600) { if (sh.ClassName == "Writ") o.WritEarly++; if (sh.Side == Side.Hand) o.SalvoH60++; else o.SalvoC60++; }
                if (sh != null && tg != null && Environment.GetEnvironmentVariable("PACE_TGT") == "1")
                {
                    var key = $"{sh.ClassName}>{tg.ClassName}";
                    Tgt.TryGetValue(key, out var v); Tgt[key] = (v.S + 1, v.H + e.Hits);
                }
                if (sh != null && o.Break[(int)sh.Side] >= 0) o.FiredAfter[(int)sh.Side]++;
                else if (sh != null) o.FiredBefore[(int)sh.Side]++;
                if (sh == null || tg == null || sh.IsSquadron) continue;
                var c = data.Class(sh.ClassName);
                var bt = c.Batteries.FirstOrDefault(x => x.Arc == e.Arc && x.Weapon == e.Weapon);
                o.Shots.Add((sh.Side, Dist(sh, tg), bt?.Reach ?? c.TorpedoReach, sh.ClassName));
            }
            foreach (var sd in new[] { Side.Hand, Side.Collective })
            {
                var rec = sd == Side.Hand ? rh : rc;
                foreach (var e in b.DrainEvents(sd))
                {
                    if (e is Salvo sv && sv.Shooter < 0) o.Unseen[(int)sd]++; // only the target's side gets the shooter as -1
                    if (e is Praedra.Core.TacticalBattle.OrderRejected orj && rec.Seq.TryGetValue(orj.Seq, out var ord))
                    {
                        o.Refused.Add((sd, orj.Reason, ord.GetType().Name.Replace("Order", "") + $"[{string.Join(",", ord.Units)}]"));
                        if (Environment.GetEnvironmentVariable("PACE_REFUSED") == "1")
                        {
                            var ov2 = b.ObserverView();
                            Console.WriteLine($"      seed {seed} t={orj.Tick} {sd} {orj.Reason} {ord} units " + string.Join(" ", ord.Units.Select(id => ov2.Own.FirstOrDefault(u => u.Id == id) is { } u ? $"{u.ClassName}@({u.Anchor.X},{u.Anchor.Y})" : $"{id}?")));
                        }
                    }
                }
            }
            foreach (var rr in new[] { rh, rc })
            {
                int si = (int)rr.S;
                if (rr.BreakTick < 0 || o.Break[si] >= 0) continue;
                o.Break[si] = rr.BreakTick;
                var ovb = b.ObserverView();
                foreach (var u in ovb.Own)
                {
                    if (u.Side == rr.S) o.AliveAtBreak[si].Add(u.Id); else o.OtherAtBreak[si].Add(u.Id);
                }
            }
            if (Environment.GetEnvironmentVariable("PACE_TRACE") is { } tr && tr == seed.ToString() && b.Tick % 50 == 0)
            {
                var ovt = b.ObserverView();
                var cs = ovt.Own.Where(u => !u.IsSquadron).ToList();
                if (cs.Count <= 3)
                    Console.WriteLine($"      t{b.Tick} " + string.Join(" ", cs.Select(u => $"{u.Side.ToString()[0]}{u.Id}@({u.Anchor.X},{u.Anchor.Y})f{u.Facing} {u.Order}>{u.OrderTarget} hull {u.Hull * 100 / Math.Max(1, u.HullMax)}% sh {u.Shield * 100 / Math.Max(1, u.ShieldMax)}% hits [{string.Join(",", u.Hits ?? new List<int>())}]")) + $" salvos C{o.Salvoes[1]} H{o.Salvoes[0]}");
            }
            if (b.Tick % 10 == 0 || (first >= 0 && (b.Tick == first + 100 || b.Tick == first + 300 || b.Tick == first + 600)))
            {
                ov ??= b.ObserverView();
                if (start[0] < 0) { start[0] = Strength(ov, Side.Hand); start[1] = Strength(ov, Side.Collective); o.SnapH[0] = start[0]; o.SnapC[0] = start[1]; }
                for (int i = 0; i < 3; i++)
                    if (first >= 0 && o.SnapH[i + 1] < 0 && b.Tick >= first + new[] { 300, 600, 1200 }[i]) { o.SnapH[i + 1] = Strength(ov, Side.Hand); o.SnapC[i + 1] = Strength(ov, Side.Collective); }
                if (o.Decided < 0)
                    foreach (var sd in new[] { Side.Hand, Side.Collective })
                        if (Strength(ov, sd) * 2 < start[(int)sd]) { o.Decided = b.Tick; o.DecidedLoser = sd; break; }
                for (int i = 0; i < 3; i++)
                    if (first >= 0 && o.Sep[i] < 0 && b.Tick == first + new[] { 100, 300, 600 }[i]) o.Sep[i] = Separation(ov);
            }
        }
        o.R = b.Result!;
        if (Environment.GetEnvironmentVariable("PACE_SNOW") == "1")
            Console.WriteLine($"SNOW,{seed},{(o.R.Summary.HandOutcome == BattleOutcome.Victorious ? "H" : o.R.Summary.CollectiveOutcome == BattleOutcome.Victorious ? "C" : "-")},{string.Join(",", o.SnapH)},{string.Join(",", o.SnapC)},{o.WritEarly},{o.SalvoH60},{o.SalvoC60},{CostLost(o.R, Side.Hand)},{CostLost(o.R, Side.Collective)}");
        if (o.R.EndedByCap && Environment.GetEnvironmentVariable("PACE_CAPS") == "1")
        {
            var ovc = b.ObserverView();
            Console.WriteLine($"      cap seed {seed}: " + string.Join(" ", ovc.Own.Select(u => $"{u.Side.ToString()[0]}{u.Id}:{u.ClassName}@({u.Anchor.X},{u.Anchor.Y})f{u.Facing} {u.Order} hull {u.Hull * 100 / Math.Max(1, u.HullMax)}%")));
        }
        o.HandLeft = rh.Inner.Left > LeaveCase.None; o.CollLeft = rc.Inner.Left > LeaveCase.None;
        if (Environment.GetEnvironmentVariable("PACE_LEAVES") == "1")
            Console.WriteLine($"      leaves seed {seed}: C {rc.Inner.Left} contact {rc.Inner.ContactRatio} at {rc.Inner.LeaveRatio} t{rc.Inner.LeaveTick}; H {rh.Inner.Left} contact {rh.Inner.ContactRatio} at {rh.Inner.LeaveRatio} t{rh.Inner.LeaveTick}; first shot {o.R.FirstShotTick} end {o.R.Ticks}");
        for (int si = 0; si < 2; si++)
        {
            if (o.Break[si] < 0) continue;
            foreach (var u in o.R.Units)
            {
                double cost = TacticalData.Default.Class(u.ClassName).Cost;
                bool lost = u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated;
                if (o.AliveAtBreak[si].Contains(u.Id))
                {
                    o.AtBreak[si] += cost;
                    if (u.End == UnitEnd.Retreated) o.Escaped[si] += cost;
                    if (lost) o.LostAfter[si] += cost;
                }
                else if (o.OtherAtBreak[si].Contains(u.Id) && lost) o.OtherLostAfter[si] += cost;
            }
        }
        return o;
    }

    private static double Med(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? double.NaN : l[l.Count / 2];
    }

    public static double CostLost(TacticalResult r, Side sd) => r.Units.Where(u => u.Side == sd && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated)
        .Sum(u => (double)TacticalData.Default.Class(u.ClassName).Cost);

    public static void Header()
    {
        Console.WriteLine("| case | n | C win | H win | C left | H left | cap | sight s | 1st shot s | decided s (after shot) | end s | fight s | cost lost C/H | refused |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
    }

    public static List<Out> Row(Case k, int n, TacticalParams p, ComputerAdmiralParams? a, int d, bool field1, bool detail)
    {
        var outs = Enumerable.Range(1, n).Select(s => One(k, (ulong)s, p, a, d, field1)).ToList();
        var rs = outs.Select(o => o.R).ToList();
        int cw = rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Victorious), hw = rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Victorious);
        double sight = Med(rs.Where(r => r.FirstSightTick >= 0).Select(r => r.FirstSightTick / 10.0));
        double shot = Med(rs.Where(r => r.FirstShotTick >= 0).Select(r => r.FirstShotTick / 10.0));
        double dec = Med(outs.Where(o => o.Decided >= 0 && o.R.FirstShotTick >= 0).Select(o => (o.Decided - o.R.FirstShotTick) / 10.0));
        int ndec = outs.Count(o => o.Decided >= 0);
        double end = Med(rs.Select(r => (double)r.Summary.Seconds));
        double fight = Med(rs.Where(r => r.FirstShotTick >= 0).Select(r => r.Ticks / 10.0 - r.FirstShotTick / 10.0));
        int refused = outs.Sum(o => o.Refused.Count);
        Console.WriteLine($"| {k.Name} | {n} | {cw} | {hw} | {outs.Count(o => o.CollLeft)} | {outs.Count(o => o.HandLeft)} | {rs.Count(r => r.EndedByCap)} | {sight:F0} | {shot:F0} | {dec:F0} ({ndec}) | {end:F0} | {fight:F0} | {rs.Average(r => CostLost(r, Side.Collective)):F0}/{rs.Average(r => CostLost(r, Side.Hand)):F0} | {refused} |");
        if (Environment.GetEnvironmentVariable("PACE_ENDS") == "1")
        {
            // how battles end (Admiral, the cliff): nobody broke off (fought to destruction, hulks or the cap), one side broke off, both did; wins C/H in each
            string W(IEnumerable<Out> g) { var l = g.ToList(); return $"{l.Count} (C {l.Count(o => o.R.Summary.CollectiveOutcome == BattleOutcome.Victorious)} / H {l.Count(o => o.R.Summary.HandOutcome == BattleOutcome.Victorious)}; lost C/H {(l.Count == 0 ? 0 : l.Average(o => CostLost(o.R, Side.Collective))):F0}/{(l.Count == 0 ? 0 : l.Average(o => CostLost(o.R, Side.Hand))):F0})"; }
            Console.WriteLine($"    ends: nobody left {W(outs.Where(o => !o.CollLeft && !o.HandLeft))}; only C left {W(outs.Where(o => o.CollLeft && !o.HandLeft))}; only H left {W(outs.Where(o => !o.CollLeft && o.HandLeft))}; both {W(outs.Where(o => o.CollLeft && o.HandLeft))}");
            var tr = outs.Select(o => CostLost(o.R, Side.Collective) - CostLost(o.R, Side.Hand)).OrderBy(x => x).ToList();
            Console.WriteLine($"    trade (C lost - H lost): mean {tr.Average():F0}, quartiles {tr[tr.Count / 4]:F0} / {tr[tr.Count / 2]:F0} / {tr[tr.Count * 3 / 4]:F0}; Hand ahead in cost in {tr.Count(x => x > 0)}");
        }
        if (Environment.GetEnvironmentVariable("PACE_MARKS") == "1")
        {
            // the Admiral's two pace marks (report 22): a raid = the Collective breaks off after contact (AfterHit, Late or Beaten): 1.5 to 3 min,
            // a ship destroyed or crippled first in 90%; fought out = nobody breaks off before half strength (no break-off, or Beaten only)
            static bool Raid(Out o) => o.R.BreakOff[(int)Side.Collective] is BreakOffReason.AfterHit or BreakOffReason.Late or BreakOffReason.Beaten && o.R.FirstShotTick >= 0;
            static bool Fought(Out o) => o.R.BreakOff.All(r => r is BreakOffReason.None or BreakOffReason.Beaten) && !Raid(o);
            string Len(List<Out> l) { if (l.Count == 0) return "-"; var t = l.Select(o => o.R.Ticks / 10).OrderBy(x => x).ToList(); return $"median {t[t.Count / 2]} s (quartiles {t[t.Count / 4]} / {t[t.Count * 3 / 4]})"; }
            var raids = outs.Where(Raid).ToList(); var fought = outs.Where(Fought).ToList();
            int hit = raids.Count(o => o.R.BreakOffHit[(int)Side.Collective] >= 0);
            int refusals = outs.Count(o => o.R.BreakOff.Any(r => r == BreakOffReason.Refused));
            Console.WriteLine($"    MARKS raids {raids.Count}: {Len(raids)}, with a ship destroyed or crippled {hit} ({(raids.Count == 0 ? 0 : hit * 100 / raids.Count)}%); fought out {fought.Count}: {Len(fought)}; refused {refusals}; other {outs.Count - raids.Count - fought.Count - refusals}");
        }
        if (!detail) return outs;
        foreach (var sd in new[] { Side.Hand, Side.Collective })
        {
            var sh = outs.SelectMany(o => o.Shots).Where(x => x.S == sd).ToList();
            if (sh.Count == 0) continue;
            string Pct(Func<(Side S, int Dist, int Reach, string Cls), bool> f) => $"{100.0 * sh.Count(f) / sh.Count:F0}%";
            Console.WriteLine("      by class: " + string.Join("; ", sh.GroupBy(x => x.Cls).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()} salvoes at median {Med(g.Select(x => (double)x.Dist)):F0} (best reach {TacticalData.Default.Class(g.Key).LongestReach})")));
            Console.WriteLine($"    {sd} capital salvoes {sh.Count}: distance median {Med(sh.Select(x => (double)x.Dist)):F0} tiles; share of reach <=25% {Pct(x => x.Dist * 4 <= x.Reach)}, 26-50% {Pct(x => x.Dist * 4 > x.Reach && x.Dist * 2 <= x.Reach)}, 51-75% {Pct(x => x.Dist * 2 > x.Reach && x.Dist * 4 <= x.Reach * 3)}, 76-100% {Pct(x => x.Dist * 4 > x.Reach * 3)}; point blank (<=1) {Pct(x => x.Dist <= 1)}");
        }
        string Sep(int i) => $"{Med(outs.Where(o => o.Sep[i] >= 0).Select(o => (double)o.Sep[i])):F0}";
        Console.WriteLine($"    line separation (median nearest-enemy distance of capital ships) at first shot +10 s {Sep(0)}, +30 s {Sep(1)}, +60 s {Sep(2)} tiles");
        int sv0 = outs.Sum(o => o.Salvoes[0]), sv1 = outs.Sum(o => o.Salvoes[1]);
        Console.WriteLine($"    unseen fire: against the Hand {outs.Sum(o => o.Unseen[0])} of {sv0} salvoes, against the Collective {outs.Sum(o => o.Unseen[1])} of {sv1}");
        if (refused > 0)
            Console.WriteLine("    refused: " + string.Join("; ", outs.SelectMany(o => o.Refused).GroupBy(x => $"{x.S} {x.Why} {x.Order.Split('[')[0]}").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} x{g.Count()}")));
        var losers = outs.Where(o => o.DecidedLoser != null).GroupBy(o => o.DecidedLoser).Select(g => $"{g.Key} {g.Count()}");
        Console.WriteLine($"    first side under half strength: {string.Join(", ", losers)}");
        Catch(outs);
        var cov = outs.SelectMany(o => o.Cover.Select(id => o.R.Units[id])).ToList();
        if (cov.Count > 0)
            Console.WriteLine($"    rearguard: {cov.Count} ships in {outs.Count(o => o.Cover.Count > 0)} battles, cost {cov.Sum(u => TacticalData.Default.Class(u.ClassName).Cost)}; ends " +
                string.Join(", ", cov.GroupBy(u => u.End).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + "; why (no hyperdrive / no engines / hull) " +
                $"{cov.Count(u => u.Hits.Count > 4 && u.Hits[4] >= Math.Max(1, TacticalData.Default.Class(u.ClassName).HyperdriveComponents))}/{cov.Count(u => u.Hits.Count > 3 && u.Hits[3] >= 4)}");
        return outs;
    }

    /// <summary>Catchability (Admiral, Step 6): for each side that broke off, how much of what it still had got away, what the winner destroyed
    /// after the break, and what the winner paid for it.</summary>
    public static void Catch(List<Out> outs)
    {
        foreach (var sd in new[] { Side.Hand, Side.Collective })
        {
            int si = (int)sd;
            var l = outs.Where(o => o.Break[si] >= 0 && o.AtBreak[si] > 0).ToList();
            if (l.Count == 0) { Console.WriteLine($"    catch: {sd} never broke off"); continue; }
            var share = l.Select(o => 100.0 * o.Escaped[si] / o.AtBreak[si]).ToList();
            var lostShare = l.Select(o => 100.0 * o.LostAfter[si] / o.AtBreak[si]).ToList();
            double secs = Med(l.Select(o => (o.R.Ticks - o.Break[si]) / 10.0));
            Console.WriteLine($"    catch: {sd} broke off in {l.Count}: escaped median {Med(share):F0}% (mean {share.Average():F0}%) of its cost at the break; " +
                $"escaped >= 70% in {share.Count(x => x >= 70)}, all of it in {share.Count(x => x >= 99.5)}, none in {share.Count(x => x < 0.5)}; " +
                $"winner destroyed after the break median {Med(lostShare):F0}% (mean {lostShare.Average():F0}%), cost {l.Average(o => o.LostAfter[si]):F0} of {l.Average(o => o.AtBreak[si]):F0}; " +
                $"the winner lost {l.Average(o => o.OtherLostAfter[si]):F0} after it; break to end median {secs:F0} s; " +
                $"its salvoes per second before the break (from first shot) {l.Sum(o => o.FiredBefore[si]) / Math.Max(1.0, l.Sum(o => (o.Break[si] - Math.Max(0, o.R.FirstShotTick)) / 10.0)):F2}, after {l.Sum(o => o.FiredAfter[si]) / Math.Max(1.0, l.Sum(o => (o.R.Ticks - o.Break[si]) / 10.0)):F2}");
        }
    }

    public static int Classes()
    {
        Console.WriteLine("| class | side | cost | size | hull | shield | regen | defl | sublight | maneuver | squadrons room | reach | sight |");
        foreach (var c in TacticalData.Default.Classes)
            Console.WriteLine($"| {c.Name} | {(c.Side == 0 ? "Hand" : "Coll")} | {c.Cost} | {c.Size} | {c.HullMilli / 1000} | {c.ShieldPoolMilli / 1000} | {c.RegenMilli / 1000.0:F1} | {c.DeflectionMilli / 1000} | {c.Sublight} | {c.Maneuver} | {c.FighterSquadrons} | {c.LongestReach} | {c.Sight} |");
        return 0;
    }

    private static string Times(string fleet, int k) => string.Join(",", fleet.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p =>
    {
        int c = p.LastIndexOf(':');
        return c < 0 ? $"{p}:{k}" : $"{p[..c]}:{int.Parse(p[(c + 1)..]) * k}";
    }));

    /// <summary>The smallest multiples of two fleets whose costs differ least (counts up to 8; within 5% the smaller fleets win).</summary>
    public static (int N, int M) EqualCost(string x, string y)
    {
        int cx = Cost(x), cy = Cost(y); (int, int) best = (1, 1); double bd = double.MaxValue;
        for (int n = 1; n <= 8; n++)
            for (int m = 1; m <= 8; m++)
            {
                double dd = Math.Abs(n * cx - m * cy) / (double)Math.Max(n * cx, m * cy);
                double score = dd <= 0.05 ? (n + m) / 100.0 : 1 + dd;
                if (score < bd) { bd = score; best = (n, m); }
            }
        return best;
    }

    /// <summary>`pace pairs`: Hand fleet X against Collective fleet Y at equal cost, open neutral field, the same (Hand-style) admiral on both sides,
    /// so the ships and the rules decide, not the Collective's hit-and-leave. One line each: "at equal cost X beats Y N of 100".</summary>
    public static int Pairs(string[] a)
    {
        int n = 100; string set = "", aset = ""; int debris = 0; bool equal = true;
        for (int i = 0; i < a.Length; i++)
            switch (a[i])
            {
                case "--battles": n = int.Parse(a[++i]); break;
                case "--set": set = a[++i]; break;
                case "--debris": debris = int.Parse(a[++i]); break;
                case "--one": equal = false; break;
                case "--aset": aset = a[++i]; break;
                default: throw new ArgumentException($"unknown option {a[i]}");
            }
        var p = With(new TacticalParams(), set);
        var ap = aset == "" ? null : With(new ComputerAdmiralParams(), aset);
        (string H, string C)[] pairs =
        {
            ("Edict", "Barricade"), ("Mandate", "Rake"), ("Decree", "Grudge"), ("Writ", "Shiv"), ("Decree", "Rake"), ("Mandate", "Shiv"),
            ("Mandate,Sickle:6", "Homeward,Fang:4"), ("Edict,Sickle:12", "Barricade,Fang:10"),
        };
        Console.WriteLine($"Pairs at equal cost: {n} seeds, open neutral {debris}% debris, Hand-style admiral both sides{(set != "" ? ", " + set : "")}{(aset != "" ? ", admiral " + aset : "")}.");
        Console.WriteLine("| Hand | Collective | cost H/C | Hand wins | Collective wins | neither | median end s | cost lost H/C |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|");
        var data = TacticalData.Default;
        foreach (var (h0, c0) in pairs)
        {
            var (k, m) = equal ? EqualCost(h0, c0) : (1, 1);
            string h = Times(h0, k), c = Times(c0, m);
            int hw = 0, cw = 0; var ends = new List<double>(); double lh = 0, lc = 0;
            for (int s = 1; s <= n; s++)
            {
                var setup = new TacticalSetup
                {
                    Collective = SideOf(c, Commander.Computer), Hand = SideOf(h, Commander.Computer), Owner = null,
                    FieldSeed = (ulong)s, BattleSeed = (ulong)s, DebrisPercent = debris,
                };
                var b = TacticalBattle.Create(setup, data, p, new ComputerAdmiral(data, p, Side.Hand, ap), new ComputerAdmiral(data, p, Side.Collective, ap, Side.Hand));
                b.Begin();
                while (b.Phase == Phase.Running) b.Step();
                var r = b.Result!;
                if (r.Summary.HandOutcome == BattleOutcome.Victorious) hw++;
                else if (r.Summary.CollectiveOutcome == BattleOutcome.Victorious) cw++;
                ends.Add(r.Summary.Seconds); lh += CostLost(r, Side.Hand); lc += CostLost(r, Side.Collective);
            }
            Console.WriteLine($"| {h} | {c} | {Cost(h)}/{Cost(c)} | {hw} | {cw} | {n - hw - cw} | {Med(ends):F0} | {lh / n:F0}/{lc / n:F0} |");
        }
        return 0;
    }

    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "classes") return Classes();
        if (a.Length > 0 && a[0] == "batteries")
        {
            foreach (var c in TacticalData.Default.Classes.Where(c => !c.IsSquadron))
                Console.WriteLine($"{c.Name}: " + string.Join("  ", c.Batteries.Select(b => $"{b.Arc} {b.Weapon} x{b.Guns} {b.ShotMilli / 1000.0:F0}dmg/{b.Reload}s r{b.Reach}")) + (c.Torpedoes > 0 ? $"  torp x{c.Torpedoes} r{c.TorpedoReach}" : ""));
            return 0;
        }
        if (a.Length > 0 && a[0] == "pairs") return Pairs(a.Skip(1).ToArray());
        int n = 50, d = 0; string only = "", set = "", aset = ""; bool field1 = false, detail = true;
        string? hand = null, coll = null; Side? owner = null; int debris = 0;
        for (int i = 0; i < a.Length; i++)
            switch (a[i])
            {
                case "--battles": n = int.Parse(a[++i]); break;
                case "--only": only = a[++i]; break;
                case "--set": set = a[++i]; break;
                case "--aset": aset = a[++i]; break;
                case "--d": d = int.Parse(a[++i]); break;
                case "--field1": field1 = true; break;
                case "--brief": detail = false; break;
                case "--hand": hand = a[++i]; break;
                case "--coll": coll = a[++i]; break;
                case "--debris": debris = int.Parse(a[++i]); break;
                case "--owner": owner = a[++i].ToLowerInvariant() switch { "hand" => Side.Hand, "collective" => Side.Collective, _ => null }; break;
                default: throw new ArgumentException($"unknown option {a[i]}");
            }
        var p = With(new TacticalParams(), set);
        var ap = aset == "" ? null : With(new ComputerAdmiralParams(), aset);
        Console.WriteLine($"Pace: {n} seeds a row, both sides computer admirals{(set != "" ? ", " + set : "")}{(aset != "" ? ", admiral " + aset : "")}{(d > 0 ? $", diameter {d}" : "")}{(field1 ? ", field seed 1" : "")}.");
        Header();
        var cases = hand != null && coll != null
            ? new[] { new Case($"custom C {coll} ({Cost(coll)}) v H {hand} ({Cost(hand)})", coll, hand, debris, owner) }
            : Cases.Where(c => only == "" || c.Name.Contains(only)).ToArray();
        foreach (var k in cases) Row(k, n, p, ap, d, field1, detail);
        if (Environment.GetEnvironmentVariable("PACE_TGT") == "1")
            foreach (var kv in Tgt) Console.WriteLine($"    salvoes {kv.Key}: {kv.Value.S} ({kv.Value.H} hits)");
        return 0;
    }
}
