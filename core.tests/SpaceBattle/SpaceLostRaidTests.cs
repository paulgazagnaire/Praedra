using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A raid that nobody ends: Night Shift on Hard ran into the 20 minutes. The guard ran round the edge, kept there by a field that lets go only when everybody runs, and the ship in its dock cannot. rule: m7-space-battle §21.8, §31.8</summary>
public class SpaceLostRaidTests
{
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false });

    private static SpaceTask Raid(params int[] docked) => new(SpaceTaskKind.Raid, 0, docked.ToImmutableArray(), 100_000_000, 50);

    // m7-space-battle T866: a Writ of the guard goes home, the raiders' Snare keeps it at the edge, and a Tender lies in its dock. That one cannot leave, so it keeps nobody here: 90 s after the Writ was held the field lets it go, and it is
    // gone 15 s later. A Decree that has no order to leave still keeps it here. And for the Tender alone no field has anybody to let go
    [Theory, InlineData("Writ", true), InlineData("Writ+Decree", false), InlineData("", false)]
    public void WhoLiesInItsDockKeepsNobodyHere(string free, bool lets)
    {
        var ships = ImmutableArray.CreateBuilder<SpaceStart>(); ships.Add(At("Tender", 0, 6900, 0)); ships.Add(At("Snare", 5850, 0, 90));
        if (free != "") ships.Add(At("Writ", 0, -5850, 180)); if (free.EndsWith("Decree", StringComparison.Ordinal)) ships.Add(At("Decree", -5000, 0, 270));
        var b = SB.Create(Empty with { Ships = ships.ToImmutable(), Task = Raid(0) }, Foggy, 1, true, true);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On)); if (free != "") b.Submit(SpaceOrder.Retreat(2));
        int held = -1;
        while (b.Tick < 3000 && (free == "" || !b.Ships[2].Gone)) { b.Step(); if (held < 0 && free != "" && b.Ships[2].JumpHeld == JumpHold.Field) held = b.Tick; }
        Assert.Equal(free != "", held > 0);
        Assert.Equal(lets, b.DrainEvents().OfType<SideTrapped>().Any(e => e.Outrun));
        if (lets) Assert.InRange(b.Tick - held, Foggy.Params.FieldOutrunTicks + Foggy.Params.JumpTicks, Foggy.Params.FieldOutrunTicks + Foggy.Params.JumpTicks + 3);
        else if (free != "") Assert.False(b.Ships[2].Gone);
    }
}
