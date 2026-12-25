using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Ships that are longer than the clear space of 1,000 m: Edict 2,964 m, Barricade 1,607 m, Ark 1,424 m. rule: m7-space-battle §6.1</summary>
public class SpaceLongShipTests
{
    private static readonly SpaceData Data = SpaceSpecials.With();
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static long Least(SB b, int i, int j) => Math.Max(1000 * M, (b.Ships[i].Class.LengthMm + b.Ships[j].Class.LengthMm) / 2);
    /// <summary>Nobody inside anybody: neither the space the two keep, nor a hull that touches a hull.</summary>
    private static void NobodyInside(SB b)
    {
        for (int i = 0; i < b.Ships.Count; i++) for (int j = 0; j < i; j++)
            if (!b.Ships[i].Gone && !b.Ships[j].Gone) Assert.True(Away(b.Ships[i].Motion, b.Ships[j].Motion) >= Least(b, i, j) - 1, $"{b.Tick}: {i} and {j} are {Away(b.Ships[i].Motion, b.Ships[j].Motion) / M} m apart");
    }

    // m7-space-battle T253: whole battles with an Edict, a Barricade and an Ark, led by the simple enemy on both sides: at no moment is a ship nearer to another one than half of both lengths, and the battle ends
    [Theory]
    [InlineData("Edict,Mandate,Writ", "Barricade,Rake,Wasp,Wasp", 1)]
    [InlineData("Mandate,Mandate,Writ,Writ", "Barricade,Ark,Wasp", 2)]
    [InlineData("Edict,Writ,Writ", "Rake,Rake,Rake,Wasp", 3)]
    public void NobodyFliesThroughAHull(string hand, string collective, ulong seed)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Of(hand.Split(',')), SpaceFleet.Of(collective.Split(',')), 0, seed, Data);
        var b = SB.Create(scene, Data, seed, false);
        ISpaceCommander[] who = { new SimpleEnemy(), new SimpleEnemy() };
        while (b.Result == null && b.Tick < 9000)
        {
            if (b.Tick % 10 == 0) for (int side = 0; side < 2; side++) foreach (var o in who[side].Think(b.View(side))) b.Submit(o);
            b.Step();
            NobodyInside(b);
        }
        Assert.NotNull(b.Result);
    }

    // m7-space-battle T254: an Edict lies across the way: a Mandate flies round it and gets there; a Writ that escorts it keeps a place outside its hull, and does not lie still for want of one
    [Fact]
    public void RoundAnEdict()
    {
        var b = Fight(SpaceSpecials.With(p => p with { Guns = false, Fog = false }), 1, Empty, At("Edict", 0, 0, 90), At("Mandate", 200, -5500, 0), At("Writ", -3000, -3000, 0));
        b.Submit(SpaceOrder.Stop(0));
        b.Submit(SpaceOrder.Move(1, (200 * M, 5500 * M)));
        b.Submit(SpaceOrder.Escort(2, 0));
        for (int k = 0; k < 2500; k++) { b.Step(); NobodyInside(b); }
        Assert.True(Away(b.Ships[1].Motion, 200 * M, 5500 * M) < 60 * M);
        Assert.True(Away(b.Ships[2].Motion, b.Ships[0].Motion) < 3500 * M);
    }
}
