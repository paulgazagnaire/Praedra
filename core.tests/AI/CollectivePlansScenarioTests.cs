using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Defenses;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// The Collective commander's plans as built scenarios (AI trainer 2026-11-30, Dev lead and Ponytail on #474): each test sets the picture the
/// AI reads (its fog knowledge, its memory notes, a fleet placed by the test) on a fresh game and checks the decision the plan makes, at the
/// level's real settings. They replace six seed-scanned play tests that lost their scenario whenever another switch moved a game.
/// </summary>
public class CollectivePlansScenarioTests
{
    private readonly ITestOutputHelper _out;
    public CollectivePlansScenarioTests(ITestOutputHelper output) => _out = output;

    private const string Charter = ControlModule.CapitalSystem;

    // A Hard mirror on seed 1, MedE, a few days in (the AI has planned and remembered once), with the Collective's parameters given.
    private static (GameHost Host, AiMatch M) Start(SimpleAiParams collective, int days = 3)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), collective);
        m.RunTo(days);
        return (host, m);
    }

    // The weakest shield generator class and its shield (rule: m3-planetary-defenses, m3-bombardment §2).
    private static (string Class, int Shield) WeakestShield(GameHost h) => h.Data.Defenses.Classes
        .Where(c => c.Job == DefenseJob.ShieldGenerator && c.Shield > 0).OrderBy(c => c.Shield).ThenBy(c => c.Name, StringComparer.Ordinal)
        .Select(c => (c.Name, c.Shield)).First();

    // The test writes the Collective's look at a system's facilities (group C, m5-fog-and-hq §F1) as of the given day.
    private static void Look(GameHost h, string system, int stamp, string? shieldClass, int shields)
    {
        var k = h.Game.State.Fog.Of(Side.Collective).Systems[system];
        Assert.True(k.Explored, $"{system} is not explored by the Collective");
        k.StampC = stamp;
        k.Facilities = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (shieldClass != null && shields > 0) k.Facilities[shieldClass] = shields;
    }

    private static void Note(GameHost h, AiNoteKind kind, string system, int day, int value = 0) =>
        h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = kind, System = system, Day = day, Floor = day, Value = value });

    // ai tuning WinWallsForgetDays (m5-fog-and-hq §F2: only Espionage writes a system's facilities; m3-assault check 4: two shield generators
    // forbid a landing). Was ForgottenWallsLetTheCollectiveStrikeAnEmptyCharter (Hard mirror seed 29, 11 pins): the Collective never struck a
    // bare Charter because a look from 1600 days before still showed two shield generators. A look at Charter older than WinWallsForgetDays reads
    // as unknown, so a landing is allowed; a fresh one, or the switch off, keeps the walls; a look at any other world is never forgotten.
    [Fact]
    public void W1_AnOldLookAtCharterIsForgotten()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(365, hard.WinWallsForgetDays);
        foreach (var forget in new[] { hard.WinWallsForgetDays, 0 })
        {
            var (h, m) = Start(hard with { WinWallsForgetDays = forget });
            var ai = m.Collective;
            var (gen, shield) = WeakestShield(h);
            int today = h.Game.Day;
            string other = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand && kv.Key != Charter && h.Game.State.Fog.Of(Side.Collective).Systems.TryGetValue(kv.Key, out var k) && k.Explored)
                .Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
            Look(h, Charter, today - forget - 35, gen, 2);
            Look(h, other, today - 400, gen, 2);
            _out.WriteLine($"forget {forget}: Charter forbidden {ai.AssaultForbiddenSeen(Charter)}, shields {ai.ShieldStrengthSeen(Charter)}; {other} forbidden {ai.AssaultForbiddenSeen(other)}");
            Assert.Equal(forget == 0, ai.AssaultForbiddenSeen(Charter));
            Assert.Equal(forget == 0 ? 2 * shield : 0, ai.ShieldStrengthSeen(Charter));
            Assert.True(ai.AssaultForbiddenSeen(other), "a look at a world that does not win the game was forgotten");
            Look(h, Charter, today - 30, gen, 2); // a look within the window stands
            Assert.True(ai.AssaultForbiddenSeen(Charter));
        }
    }

    // ai tuning WinWallsForgetDays with WallsRefused (Ponytail #436; m3-assault check 4). Was ARefusedLandingTeachesTheWallsStand (Hard mirror
    // seed 13, 1180 refusals in a row without the note): a landing refused for the shields after the last look teaches the AI the walls stand,
    // though that look is old enough to forget; a refusal from before the look teaches nothing new. (AiMemory_NotesALandingRefusedForTheShields
    // checks that the refusal is noted.)
    [Fact]
    public void W2_ARefusedLandingKeepsTheWallsUp()
    {
        var (h, m) = Start(AiLevels.For(AiLevel.Hard));
        var ai = m.Collective;
        var (gen, _) = WeakestShield(h);
        int today = h.Game.Day, look = today - 400;
        Look(h, Charter, look, gen, 2);
        Note(h, AiNoteKind.WallsRefused, Charter, look - 1); // refused before the look: the old look is still forgotten
        Assert.False(ai.AssaultForbiddenSeen(Charter));
        Note(h, AiNoteKind.WallsRefused, Charter, today - 1); // refused yesterday: the walls stand
        Assert.True(ai.AssaultForbiddenSeen(Charter));
    }

    // ai tuning WinSiege (m3-assault check 4; m3-bombardment §2 hits = max(0, P - S)). Was SiegesTheWalledCharter (Medium Collective against
    // the Grinder, seed 11): the strike picker never chose a walled Charter. A pile whose shelling beats the shields seen at Charter by
    // WinSiegeMarginPower may pick it; a weaker pile may not, nor any pile another walled world, nor any with the switch off.
    [Fact]
    public void S1_APileThatOutShellsTheWallsMaySiegeCharter()
    {
        var medium = AiLevels.For(AiLevel.Medium);
        Assert.True(medium.WinSiege && AiLevels.For(AiLevel.Hard).WinSiege);
        foreach (var siege in new[] { true, false })
        {
            var (h, m) = Start(medium with { WinSiege = siege });
            var ai = m.Collective;
            var (gen, shield) = WeakestShield(h);
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            Assert.True(ai.AssaultForbiddenSeen(Charter));
            int seen = ai.ShieldStrengthSeen(Charter), margin = medium.WinSiegeMarginPower;
            Assert.Equal(2 * shield, seen);
            string other = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand && kv.Key != Charter).Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
            Assert.Equal(siege, ai.WinSiegeFits(Charter, seen + margin + 1));
            Assert.False(ai.WinSiegeFits(Charter, seen + margin));
            Assert.False(ai.WinSiegeFits(other, 10_000));
        }
    }

    // ai tuning ShieldsFeltDays and RaidShieldsSeen (m3-bombardment §2 hits = max(0, P - S); m5-fog-and-hq §F2: a fleet in orbit sees no
    // facilities). Was ShieldsFeltStopsShellingForNoHits (walled Medium Hand, seed 1, day 1200: 8 shellings for no hits off, 1 on): a raid
    // whose power a shelling since the last look met for no hits is not worth it, a stronger one is; a pile with Wreckers aboard may go. Off,
    // or with a look newer than the shelling, the picture stands and the raid goes.
    [Fact]
    public void R1_ARaidThatGotNoHitsIsNotRepeatedWithNoMorePower()
    {
        var medium = AiLevels.For(AiLevel.Medium);
        Assert.True(medium.ShieldsFeltDays > 0 && medium.RaidShieldsSeen);
        foreach (var on in new[] { true, false })
        {
            var (h, m) = Start(on ? medium : medium with { ShieldsFeltDays = 0, RaidShieldsSeen = false });
            var ai = m.Collective;
            int today = h.Game.Day;
            string world = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand && kv.Key != Charter && h.Game.State.Fog.Of(Side.Collective).Systems.TryGetValue(kv.Key, out var k) && k.Explored)
                .Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
            const int failed = 30; // the power of a shelling there that got no hits
            Look(h, world, today - 20, null, 0); // the last look showed no shields
            Note(h, AiNoteKind.ShieldsFelt, world, today - 5, failed);
            _out.WriteLine($"on {on}: {world} shields seen {ai.ShieldStrengthSeen(world)}");
            Assert.Equal(on ? failed : 0, ai.ShieldStrengthSeen(world));
            Assert.Equal(!on, ai.RaidShieldsOk(world, failed, wreck: false));
            Assert.True(ai.RaidShieldsOk(world, failed + 1, wreck: false));
            Assert.True(ai.RaidShieldsOk(world, failed, wreck: true));
            Look(h, world, today - 2, null, 0); // a look since the shelling: the picture stands
            Assert.Equal(0, ai.ShieldStrengthSeen(world));
        }
    }

    // ai tuning GuardedOriginWait (QA-136; m5-missions §Guards, orbit leaving check: a team setting out to another system from a world with enemy
    // fleets and no own Lien-150 is checked by every ship there). Was NoMissionSetsOutPastEnemyShips (QA's seed 8383, 15 leaders taken in mission
    // duels by day 1000 without it): with a Hand fleet placed over a Collective world, a leader standing there is sent on no mission elsewhere,
    // and the day's plan starts none from there; off, the same job is worth sending.
    [Fact]
    public void G1_NoTeamSetsOutUnderEnemyShips()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.GuardedOriginWait);
        var sab = Praedra.Core.Missions.MissionKind.Sabotage;
        foreach (var wait in new[] { true, false })
        {
            var (h, m) = Start(hard with { GuardedOriginWait = wait }, days: 1);
            var ai = m.Collective;
            var hand = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).ToList();
            // a free Collective leader on a held world with no fleets there, and a Hand world the planner would send him to
            var (c, target) = h.Characters.InPlay.Where(x => x.Side == Side.Collective && x.Status == Praedra.Core.Characters.CharacterStatus.Free
                    && x.System != null && x.Transit == null && x.AttachedFleet == 0 && h.Fleets.OwnerOf(x.System) == Side.Collective && !h.Fleets.FleetsAt(x.System).Any())
                .OrderBy(x => x.Id).SelectMany(x => hand.Select(t => (x, t))).FirstOrDefault(p => ai.ExpectedAt(p.x, sab, p.t, null, 1000) is > 0);
            Assert.True(c != null, "no free Collective leader on a held world with a Sabotage worth sending: " + string.Join(", ", h.Characters.InPlay.Where(x => x.Side == Side.Collective)
                .OrderBy(x => x.Id).Select(x => $"{x.Id} {x.Status} {x.System} t{x.Transit != null} f{x.AttachedFleet} o{h.Fleets.OwnerOf(x.System ?? "")} n{(x.System == null ? -1 : h.Fleets.FleetsAt(x.System).Count())}")));
            string origin = c.System!;
            int warship = h.Fleets.AddFleet(Side.Hand, "Test guard", new[] { "Mandate" }, origin);
            h.Game.Step(); // the Collective's picture of its own world's orbit shows the fleet
            Assert.Contains(h.Fleets.FleetsAt(origin), f => f.Id == warship);
            ai.PlanDay();
            long? worth = ai.ExpectedAt(c, sab, target, null, 1000);
            var fromOrigin = h.Game.Queue.OfType<Praedra.Core.Missions.StartMissionOrder>().Where(o => o.Side == Side.Collective && o.TargetSystem != origin
                && o.Characters.Any(id => h.Characters.Get(id)?.System == origin)).ToList();
            _out.WriteLine($"wait {wait}: leader {c.Id} at {origin}, Sabotage at {target} worth {worth?.ToString() ?? "none"}; missions from {origin} today {fromOrigin.Count}");
            if (wait)
            {
                Assert.Null(worth);
                Assert.Empty(fromOrigin);
            }
            else Assert.True(worth > 0);
        }
    }

    // ai tuning CampaignSkipWon (Rooster 2026-11-30, plan sense). Was CampaignSkipWon_NoFrontOpensInASectorAlreadyWon (Hard mirror seed 7, 9 to
    // 49 one-day fronts by day 1600): a new front never goes to a sector the Collective already holds CampaignHoldPercent of. Here the test
    // gives the Collective one world of a sector the picker likes and lowers the bar to 1%, so that sector counts as won: off, the picker's
    // draws still include it; on, never, and it still finds other sectors.
    [Fact]
    public void C1_NoFrontInASectorAlreadyWon()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.CampaignSkipWon);
        SortedSet<string> Picks(bool skip, Func<GameHost, string?> give, out string? won)
        {
            var (h, m) = Start(hard with { CampaignSkipWon = skip, CampaignHoldPercent = 1, CampaignChoices = 6 });
            won = give(h);
            var picks = new SortedSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 60; i++) if (m.Collective.PickCampaignSector(null, Array.Empty<string>()) is { } s) picks.Add(s);
            return picks;
        }
        var first = Picks(false, _ => null, out _);
        Assert.NotEmpty(first);
        // the first sector the picker draws (ordinal) gets one populated Hand world flipped to the Collective (other Hand worlds stay there)
        string sector = first.First();
        string? Give(GameHost h)
        {
            string w = h.Data.Galaxy.Systems.Where(s => s.Sector == sector && h.Fleets.OwnerOf(s.Name) == Side.Hand && s.Name != Charter && h.Economy.SlotsOf(s.Name).Populated)
                .Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal).First();
            h.Fleets.SetOwner(w, Side.Collective);
            Assert.Contains(h.Data.Galaxy.Systems, s => s.Sector == sector && h.Fleets.OwnerOf(s.Name) == Side.Hand); // an enemy world is left to fight for
            return sector;
        }
        var off = Picks(false, Give, out _); var on = Picks(true, Give, out _);
        _out.WriteLine($"{sector} given a Collective world. off: {string.Join(", ", off)}; on: {string.Join(", ", on)}");
        Assert.Contains(sector, off);
        Assert.DoesNotContain(sector, on);
        Assert.NotEmpty(on);
    }
}
