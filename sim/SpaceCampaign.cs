using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;
using SpaceBattle = Praedra.Core.SpaceBattle.SpaceBattle;

// Whole games between two computer players, with the battles in free flight and with today's, side by side: who wins, what is lost, and how long a real battle takes. rule: m7-campaign-battles §Marks
internal static class SpaceCampaign
{
    public const string Usage = "space campaign [--seeds 1-8] [--days 1600] [--level hard] [--jobs 4] [--rules space|new|both] [--table never|hopeless|always|beside] [--wreck-days 200] [--csv FILE] [--hand-in yes]   whole games of the computer against itself, battles in free flight beside today's; --table: which of them at once on the sand table; beside = each one in earnest and on the table, and what the two make of it";

    private sealed class Game(int seed, BattleRuleset rules)
    {
        public int Seed => seed; public BattleRuleset Rules => rules;
        public Side? Winner; public int Day, Hand, Collective, Battles, Pursuits, Caught;
        public readonly int[] ShipsLost = new int[2], SquadronsLost = new int[2], Won = new int[2], Ran = new int[2];
        public readonly SortedDictionary<string, int>[] LostBy = { new(StringComparer.Ordinal), new(StringComparer.Ordinal) }; // ships lost by side, by class and by how many of theirs met how many
        public int Even; // battles after which both sides are still there
        public double Seconds; public string Hash = ""; public int Waited, Unforeseen;
        public readonly SortedDictionary<string, int>[] Asked = { new(StringComparer.Ordinal), new(StringComparer.Ordinal) }; // battles a player of this side would be asked about, by why. rule: m7-campaign-battles §When the player is asked
        public readonly List<int> Wrecks = new(); // that lay in each battle in free flight. rule: m7-campaign-battles §The field remembers
        public readonly long[] Parts = new long[3]; // of the battles: the step, the views, the two heads
        public readonly List<(string Text, int Ticks, double Ms, int Ships)> Real = new();
        public readonly List<Pair> Beside = new();
    }

    /// <summary>One battle in earnest and at once: by side the cost and the number of ships lost, squadrons lost, who has gone, and the hull that is left.</summary>
    private sealed class Pair
    {
        public sealed record Sum(int Winner, int[] Lost, int[] Gone, int[] Squadrons, long[] Hull, int Seconds);
        public readonly Sum Real, Table;
        public readonly string Text; public readonly double Ms;

        public Pair(CampaignFight fight, SpaceBattle b)
        {
            Real = Of(fight, fight.Outcome(b)); long from = Stopwatch.GetTimestamp(); var t = fight.AtOnce(); Ms = Stopwatch.GetElapsedTime(from).TotalMilliseconds; Table = Of(fight, t);
            string Fleet(int side) => string.Join("+", fight.Ships.Where(u => (int)u.Side == side).Select(u => u.Class.Name)) + $"({b.Fighters.Count(f => f.Side == side)})";
            string Text1(Sum s) => $"{s.Winner},{string.Join("/", s.Lost)},{string.Join("/", s.Gone)},{string.Join("/", s.Squadrons)},{string.Join("/", s.Hull)},{s.Seconds}";
            Text = $"{b.Scene.Name},{Fleet(0)},{Fleet(1)},{b.Result!.Reason},{Text1(Real)},{Text1(Table)}";
        }

        private static Sum Of(CampaignFight fight, CampaignOutcome o)
        {
            var at = o.Units.Items.ToDictionary(u => u.Unit); // lookup only
            int[] By(Func<int, bool> of) => new[] { 0, 1 }.Select(side => fight.Ships.Count(u => (int)u.Side == side && of(u.ObjectId))).ToArray();
            var stays = By(id => at[id].Loss == null && !at[id].Left);
            return new(stays[0] > 0 == stays[1] > 0 ? -1 : stays[0] > 0 ? 0 : 1, By(id => at[id].Loss != null), By(id => at[id].Left),
                new[] { 0, 1 }.Select(side => fight.Squadrons.Count(u => (int)u.Side == side && at[u.ObjectId].Loss != null)).ToArray(),
                new[] { 0, 1 }.Select(side => fight.Ships.Where(u => (int)u.Side == side).Sum(u => (long)at[u.ObjectId].Hull)).ToArray(), o.Seconds);
        }
    }

    public static int Run(string[] a)
    {
        var seeds = Enumerable.Range(1, 8).ToList(); int days = 1600, jobs = 4, wrecks = new BattleParams().WreckDays; var level = AiLevel.Hard; string? csv = null; bool beside = false, handIn = false; SpaceTableUse? table = null; var rules = new[] { BattleRuleset.New, BattleRuleset.Space };
        for (int i = 0; i < a.Length; i++)
        {
            string key = a[i], v = ++i < a.Length ? a[i] : throw new ArgumentException($"{key} needs a value.");
            switch (key)
            {
                case "--seeds": var ends = v.Split('-').Select(int.Parse).ToArray(); seeds = Enumerable.Range(ends[0], ends[^1] - ends[0] + 1).ToList(); break;
                case "--days": days = int.Parse(v, CultureInfo.InvariantCulture); break;
                case "--jobs": jobs = int.Parse(v, CultureInfo.InvariantCulture); break;
                case "--level": level = AiLevels.Parse(v) ?? throw new ArgumentException("--level must be easy, medium or hard."); break;
                case "--rules": rules = v switch { "space" => new[] { BattleRuleset.Space }, "new" => new[] { BattleRuleset.New }, "both" => rules, _ => throw new ArgumentException("--rules must be space, new or both.") }; break;
                case "--table": beside = v == "beside"; table = beside ? SpaceTableUse.Never : Enum.Parse<SpaceTableUse>(v, true); break;
                case "--wreck-days": wrecks = int.Parse(v, CultureInfo.InvariantCulture); break;
                case "--csv": csv = v; break;
                case "--hand-in": handIn = v == "yes"; break; // every battle is fought outside the day and its outcome handed in: the same game to the last number. rule: m7-campaign-battles CB13
                default: throw new ArgumentException($"space campaign: '{key}'?\n{Usage}");
            }
        }
        var done = new ConcurrentBag<Game>(); int broken = 0;
        Parallel.ForEach(seeds.SelectMany(s => rules.Select(r => (s, r))), new ParallelOptions { MaxDegreeOfParallelism = jobs }, k =>
        {
            // a game that breaks is told, and the others go on: the hunt for such games is half of what this is for
            try { var g = Play(k.s, k.r, days, level, table, beside, wrecks, handIn); done.Add(g); Console.Error.WriteLine($"{Row(g)}"); }
            catch (Exception e) { Interlocked.Increment(ref broken); Console.Error.WriteLine($"{k.s} {k.r}: BROKEN, {e}"); }
        });
        Console.WriteLine($"level {level}, {days} days at most; ships and squadrons lost: Hand/Collective\n{"game",-10} {"ends",-18} {"worlds H/C",-11} {"battles",7} {"ships lost",-10} {"squadrons",-10} {"won H/C",-8} {"left H/C",-8} {"undecided",9} {"hunts",-7} {"s",6} {"of it battles",8}");
        foreach (var g in done.OrderBy(g => g.Seed).ThenBy(g => g.Rules)) Console.WriteLine(Row(g));
        foreach (var r in rules)
        {
            var all = done.Where(g => g.Rules == r).ToList(); double n = all.Count;
            string Both(Func<Game, int[]> of) => $"{all.Sum(g => of(g)[0]) / n:F1}/{all.Sum(g => of(g)[1]) / n:F1}";
            Console.WriteLine($"{r}: the Hand wins {all.Count(g => g.Winner == Side.Hand)}, the Collective {all.Count(g => g.Winner == Side.Collective)}, open {all.Count(g => g.Winner == null)}; a game: {all.Sum(g => g.Battles) / n:F1} battles, "
                + $"ships lost {Both(g => g.ShipsLost)}, squadrons {Both(g => g.SquadronsLost)}, {all.Sum(g => g.Seconds) / n:F0} s");
            for (int side = 0; side < 2 && n > 0; side++)
                Console.WriteLine($"  ships the {(Side)side} lost, a game: " + string.Join(", ", all.SelectMany(g => g.LostBy[side]).GroupBy(p => p.Key, StringComparer.Ordinal).OrderByDescending(g => g.Sum(p => p.Value)).Select(g => $"{g.Key} {g.Sum(p => p.Value) / n:F1}")));
        }
        var asked = done.Where(g => g.Rules == BattleRuleset.Space && g.Waited == 0).ToList();
        for (int side = 0; side < 2 && asked.Count > 0; side++)
            Console.WriteLine($"  asked when it matters, a game: {(Side)side} {asked.Sum(g => g.Asked[side].Values.Sum()) / (double)asked.Count:F1} times: "
                + string.Join(", ", asked.SelectMany(g => g.Asked[side]).GroupBy(p => p.Key, StringComparer.Ordinal).OrderByDescending(g => g.Sum(p => p.Value)).Select(g => $"{g.Key} {g.Sum(p => p.Value) / (double)asked.Count:F1}")));
        var real = done.SelectMany(g => g.Real).ToList();
        if (real.Count > 0)
        {
            var ms = real.Select(b => b.Ms).OrderBy(x => x).ToList();
            Console.WriteLine($"{real.Count} battles in free flight: {ms.Average():F0} ms each, half of them under {ms[ms.Count / 2]:F0}, one in ten over {ms[ms.Count * 9 / 10]:F0}, the longest {ms[^1]:F0}; they last {real.Average(b => b.Ticks) / 10:F0} s on the field");
            var lay = done.SelectMany(g => g.Wrecks).Where(w => w > 0).ToList();
            if (lay.Count > 0) Console.WriteLine($"  {lay.Count} of them among old wrecks, {lay.Average():F1} on average, six in {lay.Count(w => w == OldWreck.Most)}");
            double all = done.Sum(g => g.Parts.Sum()) / 100.0;
            Console.WriteLine($"  of the time {done.Sum(g => g.Parts[0]) / all:F0} of 100 is the battle itself, {done.Sum(g => g.Parts[1]) / all:F0} what each side sees, {done.Sum(g => g.Parts[2]) / all:F0} the two admirals");
            foreach (var g in real.GroupBy(b => b.Ships switch { <= 2 => "2 ships", <= 5 => "3 to 5", <= 9 => "6 to 9", _ => "10 and more" }).OrderBy(g => g.Min(b => b.Ships)))
                Console.WriteLine($"  {g.Key,-12} {g.Count(),4} battles, {g.Average(b => b.Ms),6:F0} ms each, {g.Average(b => b.Ticks) / 10,5:F0} s on the field");
        }
        if (beside)
        {
            var two = done.SelectMany(g => g.Beside).ToList();
            foreach (var g in two.GroupBy(p => p.Real.Seconds < 60 ? "under 60 s" : "60 s and more").OrderBy(g => g.Key).Append(two.GroupBy(_ => "all").First()))
            {
                string Two(Func<Pair.Sum, int[]> of) => $"{g.Sum(p => of(p.Real)[0])}/{g.Sum(p => of(p.Real)[1])} v {g.Sum(p => of(p.Table)[0])}/{g.Sum(p => of(p.Table)[1])}";
                Console.WriteLine($"{g.Key}: {g.Count()} battles, the same one holds the field in {g.Count(p => p.Real.Winner == p.Table.Winner) * 100.0 / g.Count():F0} of 100; ships lost {Two(s => s.Lost)}, gone {Two(s => s.Gone)}, squadrons lost {Two(s => s.Squadrons)}, "
                    + $"hull left {Two(s => s.Hull.Select(h => (int)h).ToArray())}, {g.Average(p => p.Real.Seconds):F0} v {g.Average(p => p.Table.Seconds):F0} s; {g.Average(p => p.Ms):F1} ms, longest {g.Max(p => p.Ms):F0}");
            }
            if (csv != null) { File.WriteAllLines(csv, two.Select(p => p.Text).Prepend("place,hand,collective,reason,winner,lost,gone,squadrons,hull,seconds,table winner,lost,gone,squadrons,hull,seconds")); return 0; }
        }
        if (csv != null) File.WriteAllLines(csv, done.OrderBy(g => g.Seed).SelectMany(g => g.Real.Select(b => string.Create(CultureInfo.InvariantCulture, $"{g.Seed},{b.Text},{b.Ticks / 10},{b.Ms:F0}"))).Prepend("seed,day,system,hand,collective,attacker,runs,winner,reason,left,seconds,ms"));
        if (broken > 0) Console.WriteLine($"{broken} games broken, see above");
        return broken > 0 ? 1 : 0;

        static string Row(Game g) => $"{g.Seed + " " + g.Rules,-10} {(g.Winner is { } w ? $"{w} on day {g.Day}" : $"open on day {g.Day}"),-18} {g.Hand + "/" + g.Collective,-11} {g.Battles,7} {string.Join("/", g.ShipsLost),-10} {string.Join("/", g.SquadronsLost),-10} "
            + $"{string.Join("/", g.Won),-8} {string.Join("/", g.Ran),-8} {g.Even,9} {g.Caught + "/" + g.Pursuits,-7} {g.Seconds,6:F0} {g.Real.Sum(b => b.Ms) / 1000,8:F0}  {g.Hash}{(g.Waited > 0 ? $", waited on {g.Waited} days, {g.Unforeseen} of them not foreseen in the morning" : "")}";
    }

    private static Game Play(int seed, BattleRuleset rules, int days, AiLevel level, SpaceTableUse? table, bool beside, int wrecks, bool handIn)
    {
        var g = new Game(seed, rules);
        var from = Stopwatch.StartNew();
        var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = rules, SpaceTable = table ?? new BattleParams().SpaceTable, WreckDays = wrecks } } });
        host.Battles.SpaceFighter = fight =>
        {
            var watch = Stopwatch.StartNew();
            // as CampaignFight.Fight does it, with a watch on each part
            var heads = new[] { fight.Admiral(0, host.Battles.Params.SpaceGrade), fight.Admiral(1, host.Battles.Params.SpaceGrade) };
            var b = fight.Battle(); g.Wrecks.Add(b.Scene.Ground?.Wrecks.Length ?? 0);
            while (b.Result == null)
            {
                long t0 = Stopwatch.GetTimestamp(); b.Step(); long t1 = Stopwatch.GetTimestamp(); g.Parts[0] += t1 - t0;
                for (int side = 0; side < 2; side++)
                {
                    t0 = Stopwatch.GetTimestamp(); var v = b.View(side); t1 = Stopwatch.GetTimestamp(); g.Parts[1] += t1 - t0;
                    foreach (var o in heads[side].Think(v)) b.Submit(o);
                    g.Parts[2] += Stopwatch.GetTimestamp() - t1;
                }
            }
            if (beside) g.Beside.Add(new Pair(fight, b));
            string Fleet(int side) => string.Join("+", b.Ships.Where(s => s.Side == side).Select(s => s.Class.Name)) + $"({b.Fighters.Count(f => f.Side == side)})";
            g.Real.Add(($"{host.Game.Day},{b.Scene.Name},{Fleet(0)},{Fleet(1)},{b.Scene.Attacker},{b.Scene.Runs},{b.Result!.Winner},{b.Result.Reason},{string.Join("+", b.Ships.Where(s => s.Fate != ShipFate.Destroyed).Select(s => $"{s.Class.Name}:{s.Fate}"))}", b.Tick, watch.Elapsed.TotalMilliseconds, b.Ships.Count));
            return b;
        };
        bool foreseen = false;
        if (!handIn && rules == BattleRuleset.Space)
            host.Battles.Asks = f =>
            {
                foreach (var side in new[] { Side.Hand, Side.Collective })
                {
                    var brief = host.Battles.Brief(f, side); if (!brief.Asked(AskBefore.WhenItMatters)) continue;
                    // one side worth three times the other: is it a question at all?
                    long Worth(Side of) => f.Ships.Where(u => u.Side == of).Sum(u => (long)(f.Data[u.Class.Name].Worth * 100L * u.Hull / u.HullMax));
                    long mine = Worth(side), other = Worth(side == Side.Hand ? Side.Collective : Side.Hand);
                    string why = brief.Matters + (mine >= 3 * other ? " (far stronger)" : other >= 3 * mine ? " (far weaker)" : ""); g.Asked[(int)side][why] = g.Asked[(int)side].GetValueOrDefault(why) + 1;
                }
                return false;
            };
        if (handIn) { host.Battles.Asks = _ => true; host.Game.RegisterSettle(_ => foreseen = host.Battles.MayWaitToday(), _ => { }); }
        var match = new AiMatch(host, AiLevels.For(level, null), AiLevels.For(level, null));
        var known = new Dictionary<int, (bool Ship, Side Side, string Class)>(); // a lost unit is not in the state any more; lookup only
        while (host.Game.Day < days && host.Victory.Winner == null)
        {
            foreach (var o in host.Game.State.Economy.Objects.Values) if (o.Category is (ObjectCategory.CapitalShip or ObjectCategory.Fighter) && o.Side is { } side) known[o.Id] = (o.Category == ObjectCategory.CapitalShip, side, o.Class);
            match.Step();
            if (!host.Game.Waits) continue;
            g.Waited++; if (!foreseen) g.Unforeseen++;
            foreach (var f in host.Battles.Waiting) host.Battles.HandIn(f, host.Battles.SpaceFighter(f), Side.Hand);
            host.Game.Step();
        }
        foreach (var e in host.Game.Events)
            switch (e)
            {
                case Praedra.Core.Battle.BattleEnded { Result: var r }:
                    g.Battles++;
                    for (int s = 0; s < 2; s++) { var o = s == 0 ? r.Hand : r.Collective; if (o == BattleOutcome.Victorious) g.Won[s]++; if (o == BattleOutcome.Retreated) g.Ran[s]++; }
                    if (r.Hand == BattleOutcome.Indecisive) g.Even++;
                    int hand = r.HandLosses + r.HandSurvivors, coll = r.CollectiveLosses + r.CollectiveSurvivors;
                    string Size(int own, int other) => own == 1 ? "one alone" : own * 2 <= other ? "half of theirs or less" : own >= other * 2 ? "twice theirs or more" : own <= 3 ? "2 to 3, about as many" : "4 and more, about as many";
                    Count(g.LostBy[0], Size(hand, coll), r.HandLosses); Count(g.LostBy[1], Size(coll, hand), r.CollectiveLosses);
                    break;
                case PursuitEnded p: g.Pursuits++; if (p.How == PursuitEnd.Caught) g.Caught++; break;
                case UnitDestroyed d: if (known.TryGetValue(d.Unit, out var u)) { (u.Ship ? g.ShipsLost : g.SquadronsLost)[(int)u.Side]++; if (u.Ship) Count(g.LostBy[(int)u.Side], u.Class, 1); } break;
            }
        g.Hash = System.Text.Json.JsonSerializer.Serialize(host.Game.State) + host.Game.Rng.Export(); // not the number of the next order
        g.Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(g.Hash)))[..12];
        g.Seconds = from.Elapsed.TotalSeconds; g.Day = host.Game.Day; g.Winner = host.Victory.Winner;
        g.Hand = host.Game.State.SystemOwners.Values.Count(s => s == Side.Hand); g.Collective = host.Game.State.SystemOwners.Values.Count(s => s == Side.Collective);
        return g;

        static void Count(SortedDictionary<string, int> of, string what, int n) { if (n > 0) of[what] = of.GetValueOrDefault(what) + n; }
    }
}
