using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer in a battle about a place, on both sides. rule: m7-space-battle §30.10, §31.9</summary>
public class SpaceHoldHeadTests(ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data);
    private static readonly SpaceData FromTheFile = SpaceData.Load(Data, SpaceParams.Load(Design) with { StartLeastM = 100_000 });
    private const int Needs = 600;

    /// <summary>The Collective comes for a place in front of where the Hand starts, both from where the file of the place has them: from nearer, two Writs nobody leads are dead before anybody stands there.</summary>
    private static SpaceScene Moon(string hand, string collective, ulong n)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "night"), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), 1, n, FromTheFile);
        return scene with { Task = new SpaceTask(SpaceTaskKind.Hold, 0, ImmutableArray<int>.Empty, Needs) { Place = new GroundMark("Tabularium", 0, -4_000_000, 2_000_000) } };
    }

    // m7-space-battle T350: nobody leads the guard: the computer's big ship flies to the place and stands there until it has won; none of its orders is refused
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WhoComesForAPlaceTakesIt(int number)
    {
        var b = SB.Create(Moon("Writ*2", "Rake+Mender+Dodger", (ulong)number), Real, (ulong)number, false, true);
        var comes = new ComputerAdmiral(1, AdmiralGrade.Normal, (ulong)number); int refused = 0;
        while (b.Result == null && b.Tick < 6000)
        {
            b.Step();
            foreach (var o in comes.Think(b.View(1))) b.Submit(o);
            refused += b.DrainEvents().Count(e => e is OrderRefused);
        }
        output.WriteLine($"{b.Result} {comes.Story}");
        Assert.Equal((1, SpaceEndReason.Task, 0), (b.Result!.Winner, b.Result.Reason, refused));
    }

    // m7-space-battle T351: somebody stands at the place: after 15 percent of the time every big ship of the guard goes for that one, though another enemy is nearer
    [Fact]
    public void TheGuardGoesForWhoeverStandsThere()
    {
        var scene = Moon("Mandate+Statute", "Rake*2", 1);
        int At(string c, int nth = 0) => scene.Ships.Select((s, i) => (s, i)).Where(x => x.s.Class == c).ElementAt(nth).i;
        int stands = At("Rake"), near = At("Rake", 1), mandate = At("Mandate"), statute = At("Statute");
        SpaceStart Put(int i, long x, long y, int degrees) => scene.Ships[i] with { X = x, Y = y, Heading = degrees * SpaceMath.Degree };
        scene = scene with
        {
            Ships = scene.Ships.SetItem(stands, Put(stands, 0, -5_000_000, 0)).SetItem(near, Put(near, 2_500_000, 1_500_000, 270)).SetItem(mandate, Put(mandate, 0, 2_500_000, 180)).SetItem(statute, Put(statute, -1_600_000, 2_500_000, 180)),
        };
        var b = SB.Create(scene, Real, 1, true, true);
        var guard = new ComputerAdmiral(0, AdmiralGrade.Normal, 1);
        for (int k = 0; k < Needs * 15 / 100 + 10; k++) { b.Step(); foreach (var o in guard.Think(b.View(0))) b.Submit(o); }
        Assert.Equal(stands, b.View(0).TaskHeld.Ship);
        Assert.All(new[] { mandate, statute }, i => Assert.Equal((SpaceOrderKind.Attack, stands), (b.Ships[i].Order!.Kind, b.Ships[i].Order!.Target)));
    }

    // m7-space-battle T543: who has hurt nobody for two minutes and is the weaker one goes home, but not while one of his big ships stands at the place he came for: standing there is what wins.
    // Among the Dead, start 10, nobody leads the guard: the Hand has four ships left and nothing in reach, and used to call them all home 75 seconds before it had won
    [Fact]
    public void NobodyGoesHomeWhileHeIsWinning()
    {
        var fight = SpaceFight.Load(Design, "among-the-dead");
        var b = SB.Create(fight.Scene(Design, Real, 10), Real, 10); var they = SpaceFight.Enemy(b.Scene, 1 - fight.Side, AdmiralGrade.Normal, 10);
        while (b.Result == null)
        {
            b.Step(); int home = 0;
            foreach (var o in they.Think(b.View(1 - fight.Side))) { b.Submit(o); if (o.Kind == SpaceOrderKind.Retreat) home++; }
            Assert.False(home > 1 && b.View(fight.Side).TaskHeld.Ship >= 0, $"at {b.Tick} they go home, all {home}");
        }
        Assert.Equal((1 - fight.Side, SpaceEndReason.Task), (b.Result.Winner, b.Result.Reason));
    }
}
