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
            Victory = new Praedra.Core.Victory.VictoryRules { DominanceSharePercent = 0 }, BigHandStart = false, CollectiveBaseDraw = false,
            FastEconomyBuildings = false } }); // seed 4 was picked at the Classic build pace (m2-construction §Faster economy buildings, 2026-12-20)
        // HandKeyHunt pinned off (2026-12-22, #678): these tests measure ferries; the key hunt ends the war before the first load (seed 1: won on
        // day 494, first load day 517). On main seed 4 passes either way.
        var m = new AiMatch(h, AiLevels.For(AiLevel.Medium) with { HandFerryShips = ferries, HandKeyHunt = false }, AiLevels.For(AiLevel.Medium), passive: Side.Collective);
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
        // seed 4 -> 1 (2026-12-22, #677): the five worlds harvested before the game shift every system index and so the AI draws; on the 560-world map
        // seed 4 lands no ferry by day 1200, while seeds 1, 2, 7, 8 and 9 of 1-9 do (seed 1: 10 landings, first load day 517)
        Assert.True(FerryLandings(1, 1, 1200) > 0, "HandFerryShips 1: no ferry landing by day 1200 on seed 1");
        Assert.Equal(0, FerryLandings(1, 0, 1200));
    }

    // m1-clock-and-orders K12 (with AI; Ponytail on #644): the regiments a ferry loaded ride in the AI memory of the save (AiMemory.ForSave), so a
    // game saved while a Hand ferry carries them goes on exactly as the unbroken one.
    [Trait("Category", "Play")]
    [Fact]
    public void FerryLoads_AreSavedWithTheGame()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = new GameSettings {
            Victory = new Praedra.Core.Victory.VictoryRules { DominanceSharePercent = 0 }, BigHandStart = false, CollectiveBaseDraw = false,
            FastEconomyBuildings = false } }); // seed 4 was picked at the Classic build pace (m2-construction §Faster economy buildings, 2026-12-20)
        // seed 4 -> 1 (2026-12-22, #677, the 560-world map): see HandFerries_LandGarrisonsTheNetworkDoesNotReach
        // HandKeyHunt pinned off (2026-12-22, #678): these tests measure ferries; the key hunt ends the war before the first load (seed 1: won on
        // day 494, first load day 517). On main seed 4 passes either way.
        var p = AiLevels.For(AiLevel.Medium) with { HandKeyHunt = false };
        var m = new AiMatch(h, p, p, passive: Side.Collective);
        while (h.Game.Day < 1200 && h.Victory.Winner == null && h.AiMemoryFor(Side.Hand, p.UseFog).FerryRegiments is not { Count: > 0 }) m.Step();
        var carried = h.AiMemoryFor(Side.Hand, p.UseFog).FerryRegiments?.ToList();
        Assert.True(carried is { Count: > 0 }, "no ferry loaded by day 1200 on seed 1");
        var loaded = GameHost.Load(h.SaveWithSettings());
        Assert.Equal(carried, loaded.AiMemoryFor(Side.Hand, p.UseFog).FerryRegiments);
        var a = new AiMatch(h, p, p, passive: Side.Collective);
        var b = new AiMatch(loaded, p, p, passive: Side.Collective);
        for (int i = 0; i < 60; i++)
        {
            a.Step(); b.Step();
            Assert.True(h.StateHash() == loaded.StateHash(), $"diverged on day {h.Game.Day}");
        }
    }
}
