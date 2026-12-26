using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The hold beam of the Edict and the Barricade. rule: m7-space-battle §22 (77-ground-and-specials part C)</summary>
public class SpaceBeamTests
{
    // whoever is held is dragged in, however far its guns reach; at arm's length: T288, T289
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false, BeamArmM = 0 });
    private static readonly SpaceData Seen = SpaceSpecials.With(p => p with { Guns = false, Fog = false, BeamArmM = 0 });
    private static readonly int Hold = Seen.Params.BeamHoldTicks;

    private static SB Of(SpaceData data, params SpaceStart[] ships) => Fight(data, 1, Empty, ships);
    private static void Steps(SB b, int n) { for (int k = 0; k < n; k++) b.Step(); }
    private static long Gap(SB b, int i, int j) => SB.Gap(b.Ships[i].Class, b.Ships[i].Motion, b.Ships[j].Class, b.Ships[j].Motion);
    private static SpaceStart Broken(SpaceStart s, SpaceSystem what, int hits) => s with { Hits = Enum.GetValues<SpaceSystem>().Select(x => x == what ? hits : 0).ToImmutableArray() };

    // m7-space-battle T220: a Rake that flies past an Edict is held after 3 s, stops as fast as it could brake by itself, is dragged nearer at 30 m/s and lies 1 km off in the end. It has kept its
    // order, turns its nose to where it wants, and flies nowhere
    [Fact]
    public void ItStopsAndDrags()
    {
        var b = Of(Seen, At("Edict", 0, 0, 0), At("Rake", -1500, 3450, 90) with { FullSpeed = true });
        b.Submit(SpaceOrder.Move(1, (6000 * M, 3400 * M)));
        b.Submit(SpaceOrder.Hold(0, 1));
        Steps(b, Hold - 1);
        Assert.Equal((1, false, (int?)null), (b.View(0).Ship(0)!.Beam!.Target, b.View(0).Ship(0)!.Beam!.Holds, b.View(1).Ship(1)!.HeldBy));
        long fast = b.Ships[1].Motion.Speed;
        Assert.True(fast > b.Ships[1].Class.TopSpeed / 2);
        b.Step();
        Assert.Equal((true, (int?)0), (b.View(0).Ship(0)!.Beam!.Holds, b.View(1).Ship(1)!.HeldBy));
        Assert.Null(b.View(1).Ship(1)!.Plan);
        int brakes = (int)(fast / b.Ships[1].Class.Push) + 2;
        Steps(b, brakes + (int)(30 * 100_000 / b.Ships[1].Class.Push) + 1);
        Assert.InRange(b.Ships[1].Motion.Speed, 30 * 100_000 - 2, 30 * 100_000);
        long gap = Gap(b, 0, 1);
        for (int k = 0; k < 900; k++)
        {
            b.Step();
            Assert.True(b.Ships[1].Motion.Speed <= 30 * 100_000);
            if (Gap(b, 0, 1) > 1100 * M) Assert.InRange(b.Ships[1].Motion.Speed, 30 * 100_000 - 2, 30 * 100_000);
        }
        Assert.True(gap > 1200 * M, $"{gap / M}");
        Assert.InRange(Gap(b, 0, 1), 700 * M, 1000 * M);
        Assert.Equal(0, b.Ships[1].Motion.Speed);
        Assert.Equal(SpaceOrderKind.Move, b.Ships[1].CurrentOrder!.Kind);
        var told = b.DrainEvents().OfType<BeamChanged>().ToList();
        Assert.Equal(new[] { (1, BeamStep.Reaches), (Hold, BeamStep.Holds) }, told.Select(e => (e.Tick, e.What)));
        // free again it goes on with its order
        b.Submit(SpaceOrder.Stop(0));
        Steps(b, 2);
        Assert.Equal(-1, b.Ships[1].CaughtBy);
        Assert.Equal((BeamStep.Lost, BeamBlock.Order), b.DrainEvents().OfType<BeamChanged>().Select(e => (e.What, e.Why)).Single());
        Steps(b, 1200);
        Assert.True(Away(b.Ships[1].Motion, 6000 * M, 3400 * M) < 100 * M);
    }

    // m7-space-battle T221: a held ship turns its strong side to the enemy and fires, and its shield and hull suffer as those of any other
    [Fact]
    public void ItTurnsAndFires()
    {
        var b = Of(SpaceSpecials.With(p => p with { Fog = false, DamagePercent = 5 }), At("Edict", 0, 0, 0), At("Rake", 0, 3600, 0));
        b.Submit(SpaceOrder.Hold(0, 1));
        b.Submit(SpaceOrder.Attack(1, 0));
        Steps(b, 700);
        Assert.Equal(0, b.Ships[1].CaughtBy);
        Assert.True(b.Ships[1].Class.SideOn && Math.Abs(Off(b.Ships[1].Motion.H, 180 * Deg) - 90 * Deg) < 10 * Deg); // its flank
        var fired = b.DrainEvents().OfType<TurnFired>().ToList();
        Assert.Contains(fired, e => e.Ship == 1 && e.Tick > 200);
        Assert.Contains(fired, e => e.Ship == 0 && e.Tick > 200);
    }

    // m7-space-battle T222: it lets go when a rock comes between, when the target gets out of reach, when either ship dies and when its projector breaks; and it says why (its own shield: T282)
    [Theory]
    [InlineData(BeamBlock.Rock)]
    [InlineData(BeamBlock.Reach)]
    [InlineData(BeamBlock.Gone)]
    [InlineData(BeamBlock.Broken)]
    public void ItLetsGo(BeamBlock why)
    {
        var scene = why == BeamBlock.Rock ? Empty with { Rocks = ImmutableArray.Create(new SpaceShape(1, "small", ImmutableArray.Create(new Circle(0, 0, 300 * M)))) } : Empty;
        var b = Fight(Seen, 1, scene, why == BeamBlock.Rock ? Beside(scene) : new[] { At("Edict", 0, 0, 0), At("Rake", 0, 3600, 0) });
        b.Submit(SpaceOrder.Hold(0, 1));
        Steps(b, Hold + 20);
        Assert.Equal(0, b.Ships[1].CaughtBy);
        b.DrainEvents();
        if (why == BeamBlock.Broken) b.Ships[0].Systems[(int)SpaceSystem.HoldBeam] = SpaceDamage.Broken;
        if (why == BeamBlock.Gone) b.Ships[1].Gone = true;
        var (x, y) = why == BeamBlock.Rock ? Behind(scene) : (0, 7400);
        if (why is BeamBlock.Reach or BeamBlock.Rock) Put(b.Ships[1], x, y);
        b.Step();
        Assert.Equal((BeamStep.Lost, why), b.DrainEvents().OfType<BeamChanged>().Select(e => (e.What, e.Why)).First());
        Assert.Equal(-1, b.Ships[1].CaughtBy);
        Assert.Equal(why is BeamBlock.Reach or BeamBlock.Rock ? why : BeamBlock.None, why == BeamBlock.Broken ? BeamBlock.None : b.View(0).Ship(0)!.Beam!.Why is var now && why == BeamBlock.Gone ? BeamBlock.None : now);
    }

    // m7-space-battle T282: the beam draws on the shield of its ship: when that is down it lets go and says why, the held ship flies on, and the beam takes hold again when the shield is back to a
    // tenth. Before that the preview says what is in the way. With the number at 0 it does without
    [Theory]
    [InlineData(10)]
    [InlineData(0)]
    public void ItDrawsOnTheShield(int percent)
    {
        var data = SpaceSpecials.With(p => p with { Guns = false, Fog = false, BeamShieldPercent = percent });
        var b = Of(data, At("Barricade", 0, 0, 0), At("Mandate", 0, 5000, 0));
        var holder = b.Ships[0];
        b.Submit(SpaceOrder.Hold(0, 1));
        b.Submit(SpaceOrder.Move(1, (0, 7000 * M)));
        Steps(b, Hold + 20);
        Assert.Equal(0, b.Ships[1].CaughtBy);
        b.DrainEvents();
        holder.Shield = 0;
        b.Step();
        if (percent == 0) { Assert.Equal(0, b.Ships[1].CaughtBy); return; }
        Assert.Equal((BeamStep.Lost, BeamBlock.Shield), b.DrainEvents().OfType<BeamChanged>().Select(e => (e.What, e.Why)).Single());
        Assert.Equal((-1, BeamBlock.Shield), (b.Ships[1].CaughtBy, b.View(holder.Side).Ship(0)!.Beam!.Why));
        Assert.Equal((-1, BeamBlock.Shield), (b.Preview(SpaceOrder.Hold(0, 1))!.Holds!.HeldAt, b.Preview(SpaceOrder.Hold(0, 1))!.Holds!.Why));
        holder.Shield = holder.Class.ShieldMilli * 9 / 100;
        Steps(b, 50);
        Assert.True(holder.BeamTarget < 0 && b.Ships[1].Motion.Speed > 0);
        holder.Shield = holder.Class.ShieldMilli / 10;
        Steps(b, Hold);
        Assert.Equal(0, b.Ships[1].CaughtBy);
    }

    // m7-space-battle T284: the computer's Barricade fights the Decree beside it; the Mandate further off turns away to leave: within a second it goes for that one, holds it and keeps it for as long as the Mandate wants
    // to go, whatever else is near. Without the special powers it leaves it alone
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheComputerHoldsWhoeverLeaves(bool powers)
    {
        var b = Of(Seen, At("Barricade", 0, 0, 0), At("Decree", 2600, 2600, 270), At("Mandate", -1500, 4900, 0));
        var admiral = new ComputerAdmiral(b.Ships[0].Side, Seen.Admirals[(int)AdmiralGrade.Normal] with { Specials = powers }, 1);
        void Lead(int n, Action each) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in admiral.Think(b.View(b.Ships[0].Side))) b.Submit(o); each(); } }
        Lead(100, () => { });
        b.Submit(SpaceOrder.Attack(0, 1));
        Lead(10, () => { });
        b.Submit(SpaceOrder.Retreat(2));
        int told = -1, held = 0;
        Lead(300, () =>
        {
            bool on = b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack, Manner: AttackManner.Hold, Target: 2 };
            if (on && told < 0) told = b.Tick;
            if (told >= 0 && powers) Assert.True(on, $"{b.Tick}: {b.Ships[0].CurrentOrder}");
            if (b.Ships[2].CaughtBy == 0) held++;
        });
        if (!powers) { Assert.Equal(0, held); return; }
        Assert.InRange(told, 111, 125);
        Assert.True(held > 100, $"held {held}");
        Assert.Equal(ShipFate.OnField, b.Ships[2].Fate);
    }

    // m7-space-battle T288: a Mandate's guns reach 3.3 km and a Barricade's 4.7: its beam holds the Mandate 250 m beyond that reach, pulled there from further off and pushed there from nearer, and from then on the Mandate
    // fires no big gun at it, and it does. A Shiv reaches further than any beam, and whoever wants to leave is not held at arm's length: those are dragged in to 1 km as before
    [Theory]
    [InlineData("Barricade", "Mandate", 4300, false)]
    [InlineData("Barricade", "Mandate", 2600, false)]
    [InlineData("Barricade", "Mandate", 3000, true)]
    [InlineData("Edict", "Shiv", 3800, false)]
    public void ItHoldsAtArmsLength(string who, string whom, int metres, bool leaves)
    {
        var data = SpaceSpecials.With(p => p with { Fog = false, DamagePercent = 1 });
        var b = Of(data, At(who, 0, -1000, 0), At(whom, 0, -1000 + metres + (data[who].LengthMm + data[whom].LengthMm) / 2 / (int)M, 180));
        long arm = SB.Arm(data[who], data[whom], data.Params);
        Assert.Equal(whom == "Shiv" ? 0 : data[whom].LongReachMm + 250 * M, arm);
        b.Submit(SpaceOrder.Hold(0, 1));
        b.Submit(leaves ? SpaceOrder.Retreat(1) : SpaceOrder.Attack(1, 0));
        Steps(b, 1300);
        Assert.Equal(0, b.Ships[1].CaughtBy);
        b.DrainEvents();
        for (int k = 0; k < 600; k++)
        {
            b.Step();
            Assert.InRange(Gap(b, 0, 1), arm > 0 && !leaves ? arm - 249 * M : 300 * M, arm > 0 && !leaves ? arm + 210 * M : 1100 * M);
        }
        var big = b.DrainEvents().OfType<TurnFired>().Where(e => e.Gun == GunKind.Heavy).ToList();
        Assert.Contains(big, e => e.Ship == 0);
        Assert.Equal(arm > 0 && !leaves, !big.Exists(e => e.Ship == 1));
    }

    // m7-space-battle T289: in a fight the computer takes hold of whom it outreaches (a Barricade of a Mandate, an Edict of a Rake), and never of a Homeward, whose guns reach nearly as far as its beam: that one it only shoots at
    [Theory]
    [InlineData("Barricade", "Mandate", true)]
    [InlineData("Edict", "Rake", true)]
    [InlineData("Edict", "Homeward", false)]
    public void TheComputerHoldsWhomItOutreaches(string who, string whom, bool holds)
    {
        var data = SpaceSpecials.With(p => p with { Fog = false, DamagePercent = 1 });
        var b = Of(data, At(who, 0, -1000, 0), At(whom, 0, 3800, 180));
        var admiral = new ComputerAdmiral(b.Ships[0].Side, AdmiralGrade.Normal, 1);
        b.Submit(SpaceOrder.Stop(1));
        int caught = 0, attacks = 0;
        for (int k = 0; k < 600; k++)
        {
            b.Step();
            foreach (var o in admiral.Think(b.View(b.Ships[0].Side))) b.Submit(o);
            if (b.Ships[1].CaughtBy == 0) caught++;
            if (b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack } a) { attacks++; Assert.Equal(holds ? AttackManner.Hold : AttackManner.Close, a.Manner); }
        }
        Assert.True(attacks > 200, $"{attacks}");
        Assert.True(holds ? caught > 100 : caught == 0, $"{caught}");
    }

    /// <summary>The rock lies between the two places; the first pair is beside it.</summary>
    private static SpaceStart[] Beside(SpaceScene scene)
    {
        var (x, y, r) = Rock(scene);
        return new[] { At("Edict", x, y - r - 1700, 90), At("Rake", x + r + 1700, y - r - 600, 0) };
    }
    private static (long X, long Y) Behind(SpaceScene scene) => Rock(scene) is var (x, y, r) ? (x, y + r + 500) : default;
    private static (long X, long Y, long R) Rock(SpaceScene scene) => scene.RockCircles.MaxBy(c => c.R) is var c ? (c.X / M, c.Y / M, c.R / M) : default;

    // m7-space-battle T223: a ship whose count runs at the edge does not get away: the count stands still, and goes on when it is free and still there; dragged off the edge it has to begin anew
    [Theory]
    [InlineData(60)]
    [InlineData(400)]
    public void TheCountStandsStill(int held)
    {
        var b = Of(Seen, At("Barricade", 0, -4900, 180), At("Writ", 0, -7300, 180));
        b.Submit(SpaceOrder.Retreat(1));
        b.Submit(SpaceOrder.Stop(0));
        for (int k = 0; k < 300 && b.View(null).Ship(1)!.JumpLeft < 0; k++) b.Step();
        b.Submit(SpaceOrder.Hold(0, 1));
        Steps(b, Hold);
        var v = b.View(0).Ship(1)!;
        Assert.Equal((JumpHold.Beam, -1, (int?)0), (v.JumpHeld, v.LeavesAt, v.HeldBy));
        int left = v.JumpLeft;
        Assert.InRange(left, 1, Seen.Params.JumpTicks);
        Steps(b, held);
        Assert.Equal(left, b.View(0).Ship(1)!.JumpLeft);
        bool there = SpaceMath.Length(b.Ships[1].Motion.Xmm, b.Ships[1].Motion.Ymm) >= b.Scene.RadiusMm - Seen.Params.EdgeM * M;
        Assert.Equal(held < 100, there);
        b.Submit(SpaceOrder.Stop(0));
        int at = b.Tick;
        while (!b.Ships[1].Gone && b.Tick < at + 600) b.Step();
        Assert.Equal(ShipFate.Left, b.Ships[1].Fate);
        if (there) Assert.Equal(at + left, b.Tick); else Assert.True(b.Tick > at + Seen.Params.JumpTicks);
    }

    // m7-pursuit C12, m7-space-battle T223: the same for a ship that flies on along the edge because its drive is hot: dragged off the edge it does not count down where it is let go, it flies back to the edge first
    [Theory]
    [InlineData(900)]
    [InlineData(2000)]
    public void TheHotDriveDoesNotCountInTheMiddle(int held)
    {
        const int Hot = 900;
        var data = SpaceSpecials.With(p => p with { Guns = false, Fog = false, BeamArmM = 0, HotDriveTicks = Hot });
        var b = Fight(data, 1, Empty with { HotSide = 0 }, At("Barricade", 0, -4900, 180), At("Writ", 0, -7300, 180));
        var s = b.Ships[1];
        bool There() => SpaceMath.Length(s.Motion.Xmm, s.Motion.Ymm) >= b.Scene.RadiusMm - data.Params.EdgeM * M;
        b.Submit(SpaceOrder.Retreat(1));
        b.Submit(SpaceOrder.Stop(0));
        for (int k = 0; k < 300 && !There(); k++) b.Step();
        Steps(b, 20);
        Assert.True(There());
        b.Submit(SpaceOrder.Hold(0, 1));
        Steps(b, held);
        Assert.True(b.Tick > Hot && !There() && b.View(0).Ship(1)!.HeldBy == 0);
        b.Submit(SpaceOrder.Stop(0));
        int free = b.Tick;
        while (!s.Gone && b.Tick < free + 1200)
        {
            if (b.View(0).Ship(1)!.JumpLeft >= 0) Assert.True(There(), $"it counts down {free} + {b.Tick - free} ticks, off the edge");
            b.Step();
        }
        Assert.Equal(ShipFate.Left, s.Fate);
        Assert.True(b.Tick > free + data.Params.JumpTicks, $"gone {b.Tick - free} ticks after it was let go");
    }

    // m7-space-battle T224: a Barricade (1,607 m) can hold a Mandate (900 m), and with twice its own length as the limit an Edict (2,964 m) as well; with one and a half times it can not. A Rake has no beam; a broken one holds nobody; nor a friend, nor what is not seen
    [Fact]
    public void WhoCanBeHeld()
    {
        var b = Of(SpaceSpecials.With(p => p with { Guns = false, BeamSizePercent = 150 }), At("Mandate", 0, 0, 0), At("Edict", 4000, 0, 0), At("Barricade", 0, 3000, 0), At("Rake", 2000, 3000, 0), Broken(At("Barricade", -2000, 3000, 0), SpaceSystem.HoldBeam, 4), At("Writ", 0, -7000, 0));
        string? Why(int s, int t) => b.WhyNot(SpaceOrder.Hold(s, t));
        Assert.Equal((null, "size", "nobeam", "broken", "friend", "unseen", null), (Why(2, 0), Why(2, 1), Why(3, 0), Why(4, 0), Why(2, 3), Why(2, 5), Why(1, 2)));
        Assert.Null(b.Preview(SpaceOrder.Hold(2, 1)));
        Assert.Null(Of(Foggy, At("Edict", 0, 0, 0), At("Barricade", 0, 3000, 0)).WhyNot(SpaceOrder.Hold(1, 0)));
        Assert.Null(b.View(0).Ship(2)!.Beam); // an enemy's beam that is off is not told
        Assert.Equal(new BeamView(-1, 0, BeamBlock.None), b.View(1).Ship(2)!.Beam);
        // its guns have nothing to do with it
        b = Of(Seen, At("Mandate", 0, 0, 0), Broken(At("Barricade", 0, 3000, 0), SpaceSystem.Weapons, 4));
        Assert.Equal((null, "guns"), (b.WhyNot(SpaceOrder.Hold(1, 0)), b.WhyNot(SpaceOrder.Attack(1, 0))));
    }

    // m7-space-battle T225: the preview says when the target will be held: at once when it is near, else on the way shown, right to the second for one that lies still; and what is in the way when it will not be
    [Theory]
    [InlineData(3600)]
    [InlineData(6500)]
    public void WhatThePlayerIsTold(int metres)
    {
        var b = Of(Seen, At("Edict", 0, 0, 0), At("Rake", 0, metres, 90));
        b.Submit(SpaceOrder.Stop(1));
        var o = SpaceOrder.Hold(0, 1);
        var p = b.Preview(o);
        for (int k = 0; k < 40 && p!.Searching; k++) p = b.Preview(o, p);
        var holds = p!.Holds!;
        Assert.Equal((BeamBlock.None, Hold - 1), (holds.Why, holds.HeldAt - holds.InReachAt));
        b.Submit(o with { Shown = p });
        while (b.Ships[1].CaughtBy < 0 && b.Tick < 2000) { b.Step(); if (metres > 6000 && b.Tick == 5) Assert.Equal(BeamBlock.Reach, b.View(0).Ship(0)!.Beam!.Why); }
        Assert.InRange(b.Tick - holds.HeldAt, -20, 20);
        p = b.Preview(o);
        Assert.Equal(b.Tick, p!.Holds!.HeldAt);
        // whoever is held is told that the way shown has to wait
        Assert.True(b.Preview(SpaceOrder.Move(1, (5000 * M, 0)))!.Caught);
    }

    // m7-space-battle T226: from afar it closes in, holds, and stays so near that it does not let go again, whether the target lies still or runs from a start; a Barricade does so with a Mandate as well
    [Theory]
    [InlineData("Edict", "Barricade", false)]
    [InlineData("Edict", "Rake", false)]
    [InlineData("Barricade", "Mandate", false)]
    [InlineData("Barricade", "Mandate", true)]
    public void ItKeepsHold(string who, string whom, bool runs)
    {
        var b = Of(Seen, At(who, 0, -3500, 0), At(whom, 0, 2500, 0));
        b.Submit(SpaceOrder.Hold(0, 1));
        b.Submit(runs ? SpaceOrder.Move(1, (0, 6500 * M)) : SpaceOrder.Stop(1));
        int free = 0;
        for (int k = 0; k < 3000; k++) { b.Step(); if (b.Ships[1].CaughtBy < 0) free = k; }
        Assert.InRange(free, 1, 1500);
        Assert.Equal(1, b.DrainEvents().OfType<BeamChanged>().Count(e => e.What == BeamStep.Holds));
        Assert.InRange(Gap(b, 0, 1), 200 * M, 3000 * M);
    }

    // m7-space-battle T227: who holds and who is held are seen by both sides, in gas as well; an escort of the held ship and a bigger friend behind it do not run into it, and one whose engines are out is stopped too
    [Fact]
    public void ItIsSeenAndNobodyRunsIntoIt()
    {
        var b = Of(Foggy, At("Edict", 0, 0, 0), Broken(At("Rake", 0, 2400, 90) with { FullSpeed = true }, SpaceSystem.Engines, 4), At("Barricade", -3000, 3400, 90), At("Wasp", 1500, 4900, 90) with { Escorts = 1 });
        b.Submit(SpaceOrder.Hold(0, 1));
        b.Submit(SpaceOrder.Move(2, (6000 * M, 3400 * M)));
        Steps(b, Hold + 200);
        Assert.Equal((0, 0L), (b.Ships[1].CaughtBy, b.Ships[1].Motion.Speed > 30 * 100_000 ? 1L : 0L));
        Assert.NotNull(b.View(1).Ship(0));
        Assert.Equal(0, b.View(1).Ship(1)!.HeldBy);
        for (int k = 0; k < 2000; k++)
        {
            b.Step();
            for (int i = 0; i < 4; i++) for (int j = 0; j < i; j++) Assert.True(Away(b.Ships[i].Motion, b.Ships[j].Motion) >= Room(b.Ships[i], b.Ships[j]) - 2);
        }
        Assert.True(Away(b.Ships[2].Motion, 6000 * M, 3400 * M) < 200 * M);
    }

    // m7-space-battle T228: a battle with beams is written down and fought again to the last millimetre, orders given with their preview included
    [Fact]
    public void ItIsFoughtAgain()
    {
        var data = SpaceSpecials.With(p => p with { StartLeastM = 100_000 }); // as far apart as the place has them
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(design, "shallows"), SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Barricade", "Rake"), 0, 1, data), data, 5, true);
        // the enemy is not in sight yet
        b.Submit(SpaceOrder.Move(0, (b.Ships[2].Motion.Xmm, b.Ships[2].Motion.Ymm)));
        b.Submit(SpaceOrder.Move(2, (b.Ships[0].Motion.Xmm, b.Ships[0].Motion.Ymm)));
        while (b.View(1).Ship(0) == null && b.Tick < 1500) b.Step();
        var p = b.Preview(SpaceOrder.Hold(2, 0));
        for (int k = 0; k < 10; k++) p = b.Preview(SpaceOrder.Hold(2, 0), p);
        b.Submit(SpaceOrder.Hold(2, 0) with { Shown = p });
        Steps(b, 1500);
        Assert.Contains(b.Log!.Lines, l => l.Contains("\"beam\"") && l.Contains("\"holds\""));
        Assert.Contains(b.Log!.Lines, l => l.Contains("\"manner\":\"hold\""));
        var again = SpaceRecord.Of(b.Record.Lines());
        var c = again.Again(design, data);
        Assert.Null(again.PartsAt);
        Assert.Equal(b.StateHash(), c.StateHash());
    }
}
