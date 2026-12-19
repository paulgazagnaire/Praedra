using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.AI;

// HandFerryShips (Maverick 2026-12-18, #636): with the supply network on, the Hand AI's held worlds that no training yard reaches through the
// network get their garrison by ship (Rooster's ferries, SimpleAiFerry.cs, opened for the Hand). Without them those worlds got no regiments at all:
// on the TaskForces check (seed 4) the Hand ordered 10 garrison regiments by day 1200 instead of 84 with the network off, and stalled on the last
// worlds. rule: m6-supply-network §N-6 ("AI transport work: AI trainers"); ai tuning, SimpleAiParams.HandFerryShips.
public class SimpleAiHandFerryTests
{
    [Fact]
    public void HandFerryShips_DefaultsToOne() => Assert.Equal(1, new SimpleAiParams().HandFerryShips);

    // m6-supply-network §N-6: Hand ferries carry garrisons only (no rally invasion regiments) and skip worlds shelled in the last 60 days.
    [Fact]
    public void HandFerries_GarrisonsOnly_AndNotUnderTheGuns()
    {
        Assert.False(new SimpleAiParams().HandFerryRally);
        Assert.Equal(60, new SimpleAiParams().HandFerryShelledDays);
    }

    // A Medium Hand against a Collective that gives no orders, on the TaskForces check's start (MedA, the old Hand start, capital and control
    // off, SimpleAiTaskForceTests): ferry landings the Hand ordered by the day limit.
    private static int FerryLandings(int seed, int ferries, int days)
    {
        var h = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = new GameSettings {
            Victory = new Praedra.Core.Victory.VictoryRules { DominanceSharePercent = 0 }, BigHandStart = false, CollectiveBaseDraw = false } });
        var m = new AiMatch(h, AiLevels.For(AiLevel.Medium) with { HandFerryShips = ferries }, AiLevels.For(AiLevel.Medium), passive: Side.Collective);
        int landed = 0;
        while (h.Game.Day < days && h.Victory.Winner == null)
        {
            m.Step();
            landed += m.Hand.Submitted.Count(o => o.Kind == "UnloadRegiments" && o.Detail.EndsWith("(ferry)", StringComparison.Ordinal));
        }
        return landed;
    }

    // m6-supply-network §N-6: with the switch on the Hand lands regiments from its ferries; with 0 ferries it never does.
    [Trait("Category", "Play")]
    [Fact]
    public void HandFerries_LandGarrisonsTheNetworkDoesNotReach()
    {
        Assert.True(FerryLandings(4, 1, 1200) > 0, "HandFerryShips 1: no ferry landing by day 1200 on seed 4");
        Assert.Equal(0, FerryLandings(4, 0, 1200));
    }
}
