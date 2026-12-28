using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The two attack flights, without guns and with everybody seen. rule: m7-space-battle §10</summary>
public class SpaceAttackTests
{
    private static int NoseOff(SpaceShip s, SpaceShip t) => Off(s.Motion.H, SpaceMath.Direction(t.Motion.Xmm - s.Motion.Xmm, t.Motion.Ymm - s.Motion.Ymm)) / Deg;

    // m7-space-battle T46, T47
    [Fact]
    public void TheMandateSlidesInNoseOnAndBacksOff()
    {
        var b = In(Open, new SpaceStart("Mandate", 0, -3 * Km, 40 * Deg), new SpaceStart("Rake", 0, 3 * Km, 90 * Deg));
        SpaceShip hand = b.Ships[0], enemy = b.Ships[1];
        b.Submit(SpaceOrder.Attack(0, 1));
        int off = 0, slow = 0, longest = 0;
        long near = long.MaxValue;
        for (int t = 1; t <= 1500; t++)
        {
            b.Step();
            // on the way in the nose comes round to the target before the guns reach it; from there on it never comes to rest (T79), first inwards, then to and fro
            if (Away(hand.Motion, enemy.Motion) < hand.Class.LongReachMm) { off = Math.Max(off, NoseOff(hand, enemy)); slow = hand.Motion.Speed * 10 < hand.Class.TopSpeed ? slow + 1 : 0; longest = Math.Max(longest, slow); near = Math.Min(near, Away(hand.Motion, enemy.Motion)); }
        }
        Assert.InRange(off, 0, 3);
        Assert.InRange(longest, 0, 100);
        Assert.InRange(near, 1180 * M, 1400 * M); // pressed on to about 55% of good range
    }

    // m7-space-battle T47: with a back-off limit of 70% the Rake comes to 1.5 km; the Mandate backs away with its bow on it
    [Fact]
    public void TheMandateBacksAwayWithItsBowOnTheTarget()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(new SpaceStart("Mandate", 0, -3 * Km, 40 * Deg), new SpaceStart("Rake", 0, 3 * Km, 90 * Deg)) }, SpaceFights.With(p => p with { BackOffPercent = 70, Guns = false, Fog = false }), 1);
        SpaceShip hand = b.Ships[0], enemy = b.Ships[1];
        b.Submit(SpaceOrder.Attack(0, 1));
        for (int t = 1; t <= 1500; t++) b.Step();
        b.Submit(SpaceOrder.Move(1, (0, hand.Motion.Ymm + 1500 * M)));
        long nearest = long.MaxValue;
        for (int t = 1; t <= 1200; t++) { b.Step(); nearest = Math.Min(nearest, Away(hand.Motion, enemy.Motion)); Assert.InRange(NoseOff(hand, enemy), 0, 10); }
        Assert.True(nearest < 1700 * M);
        Assert.InRange(Away(hand.Motion, enemy.Motion), 1500 * M, 2333 * M);
        Assert.InRange(NoseOff(hand, enemy), 0, 1);
    }

    // m7-space-battle T66: a bow-on ship does not park. The duel of the first scene from 20 starts close to each other, three minutes from good range on: a Rake
    // that goes round at 2 km is faster than the Mandate can turn, so how long it stays before the bow is chance. That the bow always follows it is not
    [Fact]
    public void TheMandatePressesOnWithItsBowOnTheTarget()
    {
        var old = SpaceFights.OldHulls(Sheet); // these twenty starts say 90 to 98 by chance (T744): they keep the hulls they were chosen with
        var all = Enumerable.Range(0, 20).AsParallel().Select(n => PressesOn(n * 5 * M, old)).ToList();
        int beside = all.Sum(x => x.Beside), after = all.Sum(x => x.After);
        Assert.True(after * 100 >= 95 * beside, $"{after} of {beside} ticks");
    }

    // m7-space-battle T744: the same mark for the hulls of today, from eight times as many starts
    [Fact]
    public void TheMandatePressesOnWithTheHullsOfToday()
    {
        var all = Enumerable.Range(0, 160).AsParallel().Select(n => PressesOn(n * 5 * M, Sheet)).ToList();
        int beside = all.Sum(x => x.Beside), after = all.Sum(x => x.After);
        Assert.True(after * 100 >= 95 * beside, $"{after} of {beside} ticks");
    }

    /// <summary>The ticks with the target more than 45 degrees off the bow, and those of them in which the bow swings after it at nine tenths of its fastest at least.</summary>
    private static (int Beside, int After) PressesOn(long shift, SpaceData data)
    {
        var b = SB.Create(First with { Ships = First.Ships.Select((s, i) => s with { X = s.X + (i < 2 ? shift : -shift) }).ToImmutableArray() }, data, 1);
        foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
        SpaceShip hand = b.Ships[0], enemy = b.Ships[2];
        while (Away(hand.Motion, enemy.Motion) >= hand.Class.GoodRangeMm) { b.Step(); Assert.True(b.Tick < 2000); } // the Rake keeps off as far as its long guns reach (§10.11): 91 to 158 s, before 69 to 102
        int still = 0, beside = 0, after = 0;
        long flown = 0;
        for (int t = 0; t < 1800; t++)
        {
            b.Step();
            long v = hand.Motion.Speed;
            flown += v / 1000;
            if (v < 500_000) still++; // 5 m/s
            if (NoseOff(hand, enemy) <= 45) continue;
            beside++;
            int to = SpaceMath.Delta(hand.Motion.H, SpaceMath.Direction(enemy.Motion.Xmm - hand.Motion.Xmm, enemy.Motion.Ymm - hand.Motion.Ymm));
            if (Math.Sign(to) == Math.Sign(hand.Motion.W) && Math.Abs(hand.Motion.W) * 10L >= hand.Class.SwingRate * 9L) after++;
        }
        Assert.InRange(still, 0, 1800 * 25 / 100);
        Assert.InRange(flown, 2500 * M, 8000 * M);
        return (beside, after);
    }

    // m7-space-battle T48: glide, burn round, glide. Without rocks, the three minutes after the first pass begins
    [Theory]
    [InlineData("Rake", "Mandate", 0)]
    [InlineData("Rake", "Mandate", 130)]
    [InlineData("Wasp", "Writ", 0)]
    [InlineData("Wasp", "Writ", 130)]
    public void ASideOnShipGoesRoundItsTargetAndNeverStops(string name, string target, int from)
    {
        var b = In(Open, new SpaceStart(target, 0, 0, 0), new SpaceStart(name, SpaceMath.Scale(6 * Km, SpaceMath.Sin(from * Deg)), SpaceMath.Scale(6 * Km, SpaceMath.Cos(from * Deg)), (from + 180) * Deg));
        SpaceShip still = b.Ships[0], ship = b.Ships[1];
        b.Submit(SpaceOrder.Attack(1, 0));
        while (Away(ship.Motion, still.Motion) >= ship.Class.GoodRangeMm) { b.Step(); Assert.True(b.Tick < 1000); }
        int dark = 0, flank = 0, glides = 0, last = SpaceMath.Direction(ship.Motion.Xmm, ship.Motion.Ymm);
        long round = 0;
        bool gliding = false;
        for (int t = 1; t <= 1800; t++)
        {
            b.Step();
            Assert.True(ship.Motion.Speed * 100 >= ship.Class.TopSpeed * 30L, $"{ship.Motion.Speed * 100 / ship.Class.TopSpeed}% of top speed at tick {b.Tick}");
            Assert.InRange(Away(ship.Motion, still.Motion), 1350 * M, 2800 * M);
            bool off = ship.Thrust is { Main: 0, Jet: 0 };
            if (off) dark++;
            if (off && !gliding) glides++;
            gliding = off;
            if (Off(NoseOff(ship, still) * Deg, 90 * Deg) <= 45 * Deg) flank++;
            int at = SpaceMath.Direction(ship.Motion.Xmm, ship.Motion.Ymm);
            round += SpaceMath.Delta(last, at);
            last = at;
        }
        Assert.True(dark * 100 >= 40 * 1800, $"dark {dark} of 1800");
        Assert.True(flank * 100 >= 85 * 1800, $"flank {flank} of 1800");
        Assert.True(Math.Abs(round) >= 360L * Deg, $"{Math.Abs(round) / Deg} degrees round it");
        Assert.True(glides >= 3, $"{glides} glides");
    }

    // m7-space-battle T171: a side-on ship under way among rocks, its target within reach and in plain sight: it does not look for a better place first, it turns and fires
    [Theory]
    [InlineData("Statute", "Rake")]
    [InlineData("Rake", "Mandate")]
    public void WhoCanFireTurnsAndFires(string name, string target)
    {
        var scene = SpaceRuns.Free(Scene("three-rocks"));
        var late = new List<string>();
        int most = 0, all = 0;
        for (int n = 1; n <= 40; n++)
        {
            var rng = new GameRng((ulong)n);
            var c = Harmless[name];
            var (tx, ty) = RandomPlace(rng, 4000);
            long away = rng.NextInt(1500, (int)(c.LongReachMm * 85 / 100 / M));
            int to = rng.NextInt(0, 359) * Deg, nose = rng.NextInt(0, 359);
            long x = tx + SpaceMath.Scale(away * M, SpaceMath.Sin(to)), y = ty + SpaceMath.Scale(away * M, SpaceMath.Cos(to));
            if (!Routes.Clear(x, y, tx, ty, scene.RockCircles) || scene.RockCircles.Any(r => Math.Min(SpaceMath.Length(x - r.X, y - r.Y), SpaceMath.Length(tx - r.X, ty - r.Y)) < r.R + 600 * M)) continue;
            var b = Fight(Harmless, (ulong)n, scene, At(name, x / M, y / M, nose), At(target, tx / M, ty / M, rng.NextInt(0, 359)));
            int way = rng.NextInt(0, 359) * Deg;
            (b.Ships[0].M.VX, b.Ships[0].M.VY) = (SpaceMath.Scale(c.TopSpeed / 2, SpaceMath.Sin(way)), SpaceMath.Scale(c.TopSpeed / 2, SpaceMath.Cos(way)));
            b.Submit(SpaceOrder.Attack(0, 1));
            int first = -1;
            while (first < 0 && b.Tick < 1200) { b.Step(); if (b.DrainEvents().OfType<TurnFired>().Any(e => e.Ship == 0 && e.Gun == GunKind.Heavy)) first = b.Tick; }
            all++; most = Math.Max(most, first < 0 ? 1200 : first);
            // the nearer flank is a quarter turn away at most
            if (first < 0 || first > c.QuarterTicks + 100) late.Add($"{n}: {(first < 0 ? "never" : $"{first / 10} s")}, {away} m, nose {nose}");
        }
        Assert.True(all >= 15 && late.Count == 0, $"{late.Count} of {all} later than {Harmless[name].QuarterTicks / 10 + 10} s, the last after {most / 10} s: {string.Join("; ", late.Take(8))}");
    }

    // m7-space-battle T172: a side-on ship that goes for a target which flies to and fro among the rocks does not jump to its other side and back within a minute, but in half of the attacks once
    [Theory]
    [InlineData("Statute", "Rake")]
    [InlineData("Rake", "Mandate")]
    public void ItKeepsItsTargetOnOneSide(string name, string target)
    {
        int jumps = 0, turns = 0;
        const int Attacks = 48;
        Parallel.For(0, Attacks, k =>
        {
            int v = k % 12, r = k / 12;
            var b = Fight(Harmless, (ulong)k, SpaceRuns.Free(Scene("three-rocks")), At(name, -1500 + v * 250 + r * 40, -5000 - r * 55, v * 30 + r * 7), At(target, 1500 - v * 250, 4500, 180));
            b.Submit(SpaceOrder.Attack(0, 1));
            b.Submit(SpaceOrder.Move(1, (2000 * M, 1000 * M), (-2000 * M, -1000 * M), (1000 * M, -3000 * M), (0, 4000 * M), (2000 * M, 1000 * M)));
            for (int t = 0, side = 0, since = -600; t < 3600; t++)
            {
                b.Step();
                int now = b.Ships[0].Attack.PassSide;
                if (now == 0 || now == side) continue;
                if (side != 0) { Interlocked.Increment(ref turns); if (t - since < 600) Interlocked.Increment(ref jumps); }
                (side, since) = (now, t);
            }
        });
        Assert.True(jumps * 2 <= Attacks, $"{jumps} jumps within a minute, of {turns} in {Attacks} attacks of 6 minutes");
    }

    // m7-space-battle T64: the duel of the first scene. A Wasp that has run out too far turns straight round and is slow for a second or two, but does not lie there
    [Fact]
    public void InTheDuelNoSideOnShipComesToAStop()
    {
        var b = SB.Create(First, Sheet, 1);
        foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
        var met = new bool[4];
        while (b.Tick < 1800)
        {
            b.Step();
            foreach (var s in b.Ships.Where(s => s.Class.SideOn))
            {
                met[s.Id] |= Away(s.Motion, b.Ships[s.CurrentOrder!.Target].Motion) < s.Class.GoodRangeMm;
                if (met[s.Id]) Assert.True(s.Motion.Speed * 100 >= s.Class.TopSpeed * 10L, $"{s.Class.Name} {s.Motion.Speed * 100 / s.Class.TopSpeed}% of top speed at tick {b.Tick}");
            }
        }
        Assert.True(met[2] && met[3]);
    }

    // m7-space-battle T472: the same duel from 120 starts. From its first pass on a side-on ship is slower than 10% of its top speed for 1.4 s a duel at most, the Rake and the Wasp together: a small
    // ship does not fly into the big enemy beside its target, where it would have to stop (2.5 s before, 1.1 now)
    [Fact]
    public void InManyDuelsASideOnShipSeldomComesToAStop()
    {
        const int Duels = 120;
        int slow = 0, worst = 0;
        Parallel.For(1, Duels + 1, k =>
        {
            var b = SB.Create(First.Start((ulong)k, Sheet), Sheet, (ulong)k);
            foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
            var met = new bool[4];
            int ticks = 0;
            while (b.Tick < 1800)
            {
                b.Step();
                foreach (var s in b.Ships.Where(s => s.Class.SideOn))
                {
                    met[s.Id] |= Away(s.Motion, b.Ships[s.CurrentOrder!.Target].Motion) < s.Class.GoodRangeMm;
                    if (met[s.Id] && s.Motion.Speed * 100 < s.Class.TopSpeed * 10L) ticks++;
                }
            }
            Interlocked.Add(ref slow, ticks);
            for (int w = worst; ticks > w && Interlocked.CompareExchange(ref worst, ticks, w) != w; w = worst) { }
        });
        Assert.True(slow <= 14 * Duels, $"{slow / 10.0 / Duels:F1} s a duel, {worst / 10.0} s in the worst");
    }

    // m7-space-battle T622 (§10.7, order 174): the same duel from 80 other starts than those the rule was made with. From its first pass on the Writ and the Wasp hardly ever lie still without an order to:
    // slower than a tenth of their top speed for longer than a second at most 14 times in all 80 duels (3 to 12 over eleven times eighty starts, 10 here; without the rule 79), and 0.6 s a duel
    // together (0.17 to 0.57, 0.44 here; 2.2 without). Not never: about once in a hundred duels the two lock one another up for five to fourteen seconds
    [Fact]
    public void UnderFireNoSmallShipLiesStill()
    {
        const int Duels = 80, From = 201;
        var stands = new System.Collections.Concurrent.ConcurrentBag<(int Start, string Ship, int At, int Ticks)>();
        int slow = 0;
        Parallel.For(From, From + Duels, k =>
        {
            var b = SB.Create(First.Start((ulong)k, Sheet), Sheet, (ulong)k);
            foreach (var (s, t) in new[] { (0, 2), (1, 3), (2, 0), (3, 1) }) b.Submit(SpaceOrder.Attack(s, t));
            var met = new bool[4];
            var still = new int[4];
            while (b.Tick < 1800)
            {
                b.Step();
                foreach (var s in b.Ships.Where(s => s.Class.Small))
                {
                    met[s.Id] |= Away(s.Motion, b.Ships[s.CurrentOrder!.Target].Motion) < s.Class.GoodRangeMm;
                    bool stands1 = met[s.Id] && s.Motion.Speed * 100 < s.Class.TopSpeed * 10L;
                    if (stands1) { still[s.Id]++; Interlocked.Increment(ref slow); }
                    if ((!stands1 || b.Tick == 1800) && still[s.Id] > 0)
                    {
                        if (still[s.Id] > 10) stands.Add((k, s.Class.Name, b.Tick - still[s.Id], still[s.Id]));
                        still[s.Id] = 0;
                    }
                }
            }
        });
        string all = string.Join(", ", stands.OrderBy(x => (x.Start, x.At)).Select(x => $"start {x.Start} {x.Ship} at tick {x.At} for {x.Ticks / 10.0} s"));
        Assert.True(stands.Count <= 14, $"{stands.Count} stands: {all}");
        Assert.True(slow <= 6 * Duels, $"{slow / 10.0 / Duels:F2} s a duel; {all}");
    }

    // m7-space-battle T623 (§7.5, §10.7, order 174): a Wasp and a Writ that hunt each other fly head on, from twelve places side by side. Each knows that the other one brakes as well before they
    // come too near, so there is a way past and neither falls below a tenth of its top speed for longer than a second. With `SmallStandTicks` 0 they stop before one another
    [Fact]
    public void TwoSmallShipsThatFlyAtOneAnotherDoNotStop()
    {
        int[] Longest(SpaceData data) => Enumerable.Range(0, 12).AsParallel().AsOrdered().Select(i =>
        {
            var b = SB.Create(Open with { Ships = ImmutableArray.Create(new SpaceStart("Writ", 0, -4 * Km, 0), new SpaceStart("Wasp", (i - 6) * 100_000, 4 * Km, 180 * Deg)) }, data, 1, true);
            b.Submit(SpaceOrder.Attack(0, 1));
            b.Submit(SpaceOrder.Attack(1, 0));
            var still = new int[2];
            int longest = 0;
            bool met = false;
            while (b.Tick < 1800)
            {
                b.Step();
                met |= Away(b.Ships[0].Motion, b.Ships[1].Motion) < b.Ships[1].Class.GoodRangeMm;
                foreach (var s in b.Ships) longest = Math.Max(longest, still[s.Id] = met && s.Motion.Speed * 100 < s.Class.TopSpeed * 10L ? still[s.Id] + 1 : 0);
            }
            Assert.True(met);
            return longest;
        }).ToArray();
        var now = Longest(Sheet);
        var before = Longest(SpaceFights.With(p => p with { Fog = false, Guns = false, GoInShieldPercent = 100, SmallStandTicks = 0 }));
        Assert.True(now.Max() <= 10, $"ticks almost at rest: {string.Join(" ", now)}, before: {string.Join(" ", before)}");
        Assert.True(before.Max() >= 15, $"without the rule: {string.Join(" ", before)}");
    }

    // m7-space-battle T49: told apart by the way they move, among the rocks of the first scene. A small ship flies at its target, breaks off and comes in again
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Writ", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    public void ToldApartByTheWayTheyMove(string name, string target)
    {
        var c = Sheet[name];
        bool small = name == "Writ";
        var rng = new GameRng(51);
        int inReach = 0, asItShould = 0;
        for (int k = 0; k < 50; k++)
        {
            var (x, y) = Free(rng, c, (0, 0), 3 * Km);
            var b = In(First, new SpaceStart(name, x, y, rng.NextInt(0, 359) * Deg), new SpaceStart(target, 0, 0, rng.NextInt(0, 359) * Deg));
            b.Submit(SpaceOrder.Attack(0, 1));
            for (int t = 1; t <= 1800; t++)
            {
                b.Step();
                var s = b.Ships[0];
                if (Away(s.Motion, b.Ships[1].Motion) > c.GoodRangeMm) continue;
                inReach++;
                int off = NoseOff(s, b.Ships[1]);
                if (c.SideOn ? off > 45 && s.Motion.Speed > c.TopSpeed / 2 : small ? s.Motion.Speed > c.TopSpeed / 2 : off <= 20) asItShould++;
            }
        }
        Assert.True(inReach > 50 * (small ? 150 : 300), $"{inReach} ticks in range");
        Assert.True(asItShould * 100 >= 80 * inReach, $"{asItShould * 100 / inReach}% of {inReach} ticks");
    }

    private static (long X, long Y) Free(GameRng rng, SpaceClass c, (long X, long Y) from, long least)
    {
        while (true)
        {
            var p = RandomPlace(rng, 6500);
            if (SpaceMath.Length(p.X - from.X, p.Y - from.Y) >= least && !First.RockCircles.Any(r => SpaceMath.Length(p.X - r.X, p.Y - r.Y) < r.R + c.RockRoomMm + 5 * M)) return p;
        }
    }
}
