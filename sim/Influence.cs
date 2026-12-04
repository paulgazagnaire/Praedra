using System.Collections.Concurrent;
using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Influence;
using Praedra.Core.Setup;
using Praedra.Core.Support;

// Influence zones what-if (m6-influence-zones DRAFT): plays AI-vs-AI games and, on sample days, works out the influence map under several
// sets of numbers (a picture only, nothing changed), then prints per set and side: systems projecting, systems inside the zone, neutral
// worlds engulfed, contested worlds, enemy worlds inside your zone, clusters and the reach of small and big clusters. --settings can turn the
// real conversion on (InfluenceZones=true) to see what it does to a game. Reads state only; draws no random numbers.
internal static class InfluenceReport
{
    public const string Usage = """
          dotnet run --project sim -c Release -- influence [--seeds 1-8] [--days 3000] [--levels hh] [--at 0,360,1000,2000,3000] [--jobs 4] [--settings K=V,...]
        influence plays each seed (fog on, MedA start) and on each --at day works out the influence zones under the draft sets of numbers
        (Tight, Draft, Wide, PerSystem, NoGrowth), a picture only. It prints means over the seeds per set, day and side. With
        --settings InfluenceZones=true the Draft conversion really runs and the end lines show who won and how many neutral worlds joined by it.
        """;

    private static readonly (string Name, InfluenceParams P)[] Sets =
    {
        ("Tight", new InfluenceParams { FullRadius = 30, GrowthStep = 4, MaxRadius = 60 }),
        ("Draft", new InfluenceParams()),
        ("Wide", new InfluenceParams { FullRadius = 50, GrowthStep = 8, MaxRadius = 100 }),
        ("PerSystem", new InfluenceParams { Growth = InfluenceGrowth.PerSystem, GrowthStep = 1 }),
        ("NoGrowth", new InfluenceParams { Growth = InfluenceGrowth.None }),
    };

    private sealed record Sample(string Set, int Day, Side Side, int Held, int Projecting, int InZone, int Neutral, int Contested, int EnemyIn,
                                 int Clusters, int Biggest, int RadiusSmall, int RadiusBig, int NeutralLeft);

    public static int Run(string[] a)
    {
        var seeds = Enumerable.Range(1, 8).ToList(); int days = 3000, jobs = Environment.ProcessorCount; string levels = "hh"; string? spec = null;
        var at = new List<int> { 0, 360, 1000, 2000, 3000 };
        for (int i = 0; i < a.Length; i++)
        {
            string key = a[i];
            string Next() => ++i < a.Length ? a[i] : throw new ArgumentException($"{key} needs a value.");
            switch (key)
            {
                case "--seeds": seeds = Tourney.ParseSeeds(Next()); break;
                case "--days": days = int.Parse(Next()); break;
                case "--jobs": jobs = int.Parse(Next()); break;
                case "--levels": levels = Next(); break;
                case "--at": at = Next().Split(',').Select(int.Parse).ToList(); break;
                case "--settings": spec = Next(); break;
                default: throw new ArgumentException($"Unknown option '{key}'.");
            }
        }
        AiLevel L(char c) => c switch { 'e' => AiLevel.Easy, 'm' => AiLevel.Medium, _ => AiLevel.Hard };
        var settings = Tourney.SettingsWith(spec);
        NewGame.Create(new NewGameOptions { Seed = seeds[0], Preset = StartPreset.MedA });
        var samples = new ConcurrentBag<Sample>();
        var ends = new ConcurrentBag<string>();
        var joined = new ConcurrentBag<(Side Side, int Count)>();
        var winners = new ConcurrentBag<Side?>();
        var neutralSupport = new ConcurrentBag<int>();
        Parallel.ForEach(seeds, new ParallelOptions { MaxDegreeOfParallelism = jobs }, seed =>
        {
            var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = settings });
            var match = new AiMatch(host, AiLevels.For(L(levels[0])), AiLevels.For(L(levels[1])));
            var g = host.Data.Galaxy;
            foreach (var s in g.Systems) if (host.Fleets.OwnerOf(s.Name) == null && !host.Economy.IsDestroyed(s.Name)) neutralSupport.Add(host.Economy.SupportOf(s.Name, Side.Collective));
            void Measure()
            {
                foreach (var (name, p) in Sets)
                {
                    var map = host.Influence.Compute(p);
                    foreach (var side in new[] { Side.Hand, Side.Collective })
                    {
                        int held = 0, proj = 0, inZone = 0, neutral = 0, contested = 0, enemyIn = 0, neutralLeft = 0;
                        for (int i = 0; i < g.Systems.Count; i++)
                        {
                            var h = host.Fleets.OwnerOf(g.Systems[i].Name);
                            if (h == side) held++;
                            if (h == side && map.Radius[i] > 0) proj++;
                            if (h == null && !host.Economy.IsDestroyed(g.Systems[i].Name)) neutralLeft++;
                            if (map.Contested[i] && map.PressureOf(i, side) >= 0) contested++;
                            if (map.Zone[i] != side) continue;
                            inZone++;
                            if (h == null) neutral++; else if (h != side) enemyIn++;
                        }
                        var cl = map.Clusters.Where(c => c.Side == side).ToList();
                        int R(Func<InfluenceCluster, bool> f) { var c = cl.Where(f).ToList(); return c.Count == 0 ? -1 : (int)c.Average(x => x.Members.Average(m => map.Radius[m])); }
                        samples.Add(new Sample(name, host.Game.Day, side, held, proj, inZone, neutral, contested, enemyIn, cl.Count,
                                               cl.Count == 0 ? 0 : cl.Max(c => c.Members.Count), R(c => c.Members.Count <= 4), R(c => c.Members.Count >= 20), neutralLeft));
                    }
                }
            }
            if (at.Contains(0)) Measure();
            while (host.Game.Day < days && host.Victory.Winner == null)
            {
                match.Step();
                if (at.Contains(host.Game.Day)) Measure();
            }
            winners.Add(host.Victory.Winner);
            foreach (var side in new[] { Side.Hand, Side.Collective })
            {
                // neutral worlds that joined a side by support on a day the influence tick moved them (the tick and the join share the day)
                var tickDays = host.Game.Events.OfType<SupportChanged>().Where(e => e.Cause == SupportCause.Influence).Select(e => (e.Day, e.System)).ToHashSet();
                joined.Add((side, host.Game.Events.OfType<SystemCaptured>().Count(c => c.From == null && c.To == side && tickDays.Contains((c.Day, c.System)))));
            }
            lock (ends) Console.Error.WriteLine($"  seed {seed} done day {host.Game.Day}, winner {host.Victory.Winner?.ToString() ?? "none"}");
        });
        var ns = neutralSupport.OrderBy(x => x).ToList();
        if (ns.Count > 0)
            Console.WriteLine($"Day-0 neutral worlds: {ns.Count / seeds.Count} per game; Collective support p10 {ns[ns.Count / 10]}, p25 {ns[ns.Count / 4]}, median {ns[ns.Count / 2]}, p75 {ns[ns.Count * 3 / 4]}, p90 {ns[ns.Count * 9 / 10]}; " +
                              $"within 10 of joining the Hand (<=50) {100 * ns.Count(x => x <= 50) / ns.Count}%, the Collective (>=50) {100 * ns.Count(x => x >= 50) / ns.Count}%.");
        Console.WriteLine($"Settings: {spec ?? "(defaults, conversion off)"}; levels {levels}; seeds {string.Join(",", seeds)}; winners: Hand {winners.Count(w => w == Side.Hand)}, Collective {winners.Count(w => w == Side.Collective)}, none {winners.Count(w => w == null)}.");
        if (settings?.InfluenceZones == true)
            Console.WriteLine($"Neutral worlds joined on an influence tick, mean per game: Hand {joined.Where(j => j.Side == Side.Hand).Average(j => j.Count):0.0}, Collective {joined.Where(j => j.Side == Side.Collective).Average(j => j.Count):0.0}.");
        Console.WriteLine("set,day,side,held,projecting,in_zone,neutral_engulfed,contested,enemy_worlds_in_zone,clusters,biggest_cluster,radius_clusters_le4,radius_clusters_ge20,neutral_left");
        foreach (var grp in samples.GroupBy(s => (s.Set, s.Day, s.Side)).OrderBy(x => Array.FindIndex(Sets, t => t.Name == x.Key.Set)).ThenBy(x => x.Key.Day).ThenBy(x => x.Key.Side))
        {
            double M(Func<Sample, int> f) => grp.Average(f);
            double MR(Func<Sample, int> f) { var v = grp.Select(f).Where(x => x >= 0).ToList(); return v.Count == 0 ? -1 : v.Average(); }
            Console.WriteLine($"{grp.Key.Set},{grp.Key.Day},{grp.Key.Side},{M(s => s.Held):0},{M(s => s.Projecting):0},{M(s => s.InZone):0},{M(s => s.Neutral):0},{M(s => s.Contested):0},{M(s => s.EnemyIn):0},{M(s => s.Clusters):0},{M(s => s.Biggest):0},{MR(s => s.RadiusSmall):0},{MR(s => s.RadiusBig):0},{M(s => s.NeutralLeft):0} (n={grp.Count()})");
        }
        return 0;
    }
}
