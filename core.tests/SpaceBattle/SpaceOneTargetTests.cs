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
    private static (int Two, int Same, int Aside, int Back, int BackToSame) Watch(AdmiralGrade grade, bool one)
    {
        int two = 0, same = 0, aside = 0, back = 0, backToSame = 0;
        Parallel.For(1, 5, k =>
        {
            ulong n = (ulong)(k + 1) / 2; int seat = k % 2;
            var b = SB.Create(Even(n), Real, n, false, true); var head = new ComputerAdmiral(seat, Real.Admirals[(int)grade] with { OneTarget = one }, n); var plain = new SimpleEnemy(1 - seat);
            bool met = false; var was = new SortedDictionary<int, bool>();
            while (b.Result == null && b.Tick < 2400)
            {
                b.Step();
                foreach (var o in head.Think(b.View(seat)).Concat(plain.Think(b.View(1 - seat)))) b.Submit(o);
                met |= b.DrainEvents().OfType<TurnFired>().Any(e => e.Gun != GunKind.Ciws && e.Ship < b.Ships.Count && !b.Ships[e.Ship].Class.Small);
                if (!met || b.Tick % 10 != 0) continue;
                var big = b.Ships.Where(s => s.Side == seat && !s.Gone && !s.Class.Small).ToList();
                var at = big.Where(s => s.CurrentOrder is { Kind: SpaceOrderKind.Attack }).Select(s => (s.Id, s.CurrentOrder!.Target)).ToList();
                if (at.Count > 1) { Interlocked.Increment(ref two); if (at.All(a => a.Target == at[0].Target)) Interlocked.Increment(ref same); }
                foreach (var s in big)
                {
                    bool moves = s.CurrentOrder is { Kind: SpaceOrderKind.Move };
                    if (moves) Interlocked.Increment(ref aside);
                    if (was.GetValueOrDefault(s.Id) && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && at.Exists(a => a.Id != s.Id)) { Interlocked.Increment(ref back); if (at.Exists(a => a.Id != s.Id && a.Target == o.Target)) Interlocked.Increment(ref backToSame); }
                    was[s.Id] = moves;
                }
            }
        });
        return (two, same, aside, back, backToSame);
    }

    // m7-space-battle T780: the even fleets of T306, two starts, both seats, four minutes, against the simple leader: whenever two or more of its big ships attack, they attack the same enemy, at least 95 of 100 times; without the rule
    // it was less than 70. They still step aside, and whoever did goes back to the enemy that the others are at
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void AllAtOneAndEachMayStepAside(AdmiralGrade grade)
    {
        var with = Watch(grade, true); var without = Watch(grade, false);
        output.WriteLine($"with {with}, without {without}");
        Assert.True(with.Two > 100 && without.Two > 100);
        Assert.True(with.Same * 100 >= with.Two * 95, $"{with}"); Assert.True(without.Same * 100 < without.Two * 70, $"{without}");
        Assert.True(with.Aside * 4 > without.Aside, $"{with.Aside} of {without.Aside}");
        Assert.True(with.Back >= 5 && with.BackToSame * 100 >= with.Back * 90, $"{with}");
    }
}
