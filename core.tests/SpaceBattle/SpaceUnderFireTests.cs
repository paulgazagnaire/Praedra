using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Small ships that are being hit. rule: m7-space-battle §10.7</summary>
public class SpaceUnderFireTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T624 (§10.7, order 174): the fourteen named fights, two starts each, with the guns, the simple leader against the Normal admiral. A small ship on an attack or an escort that has been struck
    // in the last five seconds does not lie there: slower than a tenth of its top speed for longer than a second for at most 9 s a battle, all small ships together (6 now over 56 battles, 12 without the rule)
    [Fact, Trait("Category", "Play")]
    public void NoSmallShipLiesInTheFire()
    {
        var fights = SpaceFight.All(Design);
        int all = 0; long slow = 0, stands = 0;
        Parallel.For(0, 2 * fights.Length, i =>
        {
            var fight = fights[i % fights.Length];
            ulong start = 201 + (ulong)(i / fights.Length);
            int me = fight.Side;
            var scene = fight.Scene(Design, Real, start);
            var b = SB.Create(scene, Real, start, false, true);
            ISpaceCommander mine = new SimpleEnemy(me);
            var foe = SpaceFight.Enemy(scene, 1 - me, AdmiralGrade.Normal, start);
            var hit = new Dictionary<int, int>();
            var still = new Dictionary<int, int>();
            while (b.Result == null && b.Tick < 9000)
            {
                b.Step();
                foreach (var e in b.DrainEvents().OfType<TurnLanded>().Where(e => e is { Hits: > 0, Target: >= 0 })) hit[e.Target] = b.Tick;
                foreach (var s in b.Ships.Where(s => s.Class.Small))
                {
                    bool lies = !s.Gone && !s.Adrift && !s.EnginesOut && !s.Caught && s.CurrentOrder is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort }
                        && s.Motion.Speed * 10 < s.Class.TopSpeed && b.Tick - hit.GetValueOrDefault(s.Id, -1000) <= 50;
                    int n = still.GetValueOrDefault(s.Id);
                    if (!lies && n > 10) { Interlocked.Add(ref slow, n); Interlocked.Increment(ref stands); }
                    still[s.Id] = lies ? n + 1 : 0;
                }
                foreach (var o in mine.Think(b.View(me))) b.Submit(o);
                foreach (var o in foe.Think(b.View(1 - me))) b.Submit(o);
            }
            Interlocked.Increment(ref all);
        });
        output.WriteLine($"{all} battles: {stands * 1.0 / all:F1} stands and {slow / 10.0 / all:F1} s a battle");
        Assert.True(slow <= 90 * all, $"{stands * 1.0 / all:F1} stands and {slow / 10.0 / all:F1} s a battle");
    }
}
