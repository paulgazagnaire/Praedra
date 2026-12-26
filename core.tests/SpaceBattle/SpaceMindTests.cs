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
    // their noses are at most 60 degrees off, and within 70 s from any heading: half a turn alone takes a Warrant 43 s. Counted by the first shot, so with `RealShells` off: with it on a gun also waits
    // until the big one is out of its line (§11.9), and when the Dodger flies round the far side of the Mandate that is no fault of the way
    [Theory]
    [InlineData(60, 450)]
    [InlineData(180, 700)]
    public void TwoBehindABigFriendGoRoundIt(int off, int until)
    {
        var quiet = With(p => p with { Fog = false, DamagePercent = 0, NoFightTicks = 100_000, HelplessTicks = 0, RealShells = false });
        var first = new int[16][];
        Parallel.For(0, first.Length, k =>
        {
            var rng = new GameRng((ulong)k + 1);
            int R(int a, int b) => rng.NextInt(a, b);
            var b = Fight(quiet, (ulong)k + 1, Open, At("Mandate", 0, 0, R(-20, 20)), At("Warrant", -700 + R(-200, 200), -1900 + R(-200, 100), R(-off, off)), At("Warrant", 700 + R(-200, 200), -1900 + R(-200, 100), R(-off, off)),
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

    // m7-space-battle T470: a ship has come to its place, a second one lies still behind it. With an enemy 10 km off it turns its strong side there by itself, once, and then lies still, also when
    // that enemy drifts by 30 degrees. Not when it was told which way to look, not when it keeps quiet, and not for one that is 13 km off
    [Theory]
    [InlineData("Mandate", 10_000, null, false, true)]
    [InlineData("Rake", 10_000, null, false, true)]
    [InlineData("Warrant", 10_000, null, false, true)]
    [InlineData("Mandate", 10_000, 180, false, false)]
    [InlineData("Mandate", 10_000, null, true, false)]
    [InlineData("Mandate", 13_000, null, false, false)]
    public void AShipAtRestLooksAtTheEnemy(string name, int off, int? told, bool quiet, bool turns)
    {
        var b = Fight(Quiet, 1, Open with { RadiusMm = 20 * Km }, At(name, 0, -1000, 180), At(name == "Rake" ? "Edict" : "Barricade", 0, off - 2000, 0));
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        if (quiet) b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Move(0, (0, -2 * Km)) with { Facing = told * Deg });
        var s = b.Ships[0];
        for (int t = 0; t < 1200 && !b.DrainEvents().OfType<PlanDone>().Any(e => e.Ship == 0); t++) b.Step();
        for (int t = 0; t < 50 + 3 * s.Class.QuarterTicks; t++) b.Step();
        int Side() => Math.Abs(SpaceMath.Delta(s.M.H, SpaceMath.Direction(b.Ships[1].M.Xmm - s.M.Xmm, b.Ships[1].M.Ymm - s.M.Ymm)));
        int off0 = s.Class.SideOn ? Math.Abs(Side() - SpaceMath.QuarterTurn) : Side();
        output.WriteLine($"{name}: {off0 / Deg} degrees off");
        Assert.Equal((turns, 0L, 0), (off0 < 3 * Deg, s.M.Speed, s.M.W));
        var (h, m) = (s.M.H, b.Ships[1].M);
        b.Ships[1].M = m with { X = off * M * 1000 / 2 };
        for (int t = 0; t < 400; t++) b.Step();
        Assert.Equal(h, s.M.H);
    }

    // m7-space-battle T471: a Wasp that waits for a shield, anywhere round its target: it lays out one whole way round to its place at the stern, is there within 70 s and never comes into the
    // reach of the target's guns. The twelve of them turn by 1,500 degrees on the way (1,800 when they felt their way from place to place)
    [Fact]
    public void WhoWaitsFliesOneWayRound()
    {
        var says = new string[12];
        long all = 0;
        Parallel.For(0, says.Length, k =>
        {
            int nose = k * 30 + 20;
            long x = SpaceMath.Scale(4600, SpaceMath.Sin(nose * Deg)), y = SpaceMath.Scale(4600, SpaceMath.Cos(nose * Deg));
            var b = Fight(Clear, (ulong)k + 1, Open with { RadiusMm = 12 * Km }, At("Mandate", 0, 0, 0), At("Wasp", x, y, nose + 90), At("Rake", x * 17 / 10, y * 17 / 10, 0));
            b.Submit(SpaceOrder.Move(0, (0, 0)) with { Facing = 0 }); // it does not turn: the place lies at its stern
            b.Submit(SpaceOrder.Attack(1, 0));
            var (s, m) = (b.Ships[1], b.Ships[0]);
            long turned = 0, least = long.MaxValue;
            int there = -1;
            for (int t = 0; t < 700 && there < 0; t++)
            {
                int h = s.M.H;
                foreach (var e in b.Ships) { e.Shield = e.Class.ShieldMilli; e.Hull = e.Class.HullMilli; }
                b.Step();
                turned += Math.Abs(SpaceMath.Delta(h, s.M.H));
                least = Math.Min(least, Away(s.M, m.M));
                var post = s.Attack.Post;
                if (s.Waiting && Away(s.M, m.M.Xmm + SpaceMath.Scale(post.FarMm, SpaceMath.Sin(post.Bearing)), m.M.Ymm + SpaceMath.Scale(post.FarMm, SpaceMath.Cos(post.Bearing))) < 1500 * M) there = t;
            }
            Interlocked.Add(ref all, turned / Deg);
            says[k] = $"{(there >= 0 && least > m.Class.LongReachMm ? "" : "BAD ")}{nose}: there after {there / 10} s, turns {turned / Deg}, nearest {least / 1e6:F1} km of {m.Class.LongReachMm / 1e6:F1}";
        });
        output.WriteLine(string.Join("\n", says));
        Assert.All(says, w => Assert.False(w.StartsWith("BAD"), w));
        Assert.True(all <= 1650, $"{all} degrees");
    }

    // m7-space-battle T473: an Edict among friends and enemies over a dead world, eight against eight, rocks between them, nobody is hurt, every ship is sent at one enemy after another. A ship that fights with
    // its bow and has fired in the last half a minute never sets out on a way to its target that keeps it turning for longer than a minute, or two when it has lain still: it does not show its back while the others fight
    [Fact]
    public void InAFightNoShipTurnsItsBack()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var says = new System.Collections.Concurrent.ConcurrentBag<string>();
        int plans = 0;
        Parallel.For(2, 6, k =>
        {
            var b = SB.Create(SpaceFight.Load(design, "what-the-hand-left").Scene(design, Quiet, (ulong)k), Quiet, (ulong)k, false, true);
            var shot = Enumerable.Repeat(-10_000, b.Ships.Count).ToArray(); var moved = new int[b.Ships.Count];
            while (b.Tick < 3000 && b.Result == null)
            {
                if (b.Tick % 300 == 1) foreach (var s in b.Ships) { var foes = b.Ships.Where(f => f.Side != s.Side).ToList(); b.Submit(SpaceOrder.Attack(s.Id, foes[(b.Tick / 300 + k) % foes.Count].Id)); }
                b.Step();
                foreach (var s in b.Ships) if (s.M.Speed * 20 >= s.Class.TopSpeed) moved[s.Id] = b.Tick;
                foreach (var e in b.DrainEvents())
                {
                    if (e is TurnFired f && f.Ship < shot.Length) shot[f.Ship] = b.Tick;
                    if (e is not PlanMade p || p.Plan.Frames.Length == 0 || b.Ships[p.Ship] is not { Class: { SideOn: false, Small: false } c, CurrentOrder.Kind: SpaceOrderKind.Attack } || p.Plan.Start - shot[p.Ship] > 250) continue;
                    Interlocked.Increment(ref plans);
                    if (Planner.TurnTicks(c, p.Plan.Frames[0].M, p.Plan.Frames) is var turns && turns > (p.Plan.Start - moved[p.Ship] < 80 ? 600 : 1200)) says.Add($"battle {k}, {b.Tick / 10} s: {c.Name} turns for {turns / 10} s on a way of {p.Plan.Frames.Length / 10} s");
                }
            }
        });
        output.WriteLine($"{plans} plans, {says.Count} with a long turn: {string.Join("; ", says.Take(8))}");
        Assert.True(plans > 200 && says.IsEmpty, string.Join("; ", says.Take(8)));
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
