using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big escorts lie still beside a friend at rest as long as nobody is in sight. rule: m7-space-battle §8 (Escort), §10.6 (order 145)</summary>
public class SpaceEscortTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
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

    // m7-space-battle T505: an escort that is far off flies to its friend like a move and is an escort only there. A Writ, 40 starts over all built places: how much later than on a straight way at top speed
    // it is with its Mandate, on average. The Mandate at rest and nobody in sight: at most 25 s (19; laid out a piece at a time from the start 31); the Mandate under way and an enemy in sight: at most 32 s (27; before 37)
    [Theory]
    [InlineData(false, false, 25)]
    [InlineData(true, true, 32)]
    public void AnEscortFarOffComesStraight(bool foe, bool moves, int most)
    {
        long later = Later(foe, moves);
        Assert.True(later <= most, $"{later} s later on average");
    }

    private const long WithIt = 2600 * M; // so near it is with its friend

    /// <summary>A Mandate II and a Writ 3.8 to 6 km from it in every built place, the Writ told to escort it: how many seconds later than on a straight way at top speed it is with the Mandate, on average.</summary>
    private static long Later(bool foe, bool moves)
    {
        var data = With(p => p with { Fog = false, Guns = false, HelplessTicks = 0, NoFightTicks = 100_000, FightsOn = false });
        var places = SpaceFight.All(Design).Select(f => f.Scene(Design, data)).DistinctBy(s => s.Name).Where(s => s.Rocks.Length > 2).ToArray();
        var later = new long[40];
        Parallel.For(0, later.Length, i =>
        {
            var rng = new GameRng((ulong)(4 * i + (moves ? 2 : 0) + (foe ? 1 : 0) + 1));
            SpaceStart Round(string name, long x, long y, long far, int at) => new(name, (x + SpaceMath.Scale(far, SpaceMath.Sin(at * Deg))) * M, (y + SpaceMath.Scale(far, SpaceMath.Cos(at * Deg))) * M, rng.NextInt(0, 359) * Deg);
            SB? b = null;
            for (int n = 0; b == null; n++)
            {
                Assert.True(n < 100, "no room");
                long x = rng.NextInt(-3000, 3000), y = rng.NextInt(-3000, 3000);
                var ships = new List<SpaceStart> { Round("Mandate II", x, y, 0, 0), Round("Writ", x, y, rng.NextInt(3800, 6000), rng.NextInt(0, 359)) };
                if (foe) ships.Add(Round("Homeward", x, y, 5500, rng.NextInt(0, 359)));
                try { b = Fight(data, (ulong)i, places[i % places.Length] with { Squadrons = ImmutableArray<SquadronStart>.Empty, Task = null }, ships.ToArray()); } catch (ArgumentException) { } // one of them on a rock
            }
            var (friend, writ) = (b.Ships[0], b.Ships[1]);
            var from = writ.Motion;
            b.Submit(SpaceOrder.Escort(1, 0, 90 * Deg));
            if (foe) b.Submit(SpaceOrder.Behave(2, SpaceBehaviour.Passive));
            if (moves) b.Submit(SpaceOrder.Move(0, (-friend.Motion.Xmm, -friend.Motion.Ymm)));
            int could = -1;
            while (b.Tick < 3000 && Away(friend.Motion, writ.Motion) > WithIt)
            {
                b.Step();
                if (could < 0 && Away(friend.Motion, from.Xmm, from.Ymm) - WithIt <= (long)writ.Class.TopSpeed * b.Tick / 1000) could = b.Tick;
            }
            later[i] = b.Tick - Math.Max(could, 0);
        });
        return later.Sum() / later.Length / 10;
    }
}
