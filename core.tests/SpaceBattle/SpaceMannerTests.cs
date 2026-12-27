using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Three manners of attack: close, keep away, from behind. rule: m7-space-battle §23 (77-ground-and-specials part H)</summary>
public class SpaceMannerTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false });
    private static readonly SpaceData Seen = SpaceSpecials.With(p => p with { Guns = false, Fog = false, GoInShieldPercent = 100 }); // no shield falls: no small ship waits for that

    private static SB Of(SpaceData data, params SpaceStart[] ships) => Fight(data, 1, Empty, ships);
    private static void Steps(SB b, int n) { for (int k = 0; k < n; k++) b.Step(); }
    private static long Apart(SB b) => Away(b.Ships[0].Motion, b.Ships[1].Motion);
    /// <summary>Degrees between the stern of ship 1 and the direction in which ship 0 lies from it.</summary>
    private static int OffStern(SB b, int by = 0, int of = 1) => Off(SpaceMath.Wrap(b.Ships[of].Motion.H + 180L * Deg), SpaceMath.Direction(b.Ships[by].Motion.Xmm - b.Ships[of].Motion.Xmm, b.Ships[by].Motion.Ymm - b.Ships[of].Motion.Ymm)) / Deg;

    // m7-space-battle T230: with everybody in sight a bow-on ship that keeps away stays between 84 and 96% of its longest reach from a target that lies still; close it goes to less than 80% of good range. A side-on one goes round further out as well
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Barricade", "Mandate")]
    [InlineData("Rake", "Mandate")]
    public void KeepAwayIsFurtherOff(string who, string whom)
    {
        var mean = new long[2]; var least = new long[2];
        foreach (var manner in new[] { AttackManner.Close, AttackManner.KeepAway })
        {
            var b = Of(Seen, At(who, 0, -3000, 0), At(whom, 0, 2500, 90));
            b.Submit(SpaceOrder.Attack(0, 1, manner)); b.Submit(SpaceOrder.Stop(1));
            Steps(b, 600);
            least[(int)manner] = long.MaxValue;
            for (int k = 0; k < 1200; k++) { b.Step(); mean[(int)manner] += Apart(b) / 1200; least[(int)manner] = Math.Min(least[(int)manner], Apart(b)); }
            var c = b.Ships[0].Class;
            if (!c.SideOn) Assert.InRange(mean[(int)manner] * 100, manner == AttackManner.Close ? 0 : c.LongReachMm * 84L, manner == AttackManner.Close ? c.GoodRangeMm * 85L : c.LongReachMm * 96L);
        }
        Assert.True(mean[1] > mean[0] * 125 / 100, $"{mean[0]} {mean[1]}");
        Assert.True(least[1] > least[0] * 125 / 100, $"{least[0]} {least[1]}");
    }

    // m7-space-battle T231: it gives way when its target comes nearer: a Mandate that flies at a Rake which keeps its distance; the nose stays on the target, and it is further off all the time than one that attacks close
    [Fact]
    public void ItGivesWay()
    {
        long Nearest(AttackManner manner)
        {
            var b = Of(Seen, At("Mandate", 0, 2000, 0), At("Barricade", 0, 6000, 180));
            b.Submit(SpaceOrder.Attack(0, 1, manner));
            b.Submit(SpaceOrder.Move(1, (0, -6000 * M)));
            long least = long.MaxValue;
            for (int k = 0; k < 500; k++) { b.Step(); least = Math.Min(least, Apart(b)); }
            if (manner == AttackManner.KeepAway) Assert.True(Off(b.Ships[0].Motion.H, SpaceMath.Direction(b.Ships[1].Motion.Xmm - b.Ships[0].Motion.Xmm, b.Ships[1].Motion.Ymm - b.Ships[0].Motion.Ymm)) < 45 * Deg);
            return least;
        }
        Assert.True(Nearest(AttackManner.KeepAway) > Nearest(AttackManner.Close) + 300 * M);
    }

    // m7-space-battle T670: a second Ark lies two kilometres beside the way to the first one, or comes there while the Decree II already stands at the end of its reach. A Decree II that keeps away from the
    // first stands out of the reach of both, and still has one of them in its own; before (`KeepsFromAll` off) it stood in the reach of the second one for good
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItGivesWayToTheOtherOneToo(bool comes)
    {
        (long First, long Second) Stands(bool all)
        {
            var data = SpaceSpecials.With(p => p with { Guns = false, Fog = false, GoInShieldPercent = 100, KeepsFromAll = all });
            var b = Of(data, At("Decree II", 0, -3000, 0), At("Ark", 0, 2500, 90), comes ? At("Ark", 5000, 5000, 180) : At("Ark", 2000, 1000, 90));
            b.Submit(SpaceOrder.Attack(0, 1, AttackManner.KeepAway)); b.Submit(SpaceOrder.Stop(1)); b.Submit(comes ? SpaceOrder.Move(2, (2000 * M, 1000 * M)) : SpaceOrder.Stop(2));
            Steps(b, comes ? 1500 : 600);
            long first = long.MaxValue, second = long.MaxValue;
            for (int k = 0; k < 900; k++) { b.Step(); first = Math.Min(first, Apart(b)); second = Math.Min(second, Away(b.Ships[0].Motion, b.Ships[2].Motion)); }
            return (first, second);
        }
        var before = Stands(false); var now = Stands(true); long reach = Seen["Ark"].LongReachMm, own = Seen["Decree II"].LongReachMm;
        output.WriteLine($"before {before}, now {now}, the Ark reaches {reach}, the Decree II {own}");
        Assert.True(before.Second < reach, $"before {before}");
        Assert.True(now.First > reach && now.Second > reach && now.Second < own, $"now {now}, the Ark reaches {reach}, the Decree II {own}");
    }

    // m7-space-battle T232: alone in the fog it stays as near as it can see, and does not lose its target; as soon as a friend sees it as well it goes out to the end of its reach
    [Fact]
    public void GunsReachFurtherThanEyes()
    {
        var b = Of(Foggy, At("Mandate", 0, -2000, 0), At("Barricade", 0, 0, 90), At("Writ", 6500, 0, 270));
        b.Submit(SpaceOrder.Attack(0, 1, AttackManner.KeepAway)); b.Submit(SpaceOrder.Stop(1));
        Steps(b, 300);
        int lost = 0;
        for (int k = 0; k < 900; k++) { b.Step(); if (b.View(0).Ship(1) == null) lost++; }
        Assert.Equal(0, lost);
        Assert.InRange(Apart(b), b.Ships[0].Class.SightMm * 80L / 100, b.Ships[0].Class.SightMm * 97L / 100);
        b.Submit(SpaceOrder.Move(2, (2000 * M, 0)));
        Steps(b, 1200);
        Assert.InRange(Apart(b), b.Ships[0].Class.LongReachMm * 84L / 100, b.Ships[0].Class.LongReachMm * 96L / 100);
    }

    // m7-space-battle T671: a squadron of its own that fights its target sees it for the ship: that goes out to the end of its reach and stays there.
    // Before (`KeepsFromAll` off) only ships were eyes, and it went in to look
    [Fact]
    public void ItsSquadronsAreEyes()
    {
        (long Least, long Most, int Lost, int Plans) Stands(bool all)
        {
            var data = SpaceSpecials.With(p => p with { Guns = false, KeepsFromAll = all });
            var scene = Empty with { Ships = [At("Mandate", 0, -2000, 0), At("Barricade", 0, 0, 90)], Squadrons = [new SquadronStart("Sickle", 0)] };
            var b = SB.Create(scene, data, 1, true, true); int wing = b.View(0).Fighters.Single().Id;
            b.Submit(SpaceOrder.Attack(0, 1, AttackManner.KeepAway)); b.Submit(SpaceOrder.Stop(1)); b.Submit(SpaceOrder.Launch(0)); b.Submit(SpaceOrder.Attack(wing, 1));
            Steps(b, 900);
            long least = long.MaxValue, most = 0; int lost = 0, plans = 0; b.DrainEvents();
            for (int k = 0; k < 900; k++)
            {
                b.Step(); plans += b.DrainEvents().Count(e => e is PlanMade { Ship: 0 });
                least = Math.Min(least, Apart(b)); most = Math.Max(most, Apart(b)); if (b.View(0).Ship(1) == null) lost++;
            }
            return (least, most, lost, plans);
        }
        var before = Stands(false); var now = Stands(true); long reach = Seen["Mandate"].LongReachMm;
        output.WriteLine($"before {before}, now {now}, reach {reach}");
        Assert.True(before.Most < reach * 84 / 100, $"before {before}");
        Assert.True(now.Least >= reach * 84 / 100 && now.Most <= reach * 96 / 100, $"now {now}, reach {reach}");
        Assert.Equal(0, now.Lost);
        Assert.InRange(now.Plans, 0, 9); // a new way every ten seconds at most
    }

    // m7-space-battle T233: from behind: a ship that starts before the bow of a target which is busy with a friend goes round it, out of the reach of its guns until it is off its bow and flanks, and then stays behind it
    [Theory]
    [InlineData("Rake", "Mandate", "Rake")]
    [InlineData("Wasp", "Mandate", "Rake")]
    [InlineData("Mandate", "Barricade", "Writ")]
    [InlineData("Writ", "Barricade", "Writ")]
    public void ItComesFromBehind(string who, string whom, string friend)
    {
        var b = Of(Seen, At(who, 300, 6300, 180), At(whom, 0, 0, 0), At(friend, 0, 1100, 180)); // the friend keeps the nose of the target busy
        b.Submit(SpaceOrder.Attack(0, 1, AttackManner.FromBehind)); b.Submit(SpaceOrder.Stop(1)); b.Submit(SpaceOrder.Stop(2));
        Steps(b, 1);
        int there = -1, before = 0;
        for (int k = 0; k < 2400; k++)
        {
            b.Step();
            Assert.True(Off(b.Ships[1].Motion.H, 0) < 5 * Deg);
            if (there < 0 && OffStern(b) <= 45) there = b.Tick;
            if (there < 0 && OffStern(b) > 90 && Apart(b) < b.Ships[1].Class.GoodRangeMm) before++;
            if (there > 0 && b.Tick > there + 100) Assert.True(OffStern(b) <= 80, $"{b.Tick}: {OffStern(b)}");
        }
        Assert.InRange(there, 200, 2000);
        Assert.Equal(0, before);
        Assert.True(Apart(b) <= b.Ships[0].Class.LongReachMm);
    }

    // m7-space-battle T234: a target that keeps its nose on it: when it has got no nearer to the stern for 30 s it goes in from where it is, and fights as in any attack
    [Fact]
    public void ItDoesNotGoRoundForEver()
    {
        var b = Of(Seen, At("Rake", 0, 5000, 180), At("Mandate", 0, 0, 0));
        b.Submit(SpaceOrder.Attack(0, 1, AttackManner.FromBehind)); b.Submit(SpaceOrder.Attack(1, 0));
        int round = 0, near = 0;
        for (int k = 0; k < 1500; k++) { b.Step(); if (b.View(1).Ship(0)!.GoesRound) round = b.Tick; if (Apart(b) < b.Ships[0].Class.GoodRangeMm) near++; }
        Assert.InRange(round, Seen.Params.BehindTicks, 900);
        Assert.True(near > 200, $"{near}");
    }

    // m7-space-battle T235: a ship whose target is gone takes the next one in the same manner; an order of another kind ends that
    [Fact]
    public void ItKeepsItsManner()
    {
        var b = Of(Seen, At("Mandate", 0, 0, 0), At("Rake", 0, 4000, 0), At("Wasp", 1500, 5500, 0));
        b.Submit(SpaceOrder.Attack(0, 2, AttackManner.KeepAway));
        Steps(b, 5);
        b.Submit(SpaceOrder.Retreat(2)); // it leaves
        while (!b.Ships[2].Gone && b.Tick < 2000) b.Step();
        Steps(b, 20);
        Assert.Equal((1, AttackManner.KeepAway, true), (b.Ships[0].CurrentOrder!.Target, b.Ships[0].CurrentOrder!.Manner, b.Ships[0].FightsOn));
        b.Submit(SpaceOrder.Stop(0)); b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Aggressive));
        Steps(b, 3);
        b.Submit(SpaceOrder.Attack(0, 1));
        Steps(b, 3);
        Assert.Equal(AttackManner.Close, b.Ships[0].CurrentOrder!.Manner);
    }

    // m7-space-battle T235, second half: whom an Edict that was told to hold somebody takes into its beam by itself afterwards: only a ship that it can keep at arm's length, and only while it has the shield for it
    [Theory]
    [InlineData("Rake", true, AttackManner.Hold)]
    [InlineData("Ark", true, AttackManner.Hold)]
    [InlineData("Barricade", true, AttackManner.Close)] // it would be dragged in, bow on, and its bow is the stronger one
    [InlineData("Homeward", true, AttackManner.Close)]
    [InlineData("Rake", false, AttackManner.Close)]
    public void ByItselfItHoldsOnlyAtArmsLength(string next, bool shield, AttackManner manner)
    {
        var b = Of(Seen, At("Edict", 0, 0, 0), At(next, 0, 4000, 0), At("Wasp", 1500, 5500, 0));
        void Go(int n) { for (int k = 0; k < n; k++) { if (!shield) b.Ships[0].Shield = 0; b.Step(); } }
        b.Submit(SpaceOrder.Attack(0, 2)); Go(5);
        b.Ships[0].Habit = AttackManner.Hold; // as if it had been told to hold the one that goes: nobody gets away from a beam
        b.Submit(SpaceOrder.Retreat(2));
        while (!b.Ships[2].Gone && b.Tick < 2000) Go(1);
        Go(20);
        Assert.Equal((1, manner, true), (b.Ships[0].CurrentOrder!.Target, b.Ships[0].CurrentOrder!.Manner, b.Ships[0].FightsOn));
        Assert.Null(b.WhyNot(SpaceOrder.Hold(0, 1))); // its player may still hold it
    }

    // m7-space-battle T236: the preview shows a way of its own for each manner, the ship flies it, and the record of the battle replays all three
    [Fact]
    public void EachHasItsWay()
    {
        var data = SpaceSpecials.With(p => p with { Fog = false });
        var ends = new List<(long X, long Y)>();
        foreach (var manner in new[] { AttackManner.Close, AttackManner.KeepAway, AttackManner.FromBehind })
        {
            string design = Path.Combine(TestData.RepoRoot, "data", "design");
            var b = SB.Create(SpaceScene.Of(SpaceGround.Load(design, "shallows"), SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Rake"), 0, 1, data), data, 5);
            var o = SpaceOrder.Attack(0, 2, manner);
            Steps(b, 300);
            Assert.Null(b.WhyNot(o));
            var p = b.Preview(o);
            for (int k = 0; k < 40 && p!.Searching; k++) p = b.Preview(o, p);
            ends.Add((p!.Plan!.Rest.Xmm, p.Plan.Rest.Ymm));
            long way = p.Plan.Mark;
            b.Submit(o with { Shown = p });
            b.Step();
            Assert.Equal(way, b.Ships[0].CurrentPlan!.Mark);
            Steps(b, 900);
            var again = SpaceRecord.Of(b.Record.Lines());
            var c = again.Again(design, data);
            Assert.Null(again.PartsAt);
            Assert.Equal(b.StateHash(), c.StateHash());
            if (manner != AttackManner.Close) Assert.Contains(b.Record.Lines(), l => l.StartsWith("order") && l.EndsWith("+" + manner));
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < i; j++) Assert.True(SpaceMath.Length(ends[i].X - ends[j].X, ends[i].Y - ends[j].Y) > 300 * M, $"{i} {j}");
    }
}
