using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big ship that flies round its target does not brake to creep while its way is still good. Rule sheet: m7-space-battle §10.3, §10.11.</summary>
public class SpaceFliesRoundTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private const int Most = 90; // half way between the count with the rule, 50, and the one without it, 131

    // m7-space-battle T752: Among the Dead, four minutes, one tap for the whole fleet on the nearest big enemy and the next one only when that is dead. So often a big ship on its way round its target, at half its top speed
    // and more, with ten seconds of that way left and no new order, gives it up to creep or to lie somewhere, all of them in twelve starts together
    [Fact]
    public void TheyFlyTheirWayRoundToItsEnd()
    {
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
        var fight = SpaceFight.All(Design).Single(f => f.Id == "among-the-dead");
        var times = new int[12];
        Parallel.For(0, times.Length, k =>
        {
            ulong start = (ulong)k + 1;
            var scene = fight.Scene(Design, real, start);
            var b = SB.Create(scene, real, start, false, true);
            var foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, start);
            var round = new (int Until, int Target)[b.Ships.Count];
            int prey = -1;
            while (b.Result == null && b.Tick < 2400)
            {
                b.Step(); b.DrainEvents();
                foreach (var s in b.Ships.Where(s => s.Class is { Small: false, SideOn: true }))
                {
                    int target = !s.Gone && s.EngineHits == 0 && s.Order is { Kind: SpaceOrderKind.Attack } o && !s.Attack.Lost ? o.Target : -1;
                    if (target >= 0 && target == round[s.Id].Target && s.Attack.Holding && round[s.Id].Until - b.Tick >= 100 && s.M.Speed * 2 >= s.Class.TopSpeed) times[k]++;
                    round[s.Id] = (s.Attack.Holding || s.Attack.Approaching || s.Plan == null ? 0 : s.Plan.Arrive, target);
                }
                if (b.Tick % 30 == 1 && (prey < 0 || b.Ships[prey].Gone)) prey = Tap(b, fight.Side);
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
            }
        });
        output.WriteLine($"{times.Sum()} times: {string.Join(" ", times)}");
        Assert.True(times.Sum() <= Most, $"{times.Sum()} times");
    }

    /// <summary>One tap for everybody: on the nearest big enemy in sight, else on the nearest mark.</summary>
    private static int Tap(SB b, int side)
    {
        var v = b.View(side);
        var own = v.Ships.Where(s => s.Side == side && !SimpleEnemy.Drifts(s)).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).ToList();
        if (own.Count == 0) return -1;
        long Far(Motion m) => SpaceMath.Length(m.Xmm - own[0].Motion.Xmm, m.Ymm - own[0].Motion.Ymm);
        int prey = v.Ships.Where(s => s.Side != side && !s.Class.Small && !SimpleEnemy.Drifts(s)).OrderBy(s => Far(s.Motion)).Select(s => s.Id).FirstOrDefault(-1);
        var ids = own.Select(s => s.Id);
        if (prey >= 0) { foreach (var o in SB.AttackTogether(v, ids, prey)) b.Submit(o); return prey; }
        prey = v.Marks.OrderBy(m => Far(m.Motion)).ThenBy(m => m.Id).Select(m => m.Id).FirstOrDefault(-1);
        if (prey >= 0) foreach (var o in SB.HuntTogether(v, ids, prey, _ => AttackManner.Close)) b.Submit(o);
        return prey;
    }
}
