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

    // Seed 4 MedE (seed 1 before 2026-12-25), Medium mirror, the Hand given facility research level 6 (every yard and battery of m2-construction §Families) and 5,000
    // refined on day 0 (test setup), four Fortify worlds with two Lien-150s each: by day 300 it has ordered the class only with the switch on.
    private int HandFacilities(string cls, SimpleAiParams p)
    {
        // the seed was picked before the Bond changes (m3-ships-and-fighters §Troop ship changes, 2026-12-18): with them seed 1 plays another
        // game whose Hand orders neither advanced yard by day 300 (seeds 1-4: 9/0/2/2 before, 0/0/2/0 after), so the scenario keeps them off.
        // Seed 4 since the extra starting pairs (m5-setup-and-victory §Starting forces, Paul 2026-12-25): with them seeds 1-8 give 0/0/0/4/2/0/0/1
        // advanced yards with the switch on (the Hand's room and income change, so it plays another game; the AI code does not change)
        var host = NewGame.Create(new NewGameOptions { Seed = 4, Preset = StartPreset.MedE, Settings = new GameSettings { TroopShipChanges = false } });
        host.Research.SetLevel(Side.Hand, ResearchKind.Facility, 6);
        host.Economy.SetPools(Side.Hand, host.Economy.Raw(Side.Hand), 5000);
        var m = new AiMatch(host, p, p);
        m.RunTo(300);
        int n = host.Economy.Objects.Count(o => o.Class == cls && host.Economy.OwnerOf(o) == Side.Hand);
        _out.WriteLine($"{cls}: {n} by day {host.Game.Day}");
        return n;
    }

    private static SimpleAiParams Medium() => AiLevels.For(AiLevel.Medium) with { FortifyWorlds = 4, FortifyBatteries = 2 };

    [Fact]
    public void AdvancedYardsBuildTheAdvancedTrainingAndConstructionYards()
    {
        var off = Medium() with { AdvancedYards = false };
        var on = Medium() with { AdvancedYards = true };
        Assert.Equal(0, HandFacilities("Advanced Training Facility", off) + HandFacilities("Advanced Construction Yard", off));
        Assert.True(HandFacilities("Advanced Training Facility", on) + HandFacilities("Advanced Construction Yard", on) > 0,
            "no Advanced Training Facility or Advanced Construction Yard with AdvancedYards on");
    }

    [Fact]
    public void CovenantBatteriesBuildMordantCovenantII()
    {
        Assert.Equal(0, HandFacilities("Mordant Covenant II", Medium() with { CovenantBatteries = false }));
        Assert.True(HandFacilities("Mordant Covenant II", Medium() with { CovenantBatteries = true }) > 0, "no Mordant Covenant II with CovenantBatteries on");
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
