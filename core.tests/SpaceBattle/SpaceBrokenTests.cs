using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>No hunt for the last ship: a fleet of which next to nothing is left hides from nobody, and the computer's goes at once. rule: m7-space-battle §19.10, §30.6 (board order 154)</summary>
public class SpaceBrokenTests
{
    private static readonly SpaceData Fog = With(p => p), Never = With(p => p with { BrokenPercent = 0 });

    /// <summary>This ship in the south, a Barricade and these others in the north, a rock of 1.5 km between them.</summary>
    private static SB Rest(SpaceData data, string south, params string[] others)
    {
        var rock = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ImmutableArray.Create(new Circle(0, 0, 1500 * M)))) };
        var ships = others.Select((c, i) => At(c, i * 2000, 3600, 0)).Prepend(At("Barricade", -3500, 5000, 180)).Prepend(At(south, 0, -5500, 0));
        return Fight(data, 1, rock, ships.ToArray());
    }

    private static void Kill(SB b, int ship) { b.Ships[ship].HullLost = b.Ships[ship].Hull; b.Step(); Assert.True(b.Ships[ship].Gone); b.Step(); }

    // m7-space-battle T537: a side is broken when less than a fifth is left of what it brought and of what stands against it. Whoever of it leaves is seen from everywhere, past every rock, and the other side
    // knows to the second when it is gone; one that stays is not seen, nor one that leaves with a whole fleet behind it. 0 = never
    [Theory, InlineData(true, true, true), InlineData(true, false, false), InlineData(false, true, false)]
    public void WhoeverLeavesABeatenFleetIsSeen(bool rule, bool beaten, bool seen)
    {
        var b = Rest(rule ? Fog : Never, "Mandate", "Hauler");
        for (int k = 0; k < 20; k++) b.Step();
        Assert.Null(b.Broken);
        if (beaten) Kill(b, 1);
        Assert.Equal(rule && beaten ? 1 : null, b.View(0).Broken);
        Assert.Null(b.View(0).Ship(2));
        b.Submit(SpaceOrder.Retreat(2));
        for (int k = 0; k < 50; k++) b.Step();
        Assert.Equal(seen, b.View(0).Ship(2) is { Leaving: true });
        if (!seen) return;
        int at = b.View(0).Ship(2)!.LeavesAt;
        Assert.InRange(at, b.Tick + 1, b.Tick + 3000);
        while (b.Result == null && b.Tick < at + 100) b.Step();
        Assert.Equal((0, SpaceEndReason.Left), (b.Result!.Winner, b.Result.Reason));
        Assert.InRange(b.Tick, at - 30, at + 30);
    }

    // m7-space-battle T538: the computer's rest does one of two things within a second, whatever its plan was: who has guns that hurt goes for the nearest enemy it can hurt, who has none leaves
    [Theory, InlineData(AdmiralGrade.Easy), InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void TheRestAttacksOrLeaves(AdmiralGrade grade)
    {
        var b = Rest(Clear, "Edict", "Mule", "Dodger", "Grudge"); b.Ships[4].Hull /= 5;
        var head = new ComputerAdmiral(1, grade, 7);
        void Steps(int n) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in head.Think(b.View(1))) b.Submit(o); } }
        Steps(20);
        Kill(b, 1);
        Steps(10);
        Assert.Equal(1, b.Broken);
        Assert.Equal(new[] { SpaceOrderKind.Retreat, SpaceOrderKind.Retreat, SpaceOrderKind.Attack }, new[] { 2, 3, 4 }.Select(i => b.Ships[i].CurrentOrder!.Kind)); // CIWS is nothing to an Edict with its shield
        Steps(300);
        Assert.Equal(new[] { SpaceOrderKind.Retreat, SpaceOrderKind.Retreat, SpaceOrderKind.Attack }, new[] { 2, 3, 4 }.Select(i => b.Ships[i].CurrentOrder!.Kind)); // and nobody thinks again
    }
}
