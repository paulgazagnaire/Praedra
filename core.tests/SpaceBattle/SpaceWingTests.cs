using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Squadrons: one fighter each, their carrier, their orders and how they fly. rule: m7-space-battle §14</summary>
public class SpaceWingTests
{
    private static readonly SpaceData Quiet = With(p => p with { Fog = false, Guns = false });
    /// <summary>Nobody waits on the deck: the whole wing comes out, bombers too. The rule with the deck is in <see cref="SpaceDeckTests"/>. rule: m7-space-battle §14.17 (the switch at 100)</summary>
    private static readonly SpaceData AllOut = With(p => p with { Fog = false, Guns = false, BombersStartPercent = 100 });
    private static readonly string[] Six = { "Thresher", "Sickle", "Thresher", "Sickle", "Thresher", "Sickle" };

    private static SpaceScene Aboard(SpaceScene scene, int carrier, params string[] squadrons) =>
        scene with { Squadrons = scene.Squadrons.AddRange(squadrons.Select(q => new SquadronStart(q, carrier))) };

    private static SB Carrier(SpaceData? data = null, SpaceScene? on = null, params SpaceStart[] more) =>
        SB.Create(Aboard((on ?? Open) with { Ships = more.Prepend(At("Mandate", 0, 0, 30)).ToImmutableArray() }, 0, Six), data ?? Quiet, 1, true, true);

    private static List<SpaceEvent> Steps(SB b, int ticks, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++) { b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
        return all;
    }

    // m7-space-battle T4 (squadrons): the table of the ship specs
    [Theory]
    [InlineData("Gleaner", 616, 16, 3200, 800, 0)]
    [InlineData("Sickle", 616, 10, 4000, 800, 0)]
    [InlineData("Thresher", 504, 20, 3200, 800, 8)]
    [InlineData("Winnower", 616, 13, 4500, 800, 10)]
    [InlineData("Fang", 672, 10, 3500, 800, 0)]
    [InlineData("Swift", 616, 16, 3500, 800, 4)]
    [InlineData("Ox", 504, 20, 3200, 800, 8)]
    [InlineData("Breaker", 560, 27, 3500, 1333, 12)]
    public void TheEightAreAsInTheShipSpecs(string name, int mps, int quarter, int sight, int reach, int torpedoes)
    {
        var c = SpaceData.Default[name];
        Assert.Equal((mps * 100_000L, quarter, sight * 1000, 96_000L), (c.TopSpeed, c.QuarterTicks, c.SightMm, c.HullMilli));
        Assert.InRange(c.LongReachMm / M, reach - 1, reach + 1);
        Assert.Equal(torpedoes, c.Fighter!.Torpedoes);
        Assert.All(c.Batteries, b => Assert.Equal((6, 10), (b.Shells, b.ReloadTicks)));
    }

    // m7-space-battle T121: there from tick 0, aboard; out one by one, half a second apart, dogfighters first, from the bow along the heading, at half speed
    [Fact]
    public void AWingComesOutOneByOneThroughTheBow()
    {
        var b = Carrier(AllOut);
        var start = b.View(0);
        Assert.Equal(Enumerable.Range(1, 6), start.Fighters.Select(f => f.Id));
        Assert.All(start.Fighters, f => Assert.Equal((0, 1, (FighterState?)FighterState.Aboard, (Motion?)null), (f.Carrier, f.Group, f.State, f.Motion)));
        Assert.Single(start.Ships);
        Assert.Empty(b.View(1).Fighters);
        b.Submit(SpaceOrder.Launch(0));
        var first = new Dictionary<int, Motion>();
        var all = Steps(b, 40, () => { foreach (var f in b.Fighters) if (f.Out) first.TryAdd(f.Id, f.Motion); });
        Assert.Equal(new[] { (1, 2), (6, 4), (11, 6), (16, 1), (21, 3), (26, 5) }, all.OfType<WingChanged>().Where(e => e.State == FighterState.Launching).Select(e => (e.Tick, e.Unit)));
        var bow = Sight.OnHull(b.Ships[0].Class, b.Ships[0].Motion, 500);
        foreach (var (id, m) in first)
        {
            Assert.InRange(Away(m, bow.X, bow.Y), 0, 1);
            Assert.Equal((30 * Deg, b.Fighters[id - 1].Class.TopSpeed / 2 / 100_000), (m.H, m.Speed / 100_000 + (m.Speed % 100_000 > 50_000 ? 1 : 0)));
        }
        Assert.Equal(("out", null, "aboard", "none"), (b.WhyNot(SpaceOrder.Launch(0)), b.WhyNot(SpaceOrder.Recall(0)), Carrier(AllOut).WhyNot(SpaceOrder.Recall(0)), In(Open, At("Writ", 0, 0, 0)).WhyNot(SpaceOrder.Launch(0))));
    }

    // m7-space-battle T121: by itself in the tick in which its side first sees an enemy; not when the carrier is passive
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWingComesOutByItselfWhenAnEnemyIsSeen(bool passive)
    {
        var b = Carrier(With(p => p with { Guns = false, BombersStartPercent = 100 }), null, At("Rake", 0, 4500, 180));
        if (passive) b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Move(1, (0, 1500 * M)));
        var all = Steps(b, 300);
        int seen = all.OfType<SightChanged>().First(e => e.Side == 0 && e.Seen).Tick;
        var out1 = all.OfType<WingChanged>().Where(e => e.State == FighterState.Launching).ToList();
        if (passive) Assert.Empty(out1); else Assert.Equal((6, seen + 1), (out1.Count, out1[0].Tick));
    }

    // m7-space-battle T126: home through the bow, rearming, ready; hull back by a point a second
    [Fact]
    public void AWingComesHomeAndRearms()
    {
        var b = Carrier(AllOut);
        b.Submit(SpaceOrder.Launch(0));
        Steps(b, 200);
        Assert.All(b.Fighters, f => Assert.Equal(FighterState.Flying, f.Squadron!.State));
        foreach (var f in b.Fighters) { f.Squadron!.Torpedoes = 0; f.Hull = 50_000; }
        b.Submit(SpaceOrder.Recall(0));
        var home = Steps(b, 400);
        Assert.All(b.Fighters, f => Assert.False(f.Out));
        int last = home.OfType<WingChanged>().Where(e => e.State is FighterState.Rearming or FighterState.Aboard).Max(e => e.Tick);
        Assert.InRange(last, 200, 500);
        var ready = home.Concat(Steps(b, 320)).OfType<WingChanged>().ToList();
        foreach (var f in b.Fighters)
        {
            Assert.Equal(f.Class.Fighter!.Torpedoes, f.Squadron!.Torpedoes);
            if (!f.Class.Fighter.Bomber) continue;
            var rearms = ready.Single(e => e.Unit == f.Id && e.State == FighterState.Rearming);
            Assert.Equal(rearms.Tick + 300, rearms.ReadyAt);
            Assert.Equal(rearms.ReadyAt, ready.Single(e => e.Unit == f.Id && e.State == FighterState.Aboard).Tick);
        }
        Assert.All(b.Fighters, f => Assert.InRange(f.Hull, 50_000 + 30_000, 50_000 + 60_000));
    }

    // m7-space-battle T299: its target is destroyed while a bomber flies home, lands or takes torpedoes aboard: it comes out again for the next one within 4 km, else it defends its carrier, and never flies to a ship that is gone.
    // The switch at 100, so that it is seen to come out; on its deck: T539
    [Theory]
    [InlineData(FighterState.Flying, true)]
    [InlineData(FighterState.Docking, true)]
    [InlineData(FighterState.Rearming, true)]
    [InlineData(FighterState.Flying, false)]
    [InlineData(FighterState.Docking, false)]
    [InlineData(FighterState.Rearming, false)]
    public void ABomberForgetsATargetThatIsGone(FighterState where, bool another)
    {
        const int Gone = 1, Next = 2, Mine = 3;
        var b = SB.Create(Aboard(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Homeward", 0, 3000, 0), At("Homeward", another ? 1500 : 0, another ? 3000 : -6000, 0)) }, 0, "Thresher"), With(p => p with { Fog = false, BombersStartPercent = 100 }), 1, true, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive)); // nobody fires but the squadron
        b.Submit(SpaceOrder.Attack(Mine, Gone));
        var f = b.Fighters.Single();
        var w = f.Squadron!;
        Steps(b, 100);
        w.Torpedoes = 0;
        for (int k = 0; k < 600 && !(w.State == where && (where == FighterState.Rearming || f.Order?.Kind == SpaceOrderKind.Recall)); k++) Steps(b, 1);
        Assert.Equal((where, Gone), (w.State, b.View(0).Fighters.Single().Order!.Target)); // it means to come again
        b.Ships[Gone].Hull = 0;
        var after = Steps(b, 2);
        Assert.True(b.Ships[Gone].Gone);
        Assert.Equal((Gone, "gone"), after.OfType<OrderEnded>().Where(e => e.Order.Ship == Mine).Select(e => (e.Order.Target, e.Why)).Single());
        bool strikes = false, guards = false;
        Steps(b, 900, () =>
        {
            var o = b.View(0).Fighters.Single().Order;
            Assert.False(o is { Kind: SpaceOrderKind.Attack, Target: Gone });
            if (w.State == FighterState.Flying && w.Torpedoes == f.Class.Fighter!.Torpedoes) { strikes |= o is { Kind: SpaceOrderKind.Attack, Target: Next }; guards |= o == null; }
        });
        Assert.Equal((another, !another), (strikes, guards));
    }

    // m7-space-battle T299, second half: whom a squadron goes for by itself when its target falls. Bombers stay in the fight of their carrier: the big ship it was told to attack, or fires at, else the nearest big one, never
    // a small one while a big one is in sight, though it is further off than 4 km. Dogfighters take the nearest, whatever it is
    [Theory]
    [InlineData("Thresher", "Homeward 0 3400, Grudge 1200 2600", "told", "Homeward")]
    [InlineData("Thresher", "Homeward 0 3400, Grudge 1200 2600", "fires", "Homeward")]
    [InlineData("Thresher", "Homeward 0 3400, Grudge 1200 2600", "", "Grudge")]
    [InlineData("Thresher", "Dodger 1600 900, Grudge 1200 2600", "", "Grudge")]
    [InlineData("Thresher", "Dodger 1600 900, Grudge 1200 2600", "told", "Grudge")]
    [InlineData("Thresher", "Dodger 1600 900, Grudge 0 -5200", "", "")]
    [InlineData("Thresher", "Dodger 1600 900", "", "Dodger")]
    [InlineData("Sickle", "Dodger 1600 900, Grudge 1200 2600", "", "Dodger")]
    public void WhoIsNextWhenItsTargetFalls(string squadron, string others, string carrier, string next)
    {
        const int Gone = 1, First = 2;
        var ships = new List<SpaceStart> { At("Mandate", 0, 0, 0), At("Rake", -1800, 1800, 0) };
        ships.AddRange(others.Split(", ").Select(o => o.Split(' ')).Select(o => At(o[0], int.Parse(o[1]), int.Parse(o[2]), 0)));
        var b = SB.Create(Aboard(Open with { Ships = [.. ships] }, 0, squadron), Clear, 1, true, true);
        var f = b.Fighters.Single();
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive)); // nobody fires but the squadron
        b.Submit(SpaceOrder.Attack(f.Id, Gone)); b.Submit(SpaceOrder.Attack(f.Id, Gone)); // twice: at once
        for (int k = 0; k < 600 && !(f.Out && f.Motion.Speed > 0); k++) Steps(b, 1);
        if (carrier == "told") b.Submit(SpaceOrder.Attack(0, First));
        if (carrier == "fires") foreach (var (g, i) in b.Ships[0].Guns.Select((g, i) => (g, i))) (g.Target, g.LastFired) = (i % 3 == 0 ? First + 1 : First, b.Tick); // two of three batteries
        b.Ships[Gone].Hull = 0;
        var after = Steps(b, 2);
        Assert.Contains(after.OfType<OrderEnded>(), e => e.Order.Ship == f.Id && e.Order.Target == Gone);
        var on = after.OfType<OrderTaken>().Where(e => e.Order.Ship == f.Id && e.OwnWill && e.Order.Kind == SpaceOrderKind.Attack).Select(e => b.Ships[e.Order.Target].Class.Name).ToList();
        Assert.Equal(next == "" ? [] : [next], on);
    }

    // m7-space-battle T124: an order to some splits the wing, the same order joins it again; one aboard comes out for its order
    [Fact]
    public void AnOrderToSomeSplitsTheWing()
    {
        var b = Carrier();
        b.Submit(new[] { 2, 4 }, SpaceOrder.Move(-1, (3000 * M, 0)));
        Steps(b, 100);
        var v = b.View(0);
        Assert.Equal(new[] { 1, 2, 1, 2, 1, 1 }, v.Fighters.Select(f => f.Group));
        Assert.Equal(new[] { false, true, false, true, false, false }, v.Fighters.Select(f => f.Motion != null));
        b.Submit(new[] { 1, 3, 5, 6 }, SpaceOrder.Move(-1, (3000 * M, 0)));
        Steps(b, 1);
        Assert.All(b.View(0).Fighters, f => Assert.Equal(1, f.Group));
        b.Submit(SpaceOrder.Recall(0));
        Steps(b, 1);
        Assert.All(b.View(0).Fighters.Where(f => f.Motion != null), f => Assert.Equal(2, f.Group));
    }

    // m7-space-battle T127
    [Fact]
    public void ThoseAboardAreLostWithTheirCarrier()
    {
        var b = Carrier(Clear, null, At("Writ", 0, -3000, 0), At("Rake", 6000, 0, 270));
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive)); // they do not come out by themselves
        b.Submit(new[] { 5, 8 }, SpaceOrder.Launch(-1));
        Steps(b, 60);
        Assert.Equal(new[] { 5, 8 }, b.Fighters.Where(f => f.Out).Select(f => f.Id));
        b.Ships[0].Hull = 1; b.Ships[0].Shield = 0; b.Ships[0].HullLost = 1000;
        Steps(b, 400);
        Assert.True(b.Ships[0].Gone);
        Assert.Equal(new[] { 5, 8 }, b.Fighters.Where(f => !f.Gone).Select(f => f.Id));
        Assert.All(b.Fighters.Where(f => !f.Gone), f => Assert.InRange(Away(f.Motion, b.Ships[1].Motion), 700 * M, 1300 * M)); // round the Writ
        Assert.Equal("nocarrier", b.WhyNot(SpaceOrder.Recall(5)));
    }

    // m7-space-battle T122: among the rocks and five ships, orders at random: nobody touches a rock or a ship, nobody leaves the field, nobody is slower than half
    // its speed, and the ships fly as they do without them
    [Fact]
    public void ASquadronTouchesNothing() => TouchesNothing(0, 24);
    [Fact]
    [Trait("Category", "Play")]
    public void ASquadronTouchesNothingInFiveHundredRuns() => TouchesNothing(100, 500);

    // m7-space-battle T740: the four of those runs in which a squadron was caught between a rock and a friend that lay close beside it and turned, with ships at 65 of 100 (order 216): it came to 21 m of the hull line. Now it looks for a way
    // out with a bend in it
    [Theory]
    [InlineData(266)]
    [InlineData(396)]
    [InlineData(478)]
    [InlineData(556)]
    public void CaughtBesideARockItFindsAWayOut(int run) => TouchesNothing(run, 1);

    private static void TouchesNothing(int from, int runs)
    {
        var near = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(from, from + runs, seed =>
        {
            var ships = SpaceRuns.First.Ships.Add(At("Wasp", -3000, 6000, 180));
            var scene = SpaceRuns.First with { Ships = ships };
            var crowded = Aboard(scene, 0, Six) with { };
            crowded = crowded with { Squadrons = crowded.Squadrons.AddRange(new[] { "Ox", "Ox", "Breaker", "Fang", "Swift", "Fang" }.Select((q, i) => new SquadronStart(q, -1, (i - 3) * 300 * M, 5500 * M, 180 * Deg))) };
            var b = SB.Create(crowded, Quiet, (ulong)seed); var alone = SB.Create(scene, Quiet, (ulong)seed);
            var rng = new GameRng((ulong)seed + 77);
            int n = b.Ships.Count;
            for (int t = 1; t <= 1500; t++)
            {
                if (t % 50 == 1)
                {
                    int s = rng.NextInt(0, n - 1); var o = SpaceOrder.Move(s, RandomPlace(rng));
                    b.Submit(o); alone.Submit(o);
                    int f = n + rng.NextInt(0, b.Fighters.Count - 1), friend = Enumerable.Range(0, n).Where(i => b.Ships[i].Side == b.Fighters[f - n].Side).ElementAt(rng.NextInt(0, 1));
                    int enemy = Enumerable.Range(0, n).Where(i => b.Ships[i].Side != b.Fighters[f - n].Side).ElementAt(rng.NextInt(0, 1));
                    b.Submit(rng.NextInt(0, 8) switch { >= 6 => SpaceOrder.Attack(f, enemy), 0 => SpaceOrder.Recall(f), 1 or 2 => SpaceOrder.Escort(f, friend), 3 => SpaceOrder.Stop(f), _ => SpaceOrder.Move(f, RandomPlace(rng, 7500), RandomPlace(rng, 7500)) });
                    if (t == 1) b.Submit(SpaceOrder.Launch(0));
                }
                b.Step(); alone.Step();
                for (int i = 0; i < n; i++) if (!b.Ships[i].Motion.Equals(alone.Ships[i].Motion)) { near.Add($"run {seed}: ship {i} flies another way at {t}"); return; }
                foreach (var f in b.Fighters)
                {
                    if (!f.Out) continue;
                    var m = f.Motion;
                    string who = $"run {seed}: {f.Class.Name} {f.Id} at {t} ({f.Squadron!.State}, {f.Order?.Kind})";
                    if (m.Speed < f.Class.TopSpeed / 2 - 2 || m.Speed > f.Class.TopSpeed) near.Add($"{who}: speed {m.Speed / 100_000}");
                    if (SpaceMath.Length(m.Xmm, m.Ymm) > scene.RadiusMm - 60 * M) near.Add($"{who}: edge");
                    foreach (var c in scene.RockCircles) if (Away(m, c.X, c.Y) < c.R + 60 * M) near.Add($"{who}: {(Away(m, c.X, c.Y) - c.R) / M} m from a rock");
                    foreach (var s in b.Ships)
                    {
                        var p = Sight.OnHull(s.Class, s.Motion, 500); var q = Sight.OnHull(s.Class, s.Motion, -500);
                        long d = Routes.Near(p.X, p.Y, q.X, q.Y, m.Xmm, m.Ymm);
                        if (d < 60 * M && !(f.Squadron!.State is FighterState.Launching or FighterState.Docking)) near.Add($"{who}: {d / M} m from the {s.Class.Name}");
                    }
                }
            }
        });
        Assert.True(near.IsEmpty, $"{near.Count}: " + string.Join("\n", near.Take(20)));
    }
}
