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

    // m7-space-battle T655: his best ship sets out at once, the other big ones one after another, 15 to 35 s apart, and the last at 75 s: nobody stands at home for longer. Who has an enemy nearly in reach waits for nothing
    [Fact]
    public void TheBeginnersShipsComeOneAfterAnother()
    {
        const int Least = 15, Last = 75, Second = 10; // of time to think, too
        int apart = 0;
        Parallel.ForEach(Led, fight =>
        {
            var first = new SortedDictionary<int, (int At, bool Waited)>(); var told = new SortedSet<int>();
            var b = Fight(fight, 1, (Last + 5) * Second, (b, _, o) =>
            {
                if (o.Ship >= b.Ships.Count || b.Ships[o.Ship].Class.Small || o.Kind == SpaceOrderKind.Behaviour) return;
                told.Add(o.Ship);
                var s = b.Ships[o.Ship]; if (o.Kind is not (SpaceOrderKind.Move or SpaceOrderKind.Attack) || first.ContainsKey(o.Ship)) return;
                first[o.Ship] = (b.Tick, !b.Ships.Any(f => f.Side == fight.Side && !f.Gone && Far(s.Motion, f.Motion) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + 1_000_000)); // 600 m, and it thinks for a second before it says so
            });
            var big = b.Ships.Where(s => s.Side != fight.Side && !s.Class.Small && !Picture.Carrier(s.Class) && !(b.Scene.Task is { } task && task.Ships.Contains(s.Id))).ToList();
            Assert.True(first[big.OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).First().Id].At <= 2 * Second, $"{fight.Id}: the best one does not go first");
            var times = big.Where(s => first.ContainsKey(s.Id) && first[s.Id].Waited).Select(s => first[s.Id].At).Order().ToList();
            for (int i = 1; i < times.Count; i++)
            {
                Assert.True(times[i] - times[i - 1] >= (Least - 1) * Second || times[i] >= (Last - 1) * Second, $"{fight.Id}: two set out at {times[i - 1] / Second} and {times[i] / Second} s");
                Interlocked.Increment(ref apart);
            }
            Assert.All(big.Where(s => !s.Gone), s => Assert.True(told.Contains(s.Id), $"{fight.Id}: {s.Class.Name} stands at home after {Last} s"));
        });
        output.WriteLine($"{apart} set out later than the first");
        Assert.True(apart >= 10, $"only {apart} set out later than the first");
    }

    // m7-space-battle T655: another start, another one that follows first; the same start, the same
    [Fact]
    public void NobodyKnowsWhoFollows()
    {
        var fight = Led.Single(f => f.Id == "what-the-hand-left");
        string Row(ulong n) { var row = new List<int>(); Fight(fight, n, 400, (b, _, o) => { if (o.Ship < b.Ships.Count && !b.Ships[o.Ship].Class.Small && o.Kind == SpaceOrderKind.Move && !row.Contains(o.Ship)) row.Add(o.Ship); }); return string.Join(" ", row); }
        var rows = Enumerable.Range(1, 6).Select(n => Row((ulong)n)).ToList();
        output.WriteLine(string.Join("; ", rows));
        Assert.True(rows.Distinct().Count() >= 3, string.Join("; ", rows));
        Assert.Equal(rows[0], Row(1));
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
