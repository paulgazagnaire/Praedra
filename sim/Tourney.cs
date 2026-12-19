using System.Collections.Concurrent;
using System.Globalization;
using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Setup;

// AI tournament (m6 AI trainer, ai/12 P11 "headless AI-vs-AI harness"). Plays every seed twice, A as the Hand against B as the Collective and
// then the other way round, so the side a level plays cancels out. Reads state and events only; draws no random numbers itself.
internal static class Tourney
{
    public const string Usage = """
          dotnet run --project sim -- tourney [--a hard] [--b medium] [--seeds 1-16] [--days 5000] [--stall-days 1000] [--stall-from 3000] [--jobs 4] [--csv out.csv] [--verbose] [--a-params K=V,...] [--b-params K=V,...] [--hand-params K=V,...] [--collective-params K=V,...] [--settings K=V,...]
        tourney plays the simple AI at level A against level B (easy, medium, hard; core/AI/AiLevel.cs), fog on for both, from the MedA start:
        every seed once with A as the Hand and once with A as the Collective. It prints, per level and side, the wins, the median win day, the day
        the Hand's own picture first showed the true Hearth, and each level's mean share of the systems the two sides hold at the end (a win
        counts 100%, a loss 0%). --a-params / --b-params set SimpleAiParams values on top of a level (e.g. "MilitaryEvery=1,ScoutCount=8"; ints and
        bools), to try a knob before it becomes part of a level. --hand-params / --collective-params do the same for whichever level plays that side,
        on top of --a-params / --b-params (e.g. only the Hand shields its capital, as a huma Hand player would). --seeds takes a range (1-16), a list (1,4,9) or a count (16 = 1-16). --jobs plays that many games at once.
        A game stops on a win, on a stall or at --days (core/AI/StallWatch.cs; Paul 2026-12-19): a stall is --stall-days days (0 = never) in which
        neither side's held worlds moved by 2% of the galaxy, counted only from day --stall-from on (0 = any day). Every game is also scored at
        day 3000 (winner by then, worlds held that day), printed as the "by day 3000" lines and the *_3000 csv columns, to compare with older runs.
        """;

    private sealed record GameResult(int Seed, bool AIsHand, AiLevel HandLevel, AiLevel CollectiveLevel, Side? Winner, int Day, int HandSystems,
                                     int CollectiveSystems, int? HqFoundDay, int HandCaptures, int CollectiveCaptures, EndgameWhatIf WhatIf,
                                     StallWatch.Score At3000, string End)
    {
        /// <summary>Share (percent) of the systems the two sides hold at the end for <paramref name="side"/>; a win is 100, a loss 0.</summary>
        public double Share(Side side) => Winner is Side w ? (w == side ? 100 : 0)
            : 100.0 * (side == Side.Hand ? HandSystems : CollectiveSystems) / Math.Max(1, HandSystems + CollectiveSystems);
        /// <summary>The same share at day 3000 (the old runs' end), from the winner by then and the worlds held that day.</summary>
        public double Share3000(Side side) => At3000.Winner is Side w ? (w == side ? 100 : 0)
            : 100.0 * (side == Side.Hand ? At3000.HandSystems : At3000.CollectiveSystems) / Math.Max(1, At3000.HandSystems + At3000.CollectiveSystems);
    }

    public static int Run(string[] a)
    {
        AiLevel la = AiLevel.Hard, lb = AiLevel.Medium; string? pa = null, pb = null, pe = null, pal = null, ps = null; int days = StallWatch.DefaultMaxDays, stallDays = StallWatch.DefaultStallDays, stallFrom = StallWatch.DefaultScoreDay, jobs = Environment.ProcessorCount; string? csv = null; bool verbose = false;
        var seeds = Enumerable.Range(1, 16).ToList();
        for (int i = 0; i < a.Length; i++)
        {
            string key = a[i];
            string Next() => ++i < a.Length ? a[i] : throw new ArgumentException($"{key} needs a value.");
            switch (key)
            {
                case "--a": la = AiLevels.Parse(Next()) ?? throw new ArgumentException("--a must be easy, medium or hard."); break;
                case "--b": lb = AiLevels.Parse(Next()) ?? throw new ArgumentException("--b must be easy, medium or hard."); break;
                case "--days": days = int.TryParse(Next(), out var d) && d > 0 ? d : throw new ArgumentException("--days must be a positive integer."); break;
                case "--stall-days": stallDays = int.TryParse(Next(), out var sd) && sd >= 0 ? sd : throw new ArgumentException("--stall-days must be 0 or a positive integer."); break;
                case "--stall-from": stallFrom = int.TryParse(Next(), out var sf) && sf >= 0 ? sf : throw new ArgumentException("--stall-from must be 0 or a positive integer."); break;
                case "--jobs": jobs = int.TryParse(Next(), out var j) && j > 0 ? j : throw new ArgumentException("--jobs must be a positive integer."); break;
                case "--seeds": seeds = ParseSeeds(Next()); break;
                case "--csv": csv = Next(); break;
                case "--a-params": pa = Next(); break;
                case "--b-params": pb = Next(); break;
                case "--hand-params": pe = Next(); break;
                case "--collective-params": pal = Next(); break;
                case "--settings": ps = Next(); break;
                case "--verbose": verbose = true; break;
                default: throw new ArgumentException($"Unknown option '{key}'.");
            }
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var paramsA = WithOverrides(AiLevels.For(la), pa); var paramsB = WithOverrides(AiLevels.For(lb), pb);
        var sides = SideParams(paramsA, paramsB, pe, pal); // checks --hand-params / --collective-params here, before any game (QA-28)
        var settings = SettingsWith(ps);
        Console.WriteLine($"Tournament: {la}{(pa != null ? " [" + pa + "]" : "")} (A) against {lb}{(pb != null ? " [" + pb + "]" : "")} (B){(pe != null ? ", Hand [" + pe + "]" : "")}{(pal != null ? ", Collective [" + pal + "]" : "")}, seeds {string.Join(",", seeds)}, up to {days} days{(stallDays > 0 ? $" or a {stallDays}-day stall from day {stallFrom}" : "")}, fog on, {jobs} at once{(ps != null ? ", settings " + ps : "")}.");
        NewGame.Create(new NewGameOptions { Seed = seeds[0], Preset = StartPreset.MedA }); // loads the shared data once before the parallel games
        var games = seeds.SelectMany(s => new[] { (Seed: s, AEmp: true), (Seed: s, AEmp: false) }).ToList();
        var results = new ConcurrentBag<GameResult>();
        Parallel.ForEach(games, new ParallelOptions { MaxDegreeOfParallelism = jobs }, g =>
        {
            var (pEmp, pAll) = sides(g.AEmp);
            var r = Play(g.Seed, g.AEmp, g.AEmp ? la : lb, g.AEmp ? lb : la, pEmp, pAll, new StallWatch { MaxDays = days, StallDays = stallDays > 0 ? stallDays : int.MaxValue, StallFrom = stallFrom }, settings);
            results.Add(r);
            if (verbose) lock (results) Console.WriteLine("  " + Line(r));
        });
        var all = results.OrderBy(r => r.Seed).ThenBy(r => !r.AIsHand).ToList();
        if (!verbose) foreach (var r in all) Console.WriteLine("  " + Line(r));
        Console.WriteLine();
        // The 3000-day line first: every older yardstick is a day-3000 number (Ponytail on #646). A game that stopped before day 3000 (only with
        // --days or --stall-from below 3000) carries its last day as its day-3000 score.
        if (all.Any(r => r.At3000.Day < StallWatch.DefaultScoreDay && r.At3000.Winner == null))
            Console.WriteLine($"Note: {all.Count(r => r.At3000.Day < StallWatch.DefaultScoreDay && r.At3000.Winner == null)} games stopped before day 3000 without a winner; their \"by day 3000\" score is their last day's.");
        foreach (var (isA, lvl) in new[] { (true, la), (false, lb) })
        {
            var asE = all.Where(r => r.AIsHand == isA).ToList();
            var asA = all.Where(r => r.AIsHand != isA).ToList();
            Console.WriteLine($"{(isA ? "A" : "B")} = {lvl}:");
            Console.WriteLine($"  by day 3000: as the Hand wins {asE.Count(r => r.At3000.Winner == Side.Hand)}/{asE.Count}, losses {asE.Count(r => r.At3000.Winner == Side.Collective)}; " +
                              $"as the Collective wins {asA.Count(r => r.At3000.Winner == Side.Collective)}/{asA.Count}, losses {asA.Count(r => r.At3000.Winner == Side.Hand)}; " +
                              $"overall mean share {Mean(asE.Select(r => r.Share3000(Side.Hand)).Concat(asA.Select(r => r.Share3000(Side.Collective))))}%");
            Console.WriteLine($"  at the end (up to day {days}):");
            Console.WriteLine($"    as the Hand:   wins {asE.Count(r => r.Winner == Side.Hand)}/{asE.Count}, losses {asE.Count(r => r.Winner == Side.Collective)}, " +
                              $"median win day {Median(asE.Where(r => r.Winner == Side.Hand).Select(r => r.Day))}, HQ found in {asE.Count(r => r.HqFoundDay != null)}/{asE.Count} " +
                              $"(median day {Median(asE.Where(r => r.HqFoundDay != null).Select(r => r.HqFoundDay!.Value))}), mean share {Mean(asE.Select(r => r.Share(Side.Hand)))}%");
            Console.WriteLine($"    as the Collective: wins {asA.Count(r => r.Winner == Side.Collective)}/{asA.Count}, losses {asA.Count(r => r.Winner == Side.Hand)}, " +
                              $"median win day {Median(asA.Where(r => r.Winner == Side.Collective).Select(r => r.Day))}, mean share {Mean(asA.Select(r => r.Share(Side.Collective)))}%");
            Console.WriteLine($"    overall mean share {Mean(asE.Select(r => r.Share(Side.Hand)).Concat(asA.Select(r => r.Share(Side.Collective))))}%");
        }
        Console.WriteLine($"Ends: {all.Count(r => r.End == "win")} won, {all.Count(r => r.End == "stall")} stalled (median day {Median(all.Where(r => r.End == "stall").Select(r => r.Day))}), {all.Count(r => r.End == "cap")} at the day cap.");
        if (csv != null)
        {
            using var w = new StreamWriter(csv);
            w.WriteLine("seed,a_is_hand,hand_level,collective_level,winner,day,hand_systems,collective_systems,hq_found_day,hand_captures,collective_captures," + EndgameWhatIf.CsvHeader + ",end,winner_3000,hand_systems_3000,collective_systems_3000");
            foreach (var r in all)
                w.WriteLine(string.Join(",", r.Seed, r.AIsHand, r.HandLevel, r.CollectiveLevel, r.Winner?.ToString() ?? "", r.Day, r.HandSystems, r.CollectiveSystems,
                                        r.HqFoundDay?.ToString(CultureInfo.InvariantCulture) ?? "", r.HandCaptures, r.CollectiveCaptures, r.WhatIf.Csv(),
                                        r.End, r.At3000.Winner?.ToString() ?? "", r.At3000.HandSystems, r.At3000.CollectiveSystems));
        }
        EndgameWhatIf.Print(all.Select(r => (r.Winner, r.Day, r.WhatIf)).ToList());
        Console.WriteLine($"Runtime: {games.Count} games in {clock.Elapsed.TotalSeconds:F0} s.");
        return 0;
    }

    private static GameResult Play(int seed, bool aIsHand, AiLevel hand, AiLevel collective, SimpleAiParams pe, SimpleAiParams pa, StallWatch watch, GameSettings? settings)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = settings });
        var match = new AiMatch(host, pe, pa);
        int? found = null;
        var whatIf = new EndgameWhatIf();
        watch.Run(match, () =>
        {
            if (found == null && host.HqSystem != null && host.Fog.KnownHq(Side.Hand)?.System == host.HqSystem) found = host.Game.Day;
            whatIf.Observe(host);
        });
        var caps = host.Game.Events.OfType<SystemCaptured>().ToList();
        int Held(Side s) => host.Game.State.SystemOwners.Count(kv => kv.Value == s);
        return new GameResult(seed, aIsHand, hand, collective, host.Victory.Winner, host.Game.Day, Held(Side.Hand), Held(Side.Collective), found,
                              caps.Count(c => c.To == Side.Hand), caps.Count(c => c.To == Side.Collective), whatIf, watch.ScoreOrLast(host), watch.EndReason!);
    }

    /// <summary>Game settings for every game (--settings K=V,...: int, bool or enum properties of GameSettings, nullable ones too, "null" for
    /// the default; dotted keys reach the nested tables, e.g. Characters.TalentedSkipStrong=false or Battle.Ruleset=Classic); null = the defaults.</summary>
    internal static GameSettings? SettingsWith(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return null;
        var copy = new GameSettings();
        foreach (var pair in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length != 2) throw new ArgumentException($"{pair} is not K=V.");
            var path = kv[0].Split('.');
            object target = copy;
            for (int i = 0; i < path.Length - 1; i++)
            {
                // A nested table: a fresh copy (the defaults when null), so a shared default instance is never changed.
                var nested = Prop(target, path[i]);
                var current = nested.GetValue(target);
                var fresh = current == null ? Activator.CreateInstance(nested.PropertyType)
                          : current.GetType().GetMethod("<Clone>$")?.Invoke(current, null) ?? throw new ArgumentException($"{path[i]} cannot be copied.");
                nested.SetValue(target, fresh);
                target = fresh!;
            }
            var prop = Prop(target, path[^1]);
            var t = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            bool nullable = !prop.PropertyType.IsValueType || prop.PropertyType != t;
            object? v = nullable && kv[1].Equals("null", StringComparison.OrdinalIgnoreCase) ? null
                      : t == typeof(int) ? int.Parse(kv[1], CultureInfo.InvariantCulture)
                      : t == typeof(bool) ? bool.Parse(kv[1])
                      : t.IsEnum ? Enum.Parse(t, kv[1], ignoreCase: true)
                      : throw new ArgumentException($"{kv[0]} is not an int, a bool or an enum.");
            prop.SetValue(target, v);
        }
        return copy;

        static System.Reflection.PropertyInfo Prop(object o, string name) =>
            o.GetType().GetProperty(name) ?? throw new ArgumentException($"{o.GetType().Name} has no {name}.");
    }

    /// <summary>
    /// The Hand's and the Collective's parameters for a game, by whether A plays the Hand: A's and B's (each its level with --a-params /
    /// --b-params), whichever side each plays, then --hand-params on the Hand's and --collective-params on the Collective's. The four sets are
    /// made here, so a bad value is an ArgumentException before any game starts.
    /// </summary>
    internal static Func<bool, (SimpleAiParams Hand, SimpleAiParams Collective)> SideParams(SimpleAiParams a, SimpleAiParams b, string? hand, string? collective)
    {
        var aEmp = WithOverrides(a, hand); var bEmp = WithOverrides(b, hand);
        var aAll = WithOverrides(a, collective); var bAll = WithOverrides(b, collective);
        return aIsHand => aIsHand ? (aEmp, bAll) : (bEmp, aAll);
    }

    /// <summary>A copy of the parameters with "Name=value" pairs set (int and bool properties of SimpleAiParams).</summary>
    internal static SimpleAiParams WithOverrides(SimpleAiParams p, string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec)) return p;
        var copy = p with { };
        foreach (var pair in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = pair.Split('=', 2);
            var prop = typeof(SimpleAiParams).GetProperty(kv[0]) ?? throw new ArgumentException($"SimpleAiParams has no {kv[0]}.");
            string value = kv.Length == 2 ? kv[1] : throw new ArgumentException($"{kv[0]} needs a value ({kv[0]}=...).");
            object v = prop.PropertyType == typeof(int) ? (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException($"{kv[0]} must be an integer, not '{value}'."))
                     : prop.PropertyType == typeof(bool) ? (bool.TryParse(value, out var b) ? b : throw new ArgumentException($"{kv[0]} must be true or false, not '{value}'."))
                     : throw new ArgumentException($"{kv[0]} is not an int or a bool.");
            prop.SetValue(copy, v);
        }
        return copy;
    }

    private static string Line(GameResult r) =>
        $"seed {r.Seed,3}: Hand {r.HandLevel,-6} vs Collective {r.CollectiveLevel,-6} -> {(r.Winner is Side w ? $"{w} wins day {r.Day}" : (r.End == "stall" ? "stalled, day " : "no winner by day ") + r.Day),-26} " +
        $"systems {r.HandSystems}/{r.CollectiveSystems}, HQ found {(r.HqFoundDay is int h ? "day " + h : "never")}, captures {r.HandCaptures}/{r.CollectiveCaptures}";

    internal static List<int> ParseSeeds(string s)
    {
        if (s.Contains('-')) { var p = s.Split('-'); int lo = int.Parse(p[0], CultureInfo.InvariantCulture), hi = int.Parse(p[1], CultureInfo.InvariantCulture); if (hi < lo) throw new ArgumentException($"--seeds {s}: the range must go up (e.g. 3-5)."); return Enumerable.Range(lo, hi - lo + 1).ToList(); }
        if (s.Contains(',')) return s.Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToList();
        int n = int.Parse(s, CultureInfo.InvariantCulture); return Enumerable.Range(1, n).ToList();
    }

    private static string Median(IEnumerable<int> xs)
    {
        var l = xs.OrderBy(x => x).ToList();
        return l.Count == 0 ? "-" : l[l.Count / 2].ToString(CultureInfo.InvariantCulture);
    }

    private static string Mean(IEnumerable<double> xs)
    {
        var l = xs.ToList();
        return l.Count == 0 ? "-" : l.Average().ToString("F1", CultureInfo.InvariantCulture);
    }
}
