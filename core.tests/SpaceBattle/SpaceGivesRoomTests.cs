using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big ships among big enemies that are under way. Rule sheet: m7-space-battle §7.5.</summary>
public class SpaceGivesRoomTests(ITestOutputHelper output)
{
    // m7-space-battle T748: big ships that are sent through a fleet that comes for them, or at one ship of it, bend their way round the spots where the others will be, instead of making the safe stop in front of them.
    // Sixty starts, no guns: so many safe stops of big ships for a big enemy, all together (with the rule about half as many as without it)
    [Theory]
    [InlineData(false, 1000)]
    [InlineData(true, 1000)]
    public void TheyDoNotStopDeadInFrontOfAnEnemy(bool attack, int most)
    {
        int stops = 0;
        Parallel.For(0, 60, i =>
        {
            var b = Fight(Harmless, (ulong)i + 1, Open, At("Mandate", -1600 - 15 * i, -4500, 0), At("Warrant", 0, -4500 + 20 * i, 0), At("Decree II", 1600, -4500, 0),
                At("Rake", -2200 + 20 * i, 4500, 180), At("Grudge", 200, 4500 - 15 * i, 180), At("Ark", 1800, 4500, 180));
            b.Step();
            for (int k = 0; k < 3; k++)
            {
                b.Submit(attack ? SpaceOrder.Attack(k, 3 + i % 3) : SpaceOrder.Move(k, (b.Ships[k].M.Xmm, 4500 * M)));
                b.Submit(SpaceOrder.Attack(3 + k, i / 3 % 3));
            }
            var held = new bool[6];
            while (b.Tick < 1200)
            {
                b.Step();
                foreach (var s in b.Ships) { bool now = s.HeldBy >= 0 && b.Ships[s.HeldBy].Side != s.Side; if (now && !held[s.Id]) Interlocked.Increment(ref stops); held[s.Id] = now; }
            }
        });
        output.WriteLine($"{(attack ? "at one of them" : "through them")}: {stops} safe stops");
        Assert.True(stops <= most, $"{stops} safe stops for an enemy in sixty meetings");
    }
}
