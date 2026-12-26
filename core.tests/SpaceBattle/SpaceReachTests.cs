using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big ship that attacks does not come to rest just outside its own reach. rule: m7-space-battle §7.5, §10.3 (order 168)</summary>
public class SpaceReachTests(ITestOutputHelper output)
{
    // m7-space-battle T620: two big ships attack each other in the open, from 7 to 13 km, head on and 30 degrees off. The one with the shorter reach is slower than a third of its top speed just outside that reach
    // for less than 3 s on average (up to 11 s before), and it has its target in reach after so many seconds on average (53, 43 and 89 before). No limit for a single duel: the Warrant is faster than the Hauler
    // and has the longer guns, so it decides when the Hauler gets there (139 s at worst, 116 before)
    [Theory]
    [InlineData("Subpoena", "Homeward", 48)] [InlineData("Ark", "Decree II", 40)] [InlineData("Hauler", "Warrant", 78)]
    public void ItDoesNotStopShortOfItsReach(string who, string whom, int seconds)
    {
        var there = new List<int>();
        int slow = 0;
        for (int km = 7; km <= 13; km++)
            foreach (int heading in new[] { 180, 150, 210 })
            {
                var b = Fight(Harmless, 1, Open, At(who, 0, -6000, 0), At(whom, 0, km * 1000 - 6000, heading));
                b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Attack(1, 0));
                var (s, t) = (b.Ships[0], b.Ships[1]);
                long gap;
                while ((gap = SB.Gap(s.Class, s.M, t.Class, t.M)) > s.Class.LongReachMm && b.Tick < 1500)
                {
                    b.Step();
                    if (gap * 3 < s.Class.LongReachMm * 4L && s.M.Speed * 3 < s.Class.TopSpeed) slow++;
                }
                there.Add(b.Tick);
            }
        output.WriteLine($"{who} at {whom}: in reach after {there.Average() / 10:0.0} s, slow just outside it for {slow / 10.0 / there.Count:0.0} s; {string.Join(' ', there.Select(k => k / 10))}");
        Assert.True(slow < 30 * there.Count, $"slow just outside its reach for {slow / 10.0 / there.Count:0.0} s on average");
        Assert.True(there.Average() < seconds * 10, $"in reach after {there.Average() / 10:0.0} s on average");
    }

    // m7-space-battle T621: a Homeward flies at a Subpoena and comes to rest at one of thirteen places. The Subpoena sees it brake and has it in reach after 80 s at the latest (86 when it takes it to fly on)
    [Fact]
    public void ItSeesTheEnemyBrake()
    {
        var there = new List<int>();
        for (int y = 0; y <= 3000; y += 250)
        {
            var b = Fight(Harmless, 1, Open, At("Subpoena", 0, -6000, 0), At("Homeward", 0, 6000, 180));
            b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Move(1, (0, y * M)));
            var (s, t) = (b.Ships[0], b.Ships[1]);
            while (SB.Gap(s.Class, s.M, t.Class, t.M) > s.Class.LongReachMm && b.Tick < 1500) b.Step();
            there.Add(b.Tick / 10);
        }
        output.WriteLine($"in reach after {there.Average():0.0} s; {string.Join(' ', there)}");
        Assert.True(there.Max() <= 80, $"in reach only after {there.Max()} s");
    }
}
