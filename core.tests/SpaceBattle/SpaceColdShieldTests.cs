using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Whoever comes out of the Deep comes with cold shields, and a ship gets warm by fighting. rule: m7-space-battle §12.12</summary>
public class SpaceColdShieldTests
{
    private const int Hand = 0, Foe = 1;

    private static SB Met(int attacker, int hot, SpaceData? data = null, long apart = 9000, string other = "Rake") =>
        Fight(data ?? Harmless, 1, Open with { Attacker = attacker, HotSide = hot }, At("Mandate", 0, -5000, 0), At(other, 0, apart - 5000, 180));

    // m7-space-battle T474: the ships of the attacker begin with nothing and stay so for as long as they do not fight: who waits gains nothing. Whoever was there is full from the start.
    // In a chase nobody has an edge, whoever hunts, and none where both fleets arrive
    [Theory]
    [InlineData(1, -1, false, true)]
    [InlineData(0, -1, true, false)]
    [InlineData(-1, 1, false, false)]
    [InlineData(1, 0, false, false)]
    [InlineData(-1, -1, false, false)]
    public void WhoWaitsStaysCold(int attacker, int hot, bool handCold, bool foeCold)
    {
        var b = Met(attacker, hot);
        var cold = new[] { handCold, foeCold };
        while (b.Tick < 2000)
        {
            foreach (var s in b.Ships)
            {
                Assert.Equal((cold[s.Side] ? 0 : s.Class.ShieldMilli, cold[s.Side] ? -1 : 0), (s.Shield, b.View(null).Ship(s.Id)!.WarmAt));
                Assert.Equal(cold[s.Side], b.Scene.ComesCold(s.Side, b.Data.Params));
            }
            b.Step();
            Assert.DoesNotContain(b.DrainEvents(), e => e is ShieldChanged);
        }
    }

    // m7-space-battle T475: its first turn of a main gun starts the ship's own clock, and nobody else's: the shield gains the same share every second and is full after `ColdShieldTicks`
    [Fact]
    public void AShipGetsWarmByFighting()
    {
        var b = Fight(Harmless, 1, Open with { Attacker = Foe }, At("Mandate", 0, 0, 0), At("Rake", 0, 2500, 90), At("Rake", 0, 6500, 180));
        int all = b.Data.Params.ColdShieldTicks, from = -1;
        while (b.Tick < 300 + all)
        {
            var told = Nailed(b, 1);
            if (from < 0 && told.Any(e => e is TurnFired { Ship: Foe } f && !b.Data.Weapon(f.Gun).Light)) from = b.Tick;
            var s = b.Ships[Foe];
            int second = b.Tick / 10 * 10;
            Assert.Equal(from < 0 ? 0 : s.Class.ShieldMilli * Math.Clamp(second - from, 0, all) / all, s.Shield);
            Assert.Equal(from < 0 ? -1 : second < from + all ? from + all : 0, s.WarmAt);
            Assert.Equal((0L, -1), (b.Ships[2].Shield, b.Ships[2].WarmAt)); // its friend out of reach does not get warm with it
        }
        Assert.True(from > 0);
    }

    // m7-space-battle T476: a ship that has only CIWS gets warm when it is hurt, not by its own shots
    [Fact]
    public void AShipGetsWarmWhenItIsHurt()
    {
        var b = Met(Foe, -1, Clear, 2500, "Wasp");
        bool hurt = false;
        for (int k = 0; k < 600 && !hurt; k++)
        {
            Assert.Equal(-1, b.Ships[Foe].WarmAt);
            hurt = Nailed(b, 1).Any(e => e is TurnLanded { Target: Foe } l && l.Hull > 0) || b.Ships[Foe].WarmAt >= 0;
        }
        Assert.Equal(b.Tick + b.Data.Params.ColdShieldTicks, b.Ships[Foe].WarmAt);
    }

    // m7-space-battle T479: guns that fire at a squadron do not warm the ship up: else two scouts are enough to warm up a fleet that waits out of reach
    [Fact]
    public void FiringAtAScoutKeepsItCold()
    {
        var start = Open with { Attacker = Hand, Ships = ImmutableArray.Create(At("Mandate", 0, -5000, 0), At("Barricade", 0, 5500, 180)), Squadrons = ImmutableArray.Create(new SquadronStart("Fang", 1, 1500 * M, -4000 * M, 270)) };
        var b = SB.Create(start, Harmless, 1, false, true);
        b.Submit(SpaceOrder.Attack(2, Hand));
        int main = 0;
        for (int k = 0; k < 600; k++) main += Nailed(b, 1).Count(e => e is TurnFired { Ship: Hand, Target: 2 } f && !b.Data.Weapon(f.Gun).Light);
        Assert.True(main > 3, $"{main} turns of its main guns at the squadron");
        Assert.Equal((-1, 0L), (b.Ships[Hand].WarmAt, b.Ships[Hand].Shield));
    }

    // m7-space-battle T477: under fire a cold shield goes on warming up, and it is told once when it falls and once when it is there again, not every second. The dial at 100 is the game without the rule
    [Fact]
    public void ItWarmsUpUnderFire()
    {
        var b = Met(Foe, -1, Clear, 2500);
        SpaceShip hand = b.Ships[Hand], rake = b.Ships[Foe];
        void Whole() { hand.Shield = hand.Class.ShieldMilli; foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; Array.Clear(s.Systems); } }
        int rises = 0, times = 0, seconds = 0; long had = 0; bool up = false;
        while (b.Tick < 2000 && rake.WarmAt != 0)
        {
            var told = Nailed(b, 1, Whole).OfType<ShieldChanged>().Where(e => e.Ship == Foe).ToList();
            if (b.Tick % 10 == 0 && rake.WarmAt > 0) { seconds++; if (rake.Shield > had) rises++; }
            foreach (var e in told)
            {
                if (times++ == 0) Assert.Equal(rake.WarmAt == 0, e.Up); else Assert.Equal(!up, e.Up); // it falls first, or was never there before it was warm; then by turns
                if (e.Up && rake.WarmAt != 0) Assert.True(rake.Shield >= rake.Class.ShieldMilli / 4);
                up = e.Up;
            }
            had = rake.Shield;
        }
        Assert.Equal(0, rake.WarmAt);
        Assert.True(hand.Tally.ShieldDone > 0);
        Assert.True(rises * 10 >= seconds * 8 && seconds > 30, $"{rises} of {seconds} seconds"); // whatever hits it
        Assert.InRange(times, 0, 20);
        var off = Met(Foe, -1, With(p => p with { ColdShieldPercent = 100 }));
        Assert.Equal((off.Ships[Foe].Class.ShieldMilli, 0), (off.Ships[Foe].Shield, off.Ships[Foe].WarmAt));
    }

    // m7-space-battle T478: a ship whose shield generator is gone does not get warm; nothing promises it either
    [Fact]
    public void WithoutAGeneratorItStaysCold()
    {
        var hits = Enumerable.Range(0, 8).Select(k => k == (int)SpaceSystem.ShieldGen ? SpaceDamage.Broken : 0).ToImmutableArray();
        var b = Fight(Harmless, 1, Open with { Attacker = Foe }, At("Mandate", 0, 0, 0), At("Rake", 0, 2500, 90) with { Hits = hits });
        Nailed(b, 300);
        Assert.True(b.Ships[Foe].WarmAt > 0);
        Assert.Equal((0L, -1), (b.Ships[Foe].Shield, b.View(Foe).Ship(Foe)!.ShieldBackAt));
    }
}
