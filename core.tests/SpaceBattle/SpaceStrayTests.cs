using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Squadrons without a ship obey what those of a ship obey, and land where there is a free place. rule: m7-space-battle §14.18</summary>
public class SpaceStrayTests
{
    private static readonly SpaceData Quiet = With(p => p with { Fog = false, DamagePercent = 0, BombersStartPercent = 100, NoFightTicks = 100_000, HelplessTicks = 0 });
    private static SquadronStart Out(string cls, long xM, long yM) => new(cls, -1, xM * M, yM * M, 0);
    private static SB Fight(SpaceStart[] ships, params SquadronStart[] squadrons) => SB.Create(Open with { Ships = ships.ToImmutableArray(), Squadrons = squadrons.ToImmutableArray() }, Quiet, 1, false, true);
    private static void Steps(SB b, int ticks) { for (int k = 0; k < ticks; k++) b.Step(); }

    // m7-space-battle T631: three squadrons of a planet, with no ship of theirs: the view says whom they guard and on which leg they are, they obey, and as many land as there are free places
    [Fact]
    public void ThoseOfAPlanetObeyAndLandWhereThereIsRoom()
    {
        var b = Fight([At("Mandate", 0, 0, 0), At("Decree", 4000, 0, 0), At("Rake", 0, 7500, 180)], Out("Gleaner", -600, -1500), Out("Thresher", 0, -1500), Out("Thresher", 600, -1500));
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        int room = Quiet["Decree"].Hangar; Assert.InRange(room, 1, 2);
        Steps(b, 1);
        var v = b.View(0);
        Assert.All(v.Fighters, f => Assert.Equal((-1, 0), (f.Carrier, f.Guards))); // nobody told them anything: the biggest ship of their side
        Assert.Equal((Quiet["Mandate"].Hangar, room), (v.FreePlaces(v.Ship(0)!), v.FreePlaces(v.Ship(1)!)));
        Assert.All(b.View(1).Fighters, f => Assert.Equal((-1, 0), (f.Guards, f.Leg))); // an enemy is not told
        b.Submit(SpaceOrder.Escort(3, 1));
        b.Submit(SpaceOrder.Move(4, (0, -1800 * M), (-3000 * M, -1800 * M)));
        Steps(b, 1);
        Assert.Equal((1, -1), (b.View(0).Fighters[0].Guards, b.View(0).Fighters[1].Guards));
        Assert.Equal(0, b.View(0).Fighters[1].Leg);
        Steps(b, 100);
        Assert.Equal(1, b.View(0).Fighters[1].Leg); // through the first place, on to the second
        // home: the nearest ship with a free place takes them, and they are its squadrons from then on
        b.Ships[0].Hull = 1; b.Ships[0].Shield = 0; b.Ships[0].HullLost = 1000;
        Steps(b, 400);
        Assert.True(b.Ships[0].Gone);
        Assert.DoesNotContain(b.View(0).Fighters, f => f.LandsOn >= 0);
        foreach (int f in new[] { 3, 4, 5 }) b.Submit(SpaceOrder.Recall(f));
        Steps(b, 1);
        Assert.Contains(b.View(0).Fighters, f => f.LandsOn >= 0); // on its way to a free place
        Steps(b, 1200);
        v = b.View(0);
        Assert.Equal(room, v.Fighters.Count(f => f.Carrier == 1 && f.Motion == null));
        Assert.Equal(0, v.FreePlaces(v.Ship(1)!));
        var left = Assert.Single(v.Fighters.Where(f => f.Carrier < 0).Take(1));
        Assert.Equal("nocarrier", b.WhyNot(SpaceOrder.Recall(left.Id)));
        Assert.Equal((1, -1), (left.Guards, left.LandsOn));
    }

    // m7-space-battle T632: the carrier is lost: those that were outside keep its number, take orders as before, and land on another ship with a free place
    [Fact]
    public void ThoseOfALostCarrierObeyAndFindAnotherOne()
    {
        var b = Fight([At("Decree", 0, 0, 0), At("Mandate", 4000, 0, 0), At("Rake", 0, 7500, 180)], new SquadronStart("Gleaner", 0), new SquadronStart("Thresher", 0));
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Launch(0));
        Steps(b, 80);
        Assert.All(b.Fighters, f => Assert.True(f.Out));
        b.Ships[0].Hull = 1; b.Ships[0].Shield = 0; b.Ships[0].HullLost = 1000;
        Steps(b, 400);
        var v = b.View(0);
        Assert.Null(v.Ship(0));
        Assert.All(v.Fighters, f => Assert.Equal((0, 1), (f.Carrier, f.Guards)));
        b.Submit(new[] { 3, 4 }, SpaceOrder.Move(-1, (0, -2000 * M)));
        Steps(b, 1);
        Assert.All(b.View(0).Fighters, f => Assert.Equal((SpaceOrderKind.Move, -1), (f.Order!.Kind, f.Guards)));
        foreach (int f in new[] { 3, 4 }) b.Submit(SpaceOrder.Recall(f));
        Steps(b, 1200);
        Assert.All(b.View(0).Fighters, f => Assert.Equal((1, null), (f.Carrier, f.Motion)));
    }
}
