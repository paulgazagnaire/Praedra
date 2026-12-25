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
    /// <summary>To the right and ahead of the click, metres.</summary>
    private static (long Right, long Ahead)[] Places(ImmutableArray<SpaceOrder> orders, long xM, long yM, int facing) => orders.Select(o =>
    {
        long x = o.Points[^1].X - xM * M, y = o.Points[^1].Y - yM * M;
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

    // m7-space-battle T243: line: side by side; column: one behind the other; wedge: one in front, the others to both sides behind it. The click is the middle, the head, the tip. Everybody has room to turn, and the first order is the biggest ship's
    [Fact]
    public void EachKindHasItsPlaces()
    {
        var b = Scattered("Writ,Mandate,Writ,Writ,Mandate");
        long Clear(int i, int j) => 1000 + (b.Ships[i].Class.LengthMm + b.Ships[j].Class.LengthMm) / 2 / M;
        foreach (var kind in Enum.GetValues<FormationKind>())
        {
            var orders = Formation.Orders(b, new[] { 0, 1, 2, 3, 4, 1 }, kind, 1500 * M, 2600 * M, Bow);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, orders.Select(o => o.Ship).Order());
            Assert.Contains(orders[0].Ship, new[] { 1, 4 });
            Assert.All(orders, o => { Assert.Equal(Bow, o.Facing); Assert.Equal(orders[0].Ship, o.Leader); });
            var at = Places(orders, 1500, 2600, Bow);
            for (int i = 0; i < 5; i++) for (int j = 0; j < i; j++)
                Assert.True(SpaceMath.Length(at[i].Right - at[j].Right, at[i].Ahead - at[j].Ahead) >= Clear(orders[i].Ship, orders[j].Ship), $"{kind} {i} {j}: {at[i]} {at[j]}");
            if (kind == FormationKind.Line) Assert.All(at, p => Assert.InRange(p.Ahead, -2, 2));
            if (kind == FormationKind.Column) Assert.All(at, p => Assert.InRange(p.Right, -2, 2));
            if (kind == FormationKind.Line) { Assert.InRange(at.Min(p => p.Right) + at.Max(p => p.Right), -4, 4); continue; }
            Assert.InRange(at.Max(p => p.Ahead), -2, 2);
            if (kind != FormationKind.Wedge) continue;
            Assert.All(at, p => Assert.InRange(Math.Abs(p.Right) + p.Ahead, -3, 3));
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
        // at rest for a second: a ship that has come to its place on its own lies still for a tick before it turns to its facing
        for (int k = 0, still = 0; k < 3000 && still < 10; k++)
        {
            b.Step();
            still = b.Ships.Take(3).Any(s => s.CurrentPlan != null || s.Search != null || s.Motion.Speed > 0 || s.Motion.W != 0) ? 0 : still + 1;
        }
        AreThere(b, orders, 0);
        var again = SpaceRecord.Of(b.Record.Lines());
        Assert.Contains(b.Record.Lines(), l => l.StartsWith("order") && l.Contains("+leader0") && l.Contains("+turn"));
        Assert.Equal(b.StateHash(), again.Again(Path.Combine(TestData.RepoRoot, "data", "design"), Quiet).StateHash());
        Assert.Null(again.PartsAt);
    }

    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    /// <summary>This fight of the page, at its start; nobody shoots.</summary>
    private static SpaceScene Fleets(string id) => SpaceFight.Load(Design, id).Scene(Design, Quiet) with { Task = null };
    /// <summary>A click for all ships of the player's side: so far to the right and ahead of the middle of the fleet, metres, as it looks to the middle of the field.</summary>
    private static ImmutableArray<SpaceOrder> Click(SB b, FormationKind kind, long right, long ahead)
    {
        var mine = b.Ships.Where(s => s.Side == b.Ships[0].Side).ToList();
        long x = mine.Sum(s => s.Motion.Xmm) / mine.Count, y = mine.Sum(s => s.Motion.Ymm) / mine.Count;
        int to = SpaceMath.Direction(-x, -y);
        return Formation.Orders(b, mine.Select(s => s.Id), kind, x + SpaceMath.Scale(ahead * M, SpaceMath.Sin(to)) + SpaceMath.Scale(right * M, SpaceMath.Cos(to)), y + SpaceMath.Scale(ahead * M, SpaceMath.Cos(to)) - SpaceMath.Scale(right * M, SpaceMath.Sin(to)));
    }
    /// <summary>How long it takes until the last ship is in its place for good, ticks; and the longest time in one piece for which one was held up: by a ship that sets out before it or is
    /// longer (it waits for its turn), by anybody else (a knot), and for which it neither flew nor turned meanwhile.</summary>
    private static (int There, int Turn, int Knot, int Still, string Who) Flown(SB b, ImmutableArray<SpaceOrder> orders)
    {
        foreach (var o in orders) b.Submit(o);
        int[] turn = new int[b.Ships.Count], knot = new int[b.Ships.Count], still = new int[b.Ships.Count];
        int there = 0, longest = 0, worst = 0, dead = 0;
        var told = new List<string>();
        for (int k = 0; k < 4000 && (k < 5 || orders.Any(o => b.Ships[o.Ship].Motion.Speed > 0 || b.Ships[o.Ship].CurrentPlan != null)); k++)
        {
            b.Step();
            var view = b.View(b.Ships[orders[0].Ship].Side);
            foreach (var o in orders)
            {
                bool first = view.Ship(o.Ship)!.WaitsFor is int who && orders.Any(x => x.Ship == who && (x.Turn < o.Turn || b.Ships[who].Class.LengthMm > b.Ships[o.Ship].Class.LengthMm)), held = view.Ship(o.Ship)!.WaitsFor != null;
                longest = Math.Max(longest, turn[o.Ship] = held && first ? turn[o.Ship] + 1 : 0);
                if (!(held && !first) && knot[o.Ship] > 50) told.Add($"{b.Ships[o.Ship].Class.Name} {o.Ship} (turn {o.Turn}) {knot[o.Ship]} until {b.Tick}");
                worst = Math.Max(worst, knot[o.Ship] = held && !first ? knot[o.Ship] + 1 : 0);
                if (knot[o.Ship] == 50) told.Add($"{b.Ships[o.Ship].Class.Name} {o.Ship} waits for {view.Ship(o.Ship)!.WaitsFor} (turn {orders.FirstOrDefault(x => x.Ship == view.Ship(o.Ship)!.WaitsFor)?.Turn})");
                dead = Math.Max(dead, still[o.Ship] = held && b.Ships[o.Ship].Motion is { Speed: 0, W: 0 } ? still[o.Ship] + 1 : 0);
                if (Away(b.Ships[o.Ship].Motion, o.Points[^1].X, o.Points[^1].Y) > 60 * M) there = b.Tick;
            }
        }
        return (there, longest, worst, dead, string.Join("; ", told));
    }

    // m7-space-battle T264: the eight of "What the Hand Left" and the six of "Among the Dead", from their start, one click for a wedge: nobody is held up for longer than 10 s by a shorter
    // ship that sets out after it, or by a rock; nobody waits for longer than 20 s for its turn or a longer ship; all are in their places within 1.3 times the longest time that one of them needs when it flies there alone, and then
    // nobody says any more that it is held up. Before, they stood in a knot: after 400 s most were not there
    [Theory]
    [InlineData("what-the-hand-left", 0, 4000)]
    [InlineData("what-the-hand-left", 3000, 3500)]
    [InlineData("what-the-hand-left", -3500, 2000)]
    [InlineData("among-the-dead", -3500, 2000)]
    public void NoKnot(string id, long right, long ahead)
    {
        var scene = Fleets(id);
        var b = SB.Create(scene, Quiet, 1, false, true);
        var orders = Click(b, FormationKind.Wedge, right, ahead);
        var (there, turn, knot, still, who) = Flown(b, orders);
        int alone = orders.Max(o =>
        {
            var one = Fight(Quiet, 1, scene with { Squadrons = ImmutableArray<SquadronStart>.Empty }, scene.Ships[o.Ship] with { Escorts = -1 });
            return Flown(one, ImmutableArray.Create(SpaceOrder.Move(0, o.Points[^1]) with { Facing = o.Facing })).There;
        });
        Assert.True(knot <= 100 && turn <= 200 && still <= 150, $"a knot {knot}, its turn {turn}, {still} of it neither flying nor turning: {who}");
        Assert.True(there * 10 <= alone * 13, $"{there}, alone {alone}");
        var view = b.View(b.Ships[orders[0].Ship].Side);
        Assert.All(orders, o => Assert.Null(view.Ship(o.Ship)!.WaitsFor));
    }

    // m7-space-battle T267: the tip of a wedge and the middle of a line are for the big ship with the most hull left; the Edict, with its hangar for 12 squadrons, only when no other big one is there
    [Theory]
    [InlineData("Writ,Edict,Decree,Mandate,Injunction", 3)]
    [InlineData("Writ,Decree,Writ,Injunction,Writ", 1)]
    [InlineData("Writ,Writ,Edict,Writ,Writ", 2)]
    public void TheStrongestStandsInFront(string ships, int strongest)
    {
        foreach (var kind in new[] { FormationKind.Wedge, FormationKind.Line })
        {
            var b = Scattered(ships);
            var orders = Formation.Orders(b, Enumerable.Range(0, b.Ships.Count), kind, 0, 0, Bow);
            var places = Places(orders, 0, 0, Bow);
            var who = Enumerable.Range(0, orders.Length).ToArray();
            Assert.Equal(strongest, orders[kind == FormationKind.Wedge ? who.MaxBy(i => places[i].Ahead) : who.OrderBy(i => places[i].Right).ElementAt(who.Length / 2)].Ship);
        }
        // what counts is the hull it has left
        var hurt = Fight(Quiet, 1, Empty, At("Decree", -2000, -4000, 0), At("Mandate", 0, -4000, 0), At("Decree", 2000, -4000, 0));
        hurt.Ships[1].Hull = hurt.Ships[1].Class.HullMilli / 4;
        var wedge = Formation.Orders(hurt, new[] { 0, 1, 2 }, FormationKind.Wedge, 0, 0, 0);
        Assert.NotEqual(1, wedge.MaxBy(o => o.Points[^1].Y)!.Ship);
    }

    // m7-space-battle T268: they set out one after the other, but the bigger one has the right of way, whatever the turns: a Mandate stays on its way, with the later turn as well, and is at most 10 s
    // behind after a minute, and a Writ that crosses its bow clears the way for it. Before, the Mandate waited for the Writ that had the earlier turn
    [Fact]
    public void TheSmallerOneMakesWayWhateverTheTurns()
    {
        var wedge = Click(SB.Create(Fleets("what-the-hand-left"), Quiet, 1, false, true), FormationKind.Wedge, 0, 4000);
        Assert.Equal(Enumerable.Range(1, 8), wedge.Select(o => o.Turn).Order());
        var (writ, mandate) = (Ways(0, 5000, -4000).Writ, Ways(0, 6000, 0).Mandate); // each of them with the other one far away
        foreach (int turn in new[] { 0, 1 })
        {
            var both = Ways(turn, -1200, 0);
            Assert.All(both.Mandate, m => Assert.InRange(m.X, -M, M)); // it never leaves its way, it may brake on it
            Assert.True(both.Mandate[^1].Y >= mandate[^11].Y, $"turn {turn}: the Mandate is at {both.Mandate[^1].Y / M} after a minute, alone at {mandate[^1].Y / M}, 10 s earlier at {mandate[^11].Y / M}");
            Assert.NotEqual(writ, both.Writ);
        }

        // where the two are every ten ticks for a minute, relative to where the Writ's way lies and to the Mandate's: its way leads across the Mandate's bow
        static (List<(long X, long Y)> Writ, List<(long X, long Y)> Mandate) Ways(int turn, long writAt, long mandateAt)
        {
            var b = Fight(Quiet, 1, Empty, At("Writ", -1500, writAt, 90), At("Mandate", mandateAt, -3000, 0));
            b.Submit(SpaceOrder.Move(0, (2500 * M, writAt * M)) with { Leader = 0, Pace = 1, JoinPace = 1_000_000, Turn = turn });
            b.Submit(SpaceOrder.Move(1, (mandateAt * M, 4000 * M)) with { Leader = 0, Pace = 1, JoinPace = 1_000_000, Turn = turn * 2 });
            var ways = (Writ: new List<(long X, long Y)>(), Mandate: new List<(long X, long Y)>());
            for (int k = 0; k < 600; k++)
            {
                b.Step();
                if (k % 10 > 0) continue;
                var (w, m) = (b.Ships[0].Motion, b.Ships[1].Motion);
                ways.Writ.Add((w.Xmm, w.Ymm - writAt * M)); ways.Mandate.Add((m.Xmm - mandateAt * M, m.Ymm));
            }
            return ways;
        }
    }

    // m7-space-battle T280: the preview says under whose guns the ships would come together: only of an enemy that is seen, that can hurt this ship, and with no rock in between; nothing for ships
    // that are together already
    [Theory]
    [InlineData("Rake", 3000, true)]   // its guns reach 4 km
    [InlineData("Rake", 7000, false)]
    [InlineData("Wasp", 1500, false)]  // CIWS does nothing to a Mandate
    public void ItSaysUnderWhoseGunsTheyComeTogether(string enemy, long off, bool under)
    {
        int foe = under ? 2 : -1;
        Assert.Equal(new[] { foe, foe }, Under(Quiet, Empty, -2500));
        Assert.Equal(new[] { -1, -1 }, Under(SpaceSpecials.With(p => p with { Guns = false }), Empty, -2500)); // in the fog nobody sees it, and nothing is said
        if (under) Assert.Equal(new[] { -1, -1 }, Under(Quiet, Empty with { Rocks = ImmutableArray.Create(new SpaceShape(1, "large", ImmutableArray.Create(new Circle(0, 1700 * M, 900 * M)))) }, -2500));
        Assert.Equal(new[] { -1, -1 }, Under(Quiet, Empty, -6500)); // from far off they come together on the way, before its guns reach them

        int[] Under(SpaceData data, SpaceScene on, long from)
        {
            var b = Fight(data, 1, on, At("Mandate", -3000, from, 0), At("Mandate", 3000, from, 0), At(enemy, 0, off, 180));
            var orders = Formation.Orders(b, new[] { 0, 1 }, FormationKind.Line, 0, 0, 0);
            var shown = b.Preview(orders).Select(p => p!.FormsUnder).ToArray();
            foreach (var o in orders) Put(b.Ships[o.Ship], o.Points[^1].X / M, o.Points[^1].Y / M);
            Assert.All(b.Preview(Formation.Orders(b, new[] { 0, 1 }, FormationKind.Line, 0, 100 * M, 0)), p => Assert.Equal(-1, p!.FormsUnder));
            return shown;
        }
    }

    // m7-space-battle T281: an Edict lies as near to a rock as it may, the rock just off its bow, and waits for a Mandate that crosses its way. It turns meanwhile, past the rock, and no point of its
    // hull ever comes into the rock or into the Mandate: every ship keeps the room to turn on the spot (6.1, 6.2)
    [Fact]
    public void ItTurnsBesideARock()
    {
        var rock = new Circle(345 * M, -40 * M, 400 * M);
        var stays = SpaceSpecials.With(p => p with { Guns = false, Fog = false, PassM = -1 }); // friends pass over one another now, so nobody would have to wait here
        var b = Fight(stays, 1, Empty with { Rocks = ImmutableArray.Create(new SpaceShape(1, "medium", ImmutableArray.Create(rock))) }, At("Edict", 0, -2000, 340), At("Mandate", 3500, -5500, 0));
        b.Submit(SpaceOrder.Move(1, (3500 * M, 3500 * M)) with { Leader = 1, Pace = 1, JoinPace = 4500, Turn = 1 });
        b.Submit(SpaceOrder.Move(0, (6000 * M, -2000 * M)) with { Leader = 1, Pace = 1, JoinPace = 1_000_000, Turn = 2 });
        long rockOff = long.MaxValue, friendOff = long.MaxValue;
        int turned = 0;
        for (int k = 0; k < 2500 && (k < 5 || !AtRest(b)); k++)
        {
            b.Step();
            var (e, m) = (b.Ships[0], b.Ships[1]);
            if (b.View(e.Side).Ship(0)!.Turning && e.Motion is { Speed: 0, W: not 0 } && m.Motion.Speed > 0) turned++; // the view says that it turns, and whom it waits for once its nose is there (T274)
            for (int part = -500; part <= 500; part += 25) { var (x, y) = Sight.OnHull(e.Class, e.Motion, part); rockOff = Math.Min(rockOff, SpaceMath.Length(x - rock.X, y - rock.Y) - rock.R); }
            friendOff = Math.Min(friendOff, SB.Gap(e.Class, e.Motion, m.Class, m.Motion));
        }
        Assert.True(turned > 100, $"it turned for {turned} ticks while the Mandate flew");
        Assert.True(rockOff > 0 && rockOff < 200 * M && friendOff > 0, $"{rockOff / M} m from the rock, {friendOff / M} m from the Mandate");
        Assert.True(Away(b.Ships[0].Motion, 6000 * M, -2000 * M) < 60 * M);
    }

    // m7-space-battle T265: the places lie best to where the ships are: who stands in a formation keeps its place when the same click comes again, whichever ships they are
    [Theory]
    [InlineData(FormationKind.Line)]
    [InlineData(FormationKind.Column)]
    [InlineData(FormationKind.Wedge)]
    public void WhoStandsInItKeepsItsPlace(FormationKind kind)
    {
        var names = new[] { "Writ", "Mandate", "Decree", "Injunction", "Edict", "Writ", "Warrant", "Decree" };
        for (int k = 0; k < 40; k++)
        {
            int n = 2 + k % 7;
            var starts = Enumerable.Range(0, n).Select(i => At(names[(i * 3 + k) % names.Length], (k * 37 + i * 53) % 97 * 80 - 3900, (k * 61 + i * 29) % 89 * 80 - 3600, k * 9)).ToArray();
            var orders = Formation.Orders(Fight(Quiet, 1, Empty, starts), Enumerable.Range(0, n), kind, 0, 2000 * M, Bow);
            foreach (var o in orders) starts[o.Ship] = starts[o.Ship] with { X = o.Points[^1].X, Y = o.Points[^1].Y };
            var again = Formation.Orders(Fight(Quiet, 1, Empty, starts), Enumerable.Range(0, n), kind, 0, 2000 * M, Bow);
            foreach (var o in again) Assert.True(Math.Abs(o.Points[^1].X - starts[o.Ship].X) < 10 * M && Math.Abs(o.Points[^1].Y - starts[o.Ship].Y) < 10 * M, $"{k}: {starts[o.Ship].Class} {starts[o.Ship].X / M},{starts[o.Ship].Y / M} to {o.Points[^1].X / M},{o.Points[^1].Y / M}");
        }
    }

    // m7-space-battle T266: a formation that would reach over the edge moves inwards as a whole: every ship has a place of its own on the field
    [Theory]
    [InlineData(FormationKind.Line)]
    [InlineData(FormationKind.Column)]
    [InlineData(FormationKind.Wedge)]
    public void AtTheEdgeItMovesInwards(FormationKind kind)
    {
        var b = SB.Create(Fleets("what-the-hand-left"), Quiet, 1, false, true);
        long edge = b.Scene.RadiusMm;
        foreach (var (x, y) in new[] { (0L, -edge * 9 / 10), (edge * 9 / 10, 0L), (-edge * 6 / 10, edge * 6 / 10) })
        {
            var orders = Formation.Orders(b.View(b.Ships[0].Side), Enumerable.Range(0, 8), kind, x, y, 0);
            foreach (var o in orders)
            {
                Assert.True(SpaceMath.Length(o.Points[^1].X, o.Points[^1].Y) < edge);
                foreach (var p in orders) if (p.Ship < o.Ship) Assert.True(SpaceMath.Length(o.Points[^1].X - p.Points[^1].X, o.Points[^1].Y - p.Points[^1].Y) >= 1000 * M + (b.Ships[o.Ship].Class.LengthMm + b.Ships[p.Ship].Class.LengthMm) / 2, $"{o.Ship} {p.Ship}");
            }
        }
    }
}
