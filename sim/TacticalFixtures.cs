using System.Diagnostics;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;

// `sim tactical positioning`: the Step 2b experiments the Admiral asked for after the first slice (specs/space-combat/tactical/05-review-step2-first-slice.md):
// ambush, choke point, pincer with equal fleets, two facing levers, the damage lever, the closing field against a hiding attacker, focus fire.
// Fixture scripts here are test scaffolding (they read the observer's knowledge to pick spots); they are not game rules and not the game's admiral.
internal static class TacticalFixtures
{
    public const string Usage = """
          dotnet run --project sim -- tactical positioning [--battles 50] [--only A|B|C|D|E|F|G|S|T|M] [--row "<text in the case name>"] [--trace]
        positioning runs the Step 2b table: (A) ambush behind debris v the same group in the open, (B) choke point, (C) pincer with equal fleets,
        (D) the facing levers TurnTicksPercent (large 200, huge 300) and AftHitDamagePercent 150, (E) TacticalDamagePercent 100/70/50,
        (F) the closing field against a passive attacker at its edge; every row also counts targets under fire per beat (G). --trace prints battle 1
        of each row every 10 s and its first 25 s of fire.
        """;

    private static readonly string[] MainC = { "Ark:2", "Rake:2", "Grudge:2", "Wasp:2" };
    private static readonly string[] MainH = { "Mandate:2", "Decree:3", "Writ:4" };

    private sealed record Run(string Name, string[] Coll, string[] Hand, int Debris, string Defender = "scripted", string Attacker = "scripted",
        TacticalParams? P = null, IReadOnlyList<ulong>? Seeds = null, bool Neutral = false);

    private sealed class Out
    {
        public required TacticalResult R;
        public int Spring = -1;
        public long TrapDealtDef, TrapDealtAtt; // first 10 s after the spring (or the first shot), thousandths of a point
        public int Open = -1;
        public long HitsAll, HitsAft;
        public bool HidingEnded;
        public long PoolC, PoolH;              // starting hull + shields, thousandths
        public int? PincerLag;                 // seconds from the front group's first salvo to the flank group's
        public double TargetsPerBeat; // mean distinct targets under fire per beat, attacker side
        public double TargetsPerBeatDef;
    }

    private static bool Trace;
    private static string RowFilter = "";

    public static int Run_(string[] a)
    {
        int n = 50; string only = "";
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "--battles") n = int.Parse(a[++i]);
            else if (a[i] == "--only") only = a[++i].ToUpperInvariant();
            else if (a[i] == "--trace") { Trace = true; }
            else if (a[i] == "--row") { RowFilter = a[++i]; }
        }
        var sw = Stopwatch.StartNew();
        var seeds = Enumerable.Range(1, n).Select(x => (ulong)x).ToList();
        var dec8 = new[] { "Decree:8" };
        var turn = new TacticalParams { TurnTicksPercentLarge = 200, TurnTicksPercentHuge = 300 };
        var aft = new TacticalParams { AftHitDamagePercent = 150 };
        var both = new TacticalParams { TurnTicksPercentLarge = 200, TurnTicksPercentHuge = 300, AftHitDamagePercent = 150 };
        if (only is "M") return TacticalMarks.Run(n, RowFilter);
        Console.WriteLine($"Main matchup: Collective attacks from 12 o'clock with {string.Join(", ", MainC)}; the Hand defends with {string.Join(", ", MainH)}. {n} seeds a row (battle seed = field seed = row seed).");

        if (only is "" or "A")
        {
            Section("A. Ambush: the defender grouped 2 to 4 tiles behind a debris piece on the attacker's way, passive, sprung together (v the same group and script where no debris is near)");
            foreach (int d in new[] { 8, 14 })
            {
                Row(new Run($"A {d}%: defender in formation (scripted)", MainC, MainH, d), seeds);
                Row(new Run($"A {d}%: ambush group in the open", MainC, MainH, d, "ambush-open"), seeds);
                Row(new Run($"A {d}%: ambush group behind debris", MainC, MainH, d, "ambush"), seeds);
            }
        }
        if (only is "" or "B")
        {
            Section("B. Choke point: field seeds where every path between the zones passes a gap of 1 to 3 tiles; the defender holds 5 tiles behind it or 5 tiles in front of it, defensive");
            var (chokeSeeds, pct) = FindChokes(n);
            Console.WriteLine($"   choke fields: debris {pct}%, {chokeSeeds.Count} seeds found: {string.Join(",", chokeSeeds.Take(12))}{(chokeSeeds.Count > 12 ? ",..." : "")}");
            Row(new Run($"B {pct}%: formation, any field (seeds 1..n)", MainC, MainH, pct), seeds);
            Row(new Run($"B {pct}%: defender in formation (scripted)", MainC, MainH, pct, Seeds: chokeSeeds), seeds);
            Row(new Run($"B {pct}%: defender holds in front of the gap", MainC, MainH, pct, "choke-front", Seeds: chokeSeeds), seeds);
            Row(new Run($"B {pct}%: defender holds behind the gap", MainC, MainH, pct, "choke-behind", Seeds: chokeSeeds), seeds);
        }
        if (only is "" or "C" or "D")
        {
            Section("C and D. Pincer (half stages 10 tiles north of the defender, half goes round the east side and stages 10 tiles east of it, then all attack at once), with the facing levers");
            foreach (var (name, p) in new (string, TacticalParams?)[] { ("today", null), ("turn 200/300", turn), ("aft 150", aft), ("both", both) })
            {
                Row(new Run($"main, head on, {name}", MainC, MainH, 8, P: p), seeds);
                Row(new Run($"main, pincer, {name}", MainC, MainH, 8, Attacker: "pincer", P: p), seeds);
                if (p == null) Row(new Run($"main, formed up 10 tiles off first, {name}", MainC, MainH, 8, Attacker: "formed"), seeds);
                Row(new Run($"8 v 8 Decree, head on, {name}", dec8, dec8, 8, P: p), seeds);
                Row(new Run($"8 v 8 Decree, pincer, {name}", dec8, dec8, 8, Attacker: "pincer", P: p), seeds);
                if (p == null) Row(new Run($"8 v 8 Decree, formed up 10 tiles off first, {name}", dec8, dec8, 8, Attacker: "formed"), seeds);
                if (p == null) Row(new Run($"8 v 8 Decree, defender also advances, {name}", dec8, dec8, 8, "charge"), seeds);
            }
            var eqC = new[] { "Ark:2", "Rake:2", "Grudge:2", "Wasp:2" }; var eqH = new[] { "Mandate:2", "Decree:2", "Writ:4" };
            Row(new Run("equal cost 412 v 416, head on, today", eqC, eqH, 8), seeds);
            foreach (int sb in new[] { 6, 8 })
            {
                var sp = new TacticalParams { SightBase = sb };
                Row(new Run($"8 v 8 Decree, head on, SightBase {sb}", dec8, dec8, 8, P: sp), seeds);
                Row(new Run($"equal cost 412 v 416, head on, SightBase {sb}", eqC, eqH, 8, P: sp), seeds);
            }
            Row(new Run("7 Decree attack 10, head on (record)", new[] { "Decree:7" }, new[] { "Decree:10" }, 8), seeds);
            Row(new Run("7 Decree attack 10, pincer (record)", new[] { "Decree:7" }, new[] { "Decree:10" }, 8, Attacker: "pincer"), seeds);
        }
        if (only is "" or "E")
        {
            Section("E. Damage lever (played battle only)");
            foreach (int pct in new[] { 100, 70, 50 })
            {
                Row(new Run($"main 8%, TacticalDamagePercent {pct}", MainC, MainH, 8, P: new TacticalParams { TacticalDamagePercent = pct }), seeds);
                Row(new Run($"main 14%, TacticalDamagePercent {pct}", MainC, MainH, 14, P: new TacticalParams { TacticalDamagePercent = pct }), seeds);
            }
        }
        if (only is "G")
        {
            // round 2c (Admiral's review of #578): side order, arriving turned, other firing sides at reduced damage
            Section("G. Round 2c: neutral mirror (no owner, both advance) and SecondarySidePercent 100 / 50 / 0");
            var many = Enumerable.Range(1, Math.Max(n, 200)).Select(x => (ulong)x).ToList();
            var idOrder = new TacticalParams { AlternateSideOrder = false, ArriveTurned = false };
            Row(new Run($"8 v 8 Decree, neutral, id order ({many.Count})", dec8, dec8, 8, "charge", P: idOrder, Neutral: true), many);
            Row(new Run($"8 v 8 Decree, neutral, alternate ({many.Count})", dec8, dec8, 8, "charge", P: new TacticalParams { ArriveTurned = false }, Neutral: true), many);
            Row(new Run($"8 v 8 Decree, neutral, alternate+turned ({many.Count})", dec8, dec8, 8, "charge", Neutral: true), many);
            Row(new Run($"3 v 3 Mandate, neutral, id order ({many.Count})", new[] { "Mandate:3" }, new[] { "Mandate:3" }, 8, "charge", P: idOrder, Neutral: true), many);
            Row(new Run($"3 v 3 Mandate, neutral, alternate+turned ({many.Count})", new[] { "Mandate:3" }, new[] { "Mandate:3" }, 8, "charge", Neutral: true), many);
            var plain = new TacticalParams { ArriveTurned = false };
            Row(new Run("8 v 8 Decree, head on, plain arrival (#578)", dec8, dec8, 8, P: plain), seeds);
            Row(new Run("8 v 8 Decree, head on, arrive turned", dec8, dec8, 8), seeds);
            Row(new Run("8 v 8 Decree, defender advances, plain arrival", dec8, dec8, 8, "charge", P: plain), seeds);
            Row(new Run("8 v 8 Decree, defender advances, arrive turned", dec8, dec8, 8, "charge"), seeds);
            Row(new Run("main, head on, plain arrival (#578)", MainC, MainH, 8, P: plain), seeds);
            Row(new Run("main 14%, head on, plain arrival (#578)", MainC, MainH, 14, P: plain), seeds);
            Row(new Run("main 14%, head on, arrive turned", MainC, MainH, 14), seeds);
            foreach (int sp in new[] { 100, 50, 0 })
            {
                var p = new TacticalParams { SecondarySidePercent = sp };
                Row(new Run($"8 v 8 Decree, head on, secondary {sp}", dec8, dec8, 8, P: p), seeds);
                Row(new Run($"8 v 8 Decree, pincer, secondary {sp}", dec8, dec8, 8, Attacker: "pincer", P: p), seeds);
                Row(new Run($"main, head on, secondary {sp}", MainC, MainH, 8, P: p), seeds);
                Row(new Run($"main, pincer, secondary {sp}", MainC, MainH, 8, Attacker: "pincer", P: p), seeds);
            }
            Row(new Run("8 v 8 Decree, head on, no debris", dec8, dec8, 0), seeds);
            Row(new Run("8 v 8 Decree, head on, no debris, owner none", dec8, dec8, 0, Neutral: true), seeds);
            Row(new Run("8 v 8 Decree, head on, no debris, pincer", dec8, dec8, 0, Attacker: "pincer"), seeds);
            Row(new Run("main, head on, no debris", MainC, MainH, 0), seeds);
            Row(new Run("main, pincer, no debris", MainC, MainH, 0, Attacker: "pincer"), seeds);
            Row(new Run("equal cost 412 v 416, head on, no debris", new[] { "Ark:2", "Rake:2", "Grudge:2", "Wasp:2" }, new[] { "Mandate:2", "Decree:2", "Writ:4" }, 0), seeds);
            Row(new Run("8 v 8 Decree, head on, 8%, owner none", dec8, dec8, 8, Neutral: true), seeds);
            var sp2 = new TacticalParams { ScriptedSpreadOnContact = true };
            Row(new Run("8 v 8 Decree, head on, spread on contact", dec8, dec8, 8, P: sp2), seeds);
            Row(new Run("main, head on, spread on contact", MainC, MainH, 8, P: sp2), seeds);
            Row(new Run("8 v 8 Decree, neutral, spread on contact (200)", dec8, dec8, 8, "charge", P: sp2, Neutral: true), Enumerable.Range(1, Math.Max(n, 200)).Select(x => (ulong)x).ToList());
            var eqC2 = new[] { "Ark:2", "Rake:2", "Grudge:2", "Wasp:2" }; var eqH2 = new[] { "Mandate:2", "Decree:2", "Writ:4" };
            Row(new Run("equal cost 412 v 416, head on, plain arrival (#578)", eqC2, eqH2, 8, P: plain), seeds);
            Row(new Run("equal cost 412 v 416, head on, arrive turned", eqC2, eqH2, 8), seeds);
        }
        if (only is "S")
        {
            // Step 3 (Admiral, review of #579): what scouting is worth against home ground. Each side has 4 squadrons of its fastest fighter
            // (Collective Fang, Hand Sickle) aboard 2 of its 8 Decrees (2 berths each).
            Section("S. Scouts: 8 v 8 Decree, the Collective attacks the Hand's home ground (debris 8%), with and without 4 fighter squadrons a side");
            var big = Enumerable.Range(1, Math.Max(n, 100)).Select(x => (ulong)x).ToList();
            var dC = new[] { "Decree:2:Fang*2", "Decree:6" }; var dH = new[] { "Decree:2:Sickle*2", "Decree:6" };
            foreach (var ss in new[] { big })
            {
                string k = $" ({ss.Count})";
                Row(new Run("no fighters" + k, dec8, dec8, 8), ss);
                Row(new Run("fighters, launch on sight" + k, dC, dH, 8), ss);
                Row(new Run("fighters sent ahead, both sides" + k, dC, dH, 8, "scouts", "scouts"), ss);
                Row(new Run("fighters sent ahead, attacker only" + k, dC, dH, 8, Attacker: "scouts"), ss);
                Row(new Run("fighters sent ahead, defender only" + k, dC, dH, 8, "scouts"), ss);
                // (the Fang mirror rows of the first Step 3 report are gone: squadrons now fly only for their own side, Admiral call c)
                Row(new Run("fighters, launch on sight, no debris" + k, dC, dH, 0), ss);
                Row(new Run("fighters, launch on sight, no debris, neutral" + k, dC, dH, 0, Neutral: true), ss);
                Row(new Run("no fighters, no debris, neutral" + k, dec8, dec8, 0, Neutral: true), ss);
                Row(new Run("no fighters, no debris" + k, dec8, dec8, 0), ss);
                Row(new Run("fighters sent ahead, both, no debris" + k, dC, dH, 0, "scouts", "scouts"), ss);
            }
        }
        if (only is "T")
        {
            // Step 4 (Admiral, after the Step 3 calls): the role triangle. Do laser escorts cut the fighters' strafing of the Decrees?
            Section("T. Role triangle: Decree 6 (2 carry 2 fighter squadrons each) + 2 laser escorts a side, launch on sight");
            var big = Enumerable.Range(1, Math.Max(n, 100)).Select(x => (ulong)x).ToList();
            var tC = new[] { "Decree:2:Fang*2", "Decree:4", "Wasp:2" }; var tH = new[] { "Decree:2:Sickle*2", "Decree:4", "Writ:2" };
            var fC = new[] { "Decree:2:Fang*2", "Decree:6" }; var fH = new[] { "Decree:2:Sickle*2", "Decree:6" };
            var eC = new[] { "Decree:6", "Wasp:2" }; var eH = new[] { "Decree:6", "Writ:2" };
            string k = $" ({big.Count})";
            Row(new Run("escorts + fighters, open, neutral" + k, tC, tH, 0, Neutral: true), big);
            Row(new Run("no escorts (Decree 8) + fighters, open, neutral" + k, fC, fH, 0, Neutral: true), big);
            Row(new Run("escorts, no fighters, open, neutral" + k, eC, eH, 0, Neutral: true), big);
            Row(new Run("escorts + fighters, Hand home 8%" + k, tC, tH, 8), big);
            Row(new Run("no escorts + fighters, Hand home 8%" + k, fC, fH, 8), big);
        }
        if (only is "" or "F")
        {
            Section("F. Closing field against a hiding attacker (passive at its edge all battle, no admiral)");
            Row(new Run("F 8%: attacker hides, defender scripted", MainC, MainH, 8, Attacker: "hide"), seeds);
            Row(new Run("F 14%: attacker hides, defender scripted", MainC, MainH, 14, Attacker: "hide"), seeds);
        }
        Console.WriteLine($"runtime {sw.Elapsed.TotalSeconds:F0} s");
        return 0;
    }

    private static void Section(string s)
    {
        Console.WriteLine();
        Console.WriteLine(s);
        Console.WriteLine($"| {"case",-46} | {"n",3} | {"C win",5} | {"H win",5} | {"C left",6} | {"H left",6} | {"cap",3} | {"median s",8} | {"shot-end s",10} | {"first shot",10} | {"C lost",6} | {"H lost",6} | {"targets/beat C",14} | {"H",4} | {"first 10 s dealt D/A",20} |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
    }

    private static double Median(IEnumerable<double> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? -1 : l[l.Count / 2];
    }

    private static void Row(Run run, List<ulong> seeds)
    {
        if (RowFilter != "" && !run.Name.Contains(RowFilter)) return;
        var outs = new List<Out>();
        var ss = run.Seeds ?? seeds;
        foreach (var s in ss.Take(seeds.Count)) outs.Add(One(run, s));
        var rs = outs.Select(o => o.R).ToList();
        int cw = rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Victorious), hw = rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Victorious);
        int cl = rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Retreated), hl = rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Retreated);
        int cap = rs.Count(r => r.EndedByCap);
        double med = Median(rs.Select(r => (double)r.Summary.Seconds));
        double shotEnd = Median(rs.Where(r => r.FirstShotTick >= 0).Select(r => (r.Ticks - r.FirstShotTick) / 10.0));
        double first = Median(rs.Where(r => r.FirstShotTick >= 0).Select(r => r.FirstShotTick / 10.0));
        double clost = rs.Average(r => r.Summary.CollectiveLosses), hlost = rs.Average(r => r.Summary.HandLosses);
        double tpb = outs.Average(o => o.TargetsPerBeat), tpbH = outs.Average(o => o.TargetsPerBeatDef);
        var sprung = outs.Where(o => o.Open >= 0).ToList();
        var lags = outs.Where(o => o.PincerLag.HasValue).Select(o => o.PincerLag!.Value).ToList();
        long ha = outs.Sum(o => o.HitsAll), hf = outs.Sum(o => o.HitsAft);
        string aftShare = (ha == 0 ? "" : $" | aft hits {100.0 * hf / ha:F1}%") + $" | hiding ended {outs.Count(o => o.HidingEnded)}";
        // fighters (Step 4 role triangle): per battle and side, what squadrons dealt to capital ships, the craft they lost to ships' guns,
        // and squadrons destroyed (C/H)
        bool Sq(UnitRecord u) => TacticalData.Default.Class(u.ClassName).IsSquadron;
        if (rs.Any(r => r.Units.Any(Sq)))
        {
            string F(Side sd)
            {
                double toCap = rs.Average(r => r.Units.Where(u => u.Side == sd && Sq(u)).Sum(u => (double)(u.DealtShield + u.DealtHull - u.DealtToSquadrons)) / 1000.0);
                double craftByShips = rs.Average(r => r.Units.Where(u => u.Side == sd && Sq(u)).Sum(u => (double)u.TakenFromShips)) / new TacticalParams().CraftHullMilli;
                double dead = rs.Average(r => r.Units.Count(u => u.Side == sd && Sq(u) && u.End == UnitEnd.Destroyed));
                return $"{toCap:F0} to ships, {craftByShips:F1} craft to ship guns, {dead:F1} sq destroyed";
            }
            aftShare += $" | fighters C: {F(Side.Collective)}; H: {F(Side.Hand)}";
        }
        string lag = lags.Count > 0 ? $" | flank in 20 s {lags.Count(l => l != int.MaxValue && Math.Abs(l) <= 20)}/{lags.Count}, median lag {Median(lags.Where(l => l != int.MaxValue).Select(l => (double)l)):F0} s" : "";
        string trap = sprung.Count == 0 ? "-" : $"{100.0 * sprung.Average(o => (double)o.TrapDealtDef / o.PoolC):F1}%/{100.0 * sprung.Average(o => (double)o.TrapDealtAtt / o.PoolH):F1}%";
        Console.WriteLine($"| {run.Name,-46} | {rs.Count,3} | {cw,5} | {hw,5} | {cl,6} | {hl,6} | {cap,3} | {med,8:F0} | {shotEnd,10:F0} | {first,10:F0} | {clost,6:F1} | {hlost,6:F1} | {tpb,14:F2} | {tpbH,4:F2} | {trap,20} |{lag}{aftShare}");
    }

    /// <summary>"Decree:8" = 8 Decrees; "Decree:2:Fang*2" = 2 Decrees, each carrying 2 Fang squadrons (Step 3).</summary>
    private static SideSetup SideOf(string[] ships, Commander c = Commander.Scripted) =>
        new(new[] { new FleetSetup(ships.SelectMany(x =>
        {
            var p = x.Split(':');
            IReadOnlyList<string>? sq = null;
            if (p.Length > 2) { var k = p[2].Split('*'); sq = Enumerable.Repeat(k[0], k.Length > 1 ? int.Parse(k[1]) : 1).ToList(); }
            return Enumerable.Repeat(new ShipSetup(p[0], 1000, sq), int.Parse(p[1]));
        }).ToList(), 40) }, c);

    private static Out One(Run run, ulong seed)
    {
        var p = run.P ?? new TacticalParams();
        // classes carry sight and reach worked out from the parameters: load them again when an experiment changes those
        var data = p.SightBase != new TacticalParams().SightBase ? TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p) : TacticalData.Default;
        var setup = new TacticalSetup
        {
            Collective = SideOf(run.Coll, run.Attacker == "hide" ? Commander.None : Commander.Scripted), Hand = SideOf(run.Hand), Owner = run.Neutral ? null : Side.Hand,
            FieldSeed = seed, BattleSeed = seed, DebrisPercent = run.Debris, KeepEvents = true,
        };
        HoldAdmiral? hold = null; PincerAdmiral? pin = null;
        ITacticalAdmiral? defAdm = null, attAdm = null;
        if (run.Defender == "charge") defAdm = new ChargeAdmiral(new ScriptedAdmiral(data, p));
        else if (run.Defender == "scouts") defAdm = new ScoutAdmiral(new ScriptedAdmiral(data, p));
        if (run.Attacker == "scouts") attAdm = new ScoutAdmiral(new ScriptedAdmiral(data, p));
        else if (run.Defender is not ("scripted" or "scouts")) hold = new HoldAdmiral(new ScriptedAdmiral(data, p), passive: run.Defender.StartsWith("ambush"));
        if (run.Attacker is "pincer" or "formed") pin = new PincerAdmiral(new ScriptedAdmiral(data, p), split: run.Attacker == "pincer");
        var b = TacticalBattle.Create(setup, data, p, (ITacticalAdmiral?)hold ?? defAdm, (ITacticalAdmiral?)pin ?? attAdm);
        if (pin != null)
        {
            var hv = b.View(Side.Hand).Own.Where(u => !u.IsSquadron).ToList();
            pin.Centre = Dirs.At((int)Math.Round(hv.Average(u => u.Anchor.X)), (int)Math.Round(hv.Average(u => u.Anchor.South)));
            pin.F = b.Field;
            pin.Front = hv.Min(u => u.Anchor.South); pin.East = hv.Max(u => u.Anchor.X);
        }
        if (hold != null)
        {
            var spot = run.Defender switch
            {
                "ambush" => AmbushSpot(b, false),
                "ambush-open" => AmbushSpot(b, true),
                "choke-behind" => ChokeSpot(b, true),
                _ => ChokeSpot(b, false),
            };
            hold.Targets = Cluster(b, Side.Hand, spot);
        }
        if (run.Attacker == "hide")
        {
            // the attacker hides: everything passive, no admiral
            b.Submit(Side.Collective, new SetBehaviourOrder(b.View(Side.Collective).Own.Select(u => u.Id).ToList(), Behaviour.Passive));
        }
        long Pool(Side s) => b.View(s).Own.Where(u => !u.IsSquadron).Sum(u => u.HullMax + u.ShieldMax);
        long poolC = Pool(Side.Collective), poolH = Pool(Side.Hand);
        b.Begin();
        if (run.Attacker == "hide") b.Submit(Side.Collective, new SetBehaviourOrder(b.View(Side.Collective).Own.Select(u => u.Id).ToList(), Behaviour.Passive));
        var events = new List<TacticalEvent>();
        long hitsAll = 0, hitsAft = 0;
        while (b.Phase == Phase.Running)
        {
            b.Step();
            if (b.Tick % 10 == 0)
            {
                var fresh = b.DrainEvents(null);
                events.AddRange(fresh);
                // aft share: hits whose shooter stands in the target's aft cone (the 2b facing lever's condition), from the observer's view
                if (fresh.Any(e => e is Salvo x && x.Hits > 0 && x.Shooter >= 0))
                {
                    var ov = b.ObserverView().Own.ToDictionary(u => u.Id);
                    foreach (var x in fresh.OfType<Salvo>().Where(x => x.Hits > 0 && x.Shooter >= 0))
                    {
                        if (!ov.TryGetValue(x.Target, out var tv) || !ov.TryGetValue(x.Shooter, out var sv)) continue;
                        // the hex arc test (sheet §6.2): aft when the bearing is more than 135 degrees off the bow
                        var fv = Dirs.Vec(tv.Facing); var off = sv.Anchor - tv.Anchor;
                        long aa = Dirs.Dot2(fv, off), bb = Dirs.Cross(fv, off);
                        hitsAll += x.Hits; if (aa < 0 && aa * aa > 3 * bb * bb) hitsAft += x.Hits;
                    }
                }
            }
            if (Trace && seed == 1 && b.Tick % 100 == 0)
            {
                var ov = b.ObserverView();
                Console.WriteLine($"   t={b.Tick / 10}s " + string.Join(" ", ov.Own.Where(u => !u.IsSquadron).OrderBy(u => u.Side).ThenBy(u => u.Id)
                    .Select(u => $"{(u.Side == Side.Hand ? "H" : "C")}{u.ClassName[..2]}({u.Anchor.X},{u.Anchor.Y}){u.Facing}:{100 * u.Hull / u.HullMax}")));
            }
        }
        events.AddRange(b.DrainEvents(null));
        var r = b.Result!;
        var side = r.Units.ToDictionary(u => u.Id, u => u.Side);
        var o = new Out { R = r, Spring = hold?.SpringTick ?? -1, PoolC = poolC, PoolH = poolH, HitsAll = hitsAll, HitsAft = hitsAft, HidingEnded = events.OfType<HidingEnded>().Any() };
        if (pin != null && pin.Flank.Count > 0)
        {
            // pincer timing: first salvo by the front group and by the flank group after the attack order
            int F(bool flank) => events.OfType<Salvo>().Where(x => x.Shooter >= 0 && side[x.Shooter] == Side.Collective && pin.Flank.Contains(x.Shooter) == flank)
                .Select(x => x.Tick).DefaultIfEmpty(-1).Min();
            int ff = F(false), fl = F(true);
            o.PincerLag = ff < 0 || fl < 0 ? int.MaxValue : (fl - ff) / 10;
        }
        // G: distinct targets under fire per beat, per side (beats with fire only)
        var salvos = events.OfType<Salvo>().Where(s => s.Shooter >= 0).ToList();
        double Per(Side s)
        {
            var beats = salvos.Where(x => side[x.Shooter] == s).GroupBy(x => x.Tick).ToList();
            return beats.Count == 0 ? 0 : beats.Average(g => g.Select(x => x.Target).Distinct().Count());
        }
        o.TargetsPerBeat = Per(Side.Collective); o.TargetsPerBeatDef = Per(Side.Hand);
        int open = o.Spring >= 0 ? o.Spring : r.FirstShotTick;
        if (open >= 0)
        {
            o.Open = open;
            if (Trace && seed == 1)
                foreach (var x in events.Where(e => e.Tick >= open && e.Tick < open + 250 && (e is Salvo || e is Damage || e is Praedra.Core.TacticalBattle.UnitDestroyed)))
                    Console.WriteLine($"     {x}");
            foreach (var d in events.OfType<Damage>().Where(d => d.Tick >= open && d.Tick < open + 100))
                if (side[d.Target] == Side.Collective) o.TrapDealtDef += d.ShieldLost + d.HullLost; else o.TrapDealtAtt += d.ShieldLost + d.HullLost;
        }
        return o;
    }

    // ------------------------------------------------------------------ spots

    private static int ZoneDepth(int d) => Math.Max(4, (d + 5) / 6);

    /// <summary>Behind the biggest debris piece near the middle of the defender's half (2 to 4 tiles on the defender's side of it); or, for the open
    /// comparison, a tile on the same row with no debris within 4 tiles.</summary>
    private static Tile AmbushSpot(TacticalBattle b, bool open)
    {
        var f = b.Field; int R = f.Radius, z = ZoneDepth(f.D);
        // the defender (Hand) is south: its half is South > 0 (half rows); the zone rows South >= 2(R - z) + 1 are clear of debris
        var pieces = f.DebrisTiles.Where(t => t.South >= 4 && t.South <= 2 * (R - z) && Math.Abs(t.X) <= R / 2).GroupBy(t => f.PieceOf(t))
            .Select(g => (Tiles: g.ToList(), Size: g.Count(), Cx: (int)Math.Round(g.Average(t => t.X)), MaxS: g.Max(t => t.South)))
            .OrderByDescending(x => x.Size).ThenBy(x => Math.Abs(x.Cx)).ToList();
        Tile spot = pieces.Count == 0 ? Dirs.At(0, 2 * (R - z - 2)) : Dirs.At(pieces[0].Cx, Math.Min(2 * (R - 2), pieces[0].MaxS + 6));
        if (!open) return Nearest(f, spot);
        int Near(Tile t) => f.DebrisTiles.Count(d => Field.Steps(d, t) <= 4);
        var best = f.Tiles.Where(t => t.South == spot.South && f.Open(t) && Math.Abs(t.X) <= R / 2).OrderBy(Near).ThenBy(t => Math.Abs(t.X)).FirstOrDefault();
        return best == default ? spot : best;
    }

    private static Tile Nearest(Field f, Tile t) => f.Tiles.Where(f.Open).OrderBy(x => Field.Dist2(x, t)).ThenBy(x => Field.Order(x)).First();

    /// <summary>The defender's ships to distinct open tiles nearest the spot (largest ships nearest).</summary>
    private static Dictionary<int, Tile> Cluster(TacticalBattle b, Side s, Tile spot)
    {
        var f = b.Field;
        var own = b.View(s).Own.OrderByDescending(u => TacticalData.Default.Class(u.ClassName).Cost).ThenBy(u => u.Id).ToList();
        var tiles = f.Tiles.Where(f.Open).OrderBy(t => Field.Dist2(t, spot)).ThenBy(t => Field.Order(t)).Take(own.Count).ToList();
        return own.Select((u, i) => (u.Id, tiles[i])).ToDictionary(x => x.Id, x => x.Item2);
    }

    // ------------------------------------------------------------------ choke search: minimum vertex cut between the zones (unit capacities)

    private static (List<ulong> Seeds, int Pct) FindChokes(int n)
    {
        // the rate of natural chokes per debris level, from the first 1,000 fields, then the seeds at the lowest level that gives n within 20,000
        foreach (int pct in new[] { 8, 14, 18, 22, 26 })
        {
            var found = new List<ulong>();
            ulong seed = 1;
            for (; seed <= 20000 && found.Count < n; seed++)
            {
                var b = TacticalBattle.Create(new TacticalSetup { Collective = SideOf(MainC), Hand = SideOf(MainH), Owner = Side.Hand, FieldSeed = seed, DebrisPercent = pct, KeepEvents = false });
                if (Gap(b.Field) != null) found.Add(seed);
                if (seed == 1000) Console.WriteLine($"   debris {pct}%: {found.Count} choke fields in the first 1,000 seeds");
                if (seed == 1000 && found.Count < 3) break;
            }
            if (found.Count >= n) { Console.WriteLine($"   debris {pct}%: {n} choke fields within the first {seed - 1} seeds"); return (found, pct); }
        }
        return (new List<ulong>(), 0);
    }

    /// <summary>The gap tiles (1 to 3) every path between the two zones must pass, with the gap 6 or more rows away from both zones; else null.</summary>
    public static List<Tile>? Gap(Field f)
    {
        int R = f.Radius, z = ZoneDepth(f.D);
        var tiles = f.Tiles.Where(f.Open).ToList();
        var idx = new Dictionary<Tile, int>();
        for (int i = 0; i < tiles.Count; i++) idx[tiles[i]] = i;
        int N = tiles.Count, S = 2 * N, T = 2 * N + 1;
        var cap = new Dictionary<(int, int), int>();
        var adj = new List<int>[2 * N + 2];
        for (int i = 0; i < adj.Length; i++) adj[i] = new List<int>();
        void Edge(int u, int v, int c) { cap[(u, v)] = cap.GetValueOrDefault((u, v)) + c; if (!cap.ContainsKey((v, u))) cap[(v, u)] = 0; adj[u].Add(v); adj[v].Add(u); }
        for (int i = 0; i < N; i++)
        {
            var t = tiles[i];
            Edge(2 * i, 2 * i + 1, 1);
            if (t.South <= -2 * R + 2 * z - 1) Edge(S, 2 * i, 100);
            if (t.South >= 2 * R - 2 * z + 1) Edge(2 * i + 1, T, 100);
            for (int d = 0; d < Dirs.Count; d++)
            {
                var nt = t.Step(d);
                if (!idx.TryGetValue(nt, out int j)) continue;
                Edge(2 * i + 1, 2 * j, 100);
            }
        }
        int flow = 0;
        while (flow <= 3)
        {
            var prev = new int[2 * N + 2]; Array.Fill(prev, -1); prev[S] = S;
            var q = new Queue<int>(); q.Enqueue(S);
            while (q.Count > 0 && prev[T] < 0) { int u = q.Dequeue(); foreach (int v in adj[u]) if (prev[v] < 0 && cap[(u, v)] > 0) { prev[v] = u; q.Enqueue(v); } }
            if (prev[T] < 0) break;
            for (int v = T; v != S; v = prev[v]) { cap[(prev[v], v)]--; cap[(v, prev[v])]++; }
            flow++;
        }
        if (flow == 0 || flow > 3) return null;
        // cut: tiles whose in-node is reachable from S in the residual and out-node is not
        var seen = new bool[2 * N + 2]; var q2 = new Queue<int>(); q2.Enqueue(S); seen[S] = true;
        while (q2.Count > 0) { int u = q2.Dequeue(); foreach (int v in adj[u]) if (!seen[v] && cap[(u, v)] > 0) { seen[v] = true; q2.Enqueue(v); } }
        var gap = new List<Tile>();
        for (int i = 0; i < N; i++) if (seen[2 * i] && !seen[2 * i + 1]) gap.Add(tiles[i]);
        if (gap.Count == 0 || gap.Any(t => t.South < -2 * R + 2 * z + 10 || t.South > 2 * R - 2 * z - 12)) return null;
        return gap;
    }

    private static Tile ChokeSpot(TacticalBattle b, bool behind)
    {
        var gap = Gap(b.Field)!;
        int cx = (int)Math.Round(gap.Average(t => t.X)), cs = (int)Math.Round(gap.Average(t => t.South));
        // the defender (south) behind the gap = 5 rows (10 half rows) south of it; in front = 5 rows north (the attacker's side)
        var spot = Dirs.At(cx, cs + (behind ? 10 : -10));
        // the spot must be on the right side of the cut: walk from the spot without crossing the gap and check it reaches the right zone
        return Nearest(b.Field, spot);
    }

    // ------------------------------------------------------------------ fixture admirals

    /// <summary>The defender goes to its spot (ambush: passive; choke: defensive) and holds. Ambush: sprung when at least 3 enemy ships are within reach
    /// of at least half the group, or any enemy is next to one of it, or one of it is hit; then the scripted admiral takes over (choke: the same
    /// trigger, holding defensive until then, so it fires at anything in reach but does not move).</summary>
    private sealed class HoldAdmiral : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner; private readonly bool _passive;
        public Dictionary<int, Tile> Targets = new();
        public int SpringTick = -1;
        private bool _started;
        public HoldAdmiral(ScriptedAdmiral inner, bool passive) { _inner = inner; _passive = passive; }

        public void Think(SideView v, IOrderSink o)
        {
            var own = v.Own.Where(u => !u.IsSquadron).ToList();
            if (!_started)
            {
                _started = true;
                o.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), _passive ? Behaviour.Passive : Behaviour.Defensive));
                foreach (var u in own) if (Targets.TryGetValue(u.Id, out var t)) o.Submit(new MoveOrder(new[] { u.Id }, new[] { t }, v.North ? 3 : 0));
                return;
            }
            if (SpringTick >= 0) { _inner.Think(v, o); return; }
            int half = (own.Count + 1) / 2;
            int inReach = v.Enemies.Count(e => own.Count(u => u.Reach != null && Field.Within(u.Anchor, e.Anchor, u.Reach.Max())) >= half);
            bool adjacent = v.Enemies.Any(e => own.Any(u => Field.Steps(u.Anchor, e.Anchor) <= 1));
            bool hit = own.Any(u => u.Hull < u.HullMax || (u.Hits?.Any(h => h > 0) ?? false));
            if (inReach >= Math.Min(3, Math.Max(1, v.Enemies.Count)) && v.Enemies.Count > 0 || adjacent || hit)
            {
                SpringTick = v.Tick;
                o.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
                _inner.Think(v, o);
            }
        }
    }

    /// <summary>The defender plays as if it were the attacker: aggressive from the start, searching toward the attacker's edge (fixture).</summary>
    /// <summary>Scouts (fixture scaffolding): at the start every carrier launches; once out, the squadrons fly ahead as one group through the field
    /// centre to the middle of the enemy's deployment edge (a Move with two waypoints). The scripted admiral runs as usual, so on contact its wings
    /// take over (they attack enemy squadrons near its ships, else its focus).</summary>
    private sealed class ScoutAdmiral : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner;
        private bool _launched, _sent;
        public ScoutAdmiral(ScriptedAdmiral inner) { _inner = inner; }
        public void Think(SideView v, IOrderSink o)
        {
            if (!_launched)
            {
                _launched = true;
                foreach (var c in v.Own.Where(u => u.DockedSquadrons is { Count: > 0 })) o.Submit(new LaunchOrder(c.Id));
            }
            else if (!_sent)
            {
                var out_ = v.Own.Where(u => u.IsSquadron && !u.Docked).Select(u => u.Id).ToList();
                if (out_.Count > 0 && !v.Own.Any(u => u.IsSquadron && u.Docked))
                {
                    _sent = true;
                    int R = v.D / 2, y = (v.North ? 1 : -1) * (R - 3);
                    o.Submit(new MoveOrder(out_, new[] { new Tile(0, 0), new Tile(0, y) }));
                }
            }
            _inner.Think(v, o);
        }
    }

    private sealed class ChargeAdmiral : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner;
        public ChargeAdmiral(ScriptedAdmiral inner) { _inner = inner; }
        public void Think(SideView v, IOrderSink o) => _inner.Think(v with { IsDefender = false, IsAttacker = true }, o);
    }

    /// <summary>Attacker pincer (fixture scaffolding; it is told where the defender stands): ships alternate into a front group and a flank group.
    /// The front group stages 10 tiles north of the defender's front row, the flank group goes down the east side and stages 10 tiles east of its
    /// east wing (or the nearest open tile inside the field),
    /// both defensive. When both groups have stopped (or 4 minutes have passed, or anyone is hit) both attack at once with the scripted admiral.</summary>
    private sealed class PincerAdmiral : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner;
        private int _phase;
        public List<int> Flank = new();
        public Tile Centre;
        public int Front, East; // the defender's northernmost half row (South) and easternmost column
        public Field? F;
        public int AttackTick = -1;
        private readonly bool _split;
        public PincerAdmiral(ScriptedAdmiral inner, bool split = true) { _inner = inner; _split = split; }

        public void Think(SideView v, IOrderSink o)
        {
            var own = v.Own.Where(u => !u.IsSquadron).OrderBy(u => u.Id).ToList();
            int R = v.D / 2;
            if (_phase == 0)
            {
                _phase = 1;
                var front = own.Where((u, i) => !_split || i % 2 == 0).Select(u => u.Id).ToList();
                Flank = own.Where((u, i) => _split && i % 2 == 1).Select(u => u.Id).ToList();
                // the attacker is north (12 o'clock) and y grows to the south; stages 10 tiles from the defender's nearest ship
                var frontStage = Near(Dirs.At(Centre.X, Front - 20));
                var flankStage = Near(Dirs.At(East + 10, Centre.South));
                o.Submit(new SetBehaviourOrder(own.Select(u => u.Id).ToList(), Behaviour.Defensive));
                o.Submit(new MoveOrder(front, new[] { frontStage }, v.North ? 3 : 0));
                if (Flank.Count > 0) o.Submit(new MoveOrder(Flank, new[] { Near(Dirs.At(R - 3, 0)), flankStage }, 4));
                return;
            }
            if (_phase == 1)
            {
                bool allHere = own.All(u => u.Order == OrderKind.None);
                bool hit = own.Any(u => u.Hull < u.HullMax);
                if (!allHere && !hit && v.Tick < 2400) return;
                _phase = 2; AttackTick = v.Tick;
            }
            _inner.Think(v, o);
        }

        private Tile Near(Tile t) => F!.Tiles.Where(F.Open).OrderBy(x => Field.Dist2(x, t)).ThenBy(x => Field.Order(x)).First();
    }
}
