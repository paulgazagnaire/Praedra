using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big ships that a person sent at one enemy with one order go on to one enemy. Rule sheet: m7-space-battle §9, order 226.</summary>
public class SpaceOneEnemyTests(ITestOutputHelper output)
{
    /// <summary>Two Decrees, 3 km apart, are sent at the Wasp between them, and it dies: whom each of them takes then.</summary>
    /// <param name="apart">So many ticks lie between the two orders.</param>
    private (int, int) GoOn(int person, int apart, SpaceTask? task, params SpaceStart[] others)
    {
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = false }), 1, Open with { Person = person, Task = task }, new[] { At("Decree", -1500, -6000, 0), At("Decree", 1500, -6000, 0), At("Wasp", 0, -4500, 0) }.Concat(others).ToArray());
        for (int i = 0; i < 5; i++) b.Step();
        b.Submit(SpaceOrder.Attack(0, 2)); for (int i = 0; i < apart; i++) b.Step();
        b.Submit(SpaceOrder.Attack(1, 2)); for (int i = 0; i < 20; i++) b.Step();
        b.Ships[2].HullLost = b.Ships[2].Hull;
        for (int i = 0; i < 20; i++) b.Step();
        var at = b.Ships.Take(2).Select(s => s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o ? o.Target : -1).ToList();
        output.WriteLine($"{at[0]} and {at[1]}; from the first {string.Join(" ", b.Ships.Skip(3).Select(x => SB.Gap(b.Ships[0].Class, b.Ships[0].M, x.Class, x.M) / 1000))} m, from the second {string.Join(" ", b.Ships.Skip(3).Select(x => SB.Gap(b.Ships[1].Class, b.Ships[1].M, x.Class, x.M) / 1000))} m");
        return (at[0], at[1]);
    }

    // m7-space-battle T753: nobody is in reach, and each of the two has another enemy nearest to it. Sent with one order they take the same one, the one nearest to both together, also when a tick falls between the two orders of the click.
    // Sent one after the other, or by the computer, each takes its own
    [Theory, InlineData(0, 0, 4, 4), InlineData(0, 1, 4, 4), InlineData(0, 30, 3, 4), InlineData(-1, 0, 3, 4)]
    public void TheyGoOnToOneEnemy(int person, int apart, int first, int second)
        => Assert.Equal((first, second), GoOn(person, apart, null, At("Hauler", -4500, 4500, 90), At("Hauler", 4000, 4500, 90)));

    [Theory]
    [InlineData("Hauler", -3500, -2000, "Homeward", 4500, -2000)]
    [InlineData("Hauler", -5500, -2000, "Homeward", 5500, -2000)]
    [InlineData("Hauler", 0, -1000, "Homeward", 0, 3000)]
    public void Look(string a, int ax, int ay, string c, int cx, int cy)
    {
        foreach (int p in new[] { 0, -1 }) output.WriteLine($"LOOK person {p}: {GoOn(p, 0, null, At(a, ax, ay, 90), At(c, cx, cy, 90))}");
    }
}
