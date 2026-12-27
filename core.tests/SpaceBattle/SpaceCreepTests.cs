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

    // m7-space-battle T680: a big ship at full speed is told to attack somebody who lies 5 km off, 100 to 140 degrees to one side. From the moment its nose is within a quarter turn of him until it has him in
    // reach it is slower than 30 of 100 of its top speed for at most so many seconds on average (without the curve 18.7, 6.7, 7.6,
    // 5.8, 8.8 and 10.3)
    [Theory]
    [InlineData("Mandate", "Rake", 5)] [InlineData("Mandate II", "Rake", 4)] [InlineData("Decree", "Rake", 4)]
    [InlineData("Injunction", "Rake", 3)] [InlineData("Ark", "Mandate", 4)] [InlineData("Hauler", "Mandate", 5)]
    public void ItComesAboutInACurve(string who, string whom, int seconds)
    {
        var calm = With(p => p with { Fog = false, DamagePercent = 0, GoInShieldPercent = 100 }); // nobody waits outside for a shield to fall
        var slow = new List<int>();
        foreach (int off in new[] { 100, 110, 120, 130, 140 })
            foreach (int side in new[] { 1, -1 })
            {
                long to = SpaceMath.Wrap(off * side * (long)Deg);
                var b = Fight(calm, 1, Open, At(who, 0, -2000, 0) with { FullSpeed = true }, At(whom, SpaceMath.Scale(5000, SpaceMath.Sin((int)to)), SpaceMath.Scale(5000, SpaceMath.Cos((int)to)) - 2000, 0));
                b.Submit(SpaceOrder.Attack(0, 1));
                var (s, t) = (b.Ships[0], b.Ships[1]);
                int n = 0; bool turned = false;
                while (b.Tick < 1500 && SB.Gap(s.Class, s.M, t.Class, t.M) > s.Class.LongReachMm)
                {
                    b.Step();
                    turned |= Off(s.M.H, SpaceMath.Direction(t.M.Xmm - s.M.Xmm, t.M.Ymm - s.M.Ymm)) <= 90 * Deg;
                    if (turned && s.M.Speed * 10 < s.Class.TopSpeed * 3) n++;
                }
                Assert.True(b.Tick < 1500, "never there");
                slow.Add(n / 10);
            }
        output.WriteLine($"{who}: slow for {slow.Average():0.0} s, {string.Join(' ', slow)}");
        Assert.True(slow.Average() <= seconds, $"slow for {slow.Average():0.0} s on average: {string.Join(' ', slow)}");
    }

    // m7-space-battle T681: No Way Out from 16 starts: the Homeward and the Rake come towards the Hand's two big ships, who do not brake and wait for them. After 60 s both are 4.5 km further on in at least 12 of the
    // 16 (in 5 of them when an enemy who comes was taken to fly past them for half a minute)
    [Fact]
    public void ItDoesNotWaitForWhoeverComes()
    {
        var ways = new long[16];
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
        Assert.True(ways.Count(w => w > 4500) >= 12, $"{ways.Count(w => w > 4500)} of 16: {string.Join(' ', ways)}");
    }
}
