using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer admiral in an even fight: all its big ships at the same enemy, and each may step aside for a moment. Rule sheet: m7-space-battle §30.4, All at one (board order 219).</summary>
public class SpaceOneTargetTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private static SpaceScene Even(ulong n) => SpaceScene.Of(SpaceGround.Load(Design, n % 2 == 0 ? "shallows" : "night"), SpaceFleet.Parse("Decree+Decree II+Statute+Warrant*2+Writ"), SpaceFleet.Parse("Rake*2+Grudge+Hauler+Wasp*3"), -1, n, Real);

    /// <summary>What the big ships of the computer do in the fight, once a second: how often two or more of them attack, how often all of those the same one, how often one flies to a place, and how often one that came back from there went for the enemy that the others were at.</summary>
    private static (int Two, int Same, int Aside, int Back, int BackToSame, int Fire, int AllFire, int LongestAside) Watch(AdmiralGrade grade, bool one)
    {
        int two = 0, same = 0, aside = 0, back = 0, backToSame = 0, fire = 0, allFire = 0, longest = 0; object door = new();
        Parallel.For(1, 5, k =>
        {
            ulong n = (ulong)(k + 1) / 2; int seat = k % 2;
            var b = SB.Create(Even(n), Real, n, false, true); var head = new ComputerAdmiral(seat, Real.Admirals[(int)grade] with { OneTarget = one }, n); var plain = new SimpleEnemy(1 - seat);
            bool met = false; var was = new SortedDictionary<int, bool>(); var shots = new List<TurnFired>(); var since = new SortedDictionary<int, int>();
            while (b.Result == null && b.Tick < 2400)
            {
                b.Step();
                foreach (var o in head.Think(b.View(seat)).Concat(plain.Think(b.View(1 - seat)))) b.Submit(o);
                bool Big(int id) => id >= 0 && id < b.Ships.Count && !b.Ships[id].Class.Small;
                var heavy = b.DrainEvents().OfType<TurnFired>().Where(e => e.Gun != GunKind.Ciws && Big(e.Ship)).ToList();
                met |= heavy.Count > 0; shots.AddRange(heavy.Where(e => b.Ships[e.Ship].Side == seat && Big(e.Target)));
                if (b.Tick % 50 == 0)
                {
                    int ships = shots.Select(e => e.Ship).Distinct().Count(); // in five seconds: is there one enemy that each of those that fire has fired at
                    if (ships > 1) { Interlocked.Increment(ref fire); if (shots.GroupBy(e => e.Target).Any(g => g.Select(e => e.Ship).Distinct().Count() == ships)) Interlocked.Increment(ref allFire); }
                    shots.Clear();
                }
                if (!met || b.Tick % 10 != 0) continue;
                var big = b.Ships.Where(s => s.Side == seat && !s.Gone && !s.Class.Small).ToList();
                var at = big.Where(s => s.CurrentOrder is { Kind: SpaceOrderKind.Attack }).Select(s => (s.Id, s.CurrentOrder!.Target)).ToList();
                if (at.Count > 1 && !big.Exists(s => s.CurrentOrder is { Kind: SpaceOrderKind.Retreat })) { Interlocked.Increment(ref two); if (at.All(a => a.Target == at[0].Target)) Interlocked.Increment(ref same); }
                foreach (var s in big)
                {
                    bool moves = s.CurrentOrder is { Kind: SpaceOrderKind.Move };
                    if (moves) { Interlocked.Increment(ref aside); since.TryAdd(s.Id, b.Tick); lock (door) longest = Math.Max(longest, (b.Tick - since[s.Id]) / 10); } else since.Remove(s.Id);
                    if (was.GetValueOrDefault(s.Id) && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && at.Exists(a => a.Id != s.Id)) { Interlocked.Increment(ref back); if (at.Exists(a => a.Id != s.Id && a.Target == o.Target)) Interlocked.Increment(ref backToSame); }
                    was[s.Id] = moves;
                }
            }
        });
        return (two, same, aside, back, backToSame, fire, allFire, longest);
    }

    // m7-space-battle T780: the even fleets of T306, two starts, both seats, four minutes, against the simple leader: whenever two or more of its big ships attack and none of them leaves, they attack the same enemy, at least 95 of 100
    // times; without the rule it was less than 70. They still step aside, none for longer than a minute without a break, and whoever did goes back to the enemy that the others are at. It asks about orders: what the guns hit is printed
    // (all that fire at one enemy: 54 of 100 without the rule, 59 to 62 with it over 96 battles, four battles are too few to ask for that)
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void AllAtOneAndEachMayStepAside(AdmiralGrade grade)
    {
        var with = Watch(grade, true); var without = Watch(grade, false);
        output.WriteLine($"with {with}, without {without}");
        Assert.True(with.Two > 100 && without.Two > 100);
        Assert.True(with.Same * 100 >= with.Two * 95, $"{with}"); Assert.True(without.Same * 100 < without.Two * 70, $"{without}");
        Assert.True(with.Aside * 4 > without.Aside, $"{with.Aside} of {without.Aside}");
        Assert.True(with.LongestAside <= 60, $"{with.LongestAside} s aside"); // one was away for 201 s, from place to place
        Assert.True(with.Back >= 5 && with.BackToSame * 100 >= with.Back * 90, $"{with}");
    }

    // m7-space-battle T781: the same fleets, twelve battles: a badly hurt big ship is told to leave, and the nearest big friend turns to the enemy that is nearest to it (order 87). As long as the one who leaves is on its way and that
    // enemy is in sight, the friend is not called back to the enemy that the others are at. Before, it was called back within four seconds
    [Fact]
    public void WhoCoversAFriendIsNotCalledBack()
    {
        int covers = 0, elsewhere = 0, calledBack = 0;
        Parallel.For(0, 12, k =>
        {
            ulong n = 1 + (ulong)k / 2; int seat = k % 2;
            var b = SB.Create(Even(n), Real, n, false, true); var head = new ComputerAdmiral(seat, AdmiralGrade.Normal, n); var plain = new SimpleEnemy(1 - seat);
            var by = new SortedDictionary<int, (int Leaver, int At)>();
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step(); b.DrainEvents();
                foreach (var o in plain.Think(b.View(1 - seat))) b.Submit(o);
                var view = b.View(seat); var orders = head.Think(view).ToList();
                foreach (var (friend, c) in by.ToList()) if (b.Ships[c.Leaver].Gone || b.Ships[c.At].Gone || !view.Ships.Any(s => s.Id == c.At) || b.Ships[friend].CurrentOrder is not { Kind: SpaceOrderKind.Attack }) by.Remove(friend);
                for (int i = 0; i < orders.Count; i++)
                {
                    if (i > 0 && orders[i - 1].Kind == SpaceOrderKind.Retreat && !b.Ships[orders[i - 1].Ship].Class.Small) continue; // it turns for a second friend who leaves: that is the same rule again, nobody called it back
                    if (orders[i] is { Kind: SpaceOrderKind.Attack } o && by.TryGetValue(o.Ship, out var c) && o.Target != c.At) { Interlocked.Increment(ref calledBack); by.Remove(o.Ship); }
                }
                for (int i = 0; i + 1 < orders.Count; i++)
                    if (orders[i].Kind == SpaceOrderKind.Retreat && !b.Ships[orders[i].Ship].Class.Small && orders[i + 1] is { Kind: SpaceOrderKind.Attack } turned && !b.Ships[turned.Ship].Class.Small) 
                    {
                        by[turned.Ship] = (orders[i].Ship, turned.Target); Interlocked.Increment(ref covers);
                        if (b.Ships.Any(s => s.Side == seat && !s.Gone && !s.Class.Small && s.Id != turned.Ship && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } a && a.Target != turned.Target)) Interlocked.Increment(ref elsewhere);
                    }
                foreach (var o in orders) b.Submit(o);
            }
        });
        output.WriteLine($"{covers} friends turned, {elsewhere} of them to another enemy than the others are at, {calledBack} called back");
        Assert.True(covers >= 3 && elsewhere >= 1, $"{covers}, {elsewhere}"); Assert.Equal(0, calledBack);
    }
}
