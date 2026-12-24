using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>An attacker does not blind itself in the gas (sheet m7-space-battle §10.9).</summary>
public class SpaceGasTests
{
    private const long M = 1000;
    private static readonly SpaceData Quiet = With(p => p with { Guns = false });
    private static SpaceScene Cloud(long xM, long yM, long rM) => Open with { Gas = ImmutableArray.Create(new SpaceShape(0, "", ImmutableArray.Create(new Circle(xM * M, yM * M, rM * M)))) };

    // m7-space-battle T99: a cloud lies between a ship and its target, and a friend off to the side sees the target: the attack goes round the cloud, a Move to the same place goes through it
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    public void AnAttackGoesRoundTheGas(string ship, string target)
    {
        bool hand = ship == "Mandate";
        foreach (bool attacks in new[] { true, false })
        {
            var b = Fight(Quiet, 1, Cloud(0, -1500, 900), At(ship, 0, -5500, 0), At(hand ? "Writ" : "Wasp", 3200, 2500, 0), At(target, 0, 2500, 180));
            int me = b.Ships.Single(s => s.Motion.Ymm == -5500 * M).Id, it = b.Ships.Single(s => s.Class.Name == target).Id;
            b.Step();
            Assert.True((b.Ships[it].SeenBy >> b.Ships[me].Side & 1) != 0, "the friend sees it");
            b.Submit(attacks ? SpaceOrder.Attack(me, it) : SpaceOrder.Move(me, (0, 1000 * M)));
            int inGas = 0;
            for (int t = 0; t < 700; t++) { b.Step(); if (b.Ships[me].InGas) inGas++; }
            if (attacks) Assert.Equal(0, inGas); else Assert.True(inGas > 60, $"{inGas} ticks in the gas");
            Assert.True(Away(b.Ships[me].Motion, b.Ships[it].Motion) < 4500 * M, $"it has come nearer: {Away(b.Ships[me].Motion, b.Ships[it].Motion) / M} m");
        }
    }

    // m7-space-battle T100: the target flies into a cloud: the attacker may follow it in, but as soon as it has lost it there it comes out, waits outside and gives up there. One that a Move has
    // taken into the gas comes out for its target
    [Fact]
    public void AShipThatLostItsTargetWaitsOutsideTheGas()
    {
        var b = Fight(Quiet, 1, Cloud(0, 2500, 1500), At("Mandate", 500, -1300, 0), At("Rake", 1700, 700, 315));
        b.Step();
        b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Move(1, (0, 2500 * M)));
        var all = new List<SpaceEvent>();
        int blind = 0, longest = 0;
        for (int t = 0; t < 1500 && !all.OfType<OrderEnded>().Any(e => e.Order.Ship == 0); t++) { b.Step(); all.AddRange(b.DrainEvents()); blind = b.Ships[0].InGas && (b.Ships[1].SeenBy & 1) == 0 ? blind + 1 : 0; longest = Math.Max(longest, blind); }
        Assert.True(longest <= 150, $"blind in the gas for {longest} ticks");
        Assert.Equal((false, true), (b.Ships[0].InGas, b.Ships[1].InGas));
        Assert.Equal("lost", all.OfType<OrderEnded>().Single(e => e.Order.Ship == 0).Why);

        b = Fight(Quiet, 1, Cloud(0, 0, 1500), At("Mandate", 0, 0, 0), At("Writ", 2500, 2600, 0), At("Rake", 0, 4200, 90));
        b.Step();
        b.Submit(SpaceOrder.Attack(0, 2));
        for (int t = 0; t < 400 && b.Ships[0].InGas; t++) b.Step();
        Assert.False(b.Ships[0].InGas, "still in the gas after 40 s");
    }

    // m7-space-battle T101: whole battles of the first scene: no attacker sits in the gas for longer than 15 seconds while its side sees nobody
    [Fact]
    public void NoAttackerSitsBlindInTheGas()
    {
        var blind = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(1, 25, seed =>
        {
            var b = SB.Create(Scene("first"), With(p => p), (ulong)seed);
            var leaders = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            var since = new int[b.Ships.Count];
            while (b.Result == null)
            {
                for (int side = 0; side < 2; side++) foreach (var o in leaders[side].Think(b.View(side))) b.Submit(o);
                b.Step();
                foreach (var s in b.Ships)
                {
                    bool sees = b.Ships.Any(e => e.Side != s.Side && !e.Gone && (e.SeenBy >> s.Side & 1) != 0);
                    since[s.Id] = s.InGas && !s.Gone && !s.EnginesOut && !sees && s.CurrentOrder?.Kind == SpaceOrderKind.Attack ? since[s.Id] + 1 : 0;
                    if (since[s.Id] == 151) blind.Add($"{s.Class.Name} {s.Id} of seed {seed} at {b.Tick}");
                }
            }
        });
        Assert.True(blind.IsEmpty, string.Join("; ", blind));
    }
}
