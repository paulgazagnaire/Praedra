using System.Diagnostics;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;

// `sim tactical`: the played space battle (m7-battle-tactical) headless, from two fleet lists, a field seed and a battle seed; and the balance
// evidence table of the rules lead's Step 2 report (sheet §Balance evidence). Reads results and views only; the runtime is the runner's own clock.
internal static class TacticalCmd
{
    public const string Usage = """
          dotnet run --project sim -- tactical --collective "<Class>:<n>[,...]" --hand "<Class>:<n>[,...]" [--owner hand|collective|neutral]
                                               [--field-seed 1] [--seed 1] [--battles 1] [--debris 8] [--d 0] [--strongest-side] [--no-closing]
                                               [--defender-place formation|cover|open] [--attacker-plan direct|flank] [--verbose]
          dotnet run --project sim -- tactical balance [--battles 50]
          dotnet run --project sim -- tactical speed [--ships 20] [--seconds 360]
        tactical runs N played battles (m7-battle-tactical), both sides scripted (ScriptedAdmiral v1); battle k uses battle seed (seed + k - 1) and
        field seed (field-seed + k - 1). Owner DEFAULT hand (the Hand defends, the Collective attacks from 12 o'clock). --defender-place puts the
        defender's ships behind debris (cover) or away from it (open) before the clock starts; --attacker-plan flank sends the attacker down the east
        side before it engages. balance prints the evidence table (a) to (g); speed times 20 v 20 capital ships for 6 battle minutes.
        """;

    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "balance") return Balance(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "speed") return Speed(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "positioning") return TacticalFixtures.Run_(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "pace") return TacticalPace.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "skill") return TacticalSkill.Run(a.Skip(1).ToArray());
        var o = new Opts();
        for (int i = 0; i < a.Length; i++)
        {
            string Next() => i + 1 < a.Length ? a[++i] : throw new ArgumentException($"{a[i]} needs a value.");
            switch (a[i])
            {
                case "--collective": o.Collective = Ships(Next()); break;
                case "--hand": o.Hand = Ships(Next()); break;
                case "--owner": o.Owner = Next().ToLowerInvariant() switch { "hand" => Side.Hand, "collective" => Side.Collective, "neutral" => null, _ => throw new ArgumentException("--owner must be hand, collective or neutral.") }; break;
                case "--field-seed": o.FieldSeed = ulong.Parse(Next()); break;
                case "--seed": o.Seed = ulong.Parse(Next()); break;
                case "--battles": o.Battles = int.Parse(Next()); break;
                case "--debris": o.Debris = int.Parse(Next()); break;
                case "--d": o.D = int.Parse(Next()); break;
                case "--strongest-side": o.StrongestSide = true; break;
                case "--no-closing": o.Closing = false; break;
                case "--defender-place": o.Place = Next().ToLowerInvariant(); break;
                case "--attacker-plan": o.Plan = Next().ToLowerInvariant(); break;
                case "--verbose": o.Verbose = true; break;
                default: throw new ArgumentException($"Unknown option '{a[i]}'.");
            }
        }
        if (o.Collective.Count == 0 || o.Hand.Count == 0) throw new ArgumentException("tactical needs --collective and --hand.");
        var sw = Stopwatch.StartNew();
        var rs = Batch(o);
        sw.Stop();
        if (o.Battles == 1)
        {
            var r = rs[0];
            Console.WriteLine($"Collective {r.Summary.CollectiveOutcome}, Hand {r.Summary.HandOutcome}; {r.Summary.Seconds} s ({r.Ticks} ticks), D {r.D}, first sight {Sec(r.FirstSightTick)}, first shot {Sec(r.FirstShotTick)}, rows closed {r.ClosedRowsMax}, forced out {r.ForcedOutCount}, cap {r.EndedByCap}");
            Console.WriteLine($"losses: Collective {r.Summary.CollectiveLosses}, Hand {r.Summary.HandLosses}; draws {r.Summary.Draws}; hash {r.Hash:X16}");
            foreach (var u in r.Units)
                Console.WriteLine($"  #{u.Id,-3} {u.Side,-10} {u.ClassName,-12} {u.End,-10} hull {u.Hull / 1000,6} dealt {(u.DealtHull + u.DealtShield) / 1000,7} taken {(u.TakenHull + u.TakenShield) / 1000,7} shots {u.Shots,5} hit {u.ShotsHit,5} kills {u.Kills} on field {u.SecondsOnField} s");
        }
        else Print("battles", Stats.Of(rs));
        Console.WriteLine($"runtime {sw.ElapsedMilliseconds} ms ({sw.ElapsedMilliseconds * 1.0 / Math.Max(1, rs.Count):F1} ms per battle)");
        return 0;
    }

    private static string Sec(int tick) => tick < 0 ? "never" : $"{tick / 10.0:F1} s";

    private sealed class Opts
    {
        public List<(string, int)> Collective = new(), Hand = new();
        public Side? Owner = Side.Hand;
        public ulong FieldSeed = 1, Seed = 1;
        public int Battles = 1, Debris = 8, D;
        public bool StrongestSide, Closing = true, Verbose;
        public string Place = "formation", Plan = "direct";
        public Opts Copy() => (Opts)MemberwiseClone();
    }

    private static List<(string, int)> Ships(string v)
    {
        var list = new List<(string, int)>();
        foreach (var part in v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int c = part.LastIndexOf(':');
            list.Add(c < 0 ? (part, 1) : (part[..c], int.Parse(part[(c + 1)..])));
        }
        return list;
    }

    private static SideSetup SideOf(List<(string, int)> ships) =>
        new(new[] { new FleetSetup(ships.SelectMany(x => Enumerable.Repeat(new ShipSetup(x.Item1), x.Item2)).ToList(), 40) });

    private static List<TacticalResult> Batch(Opts o)
    {
        var p = new TacticalParams { StrongestSideOnly = o.StrongestSide, ClosingField = o.Closing };
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p);
        var list = new List<TacticalResult>();
        for (int k = 0; k < o.Battles; k++)
        {
            var setup = new TacticalSetup
            {
                Hand = SideOf(o.Hand), Collective = SideOf(o.Collective), Owner = o.Owner,
                FieldSeed = o.FieldSeed + (ulong)k, BattleSeed = o.Seed + (ulong)k, DebrisPercent = o.Debris, Diameter = o.D, KeepEvents = false,
            };
            Side att = o.Owner == Side.Hand ? Side.Collective : Side.Hand;
            ITacticalAdmiral? ha = null, ca = null;
            if (o.Plan == "flank")
            {
                var f = new FlankAdmiral(new ScriptedAdmiral(data, p));
                if (att == Side.Hand) ha = f; else ca = f;
            }
            var b = TacticalBattle.Create(setup, data, p, ha, ca);
            if (o.Owner is Side def && o.Place != "formation") Place(b, def, o.Place == "cover");
            if (o.Verbose && o.Owner is Side d2) Console.WriteLine($"battle {k + 1}: defender at " + string.Join(" ", b.View(d2).Own.Select(u => $"{u.ClassName}{u.Anchor}")) + $"; debris {b.Field.DebrisTiles.Count}");
            list.Add(b.Run());
        }
        return list;
    }

    // ------------------------------------------------------------------ fixture scripts (balance evidence only; not game rules)

    /// <summary>Re-places the defender's ships on zone tiles with the most (cover) or the least (open) known debris toward the enemy edge.</summary>
    private static void Place(TacticalBattle b, Side def, bool cover)
    {
        var v = b.View(def);
        var debris = new HashSet<Tile>(v.KnownDebris);
        int toward = v.North ? 1 : -1; // the enemy is the other way
        int Score(Tile t)
        {
            // debris up to 3 steps away on the enemy's side, nearer counts more
            int s = 0;
            foreach (var d in debris)
            {
                int k = Field.Steps(t, d);
                if (k >= 1 && k <= 3 && (d.South - t.South) * toward > 0) s += 4 - k;
            }
            return s;
        }
        var used = new HashSet<Tile>();
        foreach (var u in v.Own) foreach (var t in u.Tiles) used.Add(t);
        var zone = v.Zone.Where(t => !debris.Contains(t)).ToList();
        foreach (var u in v.Own.Where(x => x.Tiles.Count == 1).OrderBy(x => x.Id))
        {
            var pick = zone.Where(t => !used.Any(x => Field.Steps(x, t) <= 1))
                .OrderBy(t => cover ? -Score(t) : Score(t)).ThenBy(t => Math.Abs(t.X)).ThenBy(t => t.South * toward).ThenBy(t => t.X).FirstOrDefault();
            if (pick == default) continue;
            foreach (var t in u.Tiles) used.Remove(t);
            b.Submit(def, new PlaceOrder(u.Id, pick, v.North ? 3 : 0));
            used.Add(pick);
        }
    }

    /// <summary>A flanking attacker: the whole fleet goes down the east side first (firing as it goes), then the scripted admiral takes over.</summary>
    private sealed class FlankAdmiral : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner;
        private int _phase;
        public FlankAdmiral(ScriptedAdmiral inner) { _inner = inner; }

        public void Think(SideView view, IOrderSink orders)
        {
            var own = view.Own.Where(u => !u.IsSquadron).ToList();
            int R = view.D / 2, sgn = view.North ? 1 : -1;
            if (_phase == 0)
            {
                _phase = 1;
                var wps = new[] { Dirs.At(R - 3, -sgn * R), Dirs.At(R - 3, sgn * 2 * (R / 3)) };
                orders.Submit(new MoveOrder(own.Select(u => u.Id).ToList(), wps));
                return;
            }
            if (_phase == 1 && own.Any(u => u.Order == OrderKind.Move) && view.Tick < 1800) return;
            _phase = 2;
            _inner.Think(view, orders);
        }
    }

    // ------------------------------------------------------------------ statistics

    private sealed record Stats(int N, int CollWin, int HandWin, int CollOut, int HandOut, int Cap, int Closed, int ForcedOutBattles, double MedianS, double P10S, double P90S,
        double MeanS, double MeanSight, double MeanShot, double CollLoss, double HandLoss, double CollHullLostPct, double HandHullLostPct)
    {
        public static Stats Of(List<TacticalResult> rs)
        {
            var len = rs.Select(r => (double)r.Summary.Seconds).OrderBy(x => x).ToList();
            double Q(double q) => len[Math.Min(len.Count - 1, (int)(q * len.Count))];
            double HullLost(Side s) => rs.Average(r =>
            {
                long max = 0, end = 0;
                foreach (var u in r.Units.Where(u => u.Side == s))
                {
                    var c = TacticalData.Default.Class(u.ClassName);
                    max += c.HullMilli; end += u.Hull;
                }
                return max == 0 ? 0 : 100.0 * (max - end) / max;
            });
            return new Stats(rs.Count,
                rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Victorious), rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Victorious),
                rs.Count(r => r.Summary.CollectiveOutcome == BattleOutcome.Retreated), rs.Count(r => r.Summary.HandOutcome == BattleOutcome.Retreated),
                rs.Count(r => r.EndedByCap), rs.Count(r => r.ClosedRowsMax > 0), rs.Count(r => r.ForcedOutCount > 0), Q(0.5), Q(0.1), Q(0.9), len.Average(),
                rs.Where(r => r.FirstSightTick >= 0).Select(r => r.FirstSightTick / 10.0).DefaultIfEmpty(-1).Average(),
                rs.Where(r => r.FirstShotTick >= 0).Select(r => r.FirstShotTick / 10.0).DefaultIfEmpty(-1).Average(),
                rs.Average(r => r.Summary.CollectiveLosses), rs.Average(r => r.Summary.HandLosses), HullLost(Side.Collective), HullLost(Side.Hand));
        }
    }

    private static void Header() =>
        Console.WriteLine($"| {"case",-44} | {"n",3} | {"C win",5} | {"H win",5} | {"C left",6} | {"H left",6} | {"cap",3} | {"closing",7} | {"median s",8} | {"p10-p90 s",9} | {"sight s",7} | {"shot s",6} | {"C lost",6} | {"H lost",6} | {"C hull%",7} | {"H hull%",7} |");

    private static void Print(string name, Stats s) =>
        Console.WriteLine($"| {name,-44} | {s.N,3} | {s.CollWin,5} | {s.HandWin,5} | {s.CollOut,6} | {s.HandOut,6} | {s.Cap,3} | {s.Closed,7} | {s.MedianS,8:F0} | {$"{s.P10S:F0}-{s.P90S:F0}",9} | {s.MeanSight,7:F0} | {s.MeanShot,6:F0} | {s.CollLoss,6:F1} | {s.HandLoss,6:F1} | {s.CollHullLostPct,7:F0} | {s.HandHullLostPct,7:F0} |");

    private static int Balance(string[] a)
    {
        int n = 50;
        for (int i = 0; i < a.Length; i++) if (a[i] == "--battles") n = int.Parse(a[++i]);
        var sw = Stopwatch.StartNew();
        var main = new Opts { Collective = Ships("Ark:2,Rake:2,Grudge:2,Wasp:2"), Hand = Ships("Mandate:2,Decree:3,Writ:4"), Battles = n };
        var flankBig = new Opts { Collective = Ships("Rake:5,Grudge:3"), Hand = Ships("Mandate:2,Decree:4,Writ:4"), Battles = n };
        Console.WriteLine($"Main matchup: Collective (attacker, north) {Show(main.Collective)} v Hand (defender) {Show(main.Hand)}; both scripted; {n} battle seeds each, field seed = battle seed.");
        foreach (bool sso in new[] { false, true })
        {
            Console.WriteLine();
            Console.WriteLine(sso ? "With StrongestSideOnly ON (g):" : "Per-arc fire (DEFAULT):");
            Header();
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            Opts O(Opts b, Action<Opts> f) { var c = b.Copy(); c.StrongestSide = sso; f(c); return c; }
            Print("(a) debris 0%", Stats.Of(Batch(O(main, x => x.Debris = 0))));
            Print("(a) debris 8% (DEFAULT)", Stats.Of(Batch(O(main, x => x.Debris = 8))));
            Print("(a) debris 14%", Stats.Of(Batch(O(main, x => x.Debris = 14))));
            Print("(b) debris 14%, defender in open", Stats.Of(Batch(O(main, x => { x.Debris = 14; x.Place = "open"; }))));
            Print("(b) debris 14%, defender in cover", Stats.Of(Batch(O(main, x => { x.Debris = 14; x.Place = "cover"; }))));
            Print($"(c) smaller {Show(flankBig.Collective)} head on", Stats.Of(Batch(O(flankBig, x => x.Plan = "direct"))));
            Print("(c) same, flanking down the east side", Stats.Of(Batch(O(flankBig, x => x.Plan = "flank"))));
            var ten = new Opts { Collective = Ships("Decree:10"), Hand = Ships("Decree:7"), Battles = n };
            Print("(f) 10 Decree v 7 Decree, 7 head on", Stats.Of(Batch(O(ten, x => { }))));
            Print("(f) same, the 7 in cover (debris 14%)", Stats.Of(Batch(O(ten, x => { x.Debris = 14; x.Place = "cover"; }))));
            var tenF = new Opts { Collective = Ships("Decree:7"), Hand = Ships("Decree:10"), Battles = n };
            Print("(f) 7 Decree attacking 10, head on", Stats.Of(Batch(O(tenF, x => { }))));
            Print("(f) 7 Decree attacking 10, flanking", Stats.Of(Batch(O(tenF, x => x.Plan = "flank"))));
            Print("(e) no closing field (main, 8%)", Stats.Of(Batch(O(main, x => x.Closing = false))));
        }
        Console.WriteLine($"runtime {sw.Elapsed.TotalSeconds:F0} s");
        return 0;
    }

    private static string Show(List<(string, int)> l) => string.Join(", ", l.Select(x => $"{x.Item2} {x.Item1}"));

    private static int Speed(string[] a)
    {
        int ships = 20, seconds = 360;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "--ships") ships = int.Parse(a[++i]);
            else if (a[i] == "--seconds") seconds = int.Parse(a[++i]);
        }
        var hand = new List<(string, int)> { ("Mandate", ships / 4), ("Decree", ships / 4), ("Writ", ships - 2 * (ships / 4)) };
        var coll = new List<(string, int)> { ("Ark", ships / 4), ("Rake", ships / 4), ("Grudge", ships - 2 * (ships / 4)) };
        var p = new TacticalParams { ClosingField = false };
        var setup = new TacticalSetup { Hand = SideOf(hand), Collective = SideOf(coll), Owner = null, FieldSeed = 3, BattleSeed = 9, KeepEvents = true };
        TacticalBattle b = null!;
        var sw = new Stopwatch();
        int ticks = 0;
        for (int run = 0; run < 2; run++) // the first run warms the JIT up; the second is timed
        {
            b = TacticalBattle.Create(setup with { BattleSeed = 9 + (ulong)run }, null, p);
            b.Begin();
            sw.Restart(); ticks = 0;
            while (b.Phase == Phase.Running && ticks < seconds * 10) { b.Step(); ticks++; if (ticks % 10 == 0) { b.View(Side.Hand); b.DrainEvents(Side.Hand); } }
            sw.Stop();
        }
        double perSec = sw.Elapsed.TotalMilliseconds / Math.Max(1, ticks / 10.0);
        Console.WriteLine($"{ships} v {ships} capital ships (no squadrons: fighters are Step 3), D {b.D}, {ticks / 10} battle seconds run ({b.Phase}), {sw.ElapsedMilliseconds} ms: {perSec:F2} ms per battle second");
        return 0;
    }
}
