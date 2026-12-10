using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Missions;
using Praedra.Core.Research;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// ai tuning FacilityResearchValue, SpareDesigners, HearthCovenants (Rooster 2026-12-10). The Hard Collective lost its Hearth on a bare world
/// shelled in a day or two: its facility research level was 1-2 at day 1000 (the Hand's 6), so it had no Escrow II and no Covenant II to build.
/// Its facility designer went on Diplomacy at the plain research value, sat as the Hearth's General, or waited at the rally for a fleet.
/// </summary>
public class HearthWallsTests
{
    private readonly ITestOutputHelper _out;
    public HearthWallsTests(ITestOutputHelper output) => _out = output;

    // HW1: on at Hard only, Collective-side knobs.
    [Fact]
    public void HW1_OnAtHardOnly()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(600, hard.FacilityResearchValue);
        Assert.Equal(20, hard.SpareDesigners);
        Assert.Equal(2, hard.HearthCovenants);
        var med = AiLevels.For(AiLevel.Medium);
        Assert.Equal(0, med.FacilityResearchValue);
        Assert.Equal(0, med.SpareDesigners);
        Assert.Equal(0, med.HearthCovenants);
    }

    // HW2: seed 5030 (MedE, Hard mirror): the Collective's only facility designer (Foreman, leadership 96) is the best leader for the Hearth's
    // General. Off, he takes that post and never researches; on, a near-equal leader takes it and Foreman runs facility research by day 250.
    [Fact]
    public void HW2_TheDesignerResearchesInsteadOfGuardingTheHearth()
    {
        foreach (var on in new[] { false, true })
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 5030, Preset = StartPreset.MedE });
            var coll = AiLevels.For(AiLevel.Hard);
            if (!on) coll = coll with { FacilityResearchValue = 0, SpareDesigners = 0 };
            var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), coll);
            m.RunTo(250);
            var foreman = host.Characters.InPlay.Single(c => c.Side == Side.Collective && host.Characters.ClassOf(c).Name == "Foreman");
            string? hearth = host.Game.State.Scenario.Hq.System;
            bool general = hearth != null && host.Characters.SystemGeneralOf(hearth)?.Id == foreman.Id;
            bool researching = host.Missions.Missions.Any(x => x.Kind == MissionKind.FacilityResearch && x.Characters.Contains(foreman.Id));
            _out.WriteLine($"on {on}: hearth {hearth}, Foreman general {general}, facility research {researching}, level {host.Research.Level(Side.Collective, ResearchKind.Facility)}");
            Assert.True(m.Collective.IsDesigner(foreman));
            Assert.Equal(!on, general);
            Assert.Equal(on, researching);
        }
    }

    // HW3: the Hearth's wall pieces follow research: with the facility ladder done (Escrow II, Covenant II) the next piece is the best shield
    // class, never the old Escrow I; without research no Covenant II is ever asked for.
    [Fact]
    public void HW3_TheHearthsWallsFollowResearch()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard));
        m.RunTo(3);
        string hearth = host.Game.State.Scenario.Hq.System!;
        var low = m.Collective.HearthWallPieceAt(hearth);
        _out.WriteLine($"{hearth}: level 0 piece {low}");
        Assert.NotEqual(FacilityKind.CovenantII, low);
        Assert.NotEqual(FacilityKind.EscrowII, low);
        host.Research.SetLevel(Side.Collective, ResearchKind.Facility, 6);
        var high = m.Collective.HearthWallPieceAt(hearth);
        _out.WriteLine($"{hearth}: level 6 piece {high}");
        Assert.NotNull(high);
        Assert.NotEqual(FacilityKind.EscrowI, high);
    }
}
