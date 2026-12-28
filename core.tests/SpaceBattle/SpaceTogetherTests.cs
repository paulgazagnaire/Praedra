using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big ships that get one order together pass a great rock on the same side. rule: m7-space-battle §7.11 (order 146)</summary>
public class SpaceTogetherTests
{
    private const int GreatM = 500; // a rock whose half is as big as this or bigger
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Quiet = With(p => p with { Guns = false });
    private static readonly SpaceData Clear = With(p => p with { Guns = false, Fog = false });
    private static readonly SpaceData Street100 = OldHulls(With(p => p with { Guns = false, Fog = false, BoxPercent = 100 })); // the street below is as wide as the whole hulls need it (order 216 made their box smaller)

    /// <summary>One rock of 1,200 m half in the middle, and these ships south of it. A person leads the first side.</summary>
    private static SB Rock(SpaceData data, params SpaceStart[] ships)
        => Fight(data, 1, Open with { Person = 0, RadiusMm = 100_000 * M, Rocks = ImmutableArray.Create(new SpaceShape(1, "large", ImmutableArray.Create(new Circle(0, 0, 1200 * M)))) }, ships);

    private static IReadOnlyList<SpacePreview?> Shown(SB b, IReadOnlyList<SpaceOrder> orders)
    {
        IReadOnlyList<SpacePreview?>? shown = null;
        for (int k = 0; k < 40 && (k < 4 || shown!.Any(p => p is { Searching: true })); k++) shown = b.Preview(orders, shown);
        return shown!;
    }

    private static List<(long X, long Y)> Way(SpaceShip s, Plan p) => p.Frames.Where((_, k) => k % 10 == 9).Select(f => (f.M.Xmm, f.M.Ymm)).Prepend((s.Motion.Xmm, s.Motion.Ymm)).Append((p.Rest.Xmm, p.Rest.Ymm)).ToList();

    /// <summary>The ring of one way there and the other one back goes round this place.</summary>
    private static bool Between(List<(long X, long Y)> a, List<(long X, long Y)> b, long x, long y)
    {
        double turned = 0; // the angle under which the place sees the ring go by, a whole turn when it lies inside
        var ring = a.Concat(b.AsEnumerable().Reverse()).ToList();
        for (int i = 0; i < ring.Count; i++)
        {
            var (p, q) = (ring[i], ring[(i + 1) % ring.Count]);
            double d = Math.Atan2(q.Y - y, q.X - x) - Math.Atan2(p.Y - y, p.X - x);
            turned += d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d;
        }
        return Math.Abs(turned) > Math.PI;
    }

    private static bool Great(SpaceShape rock) => rock.Middle is var (x, y) && rock.Circles.Any(c => Math.Sqrt((double)(c.X - x) * (c.X - x) + (double)(c.Y - y) * (c.Y - y)) + c.R >= GreatM * M);

    // m7-space-battle T511: the whole fleet hunts one enemy after another from its start, in all fourteen fights, both sides, two starts each: of the big ships that come with a first one, at most one in eight has a
    // great rock between its way and that of the first (one whose straight way is free, else the longest). Before it was more than one in three
    [Fact]
    public void AFleetHuntsOnOneSideOfTheRock()
    {
        var all = new System.Collections.Concurrent.ConcurrentBag<(bool Apart, string What)>();
        Parallel.ForEach(SpaceFight.All(Design).SelectMany(f => new[] { 0ul, 1ul }.Select(n => (Fight: f, Start: n))), new ParallelOptions { MaxDegreeOfParallelism = 4 }, at =>
        {
            var scene = at.Fight.Scene(Design, Quiet).Start(at.Start, Quiet);
            for (int side = 0; side < 2; side++)
            {
                var b = SB.Create(scene with { Person = side }, Quiet, 1, false, true);
                var big = b.Ships.Where(s => s.Side == side && !s.Class.Small).ToList();
                foreach (var mark in b.View(side).Marks.Where(m => !m.Class.Small))
                {
                    bool Free(SpaceShip s) => !scene.RockCircles.Any(r => Routes.Near(s.Motion.Xmm, s.Motion.Ymm, mark.Motion.Xmm, mark.Motion.Ymm, r.X, r.Y) < r.R + s.Class.RockRoomMm);
                    var ways = Shown(b, b.Hunt(big.Select(s => s.Id), mark.Id)).Where(p => p?.Plan != null).Select(p => (Ship: b.Ships[p!.Ship.Id], Way: Way(b.Ships[p.Ship.Id], p.Plan!)))
                        .OrderBy(w => Free(w.Ship) ? 0 : 1).ThenByDescending(w => w.Ship.Class.LengthMm).ThenBy(w => w.Ship.Id).ToList();
                    foreach (var w in ways.Skip(1))
                        all.Add((scene.Rocks.Any(r => Great(r) && Between(ways[0].Way, w.Way, r.Circles[0].X, r.Circles[0].Y)), $"{at.Fight.Id} {at.Start}: {w.Ship.Class.Name} {w.Ship.Id} and {ways[0].Ship.Class.Name} at the {mark.Class.Name}"));
                }
            }
        });
        int apart = all.Count(a => a.Apart);
        Assert.True(all.Count > 120 && apart * 8 <= all.Count, $"{apart} of {all.Count} apart: {string.Join("; ", all.Where(a => a.Apart).Select(a => a.What).Order().Take(12))}");
    }

    // m7-space-battle T512: a rock in the middle, a Mandate and a Decree to both sides of it, sent past it with one click, a move or an attack: both show and fly the side of the first. Without the rule each takes its own
    [Theory]
    [InlineData(-500, 500, 1)]   // the Mandate is the longer one: the Decree comes with it, on the left,
    [InlineData(500, -500, 1)]   // or on the right
    [InlineData(-300, 2600, -1)] // the Decree's straight way is free: the Mandate comes with it, on the right
    public void TwoShipsPassTheRockTogether(int mandate, int decree, int leads)
    {
        foreach (bool attacks in new[] { false, true })
        {
            var b = Rock(Clear, At("Mandate", mandate, -5000, 0), At("Decree", decree, -5000, 0), At("Rake", leads > 0 ? 0 : decree, attacks ? 8000 : 60_000, 180));
            var orders = new[] { 0, 1 }.Select(i => attacks ? SpaceOrder.Attack(i, 2) : SpaceOrder.Move(i, ((i == 0 ? mandate : decree) * M, 5000 * M))).ToList();
            var shown = Shown(b, orders);
            Assert.False(Between(Way(b.Ships[0], shown[0]!.Plan!), Way(b.Ships[1], shown[1]!.Plan!), 0, 0), "the ways shown have the rock between them");
            for (int i = 0; i < 2; i++) b.Submit(orders[i] with { Shown = shown[i] });
            var passed = new int[2];
            for (int k = 0; k < 2500 && passed.Contains(0); k++)
            {
                b.Step();
                for (int i = 0; i < 2; i++) if (passed[i] == 0 && b.Ships[i].Motion.Ymm > 0) passed[i] = Math.Sign(b.Ships[i].Motion.Xmm);
            }
            Assert.Equal(Math.Sign(leads > 0 ? mandate : decree), passed[0]);
            Assert.Equal(passed[0], passed[1]);
        }
    }

    // m7-space-battle T513: who keeps its own side: one for which the way with the first is more than a third longer; one that was told a second later; and a small one
    [Theory]
    [InlineData("Decree", -2600, -2000, 0)]
    [InlineData("Decree", -500, -5000, 10)]
    [InlineData("Writ", -500, -5000, 0)]
    public void WhoGoesItsOwnWay(string other, int x, int y, int later)
    {
        var b = Rock(Clear, At("Mandate", 500, y, 0), At(other, x, y, 0), At("Rake", 0, 60_000, 180));
        var orders = new[] { SpaceOrder.Move(0, (500 * M, -y * M)), SpaceOrder.Move(1, (x * M, -y * M)) };
        b.Submit(orders[0]);
        for (int k = 0; k < later; k++) b.Step();
        b.Submit(orders[1]);
        var passed = new int[2];
        for (int k = 0; k < 2500 && passed.Contains(0); k++)
        {
            b.Step();
            for (int i = 0; i < 2; i++) if (passed[i] == 0 && b.Ships[i].Motion.Ymm > 0) passed[i] = Math.Sign(b.Ships[i].Motion.Xmm);
        }
        Assert.Equal(new[] { 1, -1 }, passed);
    }

    // m7-space-battle T560: with the first only when that is hardly longer: a Mandate passes the rock on the right, a Decree left of it comes with it when it stands near the middle; from further left, where
    // that would be more than a tenth longer, it takes its own side. Before (up to a third longer) it went with the Mandate from all three places
    [Theory]
    [InlineData(-600, 1)]
    [InlineData(-1300, -1)]
    [InlineData(-1500, -1)]
    public void ItStaysWithTheFirstWhenThatIsHardlyLonger(int x, int side)
    {
        var b = Rock(Clear, At("Mandate", 500, -5000, 0), At("Decree", x, -5000, 0), At("Rake", 0, 60_000, 180));
        b.Submit(SpaceOrder.Move(0, (500 * M, 5000 * M))); b.Submit(SpaceOrder.Move(1, (x * M, 5000 * M)));
        int passed = 0;
        for (int k = 0; k < 2500 && passed == 0; k++) { b.Step(); if (b.Ships[1].Motion.Ymm > 0) passed = Math.Sign(b.Ships[1].Motion.Xmm); }
        Assert.Equal(side, passed);
    }

    // m7-space-battle T561: whose ships the rule binds: a person's; the computer's look for their own way each, for the same orders
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    public void OnlyAPersonsShipsStayTogether(int person, int side)
    {
        var b = Fight(Clear, 1, Open with { Person = person, RadiusMm = 100_000 * M, Rocks = ImmutableArray.Create(new SpaceShape(1, "large", ImmutableArray.Create(new Circle(0, 0, 1200 * M)))) },
            At("Mandate", 500, -5000, 0), At("Decree", -600, -5000, 0), At("Rake", 0, 60_000, 180));
        b.Submit(SpaceOrder.Move(0, (500 * M, 5000 * M))); b.Submit(SpaceOrder.Move(1, (-600 * M, 5000 * M)));
        int passed = 0;
        for (int k = 0; k < 2500 && passed == 0; k++) { b.Step(); if (b.Ships[1].Motion.Ymm > 0) passed = Math.Sign(b.Ships[1].Motion.Xmm); }
        Assert.Equal(side, passed);
    }

    // m7-space-battle T570: a blocked ship does not leave the others for little. A Mandate and a Decree attack an Ark behind a rock and pass it on the left; a Grudge flies into their way. The other way, through the
    // street on the right, is hardly sooner: the Decree stays on the left. Before it took the street alone, because no friend had to make room for it there
    [Fact]
    public void ABlockedShipStaysWithTheOthers()
    {
        var street = ImmutableArray.Create(new SpaceShape(1, "large", ImmutableArray.Create(new Circle(-1100 * M, 0, 700 * M))), new SpaceShape(2, "large", ImmutableArray.Create(new Circle(2900 * M, 0, 2500 * M))));
        var b = Fight(Clear, 1, Open with { Person = 0, RadiusMm = 40_000 * M, Rocks = street }, At("Mandate", -200, -4400, 0), At("Decree", -700, -5400, 0), At("Grudge", 100, 1600, 180), At("Ark", 0, 6000, 180));
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, 3));
        var passed = new int[2];
        for (int k = 0; k < 2500 && passed.Contains(0); k++)
        {
            if (k == 30) b.Submit(SpaceOrder.Move(2, (-600 * M, -600 * M)));
            b.Step();
            for (int i = 0; i < 2; i++) if (passed[i] == 0 && b.Ships[i].Motion.Ymm > 0) passed[i] = Math.Sign(b.Ships[i].Motion.Xmm + 1100 * M);
        }
        Assert.Equal(new[] { -1, -1 }, passed);
    }

    // m7-space-battle T571: but it does not wait for ever: a Grudge comes to rest at the mouth of the street, and for ten seconds the Decree finds no way at all with the Mandate on the left: it takes the one on the right.
    // This scene hangs on one moment and on the hulls of before order 217 (`OldHulls`) and the flying of before orders 162, 183 and 184 (`RealShells` off, InsideTicks -1): since then both find room on the left there, 50 s sooner. The one below asks the same as the game has it
    [Fact]
    public void ABlockedShipLeavesTheOthersWhenTheirSideIsShut()
    {
        var b = Fight(OldHulls(With(p => p with { Guns = false, Fog = false, RealShells = false, InsideTicks = -1, BoxPercent = 100 })), 1, Open with { Person = 0, RadiusMm = 40_000 * M, Rocks = Street }, At("Mandate", 500, -3500, 0), At("Decree", -200, -5900, 0), At("Grudge", 200, 1800, 180), At("Ark", 0, 6000, 180));
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, 3));
        var passed = new int[2];
        for (int k = 0; k < 4000 && passed.Contains(0); k++)
        {
            if (k == 310) b.Submit(SpaceOrder.Move(2, (200 * M, -600 * M)));
            b.Step();
            for (int i = 0; i < 2; i++) if (passed[i] == 0 && b.Ships[i].Motion.Ymm > 0) passed[i] = Side(b.Ships[i].Motion);
        }
        Assert.Equal(new[] { -1, 1 }, passed);
    }

    // m7-space-battle T571, as the game flies: a third rock makes the left side a gap of 1,800 m. The Mandate goes through it, the Decree comes 5 km behind and wants to go the same way. A Rake comes to rest in the gap between the
    // two: the Decree finds no way for ten seconds, and then it goes round on the right. When the Rake stays where it was both go through on the left
    [Theory]
    [InlineData(500, 1)]
    [InlineData(600, 1)]
    [InlineData(700, 1)]
    [InlineData(-1, -1)]
    public void ItGoesRoundWhenTheGapIsShutBehindTheFirst(int shutAt, int side) => Shut(Street100, 2900, -6300, -2900, shutAt, side);

    // m7-space-battle T735: the same for ships with the box of today, both ways 65 of 100 as wide (order 216)
    [Theory]
    [InlineData(500, 1)]
    [InlineData(600, 1)]
    [InlineData(700, 1)]
    [InlineData(-1, -1)]
    public void ItGoesRoundWhenTheNarrowerGapIsShutBehindTheFirst(int shutAt, int side) => Shut(Clear, 2620, -5670, -2585, shutAt, side);

    /// <summary>The scene of T571: the middles of the rocks right and left of the one in the middle, and of the gap on the left.</summary>
    private static void Shut(SpaceData data, int right, int left, int gap, int shutAt, int side)
    {
        var rocks = ImmutableArray.Create(Street[0], new SpaceShape(2, "large", ImmutableArray.Create(new Circle(right * M, 0, 2500 * M))), new SpaceShape(3, "large", ImmutableArray.Create(new Circle(left * M, 0, 2500 * M))));
        var b = Fight(data, 1, Open with { Person = 0, RadiusMm = 40_000 * M, Rocks = rocks }, At("Mandate", 500, -3500, 0), At("Decree", -200, -8900, 0), At("Grudge", 200, 1800, 180), At("Ark", 0, 6000, 180), At("Rake", gap, 2600, 180));
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, 3));
        var passed = new int[2];
        int first = 0, without = 0;
        for (int k = 0; k < 4000 && passed[1] == 0; k++)
        {
            if (k == shutAt) b.Submit(SpaceOrder.Move(4, (gap * M, 0)));
            b.Step();
            for (int i = 0; i < 2; i++) if (passed[i] == 0 && b.Ships[i].Motion.Ymm > 0) passed[i] = Side(b.Ships[i].Motion);
            if (b.Ships[1].CurrentPlan is not { } plan) { if (first != 0 && passed[1] == 0) without++; }
            else if (first == 0) first = Side(plan.Frames.Select(f => f.M).First(m => m.Ymm > 0));
        }
        Assert.Equal(new[] { -1, side }, passed);
        Assert.Equal(-1, first); // with the Mandate, as long as that side is open
        Assert.True(side < 0 ? without < 10 : without >= 100, $"{without / 10} s without a way");
    }

    private static readonly ImmutableArray<SpaceShape> Street = ImmutableArray.Create(new SpaceShape(1, "large", ImmutableArray.Create(new Circle(-1200 * M, 0, 800 * M))), new SpaceShape(2, "large", ImmutableArray.Create(new Circle(2900 * M, 0, 2500 * M))));

    /// <summary>-1: past the first rock of the street on its left, 1: on its right.</summary>
    private static int Side(Motion m) => Math.Sign(m.Xmm + 1200 * M);
}
