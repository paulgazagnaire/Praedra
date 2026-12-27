using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Easy: a beginner commands it, and one can see the beginner's mistakes. Rule sheet: m7-space-battle §30.12 (board order 177).</summary>
public class SpaceBeginnerTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static readonly SpaceFight[] Led = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();

    /// <summary>The simple leader against Easy; each order of the beginner before it is given.</summary>
    private static SB Fight(SpaceFight fight, ulong n, int ticks, Action<SB, SpaceView, SpaceOrder> order)
    {
        var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); int side = 1 - fight.Side;
        ISpaceCommander mine = new SimpleEnemy(fight.Side), foe = SpaceFight.Enemy(scene, side, AdmiralGrade.Easy, n);
        while (b.Result == null && b.Tick < ticks)
        {
            b.Step();
            var view = b.View(side);
            foreach (var o in foe.Think(view)) { order(b, view, o); b.Submit(o); }
            foreach (var o in mine.Think(b.View(fight.Side))) b.Submit(o);
        }
        return b;
    }

    private static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);

    // m7-space-battle T655: its big ships set out one after another, the best one first, the next one OneByOneS later; one that has an enemy nearly in reach waits for nothing; and nobody is forgotten at home
    [Fact]
    public void TheBeginnersShipsComeOneAfterAnother()
    {
        int gap = Real.Admirals[(int)AdmiralGrade.Easy].OneByOneS, apart = 0;
        Assert.True(gap > 0);
        Parallel.ForEach(Led, fight =>
        {
            var first = new SortedDictionary<int, int>(); var told = new SortedDictionary<int, bool>();
            var b = Fight(fight, 1, 3000, (b, _, o) =>
                {
                    if (o.Ship >= b.Ships.Count || b.Ships[o.Ship].Class.Small || o.Kind == SpaceOrderKind.Behaviour) return;
                    told.TryAdd(o.Ship, true);
                    if (o.Kind is not (SpaceOrderKind.Move or SpaceOrderKind.Attack) || !first.TryAdd(o.Ship, b.Tick)) return;
                    var s = b.Ships[o.Ship]; if (b.Ships.Any(f => f.Side == fight.Side && !f.Gone && Far(s.Motion, f.Motion) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + 1_000_000)) return; // 600 m, and it thinks for a second before it says so
                    int before = b.Ships.Count(x => x.Side != fight.Side && !x.Class.Small && !Picture.Carrier(x.Class) && (-x.Class.Worth, x.Id).CompareTo((-s.Class.Worth, s.Id)) < 0);
                    Assert.True(b.Tick >= before * gap * 10, $"{fight.Id}: {s.Class.Name}, {before} go before it, sets out at {b.Tick / 10} s ({o.Kind})");
                    if (before > 0) Interlocked.Increment(ref apart);
                });
            Assert.All(b.Ships.Where(s => s.Side != fight.Side && !s.Class.Small && !s.Gone), s => Assert.True(told.ContainsKey(s.Id), $"{fight.Id}: {s.Class.Name} was forgotten at home"));
        });
        output.WriteLine($"{apart} set out later than the first");
        Assert.True(apart >= 5, $"only {apart} set out later than the first");
    }

    // m7-space-battle T656: each of its ships takes the nearest enemy that it sees and keeps at it until that one is gone or out of sight; no fighting ship guards another one
    [Fact]
    public void EachTakesTheNearest()
    {
        int attacks = 0;
        Parallel.ForEach(Led, fight => Fight(fight, 2, 3000, (b, view, o) =>
        {
            if (o.Ship >= b.Ships.Count) return; // a squadron
            var c = b.Ships[o.Ship].Class; // whoever only carries squadrons or troops, or is what the battle is about, keeps behind the biggest friend whoever commands (§30.5, §30.9)
            Assert.True(o.Kind != SpaceOrderKind.Escort || c.Batteries.IsEmpty || c.Small && c.Hangar > 0 || Picture.Carrier(c) || b.Scene.Task is { } task && task.Ships.Contains(o.Ship), $"{fight.Id}, {b.Tick / 10} s: {c.Name} is told to guard somebody");
            if (o.Kind != SpaceOrderKind.Attack || view.Broken == 1 - fight.Side) return; // the last ones go for whom they can still hurt, whoever commands (§30.6)
            var s = b.Ships[o.Ship]; var seen = view.Ships.Where(f => f.Side == fight.Side).ToList();
            string who = $"{fight.Id}, {b.Tick / 10} s: {s.Class.Name} {s.Id}";
            Assert.True(Far(s.Motion, seen.Single(f => f.Id == o.Target).Motion) <= seen.Min(f => Far(s.Motion, f.Motion)) + 600_000, $"{who} goes past the nearest"); // it thinks for a second before it says so
            Assert.False(s.CurrentOrder is { Kind: SpaceOrderKind.Attack } old && old.Target != o.Target && seen.Exists(f => f.Id == old.Target), $"{who} leaves the one it was at");
            Interlocked.Increment(ref attacks);
        }));
        output.WriteLine($"{attacks} attack orders");
        Assert.True(attacks > 100);
    }
}
