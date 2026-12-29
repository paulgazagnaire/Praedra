using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>An attacker does not blind itself in the gas (sheet m7-space-battle §10.9).</summary>
public class SpaceGasTests
{
    private const long M = 1000;
    private static readonly SpaceData Quiet = With(p => p with { Guns = false });
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static SpaceScene Cloud(long xM, long yM, long rM) => Open with { Gas = ImmutableArray.Create(new SpaceShape(0, "", ImmutableArray.Create(new Circle(xM * M, yM * M, rM * M)))) };

    // m7-space-battle T99: a cloud lies between a ship and its target, and a friend off to the side sees the target: the attack goes round the cloud, a Move to the same place goes through it
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    public void AnAttackGoesRoundTheGas(string ship, string target)
    {
        bool hand = ship == "Mandate";
        foreach (bool attacks in new[] { true, false })
        {
            var b = Fight(Quiet, 1, Cloud(0, -1500, 900), At(ship, 0, -5500, 0), At(hand ? "Writ" : "Wasp", 3200, 2500, 0), At(target, 0, 2500, 180));
            int me = b.Ships.Single(s => s.Motion.Ymm == -5500 * M).Id, it = b.Ships.Single(s => s.Class.Name == target).Id;
            b.Step();
            Assert.True((b.Ships[it].SeenBy >> b.Ships[me].Side & 1) != 0, "the friend sees it");
            b.Submit(attacks ? SpaceOrder.Attack(me, it) : SpaceOrder.Move(me, (0, 1000 * M)));
            int inGas = 0;
            for (int t = 0; t < 700; t++) { b.Step(); if (b.Ships[me].InGas) inGas++; }
            if (attacks) Assert.Equal(0, inGas); else Assert.True(inGas > 60, $"{inGas} ticks in the gas");
            Assert.True(Away(b.Ships[me].Motion, b.Ships[it].Motion) < 4500 * M, $"it has come nearer: {Away(b.Ships[me].Motion, b.Ships[it].Motion) / M} m");
        }
    }

    // m7-space-battle T100: the target flies into a cloud: the attacker may follow it in, but as soon as it has lost it there it comes out, waits outside and gives up there. One that a Move has
    // taken into the gas comes out for its target
    [Fact]
    public void AShipThatLostItsTargetWaitsOutsideTheGas()
    {
        var b = Fight(Quiet, 1, Cloud(0, 2500, 1500), At("Mandate", 500, -1300, 0), At("Rake", 1700, 700, 315));
        b.Step();
        b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Move(1, (0, 2500 * M)));
        var all = new List<SpaceEvent>();
        int blind = 0, longest = 0;
        for (int t = 0; t < 1500 && !all.OfType<OrderEnded>().Any(e => e.Order.Ship == 0); t++) { b.Step(); all.AddRange(b.DrainEvents()); blind = b.Ships[0].InGas && (b.Ships[1].SeenBy & 1) == 0 ? blind + 1 : 0; longest = Math.Max(longest, blind); }
        Assert.True(longest <= 150, $"blind in the gas for {longest} ticks");
        Assert.Equal((false, true), (b.Ships[0].InGas, b.Ships[1].InGas));
        Assert.Equal("lost", all.OfType<OrderEnded>().Single(e => e.Order.Ship == 0).Why);

        b = Fight(Quiet, 1, Cloud(0, 0, 1500), At("Mandate", 0, 0, 0), At("Writ", 2500, 2600, 0), At("Rake", 0, 4200, 90));
        b.Step();
        b.Submit(SpaceOrder.Attack(0, 2));
        for (int t = 0; t < 400 && b.Ships[0].InGas; t++) b.Step();
        Assert.False(b.Ships[0].InGas, "still in the gas after 40 s");
    }

    // m7-space-battle T101: whole battles of the first scene: no attacker sits in the gas for longer than 15 seconds while its side sees nobody
    [Fact]
    public void NoAttackerSitsBlindInTheGas()
    {
        var blind = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.For(1, 25, seed =>
        {
            var b = SB.Create(Scene("first"), With(p => p), (ulong)seed);
            var leaders = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            var since = new int[b.Ships.Count];
            while (b.Result == null)
            {
                for (int side = 0; side < 2; side++) foreach (var o in leaders[side].Think(b.View(side))) b.Submit(o);
                b.Step();
                foreach (var s in b.Ships)
                {
                    bool sees = b.Ships.Any(e => e.Side != s.Side && !e.Gone && (e.SeenBy >> s.Side & 1) != 0);
                    since[s.Id] = s.InGas && !s.Gone && !s.EnginesOut && !sees && s.CurrentOrder?.Kind == SpaceOrderKind.Attack ? since[s.Id] + 1 : 0;
                    if (since[s.Id] == 151) blind.Add($"{s.Class.Name} {s.Id} of seed {seed} at {b.Tick}");
                }
            }
        });
        Assert.True(blind.IsEmpty, string.Join("; ", blind));
    }

    /// <summary>Clouds of this half size side by side from one edge of the field to the other.</summary>
    private static SpaceScene Bank(long yM, long rM) => Open with { Gas = ImmutableArray.Create(new SpaceShape(0, "", Enumerable.Range(-6, 13).Select(k => new Circle(k * rM * M, yM * M, rM * M)).ToImmutableArray())) };

    // m7-space-battle T829: a bank of gas lies across the whole field between a ship and its target, which a friend sees: the attack goes straight through it, as a Move does, and it is on the other side as soon. Then it comes
    // out: while it has the target in reach it never lies in the gas. With RoundGasPercent 0 it goes round, however far that is
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Rake", "Mandate")]
    [InlineData("Wasp", "Mandate")]
    public void AnAttackGoesThroughAWideBankAndComesOut(string ship, string target)
    {
        (int Through, int Gas, int Late) Fly(bool attacks, int percent)
        {
            var b = Fight(With(p => p with { Guns = false, RoundGasPercent = percent }), 1, Bank(-1500, 900), At(ship, 0, -5500, 0), At(ship == "Mandate" ? "Writ" : "Wasp", 3200, 1500, 0), At(target, 0, 3500, 180));
            int me = b.Ships.Single(s => s.Motion.Ymm == -5500 * M).Id, it = b.Ships.Single(s => s.Class.Name == target).Id, through = -1, gas = 0, late = 0; b.Step();
            b.Submit(attacks ? SpaceOrder.Attack(me, it) : SpaceOrder.Move(me, (0, 1500 * M)));
            for (int t = 0; t < 1800; t++)
            {
                b.Step(); var s = b.Ships[me]; if (s.InGas) gas++; if (through < 0 && s.Motion.Ymm > 0) through = b.Tick;
                if (s.InGas && s.Motion.Speed * 4 < s.Class.TopSpeed) late++; // it lies in there, or creeps
            }
            return (through < 0 ? int.MaxValue : through, gas, late);
        }
        var (attack, move, before) = (Fly(true, Quiet.Params.RoundGasPercent), Fly(false, Quiet.Params.RoundGasPercent), Fly(true, 0));
        Assert.True(attack.Gas > 0 && attack.Through * 100L <= move.Through * 115L, $"through after {attack.Through} ticks, a Move {move.Through}");
        Assert.True(attack.Late <= 10, $"{attack.Late} ticks slow in the gas"); Assert.True(before.Gas == 0 || before.Through > attack.Through, $"round it: {before}");
    }

    // m7-space-battle T838: nobody ends his attack in a cloud. A bank lies across the whole field in front of the target (900), or the ship is in the bank already when it is told to attack (-1500): it comes out on
    // the side of its enemy, or stops before the bank when it reaches from there, and does not creep, turn or lie in the gas. It did, for up to three minutes, as long as the cloud a ship was in did not count
    [Theory]
    [InlineData("Mandate", "Rake", -5500, 900)]
    [InlineData("Decree", "Rake", -5500, 900)]
    [InlineData("Rake", "Mandate", -5500, 900)]
    [InlineData("Mandate", "Rake", -1500, -1500)]
    [InlineData("Decree", "Rake", -1500, -1500)]
    [InlineData("Rake", "Mandate", -1500, -1500)]
    public void NobodyFightsOutOfACloud(string ship, string target, int from, int bank)
    {
        bool hand = target == "Rake";
        var b = Fight(Quiet, 1, Bank(bank, 900), At(ship, 0, from, 0), At(hand ? "Writ" : "Wasp", 3200, 3300, 0), At(target, 0, 2700, 180));
        int me = b.Ships.Single(s => s.Class.Name == ship).Id, it = b.Ships.Single(s => s.Class.Name == target).Id, slow = 0; b.Step();
        Assert.True((b.Ships[it].SeenBy >> b.Ships[me].Side & 1) != 0, "the friend sees it"); b.Submit(SpaceOrder.Attack(me, it)); var s = b.Ships[me];
        for (int t = 0; t < 2400; t++) { b.Step(); if (s.InGas && s.Motion.Speed * 4 < s.Class.TopSpeed && t > 200) slow++; } // it may lie in there when it gets the order
        Assert.True(slow <= 20, $"{slow} ticks slow in the gas"); Assert.False(s.InGas);
        Assert.True(Away(s.Motion, b.Ships[it].Motion) < s.Class.LongReachMm + b.Ships[it].Class.LengthMm / 2, $"{Away(s.Motion, b.Ships[it].Motion) / M} m off, it reaches {s.Class.LongReachMm / M}");
    }

    // m7-space-battle T838: two ships that attack each other from both sides of a cloud, 24 starts each: the target flies in and out again, and whoever is in there without it comes out: at the most it stops, turns once and goes. A Mandate crept in there for more
    // than 10 s in 10 of 24 fights, because it was not allowed to turn its bow away from its enemy
    [Theory]
    [InlineData("Mandate", "Rake")]
    [InlineData("Decree", "Rake")]
    public void WhoeverIsInACloudWithoutHisTargetComesOut(string ship, string target)
    {
        var slow = new int[24];
        Parallel.For(0, slow.Length, k =>
        {
            var r = new Random(k * 104729 + 77); long rad = r.NextInt64(900, 1800);
            var gas = ImmutableArray.Create(new Circle(0, 0, rad * M), new Circle(rad * M, r.NextInt64(-500, 500) * M, rad * M * 3 / 4), new Circle(-rad * M, r.NextInt64(-500, 500) * M, rad * M * 3 / 4));
            var b = Fight(Real, (ulong)k + 1, Open with { Gas = [new SpaceShape(0, "", gas)] }, At(ship, r.NextInt64(-1000, 1000), -rad - r.NextInt64(500, 2500), 0), At("Writ", 4500, 2500, 270), At(target, r.NextInt64(-1000, 1000), rad + r.NextInt64(500, 1500), 180));
            var (s, t) = (b.Ships.Single(x => x.Class.Name == ship), b.Ships.Single(x => x.Class.Name == target)); b.Step(); b.Submit(SpaceOrder.Behave(b.Ships.Single(x => x.Class.Name == "Writ").Id, SpaceBehaviour.Passive));
            while (b.Tick < 2400 && b.Result == null && !s.Gone && !t.Gone)
            {
                foreach (var (a, e) in new[] { (s, t), (t, s) })
                    if (a.Order is not { Kind: SpaceOrderKind.Attack } && b.View(a.Side) is var v) { if (v.Ship(e.Id) != null) b.Submit(SpaceOrder.Attack(a.Id, e.Id)); else if (v.Marks.Any(m => m.Id == e.Id)) foreach (var o in SB.HuntTogether(v, [a.Id], e.Id, _ => AttackManner.Close)) b.Submit(o); }
                b.Step(); if (s.InGas && !t.InGas && s.Motion.Speed * 4 < s.Class.TopSpeed) slow[k]++;
            }
        });
        Assert.True(slow.Count(n => n > 100) <= 4 && slow.Max() <= 250, $"seconds slow in the gas without the target: {string.Join(' ', slow.Select(n => n / 10))}");
    }

    // m7-space-battle T838: the place where the enemy was last seen turns out to be empty while the ship is in the cloud on its way there: it comes out before it lies still
    [Fact]
    public void AHuntThatEndsInTheGasComesOut()
    {
        var b = Fight(Quiet, 1, Bank(-1500, 900), At("Mandate", 0, -5500, 0), At("Writ", 6500, 3500, 270), At("Rake", 0, 4500, 270)); b.Step(); var (s, t) = (b.Ships[0], b.Ships.Single(x => x.Class.Name == "Rake"));
        b.Submit(SpaceOrder.Move(t.Id, (-6500 * M, 3500 * M)));
        foreach (var o in SB.HuntTogether(b.View(0), [0], t.Id, _ => AttackManner.Close)) b.Submit(o);
        bool inside = false, lost = false;
        for (int k = 0; k < 1200; k++)
        {
            if (k == 150) b.Submit(SpaceOrder.Move(b.Ships.Single(x => x.Class.Name == "Writ").Id, (3500 * M, 3500 * M))); // it looks at the place when the Mandate has just flown in
            bool marked = b.View(0).Marks.Any(m => m.Id == t.Id); b.Step(); inside |= marked && !b.View(0).Marks.Any(m => m.Id == t.Id) && s.InGas && s.Motion.Ymm < -1500 * M; lost |= b.DrainEvents().OfType<OrderEnded>().Any(e => e.Order.Ship == 0 && e.Why == "lost");
        }
        Assert.True(inside && lost, $"told in the first half of the bank {inside}, given up {lost}"); Assert.False(s.InGas, $"it lies in the gas at {s.Motion.Ymm / M} m");
    }

    // m7-space-battle T839: rocks right behind a cloud have to be flown round anyway: the way round both is no longer than the one through the cloud and round the rocks, so the ship stays clear of the gas
    [Fact]
    public void WhereRocksForceTheWayRoundItStaysOutOfTheCloud()
    {
        static ImmutableArray<SpaceShape> Row(long yM, long rM, string kind) => [new SpaceShape(0, kind, Enumerable.Range(-3, 7).Select(k => new Circle(k * 900 * M, yM * M, rM * M)).ToImmutableArray())];
        foreach (bool rocks in new[] { true, false })
        {
            var b = Fight(Quiet, 1, Open with { Gas = Row(-1500, 900, ""), Rocks = rocks ? Row(500, 700, "large") : [] }, At("Mandate", 0, -5500, 0), At("Writ", 2600, 4500, 0), At("Rake", 0, 4700, 180)); b.Step();
            int me = b.Ships.Single(s => s.Class.Name == "Mandate").Id, it = b.Ships.Single(s => s.Class.Name == "Rake").Id, gas = 0;
            Assert.True((b.Ships[it].SeenBy >> b.Ships[me].Side & 1) != 0, "the friend sees it"); b.Submit(SpaceOrder.Attack(me, it));
            for (int t = 0; t < 1800; t++) { b.Step(); if (b.Ships[me].InGas) gas++; }
            Assert.True(rocks ? gas == 0 : gas > 60, $"rocks {rocks}: {gas} ticks in the gas");
        }
    }

    // m7-space-battle T830: The Dust Ring, where three banks lie across the field. A big ship that is told to hunt an enemy it knows and does not see has flown half the way as soon as one that is told to fly there: it took twice as long
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(301)]
    public void AHuntInTheDustTakesNoLongerThanAMove(ulong seed)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == "out-of-the-dust"); var scene = fight.Scene(Design, Real, seed) with { Person = fight.Side }; int prey = scene.Task!.Ships.Min();
        int Half(int ship, bool hunts)
        {
            var b = SB.Create(scene, Real, seed, false, true); b.Step(); var to = b.View(fight.Side).Marks.Single(m => m.Id == prey).Motion; var s = b.Ships[ship]; long whole = Away(s.Motion, to);
            if (hunts) foreach (var o in SB.HuntTogether(b.View(fight.Side), [ship], prey, _ => AttackManner.Close)) b.Submit(o); else b.Submit(SpaceOrder.Move(ship, (to.Xmm, to.Ymm)));
            while (b.Tick < 2000 && Away(s.Motion, to) * 2 > whole) b.Step(); return b.Tick;
        }
        foreach (int rake in scene.Ships.Select((s, i) => (s, i)).Where(x => x.s.Class == "Rake").Select(x => x.i)) Assert.InRange(Half(rake, true), 1, Half(rake, false) * 115 / 100);
    }
}
