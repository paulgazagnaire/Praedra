using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;

// Whole games between two computer players, with the battles in free flight and with today's, side by side: who wins, what is lost, and how long a real battle takes. rule: m7-campaign-battles §Marks
internal static class SpaceCampaign
{
    public const string Usage = "space campaign [--seeds 1-8] [--days 1600] [--level hard] [--jobs 4] [--rules space|new|both] [--wreck-days 200] [--csv FILE] [--hand-in yes]   whole games of the computer against itself, battles in free flight beside today's";

    private sealed class Game(int seed, BattleRuleset rules)
    {
        public int Seed => seed; public BattleRuleset Rules => rules;
        public Side? Winner; public int Day, Hand, Collective, Battles, Pursuits, Caught;
        public readonly int[] ShipsLost = new int[2], SquadronsLost = new int[2], Won = new int[2], Ran = new int[2];
        public int Even; // battles after which both sides are still there
        public double Seconds; public string Hash = ""; public int Waited, Unforeseen;
        public readonly List<int> Wrecks = new(); // that lay in each battle in free flight. rule: m7-campaign-battles §The field remembers
        public readonly long[] Parts = new long[3]; // of the battles: the step, the views, the two heads
        public readonly List<(string Text, int Ticks, double Ms, int Ships)> Real = new();
    }

    public static int Run(string[] a)
    {
        var seeds = Enumerable.Range(1, 8).ToList(); int days = 1600, jobs = 4, wrecks = new BattleParams().WreckDays; bool handIn = false; var level = AiLevel.Hard; string? csv = null; var rules = new[] { BattleRuleset.New, BattleRuleset.Space };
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
                case "--wreck-days": wrecks = int.Parse(v, CultureInfo.InvariantCulture); break;
                case "--csv": csv = v; break;
                case "--hand-in": handIn = v == "yes"; break; // every battle is fought outside the day and its outcome handed in: the same game to the last number. rule: m7-campaign-battles CB13
                default: throw new ArgumentException($"space campaign: '{key}'?\n{Usage}");
            }
        }
        var done = new ConcurrentBag<Game>();
        Parallel.ForEach(seeds.SelectMany(s => rules.Select(r => (s, r))), new ParallelOptions { MaxDegreeOfParallelism = jobs }, k => { var g = Play(k.s, k.r, days, level, wrecks, handIn); done.Add(g); Console.Error.WriteLine($"{Row(g)}"); });
        Console.WriteLine($"level {level}, {days} days at most; ships and squadrons lost: Hand/Collective\n{"game",-10} {"ends",-18} {"worlds H/C",-11} {"battles",7} {"ships lost",-10} {"squadrons",-10} {"won H/C",-8} {"left H/C",-8} {"undecided",9} {"hunts",-7} {"s",6} {"of it battles",8}");
        foreach (var g in done.OrderBy(g => g.Seed).ThenBy(g => g.Rules)) Console.WriteLine(Row(g));
        foreach (var r in rules)
        {
            var all = done.Where(g => g.Rules == r).ToList(); double n = all.Count;
            string Both(Func<Game, int[]> of) => $"{all.Sum(g => of(g)[0]) / n:F1}/{all.Sum(g => of(g)[1]) / n:F1}";
            Console.WriteLine($"{r}: the Hand wins {all.Count(g => g.Winner == Side.Hand)}, the Collective {all.Count(g => g.Winner == Side.Collective)}, open {all.Count(g => g.Winner == null)}; a game: {all.Sum(g => g.Battles) / n:F1} battles, "
                + $"ships lost {Both(g => g.ShipsLost)}, squadrons {Both(g => g.SquadronsLost)}, {all.Sum(g => g.Seconds) / n:F0} s");
        }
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
        if (csv != null) File.WriteAllLines(csv, done.OrderBy(g => g.Seed).SelectMany(g => g.Real.Select(b => string.Create(CultureInfo.InvariantCulture, $"{g.Seed},{b.Text},{b.Ticks / 10},{b.Ms:F0}"))).Prepend("seed,day,system,hand,collective,winner,reason,left,seconds,ms"));
        return 0;

        static string Row(Game g) => $"{g.Seed + " " + g.Rules,-10} {(g.Winner is { } w ? $"{w} on day {g.Day}" : $"open on day {g.Day}"),-18} {g.Hand + "/" + g.Collective,-11} {g.Battles,7} {string.Join("/", g.ShipsLost),-10} {string.Join("/", g.SquadronsLost),-10} "
            + $"{string.Join("/", g.Won),-8} {string.Join("/", g.Ran),-8} {g.Even,9} {g.Caught + "/" + g.Pursuits,-7} {g.Seconds,6:F0} {g.Real.Sum(b => b.Ms) / 1000,8:F0}  {g.Hash}{(g.Waited > 0 ? $", waited on {g.Waited} days, {g.Unforeseen} of them not foreseen in the morning" : "")}";
    }

    private static Game Play(int seed, BattleRuleset rules, int days, AiLevel level, int wrecks, bool handIn)
    {
        var g = new Game(seed, rules);
        var from = Stopwatch.StartNew();
        var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = rules, WreckDays = wrecks } } });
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
            string Fleet(int side) => string.Join("+", b.Ships.Where(s => s.Side == side).Select(s => s.Class.Name)) + $"({b.Fighters.Count(f => f.Side == side)})";
            g.Real.Add(($"{host.Game.Day},{b.Scene.Name},{Fleet(0)},{Fleet(1)},{b.Result!.Winner},{b.Result.Reason},{string.Join("+", b.Ships.Where(s => s.Fate != ShipFate.Destroyed).Select(s => $"{s.Class.Name}:{s.Fate}"))}", b.Tick, watch.Elapsed.TotalMilliseconds, b.Ships.Count));
            return b;
        };
        bool foreseen = false;
        if (handIn) { host.Battles.Asks = _ => true; host.Game.RegisterSettle(_ => foreseen = host.Battles.MayWaitToday(), _ => { }); }
        var match = new AiMatch(host, AiLevels.For(level, null), AiLevels.For(level, null));
        var known = new Dictionary<int, (bool Ship, Side Side)>(); // a lost unit is not in the state any more; lookup only
        while (host.Game.Day < days && host.Victory.Winner == null)
        {
            foreach (var o in host.Game.State.Economy.Objects.Values) if (o.Category is (ObjectCategory.CapitalShip or ObjectCategory.Fighter) && o.Side is { } side) known[o.Id] = (o.Category == ObjectCategory.CapitalShip, side);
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
                    break;
                case PursuitEnded p: g.Pursuits++; if (p.How == PursuitEnd.Caught) g.Caught++; break;
                case UnitDestroyed d: if (known.TryGetValue(d.Unit, out var u)) (u.Ship ? g.ShipsLost : g.SquadronsLost)[(int)u.Side]++; break;
            }
        g.Hash = System.Text.Json.JsonSerializer.Serialize(host.Game.State) + host.Game.Rng.Export(); // not the number of the next order
        g.Hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(g.Hash)))[..12];
        g.Seconds = from.Elapsed.TotalSeconds; g.Day = host.Game.Day; g.Winner = host.Victory.Winner;
        g.Hand = host.Game.State.SystemOwners.Values.Count(s => s == Side.Hand); g.Collective = host.Game.State.SystemOwners.Values.Count(s => s == Side.Collective);
        return g;
    }
}
