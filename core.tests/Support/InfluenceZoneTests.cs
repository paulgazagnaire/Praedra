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
        Assert.Equal(p.FullRadius / 2, InfluenceModule.BaseRadius(p, 75));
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
        Assert.Equal(h.Influence.Params.FullRadius, map.Radius[c]);
        Assert.Equal(Side.Hand, map.Zone[c]);
        foreach (var i in Nearest(h, c).Take(20))
            Assert.Equal(h.Influence.Distance(c, i) <= h.Influence.Params.FullRadius ? Side.Hand : null, map.Zone[i]);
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
        Assert.Equal(h.Influence.Params.FullRadius + h.Influence.Params.GrowthStep, map.Radius[c]);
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

    // m6-influence-zones Areas: the area of a world is every world within AreaRadius (itself included, index order); off, it is the sector
    [Fact]
    public void Areas_WithinRadiusOrSector()
    {
        var h = Host(false);
        var g = h.Data.Galaxy;
        int c = Idx(h, "Charter");
        var area = g.AreaOf(c, 60);
        Assert.Contains(c, area);
        Assert.Equal(area.OrderBy(i => i), area);
        for (int i = 0; i < g.Systems.Count; i++) Assert.Equal(h.Influence.Distance(c, i) <= 60 || IsqrtEdge(g, c, i), area.Contains(i));
        Assert.Equal(g.Sectors.First(s => s.Name == g.Systems[c].Sector).Members, g.AreaOf(c, 0));
    }

    // the exact test is dx*dx + dy*dy <= r*r; the rounded-down distance can be 60 a little beyond it
    private static bool IsqrtEdge(Praedra.Core.Map.Galaxy g, int a, int b)
    {
        long dx = g.Systems[a].MapX - g.Systems[b].MapX, dy = g.Systems[a].MapY - g.Systems[b].MapY;
        return dx * dx + dy * dy <= 3600;
    }

    // m6-influence-zones Areas: with zones on, the hosts' sector rules walk the area (AreaRadius set on every module), off they walk sectors
    [Fact]
    public void Areas_SwitchSetsEveryModule()
    {
        var on = Host(true); var off = Host(false);
        Assert.Equal(on.Influence.Params.AreaRadius, on.Control.AreaRadius);
        Assert.Equal(on.Influence.Params.AreaRadius, on.Harvester.AreaRadius);
        Assert.Equal(on.Influence.Params.RippleWorlds, on.Harvester.AreaWorlds); Assert.Equal(0, Host(false).Harvester.AreaWorlds); // S2, Paul 2026-12-21
        Assert.Equal(on.Influence.Params.AreaRadius, on.Fog.AreaRadius);
        Assert.Equal(0, off.Control.AreaRadius); Assert.Equal(0, off.Harvester.AreaRadius); Assert.Equal(0, off.Fog.AreaRadius);
    }

    // m6-influence-zones Z5 in a real game: Hard AIs from the MedA deal, 330 days; worlds join by influence and the game runs
    [Fact]
    public void Z5_RealGameWorldsJoin()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 3, Preset = StartPreset.MedA, Settings = new GameSettings { InfluenceZones = true } });
        var match = new Praedra.Core.AI.AiMatch(host, Praedra.Core.AI.AiLevels.For(Praedra.Core.AI.AiLevel.Hard), Praedra.Core.AI.AiLevels.For(Praedra.Core.AI.AiLevel.Hard));
        while (host.Game.Day < 330) match.Step();
        Assert.Contains(host.Game.Events.OfType<SupportChanged>(), e => e.Cause == SupportCause.Influence);
        Assert.Contains(host.Game.Events.OfType<SystemCaptured>(), e => e.From == null && e.To != null);
    }

    // m6-influence-zones §Switch: a save from before #507 (no InfluenceZones key) loads with zones off (sectors), never switched mid-game
    [Fact]
    public void Switch_OldSaveWithoutTheKeyStaysOnSectors()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = new GameSettings { InfluenceZones = false } });
        Days(h, 40);
        string text = h.SaveWithSettings();
        Assert.Contains("\"InfluenceZones\":false", text);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"InfluenceZones\":false,?", "");
        Assert.DoesNotContain("\"InfluenceZones\"", text);
        var l = GameHost.Load(text, null, h.Data);
        Assert.False(l.Settings.InfluenceZones);
        Assert.Equal(0, l.Control.AreaRadius);
        Assert.Equal(h.StateHash(), l.StateHash());
        Days(h, 60); Days(l, 60);
        Assert.Equal(h.StateHash(), l.StateHash());
        Assert.DoesNotContain(l.Game.Events.OfType<SupportChanged>(), e => e.Cause == SupportCause.Influence);
    }

    // m6-influence-zones Z7: a zones game saved before #515 pinned its numbers ("Influence":null) keeps overstretch 0; a new save pins today's 50
    [Fact]
    public void Z7_OldZonesSaveKeepsItsOverstretch()
    {
        var h = Host(true);
        string text = h.SaveWithSettings();
        Assert.Contains("\"OverstretchWorlds\":50", text);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"Influence\":\\{[^}]*\\}", "\"Influence\":null");
        var l = GameHost.Load(text, null, h.Data);
        Assert.True(l.Settings.InfluenceZones);
        Assert.Equal(0, l.Influence.Params.OverstretchWorlds);
    }
}
