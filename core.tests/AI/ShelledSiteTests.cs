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

    static readonly SimpleAiParams On = new() { ShelledSitePenalty = 10 };

    // PlanDay reads the notes before the pick
    static string? Pick(GameHost h, Side side, string from, SimpleAiParams p) { var ai = new SimpleAi(h, side, p); ai.PlanDay(); return ai.PickSite(from, FacilityKind.Mine); }

    static void Shell(GameHost h, Side side, string system, int times, Side? bomber)
    {
        int day = h.Game.Day;
        for (int i = 0; i < times; i++)
            h.AiMemoryFor(side, On.UseFog).Notes.Add(new AiNote { Kind = AiNoteKind.Bombardment, System = system, Day = day, Floor = day, Bomber = bomber });
    }

    static GameHost Game() => NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });

    // ai tuning ShelledSitePenalty S1: seed 1, MedA. The Hand's best mine site, with 5 enemy bombardments there in its notes (and 5 with no
    // shooter, as older saves note them), loses to another world; with the switch off (0) the notes change nothing
    [Theory]
    [InlineData(Side.Collective)]
    [InlineData(null)]
    public void S1_ShelledWorldIsNotTheMineSite(Side? bomber)
    {
        var h = Game();
        string? first = Pick(h, Side.Hand, Charter, On);
        Assert.NotNull(first);
        Shell(h, Side.Hand, first!, 5, bomber);
        string? after = Pick(h, Side.Hand, Charter, On);
        Assert.NotNull(after);
        Assert.NotEqual(first, after);
        Assert.Equal(first, Pick(h, Side.Hand, Charter, new SimpleAiParams()));
    }

    // ai tuning ShelledSitePenalty S1: the Collective's own sites ignore the switch (Hand only)
    [Fact]
    public void S1_CollectiveSitesIgnoreTheNotes()
    {
        var h = Game();
        string from = CollectiveWorld(h);
        string? first = Pick(h, Side.Collective, from, On);
        Assert.NotNull(first);
        Shell(h, Side.Collective, first!, 5, Side.Hand);
        Assert.Equal(first, Pick(h, Side.Collective, from, On));
    }

    // ai tuning ShelledSitePenalty S3: the Hand's own shellings of a world (one it shelled, then took) do not count against it as a site
    [Fact]
    public void S3_OwnShellingsDoNotCount()
    {
        var h = Game();
        string? first = Pick(h, Side.Hand, Charter, On);
        Assert.NotNull(first);
        Shell(h, Side.Hand, first!, 5, Side.Hand);
        Assert.Equal(first, Pick(h, Side.Hand, Charter, On));
    }

    // ai tuning ShelledSitePenalty S4: a Hand shelled at every world still picks a site (the penalty ranks sites, it never rules one out)
    [Fact]
    public void S4_FullyShelledHandStillPicks()
    {
        var h = Game();
        foreach (var s in h.Data.Galaxy.Systems.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal)) Shell(h, Side.Hand, s, 5, Side.Collective);
        Assert.NotNull(Pick(h, Side.Hand, Charter, On));
    }

    static string CollectiveWorld(GameHost h) =>
        h.Data.Galaxy.Systems.Select(x => x.Name).Where(n => h.Fleets.OwnerOf(n) == Side.Collective).OrderBy(x => x, StringComparer.Ordinal).First();

    // ai tuning ShelledSitePenalty S2: AiLevels sets 10 at Medium and Hard, 0 at Easy
    [Fact]
    public void S2_LevelsSetThePenalty()
    {
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).ShelledSitePenalty);
        Assert.Equal(10, AiLevels.For(AiLevel.Medium).ShelledSitePenalty);
        Assert.Equal(10, AiLevels.For(AiLevel.Hard).ShelledSitePenalty);
    }
}
