using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Defenses;
using Praedra.Core.Fog;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// The Hand commander's plans (AI trainer "Maverick", from 2026-12-01; specs/engine/ai-notes/2026-11-26-adaptive-commander.md §3, the Hand) as
/// built scenarios: each test sets the picture the Hand AI reads on a fresh game and checks what the plan decides.
/// </summary>
public class HandPlansScenarioTests
{
    private readonly ITestOutputHelper _out;
    public HandPlansScenarioTests(ITestOutputHelper output) => _out = output;

    // A Hard mirror on seed 1, MedE, a few days in, with the Hand's parameters given.
    private static (GameHost Host, AiMatch M) Start(SimpleAiParams hand, int days = 3)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, hand, AiLevels.For(AiLevel.Hard));
        m.RunTo(days);
        return (host, m);
    }

    // ai tuning PinHearthShips P1 (m5-fog-and-hq §F6 departure refusal: an HQ under a blockade of Base - ShipWeight x ships - FighterWeight x
    // fighters below Limit cannot leave). The switch is off at every level (Dev lead 2026-12-01: a sparring tool, never a default the human
    // sees); the Pinner bot sets the fewest ships that pin the Hearth alone with the rule's DEFAULT numbers, one ship fewer does not.
    [Fact]
    public void P1_PinnerPinsWithTheFewestShipsTheRuleNeeds()
    {
        foreach (var level in new[] { AiLevel.Easy, AiLevel.Medium, AiLevel.Hard })
            Assert.Equal(0, AiLevels.For(level).PinHearthShips);
        Assert.Equal(0, new SimpleAiParams().PinHearthShips);
        Assert.Equal(SparringBots.PinnerShips, SparringBots.For("Pinner", AiLevel.Hard)!.PinHearthShips);
        var hq = new HqParams();
        bool Pins(int ships) => hq.DepartureBase - hq.DepartureShipWeight * ships < hq.DepartureLimit;
        Assert.True(Pins(SparringBots.PinnerShips));
        Assert.False(Pins(SparringBots.PinnerShips - 1));
    }

    // ai tuning PinHearthShips P2 with WinWallsForgetDays (m5-fog-and-hq §F2: a fleet in orbit sees no facilities; only Espionage writes them;
    // m3-assault check 4: two shield generators forbid a landing). Was seed 1386 of the 2026-12-01 Pinner runs: 14 Hand ships pinned the Hearth
    // at Stormfen for 1,062 days, shelling walls a 177-day-old look still showed long after they fell, and never landed. With the pin on, the
    // Hand forgets an old look at the Hearth world its picture shows, as the Collective does at Charter; off, the look stands; a fresh look stands.
    [Fact]
    public void P2_APinningHandForgetsAnOldLookAtTheHearthsWalls()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        foreach (var pin in new[] { SparringBots.PinnerShips, 0 })
        {
            var (h, m) = Start(hard with { PinHearthShips = pin });
            var ai = m.Hand;
            string hearth = h.HqSystem!;
            var gen = h.Data.Defenses.Classes.Where(c => c.Job == DefenseJob.ShieldGenerator && c.Shield > 0).OrderBy(c => c.Shield)
                .ThenBy(c => c.Name, StringComparer.Ordinal).First().Name;
            var sys = h.Game.State.Fog.Of(Side.Hand).Systems;
            if (!sys.TryGetValue(hearth, out var k)) sys[hearth] = k = new SystemKnowledge();
            k.Explored = true;
            k.StampC = h.Game.Day - hard.WinWallsForgetDays - 35;
            k.Facilities = new SortedDictionary<string, int>(StringComparer.Ordinal) { [gen] = 2 };
            ai.KnownEnemyHq = hearth; // as if the picture showed it there (set after the last plan: PlanDay rereads it)
            _out.WriteLine($"pin {pin}: {hearth} forbidden {ai.AssaultForbiddenSeen(hearth)}, shields seen {ai.ShieldStrengthSeen(hearth)}");
            Assert.Equal(pin == 0, ai.AssaultForbiddenSeen(hearth));
            k.StampC = h.Game.Day - 30; // a look within the window stands
            Assert.True(ai.AssaultForbiddenSeen(hearth));
        }
    }
}
