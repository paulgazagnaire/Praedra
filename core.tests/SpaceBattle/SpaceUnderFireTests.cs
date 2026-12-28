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
    // in the last five seconds does not lie there: slower than a tenth of its top speed for longer than a second for at most 9 s a battle, all small ships together (7 with the rule, 14 without). And it does
    // not get there by running away: they are under fire for at least two and a half minutes a battle (3.8), and of the time of their attacks they fly away from a target that they had in reach, out of reach
    // again, for at most 5.5 of 100 (3.1; 3.0 without the rule)
    [Fact, Trait("Category", "Play")]
    public void NoSmallShipLiesInTheFire()
    {
        var fights = SpaceFight.All(Design);
        int battles = 2 * fights.Length;
        long slow = 0, stands = 0, fire = 0, attacks = 0, flees = 0;
        Parallel.For(0, battles, i =>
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
            var had = new Dictionary<int, int>(); // the target that a ship has had in reach
            while (b.Result == null && b.Tick < 9000)
            {
                b.Step();
                foreach (var e in b.DrainEvents().OfType<TurnLanded>().Where(e => e is { Hits: > 0, Target: >= 0 })) hit[e.Target] = b.Tick;
                foreach (var s in b.Ships.Where(s => s.Class.Small))
                {
                    bool fights1 = !s.Gone && !s.Adrift && !s.EnginesOut && !s.Caught && s.CurrentOrder is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort };
                    bool struck = fights1 && b.Tick - hit.GetValueOrDefault(s.Id, -1000) <= 50, lies = struck && s.Motion.Speed * 10 < s.Class.TopSpeed;
                    if (struck) Interlocked.Increment(ref fire);
                    int n = still.GetValueOrDefault(s.Id);
                    if (!lies && n > 10) { Interlocked.Add(ref slow, n); Interlocked.Increment(ref stands); }
                    still[s.Id] = lies ? n + 1 : 0;
                    if (!fights1 || s.CurrentOrder is not { Kind: SpaceOrderKind.Attack, Target: >= 0 } o) { had.Remove(s.Id); continue; }
                    var t = b.Ships[o.Target].Motion;
                    long dx = s.Motion.Xmm - t.Xmm, dy = s.Motion.Ymm - t.Ymm, d = Math.Max(1, SpaceMath.Length(dx, dy));
                    Interlocked.Increment(ref attacks);
                    if (d <= s.Class.LongReachMm) had[s.Id] = o.Target;
                    else if (had.GetValueOrDefault(s.Id, -1) == o.Target && !s.Waiting && (dx * s.Motion.VX + dy * s.Motion.VY) / d * 10 > s.Class.TopSpeed) Interlocked.Increment(ref flees);
                }
                foreach (var o in mine.Think(b.View(me))) b.Submit(o);
                foreach (var o in foe.Think(b.View(1 - me))) b.Submit(o);
            }
        });
        string said = $"a battle: {stands * 1.0 / battles:F1} stands, {slow / 10.0 / battles:F1} s of them, {fire / 600.0 / battles:F1} min under fire; {flees * 100.0 / attacks:F1} of 100 of the attacks flying away";
        output.WriteLine(said);
        Assert.True(slow <= 90 * battles && fire >= 1500 * battles && flees * 1000 <= attacks * 55, said);
    }

    // m7-space-battle T745 (§10.7): Five Wasps, twelve starts, the simple leader against the simple enemy. What the player sees: a small ship with whole engines that attacks, has been struck in the last five
    // seconds and lies on nearly the same spot, less than a quarter of ten seconds' flight from where it was ten seconds ago. All small ships together for at most 85 s a battle (57 with the rule,
    // 120 without: then it crept along behind the stern at an eighth of its speed)
    [Fact]
    public void NobodyCreepsAlongInTheFire()
    {
        const int battles = 12, back = 100;
        var fight = SpaceFight.All(Design).First(f => f.Id == "five-wasps");
        long spot = 0;
        Parallel.For(0, battles, i =>
        {
            ulong start = 301 + (ulong)i;
            var scene = fight.Scene(Design, Real, start);
            var b = SB.Create(scene, Real, start, false, true);
            ISpaceCommander mine = new SimpleEnemy(fight.Side);
            var foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, start);
            var hit = new Dictionary<int, int>();
            var way = b.Ships.Select(_ => new List<(long X, long Y)>()).ToArray();
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step();
                foreach (var e in b.DrainEvents().OfType<TurnLanded>().Where(e => e is { Hits: > 0, Target: >= 0 })) hit[e.Target] = b.Tick;
                foreach (var s in b.Ships.Where(s => s.Class.Small && !s.Gone))
                {
                    way[s.Id].Add((s.Motion.Xmm, s.Motion.Ymm));
                    if (way[s.Id].Count <= back || s.Adrift || s.EnginesOut || s.EngineHits > 0 || s.Caught || s.CurrentOrder is not { Kind: SpaceOrderKind.Attack } || b.Tick - hit.GetValueOrDefault(s.Id, -1000) > 50) continue;
                    var (x, y) = way[s.Id][^(back + 1)];
                    if (SpaceMath.Length(s.Motion.Xmm - x, s.Motion.Ymm - y) * 1000 * 4 < (long)s.Class.TopSpeed * back) Interlocked.Increment(ref spot);
                }
                foreach (var o in mine.Think(b.View(fight.Side))) b.Submit(o);
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
            }
        });
        string said = $"on nearly the same spot under fire for {spot / 10.0 / battles:F1} s a battle";
        output.WriteLine(said);
        Assert.True(spot <= 850 * battles, said);
    }
}
