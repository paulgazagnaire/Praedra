using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A beaten enemy goes home, openly and all together, and nobody has to hunt his cripples one by one. Rule sheet: m7-space-battle §30.14 (board order 213).</summary>
public class SpaceGoesHomeTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private static Withdrawal Head(int side, ulong number, AdmiralGrade grade = AdmiralGrade.Normal) => new(side, number, new ComputerAdmiral(side, grade, number));
    private static void Kill(SB b, int ship) { b.Ships[ship].HullLost = b.Ships[ship].Hull; b.Step(); Assert.True(b.Ships[ship].Gone); }

    // m7-space-battle T750: from which share on, that is drawn for each battle: over 200 numbers every one of the sixteen between 40 and 55 of 100 for the Collective, between 30 and 45 for the Hand, the same number always the same
    [Theory, InlineData(0, 30, 45), InlineData(1, 40, 55)]
    public void NotAtTheSameNumberEveryTime(int side, int least, int most)
    {
        foreach (var grade in Enum.GetValues<AdmiralGrade>())
        {
            var shares = Enumerable.Range(1, 200).Select(n => Head(side, (ulong)n, grade).Share(Real)).ToList();
            Assert.Equal(Enumerable.Range(least, most - least + 1), shares.Distinct().Order());
            Assert.Equal(shares, Enumerable.Range(1, 200).Select(n => Head(side, (ulong)n, grade).Share(Real)));
        }
        Assert.Equal(0, new Withdrawal(side, 1, new ComputerAdmiral(side, Real.Admirals[1] with { HandHomePercent = 0, CollectiveHomePercent = 0 }, 1)).Share(Real)); // 0 = never
    }

    // m7-space-battle T751: where a fight is about a ship or a place the enemy stays, for he can still win that or has to guard it; in every other fight of the game he goes home when he is beaten. Not in a chase, that has rules of its own
    [Fact]
    public void WhereItIsAboutSomethingHeStays()
    {
        var fights = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToList();
        foreach (var f in fights)
        {
            var scene = f.Scene(Design, Real);
            Assert.True((f.Task == "") == SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, 1) is Withdrawal, f.Id);
            Assert.IsType<ComputerAdmiral>(SpaceFight.Enemy(scene with { HotSide = 0 }, 1 - f.Side, AdmiralGrade.Normal, 1));
        }
        Assert.InRange(fights.Count(f => f.Task == ""), 5, fights.Count - 5);
    }

    /// <summary>Two big ships and two small ones of the Hand in the south, two big ones, a Hauler and two small ones of the Collective in the north, 9 km apart; nobody hurts anybody but the test.</summary>
    private static SB Even() => Fight(Harmless, 1, Open, At("Mandate", -1500, -4500, 0), At("Mandate", 1500, -4500, 0), At("Writ", -3000, -4500, 0), At("Writ", 3000, -4500, 0),
        At("Ark", -1500, 4500, 180), At("Rake", 1500, 4500, 180), At("Dodger", -3000, 4500, 180), At("Wasp", 3000, 4500, 180));

    // m7-space-battle T752: badly hurt, but with all his ships, he fights on; a second after his first big ship is destroyed all turn for home at once, only the fastest one with big guns, or his squadrons, keeps the others off, and goes too
    // when they are half through; nobody comes back, the battle is over when the last one has left, and the player has won
    [Theory, InlineData(AdmiralGrade.Easy, 2, 7), InlineData(AdmiralGrade.Normal, 2, 7), InlineData(AdmiralGrade.Hard, 2, 7), InlineData(AdmiralGrade.Normal, 5, -1)] // the Rake at a fifth: so little is left that the Wasp was on its way home by itself (§30.6), and it does not turn round to cover anybody
    public void AllTogetherAndForGood(AdmiralGrade grade, int hurt, int guard)
    {
        var b = Even(); var head = Head(1, 7, grade); var gone = new SortedSet<int>(); int went = -1;
        void Steps(int n)
        {
            for (int k = 0; k < n && b.Result == null; k++)
            {
                b.Step();
                foreach (var o in head.Think(b.View(1)))
                {
                    if (o.Ship < b.Ships.Count && gone.Contains(o.Ship)) Assert.Equal(SpaceOrderKind.Retreat, o.Kind);
                    if (o.Kind == SpaceOrderKind.Retreat && o.Ship < b.Ships.Count) gone.Add(o.Ship);
                    b.Submit(o);
                }
                if (went < 0 && head.Runs) went = b.Tick;
            }
        }
        Steps(20);
        b.Ships[4].Hull /= 5; b.Ships[5].Hull /= hurt; // 37 of 100 of what the player has are left
        Steps(100);
        Assert.False(head.Runs); Assert.Empty(gone); // a victory in which nothing was destroyed is none
        Kill(b, 6); Steps(30);
        Assert.False(head.Runs); // a small one does not count
        Kill(b, 4); int dead = b.Tick; Steps(15);
        Assert.True(head.Runs); Assert.InRange(went, dead, dead + 12); Assert.Equal(guard, head.Guard);
        Assert.Equal(new[] { 5, 7 }.Where(i => i != head.Guard), gone);
        while (b.Result == null && b.Tick < went + 3000) Steps(1);
        Assert.Equal((0, SpaceEndReason.Left), (b.Result!.Winner, b.Result.Reason));
        Assert.All(new[] { 5, 7 }, i => Assert.Equal(ShipFate.Left, b.Ships[i].Fate));
        Assert.EndsWith($"{went / 10} GoesHome", head.Story);
        output.WriteLine($"{grade}: went at {went}, over at {b.Tick}, guard {head.Guard}");
    }

    // m7-space-battle T753: a ship that has gone home by itself is not a destroyed one: his only other big ship left, he is far the weaker one, and he fights on
    [Fact]
    public void WhoLeftByItselfWasNotDestroyed()
    {
        var b = Even(); var head = Head(1, 7);
        for (int k = 0; k < 20; k++) b.Step();
        b.Ships[0].Hull -= 1000; b.Ships[5].Hull /= 5; b.Submit(SpaceOrder.Retreat(4));
        while (!b.Ships[4].Gone && b.Tick < 3000) { b.Step(); foreach (var o in head.Think(b.View(1))) if (o.Ship != 4) b.Submit(o); }
        Assert.Equal(ShipFate.Left, b.Ships[4].Fate);
        for (int k = 0; k < 100; k++) { b.Step(); foreach (var o in head.Think(b.View(1))) b.Submit(o); }
        Assert.False(head.Runs);
        Kill(b, 5); for (int k = 0; k < 15; k++) { b.Step(); head.Think(b.View(1)); }
        Assert.True(head.Runs);
    }

    // m7-space-battle T754: he judges by what he knows: an enemy out of sight counts as he was when he was seen last. Two Mandates that he saw as wrecks a moment ago do not drive him away; whom he never saw hurt counts whole
    [Theory, InlineData(true, false), InlineData(false, true)]
    public void OutOfSightTheyAreAsHeSawThem(bool sawThem, bool goes)
    {
        var b = Even(); var head = Head(1, 7);
        for (int k = 0; k < 20; k++) b.Step();
        head.Think(b.View(1) with { Tick = 1 });                          // everybody is there
        foreach (int i in new[] { 0, 1 }) b.Ships[i].Hull /= 10; b.Ships[5].Hull /= 2; // whole they are worth 186, so hurt 37, and he has 54 left
        Kill(b, 4);
        var v = b.View(1); var marks = v.Ships.Where(s => s.Side == 0 && !s.Class.Small).Select(s => new MarkView(s.Id, s.Class, s.Motion, v.Tick)).ToImmutableArray();
        var blind = v with { Ships = v.Ships.RemoveAll(s => s.Side == 0), Marks = marks };
        if (sawThem) { head.Think(v with { Tick = 11 }); Assert.False(head.Runs); }
        head.Think(blind with { Tick = 21 });
        Assert.Equal(goes, head.Runs);
    }

    // m7-space-battle T755: four fights of the game from two starts each in which he goes home, the plain leader for the player: he has lost a big ship by then, he never wins such a battle, nobody comes back, and more than one of them is there to turn for home
    [Theory, InlineData("the-canyon"), InlineData("rose-weather"), InlineData("thunderheads"), InlineData("no-cover")]
    public void InTheFightsOfTheGame(string id)
    {
        var f = SpaceFight.All(Design).Single(f => f.Id == id); int side = 1 - f.Side, went = 0; var said = new string[4];
        Parallel.For(0, said.Length, k =>
        {
            ulong n = (ulong)k + 1; var b = SB.Create(f.Scene(Design, Real, n), Real, n, false, true);
            ISpaceCommander you = new SimpleEnemy(f.Side); var foe = (Withdrawal)SpaceFight.Enemy(b.Scene, side, AdmiralGrade.Normal, n + 1_000_003); int at = -1, there = 0;
            while (b.Result == null)
            {
                b.Step(); foreach (var o in you.Think(b.View(f.Side))) b.Submit(o);
                foreach (var o in foe.Think(b.View(side)))
                {
                    if (at >= 0 && b.Tick > at && o.Ship < b.Ships.Count && b.Ships[o.Ship].CurrentOrder?.Kind == SpaceOrderKind.Retreat && b.View(side).Trapped == null) Assert.Equal(SpaceOrderKind.Retreat, o.Kind);
                    b.Submit(o);
                }
                if (at >= 0 || !foe.Runs) continue;
                at = b.Tick; there = b.Ships.Count(s => s.Side == side && !s.Gone);
                Assert.Contains(b.Ships, s => s.Side == side && !s.Class.Small && s.Fate == ShipFate.Destroyed);
            }
            said[k] = $"{id} {n}: over at {b.Tick / 10} s, winner {b.Result.Winner}" + (at < 0 ? "" : $", he went home at {at / 10} s with {there} ships, {b.Ships.Count(s => s.Side == side && s.Fate == ShipFate.Left)} left");
            if (at < 0) return;
            Assert.Equal(f.Side, b.Result.Winner); Interlocked.Increment(ref went);
        });
        foreach (string s in said) output.WriteLine(s);
        Assert.True(went > 0, "he never went home");
    }
}
