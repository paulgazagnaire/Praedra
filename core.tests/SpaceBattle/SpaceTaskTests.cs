using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A fight with a task ends with its task: the convoy gets through, or it does not. rule: m7-space-battle §31.7</summary>
public class SpaceTaskTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design));

    /// <summary>A Mandate and two troop ships at the edge against a Rake that is far away; the Hand guards ships 1 and 2.</summary>
    private static SB Convoy(int side = 0, int ready = 0) => SB.Create(Open with
    {
        Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Bond", -1500, -7300, 180), At("Bond II", 1500, -7300, 180), At("Rake", 0, 6500, 180)),
        Task = side < 0 ? null : new SpaceTask(SpaceTaskKind.Escort, side, ImmutableArray.Create(1, 2), ready),
    }, Real, 1, true, true);

    private static void Until(SB b, Func<bool> there, int most = 3000) { for (int end = b.Tick + most; !there() && b.Tick < end;) b.Step(); Assert.True(there(), $"not until tick {b.Tick}"); }

    // m7-space-battle T340: the last guarded ship jumps, and the battle is over in that tick, won by the guard, though both sides still have ships on the field; without a task it goes on
    [Fact]
    public void TheConvoyGetsThrough()
    {
        var b = Convoy();
        b.Submit(SpaceOrder.Retreat(1));
        Until(b, () => b.Ships[1].Gone);
        Assert.Null(b.Result);
        Assert.Equal((1, 1), b.Scene.Task!.Count(b.Ships));
        b.Submit(SpaceOrder.Retreat(2));
        Until(b, () => b.Result != null);
        Assert.Equal((0, SpaceEndReason.Task, b.Tick), (b.Result!.Winner, b.Result.Reason, b.Ships[2].Tally.GoneAt));
        Assert.Equal((0, 2), b.Scene.Task!.Count(b.Ships));
        Assert.Equal((ShipFate.OnField, ShipFate.OnField), (b.Ships[0].Fate, b.Ships[3].Fate));
        // the hold on the field is not decided: nobody goes after anybody. rule: m7-pursuit §C1
        Assert.False(SpaceChase.Can(b, 0)); Assert.False(SpaceChase.Can(b, 1));

        var plain = Convoy(-1);
        plain.Submit(SpaceOrder.Retreat(1)); plain.Submit(SpaceOrder.Retreat(2));
        Until(plain, () => plain.Ships[1].Gone && plain.Ships[2].Gone);
        for (int k = 20; k > 0 && plain.Result == null; k--) plain.Step();
        Assert.Null(plain.Result);
    }

    // m7-space-battle T345: their jump drives count from the tick on in which they are ready, not before, and the preview says so; everybody else may jump at once
    [Fact]
    public void NotBeforeTheirDrivesAreReady()
    {
        var b = Convoy(0, 900);
        b.Ships[0].M.Y = -7_350_000_000; // the Mandate at the edge as well
        foreach (int i in new[] { 0, 1, 2 }) b.Submit(SpaceOrder.Retreat(i));
        Assert.Equal((0, 900, 900, 0), (b.Scene.HotUntil(b.View(0).Ship(0)!, Real.Params), b.Scene.HotUntil(b.View(0).Ship(1)!, Real.Params), b.Scene.HotUntil(b.View(0).Ship(2)!, Real.Params), b.Scene.HotUntil(0, Real.Params)));
        Until(b, () => b.Ships[0].Gone, 600);
        Assert.Equal((false, false), (b.Ships[1].Gone, b.Ships[2].Gone));
        Assert.Equal(900 + Real.Params.JumpTicks, b.View(0).Ship(1)!.LeavesAt);
        Until(b, () => b.Result != null);
        Assert.Equal((0, SpaceEndReason.Task, 900 + Real.Params.JumpTicks), (b.Result!.Winner, b.Result.Reason, b.Tick));
    }

    // m7-space-battle T341: one of them alive is enough, whichever comes last; none alive, and the other side has won, whatever it has lost itself
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void OneIsEnough(bool both, int winner)
    {
        var b = Convoy();
        b.Ships[2].Hull = 0;
        for (int k = 2; k > 0 && b.Result == null; k--) b.Step();
        Assert.Equal((ShipFate.Destroyed, false), (b.Ships[2].Fate, b.Result != null));
        if (both) b.Ships[1].Hull = 0; else b.Submit(SpaceOrder.Retreat(1));
        Until(b, () => b.Result != null);
        Assert.Equal((winner, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
    }

    // m7-space-battle T814: "escort all": the first one lost, or stopped for good, decides it, though another one lives or has got away; all of them away, and the guard has won. The file says it and the record keeps it
    [Fact]
    public void EveryOneOfThem()
    {
        static SB All() { var c = Convoy(); return SB.Create(c.Scene with { Task = c.Scene.Task! with { All = true } }, Real, 1, true, true); }
        var lost = All(); lost.Ships[2].Hull = 0; Until(lost, () => lost.Result != null, 3);
        Assert.Equal((1, SpaceEndReason.Task, ShipFate.OnField), (lost.Result!.Winner, lost.Result.Reason, lost.Ships[1].Fate));
        var stopped = All(); stopped.Submit(SpaceOrder.Retreat(1)); Until(stopped, () => stopped.Ships[1].Gone); Assert.Null(stopped.Result);
        stopped.SetEngineHits(2, Flight.EnginesOut); stopped.Step(); Assert.Equal((1, SpaceEndReason.Task), (stopped.Result!.Winner, stopped.Result.Reason));
        var home = All(); foreach (int i in new[] { 1, 2 }) home.Submit(SpaceOrder.Retreat(i)); Until(home, () => home.Result != null);
        Assert.Equal((0, SpaceEndReason.Task), (home.Result!.Winner, home.Result.Reason));

        var fight = SpaceFight.Load(Design, "the-convoy"); Assert.False((fight with { Task = "escort: Bond+Bond II after 270 s" }).Scene(Design, Real).Task!.All); // the row itself says `escort all` since 29 December
        var b = SB.Create(fight.Scene(Design, Real), Real, 3); Assert.True(b.Scene.Task!.All); for (int k = 0; k < 5; k++) b.Step();
        Assert.True(SpaceRecord.Of(b.Record.Lines()).Task!.All);
    }

    // m7-space-battle T795: whoever can never leave any more is stopped. With the last engine of the last of them dead, or its jump drive broken, the battle is over and the other side has won, though the ships are still there; one that has
    // got away before is enough for the guard; three hits on the engines are not enough, and as long as another one can leave it goes on
    [Fact]
    public void WhoCannotLeaveIsStopped()
    {
        var b = Convoy();
        b.SetEngineHits(2, Flight.EnginesOut); b.SetEngineHits(1, Flight.EnginesOut - 1);
        for (int k = 50; k > 0; k--) b.Step();
        Assert.Equal((true, false, true), (b.Ships[2].EnginesOut, b.Ships[1].EnginesOut, b.Result == null));
        b.SetEngineHits(1, Flight.EnginesOut);
        b.Step();
        Assert.Equal((1, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
        Assert.Equal((ShipFate.OnField, ShipFate.OnField, ShipFate.OnField), (b.Ships[0].Fate, b.Ships[1].Fate, b.Ships[2].Fate));

        var jump = Convoy();
        foreach (int i in new[] { 1, 2 }) jump.Ships[i].Systems[(int)SpaceSystem.Jump] = SpaceDamage.Broken;
        jump.Step();
        Assert.Equal((1, SpaceEndReason.Task), (jump.Result!.Winner, jump.Result.Reason));

        var part = Convoy();
        part.Submit(SpaceOrder.Retreat(1));
        Until(part, () => part.Ships[1].Gone);
        part.SetEngineHits(2, Flight.EnginesOut);
        part.Step();
        Assert.Equal((0, SpaceEndReason.Task), (part.Result!.Winner, part.Result.Reason));
    }

    // m7-space-battle T796: with nobody left who came to stop them the guard has the field and tows its ships home, dead engines or not; and a raid is not over because the ship in its dock cannot fly
    [Fact]
    public void StoppedByWhomeverIsStillThere()
    {
        var b = Convoy();
        b.Ships[3].Hull = 0; foreach (int i in new[] { 1, 2 }) b.SetEngineHits(i, Flight.EnginesOut);
        Until(b, () => b.Result != null, 5);
        Assert.Equal((0, SpaceEndReason.Destroyed), (b.Result!.Winner, b.Result.Reason));

        var raid = SB.Create(Convoy().Scene with { Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50) }, Real, 1, true, true);
        raid.SetEngineHits(1, Flight.EnginesOut);
        for (int k = 50; k > 0; k--) raid.Step();
        Assert.Null(raid.Result);
    }

    // m7-space-battle T342: the enemy is beaten while one of them lives: won as any battle. The guard's own warships are lost: nothing left that could hurt anybody, and still it has not lost, for they can get away
    [Fact]
    public void WhoIsLeftAlone()
    {
        var won = Convoy();
        won.Ships[2].Hull = 0; won.Ships[3].Hull = 0;
        Until(won, () => won.Result != null, 5);
        Assert.Equal((0, SpaceEndReason.Destroyed), (won.Result!.Winner, won.Result.Reason));

        foreach (int side in new[] { -1, 0 })
        {
            var b = Convoy(side);
            b.Ships[0].Hull = 0;
            for (int k = Real.Params.HelplessTicks + 20; k > 0 && b.Result == null; k--) b.Step();
            if (side < 0) { Assert.Equal((1, SpaceEndReason.Helpless), (b.Result!.Winner, b.Result.Reason)); continue; }
            Assert.Equal((0, true), (b.Helpless, b.Result == null));
            b.Submit(SpaceOrder.Retreat(1)); b.Submit(SpaceOrder.Retreat(2));
            Until(b, () => b.Result != null);
            Assert.Equal((0, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
        }
    }

    // m7-space-battle T343: the file says it, the ships of the scene have it, from every start and whoever is the player; a class that is not there is an error, and so is a word nobody knows
    [Fact]
    public void TheFileSaysIt()
    {
        var fight = SpaceFight.Load(Design, "the-convoy");
        foreach (var f in new[] { fight, fight with { Side = 1 - fight.Side } })
            foreach (ulong start in new ulong[] { 1, 7 })
            {
                var scene = f.Scene(Design, Real, start);
                Assert.Equal((SpaceTaskKind.Escort, 0, 2700), (scene.Task!.Kind, scene.Task.Side, scene.Task.Ready));
                Assert.Equal(new[] { "Bond", "Bond II" }, scene.Task.Ships.Select(i => scene.Ships[i].Class));
            }
        Assert.Null(SpaceFight.Load(Design, "two-lamps").Scene(Design, Real).Task);
        foreach (string wrong in new[] { "escort: Bond+Edict after 210 s", "escort: Bond", "burn: Bond after 210 s", "escort: Bond+Rake after 210 s" }) Assert.Throws<DataLoadException>(() => (fight with { Task = wrong }).Scene(Design, Real));
    }

    // m7-space-battle T344: the record keeps it, and the same battle ends in the same tick when it is fought again
    [Fact]
    public void WrittenDownAndFoughtAgain()
    {
        static SB Fought(ulong dice)
        {
            var b = SB.Create(SpaceFight.Load(Design, "the-convoy").Scene(Design, Real), Real, dice);
            foreach (int i in b.Scene.Task!.Ships) b.Submit(SpaceOrder.Retreat(i));
            var foe = new SimpleEnemy(1);
            while (b.Result == null) { b.Step(); foreach (var o in foe.Think(b.View(1))) b.Submit(o); }
            return b;
        }
        // with some dice the Mandate shoots all of them down before the convoy is off (on the wider Belt with 3): this is about the first one that ends with its task
        var b = new ulong[] { 3, 4, 5, 6, 7, 8 }.Select(Fought).First(x => x.Result!.Reason == SpaceEndReason.Task);
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal((b.Scene.Task!.Kind, b.Scene.Task.Side, b.Scene.Task.Ready), (record.Task!.Kind, record.Task.Side, record.Task.Ready));
        Assert.Equal(b.Scene.Task.Ships.ToArray(), record.Task.Ships.ToArray());
        var again = record.Again(Design, Real);
        Assert.Null(record.PartsAt);
        Assert.Equal((b.StateHash(), b.Result!.Tick, b.Result.Winner), (again.StateHash(), again.Result!.Tick, again.Result.Winner));
    }

    // m7-space-battle T540: the Hand has to stop the Homeward and the Collective attacks. It does not wait for them as a defender does: after 60 s both its big ships are 4.5 km further on
    // (3 km before), the Subpoena beside the Mandate II and not behind it, and from four seconds after the Homeward came into sight the guns of both are for it, for as long as it is seen
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void WhoeverHasToStopThemGoesForThem(int seed)
    {
        const int Homeward = 4;
        var b = SB.Create(SpaceFight.Load(Design, "no-way-out").Scene(Design, Real, (ulong)seed), Real, (ulong)seed, false, true);
        var heads = new ISpaceCommander[] { new ComputerAdmiral(0, AdmiralGrade.Normal, (ulong)seed), new SimpleEnemy(1) };
        Assert.Equal((SpaceTaskKind.Escort, 1, "Homeward"), (b.Scene.Task!.Kind, b.Scene.Task.Side, b.Ships[Homeward].Class.Name));
        var big = b.Ships.Where(s => s.Side == 0 && !s.Class.Small).ToList();
        Assert.Equal(2, big.Count);
        var from = big.Select(s => s.M.Ymm).ToList();
        int seen = 0;
        while (b.Result == null && b.Tick < 900)
        {
            b.Step();
            for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
            if (b.Tick == 600) Assert.All(big.Select((s, i) => s.M.Ymm - from[i]), way => Assert.True(way > 4_500_000, $"after 60 s only {way / 1_000_000.0:0.0} km"));
            seen = b.View(0).Ship(Homeward) != null ? seen + 1 : 0;
            if (seen > 40) Assert.All(big.Where(s => !s.Gone), s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: Homeward }, $"{b.Tick / 10} s: the {s.Class.Name} has {s.CurrentOrder}"));
        }
        Assert.True(b.Tick > 600);
    }

    // m7-space-battle T694: the Homeward is what the Hand came for. While the Subpoena holds it here its admiral leaves it far behind its guards instead of bringing it along to the guns: between 45 and 90 s a big ship of the Hand is
    // hardly ever within 4 km of it, and it is still there. Before, it flew one kilometre beside the Ark: 78 of 100 of that time within 4 km, and in three of these six starts it was gone after 90 s
    [Fact]
    public void WhatTheyCameForStaysOutOfReach()
    {
        var fight = SpaceFight.Load(Design, "no-way-out"); int near = 0, all = 0, there = 0;
        Parallel.For(1, 7, n =>
        {
            var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true);
            var heads = new[] { SpaceFight.Enemy(b.Scene, 0, AdmiralGrade.Normal, (ulong)n), SpaceFight.Enemy(b.Scene, 1, AdmiralGrade.Normal, (ulong)n) };
            var kept = b.Ships[b.Scene.Task!.Ships.Single()];
            Assert.Equal(1, kept.Side);
            while (b.Tick < 900 && !kept.Gone)
            {
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                b.Step();
                if (b.Tick <= 450) continue;
                Interlocked.Increment(ref all);
                if (b.Ships.Any(s => s.Side == 0 && !s.Gone && !s.Class.Small && SpaceMath.Length(s.M.Xmm - kept.M.Xmm, s.M.Ymm - kept.M.Ymm) < 4_000_000)) Interlocked.Increment(ref near);
            }
            if (!kept.Gone) Interlocked.Increment(ref there);
        });
        output.WriteLine($"within 4 km {near * 100 / all} of 100 of the time, still there in {there} of 6");
        Assert.InRange(near * 100 / all, 0, 25);
        Assert.Equal(6, there);
    }

    // m7-space-battle T782: the Homeward lies 7.5 km behind its guard, and a Decree II of the Hand has come round and lies between the two. The Homeward does not fly to its place behind the guard past that ship, it flies away from it:
    // in 40 s it comes no nearer to it than its turn takes, a tenth, and is farther off at the end. Before, it flew through its guns, 1.1 km after 40 s and on its way past it
    [Fact]
    public void ItDoesNotFleeThroughTheGuns()
    {
        var b = SB.Create(Open with
        {
            Ships = ImmutableArray.Create(At("Homeward", 0, -3000, 0), At("Ark", 0, 4500, 0), At("Mandate", 0, 6800, 180), At("Decree II", 300, -200, 180)),
            Task = new SpaceTask(SpaceTaskKind.Escort, 1, ImmutableArray.Create(0), 1200),
        }, Harmless, 1, false, true);
        var head = new ComputerAdmiral(1, AdmiralGrade.Normal, 1); long Far() => SpaceMath.Length(b.Ships[0].M.Xmm - b.Ships[3].M.Xmm, b.Ships[0].M.Ymm - b.Ships[3].M.Ymm);
        foreach (int i in new[] { 2, 3 }) b.Submit(SpaceOrder.Behave(i, SpaceBehaviour.Passive));
        long start = Far(), least = start;
        while (b.Tick < 400) { b.Step(); foreach (var o in head.Think(b.View(1))) b.Submit(o); least = Math.Min(least, Far()); }
        output.WriteLine($"{start / 1000} m at the start, never under {least / 1000}, at the end {Far() / 1000}; its order {b.Ships[0].CurrentOrder}");
        Assert.True(least >= start * 9 / 10 && Far() > start + 200_000, $"{start / 1000} {least / 1000} {Far() / 1000}");
    }

    // m7-space-battle T782: the same when its guard is nearer to that ship than it is itself, on the far side of it: the place behind the guard still lies past the guns; and it lies out to the side of the line
    [Theory, InlineData(0, 2300, 0), InlineData(900, 2300, 0), InlineData(-900, 2300, 0), InlineData(0, 2300, 900)]
    public void NorPastAGuardThatIsNearerToThem(int gunX, int guardY, int keptX)
    {
        var b = SB.Create(Open with
        {
            Ships = ImmutableArray.Create(At("Homeward", keptX, -3000, 0), At("Ark", 0, guardY, 0), At("Mandate", 0, 6800, 180), At("Decree II", gunX, 0, 180)),
            Task = new SpaceTask(SpaceTaskKind.Escort, 1, ImmutableArray.Create(0), 1200),
        }, Harmless, 1, false, true);
        var head = new ComputerAdmiral(1, AdmiralGrade.Normal, 1); long Far() => SpaceMath.Length(b.Ships[0].M.Xmm - b.Ships[3].M.Xmm, b.Ships[0].M.Ymm - b.Ships[3].M.Ymm);
        foreach (int i in new[] { 2, 3 }) b.Submit(SpaceOrder.Behave(i, SpaceBehaviour.Passive));
        long start = Far(), least = start; int orders = 0;
        while (b.Tick < 600) { b.Step(); foreach (var o in head.Think(b.View(1))) { b.Submit(o); if (o.Ship == 0 && o.Kind == SpaceOrderKind.Move) orders++; } least = Math.Min(least, Far()); }
        output.WriteLine($"{start / 1000} m at the start, never under {least / 1000}, at the end {Far() / 1000}; {orders} orders");
        Assert.True(least >= start * 85 / 100, $"{start / 1000} {least / 1000} {Far() / 1000}");
    }

    /// <summary>The Hand has put its Bond at this place far from its Mandate, which fights back but does not move; the Collective has to stop it and comes with these ships. The guns do no harm.</summary>
    private static SB Hidden((int X, int Y) at, params string[] hunters) => SB.Create(Open with
    {
        Ships = ImmutableArray.CreateRange(new[] { At("Mandate", 0, -1500, 0), At("Bond", at.X, at.Y, 0) }.Concat(hunters.Select((name, k) => At(name, 1500 * k - 1500, 6500, 180)))),
        Task = new SpaceTask(SpaceTaskKind.Escort, 0, ImmutableArray.Create(1), 9000),
        Attacker = 1, Ground = new SpaceGround("open", Open.RadiusMm, ImmutableArray<SpaceShape>.Empty, ImmutableArray<SpaceShape>.Empty, ImmutableArray.Create(new SideStart(0, -6_000_000, 0), new SideStart(0, 6_000_000, SpaceMath.Turn / 2))), // the Hand was there first: nobody knows where its ships lie
    }, Blunt, 1, false, true);
    private static readonly SpaceData Blunt = With(p => p with { DamagePercent = 0 });

    /// <summary>One step of a battle in which the Mandate stays where it is, and the orders that the computer gives.</summary>
    private static List<SpaceOrder> Hunted(SB b, ComputerAdmiral head)
    {
        if (b.Tick == 0) b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        b.Step();
        var orders = head.Think(b.View(1)).ToList();
        foreach (var o in orders) b.Submit(o);
        return orders;
    }

    // m7-space-battle T784: a transport that lies hidden near the rim, far from the Mandate, is found wherever it lies in the time the scout needs to set out, to fly to the edge behind the Mandate and once round (400 s), also when he goes the wrong way round first; when nobody goes looking he finds it in
    // two of three starts at the most
    [Fact]
    public void TheHunterGoesLooking()
    {
        var normal = Blunt.Admirals[(int)AdmiralGrade.Normal]; var found = new int[2];
        foreach (var (x, y) in new[] { (-6200, -3500), (6200, -3500), (-7000, 0), (7000, 0) })
            for (ulong n = 1; n <= 3; n++)
            {
                var seen = new[] { -1, -1 };
                for (int looks = 0; looks < 2; looks++)
                {
                    var b = Hidden((x, y), "Grudge", "Rake", "Dodger"); var head = new ComputerAdmiral(1, looks == 1 ? normal : normal with { LooksS = 9999 }, n);
                    while (b.Tick < 4000 && seen[looks] < 0) { Hunted(b, head); if (b.View(1).Ship(1) != null) seen[looks] = b.Tick; }
                    if (seen[looks] >= 0) found[looks]++;
                }
                output.WriteLine($"at {x};{y}, start {n}: seen after {Said(seen[1])}, without looking after {Said(seen[0])}");
            }
        output.WriteLine($"{found[1]} of 12, without looking {found[0]}");
        Assert.Equal(12, found[1]); Assert.True(found[0] <= 8, $"{found[0]}");
        static string Said(int tick) => tick < 0 ? "never" : $"{tick / 10} s";
    }

    // m7-space-battle T784: what the guard is told, from its own view: a small enemy that flies along the edge far from the others looks for its ship; not one that crosses the field, one that has a friend beside it, or one that sees that ship
    // already; and its ship is found when they see it and no big friend is within 4 km of it
    [Fact]
    public void TheGuardIsToldOfTheHunter()
    {
        bool leaves = false; // the Bond has the order to leave
        Assert.Equal(("Dodger", ""), Told((-7000, 0), ("Dodger", 6800, 0, 0, 5400, 4600)));                                        // along the edge
        Assert.Equal(("", ""), Told((-7000, 0), ("Dodger", 6800, 0, 270, 1500, 0)));                                              // away from it, to the middle
        Assert.Equal(("", ""), Told((-7000, 0), ("Dodger", 6800, 0, 0, 5400, 4600), ("Rake", 5600, 1500, 0, 4600, 4600)));         // with the others
        Assert.Equal(("", ""), Told((-7000, 0), ("Grudge", 6800, 0, 0, 5400, 4600)));                                             // a big one goes there to fight
        Assert.Equal(("", "Bond"), Told((6800, 2500), ("Dodger", 6800, 0, 0, 5400, 4600)));                                        // it has found it
        Assert.Equal(("", ""), Told((6800, 2500), ("Dodger", 6800, 0, 0, 5400, 4600), ("Mandate", 4500, 2500, 0, 4500, 2400)));   // its guard is there
        leaves = true; Assert.Equal(("", ""), Told((6800, 2500), ("Dodger", 6800, 0, 0, 5400, 4600)));                             // told to leave: he has read that they see it, nobody found it

        (string Looks, string Found) Told((int X, int Y) bond, params (string Name, int X, int Y, int H, int ToX, int ToY)[] others)
        {
            var b = SB.Create(Open with
            {
                Ships = ImmutableArray.CreateRange(new[] { At("Bond", bond.X, bond.Y, 0), At("Writ", 5200, -300, 0) }.Concat(others.Select(o => At(o.Name, o.X, o.Y, o.H)))),
                Task = new SpaceTask(SpaceTaskKind.Escort, 0, ImmutableArray.Create(0), 9000),
            }, Blunt, 1, false, true);
            for (int i = 0; i < 2; i++) b.Submit(SpaceOrder.Behave(i, SpaceBehaviour.Passive));
            for (int i = 0; i < others.Length; i++) b.Submit(SpaceOrder.Move(2 + i, (others[i].ToX * 1000L, others[i].ToY * 1000L)));
            if (leaves) b.Submit(SpaceOrder.Retreat(0));
            for (int i = 0; i < 80; i++) b.Step();
            var v = b.View(0); string Name(int id) => id < 0 ? "" : v.Ship(id)!.Class.Name; Assert.All(others, o => Assert.Contains(v.Ships, s => s.Class.Name == o.Name));
            Assert.Equal(-1, RimWatch.LooksFor(b.View(1), 1)); Assert.Equal(-1, RimWatch.Found(b.View(1), 1)); // whoever hunts is told nothing
            return (Name(RimWatch.LooksFor(v, 0)), Name(RimWatch.Found(v, 0)));
        }
    }

    // m7-space-battle T784: he looks by what he has seen and never by where it is: two battles that differ only in where the transport lies get the same orders to the letter until one of the two is in sight
    [Fact]
    public void HeDoesNotKnowWhereItIs()
    {
        int along = 0;
        for (ulong n = 1; n <= 6; n++)
        {
            var (left, right) = (Hidden((-6200, -3500), "Grudge", "Rake", "Dodger", "Wasp"), Hidden((6200, -3500), "Grudge", "Rake", "Dodger", "Wasp"));
            var (one, other) = (new ComputerAdmiral(1, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n));
            while (true)
            {
                var (a, b) = (Hunted(left, one), Hunted(right, other));
                if (left.View(1).Ship(1) != null || right.View(1).Ship(1) != null) break;
                Assert.Equal(string.Join('\n', a.Select(Words)), string.Join('\n', b.Select(Words)));
                along += a.Count(o => AlongRim(left, o));
                Assert.True(left.Tick < 3000);
            }
            output.WriteLine($"start {n}: the same for {left.Tick / 10} s, {along} orders along the rim so far");
            Assert.True(left.Tick > 400);
        }
        Assert.True(along > 2);
        static string Words(SpaceOrder o) => $"{o.Ship} {o.Kind} {o.Target} {o.Behaviour}: {string.Join(' ', o.Points)}";
    }

    /// <summary>A small ship is sent along the rim.</summary>
    private static bool AlongRim(SB b, SpaceOrder o) => o.Kind == SpaceOrderKind.Move && b.Ships[o.Ship].Class.Small && o.Points.Length > 1 && o.Points.All(p => SpaceMath.Length(p.X, p.Y) > 6_000_000);

    // m7-space-battle T784: on Normal one sets out soon after the first contact, on Hard one of two small ships at once and the only one not; on Easy nobody does until a minute later
    [Fact]
    public void WhoSetsOutAndWhen()
    {
        int First(AdmiralGrade grade, params string[] hunters)
        {
            var b = Hidden((-6200, -3500), hunters); var head = new ComputerAdmiral(1, grade, 1);
            while (b.Tick < 3000) if (Hunted(b, head).Exists(o => AlongRim(b, o))) return b.Tick;
            return b.Tick;
        }
        string[] two = ["Grudge", "Rake", "Dodger", "Wasp"], one = ["Grudge", "Rake", "Dodger"];
        var (normal, hard, only, easy) = (First(AdmiralGrade.Normal, two), First(AdmiralGrade.Hard, two), First(AdmiralGrade.Hard, one), First(AdmiralGrade.Easy, two));
        output.WriteLine($"Normal after {normal / 10} s, Hard after {hard / 10} s, with one small ship after {only / 10} s, Easy after {easy / 10} s");
        Assert.True(normal > 200 && hard < 30 && only > 200 && easy > normal + 500, $"{normal} {hard} {only} {easy}");
    }

    // m7-space-battle T604: whatever plan it draws, whoever has to stop them never draws the one that lets the enemy come, and all its big ships are sent to where the enemy is, more than 8 km on; without the
    // task it does stand off in some of these 48 starts of No Way Out
    [Fact]
    public void WhoeverHasToStopThemNeverStandsOff()
    {
        int waits = 0;
        for (ulong n = 1; n <= 48; n++)
            foreach (bool told in new[] { true, false })
            {
                var scene = SpaceFight.Load(Design, "no-way-out").Scene(Design, Real, n);
                var b = SB.Create(told ? scene : scene with { Task = null }, Real, n, false, true);
                var hand = new ComputerAdmiral(0, AdmiralGrade.Normal, n);
                while (b.Tick < 3) { b.Step(); foreach (var o in hand.Think(b.View(0))) b.Submit(o); }
                if (!told) { if (hand.Plan == AdmiralPlan.StandOff) waits++; continue; }
                Assert.NotEqual(AdmiralPlan.StandOff, hand.Plan);
                Assert.All(b.Ships.Where(s => s.Side == 0 && !s.Class.Small), s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Move } o && o.Points[^1].Y - s.M.Ymm > 8_000_000, $"start {n}, {hand.Plan}: the {s.Class.Name} has {s.CurrentOrder}"));
            }
        Assert.True(waits > 0);
    }
}
