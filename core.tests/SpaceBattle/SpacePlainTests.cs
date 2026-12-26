using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Plain ways (sheet §7.10), coming about (§10.6), what every order shows at once (§17.3) and what the screen asks for.</summary>
public class SpacePlainTests
{
    private const int Hand = 0, PointsAtTheStart = 200, PointsInTheFight = 200, Fights = 8;
    private static readonly SpaceData Real = With(p => p);

    private static readonly Lazy<SpacePlain.Way[]> _ways = new(() =>
    {
        var all = new SpacePlain.Way[PointsAtTheStart + PointsInTheFight];
        Parallel.For(0, 2 * Fights, k =>
        {
            var b = SB.Create(Scene("first"), Real, (ulong)k + 1);
            if (k >= Fights) // some seconds after the first shots, every battle at another moment
            {
                var lead = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
                for (int t = 0; t < 700 + (k - Fights) * 130 && b.Result == null; t++) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in lead[side].Think(b.View(side))) b.Submit(o); }
            }
            var own = b.Ships.Where(s => s.Side == Hand && !s.Gone && !s.EnginesOut).ToList();
            int from = k < Fights ? 0 : PointsAtTheStart, until = k < Fights ? PointsAtTheStart : all.Length;
            for (int i = from + k % Fights; i < until; i += Fights) all[i] = own.Count == 0 ? default : SpacePlain.Judge(b, own[i / Fights % own.Count].Id, RandomPlace(new GameRng((ulong)i + 500)));
        });
        return all;
    });

    // m7-space-battle T87: a click anywhere gives the plain way: straight when the line is free, else the shortest way round (one in a hundred may be a long one), the nose along the last stretch, and
    // stern first only for a short step back
    [Fact]
    public void AWayIsPlain()
    {
        var ways = _ways.Value.Where(w => w.Name != null).ToList();
        string marks = SpacePlain.Marks(ways);
        Assert.True(ways.All(w => !w.None), marks);
        var far = ways.Where(w => w.LineM >= 300).ToList();
        var line = far.Where(w => w.Straight && !w.Ships).ToList();
        var round = far.Where(w => !w.Straight && !w.Ships).ToList();
        Assert.True(line.Count > 50 && line.All(w => w.Percent <= 110), marks + "\n  " + line.MaxBy(w => w.Percent).Note);
        Assert.True(round.Count > 50 && round.Count(w => w.Percent > 125) * 20 <= round.Count && round.Count(w => w.Percent > 160) * 100 <= round.Count, marks);
        Assert.True(far.Count(w => w.NoseOff > 45) * 50 <= far.Count, marks);
        Assert.True(ways.Count(w => w.Astern && (w.LineM > 3000 || w.OffStern > 45)) * 100 <= ways.Count, marks);
    }

    // m7-space-battle T522: a Mandate at full speed gets orders to places beside and behind a small rock, to its left. The near way round is the shorter one, but too tight: it stopped, turned and crept
    // round for up to 154 s. The far side is flown in one go
    [Theory]
    [InlineData(580, -3530, -960, -1680)]
    [InlineData(580, -3490, -990, -1680)]
    [InlineData(350, -3750, -950, -1610)]
    [InlineData(590, -3520, -1120, -1430)]
    [InlineData(490, -3810, -970, -2040)]
    public void UnderWayItTakesTheFarSideOfARock(int fromX, int fromY, int toX, int toY)
    {
        var b = Fight(With(p => p with { Fog = false }), 1, Scene("first"), At("Mandate", fromX, fromY, 0) with { FullSpeed = true });
        var order = SpaceOrder.Move(0, (toX * M, toY * M));
        SpacePreview? p = null;
        for (int k = 0; k < 40 && (p == null || p.Searching); k++) p = b.Preview(order, p);
        var way = p!.Plan!;
        Assert.InRange(way.Frames.Length, 1, 900);
        Assert.True(way.Frames.Take(way.Frames.Length - 20).Count(f => f.M.Speed * 20 < b.Ships[0].Class.TopSpeed) < 50, "it stands on its way");
    }

    // m7-space-battle T88: the first way is there with the second look (0.2 s) for 95 of 100 points, with the fifth for all
    [Fact]
    public void TheFirstWayIsThereAtOnce()
    {
        var ways = _ways.Value.Where(w => w.Name != null).ToList();
        Assert.True(ways.Count(w => w.FirstLook > 2) * 20 <= ways.Count && ways.All(w => w.FirstLook <= 5), SpacePlain.Marks(ways));
    }

    // m7-space-battle T89: the pointer goes slowly over the field: the way does not jump from one side of a rock to the other and back
    [Fact]
    public void TheWayIsCalmUnderThePointer()
    {
        var all = new SpacePlain.Sweep[24];
        Parallel.For(0, 8, w =>
        {
            var b = SB.Create(Scene("first"), Real, 1);
            for (int i = w; i < all.Length; i += 8)
            {
                var rng = new GameRng((ulong)i + 70);
                (long X, long Y) p, q;
                do
                {
                    p = RandomPlace(rng);
                    int h = rng.NextInt(0, 359) * Deg;
                    q = (p.X + SpaceMath.Scale(4 * Km, SpaceMath.Sin(h)), p.Y + SpaceMath.Scale(4 * Km, SpaceMath.Cos(h)));
                }
                while (SpaceMath.Length(q.X, q.Y) > 7 * Km);
                all[i] = SpacePlain.Sweeping(b, i % 2, p, q);
            }
        });
        Assert.True(all.Sum(s => s.Nothing) == 0 && all.Sum(s => s.Twice) == 0, string.Join("\n", all.SelectMany(s => s.Notes)));
    }

    // m7-space-battle T90: a Writ that lies on the way of its Mandate is not in the way: the Mandate flies straight on, as fast as alone, and the Writ has gone aside
    [Theory]
    [InlineData(2000)]
    [InlineData(3000)]
    [InlineData(4000)]
    public void ASmallFriendIsNotInTheWay(int ahead)
    {
        int alone = Flown(false), with = Flown(true);
        Assert.True(with * 100 <= alone * 105, $"{with} ticks, alone {alone}");

        int Flown(bool writ)
        {
            var b = writ ? In(Open, new SpaceStart("Mandate", 0, -4 * Km, 0), new SpaceStart("Writ", 0, -4 * Km + ahead * M, 0)) : In(Open, new SpaceStart("Mandate", 0, -4 * Km, 0));
            b.Submit(SpaceOrder.Move(0, (0, 0)));
            b.Step();
            if (writ) { b.Step(); Assert.Equal((0, null), (b.View(0).Ship(1)!.MakesWayFor, b.View(1).Ship(1)?.MakesWayFor)); }
            var m = b.Ships[0];
            while (m.CurrentPlan != null || m.Motion.Speed > 0)
            {
                b.Step();
                Assert.True(b.Tick < 3000 && Math.Abs(m.Motion.Xmm) < 50 * M, "it leaves the straight line");
            }
            Assert.InRange(Away(m.Motion, 0, 0), 0, 25 * M);
            return b.Tick;
        }
    }

    // m7-space-battle T91: a big ship whose target is behind it comes about gliding: from rest it is under way at once, and it never lies still
    [Theory]
    [InlineData("Mandate", 90, false)]
    [InlineData("Mandate", 135, false)]
    [InlineData("Mandate", 180, false)]
    [InlineData("Mandate", 90, true)]
    [InlineData("Mandate", 180, true)]
    public void ABigShipComesAboutGliding(string name, int off, bool moving)
    {
        var b = Fight(With(p => p with { Guns = false, Fog = false }), 1, Open, At(name, 0, 0, 0), At("Rake", SpaceMath.Scale(5000, SpaceMath.Sin(off * Deg)), SpaceMath.Scale(5000, SpaceMath.Cos(off * Deg)), 0));
        var s = b.Ships[0];
        if (moving) { b.Submit(SpaceOrder.Move(0, (0, 6 * Km))); for (int t = 0; t < 200; t++) b.Step(); }
        b.Submit(SpaceOrder.Attack(0, 1));
        int still = 0, longest = 0, came = -1;
        for (int t = 0; t < 1000; t++)
        {
            b.Step();
            if (t < 50) continue; // it gathers way
            still = s.Motion.Speed * 20 < s.Class.TopSpeed ? still + 1 : 0;
            longest = Math.Max(longest, still);
            if (came < 0 && Off(s.Motion.H, SpaceMath.Direction(b.Ships[1].Motion.Xmm - s.Motion.Xmm, b.Ships[1].Motion.Ymm - s.Motion.Ymm)) <= 10 * Deg) came = t;
        }
        Assert.True(longest <= 100, $"stood still for {longest / 10} s");
        Assert.InRange(came, 0, off * s.Class.QuarterTicks / 90 + 60); // the nose is on the target, in little more time than turning takes
    }

    // m7-space-battle T92: a click on an enemy shows something at once: a way, for one in ten at first how the ship turns where it is, for one in a hundred only that
    [Fact]
    public void AnAttackAlwaysShowsSomething()
    {
        var shown = new (int All, int Turns, int Nothing, string Bad)[4];
        Parallel.For(0, shown.Length, k =>
        {
            var b = SB.Create(Scene("first"), Real, (ulong)k + 1);
            var lead = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            while (b.Result == null && b.Tick < 2400)
            {
                b.Step();
                for (int side = 0; side < 2; side++) foreach (var o in lead[side].Think(b.View(side))) b.Submit(o);
                if (b.Tick % 50 != 0) continue;
                foreach (var s in b.Ships.Where(s => !s.Gone && !s.EnginesOut))
                    foreach (var e in b.Ships.Where(e => e.Side != s.Side && !e.Gone && (e.SeenBy >> s.Side & 1) != 0))
                    {
                        SpacePreview? p = null;
                        for (int n = 0; n < 3 && p?.Plan == null; n++) p = b.Preview(SpaceOrder.Attack(s.Id, e.Id), p);
                        if (p == null) continue; // it cannot take the order
                        shown[k].All++;
                        if (p.Plan != null) continue;
                        shown[k].Turns++;
                        var (heading, ticks) = p.Turn;
                        int to = SpaceMath.Direction(e.Motion.Xmm - s.Motion.Xmm, e.Motion.Ymm - s.Motion.Ymm);
                        if (ticks < 0 || ticks > 1200 || !s.Class.SideOn && Off(heading, to) > Deg) shown[k].Bad += $"battle {k} tick {b.Tick} {s.Class.Name}: {heading} in {ticks}\n";
                        for (int n = 0; n < 30 && p is { Plan: null, Searching: true }; n++) p = b.Preview(SpaceOrder.Attack(s.Id, e.Id), p);
                        if (p!.Plan == null) shown[k].Nothing++;
                    }
            }
        });
        Assert.True(shown.Sum(x => x.All) > 400 && shown.Sum(x => x.Turns) * 10 <= shown.Sum(x => x.All) && shown.Sum(x => x.Nothing) * 100 <= shown.Sum(x => x.All) && shown.All(x => x.Bad == null),
            $"{shown.Sum(x => x.Turns)} of {shown.Sum(x => x.All)} without a way at the third look, {shown.Sum(x => x.Nothing)} in the end; {string.Concat(shown.Select(x => x.Bad))}");
    }

    // m7-space-battle T93: a rock between two ships in reach covers both, and the lines of fire tell where they end on it
    [Fact]
    public void ACoveredLineEndsAtTheRock()
    {
        var rock = new Circle(0, 0, 400 * M);
        var b = Fight(Harmless, 1, Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "medium", ImmutableArray.Create(rock))) }, At("Mandate", 0, -1500, 0), At("Rake", 0, 1500, 90));
        b.Step();
        var line = Assert.Single(b.FireLines(Hand, 0, -1500 * M, 0));
        Assert.Equal((FireAnswer.Covered, FireAnswer.Covered), (line.Out, line.Back));
        Assert.InRange(Away(line.OutStop!.Value.X, line.OutStop.Value.Y), rock.R - 5 * M, rock.R + 5 * M);
        Assert.InRange(Away(line.BackStop!.Value.X, line.BackStop.Value.Y), rock.R - 5 * M, rock.R + 5 * M);
        Assert.True(line.OutStop.Value.Y < 0 && line.BackStop.Value.Y > 0); // each on the side it comes from
        // out of the shadow of the rock nothing stops it, and far away it is out of reach, not covered
        var free = Assert.Single(b.FireLines(Hand, 1500 * M, 0, SpaceMath.Direction(-1500 * M, 1500 * M)));
        Assert.Equal((FireAnswer.Hurts, null), (free.Out, free.OutStop));
        var far = Assert.Single(b.FireLines(Hand, 0, -7000 * M, 0));
        Assert.Equal((FireAnswer.OutOfReach, null), (far.Out, far.OutStop));

        static long Away(long x, long y) => SpaceMath.Length(x, y);
    }

    // m7-space-battle T94: while its shield is down a side's own ship tells when it comes back, and it does; of an enemy nobody is told
    [Fact]
    public void AShieldTellsWhenItComesBack()
    {
        int told = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = SB.Create(Scene("first"), Real, seed);
            var lead = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            var back = b.Ships.Select(_ => -1).ToArray();
            while (b.Result == null && b.Tick < 4000)
            {
                b.Step();
                for (int side = 0; side < 2; side++)
                {
                    var v = b.View(side);
                    foreach (var s in v.Ships)
                    {
                        if (s.Side != side) { Assert.Equal((-1, null), (s.ShieldBackAt, s.MakesWayFor)); continue; }
                        if (back[s.Id] >= 0 && b.Tick == back[s.Id] && b.Ships[s.Id].LastHit < b.Tick) { Assert.True(s.Shield > 0, $"{s.Class.Name} at {b.Tick}"); told++; }
                        back[s.Id] = s.ShieldBackAt;
                        if (s.Shield > 0) Assert.Equal(-1, s.ShieldBackAt); else if (s.ShieldBackAt >= 0) Assert.True(s.ShieldBackAt > b.Tick);
                    }
                    foreach (var x in lead[side].Think(v)) b.Submit(x);
                }
            }
        }
        Assert.True(told > 3, $"{told}");
    }

    // m7-space-battle T163: whoever attacks a place knows nothing of where its defender is and has to find it; the defender sees where the attackers came out. In a chase both know it
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AttackersHaveToFindTheDefender(int attacker)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), "shallows"), SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Wasp"), attacker, 1, Real);
        var b = SB.Create(scene, Real, 1);
        Assert.Empty(b.View(attacker).Marks);
        Assert.Empty(b.View(attacker).Ships.Where(s => s.Side != attacker));
        Assert.Equal(b.Ships.Where(s => s.Side == attacker).Select(s => (s.Id, s.Motion, 0)), b.View(1 - attacker).Marks.Select(m => (m.Id, m.Motion, m.Tick)));
        // it finds it all the same
        var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Result == null && b.Tick < 3000 && b.View(attacker).Ships.All(s => s.Side == attacker)) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        Assert.Contains(b.View(attacker).Ships, s => s.Side != attacker);
        var chase = SB.Create(scene with { HotSide = 1 - attacker }, Real, 1);
        for (int side = 0; side < 2; side++) Assert.Equal(new[] { 0, 1, 2, 3 }.Where(i => chase.Ships[i].Side != side), chase.View(side).Marks.Select(m => m.Id).Concat(chase.View(side).Ships.Where(s => s.Side != side).Select(s => s.Id)).Order()); // whom no stone hides is seen at once
    }

    // m7-space-battle T95: both sides know from the first tick where the others came out of the Deep, until somebody looks there and finds nobody
    [Fact]
    public void BothSidesKnowWhereTheOthersCameOut()
    {
        var b = SB.Create(Scene("two-rakes"), Real, 1);
        for (int side = 0; side < 2; side++)
        {
            Assert.Empty(b.View(side).Ships.Where(s => s.Side != side));
            Assert.Equal(b.Ships.Where(s => s.Side != side).Select(s => (s.Id, s.Motion, 0)), b.View(side).Marks.Select(m => (m.Id, m.Motion, m.Tick)));
        }
        // the computer flies there first, with every big ship
        var lead = new SimpleEnemy(1);
        b.Step();
        while (b.Tick < 10) b.Step();
        var orders = lead.Think(b.View(1));
        var mandate = b.Scene.Ships[0];
        Assert.Equal(new[] { 2, 3 }, orders.Where(o => o.Kind == SpaceOrderKind.Move && o.Points[0] == (mandate.X, mandate.Y)).Select(o => o.Ship));
        // the Hand has left; a Rake that looks there takes the mark away
        b.Ships[0].M = new Motion { X = 7000 * M * 1000, Y = 0 };
        b.Ships[1].M = new Motion { X = 7000 * M * 1000, Y = 2000 * M * 1000 };
        b.Ships[2].M = new Motion { X = mandate.X * 1000, Y = (mandate.Y + 1500 * M) * 1000 };
        b.Step();
        Assert.DoesNotContain(b.View(1).Marks, m => m.Id == 0);
    }

    // m7-space-battle T96: a search goes on over several ticks, and the ship may come to rest in between. Found by the player who uses the rocks: it ended the battle with an error
    [Fact]
    public void AShipMayComeToRestWhileItLooksForTheLastWay()
    {
        var c = Sheet["Mandate"];
        var planner = new Planner(First, Sheet.Params);
        var q = new PlanRequest(c, 0, new Motion { Y = -4 * Km * 1000, VY = 2 * c.Push }, Burners.Dark, 1, new[] { (0L, -6 * Km) }) { OnlyLastWay = true };
        var s = planner.Yield(q, PlanReason.Blocked, false, (0L, -6 * Km));
        bool over = planner.Run(s, 1);
        for (int tick = 2; !over; tick++)
        {
            planner.Renew(s, q with { From = new Motion { Y = -4 * Km * 1000 }, Tick = tick });
            over = planner.Run(s, 1);
        }
        Assert.NotNull(s.Best);
    }

    // m7-space-battle T96: two points of one order in the same place, or almost, as after a double click. The ship was to rest at the first of them at tick 30, and the way on passes both at
    // tick 15: no plan passes a point later than the one after it
    [Fact]
    public void TwoPointsInOnePlaceArePassedInOrder()
    {
        static Plan To(int start, int ticks, int point, params int[] passes) => new()
        {
            Frames = new Frame[ticks], Burners = new Burners[ticks], Start = start, LastBurn = -1, Astern = false, Kind = PlanKind.Normal, GoalX = 0, GoalY = 0, FirstPoint = point, Passes = passes,
            Pieces = ImmutableArray.Create(new Piece(default!, default, 0, PlanKind.Normal, null, false) { To = point + passes.Length - 1 }),
        };
        var both = To(0, 30, 0, 30).And(To(10, 5, 1, 15), 0, true);
        Assert.Equal(new[] { 15, 15 }, both.Passes);
        Assert.Equal(15, both.Arrive);
    }

    // m7-space-battle T96: such orders, a new one every half minute. Found by the Development lead: the way on began after the end of the plan, and that ended these three battles with an error
    [Theory]
    [InlineData(4_321, 28, 40)]
    [InlineData(4_321, 103, 40)]
    [InlineData(700_000, 168, 0)]
    public void ADoubleClickEndsNoBattle(int seed, int run, int metres)
    {
        var rng = new GameRng((ulong)(run + seed));
        var b = SB.Create(Free(Scene("first")), Sheet, (ulong)run, false, true);
        for (int t = 1; t <= 900; t++)
        {
            if (t % 300 == 1) for (int s = 0; s < 4; s++)
            {
                var (a, c, apart) = (RandomPlace(rng), RandomPlace(rng), rng.NextInt(1, 40));
                b.Submit(SpaceOrder.Move(s, a, (a.X + Math.Min(apart, metres) * M, a.Y), c));
            }
            b.Step(); b.DrainEvents();
            Assert.All(b.Ships, s => Assert.True(s.CurrentPlan is not { } p || p.Passes.SequenceEqual(p.Passes.Order())));
        }
    }

    // m7-space-battle T97: the first orders of the first battle, with the Writ that escorts the Mandate from the start: the Mandate is there when the way shown said it would be,
    // and an order in the first tick is no slower than one a second and a half later. Found by the screen lead: 92 seconds instead of 52, and up to a minute behind the Writ
    [Fact]
    public void TheMandateDoesNotWaitForItsEscort()
    {
        var scene = Scene("first");
        var late = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(from dx in new[] { 0, 300, -300, 800 } from dy in new[] { 3500, 4500, 5500, 6500 } select (dx, dy), to =>
        {
            var takes = new List<int>();
            foreach (int first in new[] { 0, 15 })
            {
                var b = SB.Create(scene, Real, 1);
                while (b.Tick < first) b.Step();
                var m = b.Ships[0].Motion;
                var o = SpaceOrder.Move(0, (m.Xmm + to.dx * M, m.Ymm + to.dy * M));
                SpacePreview? shown = null;
                do shown = b.Preview(o, shown); while (shown!.Searching);
                b.Submit(o with { Shown = shown });
                int arrive = shown.Plan!.Arrive;
                do b.Step(); while (b.Ships[0].CurrentPlan != null || Away(b.Ships[0].Motion, shown.Plan.Rest.Xmm, shown.Plan.Rest.Ymm) > 50 * M && b.Tick < 3000);
                takes.Add(arrive - first);
                if (b.Tick > arrive + 100) late.Add($"{to} at {first}: shown {arrive / 10} s, there after {b.Tick / 10} s");
            }
            if (takes[0] > takes[1] + 50) late.Add($"{to}: {takes[0] / 10} s at once, {takes[1] / 10} s later on");
        });
        Assert.True(late.IsEmpty, string.Join("; ", late));
    }

    // m7-space-battle T98: a ship that waits for another one, or stops at every corner, looks again for a sooner way. In these runs two friends stood still near each other for up to half a minute
    [Fact]
    public void AShipThatWaitsLooksAgain()
    {
        foreach (int run in new[] { 237, 387, 401, 427 }) Assert.True(SpaceRuns.Random(run, 1) is { Jams: 0 }, $"run {run} on three rocks");
        foreach (int run in new[] { 270, 375, 439 }) Assert.True(SpaceRuns.Random(run, 1, on: SpaceRuns.Free(Scene("first"))) is { Jams: 0 }, $"run {run} on the field of the first battle");
    }
}
