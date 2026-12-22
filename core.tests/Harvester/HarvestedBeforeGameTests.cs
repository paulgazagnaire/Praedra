using Praedra.Core.Clock;
using Praedra.Core.Data;
using Praedra.Core.Fog;
using Praedra.Core.Harvester;
using Praedra.Core.Map;
using Praedra.Core.Setup;
using Praedra.Core.Tests.Economy;

namespace Praedra.Core.Tests.Harvester;

/// <summary>The worlds harvested before the game: m5-harvester §2b, tests DS25 to DS29.</summary>
public class HarvestedBeforeGameTests
{
    // A small map: A1-A3 in sector SA joined by lanes, and C1 in sector SC with no lane (the dead world when listed).
    private const string Planets = "name,sector,group,map_x,map_y\nA1,SA,heartland,0,0\nA2,SA,heartland,40,0\nA3,SA,heartland,80,0\nC1,SC,heartland,0,80\n";
    private const string Lanes = "from,to,kind,routes\nA1,A2,generated,\nA2,A3,generated,\n";
    private const string List = "system,harvested,source\nC1,R.145,test\n";

    private static Galaxy SmallGalaxy(bool listed)
    {
        var g = GalaxyLoader.Load(Planets, Lanes, TestData.Tiers);
        if (listed) GalaxyLoader.MarkHarvestedBeforeGame(g, List);
        return g;
    }

    private static GameData SmallData(Galaxy g)
    {
        var slots = "name,sector,group,energy,raw,populated\n" + string.Join("\n", g.Systems.Select(s => $"{s.Name},{s.Sector},{s.Group},9,3,1"));
        return GameData.Default with { Galaxy = g, Slots = SlotValues.Parse(slots, g), Population = SystemPopulation.Empty };
    }

    private static GameSettings Settings => new() { IncidentsEnabled = false, DebugOrdersEnabled = true, InfluenceZones = false, RefuseOverdrawOrders = false, Economy = new Praedra.Core.Economy.EconomyParams { ScrapPeriod = 1_000_000 } };

    private static void AssertDead(GameHost h, string system)
    {
        var st = h.Game.State;
        Assert.True(h.Harvester.IsDestroyed(system));
        Assert.Null(h.Fleets.OwnerOf(system));
        Assert.False(st.Economy.CollectiveSupport.ContainsKey(system));
        var slots = h.Economy.SlotsOf(system);
        Assert.Equal((0, 0, false), (slots.Energy, slots.Raw, slots.Populated));
        Assert.Equal(3, st.Scenario.Explored[system]);
        foreach (var side in new[] { Side.Hand, Side.Collective })
            Assert.True(h.Fog.Picture(side, system)?.Destroyed, $"{side} knows {system} is destroyed");
        Assert.Null(st.Harvester.DestroyedDay(system));
    }

    // m5-harvester DS25 (the real galaxy: every listed world, a new game in each preset)
    [Theory]
    [InlineData(StartPreset.Easy)]
    [InlineData(StartPreset.MedA)]
    [InlineData(StartPreset.HardE)]
    public void DS25_NewGameStartsWithTheListedWorldsDead(StartPreset p)
    {
        var dead = GameData.Default.Galaxy.Systems.Where(s => !s.InPlay).Select(s => s.Name).ToList();
        Assert.NotEmpty(dead);
        var h = NewGame.Create(new NewGameOptions { Seed = 11, Preset = p });
        foreach (var n in dead) AssertDead(h, n);
        Assert.Empty(h.Game.State.Harvester.StrikesInSector);
        Assert.Null(h.Game.State.Harvester.DestroyedOn);
        Assert.DoesNotContain(h.Game.State.Scenario.HqSystem ?? "", dead);
        Assert.DoesNotContain(h.Economy.Objects, o => o.System != null && dead.Contains(o.System));
        Assert.DoesNotContain(h.Game.State.Fleets.Values, f => f.At != null && dead.Contains(f.At));
    }

    // m5-harvester DS26
    [Theory]
    [InlineData("system,harvested,source\nZ9,R.145,test\n", "not a system")]
    [InlineData("system,harvested,source\nC1,R.145,test\nC1,R.150,test\n", "twice")]
    [InlineData("system,harvested,source\nC1,,test\n", "no harvested year")]
    [InlineData("system,harvested,source\nA2,R.145,test\n", "has a lane")]
    public void DS26_LoaderChecksTheList(string list, string words)
    {
        var g = GalaxyLoader.Load(Planets, Lanes, TestData.Tiers);
        var e = Assert.Throws<DataLoadException>(() => GalaxyLoader.MarkHarvestedBeforeGame(g, list));
        Assert.Contains(words, e.Message);
    }

    // m5-harvester DS26 (outside every sector)
    [Fact]
    public void DS26_LoaderRefusesAnOutsider()
    {
        var g = GalaxyLoader.Load(Planets + "Frostholm,Outside any sector,farreach,300,300\nGlasswood,Outside any sector,farreach,320,300\n", Lanes, TestData.Tiers);
        var e = Assert.Throws<DataLoadException>(() => GalaxyLoader.MarkHarvestedBeforeGame(g, "system,harvested,source\nFrostholm,R.1,test\n"));
        Assert.Contains("outside every sector", e.Message);
    }

    // m5-harvester DS27: the real map with the listed worlds dealt around, against the real map without them: every other world is dealt the same
    [Theory]
    [InlineData(StartPreset.MedA, 1)]
    [InlineData(StartPreset.HardA, 7)]
    public void DS27_TheDeadWorldsChangeNoOtherDeal(StartPreset p, int seed)
    {
        var full = GameData.Default.Galaxy;
        var dead = full.Systems.Where(s => !s.InPlay).Select(s => s.Name).ToHashSet();
        Assert.NotEmpty(dead);
        var lines = TestData.PlanetsText.Split('\n');
        var without = string.Join("\n", lines.Where((l, i) => i == 0 || !dead.Contains(l.Split(',')[0])));
        var g0 = GalaxyLoader.Load(without, TestData.LanesText, TestData.Tiers);
        var nd = NewGameData.Default;
        var a = AnchoredDealer.Deal(full, new GameRng((ulong)seed), nd.Anchors, nd.Totals[p], new DealParams());
        var b = AnchoredDealer.Deal(g0, new GameRng((ulong)seed), nd.Anchors, nd.Totals[p], new DealParams());
        Assert.Equal(b.Hq, a.Hq);
        Assert.Equal(b.Rows, a.Rows.Where(r => !dead.Contains(r.Name)));
        Assert.All(a.Rows.Where(r => dead.Contains(r.Name)), r => Assert.Null(r.Owner));
    }

    // m5-harvester DS28: a save written before the list (C1 alive) loads with C1 dead, and a second load changes nothing
    [Fact]
    public void DS28_OldSaveLoadsWithTheWorldDead()
    {
        var before = GameHost.New(5UL, Settings, SmallData(SmallGalaxy(listed: false)));
        before.Fleets.SetOwner("C1", Side.Hand);
        before.Economy.SetCollectiveSupport("C1", 30);
        before.Game.Step();
        Assert.False(before.Harvester.IsDestroyed("C1"));
        var after = SmallData(SmallGalaxy(listed: true));
        var h = GameHost.Load(before.Save(), Settings, after);
        AssertDeadButFogLate(h, "C1", h.Game.Day);
        var again = GameHost.Load(h.Save(), Settings, after);
        Assert.Equal(GameSave.StateHash(h.Game), GameSave.StateHash(again.Game));
    }

    private static void AssertDeadButFogLate(GameHost h, string system, int day)
    {
        Assert.True(h.Harvester.IsDestroyed(system));
        Assert.Null(h.Fleets.OwnerOf(system));
        Assert.False(h.Game.State.Economy.CollectiveSupport.ContainsKey(system));
        Assert.Equal(0, h.Economy.SlotsOf(system).Energy);
        foreach (var side in new[] { Side.Hand, Side.Collective }) Assert.True(h.Fog.Picture(side, system)?.Destroyed);
        Assert.True(day > 0);
    }

    // m5-harvester DS29: a fleet stops at the dead world; a harvester there cannot strike it again
    [Fact]
    public void DS29_FleetsStopThereAndItCannotBeHarvestedAgain()
    {
        var h = GameHost.New(5UL, Settings, SmallData(SmallGalaxy(listed: true)));
        h.Harvester.SetupHarvestedBeforeGame();
        h.Fog.LearnHarvestedBeforeGame(h.Game.Day);
        AssertDead(h, "C1");
        int f = h.Fleets.AddFleet(Side.Hand, "F1", new[] { HarvesterWorld.HarvesterClass }, "A1");
        long move = h.Fleets.SubmitMove(Side.Hand, f, "C1");
        for (int i = 0; i < 60 && h.Game.State.Fleets[f].At != "C1"; i++) h.Game.Step();
        Assert.Equal("C1", h.Game.State.Fleets[f].At);
        Assert.True(move > 0);
        h.Harvester.SubmitDestroySystem(Side.Hand, f);
        h.Game.Step();
        Assert.Contains(h.Game.Events.OfType<Praedra.Core.Clock.OrderRejected>(), e => e.Reason == HarvesterReject.AlreadyDestroyed);
    }
}
