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

    // m7-space-battle T629 (order 179): the Statute of T361 is sent by a move, alone, into the two that shoot it down. That is what "died alone" was written for; sent the other way it was saved, and that is not
    [Theory]
    [InlineData(4500, true)]
    [InlineData(-6000, false)]
    public void SentAheadAlone(int to, bool alone)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, -6500, 180), At("Statute", 0, 1500, 0), At("Mender", 0, 4000, 180), At("Rake", 1500, 4000, 180));
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Move(1, (0, to * M)));
        for (int k = 0; k < 60 && !b.Ships[1].Gone; k++) Nailed(b, 100);
        Assert.True(b.Ships[1].Gone);
        Assert.Equal(alone, b.MistakesOf(0).Any(s => s.Kind == StoryKind.Alone));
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

    // m7-space-battle T797 (order 224): they came for a Mender and shot down the Rake that guards it: nobody is praised for that. When the Rake is what they came for he is
    [Theory]
    [InlineData(3, false)]
    [InlineData(2, true)]
    public void NobodyIsPraisedForTheBait(int prey, bool told)
    {
        var scene = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 2000, 0, 0), At("Rake", 1000, 2300, 180), At("Mender", 1000, 6800, 180)).Scene with { Task = new SpaceTask(SpaceTaskKind.Escort, 1, ImmutableArray.Create(prey), 100_000_000) };
        var b = SB.Create(scene, Real, 1, true, true);
        for (int k = 0; k < 3000 && !b.Ships[2].Gone; k++) b.Step();
        Assert.True(b.Ships[2].Gone);
        Assert.Equal(told, b.GoodMoveOf(0) is { Kind: StoryKind.Together, Enemy: 2 });
        Assert.True(told || b.GoodMoveOf(0) is not { Enemy: 2 });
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

    // m7-space-battle T791 (order 223): two Rakes sent at one Writ go on by themselves when it is gone, each at another Mandate, and one of them is shot down by both. Whom they took was not their player's
    // choice: the card does not say that his guns went at different ones. When he sends them at the two himself it says so
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhomTheyTookByThemselves(bool sent)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 3000, 0, 0), At("Writ", 1500, 1200, 0), At("Rake", 600, 2300, 180), At("Rake", 2400, 2300, 180));
        b.Submit(SpaceOrder.Attack(3, 2)); b.Submit(SpaceOrder.Attack(4, 2));
        b.Step(); (b.Ships[2].Shield, b.Ships[2].Hull) = (0, 1);
        for (int k = 0; k < 600 && !b.Ships[2].Gone; k++) b.Step();
        Assert.True(b.Ships[2].Gone);
        if (sent) { b.Submit(SpaceOrder.Attack(3, 0)); b.Submit(SpaceOrder.Attack(4, 1)); }
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, 3));
        var at = new SortedSet<int>();
        for (int k = 0; k < 3000 && !b.Ships[3].Gone && !b.Ships[4].Gone; k++) { b.Step(); b.Ships[3].Shield = 0; foreach (var x in b.Ships.Skip(3)) if (x.Order is { Kind: SpaceOrderKind.Attack } o) { at.Add(o.Target); Assert.Equal(!sent, x.OwnWill); } }
        Assert.Equal(new[] { 0, 1 }, at.Where(t => t < 2));
        var s = b.MistakesOf(1).Where(m => m.Kind == StoryKind.Swarmed).ToArray();
        output.WriteLine($"{b.Tick} at {string.Join(" ", at)}, {b.Ships[3].Fate}\n{string.Join("\n", b.MistakesOf(1))}");
        Assert.Equal(sent, s.Single().Share > 1);
    }

    // m7-space-battle T831: a Rake is sent at one of two Mandates, a second one is told to fly to a place, or to stop, and shoots at the other Mandate from there, and one of the two is shot down. Whom that one
    // fired at was no choice of its player's: the card does not say that his guns went at different ones. It says so when he sends it at that one himself
    [Theory]
    [InlineData("move", false)]
    [InlineData("stop", false)]
    [InlineData("attack", true)]
    public void WhoeverHoldsAPlace(string told, bool two)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 3500, 0, 0), At("Rake", 300, 2300, 180), At("Rake", 3300, 2300, 180));
        b.Submit(SpaceOrder.Attack(2, 0));
        b.Submit(told switch { "move" => SpaceOrder.Move(3, (3300 * 1000L, 2000 * 1000L)), "stop" => new SpaceOrder(3, SpaceOrderKind.Stop), _ => SpaceOrder.Attack(3, 1) });
        b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Attack(1, 2));
        var shot = new List<TurnFired>();
        for (int k = 0; k < 3000 && !b.Ships[2].Gone; k++) { b.Step(); (b.Ships[3].Shield, b.Ships[3].Hull) = (b.Ships[3].Class.ShieldMilli, b.Ships[3].Class.HullMilli); shot.AddRange(b.DrainEvents().OfType<TurnFired>()); }
        Assert.True(b.Ships[2].Gone);
        var s = b.MistakesOf(1).Where(m => m.Kind == StoryKind.Swarmed).Single();
        var at = shot.Where(f => f.Ship > 1 && f.Gun != GunKind.Ciws && f.Tick >= s.From && f.Tick <= s.To).Select(f => (f.Ship, f.Target)).Distinct().Order().ToArray();
        output.WriteLine($"{b.Tick}: {s}\n{string.Join(" ", at)}");
        Assert.Contains((3, 1), at);
        Assert.Equal((2, two ? 2 : 1), (s.Own, s.Share));
    }

    // m7-space-battle T633 (order 179): a ship among three that shoot it down goes at one of them until that one is gone, then at the next, and then at the last. That is one at a time: the card does not say
    // that its guns went at different ones, not even when it takes two seconds to tell it who is next, and it goes for the last one by itself meanwhile
    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public void OneAtATime(int pause)
    {
        // with the guns it was written for (before order 192) and the hulls (before order 217): one Mandate alone still finishes a Rake within the window. The one below has today's
        var b = Fight(OldHulls(With(p => p with { Fog = false, DamagePercent = 60, ShellDamagePercent = 52 })), 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 2000, 0, 0), At("Mandate", 1000, 4600, 180), At("Rake", 1000, 2300, 180));
        b.Submit(SpaceOrder.Attack(3, 0));
        while (b.Ships[3].Hull * 10 > b.Ships[3].Class.HullMilli * 8) b.Step();
        int last = Down(0) ?? 2, next = 3 - last; // the one it goes for by itself comes last
        b.Submit(SpaceOrder.Attack(3, next));
        for (int k = 0; k < 100; k++) b.Step();
        Down(next); b.Submit(SpaceOrder.Attack(3, last));
        for (int k = 0; k < 3000 && !b.Ships[3].Gone; k++) b.Step();
        Assert.Equal((3, 1), b.MistakesOf(1).Where(s => s.Kind == StoryKind.Swarmed).Select(s => (s.Own, s.Share)).Single());

        int? Down(int ship)
        {
            (b.Ships[ship].Shield, b.Ships[ship].Hull) = (0, 1);
            for (int k = 0; k < 600 && !b.Ships[ship].Gone; k++) b.Step();
            Assert.True(b.Ships[ship].Gone);
            for (int k = 0; k < pause; k++) b.Step();
            return b.Ships[3].Order?.Target;
        }
    }

    // m7-space-battle T633 with today's guns (order 192): one alone needs longer than the window, so two finish it while it goes at the second of the three
    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public void OneAtATimeAgainstTwo(int pause)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Mandate", 2000, 0, 0), At("Mandate", 1000, 4600, 180), At("Rake", 1000, 2300, 180));
        b.Submit(SpaceOrder.Attack(3, 0));
        while (b.Ships[3].Hull * 10 > b.Ships[3].Class.HullMilli * 8) b.Step();
        (b.Ships[0].Shield, b.Ships[0].Hull) = (0, 1);
        for (int k = 0; k < 600 && !b.Ships[0].Gone; k++) b.Step();
        Assert.True(b.Ships[0].Gone);
        for (int k = 0; k < pause; k++) b.Step();
        b.Submit(SpaceOrder.Attack(3, b.Ships[3].Order?.Target is 1 ? 2 : 1)); // not the one it goes for by itself
        for (int k = 0; k < 3000 && !b.Ships[3].Gone; k++) b.Step();
        Assert.True(b.Ships[3].Gone && !b.Ships[1].Gone && !b.Ships[2].Gone);
        Assert.Equal((3, 1), b.MistakesOf(1).Where(s => s.Kind == StoryKind.Swarmed).Select(s => (s.Own, s.Share)).Single());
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

    // m7-space-battle T626 (order 179): a Mandate breaks the shield of a Rake, that one gets away, and its shield mends. It is a mistake only when the Mandate had been told to attack this Rake and was told to leave
    // it: not when it was sent home, or away with its own shield down, when it never had that order, still has it or got it back after a slip, and when the enemy it went for instead was destroyed
    [Theory]
    [InlineData("the other", 1)]
    [InlineData("away", 1)]
    [InlineData("away, beaten", 0)]
    [InlineData("the other, and it dies", 0)]
    [InlineData("home", 0)]
    [InlineData("a slip, then home", 0)]
    [InlineData("still at it", 0)]
    [InlineData("never told", 0)]
    public void ItLetGo(string told, int stories)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 45), At("Rake", 0, 2500, 90), At("Rake", 2500, 0, 0));
        bool dies = told.EndsWith("dies"), beaten = told.EndsWith("beaten");
        void Whole() { var m = b.Ships[0]; (m.Hull, m.Shield) = (m.Class.HullMilli, beaten ? 0 : m.Class.ShieldMilli); if (!dies) b.Ships[2].Hull = b.Ships[2].Class.HullMilli; }
        if (told != "never told") b.Submit(SpaceOrder.Attack(0, 1));
        for (int k = 0; k < 40 && b.Ships[1].Shield > 0; k++) Nailed(b, 50, Whole);
        Assert.Equal(0, b.Ships[1].Shield);
        int at = b.Tick;
        if (told.StartsWith("the other") || told.StartsWith("a slip")) b.Submit(SpaceOrder.Attack(0, 2));
        if (told.StartsWith("away")) b.Submit(SpaceOrder.Move(0, (0, -3000 * M)));
        if (told == "home") b.Submit(SpaceOrder.Retreat(0, (0, -14000 * M)));
        Nailed(b, 1, Whole);
        if (told.StartsWith("a slip"))
        {
            Nailed(b, 20, Whole); b.Submit(SpaceOrder.Attack(0, 1));
            Nailed(b, 100, Whole); b.Submit(SpaceOrder.Retreat(0, (0, -14000 * M)));
            Nailed(b, 1, Whole);
        }
        b.Ships[1].M = b.Ships[1].M with { Y = 13_000 * M * 1000 };
        if (dies) b.Ships[2].Hull = 1;
        Nailed(b, 1200, Whole);
        Assert.True(b.Ships[1].Shield > 0);
        Assert.Equal(dies, b.Ships[2].Gone);
        var s = b.MistakesOf(0).Where(s => s.Kind == StoryKind.CameBack).ToList();
        output.WriteLine($"{told}: {string.Join(" ", s)}");
        Assert.Equal(stories, s.Count);
        foreach (var x in s) Assert.Equal((0, 1, 1, false, at + 1), (x.Own, x.Enemy, x.Count, x.Told, x.From));
    }

    // m7-space-battle T627 (order 179): a Wasp behind a Mandate shoots at its engines. "Keep a small ship at its stern" is said to a player who had a Writ and used it elsewhere, not to one whose Writ was
    // there, and not to one who had none
    [Theory]
    [InlineData("elsewhere", true)]
    [InlineData("there", false)]
    [InlineData("none", false)]
    public void KeepASmallShipAtItsStern(string writ, bool told)
    {
        var two = new[] { At("Mandate", 0, 0, 0), At("Wasp", 0, -1300, 0) };
        var b = Fight(Clear, 1, Open, writ == "none" ? two : two.Append(At("Writ", 0, 3000, 0)).ToArray());
        if (writ == "there") b.Submit(SpaceOrder.Escort(2, 0, SpaceMath.HalfTurn));
        int hits = 0;
        for (int k = 0; k < 40 && hits < 3; k++) hits += Nailed(b, 50, () => { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id == 0 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); }).OfType<SystemHit>().Count(h => h.Ship == 0 && h.What == SpaceSystem.Engines);
        Assert.True(hits > 1);
        Assert.Equal(told, b.MistakesOf(0).Any(s => s.Kind == StoryKind.Engines));
    }

    // m7-space-battle T798 (order 224): that Mandate has to get away, its last engine dies and the battle is over: then it is about its engines, though the Rake took far more from the Statute meanwhile
    [Fact]
    public void ItWasStoppedByItsEngines()
    {
        var scene = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, -1300, 0), At("Writ", 0, 3000, 0), At("Statute", 6000, 0, 0), At("Rake", 6000, 2300, 180)).Scene with { Task = new SpaceTask(SpaceTaskKind.Escort, 0, ImmutableArray.Create(0), 100_000_000) };
        var b = SB.Create(scene, Clear, 1, true, true);
        for (int k = 0; k < 300 && b.Result == null; k++) Nailed(b, 50, () => { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id is 0 or 3 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); });
        Assert.Equal((1, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
        Assert.Equal((StoryKind.FewGuns, 3), (b.MistakesOf(0).MaxBy(s => s.Worth)!.Kind, b.MistakesOf(0).MaxBy(s => s.Worth)!.Own));
        Assert.Equal((StoryKind.Engines, 0, 1), (b.MistakeOf(0)!.Kind, b.MistakeOf(0)!.Own, b.MistakeOf(0)!.Enemy));
    }

    // m7-space-battle T639 (order 179): the same Mandate without a Writ, and then a Rake shoots it down: "had no escort", with who shot at its engines and who did the rest, whatever else cost more. Not when
    // there was a Writ, wherever it was; and an Indenture is no escort
    [Theory]
    [InlineData("", true)]
    [InlineData("Indenture", true)]
    [InlineData("Writ", false)]
    public void ItHadNoEscort(string small, bool told)
    {
        var b = Unescorted(small, Open);
        var s = b.MistakeOf(0);
        output.WriteLine($"{b.Tick}: {s}");
        if (told) Assert.Equal((StoryKind.NoEscort, 0, 1, 2, 1), (s!.Kind, s.Own, s.Enemy, s.Friend, s.Count));
        else Assert.NotEqual(StoryKind.NoEscort, s?.Kind);
    }

    /// <summary>A Wasp shoots at the engines of a Mandate, and a Rake shoots it down.</summary>
    private static SB Unescorted(string small, SpaceScene scene)
    {
        var ships = new List<SpaceStart> { At("Mandate", 0, 0, 0), At("Wasp", 0, -1300, 0), At("Rake", 0, 6900, 90) };
        if (small != "") ships.Add(At(small, -6500, 0, 0));
        var b = Fight(Clear, 1, scene, ships.ToArray());
        int hits = 0;
        for (int k = 0; k < 40 && hits < 3; k++) hits += Nailed(b, 50, () => { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id == 0 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); }).OfType<SystemHit>().Count(h => h.Ship == 0 && h.What == SpaceSystem.Engines);
        Assert.True(hits > 1);
        Put(b.Ships[2], 1500, 2000);
        for (int k = 0; k < 100 && !b.Ships[0].Gone; k++) Nailed(b, 100, () => { b.Ships[0].Shield = 0; b.Ships[2].Shield = b.Ships[2].Class.ShieldMilli; });
        Assert.True(b.Ships[0].Gone);
        return b;
    }

    // m7-space-battle T649: a fight that has its fleets tells nobody that a ship had no escort: there was none to bring. The named fights are such, a battle with
    // fleets of one's own is not
    [Fact]
    public void WhoeverCouldNotBringOneIsNotToldTo()
    {
        Assert.All(SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty), f => Assert.True(f.Scene(Design, Real).FleetsGiven, f.Id));
        Assert.False(SpaceScene.Of(SpaceGround.Load(Design, "rings"), SpaceFleet.Parse("Mandate"), SpaceFleet.Parse("Wasp+Rake"), 1, 1, Real).FleetsGiven);
        foreach (bool given in new[] { false, true })
        {
            var b = Unescorted("", Open with { FleetsGiven = given });
            var s = b.MistakeOf(0);
            output.WriteLine($"{given}: {s}");
            Assert.Equal(!given, s?.Kind == StoryKind.NoEscort);
        }
    }

    // m7-space-battle T628 (order 179): an enemy that shoots from farther off than the ship it shoots at can fire back. Nobody fired at it, but whoever had the order to attack it has not forgotten it
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void ItCouldNotGetAtIt(bool ordered, bool told)
    {
        var (far, near) = (Clear["Rake"], Clear["Decree"]);
        Assert.True(far.LongReachMm > near.LongReachMm + 300 * M);
        var b = Fight(Clear, 1, Open, At("Decree", 0, 0, 90), At("Rake", 0, far.LongReachMm / M - 100, 90));
        if (ordered) b.Submit(SpaceOrder.Attack(0, 1));
        Nailed(b, 1200, () => { b.Ships[0].Shield = 0; b.Ships[0].Hull = near.HullMilli; });
        Assert.Equal(told, b.MistakesOf(0).Any(s => s.Kind == StoryKind.Ignored));
    }

    // m7-space-battle T638 (order 179): two Decrees shoot one Rake down while another one, out of their reach, shoots at them. That one was not forgotten: it was its turn next. When each has an enemy of its
    // own nobody dealt with the other one. When the one they went for lives, and holds its fire, the card names both, and says which to take first; when that one did as much to them, they were at the right one
    [Theory]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, true)]
    public void OneAfterTheOther(bool together, bool dies, bool quiet, bool told)
    {
        var far = Clear["Rake"].LongReachMm / M - 100;
        var b = Fight(With(p => p with { Fog = false, QuietEnds = false }), 1, Open, At("Decree", 0, 0, 90), At("Decree", 3500, 0, 90), At("Rake", 0, far, 90), At("Rake", 0, -2500, 90), At("Rake", 3500, -2500, 90));
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, together ? 3 : 4));
        if (quiet) b.Submit(SpaceOrder.Behave(3, SpaceBehaviour.Passive));
        Nailed(b, 900, () => { foreach (var s in b.Ships) if (s.Id != 2) (s.Shield, s.Hull) = (s.Id < 2 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); });
        if (dies) b.Ships[3].Hull = 1; if (dies) b.Ships[3].Shield = 0;
        Nailed(b, 200, () => { foreach (var s in b.Ships) if (s.Id is 0 or 1 or 4 || !dies && s.Id == 3) (s.Shield, s.Hull) = (s.Id < 2 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); });
        Assert.Equal(dies, b.Ships[3].Gone);
        var s = b.MistakesOf(0).SingleOrDefault(s => s.Kind == StoryKind.Ignored && s.Enemy == 2);
        Assert.Equal(told, s != null);
        if (told) Assert.Equal(together ? 3 : -1, s!.Friend);
    }

    // m7-space-battle T748 (order 179): the same two Decrees, and the Rake they are at does not die, it leaves the field. Gone is gone: then they go at the next one, and nobody is told that the other one was forgotten meanwhile.
    // When it lives and stays, and they go on to the next one all the same, it is told
    [Theory, InlineData(true), InlineData(false)]
    public void WhomTheyDroveOffWasNoMistake(bool leaves)
    {
        var far = Clear["Rake"].LongReachMm / M - 100;
        var b = Fight(With(p => p with { Fog = false, QuietEnds = false }), 1, Open, At("Decree", 0, 0, 90), At("Decree", 3500, 0, 90), At("Rake", 0, far, 90), At("Rake", 0, -2500, 90), At("Rake", 3500, -2500, 90));
        void Whole() { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id < 2 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); }
        b.Submit(SpaceOrder.Behave(3, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Behave(4, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Attack(0, 3)); b.Submit(SpaceOrder.Attack(1, 3));
        Nailed(b, 450, Whole);
        if (leaves) (b.Ships[3].Gone, b.Ships[3].Left) = (true, true);
        b.Submit(SpaceOrder.Attack(0, 4)); b.Submit(SpaceOrder.Attack(1, 4));
        Nailed(b, 200, Whole);
        Assert.Equal(!leaves, b.MistakesOf(0).Any(s => s.Kind == StoryKind.Ignored && s.Enemy == 2));
    }

    // m7-space-battle T634 (order 179): a Rake behind a Mandate without a shield. "Let nobody get behind it" is said when the Mandate went at another one or had no order; not when it was told to fly away from
    // there, a ship that turns away shows its stern, and not when it attacks that very Rake and turns as it likes
    [Theory]
    [InlineData("nothing", true)]
    [InlineData("the other", true)]
    [InlineData("away", false)]
    [InlineData("this one", false)]
    public void ItsWeakSide(string order, bool told)
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, -2500, 90), At("Rake", 0, 2500, 90));
        if (order == "the other") b.Submit(SpaceOrder.Attack(0, 2));
        if (order == "this one") b.Submit(SpaceOrder.Attack(0, 1));
        if (order == "away") b.Submit(SpaceOrder.Move(0, (0, 9000 * M)));
        Nailed(b, 600, () => { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id == 0 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); });
        Assert.True(b.WeakSidesOf(0).Single(w => w.Enemy == 1).Ticks > 200);
        Assert.Equal(told, b.MistakesOf(0).Any(s => s.Kind == StoryKind.FewGuns && s.Enemy == 1));
    }

    // m7-space-battle T636 (order 179): a lone Decree without a shield flies away from a Rake that shoots at it all the time. It is to be saved, so the card
    // does not say that nobody fired at the Rake; with a Mandate, unhurt, that is sent somewhere else it does
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoeverFliesOffCannotAnswer(bool friend)
    {
        var ships = new List<(string, long, long, int)> { ("Decree", 0, 0, 0), ("Rake", 0, -2500, 90) };
        if (friend) ships.Add(("Mandate", 5000, 0, 0));
        var b = Fight(Clear, 1, Open, ships.Select(s => At(s.Item1, s.Item2, s.Item3, s.Item4)).ToArray());
        b.Submit(SpaceOrder.Move(0, (0, 6000 * M))); b.Submit(SpaceOrder.Attack(1, 0));
        if (friend) b.Submit(SpaceOrder.Move(2, (5000 * M, 3000 * M)));
        Nailed(b, 900, () => { foreach (var s in b.Ships) (s.Shield, s.Hull) = (s.Id == 0 ? 0 : s.Class.ShieldMilli, s.Class.HullMilli); });
        Assert.True(b.HullShot(1, 0) > 0);
        Assert.Equal(friend, b.MistakesOf(0).Any(s => s.Kind == StoryKind.Ignored && s.Enemy == 1));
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
                    if (s.Friend >= 0) Assert.Equal(s.Kind is StoryKind.Swarmed or StoryKind.Bombed or StoryKind.Ignored ? 1 - side : side, b.Ships[s.Friend].Side); // Ignored: the other enemy that all guns were on
                    int dead = s.Kind switch { StoryKind.Together => s.Enemy, StoryKind.Swarmed or StoryKind.Alone => s.Own, _ => -1 };
                    if (dead >= 0) Assert.Equal(ShipFate.Destroyed, b.Ships[dead].Fate);
                    if (s.Kind == StoryKind.Ignored) Assert.DoesNotContain(fired, f => f.Target == s.Enemy && f.Tick > s.From && f.Tick < s.To);
                    if (s.Kind is StoryKind.Together or StoryKind.Swarmed) Assert.True(fired.Where(f => f.Target == dead && f.Tick <= s.To).Select(f => f.Ship).Distinct().Count() >= s.Count);
                }
            }
        });
    }

    // m7-space-battle T635 (order 179): somebody who does what the card asks for, in every named fight: all ships at one enemy until it is gone, then at the next; and once more, with big ships that fly away
    // when their shield is down and a third of the hull is gone. None of their mistakes that are worth a sentence, the dearest or not, may be that they aimed at several at once, let go of a broken shield, or forgot an enemy
    [Theory, Trait("Category", "Play")]
    [InlineData(false, 7000UL)]
    [InlineData(false, 8000UL)]
    [InlineData(true, 7000UL)]
    [InlineData(true, 8000UL)]
    public void WhoeverDoesItIsNotToldTo(bool saves, ulong start)
    {
        var fights = SpaceFight.All(Design).ToArray();
        var wrong = new string[fights.Length];
        Parallel.For(0, fights.Length, k =>
        {
            var f = fights[k];
            var scene = f.Scene(Design, Real, start);
            var b = SB.Create(scene, Real, start, false, true);
            var (hand, foe) = (new OneAtATimePlayer(f.Side, saves), SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, start));
            while (b.Result == null && b.Tick < 9000)
            {
                b.Step(); b.DrainEvents();
                foreach (var o in hand.Think(b.View(f.Side)).Concat(foe.Think(b.View(1 - f.Side)))) b.Submit(o);
            }
            wrong[k] = string.Join("; ", SB.WorthTelling(b.MistakesOf(f.Side), b.Lost(f.Side)).Where(s => s is { Kind: StoryKind.CameBack } or { Kind: StoryKind.Swarmed, Share: > 1 } or { Kind: StoryKind.Ignored, Friend: < 0 }).Select(s => $"{f.Id} {s}"));
        });
        foreach (string w in wrong.Where(w => w != "")) output.WriteLine(w);
        Assert.All(wrong, w => Assert.Equal("", w));
    }

    /// <summary>All at the nearest enemy, big ones first, until it is gone. Saves: a big ship whose shield is down and that has lost a third of its hull flies away from it, and comes back when its shield is.</summary>
    private sealed class OneAtATimePlayer(int side, bool saves) : ISpaceCommander
    {
        private int _target = -1;
        private readonly HashSet<int> _away = new();

        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var orders = new List<SpaceOrder>();
            if (v.Tick % 20 != 0) return orders;
            var own = v.Ships.Where(s => s.Side == side).ToList();
            var foes = v.Ships.Where(s => s.Side != side).ToList();
            if (own.Count == 0) return orders;
            if (foes.All(x => x.Id != _target))
            {
                if (own.Any(s => s.Order is { Kind: SpaceOrderKind.Attack } a && a.Target == _target)) return orders; // out of sight for a moment: they look for it
                if (foes.Count == 0) return v.Tick % 100 == 0 ? own.Where(s => s.Order == null).Select(s => SpaceOrder.Move(s.Id, (0, 0))).ToList() : orders;
                _target = foes.OrderBy(x => x.Class.Small).ThenBy(x => own.Min(s => SpaceMath.Length(x.Motion.Xmm - s.Motion.Xmm, x.Motion.Ymm - s.Motion.Ymm))).ThenBy(x => x.Id).First().Id;
            }
            var t = foes.First(x => x.Id == _target).Motion;
            foreach (var s in own)
            {
                if (saves && !s.Class.Small && s.Shield == 0 && s.Hull * 3 < s.Class.HullMilli * 2 && _away.Add(s.Id))
                {
                    long dx = s.Motion.Xmm - t.Xmm, dy = s.Motion.Ymm - t.Ymm, far = Math.Max(1, SpaceMath.Length(dx, dy));
                    orders.Add(SpaceOrder.Move(s.Id, (s.Motion.Xmm + dx * 6000 / far * M, s.Motion.Ymm + dy * 6000 / far * M)));
                }
                if (s.Shield > 0) _away.Remove(s.Id);
                if (!_away.Contains(s.Id) && !(s.Order is { Kind: SpaceOrderKind.Attack } a && a.Target == _target)) orders.Add(SpaceOrder.Attack(s.Id, _target));
            }
            return orders;
        }
    }
}
