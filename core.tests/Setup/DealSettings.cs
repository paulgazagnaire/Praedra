using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Setup;

/// <summary>
/// Settings for tests whose subject is not the day-one deal and whose expectations were tuned on the fixed day-one files:
/// DealMode.File reproduces that deal exactly (m5-setup-and-victory §Mode Anchored, last paragraph). The DEFAULT deal is Anchored.
/// </summary>
internal static class DealSettings
{
    public static readonly GameSettings File = new() { DealMode = DealMode.File };
    /// <summary>
    /// The fixed deal plus the victory and research rules of before 2026-10-16 (<see cref="OldVictory"/>): AI tests tuned on both. Since
    /// 2026-11-20 also the start of before: no big Hand start and the Collective's base at The Shoal (BigHandStart and CollectiveBaseDraw off;
    /// the new start is measured in specs/engine/ai-notes/2026-11-20-big-hand-start.md and checked by HandStartTests and CollectiveBaseDrawTests).
    /// </summary>
    /// <summary>Leader loyalty as it was before Paul set it aside (2026-12-03): betrayal and the loyalty triggers on (Classic). For AI scenario
    /// tests whose seeded games were picked under it: they check an AI behaviour, not loyalty, and the scenario needs the same game.</summary>
    public static GameSettings ClassicLoyalty => new() { Characters = new Praedra.Core.Characters.CharacterParams { LoyaltyTriggers = true },
        Missions = new Praedra.Core.Missions.MissionParams { Betrayal = true } };
    public static GameSettings FileOldVictory => new() { DealMode = DealMode.File, Victory = OldVictory.Rules, Research = OldResearch, BigHandStart = false, CollectiveBaseDraw = false, InfluenceZones = false,
        FastEconomyBuildings = false }; // and the Classic build pace of mines, refineries and construction yards (Paul's faster pace 2026-12-20: m2-construction §Faster economy buildings)
    /// <summary>Research as before 2026-10-16: no galaxy-size scaling, blockade does not stop yards (m5-research §Defaults).</summary>
    public static Praedra.Core.Research.ResearchParams OldResearch => new() { ResearchCostScale = Praedra.Core.Research.ResearchScale.None, MissionPointsScale = Praedra.Core.Research.ResearchScale.None, BlockadeStopsResearch = false };
}
