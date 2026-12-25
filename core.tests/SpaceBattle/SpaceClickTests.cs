using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Everybody gets about: one ordinary click for a whole fleet, and every kind of ship on every map. rule: m7-space-battle §25.7, §7.5 (the Admiral, 2026-12-25: "The Edict can get about")</summary>
public class SpaceClickTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Quiet = SpaceFights.With(p => p with { Guns = false, Fog = false });
    private static readonly SpaceData FromTheFile = SpaceFights.With(p => p with { Guns = false, Fog = false, StartLeastM = 100_000 }); // both sides start where the file of the place has them
    private const int LateTicks = 200, HeldTicks = 150;         // under way after 20 s; nobody stands for longer than 15 s
    private const int LateMost = 5, StoodMost = 15;             // T270, of 1,143 ships; before 35 and 87. The goal is none
    private const long UnderWayMm = 100_000, NearMm = 500_000;  // it has flown 100 m, or its nose has come round by 10 degrees; within 500 m of its place it may stand
    private const long HardlyMm = 1_500;                        // less than that in a tick, 15 m/s, and turning by less than a degree a second: it stands

    /// <summary>Where a click so far to the right and ahead of the middle of the fleet sends each ship: they keep their places to one another, as the battle screen does it.</summary>
    private static ImmutableArray<SpaceOrder> Click(SB b, int side, long right, long ahead)
    {
        var mine = b.Ships.Where(s => s.Side == side).ToList();
        long x = mine.Sum(s => s.Motion.Xmm) / mine.Count, y = mine.Sum(s => s.Motion.Ymm) / mine.Count;
        int to = SpaceMath.Direction(-x, -y);
        long dx = SpaceMath.Scale(ahead * M, SpaceMath.Sin(to)) + SpaceMath.Scale(right * M, SpaceMath.Cos(to)), dy = SpaceMath.Scale(ahead * M, SpaceMath.Cos(to)) - SpaceMath.Scale(right * M, SpaceMath.Sin(to));
        return Formation.InTurn(b.View(side), mine.Select(s => SpaceOrder.Move(s.Id, (s.Motion.Xmm + dx, s.Motion.Ymm + dy))).ToList());
    }

    /// <summary>Two minutes after one click: how many ships were not under way after 20 s, how many stood somewhere for longer than 15 s, and the longest time one stood, ticks.</summary>
    private static (int Ships, int Late, int Stood, int Longest) Clicked(string fight, int side, long right, long ahead)
    {
        var b = SB.Create(SpaceFight.Load(Design, fight).Scene(Design, Quiet) with { Squadrons = ImmutableArray<SquadronStart>.Empty }, Quiet, 1, false, true);
        var orders = Click(b, side, right, ahead);
        foreach (var o in orders) b.Submit(o);
        Motion[] from = b.Ships.Select(s => s.Motion).ToArray(), last = from.ToArray();
        int[] still = new int[b.Ships.Count], longest = new int[b.Ships.Count], way = new int[b.Ships.Count];
        for (int k = 1; k <= 1200; k++)
        {
            b.Step();
            foreach (var o in orders)
            {
                var s = b.Ships[o.Ship]; var m = s.Motion;
                if (way[s.Id] == 0 && (Away(m, from[s.Id].Xmm, from[s.Id].Ymm) > UnderWayMm || Off(m.H, from[s.Id].H) > 10 * Deg)) way[s.Id] = k;
                bool goes = s.Order != null && (s.CurrentPlan != null || s.Search != null || s.WaitsFor != null || s.RetryAt >= 0) && Away(m, o.Points[^1].X, o.Points[^1].Y) > NearMm;
                still[s.Id] = goes && Away(m, last[s.Id]) < HardlyMm && Off(m.H, last[s.Id].H) * 10 < Deg ? still[s.Id] + 1 : 0;
                longest[s.Id] = Math.Max(longest[s.Id], still[s.Id]);
                last[s.Id] = m;
            }
        }
        var far = orders.Where(o => Away(from[o.Ship], o.Points[^1].X, o.Points[^1].Y) > 1000 * M).Select(o => o.Ship).ToList();
        return (far.Count, far.Count(i => way[i] == 0 || way[i] > LateTicks), far.Count(i => longest[i] > HeldTicks), far.Count == 0 ? 0 : far.Max(i => longest[i]));
    }

    // m7-space-battle T269: the eight of "What the Hand Left" and the eight of "Night Shift", one ordinary click for all: 20 s later all are under way, and nobody stands for longer than 15 s to let
    // another one pass. Before, the Edict and the Mandate stood for up to 108 s
    [Theory]
    [InlineData("what-the-hand-left", 0, 0, 4000)]
    [InlineData("what-the-hand-left", 0, 3000, 3500)]
    [InlineData("what-the-hand-left", 0, -3500, 2000)]
    [InlineData("what-the-hand-left", 0, 0, 9000)]
    [InlineData("night-shift", 1, 0, 4000)]
    [InlineData("night-shift", 1, 3000, 3500)]
    public void EightShipsOneClick(string fight, int side, long right, long ahead)
    {
        var (ships, late, stood, longest) = Clicked(fight, side, right, ahead);
        Assert.Equal(8, ships);
        Assert.True(late == 0 && stood == 0, $"{late} not under way after 20 s, {stood} stood for longer than 15 s, the longest {longest / 10} s");
    }

    // m7-space-battle T270: the same for both sides of all named fights, nine places each, some of them behind the enemy: 216 clicks, 1,143 ships
    [Fact, Trait("Category", "Play")]
    public void EveryFleetNinePlaces()
    {
        (long Right, long Ahead)[] places = { (0, 4000), (3000, 3500), (-3500, 2000), (0, 9000), (4000, 8000), (-4000, 8000), (6000, 0), (-6000, 0), (0, 14000) };
        var clicks = (from f in SpaceFight.All(Design) from side in new[] { 0, 1 } from p in places select (f.Id, Side: side, p.Right, p.Ahead)).ToArray();
        var got = new (int Ships, int Late, int Stood, int Longest)[clicks.Length];
        Parallel.For(0, clicks.Length, i => got[i] = Clicked(clicks[i].Id, clicks[i].Side, clicks[i].Right, clicks[i].Ahead));
        string bad = string.Join("\n", clicks.Select((c, i) => (c, g: got[i])).Where(x => x.g.Late + x.g.Stood > 0).Select(x => $"{x.c}: late {x.g.Late}, stood {x.g.Stood}, longest {x.g.Longest / 10} s"));
        Assert.True(got.Sum(g => g.Late) <= LateMost && got.Sum(g => g.Stood) <= StoodMost, $"of {got.Sum(g => g.Ships)} ships late {got.Sum(g => g.Late)}, stood {got.Sum(g => g.Stood)}\n{bad}");
    }

    // the middle two thirds of the field: five columns and three rows, in hundredths of its radius
    private static readonly int[] Columns = { -50, -25, 0, 25, 50 }, Rows = { -40, 0, 40 };
    private const long NearerM = 3000;

    /// <summary>One ship alone on this map, from the start of its fleet, sent to 15 places: those it was refused, and those it had not come 3 km nearer to after two minutes (half the way, if that is less).</summary>
    private static List<string> Lost(string name, SpaceGround ground, string foe)
    {
        var bad = new List<string>();
        var scene = SpaceScene.Of(ground, new SpaceFleet(ImmutableArray.Create(new FleetShip(name))), new SpaceFleet(ImmutableArray.Create(new FleetShip(foe))), -1, 0, FromTheFile);
        scene = scene with { Ships = scene.Ships[..1], Squadrons = ImmutableArray<SquadronStart>.Empty };
        foreach (int c in Columns) foreach (int r in Rows)
        {
            var b = SB.Create(scene, Quiet, 1, false, true);
            var s = b.Ships[0];
            var to = (X: scene.RadiusMm * c / 100, Y: scene.RadiusMm * r / 100);
            b.Submit(SpaceOrder.Move(0, to));
            var from = s.Motion;
            b.Step();
            bool refused = b.DrainEvents().Any(e => e is OrderRefused);
            if (s.CurrentOrder is { } o) to = o.Points[^1]; // a hole among the rocks that it is too long for: the nearest place outside
            long far = Away(from, to.X, to.Y);
            for (int k = 0; k < 1200 && !refused && (k < 5 || s.Order != null); k++) { b.Step(); refused = b.DrainEvents().Any(e => e is OrderRefused); }
            long nearer = far - Away(s.Motion, to.X, to.Y);
            if (refused) bad.Add($"{name} {ground.Id} ({c}, {r}) refused");
            else if (nearer < Math.Min(NearerM * M, far / 2)) bad.Add($"{name} {ground.Id} ({c}, {r}) {nearer / M} m nearer");
        }
        return bad;
    }
    // still open: the way round is long there, for the longest ship alone. A place leaves this list when its map is wider; none may join it
    private static readonly string[] LongWayRound = { "Edict drain (-50, -40)", "Edict drain (-50, 0)", "Edict harvested (-50, 0)", "Edict harvested (50, 40)", "Edict shallows (0, 40)" };

    // m7-space-battle T271: every class gets to 15 places in the middle two thirds of each of the twelve maps: no order is refused, and after two minutes it is 3 km nearer.
    // From the start in the file of the place: this is about the ways among its stones, how near two fleets start is T208.
    // Before, the Ice Field refused 13 of 15 to the Edict, and the Yard refused the open place behind its dock to every ship
    [Fact, Trait("Category", "Play")]
    public void EveryClassGetsAbout()
    {
        var jobs = (from n in Quiet.Names where Quiet[n].Fighter == null from g in SpaceGround.All(Design) select (Name: n, Ground: g)).ToArray();
        var bad = new List<string>[jobs.Length];
        Parallel.For(0, jobs.Length, i => bad[i] = Lost(jobs[i].Name, jobs[i].Ground, Quiet[jobs[i].Name].Side == 0 ? "Wasp" : "Writ"));
        var lost = bad.SelectMany(x => x).Where(x => x.EndsWith("refused", StringComparison.Ordinal) || !LongWayRound.Any(w => x.StartsWith(w, StringComparison.Ordinal))).ToList();
        Assert.True(lost.Count == 0, string.Join("\n", lost));
    }
}
