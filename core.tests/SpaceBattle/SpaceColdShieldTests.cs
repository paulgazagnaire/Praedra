using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Whoever comes out of the Deep comes with cold shields. rule: m7-space-battle §12.13</summary>
public class SpaceColdShieldTests
{
    private const int Hand = 0, Foe = 1, Warm = 1800;

    private static SB Met(SpaceScene like, SpaceData? data = null, long apart = 9000) =>
        Fight(data ?? Harmless, 1, Open with { Attacker = like.Attacker, HotSide = like.HotSide }, At("Mandate", 0, -5000, 0), At("Rake", 0, apart - 5000, 180));

    // m7-space-battle T474: the attacker begins with nothing and is full after three minutes to the second, the same share more every second; whoever was there is full from the start.
    // In a chase both come out of the Deep; where both fleets arrive nobody has an edge. Nobody is told that a shield goes up that has never been down
    [Theory]
    [InlineData(1, -1, false, true)]
    [InlineData(0, -1, true, false)]
    [InlineData(-1, 1, true, true)]
    [InlineData(-1, -1, false, false)]
    public void WhoComesOutOfTheDeepWarmsUp(int attacker, int hot, bool handCold, bool foeCold)
    {
        var b = Met(Open with { Attacker = attacker, HotSide = hot });
        var cold = new[] { handCold, foeCold };
        for (int side = 0; side < 2; side++) Assert.Equal(cold[side] ? Warm : 0, b.Scene.WarmAt(side, b.Data.Params));
        while (b.Tick < Warm + 100)
        {
            foreach (var s in b.Ships) Assert.Equal(cold[s.Side] ? s.Class.ShieldMilli * Math.Min(b.Tick / 10 * 10, Warm) / Warm : s.Class.ShieldMilli, s.Shield);
            b.Step();
            Assert.DoesNotContain(b.DrainEvents(), e => e is ShieldChanged);
        }
    }

    // m7-space-battle T475: under fire a cold shield goes on warming up, and it is told once when it falls and once when it is there again, not every second. The dial at 100 is the game without the rule
    [Fact]
    public void ItWarmsUpUnderFire()
    {
        var b = Met(Open with { Attacker = Foe }, Clear, 2500);
        var rake = b.Ships[Foe];
        int rises = 0, times = 0; long had = 0; bool up = false, first = true;
        var hand = b.Ships[Hand]; void Whole() { hand.Shield = hand.Class.ShieldMilli; foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; Array.Clear(s.Systems); } }
        Nailed(b, 1, Whole);
        while (b.Tick < Warm)
        {
            var told = Nailed(b, 1, Whole).OfType<ShieldChanged>().Where(e => e.Ship == Foe).ToList();
            if (b.Tick % 10 == 0 && rake.Shield > had) rises++;
            foreach (var e in told)
            {
                if (first) { Assert.False(e.Up); first = false; } else Assert.Equal(!up, e.Up); // it falls first, then by turns
                if (e.Up) Assert.True(rake.Shield >= rake.Class.ShieldMilli / 4);
                up = e.Up; times++;
            }
            had = rake.Shield;
        }
        Assert.True(b.Ships[Hand].Tally.ShieldDone > 0);
        Assert.InRange(rises, 170, 180); // every second, whatever hits it
        Assert.InRange(times, 0, 20);
        var off = Met(Open with { Attacker = Foe }, With(p => p with { ColdShieldPercent = 100 }));
        Assert.Equal(off.Ships[Foe].Class.ShieldMilli, off.Ships[Foe].Shield);
        Assert.Equal(0, off.Scene.WarmAt(Foe, off.Data.Params));
    }

    // m7-space-battle T476: a ship whose shield generator is gone does not warm up; its card must not promise it either
    [Fact]
    public void WithoutAGeneratorItStaysCold()
    {
        var b = Fight(Harmless, 1, Open with { Attacker = Foe }, At("Mandate", 0, -5000, 0), At("Rake", 0, 4000, 180) with { Hits = Enumerable.Range(0, 8).Select(k => k == (int)SpaceSystem.ShieldGen ? SpaceDamage.Broken : 0).ToImmutableArray() });
        for (int k = 0; k < 300; k++) b.Step();
        Assert.Equal((0L, -1), (b.Ships[Foe].Shield, b.View(Foe).Ship(Foe)!.ShieldBackAt));
    }
}
