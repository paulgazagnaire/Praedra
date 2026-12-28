using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The enemy does not come the same way every time, also where it knows one plan only. Rule sheet: m7-space-battle §30.3 (From one side; Paul, 2026-11-19: it must not be predictable).</summary>
public class SpaceOneSideTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private const int LineM = 800; // from ship to ship in its line, sheet 30.3

    /// <summary>How far to starboard (+) or to port (-) of the way to the other fleet each of its big ships is after 30 s, in metres. Nobody leads the others: they lie still.</summary>
    private static List<long> Asides(SpaceFight fight, ulong n, AdmiralDials dials)
    {
        int side = 1 - fight.Side; var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, true); var foe = new ComputerAdmiral(side, dials, n);
        (long X, long Y) Middle(int of) { var all = b.Ships.Where(s => s.Side == of && !s.Class.Small && !b.Scene.Ships[s.Id].Waits).ToList(); return (all.Sum(s => s.M.Xmm) / all.Count, all.Sum(s => s.M.Ymm) / all.Count); }
        var (from, to) = (Middle(side), Middle(fight.Side)); int way = SpaceMath.Direction(to.X - from.X, to.Y - from.Y);
        while (b.Tick < 300 && b.Result == null) { b.Step(); foreach (var o in foe.Think(b.View(side))) b.Submit(o); }
        return b.Ships.Where(s => s.Side == side && !s.Class.Small && !s.Gone && !b.Scene.Ships[s.Id].Waits)
            .Select(s => (SpaceMath.Scale(s.M.Xmm - from.X, SpaceMath.Cos(way)) - SpaceMath.Scale(s.M.Ymm - from.Y, SpaceMath.Sin(way))) / 1000).ToList();
    }

    // m7-space-battle T706: on Normal, twelve starts of each fight in which it knows one plan only and has room beside the straight way, against the same start without the rule. Some come, or wait, exactly as before, some to port and some
    // to starboard, by 300 m and more in the middle after 30 s; and its big ships stay together: they are spread no wider than side by side in a line, or than without the rule, and 800 m
    [Theory, InlineData("the-convoy"), InlineData("burn-the-books"), InlineData("white-lie"), InlineData("no-cover"), InlineData("rose-weather"), InlineData("black-morning"), InlineData("two-lamps")]
    public void ItComesFromAheadFromTheLeftAndFromTheRight(string id)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id); var normal = Real.Admirals[(int)AdmiralGrade.Normal];
        Assert.True(normal.FromOneSide); Assert.True(Real.Admirals[(int)AdmiralGrade.Hard].FromOneSide); Assert.False(Real.Admirals[(int)AdmiralGrade.Easy].FromOneSide); // a beginner sends them one after another
        var by = new long[12]; var alone = new List<string>();
        Parallel.For(0, by.Length, i =>
        {
            ulong n = (ulong)i + 1;
            var (with, without) = (Asides(fight, n, normal), Asides(fight, n, normal with { FromOneSide = false }));
            var apart = with.Zip(without, (a, z) => a - z).ToList(); by[i] = apart.Sum() / apart.Count;
            if (with.Max() - with.Min() > Math.Max(LineM * (with.Count - 1), without.Max() - without.Min()) + 800) lock (alone) alone.Add($"start {n}: {string.Join(" ", with)} metres beside the way, without the rule {string.Join(" ", without)}");
        });
        output.WriteLine($"{id}: {string.Join(" ", by)}");
        Assert.True(by.Count(m => m == 0) >= 2 && by.Count(m => m <= -300) >= 2 && by.Count(m => m >= 300) >= 2, string.Join(" ", by));
        Assert.Empty(alone);
    }

    // m7-space-battle T707: a hundred numbers of each fight on Normal: it knows three ways to come, or to wait, at least, and takes none of them more often than 60 times. A way is a plan and a side. Before the rule eleven of the sixteen
    // fights had one way that it took 96 times of 100 and more
    [Fact]
    public void NoFightKnowsOneWayOnly()
    {
        var wrong = new List<string>(); int fights = 0;
        foreach (var fight in SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty))
        {
            var ways = new SortedDictionary<string, int>(StringComparer.Ordinal); fights++;
            for (ulong n = 1; n <= 100; n++)
            {
                var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); int side = 1 - fight.Side;
                var foe = (ComputerAdmiral)SpaceFight.Enemy(scene, side, AdmiralGrade.Normal, n);
                b.Step(); foe.Think(b.View(side));
                string way = foe.Way.ToString(); ways[way] = ways.GetValueOrDefault(way) + 1;
            }
            string all = $"{fight.Id}: {string.Join(", ", ways.Select(w => $"{w.Key} {w.Value}"))}"; output.WriteLine(all);
            if (ways.Count < 3 || ways.Values.Max() > 60) wrong.Add(all);
        }
        Assert.Equal(16, fights);
        Assert.Empty(wrong);
    }
}
