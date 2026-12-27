using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big escorts lie still beside a friend at rest as long as nobody is in sight. rule: m7-space-battle §8 (Escort), §10.6 (order 145)</summary>
public class SpaceEscortTests
{
    private static readonly SpaceData Foggy = With(p => p with { Guns = false });

    /// <summary>A Mandate at rest, its escorts to both sides of it and a little behind; an enemy far out of sight.</summary>
    private static SB Beside(params string[] escorts)
    {
        var ships = new List<SpaceStart> { At("Mandate", 0, -3000, 0) };
        for (int i = 0; i < escorts.Length; i++) ships.Add(At(escorts[i], (i % 2 == 0 ? 1 : -1) * (1200 + i / 2 * 1300), -3300 - i * 250, 0));
        ships.Add(At("Rake", 0, 60_000, 0));
        var b = Fight(Foggy, 1, Open with { RadiusMm = 100_000 * M }, ships.ToArray());
        for (int i = 1; i <= escorts.Length; i++) b.Submit(SpaceOrder.Escort(i, 0));
        return b;
    }
    private static void Steps(SB b, int n) { for (int k = 0; k < n; k++) b.Step(); }
    private static long FromPlace(SB b, int ship) => b.EscortPlace(ship) is { } p ? Away(b.Ships[ship].Motion, p.X, p.Y) : long.MaxValue;

    // m7-space-battle T501: beside a Mandate at rest, with nobody in sight, a Statute, a Warrant and two Decrees fly to their places once and lie there: from 10 to 120 s each turns at most 200 degrees in all,
    // once at its place it flies less than a kilometre more, and at the end it lies still with its bow the way the Mandate looks. Before they flew circles as long as nobody came
    [Theory]
    [InlineData("Statute", "Warrant", "Decree", "Decree")]
    [InlineData("Decree")]
    [InlineData("Injunction", "Mandate")]
    public void BigEscortsLieStill(params string[] escorts)
    {
        var b = Beside(escorts);
        Steps(b, 100);
        var turned = new long[escorts.Length + 1]; var after = new long[escorts.Length + 1]; var there = new bool[escorts.Length + 1];
        var was = b.Ships.Select(s => s.Motion).ToArray();
        for (int k = 100; k < 1200; k++)
        {
            b.Step();
            for (int i = 1; i <= escorts.Length; i++)
            {
                var m = b.Ships[i].Motion;
                turned[i] += Off(was[i].H, m.H);
                if (there[i]) after[i] += Away(was[i], m); else there[i] = FromPlace(b, i) < 400 * M;
                was[i] = m;
            }
        }
        for (int i = 1; i <= escorts.Length; i++)
        {
            Assert.True(there[i] && turned[i] <= 200L * Deg && after[i] < 1000 * M, $"{escorts[i - 1]} {i}: at its place {there[i]}, turned {turned[i] / Deg} degrees, {after[i] / M} m after it was there");
            Assert.True(was[i].Speed == 0 && Off(was[i].H, was[0].H) < 5 * Deg, $"{escorts[i - 1]} {i}: at the end {was[i].Speed} fast, {Off(was[i].H, was[0].H) / Deg} degrees off its friend's bow");
        }
    }

    // m7-space-battle T502: they get up again: when the Mandate flies off they fly with it, when it lies still again so do they, and when an enemy comes into sight they fly to their places between the two.
    // A Writ goes on circling
    [Fact]
    public void TheyGetUpAgain()
    {
        var b = Beside("Decree", "Writ");
        Steps(b, 1200);
        Assert.Equal(0, b.Ships[1].Motion.Speed);
        Assert.True(b.Ships[2].Motion.Speed * 5 > b.Ships[2].Class.TopSpeed);
        b.Submit(SpaceOrder.Move(0, (0, 5000 * M)));
        Steps(b, 200);
        Assert.True(b.Ships[1].Motion.Speed * 5 > b.Ships[1].Class.TopSpeed, $"the Mandate is under way, the Decree {b.Ships[1].Motion.Speed} fast");
        Steps(b, 2200);
        Assert.True(b.Ships[0].Motion.Speed == 0 && b.Ships[1].Motion.Speed == 0 && FromPlace(b, 1) < 400 * M, $"the Decree {b.Ships[1].Motion.Speed} fast, {FromPlace(b, 1) / M} m from its place");

        b = Fight(Foggy, 1, Open with { RadiusMm = 100_000 * M }, At("Mandate", 0, -3000, 0), At("Decree", 1200, -3300, 0), At("Rake", 30_000, -3000, 270));
        b.Submit(SpaceOrder.Escort(1, 0)); b.Submit(SpaceOrder.Stop(0));
        Steps(b, 1000);
        Assert.Equal(0, b.Ships[1].Motion.Speed);
        b.Submit(SpaceOrder.Move(2, (3000 * M, -3000 * M)));
        int seen = -1;
        for (int k = 0; k < 4000 && (seen < 0 || k < seen + 600); k++) { b.Step(); if (seen < 0 && (b.Ships[2].SeenBy & 1) != 0) seen = k; }
        Assert.True(seen >= 0);
        var (f, e, r) = (b.Ships[0].Motion, b.Ships[1].Motion, b.Ships[2].Motion);
        Assert.True(e.Speed > 0 && Off(SpaceMath.Direction(e.Xmm - f.Xmm, e.Ymm - f.Ymm), SpaceMath.Direction(r.Xmm - f.Xmm, r.Ymm - f.Ymm)) < 60 * Deg, "a minute after the Rake was seen the Decree is between the two");
    }

    // m7-space-battle §8 (Escort): the screen can say who guards the engines of its friend: a Writ beside a Mandate that a Wasp comes for (T111). Not when it is a Homeward that comes, and the other side is told nothing
    [Theory]
    [InlineData("Wasp", true)]
    [InlineData("Homeward", false)]
    public void TheViewSaysWhoGuardsTheStern(string enemy, bool guards)
    {
        var b = Fight(Harmless, 1, Open, At("Mandate", 0, 0, 0), At(enemy, 2500, 4000, 180), At("Writ", 0, 1500, 0));
        b.Step(); b.Submit(SpaceOrder.Attack(1, 0)); b.Submit(SpaceOrder.Escort(2, 0, 180 * Deg));
        int said = 0;
        for (int k = 0; k < 600; k++) { b.Step(); if (b.View(0).Ship(2)!.GuardsStern) said++; Assert.False(b.View(1).Ship(2)?.GuardsStern ?? false); }
        Assert.True(guards ? said > 400 : said == 0, $"{said} of 600");
    }
}
