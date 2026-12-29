using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer admiral with more than the enemy, and with nobody in sight. Rule sheet: m7-space-battle §30.4, §30.8 (board order 130).</summary>
public class SpaceStrongerTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static SpaceScene Meet(string ground, string hand, string collective, ulong n) => SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), -1, n, Real);

    // m7-space-battle T452: who is clearly stronger flies nowhere else: from the first enemy big ship in sight on all its big ships are told to attack, all the same one, and they are told another one only when that one is gone or out of sight
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void TheStrongerSideGoesStraightInTogether(AdmiralGrade grade)
    {
        for (ulong n = 1; n <= 6; n++)
        {
            var b = SB.Create(Meet("shallows", "Mandate+Warrant*2+Writ", "Rake+Wasp", n), Real, n, false, false);
            var hand = new ComputerAdmiral(0, grade, n); var collective = new ComputerAdmiral(1, grade, n + 100);
            int since = -1, at = -1;
            while (b.Result == null && b.Tick < 3000)
            {
                b.Step();
                foreach (var o in hand.Think(b.View(0))) b.Submit(o);
                foreach (var o in collective.Think(b.View(1))) b.Submit(o);
                var rake = b.Ships.Single(s => s.Class.Name == "Rake"); var big = b.Ships.Where(s => s is { Side: 0, Gone: false, Class.Small: false }).ToList();
                bool seen = (b.View(0).Ships.FirstOrDefault(s => s.Id == rake.Id)?.SeenBy ?? 0) != 0;
                if (!seen || rake.Gone || big.Count < 3 || big.Any(s => s.Hull < s.Class.HullMilli)) { since = -1; if (rake.Gone || big.Count < 3) break; continue; }
                if (since < 0) since = b.Tick;
                if (b.Tick - since < 50) continue; // the time to say it
                Assert.All(big, s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && o.Target == rake.Id, $"start {n}, {b.Tick / 10} s: {s.Class.Name} {s.CurrentOrder?.Kind}"));
                at = b.Tick;
            }
            Assert.True(at > 0, $"start {n}: they never met");
        }
    }

    // m7-space-battle T453: two that have lost each other among the clouds go on looking: from 200 s on, when no plan waits any more, no computer's big ship stands still for a minute while nobody is in sight, in twelve starts of a Warrant against a Rake
    [Fact]
    public void NobodyStopsLooking()
    {
        Parallel.For(1, 13, k =>
        {
            ulong n = (ulong)k;
            var b = SB.Create(Meet("veil", "Warrant", "Rake", n), Real, n, false, false);
            var heads = new[] { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 100) };
            var still = new int[b.Ships.Count];
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step();
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                bool quiet = b.Tick > 2000 && !b.Ships.Any(s => !s.Gone && b.View(1 - s.Side).Ships.Any(x => x.Id == s.Id));
                foreach (var s in b.Ships)
                {
                    still[s.Id] = quiet && !s.Gone && !s.EnginesOut && s.Motion.Speed * 20 < s.Class.TopSpeed ? still[s.Id] + 1 : 0;
                    Assert.True(still[s.Id] < 600, $"start {n}: the {s.Class.Name} has stood for a minute at {b.Tick / 10} s");
                }
            }
        });
    }

    // m7-space-battle T607, T608: where the big ships are sent in the first look, six starts of each side: straight at them (T607) the line forms at an eighth of the way and the first scout more than 2.5 km ahead of it. Then the
    // Hand's rolls on, 40 s in to between a sixth and a third of the way and with less than 1.5 km between its first ship and its last, and the Collective's goes all the way at 46 s; to the side (T608) all of them stand together 3.2 to 4.8 km
    // beside the way, none of them more than 2.4 km from their middle: nobody goes round alone. The game's enemy comes from one side with T607 too (order 218): then the middle of its line is on the straight way as before, or 1.2 to 3.3 km beside
    // it, and everything else is asked of it as well, but the Collective's line, which stops there, may stand up to 45% of the way in where nearer to home it would have to turn sharply; its scouts go no further ahead for that
    [Theory, InlineData(0, AdmiralPlan.Press, false), InlineData(1, AdmiralPlan.Press, false), InlineData(0, AdmiralPlan.Press, true), InlineData(1, AdmiralPlan.Press, true), InlineData(0, AdmiralPlan.Flank, true), InlineData(1, AdmiralPlan.Flank, true)]
    public void TheLineStandsBeforeTheyAreThere(int side, AdmiralPlan plan, bool oneSide)
    {
        for (ulong n = 1; n <= 6; n++)
        {
            var (b, until) = With(side, plan, n, oneSide: oneSide);
            (long X, long Y) Middle(int of) { var all = b.Ships.Where(s => s.Side == of).ToList(); return (all.Sum(s => s.M.Xmm) / all.Count, all.Sum(s => s.M.Ymm) / all.Count); }
            var (from, to) = (Middle(side), Middle(1 - side));
            long way = SpaceMath.Length(to.X - from.X, to.Y - from.Y), ux = (to.X - from.X) / 1000, uy = (to.Y - from.Y) / 1000, u = SpaceMath.Length(ux, uy);
            (long Along, long Aside) At((long X, long Y) p) { long dx = p.X - from.X, dy = p.Y - from.Y; return ((dx * ux + dy * uy) / u, (dx * uy - dy * ux) / u); }
            (long Along, long Aside) Place(SpaceShip s) => At(s.CurrentOrder?.Points[^1] ?? (s.M.Xmm, s.M.Ymm)); // whoever is there already gets no order
            until(3);
            var big = b.Ships.Where(s => s.Side == side && !s.Class.Small).ToList();
            long Line() => big.Sum(s => Place(s).Along) / big.Count;
            long line = Line(), aside = big.Sum(s => Place(s).Aside) / big.Count;
            Assert.InRange(line, way * 6 / 100, way * (oneSide && side == 1 && plan == AdmiralPlan.Press ? 45 : 16) / 100); // a place that is taken: the next free one, behind it first
            Assert.True(b.Ships.Where(s => s.Side == side && s.Class.Small && s.CurrentOrder is { Kind: SpaceOrderKind.Move }).Max(s => Place(s).Along) > Math.Min(line, way * 16 / 100) + 2_500_000, $"start {n}: no scout ahead");
            if (plan == AdmiralPlan.Flank)
            {
                Assert.InRange(Math.Abs(aside), 3_200_000, 4_800_000);
                Assert.All(big, s => Assert.InRange(Math.Abs(Place(s).Aside - aside), 0, 2_400_000)); // each of them, not only their middle
                continue;
            }
            if (oneSide && Math.Abs(aside) > 600_000) Assert.InRange(Math.Abs(aside), 1_200_000, 3_300_000);
            else Assert.InRange(aside, -600_000, 600_000);
            until(side == 0 ? 400 : 460);
            Assert.All(big, s => Assert.Equal(SpaceOrderKind.Move, s.CurrentOrder?.Kind));
            if (side == 1) { Assert.All(big, s => Assert.True(Place(s).Along > way * 80 / 100, $"start {n}: the {s.Class.Name} still stands")); continue; }
            Assert.InRange(Line(), way * 16 / 100, way * 34 / 100);
            var now = big.Select(s => At((s.M.Xmm, s.M.Ymm)).Along).ToList();
            Assert.InRange(now.Max() - now.Min(), 0, oneSide && Math.Abs(aside) > 600_000 ? 800_000 * (big.Count - 1) : 1_500_000); // on a slant the one at the end of the line is behind: never by more than the line is wide
        }
    }

    // m7-space-battle T609: no two plans are alike in the first half minute: 30 s into six starts of each side the middle of the big ships is, on average, more than 400 m from where it is with each of the other plans it can draw,
    // when nobody attacks and when it does itself (then it never stands off). Who stands off while nobody attacks lies where it was: no big ship moves
    [Theory, InlineData(0, false), InlineData(1, false), InlineData(0, true), InlineData(1, true)]
    public void NoTwoPlansAreAlike(int side, bool attacks)
    {
        AdmiralPlan[] plans = attacks ? [AdmiralPlan.Press, AdmiralPlan.Flank] : [AdmiralPlan.Press, AdmiralPlan.Flank, AdmiralPlan.StandOff];
        var apart = new long[plans.Length];
        for (ulong n = 1; n <= 6; n++)
        {
            var at = plans.Select(plan =>
            {
                var (b, until) = With(side, plan, n, attacks ? side : -1);
                var big = b.Ships.Where(s => s.Side == side && !s.Class.Small).ToList(); var from = big.Select(s => s.M).ToList();
                until(300);
                if (plan == AdmiralPlan.StandOff) Assert.All(big.Zip(from), z => Assert.InRange(SpaceMath.Length(z.First.M.Xmm - z.Second.Xmm, z.First.M.Ymm - z.Second.Ymm), 0, 100_000));
                return (X: big.Sum(s => s.M.Xmm) / big.Count, Y: big.Sum(s => s.M.Ymm) / big.Count);
            }).ToList();
            for (int k = 0; k < plans.Length; k++) { var (a, z) = (at[k], at[(k + 1) % plans.Length]); apart[k] += SpaceMath.Length(a.X - z.X, a.Y - z.Y) / 6; }
        }
        for (int k = 0; k < plans.Length; k++) Assert.True(apart[k] > 400_000, $"{plans[k]} and {plans[(k + 1) % plans.Length]}: {apart[k] / 1000} m");
    }

    // m7-space-battle T625: who attacks from the side goes straight in from there: 46 s into six starts of each side every big ship is on its way to where they stood, no more than 25 degrees beside the straight line, and not back to the old way
    [Theory, InlineData(0), InlineData(1)]
    public void WhoComesFromTheSideDoesNotTurnBack(int side)
    {
        int went = 0;
        for (ulong n = 1; n <= 6; n++)
        {
            var (b, until) = With(side, AdmiralPlan.Flank, n, side, "Rake*3+Wasp*3");
            var foes = b.Ships.Where(s => s.Side != side).ToList(); var (x, y) = (foes.Sum(s => s.M.Xmm) / foes.Count, foes.Sum(s => s.M.Ymm) / foes.Count);
            until(463);
            Assert.All(b.Ships.Where(s => s.Side == side && !s.Class.Small), s =>
            {
                if (s.CurrentOrder is not { Kind: SpaceOrderKind.Move } o) return; // it has met somebody already
                var to = o.Points[^1]; went++;
                int off = SpaceMath.Delta(SpaceMath.Direction(x - s.M.Xmm, y - s.M.Ymm), SpaceMath.Direction(to.X - s.M.Xmm, to.Y - s.M.Ymm));
                Assert.True(Math.Abs((long)off) * 360 < 25L * SpaceMath.Turn, $"start {n}: the {s.Class.Name} goes {(long)off * 360 / SpaceMath.Turn} degrees beside it");
            });
        }
        Assert.True(went >= 12, $"only {went} on their way");
    }

    // m7-space-battle T625, its other half, with the fleet it had until "All at once" (two Rakes and a Hauler; the Admiral, 2026-12-27): it does not stand at the side any more, and it does not turn back to the old way either: at the
    // same moment, 46 s into six starts, every big ship is nearer to where they stood than when it set out, and nobody flies away from there or is on its way to a place farther from it than itself
    [Fact]
    public void WhoComesFromTheSideWithASlowShipDoesNotTurnBackEither()
    {
        for (ulong n = 1; n <= 6; n++)
        {
            var (b, until) = With(1, AdmiralPlan.Flank, n, 1);
            var foes = b.Ships.Where(s => s.Side != 1).ToList(); var (x, y) = (foes.Sum(s => s.M.Xmm) / foes.Count, foes.Sum(s => s.M.Ymm) / foes.Count);
            long Far(long fromX, long fromY) => SpaceMath.Length(x - fromX, y - fromY);
            var big = b.Ships.Where(s => s.Side == 1 && !s.Class.Small).ToList(); var first = big.ToDictionary(s => s.Id, s => Far(s.M.Xmm, s.M.Ymm));
            until(453); var before = big.ToDictionary(s => s.Id, s => Far(s.M.Xmm, s.M.Ymm));
            until(463);
            Assert.All(big, s =>
            {
                long now = Far(s.M.Xmm, s.M.Ymm);
                Assert.True(now < first[s.Id] && now <= before[s.Id], $"start {n}: the {s.Class.Name} was {first[s.Id] / 1000} m away, a second ago {before[s.Id] / 1000}, now {now / 1000}");
                if (s.CurrentOrder is { Kind: SpaceOrderKind.Move } o) Assert.True(Far(o.Points[^1].X, o.Points[^1].Y) < now, $"start {n}: the {s.Class.Name} is sent back");
            });
        }
    }

    // m7-space-battle T645 (§30.5, board order 182): nobody of the computer admiral's lies where it was sent and lets itself be shot. The simple leader against Normal: a small ship that has come to where it was
    // sent, and was hit in the last 5 s, keeps that order for no longer than 5 s (River of Stone, start 7001: 23 s before), and the big ones together lie there for at most 6 s a battle, counted from 5 s on (1.9 now, 15.6 before;
    // Two Lamps, starts 7001 to 7004)
    [Theory, InlineData("river-of-stone", 7001UL, 2, 1500), InlineData("two-lamps", 7001UL, 4, 6000)]
    public void NobodyLiesWhereItWasSentAndIsShot(string id, ulong first, int starts, int ticks)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id); int big = 0, sent = 0;
        Parallel.For(0, starts, k =>
        {
            ulong n = first + (ulong)k; var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true);
            ISpaceCommander mine = new SimpleEnemy(fight.Side), foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, n);
            var hit = new Dictionary<int, int>(); var lies = new Dictionary<int, int>();
            while (b.Result == null && b.Tick < ticks)
            {
                b.Step();
                foreach (var e in b.DrainEvents().OfType<TurnLanded>()) if (e.Hits > 0 && e.Target >= 0) hit[e.Target] = b.Tick;
                foreach (var s in b.Ships.Where(s => s.Side != fight.Side && !s.Gone))
                {
                    if (s.CurrentOrder is { Kind: SpaceOrderKind.Move }) Interlocked.Increment(ref sent);
                    bool there = s.CurrentOrder is { Kind: SpaceOrderKind.Move } o && SpaceMath.Length(o.Points[^1].X - s.Motion.Xmm, o.Points[^1].Y - s.Motion.Ymm) < 500_000 && b.Tick - hit.GetValueOrDefault(s.Id, -1000) <= 50;
                    int now = lies[s.Id] = there ? lies.GetValueOrDefault(s.Id) + 1 : 0;
                    if (s.Class.Small) Assert.True(now <= 50, $"{id} {n}, {b.Tick / 10} s: {s.Class.Name} {s.Id} lies where it was sent and is hit");
                    else if (now > 50) Interlocked.Increment(ref big);
                }
                foreach (var o in mine.Think(b.View(fight.Side))) b.Submit(o);
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
            }
        });
        Assert.True(sent > 0, "nobody was sent anywhere");
        Assert.True(big <= 60 * starts, $"{id}: the big ones lie there for {big / 10.0 / starts:F1} s a battle");
    }

    // m7-space-battle T690 (§30.3, All at once): the Collective comes to a player who lies still, What the Hand Left as it is in the table, twelve starts, straight in and round the side, and straight in while the player sends his Writ ahead to
    // look (small ships do not break them up, also when the toughest of them comes from another battle with nine tenths of its hull): 40 s after the first of its big ships has one of his in reach, at least five of its first six are there on
    // average, and one more than when each comes as fast as it can.
    // Until the noon of 2026-12-27 it was 5.5 of seven, 79 of 100, for the fleet of that morning. The fight has six big ships first since then, and the same share rounded up to whole ships is five, 83 of 100 (the Admiral). Counted that day:
    // 5.6 with the rule and 3.4 without straight in, 5.3 and 1.3 from the side, 5.7 and 3.2 with the scout. The seven of the morning came 6.0 and 5.5 from the side: since small ships are not in the way any more they are nearly together
    // without any rule
    [Theory, InlineData(AdmiralPlan.Press, false), InlineData(AdmiralPlan.Flank, false), InlineData(AdmiralPlan.Press, true)]
    public void WhoComesArrivesTogether(AdmiralPlan plan, bool scout)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "what-the-hand-left"); int me = fight.Side;
        Assert.Equal(6, fight.Fleets[1 - me].Ships.Count(s => !Real[s.Class].Small));
        double There(bool together)
        {
            int there = 0;
            Parallel.For(1, 13, k =>
            {
                ulong n = (ulong)k; var scene = fight.Scene(Design, Real, n);
                int hurt = scene.Ships.Select((s, i) => (s, i)).Where(a => Real[a.s.Class].Side != me).MaxBy(a => Real[a.s.Class].HullMilli + Real[a.s.Class].ShieldMilli).i;
                if (scout) scene = scene with { Ships = scene.Ships.SetItem(hurt, scene.Ships[hurt] with { HullMilli = Real[scene.Ships[hurt].Class].HullMilli * 9 / 10 }) };
                var b = SB.Create(scene, Real, n, false, false);
                var foe = new ComputerAdmiral(1 - me, Real.Admirals[(int)AdmiralGrade.Normal] with { AllAtOnce = together, OnlyPlan = (int)plan + 1 }, n);
                var own = b.Ships.Where(s => s.Side == me && !s.Class.Small).ToList(); var big = b.Ships.Where(s => s.Side != me && !s.Class.Small).ToList();
                var inReach = new HashSet<int>(); int first = -1;
                if (scout) b.Submit(SpaceOrder.Move(b.Ships.First(s => s.Side == me && s.Class.Small).Id, (-own.Sum(s => s.M.Xmm) / own.Count, -own.Sum(s => s.M.Ymm) / own.Count)));
                while (b.Tick < 2600 && (first < 0 || b.Tick < first + 400))
                {
                    b.Step();
                    foreach (var o in foe.Think(b.View(1 - me))) b.Submit(o);
                    foreach (var s in big) if (own.Any(o => SpaceMath.Length(o.M.Xmm - s.M.Xmm, o.M.Ymm - s.M.Ymm) < s.Class.LongReachMm)) inReach.Add(s.Id);
                    if (first < 0 && inReach.Count > 0) first = b.Tick;
                }
                Interlocked.Add(ref there, inReach.Count);
            });
            return there / 12.0;
        }
        double with = There(true), without = There(false);
        Assert.True(with >= 5 && with >= without + 1, $"{with:F1} of six there with it, {without:F1} without");
    }

    // m7-space-battle T691 (§30.3, All at once): with a slow Hauler among two Rakes nobody of the attacking Collective stands at the line or stops on the way: six starts, the player lies still. From the first second until the fight one
    // of its big ships is told its top speed, nobody flies faster than told, and from 20 s on nobody stands for 10 s. With Rakes and a Grudge alone, which are there within 15 s of one another, it stands at the line until 45 s as before;
    // and the Hand, whoever is not the attacker and a beginner get no pace. The game's enemy comes from one side as well (order 218): there each of them has a corner on its way, so one of them is told four fifths of its top speed at least,
    // and nobody stands there for 20 s, which is as long as any way may stand in a fight (order 129); and whoever is told to fly slower on the way has 5 s to do it
    [Theory, InlineData(false), InlineData(true)]
    public void NobodyStopsOnTheWayIn(bool oneSide)
    {
        for (ulong n = 1; n <= 6; n++)
        {
            var (b, until) = With(1, AdmiralPlan.Press, n, 1, oneSide: oneSide);
            var big = b.Ships.Where(s => s.Side == 1 && !s.Class.Small).ToList();
            until(10);
            Assert.All(big, s => Assert.InRange(s.CurrentOrder!.Pace, s.Class.TopSpeed * 30 / 100_000, s.Class.TopSpeed / 1000));
            Assert.Contains(big, s => s.CurrentOrder!.Pace >= s.Class.TopSpeed / 1000 * (oneSide ? 80 : 100) / 100);
            var stood = big.ToDictionary(s => s.Id, _ => 0); var told = big.ToDictionary(s => s.Id, s => (Pace: s.CurrentOrder!.Pace, At: 0));
            for (int t = 200; t < 700; t += 10)
            {
                until(t);
                foreach (var s in big) if (s.CurrentOrder is { Kind: SpaceOrderKind.Move, Pace: > 0 } o)
                {
                    stood[s.Id] = s.M.Speed * 10 < s.Class.TopSpeed ? stood[s.Id] + 1 : 0;
                    Assert.True(stood[s.Id] < (oneSide ? 20 : 10), $"start {n}: the {s.Class.Name} has stood for {stood[s.Id]} s at {t / 10} s");
                    if (o.Pace != told[s.Id].Pace) told[s.Id] = (o.Pace, t);
                    if (oneSide && t - told[s.Id].At < 50) continue; // it has just been told to fly slower
                    Assert.True(s.M.Speed <= o.Pace * 1_050L, $"start {n}, {t / 10} s: the {s.Class.Name} flies {s.M.Speed / 100_000} m/s, told {o.Pace / 100}");
                }
            }
        }
        foreach (var (side, attacker, collective) in new[] { (0, 0, Slow), (1, 0, Slow), (1, -1, Slow), (1, 1, "Rake*2+Grudge+Wasp*3") })
        {
            var (b, until) = With(side, AdmiralPlan.Press, 1, attacker, collective, oneSide);
            for (int t = 10; t <= 470; t += 20) { until(t); Assert.All(b.Ships.Where(s => s.Side == side), s => Assert.Equal(0, s.CurrentOrder?.Pace ?? 0)); }
        }
        Assert.False(Real.Admirals[(int)AdmiralGrade.Easy].AllAtOnce);
    }

    // m7-space-battle T693 (§30.3, All at once): their own scouts do not bring them into the fight before the big ones are there. River of Stone, the Collective comes round the side, ten starts, the player lies still: its last big ship has one
    // of his in reach no later than 40 s after its first (106 s at worst when the scouts flew ahead of the bend). With the fleets it had when this was measured; beside them those of the table since 2026-12-28, five big ones, the slowest a
    // Grudge: nine of the ten starts within 40 s, start 3 in 43
    [Theory, InlineData("Mandate(Sickle*3 Thresher*3)+Statute(Sickle)+Warrant", "Rake+Shiv+Wasp+Dodger*2", 400), InlineData("", "", 450)]
    public void TheirScoutsDoNotStartItAlone(string hand, string collective, int most)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "river-of-stone"); int me = fight.Side; if (hand != "") fight = fight with { Fleets = [SpaceFleet.Parse(hand), SpaceFleet.Parse(collective)], Later = [[], []] };
        Parallel.For(1, 11, k =>
        {
            ulong n = (ulong)k; var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, false);
            var foe = new ComputerAdmiral(1 - me, Real.Admirals[(int)AdmiralGrade.Normal] with { OnlyPlan = (int)AdmiralPlan.Flank + 1 }, n);
            var own = b.Ships.Where(s => s.Side == me && !s.Class.Small && !s.InDeep).ToList(); var big = b.Ships.Where(s => s.Side != me && !s.Class.Small).ToList();
            var at = new SortedDictionary<int, int>();
            while (b.Tick < 3000 && at.Count < big.Count)
            {
                b.Step();
                foreach (var o in foe.Think(b.View(1 - me))) b.Submit(o);
                foreach (var s in big) if (!at.ContainsKey(s.Id) && own.Any(o => SpaceMath.Length(o.M.Xmm - s.M.Xmm, o.M.Ymm - s.M.Ymm) < s.Class.LongReachMm)) at[s.Id] = b.Tick;
            }
            Assert.True(big.Count > 1 && at.Count == big.Count && at.Values.Max() - at.Values.Min() <= most, $"start {n}: {string.Join(", ", at.Select(a => $"{b.Ships[a.Key].Class.Name} {a.Value / 10} s"))}");
        });
    }

    // m7-space-battle T692 (§25.3, §16.12): a pace that a single ship is told belongs to the state of the battle and to its record
    [Fact]
    public void APaceIsWrittenDown()
    {
        SB Told(int pace)
        {
            var b = SB.Create(Meet("shallows", "Decree", "Rake", 1), Real, 1, false, true); b.Step();
            b.Submit(SpaceOrder.Move(1, (b.Ships[1].M.Xmm / 2, b.Ships[1].M.Ymm / 2)) with { Pace = pace }); b.Step();
            return b;
        }
        var (slow, fast) = (Told(5_000), Told(0));
        Assert.NotEqual(slow.StateHash(), fast.StateHash());
        Assert.Contains(slow.Record.Lines(), l => l.Contains("+pace5000", StringComparison.Ordinal));
        long most = 0, all = 0;
        while (slow.Tick < 600) { slow.Step(); fast.Step(); most = Math.Max(most, slow.Ships[1].M.Speed); all = Math.Max(all, fast.Ships[1].M.Speed); }
        Assert.InRange(most, 4_500_000, 5_250_000); Assert.True(all > 7_000_000, $"{all}");
        Assert.Equal(slow.Record.Lines(), SpaceRecord.Of(slow.Record.Lines()).Lines());
    }

    // m7-space-battle T646 (§31.1): a fight can leave a plan of the enemy out (column undrawn): it never draws that one there, draws the same as before whenever it would have drawn another, and still has one when
    // everything is left out; the record of the battle keeps it, and the fight has to be counted anew
    [Fact]
    public void AFightCanLeaveAPlanOut()
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "thunderheads") with { Undrawn = ImmutableArray<AdmiralPlan>.Empty };
        AdmiralPlan Draws(SpaceFight f, ulong n)
        {
            var b = SB.Create(f.Scene(Design, Real, n), Real, n, false, false); var foe = new ComputerAdmiral(1 - f.Side, AdmiralGrade.Normal, n);
            b.Step(); foe.Think(b.View(1 - f.Side)); return foe.Plan;
        }
        var free = Enumerable.Range(1, 24).Select(n => Draws(fight, (ulong)n)).ToList();
        foreach (var plan in new[] { AdmiralPlan.Press, AdmiralPlan.Flank })
        {
            Assert.Contains(plan, free);
            var without = Enumerable.Range(1, 24).Select(n => Draws(fight with { Undrawn = ImmutableArray.Create(plan) }, (ulong)n)).ToList();
            Assert.DoesNotContain(plan, without);
            Assert.All(free.Zip(without), d => Assert.True(d.First == plan || d.First == d.Second, $"{d.First} became {d.Second}"));
        }
        var none = fight with { Undrawn = Enum.GetValues<AdmiralPlan>().ToImmutableArray() };
        Assert.Equal(AdmiralPlan.Press, Draws(none, 1));
        Assert.NotEqual(fight.Print, none.Print);
        var battle = SB.Create(none.Scene(Design, Real, 1), Real, 1, false, true); battle.Step();
        Assert.Equal(none.Undrawn.ToArray(), SpaceRecord.Of(battle.Record.Lines()).Undrawn.ToArray());
        Assert.Equal(battle.Record.Lines(), SpaceRecord.Of(battle.Record.Lines()).Lines());
        // and `Charge/2` or `Charge/3`: nothing is left out, but it is another fight, and its record says so
        var rare = fight with { ChargeOneIn = 3 };
        Assert.NotEqual(fight.Print, rare.Print); Assert.NotEqual((fight with { ChargeOneIn = 2 }).Print, rare.Print);
        battle = SB.Create(rare.Scene(Design, Real, 1), Real, 1, false, true); battle.Step();
        Assert.Equal(3, battle.Scene.ChargeOneIn); Assert.Equal(3, SpaceRecord.Of(battle.Record.Lines()).ChargeOneIn); Assert.Equal(battle.Record.Lines(), SpaceRecord.Of(battle.Record.Lines()).Lines());
        Assert.Equal(3, battle.Scene.Start(2, Real).ChargeOneIn); // another start of the same fight
    }

    private const string Slow = "Rake*2+Grudge+Hauler+Wasp*3";

    private static (SB Battle, Action<int> Until) With(int side, AdmiralPlan plan, ulong n, int attacker = -1, string collective = Slow, bool oneSide = true)
    {
        var b = SB.Create(Meet("shallows", "Decree+Decree II+Statute+Warrant*2+Writ*2", collective, n) with { Attacker = attacker }, Real, n, false, false);
        var head = new ComputerAdmiral(side, Real.Admirals[(int)AdmiralGrade.Normal] with { OnlyPlan = (int)plan + 1, FromOneSide = oneSide }, n);
        return (b, tick => { while (b.Tick < tick) { b.Step(); foreach (var o in head.Think(b.View(side))) b.Submit(o); } });
    }

    // m7-space-battle T458: when they have fought for four minutes nobody dances any more: in eight even battles from 270 s after the first order to attack on, no big ship is sent to a place while a big enemy is in sight
    [Fact]
    public void AfterFourMinutesEverybodyAttacks()
    {
        int late = 0;
        Parallel.For(0, 8, k =>
        {
            ulong n = 1 + (ulong)(k / 2); int side = k % 2, since = -1, seen = 0;
            var b = SB.Create(Meet("shallows", "Decree+Decree II+Statute+Warrant*2+Writ", "Rake*2+Grudge+Hauler+Wasp*3", n), Real, n, false, false);
            var heads = new ISpaceCommander[] { side == 0 ? new ComputerAdmiral(0, AdmiralGrade.Normal, n) : new SimpleEnemy(0), side == 1 ? new ComputerAdmiral(1, AdmiralGrade.Normal, n) : new SimpleEnemy(1) };
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step();
                foreach (var o in heads[1 - side].Think(b.View(1 - side))) b.Submit(o);
                seen = b.View(side).Ships.Any(s => s.Side != side && !s.Class.Small) ? seen + 1 : 0;
                foreach (var o in heads[side].Think(b.View(side)))
                {
                    b.Submit(o);
                    if (o.Ship >= b.Ships.Count || b.Ships[o.Ship].Class.Small) continue;
                    if (since < 0 && o.Kind == SpaceOrderKind.Attack) since = b.Tick;
                    if (since < 0 || b.Tick - since < 2700 || seen < 200) continue;
                    Interlocked.Increment(ref late);
                    Assert.True(o.Kind != SpaceOrderKind.Move, $"start {n}, side {side}, {b.Tick / 10} s: the {b.Ships[o.Ship].Class.Name} is sent to a place");
                }
            }
        });
        Assert.True(late > 0, "no battle was that long");
    }

    // m7-space-battle T454: both sides are led alike: the same start turned by half a turn, ships, rocks and clouds: for the first two seconds every order is the same one, turned (later a small ship rounds a millimetre here and there)
    [Fact]
    public void BothSidesAreLedAlike()
    {
        foreach (string ground in new[] { "moon", "shallows", "belt" })
            for (ulong n = 1; n <= 2; n++)
            {
                var one = Meet(ground, "Mandate+Decree*2+Warrant*2+Writ*2", "Homeward+Rake*2+Grudge*2+Wasp*2", n); var two = Turned(one);
                var (a, b) = (SB.Create(one, Real, n, false, false), SB.Create(two, Real, n, false, false));
                ISpaceCommander[] first = Heads(n), second = Heads(n);
                while (a.Tick < 20)
                {
                    a.Step(); b.Step();
                    for (int side = 0; side < 2; side++) Assert.Equal(Told(a, first[side], side, 1), Told(b, second[side], side, -1));
                }
            }

        static ISpaceCommander[] Heads(ulong n) => new ISpaceCommander[] { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 77) };
        static string[] Told(SB b, ISpaceCommander head, int side, int sign)
        {
            var told = head.Think(b.View(side)).ToList();
            foreach (var o in told) b.Submit(o);
            return told.Select(o => $"{b.Tick} {o.Kind} {o.Ship} {o.Target} {(o.Points.IsDefaultOrEmpty ? "" : string.Join(" ", o.Points.Select(p => $"{sign * p.X},{sign * p.Y}")))}").ToArray();
        }
    }

    // m7-space-battle T455: nobody hears two errands at once, and a small ship that goes to look at something it heard is not called back for as long as that is still there
    [Fact]
    public void WhoGoesToLookIsNotCalledBack()
    {
        int looked = 0;
        for (ulong n = 1; n <= 3; n++)
        {
            var b = SB.Create(Meet("shallows", "Decree+Decree II+Statute+Warrant*2+Writ", "Rake*2+Grudge+Hauler+Wasp*3", n), Real, n, false, false);
            var heads = new ISpaceCommander[] { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 77) };
            while (b.Tick < 600)
            {
                b.Step();
                for (int side = 0; side < 2; side++)
                {
                    var v = b.View(side);
                    var told = heads[side].Think(v).Where(o => o.Kind is SpaceOrderKind.Move or SpaceOrderKind.Attack or SpaceOrderKind.Escort).ToList();
                    Assert.Equal(told.Count, told.Select(o => o.Ship).Distinct().Count());
                    foreach (var o in told)
                    {
                        if (o.Contact > 0) looked++;
                        else if (v.Ships.All(s => s.Side == side) && v.Ship(o.Ship)?.Order?.Contact is > 0 and var c) Assert.DoesNotContain(v.Contacts, x => x.Number == c);
                        b.Submit(o);
                    }
                }
            }
        }
        Assert.InRange(looked, 1, 60);
    }

    // m7-space-battle T456: who defends waits, who attacks comes: the defender's big ships line up and stay on their own side until the first shell, and the attacker never waits for them
    [Fact]
    public void WhoDefendsWaitsWhoAttacksComes()
    {
        int waits = 0;
        foreach (string ground in new[] { "shallows", "night" })
            for (ulong n = 1; n <= 6; n++)
            {
                int defender = (int)(n % 2);
                var scene = SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Parse("Decree+Decree II+Statute+Warrant*2+Writ"), SpaceFleet.Parse("Rake*2+Grudge+Hauler+Wasp*3"), 1 - defender, n, Real);
                var b = SB.Create(scene, Real, n, false, true);
                var heads = new[] { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 77) };
                var from = b.Ships.ToDictionary(s => s.Id, s => s.Motion); bool shot = false; long most = 0;
                long way = SpaceMath.Length((long)b.Ships.Where(s => s.Side == 0).Average(s => s.Motion.Xmm) - (long)b.Ships.Where(s => s.Side == 1).Average(s => s.Motion.Xmm), (long)b.Ships.Where(s => s.Side == 0).Average(s => s.Motion.Ymm) - (long)b.Ships.Where(s => s.Side == 1).Average(s => s.Motion.Ymm));
                while (b.Tick < 1200 && !shot)
                {
                    b.Step(); shot = b.DrainEvents().Any(e => e is TurnFired);
                    for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                    if (heads[defender].Plan == AdmiralPlan.StandOff && !shot) foreach (var s in b.Ships.Where(s => s.Side == defender && !s.Class.Small)) most = Math.Max(most, SpaceMath.Length(s.Motion.Xmm - from[s.Id].Xmm, s.Motion.Ymm - from[s.Id].Ymm));
                }
                Assert.True(shot, $"{ground} {n}: two minutes without a shell");
                Assert.NotEqual(AdmiralPlan.StandOff, heads[1 - defender].Plan);
                Assert.True(most * 100 <= way * 45, $"{ground} {n}: the defender went {most / 1_000_000} km out of {way / 1_000_000}");
                if (heads[defender].Plan == AdmiralPlan.StandOff) waits++;
            }
        Assert.InRange(waits, 10, 12);
    }

    // m7-space-battle T457: nobody pulls at a ship from two sides: who goes home is not called back into the line, who is guarded does not go to look at things, and no big ship is told to attack, to escort and to attack again within 10 s
    [Theory, InlineData("the-convoy"), InlineData("no-way-out")]
    public void NobodyPullsFromTwoSides(string id)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id);
        for (ulong n = 1; n <= 3; n++)
        {
            var b = SB.Create(fight.Scene(Design, Real, n), Real, n, false, false);
            var heads = new[] { SpaceFight.Enemy(b.Scene, 0, AdmiralGrade.Normal, n), SpaceFight.Enemy(b.Scene, 1, AdmiralGrade.Normal, n + 1_000_003) };
            var told = new Dictionary<int, List<(int At, SpaceOrderKind Kind)>>();
            while (b.Result == null && b.Tick < 3000)
            {
                b.Step();
                for (int side = 0; side < 2; side++)
                {
                    var v = b.View(side);
                    foreach (var o in heads[side].Think(v))
                    {
                        if (o.Kind is (SpaceOrderKind.Move or SpaceOrderKind.Attack or SpaceOrderKind.Escort) && v.Ship(o.Ship) is { Class.Small: false } s)
                        {
                            string who = $"{id} {n}, {b.Tick / 10} s, {s.Class.Name}: ";
                            Assert.False(s.Order?.Kind == SpaceOrderKind.Retreat, who + $"was going home, now {o.Kind}");
                            Assert.False(o.Contact > 0 && b.Scene.Task!.Side == side && b.Scene.Task.Ships.Contains(o.Ship), who + "guarded, and sent to look");
                            var l = told.TryGetValue(o.Ship, out var had) ? had : told[o.Ship] = new();
                            if (l.Count == 0 || l[^1].Kind != o.Kind) l.Add((b.Tick, o.Kind));
                            Assert.False(l.Count > 2 && l[^3].Kind == o.Kind && b.Tick - l[^3].At < 100 && l[^2].Kind == SpaceOrderKind.Escort, who + $"{o.Kind}, Escort, {o.Kind} within 10 s");
                        }
                        b.Submit(o);
                    }
                }
            }
        }
    }

    private static SpaceScene Turned(SpaceScene s)
    {
        static SpaceShape Round(SpaceShape r) => r with { Circles = r.Circles.Select(c => new Circle(-c.X, -c.Y, c.R)).ToImmutableArray() };
        return s with
        {
            Rocks = s.Rocks.Select(Round).ToImmutableArray(), Gas = s.Gas.Select(Round).ToImmutableArray(),
            Ships = s.Ships.Select(x => x with { X = -x.X, Y = -x.Y, Heading = SpaceMath.Wrap(x.Heading + (long)SpaceMath.HalfTurn) }).ToImmutableArray(),
        };
    }
}
