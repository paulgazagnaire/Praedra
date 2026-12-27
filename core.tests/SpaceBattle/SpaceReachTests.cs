using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big ship that attacks does not come to rest just outside its own reach, and a ship that turns round brakes meanwhile. rule: m7-space-battle §7.3, §7.5, §10.3 (orders 168, 175)</summary>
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

    // m7-space-battle T640: a big ship at full speed turns to attack one enemy and is told in the middle of the turn, after 4 to 10 s, to attack another one almost straight behind it, or to go there: its nose goes on turning to
    // one side, its way would be shorter round the other. It brakes at once and does not glide on until its nose is round. How much further that way than its brakes need, before: a Mandate 719 m on average and
    // 1,558 at worst, a Rake 189 and 778, a Grudge 174 and 615. With a Move as the second order a
    // Rake 138 and 293, a Grudge 99 and 234, an Edict 342 and 653. A small ship under way never stops to turn (§10.7), so this is for big ones
    [Theory]
    [InlineData("Mandate", "Rake", "Edict", false, 200, 400)]
    [InlineData("Rake", "Mandate", "Barricade", false, 100, 150)]
    [InlineData("Rake", "Mandate", "Barricade", true, 100, 250)]
    [InlineData("Grudge", "Mandate", "Barricade", false, 60, 100)]
    [InlineData("Grudge", "Mandate", "Barricade", true, 75, 200)]
    [InlineData("Edict", "Rake", "Mandate", true, 300, 600)]
    public void ItBrakesWhileItTurns(string who, string whom, string friend, bool moves, int average, int worst)
    {
        var goesIn = With(p => p with { Fog = false, DamagePercent = 0, GoInShieldPercent = 100 }); // nobody waits outside for a shield to fall
        var further = new List<long>();
        foreach (int first in new[] { 90, 135 })
            foreach (int second in new[] { 150, 160, 170 })
                foreach (int wait in new[] { 40, 70, 100 })
                    foreach (int side in new[] { 1, -1 })
                    {
                        var behind = Round(second * side);
                        var b = Fight(goesIn, 1, Open, At(who, 0, -2000, 0), Round(-first * side), moves ? At(whom, -6800, 1500, 0) : Round(second * side), At(friend, -6000, -3500, 0));
                        b.Submit(SpaceOrder.Move(0, (0, 9000 * M)));
                        while (b.Tick < 300) b.Step();
                        b.Submit(SpaceOrder.Attack(0, 1));
                        while (b.Tick < 300 + wait) b.Step();
                        var s = b.Ships[0]; var from = s.M;
                        b.Submit(moves ? SpaceOrder.Move(0, (behind.X, behind.Y)) : SpaceOrder.Attack(0, 2));
                        long far = 0, on = 0;
                        while (on >= 0 && b.Tick < 1400)
                        {
                            b.Step();
                            on = ((s.M.Xmm - from.Xmm) * (from.VX / 1000) + (s.M.Ymm - from.Ymm) * (from.VY / 1000)) / (from.Speed / 1000); // so far on the way it flew when the order came
                            far = Math.Max(far, on);
                        }
                        further.Add((far - from.Speed * from.Speed / (2L * s.Class.Push) / 1000) / 1000);
                    }
        output.WriteLine($"{further.Average():0} m further than the brakes need; {string.Join(' ', further)}");
        Assert.True(further.Max() <= worst && further.Average() <= average, $"{further.Average():0} m further than the brakes need on average, {further.Max()} m at worst");

        SpaceStart Round(int degrees) => At(whom, SpaceMath.Scale(5000, SpaceMath.Sin(SpaceMath.Wrap(degrees * (long)Deg))), SpaceMath.Scale(5000, SpaceMath.Cos(SpaceMath.Wrap(degrees * (long)Deg))) - 1000, 0);
    }

    // m7-space-battle T641: a Wasp and a Writ at full speed are called back to a friend 5 km off, 150 to 180 degrees behind them: they brake while the nose comes round, at most 300 m further than the
    // brakes need (1,080 and 680 before, in a wide bend at full speed)
    [Theory]
    [InlineData("Wasp", "Barricade", "Mandate")]
    [InlineData("Writ", "Edict", "Rake")]
    public void CalledBackAsAnEscortItBrakes(string who, string friend, string foe)
    {
        var further = new List<long>();
        foreach (int behind in new[] { 150, 165, 180, -150, -165 })
        {
            int a = SpaceMath.Wrap(behind * (long)Deg);
            var b = Fight(Harmless, 1, Open, At(who, 0, -2000, 0), At(foe, -5000, 4500, 0), At(foe, 5000, 4500, 0), At(friend, SpaceMath.Scale(5000, SpaceMath.Sin(a)), SpaceMath.Scale(5000, SpaceMath.Cos(a)) - 1000, 0));
            b.Submit(SpaceOrder.Move(0, (0, 9000 * M)));
            while (b.Tick < 150) b.Step();
            var s = b.Ships[0]; var from = s.M;
            b.Submit(SpaceOrder.Escort(0, 3));
            long far = 0, on = 0;
            while (on >= 0 && b.Tick < 800)
            {
                b.Step();
                on = ((s.M.Xmm - from.Xmm) * (from.VX / 1000) + (s.M.Ymm - from.Ymm) * (from.VY / 1000)) / (from.Speed / 1000);
                far = Math.Max(far, on);
            }
            Assert.True(on < 0, $"{behind} degrees: it never came back");
            further.Add((far - from.Speed * from.Speed / (2L * s.Class.Push) / 1000) / 1000);
        }
        output.WriteLine($"{who}: {string.Join(' ', further)} m further than the brakes need");
        Assert.True(further.Max() <= 300, $"{further.Max()} m further than the brakes need");
    }

    // m7-space-battle T642: friend and enemy pass one another, and the place of an escort 5 km away swings round its friend faster than any ship can fly. The escort flies to its friend all the same:
    // after 30 s the Wasp is within 2 km of its Rake (4.8 km before: it flew along with the swing of its place). A Writ is slower than its Decree II, which comes toward it: they meet, and after 50 s it
    // is within 2 km (5.9 km before: it flew beside its friend the way that one flew, and never to it)
    [Theory]
    [InlineData("Wasp", "Rake", "Mandate", "Edict", 340, -3000, -500, 160, 30)]
    [InlineData("Writ", "Decree II", "Ark", "Rake", 270, -6000, -3500, 100, 50)]
    public void AnEscortFarOffFliesToItsFriend(string who, string friend, string foe, string other, int heading, int toX, int toY, int ordered, int seconds)
    {
        var b = Fight(Harmless, 1, Open, At(who, -2000, -3500, heading), At(friend, -300, 4300, 190), At(foe, -1200, 1000, 0), At(other, 6000, -3500, 0));
        b.Submit(SpaceOrder.Move(0, (toX * M, toY * M)));
        b.Submit(SpaceOrder.Move(1, (-1500 * M, -1500 * M)));
        b.Submit(SpaceOrder.Move(2, (-1200 * M, 6500 * M)));
        while (b.Tick < ordered) b.Step();
        b.Submit(SpaceOrder.Escort(0, 1));
        long Off() => Away(b.Ships[0].M, b.Ships[1].M) / 1000;
        long before = Off(); var way = new List<long>();
        while (b.Tick < ordered + seconds * 10) { b.Step(); if (b.Tick % 50 == 0) way.Add(Off()); }
        output.WriteLine($"{who}: {before} m off, then every five seconds {string.Join(' ', way)}");
        Assert.True(way[^1] <= 2000, $"{before} m off, and still {way[^1]} m after {seconds} s");
    }
}
