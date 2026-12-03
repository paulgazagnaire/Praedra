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
    /// 2026-11-20 also the start of before: no big Hand start and the Collective's base at The Shoal (BigHandStart, BiggerHandStart and CollectiveBaseDraw off;
    /// the new start is measured in specs/engine/ai-notes/2026-11-20-big-hand-start.md and checked by HandStartTests and CollectiveBaseDrawTests).
    /// </summary>
    public static GameSettings FileOldVictory => new() { DealMode = DealMode.File, Victory = OldVictory.Rules, Research = OldResearch, BigHandStart = false, BiggerHandStart = false, CollectiveBaseDraw = false };
    /// <summary>
    /// The Hand's start before 2026-12-03: no bigger start (GameSettings.BiggerHandStart off, Paul's "Fleet and troops only"). For the AI and
    /// production tests tuned on the big start's day-one room (the bigger start leaves the Hand 5-6% of its room on MedE, 1-4% on MedA); the
    /// bigger start itself is checked by HandStartTests and measured in ai-notes/rooster-log.md (2026-12-03).
    /// </summary>
    public static GameSettings HandStartBefore1203 => new() { BiggerHandStart = false };
    /// <summary>Research as before 2026-10-16: no galaxy-size scaling, blockade does not stop yards (m5-research §Defaults).</summary>
    public static Praedra.Core.Research.ResearchParams OldResearch => new() { ResearchCostScale = Praedra.Core.Research.ResearchScale.None, MissionPointsScale = Praedra.Core.Research.ResearchScale.None, BlockadeStopsResearch = false };
}
