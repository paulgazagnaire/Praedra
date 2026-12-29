using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Of big ships that get their orders in the same tick the smaller gives up its flight for the bigger one only when that one has done looking for its own. rule: m7-space-battle §7.10</summary>
public class SpaceItsChoiceTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    // ships of this test's own, among the wrecks of one place: its fight may get other fleets
    private static readonly SpaceFight Wrecks = SpaceFight.Load(Design, "among-the-dead") with { Side = 0, Attacker = 0, Fleets = ImmutableArray.Create(SpaceFleet.Parse("Mandate+Decree II+Statute+Warrant"), SpaceFleet.Parse("Rake")) };

    // m7-space-battle T859: four big ships are sent across one another in one tick, left and right change places, 48 starts. Whoever goes first has a flight at once and often finds a better one within the first
    // second. The others do not throw theirs away for each of them: in the first five seconds at most a third as often as without the switch. Later, when it flies what it has chosen, they make way for it as they did
    [Fact]
    public void TheyDoNotFollowEveryThought()
    {
        var (early, later) = Changes(true);
        var (before, beforeLater) = Changes(false);
        output.WriteLine($"another way in the first 5 s {early} times, {before} without; in the 25 s after {later}, {beforeLater} without");
        Assert.True(before >= 15 && early * 3 <= before, $"{early} of {before}");
        Assert.True(later * 4 >= beforeLater * 3, $"later {later} of {beforeLater}");
    }

    // m7-space-battle T865: the same four with four Writs, 24 starts. While a bigger one waits to ask a big friend it asks the small ones once, not in every tick (a critic found it: up to 51 ticks running, and no Writ could finish looking)
    [Fact]
    public void TheSmallOnesAreAskedOnce()
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { Guns = false });
        var fight = Wrecks with { Fleets = ImmutableArray.Create(SpaceFleet.Parse("Mandate+Decree II+Statute+Warrant+Writ*4"), SpaceFleet.Parse("Rake")) };
        var longest = new int[24];
        Parallel.For(0, longest.Length, k =>
        {
            ulong start = (ulong)k + 1;
            var b = SB.Create(fight.Scene(Design, data, start), data, start, false, true);
            var own = b.Ships.Where(s => s.Side == 0).ToList();
            long x = (long)own.Average(s => s.M.Xmm);
            foreach (var s in own) b.Submit(SpaceOrder.Move(s.Id, (2 * x - s.M.Xmm, s.M.Ymm + 6000 * M)));
            var running = new int[b.Ships.Count];
            for (int t = 0; t < 100; t++)
            {
                var had = own.ToDictionary(s => s.Id, s => s.Search);
                b.Step();
                foreach (var s in own) longest[k] = Math.Max(longest[k], running[s.Id] = s.Search != null && had[s.Id] != null && s.Search != had[s.Id] ? running[s.Id] + 1 : 0);
            }
        });
        output.WriteLine($"a search begun anew in so many ticks running, by start: {string.Join(' ', longest)}");
        Assert.True(longest.Max() < 3, string.Join(' ', longest));
    }

    /// <summary>How often a big ship that had a flight took another one because somebody was in its way: in the first five seconds after the order, and in the 25 after those.</summary>
    private static (int Early, int Later) Changes(bool waits)
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { Guns = false, WaitsForItsChoice = waits });
        var n = new (int Early, int Later)[48];
        Parallel.For(0, n.Length, k =>
        {
            ulong start = (ulong)k + 1;
            var b = SB.Create(Wrecks.Scene(Design, data, start), data, start, false, true);
            var own = b.Ships.Where(s => s.Side == 0).ToList();
            long x = (long)own.Average(s => s.M.Xmm);
            foreach (var s in own) b.Submit(SpaceOrder.Move(s.Id, (2 * x - s.M.Xmm, s.M.Ymm + 6000 * M)));
            for (int t = 0; t < 300; t++)
            {
                var had = own.ToDictionary(s => s.Id, s => s.CurrentPlan != null);
                b.Step();
                int c = b.DrainEvents().OfType<PlanMade>().Count(e => e.Why == PlanReason.Blocked && had.GetValueOrDefault(e.Ship));
                if (t < 50) n[k].Early += c; else n[k].Later += c;
            }
        });
        return (n.Sum(v => v.Early), n.Sum(v => v.Later));
    }
}
