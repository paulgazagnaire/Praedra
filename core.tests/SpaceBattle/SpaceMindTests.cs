using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A ship that attacks does not change its mind (sheet §10.12).</summary>
public class SpaceMindTests(ITestOutputHelper output)
{
    private static readonly SpaceData Quiet = With(p => p with { Fog = false, DamagePercent = 0, NoFightTicks = 100_000, HelplessTicks = 0 });

    /// <summary>In the rings, from the near shore: a Mandate, and a Rake beyond the stones, 4 km off, with no straight way between them.</summary>
    private static SB BeyondTheStones(int nose)
    {
        var ground = SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), "rings");
        var scene = SpaceScene.Of(ground, SpaceFleet.Parse("Mandate"), SpaceFleet.Parse("Rake"), -1, 0, Quiet) with { Ships = ImmutableArray.Create(At("Mandate", -78, -931, nose), At("Rake", -770, 3010, 260)) };
        var b = SB.Create(scene, Quiet, 1, false, true);
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        return b;
    }

    // m7-space-battle T173: an enemy behind stones, the nose anywhere at the start: the ship finds the way round, keeps it, and fires its first shell within 135 s. It turns about once at most on the way
    [Fact]
    public void ItTakesTheWayRoundTheStones()
    {
        var says = new string[12];
        Parallel.For(0, says.Length, k =>
        {
            var b = BeyondTheStones(k * 30);
            b.Submit(SpaceOrder.Attack(0, 1));
            var (first, abouts) = (-1, Abouts(b, 0, 1500, () => { }, out var shots));
            if (shots.Count > 0) first = shots[0];
            says[k] = $"{(first is >= 0 and <= 1350 && abouts <= 1 ? "" : "BAD ")}nose {k * 30}: first shell {first / 10} s, {abouts} turn-abouts";
        });
        output.WriteLine(string.Join("\n", says));
        Assert.All(says, s => Assert.False(s.StartsWith("BAD"), s));
    }

    // m7-space-battle T174: the same order for the same enemy, once a second for two minutes: every ship is where it is without that, to the millimetre
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    [InlineData("Writ", "Wasp")]
    public void TheSameOrderAgainChangesNothing(string name, string target)
    {
        SB[] two = { Fight(Quiet, 1, SpaceRuns.Free(Scene("three-rocks")), At(name, -1500, -4500, 200), At(target, 1500, 3500, 100)), Fight(Quiet, 1, SpaceRuns.Free(Scene("three-rocks")), At(name, -1500, -4500, 200), At(target, 1500, 3500, 100)) };
        foreach (var b in two) { b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Attack(1, 0)); }
        for (int t = 0; t < 1200; t++)
        {
            if (t >= 50 && t % 10 == 0) two[1].Submit(SpaceOrder.Attack(0, 1));
            foreach (var b in two) b.Step();
            for (int i = 0; i < 2; i++) Assert.True(two[0].Ships[i].M.Equals(two[1].Ships[i].M), $"tick {t}: {two[0].Ships[i].Class.Name} is {Away(two[0].Ships[i].M, two[1].Ships[i].M)} mm off");
        }
    }

    // m7-space-battle T175: two Warrants behind their Mandate, all three told to attack the same Dodger: the two go round the big one instead of waiting behind it. Both have fired within 45 s when
    // their noses are at most 60 degrees off, and within 70 s from any heading: half a turn alone takes a Warrant 43 s
    [Theory]
    [InlineData(60, 450)]
    [InlineData(180, 700)]
    public void TwoBehindABigFriendGoRoundIt(int off, int until)
    {
        var first = new int[16][];
        Parallel.For(0, first.Length, k =>
        {
            var rng = new GameRng((ulong)k + 1);
            int R(int a, int b) => rng.NextInt(a, b);
            var b = Fight(Quiet, (ulong)k + 1, Open, At("Mandate", 0, 0, R(-20, 20)), At("Warrant", -700 + R(-200, 200), -1900 + R(-200, 100), R(-off, off)), At("Warrant", 700 + R(-200, 200), -1900 + R(-200, 100), R(-off, off)),
                At("Dodger", R(-1200, 600), 2500 + R(-300, 300), R(0, 359)));
            for (int i = 0; i < 3; i++) b.Submit(SpaceOrder.Attack(i, 3));
            if (k % 2 == 1) b.Submit(SpaceOrder.Attack(3, 0));
            first[k] = [-1, 1200, 1200, -1];
            while (b.Tick < 1200 && first[k].Max() == 1200) { b.Step(); foreach (var e in b.DrainEvents()) if (e is TurnFired { Ship: 1 or 2 } f) first[k][f.Ship] = Math.Min(first[k][f.Ship], b.Tick); }
        });
        string says = string.Join("; ", first.Select((f, k) => $"{k}: {f[1] / 10} and {f[2] / 10} s"));
        output.WriteLine(says);
        Assert.True(first.All(f => f.Max() <= until), says);
    }

    // m7-space-battle T176: every fight of the list once, the computer on both sides. A turn-about is a new flight within 5 s of the last one, at the same enemy, that ends with the nose more than 100
    // degrees elsewhere or goes the other end first. Counted over the time that living ships have an attack order: 1.1 to 1.2 a minute (2.4 before order 99), and 15 new ways. The marks are a third above
    [Fact, Trait("Category", "Play")]
    public void NobodyTurnsToAndFro()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
        var fights = SpaceFight.All(design).Where(f => !f.Fleets.IsEmpty).ToArray();
        long ticks = 0; int abouts = 0, plans = 0;
        Parallel.For(0, fights.Length, k =>
        {
            var b = SB.Create(fights[k].Scene(design, data, 1), data, 1, false, true);
            var led = new ISpaceCommander[] { new ComputerAdmiral(0, AdmiralGrade.Normal, 1), new ComputerAdmiral(1, AdmiralGrade.Normal, 2) };
            var last = new Dictionary<int, (int Tick, int Nose, bool Astern, int Target)>();
            while (b.Result == null)
            {
                b.Step();
                foreach (var s in b.Ships) if (s is { Gone: false, CurrentOrder.Kind: SpaceOrderKind.Attack }) Interlocked.Increment(ref ticks);
                foreach (var e in b.DrainEvents())
                {
                    if (e is not PlanMade p) continue;
                    if (b.Ships[p.Ship].CurrentOrder is not { Kind: SpaceOrderKind.Attack } o) { last.Remove(p.Ship); continue; }
                    Interlocked.Increment(ref plans);
                    // another enemy is another flight
                    if (last.TryGetValue(p.Ship, out var was) && was.Target == o.Target && b.Tick - was.Tick < 50 && (Off(p.Plan.Rest.H, was.Nose) > 100 * Deg || p.Plan.Astern != was.Astern)) Interlocked.Increment(ref abouts);
                    last[p.Ship] = (b.Tick, p.Plan.Rest.H, p.Plan.Astern, o.Target);
                }
                foreach (int side in new[] { 0, 1 }) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
            }
        });
        string says = $"{fights.Length} fights, {ticks / 600} minutes under attack orders: {abouts * 600.0 / ticks:F2} turn-abouts and {plans * 600.0 / ticks:F1} new ways a minute";
        output.WriteLine(says);
        Assert.True(fights.Length >= 12 && abouts * 6000L <= 16 * ticks && plans * 600L <= 21 * ticks, says);
    }

    /// <summary>Counts the turn-abouts of a ship for so many ticks: a new flight within 5 s of the last one that ends with the nose more than 100 degrees elsewhere, or goes the other end first.</summary>
    private static int Abouts(SB b, int ship, int ticks, Action each, out List<int> shots)
    {
        int abouts = 0;
        shots = new List<int>();
        var last = (Tick: -999, Nose: 0, Astern: false);
        for (int t = 0; t < ticks && b.Result == null; t++)
        {
            each(); b.Step();
            foreach (var e in b.DrainEvents())
            {
                if (e is TurnFired f && f.Ship == ship) shots.Add(b.Tick);
                if (e is not PlanMade p || p.Ship != ship) continue;
                if (b.Tick - last.Tick < 50 && (Off(p.Plan.Rest.H, last.Nose) > 100 * Deg || p.Plan.Astern != last.Astern)) abouts++;
                last = (b.Tick, p.Plan.Rest.H, p.Plan.Astern);
            }
        }
        return abouts;
    }
}
