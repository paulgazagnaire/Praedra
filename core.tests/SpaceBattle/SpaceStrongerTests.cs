using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer admiral with more than the enemy, and with nobody in sight. Rule sheet: m7-space-battle §30.4, §30.8 (board order 130).</summary>
public class SpaceStrongerTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static SpaceScene Meet(string ground, string hand, string collective, ulong n) => SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), -1, n, Real);

    // m7-space-battle T452: who is clearly stronger flies nowhere else: from the first enemy big ship in sight on all its big ships are told to attack, all the same one, and they are told another one only when that one is gone or out of sight
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void TheStrongerSideGoesStraightInTogether(AdmiralGrade grade)
    {
        for (ulong n = 1; n <= 6; n++)
        {
            var b = SB.Create(Meet("shallows", "Mandate+Warrant*2+Writ", "Rake+Wasp", n), Real, n, false, false);
            var hand = new ComputerAdmiral(0, grade, n); var collective = new ComputerAdmiral(1, grade, n + 100);
            int since = -1, at = -1;
            while (b.Result == null && b.Tick < 3000)
            {
                b.Step();
                foreach (var o in hand.Think(b.View(0))) b.Submit(o);
                foreach (var o in collective.Think(b.View(1))) b.Submit(o);
                var rake = b.Ships.Single(s => s.Class.Name == "Rake"); var big = b.Ships.Where(s => s is { Side: 0, Gone: false, Class.Small: false }).ToList();
                bool seen = (b.View(0).Ships.FirstOrDefault(s => s.Id == rake.Id)?.SeenBy ?? 0) != 0;
                if (!seen || rake.Gone || big.Count < 3 || big.Any(s => s.Hull < s.Class.HullMilli)) { since = -1; if (rake.Gone || big.Count < 3) break; continue; }
                if (since < 0) since = b.Tick;
                if (b.Tick - since < 50) continue; // the time to say it
                Assert.All(big, s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && o.Target == rake.Id, $"start {n}, {b.Tick / 10} s: {s.Class.Name} {s.CurrentOrder?.Kind}"));
                at = b.Tick;
            }
            Assert.True(at > 0, $"start {n}: they never met");
        }
    }

    // m7-space-battle T453: two that have lost each other among the clouds go on looking: from 200 s on, when no plan waits any more, no computer's big ship stands still for a minute while nobody is in sight, in twelve starts of a Warrant against a Rake
    [Fact]
    public void NobodyStopsLooking()
    {
        Parallel.For(1, 13, k =>
        {
            ulong n = (ulong)k;
            var b = SB.Create(Meet("veil", "Warrant", "Rake", n), Real, n, false, false);
            var heads = new[] { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 100) };
            var still = new int[b.Ships.Count];
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step();
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                bool quiet = b.Tick > 2000 && !b.Ships.Any(s => !s.Gone && b.View(1 - s.Side).Ships.Any(x => x.Id == s.Id));
                foreach (var s in b.Ships)
                {
                    still[s.Id] = quiet && !s.Gone && !s.EnginesOut && s.Motion.Speed * 20 < s.Class.TopSpeed ? still[s.Id] + 1 : 0;
                    Assert.True(still[s.Id] < 600, $"start {n}: the {s.Class.Name} has stood for a minute at {b.Tick / 10} s");
                }
            }
        });
    }
}
