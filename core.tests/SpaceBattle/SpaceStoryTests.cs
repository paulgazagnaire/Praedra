using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The sentence of the card: what a side paid most for, and what brought it most. rule: m7-space-battle §15.7 (order 85b)</summary>
public class SpaceStoryTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));

    private static SB Ended(SB b, params int[] quiet)
    {
        foreach (int i in quiet) b.Submit(SpaceOrder.Behave(i, SpaceBehaviour.Passive));
        Nailed(b, 6000);
        Assert.NotNull(b.Result);
        return b;
    }

    // m7-space-battle T360: ships that hold their fire under a Rake: nobody fired at it, from its first hit to its last, and all the damage to the Mandate was its work
    [Fact]
    public void NobodyFiredAtIt()
    {
        // told to hold their fire, and they do, whatever hits them
        var b = Ended(Fight(With(p => p with { Fog = false, QuietEnds = false }), 1, Open, At("Mandate", 0, 0, 90), At("Writ", 0, -1500, 90), At("Rake", 0, 2500, 180)), 0, 1);
        var s = b.MistakeOf(0);
        output.WriteLine($"{b.Result} {s}");
        Assert.Equal((StoryKind.Ignored, 0, 2, 100), (s!.Kind, s.Own, s.Enemy, s.Share));
        Assert.InRange(s.To - s.From, 300, b.Tick);
    }

    // m7-space-battle T361: a small ship dies under two enemies while its big friend is 8 km away: it died alone, and the card knows how far off the friend was. With the friend in reach it did not
    [Theory]
    [InlineData(-6500, true)]
    [InlineData(0, false)]
    public void DiedAlone(int friend, bool alone)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, friend, 180), At("Statute", 0, 1500, 0), At("Mender", 0, 4000, 180), At("Rake", 1500, 4000, 180));
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        for (int k = 0; k < 60 && !b.Ships[1].Gone; k++) Nailed(b, 100);
        Assert.True(b.Ships[1].Gone);
        var s = b.MistakeOf(0);
        output.WriteLine($"{b.Tick}: {s}");
        Assert.Equal(alone, s?.Kind == StoryKind.Alone);
        if (alone) { Assert.Equal((1, 0), (s!.Own, s.Friend)); Assert.InRange(s.ApartMm, 7_000_000, 8_000_000); }
    }

    // m7-space-battle T361, QA-228: the only friend it has left is a small one 8 km away. It could not have saved it, so the card does not send the player to it
    [Fact]
    public void AWritIsNoHelp()
    {
        var b = Fight(Clear, 1, Open, At("Writ", 0, -6500, 180), At("Statute", 0, 1500, 0), At("Mender", 0, 4000, 180), At("Rake", 1500, 4000, 180));
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        for (int k = 0; k < 60 && !b.Ships[1].Gone; k++) Nailed(b, 100);
        Assert.True(b.Ships[1].Gone);
        Assert.NotEqual(StoryKind.Alone, b.MistakeOf(0)?.Kind);
    }

    // m7-space-battle T362: two big ships at one enemy, and it was gone: the best move of those two, and what the other side paid for when it has done nothing worse
    [Fact]
    public void TheyFiredTogether()
    {
        var b = Ended(Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 2000, 0, 0), At("Rake", 1000, 2300, 180)));
        var (good, bad) = (b.GoodMoveOf(0), b.MistakeOf(1));
        output.WriteLine($"{good}\n{bad}");
        Assert.Equal((StoryKind.Together, 2, 2, 100), (good!.Kind, good.Enemy, good.Count, good.Percent));
        Assert.Equal(new[] { 0, 1 }, new[] { good.Own, good.Friend }.Order());
        Assert.True(good.To > good.From && good.To <= b.Tick);
        Assert.Equal(2, bad!.Own);
        Assert.Contains(bad.Enemy, new[] { 0, 1 });
    }

    // m7-space-battle T366: one ship between two that shoot it down together. Its attack went at one of them: its other guns and its CIWS fired at the second as well, and that is no second target.
    // Without an order its main guns took both: then the card may say so
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void WhatItAimedAt(bool ordered, int aimed)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 2000, 0, 0), At("Rake", 1000, 2300, 180));
        if (ordered) b.Submit(SpaceOrder.Attack(2, 0));
        var fired = new List<TurnFired>();
        for (int k = 0; k < 3000 && !b.Ships[2].Gone; k++) { b.Step(); fired.AddRange(b.DrainEvents().OfType<TurnFired>()); }
        Assert.True(b.Ships[2].Gone);
        var s = b.MistakeOf(1);
        var at = fired.Where(f => f.Ship == 2 && f.Tick >= s!.From && f.Tick <= s.To).GroupBy(f => (f.Target, f.Gun)).Select(g => $"{g.Key} {g.Count()}");
        output.WriteLine($"{b.Tick}: {s}\n{string.Join("\n", at)}");
        Assert.Equal((StoryKind.Swarmed, 2, aimed), (s!.Kind, s.Own, s.Share));
        Assert.Equal(2, fired.Where(f => f.Ship == 2 && f.Tick >= s.From && f.Tick <= s.To).Select(f => f.Target).Distinct().Count());
    }

    // m7-space-battle T363: whoever comes out of the Deep and waits loses its ships to the edge, unhurt, and that is what the card tells
    [Fact]
    public void TheyWaited()
    {
        var fight = SpaceFight.Load(Design, "two-lamps");
        var b = SB.Create(fight.Scene(Design, Real, 2), Real, 2, false, true);
        while (b.Result == null && b.Tick < 6000) b.Step();
        int side = b.Scene.Attacker;
        var s = b.MistakeOf(side);
        output.WriteLine($"{b.Result} {s}");
        Assert.Equal((StoryKind.Swept, -1), (s!.Kind, s.Enemy));
        Assert.Equal((side, ShipFate.Left), (b.Ships[s.Own].Side, b.Ships[s.Own].Fate));
    }

    // m7-space-battle T365: squadrons without a carrier, as they start from a planet: the card tells what they did and what they paid for all the same, and names nobody as their ship
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SquadronsWithoutACarrier(bool shield)
    {
        var out3 = Enumerable.Range(0, 3).Select(k => new SquadronStart("Thresher", -1, (k - 1) * 400 * M, -500 * M, 0)).ToImmutableArray();
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Warrant", 0, -6500, 180), At("Barricade", 0, 2500, 90)), Squadrons = out3 }, Clear, 1, false, true);
        foreach (var f in b.Fighters) b.Submit(SpaceOrder.Attack(f.Id, 1));
        bool back = false; // the shield comes back when they are right in front of the guns
        for (int k = 0; k < 3000 && b.Result == null && b.Fighters.Any(f => !f.Gone); k++)
        {
back |= shield && b.Fighters.Any(f => SpaceMath.Length(f.M.Xmm - b.Ships[1].M.Xmm, f.M.Ymm - b.Ships[1].M.Ymm) < 700 * M);
            if (back) foreach (var f in b.Fighters) if (!f.Gone) { f.Hull = Math.Min(f.Hull, f.Class.HullMilli / 5); b.Submit(SpaceOrder.Attack(f.Id, 1)); }
            b.Ships[1].Shield = back ? b.Ships[1].Class.ShieldMilli : 0;
            b.Step();
        }
        var s = shield ? b.MistakeOf(0) : b.GoodMoveOf(0);
        output.WriteLine($"{b.Tick} {b.Result} {s}");
        Assert.Equal((shield ? StoryKind.IntoGuns : StoryKind.Struck, -1, 1), (s!.Kind, s.Own, s.Enemy));
    }

    // m7-space-battle T364: eight battles of two computers: what the sentence says is what the shells did. Who was ignored was not fired at in that time, who was gone together was hit by so many
    // ships in that time and died at its end, who died alone died; it is about the right sides, and it cost something
    [Theory]
    [InlineData("five-wasps")]
    [InlineData("two-lamps")]
    [InlineData("river-of-stone")]
    [InlineData("rose-weather")]
    public void ItIsTrue(string id)
    {
        var fight = SpaceFight.Load(Design, id);
        Parallel.For(1, 3, k =>
        {
            ulong number = (ulong)k;
            var b = SB.Create(fight.Scene(Design, Real, number), Real, number, false, true);
            ISpaceCommander[] led = { new SimpleEnemy(0), new ComputerAdmiral(1, AdmiralGrade.Normal, number) };
            var fired = new List<TurnFired>();
            while (b.Result == null)
            {
                b.Step();
                fired.AddRange(b.DrainEvents().OfType<TurnFired>());
                for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
            }
            for (int side = 0; side < 2; side++)
            {
                var (bad, good) = (b.MistakeOf(side), b.GoodMoveOf(side));
                output.WriteLine($"{id} {k} {side}{(b.Result.Winner == side ? " won" : "")}: {bad} / {good}");
                foreach (var s in new[] { bad, good })
                {
                    if (s == null) continue;
                    Assert.True(s.Worth > 0 && s.Percent is >= 8 and <= 100, $"{s}");
                    if (s.Own >= 0) Assert.Equal(side, b.Ships[s.Own].Side);
                    if (s.Enemy >= 0) Assert.Equal(1 - side, b.Ships[s.Enemy].Side);
                    if (s.Friend >= 0) Assert.Equal(s.Kind is StoryKind.Swarmed or StoryKind.Bombed ? 1 - side : side, b.Ships[s.Friend].Side);
                    int dead = s.Kind switch { StoryKind.Together => s.Enemy, StoryKind.Swarmed or StoryKind.Alone => s.Own, _ => -1 };
                    if (dead >= 0) Assert.Equal(ShipFate.Destroyed, b.Ships[dead].Fate);
                    if (s.Kind == StoryKind.Ignored) Assert.DoesNotContain(fired, f => f.Target == s.Enemy && f.Tick > s.From && f.Tick < s.To);
                    if (s.Kind is StoryKind.Together or StoryKind.Swarmed) Assert.True(fired.Where(f => f.Target == dead && f.Tick <= s.To).Select(f => f.Ship).Distinct().Count() >= s.Count);
                }
            }
        });
    }
}
