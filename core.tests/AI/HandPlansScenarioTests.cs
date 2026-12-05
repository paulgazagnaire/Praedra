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
    // fighters below Limit cannot leave). The switch is off at Easy and Medium and on at Hard (Paul 2026-12-04 card "Yes, Hard only"); the
    // Pinner bot and the Hard level set the fewest ships that pin the Hearth alone with the rule's DEFAULT numbers, one ship fewer does not.
    [Fact]
    public void P1_PinnerPinsWithTheFewestShipsTheRuleNeeds()
    {
        foreach (var level in new[] { AiLevel.Easy, AiLevel.Medium })
        {
            Assert.Equal(0, AiLevels.For(level).PinHearthShips);
            Assert.False(AiLevels.For(level).HandReadsShellings);
        }
        Assert.Equal(SparringBots.PinnerShips, AiLevels.For(AiLevel.Hard).PinHearthShips);
        Assert.True(AiLevels.For(AiLevel.Hard).HandReadsShellings);
        Assert.Equal(0, new SimpleAiParams().PinHearthShips);
        Assert.False(new SimpleAiParams().HandReadsShellings);
        var pinner = SparringBots.For("Pinner", AiLevel.Hard)!;
        Assert.Equal(SparringBots.PinnerShips, pinner.PinHearthShips);
        Assert.True(pinner.HandReadsShellings);
        var hq = new HqParams();
        bool Pins(int ships) => hq.DepartureBase - hq.DepartureShipWeight * ships < hq.DepartureLimit;
        Assert.True(Pins(SparringBots.PinnerShips));
        Assert.False(Pins(SparringBots.PinnerShips - 1));
    }

    // ai tuning HandReadsShellings P2 with WinWallsForgetDays (m5-fog-and-hq §F2: a fleet in orbit sees no facilities; only Espionage writes them;
    // m3-assault check 4: two shield generators forbid a landing). Was seed 1386 of the 2026-12-01 Pinner runs: 14 Hand ships pinned the Hearth
    // at Stormfen for 1,062 days, shelling walls a 177-day-old look still showed long after they fell, and never landed. With HandReadsShellings
    // the Hand forgets an old look at the Hearth world its picture shows, as the Collective does at Charter; off, the look stands, even with the
    // pin on; a fresh look stands.
    [Fact]
    public void P2_AHandReadingItsShellingsForgetsAnOldLookAtTheHearthsWalls()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        foreach (var reads in new[] { true, false })
        {
            var (h, m) = Start(hard with { PinHearthShips = SparringBots.PinnerShips, HandReadsShellings = reads });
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
            _out.WriteLine($"reads {reads}: {hearth} forbidden {ai.AssaultForbiddenSeen(hearth)}, shields seen {ai.ShieldStrengthSeen(hearth)}");
            Assert.Equal(!reads, ai.AssaultForbiddenSeen(hearth));
            k.StampC = h.Game.Day - 30; // a look within the window stands
            Assert.True(ai.AssaultForbiddenSeen(hearth));
        }
    }

    // The test writes the Hand's picture of the Hearth at its true world, seen on the given day (m5-fog-and-hq §N5 KnownHq: the Hand learns it
    // only from its own picture), and moves the Collective's fleets off that world (none seen or met there: the pile is not drawn into a battle).
    private static string ShowHearth(GameHost h, int stamp)
    {
        string hearth = h.HqSystem!;
        var sys = h.Game.State.Fog.Of(Side.Hand).Systems;
        if (!sys.TryGetValue(hearth, out var k)) sys[hearth] = k = new SystemKnowledge();
        k.Explored = true; k.HqHere = true; k.HqStamp = stamp;
        string away = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != hearth).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).First();
        foreach (var f in h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.At == hearth)) f.At = away;
        return hearth;
    }

    // A pile of PinnerShips copies of the Hand's lightest warship class, placed by the test at the given world.
    private static Praedra.Core.Fleets.Fleet Pile(GameHost h, string at)
    {
        string cls = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Hand).SelectMany(f => f.Ships).Select(id => h.Economy.Find(id)!)
            .Where(o => h.Bombardment.Power(h.Game.State.Fleets.Values.First(f => f.Ships.Contains(o.Id))) > 0)
            .OrderBy(o => h.Fleets.ClassOf(o)!.Hull).ThenBy(o => o.Class, StringComparer.Ordinal).First().Class;
        return h.Game.State.Fleets[h.Fleets.AddFleet(Side.Hand, "Test pin pile", Enumerable.Repeat(cls, SparringBots.PinnerShips), at)];
    }

    // ai tuning PinHearthShips P3 (m5-fog-and-hq §F6 departure refusal; m1-forced-stop-and-blockade §Rule (Classic)). On the day's plan a Hand
    // pile of PinnerShips ships at home, with the Hand's picture showing the Hearth, is sent to the Hearth's world; off, it is not; on with a
    // sighting older than PinHearthMaxDays, it is not either.
    [Fact]
    public void P3_ThePlanSendsAPileToPinTheHearth()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        foreach (var (pin, maxDays, staleBy, goes) in new[] { (SparringBots.PinnerShips, 0, 400, true), (0, 0, 1, false), (SparringBots.PinnerShips, 180, 181, false), (SparringBots.PinnerShips, 180, 1, true) })
        {
            var (h, m) = Start(hard with { PinHearthShips = pin, PinHearthMaxDays = maxDays });
            var ai = m.Hand;
            string hearth = ShowHearth(h, h.Game.Day - staleBy);
            string home = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal)
                .First(x => h.Fleets.FindPath(x, hearth, h.Fleets.SpeedOf(h.Game.State.Fleets.Values.First(f => f.Side == Side.Hand && f.Ships.Count > 0))).Ok);
            var pile = Pile(h, home);
            ai.PlanDay();
            var moves = ai.Submitted.Where(o => o.Kind == "Move" && o.Detail.StartsWith($"fleet {pile.Id} ", StringComparison.Ordinal)).Select(o => o.Detail).ToList();
            _out.WriteLine($"pin {pin}, max {maxDays}, sighting {staleBy} days old: {(moves.Count > 0 ? string.Join("; ", moves) : "no move")} (Hearth {hearth})");
            Assert.Equal(goes, moves.Any(d => d.EndsWith(hearth, StringComparison.Ordinal) || d.Contains($"-> {hearth}", StringComparison.Ordinal)));
        }
    }

    // ai tuning PinHearthShips P4 (m3-assault check 4; m5-fog-and-hq §F6). The pile sits at the Hearth's world with no regiments aboard behind
    // walls a fresh look shows (no landing, no shelling without troops): pinning, it stays (no order for it); off, it leaves.
    [Fact]
    public void P4_APinStaysInOrbitInsteadOfLeaving()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        foreach (var pin in new[] { SparringBots.PinnerShips, 0 })
        {
            var (h, m) = Start(hard with { PinHearthShips = pin });
            var ai = m.Hand;
            string hearth = ShowHearth(h, h.Game.Day - 1);
            var gen = h.Data.Defenses.Classes.Where(c => c.Job == DefenseJob.ShieldGenerator && c.Shield > 0).OrderBy(c => c.Shield)
                .ThenBy(c => c.Name, StringComparer.Ordinal).First().Name;
            var k = h.Game.State.Fog.Of(Side.Hand).Systems[hearth];
            k.StampC = h.Game.Day - 1;
            k.Facilities = new SortedDictionary<string, int>(StringComparer.Ordinal) { [gen] = 2 };
            var pile = Pile(h, hearth);
            ai.PlanDay();
            var orders = ai.Submitted.Where(o => o.Detail.StartsWith($"fleet {pile.Id} ", StringComparison.Ordinal)).Select(o => o.Kind + " " + o.Detail).ToList();
            _out.WriteLine($"pin {pin}: {(orders.Count > 0 ? string.Join("; ", orders) : "no order: stays")}");
            Assert.Equal(pin == 0, orders.Any(o => o.StartsWith("Move ", StringComparison.Ordinal)));
        }
    }

    // ai tuning ReadTellsGarrison R1 (m5-fog-and-hq §N8: the side reads only its own feed). The Hand notes the enemy missions its feed shows
    // (foiled, seen inbound, detected, its own facility sabotaged) while TellSeen is kept, and nothing of its own missions, another viewer's
    // sightings, a sabotage on a world it does not hold or a facility shelled; with TellSeen not kept, none.
    [Fact]
    public void R1_TheHandNotesTheTellsItsFeedShows()
    {
        foreach (var keep in new[] { 90, 0 })
        {
            var mem = new AiMemory { Side = Side.Hand, Fog = true };
            mem.KeepAtLeast(0, 0, 0, 0, 0, 0, tellSeen: keep);
            var chars = new ValueList<int>(new[] { 7 });
            mem.Ingest(new GameEvent[]
            {
                new Praedra.Core.Missions.MissionFoiled(0, 5, 1, Side.Collective, "Alpha", 3, "Regiment"),
                new Praedra.Core.Missions.MissionFoiled(1, 5, 2, Side.Hand, "Omega", 3, "Regiment"),
                new TeamInboundSpotted(2, 6, Side.Hand, "Beta", 9, chars),
                new TeamInboundSpotted(3, 6, Side.Collective, "Omega", 9, chars),
                new AgentDetected(4, 7, Side.Hand, "Gamma", Side.Collective),
                new Praedra.Core.Economy.FacilityDestroyed(5, 8, 11, "Delta", Praedra.Core.Economy.DestroyReason.Sabotage),
                new Praedra.Core.Economy.FacilityDestroyed(6, 8, 12, "Omega", Praedra.Core.Economy.DestroyReason.Sabotage),
                new Praedra.Core.Economy.FacilityDestroyed(7, 8, 13, "Delta", Praedra.Core.Economy.DestroyReason.Bombardment),
            }, _ => false, ownWorld: s => s == "Delta");
            var told = mem.Notes.Where(n => n.Kind == AiNoteKind.TellSeen).Select(n => $"{n.System}:{n.Value}").ToArray();
            Assert.Equal(keep > 0 ? new[] { "Alpha:0", "Beta:1", "Gamma:2", "Delta:3" } : Array.Empty<string>(), told);
        }
    }

    // ai tuning ReadTellsGarrison R2. Two tells on two days at a held world make it told: the Reader (and since 2026-12-05 the Hard level) keeps
    // ReaderGarrison regiments there; a Hand with the switch off does not read them; one tell alone, or two far beyond ReadTellsRadius, tell nothing.
    [Fact]
    public void R2_TwoTellsNearAWorldRaiseItsGarrison()
    {
        var reader = SparringBots.For("Reader", AiLevel.Hard)!;
        Assert.Equal(0, new SimpleAiParams().ReadTellsGarrison);
        foreach (var level in new[] { AiLevel.Easy, AiLevel.Medium })
            Assert.Equal(0, AiLevels.For(level).ReadTellsGarrison);
        Assert.Equal(SparringBots.ReaderGarrison, AiLevels.For(AiLevel.Hard).ReadTellsGarrison); // 2026-12-05: the Hard Hand reads the tells
        var off = AiLevels.For(AiLevel.Hard) with { ReadTellsGarrison = 0 };
        foreach (var (p, tells, far, raised) in new[] { (reader, 2, false, true), (off, 2, false, false), (reader, 1, false, false), (reader, 2, true, false) })
        {
            var (h, m) = Start(p);
            var g = h.Data.Galaxy;
            string capital = Praedra.Core.Control.ControlModule.CapitalSystem;
            var held = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand && kv.Key != capital).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
            string w = held.First(x => m.Hand.GarrisonTarget(x) < SparringBots.ReaderGarrison);
            var ws = g.Get(w);
            // far: the held world farthest from w, beyond the radius
            string at = far ? g.Systems.OrderByDescending(s => (long)(s.MapX - ws.MapX) * (s.MapX - ws.MapX) + (long)(s.MapY - ws.MapY) * (s.MapY - ws.MapY)).ThenBy(s => s.Name, StringComparer.Ordinal).First().Name : w;
            var mem = h.AiMemoryFor(Side.Hand, p.UseFog);
            for (int i = 0; i < tells; i++)
                mem.Notes.Add(new AiNote { Kind = AiNoteKind.TellSeen, System = at, Day = h.Game.Day - tells + i, Floor = h.Game.Day - tells + i, Value = 0 });
            m.RunTo(h.Game.Day + 1);
            int target = m.Hand.GarrisonTarget(w);
            _out.WriteLine($"{(p == reader ? "Reader" : "off")}, {tells} tells {(far ? "far, at " + at : "at " + w)}: garrison target {target}");
            Assert.Equal(raised, target >= SparringBots.ReaderGarrison);
        }
    }
}

