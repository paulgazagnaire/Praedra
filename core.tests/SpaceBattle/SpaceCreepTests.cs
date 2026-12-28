using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big ship does not creep after an attack order: it comes about in a curve, and it does not wait for an enemy who comes. rule: m7-space-battle §7.5, §10.6 (order 183)</summary>
public class SpaceCreepTests(ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design));

    // m7-space-battle T680: a big ship at full speed is told to attack somebody who lies 5 km off, 100 to 140 degrees to one side. From the order on until it has him in reach it is slower than a third of its top
    // speed for at most half as long as without the curve, and it is there no later
    [Theory]
    [InlineData("Mandate", "Rake")] [InlineData("Mandate II", "Rake")] [InlineData("Decree", "Rake")]
    [InlineData("Injunction", "Rake")] [InlineData("Ark", "Mandate")] [InlineData("Hauler", "Mandate")]
    public void ItComesAboutInACurve(string who, string whom)
    {
        var (slow, there) = Attacks(who, whom, p => p);
        var (slowBefore, thereBefore) = Attacks(who, whom, p => p with { CurvePercent = 0 });
        output.WriteLine($"{who}: slow for {slow:0.0} s, {slowBefore:0.0} without the curve; in reach after {there:0.0} s, {thereBefore:0.0} without it");
        Assert.True(slow * 2 <= slowBefore, $"slow for {slow:0.0} s, {slowBefore:0.0} without the curve");
        Assert.True(there <= thereBefore + 0.5, $"in reach after {there:0.0} s, {thereBefore:0.0} without the curve");
    }

    private static (double Slow, double There) Attacks(string who, string whom, Func<SpaceParams, SpaceParams> change)
    {
        var calm = With(p => change(p with { Fog = false, DamagePercent = 0, GoInShieldPercent = 100 })); // nobody waits outside for a shield to fall
        var runs = new List<(int Slow, int There)>();
        foreach (int off in new[] { 100, 110, 120, 130, 140 })
            foreach (int side in new[] { 1, -1 })
            {
                long to = SpaceMath.Wrap(off * side * (long)Deg);
                var b = Fight(calm, 1, Open, At(who, 0, -2000, 0) with { FullSpeed = true }, At(whom, SpaceMath.Scale(5000, SpaceMath.Sin((int)to)), SpaceMath.Scale(5000, SpaceMath.Cos((int)to)) - 2000, 0));
                b.Submit(SpaceOrder.Attack(0, 1));
                var (s, t) = (b.Ships[0], b.Ships[1]);
                int n = 0;
                while (b.Tick < 1500 && SB.Gap(s.Class, s.M, t.Class, t.M) > s.Class.LongReachMm) { b.Step(); if (s.M.Speed * 3 < s.Class.TopSpeed) n++; }
                Assert.True(b.Tick < 1500, "never there");
                runs.Add((n, b.Tick));
            }
        return (runs.Average(r => r.Slow) / 10, runs.Average(r => r.There) / 10);
    }

    // m7-space-battle T682: while a big ship that attacks somebody far off knows no way to him yet, it does not fly on with its nose where it was: in half a minute the nose comes round to him at least half
    // way, and the ship is not slow either
    [Theory]
    [InlineData("Mandate", 120)] [InlineData("Mandate", -170)] [InlineData("Edict", 90)] [InlineData("Rake", 150)] [InlineData("Decree", -100)]
    public void WithoutAWayItTurnsToItsEnemy(string who, int off)
    {
        var (c, foe) = (Real[who], Real["Homeward"]);
        int to = SpaceMath.Wrap(off * (long)Deg);
        var from = new Motion { VY = c.TopSpeed };
        var him = new Motion { X = SpaceMath.Scale(9000 * M, SpaceMath.Sin(to)) * 1000, Y = SpaceMath.Scale(9000 * M, SpaceMath.Cos(to)) * 1000 };
        var q = new PlanRequest(c, 0, from, Burners.Dark, 0, new[] { (him.Xmm, him.Ymm) }) { Attacks = true, KeepsWay = true };
        var p = new Planner(Open, Real.Params).KeepWay(new Search { Q = q, Rooms = [], Target = Mover.Seen(1, foe, him, true, Real.Params.PredictTicks) })!;
        int left = Off(p.Frames[^1].M.H, to) / Deg, slow = p.Frames.Count(f => f.M.Speed * 3 < c.TopSpeed);
        output.WriteLine($"{who} {off}: {left} degrees left after {p.Frames.Length / 10} s, slow for {slow / 10.0:0.0} s");
        Assert.InRange(left, 0, Math.Abs(off) / 2);
        Assert.InRange(slow, 0, p.Frames.Length / 4);
    }

    // m7-space-battle T681: No Way Out from 24 starts: the Homeward and the Rake come towards the Hand's two big ships, who do not brake and wait for them. After 60 s both are 4.5 km further on in at least 18 of the
    // 24 (in 8 of them when an enemy who comes was taken to fly past them for half a minute)
    [Fact]
    public void ItDoesNotWaitForWhoeverComes()
    {
        var ways = new long[24];
        Parallel.For(0, ways.Length, k =>
        {
            ulong seed = (ulong)k + 1;
            var b = SB.Create(SpaceFight.Load(Design, "no-way-out").Scene(Design, Real, seed), Real, seed, false, true);
            var heads = new ISpaceCommander[] { new ComputerAdmiral(0, AdmiralGrade.Normal, seed), new SimpleEnemy(1) };
            var big = b.Ships.Where(s => s.Side == 0 && !s.Class.Small).ToList();
            var from = big.Select(s => s.M.Ymm).ToList();
            while (b.Tick < 600)
            {
                b.Step();
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
            }
            ways[k] = big.Select((s, i) => s.M.Ymm - from[i]).Min() / 1000;
        });
        output.WriteLine($"the one that is further back, m: {string.Join(' ', ways)}");
        Assert.True(ways.Count(w => w > 4500) >= 18, $"{ways.Count(w => w > 4500)} of 24: {string.Join(' ', ways)}");
    }
}
