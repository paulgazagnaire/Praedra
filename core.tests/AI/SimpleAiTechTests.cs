using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Research;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// rule: ai tuning, use every tech (Paul 2026-12-08: "properly research and use all the available tech and ships in the game"). Census of 64
// Hard mirrors (MedE 2069-2132): the Hand AI researched the Advanced Training Facility, the Advanced Construction Yard and Mordant Covenant II
// and built none of them. AdvancedYards and CovenantBatteries are off by default.
public class SimpleAiTechTests
{
    private readonly ITestOutputHelper _out;
    public SimpleAiTechTests(ITestOutputHelper o) { _out = o; }

    [Fact]
    public void TechSwitchesAreOffByDefault()
    {
        var p = new SimpleAiParams();
        Assert.False(p.AdvancedYards);
        Assert.False(p.CovenantBatteries);
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.AdvancedYards && hard.CovenantBatteries); // on for both Hard AIs (Paul 2026-12-08, use every tech)
        Assert.False(AiLevels.For(AiLevel.Medium).AdvancedYards || AiLevels.For(AiLevel.Medium).CovenantBatteries); // Medium not measured
    }

    // Seeds 1-8 MedE, Medium mirror, the Hand given facility research level 6 (every yard and battery of m2-construction §Families) and 5,000
    // refined on day 0 (test setup), four Fortify worlds with two Lien-150s each: by day 300, pooled over the seeds, it has ordered the class
    // only with the switch on (none at all with it off, at least one with it on). Pooled since the extra starting pairs (Dev lead 2026-12-25, no
    // hand-picked seed; m5-setup-and-victory §Starting forces): one seed's game moves with every change of the start (seed 1 gave 9 advanced yards
    // before the Bond changes, 0 after; with the pairs seeds 1-8 give 0/0/0/4/2/0/0/1). The Bond changes stay off, as when the scenario was made
    // (m3-ships-and-fighters §Troop ship changes, 2026-12-18).
    private int HandFacilities(SimpleAiParams p, params string[] classes)
    {
        var counts = MultiSeed.Play(MultiSeed.OneToEight, seed =>
        {
            var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE, Settings = new GameSettings { TroopShipChanges = false } });
            host.Research.SetLevel(Side.Hand, ResearchKind.Facility, 6);
            host.Economy.SetPools(Side.Hand, host.Economy.Raw(Side.Hand), 5000);
            var m = new AiMatch(host, p, p);
            m.RunTo(300);
            return host.Economy.Objects.Count(o => classes.Contains(o.Class) && host.Economy.OwnerOf(o) == Side.Hand);
        });
        _out.WriteLine($"{string.Join(" + ", classes)}: {string.Join("/", counts)} by day 300 (seeds 1-8)");
        return counts.Sum();
    }

    private static SimpleAiParams Medium() => AiLevels.For(AiLevel.Medium) with { FortifyWorlds = 4, FortifyBatteries = 2 };

    [Fact]
    public void AdvancedYardsBuildTheAdvancedTrainingAndConstructionYards()
    {
        string[] advanced = { "Advanced Training Facility", "Advanced Construction Yard" };
        Assert.Equal(0, HandFacilities(Medium() with { AdvancedYards = false }, advanced));
        Assert.True(HandFacilities(Medium() with { AdvancedYards = true }, advanced) > 0,
            "no Advanced Training Facility or Advanced Construction Yard with AdvancedYards on, seeds 1-8");
    }

    [Fact]
    public void CovenantBatteriesBuildMordantCovenantII()
    {
        Assert.Equal(0, HandFacilities(Medium() with { CovenantBatteries = false }, "Mordant Covenant II"));
        Assert.True(HandFacilities(Medium() with { CovenantBatteries = true }, "Mordant Covenant II") > 0, "no Mordant Covenant II with CovenantBatteries on, seeds 1-8");
    }

    // Ponytail #541: rule: m2-construction §Founding a construction yard. Only a standard Construction Yard founds itself, so with AdvancedYards on
    // and the Advanced Construction Yard researched, a Hard Hand left with no construction yard (test setup: all removed on day 0, facility
    // research level 6, 5,000 refined) orders a standard one and it is founding within 10 days.
    [Fact]
    public void AdvancedYardsStillFoundAStandardConstructionYard()
    {
        // the seed was picked before the Bond changes (m3-ships-and-fighters §Troop ship changes, 2026-12-18): with them seed 1 plays another
        // game whose Hand orders neither advanced yard by day 300 (seeds 1-4: 9/0/2/2 before, 0/0/2/0 after), so the scenario keeps them off
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE, Settings = new GameSettings { TroopShipChanges = false } });
        host.Research.SetLevel(Side.Hand, ResearchKind.Facility, 6);
        var eco = host.Economy;
        eco.SetPools(Side.Hand, eco.Raw(Side.Hand), 5000);
        foreach (var id in eco.Objects.Where(o => o.Category == ObjectCategory.Facility && eco.OwnerOf(o) == Side.Hand
                     && (o.Class == "Construction Yard" || o.Class == "Advanced Construction Yard")).Select(o => o.Id).OrderBy(i => i).ToList())
            eco.RemoveObject(id);
        var p = AiLevels.For(AiLevel.Hard);
        Assert.True(p.AdvancedYards);
        var m = new AiMatch(host, p, p);
        int foundings = 0, advanced = 0;
        bool founded = false;
        while (host.Game.Day < 10 && !founded)
        {
            m.Step();
            foundings += m.Hand.Submitted.Count(o => o.Detail.Contains("founded at", StringComparison.Ordinal));
            advanced += m.Hand.Submitted.Count(o => o.Detail.StartsWith("Advanced Construction Yard founded", StringComparison.Ordinal));
            founded = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand)
                .Any(kv => host.Construction.ProjectAt(kv.Key, Praedra.Core.Construction.YardFamily.Construction) is { Founding: true });
        }
        _out.WriteLine($"founding orders {foundings}, Advanced {advanced}, founding project {founded} by day {host.Game.Day}");
        Assert.Equal(0, advanced); // an Advanced Construction Yard never founds itself: the order would be refused (NoYard) on every review
        Assert.True(founded, "the Hard Hand with AdvancedYards had no founding construction yard within 10 days");
    }
}
