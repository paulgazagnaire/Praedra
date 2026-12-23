using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;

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
        for (int t = 1; t <= 1500; t++)
        {
            b.Step();
            // on the way in, engines dark, the nose comes round to the target before the guns reach it
            if (Away(hand.Motion, enemy.Motion) < hand.Class.LongReachMm) { Assert.Equal(0, hand.Thrust.Main); Assert.InRange(NoseOff(hand, enemy), 0, 3); }
        }
        Assert.Equal(0, hand.Motion.Speed);
        Assert.InRange(Away(hand.Motion, enemy.Motion), 2050 * M, 2150 * M);

        // T47: the Rake comes to 1.5 km; the Mandate backs away with its bow on it
        b.Submit(SpaceOrder.Move(1, (0, hand.Motion.Ymm + 1500 * M)));
        long nearest = long.MaxValue;
        for (int t = 1; t <= 1200; t++) { b.Step(); nearest = Math.Min(nearest, Away(hand.Motion, enemy.Motion)); Assert.InRange(NoseOff(hand, enemy), 0, 10); }
        Assert.True(nearest < 1700 * M);
        Assert.InRange(Away(hand.Motion, enemy.Motion), 1630 * M, 2333 * M);
        Assert.InRange(NoseOff(hand, enemy), 0, 1);
    }

    // m7-space-battle T48
    [Fact]
    public void TheRakeGlidesPastWithItsFlankOut()
    {
        var b = In(Open, new SpaceStart("Mandate", 0, -1 * Km, 0), new SpaceStart("Rake", 500 * M, 5 * Km + 500 * M, 180 * Deg));
        SpaceShip target = b.Ships[0], rake = b.Ships[1];
        b.Submit(SpaceOrder.Attack(1, 0));
        long nearest = long.MaxValue;
        int inRange = 0, flank = 0, fast = 0, passes = 0;
        bool inside = false, behind = false;
        for (int t = 1; t <= 3000; t++)
        {
            b.Step();
            var m = rake.Motion;
            long d = Away(m, target.Motion);
            bool past = (Int128)(target.Motion.Xmm - m.Xmm) * m.VX + (Int128)(target.Motion.Ymm - m.Ymm) * m.VY < 0;
            if (passes == 0 && d < 4000 * M && !past && !behind) Assert.Equal(0, rake.Thrust.Main); // engines dark on the way in
            if (past && d < 2400 * M) behind = true;
            if (d < rake.Class.GoodRangeMm)
            {
                inside = true; nearest = Math.Min(nearest, d); inRange++;
                if (Off(NoseOff(rake, target) * Deg, 90 * Deg) <= 45 * Deg) flank++;
                if (m.Speed > rake.Class.TopSpeed / 2) fast++;
            }
            else if (inside) { inside = false; passes++; Assert.InRange(nearest, 1400 * M, 2250 * M); nearest = long.MaxValue; }
        }
        Assert.True(passes >= 2, $"{passes} passes in five minutes"); // it comes back
        Assert.True(flank * 100 >= 80 * inRange, $"flank {flank} of {inRange}");
        Assert.True(fast * 100 >= 80 * inRange, $"fast {fast} of {inRange}");
    }

    // m7-space-battle T49: told apart by the way they move, among the rocks of the first scene
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Writ", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    public void ToldApartByTheWayTheyMove(string name, string target)
    {
        var c = Sheet[name];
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
                if (c.SideOn ? off > 45 && s.Motion.Speed > c.TopSpeed / 2 : off <= 20) asItShould++;
            }
        }
        Assert.True(inReach > 50 * 300, $"{inReach} ticks in range");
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
