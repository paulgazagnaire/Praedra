using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Squadrons fly in under the shield of an unarmed ship that stands in nobody's ring. rule: m7-space-battle §14.16</summary>
public class SpaceCoverTests
{
    private static SquadronStart Out(string cls, long xM, long yM, int heading) => new(cls, -1, xM * M, yM * M, SpaceMath.Wrap(heading * (long)Deg));
    private static SB Fight(SpaceData data, SpaceStart[] ships, params SquadronStart[] squadrons) =>
        SB.Create(Open with { Ships = ships.ToImmutableArray(), Squadrons = squadrons.ToImmutableArray() }, data, 1, false, true);
    private static SpaceData Guns(int cover) => With(p => p with { Fog = false, CoverGuns = cover });

    // m7-space-battle T380: three Oxen sent at a Bond whose shield is full: alone it has no shield against them, in the ring of a Writ they wait as at every other ship
    [Theory]
    [InlineData(1, 6000, true)]
    [InlineData(1, 1400, false)]
    [InlineData(0, 6000, false)]
    public void AShipThatNobodyCoversHasNoShieldAgainstSquadrons(int cover, long writM, bool goesIn)
    {
        var b = Fight(Guns(cover), new[] { At("Bond", 0, 0, 0), At("Writ", 0, -writM, 0), At("Rake", 0, 7000, 180) }, Out("Ox", 0, 5000, 180), Out("Ox", 400, 5000, 180), Out("Ox", -400, 5000, 180));
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        var said = Assert.Single(b.Strike(new[] { 3, 4, 5 }, 0));
        Assert.Equal((goesIn, !goesIn), (said.Now, said.ShieldUp));
        Assert.Equal(goesIn, b.View(1).Ship(0)!.Uncovered);
        b.Submit(new[] { 3, 4, 5 }, SpaceOrder.Attack(-1, 0));
        var all = new List<SpaceEvent>();
        for (int k = 0; k < 400 && !b.Ships[0].Gone; k++) { b.Step(); all.AddRange(b.DrainEvents()); }
        Assert.Equal(goesIn, all.Any(e => e is TurnFired { Gun: GunKind.Torpedo }));
        Assert.Equal(goesIn, b.Ships[0].Tally.HullTaken > 0);
        Assert.Equal(0, b.Ships[0].Tally.ShieldTaken); // they fly in under it, they do not break it
    }

    // m7-space-battle T381: the guns that count: its own and those of friends in whose ring it stands, only the ones that still fire, and for the enemy only those that he sees
    [Fact]
    public void WhoCoversWhom()
    {
        long ring = Clear["Writ"].CiwsReachMm / M;
        bool Open(SB b, int ship, int side) => b.View(side).Ship(ship)!.Uncovered;
        Assert.False(Open(Fight(Guns(1), new[] { At("Bond", 0, 0, 90), At("Writ", 0, ring - 100, 90), At("Rake", 0, 7000, 0) }), 0, 0));
        Assert.True(Open(Fight(Guns(1), new[] { At("Bond", 0, 0, 90), At("Writ", 0, ring + 100, 90), At("Rake", 0, 7000, 0) }), 0, 0));
        // guns that are shot out cover nobody
        var shot = Fight(Guns(1), new[] { At("Bond", 0, 0, 90), At("Writ", 0, 1400, 90), At("Rake", 0, 7000, 0) });
        shot.Ships[1].Systems[(int)SpaceSystem.Weapons] = SpaceDamage.Broken;
        Assert.True(Open(shot, 0, 0)); Assert.True(Open(shot, 1, 0));
        // a ship with a gun that hurts a shield is never open, wherever it stands
        Assert.False(Open(shot, 2, 1));
        // the number is data: two CIWS guns are enough of one, too few of four, and two such ships side by side cover each other
        Assert.False(Open(Fight(Guns(1), new[] { At("Mule", 0, 0, 0), At("Mandate", 0, 7000, 0) }), 0, 1));
        Assert.True(Open(Fight(Guns(4), new[] { At("Mule", 0, 0, 0), At("Mandate", 0, 7000, 0) }), 0, 1));
        Assert.False(Open(Fight(Guns(4), new[] { At("Mule", 0, 0, 0), At("Mule", 1200, 0, 0), At("Mandate", 0, 7000, 0) }), 0, 1));
    }

    // m7-space-battle T382: squadrons of a planet, with no ship of theirs: against a lone Bond they fight and win, against a Bond in a Writ's ring they can do nothing and the battle is over at once
    [Fact]
    public void SquadronsAloneAgainstATroopShip()
    {
        var b = Fight(Guns(1), new[] { At("Bond", 0, 0, 0) }, Out("Ox", 0, 5000, 180), Out("Ox", 400, 5000, 180));
        b.Submit(new[] { 1, 2 }, SpaceOrder.Attack(-1, 0));
        for (int k = 0; k < 1200 && b.Result == null; k++) b.Step();
        Assert.Equal((1, SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason));
        var none = Fight(Guns(1), new[] { At("Bond", 0, 0, 0), At("Writ", 0, 1400, 0) }, Out("Ox", 0, 5000, 180), Out("Ox", 400, 5000, 180));
        none.Step();
        Assert.Equal(0, none.Result?.Winner);
    }

    // m7-space-battle T383: the squadrons' head sends them at the ship that nobody covers before every other, also with a big one near whose shield is nearly down
    [Fact]
    public void TheHeadSendsThemThere()
    {
        var b = Fight(Guns(1), new[] { At("Rake", 0, 6000, 180), At("Mandate", 0, 0, 0), At("Bond", 6000, 0, 0) }, Out("Ox", 0, 5000, 180), Out("Fang", 400, 5000, 180));
        b.Ships[1].Shield = b.Ships[1].Class.ShieldMilli / 5; b.Ships[1].LastHit = 0;
        var orders = new List<SpaceOrder>();
        new WingHead(1).Think(b.View(1), orders);
        Assert.Equal(new[] { (3, 2), (4, 2) }, orders.Where(o => o.Kind == SpaceOrderKind.Attack).Select(o => (o.Ship, o.Target)).Order());
    }

    // m7-space-battle T384: the computer admiral leaves one friend with CIWS beside its troop ship while squadrons of the enemy fly; that one waits until the guard is there, and from then on it is open for less
    // than a quarter of the time, over eight starts; without squadrons nobody guards it
    [Fact]
    public void TheAdmiralCoversItsTroopShip()
    {
        const int Starts = 8, From = 500, Ticks = 1200;
        var all = Enumerable.Range(0, Starts).AsParallel().Select(n =>
        {
            var b = Led(n, true); int inside = 0;
            while (b.Tick < Ticks && b.Result == null)
            {
                b.Think();
                if (b.Tick <= From) continue;
                if (!b.B.View(0).Ship(2)!.Uncovered) inside++;
                Assert.True(b.B.Ships[2].Order is null or { Kind: SpaceOrderKind.Escort, Target: 0 }, $"{n}, {b.Tick}: {b.B.Ships[2].Order}");
                Assert.Equal(1, b.Guards);
            }
            return inside;
        }).ToList();
        Assert.True(all.Sum() * 4 >= Starts * (Ticks - From) * 3, $"in the ring {string.Join(", ", all)} of {Ticks - From} ticks each");
        var alone = Led(0, false);
        for (int k = 0; k < Ticks && alone.Result == null; k++) { alone.Think(); Assert.Equal(0, alone.Guards); }
    }

    /// <summary>A Mandate, two Writs and a Bond led by a computer admiral, against an Ark whose squadron flies round it and does nothing, or against a Wasp.</summary>
    private static Leading Led(int n, bool squadrons)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Writ", 1800 - n % 5 * 200, -500 - n * 300, n * 47 % 360), At("Bond", -2500 + n * 180, -500 - n * 200, 0), At("Writ", 2800, 0, 0), At(squadrons ? "Ark" : "Wasp", 0, 7000, 180)),
            Squadrons = squadrons ? ImmutableArray.Create(new SquadronStart("Ox", 4)) : ImmutableArray<SquadronStart>.Empty }, Guns(1), 1, false, true);
        b.Submit(SpaceOrder.Behave(4, SpaceBehaviour.Passive));
        if (squadrons) b.Submit(SpaceOrder.Escort(5, 4));
        return new Leading(b, new ComputerAdmiral(0, AdmiralGrade.Hard, 1));
    }

    private sealed record Leading(SB B, ComputerAdmiral Head)
    {
        public int Tick => B.Tick;
        public SpaceResult? Result => B.Result;
        public int Guards => B.Ships.Count(s => s.Class.Name == "Writ" && s.Order is { Kind: SpaceOrderKind.Escort, Target: 2 });
        public void Think() { foreach (var o in Head.Think(B.View(0))) B.Submit(o); B.Step(); }
    }
}
