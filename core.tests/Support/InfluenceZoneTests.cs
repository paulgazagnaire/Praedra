using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Influence;
using Praedra.Core.Setup;
using Praedra.Core.Support;

namespace Praedra.Core.Tests.Support;

// m6-influence-zones (DRAFT): held worlds project zones by their holder's support; touching zones of one side form a cluster that reaches
// further; a neutral world inside one side's zone drifts toward it. Played on the real map from an empty deal: owners set here, support 50.
public class InfluenceZoneTests
{
    private static GameHost Host(bool on, InfluenceParams? p = null, ControlRule rule = ControlRule.Derived) =>
        GameHost.New(1, new GameSettings { ControlRule = rule, IncidentsEnabled = false, InfluenceZones = on, Influence = p });

    private static void Days(GameHost h, int n) { for (int i = 0; i < n; i++) h.Game.Step(); }
    private static int Idx(GameHost h, string s) { h.Data.Galaxy.TryFindSystem(s, out int i); return i; }

    // the nearest other systems to a system, by distance then index
    private static List<int> Nearest(GameHost h, int from) =>
        Enumerable.Range(0, h.Data.Galaxy.Systems.Count).Where(i => i != from).OrderBy(i => h.Influence.Distance(from, i)).ThenBy(i => i).ToList();

    // m6-influence-zones Z1: no radius at or below the floor, MinRadius just above it, FullRadius at 100
    [Fact]
    public void Z1_RadiusFollowsHolderSupport()
    {
        var p = new InfluenceParams();
        Assert.Equal(0, InfluenceModule.BaseRadius(p, 50));
        Assert.Equal(p.MinRadius, InfluenceModule.BaseRadius(p, 51));
        Assert.Equal(20, InfluenceModule.BaseRadius(p, 75));
        Assert.Equal(p.FullRadius, InfluenceModule.BaseRadius(p, 100));
    }

    // m6-influence-zones Z3: per doubling, 4 worlds reach less far than 20 (Paul 2026-12-04), capped
    [Fact]
    public void Z3_BiggerClustersReachFurther()
    {
        var p = new InfluenceParams();
        Assert.Equal(0, InfluenceModule.Bonus(p, 1));
        Assert.Equal(2 * p.GrowthStep, InfluenceModule.Bonus(p, 4));
        Assert.Equal(4 * p.GrowthStep, InfluenceModule.Bonus(p, 20));
        Assert.True(InfluenceModule.Bonus(p, 20) > InfluenceModule.Bonus(p, 4));
        Assert.Equal(0, InfluenceModule.Bonus(p with { Growth = InfluenceGrowth.None }, 20));
    }

    // m6-influence-zones Z1, Z4: a world at 50 projects nothing; at 100 its zone covers worlds within FullRadius; the holder's own world is in its zone
    [Fact]
    public void Z4_ZoneCoversWorldsInReach()
    {
        var h = Host(false);
        int c = Idx(h, "Charter");
        h.Fleets.SetOwner("Charter", Side.Hand);
        Assert.Equal(0, h.Influence.Map().Radius[c]);
        h.Economy.SetCollectiveSupport("Charter", 0); // Hand support 100
        var map = h.Influence.Map();
        Assert.Equal(40, map.Radius[c]);
        Assert.Equal(Side.Hand, map.Zone[c]);
        foreach (var i in Nearest(h, c).Take(20))
            Assert.Equal(h.Influence.Distance(c, i) <= 40 ? Side.Hand : null, map.Zone[i]);
    }

    // m6-influence-zones Z4: equal pressure from both sides is contested (no zone); more pressure wins
    [Fact]
    public void Z4_TiesAreContested()
    {
        var h = Host(false, new InfluenceParams { Growth = InfluenceGrowth.None });
        var g = h.Data.Galaxy;
        int c = Idx(h, "Charter");
        int other = Nearest(h, c)[0];
        h.Fleets.SetOwner("Charter", Side.Hand); h.Economy.SetCollectiveSupport("Charter", 0);
        h.Fleets.SetOwner(g.Systems[other].Name, Side.Collective); h.Economy.SetCollectiveSupport(g.Systems[other].Name, 100);
        var map = h.Influence.Map();
        // every world as far from both is contested; Charter itself is the Hand's (its own pressure is the full radius)
        Assert.Equal(Side.Hand, map.Zone[c]);
        Assert.Equal(Side.Collective, map.Zone[other]);
        for (int x = 0; x < g.Systems.Count; x++)
            if (map.HandPressure[x] >= 0 && map.HandPressure[x] == map.CollectivePressure[x]) { Assert.True(map.Contested[x]); Assert.Null(map.Zone[x]); }
    }

    // m6-influence-zones Z2: two worlds of one side whose circles touch are one cluster and both get the size-2 bonus
    [Fact]
    public void Z2_TouchingZonesMerge()
    {
        var h = Host(false);
        var g = h.Data.Galaxy;
        int c = Idx(h, "Charter"), n = Nearest(h, c)[0];
        foreach (var s in new[] { c, n }) { h.Fleets.SetOwner(g.Systems[s].Name, Side.Hand); h.Economy.SetCollectiveSupport(g.Systems[s].Name, 0); }
        var map = h.Influence.Map();
        var cl = Assert.Single(map.Clusters);
        Assert.Equal(new[] { Math.Min(c, n), Math.Max(c, n) }, cl.Members);
        Assert.Equal(46, map.Radius[c]);
    }

    // m6-influence-zones Z5: a neutral world inside the Hand's zone gains 1 Hand support every 30 days and joins the Hand at 60 (Derived control)
    [Fact]
    public void Z5_EngulfedNeutralJoinsAfterTenTicks()
    {
        var h = Host(true);
        int c = Idx(h, "Charter");
        string near = h.Data.Galaxy.Systems[Nearest(h, c)[0]].Name;
        h.Fleets.SetOwner("Charter", Side.Hand); h.Economy.SetCollectiveSupport("Charter", 0);
        Assert.Null(h.Fleets.OwnerOf(near));
        Days(h, 29);
        Assert.Equal(50, h.Economy.SupportOf(near, Side.Hand));
        Days(h, 1);
        Assert.Equal(51, h.Economy.SupportOf(near, Side.Hand));
        Assert.Contains(h.Game.Events.OfType<SupportChanged>(), e => e.System == near && e.Cause == SupportCause.Influence);
        Days(h, 269);
        Assert.Equal(59, h.Economy.SupportOf(near, Side.Hand));
        Assert.Null(h.Fleets.OwnerOf(near));
        Days(h, 1); // the tenth tick: 60, it joins (and the capture's sector step adds 1 more, m2-control-and-capture section 6)
        Assert.True(h.Economy.SupportOf(near, Side.Hand) >= 60);
        Assert.Equal(Side.Hand, h.Fleets.OwnerOf(near));
    }

    // m6-influence-zones Switch: off, nothing moves
    [Fact]
    public void Switch_OffChangesNothing()
    {
        var h = Host(false);
        string near = h.Data.Galaxy.Systems[Nearest(h, Idx(h, "Charter"))[0]].Name;
        h.Fleets.SetOwner("Charter", Side.Hand); h.Economy.SetCollectiveSupport("Charter", 0);
        Days(h, 120);
        Assert.Equal(50, h.Economy.SupportOf(near, Side.Hand));
        Assert.DoesNotContain(h.Game.Events.OfType<SupportChanged>(), e => e.Cause == SupportCause.Influence);
    }

    // m6-influence-zones Z5: HandConverts off, the Hand's zone wins nobody over
    [Fact]
    public void Z5_OneSidedConversion()
    {
        var h = Host(true, new InfluenceParams { HandConverts = false });
        string near = h.Data.Galaxy.Systems[Nearest(h, Idx(h, "Charter"))[0]].Name;
        h.Fleets.SetOwner("Charter", Side.Hand); h.Economy.SetCollectiveSupport("Charter", 0);
        Days(h, 90);
        Assert.Equal(50, h.Economy.SupportOf(near, Side.Hand));
    }
}
