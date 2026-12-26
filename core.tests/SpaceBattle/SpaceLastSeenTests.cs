using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The hunt: an attack on an enemy that is out of sight, at the mark of where it was seen last. rule: m7-space-battle §35</summary>
public class SpaceLastSeenTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Calm = With(p => p with { DamagePercent = 0, RevealTicks = 0 }); // nobody is hurt, and a shot shows nobody
    private static readonly SpaceStart[] Hunters = { At("Mandate", -600, -6500, 0), At("Writ", 600, -6500, 0) };

    /// <summary>A Mandate and a Writ in the south, a Rake far in the north that everybody saw at the start and that stays where it is.</summary>
    private static SB Begin(long xM = 0, long yM = 5500) => Fight(Calm, 1, Open, Hunters[0], Hunters[1], At("Rake", xM, yM, 90));

    // m7-space-battle T483: an enemy out of sight can not be attacked, but hunted; one of which there is no mark can not be hunted either
    [Fact]
    public void WhatIsOutOfSightCanBeHunted()
    {
        var b = Begin();
        b.Step();
        Assert.Equal(0, b.Ships[2].SeenBy & 1);
        Assert.Equal("unseen", b.WhyNot(SpaceOrder.Attack(0, 2)));
        var orders = b.Hunt(new[] { 0, 1 }, 2);
        Assert.All(orders, o => Assert.Null(b.WhyNot(o)));
        Assert.All(orders, o => Assert.Equal((SpaceOrderKind.Attack, 2, true, (int)(b.Ships[1].Class.TopSpeed / 1000)), (o.Kind, o.Target, o.Hunts, o.Pace))); // the Writ is the slower one
        Assert.Equal(0, Assert.Single(b.Hunt(new[] { 0 }, 2)).Pace); // alone it goes as fast as it can
        b.SetEngineHits(1, 1);
        b.Step();
        var told = SB.Hunt(b.View(0), new[] { 0, 1 }, 2, _ => AttackManner.Close);
        Assert.Equal(b.Hunt(new[] { 0, 1 }, 2).Select(o => (o.Ship, o.Kind, o.Target, o.Manner, o.Hunts, o.Pace)), told.Select(o => (o.Ship, o.Kind, o.Target, o.Manner, o.Hunts, o.Pace))); // the screen makes the same orders from what it sees, with a broken engine too
        // the attacker of a place has not seen the ships that wait there
        var d = SB.Create(Open with { Ships = Hunters.Take(1).Append(At("Rake", 0, 5500, 90)).ToImmutableArray(), Attacker = 0 }, Calm, 1, false, true);
        d.Step();
        Assert.Equal("unseen", d.WhyNot(d.Hunt(new[] { 0 }, 1)[0]));
    }

    // m7-space-battle T500: where a ship finds a way for a move it finds one for a hunt, at once, also when it lies still with its bow elsewhere: there is nobody to be fast against yet, and it may turn on the spot
    [Theory]
    [InlineData("the-convoy", 50)]
    [InlineData("the-convoy", 350)]
    [InlineData("the-long-fall", 50)]
    public void AHuntFindsItsWayLikeAMove(string place, int ticks)
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
        var scene = SpaceFight.All(Design).Single(f => f.Id == place).Scene(Design, data).Start(0, data);
        var b = SB.Create(scene, data, 1, false, true);
        var (me, foe) = (new SimpleEnemy(0), SpaceFight.Enemy(scene, 1, AdmiralGrade.Normal, 1));
        while (b.Tick < ticks)
        {
            if (b.Tick > 0) foreach (var o in me.Think(b.View(0))) b.Submit(o);
            b.Step();
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        var mark = b.View(0).Marks.First(m => !m.Class.Small);
        foreach (var s in b.View(0).Ships.Where(s => s.Side == 0 && s.Class.LongReachMm > 0))
        {
            Assert.True(HasWay(b, SpaceOrder.Move(s.Id, (mark.Motion.Xmm, mark.Motion.Ymm))), $"{s.Class.Name} {s.Id}: no way for the move, so this start says nothing");
            Assert.True(HasWay(b, b.Hunt(new[] { s.Id }, mark.Id)[0]), $"{s.Class.Name} {s.Id} finds no way to the mark of the {mark.Class.Name}");
        }

        static bool HasWay(SB b, SpaceOrder o)
        {
            IReadOnlyList<SpacePreview?>? shown = null;
            for (int k = 0; k < 60 && shown?[0]?.Plan == null; k++) shown = b.Preview(new[] { o }, shown);
            return shown![0]?.Plan != null;
        }
    }

    // m7-space-battle T484: all of them fly at the pace of the slowest; when one of them sees the enemy all go at it, each as fast as it can
    [Fact]
    public void TheyHuntTogether()
    {
        var b = Begin();
        foreach (var o in b.Hunt(new[] { 0, 1 }, 2)) b.Submit(o);
        long slowest = b.Ships[1].Class.TopSpeed, fastest = 0;
        while ((b.Ships[2].SeenBy & 1) == 0 && b.Tick < 3000)
        {
            b.Step();
            Assert.All(b.Ships.Take(2), s => Assert.True(s.Motion.Speed <= slowest + 100_000, $"tick {b.Tick}: {s.Class.Name} does {s.Motion.Speed / 100_000} m/s"));
            fastest = Math.Max(fastest, b.Ships[0].Motion.Speed);
        }
        Assert.True((b.Ships[2].SeenBy & 1) != 0, "never found");
        Assert.True(fastest > slowest * 9 / 10, $"it only crept, {fastest / 100_000} m/s");
        Assert.True(Away(b.Ships[0].Motion, b.Ships[1].Motion) < 2 * Km, $"{Away(b.Ships[0].Motion, b.Ships[1].Motion) / M} m from one another when they find it");
        b.Step();
        Assert.All(b.Ships.Take(2), s => Assert.Equal((SpaceOrderKind.Attack, 2, false, 0), (s.CurrentOrder!.Kind, s.CurrentOrder.Target, s.CurrentOrder.Hunts, s.CurrentOrder.Pace)));
        for (int k = 0; k < 300; k++) { b.Step(); fastest = Math.Max(fastest, b.Ships[0].Motion.Speed); }
        Assert.True(fastest > slowest * 11 / 10, $"the Mandate still does no more than {fastest / 100_000} m/s");
    }

    // m7-space-battle T485: the place is seen empty and the enemy is not in sight: the hunt is over for all of them, and the big one comes to rest
    [Fact]
    public void WhereNobodyIsTheHuntIsOver()
    {
        var b = Begin(0, 1000);
        b.Step();
        Put(b.Ships[2], 6500, 6500); // far off, out of everybody's sight
        for (int k = 0; k < 3; k++) b.Step();
        Assert.Contains(b.View(0).Marks, m => m.Id == 2);
        foreach (var o in b.Hunt(new[] { 0, 1 }, 2)) b.Submit(o);
        b.DrainEvents();
        var over = new List<OrderEnded>();
        while (over.Count < 2 && b.Tick < 3000)
        {
            bool marked = b.View(0).Marks.Any(m => m.Id == 2);
            b.Step();
            over.AddRange(b.DrainEvents().OfType<OrderEnded>());
            Assert.True(over.Count == 0 || !marked, "over while the mark still stood");
        }
        Assert.Equal(new[] { (0, "lost", b.Tick), (1, "lost", b.Tick) }, over.Select(e => (e.Order.Ship, e.Why, e.Tick)));
        for (int k = 0; k < 600; k++) b.Step();
        Assert.Equal((null, 0L), (b.Ships[0].CurrentOrder, b.Ships[0].Motion.Speed));
        Assert.Equal((SpaceOrderKind.Escort, 0), (b.Ships[1].CurrentOrder!.Kind, b.Ships[1].CurrentOrder!.Target)); // a small ship goes back to its big friend, as after every attack (§9)
    }

    /// <summary>Two hunt a Rake whose place is empty: it lies where it is told, and at tick 320 burns away to the east, so that its engines are heard. Until the hunt is over, the enemy found, or the time up.</summary>
    private static (SB Battle, int Empty, List<OrderEnded> Over) GoneFromThere(long x, long y, Action<SB>? each = null)
    {
        var b = Begin(0, 1000);
        b.Step();
        Put(b.Ships[2], x, y);
        for (int k = 0; k < 3; k++) b.Step();
        foreach (var o in b.Hunt(new[] { 0, 1 }, 2)) b.Submit(o);
        b.DrainEvents();
        int empty = 0;
        var over = new List<OrderEnded>();
        while (b.Tick < 3000 && over.Count < 2 && (b.Ships[2].SeenBy & 1) == 0)
        {
            if (b.Tick == 320) b.Submit(SpaceOrder.Move(2, (6000 * M, y * M)));
            b.Step();
            over.AddRange(b.DrainEvents().OfType<OrderEnded>().Where(e => e.Order.Ship < 2));
            if (empty == 0 && !b.View(0).Marks.Any(m => m.Id == 2)) empty = b.Tick;
            if (empty > 0 && b.Tick > empty) each?.Invoke(b);
        }
        return (b, empty, over);
    }

    /// <summary>So far from the place where the Rake was seen last a "?" is drawn.</summary>
    private static long FromTheMark(Contact c) => SpaceMath.Length(c.X, c.Y - 1000 * M);

    // m7-space-battle T498: nobody is at the mark, but a "?" is near it: all hunters go on to that one by themselves, together, and it is the hunted one: all go at it, each as fast as it can
    [Theory]
    [InlineData(0, 2500)] [InlineData(0, 3000)]
    public void TheHuntGoesOnToWhatIsNearTheMark(long x, long y)
    {
        var (b, empty, over) = GoneFromThere(x, y, b =>
        {
            if ((b.Ships[2].SeenBy & 1) != 0) return;
            var orders = b.View(0).Ships.Where(s => s.Side == 0).Select(s => s.Order!).ToArray();
            Assert.All(orders, o => Assert.Equal((true, 2, (int)(b.Ships[1].Class.TopSpeed / 1000)), (o.HuntsOn, o.Target, o.Pace)));
            Assert.Single(orders.Select(o => o.Contact).Distinct());
        });
        Assert.Empty(over);
        Assert.True((b.Ships[2].SeenBy & 1) != 0 && b.Tick > empty + 300, $"place empty at {empty}, over at {b.Tick}");
        for (int k = 0; k < 10; k++) b.Step();
        Assert.All(b.Ships.Take(2), s => Assert.Equal((SpaceOrderKind.Attack, 2, 0), (s.CurrentOrder!.Kind, s.CurrentOrder.Target, s.CurrentOrder.Pace)));
        Assert.DoesNotContain(b.Record.Lines(), l => l.Contains(" +contact")); // nobody gave this order, so nobody finds it in the record
    }

    // m7-space-battle T499: the hunt never follows a "?" further than 3 km from the mark: one that flies out of that circle ends it, and one that is outside from the start is left alone
    [Theory]
    [InlineData(1500, 2500, true)] [InlineData(0, 3500, true)] [InlineData(1500, 3900, false)]
    public void NobodyIsLedAcrossTheField(long x, long y, bool goes)
    {
        bool went = false, heard = false;
        long furthest = 0;
        var (b, empty, over) = GoneFromThere(x, y, b =>
        {
            var at = b.View(0).Contacts.ToArray();
            heard |= at.Length > 0;
            if (b.View(0).Ship(0)!.Order is not { HuntsOn: true }) return;
            went = true;
            furthest = Math.Max(furthest, at.Where(c => c.Number == b.View(0).Ship(0)!.Order!.Contact).Select(FromTheMark).DefaultIfEmpty().Max());
        });
        Assert.Equal(new[] { (0, "lost", b.Tick), (1, "lost", b.Tick) }, over.Select(e => (e.Order.Ship, e.Why, e.Tick)));
        Assert.Equal(goes, went);
        if (goes) Assert.InRange(furthest, 2500 * M, 3150 * M); /* they look once a second */ else Assert.Equal(empty + 1, b.Tick);
        Assert.True((b.Ships[2].SeenBy & 1) == 0);
    }

    // m7-space-battle T486: a ship that has no way for a while does not give up before it was there: eight hunt from the crowd in which they came out of the Deep
    [Theory]
    [InlineData("what-the-hand-left")] [InlineData("thunderheads")]
    public void NobodyGivesUpOnTheWay(string fight)
    {
        var b = SB.Create(SpaceFight.Load(Design, fight).Scene(Design, Calm), Calm, 1, false, true);
        b.Step();
        int side = b.Ships[0].Side;
        var prey = b.View(side).Marks.MaxBy(m => m.Class.LengthMm)!;
        var hunters = b.Ships.Where(s => s.Side == side && s.Class.Batteries.Length > 0).Select(s => s.Id).ToArray();
        foreach (var o in b.Hunt(hunters, prey.Id)) b.Submit(o);
        b.Step(); b.DrainEvents();
        while ((b.Ships[prey.Id].SeenBy >> side & 1) == 0 && b.Tick < 3000)
        {
            b.Step();
            Assert.DoesNotContain(b.DrainEvents(), e => e is OrderEnded);
            Assert.All(hunters, i => Assert.Equal((SpaceOrderKind.Attack, prey.Id), (b.Ships[i].CurrentOrder!.Kind, b.Ships[i].CurrentOrder!.Target)));
        }
        Assert.True((b.Ships[prey.Id].SeenBy >> side & 1) != 0, "never found");
    }

    // m7-space-battle T487: the way shown leads to the mark, not to where the enemy is, and it is the way flown
    [Fact]
    public void TheWayShownKnowsNoMoreThanTheMark()
    {
        var (b, c) = (Begin(), Begin());
        b.Step(); c.Step();
        Put(c.Ships[2], 6500, 3000);
        b.Step(); c.Step();
        var (p, q) = (Show(b), Show(c));
        Assert.Equal(p.Select(Known), q.Select(Known));
        Assert.All(p, x => Assert.True(Away(x!.Plan!.Frames[^1].M, 0, 5500 * M) < Km, "it leads elsewhere"));
        for (int i = 0; i < 2; i++) b.Submit(p[i]!.Told with { Shown = p[i] });
        b.Step();
        Assert.All(b.Ships.Take(2), s => Assert.Equal(p[s.Id]!.Plan!.Mark, s.CurrentPlan!.Mark));

        static IReadOnlyList<SpacePreview?> Show(SB b)
        {
            var orders = b.Hunt(new[] { 0, 1 }, 2);
            IReadOnlyList<SpacePreview?>? shown = null;
            for (int k = 0; k < 400 && (shown == null || shown.Any(x => x!.Searching)); k++) shown = b.Preview(orders, shown);
            return shown!;
        }
        static (ulong?, (int, int), bool, bool, int) Known(SpacePreview? x) => ((ulong?)x!.Plan?.Mark, x.Turn, x.TooSlow, x.Waits, x.InRangeAt);
    }

    // m7-space-battle T489: a squadron hunts too, at its own speed: it flies to the mark, looks round there for half a minute, and says that nobody is there
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ASquadronFliesAheadAndLooks(bool there)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(Hunters[0], At("Rake", 0, 5500, 90)), Squadrons = ImmutableArray.Create(new SquadronStart("Sickle", 0, 0, -5500 * M, 0)) }, Calm, 1, false, true);
        b.Step();
        if (!there) { Put(b.Ships[1], 6500, -1000); b.Step(); }
        Assert.Equal("unseen", b.WhyNot(SpaceOrder.Attack(2, 1)));
        var order = Assert.Single(b.Hunt(new[] { 2 }, 1));
        Assert.Null(b.WhyNot(order));
        b.Submit(order); b.DrainEvents();
        int came = -1;
        OrderEnded? over = null;
        while (over == null && b.Tick < 3000 && (b.Ships[1].SeenBy & 1) == 0)
        {
            b.Step();
            over = b.DrainEvents().OfType<OrderEnded>().FirstOrDefault();
            if (came < 0 && !b.View(0).Marks.Any(m => m.Id == 1)) came = b.Tick;
        }
        if (there) { Assert.Null(over); b.Step(); Assert.Equal((1, false), (b.View(0).Fighters.Single(f => f.Id == 2).Order!.Target, b.View(0).Fighters.Single(f => f.Id == 2).Order!.Hunts)); return; }
        Assert.Equal("lost", over?.Why);
        Assert.InRange(over!.Tick - came, Calm.Params.LostTargetTicks, Calm.Params.LostTargetTicks + 5);
    }

    // m7-space-battle T488: a battle with a hunt in it is written down and fought again
    [Fact]
    public void AHuntIsInTheRecord()
    {
        var real = SpaceData.Default;
        var b = SB.Create(Scene("five-wasps"), real, 3, false, true);
        b.Step();
        int prey = b.View(0).Marks.MaxBy(m => m.Class.LengthMm)!.Id;
        foreach (var o in b.Hunt(new[] { 0, 1 }, prey)) b.Submit(o);
        for (int k = 0; k < 900; k++) b.Step();
        Assert.Contains(b.Record.Lines(), l => l.StartsWith("order ") && l.Contains(" +hunts +pace"));
        var record = SpaceRecord.Of(b.Record.Lines());
        var again = record.Again(Design, real);
        Assert.Null(record.PartsAt);
        Assert.Equal(b.StateHash(), again.StateHash());
        Assert.Equal(b.Record.Lines(), again.Record.Lines());
    }
}
