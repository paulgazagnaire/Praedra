using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>No hunt for the last ship: a fleet of which next to nothing is left hides no more, and the computer's goes at once. rule: m7-space-battle §19.10, §30.6 (board order 154)</summary>
public class SpaceBrokenTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly SpaceData Fog = With(p => p), Never = With(p => p with { BrokenPercent = 0 });

    /// <summary>This ship in the south, a Barricade and these others in the north, a rock of 1.5 km between them.</summary>
    private static SB Rest(SpaceData data, string south, params string[] others)
    {
        var rock = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "large", ImmutableArray.Create(new Circle(0, 0, 1500 * M)))) };
        var ships = others.Select((c, i) => At(c, i * 2000, 3600, 0)).Prepend(At("Barricade", -3500, 5000, 180)).Prepend(At(south, 0, -5500, 0));
        return Fight(data, 1, rock, ships.ToArray());
    }

    private static void Kill(SB b, int ship) { b.Ships[ship].HullLost = b.Ships[ship].Hull; b.Step(); Assert.True(b.Ships[ship].Gone); b.Step(); }

    // m7-space-battle T537: a side is broken when less than a fifth is left of what it brought and of what stands against it. Its ships are seen from everywhere, past every rock, and when one
    // leaves the other side knows to the second when it is gone; one that leaves with a whole fleet behind it is not seen. 0 = never
    [Theory, InlineData(true, true, true), InlineData(true, false, false), InlineData(false, true, false)]
    public void ABeatenFleetHidesNoMore(bool rule, bool beaten, bool seen)
    {
        var b = Rest(rule ? Fog : Never, "Mandate", "Hauler");
        for (int k = 0; k < 20; k++) b.Step();
        Assert.Null(b.Broken);
        if (beaten) Kill(b, 1);
        Assert.Equal(rule && beaten ? 1 : null, b.View(0).Broken);
        Assert.Equal(seen, b.View(0).Ship(2) != null);
        b.Submit(SpaceOrder.Retreat(2));
        for (int k = 0; k < 50; k++) b.Step();
        Assert.Equal(seen, b.View(0).Ship(2) is { Leaving: true });
        if (!seen) return;
        int at = b.View(0).Ship(2)!.LeavesAt;
        Assert.InRange(at, b.Tick + 1, b.Tick + 3000);
        while (b.Result == null && b.Tick < at + 100) b.Step();
        Assert.Equal((0, SpaceEndReason.Left), (b.Result!.Winner, b.Result.Reason));
        Assert.InRange(b.Tick, at - 30, at + 30);
    }

    // m7-space-battle T538: the computer's rest does one of two things within a second, whatever its plan was: who has guns that hurt goes for the nearest enemy it can hurt, who has none leaves
    [Theory, InlineData(AdmiralGrade.Easy), InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void TheRestAttacksOrLeaves(AdmiralGrade grade)
    {
        var b = Rest(Clear, "Edict", "Mule", "Dodger", "Grudge"); b.Ships[4].Hull /= 5;
        var head = new ComputerAdmiral(1, grade, 7);
        void Steps(int n) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in head.Think(b.View(1))) b.Submit(o); } }
        Steps(20);
        Kill(b, 1);
        Steps(10);
        Assert.Equal(1, b.Broken);
        Assert.Equal(new[] { SpaceOrderKind.Retreat, SpaceOrderKind.Retreat, SpaceOrderKind.Attack }, new[] { 2, 3, 4 }.Select(i => b.Ships[i].CurrentOrder!.Kind)); // CIWS is nothing to an Edict with its shield
        Steps(300);
        Assert.Equal(new[] { SpaceOrderKind.Retreat, SpaceOrderKind.Retreat, SpaceOrderKind.Attack }, new[] { 2, 3, 4 }.Select(i => b.Ships[i].CurrentOrder!.Kind)); // and nobody thinks again
    }

    // m7-space-battle T743: the last ship of each side alone, with shells that do next to nothing: the computer's one with half its hull goes home, four minutes after the duel began and not before; the one that has as much
    // left as the enemy fights on
    [Theory, InlineData(true), InlineData(false)]
    public void TheLoserOfTheLastDuelGoesHome(bool worn)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, At("Warrant", 0, -2500, 0), At("Grudge", 0, 2500, 180));
        b.Ships[0].Hull /= worn ? 3 : 1; b.Ships[1].Hull /= worn ? 1 : 3;
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(1); int home = -1;
        while (b.Result == null && b.Tick < 4000 && home < 0)
        {
            b.Step();
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat) home = b.Tick; b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        if (worn) Assert.InRange(home, 2400, 3000); else Assert.Equal(-1, home);
    }

    // m7-space-battle T751: the same, but two enemies are left, and it still hurts one of them now and then: the last one of its side goes home too, four minutes after it was alone and not before, when it has less left than both together, with half of its hull and with
    // a quarter, when its side is broken (30.6); with more than they have it fights on
    [Theory, InlineData(2, null), InlineData(4, 1), InlineData(1, null)]
    public void TheLastOneAgainstTwoGoesHome(int hurt, int? broken)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, At("Hauler", 0, 2500, 180), At("Warrant", -1000, -2500, 0), At("Writ", 1000, -2500, 0), At("Wasp", 0, 4500, 180));
        if (hurt > 1) b.Ships[0].Hull /= hurt; else { b.Ships[1].Hull /= 3; b.Ships[2].Hull /= 3; }
        ISpaceCommander head = new ComputerAdmiral(1, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(0); int alone = -1, home = -1;
        while (b.Result == null && b.Tick < 4500 && home < 0)
        {
            b.Step();
            if (b.Tick == 600) { Kill(b, 3); alone = b.Tick; Assert.Equal(broken, b.Broken); }
            if (b.Tick % 300 == 0) b.Ships[1].Hull -= 1000; // it still strikes now and then, or it would leave because it hurts nobody
            foreach (var o in head.Think(b.View(1))) { if (o.Kind == SpaceOrderKind.Retreat) home = b.Tick; b.Submit(o); }
            foreach (var o in foe.Think(b.View(0))) b.Submit(o);
        }
        if (hurt > 1) Assert.InRange(home - alone, 2400, 2700); else Assert.Equal(-1, home);
    }

    // m7-space-battle T783: two of its ships are left against two, with shells that do next to nothing, and it still hurts one of them now and then: both go home, four minutes after it came to that and not before, when they are not clearly
    // the stronger ones, also when they have a little more left; with twice as much they fight on, and so do two that were never more, two that win (the others lose a sixth in those four minutes) and two that a field holds
    [Theory, InlineData(80, true, true), InlineData(45, true, true), InlineData(25, true, false), InlineData(45, false, false), InlineData(55, true, false, 6), InlineData(45, true, false, 0, true)] // it has 68, 120, 216, 120, 98 and 120 of 100 of what the others have
    public void TwoAgainstTwoThatNobodyWinsBreakOff(int theirs, bool more, bool goes, int share = 0, bool field = false)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, new[] { At("Warrant", -1000, -2500, 0), At("Writ", 1000, -2500, 0), At("Grudge", -1000, 2500, 180), At(field ? "Snare" : "Hauler", 1000, 2500, 180) }.Concat(more ? new[] { At("Writ", 0, -4500, 0) } : Array.Empty<SpaceStart>()).ToArray());
        for (int i = 2; i < 4; i++) b.Ships[i].Hull = b.Ships[i].Hull * theirs / 100;
        if (field) b.Submit(SpaceOrder.Field(3, FieldSwitch.On));
        long hit = share == 0 ? 1000 : (b.Ships[2].Hull + b.Ships[3].Hull) / share / 8;
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(1); int few = more ? -1 : 0; var home = new SortedDictionary<int, int>();
        while (b.Result == null && b.Tick < 4500 && home.Count < 2)
        {
            b.Step();
            if (b.Tick == 600 && more) { Kill(b, 4); few = b.Tick; }
            if (b.Tick % 300 == 0) b.Ships[2].Hull -= hit; // it still strikes now and then, or it would leave because it hurts nobody
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat) home.TryAdd(o.Ship, b.Tick); b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        if (goes) { Assert.Equal(2, home.Count); Assert.All(home.Values, t => Assert.InRange(t - few, 2400, 2700)); } else Assert.Empty(home);
    }

    // m7-space-battle T746: three Warrants against a Grudge with half of its hull, shells that do next to nothing: far stronger, and still nobody is gone before the time is over. They go home ten minutes after the fight began and not before,
    // also when they take a hundredth of it a minute; when it loses a tenth a minute, or a field holds them, they fight on
    [Theory, InlineData(0, true), InlineData(1, true), InlineData(10, false), InlineData(0, false, true)]
    public void AFightWithoutAnEndIsBrokenOff(int share, bool goes, bool field = false)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, At("Warrant", -1000, -2500, 0), At("Warrant", 0, -2500, 0), At("Warrant", 1000, -2500, 0), At(field ? "Snare" : "Grudge", 0, 2500, 180));
        if (!field) b.Ships[3].Hull /= 2; else b.Submit(SpaceOrder.Field(3, FieldSwitch.On));
        long hit = b.Ships[3].Hull * share / 100;
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(1); int fought = -1; var home = new SortedDictionary<int, int>();
        while (b.Result == null && b.Tick < 8000 && home.Count < 3)
        {
            b.Step();
            if (b.Tick % 600 == 0) b.Ships[3].Hull -= Math.Min(hit, b.Ships[3].Hull - 1);
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat) home.TryAdd(o.Ship, b.Tick); b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
            if (b.DrainEvents().Any(e => e is TurnFired) && fought < 0) fought = b.Tick;
        }
        if (goes) { Assert.Equal(3, home.Count); Assert.All(home.Values, t => Assert.InRange(t - fought, 5900, 6300)); } else Assert.Empty(home);
    }

    // m7-space-battle T789: the same three Warrants, and the Grudge loses so many thousandths a minute. At twice that pace it would be gone in time, so they stay at ten and at fourteen minutes; at the pace as it is it would not:
    // four minutes before the time is over they set out, and are home. When it would be gone in time they stay and get it
    [Theory, InlineData(45, true), InlineData(60, false)]
    public void TheLastLookIsEarlyEnoughToGetHome(int thousandths, bool goes)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, At("Warrant", -1000, -2500, 0), At("Warrant", 0, -2500, 0), At("Warrant", 1000, -2500, 0), At("Grudge", 0, 2500, 180));
        b.Ships[3].Hull /= 2; long hit = b.Ships[3].Hull * thousandths / 1000; int cap = b.View(0).Data.Params.TickCap;
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(1); var home = new SortedDictionary<int, int>();
        while (b.Result == null)
        {
            b.Step();
            if (b.Tick % 600 == 0 && !b.Ships[3].Gone) { if (b.Ships[3].Hull > hit) b.Ships[3].Hull -= hit; else Kill(b, 3); }
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat) home.TryAdd(o.Ship, b.Tick); b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        output.WriteLine($"{b.Tick / 10} s, {b.Result}; home: {string.Join(" ", home.Values.Select(t => $"{t / 10} s"))}");
        Assert.NotEqual(SpaceEndReason.Cap, b.Result.Reason);
        if (goes) { Assert.Equal(3, home.Count); Assert.All(home.Values, t => Assert.InRange(t, cap - 2400, cap - 2300)); } else { Assert.Empty(home); Assert.True(b.Ships[3].Gone); }
    }

    // m7-space-battle T794: the scene of T789. The fight begins only after ten minutes, or after nearly sixteen: there is a last look all the same, and the pace is taken over a minute at least. And with a Decree that three hits on its engines have left with
    // half its speed: it needs more than four minutes, so it sets out first, and by itself; the two Warrants stay until their own last look, four minutes before the time is over. (The critic of T789: no last look at all, and the Decree on its way when the
    // time was over. The critic of the cure: with 57 thousandths a minute they win at 17 minutes, but all three went home at 13 because of the one; and with a fight that began at 15 minutes nobody looked any more, because the Decree was too late already.)
    [Theory, InlineData("Warrant", 0, 6100, 45, 9600), InlineData("Warrant", 0, 9400, 45, 10000), InlineData("Decree", 3, 0, 45, 9600), InlineData("Decree", 3, 0, 57, 0), InlineData("Decree", 3, 9000, 45, 9600)]
    public void ALastLookForLateFightsAndSlowShips(string big, int hits, int from, int thousandths, int leave)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, At(big, -1000, -2500, 0), At("Warrant", 0, -2500, 0), At("Warrant", 1000, -2500, 0), At("Grudge", 0, 2500, 180));
        b.Ships[0].Systems[(int)SpaceSystem.Engines] = hits; b.Ships[3].Hull /= 2; long hit = b.Ships[3].Hull * thousandths / 1000;
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(1); var set = new SortedDictionary<int, int>(); int again = 0;
        while (b.Result == null)
        {
            b.Step();
            if (b.Tick < from) continue;
            if (b.Tick % 600 == 0 && !b.Ships[3].Gone) { if (b.Ships[3].Hull > hit) b.Ships[3].Hull -= hit; else Kill(b, 3); }
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat && !set.TryAdd(o.Ship, b.Tick)) again++; b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        output.WriteLine($"{b.Tick / 10} s, {b.Result}; set out: {string.Join(", ", set.Select(s => $"{b.Ships[s.Key].Class.Name} {s.Value / 10} s"))}");
        Assert.Equal(0, again); // nobody who is on its way is told so once more: it would stop and turn
        if (leave == 0) { Assert.False(set.ContainsKey(1) || set.ContainsKey(2)); Assert.True(b.Ships[3].Gone); return; }
        Assert.All(new[] { 1, 2 }, k => { Assert.InRange(set[k], leave, leave + 100); Assert.True(b.Ships[k].Gone); });
        if (from == 9000) return; // the Decree needs five minutes and has three
        Assert.NotEqual(SpaceEndReason.Cap, b.Result.Reason); if (hits > 0) Assert.InRange(set[0], 7200, 9599);
    }

    // m7-campaign-battles CB60: whoever guards a harvester does not go home because nothing is decided, nor as the weaker one who hits nobody: with its last ship gone the harvester falls. The scenes of T746 and of a lone Warrant
    // against two, shells that do next to nothing
    [Theory, InlineData(true, false), InlineData(true, true), InlineData(true, true, 10), InlineData(false, false), InlineData(false, true), InlineData(false, true, 10)]
    public void TheGuardOfAHarvesterStays(bool stays, bool weak, int hull = 100)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, weak ? new[] { At("Warrant", 0, -2500, 0), At("Grudge", 0, 2500, 180), At("Grudge", 1000, 2500, 180) }
            : new[] { At("Warrant", -1000, -2500, 0), At("Warrant", 0, -2500, 0), At("Warrant", 1000, -2500, 0), At("Grudge", 0, 2500, 180) });
        b.Ships[0].Hull = b.Ships[0].Hull * hull / 100; // with a tenth of it the whole side counts as broken
        ISpaceCommander head = new ComputerAdmiral(0, AdmiralGrade.Normal, 7) { Stays = stays }, foe = new SimpleEnemy(1); var home = new SortedSet<int>();
        while (b.Result == null && b.Tick < 8000)
        {
            b.Step();
            foreach (var o in head.Think(b.View(0))) { if (o.Kind == SpaceOrderKind.Retreat) home.Add(o.Ship); b.Submit(o); }
            foreach (var o in foe.Think(b.View(1))) b.Submit(o);
        }
        output.WriteLine($"{b.Tick / 10} s, {b.Result}; {home.Count} go home");
        if (stays) { Assert.Empty(home); Assert.Null(b.Result); } else Assert.NotEmpty(home);
    }

    // m7-space-battle T788: one big ship is left of two, two Wasps beside it that can do nothing to a big one, against a Warrant and a Writ, with shells that do next to nothing, and it still hurts one of them now and then: all three go home, four
    // minutes after the other big one was lost and not before, when they are not clearly the stronger ones; when they are they fight on, and so does a fleet that never had more than one big ship
    [Theory, InlineData(20, 100, true, true), InlineData(100, 100, true, true), InlineData(100, 30, true, false), InlineData(40, 100, false, false)]
    public void TheLastBigOneGoesHomeWithItsSmallOnes(int own, int theirs, bool more, bool goes)
    {
        var b = Fight(With(p => p with { Fog = false, ShellDamagePercent = 1 }), 1, Open, new[] { At("Warrant", -1000, -2500, 0), At("Writ", 1000, -2500, 0), At("Hauler", 0, 2500, 180), At("Wasp", -1200, 4500, 180), At("Wasp", 1200, 4500, 180) }.Concat(more ? new[] { At("Grudge", 0, 6000, 180) } : Array.Empty<SpaceStart>()).ToArray());
        b.Ships[2].Hull = b.Ships[2].Hull * own / 100; for (int i = 0; i < 2; i++) b.Ships[i].Hull = b.Ships[i].Hull * theirs / 100;
        long Left(int side) => b.Ships.Where(s => s.Side == side && s.Id < 5).Sum(s => s.Class.Cost * 1000L * s.Hull / s.Class.HullMilli); output.WriteLine($"it has {Left(1) * 100 / Left(0)} of 100 of what they have");
        ISpaceCommander head = new ComputerAdmiral(1, AdmiralGrade.Normal, 7), foe = new SimpleEnemy(0); int last = more ? -1 : 0; var home = new SortedDictionary<int, int>();
        while (b.Result == null && b.Tick < 4500 && home.Count < 3)
        {
            b.Step();
            if (b.Tick == 600 && more) { Kill(b, 5); last = b.Tick; }
            if (b.Tick % 300 == 0) b.Ships[0].Hull -= 1000; // it still strikes now and then, or it would leave because it hurts nobody
            foreach (var o in head.Think(b.View(1))) { if (o.Kind == SpaceOrderKind.Retreat) home.TryAdd(o.Ship, b.Tick); b.Submit(o); }
            foreach (var o in foe.Think(b.View(0))) b.Submit(o);
        }
        output.WriteLine($"{b.Tick / 10} s, {b.Result}; home: {string.Join(" ", home.Select(h => $"{b.Ships[h.Key].Class.Name} {(h.Value - last) / 10} s"))}");
        if (goes) { Assert.Equal(3, home.Count); Assert.All(home.Values, t => Assert.InRange(t - last, 2400, 2700)); } else Assert.Empty(home);
    }
}
