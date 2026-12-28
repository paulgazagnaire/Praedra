using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The raid: small ships that wait for the shield, the head that leads them, what becomes of it, and what the card at the end can say. rule: m7-space-battle §19.6 to §19.8, §15.6</summary>
public class SpaceRaidTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));

    // m7-space-battle T157: five Wasps are sent at a Mandate whose shield is up. They wait out of reach of its guns,
    // never at rest for longer than 10 s, and say so; one that gets out of the way of another is up to 600 m inside that reach for a tenth of the time at most. The shield falls: two are behind it within
    // 75 s. The shield is back to half: nobody is in reach of its guns 40 s later
    [Fact]
    public void SmallShipsWaitForTheShield()
    {
        const int Starts = 24;
        int late = 0;
        Parallel.For(0, Starts, k =>
        {
            var b = SB.Create(Open with { Ships = [At("Mandate", 0, 0, k * 60 + k / 6 * 7), .. Enumerable.Range(0, 5).Select(i => At("Wasp", -3000 + 1500 * i, -6500, 0))] }, With(p => p with { Fog = false }), (ulong)k + 1, false, true);
            var m = b.Ships[0];
            var wasps = b.Ships.Skip(1).ToList();
            var all = new List<SpaceEvent>();
            var still = new int[6];
            int inside = 0;
            void Go(int ticks, long shield, Action? each = null)
            {
                for (int t = 0; t < ticks; t++) { m.Shield = shield; m.Hull = m.Class.HullMilli; foreach (var w in wasps) { w.Hull = w.Class.HullMilli; w.Shield = w.Class.ShieldMilli; } b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
            }
            int Behind() => wasps.Count(w => Away(w.M, m.M) < 2500 * M && Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)m.M.H + SpaceMath.HalfTurn), SpaceMath.Direction(w.M.Xmm - m.M.Xmm, w.M.Ymm - m.M.Ymm))) < 45 * Deg);
            foreach (var w in wasps) b.Submit(SpaceOrder.Attack(w.Id, 0));
            Go(900, m.Class.ShieldMilli, () =>
            {
                Assert.All(wasps, w => Assert.True(Away(w.M, m.M) > m.Class.LongReachMm - 600 * M, $"{k}, tick {b.Tick}: Wasp {w.Id} is {Away(w.M, m.M) / 1e6:F1} km off"));
                inside += wasps.Count(w => Away(w.M, m.M) <= m.Class.LongReachMm);
                foreach (var w in wasps) Assert.True((still[w.Id] = w.M.Speed * 50 < w.Class.TopSpeed ? still[w.Id] + 1 : 0) <= 100, $"{k}, tick {b.Tick}: Wasp {w.Id} lies still");
            });
            Assert.True(inside * 10 <= 5 * 900, $"{k}: {inside} ticks inside its reach");
            Assert.All(wasps, w => Assert.True(b.View(1).Ship(w.Id)!.Waits));
            Assert.Equal(5, all.OfType<ShipWaits>().Count(e => e.For == -2));
            int there = -1;
            Go(750, 0, () => { if (there < 0 && Behind() >= 2) there = b.Tick; });
            output.WriteLine($"{k}: two behind it after {(there - 900) / 10} s, {inside} ticks inside its reach");
            if (there < 0) Interlocked.Increment(ref late);
            Assert.All(wasps, w => Assert.False(b.View(1).Ship(w.Id)!.Waits));
            Go(400, m.Class.ShieldMilli * 60 / 100);
            Assert.All(wasps, w => Assert.True(Away(w.M, m.M) > m.Class.LongReachMm - 500 * M, $"{k}: Wasp {w.Id} is still {Away(w.M, m.M) / 1e6:F1} km off"));
        });
        Assert.True(late * 3 <= Starts, $"not two of them behind it after 75 s in {late} of {Starts}");
    }

    // m7-space-battle T158: the preview of an attack says that the ship will wait: a ship with nothing but CIWS at an armoured one whose shield is up, and nobody else.
    // Asked without a preview the battle says the same, and no for an order that it would refuse
    [Fact]
    public void ThePreviewSaysThatItWillWait()
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 6000, 180), At("Wasp", 6000, 0, 270), At("Writ", 0, -3000, 0));
        b.Step();
        bool Says(int ship, int at)
        {
            bool says = b.Preview(SpaceOrder.Attack(ship, at))!.Waits;
            Assert.Equal(says, b.WouldWait(ship, at));
            return says;
        }
        Assert.True(Says(2, 0)); Assert.True(Says(3, 1));
        Assert.False(Says(1, 0)); Assert.False(Says(0, 2)); Assert.False(Says(3, 2));
        Assert.False(b.WouldWait(2, 3)); Assert.False(b.WouldWait(2, 9)); // a friend, and no ship at all
        b.Ships[0].Shield = 0;
        Assert.False(Says(2, 0));
    }

    // m7-space-battle T159: who hit the engines: the event says it and the tally counts it, for a Wasp behind a Mandate and for the shells of a Rake at a Writ
    [Fact]
    public void WhoHitTheEngines()
    {
        var b = Fight(Full, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, -1900, 90));
        var hits = Nailed(b, 1200, () => { b.Ships[0].Shield = 0; b.Ships[1].Hull = b.Ships[1].Class.HullMilli; b.Ships[1].Shield = b.Ships[1].Class.ShieldMilli; }).OfType<SystemHit>().Where(e => e.Ship == 0).ToList();
        Assert.Equal(4, hits.Count);
        Assert.All(hits, e => Assert.True(e is { Ship: 0, What: SpaceSystem.Engines, By: 1 }, $"{e}"));
        Assert.Equal(4, b.Ships[1].Tally.EngineHits);

        int all = 0;
        for (ulong seed = 1; seed <= 10; seed++)
        {
            b = Fight(Clear, seed, Open, At("Writ", 0, 0, 0), At("Rake", 2000, 0, 180));
            hits = Nailed(b, 600, () => { b.Ships[0].Shield = 0; if (!b.Ships[0].Gone) b.Ships[0].Hull = b.Ships[0].Class.HullMilli; }).OfType<SystemHit>().Where(e => e.Ship == 0).ToList();
            Assert.All(hits, e => Assert.Equal(1, e.By));
            Assert.Equal(hits.Count(e => e.What == SpaceSystem.Engines), b.Ships[1].Tally.EngineHits);
            all += hits.Count;
        }
        Assert.True(all > 10, $"{all} hits on systems in ten fights");
    }

    // m7-space-battle T160: where a big enemy stood while the shield was down: beside the Mandate for 40 s, where half of its guns bear, behind it for 20 s. In front of it, with the shield up,
    // out of reach of its guns, and a Wasp anywhere: nothing
    [Theory]
    [InlineData("Rake", 2500, 0, 0, 400, 400, false)]
    [InlineData("Rake", -2500, 0, 0, 400, 400, false)]
    [InlineData("Rake", 0, -2500, 0, 200, 200, true)]
    [InlineData("Rake", 0, 2500, 0, 400, 0, false)]
    [InlineData("Rake", 2500, 0, 1, 400, 0, false)]
    [InlineData("Rake", 6000, 0, 0, 400, 0, false)]
    [InlineData("Wasp", 1900, 0, 0, 400, 0, false)]
    public void WhereTheEnemyStood(string enemy, int x, int y, int shield, int ticks, int counted, bool behind)
    {
        var b = Fight(Harmless, 1, Open, At("Mandate", 0, 0, 0), At(enemy, x, y, 180));
        void Set() { b.Ships[0].Shield = shield * b.Ships[0].Class.ShieldMilli; b.Ships[0].LastHit = b.Tick; } // hit all the time: the shield does not come back
        Set();
        Nailed(b, ticks, Set);
        var side = b.WeakSidesOf(0).SingleOrDefault();
        output.WriteLine($"{side}");
        if (counted == 0) { Assert.Null(side); return; }
        Assert.Equal((0, 1, behind, counted), (side!.Ship, side.Enemy, side.Behind, side.Ticks));
        Assert.True(side.Guns < side.Of && !side.Ahead, $"{side}");
    }

    // m7-space-battle T160: a ship that fights side on is weak at the bow, not beside
    [Theory]
    [InlineData(0, 2500, true)]
    [InlineData(2500, 0, false)]
    public void AheadOfAShipThatFightsSideOn(int x, int y, bool counted)
    {
        var b = Fight(Harmless, 1, Open, At("Homeward", 0, 0, 0), At("Mandate", x, y, 180));
        void Set() { b.Ships[0].Shield = 0; b.Ships[0].LastHit = b.Tick; }
        Set();
        Nailed(b, 100, Set);
        var side = b.WeakSidesOf(1).SingleOrDefault();
        output.WriteLine($"{side}");
        Assert.Equal(counted, side != null);
        if (counted) Assert.True(side!.Ahead && !side.Behind && side.Guns < side.Of, $"{side}");
    }

    // m7-space-battle T161: the head of the raid, 12 battles from varied starts, half of them against nobody. Its big ship runs out only while two small ones are behind the Mandate and the
    // shield is down. They leave when the engines are dead, when the big ship is badly hit or gone, or when one small ship is left and the big one is not in good shape any more; a small one alone only without a shield. Who leaves
    // does not come back (without a jump drive it flies to the edge), and nobody gets more than one order a second
    [Fact]
    public void TheRaidComesAndGoes()
    {
        int out_ = 0, worked = 0, gaveUp = 0, alone = 0;
        Parallel.For(1, 13, k =>
        {
            var scene = Scene(RaidEnemy.Scene).Start((ulong)k, Real);
            var b = SB.Create(scene, Real, (ulong)k, false, true);
            var led = new ISpaceCommander?[] { k % 2 == 0 ? null : new BigPlayer(), RaidEnemy.Leads(scene) };
            int rake = b.Ships.Single(s => s is { Side: 1, Class.Small: false }).Id, last = -10;
            var leaving = new HashSet<int>();
            while (b.Result == null)
            {
                b.Step(); b.DrainEvents();
                var v = b.View(1);
                foreach (var o in led[0]?.Think(b.View(0)) ?? []) b.Submit(o);
                var orders = led[1]!.Think(v);
                if (orders.Count > 0) { Assert.True(b.Tick >= last + 10); last = b.Tick; Assert.Equal(orders.Count, orders.Select(o => o.Ship).Distinct().Count()); }
                var m = b.Ships[0];
                var big = b.Ships[rake];
                bool helpless = v.Helpless == 1, dead = m.EnginesOut || m.Gone;
                bool bad = big.Gone || big.Hull * 100 < big.Class.HullMilli * RaidEnemy.GiveUpPercent(Real.Params, 2) || b.Ships.Count(s => s is { Side: 1, Class.Small: true, Gone: false } && !leaving.Contains(s.Id)) <= 1 && big.Hull * 100 < big.Class.HullMilli * Real.Params.RaidStayPercent;
                foreach (var o in orders)
                {
                    var s = b.Ships[o.Ship];
                    if (o.Kind == SpaceOrderKind.Retreat)
                    {
                        if (!helpless && !dead && !bad) { Assert.True(s.Class.Small && s.Shield == 0, $"{k}, tick {b.Tick}: {s.Class.Name} {s.Id} leaves for nothing"); Interlocked.Increment(ref alone); }
                        if (o.Ship == rake) { if (dead) Interlocked.Increment(ref worked); else Interlocked.Increment(ref gaveUp); }
                        leaving.Add(o.Ship);
                    }
                    else Assert.True(!leaving.Contains(o.Ship) || o.Kind == SpaceOrderKind.Move && v.Ship(o.Ship)!.CannotLeave != null, $"{k}, tick {b.Tick}: {s.Class.Name} {s.Id} comes back with {o}");
                    if (o.Kind == SpaceOrderKind.Move && o.Ship == rake && v.Ship(0) != null && !dead && !bad)
                    {
                        // it sets out while the shield is down; on its way it may be sent on after the target has moved, as long as the shield is not back to a third (§19.7 b)
                        bool sentOn = v.Ship(rake)!.Order?.Kind == SpaceOrderKind.Move;
                        Assert.True(sentOn ? m.Shield * 100 < m.Class.ShieldMilli * Real.Params.RaidBackPercent : m.Shield == 0, $"{k}, tick {b.Tick}: runs out with a shield of {m.Shield}");
                        Interlocked.Increment(ref out_);
                    }
                }
                foreach (var o in orders) b.Submit(o);
            }
        });
        output.WriteLine($"runs out {out_}, worked {worked}, given up {gaveUp}, alone {alone}");
        Assert.True(out_ > 0 && worked > 0 && gaveUp > 0 && alone > 0);
    }

    // m7-space-battle T521: the big raider leaves last. When the raid is given up while the engines of the Mandate still run, its small ships leave and it holds the Mandate until they are away,
    // unless it has lost more than 70 of 100 of its hull. Then it leaves too. 12 battles from varied starts
    [Fact]
    public void TheBigOneLeavesLast()
    {
        int held = 0, left = 0;
        Parallel.For(1, 13, k =>
        {
            var scene = Scene(RaidEnemy.Scene).Start((ulong)k, Real);
            var b = SB.Create(scene, Real, (ulong)k, false, true);
            ISpaceCommander hand = new BigPlayer(), raid = RaidEnemy.Leads(scene);
            var rake = b.Ships.Single(s => s is { Side: 1, Class.Small: false });
            int holds = 0;
            while (b.Result == null)
            {
                b.Step(); b.DrainEvents();
                foreach (var o in hand.Think(b.View(0))) b.Submit(o);
                foreach (var o in raid.Think(b.View(1))) b.Submit(o);
                if (rake.Gone || b.Ships[0].EnginesOut || b.Ships[0].Gone || rake.Class.HullMilli * Real.Params.RaidHoldPercent > rake.Hull * 100) continue;
                bool leave = b.Ships.Any(s => s is { Side: 1, Class.Small: true, Gone: false, EnginesOut: false, Order.Kind: SpaceOrderKind.Retreat }), stay = b.Ships.Any(s => s is { Side: 1, Class.Small: true, Gone: false, EnginesOut: false });
                if (rake.Order?.Kind == SpaceOrderKind.Retreat) Assert.False(stay && b.Tick % 10 == 0, $"{k}, tick {b.Tick}: it runs before its small ships");
                else if (leave && rake.Order?.Kind == SpaceOrderKind.Attack) holds++;
            }
            if (holds > 50) Interlocked.Increment(ref held);
            if (rake.Fate == ShipFate.Left) Interlocked.Increment(ref left);
        });
        output.WriteLine($"held the Mandate in {held} of 12, got away in {left}");
        Assert.True(held >= 6 && left > 0, $"{held} held, {left} left");
    }

    // m7-space-battle T524: a rock or a cloud hides the Mandate for a moment while the big raider holds it: it stays in the fight. Before, it was told to leave, ahead of its small ships, and three
    // to eleven seconds later to attack again. The first two starts, counted from 1, in which it is hidden while the big raider holds (`hidden` below is not 0), whatever comes out there. When ships
    // fly in another way they are found anew like that, and never picked for their result (the Admiral, 2026-12-26). Since shells strike the ship one sees and the raid starts where the first fight does (order 217): 15.6 s and 9.3 s
    [Theory]
    [InlineData(4)]
    [InlineData(22)]
    public void OutOfSightForAMomentItHoldsOn(ulong start)
    {
        var scene = Scene(RaidEnemy.Scene).Start(start, Real);
        var b = SB.Create(scene, Real, start, false, true);
        ISpaceCommander hand = new SimpleEnemy(0), raid = RaidEnemy.Leads(scene);
        var rake = b.Ships.Single(s => s is { Side: 1, Class.Small: false });
        int left = -1, hidden = 0;
        while (b.Result == null)
        {
            b.Step(); b.DrainEvents();
            foreach (var o in hand.Think(b.View(0))) b.Submit(o);
            var v = b.View(1);
            foreach (var o in raid.Think(v))
            {
                if (o.Ship == rake.Id && o.Kind == SpaceOrderKind.Retreat && left < 0) left = b.Tick;
                Assert.False(o.Ship == rake.Id && o.Kind == SpaceOrderKind.Attack && left >= 0, $"tick {b.Tick}: told to leave at {left}, and now {o}");
                b.Submit(o);
            }
            if (left < 0 && v.Ship(0) == null && b.Ships.Any(s => s is { Side: 1, Class.Small: true, Order.Kind: SpaceOrderKind.Retreat })) hidden++;
        }
        output.WriteLine($"{hidden / 10} s out of sight while it held, told to leave at {left / 10} s, {rake.Fate}");
        Assert.True(hidden > 0);
    }

    // m7-space-battle T605: the moment of T524, built and not looked for: the raid is given up, then its side has only a mark of the Mandate for ten seconds; below `RaidHoldPercent` of its hull it leaves, and then it gets no order to attack any more
    [Fact]
    public void OutOfSightForTenSecondsItHoldsOn()
    {
        var b = Fight(Harmless, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 3500, 180), At("Wasp", -1500, -5000, 0), At("Wasp", 1500, -5000, 0));
        var raid = new RaidEnemy();
        var rake = b.Ships[1];
        SpaceOrder[] Led(int ticks, bool hidden)
        {
            var given = new List<SpaceOrder>();
            for (int t = 0; t < ticks; t++)
            {
                b.Step(); b.DrainEvents();
                var v = b.View(1);
                if (hidden && v.Ship(0) is { } m) v = v with { Ships = v.Ships.Remove(m), Marks = v.Marks.Add(new MarkView(0, m.Class, m.Motion, v.Tick)) };
                foreach (var o in raid.Think(v)) { b.Submit(o); given.Add(o); }
            }
            return given.ToArray();
        }
        Assert.All(Led(50, false), o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        rake.Hull = rake.Class.HullMilli * 36 / 100; // below the 37 at which it gives up, above the 20 to which it holds (30 until the guns of order 192)
        Assert.Equal(new[] { 2, 3 }, Led(10, false).Where(o => o.Kind == SpaceOrderKind.Retreat).Select(o => o.Ship).Order());
        Assert.DoesNotContain(Led(100, true), o => o.Ship == 1 && o.Kind == SpaceOrderKind.Retreat);
        Assert.DoesNotContain(Led(50, false), o => o.Ship == 1);
        rake.Hull = rake.Class.HullMilli * (Harmless.Params.RaidHoldPercent - 1) / 100;
        Assert.Contains(Led(20, false), o => o is { Ship: 1, Kind: SpaceOrderKind.Retreat });
        Assert.DoesNotContain(Led(100, false), o => o is { Ship: 1, Kind: SpaceOrderKind.Attack });
    }

    // m7-space-battle T601: while more than half of the shield stands the small raiders wait; below that they set out for places within 45 degrees of straight astern; when it has fallen they attack
    [Fact]
    public void TheyAreOnTheirWayBeforeTheShieldFalls()
    {
        var b = SB.Create(Open with { Ships = [At("Mandate", 0, 0, 0), At("Rake", 0, 5500, 180), At("Wasp", -1500, -5000, 0), At("Wasp", 0, -5000, 0), At("Wasp", 1500, -5000, 0)] }, With(p => p with { Fog = false }), 1, false, true);
        var raid = new RaidEnemy();
        var m = b.Ships[0];
        SpaceOrder[] Led(long shield, int ticks)
        {
            var given = new List<SpaceOrder>();
            for (int t = 0; t < ticks; t++)
            {
                m.Shield = shield; m.Hull = m.Class.HullMilli; m.LastHit = b.Tick;
                b.Step(); b.DrainEvents();
                foreach (var o in raid.Think(b.View(1))) { b.Submit(o); if (o.Ship > 1) given.Add(o); }
            }
            return given.ToArray();
        }
        long full = m.Class.ShieldMilli;
        Assert.All(Led(full * 60 / 100, 100), o => Assert.Equal(SpaceOrderKind.Attack, o.Kind));
        Assert.All(b.Ships.Skip(2), w => Assert.True(b.View(1).Ship(w.Id)!.Waits));
        var go = Led(full * 40 / 100, 10);
        Assert.Equal(new[] { 2, 3, 4 }, go.Select(o => o.Ship).Order());
        Assert.All(go, o =>
        {
            Assert.Equal(SpaceOrderKind.Move, o.Kind);
            Assert.True(Math.Abs(SpaceMath.Delta(SpaceMath.Wrap((long)m.M.H + SpaceMath.HalfTurn), SpaceMath.Direction(o.Points[^1].X - m.M.Xmm, o.Points[^1].Y - m.M.Ymm))) < 45 * Deg, $"{o}");
        });
        Assert.Equal(new[] { 2, 3, 4 }, Led(0, 10).Where(o => o.Kind == SpaceOrderKind.Attack).Select(o => o.Ship).Order());
    }

    // m7-space-battle T602: with one small ship left the big raider goes on as long as it has 70 of 100 of its hull. Below that everybody leaves, the big one last
    [Theory]
    [InlineData(75, false)]
    [InlineData(65, true)]
    public void InGoodShapeItGoesOnWithoutThem(int hull, bool leaves)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 3500, 180), At("Wasp", 0, -5000, 0));
        var raid = new RaidEnemy();
        var given = new List<SpaceOrder>();
        for (int t = 0; t < 100; t++)
        {
            b.Ships[1].Hull = b.Ships[1].Class.HullMilli * hull / 100;
            b.Step(); b.DrainEvents();
            foreach (var o in raid.Think(b.View(1))) { b.Submit(o); given.Add(o); }
        }
        Assert.Equal(leaves, given.Any(o => o.Kind == SpaceOrderKind.Retreat));
        Assert.Contains(given, o => o is { Ship: 1, Kind: SpaceOrderKind.Attack });
    }

    // m7-space-battle T162: what becomes of the raid, 100 battles from varied starts for each way to play the Hand: a big ship alone is prey, with escorts it is not, and doing
    // nothing is worse than the simple plan. The same numbers come from `sim space raid`
    [Fact, Trait("Category", "Play")]
    public void ABigShipAloneIsPrey()
    {
        var rows = Enumerable.Range(0, Raids.Rows.Length).Select(row => Raids.Count(Design, Real, row, 1, 100)).ToArray();
        output.WriteLine(string.Join("\n", rows.Select(r => r.ToString())));
        var (nobody, big, hunt, one, none) = (rows[0], rows[1], rows[2], rows[3], rows[4]);
        Assert.True(nobody.Work > big.Work + 10 && big.Work is >= 15 and <= 30 && hunt.Work <= big.Work + 5 && one.Work is >= 25 and <= 40 && none.Work >= 60 && big.Caught is >= 30 and <= 70, string.Join("\n", rows.Select(r => r.ToString())));
    }
}
