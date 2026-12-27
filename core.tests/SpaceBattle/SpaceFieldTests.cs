using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The interdiction field of the Subpoena and the Snare. rule: m7-space-battle §21 (77-ground-and-specials part B)</summary>
public class SpaceFieldTests
{
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false });
    private static readonly SpaceData Seen = SpaceSpecials.With(p => p with { Guns = false, Fog = false });

    private static SB Of(SpaceData data, params SpaceStart[] ships) => Fight(data, 1, Empty, ships);
    private static void Steps(SB b, int n) { for (int k = 0; k < n; k++) b.Step(); }
    /// <summary>Steps until this ship's count runs.</summary>
    private static void ToCount(SB b, int ship) { for (int k = 0; k < 600 && b.View(null).Ship(ship)!.JumpLeft < 0; k++) b.Step(); Assert.True(b.View(null).Ship(ship)!.JumpLeft > 0); }

    // m7-space-battle T210: a Snare at the other end of the field: 5 s after it is switched on the count of a Writ at the edge stands still, and goes on where it was when the field is off again
    [Fact]
    public void TheCountStandsStill()
    {
        var b = Of(Foggy, At("Writ", 0, -7000, 180), At("Snare", 0, 7000, 180));
        b.Submit(SpaceOrder.Retreat(0));
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off)); // a drive that counts down is seen from everywhere: by itself the field would go on now
        ToCount(b, 0);
        Steps(b, 20);
        int left = b.View(0).Ship(0)!.JumpLeft;
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        Steps(b, Foggy.Params.FieldBuildTicks);
        Assert.Equal((left - Foggy.Params.FieldBuildTicks + 1, JumpHold.Field, -1), (b.View(0).Ship(0)!.JumpLeft, b.View(0).Ship(0)!.JumpHeld, b.View(0).Ship(0)!.LeavesAt));
        Assert.True(b.View(1).Ship(1)!.Field!.Holds);
        Steps(b, 500);
        Assert.Equal(left - Foggy.Params.FieldBuildTicks + 1, b.View(0).Ship(0)!.JumpLeft);
        Assert.False(b.Ships[0].Gone);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        int at = b.Tick;
        while (!b.Ships[0].Gone && b.Tick < at + 300) b.Step();
        Assert.Equal((ShipFate.Left, at + left - Foggy.Params.FieldBuildTicks + 1), (b.Ships[0].Fate, b.Tick));
        var all = b.DrainEvents();
        Assert.Equal(new[] { JumpHold.Field, JumpHold.None }, all.OfType<JumpStopped>().Select(e => e.Why));
        Assert.Equal(new[] { true, false }, all.OfType<FieldChanged>().Select(e => e.On));
        Assert.Equal(new[] { true, false }, all.OfType<SideTrapped>().Select(e => e.On));
    }

    // m7-space-battle T211: no count begins while the field is there: the ship is held at the edge, flies on along it (T297), never lies still for more than 6 s, never leaves the strip at the edge, and leaves 15 s after the field
    // has fallen, not a tick sooner or later. The Snare's own friends come and go. Rewritten: until 2026-12-26 the ship had to lie there in one place; the Admiral's order ended that rule
    [Fact]
    public void NoCountBegins()
    {
        var b = Of(Foggy, At("Writ", 0, -6000, 180), At("Snare", 0, 7000, 180), At("Wasp", 6000, 0, 90));
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        Steps(b, Foggy.Params.FieldBuildTicks);
        b.Submit(SpaceOrder.Retreat(0)); b.Submit(SpaceOrder.Retreat(2));
        int still = 0, held = 0;
        for (int k = 1; k <= 1200; k++)
        {
            b.Step(); if (k == 600) Assert.Equal((ShipFate.OnField, ShipFate.Left), (b.Ships[0].Fate, b.Ships[2].Fate)); var m = b.Ships[0].Motion; long far = SpaceMath.Length(m.Xmm, m.Ymm);
            if (b.View(null).Ship(0)!.JumpHeld != JumpHold.Field) { Assert.Equal(0, held); continue; } // on its way to the edge; once held it stays held
            held++; still = m.Speed * 20 < Flight.TopSpeed(b.Ships[0].Class, 0) ? still + 1 : 0;
            Assert.True(still <= 60, $"it has lain still for {still} ticks at {b.Tick}");
            Assert.InRange(far, b.Scene.RadiusMm - Foggy.Params.EdgeM * 1000L, b.Scene.RadiusMm);
        }
        Assert.True(held > 600, $"held for {held} ticks only");
        var v = b.View(0).Ship(0)!;
        Assert.Equal((JumpHold.Field, Foggy.Params.JumpTicks), (v.JumpHeld, v.JumpLeft));
        Assert.True(v.Motion.Speed * 2 > Flight.TopSpeed(v.Class, 0));
        Assert.DoesNotContain(b.DrainEvents(), e => e is ShipJumps { Ship: 0 });
        b.SetEngineHits(1, 0);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        int at = b.Tick;
        while (!b.Ships[0].Gone && b.Tick < at + 300) b.Step();
        Assert.Equal(at + 1 + Foggy.Params.JumpTicks, b.Tick);
    }

    // m7-space-battle T297: nobody on Retreat waits to be shot. Held by a field at the edge a ship of any size flies on along it, first to the side where the enemy's guns are not, never lies still for half a minute, makes a third
    // of its top speed over eight minutes, and is gone 15 s after the field, wherever its run has brought it
    [Theory, InlineData("Wasp"), InlineData("Decree"), InlineData("Mandate"), InlineData("Edict")]
    public void HeldItRunsAlongTheEdge(string name)
    {
        var held = SpaceSpecials.With(p => p with { Guns = false, FieldOutrunTicks = 0 }); // for as long as it takes, though nobody hits it (T298)
        bool hand = Foggy[name].Side == 0; const int Far = 5850; int nose = 180;
        var b = Of(held, At(name, 0, -Far, nose), At(hand ? "Snare" : "Subpoena", 0, Far, 180), At(hand ? "Rake" : "Decree", 2500, -Far + 1000, 270));
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On)); b.Submit(SpaceOrder.Retreat(0));
        while (b.View(null).Ship(0)!.JumpHeld != JumpHold.Field) { b.Step(); Assert.True(b.Tick < 600); }
        int still = 0; long flown = 0; var s = b.Ships[0]; const int Runs = 4800;
        for (int k = 0; k < Runs; k++)
        {
            b.Step(); flown += s.Motion.Speed; still = s.Motion.Speed * 20 < Flight.TopSpeed(s.Class, 0) ? still + 1 : 0;
            Assert.True(still < 300, $"it has lain still for {still} ticks at {b.Tick}");
            Assert.Equal(JumpHold.Field, b.View(null).Ship(0)!.JumpHeld);
            if (k == 600) Assert.True(s.Motion.Xmm < 0, $"it went to where the guns are, {s.Motion.Xmm / 1000} m");
        }
        Assert.InRange(flown / Runs, Flight.TopSpeed(s.Class, 0) / 3, Flight.TopSpeed(s.Class, 0)); // the Edict 56 of 100, the others over 90: a long one is never up to speed before it has to bend
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        int at = b.Tick;
        while (!s.Gone && b.Tick < at + 300) b.Step();
        Assert.Equal((ShipFate.Left, at + 1 + Foggy.Params.JumpTicks), (s.Fate, b.Tick));
    }

    // m7-space-battle T298: a field does not hold for ever a side that runs and is never hit. 90 s after the last one was held at the edge or hit the field lets them all go, both sides are told, and they are gone 15 s later. A hit
    // begins the 90 s anew; and as long as one of them fights on, or is on its way, nobody is let go
    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true)]
    public void WhoIsNeverCaughtGetsAway(bool hit, bool friend)
    {
        int lets = Foggy.Params.FieldOutrunTicks, jumps = Foggy.Params.JumpTicks; Assert.Equal(900, lets);
        var ships = new List<SpaceStart> { At("Wasp", 0, -5850, 180), At("Subpoena", 0, 5850, 180) }; if (friend) ships.Add(At("Rake", 5000, 0, 90));
        var b = Of(Foggy, ships.ToArray());
        bool hand = b.Ships[1].Side == 0; // whose field it is
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On)); b.Submit(SpaceOrder.Retreat(0));
        while (b.Ships[0].JumpHeld != JumpHold.Field) { b.Step(); Assert.True(b.Tick < 600); }
        int from = b.Tick;
        if (hit) { Steps(b, 500); from = b.Tick; b.Ships[0].LastHit = from; }
        b.DrainEvents();
        int told = -1;
        while (!b.Ships[0].Gone && b.Tick < from + 3 * lets)
        {
            b.Step(); var (runs, hunts, all) = (b.View(0), b.View(1), b.View(null)); if (hand) (runs, hunts) = (hunts, runs);
            Assert.Equal((runs.FreeAt, -1, -1, -1), (hunts.LetsGoAt, runs.LetsGoAt, hunts.FreeAt, all.FreeAt)); // each is told his half of it, and both the same tick
            if (runs.FreeAt >= 0 && told < 0) told = b.Tick;
            if (told >= 0 && b.Tick < told + 300) Assert.Equal(told + 300, runs.FreeAt);
        }
        if (friend) { Assert.Equal((false, -1), (b.Ships[0].Gone, told)); return; }
        Assert.InRange(told, from + lets - 300, from + lets - 298);
        Assert.InRange(b.Tick, from + lets + jumps, from + lets + jumps + 3);
        Assert.Equal(ShipFate.Left, b.Ships[0].Fate);
        Assert.Equal(new[] { new { On = false, Outrun = true } }, b.DrainEvents().OfType<SideTrapped>().Select(e => new { e.On, e.Outrun }));
    }

    // m7-space-battle T212: by itself it goes on when an enemy in sight is told to leave, and off 30 s after that one has changed its mind. Switched off it stays off; an enemy out of sight does nothing
    [Theory]
    [InlineData(FieldSwitch.Self, true, true)]
    [InlineData(FieldSwitch.Off, true, false)]
    [InlineData(FieldSwitch.Self, false, false)]
    public void ByItself(FieldSwitch to, bool sees, bool on)
    {
        var b = Of(sees ? Seen : Foggy, At("Writ", 0, -4000, 180), At("Snare", 0, 6000, 180));
        if (to != FieldSwitch.Self) b.Submit(SpaceOrder.Field(1, to));
        Steps(b, 10);
        Assert.Equal(0, b.View(1).Ship(1)!.Field!.Power);
        b.Submit(SpaceOrder.Retreat(0));
        Steps(b, 60);
        Assert.Equal(on, b.View(1).Ship(1)!.Field!.Holds);
        Assert.Equal(on, b.View(0).Trapped != null);
        Assert.Equal(to, b.View(1).Ship(1)!.Field!.Switch);
        b.Submit(SpaceOrder.Stop(0));
        Steps(b, Seen.Params.FieldStaysTicks - 5);
        Assert.Equal(on, b.View(1).Ship(1)!.Field!.Holds);
        Steps(b, 10);
        Assert.False(b.View(1).Ship(1)!.Field!.Holds);
    }

    // m7-space-battle T296: by itself it also holds from the tick in which a ship that the enemy must bring home could jump, seen or not, and goes on holding; before that it is dark. Switched off it stays off
    [Theory]
    [InlineData(FieldSwitch.Self, true)]
    [InlineData(FieldSwitch.Off, false)]
    public void ByItselfItKeepsWhoMustGetHome(FieldSwitch to, bool on)
    {
        const int Ready = 400;
        var b = SB.Create(Empty with { Ships = ImmutableArray.Create(At("Subpoena", 0, -6000, 0), At("Homeward", 0, 6000, 0), At("Wasp", 1500, 6000, 0)), Task = new SpaceTask(SpaceTaskKind.Escort, 1, ImmutableArray.Create(1), Ready) }, Foggy, 1, true, true);
        b.Submit(SpaceOrder.Field(0, to));
        Steps(b, Ready - Foggy.Params.FieldBuildTicks - 1);
        Assert.Equal((false, 0), (b.View(0).Ships.Any(s => s.Side == 1), b.View(0).Ship(0)!.Field!.Power));
        Steps(b, Foggy.Params.FieldBuildTicks + 1);
        Assert.Equal((on, on), (b.View(0).Ship(0)!.Field!.Holds, b.View(1).Trapped != null));
        Steps(b, 2 * Foggy.Params.FieldStaysTicks);
        Assert.Equal(on, b.View(0).Ship(0)!.Field!.Holds);
    }

    // m7-space-battle T286: a Decree is near the computer's Snare, and the Homeward too far off to help it: the Snare keeps its field off. When a Mandate turns away to leave it goes on all the same, and the Mandate is still
    // here three minutes later; when that one stays after all it goes off again
    [Fact]
    public void HuntedItStillHolds()
    {
        var b = Of(Seen, At("Mandate", 0, -4000, 180), At("Snare", 0, 3000, 0), At("Decree", 0, 200, 180), At("Homeward", 6500, 3000, 0));
        var admiral = new ComputerAdmiral(1, Seen.Admirals[(int)AdmiralGrade.Normal], 1);
        void Lead(int n) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in admiral.Think(b.View(1))) b.Submit(o); } }
        Lead(20);
        Assert.Equal((FieldSwitch.Off, 0), (b.View(1).Ship(1)!.Field!.Switch, b.View(1).Ship(1)!.Field!.Power));
        b.Submit(SpaceOrder.Retreat(0));
        for (int k = 0; k < 18; k++) { Lead(100); Assert.Equal((FieldSwitch.On, true), (b.View(1).Ship(1)!.Field!.Switch, b.View(1).Ship(1)!.Field!.Holds)); }
        Assert.Equal((ShipFate.OnField, JumpHold.Field), (b.Ships[0].Fate, b.Ships[0].JumpHeld));
        b.Submit(SpaceOrder.Stop(0));
        Lead(20);
        Assert.NotEqual(FieldSwitch.On, b.View(1).Ship(1)!.Field!.Switch);
    }

    // m7-space-battle T213: the side that is held learns one direction of eight and nothing else, and it is the right one; the number of the ship only while it sees it
    [Fact]
    public void WhereItComesFrom()
    {
        for (int k = 0; k < 8; k++)
        {
            int a = k * 45 * Deg;
            var b = Of(Foggy, At("Writ", 0, 0, 0), new SpaceStart("Snare", SpaceMath.Scale(6000 * M, SpaceMath.Sin(a)), SpaceMath.Scale(6000 * M, SpaceMath.Cos(a)), 0));
            Assert.Null(b.View(0).Trapped);
            b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
            Steps(b, Foggy.Params.FieldBuildTicks);
            Assert.Equal(new Trap(k, b.View(0).Ship(1) == null ? -1 : 1, 0, 0, b.Tick), b.View(0).Trapped);
            Assert.Null(b.View(1).Trapped);
        }
    }

    // m7-space-battle T214: with the field on the Snare is seen from half as far again as without; a Writ sees 5 km
    [Theory]
    [InlineData(4900, true, true)]
    [InlineData(6900, false, true)]
    [InlineData(8200, false, false)]
    public void ItIsSeenFromFurtherOff(int metres, bool off, bool on)
    {
        var b = Of(Foggy, At("Writ", 0, -4000, 0), At("Snare", 0, -4000 + metres, 90));
        Steps(b, 2);
        Assert.Equal(off, b.View(0).Ship(1) != null);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        Steps(b, 3);
        Assert.Equal(on, b.View(0).Ship(1) != null);
        if (on) Assert.InRange(b.View(0).Ship(1)!.Field!.Power, 1, 999);
        if (on) Assert.Null(b.View(0).Ship(1)!.Field!.Switch);
    }

    // m7-space-battle T215: the fourth hit on its gear ends the field, and so does its death; then the order is refused as broken. A ship without a generator: nofield
    [Fact]
    public void ItBreaks()
    {
        var hurt = At("Snare", 0, 6000, 180) with { Hits = ImmutableArray.Create(0, 0, 4, 0, 0) };
        var b = Of(Foggy, At("Writ", 0, -4000, 0), hurt);
        Assert.Equal(("broken", "nofield"), (b.WhyNot(SpaceOrder.Field(1, FieldSwitch.On)), b.WhyNot(SpaceOrder.Field(0, FieldSwitch.On))));
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        Steps(b, 100);
        Assert.Null(b.View(0).Trapped);
        Assert.Contains(b.DrainEvents(), e => e is OrderRefused { Why: "broken" });
        // it runs, and breaks
        b = Of(Foggy, At("Writ", 0, -4000, 0), hurt with { Hits = ImmutableArray.Create(0, 0, 3, 0, 0) });
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        Steps(b, 100);
        Assert.NotNull(b.View(0).Trapped);
        b.Ships[1].Systems[(int)SpaceSystem.HoldBeam]++;
        b.Step();
        Assert.Null(b.View(0).Trapped);
    }

    // m7-space-battle T216: a side that can hurt nobody any more does not get away while it is held; with the field off its 15 s run
    [Fact]
    public void NobodyGetsAwayFromIt()
    {
        var data = SpaceSpecials.With(p => p with { HelplessTicks = 150, NoFightTicks = 3000, Fog = false });
        var b = Of(data, At("Writ", 0, -7000, 0), At("Snare", 0, 7000, 0) with { Hits = ImmutableArray.Create(0, 0, 0, 4, 0) });
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = SpaceDamage.Broken;
        Steps(b, 600);
        Assert.Null(b.Result);
        Assert.Equal(0, b.View(0).Helpless);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        Steps(b, 160);
        Assert.Equal(SpaceEndReason.Helpless, b.Result?.Reason);
    }

    // m7-space-battle T216, QA-238: nor when the field comes on in the added time, while it is being shot to pieces: 10 s after the last hit it is still held here, and it has not got away
    [Fact]
    public void NobodyGetsAwayFromItInTheAddedTimeEither()
    {
        var data = SpaceSpecials.With(p => p with { HelplessTicks = 150, ShotToEndTicks = 100, HelplessMostTicks = 900, NoFightTicks = 3000, Fog = false });
        var b = Of(data, At("Writ", 0, -7000, 0), At("Snare", 0, 7000, 0) with { Hits = ImmutableArray.Create(0, 0, 0, 4, 0) });
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = SpaceDamage.Broken;
        for (int i = 0; i < 200; i++) { b.Ships[0].Hull = b.Ships[0].Class.HullMilli; if (i % 20 == 0) b.Ships[0].HullLost = 1000; b.Step(); }
        Assert.Null(b.Result); Assert.True(b.View(0).HelplessShot);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        for (int i = 0; i < 60; i++) { b.Ships[0].Hull = b.Ships[0].Class.HullMilli; if (i % 20 == 0) b.Ships[0].HullLost = 1000; b.Step(); }
        Assert.NotNull(b.View(0).Trapped);
        Steps(b, 400);
        Assert.True(b.Result == null, $"{b.Result?.Reason} at {b.Result?.Tick}, trapped {b.View(0).Trapped != null}");
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        Steps(b, 160);
        Assert.Equal(SpaceEndReason.Helpless, b.Result?.Reason);
    }

    // m7-space-battle T217: the preview says when it will hold, whom, and what it costs; that of a retreat says that the ship will not get away. The record keeps the switch
    [Fact]
    public void WhatThePlayerIsTold()
    {
        var b = Of(Seen, At("Writ", 0, -4000, 180), At("Snare", 0, 6000, 180));
        b.Submit(SpaceOrder.Retreat(0));
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        Steps(b, 5);
        var p = b.Preview(SpaceOrder.Field(1, FieldSwitch.On))!.Field!;
        Assert.Equal((b.Tick + Seen.Params.FieldBuildTicks, 150), (p.HoldsAt, p.SeenPercent));
        Assert.Equal(new[] { 0 }, p.Leaving);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        while (b.Tick < p.HoldsAt - 1) b.Step();
        Assert.Null(b.View(0).Trapped);
        b.Step();
        Assert.NotNull(b.View(0).Trapped);
        Assert.Equal(-1, b.Preview(SpaceOrder.Field(1, FieldSwitch.Off))!.Field!.HoldsAt);
        var way = b.Preview(SpaceOrder.Retreat(0));
        for (int k = 0; k < 40 && way!.Searching; k++) way = b.Preview(SpaceOrder.Retreat(0), way);
        Assert.Equal((-1, JumpHold.Field), (way!.LeavesAt, way.JumpHeld));
        Assert.Equal(2, b.Record.Lines().Count(l => l.StartsWith("order") && l.Contains(" Field 1") && (l.EndsWith("+On") || l.EndsWith("+Off"))));
        var read = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(b.Record.Lines(), read.Lines());
    }
}
