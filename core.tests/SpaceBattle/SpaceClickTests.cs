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
}
