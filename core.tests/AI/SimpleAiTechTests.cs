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

    // Seed 1 MedE, Medium mirror, the Hand given facility research level 6 (every yard and battery of m2-construction §Families) and 5,000
    // refined on day 0 (test setup), four Fortify worlds with two Lien-150s each: by day 300 it has ordered the class only with the switch on.
    private int HandFacilities(string cls, SimpleAiParams p)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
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
}
