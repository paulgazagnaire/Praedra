using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>What the straight line of a shell strikes, and who stands before a gun. rule: m7-space-battle §12 (order 162)</summary>
public class SpaceBoxesTests
{
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private const int TickMm = 110_000; // a heavy shell in one tick

    private static bool Inside(SpaceShip s, double x, double y, double air)
    {
        double h = s.M.H * Math.PI / 180e6, dx = x - s.M.Xmm, dy = y - s.M.Ymm;
        return Math.Abs(dx * Math.Sin(h) + dy * Math.Cos(h)) <= s.Class.BoxLengthMm / 2.0 + air && Math.Abs(dx * Math.Cos(h) - dy * Math.Sin(h)) <= s.Class.BoxWidthMm / 2.0 + air;
    }

    // m7-space-battle T562: 2,000 lines past four ships as they lie, in steps of one tick: the line strikes the hull in which it is first when it is looked at metre by metre, at that place, and
    // nobody when it is in none. Lines that only graze a hull by less than 2 m are left out
    [Fact]
    public void ALineStrikesTheFirstHullOnItsWay()
    {
        var b = Fight(Real, 1, Open, At("Mandate", 0, 0, 30), At("Writ", 900, 1500, 200), At("Rake", -1200, 900, 75), At("Edict", 300, -2600, 300));
        var boxes = new Boxes(b.Ships.Count); boxes.Fill(b.Ships);
        var rng = new GameRng(7); int struck = 0, passed = 0;
        for (int n = 0; n < 2000; n++)
        {
            long x = rng.NextInt(-5000, 5000) * 1000L, y = rng.NextInt(-5000, 5000) * 1000L, tx = rng.NextInt(-3000, 3000) * 1000L, ty = rng.NextInt(-3500, 3000) * 1000L, far = Math.Max(1, SpaceMath.Length(tx - x, ty - y));
            if (b.Ships.Any(s => Inside(s, x, y, 2000))) continue;
            long vx = (tx - x) * TickMm / far, vy = (ty - y) * TickMm / far;
            int looked = -1; bool grazes = false; double at = 0;
            for (int m = 1; m <= 8800 && looked < 0; m++)
            {
                double px = x + vx * (m * 1000.0 / TickMm), py = y + vy * (m * 1000.0 / TickMm);
                looked = b.Ships.FirstOrDefault(s => Inside(s, px, py, -2000))?.Id ?? -1; at = m * 1000.0;
                grazes |= looked < 0 && b.Ships.Any(s => Inside(s, px, py, 2000) && !Inside(s, px + vx * 0.05, py + vy * 0.05, -2000));
            }
            if (grazes) continue;
            var met = Met.Nobody; int tick = 0;
            for (; tick < 80 && met.Unit < 0; tick++) met = boxes.First(x + vx * tick, y + vy * tick, x + vx * (tick + 1), y + vy * (tick + 1), []);
            Assert.Equal(looked, met.Unit);
            if (looked < 0) { passed++; continue; }
            struck++;
            Assert.InRange((tick - 1 + met.Part / 1e6) * TickMm, at - 60_000, at + 1000); // 2 m deep into the hull is up to 60 m along it for a flat line
            var s = b.Ships[looked]; var (hx, hy) = Sight.OnTarget(s.Class, s.M, met.Along);
            Assert.True(Math.Abs(met.Along) >= 499 || Math.Abs(met.Across) >= 499, $"{met} is not at the edge of the hull");
            Assert.InRange(SpaceMath.Length(hx - (x + vx * (tick - 1) + vx * met.Part / 1_000_000), hy - (y + vy * (tick - 1) + vy * met.Part / 1_000_000)), 0, s.Class.BoxWidthMm / 2 + s.Class.BoxLengthMm / 500 + 2000);
        }
        Assert.True(struck > 400 && passed > 100, $"{struck} struck, {passed} passed");
    }

    // m7-space-battle T738 (§6.1, order 217): every gun aims at the ship one sees. A ship of any class lies still with its side to a gunner who makes no mistake: each shell of his heavy and pulse guns crosses the drawn hull within three
    // tenths of its length from the middle, and strikes it
    [Fact]
    public void EveryGunAimsAtTheShipThatIsDrawn()
    {
        var steady = With(p => p with { Fog = false, DamagePercent = 0, AimErrorMilliDegrees = 0, PulseAimErrorMilliDegrees = 0 }); var guns = new SortedDictionary<(int, GunKind), int>();
        foreach (var c in Real.Classes.Where(c => c.Fighter == null).OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            var b = Fight(steady, 1, Open, At(c.Name, 0, 2200, 90), At(c.Side == 0 ? "Rake" : "Mandate", 0, 0, 0)); var all = Nailed(b, 200); var shells = all.OfType<TurnFired>().Where(f => f.Ship == 1).SelectMany(f => f.Ways.Select(w => (f.Gun, Way: w))).ToList();
            foreach (var (gun, w) in shells)
            {
                Assert.InRange((w.X + (b.Ships[0].M.Ymm - w.Y) * (double)w.VX / w.VY - b.Ships[0].M.Xmm) / M, c.LengthMm / M * -0.195 - 5, c.LengthMm / M * 0.195 + 5);
                guns[(c.Side, gun)] = guns.GetValueOrDefault((c.Side, gun)) + 1;
            }
            Assert.InRange(all.OfType<TurnLanded>().Where(l => l.Target == 0).Sum(l => l.Strikes.Length), shells.Count - 40, shells.Count); // the last of them are still on their way
        }
        foreach (int side in new[] { 0, 1 }) foreach (var gun in new[] { GunKind.Heavy, GunKind.Pulse }) Assert.True(guns.GetValueOrDefault((side, gun)) > 50, $"{side} {gun}: {string.Join(" ", guns)}");
    }

    // m7-space-battle T738: a rock hides the whole ship that is drawn, and not the ends of the hull of 100: nobody fires, for there is nothing to be seen; with the rock out of the way he does
    [Fact]
    public void NobodyFiresAtAnEndThatIsNotDrawn()
    {
        var harmless = With(p => p with { Fog = false, DamagePercent = 0, HoldsBeforeRocks = false }); // the turret itself must see that it has nothing to aim at, not the rule that spares a rock
        foreach (int aside in new[] { 0, 4000 })
        {
            var b = Fight(harmless, 1, Open with { Rocks = [new SpaceShape(1, "medium", [new Circle(aside * M, 1100 * M, 265 * M)])] }, At("Mandate", 0, 0, 0), At("Barricade", 0, 2200, 90)); var (by, at) = (b.Ships[0], b.Ships[1]);
            bool Seen(SpaceTurret t, Func<int, (long X, long Y)> place) => Sight.HullPoints.Any(k => place(k) is var p && b.Scene.Open(by.M.Xmm + t.OutAcrossMm, by.M.Ymm + t.OutAlongMm, by.Class.OverStoneMm, p.X, p.Y, at.Class.OverStoneMm));
            Assert.Equal(aside > 0, by.Class.Turrets.Any(t => Seen(t, k => Sight.OnTarget(at.Class, at.M, k)))); Assert.True(by.Class.Turrets.Count(t => Seen(t, k => Sight.OnHull(at.Class, at.M, k))) > 4);
            Assert.Equal(aside > 0, Nailed(b, 200).OfType<TurnFired>().Any(f => f.Ship == 0));
        }
    }

    // m7-space-battle T734 (§6.1, order 217): what strikes a ship is what one sees. Ships are drawn at 65 of 100: a shell that crosses any class at 30 of 100 of its true length or width from its middle strikes it, one at 35 flies by,
    // before the bow, behind the stern and on both sides; a squadron is as big as it was. The place it is shot at, and the turrets that fire, lie on the drawn ship too
    [Fact]
    public void WhatStrikesAShipIsWhatIsDrawn()
    {
        Assert.Equal(65, Real.Params.BoxPercent);
        foreach (var c in Real.Classes.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            var one = new SpaceShip { Id = 0, Class = c, M = new Motion { H = 30 * SpaceMath.Degree } }; var boxes = new Boxes(1); boxes.Fill([one]); bool craft = c.Fighter != null;
            for (int side = 0; side < 4; side++)
                foreach (int share in new[] { 300, 350, 480 })
                {
                    long sin = SpaceMath.Sin(one.M.H), cos = SpaceMath.Cos(one.M.H), off = (side < 2 ? c.LengthMm : c.WidthMm) * (long)share / 1000 * (side % 2 == 0 ? 1 : -1), from = -3_000_000, to = 3_000_000;
                    var (a, b) = side < 2 ? (At(off, from), At(off, to)) : (At(from, off), At(to, off)); // over the bow or the stern from side to side; along one side from stern to bow
                    Assert.True(boxes.First(a.X, a.Y, b.X, b.Y, []).Unit >= 0 == (craft || share == 300), $"{c.Name}: a shell at {share} of 1000, side {side}");
                    (long X, long Y) At(long along, long across) => (SpaceMath.Scale(along, sin) + SpaceMath.Scale(across, cos), SpaceMath.Scale(along, cos) - SpaceMath.Scale(across, sin));
                }
            var (x, y) = Sight.OnTarget(c, one.M, 500); Assert.InRange(SpaceMath.Length(x, y), c.LengthMm * (craft ? 100L : 65L) / 200 - 1000, c.LengthMm * (craft ? 100L : 65L) / 200 + 1000);
            Assert.All(c.Turrets, t => Assert.Equal((t.AlongMm * (craft ? 100L : 65L) / 100, t.AcrossMm * (craft ? 100L : 65L) / 100), ((long)t.OutAlongMm, (long)t.OutAcrossMm)));
        }
    }

    // m7-space-battle T563: a ship that flies across the line of a shell is struck where it is when the shell gets there: one aimed at where it will be strikes it, one aimed at where it is flies past its stern;
    // whoever is named as over or under the shooter is not struck
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShipThatMovesIsStruckWhereItIs(bool ahead)
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Writ", -1500, 0, 90), At("Rake", 0, 6000, 0));
        b.Submit(SpaceOrder.Move(0, (4000 * M, 0))); while (b.Ships[0].M.Xmm < -200 * M) b.Step();
        var s = b.Ships[0]; long speed = s.M.VX / 1000, fromY = -5000 * M; int ticks = (int)(-fromY / TickMm);
        long aim = s.M.Xmm + (ahead ? speed * ticks : 0), startX = aim; var met = Met.Nobody; var boxes = new Boxes(2);
        Assert.True(speed * ticks > s.Class.LengthMm * 6 / 10, "the test needs a ship that is gone by then");
        for (int k = 0; k < ticks + 5 && met.Unit < 0; k++) { b.Step(); boxes.Fill(b.Ships); met = boxes.First(startX, fromY + (long)k * TickMm, startX, fromY + (long)(k + 1) * TickMm, []); }
        Assert.Equal(ahead ? 0 : -1, met.Unit);
        if (ahead) { Assert.InRange(met.Along, -250, 250); Assert.Equal(-1, boxes.First(startX, -TickMm, startX, TickMm, [0]).Unit); }
    }

    // m7-space-battle T564: who stands before a gun: a friend between it and the aim, with 40 m around it; not one beside the line, not an enemy, not one over the shooter, not one that is gone from the line when the shell comes
    [Fact]
    public void AFriendInTheWay()
    {
        var b = Fight(Real, 1, Open, At("Mandate", 0, 0, 0), At("Writ", 0, 2000, 90), At("Rake", 0, 4000, 0));
        var boxes = new Boxes(3); boxes.Fill(b.Ships);
        int[] over = Boxes.Over(b.Ships[0], b.Ships); Assert.Equal([0], over);
        long half = b.Ships[1].Class.BoxLengthMm / 2;
        Assert.Equal(1, boxes.FriendInTheWay(0, 0, 0, 0, 4000 * M, 36, over));
        Assert.Equal(1, boxes.FriendInTheWay(0, half + 39 * M, 0, half + 39 * M, 4000 * M, 36, over));
        Assert.Equal(-1, boxes.FriendInTheWay(0, half + 41 * M, 0, half + 41 * M, 4000 * M, 36, over));
        Assert.Equal(-1, boxes.FriendInTheWay(0, 0, 0, 0, 1900 * M, 17, over)); // the aim lies before the friend
        Assert.Equal(-1, boxes.FriendInTheWay(1, 0, 0, 0, 3000 * M, 36, []));  // for the other side it is an enemy
        Assert.Equal(-1, boxes.FriendInTheWay(0, 0, 0, 0, 4000 * M, 36, [0, 1])); // it lies over the shooter
    }

    // m7-space-battle T565: a Writ flies over a Mandate: while the hulls lie over one another it is among those that the Mandate's shells pass, before and after it is not
    [Fact]
    public void WhoLiesOverTheShooter()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, 0, 90), At("Writ", 0, -2500, 0), At("Rake", 0, 6000, 0));
        b.Submit(SpaceOrder.Move(1, (0, 2500 * M))); int over = 0, turns = 0; bool was = false;
        for (int k = 0; k < 900; k++)
        {
            b.Step(); bool now = Boxes.Over(b.Ships[0], b.Ships) is [0, 1]; var (m, w) = (b.Ships[0], b.Ships[1]);
            double dx = w.M.Xmm - m.M.Xmm, dy = w.M.Ymm - m.M.Ymm;
            if (Inside(m, w.M.Xmm, w.M.Ymm, 0)) Assert.True(now, "its middle lies over the hull");
            if (Math.Sqrt(dx * dx + dy * dy) > (m.Class.LengthMm + m.Class.WidthMm + w.Class.LengthMm + w.Class.WidthMm) / 2) Assert.False(now, "it is far off");
            if (now) over++; if (now != was) turns++; was = now;
        }
        Assert.True(over > 10 && turns == 2, $"over it for {over} ticks, {turns} turns");
    }

    // m7-space-battle T742: what strikes a ship is what one sees: no row of the ships is more than a twentieth longer, shorter, wider or narrower than its model, which the screen draws as big as it is (times `BoxPercent`)
    [Fact]
    public void EveryShipIsAsBigAsItsModel()
    {
        using var models = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.RepoRoot, "godot", "art", "ships-battle", "index.json")));
        var drawn = models.RootElement.GetProperty("classes").EnumerateArray().ToDictionary(c => c.GetProperty("class").GetString()!, c => (Length: c.GetProperty("lengthM").GetDouble(), Width: c.GetProperty("widthM").GetDouble()));
        var ships = Real.Classes.Where(c => c.Fighter == null).ToList(); // a squadron is a round place, far bigger than one craft
        Assert.Equal(29, ships.Count);
        Assert.All(ships, c => { var (length, width) = drawn[c.Name]; Assert.InRange(c.LengthMm / 1000.0, length * 0.95, length * 1.05); Assert.InRange(c.WidthMm / 1000.0, width * 0.95, width * 1.05); });
    }
}
