using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Burn it and get home, and nobody leaves this place: the two other tasks. rule: m7-space-battle §31.7, §31.8</summary>
public class SpaceRaidTaskTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design));

    /// <summary>A Tender and a Mandate in the middle; a Homeward and two Rakes that came for the Tender lie at the edge.</summary>
    private static SB Yard() => SB.Create(Open with
    {
        Ships = ImmutableArray.Create(At("Mandate", 0, 4500, 0), At("Tender", 0, 6900, 0), At("Homeward", -2000, -7050, 180), At("Rake", 0, -7350, 180), At("Rake", 2000, -7050, 180)),
        Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50),
    }, Real, 1, true, true);

    private static void Until(SB b, Func<bool> there, int most = 3000) { for (int end = b.Tick + most; !there() && b.Tick < end;) b.Step(); Assert.True(there(), $"not until tick {b.Tick}"); }

    // m7-space-battle T346: the Tender is burnt and at least half of the raiders by cost are home: won, in the tick in which the last of them jumps; fewer, or the Tender lives: lost
    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(true, 1, 1)]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 0)]
    public void BurnItAndGetHome(bool burnt, int lost, int winner)
    {
        var b = Yard(); var task = b.Scene.Task!;
        b.Step();
        if (burnt) b.Ships[1].Hull = 0;
        for (int i = 0; i < lost; i++) b.Ships[3 - i].Hull = 0; // a Rake first, then the Homeward
        for (int i = 0; i < 5; i++) b.Step();
        Assert.Null(b.Result); // burnt is not home yet
        Assert.Equal((burnt ? 0 : 1, burnt ? 0 : 1), (b.View(0).TaskLeft, b.View(1).TaskLeft)); // both sides know
        for (int i = 2; i < 5; i++) if (!b.Ships[i].Gone) b.Submit(SpaceOrder.Retreat(i));
        Until(b, () => b.Result != null);
        Assert.Equal(b.Ships.Where(s => s.Side == 1).Max(s => s.Tally.GoneAt), b.Tick);
        Assert.Equal((winner, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
        Assert.Equal(winner == 1, burnt && task.RaidersLeft(b.Ships) >= 50);
    }

    // m7-space-battle T352: in the fog the raiders know from the first tick where the ship lies that they came for, and nothing about the guard; the mark goes when somebody looks there and it is not there any more
    [Fact]
    public void TheyKnowTheDock()
    {
        var b = SB.Create(Open with
        {
            Ships = ImmutableArray.Create(At("Mandate", 0, 5500, 0), At("Tender", 0, 6900, 0), At("Homeward", 0, -7050, 180)), Attacker = 1,
            Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50),
        }, Real, 1, true, true);
        b.Step();
        var mark = Assert.Single(b.View(1).Marks);
        Assert.Equal((1, b.Ships[1].M.Xmm, b.Ships[1].M.Ymm), (mark.Id, mark.Motion.Xmm, mark.Motion.Ymm));
        Assert.DoesNotContain(b.View(1).Ships, s => s.Side == 0);
        b.Ships[1].M.X = 7_000_000_000; b.Ships[2].M.Y = 6_900_000_000; b.Ships[2].M.X = -1_500_000_000;
        for (int i = 0; i < 20; i++) b.Step();
        Assert.DoesNotContain(b.View(1).Marks, m => m.Id == 1);
    }

    // m7-space-battle T347: a ship in its dock does not jump, whoever tells it to; and when all raiders are destroyed the battle is over as any other
    [Fact]
    public void InItsDock()
    {
        var b = Yard();
        b.Ships[1].M.Y = 7_350_000_000;
        b.Submit(SpaceOrder.Retreat(1));
        for (int i = 0; i < 1200; i++) b.Step();
        Assert.False(b.Ships[1].Gone);
        b.Ships[1].Hull = 0; foreach (int i in new[] { 2, 3, 4 }) b.Ships[i].Hull = 0;
        Until(b, () => b.Result != null, 5);
        Assert.Equal((0, SpaceEndReason.Destroyed), (b.Result!.Winner, b.Result.Reason));
    }

    // m7-space-battle T657 (§31.8, QA-247): the ship in its dock takes no order to leave, from nobody, and the view says why; and when nothing but it and a small ship is left of the guard, whoever commands there sends the
    // small one away and gives the other one no order at all. Before, the computer sent it off, and it flew round the edge for minutes: in 22 of 96 battles of Night Shift, twice until the time was up
    [Theory, InlineData(-1), InlineData((int)AdmiralGrade.Easy), InlineData((int)AdmiralGrade.Normal), InlineData((int)AdmiralGrade.Hard)]
    public void NobodySendsItOutOfItsDock(int grade)
    {
        var b = SB.Create(Open with
        {
            Ships = ImmutableArray.Create(At("Mandate", 0, 4500, 0), At("Tender", 0, 6000, 0), At("Writ", 1500, 5000, 0), At("Homeward", -2000, -7050, 180), At("Rake", 0, -7350, 180), At("Rake", 2000, -7050, 180)),
            Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50),
        }, Real, 1, true, true);
        ISpaceCommander guard = grade < 0 ? new SimpleEnemy(0) : new ComputerAdmiral(0, (AdmiralGrade)grade, 1);
        var told = new SortedDictionary<int, SpaceOrderKind>();
        void Go(int ticks) { for (int end = b.Tick + ticks; b.Tick < end && b.Result == null;) { b.Step(); foreach (var o in guard.Think(b.View(0))) { if (o.Kind != SpaceOrderKind.Behaviour) told[o.Ship] = o.Kind; b.Submit(o); } } }
        Go(20);
        Assert.Equal("dock", b.View(0).Ship(1)!.CannotLeave); Assert.Null(b.View(0).Ship(0)!.CannotLeave);
        b.DrainEvents(); b.Submit(SpaceOrder.Retreat(1)); b.Step();
        Assert.Contains(b.DrainEvents(), e => e is OrderRefused { Order.Ship: 1, Why: "dock" });
        var dock = b.Ships[1].Motion; b.Ships[0].Hull = 0; b.Ships[2].Hull = 1;
        told.Clear(); Go(900);
        Assert.True(b.Broken == 0 || b.Helpless == 0 || b.Result != null, "the guard still has something to fight with: this start does not test it");
        Assert.False(b.Ships[1].Gone);
        Assert.True(SpaceMath.Length(b.Ships[1].Motion.Xmm - dock.Xmm, b.Ships[1].Motion.Ymm - dock.Ymm) < 300_000, $"it has left its dock, {SpaceMath.Length(b.Ships[1].Motion.Xmm - dock.Xmm, b.Ships[1].Motion.Ymm - dock.Ymm) / 1000} m");
        Assert.Contains(2, told.Keys); Assert.DoesNotContain(1, told.Keys);
    }

    // m7-space-battle T657 (§31.8, §19.7): the same when the last one can hurt nobody any more and all are sent home, and while a healthy guard waits for them; also when the head of a raid leads the guard
    [Theory]
    [InlineData(-2, true), InlineData(-1, true), InlineData((int)AdmiralGrade.Easy, true), InlineData((int)AdmiralGrade.Normal, true), InlineData((int)AdmiralGrade.Hard, true)]
    [InlineData(-2, false), InlineData(-1, false), InlineData((int)AdmiralGrade.Easy, false), InlineData((int)AdmiralGrade.Normal, false), InlineData((int)AdmiralGrade.Hard, false)]
    public void NobodyCallsItOut(int grade, bool helpless)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At(helpless ? "Writ" : "Mandate", 0, 1000, 0), At("Tender", 0, 5000, 0), At("Homeward", 0, helpless ? -2000 : -7000, 180)), Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50) }, Real, 1, true, true);
        ISpaceCommander guard = grade == -2 ? new RaidEnemy(0) : grade < 0 ? new SimpleEnemy(0) : new ComputerAdmiral(0, (AdmiralGrade)grade, 1);
        var told = new SortedDictionary<int, string>(); var dock = b.Ships[1].Motion; if (helpless) b.Ships[0].Hull = 1;
        for (int i = 0; i < 1200 && b.Result == null; i++) { b.Step(); foreach (var o in guard.Think(b.View(0))) { if (o.Kind != SpaceOrderKind.Behaviour) told.TryAdd(o.Ship, $"{o.Kind} at {b.Tick}"); b.Submit(o); } }
        output.WriteLine($"told {string.Join(" ", told)}, helpless {b.Helpless}, broken {b.Broken}, tick {b.Tick}");
        Assert.Contains(0, told.Keys); Assert.DoesNotContain(1, told.Keys);
        Assert.True(SpaceMath.Length(b.Ships[1].Motion.Xmm - dock.Xmm, b.Ships[1].Motion.Ymm - dock.Ymm) < 300_000, "it has left its dock");
    }

    // m7-space-battle T657 (§31.8): told to be aggressive it does not go for the enemy that it sees; its squadrons are free
    [Fact]
    public void ItGoesForNobodyByItself()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 3000, 0), At("Tender", 0, 5000, 0) with { Squadrons = ImmutableArray.Create("Gleaner") }, At("Snare", 0, 0, 180)), Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50) }, Real, 1, true, true);
        var dock = b.Ships[1].Motion;
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Aggressive)); b.Submit(SpaceOrder.Launch(3));
        for (int i = 0; i < 600 && b.Result == null; i++) { b.Step(); if (i == 20) Assert.NotNull(b.View(0).Ship(2)); } // it could go for that one
        Assert.Equal(SpaceBehaviour.Aggressive, b.Ships[1].Behaviour);
        Assert.Equal((dock.X, dock.Y), (b.Ships[1].Motion.X, b.Ships[1].Motion.Y));
        Assert.True(b.Fighters[0].Out, "its squadron did not start");
    }

    // m7-space-battle T657 (§31.8, §7.10): nor does it clear the way for a bigger friend: that one is sent right through its dock and to its place, and goes round it
    [Theory, InlineData(5000), InlineData(-1000)]
    public void ItClearsTheWayForNobody(int to)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 7000, 0), At("Tender", 0, 5000, 0), At("Homeward", 0, -7000, 180)), Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50) }, Real, 1, true, true);
        var dock = b.Ships[1].Motion; b.Submit(SpaceOrder.Move(0, (0, to * 1000L)));
        for (int i = 0; i < 1500 && b.Result == null; i++)
        {
            b.Step(); Assert.Equal((dock.X, dock.Y, dock.H), (b.Ships[1].Motion.X, b.Ships[1].Motion.Y, b.Ships[1].Motion.H));
            if (i % 300 == 0) output.WriteLine($"{b.Tick}: Mandate {b.Ships[0].Motion.X / 1000}, {b.Ships[0].Motion.Y / 1000}");
        }
        Assert.True(SpaceMath.Length(b.Ships[0].Motion.Xmm, b.Ships[0].Motion.Ymm - to * 1000L) < 500_000, $"the Mandate stands at {b.Ships[0].Motion.Xmm / 1000}, {b.Ships[0].Motion.Ymm / 1000}");
    }

    // m7-space-battle T657 (§31.8, §26.2): nor is it put elsewhere or turned before the clock starts; the others of Night Shift are
    [Fact]
    public void NobodyPutsItElsewhere()
    {
        var s = SpaceFight.Load(Design, "night-shift").Scene(Design, Real, 1); int docked = s.Task!.Ships[0], other = Enumerable.Range(0, s.Ships.Length).First(i => i != docked && Real[s.Ships[i].Class].Side == s.Places);
        var (x, y) = (s.Ships[docked].X, s.Ships[docked].Y);
        Assert.Equal(NoPlace.None, s.Why(docked, x, y, Real)); Assert.Equal(s, s.Put(docked, x, y, s.Ships[docked].Heading + SpaceMath.Degree * 90, Real));
        foreach (int d in new[] { -400, -50, 50, 400 })
        {
            Assert.Equal((NoPlace.InItsDock, -1), s.WhyNot(docked, x + d * 1000L, y, Real)); Assert.Null(s.NearestPlace(docked, x + d * 1000L, y, Real));
            Assert.NotNull(s.NearestPlace(other, s.Ships[other].X + d * 1000L, s.Ships[other].Y, Real));
        }
        Assert.Throws<ArgumentException>(() => s.Put(docked, x + 50_000, y, 0, Real));
    }

    // m7-space-battle T657 (§31.8, m7-pursuit §C2): the guard has held its yard and goes after those who ran; the ship in its dock does not go along
    [Fact]
    public void ItHuntsNobodyEither()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 4500, 0), At("Tender", 0, 6000, 0), At("Rake", 0, -7050, 180), At("Barge", 2000, -7050, 180)), Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(1), 100_000_000, 50) }, Real, 1, true, true);
        b.Step(); b.Ships[2].Hull = 0;
        for (int i = 0; i < 2000 && b.Result == null; i++) b.Step();
        Assert.Equal((0, SpaceEndReason.Helpless), (b.Result!.Winner, b.Result.Reason));
        Assert.True(SpaceChase.Can(b, 0));
        Assert.Equal(0, Assert.Single(SpaceChase.Hunters(b, 0)).Id); Assert.Equal(1, Assert.Single(SpaceChase.StayBehind(b, 0)).Id);
    }

    // m7-space-battle T348: who came to stop an escort keeps everybody here from the first tick on with his field, nobody has to switch it on; in a battle without such a task it is by itself
    [Fact]
    public void NobodyLeavesFromTheStart()
    {
        SB Fall(SpaceTask? task)
        {
            var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Subpoena", 0, 0, 0), At("Homeward", 0, 7350, 0), At("Writ", -3000, -6000, 0)), Task = task }, Real, 1, true, true);
            b.Submit(SpaceOrder.Retreat(1));
            for (int i = 0; i < 100; i++) b.Step();
            return b;
        }
        var held = Fall(new SpaceTask(SpaceTaskKind.Escort, 1, ImmutableArray.Create(1), 0));
        Assert.Equal((FieldSwitch.On, JumpHold.Field), (held.Ships[0].FieldSwitch, held.Ships[1].JumpHeld));
        Assert.Equal(FieldSwitch.Self, Fall(null).Ships[0].FieldSwitch);
        held.Ships[0].Hull = 0; // the field is gone with its ship, and the Homeward with it
        held.Step(); Assert.Null(held.Result);
        Until(held, () => held.Result != null, 400);
        Assert.Equal((1, true), (held.Result!.Winner, held.Ships[1].Fate is ShipFate.Left or ShipFate.OnField));
    }

    // m7-space-battle T349: the file says it, and the record keeps it: the same battle ends in the same tick when it is fought again
    [Fact]
    public void WrittenDownAndFoughtAgain()
    {
        var scene = SpaceFight.Load(Design, "night-shift").Scene(Design, Real, 4);
        Assert.Equal((SpaceTaskKind.Raid, 0, 50), (scene.Task!.Kind, scene.Task.Side, scene.Task.Home));
        Assert.Equal("Tender", scene.Ships[scene.Task.Ships.Single()].Class);
        var b = SB.Create(scene, Real, 3);
        foreach (var s in b.Ships.Where(s => s.Side == 1)) b.Submit(SpaceOrder.Retreat(s.Id));
        while (b.Result == null) b.Step();
        Assert.Equal(0, b.Result.Winner); Assert.NotEqual(SpaceEndReason.Destroyed, b.Result.Reason); // home without having done anything
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal((b.Scene.Task!.Kind, b.Scene.Task.Home, b.Scene.Task.Ready), (record.Task!.Kind, record.Task.Home, record.Task.Ready));
        var again = record.Again(Design, Real);
        Assert.Equal((b.StateHash(), b.Result.Tick, b.Result.Winner), (again.StateHash(), again.Result!.Tick, again.Result.Winner));

        var fall = SpaceFight.Load(Design, "no-way-out").Scene(Design, Real, 4).Task!;
        Assert.Equal((SpaceTaskKind.Escort, 1, 1200), (fall.Kind, fall.Side, fall.Ready));
        foreach (string wrong in new[] { "raid: Tender", "raid: Edict home 50", "raid: Tender home all" }) Assert.Throws<Praedra.Core.Data.DataLoadException>(() => (SpaceFight.Load(Design, "night-shift") with { Task = wrong }).Scene(Design, Real));
    }
}
