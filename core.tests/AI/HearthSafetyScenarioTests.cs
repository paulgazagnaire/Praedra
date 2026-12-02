using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fog;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// Where the Collective's Hearth goes and who guards it on the way (Rooster 2026-12-01, rooster-log.md), as built scenarios on a fresh Hard
/// mirror: the test sets the Collective's picture and its regiments and checks the move the AI makes. rule: ai tuning,
/// SimpleAiParams.HearthRefugeStronger and HearthGuardInTransit; m5-fog-and-hq §F6 (MoveHq).
/// </summary>
public class HearthSafetyScenarioTests
{
    private readonly ITestOutputHelper _out;
    public HearthSafetyScenarioTests(ITestOutputHelper output) => _out = output;

    // A Hard mirror on seed 1, MedE, a few days in, with the Collective's parameters given.
    private static (GameHost Host, AiMatch M) Start(SimpleAiParams collective, int days = 3)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), collective);
        m.RunTo(days);
        return (host, m);
    }

    private static List<EconObject> LandedRegiments(GameHost h) => h.Economy.Objects
        .Where(o => o.Side == Side.Collective && o.Category == ObjectCategory.Regiment && o.Completed && o.AboardShip == 0 && o.System != null)
        .OrderBy(o => o.Id).ToList();

    // A Hand warship in the Collective's picture at the Hearth's world puts its risk at HqMoveRisk (HqRiskHere); HearthMinRegiments 99 makes
    // every other world unsafe, so a move can only be a refuge (QA-54).
    private static void Threaten(GameHost h, string hearth, int ships = 1)
    {
        string warship = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Hand && f.Ships.Count > 0).SelectMany(f => f.Ships)
            .Select(id => h.Economy.Find(id)!).Where(o => h.Fleets.ClassOf(o)!.Hull > 0).Select(o => o.Class).OrderBy(c => c, StringComparer.Ordinal).First();
        var pic = new FleetPicture { Side = Side.Hand };
        pic.Ships[warship] = ships;
        h.Game.State.Fog.Of(Side.Collective).Systems[hearth].Fleets.Add(pic);
    }

    // Seen in Maverick's evolved Hand e0042 games (MedE, seeds 1301-1396): 121 of 272 ordered Hearth moves were refuges on 0 or 1 regiment,
    // most from worlds of 8 to 15; 6 of the 8 Hearths lost fell on one. Here every regiment of the Collective stands on the Hearth's world.
    // Off: the Hearth leaves for a refuge. On: it stays, the refuge being weaker. On with the Hearth's world bare and every other world
    // holding one regiment: it still takes a refuge.
    [Fact]
    public void HearthRefugeStronger_StaysOnAStrongerWorldThanTheRefuge()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { HearthMinRegiments = 99 };
        foreach (var (stronger, bare, moves) in new[] { (false, false, true), (true, false, false), (true, true, true) })
        {
            var (h, m) = Start(hard with { HearthRefugeStronger = stronger });
            string hearth = h.HqSystem!;
            var regs = LandedRegiments(h);
            if (!bare) foreach (var o in regs) o.System = hearth;
            else
            {
                var others = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != hearth).Select(kv => kv.Key)
                    .OrderBy(s => s, StringComparer.Ordinal).ToList();
                Assert.True(regs.Count >= others.Count, $"{regs.Count} regiments for {others.Count} worlds");
                for (int i = 0; i < regs.Count; i++) regs[i].System = others[i % others.Count];
            }
            Threaten(h, hearth);
            m.Collective.PlanDay();
            var move = m.Collective.Submitted.FirstOrDefault(o => o.Kind == "MoveHq");
            _out.WriteLine($"stronger {stronger}, bare {bare}: {move?.Detail ?? "stays"}");
            Assert.Equal(moves, move != null);
            if (move != null) Assert.Contains("refuge", move.Detail, StringComparison.Ordinal);
        }
    }

    // While the Hearth travels, its destination is the Collective's critical world with the switch on: the home guard goes there (GuardSystem)
    // and it wants CriticalGarrison regiments (kept there, built toward). Off: no critical world on the way, as before.
    [Fact]
    public void HearthGuardInTransit_GuardsTheDestinationOnTheWay()
    {
        foreach (var on in new[] { false, true })
        {
            var (h, m) = Start(AiLevels.For(AiLevel.Hard) with { HearthGuardInTransit = on, SafeHearth = false });
            string from = h.HqSystem!;
            // the held world farthest from the Hearth by lanes (ties: ordinal), so the trip lasts more than a day
            string to = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != from).Select(kv => kv.Key)
                .Select(s => (S: s, P: h.Fleets.FindPath(from, s, h.Fog.HqRules.Speed))).Where(x => x.P.Ok && h.Economy.FreeEnergy(x.S) >= 1)
                .OrderByDescending(x => x.P.Systems.Count).ThenBy(x => x.S, StringComparer.Ordinal).First().S;
            h.Fog.SubmitMoveHq(Side.Collective, to);
            m.Step();
            Assert.Equal(HqStatus.InTransit, h.Game.State.Scenario.Hq.Status);
            Assert.Equal(to, h.Game.State.Scenario.Hq.Path[^1]);
            var ai = m.Collective;
            int target = ai.GarrisonTarget(to), critical = AiLevels.For(AiLevel.Hard).CriticalGarrison;
            _out.WriteLine($"on {on}: guard {ai.GuardSystem() ?? "none"}, garrison wanted at {to} {target}");
            Assert.Equal(on ? to : null, ai.GuardSystem());
            if (on) Assert.True(target >= critical, $"{to} wants {target} regiments, under CriticalGarrison {critical}");
            else Assert.True(target < critical, $"{to} wants {target} regiments with the switch off (the test no longer measures it)");
        }
    }

    // Enemy fleets on the Hearth's world a day after it moved. Off: the Hearth waits out HqMoveCooldownDays (90) and stays. On: it leaves once
    // the ships seen there weigh HearthBesiegedPinPercent (50) of what pins it (m5-fog-and-hq §F6: 5 a ship, 14 ships pin, so 7 ships), here
    // for a refuge (HearthMinRegiments 99 leaves no safe world, HearthRefugeStronger off). A lone warship, or 6, does not make it leave inside
    // the cooldown (Ponytail #490: else one light ship could make the Hearth flee again and again, each arrival costing its sector 10 support).
    [Fact]
    public void HearthBesiegedLeaves_LeavesInsideTheCooldownOnlyBeforeAPin()
    {
        foreach (var (on, ships, moves) in new[] { (false, 7, false), (true, 1, false), (true, 6, false), (true, 7, true) })
        {
            var (h, m) = Start(AiLevels.For(AiLevel.Hard) with { HearthMinRegiments = 99, HearthRefugeStronger = false, HearthBesiegedLeaves = on });
            string hearth = h.HqSystem!;
            h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = AiNoteKind.HqMoved, System = hearth, Day = h.Game.Day - 1, Floor = h.Game.Day - 1 });
            Threaten(h, hearth, ships);
            m.Collective.PlanDay();
            var move = m.Collective.Submitted.FirstOrDefault(o => o.Kind == "MoveHq");
            _out.WriteLine($"on {on}, {ships} ships: {move?.Detail ?? "stays"}");
            Assert.Equal(moves, move != null);
        }
    }
}
