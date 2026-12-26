using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.AI;

// ScoutRefusedDays (Maverick 2026-12-25, Dev lead's report on #824): since squadrons on a planet fight without a ship beside them (QA-206), a
// Hand scout (a lone Bond) that met them retreated and came back to the same world again and again, because the scout's path check only knew
// armed enemy ships in the picture (group D holds regiments only) and an own retreat counted only for armed fleets. Now a world that turned an
// unarmed trip of the side away is struck off for ScoutRefusedDays. rule: ai tuning, SimpleAiParams.ScoutRefusedDays.
public class SimpleAiScoutRefusedTests
{
    [Fact]
    public void ScoutRefused_HandOnly_ByDefault()
    {
        var p = new SimpleAiParams();
        Assert.Equal(360, p.ScoutRefusedDays(Side.Hand));
        Assert.Equal(0, p.ScoutRefusedDays(Side.Collective));
        Assert.Equal(1, p.ScoutRefusedTimes);
    }

    // A Medium mirror (MedE, fog on) to the day limit: Hand battles where a lone Bond was turned away (retreated or destroyed) at a world that
    // had already turned a lone Bond away within the last 360 days.
    private static int RepeatTurnAways(int seed, int refusedDays, int days)
    {
        var h = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE });
        var p = AiLevels.For(AiLevel.Medium) with { HandScoutRefusedDays = refusedDays };
        var m = new AiMatch(h, p, p);
        var loneAt = new Dictionary<string, bool>(StringComparer.Ordinal); // lookup only: the battle under way at a system had a lone Bond for the Hand
        var lastTurnedAway = new Dictionary<string, int>(StringComparer.Ordinal); // lookup only
        int seen = 0, repeats = 0;
        while (h.Game.Day < days && h.Victory.Winner == null)
        {
            m.Step();
            var ev = h.Game.Events;
            for (; seen < ev.Count; seen++)
            {
                if (ev[seen] is BattleStarted bs)
                {
                    var units = bs.HandUnits.Items.Select(i => h.Economy.Find(i)).ToList();
                    loneAt[bs.System] = units.Count == 1 && units[0] is { Category: ObjectCategory.CapitalShip } o && o.Class.StartsWith("Bond", StringComparison.Ordinal);
                }
                else if (ev[seen] is BattleEnded be && loneAt.GetValueOrDefault(be.Result.System) && be.Result.Hand is BattleOutcome.Retreated or BattleOutcome.Annihilated)
                {
                    if (lastTurnedAway.TryGetValue(be.Result.System, out int d) && be.Day - d <= 360) repeats++;
                    lastTurnedAway[be.Result.System] = be.Day;
                }
            }
        }
        return repeats;
    }

    // With the switch off seed 3 sends lone Bonds back into worlds that turned them away 8 times by day 1600; with the default never.
    [Trait("Category", "Play")]
    [Fact]
    public void HandScouts_DoNotReturnToAWorldThatTurnedThemAway()
    {
        Assert.True(RepeatTurnAways(3, 0, 1600) >= 5, "switch off: expected the old repeated turn-aways on seed 3");
        Assert.Equal(0, RepeatTurnAways(3, 360, 1600));
    }
}
