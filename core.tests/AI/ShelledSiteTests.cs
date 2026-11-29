using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// SimpleAiParams.ShelledSitePenalty (AI trainer 2026-11-29): the Hand AI does not rebuild a mine or refinery on a world the raiders keep
/// shelling (m3-bombardment: its notes of the bombardments at its own worlds).
/// </summary>
public class ShelledSiteTests
{
    static string Charter => Praedra.Core.Control.ControlModule.CapitalSystem;

    // ai tuning ShelledSitePenalty S1: seed 1, MedA. The Hand's best mine site, with 5 bombardments there in its notes, loses to another world;
    // with the switch off (0) or for the Collective's own sites, the notes change nothing
    [Fact]
    public void S1_ShelledWorldIsNotTheMineSite()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });
        var on = new SimpleAiParams { ShelledSitePenalty = 10 };
        string? Pick(SimpleAiParams p) { var ai = new SimpleAi(h, Side.Hand, p); ai.PlanDay(); return ai.PickSite(Charter, FacilityKind.Mine); } // PlanDay reads the notes
        string? first = Pick(on);
        Assert.NotNull(first);
        int day = h.Game.Day;
        for (int i = 0; i < 5; i++)
            h.AiMemoryFor(Side.Hand, on.UseFog).Notes.Add(new AiNote { Kind = AiNoteKind.Bombardment, System = first, Day = day, Floor = day });
        string? after = Pick(on);
        Assert.NotNull(after);
        Assert.NotEqual(first, after);
        Assert.Equal(first, Pick(new SimpleAiParams()));
    }

    // ai tuning ShelledSitePenalty S2: AiLevels sets 10 at Medium and Hard, 0 at Easy
    [Fact]
    public void S2_LevelsSetThePenalty()
    {
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).ShelledSitePenalty);
        Assert.Equal(10, AiLevels.For(AiLevel.Medium).ShelledSitePenalty);
        Assert.Equal(10, AiLevels.For(AiLevel.Hard).ShelledSitePenalty);
    }
}
