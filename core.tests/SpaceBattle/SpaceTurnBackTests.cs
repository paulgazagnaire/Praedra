using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer does not send its big ships forward and back. Rule sheet: m7-space-battle §30.4 (It does not send a big ship back).</summary>
public class SpaceTurnBackTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T720: four fights, two starts each, the first five minutes against the simple leader: how often a big ship of the computer that has an order is sent more than 100 degrees off it before it could have made
    // half a turn, while it still had 500 m or more to go. With the rule at most a third as often as without it, and less than twice a battle
    [Theory]
    [InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void NoBigShipIsSentForwardAndBack(AdmiralGrade grade)
    {
        string[] fights = ["what-the-hand-left", "among-the-dead", "no-cover", "thunderheads"]; const int Starts = 2;
        var dials = Real.Admirals[(int)grade]; Assert.True(dials.TurnBackMargin > 0);
        int with = Count(dials), without = Count(dials with { TurnBackMargin = 0 });
        output.WriteLine($"{grade}: sent back {with} times in {fights.Length * Starts} battles, without the rule {without}");
        Assert.True(with * 3 <= without); Assert.True(with < 2 * fights.Length * Starts);

        int Count(AdmiralDials d)
        {
            int back = 0;
            Parallel.For(0, fights.Length * Starts, k =>
            {
                ulong n = 61 + (ulong)(k % Starts); var fight = SpaceFight.Load(Design, fights[k / Starts]); int side = 1 - fight.Side;
                var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, true);
                var foe = new ComputerAdmiral(side, d, n); var you = new SimpleEnemy(fight.Side);
                var last = new Dictionary<int, (int At, long X, long Y)>();
                while (b.Result == null && b.Tick < 3000)
                {
                    b.Step();
                    foreach (var o in foe.Think(b.View(side)))
                    {
                        b.Submit(o);
                        if (o.Ship >= b.Ships.Count || b.Ships[o.Ship] is not { Class.Small: false } s) continue;
                        if (o.Kind is not (SpaceOrderKind.Move or SpaceOrderKind.Attack)) { last.Remove(s.Id); continue; }
                        var to = o.Kind == SpaceOrderKind.Move ? o.Points[^1] : (b.Ships[o.Target].M.Xmm, b.Ships[o.Target].M.Ymm);
                        if (last.TryGetValue(s.Id, out var had) && b.Tick - had.At < 2 * s.Class.QuarterTicks && SpaceMath.Length(had.X - s.M.Xmm, had.Y - s.M.Ymm) > 500_000
                            && Math.Abs(SpaceMath.Delta(SpaceMath.Direction(had.X - s.M.Xmm, had.Y - s.M.Ymm), SpaceMath.Direction(to.Item1 - s.M.Xmm, to.Item2 - s.M.Ymm))) > 100 * SpaceMath.Degree) Interlocked.Increment(ref back);
                        last[s.Id] = (b.Tick, to.Item1, to.Item2);
                    }
                    foreach (var o in you.Think(b.View(fight.Side))) b.Submit(o);
                }
            });
            return back;
        }
    }
}
