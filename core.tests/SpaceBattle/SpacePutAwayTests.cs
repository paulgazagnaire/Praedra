using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A troop ship that he has hidden stays hidden: no order for several ships fetches it out. rule: m7-space-battle §19.6 (order 244)</summary>
public class SpacePutAwayTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");

    // 0 Mandate, 1 Bond, 2 Bond II beside the Mandate, 3 Barricade, 4 Writ. Both Bonds have to come home
    private static SB Convoy(long x, long y, bool task = true, SpaceData? data = null)
    {
        var b = SB.Create(Open with { Task = task ? new SpaceTask(SpaceTaskKind.Escort, 0, [1, 2], 2700) : null, Ships = [At("Mandate", 0, -5800, 0), At("Bond", x, y, 0), At("Bond II", 1000, -5800, 0), At("Barricade", 0, 5000, 180), At("Writ", -1000, -5800, 0)] }, data ?? Clear, 1, false, true);
        b.Step(); return b;
    }

    private static readonly int[] All = [0, 1, 2, 4];

    private static bool Fetched(SB b)
    {
        var (one, two) = (SB.AttackTogether(b.View(0), All, 3), SB.HuntTogether(b.View(0), All, 3, _ => AttackManner.Close)); bool goes = one.Any(o => o.Ship == 1);
        Assert.Equal(goes, two.Any(o => o.Ship == 1)); Assert.Equal(goes, SB.Called(b.View(0), All).Contains(1)); Assert.Equal(!goes, SB.StaysPut(b.View(0), 1));
        foreach (var o in new[] { one, two }) { Assert.Contains(o, x => x is { Ship: 2, Kind: SpaceOrderKind.Escort, Target: 0, Until: -1 }); Assert.Contains(o, x => x.Ship == 0); Assert.Contains(o, x => x.Ship == 4); }
        return goes;
    }

    // m7-space-battle T880: he has put the Bond 4.7 km from the Mandate before the start, with a rock before it perhaps, and sends everybody with one tap: the Bond gets no order and lies there a minute later. The Bond II beside the Mandate
    // goes along behind it. At 3.4 km, as far as the formation of the start sometimes puts one, the Bond is no hidden one and goes along too
    [Fact]
    public void WhomHeHasHiddenNoTapFetches()
    {
        var b = Convoy(4700, -5450); Assert.False(Fetched(b)); var at = b.Ships[1].Motion;
        foreach (var o in SB.AttackTogether(b.View(0), All, 3)) b.Submit(o);
        for (int k = 0; k < 600; k++) b.Step();
        Assert.Equal((at.Xmm, at.Ymm), (b.Ships[1].Motion.Xmm, b.Ships[1].Motion.Ymm)); Assert.Null(b.View(0).Ship(1)!.Order);
        Assert.True(Fetched(Convoy(3400, -5800)));
    }

    // T880: what counts is where he has told it to go: from the first second of its way into hiding, still beside the Mandate, and there when it has come; not while everybody flies to one place and the Bond is behind; and not when he has called it back
    [Fact]
    public void FromTheFirstSecondOfItsWay()
    {
        var b = Convoy(2300, -6700); Assert.True(Fetched(b)); b.Submit(SpaceOrder.Move(1, (5500 * M, -4500 * M))); b.Step(); Assert.False(Fetched(b));
        for (int k = 0; k < 2400; k++) b.Step();
        Assert.True(b.Ships[1].Motion.Xmm > 5000 * M, $"{b.Ships[1].Motion.Xmm / M} m"); Assert.False(Fetched(b));
        b.Submit(SpaceOrder.Move(1, (2300 * M, -6700 * M))); b.Step(); Assert.True(Fetched(b));

        var together = Convoy(2300, -6700); together.Submit(SpaceOrder.Move(0, (0, -500 * M))); together.Submit(SpaceOrder.Move(1, (1000 * M, -1200 * M))); together.Submit(SpaceOrder.Move(2, (-1000 * M, -1200 * M))); together.Step(); Assert.True(Fetched(together));
        together.Submit(SpaceOrder.Stop(1)); together.Step(); Assert.Equal([0, 2, 4], SB.Called(together.View(0), All).ToArray()); // the others go on without it
    }

    // T880: alone, or only with others that have to come home, it does what it is told; and in a battle that is about nobody, or with the distance at 0, a Bond far off flies with the Mandate as before
    [Fact]
    public void AloneItGoes()
    {
        var b = Convoy(4700, -5450);
        Assert.Equal([1], SB.Called(b.View(0), [1]).ToArray()); Assert.Equal([1, 2], SB.Called(b.View(0), [1, 2]).ToArray()); Assert.Equal([0, 2, 4], SB.Called(b.View(0), All).ToArray());
        b.Submit(SpaceOrder.Escort(1, 0, SpaceMath.HalfTurn)); b.Step(); Assert.False(SB.StaysPut(b.View(0), 1)); Assert.Contains(1, SB.Called(b.View(0), All)); // it has been called alone and is on its way to the Mandate: it keeps that
        Assert.Contains(SB.AttackTogether(Convoy(4700, -5450, false).View(0), All, 3), o => o is { Ship: 1, Kind: SpaceOrderKind.Escort, Target: 0 });
        Assert.True(Fetched(Convoy(4700, -5450, true, With(p => p with { PutApartM = 0 }))));
    }

    // m7-space-battle T881: nobody lies so far off by himself: in every fight of the list in which a ship has to come home, forty starts, all of them are fetched by the first tap for everybody. The Convoy 206 starts: in the last one the Bond lies 3,406 m from the Mandate, the farthest of 1,500 (more than 3 km in 41 of them)
    [Fact]
    public void NobodyIsHiddenByTheFormationOfTheStart()
    {
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design)); int seen = 0; var far = new List<string>();
        foreach (var fight in SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty))
            for (ulong n = 1; n <= (fight.Id == "the-convoy" ? 206UL : 40UL); n++)
            {
                var scene = fight.Scene(Design, real, n); if (scene.Task is not { Kind: SpaceTaskKind.Escort } task) break;
                var b = SB.Create(scene, real, n, false, true); b.Step(); var v = b.View(task.Side);
                foreach (int i in task.Ships) { seen++; if (SB.StaysPut(v, i)) far.Add($"{fight.Id} {n}: {scene.Ships[i].Class}"); }
            }
        Assert.True(seen >= 500, $"{seen}"); Assert.True(far.Count == 0, $"{far.Count} of {seen}: {string.Join(", ", far.Take(12))}");
    }
}
