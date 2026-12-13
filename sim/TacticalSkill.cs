using Praedra.Core.Clock;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

// `sim tactical skill`: the Admiral's skill rounds (reports 19, 20). A scripted "player policy" sits on top of the computer admiral (or replaces
// it, for the floor rows) for one side; the other side is the plain computer admiral. Wins and the cost trade, per policy, against the same
// row with no policy. Reads views only; gives only orders a player could give. Not game code: a measuring tool.
// Usage: sim tactical skill --row main|fair|cover|pin|<coll>/<hand> --policy none|scripted|nearest|rotate|pin|cover|wings-big|wings-squad|wings-hold|focus|refuse
//        [--battles N] [--hand X --coll Y --owner hand|collective|neutral --debris N]
internal static class TacticalSkill
{
    private sealed record RowDef(string Coll, string Hand, int Debris, Side? Owner);

    private static readonly Dictionary<string, RowDef> Rows = new()
    {
        ["main"] = new("Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 0, null),                        // 1.17x, Hand base about 43
        ["fair"] = new("Barricade,Rake:2,Shiv,Homeward,Wasp,Dodger,Fang:3,Swift:3,Breaker:2",
                       "Mandate:3,Decree:3,Injunction:2,Statute:2,Warrant:2,Sickle:6,Gleaner:4,Thresher:2", 8, null),  // the fair preset, 1.36x
        ["cover"] = new("Ark:2,Rake:2,Grudge:2,Wasp:2", "Mandate:2,Decree:3,Writ:4", 8, Side.Collective),           // the Hand attacks 8% debris
    };

    public static int Run(string[] a)
    {
        string row = "main", policy = "none", hand = "", coll = "", side = ""; int n = 200, debris = -1; Side? owner = null; bool ownerSet = false;
        for (int i = 0; i < a.Length; i++)
            switch (a[i])
            {
                case "--row": row = a[++i]; break;
                case "--policy": policy = a[++i]; break;
                case "--side": side = a[++i]; break;
                case "--other": OtherPolicy = a[++i]; break;
                case "--battles": n = int.Parse(a[++i]); break;
                case "--hand": hand = a[++i]; break;
                case "--coll": coll = a[++i]; break;
                case "--debris": debris = int.Parse(a[++i]); break;
                case "--owner": ownerSet = true; owner = a[++i] switch { "hand" => Side.Hand, "collective" => Side.Collective, _ => null }; break;
                default: throw new ArgumentException($"unknown option {a[i]}");
            }
        var r = Rows.TryGetValue(row, out var rd) ? rd : new RowDef("", "", 0, null);
        if (hand != "") r = r with { Hand = hand };
        if (coll != "") r = r with { Coll = coll };
        if (debris >= 0) r = r with { Debris = debris };
        if (ownerSet) r = r with { Owner = owner };
        Side ps = policy == "refuse" || side == "collective" ? Side.Collective : Side.Hand;
        int pw = 0, ow = 0, nw = 0; double lostP = 0, lostO = 0; var trade = new List<double>(); int caps = 0, pLeft = 0, oLeft = 0;
        for (int s = 1; s <= n; s++)
        {
            var (res, pl, ol) = One(r, policy, ps, (ulong)s);
            Side os = ps == Side.Hand ? Side.Collective : Side.Hand;
            bool pWin = (ps == Side.Hand ? res.Summary.HandOutcome : res.Summary.CollectiveOutcome) == BattleOutcome.Victorious;
            bool oWin = (os == Side.Hand ? res.Summary.HandOutcome : res.Summary.CollectiveOutcome) == BattleOutcome.Victorious;
            if (pWin) pw++; else if (oWin) ow++; else nw++;
            double lp = TacticalPace.CostLost(res, ps), lo = TacticalPace.CostLost(res, os);
            lostP += lp; lostO += lo; trade.Add(lo - lp);
            if (res.EndedByCap) caps++;
            if (pl) pLeft++; if (ol) oLeft++;
            if (Environment.GetEnvironmentVariable("SKILL_SEEDS") == "1") Console.WriteLine($"    seed {s}: {(pWin ? "policy" : oWin ? "other" : "none")} end {res.Ticks / 10} s ({res.Ticks} ticks, hash {res.Hash:X16}) lost policy {lp:F0} other {lo:F0}");
        }
        trade.Sort();
        Console.WriteLine($"| {row} | {policy} ({ps}) | {n} | {pw} | {ow} | {nw} | {lostO / n:F0} / {lostP / n:F0} | {trade.Average():F0} ({trade[n / 4]:F0} / {trade[n / 2]:F0} / {trade[3 * n / 4]:F0}) | {trade.Count(x => x > 0)} | {pLeft} / {oLeft} | {caps} | {Refused} {string.Join(",", Why.Select(kv => kv.Key + ":" + kv.Value))} | {Beams} | {Acts / Math.Max(1, n)} |");
        if (Environment.GetEnvironmentVariable("SKILL_VARIETY") == "1")
        {
            // pairs of battles whose opening tracks differ by more than 3 hex steps at some sample (same length prefix)
            int pairs = 0, differ = 0;
            for (int i = 0; i < Tracks.Count; i++)
                for (int j = i + 1; j < Tracks.Count; j++)
                {
                    int m = Math.Min(Tracks[i].Count, Tracks[j].Count);
                    pairs++;
                    if (Enumerable.Range(0, m).Any(k => Field.Steps(Tracks[i][k], Tracks[j][k]) > 3)) differ++;
                }
            Console.WriteLine($"    first-salvo zones: " + string.Join(", ", Zones.Select(kv => $"{kv.Key} {kv.Value}")) + $"; opening tracks differing by > 3 hexes: {differ} of {pairs} pairs ({(pairs == 0 ? 0 : differ * 100 / pairs)}%)");
        }
        if (Environment.GetEnvironmentVariable("SKILL_OPEN") == "1")
        {
            long tot = Math.Max(1, OpenHitClass.Values.Sum());
            Console.WriteLine($"    opening (first 30 s after the first shot): damage taken policy {OpenTaken[0] / 1000 / Math.Max(1, n)} / other {OpenTaken[1] / 1000 / Math.Max(1, n)} a battle; first salvo by policy {OpenFirstBy[0]}, other {OpenFirstBy[1]}; "
                + "first capital ship lost: " + string.Join(", ", OpenFirstLost.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"))
                + "; policy damage taken by class: " + string.Join(", ", OpenHitClass.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value * 100 / tot}%")));
        }
        if (Environment.GetEnvironmentVariable("SKILL_FIRST") == "1" && FirstShotAt.Count > 0)
        {
            FirstLossAt.Sort(); FirstShotAt.Sort();
            Console.WriteLine($"    first capital ship lost: policy side {FirstLoss[0]}, other {FirstLoss[1]}; median first loss {(FirstLossAt.Count > 0 ? FirstLossAt[FirstLossAt.Count / 2] : -1)} s, median first shot {FirstShotAt[FirstShotAt.Count / 2]} s");
        }
        if (Environment.GetEnvironmentVariable("SKILL_SHIPS") == "1")
        {
            Console.WriteLine($"    capital ships lost a battle: policy side {ShipsLost[0] / (double)n:F2}, other {ShipsLost[1] / (double)n:F2}; policy side's leaves: " + string.Join(", ", Leaves.Select(kv => kv.Key + " " + kv.Value)));
            var rl = RaidLen.OrderBy(x => x).ToList();
            Console.WriteLine($"    OUTCOME policy side: wins by cost {WinsByCost}, field held {FieldHeld}; " + string.Join(", ", Outcomes.Select(kv => kv.Key + " " + kv.Value)));
            Console.WriteLine($"    MARKS: something destroyed {SomethingDies}, Collective left having lost nothing {CollUnhurt} (after fire, nobody lost anything {CollUnhurtNobody})");
            string Q(List<int> l) { if (l.Count == 0) return "-"; var o = l.OrderBy(x => x).ToList(); return $"{o[o.Count / 4]}/{o[o.Count / 2]}/{o[3 * o.Count / 4]}"; }
            int Med(List<int> l) { if (l.Count == 0) return -1; var o = l.OrderBy(x => x).ToList(); return o[o.Count / 2]; }
            Console.WriteLine($"    LEAD: Collective leave cases: " + string.Join(", ", CollLeaves.Select(kv => kv.Key + " " + kv.Value)) + $"; battle median {Med(BattleLen)} s, from first shot median {Med(FightLen)} s; one-kill raids {OneKillRaids}; Collective ships destroyed in battles it left: before its leave order {CollDeadBeforeLeave}, after {CollDeadAfterLeave} (s after the order: {Q(DieAfterLeave)}); Hand pushed out {HandPushedOut}" + (HullAtLeaveDied.Count + HullAtLeaveLived.Count > 0 ? $"; hull % at the order: died after {HullAtLeaveDied.Count} ({Q(HullAtLeaveDied)}), got out {HullAtLeaveLived.Count} ({Q(HullAtLeaveLived)})" : ""));
            Console.WriteLine($"    Collective raids {rl.Count}: with a hit {RaidHit}; from the first shot median {(rl.Count == 0 ? 0 : rl[rl.Count / 2])} s; Collective break-offs: " + string.Join(", ", CollEnds.Select(kv => kv.Key + " " + kv.Value)));
        }
        if (Environment.GetEnvironmentVariable("SKILL_ORDERS") == "1")
            for (int k = 0; k < 2; k++)
                Console.WriteLine($"    {(k == 0 ? "policy side" : "other side")}: capital salvoes {Salvoes[k] / n} a battle; dealt hull {DealtH[k] / n / 1000} shield {DealtS[k] / n / 1000}; orders a battle " + string.Join(", ", OrderCount[k].Select(kv => $"{kv.Key} {kv.Value / (double)n:F0}")));
        return 0;
    }

    public static void Header() =>
        Console.WriteLine("| row | policy (side) | n | policy side wins | other wins | none | cost lost other / policy side | trade mean (quartiles) | policy side ahead in cost | left policy/other | caps |");

    private static int Refused, Beams;
    /// <summary>Env SKILL_ASET: ComputerAdmiralParams for the policy side's admiral only (e.g. HandLeaveRatio=0: it never leaves).</summary>
    private static readonly int[] FirstLoss = new int[2], OpenFirstBy = new int[2];
    private static readonly long[] OpenTaken = new long[2];
    private static readonly SortedDictionary<string, int> OpenFirstLost = new();
    private static readonly SortedDictionary<string, long> OpenHitClass = new();
    private static readonly List<int> FirstLossAt = new(), FirstShotAt = new();
    private static readonly ComputerAdmiralParams? Aset = Environment.GetEnvironmentVariable("SKILL_ASET") is { Length: > 0 } x ? TacticalPace.With(new ComputerAdmiralParams(), x) : null;
    /// <summary>Env SKILL_OASET: ComputerAdmiralParams for the other side's computer admiral.</summary>
    private static readonly ComputerAdmiralParams? OAset = Environment.GetEnvironmentVariable("SKILL_OASET") is { Length: > 0 } y ? TacticalPace.With(new ComputerAdmiralParams(), y) : null;
    private static readonly SortedDictionary<string, int> Why = new(StringComparer.Ordinal);
    private static readonly SortedDictionary<string, int> Leaves = new(StringComparer.Ordinal);
    private static readonly long[] ShipsLost = new long[2];
    private static readonly List<int> RaidLen = new();
    private static int RaidHit, WinsByCost, FieldHeld, SomethingDies, CollUnhurt, CollUnhurtNobody;
    // LeadLeave measures (Admiral on the QA r362 mirrors): the Collective admiral's leave case; battle length and length from the first shot;
    // one-kill raids = the Collective leaves after a hit having destroyed exactly one Hand capital ship and lost none, and how soon after that kill
    private static readonly SortedDictionary<string, int> CollLeaves = new(StringComparer.Ordinal);
    private static readonly List<int> BattleLen = new(), FightLen = new(), KillToLeave = new(), DieAfterLeave = new(), HullAtLeaveDied = new(), HullAtLeaveLived = new();
    private static int OneKillRaids, CollDeadBeforeLeave, CollDeadAfterLeave, HandPushedOut;
    private static readonly SortedDictionary<string, int> Outcomes = new(StringComparer.Ordinal);
    private static readonly SortedDictionary<string, int> CollEnds = new(StringComparer.Ordinal);
    private static readonly List<List<Tile>> Tracks = new();
    private static readonly SortedDictionary<string, int> Zones = new(StringComparer.Ordinal);

    private static string OtherPolicy = "none";
    private static readonly long[] Salvoes = new long[2], DealtH = new long[2], DealtS = new long[2];
    private static readonly SortedDictionary<string, long>[] OrderCount = { new(StringComparer.Ordinal), new(StringComparer.Ordinal) };

    /// <summary>Counts the orders an admiral gives, by kind (index 0 = the policy side).</summary>
    private sealed class Counting : ITacticalAdmiral
    {
        private readonly ITacticalAdmiral _a; private readonly int _i;
        public Counting(ITacticalAdmiral a, int i) { _a = a; _i = i; }
        private sealed class S : IOrderSink
        {
            private readonly IOrderSink _s; private readonly int _i;
            public S(IOrderSink s, int i) { _s = s; _i = i; }
            private static bool Trace => Counting.Trace;
            public int Tick;
            public void Submit(TacticalOrder o)
            {
                var k = o.GetType().Name.Replace("Order", ""); OrderCount[_i][k] = OrderCount[_i].GetValueOrDefault(k) + 1;
                if (_i == 0 && Trace) Console.WriteLine($"      t{Tick} {k} [{string.Join(",", o.Units)}] " + o switch { AttackOrder at => "-> " + at.Target, MoveOrder m => string.Join(";", m.Waypoints) + " f" + m.Facing, _ => "" });
                _s.Submit(o);
            }
        }
        public static bool Trace;
        public void Think(SideView view, IOrderSink orders) => _a.Think(view, new S(orders, _i) { Tick = view.Tick });
        void ITacticalAdmiral.Attach(IAdmiralContext context) => _a.Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => _a.Deploy(view, new S(orders, _i));
    }

    private static (ITacticalAdmiral A, IComputerAdmiral? Inner) Make(string policy, Side side, ComputerAdmiralParams? aset, TacticalData data, TacticalParams p)
    {
        // "focus@v2": a player policy on top of version 2 (Step 7 re-measure: what can a player still add); plain names wrap version 1 (report 20)
        bool onV2 = policy.EndsWith("@v2", StringComparison.Ordinal);
        if (onV2) policy = policy[..^3];
        switch (policy)
        {
            case "none": { var c = new ComputerAdmiralV1(data, p, side, aset); return (c, c); }
            case "v1": { var c = new ComputerAdmiralV1(data, p, side, aset); return (c, c); }
            case "computer": return (new ComputerAdmiral(data, p, side, aset), null);
            case "scripted": return (new ScriptedAdmiral(data, p), null);
            case "nearest": return (new Nearest(), null);
            case "idle": return (new Idle(), null);
            case "move90": return (new MoveOnce(900), null);
            case "one75": return (new OneShip(750), null);
            case "v3": return (new V3(data, p, false), null);
            case "v3w": return (new V3(data, p, true), null);
        }
        IComputerAdmiral inner = onV2 ? new ComputerAdmiral(data, p, side, aset) : new ComputerAdmiralV1(data, p, side, aset);
        Policy pol = policy switch
        {
            "rotate" => new Rotate(), "aggressive" => new Aggro(), "scrwings" => new ScrWings(), "scrfight" => new ScrFight(false), "nrfight" => new NrFight(), "v2" => new V2(), "scrfight-lv" => new ScrFight(true), "pin" => new Pin(), "cover" => new Cover(), "focus" => new Focus(), "refuse" => new Refuse(),
            "wings-big" => new Wings(0), "wings-squad" => new Wings(1), "wings-hold" => new Wings(2),
            _ => throw new ArgumentException($"unknown policy {policy}"),
        };
        pol.Init(inner, data, p, side);
        return (new PolicyAdmiral(pol), inner);
    }

    private static (TacticalResult R, bool PLeft, bool OLeft) One(RowDef r, string policy, Side ps, ulong seed)
    {
        Counting.Trace = Environment.GetEnvironmentVariable("SKILL_TRACE") == seed.ToString();
        var data = TacticalData.Default; var p = TacticalPace.With(new TacticalParams(), Environment.GetEnvironmentVariable("SKILL_SET"));
        var setup = new TacticalSetup
        {
            Diameter = Environment.GetEnvironmentVariable("SKILL_D") is { Length: > 0 } dd ? int.Parse(dd) : 0, // field size sweep (report 22)
            Collective = TacticalPace.SideOf(r.Coll, Commander.Computer), Hand = TacticalPace.SideOf(r.Hand, Commander.Computer), Owner = r.Owner,
            FieldSeed = Environment.GetEnvironmentVariable("SKILL_FIELD") is string fs ? ulong.Parse(fs) : seed, BattleSeed = seed, DebrisPercent = r.Debris, KeepEvents = true,
        };
        Side os = ps == Side.Hand ? Side.Collective : Side.Hand;
        var (pa0, inner) = policy == "film" ? (new FilmOne(seed), null) : Make(policy, ps, Aset, data, p);
        var (other0, _) = Make(OtherPolicy, os, OAset, data, p);
        ITacticalAdmiral pa = new Counting(pa0, 0), other = new Counting(other0, 1);
        var b = ps == Side.Hand ? TacticalBattle.Create(setup, data, p, pa, other) : TacticalBattle.Create(setup, data, p, other, pa);
        TacticalResult res;
        if (Environment.GetEnvironmentVariable("SKILL_VARIETY") == "1")
        {
            // opening variety (Admiral on #609): the policy side's capital-ship mean every 5 s for the first 60 s, and where the first salvo falls
            var track = new List<Tile>(); Tile? zone = null;
            b.Begin();
            while (b.Phase == Phase.Running)
            {
                b.Step();
                var ov = b.ObserverView();
                if (b.Tick % 50 == 0 && b.Tick <= 600)
                {
                    var caps = ov.Own.Where(u => u.Side == ps && !u.IsSquadron).ToList();
                    if (caps.Count > 0) track.Add(new Tile((int)caps.Average(u => (double)u.Anchor.X), (int)caps.Average(u => (double)u.Anchor.Y)));
                }
                if (zone == null)
                    foreach (var sv in b.DrainEvents(null).OfType<Salvo>())
                    {
                        var sh = ov.Own.FirstOrDefault(u => u.Id == sv.Shooter); var tg = ov.Own.FirstOrDefault(u => u.Id == sv.Target);
                        if (sh == null || tg == null) continue;
                        zone = new Tile((sh.Anchor.X + tg.Anchor.X) / 2, (sh.Anchor.Y + tg.Anchor.Y) / 2);
                        break;
                    }
            }
            res = b.Result!;
            Tracks.Add(track);
            int R = res.D / 2;
            string z = zone is not Tile zt ? "none" : Field.Steps(zt, new Tile(0, 0)) * 3 <= R ? "centre" : Dirs.AsCompass[Dirs.Toward(new Tile(0, 0), zt)].ToString();
            Zones[z] = Zones.GetValueOrDefault(z) + 1;
        }
        else if (pa0 is FilmOne fo && fo.Spec is string[] sp)
        {
            // the film's order goes in at its exact tick, not on an admiral's beat (the engine applies it at the start of that tick)
            b.Begin();
            int at = int.Parse(sp[1]);
            while (b.Phase == Phase.Running) { if (b.Tick == at) fo.Give(b, ps); b.Step(); }
            res = b.Result!;
        }
        else if (Environment.GetEnvironmentVariable("SKILL_LEAVEHULL") == "1")
        {
            // hull share of each Collective capital ship at its admiral's leave order (does the leave doom it, or was it dying already?)
            var ca0 = (ps == Side.Collective ? pa0 : other0) as IComputerAdmiral; Dictionary<int, int>? snap = null;
            b.Begin();
            while (b.Phase == Phase.Running)
            {
                b.Step();
                if (snap == null && ca0 != null && ca0.Left != LeaveCase.None)
                    snap = b.ObserverView().Own.Where(u => u.Side == Side.Collective && !u.IsSquadron).ToDictionary(u => u.Id, u => (int)(u.Hull * 100 / Math.Max(1, u.HullMax)));
            }
            res = b.Result!;
            if (snap != null)
                foreach (var u in res.Units.Where(u => u.Side == Side.Collective && snap.ContainsKey(u.Id)))
                    (u.End == UnitEnd.Destroyed ? HullAtLeaveDied : HullAtLeaveLived).Add(snap[u.Id]);
        }
        else res = b.Run();
        var ev = b.DrainEvents(ps);
        var all = b.DrainEvents(null).ToList();
        if (Environment.GetEnvironmentVariable("SKILL_OPEN") == "1" && res.FirstShotTick >= 0) // the opening exchange (report 23 dissection)
        {
            int f0 = res.FirstShotTick;
            var cap = res.Units.Where(x => !data.Class(x.ClassName).IsSquadron).ToDictionary(x => x.Id);
            long[] dmg = new long[2]; // damage taken by each side's capital ships in the first 30 s after the first shot (policy side 0)
            foreach (var d in all.OfType<Damage>().Where(d => d.Tick <= f0 + 300 && cap.ContainsKey(d.Target)))
                dmg[cap[d.Target].Side == ps ? 0 : 1] += d.ShieldLost + d.HullLost;
            OpenTaken[0] += dmg[0]; OpenTaken[1] += dmg[1];
            var s0 = all.OfType<Salvo>().FirstOrDefault(x => x.Shooter >= 0);
            if (s0 != null) { if (res.Units[s0.Shooter].Side == ps) OpenFirstBy[0]++; else OpenFirstBy[1]++; }
            var first = res.Units.Where(x => x.End == UnitEnd.Destroyed && cap.ContainsKey(x.Id)).OrderBy(x => x.SecondsOnField).ThenBy(x => x.Id).FirstOrDefault();
            if (first != null) { string k = (first.Side == ps ? "policy " : "other ") + first.ClassName; OpenFirstLost[k] = OpenFirstLost.GetValueOrDefault(k) + 1; }
            // the policy side's ships the enemy hit in the first 30 s: which classes took the fire
            foreach (var d in all.OfType<Damage>().Where(d => d.Tick <= f0 + 300 && cap.ContainsKey(d.Target) && cap[d.Target].Side == ps))
                OpenHitClass[cap[d.Target].ClassName] = OpenHitClass.GetValueOrDefault(cap[d.Target].ClassName) + d.ShieldLost + d.HullLost;
        }
        if (Environment.GetEnvironmentVariable("SKILL_FIRST") == "1") // who loses the first capital ship, and when (report 22: why the main row flips)
        {
            var first = res.Units.Where(x => x.End == UnitEnd.Destroyed && !data.Class(x.ClassName).IsSquadron).OrderBy(x => x.SecondsOnField).ThenBy(x => x.Id).FirstOrDefault();
            if (first != null) { FirstLoss[first.Side == ps ? 0 : 1]++; FirstLossAt.Add(first.SecondsOnField); }
            FirstShotAt.Add(res.FirstShotTick / 10);
        }
        if (Environment.GetEnvironmentVariable("SKILL_COVER") == "1") // seeds where a rearguard covers a withdrawal (for the screen's film)
            foreach (var cw in ev.OfType<CoveringWithdrawal>()) Console.WriteLine($"    seed {seed}: {res.Units[cw.Unit].ClassName} {cw.Unit} covers the withdrawal at {cw.Tick / 10} s, end {res.Ticks / 10} s, its end {res.Units[cw.Unit].End}");
        Refused += ev.OfType<Praedra.Core.TacticalBattle.OrderRejected>().Count();
        foreach (var g in ev.OfType<Praedra.Core.TacticalBattle.OrderRejected>().GroupBy(x => x.Reason)) Why[g.Key] = Why.GetValueOrDefault(g.Key) + g.Count();
        Beams += b.DrainEvents(os).OfType<HoldBeamOn>().Count();
        foreach (var u in res.Units) { int k = u.Side == ps ? 0 : 1; DealtH[k] += u.DealtHull; DealtS[k] += u.DealtShield; }
        foreach (var sv in all.OfType<Salvo>())
            if (sv.Shooter >= 0) { var sh = res.Units[sv.Shooter]; if (!data.Class(sh.ClassName).IsSquadron) Salvoes[sh.Side == ps ? 0 : 1]++; }
        string why = pa0 is IComputerAdmiral c2 ? c2.Left.ToString() : inner?.Left.ToString() ?? "";
        if (why != "") Leaves[why] = Leaves.GetValueOrDefault(why) + 1;
        foreach (var u in res.Units) if (u.End == UnitEnd.Destroyed && !data.Class(u.ClassName).IsSquadron) ShipsLost[u.Side == ps ? 0 : 1]++;
        // the Collective's raids (report 23 appendix): broke off after contact; hit = it named a ship destroyed or crippled; length from the first shot
        if (res.BreakOff[(int)Side.Collective] is BreakOffReason.AfterHit or BreakOffReason.Late or BreakOffReason.Beaten && res.FirstShotTick >= 0)
        { RaidLen.Add((res.Ticks - res.FirstShotTick) / 10); if (res.BreakOffHit[(int)Side.Collective] >= 0) RaidHit++; }
        { var bo = res.BreakOff[(int)Side.Collective].ToString(); CollEnds[bo] = CollEnds.GetValueOrDefault(bo) + 1; }
        {
            var ca = (ps == Side.Collective ? pa0 : other0) as IComputerAdmiral;
            if (ca != null) { var lc = ca.Left.ToString(); CollLeaves[lc] = CollLeaves.GetValueOrDefault(lc) + 1; }
            BattleLen.Add(res.Ticks / 10); if (res.FirstShotTick >= 0) FightLen.Add((res.Ticks - res.FirstShotTick) / 10);
            var handDead = res.Units.Where(u => u.Side == Side.Hand && u.End == UnitEnd.Destroyed && !data.Class(u.ClassName).IsSquadron).ToList();
            bool collDead = res.Units.Any(u => u.Side == Side.Collective && u.End == UnitEnd.Destroyed && !data.Class(u.ClassName).IsSquadron);
            if (res.Units.Any(u => u.Side == Side.Hand && u.End == UnitEnd.ForcedOut && !data.Class(u.ClassName).IsSquadron)) HandPushedOut++;
            if (ca != null && ca.Left != LeaveCase.None)
                foreach (var u in res.Units.Where(u => u.Side == Side.Collective && u.End == UnitEnd.Destroyed && !data.Class(u.ClassName).IsSquadron))
                    if (u.SecondsOnField * 10 > ca.LeaveTick) { CollDeadAfterLeave++; DieAfterLeave.Add(u.SecondsOnField - ca.LeaveTick / 10); } else CollDeadBeforeLeave++;
            if (res.BreakOff[(int)Side.Collective] == BreakOffReason.AfterHit && handDead.Count == 1 && !collDead)
            { OneKillRaids++; if (ca != null && ca.LeaveTick >= 0) KillToLeave.Add(ca.LeaveTick / 10 - handDead[0].SecondsOnField); }
        }
        // the Admiral's outcome by cost (T120): the policy side's class, and whether it held the field
        { var oc = res.Outcome[(int)ps]; Outcomes[oc.ToString()] = Outcomes.GetValueOrDefault(oc.ToString()) + 1; if (oc.IsWin()) WinsByCost++;
          if (oc is TacticalOutcome.Victory or TacticalOutcome.CostlyVictory or TacticalOutcome.EnemyDrivenOff or TacticalOutcome.EnemyWithdrew or TacticalOutcome.EnemyWithdrewWinningExchange or TacticalOutcome.EnemyRefused) FieldHeld++; }
        bool Left(Side sd) => res.Units.Any(u => u.Side == sd && u.End == UnitEnd.Retreated && !data.Class(u.ClassName).IsSquadron);
        // the Admiral's First battle marks (2026-12-13): something destroyed on either side; the Collective leaves having lost nothing (and of
        // those, after fire was exchanged with nobody losing anything)
        { long lh = res.CostLost[(int)Side.Hand], lc = res.CostLost[(int)Side.Collective];
          if (lh + lc > 0) SomethingDies++;
          if (Left(Side.Collective) && lc == 0) { CollUnhurt++; if (res.FirstShotTick >= 0 && lh == 0) CollUnhurtNobody++; } }
        return (res, Left(ps), Left(os));
    }

    // ------------------------------------------------------------------ helpers

    private static bool Armed(UnitView u, TacticalData d) => d.Class(u.ClassName).HasWeapon && !(u.Hits is { Count: > 1 } h && h[1] >= 4);
    private static bool Moves(UnitView u, TacticalData d) =>
        u.HeldBy == -1 && (u.Hits is not { Count: > 3 } h || d.Class(u.ClassName).Sublight * (4 - Math.Min(h[3], 4)) / 4 > 0);
    private static int Dist(UnitView a, IReadOnlyList<Tile> b) => a.Tiles.Min(t => b.Min(x => Field.Steps(t, x)));
    private static Tile Mean(IEnumerable<UnitView> us)
    {
        var l = us.ToList();
        if (l.Count == 0) return new Tile(0, 0);
        return new Tile((int)Math.Round(l.Average(u => (double)u.Anchor.X)), (int)Math.Round(l.Average(u => (double)u.Anchor.Y)));
    }

    /// <summary>A sink that drops the inner admiral's orders for units the policy controls this beat (orders for other units pass).</summary>
    private sealed class FilterSink : IOrderSink
    {
        private readonly IOrderSink _s; private readonly Policy _p;
        public FilterSink(IOrderSink s, Policy p) { _s = s; _p = p; }
        public void Submit(TacticalOrder o)
        {
            var o2 = _p.Filter(o);
            if (o2 == null) return;
            if (o2.Units.Count == 0 && o2 is not BreakOffOrder) return;
            _s.Submit(o2);
        }
    }

    private sealed class CountSink : IOrderSink
    {
        private readonly IOrderSink _s; public CountSink(IOrderSink s) { _s = s; }
        public void Submit(TacticalOrder o) { Acts++; _s.Submit(o); }
    }
    private static int Acts;

    private sealed class PolicyAdmiral : ITacticalAdmiral
    {
        private readonly Policy _p;
        public PolicyAdmiral(Policy p) { _p = p; }
        public void Think(SideView view, IOrderSink orders)
        {
            _p.V = view;
            bool on = _p.Inner.Left == LeaveCase.None;
            if (on) _p.Before(view); else _p.Held.Clear();
            _p.Inner.Think(view, new FilterSink(orders, _p));
            if (on) _p.After(view, new CountSink(orders));
        }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => ((ITacticalAdmiral)_p.Inner).Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => ((ITacticalAdmiral)_p.Inner).Deploy(view, orders);
    }

    private abstract class Policy
    {
        public IComputerAdmiral Inner = null!; public TacticalData D = null!; public TacticalMath M = null!; public TacticalParams P = null!; public Side S;
        public SideView V = null!;
        /// <summary>Units the policy controls now: the inner admiral's orders for them are dropped.</summary>
        public readonly HashSet<int> Held = new();
        public void Init(IComputerAdmiral inner, TacticalData d, TacticalParams p, Side s) { Inner = inner; D = d; P = p; M = new TacticalMath(d, p); S = s; }
        public virtual void Before(SideView v) { }
        public virtual void After(SideView v, IOrderSink sink) { }
        public virtual TacticalOrder? Filter(TacticalOrder o)
        {
            if (Held.Count == 0 || o.Units.Count == 0) return o;
            var keep = o.Units.Where(id => !Held.Contains(id)).ToList();
            if (keep.Count == o.Units.Count) return o;
            if (keep.Count == 0) return null;
            return o switch
            {
                MoveOrder m => m with { Units = keep }, AttackOrder at => at with { Units = keep }, StopOrder st => st with { Units = keep },
                RetreatOrder => o, DefendOrder df => df with { Units = keep }, SetBehaviourOrder sb => sb with { Units = keep }, _ => o,
            };
        }
        protected bool CanHurt(UnitView u, UnitView e) => M.PerBattery(D.Class(u.ClassName), D.Class(e.ClassName), e.Shield > 0).Any(x => x > 0);
        protected static void Attack(IOrderSink sink, UnitView u, int target)
        {
            if (u.Order == OrderKind.Attack && u.OrderTarget == target) return;
            sink.Submit(new AttackOrder(new[] { u.Id }, target));
        }
        protected static void MoveTo(IOrderSink sink, UnitView u, Tile t)
        {
            if (u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == t) return;
            if (u.Anchor == t) return;
            sink.Submit(new MoveOrder(new[] { u.Id }, new[] { t }));
        }
        protected List<UnitView> Caps(SideView v) => v.Own.Where(u => !u.IsSquadron && u.Order != OrderKind.Retreat).ToList();
        protected List<UnitView> SeenCaps(SideView v) => v.Enemies.Where(e => !e.IsSquadron).ToList();
        /// <summary>The open tile nearest `want` outside every seen enemy's longest reach (plus margin); null if none.</summary>
        protected Tile? SafeTile(SideView v, UnitView u, Tile want, int margin)
        {
            var seen = SeenCaps(v);
            var debris = new HashSet<Tile>(v.KnownDebris);
            var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && o.Id != u.Id).SelectMany(o => o.Tiles));
            int R = v.D / 2 - 1;
            Tile? best = null; long bd = long.MaxValue;
            foreach (var t in Field.DiscTiles(R))
            {
                if (debris.Contains(t) || taken.Contains(t)) continue;
                if (seen.Any(e => e.Tiles.Min(x => Field.Steps(x, t)) <= Math.Max(1, D.Class(e.ClassName).LongestReach) + margin)) continue;
                long dd = Field.Dist2(t, want);
                if (dd < bd) { bd = dd; best = t; }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ new-player floors (Admiral 2026-12-13, permanent rows): a player who gives
    // no order at all ("idle"), and one who gives ONE move order at 1:30 and then watches ("move90"): all capital ships to the nearest seen enemy
    // capital ship, else its marker, else the field's centre. Both play on the default behaviour (Defensive, with self-defence).

    private sealed class Idle : ITacticalAdmiral
    {
        public void Think(SideView v, IOrderSink sink) { }
    }

    // the screen's filmed one-order play (Admiral 2026-12-13, film-strips/first-battle-seeds-v2/replay): per seed one order, exactly as the
    // engine's order log has it: SKILL_FILM="seed:tick:unit:A:target;seed:tick:unit:M:x,y;..." (no entry for a seed = no order)
    private sealed class FilmOne : ITacticalAdmiral
    {
        public readonly string[]? Spec;
        public FilmOne(ulong seed) => Spec = (Environment.GetEnvironmentVariable("SKILL_FILM") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split(':')).FirstOrDefault(x => x[0] == seed.ToString());
        public void Think(SideView v, IOrderSink sink) { } // the order is given by the run loop at its exact tick
        public void Give(TacticalBattle b, Side side)
        {
            int u = int.Parse(Spec![2]);
            if (Spec[3] == "A") b.Submit(side, new AttackOrder(new[] { u }, int.Parse(Spec[4])));
            else { var xy = Spec[4].Split(','); b.Submit(side, new MoveOrder(new[] { u }, new[] { new Tile(int.Parse(xy[0]), int.Parse(xy[1])) })); }
        }
    }

    // the screen's filmed play as a permanent row (Admiral 2026-12-13): at 1:15 the own capital ship nearest the fleet's middle attacks the enemy
    // nearest it that is seen; with none seen it moves 5 steps toward the field's centre; then nothing
    private sealed class OneShip : ITacticalAdmiral
    {
        private readonly int _at; private bool _done;
        public OneShip(int at) => _at = at;
        public void Think(SideView v, IOrderSink sink)
        {
            if (_done || v.Tick < _at) return;
            _done = true;
            var own = v.Own.Where(u => !u.IsSquadron && u.Order != OrderKind.Retreat).ToList();
            if (own.Count == 0) return;
            var c = Mean(own);
            var u = own.OrderBy(x => Field.Dist2(x.Anchor, c)).ThenBy(x => x.Id).First();
            var e = v.Enemies.Where(x => !x.IsSquadron).OrderBy(x => Field.Steps(x.Anchor, u.Anchor)).ThenBy(x => x.Id).FirstOrDefault();
            if (e != null) { sink.Submit(new AttackOrder(new[] { u.Id }, e.Id)); return; }
            var to = Enumerable.Range(-6, 13).SelectMany(dx => Enumerable.Range(-6, 13).Select(dy => new Tile(u.Anchor.X + dx, u.Anchor.Y + dy)))
                .Where(t => Field.Steps(u.Anchor, t) == 5).OrderBy(t => Field.Steps(t, new Tile(0, 0))).ThenBy(t => t.X).ThenBy(t => t.Y).First();
            sink.Submit(new MoveOrder(new[] { u.Id }, new[] { to }));
        }
    }

    private sealed class MoveOnce : ITacticalAdmiral
    {
        private readonly int _at; private bool _done;
        public MoveOnce(int at) => _at = at;
        public void Think(SideView v, IOrderSink sink)
        {
            if (_done || v.Tick < _at) return;
            _done = true;
            var own = v.Own.Where(u => !u.IsSquadron && u.Order != OrderKind.Retreat).ToList();
            if (own.Count == 0) return;
            var c = Mean(own);
            var to = v.Enemies.Where(e => !e.IsSquadron).Select(e => e.Anchor).Concat(v.Markers.Where(m => !D_.Class(m.ClassName).IsSquadron).Select(m => m.Anchor))
                .OrderBy(t => Field.Dist2(t, c)).ThenBy(t => t.X).ThenBy(t => t.Y).DefaultIfEmpty(new Tile(0, 0)).First();
            sink.Submit(new MoveOrder(own.Select(u => u.Id).ToList(), new[] { to }));
        }
        private static readonly TacticalData D_ = TacticalData.Default;
    }

    // ------------------------------------------------------------------ floor: select all, attack the enemy nearest the fleet

    private sealed class Nearest : ITacticalAdmiral
    {
        public void Think(SideView v, IOrderSink sink)
        {
            var own = v.Own.Where(u => u.Order != OrderKind.Retreat && !(u.IsSquadron && u.Docked)).ToList();
            if (own.Count == 0) return;
            var c = Mean(own.Where(u => !u.IsSquadron));
            var targets = v.Enemies.Where(e => !e.IsSquadron).Select(e => (e.Id, T: e.Anchor)).Concat(v.Markers.Where(m => !D_.Class(m.ClassName).IsSquadron).Select(m => (m.Id, T: m.Anchor))).ToList();
            if (targets.Count == 0)
            {
                // nobody known: all move on the field's centre (the attacker's plain search)
                var go = own.Where(u => !u.IsSquadron && !(u.Order == OrderKind.Move) && u.Anchor != new Tile(0, 0)).ToList();
                if (go.Count > 0) sink.Submit(new MoveOrder(go.Select(u => u.Id).ToList(), new[] { new Tile(0, 0) }));
                return;
            }
            int t = targets.OrderBy(x => Field.Dist2(x.T, c)).ThenBy(x => x.Id).First().Id;
            var ids = own.Where(u => D_.Class(u.ClassName).HasWeapon && !(u.Order == OrderKind.Attack && u.OrderTarget == t)).Select(u => u.Id).ToList();
            if (ids.Count > 0) sink.Submit(new AttackOrder(ids, t));
        }
        private static readonly TacticalData D_ = TacticalData.Default;
    }

    // ------------------------------------------------------------------ the scripted admiral's behaviour on the computer admiral: Aggressive, not Defensive

    private sealed class Aggro : Policy
    {
        private bool _set;
        public override TacticalOrder? Filter(TacticalOrder o) => o is SetBehaviourOrder ? null : base.Filter(o);
        public override void After(SideView v, IOrderSink sink)
        {
            if (_set || v.Own.Count == 0) return;
            _set = true;
            sink.Submit(new SetBehaviourOrder(v.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive));
        }
    }

    // ------------------------------------------------------------------ dissection: the scripted admiral's wings on the computer admiral
    // each wing attacks the nearest enemy squadron within ScriptedWingGuardTiles of own capital ships, else the line's focus (the target most own
    // capital ships attack); with neither, the computer admiral keeps it

    private sealed class ScrWings : Policy
    {
        private readonly Dictionary<int, int> _t = new();
        public override void Before(SideView v)
        {
            Held.Clear(); _t.Clear();
            var own = v.Own.Where(u => !u.IsSquadron).ToList();
            var squads = v.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Recall).ToList();
            if (squads.Count == 0) return;
            long g = P.ScriptedWingGuardTiles;
            var threats = v.Enemies.Where(e => e.IsSquadron && own.Any(c => c.Tiles.Any(t => Field.Steps(t, e.Anchor) <= g))).ToList();
            int focus = own.Where(u => u.Order == OrderKind.Attack && v.Enemies.Any(e => e.Id == u.OrderTarget && !e.IsSquadron))
                .GroupBy(u => u.OrderTarget).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).Select(x => x.Key).DefaultIfEmpty(-1).First();
            foreach (var wing in squads.GroupBy(q => q.Wing).OrderBy(w => w.Key))
            {
                var lead = wing.OrderBy(q => q.Id).First();
                int target = threats.OrderBy(e => Field.Dist2(lead.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(-1).First();
                if (target < 0) target = focus;
                if (target < 0) continue;
                foreach (var q in wing) { Held.Add(q.Id); _t[q.Id] = target; }
            }
        }
        public override void After(SideView v, IOrderSink sink)
        {
            foreach (var q in v.Own.Where(q => _t.ContainsKey(q.Id))) Attack(sink, q, _t[q.Id]);
        }
    }

    // ------------------------------------------------------------------ dissection: the computer admiral until first contact, the scripted admiral after it
    // (keepLeave: the computer admiral's leave rules still decide when to go; the scripted admiral's own retreat is dropped)

    private sealed class ScrFight : Policy
    {
        private readonly bool _keepLeave; private ScriptedAdmiral? _sa; private bool _contact;
        public ScrFight(bool keepLeave) { _keepLeave = keepLeave; }
        public override void Before(SideView v)
        {
            Held.Clear();
            if (!_contact && v.Enemies.Any(e => !e.IsSquadron)) { _contact = true; _sa = new ScriptedAdmiral(D, P); }
            if (_contact) foreach (var u in v.Own) Held.Add(u.Id);
        }
        public override TacticalOrder? Filter(TacticalOrder o)
        {
            if (_contact && (o is SetBehaviourOrder || o is LaunchOrder || o is RecallOrder || o is InterdictionOrder || o is HoldBeamOrder)) return null;
            return base.Filter(o);
        }
        private sealed class NoRetreat : IOrderSink
        {
            private readonly IOrderSink _s; public NoRetreat(IOrderSink s) { _s = s; }
            public void Submit(TacticalOrder o) { if (o is RetreatOrder or RecallOrder) return; _s.Submit(o); }
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (_sa != null) _sa.Think(v, _keepLeave ? new NoRetreat(sink) : sink);
        }
    }

    // ------------------------------------------------------------------ dissection: the computer admiral until first contact, then "select all,
    // attack the enemy nearest the fleet" (a ship that cannot hurt it takes the nearest it can hurt); squadrons out go with the line

    private sealed class NrFight : Policy
    {
        private bool _contact;
        public override void Before(SideView v)
        {
            Held.Clear();
            if (!_contact && v.Enemies.Any(e => !e.IsSquadron)) _contact = true;
            if (_contact) foreach (var u in v.Own.Where(u => u.Order != OrderKind.Retreat)) Held.Add(u.Id);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (!_contact) return;
            var own = v.Own.Where(u => Held.Contains(u.Id) && !(u.IsSquadron && u.Docked)).ToList();
            var caps = own.Where(u => !u.IsSquadron).ToList();
            if (caps.Count == 0) return;
            var c = Mean(caps);
            var seen = SeenCaps(v);
            var marks = v.Markers.Where(m => !D.Class(m.ClassName).IsSquadron).ToList();
            if (seen.Count == 0 && marks.Count == 0) return;
            int t = seen.Count > 0 ? seen.OrderBy(e => Field.Dist2(e.Anchor, c)).ThenBy(e => e.Id).First().Id
                                   : marks.OrderBy(m => Field.Dist2(m.Anchor, c)).ThenBy(m => m.Id).First().Id;
            var te = seen.FirstOrDefault(e => e.Id == t);
            foreach (var u in own.Where(u => D.Class(u.ClassName).HasWeapon))
            {
                int tt = t;
                if (te != null && !u.IsSquadron && !CanHurt(u, te))
                {
                    var alt = seen.Where(e => CanHurt(u, e)).OrderBy(e => Field.Dist2(e.Anchor, u.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (alt != null) tt = alt.Id;
                }
                Attack(sink, u, tt);
            }
        }
    }

    // ------------------------------------------------------------------ candidate fight v2: from first contact, Aggressive, carriers launch; one
    // target for the whole fleet: the quickest kill among enemies some own ship reaches (switch only for a kill 30% quicker), else the enemy
    // nearest the fleet; a ship that cannot hurt it takes the nearest it can hurt; wings take enemy squadrons near own capital ships, else the target

    private sealed class V2 : Policy
    {
        private bool _contact; private int _t = -1;
        public override void Before(SideView v)
        {
            Held.Clear();
            if (!_contact && v.Enemies.Any(e => !e.IsSquadron)) _contact = true;
            if (_contact) foreach (var u in v.Own.Where(u => u.Order != OrderKind.Retreat)) Held.Add(u.Id);
        }
        public override TacticalOrder? Filter(TacticalOrder o) => _contact && (o is SetBehaviourOrder || o is LaunchOrder || o is RecallOrder) ? null : base.Filter(o);
        private bool _set;
        public override void After(SideView v, IOrderSink sink)
        {
            if (!_contact) return;
            if (!_set) { _set = true; sink.Submit(new SetBehaviourOrder(v.Own.Select(u => u.Id).ToList(), Behaviour.Aggressive)); }
            foreach (var c in v.Own.Where(c => !c.IsSquadron && c.DockedSquadrons is { Count: > 0 } && c.LaunchTicksLeft < 0 && c.Order != OrderKind.Retreat)) sink.Submit(new LaunchOrder(c.Id));
            var caps = v.Own.Where(u => Held.Contains(u.Id) && !u.IsSquadron).ToList();
            var line = caps.Where(u => Armed(u, D)).ToList();
            var seen = SeenCaps(v);
            var marks = v.Markers.Where(m => !D.Class(m.ClassName).IsSquadron).ToList();
            if (line.Count == 0 || (seen.Count == 0 && marks.Count == 0)) return;
            var c0 = Mean(line);
            var mine = line.Select(u => new Fighting(D.Class(u.ClassName), u.Hull * 1000 / Math.Max(1, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
            long Ttk(UnitView e)
            {
                var ef = new Fighting(D.Class(e.ClassName), e.Hull * 1000 / Math.Max(1, e.HullMax), e.Shield, 0);
                long dps = 0;
                for (int i = 0; i < line.Count; i++) if (Dist(line[i], e.Tiles) <= Math.Max(1, D.Class(line[i].ClassName).LongestReach)) dps += M.FacingDps(mine[i], ef);
                return dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
            }
            var inReach = seen.Select(e => (E: e, T: Ttk(e))).Where(x => x.T < long.MaxValue).OrderBy(x => x.T).ThenBy(x => x.E.Id).ToList();
            var cur = seen.FirstOrDefault(e => e.Id == _t);
            if (inReach.Count > 0)
            {
                long curT = cur == null ? long.MaxValue : Ttk(cur);
                if (cur == null || curT == long.MaxValue || inReach[0].T * 10 < curT * 7) _t = inReach[0].E.Id;
            }
            else if (cur == null)
                _t = seen.Count > 0 ? seen.OrderBy(e => Field.Dist2(e.Anchor, c0)).ThenBy(e => e.Id).First().Id
                                    : (v.Markers.Any(m => m.Id == _t) ? _t : marks.OrderBy(m => Field.Dist2(m.Anchor, c0)).ThenBy(m => m.Id).First().Id);
            var te = seen.FirstOrDefault(e => e.Id == _t);
            foreach (var u in line)
            {
                int tt = _t;
                if (te != null && !CanHurt(u, te))
                {
                    var alt = seen.Where(e => CanHurt(u, e)).OrderBy(e => Field.Dist2(e.Anchor, u.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (alt != null) tt = alt.Id;
                }
                Attack(sink, u, tt);
            }
            long g = P.ScriptedWingGuardTiles;
            var threats = v.Enemies.Where(e => e.IsSquadron && caps.Any(c => c.Tiles.Any(t => Field.Steps(t, e.Anchor) <= g))).ToList();
            foreach (var q in v.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Recall && Held.Contains(q.Id)))
            {
                int qt = threats.OrderBy(e => Field.Dist2(q.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(_t).First();
                Attack(sink, q, qt);
            }
        }
    }

    // ------------------------------------------------------------------ candidate v3: the scripted admiral (approach, line, engage, morale, specials),
    // with its attack orders replaced, once it has engaged, by v2's target choice (quickest kill in reach, else nearest the fleet); with
    // ownWings the wings follow v2 as well (else the script's wings)

    private sealed class V3 : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _sa; private readonly TacticalData D; private readonly TacticalMath M; private readonly TacticalParams P; private readonly bool _wings;
        private bool _engaged; private int _t = -1;
        public V3(TacticalData d, TacticalParams p, bool wings) { _sa = new ScriptedAdmiral(d, p); D = d; P = p; M = new TacticalMath(d, p); _wings = wings; }
        private sealed class F : IOrderSink
        {
            private readonly IOrderSink _s; private readonly V3 _o; private readonly SideView _v;
            public F(IOrderSink s, V3 o, SideView v) { _s = s; _o = o; _v = v; }
            public void Submit(TacticalOrder o)
            {
                if (o is AttackOrder ao)
                {
                    bool caps = ao.Units.Any(id => _v.Own.Any(u => u.Id == id && !u.IsSquadron));
                    if (caps) _o._engaged = true;
                    if (_o._engaged && (caps || _o._wings)) return;
                }
                _s.Submit(o);
            }
        }
        public void Think(SideView v, IOrderSink sink)
        {
            _sa.Think(v, new F(sink, this, v));
            if (!_engaged || _sa.Retreating) return;
            var caps = v.Own.Where(u => !u.IsSquadron && u.Order != OrderKind.Retreat && u.Order != OrderKind.HoldBeam).ToList();
            var line = caps.Where(u => Armed(u, D)).ToList();
            var seen = v.Enemies.Where(e => !e.IsSquadron).ToList();
            var marks = v.Markers.Where(m => !D.Class(m.ClassName).IsSquadron).ToList();
            if (line.Count == 0 || (seen.Count == 0 && marks.Count == 0)) return;
            var c0 = Mean(line);
            var mine = line.Select(u => new Fighting(D.Class(u.ClassName), u.Hull * 1000 / Math.Max(1, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
            long Ttk(UnitView e)
            {
                var ef = new Fighting(D.Class(e.ClassName), e.Hull * 1000 / Math.Max(1, e.HullMax), e.Shield, 0);
                long dps = 0;
                for (int i = 0; i < line.Count; i++) if (Dist(line[i], e.Tiles) <= Math.Max(1, D.Class(line[i].ClassName).LongestReach)) dps += M.FacingDps(mine[i], ef);
                return dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
            }
            bool CanHurt(UnitView u, UnitView e) => M.PerBattery(D.Class(u.ClassName), D.Class(e.ClassName), e.Shield > 0).Any(x => x > 0);
            var inReach = seen.Select(e => (E: e, T: Ttk(e))).Where(x => x.T < long.MaxValue).OrderBy(x => x.T).ThenBy(x => x.E.Id).ToList();
            var cur = seen.FirstOrDefault(e => e.Id == _t);
            if (inReach.Count > 0)
            {
                long curT = cur == null ? long.MaxValue : Ttk(cur);
                if (cur == null || curT == long.MaxValue || inReach[0].T * 10 < curT * 7) _t = inReach[0].E.Id;
            }
            else if (cur == null)
                _t = seen.Count > 0 ? seen.OrderBy(e => Field.Dist2(e.Anchor, c0)).ThenBy(e => e.Id).First().Id
                                    : (v.Markers.Any(m => m.Id == _t) ? _t : marks.OrderBy(m => Field.Dist2(m.Anchor, c0)).ThenBy(m => m.Id).First().Id);
            var te = seen.FirstOrDefault(e => e.Id == _t);
            foreach (var u in line)
            {
                int tt = _t;
                if (te != null && !CanHurt(u, te))
                {
                    var alt = seen.Where(e => CanHurt(u, e)).OrderBy(e => Field.Dist2(e.Anchor, u.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (alt != null) tt = alt.Id;
                }
                if (!(u.Order == OrderKind.Attack && u.OrderTarget == tt)) sink.Submit(new AttackOrder(new[] { u.Id }, tt));
            }
            if (!_wings) return;
            long g = P.ScriptedWingGuardTiles;
            var threats = v.Enemies.Where(e => e.IsSquadron && caps.Any(c => c.Tiles.Any(t => Field.Steps(t, e.Anchor) <= g))).ToList();
            foreach (var q in v.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Recall))
            {
                int qt = threats.OrderBy(e => Field.Dist2(q.Anchor, e.Anchor)).ThenBy(e => e.Id).Select(e => e.Id).DefaultIfEmpty(_t).First();
                if (!(q.Order == OrderKind.Attack && q.OrderTarget == qt)) sink.Submit(new AttackOrder(new[] { q.Id }, qt));
            }
        }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => ((ITacticalAdmiral)_sa).Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => ((ITacticalAdmiral)_sa).Deploy(view, orders);
    }

    // ------------------------------------------------------------------ 1. rotate: shields down and hull under half, pull back until shields are back

    private sealed class Rotate : Policy
    {
        public override void Before(SideView v)
        {
            foreach (var u in Caps(v))
            {
                if (!Armed(u, D) || !Moves(u, D) || u.ShieldMax <= 0) { Held.Remove(u.Id); continue; }
                if (Held.Contains(u.Id)) { if (u.Shield * 10 >= u.ShieldMax * 9) Held.Remove(u.Id); continue; }
                if (u.Shield * 10 <= u.ShieldMax && u.Hull * 2 < u.HullMax && SeenCaps(v).Count > 0) Held.Add(u.Id);
            }
            Held.RemoveWhere(id => !v.Own.Any(u => u.Id == id && u.Order != OrderKind.Retreat));
        }
        public override void After(SideView v, IOrderSink sink)
        {
            var seen = SeenCaps(v);
            if (seen.Count == 0) return;
            var line = Caps(v).Where(u => !Held.Contains(u.Id)).ToList();
            var lm = Mean(line.Count > 0 ? line : Caps(v)); var em = Mean(seen);
            int d = Dirs.Toward(em, lm); // away from the enemy
            var dv = Dirs.Vec(d);
            var want = new Tile(lm.X + 3 * dv.X, lm.Y + 3 * dv.Y);
            foreach (var id in Held.ToList())
            {
                var u = v.Own.First(x => x.Id == id);
                if (seen.All(e => Dist(u, e.Tiles) > Math.Max(1, D.Class(e.ClassName).LongestReach) + 1))
                {
                    if (u.Order == OrderKind.Attack) sink.Submit(new StopOrder(new[] { u.Id }));
                    continue;
                }
                if (SafeTile(v, u, want, 1) is Tile t) MoveTo(sink, u, t);
            }
        }
    }

    // ------------------------------------------------------------------ 2. pin the out-ranger: the Edict holds a seen Rake, the line kills it

    private sealed class Pin : Policy
    {
        private int _pinned = -1;
        public override void After(SideView v, IOrderSink sink)
        {
            var holders = Caps(v).Where(u => D.Class(u.ClassName).HoldBeamPower >= P.HoldBeamMinPower && !(u.Hits is { Count: > 2 } h && h[2] > 0)).ToList();
            if (_pinned >= 0 && !v.Enemies.Any(e => e.Id == _pinned)) _pinned = -1;
            if (_pinned < 0)
                foreach (var hd in holders)
                {
                    var rake = v.Enemies.Where(e => e.ClassName == "Rake" && D.Class(e.ClassName).HullMilli < D.Class(hd.ClassName).HullMilli
                        && Dist(hd, e.Tiles) <= D.Class(hd.ClassName).HoldBeamReach).OrderBy(e => Dist(hd, e.Tiles)).ThenBy(e => e.Id).FirstOrDefault();
                    if (rake == null) continue;
                    if (hd.Holding != rake.Id) sink.Submit(new HoldBeamOrder(hd.Id, rake.Id));
                    _pinned = rake.Id;
                    break;
                }
            if (_pinned < 0) return;
            var t = v.Enemies.First(e => e.Id == _pinned);
            foreach (var u in Caps(v).Where(u => Armed(u, D) && u.Order != OrderKind.HoldBeam && CanHurt(u, t))) Attack(sink, u, _pinned);
        }
    }

    // ------------------------------------------------------------------ 3. cover approach: the attacker keeps known debris between it and the seen enemy

    private sealed class Cover : Policy
    {
        private bool _done;
        private bool Hidden(Tile t, SideView v, List<UnitView> seen, HashSet<Tile> debris) =>
            seen.All(e => e.Tiles.All(x => HexLine.Of(x - t).Inside.Any(o => debris.Contains(t + o))));
        public override void Before(SideView v)
        {
            Held.Clear();
            if (_done) return;
            var seen = SeenCaps(v); var caps = Caps(v).Where(u => Armed(u, D) && Moves(u, D)).ToList();
            if (seen.Count == 0 || caps.Count == 0) return;
            // inside own reach (any armed ship has a seen enemy within its reach) or shot at: the approach is over, the admiral fights
            if (caps.Any(u => seen.Any(e => Dist(u, e.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach)))) { _done = true; return; }
            foreach (var u in caps) Held.Add(u.Id);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (_done || Held.Count == 0) return;
            var seen = SeenCaps(v); var caps = v.Own.Where(u => Held.Contains(u.Id)).ToList();
            var debris = new HashSet<Tile>(v.KnownDebris);
            var em = Mean(seen);
            int now = caps.Min(u => Dist(u, seen.SelectMany(e => e.Tiles).ToList()));
            // the hidden open tile nearest the enemy that is at least 2 steps nearer than the body is now; the body goes there together
            int R = v.D / 2 - 1; Tile? best = null; long bd = long.MaxValue;
            var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && !Held.Contains(o.Id)).SelectMany(o => o.Tiles));
            foreach (var t in Field.DiscTiles(R))
            {
                if (debris.Contains(t) || taken.Contains(t)) continue;
                int de = seen.Min(e => e.Tiles.Min(x => Field.Steps(x, t)));
                if (de > now - 2 || de < 3) continue;
                if (!Hidden(t, v, seen, debris)) continue;
                long dd = Field.Dist2(t, em) * 4 + Field.Dist2(t, Mean(caps));
                if (dd < bd) { bd = dd; best = t; }
            }
            if (best is not Tile g) { _done = true; Held.Clear(); return; } // no cover left: plain approach
            var go = caps.Where(u => !(u.Order == OrderKind.Move && u.Waypoints is { Count: > 0 } w && w[^1] == g)).ToList();
            if (go.Count > 0) sink.Submit(new MoveOrder(go.Select(u => u.Id).ToList(), new[] { g }));
        }
    }

    // ------------------------------------------------------------------ 4. fighters: (0) all on the biggest ship, (1) all on enemy squadrons first, (2) held aboard until the lines meet

    private sealed class Wings : Policy
    {
        private readonly int _k; private bool _met;
        public Wings(int k) { _k = k; }
        public override void Before(SideView v)
        {
            Held.Clear();
            var seen = SeenCaps(v);
            if (!_met && Caps(v).Any(u => seen.Any(e => Dist(u, e.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach)))) _met = true;
            bool take = _k switch { 0 => seen.Count > 0, 1 => v.Enemies.Any(e => e.IsSquadron), _ => !_met };
            if (!take) return;
            foreach (var q in v.Own.Where(q => q.IsSquadron)) Held.Add(q.Id);
        }
        public override TacticalOrder? Filter(TacticalOrder o)
        {
            if (_k == 2 && !_met && o is LaunchOrder) return null; // held aboard
            return base.Filter(o);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            if (Held.Count == 0) return;
            var out_ = v.Own.Where(q => q.IsSquadron && !q.Docked && q.Order != OrderKind.Retreat).ToList();
            if (_k == 2)
            {
                // recall every carrier with squadrons out (once), until the lines meet
                foreach (var c in v.Own.Where(c => !c.IsSquadron && out_.Any(q => q.Carrier == c.Id) && !out_.Where(q => q.Carrier == c.Id).All(q => q.Order == OrderKind.Recall)))
                    sink.Submit(new RecallOrder(c.Id));
                return;
            }
            // launch everything docked
            foreach (var c in v.Own.Where(c => !c.IsSquadron && c.DockedSquadrons is { Count: > 0 } && c.LaunchTicksLeft < 0)) sink.Submit(new LaunchOrder(c.Id));
            int target;
            if (_k == 0)
            {
                var big = SeenCaps(v).OrderByDescending(e => D.Class(e.ClassName).Cost).ThenBy(e => e.Id).FirstOrDefault();
                if (big == null) return;
                target = big.Id;
                foreach (var q in out_) Attack(sink, q, target);
            }
            else
            {
                foreach (var q in out_)
                {
                    var es = v.Enemies.Where(e => e.IsSquadron).OrderBy(e => Field.Dist2(e.Anchor, q.Anchor)).ThenBy(e => e.Id).FirstOrDefault();
                    if (es != null) Attack(sink, q, es.Id);
                }
            }
        }
    }

    // ------------------------------------------------------------------ 5. focus by kill time now (shields as seen), re-ranked every beat

    private sealed class Focus : Policy
    {
        private int _t = -1; private long _tt = long.MaxValue;
        public override void After(SideView v, IOrderSink sink)
        {
            var line = Caps(v).Where(u => Armed(u, D) && u.Order != OrderKind.HoldBeam).ToList();
            var seen = SeenCaps(v);
            if (line.Count == 0 || seen.Count == 0) { _t = -1; return; }
            var mine = line.Select(u => new Fighting(D.Class(u.ClassName), u.Hull * 1000 / Math.Max(1, u.HullMax), u.Shield, u.Hits is { Count: > 1 } h ? h[1] : 0)).ToList();
            long Ttk(UnitView e)
            {
                // only guns that reach it now count: a ship out of everybody's reach is not a kill-time target
                var ef = new Fighting(D.Class(e.ClassName), e.Hull * 1000 / Math.Max(1, e.HullMax), e.Shield, 0);
                long dps = 0;
                for (int i = 0; i < line.Count; i++) if (Dist(line[i], e.Tiles) <= Math.Max(1, D.Class(line[i].ClassName).LongestReach)) dps += M.FacingDps(mine[i], ef);
                return dps <= 0 ? long.MaxValue : (e.Hull + e.Shield) * 1000 / dps;
            }
            var best = seen.Select(e => (E: e, T: Ttk(e))).Where(x => x.T < long.MaxValue).OrderBy(x => x.T).ThenBy(x => x.E.Id).FirstOrDefault();
            if (best.E == null) { _t = -1; return; } // nobody in reach: the admiral's own approach
            var cur = seen.FirstOrDefault(e => e.Id == _t);
            long curT = cur == null ? long.MaxValue : Ttk(cur);
            if (cur == null || best.T * 10 < curT * 7) { _t = best.E.Id; _tt = best.T; } // switch only for a clearly quicker kill
            var t = seen.First(e => e.Id == _t);
            foreach (var u in line.Where(u => CanHurt(u, t) && Dist(u, t.Tiles) <= Math.Max(1, D.Class(u.ClassName).LongestReach))) Attack(sink, u, _t);
        }
    }

    // ------------------------------------------------------------------ 6. refuse the brawl (Collective): Rakes hold at 7-8 hexes and step back, never inside 6

    private sealed class Refuse : Policy
    {
        public override void Before(SideView v)
        {
            Held.Clear();
            var seen = SeenCaps(v);
            if (seen.Count == 0) return;
            foreach (var u in Caps(v).Where(u => u.ClassName == "Rake" && Armed(u, D) && Moves(u, D)))
                if (seen.Min(e => Dist(u, e.Tiles)) <= 8) Held.Add(u.Id);
        }
        public override void After(SideView v, IOrderSink sink)
        {
            var seen = SeenCaps(v);
            foreach (var id in Held)
            {
                var u = v.Own.First(x => x.Id == id);
                int d = seen.Min(e => Dist(u, e.Tiles));
                if (d >= 7) { if (u.Order == OrderKind.Move || u.Order == OrderKind.Attack) sink.Submit(new StopOrder(new[] { u.Id })); continue; }
                // step back: the open tile 7-8 steps from every seen enemy nearest to it
                var debris = new HashSet<Tile>(v.KnownDebris);
                var taken = new HashSet<Tile>(v.Own.Where(o => !o.IsSquadron && o.Id != u.Id).SelectMany(o => o.Tiles));
                Tile? best = null; long bd = long.MaxValue;
                foreach (var t in Field.DiscTiles(v.D / 2 - 1))
                {
                    if (debris.Contains(t) || taken.Contains(t)) continue;
                    int de = seen.Min(e => e.Tiles.Min(x => Field.Steps(x, t)));
                    if (de < 7 || de > 8) continue;
                    long dd = Field.Dist2(t, u.Anchor);
                    if (dd < bd) { bd = dd; best = t; }
                }
                if (best is Tile g) MoveTo(sink, u, g);
            }
        }
    }
}
