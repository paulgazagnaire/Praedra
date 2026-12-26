using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Whoever lies still is an easy target: heavy and pulse shells do it half as much harm again. rule: m7-space-battle §12.14</summary>
public class SpaceEasyTargetTests
{
    private static readonly SpaceData On = With(p => p with { Fog = false, StillDamagePercent = 150, FightsOn = false }), Off = With(p => p with { Fog = false, StillDamagePercent = 100, FightsOn = false });

    // m7-space-battle T501: a ship that has been slower than 15% of its top speed for ten seconds is an easy target, and both sides see it; one that flies is none, one that stops becomes one ten seconds later, and
    // one that gets under way again is none from the first moment on. A squadron never is
    [Fact]
    public void WhoLiesStillIsOne()
    {
        var b = Fight(With(p => p with { Fog = false, Guns = false, StillDamagePercent = 150 }), 1, Open, At("Mandate", 0, -5000, 0), At("Rake", 0, 5000, 180));
        b.Submit(SpaceOrder.Move(0, (0, -1000 * M)));
        int slow = 0;
        bool flew = false, stopped = false;
        for (int k = 0; k < 2500; k++)
        {
            b.Step();
            var s = b.Ships[0];
            slow = s.Motion.Speed * 100 < s.Class.TopSpeed * 15 ? slow + 1 : 0;
            Assert.Equal(slow >= 100, b.View(0).Ship(0)!.EasyTarget);
            Assert.Equal(slow >= 100, b.View(1).Ship(0)!.EasyTarget);
            flew |= slow == 0; stopped |= flew && slow >= 100;
            Assert.Equal(b.Tick >= 100, b.View(0).Ship(1)!.EasyTarget); // the Rake never moves
        }
        Assert.True(flew && stopped, "it did not fly and stop, so this says nothing");
        Assert.All(Fight(Off, 1, Open, At("Mandate", 0, 0, 0)).View(0).Ships, s => Assert.False(s.EasyTarget));
    }

    // m7-space-battle T502: every heavy and pulse shell takes half as much again from its shield and its hull, to the last thousandth but for the rounding, and what bounces off the shield still bounces; CIWS does the same as before
    [Theory]
    [InlineData("Mandate", "Rake", true)]
    [InlineData("Rake", "Mandate", true)]
    [InlineData("Writ", "Dodger", false)] // CIWS, at a hull without armour whose shield is down
    public void ItTakesHalfAsMuchAgain(string by, string at, bool more)
    {
        var (one, two) = (Hurt(On), Hurt(Off));
        Assert.True(two.Shield + two.Hull > 0, "nobody was hurt");
        Assert.Equal(two.Hits, one.Hits);
        long share = (one.Shield + one.Hull) * 1000 / (two.Shield + two.Hull);
        if (more) Assert.InRange(share, 1450, 1550); else Assert.Equal(1000, share);

        // the first shells that land after the ten seconds, on a ship that never moves
        (long Shield, long Hull, int Hits) Hurt(SpaceData data)
        {
            var b = Fight(data, 3, Open, At(by, 0, 0, 90), At(at, 0, more ? 2500 : 1200, 90));
                        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
            for (int k = 0; k < 110; k++) b.Step();
            b.Submit(SpaceOrder.Attack(0, 1));
            b.DrainEvents();
            var landed = new List<TurnLanded>();
            for (int k = 0; k < 400 && landed.Sum(t => t.Hits) < 6; k++) { if (!more) b.Ships[1].Shield = 0; b.Step(); landed.AddRange(b.DrainEvents().OfType<TurnLanded>().Where(t => t.Target == 1)); }
            return (landed.Sum(t => t.Shield), landed.Sum(t => t.Hull), landed.Sum(t => t.Hits));
        }
    }
}
