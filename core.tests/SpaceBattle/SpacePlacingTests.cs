using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The defender puts its ships down before the clock starts. rule: m7-space-battle §26 (77-ground-and-specials part F)</summary>
public class SpacePlacingTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Data = SpaceSpecials.With();
    private static readonly SpaceFleet Hand = SpaceFleet.Of("Mandate", "Writ", "Writ"), Collective = SpaceFleet.Of("Rake", "Wasp", "Wasp");
    /// <summary>As it was before order 216, when a ship put down kept a full circle free round it. What holds now: SpaceBerthTests T730.</summary>
    private static readonly SpaceData Circles = SpaceSpecials.With(p => p with { BoxPercent = 100, BerthGapM = -1 });
    private static SpaceScene On(SpaceGround g, int attacker, bool handFirst = true) => SpaceScene.Of(g, handFirst ? Hand : Collective, handFirst ? Collective : Hand, attacker, 0, Data);
    private static IEnumerable<int> Of(SpaceScene s, int side) => Enumerable.Range(0, s.Ships.Length).Where(i => Data[s.Ships[i].Class].Side == side);

    // m7-space-battle T249: in every place there is, for each side as the defender: its part is what lies behind a front a third of the way from the middle to its edge, across the way to the attackers. The middle of its fleet starts in it, the attackers do not, and there is room for every ship
    [Fact]
    public void TheDefendersThird()
    {
        foreach (var g in SpaceGround.All(Design))
            for (int attacker = 0; attacker < 2; attacker++)
                foreach (bool handFirst in new[] { true, false })
                {
                    var s = On(g, attacker, handFirst);
                    int own = 1 - attacker;
                    Assert.Equal(own, s.Places);
                    var third = s.Third!.Value;
                    var (home, foe) = own == s.FirstSide ? (g.Sides[0], g.Sides[1]) : (g.Sides[1], g.Sides[0]);
                    Assert.InRange(SpaceMath.Length(third.X, third.Y), g.RadiusMm / 3 - 2, g.RadiusMm / 3 + 2);
                    Assert.True(third.Behind(home.X, home.Y) > 0, $"{g.Id} {own}");
                    Assert.True(third.Behind(foe.X, foe.Y) < 0, $"{g.Id} {own}");
                    // the ends of the front lie on the edge
                    long ex = third.X + SpaceMath.Scale(third.HalfMm, SpaceMath.Cos(third.Heading)), ey = third.Y - SpaceMath.Scale(third.HalfMm, SpaceMath.Sin(third.Heading));
                    Assert.InRange(SpaceMath.Length(ex, ey), g.RadiusMm - 50, g.RadiusMm + 50);
                    foreach (int i in Of(s, own)) Assert.Equal(NoPlace.None, s.Why(i, s.Ships[i].X, s.Ships[i].Y, Data));
                }
        var nobody = On(SpaceGround.Load(Design, "shallows"), -1);
        Assert.Equal(-1, nobody.Places);
        Assert.Null(nobody.Third);
        Assert.Empty(nobody.Arrivals(Data));
        Assert.Equal(NoPlace.NotYours, nobody.Why(0, nobody.Ships[0].X, nobody.Ships[0].Y, Data));
    }

    // m7-space-battle T250: why a ship may not stand somewhere: in front of the front, off the field, in a rock, too near to a friend; never a ship of the attackers. A cloud is allowed. The nearest place is one where it may stand, no further than 700 m from the pointer, and the place itself when that is one
    [Fact]
    public void WhereAShipMayStand()
    {
        var Data = Circles;
        var s = On(SpaceGround.Load(Design, "shallows"), 1);
        var third = s.Third!.Value;
        int ship = Of(s, 0).First(), friend = Of(s, 0).Last(), foe = Of(s, 1).First();
        var c = Data[s.Ships[ship].Class];
        var rng = new GameRng(1);
        var seen = new HashSet<NoPlace>();
        bool cloud = false;
        int none = 0, beside = 0;
        for (int k = 0; k < 4000; k++)
        {
            var (x, y) = RandomPlace(rng, s.RadiusMm / 1000);
            var why = s.Why(ship, x, y, Data);
            seen.Add(why);
            long nearRock = s.RockCircles.Min(r => SpaceMath.Length(x - r.X, y - r.Y) - r.R), nearFriend = Of(s, 0).Where(i => i != ship).Min(i => SpaceMath.Length(x - s.Ships[i].X, y - s.Ships[i].Y));
            bool room = nearRock >= c.RockRoomMm + 100 * M && nearFriend >= 1100 * M && SpaceMath.Length(x, y) <= s.RadiusMm - c.RockRoomMm - 100 * M;
            Assert.Equal(third.Behind(x, y) >= 0 && room, why == NoPlace.None);
            if (why == NoPlace.None && s.Gas.Any(g => g.Circles.Any(q => SpaceMath.Length(x - q.X, y - q.Y) < q.R))) cloud = true;
            if (k % 40 != 0) continue;
            if (s.NearestPlace(ship, x, y, Data) is not { } near) { Assert.NotEqual(NoPlace.None, why); none++; continue; }
            Assert.Equal(NoPlace.None, s.Why(ship, near.X, near.Y, Data));
            Assert.InRange(SpaceMath.Length(near.X - x, near.Y - y), 0, 700 * M);
            if (why == NoPlace.None) Assert.Equal((x, y), near); else beside++;
        }
        Assert.Superset(new HashSet<NoPlace> { NoPlace.None, NoPlace.NotYours, NoPlace.OffTheField, NoPlace.InTheRock }, seen);
        Assert.True(none > 5 && beside > 0, $"{none} without a place, {beside} beside the pointer");
        Assert.True(cloud || s.Gas.All(g => g.Circles.All(q => third.Behind(q.X, q.Y) < q.R)));
        Assert.Equal(NoPlace.TooNear, s.Why(ship, s.Ships[friend].X + 300 * M, s.Ships[friend].Y, Data));
        Assert.Equal(NoPlace.NotYours, s.Why(foe, s.Ships[ship].X, s.Ships[ship].Y, Data));
        Assert.Null(s.NearestPlace(foe, 0, 0, Data));
        Assert.All(Enumerable.Range(0, s.Ships.Length).Where(i => i != foe && Of(s, 0).Contains(i)), i => Assert.Equal(NoPlace.None, s.Why(i, s.Ships[i].X, s.Ships[i].Y, Data)));
        Assert.Throws<ArgumentException>(() => s.Put(ship, 0, 0, 0, Data));
    }

    // m7-space-battle T390: a ship let go too near to the Mandate, or in a rock, stands on the same side of it as the pointer, no further than 700 m from it, or nowhere: then the screen can say what is in the way
    [Fact]
    public void NeverOnTheOtherSide()
    {
        var Data = Circles;
        var s = On(SpaceGround.Load(Design, "shallows"), 1);
        int big = Of(s, 0).First(), small = Of(s, 0).Last();
        Assert.Equal("Mandate", s.Ships[big].Class);
        var (at, h) = (s.Ships[big], s.Ships[big].Heading);
        // the pointer goes round the Mandate, 100 m to 1,000 m from its middle
        int stands = 0, back = 0;
        for (int far = 100; far <= 1000; far += 100)
            for (int a = 0; a < SpaceMath.Turn; a += 15 * SpaceMath.Degree)
            {
                long dx = SpaceMath.Scale(far * M, SpaceMath.Sin(h + a)), dy = SpaceMath.Scale(far * M, SpaceMath.Cos(h + a));
                var (why, friend) = s.WhyNot(small, at.X + dx, at.Y + dy, Data);
                if (why == NoPlace.TooNear) Assert.True(friend == big || Data[s.Ships[friend].Class].Side == 0 && friend != small);
                if (s.NearestPlace(small, at.X + dx, at.Y + dy, Data) is not { } p) { back++; continue; }
                stands++;
                Assert.InRange(SpaceMath.Length(p.X - at.X - dx, p.Y - at.Y - dy), 0, 700 * M);
                Assert.True(dx / 1000 * ((p.X - at.X) / 1000) + dy / 1000 * ((p.Y - at.Y) / 1000) >= 0 || Routes.Near(at.X + dx, at.Y + dy, p.X, p.Y, at.X, at.Y) >= Data["Mandate"].LengthMm / 2, $"{far} m, {a / SpaceMath.Degree} degrees");
            }
        Assert.True(stands > 40 && back > 40, $"{stands} beside the pointer, {back} times back");
        Assert.Equal((NoPlace.TooNear, big), s.WhyNot(small, at.X, at.Y, Data));
        Assert.Null(s.NearestPlace(small, at.X, at.Y, Data)); // on the Mandate itself: nowhere
        // the same with every rock behind the front, from a point well inside it
        foreach (var q in s.RockCircles.Where(q => s.Third!.Value.Behind(q.X, q.Y) > 0))
            for (int a = 0; a < SpaceMath.Turn; a += 30 * SpaceMath.Degree)
            {
                long dx = SpaceMath.Scale(q.R / 2, SpaceMath.Sin(a)), dy = SpaceMath.Scale(q.R / 2, SpaceMath.Cos(a));
                if (s.NearestPlace(small, q.X + dx, q.Y + dy, Data) is not { } p) continue;
                Assert.True(dx / 1000 * ((p.X - q.X) / 1000) + dy / 1000 * ((p.Y - q.Y) / 1000) >= 0 || Routes.Near(q.X + dx, q.Y + dy, p.X, p.Y, q.X, q.Y) >= q.R);
            }
    }

    // m7-space-battle T251: ships put down stand there when the battle starts, everybody else where they were; a small ship goes with the nearest big friend, on the side on which it was put, one sent far off stays there by itself until it is put back; moving the big ship takes nobody from it; the record starts them there again
    [Fact]
    public void TheyStartWhereTheyWerePut()
    {
        var s = On(SpaceGround.Load(Design, "shallows"), 1);
        var own = Of(s, 0).ToArray();
        int big = own[0], near = own[1], alone = own[2];
        Assert.Equal(big, s.Ships[near].Escorts);
        Assert.Equal(big, s.Ships[alone].Escorts);
        var third = s.Third!.Value;
        (long X, long Y) At(long rightM, long backM) => (third.X + SpaceMath.Scale(rightM * M, SpaceMath.Cos(third.Heading)) - SpaceMath.Scale(backM * M, SpaceMath.Sin(third.Heading)),
            third.Y - SpaceMath.Scale(rightM * M, SpaceMath.Sin(third.Heading)) - SpaceMath.Scale(backM * M, SpaceMath.Cos(third.Heading)));
        SpaceScene Put(SpaceScene to, int ship, long rightM, long backM)
        {
            var (x, y) = to.NearestPlace(ship, At(rightM, backM).X, At(rightM, backM).Y, Data)!.Value;
            return to.Put(ship, x, y, third.Heading, Data);
        }
        var put = Put(Put(Put(s, big, -3000, 2000), near, -4300, 2000), alone, 3000, 1500);
        Assert.Equal(s.Ships.Where((_, i) => !own.Contains(i)), put.Ships.Where((_, i) => !own.Contains(i)));
        Assert.Equal(big, Put(s, big, -3000, 2000).Ships[alone].Escorts);
        Assert.Equal(big, Put(put, alone, -1800, 2000).Ships[alone].Escorts);
        Assert.Equal(big, put.Ships[near].Escorts);
        Assert.InRange(put.Ships[near].Bearing / Deg, 225, 315); // to the left of its friend
        Assert.Equal(-1, put.Ships[alone].Escorts);
        var b = SB.Create(put, Data, 3, false);
        for (int i = 0; i < put.Ships.Length; i++) Assert.Equal((put.Ships[i].X, put.Ships[i].Y, put.Ships[i].Heading), (b.Ships[i].Motion.Xmm, b.Ships[i].Motion.Ymm, b.Ships[i].Motion.H));
        for (int k = 0; k < 300; k++) b.Step();
        Assert.True(Away(b.Ships[alone].Motion, put.Ships[alone].X, put.Ships[alone].Y) < 50 * M);
        Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
    }

    // m7-space-battle T252: before the clock starts the defender knows where the attackers came in and how big they are, and nothing else
    [Fact]
    public void WhatTheDefenderSees()
    {
        var s = On(SpaceGround.Load(Design, "shallows"), 0);
        var seen = s.Arrivals(Data);
        var foes = Of(s, 0).Select(i => s.Ships[i]).ToArray();
        Assert.Equal(foes.Select(f => (f.X, f.Y)), seen.Select(a => (a.X, a.Y)));
        Assert.Equal(new[] { ContactSize.Large, ContactSize.Small, ContactSize.Small }, seen.Select(a => a.Size));
    }
}
