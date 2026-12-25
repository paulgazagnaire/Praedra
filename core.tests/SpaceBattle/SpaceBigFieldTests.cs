using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The biggest battle there is: eight ships and twelve squadrons on each side among 60 rocks on a field 22 km wide. rule: m7-space-battle §7.4 (The work is shared out)</summary>
public class SpaceBigFieldTests(ITestOutputHelper output)
{
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Path.Combine(TestData.RepoRoot, "data", "design")));
    private const long Radius = 11_000 * M, Room = 700 * M; // between two rocks, most of the time: some stand closer

    private static SpaceScene Big(ulong seed)
    {
        var rng = new GameRng(seed);
        var rocks = new List<SpaceShape>();
        while (rocks.Count < 60)
        {
            long r = rng.NextInt(120, 650) * M, x = rng.NextInt(-10_100, 10_100) * M, y = rng.NextInt(-10_100, 10_100) * M;
            int along = rng.NextInt(0, 359) * Deg, n = rng.NextInt(1, 4);
            // not beyond the edge, and not where the fleets begin
            if (SpaceMath.Length(x, y) > Radius - 900 * M || Math.Abs(y) > 5800 * M && Math.Abs(x) < 6500 * M) continue;
            var circles = Enumerable.Range(0, n).Select(k => new Circle(x + SpaceMath.Scale(r * 11 / 10 * k, SpaceMath.Sin(along)), y + SpaceMath.Scale(r * 11 / 10 * k, SpaceMath.Cos(along)), r * (100 - 12 * k) / 100)).ToImmutableArray();
            if (rng.NextInt(0, 11) > 0 && rocks.SelectMany(q => q.Circles).Any(o => circles.Any(c => SpaceMath.Length(o.X - c.X, o.Y - c.Y) < o.R + c.R + Room))) continue;
            rocks.Add(new SpaceShape(rocks.Count, "medium", circles));
        }
        SpaceStart[] Fleet(string big, string small, int south) => Enumerable.Range(0, 8).Select(i => At(i is 0 or 1 or 5 ? big : small, (i - 3) * 1000 - 500, -south * (8600 + i % 2 * 500), south > 0 ? 0 : 180)).ToArray();
        return new SpaceScene("big", Radius, rocks.ToImmutableArray(), ImmutableArray<SpaceShape>.Empty, [.. Fleet("Mandate", "Writ", 1), .. Fleet("Rake", "Wasp", -1)])
        {
            Squadrons = Wings(7900),
        };
    }

    private const int LongestWait = 250; // the Admiral's mark for a stand: never over 25 s

    /// <summary>Twelve squadrons on each side, so far from the middle in metres, flying at each other.</summary>
    private static ImmutableArray<SquadronStart> Wings(long off)
    {
        SquadronStart[] Wing(int south, params string[] four) => Enumerable.Range(0, 12).Select(i => new SquadronStart(four[i % 4], -1, (i - 6) * 600 * M, -south * off * M, south > 0 ? 0 : 180 * Deg)).ToArray();
        return [.. Wing(1, "Sickle", "Thresher", "Gleaner", "Winnower"), .. Wing(-1, "Fang", "Ox", "Swift", "Breaker")];
    }

    private static void Fight(SB b, int ticks, Action<Action> step)
    {
        var heads = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Tick < ticks && b.Result == null)
        {
            step(b.Step);
            b.DrainEvents();
            for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
        }
    }

    // m7-space-battle T145: 16 ships and 24 squadrons in The Belt, the place with the most rocks, fight for three minutes, some are lost, and nobody waits longer than 25 s for its turn to look for a way; the record fights it again to the same state
    [Fact]
    public void TheBiggestBattleIsFoughtAgainToTheMillimetre()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var hand = SpaceFleet.Of("Mandate", "Mandate", "Mandate", "Writ", "Writ", "Writ", "Writ", "Writ"); var collective = SpaceFleet.Of("Rake", "Rake", "Rake", "Wasp", "Wasp", "Wasp", "Wasp", "Wasp");
        var scene = SpaceScene.Of(SpaceGround.Load(design, "belt"), hand, collective, 0, 1, Real) with { Squadrons = Wings(4500) };
        Assert.True(scene.RockCircles.Length > 100);
        var b = SB.Create(scene, Real, 1, true, true);
        Assert.Equal((16, 24), (b.Ships.Count, b.Fighters.Count));
        var none = new int[b.Ships.Count];
        Fight(b, 1800, step =>
        {
            step();
            foreach (var s in b.Ships)
            {
                none[s.Id] = !s.Gone && s.Order != null && !s.EnginesOut && s.Plan == null ? none[s.Id] + 1 : 0;
                Assert.True(none[s.Id] <= LongestWait, $"{s.Class.Name} {s.Id} has had no way for {none[s.Id]} ticks at {b.Tick}");
            }
        });
        Assert.Contains(b.Fighters, f => f.Gone);
        var again = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(b.StateHash(), again.Again(design, Real).StateHash());
        Assert.Null(again.PartsAt);
    }

    // m7-space-battle T134: the same battle, and how long a tick takes. The marks of file 71 (3 ms on average, none over 20) are for the player's machine, which has nothing else to do; a machine that
    // checks code is slower and shared, so here it is twice the average, and one tick in a hundred may take 40
    [Fact, Trait("Category", "Speed")]
    public void TheBiggestBattleIsFastEnough()
    {
        var times = new List<double>();
        foreach (ulong seed in new ulong[] { 1, 2 })
        {
            var b = SB.Create(Big(seed), Real, seed, false, true);
            Fight(b, 2400, step => { long t = Stopwatch.GetTimestamp(); step(); if (seed > 1 || b.Tick > 100) times.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); }); // the first hundred warm up
        }
        times.Sort();
        string all = $"{times.Count} ticks: {times.Average():F2} ms on average, 99 of 100 under {times[times.Count * 99 / 100]:F1}, the longest {times[^1]:F1}, over 20 ms {times.Count(t => t > 20)}";
        output.WriteLine(all);
        Assert.True(times.Average() < 6 && times[times.Count * 99 / 100] < 40, all);
    }
}
