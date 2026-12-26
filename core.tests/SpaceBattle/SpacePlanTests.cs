using System.Text.Json;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Orders, plans and room. rule: m7-space-battle §6 to §8, §16</summary>
public class SpacePlanTests
{
    // m7-space-battle T3
    [Fact]
    public void SameSeedSameBattle()
    {
        SB a = Duel(), b = Duel();
        for (int t = 0; t < 1800; t++) { a.Step(); b.Step(); Assert.Equal(a.StateHash(), b.StateHash()); }
        Assert.Equal(DuelHash, a.StateHash()); // Linux x64; other processors are compared against this number
    }
    private const ulong DuelHash = 290058097777585295;

    private static SB Duel()
    {
        var b = SB.Create(First, Sheet, 1);
        foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
        return b;
    }

    // m7-space-battle T6, T14, T15, T20, T59: forty of the random runs; the Play job flies 500
    [Fact] public void RandomRunsNobodyIsTouched() => NobodyIsTouched(Some);
    [Fact] public void RandomRunsEverybodyArrives() => EverybodyArrives(Some);
    [Fact] public void RandomRunsFlySmoothly() => FlySmoothly(Some);

    // m7-space-battle T14, T15: the same with attacks, escorts and engine hits among the orders, down to drifting ships
    [Fact] public void ACrowdThatAttacksDoesNotTouch() => NobodyIsTouched(SpaceRuns.Random(5000, 12, null, true));

    // m7-space-battle T6, T14, T15, T20, T59 in full
    [Fact]
    [Trait("Category", "Play")]
    public void FiveHundredRandomRuns()
    {
        var s = SpaceRuns.Random(0, 500);
        _out.WriteLine(Table(s));
        NobodyIsTouched(s); EverybodyArrives(s); FlySmoothly(s);
    }

    // m7-space-battle T78: the same on the field of the first battle, among its 21 rocks: nobody flies into one, nobody is stuck for good
    [Fact] public void AmongAllTheRocksNobodyIsTouchedOrStuck() => AmongAllTheRocks(0, 24);

    [Fact]
    [Trait("Category", "Play")]
    public void FiveHundredRandomRunsAmongAllTheRocks() => AmongAllTheRocks(0, 500);

    private void AmongAllTheRocks(int from, int runs)
    {
        var s = SpaceRuns.Random(from, runs, on: SpaceRuns.Free(SpaceFights.Scene("first")));
        _out.WriteLine(Table(s) + "; " + Notes(s));
        NobodyIsTouched(s); EverybodyArrives(s, 10); // the ways round are longer here
        FlySmoothly(s);
    }

    // m7-space-battle T482: turning counts in the safe stop, and two that lie side by side still get away from one another. In these runs of T14 and T78 a big ship turned its hull over the one
    // beside it, up to 150 m deep (168, 60, 352, 438), or the two then shut each other in for good (381, 226, 119)
    [Theory]
    [InlineData(168, false)] [InlineData(352, false)] [InlineData(381, false)] [InlineData(60, true)] [InlineData(119, true)] [InlineData(226, true)] [InlineData(438, true)]
    public void NobodyTurnsItsHullOverAnother(int run, bool rocks)
    {
        var s = SpaceRuns.Random(run, 1, on: rocks ? SpaceRuns.Free(SpaceFights.Scene("first")) : null);
        NobodyIsTouched(s);
        Assert.True(s.NotAtRest == 0, Notes(s));
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _out;
    public SpacePlanTests(Xunit.Abstractions.ITestOutputHelper o) => _out = o;
    private static string Table(Seen s) => $"{s.Runs} runs: burns {s.Burns}, cut by the safe stop {s.CutBySafeStop}, times held {s.Held}, later than 5 minutes {s.RestLate}, plans {string.Join(' ', Enum.GetValues<PlanKind>().Select(k => $"{k} {s.ByKind[(int)k]}"))}";

    private static string Notes(Seen s) => string.Join("; ", s.Notes.Take(10));

    private static void NobodyIsTouched(Seen s) { Assert.True((s.Touches, s.InRock, s.OffField) == (0, 0, 0), $"{s.Touches} {s.InRock} {s.OffField}: {string.Join("; ", s.Notes.Where(n => n.Contains(" touch")).Take(8))}"); Assert.True(s.NearAtRest == 0, $"{s.NearAtRest}: {string.Join("; ", s.Notes.Where(n => n.Contains(" lie ")).Take(8))}"); }

    private static void EverybodyArrives(Seen s, int latePercent = 5)
    {
        Assert.True(s.NotAtRest == 0 && s.WrongPlace == 0 && s.LeftOff == 0, Notes(s));
        // m7-space-battle T84: two friends hardly ever hold each other up: near each other, both at rest and neither of them turning, each waiting for the other to pass. While one
        // turns on the spot before it goes its way both may stand, now and then for longer than 15 seconds and never for longer than 35: a Mandate takes 74 seconds for half a turn, a Writ 28
        Assert.True(s.Blocks <= s.Runs / 100 && s.Stuck <= 120, $"two friends hold each other up {s.Blocks} times, for {s.Stuck} ticks at most: {Notes(s)}");
        Assert.True(s.Jams <= Math.Max(1, s.Runs / 50) && s.Jammed <= 350, $"{s.Jams} times, the longest {s.Jammed} ticks: {Notes(s)}");
        Assert.True(s.RestLate * 100 <= latePercent * s.Runs, $"{s.RestLate} of {s.Runs} runs need more than five minutes"); // a long way stern first takes longer
    }

    private static void FlySmoothly(Seen s)
    {
        Assert.True(s is { ShortBurns: 0, ShortDark: 0, Corners: 0, NotAlongNose: 0 }, Notes(s));
        Assert.True(s.CutBySafeStop * 100 <= 5 * s.Burns, $"{s.CutBySafeStop} of {s.Burns} burns cut by the safe stop");
    }

    // m7-space-battle T16
    [Fact]
    public void ShipsSentThroughEachOtherArrive()
    {
        var b = In(Open, new SpaceStart("Mandate", 0, -4 * Km, 0), new SpaceStart("Mandate", 0, 4 * Km, 180 * Deg));
        b.Submit(SpaceOrder.Move(0, (0, 4 * Km))); b.Submit(SpaceOrder.Move(1, (0, -4 * Km)));
        ToRest(b, 3000, () => Assert.False(TooNear(b.Ships[0], b.Ships[1])));
        Assert.InRange(Away(b.Ships[0].Motion, 0, 4 * Km), 0, 25 * M);
        Assert.InRange(Away(b.Ships[1].Motion, 0, -4 * Km), 0, 25 * M);

        b = In(Open, new SpaceStart("Mandate", 0, -3 * Km, 0), new SpaceStart("Writ", -3 * Km, 0, 90 * Deg), new SpaceStart("Rake", 0, 3 * Km, 180 * Deg), new SpaceStart("Wasp", 3 * Km, 0, 270 * Deg));
        var goals = new[] { (0L, 3 * Km), (3 * Km, 0L), (0L, -3 * Km), (-3 * Km, 0L) };
        for (int i = 0; i < 4; i++) b.Submit(SpaceOrder.Move(i, goals[i]));
        ToRest(b, 3000);
        for (int i = 0; i < 4; i++) Assert.InRange(Away(b.Ships[i].Motion, goals[i].Item1, goals[i].Item2), 0, 25 * M);
    }

    // m7-space-battle T17
    [Fact]
    public void AClickOnARockGoesToItsEdge()
    {
        var r = First.RockCircles[0];
        foreach (string name in Four)
        {
            var b = In(First, new SpaceStart(name, r.X + 1 * Km, r.Y - 5 * Km, 0));
            b.Submit(SpaceOrder.Move(0, (r.X + 300 * M, r.Y))); // right of the middle: rests right of the rock
            ToRest(b, 4000);
            var m = b.Ships[0].Motion;
            Assert.InRange(Away(m, r.X, r.Y), r.R + Sheet[name].RockRoomMm, r.R + Sheet[name].RockRoomMm + 130 * M); // the edge and what it keeps to spare
            Assert.InRange(Off(SpaceMath.Direction(m.Xmm - r.X, m.Ymm - r.Y), 90 * Deg), 0, 3 * Deg);
        }
    }

    // m7-space-battle T18, T19
    [Fact]
    public void ThePathShownIsThePathFlownAndTheAnswerIsAtOnce()
    {
        var rng = new GameRng(21);
        for (int i = 0; i < 4; i++)
        {
            var b = In(First, new SpaceStart(Four[i], 0, -4 * Km, 0));
            var s = b.Ships[0];
            for (int k = 0; k < 50; k++)
            {
                b.Submit(SpaceOrder.Move(0, RandomPlace(rng)) with { Facing = k % 3 == 0 ? rng.NextInt(0, 359) * Deg : null });
                var before = s.Motion;
                bool answered = false;
                b.Step();
                int first = 1;
                if (s.CurrentPlan == null) { first = 2; b.Step(); } // a longer search: the way comes with the second tick
                var plan = s.CurrentPlan!;
                int until = rng.NextInt(20, 900);
                for (int t = first; t <= until && s.CurrentPlan == plan; t++)
                {
                    var f = plan.Frames[b.Tick - plan.Start - 1].M;
                    Assert.Equal((f.X, f.Y, f.VX, f.VY, f.H), (s.Motion.X, s.Motion.Y, s.Motion.VX, s.Motion.VY, s.Motion.H));
                    // T19: engine, brake or swing in the first two ticks; a goal straight ahead of a coasting ship asks for nothing
                    if (t <= 2 && (s.Thrust != Thrust.None || s.Motion.W != 0)) answered = true;
                    if (t == 2 && !answered) Assert.InRange(Off(SpaceMath.Direction(plan.GoalX - before.Xmm, plan.GoalY - before.Ymm), Way(before)), 0, 5 * Deg);
                    b.Step();
                }
            }
        }
    }

    // m7-space-battle T21, T59: a sharp turn at full speed, 5 km to go. No corner, never dead slow, the way bends after the nose, and hardly later than with
    // jets that may lean before the nose has come round (freeSeconds, measured before that version was taken out)
    [Theory]
    [InlineData("Mandate", 90, 91.5)]
    [InlineData("Writ", 90, 88.1)]
    [InlineData("Rake", 90, 78.3)]
    [InlineData("Wasp", 90, 41.9)]
    [InlineData("Mandate", 135, 116.4)]
    [InlineData("Writ", 135, 98.6)]
    [InlineData("Rake", 135, 95.2)]
    [InlineData("Wasp", 135, 49.2)]
    public void ASharpTurnAtFullSpeed(string name, int turn, double freeSeconds)
    {
        var b = In(Open, new SpaceStart(name, -3 * Km, 0, 0, true));
        b.Submit(SpaceOrder.Move(0, (-3 * Km + SpaceMath.Scale(5 * Km, SpaceMath.Sin(turn * Deg)), SpaceMath.Scale(5 * Km, SpaceMath.Cos(turn * Deg)))));
        long top = Sheet[name].TopSpeed, slowest = top;
        int full = 0, burns = 0;
        bool lit = false;
        b.Step();
        var plan = b.Ships[0].CurrentPlan!;
        while (b.Ships[0].CurrentPlan != null)
        {
            var s = b.Ships[0];
            if (s.Thrust.Main != 0 && !lit)
            {
                burns++;
                // T6: it lights near the way it must go; earlier only to keep some way on in the turn (T79)
                if (s.Motion.Speed * 100 >= top * Sheet.Params.WayPercent) Assert.InRange(Off(s.Motion.H, SpaceMath.Direction(plan.GoalX - s.Motion.Xmm, plan.GoalY - s.Motion.Ymm)), 0, 36 * Deg);
            }
            lit = s.Thrust.Main != 0;
            if (full == 0)
            {
                slowest = Math.Min(slowest, s.Motion.Speed);
                if (slowest < top / 2 && s.Motion.Speed > top * 98 / 100) full = b.Tick;
                int ahead = SpaceMath.Delta(s.Motion.H, Way(s.Motion)); // both turns go to starboard: plus = the way is ahead of the nose
                Assert.True(ahead <= 10 * Deg, $"the way is {ahead / Deg} degrees ahead of the nose at tick {b.Tick}");
            }
            b.Step();
        }
        Assert.InRange(slowest * 100 / top, 10, 100);
        Assert.InRange(full, 1, 900);
        Assert.InRange(burns, 1, 3);
        Assert.InRange(b.Tick / 10.0, 0, freeSeconds + 5);
    }

    // m7-space-battle T22: to a place a short step back, at most 45 degrees off the stern and nearer than 3 km, a ship goes stern first when that is sooner; else bow first
    [Fact]
    public void SternFirstOnlyForAShortStepBack()
    {
        Assert.True(PlanFor("Mandate", (0, -2 * Km)).Astern);
        Assert.True(PlanFor("Mandate", (1 * Km, -2 * Km)).Astern);
        Assert.False(PlanFor("Mandate", (2 * Km, -1 * Km)).Astern);
        Assert.False(PlanFor("Mandate", (0, -4 * Km)).Astern);
        Assert.False(PlanFor("Wasp", (0, -5 * Km)).Astern);
        var rng = new GameRng(31);
        var planner = new Planner(First, Sheet.Params);
        for (int k = 0; k < 60; k++)
        {
            var c = Sheet[Four[k % 4]];
            var from = new Motion { X = 0, Y = -4 * Km * 1000, H = rng.NextInt(0, 359) * Deg };
            var q = new PlanRequest(c, 0, from, Burners.Dark, 0, new[] { RandomPlace(rng, 6500) });
            int free = planner.Make(q)!.Arrive;
            foreach (bool astern in new[] { false, true }) Assert.True(planner.Make(q with { Astern = astern })!.Arrive * 111 / 100 + 5 >= free);
        }
    }

    private static Plan PlanFor(string name, (long, long) to) => In(Open, new SpaceStart(name, 0, 0, 0)).Preview(SpaceOrder.Move(0, to))!.Plan!;

    // m7-space-battle T23
    [Theory]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(5, false)]
    [InlineData(5, true)]
    public void EveryShipFindsAWayRoundTheLargeRock(int km, bool fast)
    {
        var r = First.RockCircles[0];
        foreach (string name in Four)
        {
            var b = In(First, new SpaceStart(name, r.X + km * Km, r.Y, 270 * Deg, fast));
            var goal = (r.X - 3 * Km, r.Y);
            b.Submit(SpaceOrder.Move(0, goal));
            ToRest(b, 2500, () => Assert.True(Away(b.Ships[0].Motion, r.X, r.Y) >= r.R + Sheet[name].RockRoomMm));
            Assert.InRange(Away(b.Ships[0].Motion, goal.Item1, goal.Item2), 0, 25 * M);
            Assert.Equal(1, b.PlansByKind[(int)PlanKind.Normal]); // no fallback needed
        }
    }

    // m7-space-battle T24
    [Fact]
    public void WaypointsArePassedWithoutAStopAndTheFacingIsExact()
    {
        var via = new[] { (0L, 0L), (3 * Km, 1 * Km), (3 * Km, 4 * Km), (-1 * Km, 5 * Km) };
        foreach (string name in Four)
        {
            var b = In(Open, new SpaceStart(name, -3 * Km, -3 * Km, 0));
            b.Submit(SpaceOrder.Move(0, via) with { Facing = 123 * Deg });
            var near = new long[4]; Array.Fill(near, long.MaxValue);
            bool stopped = false;
            ToRest(b, 4000, () =>
            {
                var m = b.Ships[0].Motion;
                for (int k = 0; k < 4; k++) near[k] = Math.Min(near[k], Away(m, via[k].Item1, via[k].Item2));
                if (near[0] <= 150 * M && near[3] > 1 * Km && m.Speed == 0) stopped = true;
            });
            Assert.All(near, n => Assert.InRange(n, 0, 150 * M));
            Assert.False(stopped);
            Assert.Equal(123 * Deg, b.Ships[0].Motion.H);
        }
    }

    // m7-space-battle T25, T26
    [Fact]
    public void OnePlanForEachReasonAndRefusalsChangeNothing()
    {
        var b = In(Open, new SpaceStart("Mandate", 0, -5 * Km, 0), new SpaceStart("Wasp", 5 * Km, 0, 0));
        int Events(string e, string? why = null) => b.Log!.Lines.Count(l => l.Contains($"\"e\":\"{e}\",\"id\":0") && (why == null || l.Contains($"\"why\":\"{why}\"")));
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km)));
        for (int k = 0; k < 300; k++) b.Step();
        Assert.Equal(1, Events("plan"));
        b.SetEngineHits(0, 1);
        for (int k = 0; k < 100; k++) b.Step();
        Assert.Equal((2, 1), (Events("plan"), Events("plan", "engines")));
        foreach (var (o, why) in new[] { (SpaceOrder.Attack(0, 0), "friend"), (SpaceOrder.Attack(0, 7), "gone"), (new SpaceOrder(0, SpaceOrderKind.Move), "nowhere") })
        {
            b.Submit(o); b.Step();
            Assert.Equal(1, Events("refused", why));
        }
        Assert.Equal(2, Events("plan"));
        Assert.Equal(SpaceOrderKind.Move, b.Ships[0].CurrentOrder!.Kind);
        b.SetEngineHits(0, 4); b.Step();
        b.Submit(SpaceOrder.Move(0, (0, 0))); b.Step();
        Assert.Equal(1, Events("refused", "engines"));

        // a ship that is not there: refused as well, whatever the order
        foreach (var o in new[] { SpaceOrder.Stop(9), SpaceOrder.Stop(-1), SpaceOrder.Move(2, (0, 0)), SpaceOrder.Attack(7, 0) })
        {
            b.Submit(o); b.Step();
            Assert.Contains(b.Log!.Lines, l => l.Contains($"\"e\":\"refused\",\"id\":{o.Ship},") && l.Contains("\"why\":\"gone\""));
            Assert.Null(b.Preview(o));
        }

        // Stop brakes at once, straight back, and the swing dies down. rule: m7-space-battle §8
        b = In(Open, new SpaceStart("Rake", 0, 0, 0, true));
        b.Submit(SpaceOrder.Stop(0));
        ToRest(b, 130);
        Assert.InRange(b.Ships[0].Motion.Ymm, 632 * M, 690 * M);
        Assert.Equal(0, b.Ships[0].Motion.Xmm);
    }

    // m7-space-battle T67: the work of a tick is counted, and an order still gets its first answer within two ticks
    [Fact]
    public void NoTickFliesMoreAheadThanItsShare()
    {
        const int longest = 9000; // one trial flight, at most, runs over; each side has its own share
        var b = Duel();
        long before = 0;
        var rng = new GameRng(5);
        for (int t = 1; t <= 2400; t++)
        {
            if (t % 100 == 0) foreach (var s in b.Ships) b.Submit(SpaceOrder.Move(s.Id, RandomPlace(rng)));
            var were = b.Ships.Select(s => s.Motion).ToArray();
            b.Step();
            Assert.InRange(b.PlanSteps - before, 0, 2 * Sheet.Params.PlanStepsPerTick + longest);
            before = b.PlanSteps;
            if (t < 200 || t % 100 != 1) continue; // two ticks after the four orders each ship does something
            foreach (var s in b.Ships) Assert.True(s.Thrust != Thrust.None || s.Motion.W != were[s.Id].W || s.CurrentPlan != null, $"ship {s.Id} at {t}");
        }
    }

    // m7-space-battle T65: a preview of any order changes nothing, in a fight with fog and guns either
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreviewsChangeNothing(bool fight)
    {
        SB Start()
        {
            if (!fight) return Duel();
            var b = SB.Create(SpaceFights.Scene("first"), SpaceFights.With(p => p), 1);
            b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Attack(2, 0)); // their small ships escort them
            return b;
        }
        SB asked = Start(), left = Start();
        SpacePreview? shown = null;
        for (int t = 0; t < 1000; t++)
        {
            if (t == 0 || t >= 700 && t % 50 == 0) // from first contact on
                foreach (var o in OrdersFor(t / 50 % 4))
                {
                    asked.Preview(o);
                    Assert.Equal(left.StateHash(), asked.StateHash());
                }
            if (t >= 700) shown = asked.Preview(SpaceOrder.Move(t / 100 % 4, (0, 5 * Km), (2 * Km, 0)), shown); // and one that the pointer stays on
            asked.Step(); left.Step();
            Assert.Equal(left.StateHash(), asked.StateHash());
        }
        Assert.Null(left.Preview(SpaceOrder.Stop(0)));
    }

    private static SpaceOrder[] OrdersFor(int ship) => new[]
    {
        SpaceOrder.Attack(ship, ship < 2 ? 2 : 0), SpaceOrder.Attack(ship, ship < 2 ? 3 : 1), SpaceOrder.Move(ship, (0, 5 * Km), (2 * Km, 0)),
        SpaceOrder.Back(ship, -4 * Km, -4 * Km), SpaceOrder.Escort(ship, ship ^ 1), SpaceOrder.Move(ship, (-3 * Km, 2 * Km), (4 * Km, -1 * Km), (0, -5 * Km)),
    };

    // m7-space-battle T65: with the clock stopped the way shown is the way flown, 96 times out of 96
    [Fact]
    public void WithTheClockStoppedTheWayShownIsFlown()
    {
        var b = SB.Create(First, Sheet, 1, false, true);
        foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
        for (int t = 0; t < 600; t++) b.Step(); // short of first contact
        var none = new List<string>();
        int again = 0;
        for (int n = 0; n < 96; n++)
        {
            var o = OrdersFor(n % 4)[n / 4 % 6];
            var (now, was) = (b.Ships[o.Ship].CurrentOrder, b.Ships[o.Ship].CurrentPlan);
            bool same = o.Kind == SpaceOrderKind.Attack && was != null && now is { Kind: SpaceOrderKind.Attack } && (now.Target, now.Manner) == (o.Target, o.Manner);
            var shown = b.Preview(o);
            for (int k = 0; k < 400 && shown!.Searching; k++) shown = b.Preview(o, shown);
            Assert.False(shown!.Searching);
            b.DrainEvents();
            b.Submit(o with { Shown = shown }); b.Step();
            if (same)
            {
                // the same attack again changes nothing: the flight it is on is shown, and goes on. rule: §10.12
                Assert.Equal(was!.Mark, shown.Plan!.Mark);
                Assert.DoesNotContain(b.DrainEvents().OfType<PlanMade>(), e => e.Ship == o.Ship && e.Why == PlanReason.Order);
                again++;
                continue;
            }
            if (shown.Plan is not { } plan)
            {
                // an attack may have no way to its target for now, and so may an escort of a friend that flies to its own place beside this very ship: nothing was shown, and none is flown
                Assert.True(o.Kind == SpaceOrderKind.Attack || o.Kind == SpaceOrderKind.Escort && b.Ships[o.Target].CurrentOrder is { Kind: SpaceOrderKind.Escort } back && back.Target == o.Ship, $"{n}: {o}");
                Assert.DoesNotContain(b.DrainEvents().OfType<PlanMade>(), e => e.Ship == o.Ship && e.Why == PlanReason.Order);
                none.Add($"tick {b.Tick}: {b.Ships[o.Ship].Class.Name} on {b.Ships[o.Target].Class.Name}");
                continue;
            }
            var all = b.DrainEvents().OfType<PlanMade>().Where(e => e.Ship == o.Ship).ToList();
            Assert.True(all.Count == 1, $"{n}: {o}: {string.Join(", ", all.Select(e => $"{e.Why} {e.Plan.Kind} {e.Plan.Arrive}"))}");
            var made = all[0];
            Assert.True((PlanReason.Order, plan.Mark) == (made.Why, made.Plan.Mark), $"{n}: {o}: {plan.Kind} {plan.Arrive} bold {plan.Bold} press {plan.Pieces.IsEmpty}, {made.Plan.Kind} {made.Plan.Arrive} bold {made.Plan.Bold}");
            Assert.Null(b.Ships[o.Ship].CurrentOrder!.Shown);
            for (int t = 0; t < 5; t++) b.Step();
        }
        Assert.True(again > 0); // some of the ships have that very order already
        Assert.True(none.Count <= 4, string.Join("; ", none)); // of 32 attacks; the target is behind a slow Mandate, and it has to turn first
    }

    // m7-space-battle T65: with the clock running it is the same way a few ticks further on, unless something new stands in it
    [Fact]
    public void WithTheClockRunningTheSameWayIsFlown()
    {
        var b = SB.Create(SpaceRuns.Free(SpaceFights.Scene("first")), Sheet, 3, false, true);
        var rng = new GameRng(65);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Move(s.Id, RandomPlace(rng)));
        for (int t = 0; t < 100; t++) b.Step();
        int same = 0;
        var other = new List<string>();
        for (int n = 0; n < 96; n++)
        {
            var o = SpaceOrder.Move(n % 4, Enumerable.Range(0, 1 + n % 3).Select(_ => RandomPlace(rng)).ToArray());
            SpacePreview? shown = null;
            for (int t = 0; t < 10; t++) { shown = b.Preview(o, shown); b.Step(); }
            Assert.True(shown?.Plan != null, $"{n}: nothing shown for {o}");
            var plan = shown!.Plan!; // the click comes a tick after the last look
            b.DrainEvents();
            b.Submit(o with { Shown = shown }); b.Step();
            var made = b.DrainEvents().OfType<PlanMade>().FirstOrDefault(e => e.Ship == o.Ship);
            int from = b.Tick, until = made == null ? 0 : Math.Min(plan.Arrive, made.Plan.Arrive);
            if (made != null && Enumerable.Range(from, Math.Max(0, until - from)).All(t => Away(made.Plan.Frames[t - made.Plan.Start].M, plan.Frames[t - plan.Start].M) < 300 * M)) same++;
            else other.Add($"{n}: {plan.Pieces.Length} {plan.Kind} -> {made?.Plan.Pieces.Length} {made?.Plan.Kind}");
        }
        Assert.True(same >= 90, $"{same}: {string.Join("; ", other)}");
    }

    // m7-space-battle T65: an order that is given before the preview found all it can: the ship starts with what was shown, and the search goes on
    [Fact]
    public void AnEarlyClickStartsWithTheBestWaySoFar()
    {
        var b = SB.Create(SpaceRuns.Free(SpaceFights.Scene("first")), Sheet, 3, false, true);
        var o = SpaceOrder.Move(0, (4 * Km, 4 * Km), (-4 * Km, 5 * Km), (-5 * Km, -3 * Km));
        var shown = b.Preview(o)!;
        while (shown.Plan == null) shown = b.Preview(o, shown)!;
        Assert.True(shown.Searching);
        Assert.Equal(2, shown.WayAhead.Length);
        var plan = shown.Plan!;
        b.Submit(o with { Shown = shown }); b.Step();
        Assert.Equal(plan.Mark, b.DrainEvents().OfType<PlanMade>().First(e => e.Ship == 0).Plan.Mark); // the search may find a better way in the same tick
        for (int t = 0; t < 300; t++) b.Step();
        Assert.Empty(b.View(0).Ship(0)!.WayAhead);
        // a preview that was given away begins anew, and does not touch the battle's search
        Assert.NotSame(shown, b.Preview(o, shown));
    }

    // m7-space-battle T3: the state number tells battles apart that stand alike but will go on differently
    [Fact]
    public void TheStateNumberKnowsWhatIsStillToCome()
    {
        SB With(ulong seed, params SpaceOrder[] orders)
        {
            var b = SB.Create(First, Sheet, seed);
            foreach (var o in orders) b.Submit(o);
            return b;
        }
        SB[] apart =
        {
            With(1), With(2), With(1, SpaceOrder.Attack(0, 2)), With(1, SpaceOrder.Attack(0, 3)), With(1, SpaceOrder.Move(0, (0, 0))),
            With(1, SpaceOrder.Move(0, (0, 1))), With(1, SpaceOrder.Move(0, (0, 0)) with { Facing = 90 * Deg }),
        };
        Assert.Equal(apart.Length, apart.Select(b => b.StateHash()).Distinct().Count()); // not yet taken
        foreach (var b in apart) b.Step();
        Assert.Equal(apart.Length, apart.Select(b => b.StateHash()).Distinct().Count()); // taken
    }

    // m7-space-battle T60
    [Fact]
    public void TheLastWayAloneAlwaysArrives()
    {
        var rng = new GameRng(41);
        var planner = new Planner(First, Sheet.Params);
        for (int k = 0; k < 200; k++)
        {
            var c = Sheet[Four[k % 4]];
            (long X, long Y) from, to;
            do from = RandomPlace(rng, 6500); while (Taken(c, from));
            do to = RandomPlace(rng, 6500); while (Taken(c, to));
            var m = new Motion { X = from.X * 1000, Y = from.Y * 1000, H = rng.NextInt(0, 359) * Deg };
            var p = planner.Make(new PlanRequest(c, 0, m, Burners.Dark, 0, new[] { to }) { OnlyLastWay = true });
            Assert.True(p != null, $"{c.Name} {from} to {to}");
            Assert.InRange(Away(p!.Rest, to.X, to.Y), 0, 25 * M);
            foreach (var f in p.Frames) Assert.False(First.RockCircles.Any(r => Away(f.M, r.X, r.Y) < r.R + c.RockRoomMm));
        }
        static bool Taken(SpaceClass c, (long X, long Y) p) => First.RockCircles.Any(r => SpaceMath.Length(p.X - r.X, p.Y - r.Y) < r.R + c.RockRoomMm + 5 * M);
    }

    // m7-space-battle T57
    [Fact]
    public void TheLogGivesBackEveryTick()
    {
        var b = SB.Create(First, Sheet, 1, true);
        foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
        var states = new List<Motion[]> { b.Ships.Select(s => s.Motion).ToArray() };
        for (int t = 0; t < 600; t++) { b.Step(); states.Add(b.Ships.Select(s => s.Motion).ToArray()); }
        b.Log!.End(b);
        var lines = b.Log.Lines.Select(l => JsonDocument.Parse(l).RootElement).ToList();
        Assert.Equal("praedra-space", lines[0].GetProperty("log").GetString());
        Assert.Equal(4, lines[0].GetProperty("ships").GetArrayLength());
        Assert.Equal(3, lines[0].GetProperty("rocks").GetArrayLength());
        Assert.Equal("end", lines[^1].GetProperty("e").GetString());
        int tick = -1;
        foreach (var l in lines.Skip(1))
        {
            if (!l.TryGetProperty("s", out var rows)) { Assert.Equal(tick, l.GetProperty("t").GetInt32()); continue; } // events stand behind the step line of their tick
            Assert.Equal(++tick, l.GetProperty("t").GetInt32());
            for (int i = 0; i < 4; i++)
            {
                var m = states[tick][i];
                Assert.Equal(new[] { i, m.Xmm, m.Ymm, m.H / 1000, m.VX / 100, m.VY / 100 }, rows[i].EnumerateArray().Take(6).Select(v => v.GetInt64()));
            }
        }
        Assert.Equal(600, tick);
        Assert.Equal(4, lines.Count(l => l.TryGetProperty("e", out var e) && e.GetString() == "order"));
    }
}
