using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Ships;
using Praedra.Core.TacticalBattle;

// `sim tactical edict [--battles N]`: why the Edict feels weak (Admiral's ask after Paul's first play, 2026-12-12). Measures only; changes no rule.
// Open neutral field, computer admirals on both sides, battle seed = field seed = row seed. Reads results, the observer view and events.
internal static class TacticalEdict
{
    private sealed record Row(string Name, string[] Coll, string[] Hand, int DamagePercent = 50);

    private static SideSetup SideOf(string[] ships, Commander c) =>
        new(new[] { new FleetSetup(ships.SelectMany(x =>
        {
            var p = x.Split(':');
            IReadOnlyList<string>? sq = null;
            if (p.Length > 2) sq = p[2].Split('+').SelectMany(k => { var q = k.Split('*'); return Enumerable.Repeat(q[0], q.Length > 1 ? int.Parse(q[1]) : 1); }).ToList();
            return Enumerable.Repeat(new ShipSetup(p[0], 1000, sq), int.Parse(p[1]));
        }).ToList(), 40) }, c);

    private sealed class M
    {
        public bool HandWin, CollWin, CollLeft, BigAlive;
        public double BigLife, Dealt, Taken, SquadDealt, FiredShare, SideShare, ArcsAvg, Turning, Stepping, InReachUnseen, InReachSeen, HitRate, EnemyHitRate,
            ShootersAvg, Seconds, BigTakenShare, BigPoolShare, CostLostC, CostLostH;
        public int ArcsMax, ShootersMax;
    }

    private static M One(Row k, ulong seed, string big)
    {
        var p = new TacticalParams { TacticalDamagePercent = k.DamagePercent };
        var data = TacticalData.Default;
        var setup = new TacticalSetup
        {
            Collective = SideOf(k.Coll, Commander.Computer), Hand = SideOf(k.Hand, Commander.Computer), Owner = null,
            FieldSeed = seed, BattleSeed = seed, DebrisPercent = 0, KeepEvents = true,
        };
        var b = TacticalBattle.Create(setup, data, p, new ComputerAdmiral(data, p, Side.Hand), new ComputerAdmiral(data, p, Side.Collective));
        b.Begin();
        var bigId = b.ObserverView().Own.Where(u => u.Side == Side.Hand && u.ClassName == big).Select(u => u.Id).Min();
        var bc = data.Class(big);
        long full = bc.Batteries.Sum(x => x.Guns * x.ShotMilli / x.Reload); // milli damage per beat with every battery firing on reload
        long bestSide = bc.Batteries.GroupBy(x => x.Arc).Max(g => g.Sum(x => x.Guns * x.ShotMilli / x.Reload));
        int reach = bc.LongestReach;
        long fired = 0; int firstShot = -1, endTick = -1;
        var lastArcFire = new Dictionary<Arc, int>();
        int arcSum = 0, arcBeats = 0, arcMax = 0, turning = 0, stepping = 0, samples = 0, unseen = 0, seenIn = 0, eGuns = 0, eHits = 0;
        int shooterSum = 0, shooterBeats = 0, shooterMax = 0;
        long takenBig = 0, takenAll = 0;
        var poolStart = b.ObserverView().Own.Where(u => u.Side == Side.Hand && !u.IsSquadron).ToDictionary(u => u.Id, u => u.HullMax + u.ShieldMax);
        bool collLeft = false;
        while (b.Phase == Phase.Running)
        {
            b.Step();
            var ev = b.DrainEvents(null);
            var shooters = new HashSet<int>();
            foreach (var e in ev)
            {
                switch (e)
                {
                    case Salvo s when s.Shooter == bigId:
                        var bat = bc.Batteries.First(x => x.Arc == s.Arc && x.Weapon == s.Weapon);
                        fired += s.Guns * bat.ShotMilli;
                        if (s.Weapon == WeaponKind.HeavyCannon) lastArcFire[s.Arc] = b.Tick;
                        break;
                    case Salvo s when s.Target == bigId:
                        eGuns += s.Guns; eHits += s.Hits; shooters.Add(s.Shooter);
                        break;
                    case Damage d when poolStart.ContainsKey(d.Target):
                        takenAll += d.ShieldLost + d.HullLost;
                        if (d.Target == bigId) takenBig += d.ShieldLost + d.HullLost;
                        break;
                    case BreakingOff bo when bo.Side == Side.Collective: collLeft = true; break;
                }
                if (e is Salvo && firstShot < 0) firstShot = b.Tick;
            }
            if (shooters.Count > 0) { shooterSum += shooters.Count; shooterBeats++; shooterMax = Math.Max(shooterMax, shooters.Count); }
            if (firstShot < 0) continue;
            var ov = b.ObserverView();
            var me = ov.Own.FirstOrDefault(u => u.Id == bigId);
            if (me == null) { if (endTick < 0) endTick = b.Tick; continue; }
            if (b.Tick % 10 == 0)
            {
                int arcs = lastArcFire.Count(kv => b.Tick - kv.Value < 200);
                arcSum += arcs; arcBeats++; arcMax = Math.Max(arcMax, arcs);
            }
            if (b.Tick % 5 != 0) continue;
            samples++;
            if (me.TurnFrom != me.TurnTo) turning++;
            if (me.StepFrom != me.StepTo) stepping++;
            var seenIds = b.View(Side.Hand).Enemies.Select(u => u.Id).ToHashSet();
            bool anyIn = false, anySeenIn = false;
            foreach (var e in ov.Own.Where(u => u.Side == Side.Collective && !u.IsSquadron))
                if (me.Tiles.Any(a => e.Tiles.Any(t => Field.Within(a, t, reach)))) { anyIn = true; if (seenIds.Contains(e.Id)) anySeenIn = true; }
            if (anyIn && !anySeenIn) unseen++;
            if (anySeenIn) seenIn++;
        }
        var r = b.Result!;
        if (endTick < 0) endTick = r.Ticks;
        var rec = r.Units.First(u => u.Id == bigId);
        double combatBeats = Math.Max(1, (endTick - Math.Max(0, firstShot)) / 10.0);
        int Lost(Side sd) => r.Units.Where(u => u.Side == sd && u.End != UnitEnd.OnField && u.End != UnitEnd.Retreated).Sum(u => data.Class(u.ClassName).Cost);
        return new M
        {
            HandWin = r.Summary.HandOutcome == BattleOutcome.Victorious, CollWin = r.Summary.CollectiveOutcome == BattleOutcome.Victorious, CollLeft = collLeft,
            BigAlive = rec.End == UnitEnd.OnField || rec.End == UnitEnd.Retreated, BigLife = rec.SecondsOnField,
            Dealt = (rec.DealtShield + rec.DealtHull) / 1000.0, Taken = (rec.TakenShield + rec.TakenHull) / 1000.0,
            SquadDealt = r.Units.Where(u => u.Side == Side.Hand && data.Class(u.ClassName).IsSquadron).Sum(u => (u.DealtShield + u.DealtHull) / 1000.0),
            FiredShare = fired / (full * combatBeats), SideShare = fired / (bestSide * combatBeats),
            ArcsAvg = arcBeats == 0 ? 0 : (double)arcSum / arcBeats, ArcsMax = arcMax,
            Turning = samples == 0 ? 0 : (double)turning / samples, Stepping = samples == 0 ? 0 : (double)stepping / samples,
            InReachUnseen = samples == 0 ? 0 : (double)unseen / samples, InReachSeen = samples == 0 ? 0 : (double)seenIn / samples,
            HitRate = rec.Shots == 0 ? 0 : (double)rec.ShotsHit / rec.Shots, EnemyHitRate = eGuns == 0 ? 0 : (double)eHits / eGuns,
            ShootersAvg = shooterBeats == 0 ? 0 : (double)shooterSum / shooterBeats, ShootersMax = shooterMax, Seconds = r.Summary.Seconds,
            BigTakenShare = takenAll == 0 ? 0 : (double)takenBig / takenAll, BigPoolShare = (double)poolStart[bigId] / poolStart.Values.Sum(),
            CostLostC = Lost(Side.Collective), CostLostH = Lost(Side.Hand),
        };
    }

    private static (int Cw, int Hw, double LostC, double LostH) Number(Row k, int n)
    {
        var ships = ShipData.LoadAll(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data", "classic"));
        var bp = new BattleParams { Ruleset = BattleRuleset.New };
        static IEnumerable<(string, int)> List(string[] xs) => xs.SelectMany(x =>
        {
            var p = x.Split(':');
            var l = new List<(string, int)> { (p[0], int.Parse(p[1])) };
            if (p.Length > 2) foreach (var q in p[2].Split('+')) { var w = q.Split('*'); l.Add((w[0], (w.Length > 1 ? int.Parse(w[1]) : 1) * int.Parse(p[1]))); }
            return l;
        }).GroupBy(t => t.Item1).Select(g => (g.Key, g.Sum(t => t.Item2)));
        int cw = 0, hw = 0; double lc = 0, lh = 0;
        for (ulong s = 1; s <= (ulong)n; s++)
        {
            var (r, units) = QuickBattle.Run(bp, ships, List(k.Coll), List(k.Hand), s, carry: true);
            if (r.CollectiveOutcome == BattleOutcome.Victorious) cw++;
            if (r.HandOutcome == BattleOutcome.Victorious) hw++;
            lc += units.Where(u => u.Side == Side.Collective && !u.Alive && !u.Left && u.Class.IsCapital).Sum(u => TacticalData.Default.Class(u.Class.Name).Cost);
            lh += units.Where(u => u.Side == Side.Hand && !u.Alive && !u.Left && u.Class.IsCapital).Sum(u => TacticalData.Default.Class(u.Class.Name).Cost);
        }
        return (cw, hw, lc / n, lh / n);
    }

    public static int Run(string[] a)
    {
        int n = 100; string only = "";
        for (int i = 0; i < a.Length; i++) { if (a[i] == "--battles") n = int.Parse(a[++i]); else if (a[i] == "--only") only = a[++i]; }
        string[] mixA = { "Rake:3", "Grudge:1", "Wasp:6" };          // 284: a gun line
        string[] mixB = { "Rake:2", "Wasp:16" };                     // 280: a swarm
        string[] barr = { "Barricade:1", "Wasp:2", "Dodger:1" };     // 282: their big ship and escort
        string[] barrSq = { "Barricade:1:Fang*10", "Wasp:2", "Dodger:1" };
        string[] mixM = { "Rake:2", "Grudge:1", "Wasp:6" };          // 224: for two Mandates
        string[] edict = { "Edict:1" }, edictSq = { "Edict:1:Sickle*6+Thresher*6" };
        string[] mand = { "Mandate:2" }, mandSq = { "Mandate:2:Sickle*3+Thresher*3" };
        var rows = new List<(Row R, string Big)>
        {
            (new Row("E1 Edict v line Rake 3 Grudge 1 Wasp 6 (284)", mixA, edict), "Edict"),
            (new Row("E2 Edict v swarm Rake 2 Wasp 16 (280)", mixB, edict), "Edict"),
            (new Row("E3 Edict v Barricade + Wasp 2 Dodger 1 (282)", barr, edict), "Edict"),
            (new Row("E1s = E1, Edict with 12 squadrons", mixA, edictSq), "Edict"),
            (new Row("E2s = E2, Edict with 12 squadrons", mixB, edictSq), "Edict"),
            (new Row("E3s = E3, both carriers full", barrSq, edictSq), "Edict"),
            (new Row("E1d = E1 at damage 100", mixA, edict, 100), "Edict"),
            (new Row("E2d = E2 at damage 100", mixB, edict, 100), "Edict"),
            (new Row("M1 Mandate 2 v Rake 2 Grudge 1 Wasp 6 (224)", mixM, mand), "Mandate"),
            (new Row("M1s = M1, Mandates with 6 squadrons each", mixM, mandSq), "Mandate"),
            (new Row("F1 fleet: Edict Decree 2 Writ 4 v Rake 4 Grudge 3 Wasp 9", new[] { "Rake:4", "Grudge:3", "Wasp:9" }, new[] { "Edict:1", "Decree:2", "Writ:4" }), "Edict"),
            (new Row("F2 fleet: Mandate 2 Decree 3 Writ 4 v same", new[] { "Rake:4", "Grudge:3", "Wasp:9" }, new[] { "Mandate:2", "Decree:3", "Writ:4" }), "Mandate"),
        };
        Console.WriteLine($"Edict check, {n} seeds a row, open neutral field, computer admirals both sides. 'big' = the Edict (Mandate in M/F2 rows: the first Mandate).");
        Console.WriteLine("| row | H win | C win | C left | big lives | big life s | median s | big dealt | big taken | squadrons dealt | dealt per cost | fired of all guns | fired of best side | heavy sides firing avg/max | turning | stepping | enemy in reach unseen | in reach seen | big hit rate | enemy hit rate on big | shooters on big avg/max | big's share of damage taken / of pool | cost lost C/H |");
        Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (row, big) in rows)
        {
            if (only != "" && !row.Name.StartsWith(only)) continue;
            var ms = Enumerable.Range(1, n).Select(s => One(row, (ulong)s, big)).ToList();
            double Avg(Func<M, double> f) => ms.Average(f);
            double med = ms.Select(m => m.Seconds).OrderBy(x => x).ElementAt(ms.Count / 2);
            int cost = TacticalData.Default.Class(big).Cost;
            Console.WriteLine($"| {row.Name} | {ms.Count(m => m.HandWin)} | {ms.Count(m => m.CollWin)} | {ms.Count(m => m.CollLeft)} | {ms.Count(m => m.BigAlive)} | {Avg(m => m.BigLife):F0} | {med:F0} | {Avg(m => m.Dealt):F0} | {Avg(m => m.Taken):F0} | {Avg(m => m.SquadDealt):F0} | {Avg(m => m.Dealt) / cost:F1} | {Avg(m => m.FiredShare):P0} | {Avg(m => m.SideShare):P0} | {Avg(m => m.ArcsAvg):F1}/{ms.Max(m => m.ArcsMax)} | {Avg(m => m.Turning):P0} | {Avg(m => m.Stepping):P0} | {Avg(m => m.InReachUnseen):P0} | {Avg(m => m.InReachSeen):P0} | {Avg(m => m.HitRate):P0} | {Avg(m => m.EnemyHitRate):P0} | {Avg(m => m.ShootersAvg):F1}/{ms.Max(m => m.ShootersMax)} | {Avg(m => m.BigTakenShare):P0} / {Avg(m => m.BigPoolShare):P0} | {Avg(m => m.CostLostC):F0}/{Avg(m => m.CostLostH):F0} |");
        }
        Console.WriteLine();
        Console.WriteLine("Number battle (today's strategic resolver, New rules, squadrons carried), same pairs:");
        Console.WriteLine("| row | H win | C win | cost lost C/H |");
        Console.WriteLine("|---|---|---|---|");
        foreach (var (row, _) in rows.Where(x => x.Item1.DamagePercent == 50))
        {
            if (only != "" && !row.Name.StartsWith(only)) continue;
            var (cw, hw, lc, lh) = Number(row, n);
            Console.WriteLine($"| {row.Name} | {hw} | {cw} | {lc:F0}/{lh:F0} |");
        }
        return 0;
    }
}
