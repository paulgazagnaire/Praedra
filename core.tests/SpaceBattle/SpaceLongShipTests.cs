using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Ships that are longer than the clear space of 1,000 m: Edict 2,964 m, Barricade 1,607 m, Ark 1,424 m. rule: m7-space-battle §6.1</summary>
public class SpaceLongShipTests
{
    private static readonly SpaceData Data = SpaceSpecials.With();
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    /// <summary>Friends pass over and under one another, but where both lie at their places their hulls lie side by side.</summary>
    private static bool LieOver(SpaceShip a, SpaceShip b) => a.Side == b.Side && a.CurrentOrder is { Points.IsDefaultOrEmpty: false } && Lies(a) && Lies(b) && Air(a, b) < 0;
    /// <summary>Nobody nearer to anybody than the space the two keep.</summary>
    private static void NobodyInside(SB b)
    {
        for (int i = 0; i < b.Ships.Count; i++) for (int j = 0; j < i; j++)
            if (!b.Ships[i].Gone && !b.Ships[j].Gone) Assert.False(TooNear(b.Ships[i], b.Ships[j]) || LieOver(b.Ships[i], b.Ships[j]), $"{b.Tick}: {i} and {j} are {Away(b.Ships[i].Motion, b.Ships[j].Motion) / M} m apart, their hulls {Air(b.Ships[i], b.Ships[j]) / M} m");
    }

    // m7-space-battle T253: whole battles with an Edict, a Barricade and an Ark, led by the simple enemy on both sides: at no moment is a ship nearer to an enemy than half of both lengths, nor does the hull of a ship at its place lie over a friend's, and the battle ends
    [Theory]
    [InlineData("Edict,Mandate,Writ", "Barricade,Rake,Wasp,Wasp", 1)]
    [InlineData("Mandate,Mandate,Writ,Writ", "Barricade,Ark,Wasp", 2)]
    [InlineData("Edict,Writ,Writ", "Rake,Rake,Rake,Wasp", 3)]
    public void NobodyFliesThroughAHull(string hand, string collective, ulong seed)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Of(hand.Split(',')), SpaceFleet.Of(collective.Split(',')), 0, seed, Data);
        var b = SB.Create(scene, Data, seed, false);
        ISpaceCommander[] who = { new SimpleEnemy(), new SimpleEnemy() };
        while (b.Result == null && b.Tick < 9000)
        {
            if (b.Tick % 10 == 0) for (int side = 0; side < 2; side++) foreach (var o in who[side].Think(b.View(side))) b.Submit(o);
            b.Step();
            NobodyInside(b);
        }
        Assert.NotNull(b.Result);
    }

    // m7-space-battle T480: two big enemies pass one another hull beside hull: 100 to 400 m of air along the other one's flank, and not out of the straight way. A small ship keeps the kilometre
    [Theory]
    [InlineData("Ark", "Mandate", 600)]
    [InlineData("Ark", "Mandate", 400)]
    [InlineData("Barricade", "Edict", 900)]
    [InlineData("Barricade", "Edict", 700)]
    [InlineData("Rake", "Mandate", 500)]
    public void BigEnemiesPassHullBesideHull(string passes, string lies, int beside)
    {
        SB Past(string who) { var b = In(Open, new SpaceStart(who, beside * M, -4 * Km, 0), new SpaceStart(lies, 0, 0, 0)); b.Submit(SpaceOrder.Move(1, (0, 0)) with { Facing = 0 }); b.Submit(SpaceOrder.Move(0, (beside * M, 4 * Km))); return b; }
        long off = 0, near = long.MaxValue;
        var b = Past(passes);
        ToRest(b, 3000, () => { NobodyInside(b); off = Math.Max(off, Math.Abs(b.Ships[0].Motion.Xmm - beside * M)); near = Math.Min(near, Air(b.Ships[0], b.Ships[1])); });
        Assert.InRange(Away(b.Ships[0].Motion, beside * M, 4 * Km), 0, 25 * M);
        Assert.True(off < 50 * M && near > 100 * M && near < 400 * M, $"{off / M} m off the straight way, {near / M} m of air");
        b = Past("Wasp");
        ToRest(b, 3000, () => Assert.True(Away(b.Ships[0].Motion, b.Ships[1].Motion) >= Km));
    }

    // m7-space-battle T481: two big enemies that lie bow to bow, nearer than they may come, are not shut in by one another: each plans its way off the other one, never through it
    [Theory]
    [InlineData("Mandate", "Ark", 0)]
    [InlineData("Mandate", "Ark", 25)]
    [InlineData("Decree II", "Ark", -25)]
    public void BowToBowTheyLeaveOneAnother(string one, string other, int turned)
    {
        long half = (Sheet[one].LengthMm + Sheet[other].LengthMm) / 2;
        var b = In(Open, new SpaceStart(one, 0, 0, 0), new SpaceStart(other, 0, half + 25 * M, SpaceMath.Wrap((180L + turned) * Deg)));
        b.Submit(SpaceOrder.Move(0, (0, 5 * Km))); b.Submit(SpaceOrder.Move(1, (0, -5 * Km)));
        int still = 0, longest = 0;
        ToRest(b, 3000, () => longest = Math.Max(longest, still = b.Ships.Any(s => s.CurrentPlan == null && s.Motion.Speed == 0 && s.Motion.W == 0 && s.CurrentOrder is { } o && Away(s.Motion, o.Points[^1].X, o.Points[^1].Y) > 100 * M) ? still + 1 : 0));
        Assert.True(longest <= 50, $"one of them stands for {longest} ticks");
        Assert.InRange(Away(b.Ships[0].Motion, 0, 5 * Km), 0, 25 * M); Assert.InRange(Away(b.Ships[1].Motion, 0, -5 * Km), 0, 25 * M);
    }

    // m7-space-battle T254: an Edict lies across the way: a Mandate passes over it and gets there; a Writ that escorts it keeps a place outside its hull, and does not lie still for want of one
    [Fact]
    public void PastAnEdict()
    {
        var b = Fight(SpaceSpecials.With(p => p with { Guns = false, Fog = false }), 1, Empty, At("Edict", 0, 0, 90), At("Mandate", 200, -5500, 0), At("Writ", -3000, -3000, 0));
        b.Submit(SpaceOrder.Stop(0));
        b.Submit(SpaceOrder.Move(1, (200 * M, 5500 * M)));
        b.Submit(SpaceOrder.Escort(2, 0));
        for (int k = 0; k < 2500; k++) { b.Step(); NobodyInside(b); }
        Assert.True(Away(b.Ships[1].Motion, 200 * M, 5500 * M) < 60 * M);
        Assert.True(Away(b.Ships[2].Motion, b.Ships[0].Motion) < 3500 * M);
    }
}
