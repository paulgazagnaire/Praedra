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
    private static SB Fight(SpaceFight fight, ulong n, int ticks, Action<SB, SpaceView, SpaceOrder>? order, ISpaceCommander? leads = null, ISpaceCommander? his = null)
    {
        var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); int side = 1 - fight.Side;
        ISpaceCommander mine = leads ?? new SimpleEnemy(fight.Side), foe = his ?? SpaceFight.Enemy(scene, side, AdmiralGrade.Easy, n);
        while (b.Result == null && b.Tick < ticks)
        {
            b.Step();
            var view = b.View(side);
            foreach (var o in foe.Think(view)) { order?.Invoke(b, view, o); b.Submit(o); }
            foreach (var o in mine.Think(b.View(fight.Side))) b.Submit(o);
        }
        return b;
    }

    /// <summary>The time between two of his ships in this fight, in seconds: its own, or the dial.</summary>
    private static int Gap(SpaceFight fight) => fight.EasyGapS > 0 ? fight.EasyGapS : Real.Admirals[(int)AdmiralGrade.Easy].OneByOneS;

    private static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);

    // m7-space-battle T655: his best ship sets out at once, the other big ones one after another, 15 to 35 s apart (or as the fight says), in a big fleet closer together, so that the last is off at 75 s; never two at once, and nobody stands at home for longer. Who has an enemy nearly in reach waits for nothing
    [Fact]
    public void TheBeginnersShipsComeOneAfterAnother()
    {
        const int Least = 5, Last = 75, Second = 10; // seven big ships, the shortest wait after the longest ones: 5.9 s. A second is its time to think, too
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
            var big = b.Ships.Where(s => s.Side != fight.Side && !b.Scene.Ships[s.Id].Waits && !s.Class.Small && !Picture.Carrier(s.Class) && !(b.Scene.Task is { } task && task.Ships.Contains(s.Id))).ToList();
            Assert.True(first[big.OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).First().Id].At <= 2 * Second, $"{fight.Id}: the best one does not go first");
            var times = big.Where(s => first.ContainsKey(s.Id) && first[s.Id].Waited).Select(s => first[s.Id].At).Order().ToList();
            for (int i = 1; i < times.Count; i++)
            {
                Assert.True(times[i] - times[i - 1] >= (Least - 1) * Second, $"{fight.Id}: two set out at {times[i - 1] / Second} and {times[i] / Second} s");
                Interlocked.Increment(ref apart);
            }
            Assert.All(big.Where(s => !s.Gone), s => Assert.True(told.Contains(s.Id), $"{fight.Id}: {s.Class.Name} stands at home after {Last} s"));
        });
        output.WriteLine($"{apart} set out later than the first");
        Assert.True(apart >= 10, $"only {apart} set out later than the first");
    }

    // m7-space-battle T704 (§30.12): in the two fights where the ship that must get away is his best one, a beginner does not keep it back: it sets out in the middle of the row, as is drawn, never first, for the battle ends with it, and never last, and it flies at the enemy
    // and hides behind nobody
    [Theory, InlineData("no-way-out", "Homeward"), InlineData("out-of-the-dust", "Mandate")]
    public void HisBestShipDoesNotHide(string id, string name)
    {
        var fight = Led.Single(f => f.Id == id);
        var places = new SortedSet<int>();
        for (ulong n = 1; n <= 8; n++)
        {
            var first = new SortedDictionary<int, int>(); var hid = 0; var fought = 0;
            var b = Fight(fight, n, 800, (b, _, o) =>
            {
                if (o.Ship >= b.Ships.Count || b.Ships[o.Ship].Class.Small) return;
                if (o.Kind is SpaceOrderKind.Move or SpaceOrderKind.Attack) first.TryAdd(o.Ship, b.Tick);
                if (b.Ships[o.Ship].Class.Name != name) return;
                if (o.Kind == SpaceOrderKind.Escort) hid++; else if (o.Kind == SpaceOrderKind.Attack) fought++;
            });
            int best = b.Ships.Single(s => s.Side != fight.Side && s.Class.Name == name).Id;
            Assert.Contains(best, b.Scene.Task!.Ships);
            Assert.Equal((0, true), (hid, fought > 0));
            int place = first.OrderBy(f => f.Value).ThenBy(f => f.Key).ToList().FindIndex(f => f.Key == best);
            Assert.InRange(place, 1, Math.Max(1, b.Ships.Count(s => s.Side != fight.Side && !s.Class.Small) - 2)); places.Add(place);
            Assert.InRange(first[best], 50, place * (Gap(fight) + 10) * 10 + 20); // as much later as the fight says, up to 10 s more for each ship before it, and it thinks; sooner when an enemy was nearly in reach
        }
        Assert.Equal(id == "no-way-out" ? [1, 2] : [1], places); // four big ones: second or third; three: second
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

    // m7-space-battle T655 (column easy_gap_s): a fight can have its own time between two of his ships; it counts for nobody else than the beginner, the print of the fight changes with it, and the record keeps it
    [Fact]
    public void AFightCanHaveItsOwnGap()
    {
        var fight = Led.Single(f => f.Id == "burn-the-books"); // two that follow, no shrinking up to 75 s
        int Second(int gap, ulong n)
        {
            var first = new SortedDictionary<int, int>();
            Fight(fight with { EasyGapS = gap }, n, 600, (b, _, o) => { if (o.Ship < b.Ships.Count && !b.Ships[o.Ship].Class.Small && o.Kind is SpaceOrderKind.Move or SpaceOrderKind.Attack) first.TryAdd(o.Ship, b.Tick); });
            return first.Values.Order().ElementAt(1);
        }
        for (ulong n = 1; n <= 4; n++) { Assert.InRange(Second(12, n), 20, 230); Assert.InRange(Second(45, n), 300, 560); } // 2 to 22 s, 35 to 55 s, and a second to think; the last of three at 75 s pulls it nearer
        Assert.NotEqual((fight with { EasyGapS = 12 }).Print, (fight with { EasyGapS = 45 }).Print);
        IReadOnlyList<string> Kept(int gap) { var b = SB.Create((fight with { EasyGapS = gap }).Scene(Design, Real, 1), Real, 1, false, true); b.Step(); return b.Record.Lines(); }
        Assert.Contains("gap 45", Kept(45)); Assert.DoesNotContain(Kept(0), l => l.StartsWith("gap", StringComparison.Ordinal));
        Assert.Equal(Kept(45), SpaceRecord.Of(Kept(45)).Lines());
    }

    // m7-space-battle T656: each of its ships takes the nearest enemy that it sees and keeps at it until that one is gone or out of sight; no fighting ship guards another one, but for the one small ship that stays beside his best one, the
    // one that rushes ahead (§30.15, order 201); without that order nobody guards anybody
    [Theory, InlineData(0), InlineData(1)]
    public void EachTakesTheNearest(int escorts)
    {
        int attacks = 0;
        Assert.Equal(1, Real.Admirals[(int)AdmiralGrade.Easy].Escorts);
        Parallel.ForEach(Led, fight => Fight(fight, 2, 1500, (b, view, o) =>
        {
            if (o.Ship >= b.Ships.Count) return; // a squadron
            var c = b.Ships[o.Ship].Class; // whoever only carries squadrons or troops, or is what the battle is about, keeps behind the biggest friend whoever commands (§30.5, §30.9)
            Assert.True(o.Kind != SpaceOrderKind.Escort || c.Batteries.IsEmpty || c.Small && c.Hangar > 0 || Picture.Carrier(c) || b.Scene.Task is { } task && task.Ships.Contains(o.Ship)
                || escorts == 1 && c.Small && o.Target == Best(b, 1 - fight.Side) && !b.Ships.Any(x => x.Id != o.Ship && x.Side == 1 - fight.Side && !x.Gone && x.Class is { Small: true, Hangar: 0 } && x.CurrentOrder is { Kind: SpaceOrderKind.Escort } g && g.Target == o.Target), $"{fight.Id}, {b.Tick / 10} s: {c.Name} is told to guard somebody");
            if (o.Kind != SpaceOrderKind.Attack || view.Broken == 1 - fight.Side) return; // the last ones go for whom they can still hurt, whoever commands (§30.6)
            var s = b.Ships[o.Ship]; var seen = view.Ships.Where(f => f.Side == fight.Side).ToList();
            string who = $"{fight.Id}, {b.Tick / 10} s: {s.Class.Name} {s.Id}";
            Assert.True(Far(s.Motion, seen.Single(f => f.Id == o.Target).Motion) <= seen.Min(f => Far(s.Motion, f.Motion)) + 600_000, $"{who} goes past the nearest"); // it thinks for a second before it says so
            Assert.False(s.CurrentOrder is { Kind: SpaceOrderKind.Attack } old && old.Target != o.Target && seen.Exists(f => f.Id == old.Target), $"{who} leaves the one it was at");
            Interlocked.Increment(ref attacks);
        }, his: new ComputerAdmiral(1 - fight.Side, Real.Admirals[(int)AdmiralGrade.Easy] with { Escorts = escorts }, 2)));
        output.WriteLine($"{attacks} attack orders");
        Assert.True(attacks > 40);
    }

    private static int Best(SB b, int side) => b.Ships.Where(s => s.Side == side && !s.Class.Small && !(b.Scene.Task?.Docks(s.Id) ?? false)).OrderByDescending(s => s.Class.Worth).ThenBy(s => s.Id).Select(s => s.Id).FirstOrDefault(-1);

    /// <summary>One tap and not one order more: all go and look, and when the first enemy comes into sight the whole fleet is told to attack the one nearest to its biggest ship, as a tap in the game does (§19.6).</summary>
    private sealed class OneTap(int side) : ISpaceCommander
    {
        private bool _told;

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            if (_told) return [];
            var own = v.Ships.Where(s => s.Side == side).ToList(); var foes = v.Ships.Where(s => s.Side != side).ToList();
            if (own.Count == 0) return [];
            if (foes.Count == 0) return own.Where(s => s.Order == null).Select(s => SpaceOrder.Move(s.Id, v.Marks.FirstOrDefault() is { } m ? (m.Motion.Xmm, m.Motion.Ymm) : (-s.Motion.Xmm / 2, -s.Motion.Ymm / 2))).ToList();
            _told = true;
            var first = own.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First();
            return SB.AttackTogether(v, own.Select(s => s.Id), foes.OrderBy(f => Far(f.Motion, first.Motion)).ThenBy(f => f.Id).First().Id);
        }
    }

    // the fights T658 was counted with, 52 battles together. A fight that came later answers for itself (EasyIsEasyInTheFightsThatCameSince)
    private static readonly string[] Thirteen = { "two-lamps", "no-cover", "river-of-stone", "the-convoy", "rose-weather", "between-the-floes", "no-way-out", "thunderheads", "the-canyon", "among-the-dead", "night-shift", "what-the-hand-left", "burn-the-books" };

    // m7-space-battle T658: easy is easy (board order 177): over the thirteen named fights that had fleets then, four starts each, the simple leader wins 75 to 85 of 100 and one single tap at least 50. Counted with 96 starts each
    // (space-fights.csv, counted_easy); 52 battles are worth plus or minus 6 of 100, so this asks for 33 to 50 of them, and for 23
    [Theory, InlineData(true, 33, 50), InlineData(false, 23, 52), Trait("Category", "Play")]
    public void EasyIsEasy(bool led, int least, int most)
    {
        var fights = Thirteen.Select(id => Led.Single(f => f.Id == id)).ToArray();
        Easy(fights, 4 * fights.Length, led, least, most);
    }

    // m7-space-battle T658: the same question, with the same marks, to the fights that have come since: 52 battles together again, shared out evenly among them
    [Theory, InlineData(true, 33, 50), InlineData(false, 23, 52), Trait("Category", "Play")]
    public void EasyIsEasyInTheFightsThatCameSince(bool led, int least, int most) => Easy(Led.Where(f => !Thirteen.Contains(f.Id)).ToArray(), 52, led, least, most);

    private void Easy(SpaceFight[] fights, int battles, bool led, int least, int most)
    {
        var ends = new (bool Won, SpaceEndReason Why)[battles];
        Parallel.For(0, ends.Length, k => // every battle has its own numbers: the order in which they are fought changes nothing
        {
            var fight = fights[k % fights.Length]; var b = Fight(fight, 300 + (ulong)(k / fights.Length), int.MaxValue, null, led ? null : new OneTap(fight.Side));
            ends[k] = (b.Result!.Winner == fight.Side, b.Result.Reason);
        });
        int won = ends.Count(e => e.Won);
        output.WriteLine($"{won} of {ends.Length}: " + string.Join(", ", fights.Select((f, i) => $"{f.Id} {ends.Where((_, k) => k % fights.Length == i).Count(e => e.Won)}")));
        Assert.InRange(won, least, most);
        if (led) Assert.DoesNotContain(ends, e => e.Why == SpaceEndReason.Cap);
    }
}
