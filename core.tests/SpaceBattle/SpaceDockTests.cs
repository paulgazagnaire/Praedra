using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Whoever is left alone in its dock gives up (order 242): Night Shift on Hard ran into the 20 minutes, one Snare against one Tender. rule: m7-space-battle §31.8</summary>
public class SpaceDockTests
{
    private const int Alone = 600; // DockGivesUpTicks

    private static SpaceData With(Func<SpaceParams, SpaceParams>? how = null) { string root = Path.Combine(TestData.RepoRoot, "data"); var p = SpaceParams.Load(Path.Combine(root, "design")); return SpaceData.Load(root, how == null ? p : how(p)); }

    /// <summary>One or more Tenders in their dock, a Snare or another raider 2 km before the first one, a Barge without a gun far off, and whoever else is said.</summary>
    private static SB Dock(string raider = "Snare", int docked = 1, SpaceData? data = null, params SpaceStart[] more)
    {
        var ships = Enumerable.Range(0, docked).Select(i => At("Tender", 5500 * i, 5000 - 7000 * i, 90)).Concat([At(raider, 0, 3000, 0), At("Barge", 0, -7000, 180)]).Concat(more).ToImmutableArray();
        return SB.Create(Empty with { Ships = ships, Task = new(SpaceTaskKind.Raid, 0, Enumerable.Range(0, docked).ToImmutableArray(), 100_000_000, 50) }, data ?? With(), 1, true, true);
    }

    private static (int From, int Done) Told(IEnumerable<SpaceEvent> all, int ship = 0)
    {
        var those = all.OfType<DockGivesUp>().Where(e => e.Ship == ship).ToList();
        return (those.Where(e => !e.Done).Select(e => e.Tick).DefaultIfEmpty(-1).Single(), those.Where(e => e.Done).Select(e => e.Tick).DefaultIfEmpty(-1).Single());
    }

    // m7-space-battle T867: a Tender in its dock is all that is left of the guard, two Snares have it in reach. After 60 s its crew gives up: it is destroyed, by the nearer one, and with nobody left of the guard the raiders have won, although
    // their Rakes are dead and too few of them would get home. Both sides read the same time, a tenth of a second less in every tick, and are told when it begins and, after the ship is gone, that it gave up
    [Fact]
    public void AloneInItsDockItGivesUp()
    {
        var b = Dock(more: [At("Snare", 0, 4000, 0), At("Rake", -4000, -6000, 180), At("Rake", 4000, -6000, 180)]); var all = new List<SpaceEvent>(); var told = new[] { new List<SpaceEvent>(), new List<SpaceEvent>() }; int from = -1;
        b.Ships[4].Hull = b.Ships[5].Hull = 0;
        while (b.Result == null && b.Tick < 2 * Alone)
        {
            b.Step(); all.AddRange(b.DrainEvents()); for (int side = 0; side < 2; side++) told[side].AddRange(b.DrainEvents(side)); var hand = b.View(0).DockAlone; Assert.Equal(hand, b.View(1).DockAlone);
            if (b.Result != null) { Assert.Null(hand); break; }
            if (from < 0) from = b.Tick;
            Assert.Equal(new DockAlone(0, Alone - (b.Tick - from + 1), true), hand);
        }
        Assert.Equal((from, from + Alone - 1), Told(all)); Assert.All(told, t => Assert.Equal((from, from + Alone - 1), Told(t)));
        foreach (var t in told.Append(all)) Assert.True(t.FindIndex(e => e is ShipDestroyed { Ship: 0 }) < t.FindIndex(e => e is DockGivesUp { Done: true }), "the end of a ship takes the news of it away");
        Assert.Equal((1, SpaceEndReason.Destroyed, from + Alone - 1), (b.Result!.Winner, b.Result.Reason, b.Tick));
        Assert.Equal((ShipFate.Destroyed, 3), (b.Ships[0].Fate, b.Ships[0].DestroyedBy));
        Assert.True(b.Ships[0].Hull > 0, "the shells had finished it before"); Assert.InRange(b.Scene.Task!.RaidersLeft(b.Ships), 1, 49);
    }

    // m7-space-battle T868: who does not give up. A friend is still on the field, however far off and whatever is left of it, or comes later; a squadron of its side can still hurt somebody; the enemy beside it has no gun, or none that gets through its shield; the switch is
    // off; and a ship that is not in a dock: a Decree with dead engines fights on beside a dead Tender
    [Theory, InlineData("a Writ"), InlineData("a Decree without engines"), InlineData("a Writ in the Deep"), InlineData("squadrons"), InlineData("a Barge"), InlineData("a Wasp's guns"), InlineData("off")]
    public void WhoIsNotAloneOrNotPressedFightsOn(string how)
    {
        var data = With(p => p with { DockGivesUpTicks = how == "off" ? 0 : Alone, HelplessTicks = 0 });
        var b = how switch
        {
            "a Writ" or "a Writ in the Deep" => Dock("Snare", 1, data, At("Writ", 0, -5000, 0)), "a Decree without engines" => Dock("Snare", 1, data, At("Decree", 3000, 3000, 0)),
            "squadrons" => SB.Create(Dock().Scene with { Squadrons = [new SquadronStart("Gleaner", 0)] }, data, 1, true, true),
            "a Barge" => Dock("Barge", 1, data), "a Wasp's guns" => Dock("Wasp", 1, data), _ => Dock("Snare", 1, data),
        };
        if (how.StartsWith("a Decree", StringComparison.Ordinal)) { b.Step(); b.Ships[0].Hull = 0; b.Ships[3].EngineHits = SpaceDamage.Broken; }
        if (how == "a Writ in the Deep") b.Ships[3].Gone = b.Ships[3].InDeep = true;
        while (b.Result == null && b.Tick < 2 * Alone) { b.Step(); if (how == "squadrons") b.Ships[1].Shield = 0; if (how == "a Wasp's guns") Assert.Null(b.View(1).DockAlone); if (!b.Ships[0].Gone) b.Ships[0].Hull = b.Ships[0].Class.HullMilli; if (b.Ships.Count > 3 && !b.Ships[3].Gone) b.Ships[3].Hull = b.Ships[3].Class.HullMilli; }
        Assert.Empty(b.DrainEvents().OfType<DockGivesUp>());
        Assert.Equal(how.StartsWith("a Decree", StringComparison.Ordinal), b.Ships[0].Gone);
    }

    // m7-space-battle T869: the time stands still while nobody is near and goes on from there; the last friend's end lets it begin; and two that are left give up each by itself, the one that nobody comes to not at all
    [Fact]
    public void ItsTimeRunsOnlyWhileAnEnemyIsNear()
    {
        var b = Dock("Snare", 2, null, At("Writ", -6000, 1000, 0)); var all = new List<SpaceEvent>();
        void Steps(int n, bool near) { for (int i = 0; i < n; i++) { b.Ships[2].M = b.Ships[2].M with { X = near ? 0 : -4_000_000_000, Y = near ? 3_000_000_000 : -4_000_000_000 }; b.Step(); all.AddRange(b.DrainEvents()); } }
        Steps(100, true); Assert.Null(b.View(1).DockAlone); Assert.Empty(all.OfType<DockGivesUp>());
        b.Ships[4].Hull = 0; Steps(200, true); var (from, _) = Told(all); Assert.InRange(from, 101, 102);
        var before = b.View(0).DockAlone!; Assert.Equal((0, true), (before.Ship, before.Runs));
        Steps(300, false); var after = b.View(0).DockAlone!; Assert.InRange(before.In - after.In, 0, 11); Assert.False(after.Runs); // it is seen for a moment longer
        Steps(after.In + 9, true);
        Assert.InRange(Told(all).Done, b.Tick - 10, b.Tick); Assert.Equal((-1, -1), Told(all, 1));
        Assert.True(b.Result == null && !b.Ships[1].Gone); Assert.Equal((1, Alone, false), (b.View(0).DockAlone!.Ship, b.View(0).DockAlone!.In, b.View(0).DockAlone!.Runs));
    }

    // m7-space-battle T871: its place is known, so guns that reach it count, in sight or not. A rock lies between the Snare and the Tender and neither sees the other: it gives up after 60 s all the same, and the guard is told that it does, but not to whom
    [Fact]
    public void ItGivesUpBehindARockToo()
    {
        var b = SB.Create(Dock().Scene with { Rocks = [new SpaceShape(1, "small", [new Circle(0, 4_000_000, 300_000)])] }, With(), 1, true, true); var told = new[] { new List<SpaceEvent>(), new List<SpaceEvent>() }; var all = new List<SpaceEvent>();
        while (b.Result == null && b.Tick < 2 * Alone)
        {
            b.Step(); all.AddRange(b.DrainEvents()); for (int side = 0; side < 2; side++) told[side].AddRange(b.DrainEvents(side));
            if (b.Result == null) Assert.True(b.Ships[0].SeenBy == 1 && b.Ships[1].SeenBy == 2, "they see each other");
        }
        Assert.Equal((1, SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason)); Assert.True(b.Ships[0].GaveUp && !b.Ships[1].GaveUp); Assert.Equal(b.Ships[0].Class.HullMilli, b.Ships[0].Hull);
        Assert.Equal([-1, -1], told[0].OfType<DockGivesUp>().Select(e => e.By)); Assert.Equal([1, 1], told[1].OfType<DockGivesUp>().Select(e => e.By)); Assert.Equal([1, 1], all.OfType<DockGivesUp>().Select(e => e.By));
    }

    // m7-space-battle T870: a squadron that can hurt nobody helps nobody. Six Gleaners fly round a Snare whose shield is up, and their Tender gives up all the same
    [Fact]
    public void SquadronsThatHurtNobodyDoNotHelpIt()
    {
        var b = SB.Create(Dock().Scene with { Squadrons = Enumerable.Repeat(new SquadronStart("Gleaner", 0), 6).ToImmutableArray() }, With(), 1, true, true); b.Ships[2].Hull = 0; // the Barge: that one they could hurt
        while (b.Result == null && b.Tick < 2 * Alone) { b.Step(); if (!b.Ships[1].Gone) b.Ships[1].Shield = b.Ships[1].Class.ShieldMilli; if (!b.Ships[0].Gone) b.Ships[0].Hull = b.Ships[0].Class.HullMilli; }
        Assert.Equal((1, SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason)); Assert.True(Told(b.DrainEvents()).Done > 0); Assert.Contains(b.Fighters, f => f.Fate != ShipFate.Destroyed);
    }
}
