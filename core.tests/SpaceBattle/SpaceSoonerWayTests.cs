using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A ship on its way to an enemy that it cannot see yet keeps off the rocks and looks for a sooner way as one that was sent to a place does. Rule sheet: m7-space-battle §7.5, §7.10, §10.5.</summary>
public class SpaceSoonerWayTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private const int MostSeconds = 900; // half way between the count with the rule, 169, and the one without it, 1646

    // m7-space-battle T749: Night Shift, one tap on the Tender for the whole fleet in the first second and never another order. For so many seconds of the first two minutes the player's big ships fly ways on which they stop at
    // every corner, all of them in twelve starts together
    [Fact]
    public void TheyDoNotKeepAWayWithStops()
    {
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
        var fight = SpaceFight.All(Design).Single(f => f.Id == "night-shift");
        var ticks = new int[12];
        Parallel.For(0, ticks.Length, k =>
        {
            ulong start = (ulong)k + 1;
            var scene = fight.Scene(Design, real, start);
            var b = SB.Create(scene, real, start, false, true);
            var foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, start);
            while (b.Result == null && b.Tick < 1200)
            {
                b.Step(); b.DrainEvents();
                if (b.Tick == 1)
                {
                    var v = b.View(fight.Side);
                    foreach (var o in SB.HuntTogether(v, v.Ships.Where(s => s.Side == fight.Side).Select(s => s.Id), v.Marks.Single().Id, _ => AttackManner.Close)) b.Submit(o);
                }
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
                ticks[k] += b.Ships.Count(s => s.Side == fight.Side && !s.Class.Small && !s.Gone && s.Plan is { Kind: PlanKind.LastWay } p && b.Tick < p.Arrive);
            }
        });
        output.WriteLine($"{ticks.Sum() / 10} s with stops at every corner: {string.Join(" ", ticks.Select(t => t / 10))}");
        Assert.True(ticks.Sum() / 10 <= MostSeconds, $"{ticks.Sum() / 10} s with stops at every corner");
    }
}
