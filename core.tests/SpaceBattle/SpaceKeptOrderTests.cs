using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer lets a big ship finish what it was told. Rule sheet: m7-space-battle §30.6.</summary>
public class SpaceKeptOrderTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T720: four fights, two starts each, the first five minutes against the simple leader. How often a big ship of the computer gets another Move or Attack before the time for half a turn
    // is over, although it is not hurt and what it was told can still be done: with the rule at most a quarter as often as without it
    [Theory, Trait("Category", "Play")]
    [InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void ABigShipFinishesWhatItWasTold(AdmiralGrade grade)
    {
        string[] fights = ["what-the-hand-left", "among-the-dead", "no-cover", "thunderheads"];
        const int Starts = 2;
        var dials = Real.Admirals[(int)grade];
        Assert.True(dials.BigKeepPercent > 0);
        int with = Count(dials), without = Count(dials with { BigKeepPercent = 0 });
        output.WriteLine($"{grade}: {with} orders that came too soon in {fights.Length * Starts} battles, without the rule {without}");
        Assert.True(with * 4 <= without, $"{with} with the rule, {without} without");

        int Count(AdmiralDials d)
        {
            int soon = 0;
            Parallel.For(0, fights.Length * Starts, k =>
            {
                ulong n = 61 + (ulong)(k % Starts);
                var fight = SpaceFight.Load(Design, fights[k / Starts]);
                int side = 1 - fight.Side;
                var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, true);
                var foe = new ComputerAdmiral(side, d, n);
                var you = new SimpleEnemy(fight.Side);
                var told = new Dictionary<int, int>();
                while (b.Result == null && b.Tick < 3000)
                {
                    b.Step();
                    foreach (var o in foe.Think(b.View(side)))
                    {
                        if (o.Ship >= 0 && o.Ship < b.Ships.Count && b.Ships[o.Ship] is { Class.Small: false } s)
                        {
                            bool goes = o.Kind is SpaceOrderKind.Move or SpaceOrderKind.Attack, hurt = s.Hull * 100 < s.Class.HullMilli * 70;
                            if (goes && !hurt && s.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: >= 0 } old && !b.Ships[old.Target].Gone && told.TryGetValue(s.Id, out int at) && b.Tick - at < 2 * s.Class.QuarterTicks) Interlocked.Increment(ref soon);
                            told[s.Id] = b.Tick;
                        }
                        b.Submit(o);
                    }
                    foreach (var o in you.Think(b.View(fight.Side))) b.Submit(o);
                }
            });
            return soon;
        }
    }
}
