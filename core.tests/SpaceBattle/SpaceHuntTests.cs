using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>An attack order looks like an attack (sheet §10.7), a ship that has fought goes on fighting (§9), and a side that can hurt nobody has lost (§15.3).</summary>
public class SpaceHuntTests
{
    private static readonly SpaceData Quiet = With(p => p with { DamagePercent = 0 });
    private static readonly SpaceData Real = With(p => p with { Fog = false, HelplessTicks = SpaceData.Default.Params.HelplessTicks });

    private static List<SpaceEvent> Run(SB b, int ticks, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++) { b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
        return all;
    }

    private static void Kill(SpaceShip s) => s.HullLost = s.Hull;

    // m7-space-battle T113: a Writ sent at a Rake that flies about: as long as its guns do not reach, it does not fly away from it for longer than 3 s in one go but in two
    // orders of a hundred, counted from 20 s after the order, when one that had its stern to it has come about; and it comes into reach in most of them
    [Fact]
    public void AHunterFliesAtItsTarget()
    {
        int away = 0, reached = 0;
        const int Orders = 150;
        Parallel.For(0, Orders, k =>
        {
            var rng = new GameRng((ulong)k + 113);
            var b = Fight(With(p => p with { Guns = false, Fog = false }), (ulong)k, Open, At("Writ", 0, -2500, rng.NextInt(0, 359)), At("Rake", rng.NextInt(-3000, 3000), 2500, rng.NextInt(0, 359)));
            b.Submit(SpaceOrder.Attack(0, 1));
            b.Submit(SpaceOrder.Move(1, Enumerable.Range(0, 6).Select(_ => RandomPlace(rng, 3500)).ToArray()));
            int run = 0, longest = 0; bool near = false;
            for (int t = 0; t < 1200; t++)
            {
                b.Step();
                Motion m = b.Ships[0].M, e = b.Ships[1].M;
                long d = Away(m, e), toward = ((e.Xmm - m.Xmm) * m.VX + (e.Ymm - m.Ymm) * m.VY) / d;
                bool far = d > b.Ships[0].Class.LongReachMm;
                near |= !far;
                run = far && t > 200 && toward * 100 < -b.Ships[0].Class.TopSpeed * 10L ? run + 1 : 0;
                longest = Math.Max(longest, run);
            }
            if (longest > 30) Interlocked.Increment(ref away);
            if (near) Interlocked.Increment(ref reached);
        });
        Assert.True(away * 100 <= 2 * Orders && reached * 100 >= 70 * Orders, $"{away} of {Orders} fly away, {reached} come into reach");
    }

    // m7-space-battle T114: a small ship that hunts clears the way of a big friend only when that one is stuck; one that escorts it clears it at once (T83)
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHunterDoesNotClearTheWay(bool hunts)
    {
        var b = Fight(With(p => p with { Guns = false, Fog = false }), 1, Open, At("Mandate", 0, -5000, 0), At("Writ", 0, -3600, 0), At("Rake", 0, 5000, 90));
        b.Submit(SpaceOrder.Move(0, (0, 3000 * M)));
        b.Submit(hunts ? SpaceOrder.Attack(1, 2) : SpaceOrder.Stop(1));
        bool clears = false;
        Run(b, 200, () => clears |= b.Ships[1].YieldsTo == 0);
        Assert.Equal(!hunts, clears);
    }

    // m7-space-battle T119: a Mandate with a rock close beside it and a clear line to its target: it cannot press on, turns on the spot after 15 s and is on its way within 80 s (QA-175)
    [Theory]
    [InlineData(-6013, 1418, 226, -6147, -2250, -5494, -3125, 184)]
    [InlineData(-6402, 1443, 144, -3333, -2525, -4162, -3178, 168)]
    [InlineData(641, 2148, 80, 5469, 2309, 5898, 155, 28)]
    public void ARockBesideItDoesNotHoldItForGood(int x, int y, int h, int friendX, int friendY, int foeX, int foeY, int foeH)
    {
        var b = Fight(With(p => p with { DamagePercent = 0, QuietPercent = 100 }), 1, Free(Scene("first")), At("Mandate", x, y, h), At("Writ", friendX, friendY, 0), At("Rake", foeX, foeY, foeH));
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Behave(2, SpaceBehaviour.Passive));
        Run(b, 1);
        b.Submit(SpaceOrder.Attack(0, 2));
        Run(b, 800);
        Assert.True(SpaceMath.Length(b.Ships[0].M.Xmm - x * M, b.Ships[0].M.Ymm - y * M) > 600 * M || b.Ships[0].M.Speed * 4 > b.Ships[0].Class.TopSpeed, "it is still where it was");
    }

    // m7-space-battle T115: the target is dead: the ship goes for the nearest enemy that it can hurt, by itself, and for the next one after that. With nobody in sight it holds
    // its place and takes the first that comes into sight. The same on both sides
    [Theory]
    [InlineData("Mandate", "Rake", "Wasp")]
    [InlineData("Rake", "Mandate", "Writ")]
    public void AShipThatHasFoughtGoesOn(string name, string big, string small)
    {
        var b = Fight(With(p => p with { DamagePercent = 0, BrokenPercent = 0 }), 1, Open, At(name, 0, 0, 0), At(small, 0, 2500, 0), At(big, 2000, 2500, 90), At(small, 0, 7000, 0)); // the last one of them would be seen from everywhere: T537
        SpaceShip s = b.Ships[0];
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 20);
        Kill(b.Ships[1]);
        var all = Run(b, 20);
        Assert.Contains(all.OfType<OrderEnded>(), e => e.Order.Ship == 0 && e.Why == "gone");
        Assert.True(Assert.Single(all.OfType<OrderTaken>()) is { OwnWill: true, Order: { Kind: SpaceOrderKind.Attack, Ship: 0, Target: 2 } });
        Kill(b.Ships[2]);
        var place = (s.M.Xmm, s.M.Ymm);
        for (int k = 0; k < 300; k++) { Put(b.Ships[3], 0, 7400); b.Step(); }
        Assert.Null(s.CurrentOrder);
        long off = SpaceMath.Length(s.M.Xmm - place.Xmm, s.M.Ymm - place.Ymm);
        Assert.True(off < 600 * M, $"it does not go looking for them: {off / M} m at {s.M.Speed / 100_000} m/s"); // the way it needs to stop
        Put(b.Ships[3], 0, 2600);
        Run(b, 20);
        Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 3 });
    }

    // m7-space-battle T490: a big ship that goes on takes the enemy whose guns do the most to its side, of those that its own guns reach or will reach in twenty seconds, and says so. One that is far off does not
    // count, and a small ship takes the nearest, as before
    [Theory]
    [InlineData("Mandate", 3500, 3, true)]
    [InlineData("Mandate", 9000, 2, false)]
    [InlineData("Writ", 3500, 2, false)]
    public void ItGoesOnToTheOneThatHurtsMost(string name, int far, int next, bool passes)
    {
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = false }), 1, Open, At(name, 0, -3000, 0), At("Wasp", 0, -1000, 0), At("Hauler", 1500, -1200, 90), At("Homeward", -500, far - 3000, 90));
        foreach (var x in b.Ships.Skip(1)) x.Shield = 0; // a Writ can hurt the thin ones too
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 20);
        Kill(b.Ships[1]);
        var goesOn = Assert.Single(Run(b, 20).OfType<OrderTaken>());
        Assert.Equal((true, SpaceOrderKind.Attack, next, passes), (goesOn.OwnWill, goesOn.Order.Kind, goesOn.Order.Target, goesOn.HurtsMost));
    }

    // m7-space-battle T541: in a battle about a certain ship, a ship of the side that a person leads goes on to that one after a kill, past a nearer one that hurts its side more, and says so. Not when
    // it does not see it, when it cannot hurt it, when it guards it itself, when the battle is about nothing, or when no person leads it: the computer has its own head
    [Theory]
    [InlineData("Rake", 1, true, true, 4)]
    [InlineData("Wasp", 1, true, true, 4)]
    [InlineData("Rake", 1, true, false, 2)]
    [InlineData("Rake", 1, false, true, 2)]
    [InlineData("Rake", -1, true, true, 2)]
    [InlineData("Rake", 0, true, true, 2)]
    [InlineData("Wasp", 1, true, true, 2, true)]
    public void ItGoesOnToWhatItCameFor(string name, int person, bool task, bool seen, int next, bool shielded = false)
    {
        var scene = Open with { Person = person, Task = task ? new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(4), 100_000_000, 50) : null };
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = !seen }), 1, scene, At(name, 0, -6000, 0), At("Writ", 0, -4000, 0), At("Mandate", 1500, -4000, 90), At("Writ", -5000, -4000, 0), At("Tender", 0, 6900, 0));
        void Bare() { foreach (var x in b.Ships.Skip(1)) x.Shield = shielded && x.Id == 4 ? x.Class.ShieldMilli : 0; }
        Run(b, 5, Bare);
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 20, Bare);
        Kill(b.Ships[1]);
        var goesOn = Assert.Single(Run(b, 20, Bare).OfType<OrderTaken>());
        Assert.Equal((true, SpaceOrderKind.Attack, next, next == 4), (goesOn.OwnWill, goesOn.Order.Kind, goesOn.Order.Target, goesOn.Cause));
        Assert.False(goesOn.Cause && goesOn.HurtsMost);
    }

    // m7-space-battle T790 (order 223): a raid that a person leads has destroyed what it came for, and enough of it is left to go home: nobody goes on to the next enemy by itself, a big one stays without
    // an order and a small one goes back beside its big friend. With too few left only beating them all wins, and so they go on; and so they do when no person leads them: the computer has its own head
    [Theory]
    [InlineData(1, 50, false)]
    [InlineData(1, 100, true)]
    [InlineData(-1, 50, true)]
    public void AfterTheRaidNobodyGoesOnByItself(int person, int home, bool on)
    {
        var scene = Open with { Person = person, Task = new SpaceTask(SpaceTaskKind.Raid, 0, ImmutableArray.Create(2), 100_000_000, home) };
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = false }), 1, scene, At("Rake", 0, -6000, 0), At("Wasp", 2500, -6000, 0), At("Tender", 0, -4000, 0), At("Mandate", 3000, -3000, 90), At("Dodger", -5000, -4000, 0));
        void Bare() { foreach (var x in b.Ships.Where(x => x.Side == 0)) x.Shield = 0; }
        Run(b, 5, Bare);
        b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Attack(1, 2));
        Run(b, 20, Bare);
        Kill(b.Ships[4]); Kill(b.Ships[2]);
        var taken = Run(b, 60, Bare).OfType<OrderTaken>().Where(t => t.OwnWill && b.Ships[t.Order.Ship].Side == 1).ToArray();
        if (on) { Assert.Contains(taken, t => t.Order is { Ship: 0 or 1, Kind: SpaceOrderKind.Attack, Target: 3 }); return; }
        Assert.DoesNotContain(taken, t => t.Order.Kind == SpaceOrderKind.Attack);
        Assert.Null(b.Ships[0].Order);
        Assert.True(b.Ships[1].Order is { Kind: SpaceOrderKind.Escort, Target: 0 });
        b.Submit(SpaceOrder.Attack(0, 3)); // what he says himself counts
        Run(b, 20, Bare);
        Assert.True(b.Ships[0].Order is { Kind: SpaceOrderKind.Attack, Target: 3 });
    }

    // m7-space-battle T542: a big ship that goes for what it came for does not leave it for a bigger one that comes near, though what it came for is a small ship; and the record of the battle knows who
    // was led by a person, so that it is the same battle when it is fought again
    [Fact]
    public void AndStaysWithIt()
    {
        var scene = Open with { Person = 1, Task = new SpaceTask(SpaceTaskKind.Escort, 0, ImmutableArray.Create(2), 0) };
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = false }), 1, scene, At("Rake", 0, -6500, 0), At("Writ", 0, -5000, 0), At("Bond", 1500, -5000, 90), At("Mandate", 0, 6800, 90));
        foreach (var x in b.Ships.Skip(1)) x.Shield = 0;
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 20);
        Kill(b.Ships[1]);
        Assert.True(Assert.Single(Run(b, 20).OfType<OrderTaken>()) is { OwnWill: true, Order.Target: 2, Cause: true });
        Assert.Empty(Run(b, 40, () => { Motion m = b.Ships[0].M; Put(b.Ships[3], m.Xmm / M, m.Ymm / M + 2800); }).OfType<OrderTaken>());
        string design = Path.Combine(TestData.RepoRoot, "data", "design"); var fight = SpaceFight.Load(design, "night-shift").Scene(design, Real);
        foreach (int person in new[] { -1, 1 })
        {
            var lines = SB.Create(fight with { Person = person }, Real, 1).Record.Lines();
            Assert.Equal(person >= 0, lines.Contains("person 1")); // without one the record is as it always was
            Assert.Equal(person, SpaceRecord.Of(lines).Begin(design, Real).Scene.Person);
        }
    }

    // m7-space-battle T496: nobody runs after a ghost. The enemy that a ship took by itself goes out of sight while another one that it can hurt is in reach, or would be in twenty seconds: it takes that
    // one one to two seconds later, and says whom it leaves. For another ten seconds it does not do so again. An enemy that the player has named it looks for, and with the switch off all of them
    [Theory]
    [InlineData("Mandate", "Wasp", "Homeward", false, 100)]
    [InlineData("Rake", "Writ", "Mandate", false, 100)]
    [InlineData("Writ", "Wasp", "Hauler", false, 100)]
    [InlineData("Mandate", "Wasp", "Homeward", true, 100)]
    [InlineData("Mandate", "Wasp", "Homeward", false, 0)]
    public void NobodyRunsAfterAGhost(string name, string small, string other, bool told, int turns)
    {
        var b = Fight(With(p => p with { DamagePercent = 0, QuietPercent = 100, TurnsTicks = turns }), 1, Open, At(name, 0, -6500, 0), At(small, 0, -4000, 0), At(small, 1500, -4000, 90), At(other, 0, 6800, 90));
        SpaceShip s = b.Ships[0], gone = b.Ships[2], near = b.Ships[3];
        bool ghost = false, back = false; int seen = 0, last = 0; // the last ticks in which the one that goes, and then the other one, were in sight
        List<OrderTaken> Go(int ticks) => Run(b, ticks, () =>
        {
            foreach (var x in b.Ships.Skip(1)) x.Shield = 0; // a Writ can hurt them too
            if ((gone.SeenBy >> s.Side & 1) != 0) seen = b.Tick;
            if ((near.SeenBy >> s.Side & 1) != 0) last = b.Tick;
            if (ghost && !back) Put(gone, -5000, 3000); else Put(gone, 1500, -4000); Put(near, 0, ghost && !back && seen < b.Tick ? -3500 : 6800);
        }).OfType<OrderTaken>().Where(o => o.Order.Ship == 0).ToList();
        for (int i = 1; i < 4; i++) b.Submit(SpaceOrder.Behave(i, SpaceBehaviour.Passive)); // their fire would give them away
        Go(5);
        b.Submit(SpaceOrder.Attack(0, 1));
        Go(20);
        Kill(b.Ships[1]);
        Assert.True(Assert.Single(Go(20)) is { OwnWill: true, Order.Target: 2, Leaves: -1 });
        if (told) { b.Submit(SpaceOrder.Attack(0, 2)); Go(2); }
        ghost = true;
        var leaves = Go(60);
        if (told || turns == 0) { Assert.Empty(leaves); Assert.Equal(2, s.CurrentOrder!.Target); return; }
        var first = Assert.Single(leaves);
        Assert.Equal((true, 3, 2), (first.OwnWill, first.Order.Target, first.Leaves));
        Assert.InRange(first.Tick - seen, 10, 20);
        back = true; // now that one is gone, and the first is there again
        var second = Assert.Single(Go(140));
        Assert.Equal((2, 3), (second.Order.Target, second.Leaves));
        Assert.InRange(second.Tick - Math.Max(first.Tick + turns, last + 10), 0, 10);
    }

    // m7-space-battle T497: a big ship that took a small enemy by itself leaves it for a big one that comes into its reach and does its side more harm; not for one whose guns are all out, not for one that is out of
    // reach, not when the player has named the small one, and a small ship never does
    [Theory]
    [InlineData("Mandate", "Homeward", 2800, false, true)]
    [InlineData("Mandate", "Homeward", 5000, false, false)]
    [InlineData("Mandate", "Homeward", 2800, true, false)]
    [InlineData("Mandate", "Homeward", 2800, false, false, 9)]
    [InlineData("Writ", "Homeward", 2800, false, false)]
    [InlineData("Rake", "Mandate", 2800, false, true)]
    public void ABigShipLeavesASmallOneForABigOne(string name, string big, int far, bool told, bool turns, int gunHits = 0)
    {
        string small = SpaceData.Default[name].Side == 0 ? "Wasp" : "Writ";
        var b = Fight(With(p => p with { DamagePercent = 0, Fog = false }), 1, Open, At(name, 0, -6500, 0), At(small, 0, -5000, 0), At(small, 1500, -5000, 90), At(big, 0, 6800, 90));
        foreach (var x in b.Ships.Skip(1)) x.Shield = 0;
        b.Ships[3].Systems[(int)SpaceSystem.Weapons] = gunHits;
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 20);
        Kill(b.Ships[1]);
        Assert.True(Assert.Single(Run(b, 20).OfType<OrderTaken>()) is { OwnWill: true, Order.Target: 2, Leaves: -1 });
        if (told) { b.Submit(SpaceOrder.Attack(0, 2)); Run(b, 2); }
        var all = Run(b, 40, () => { Motion m = b.Ships[0].M; Put(b.Ships[3], m.Xmm / M, m.Ymm / M + far); }).OfType<OrderTaken>().ToList();
        if (!turns) { Assert.Empty(all); return; }
        var one = Assert.Single(all);
        Assert.Equal((true, 3, 2), (one.OwnWill, one.Order.Target, one.Leaves));
    }

    // m7-space-battle T115b: a small ship that has fought and sees nobody it can hurt goes back to its nearest big friend as an escort, by itself. From there it strikes at an enemy
    // within 4 km whose shield is down, a thin one before a nearer armoured one, and goes back when that shield is half up again. A second one takes another place beside the friend
    [Fact]
    public void ASmallShipThatCanHurtNobodyGoesBack()
    {
        var b = Fight(Quiet, 1, Open, At("Mandate", 0, -1000, 0), At("Writ", 0, 1000, 0), At("Writ", 1500, 1000, 0), At("Mandate", -6000, -3000, 0), At("Wasp", 0, 3000, 0), At("Wasp", 1500, 4000, 0), At("Rake", -1500, 3500, 90));
        SpaceShip writ = b.Ships[1], prey = b.Ships[5], rake = b.Ships[6];
        void Go(int ticks, int shield, bool bare = false) => Run(b, ticks, () => { prey.Shield = prey.Class.ShieldMilli * shield / 100; prey.LastHit = b.Tick; rake.Shield = bare ? 0 : rake.Class.ShieldMilli; rake.LastHit = b.Tick; });
        Go(5, 100);
        b.Submit(SpaceOrder.Attack(1, 4)); b.Submit(SpaceOrder.Attack(2, 4));
        Go(20, 100);
        Kill(b.Ships[4]);
        b.DrainEvents();
        var all = Run(b, 20);
        Assert.Equal(new[] { (1, 0, 180), (2, 0, 120) }, all.OfType<OrderTaken>().Where(e => e.OwnWill && e.Order.Kind == SpaceOrderKind.Escort).Select(e => (e.Order.Ship, e.Order.Target, e.Order.Bearing / SpaceMath.Degree)));
        void Does(SpaceOrderKind kind, int target) => Assert.Equal((kind, target), (writ.CurrentOrder!.Kind, writ.CurrentOrder.Target));

        Put(prey, 0, 5500); Go(20, 0); Does(SpaceOrderKind.Escort, 0);      // too far off
        Put(prey, 0, 3500); Go(20, 0, true); Does(SpaceOrderKind.Attack, 5); // the thin one, though the bare engines of the Rake are nearer
        Go(20, 40); Does(SpaceOrderKind.Attack, 5);
        Go(20, 60); Does(SpaceOrderKind.Escort, 0);
        Go(20, 60, true); Does(SpaceOrderKind.Attack, 6);
        Go(20, 60); Does(SpaceOrderKind.Escort, 0);
        Assert.True(b.View(0).Ship(1)!.Order is { Kind: SpaceOrderKind.Escort, Target: 0 });

        // its friend dies: the same beside the next one. Without any it takes the nearest enemy, shield or not
        Kill(b.Ships[0]);
        Go(20, 60); Does(SpaceOrderKind.Escort, 3);
        Put(prey, 0, 3000); Go(20, 0); Does(SpaceOrderKind.Attack, 5);
        Kill(b.Ships[3]); Kill(prey);
        Go(20, 60); Does(SpaceOrderKind.Attack, 6);

        // an order ends it
        b.Submit(SpaceOrder.Move(1, (0, 0)));
        Go(600, 0, true);
        Assert.Equal(SpaceOrderKind.Move, writ.CurrentOrder!.Kind);
    }

    // m7-space-battle T115c: passive ends that too, and the ship lies still. One that only ever got a Move never begins; a big ship that can hurt nobody goes for the nearest all the same
    [Fact]
    public void WhoDoesNotGoBack()
    {
        var b = Fight(Quiet, 1, Open, At("Mandate", 0, -1000, 0), At("Writ", 0, 1000, 0), At("Writ", 1500, 1000, 0), At("Wasp", 0, 3000, 0), At("Rake", -1500, 3500, 90));
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(1, 3)); b.Submit(SpaceOrder.Move(2, (1500 * M, 900 * M)));
        Run(b, 20);
        Kill(b.Ships[3]);
        Run(b, 20);
        Assert.True(b.Ships[1].CurrentOrder is { Kind: SpaceOrderKind.Escort });
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        Run(b, 400);
        Assert.Null(b.Ships[1].CurrentOrder);
        Assert.Equal(SpaceOrderKind.Move, b.Ships[2].CurrentOrder!.Kind);

        // the Rake gives itself away by its fire: over its Wasp, which stands before it, so with `RealShells` off (§11.9)
        b = Fight(With(p => p with { DamagePercent = 0, RealShells = false }), 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, 2500, 0), At("Rake", 0, 3500, 90));
        Run(b, 5);
        b.Submit(SpaceOrder.Attack(0, 1));
        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 3; // whatever is left of its guns
        Run(b, 20);
        Kill(b.Ships[1]);
        Run(b, 20);
        Assert.Equal(b.Ships[0].Armed, b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 2 });
    }

    // m7-space-battle T116: what ends that: Stop, Move, Back, Escort and passive. After a Move it holds its place. A ship that never had such an order never begins
    [Fact]
    public void WhatEndsTheFight()
    {
        foreach (string by in new[] { "nothing", "stop", "move", "back", "escort", "passive", "never" })
        {
            var b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 2500, 0), At("Rake", 1500, 2700, 90), At("Mandate", -4000, 0, 0));
            Run(b, 5);
            if (by != "never") b.Submit(SpaceOrder.Attack(0, 1));
            Run(b, 20);
            Kill(b.Ships[1]);
            Run(b, 20);
            Assert.Equal(by != "never", b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 2 });
            var told = by switch
            {
                "stop" => SpaceOrder.Stop(0), "move" => SpaceOrder.Move(0, (0, 600 * M)), "back" => SpaceOrder.Back(0, 0, -600 * M), "escort" => SpaceOrder.Escort(0, 3),
                "passive" => SpaceOrder.Behave(0, SpaceBehaviour.Passive), _ => null,
            };
            if (told != null) b.Submit(told);
            Run(b, 600);
            bool fights = b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack };
            Assert.True(fights == (by == "nothing"), by);
        }
    }

    // m7-space-battle T117: an escort whose friend is dead goes with the nearest other big friend, on the same side of it; without one it fights by itself
    [Fact]
    public void AnEscortFindsANewFriend()
    {
        var b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Writ", 1500, 0, 0), At("Mandate", 6000, 0, 0), At("Writ", 2500, -1500, 0), At("Mandate", -4000, 0, 0), At("Rake", 0, 5000, 90));
        b.Submit(SpaceOrder.Escort(1, 0, 90 * Deg));
        Run(b, 20);
        Kill(b.Ships[0]);
        Run(b, 20);
        Assert.True(b.Ships[1].CurrentOrder is { Kind: SpaceOrderKind.Escort, Target: 2, Bearing: 90 * Deg });
        Kill(b.Ships[2]); Kill(b.Ships[4]);
        b.Ships[5].Shield = 0; b.SetEngineHits(5, 1);
        Run(b, 20, () => b.Ships[5].Shield = 0);
        Assert.True(b.Ships[1].CurrentOrder is null or { Kind: SpaceOrderKind.Attack });
    }

    // m7-space-battle T118: a side that for 15 s has had nothing left that could hurt an enemy has lost, and what is left of it got away; bare engines alone do not count. As
    // long as one of its ships can hurt somebody the battle goes on
    [Theory]
    [InlineData("Writ", "Rake", 1)]
    [InlineData("Rake", "Writ", 1)]
    [InlineData("Mandate", "Wasp", 0)]
    public void AHelplessSideHasLost(string one, string other, int winner)
    {
        var b = Fight(Real, 1, Open, At(one, 0, 0, 0), At(other, 0, 6500, 0));
        int loser = b.Ships[0].Side == winner ? 1 : 0;
        var all = Run(b, 1000, () => b.Ships[1 - loser].Shield = 0); // its engines are bare all the time
        var end = Assert.Single(all.OfType<BattleEnded>());
        Assert.Equal((150, winner, SpaceEndReason.Helpless), (end.Tick, end.Winner, end.Reason));
        Assert.Equal(loser, Assert.Single(all.OfType<ShipGotAway>()).Ship);

        // the same with a thin ship beside the winner, whose shield is down: that one can be hurt
        string thin = winner == 0 ? "Writ" : "Wasp";
        b = Fight(Real, 1, Open, At(one, 0, 0, 0), At(other, 0, 6500, 0), At(thin, 5000, 3000, 0));
        Run(b, 400, () => b.Ships[2].Shield = 0);
        Assert.Null(b.Result);
    }

    // m7-space-battle T653, QA-238: whoever is being shot to pieces has not got away. A Writ far from its enemy can hurt nobody; it loses a little hull every two seconds up to a given tick. The battle is over 5 s after the
    // last loss, after 45 s in any case, and as before when nothing strikes it or with the rule off
    [Theory]
    [InlineData(0, 50, 150)]
    [InlineData(80, 50, 150)]
    [InlineData(141, 50, 191)]
    [InlineData(301, 50, 351)]
    [InlineData(1000, 50, 450)]
    [InlineData(1000, 0, 150)]
    public void WhoeverIsBeingShotHasNotGotAway(int until, int dial, int over)
    {
        var data = With(p => p with { Fog = false, HelplessTicks = 150, ShotToEndTicks = dial, HelplessMostTicks = 450 });
        var b = Fight(data, 1, Open, At("Writ", 0, 0, 0), At("Rake", 0, 6500, 0));
        var all = Run(b, 1000, () =>
        {
            b.Ships[1].Shield = b.Ships[1].Class.ShieldMilli; b.Ships[0].Hull = b.Ships[0].Class.HullMilli;
            if (b.Tick < until && b.Tick % 20 == 0) b.Ships[0].HullLost = 1000; // counted in the next tick
            // it says a number only when it knows: with the last hit longer ago than the 15 s last, or nobody hit at all
            var told = b.View(0); int by = b.Ships[0].LostHullAt + dial;
            if (b.Result != null || b.Tick < 2) return;
            Assert.Equal(Math.Min(by, 450) > Math.Max(b.Tick, 150), told.HelplessShot);
            Assert.Equal(told.HelplessShot ? -1 : 150 - b.Tick, told.HelplessIn);
        });
        var end = Assert.Single(all.OfType<BattleEnded>());
        Assert.Equal((over, 1, SpaceEndReason.Helpless), (end.Tick, end.Winner, end.Reason));
        Assert.Equal(0, Assert.Single(all.OfType<ShipGotAway>()).Ship);
    }

    // m7-space-battle T142: in the tick in which a side has nothing left that could hurt an enemy both sides are told, and the enemy's leader sends every ship that can still fly away
    // from the nearest enemy to an edge of the field, at once. The 15 s and the ending stay as they are. When the side can hurt somebody again, that is told too
    [Fact]
    public void AHelplessSideLeaves()
    {
        var b = Fight(Real, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, 5000, 90), At("Wasp", 3500, 0, 270), At("Wasp", -3000, -3000, 0), At("Rake", 0, 7000, 0));
        var enemy = new SimpleEnemy(1);
        var all = new List<SpaceEvent>();
        void Go(int ticks, Action? each = null) { for (int t = 0; t < ticks && b.Result == null; t++) { b.Step(); each?.Invoke(); all.AddRange(b.DrainEvents()); foreach (var o in enemy.Think(b.View(1))) b.Submit(o); } }
        Go(55, () => b.Ships[0].Shield = b.Ships[0].Class.ShieldMilli);
        Assert.Empty(all.OfType<SideHelpless>());
        Assert.Null(b.View(0).Helpless);
        Assert.Equal(-1, b.View(0).HelplessIn);
        Kill(b.Ships[4]);
        int from = b.Tick + 1;
        long[] before = Enumerable.Range(0, 5).Select(i => Away(b.Ships[i].M, b.Ships[0].M)).ToArray();
        b.SetEngineHits(3, Flight.EnginesOut);
        Go(1);
        Assert.Equal((from, 1, true), all.OfType<SideHelpless>().Select(e => (e.Tick, e.Side, e.On)).Single());
        Assert.Equal((1, 1), (b.View(0).Helpless, b.View(1).Helpless)); // both sides know
        Assert.Equal((149, 149), (b.View(0).HelplessIn, b.View(1).HelplessIn)); // and how long it still has
        Go(2);
        foreach (int i in new[] { 1, 2 })
        {
            var o = b.Ships[i].CurrentOrder!;
            var p = o.Points[^1];
            Assert.True(o.Kind == SpaceOrderKind.Retreat && SpaceMath.Length(p.X, p.Y) > b.Scene.RadiusMm * 9 / 10 && (p.X - b.Ships[i].M.Xmm) * b.Ships[i].M.Xmm + (p.Y - b.Ships[i].M.Ymm) * b.Ships[i].M.Ymm > 0, $"{i}: {o.Kind} to {p}");
        }
        Assert.True(b.Ships[3].CurrentOrder is not { Kind: SpaceOrderKind.Retreat }); // no engines
        Go(1000);
        Assert.Equal((from + 149, 0, SpaceEndReason.Helpless), all.OfType<BattleEnded>().Select(e => (e.Tick, e.Winner, e.Reason)).Single());
        foreach (int i in new[] { 1, 2 })
        {
            Motion m = b.Ships[i].M, e = b.Ships[0].M;
            long far = Away(m, e), off = ((m.Xmm - e.Xmm) * m.VX + (m.Ymm - e.Ymm) * m.VY) / far;
            Assert.True(far > before[i] && off > 60 * 100_000, $"{i}: from {before[i] / M} to {far / M} m, {off / 100_000} m/s away");
        }

        // a thin friend of the winner whose shield goes down can be hurt: the side is not helpless any more, and its ships fight again
        b = Fight(Real, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, 5000, 90), At("Writ", 5000, 5000, 0));
        enemy = new SimpleEnemy(1); all.Clear();
        Go(30);
        Assert.Equal(SpaceOrderKind.Retreat, b.Ships[1].CurrentOrder!.Kind);
        void Bare() { b.Ships[2].Shield = 0; b.Ships[2].LastHit = b.Tick; }
        Go(5, Bare); // from after tick 31
        Assert.Equal(new[] { (1, true), (32, false) }, all.OfType<SideHelpless>().Select(e => (e.Tick, e.On)));
        Go(15, Bare);
        Assert.True(b.Ships[1].CurrentOrder!.Kind == SpaceOrderKind.Attack, string.Join(" | ", all.Where(e => e is OrderTaken or OrderRefused or SideHelpless)) + b.Tick);
        Assert.Null(b.Result);
    }

    // m7-space-battle T120: a ship without engines drifts on and brakes for nobody. Who lies beside one, friend or enemy, gets a way that keeps clear of it all along: the safe
    // stop never takes that way from it, and it is off at once
    [Theory]
    [InlineData("Mandate", 3, 90)]
    [InlineData("Mandate", 3, 200)]
    [InlineData("Mandate", 20, 45)]
    [InlineData("Rake", 3, 90)]
    [InlineData("Rake", 20, 60)]
    public void NobodyCountsOnADriftingShipToBrake(string hulk, int speed, int way)
    {
        var b = Fight(Quiet, 1, Open, At(hulk, 0, 0, 0), At("Writ", 1060, 0, 0));
        b.SetEngineHits(0, Flight.EnginesOut);
        b.Ships[0].M = b.Ships[0].M with { VX = SpaceMath.Scale(speed * 100_000L, SpaceMath.Sin(way * Deg)), VY = SpaceMath.Scale(speed * 100_000L, SpaceMath.Cos(way * Deg)) };
        b.Submit(SpaceOrder.Move(1, (-4000 * M, 500 * M)));
        Run(b, 1500);
        Assert.Equal(0, b.Ships[1].TimesHeld);
        Assert.True(Away(b.Ships[1].M, new Motion { X = -4000 * M * 1000, Y = 500 * M * 1000 }) < 100 * M, $"at {b.Ships[1].M.Xmm / M}, {b.Ships[1].M.Ymm / M}");
    }
}
