using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>One click for several ships: line, column, wedge. rule: m7-space-battle §25 (77-ground-and-specials part E)</summary>
public class SpaceFormationTests
{
    private static readonly SpaceData Quiet = SpaceSpecials.With(p => p with { Guns = false, Fog = false });
    private static readonly int Bow = 30 * Deg;

    /// <summary>These ships, scattered at the south edge, noses anyhow.</summary>
    private static SB Scattered(string ships, SpaceScene? on = null) => Fight(Quiet, 1, on ?? Empty, ships.Split(',').Select((n, i) => At(n, -3000 + i * 1500, -5000 + i % 2 * 1400, 20 * i)).ToArray());
    private static ImmutableArray<SpaceOrder> Give(SB b, FormationKind kind, long xM, long yM, int? facing)
    {
        var orders = Formation.Orders(b, b.Ships.Where(s => s.Side == b.Ships[0].Side).Select(s => s.Id), kind, xM * M, yM * M, facing);
        foreach (var o in orders) b.Submit(o);
        return orders;
    }
    /// <summary>To the right and ahead of the first of these orders, metres.</summary>
    private static (long Right, long Ahead)[] Places(ImmutableArray<SpaceOrder> orders, int facing) => orders.Select(o =>
    {
        long x = o.Points[^1].X - orders[0].Points[^1].X, y = o.Points[^1].Y - orders[0].Points[^1].Y;
        return ((SpaceMath.Scale(x, SpaceMath.Cos(facing)) - SpaceMath.Scale(y, SpaceMath.Sin(facing))) / M, (SpaceMath.Scale(x, SpaceMath.Sin(facing)) + SpaceMath.Scale(y, SpaceMath.Cos(facing))) / M);
    }).ToArray();
    /// <summary>How far the ship of this order is from its place beside the leader, metres.</summary>
    private static long OffPlace(SB b, ImmutableArray<SpaceOrder> orders, int i)
    {
        var (g, s) = (b.Ships[orders[0].Ship].Motion, b.Ships[orders[i].Ship].Motion);
        return SpaceMath.Length(g.Xmm + orders[i].Points[^1].X - orders[0].Points[^1].X - s.Xmm, g.Ymm + orders[i].Points[^1].Y - orders[0].Points[^1].Y - s.Ymm) / M;
    }
    private static void AreThere(SB b, ImmutableArray<SpaceOrder> orders, int facing)
    {
        foreach (var o in orders)
        {
            var m = b.Ships[o.Ship].Motion;
            Assert.True(Away(m, o.Points[^1].X, o.Points[^1].Y) <= 60 * M && Off(m.H, facing) < Deg && m.Speed == 0, $"{o.Ship}: {Away(m, o.Points[^1].X, o.Points[^1].Y) / M} m off, nose {m.H / Deg}, {m.Speed}");
        }
    }

    // m7-space-battle T243: line: side by side; column: one behind the other; wedge: the biggest in front, the others to both sides behind it. Everybody has room to turn, and the first order is the biggest ship's
    [Fact]
    public void EachKindHasItsPlaces()
    {
        var b = Scattered("Writ,Mandate,Writ,Writ,Mandate");
        long Clear(int i, int j) => 1000 + (b.Ships[i].Class.LengthMm + b.Ships[j].Class.LengthMm) / 2 / M;
        foreach (var kind in Enum.GetValues<FormationKind>())
        {
            var orders = Formation.Orders(b, new[] { 0, 1, 2, 3, 4, 1 }, kind, 0, 0, Bow);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, orders.Select(o => o.Ship).Order());
            Assert.Contains(orders[0].Ship, new[] { 1, 4 });
            Assert.All(orders, o => { Assert.Equal(Bow, o.Facing); Assert.Equal(orders[0].Ship, o.Leader); });
            var at = Places(orders, Bow);
            for (int i = 0; i < 5; i++) for (int j = 0; j < i; j++)
                Assert.True(SpaceMath.Length(at[i].Right - at[j].Right, at[i].Ahead - at[j].Ahead) >= Clear(orders[i].Ship, orders[j].Ship), $"{kind} {i} {j}: {at[i]} {at[j]}");
            if (kind == FormationKind.Line) Assert.All(at, p => Assert.InRange(p.Ahead, -2, 2));
            if (kind == FormationKind.Column) Assert.All(at, p => Assert.InRange(p.Right, -2, 2));
            if (kind != FormationKind.Wedge) continue;
            Assert.All(at.Skip(1), p => { Assert.True(p.Ahead < 0); Assert.InRange(Math.Abs(p.Right) + p.Ahead, -3, 3); });
            Assert.Equal(2, at.Count(p => p.Right > 0)); Assert.Equal(2, at.Count(p => p.Right < 0));
        }
    }

    // m7-space-battle T243: with no direction given the bows point at the nearest enemy that is seen; with nobody there the way they fly. The view of a side gives the same orders as the battle does
    [Fact]
    public void BowsToTheEnemy()
    {
        var b = Fight(Quiet, 1, Empty, At("Mandate", -1000, -5000, 0), At("Writ", 1000, -5000, 0), At("Rake", 4000, 0, 0), At("Rake", -5000, 5500, 0));
        var orders = Formation.Orders(b, new[] { 0, 1 }, FormationKind.Line, 0, 0);
        Assert.All(orders, o => Assert.Equal(90 * Deg, o.Facing));
        var seen = Formation.Orders(b.View(b.Ships[0].Side), new[] { 0, 1 }, FormationKind.Line, 0, 0);
        Assert.Equal(orders.Select(SpaceRecordWords), seen.Select(SpaceRecordWords));
        b = Fight(Quiet, 1, Empty, At("Mandate", -1000, -5000, 0), At("Writ", 1000, -5000, 0));
        Assert.All(Formation.Orders(b, new[] { 0, 1 }, FormationKind.Column, 0, 1000), o => Assert.Equal(0, o.Facing));
        Assert.Empty(Formation.Orders(b, Array.Empty<int>(), FormationKind.Line, 0, 0));
        static string SpaceRecordWords(SpaceOrder o) => $"{o.Ship} {o.Kind} {string.Join(' ', o.Points)} {o.Facing} {o.Pace} {o.JoinPace} {o.Leader}";
    }

    // m7-space-battle T244: ships that stand in a formation fly 6 km on as one: never more than 200 m off their places, at 95% of the top speed of the slowest, and they come to rest together, exactly
    [Theory]
    [InlineData("Mandate,Mandate,Writ,Writ", FormationKind.Line)]
    [InlineData("Mandate,Writ,Mandate", FormationKind.Column)]
    [InlineData("Mandate,Writ,Writ,Writ,Writ", FormationKind.Wedge)]
    [InlineData("Barricade,Rake,Wasp,Wasp", FormationKind.Wedge)]
    public void TheyFlyAsOne(string ships, FormationKind kind)
    {
        var b = Scattered(ships);
        var first = Give(b, kind, -1000, -3000, Bow);
        foreach (var o in first) { var s = b.Ships[o.Ship]; Put(s, o.Points[^1].X / M, o.Points[^1].Y / M); s.M.H = Bow; }
        var orders = Give(b, kind, 2000, 2196, Bow); // 6 km ahead
        Assert.All(orders, o => Assert.Single(o.Points));
        long slowest = b.Ships.Min(s => s.Class.TopSpeed), fastest = 0;
        for (int k = 0; k < 2000 && (k < 5 || !AtRest(b)); k++)
        {
            b.Step();
            for (int i = 1; i < orders.Length; i++) Assert.True(OffPlace(b, orders, i) <= 200, $"{b.Tick}: {orders[i].Ship} is {OffPlace(b, orders, i)} m off");
            fastest = Math.Max(fastest, b.Ships[orders[0].Ship].Motion.Speed);
        }
        Assert.InRange(fastest * 100, slowest * 93, slowest * 96);
        AreThere(b, orders, Bow);
    }

    // m7-space-battle T245: scattered ships come together on the way. Once the last one is in its place, they stay within 200 m to the end
    [Theory]
    [InlineData("Mandate,Mandate,Writ,Writ", FormationKind.Line)]
    [InlineData("Mandate,Mandate,Mandate,Mandate", FormationKind.Column)]
    [InlineData("Mandate,Mandate,Mandate,Mandate", FormationKind.Line)]
    [InlineData("Rake,Rake,Wasp,Wasp", FormationKind.Wedge)]
    public void TheyComeTogetherOnTheWay(string ships, FormationKind kind)
    {
        var b = Scattered(ships);
        var orders = Give(b, kind, 1000, 4000, Bow);
        Assert.All(orders, o => Assert.Equal(2, o.Points.Length));
        long left = -1; // how far the leader still had to go when they were together
        for (int k = 0; k < 2500 && (k < 5 || !AtRest(b)); k++)
        {
            b.Step();
            long off = Enumerable.Range(1, orders.Length - 1).Max(i => OffPlace(b, orders, i));
            if (left < 0 && off <= 200 && orders.Skip(1).All(o => b.View(b.Ships[0].Side).Ship(o.Ship)!.InStep == orders[0].Ship)) left = Away(b.Ships[orders[0].Ship].Motion, orders[0].Points[^1].X, orders[0].Points[^1].Y) / M;
            else if (left >= 0) Assert.True(off <= 300, $"{b.Tick}: {off} m off");
        }
        Assert.True(left > 500, $"{left}");
        AreThere(b, orders, Bow);
    }

    // m7-space-battle T246: an order of its own takes a ship out, and only that one. When the leader gets one, or is gone, the others fly on to their places
    [Theory]
    [InlineData(1, false)]
    [InlineData(0, false)]
    [InlineData(0, true)]
    public void AnOrderOfItsOwnTakesAShipOut(int place, bool dies)
    {
        var b = Scattered("Mandate,Writ,Writ,Writ");
        var orders = Give(b, FormationKind.Line, 1000, 4000, Bow);
        int who = orders[place].Ship;
        for (int k = 0; k < 700; k++) b.Step();
        if (dies) b.Ships[who].Hull = 0; else b.Submit(SpaceOrder.Stop(who));
        ToRest(b, 2500);
        if (!dies) Assert.True(Away(b.Ships[who].Motion, orders[place].Points[^1].X, orders[place].Points[^1].Y) > 500 * M);
        AreThere(b, orders.RemoveAt(place), Bow);
    }

    // m7-space-battle T247: the preview shows the place of every ship before the click, and what is shown is flown: the orders go out with it
    [Fact]
    public void ThePreviewShowsEveryPlace()
    {
        var b = Scattered("Mandate,Mandate,Writ,Writ");
        var orders = Formation.Orders(b, new[] { 0, 1, 2, 3 }, FormationKind.Line, 1000 * M, 4000 * M, Bow);
        IReadOnlyList<SpacePreview?> shown = b.Preview(orders);
        for (int k = 0; k < 60 && shown.Any(p => p!.Searching); k++) { b.Step(); shown = b.Preview(orders, shown); }
        for (int i = 0; i < orders.Length; i++)
        {
            var p = shown[i]!;
            var to = p.WayAhead.Length > 0 ? p.WayAhead[^1] : (p.Plan!.GoalX, p.Plan.GoalY);
            Assert.Equal(orders[i].Points[^1], to);
            b.Submit(orders[i] with { Shown = p });
        }
        b.Step();
        for (int i = 0; i < orders.Length; i++) Assert.True(b.Ships[orders[i].Ship].Plan!.GoalX == shown[i]!.Plan!.GoalX && b.Ships[orders[i].Ship].Order!.Leader == orders[0].Ship);
    }

    // m7-space-battle T248: among rocks each finds its way round them, and in the end everybody is in its place; the record fights it again to the same state
    [Theory]
    [InlineData(FormationKind.Line)]
    [InlineData(FormationKind.Column)]
    [InlineData(FormationKind.Wedge)]
    public void RoundTheRocksAndFromTheRecord(FormationKind kind)
    {
        var b = Fight(Quiet, 1, Scene("first"), At("Mandate", -500, -5800, 0), At("Writ", 900, -5600, 0), At("Writ", -1900, -5600, 0), At("Rake", 0, 6500, 180));
        var orders = Give(b, kind, 0, 1500, 0);
        for (int k = 0; k < 3000 && (k < 5 || b.Ships.Take(3).Any(s => s.CurrentPlan != null || s.Search != null || s.Motion.Speed > 0)); k++) b.Step();
        AreThere(b, orders, 0);
        var again = SpaceRecord.Of(b.Record.Lines());
        Assert.Contains(b.Record.Lines(), l => l.StartsWith("order") && l.Contains("+leader0"));
        Assert.Equal(b.StateHash(), again.Again(Path.Combine(TestData.RepoRoot, "data", "design"), Quiet).StateHash());
        Assert.Null(again.PartsAt);
    }
}
