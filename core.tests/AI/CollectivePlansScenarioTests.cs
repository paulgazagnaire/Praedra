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
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE, Settings = new GameSettings { InfluenceZones = false } });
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
        var (gen, shield) = WeakestShield(h);
        int today = h.Game.Day, look = today - 400;
        Look(h, Charter, look, gen, 2);
        Note(h, AiNoteKind.WallsRefused, Charter, look - 1); // refused before the look: the old look is still forgotten
        Assert.False(ai.AssaultForbiddenSeen(Charter));
        Note(h, AiNoteKind.WallsRefused, Charter, today - 1); // refused yesterday: the walls stand
        Assert.True(ai.AssaultForbiddenSeen(Charter));
        Assert.Equal(2 * shield, ai.ShieldStrengthSeen(Charter)); // the refusal keeps the old look's shields (Ponytail #475)
    }

    // ai tuning RefusedWallsFloor (Rooster 2026-12-01; m3-assault check 4: two or more shield generators forbid a landing). A look at Charter
    // that showed no shields, then a landing refused for the shields: the walls stand, and the shields seen are at least two of the weakest
    // generator class, not 0 (the siege muster's need was WinSiegeMarginPower + 1). A refusal from before the look adds nothing; off, 0.
    [Fact]
    public void W3_ARefusedLandingMeansTwoGeneratorsAtLeast()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.RefusedWallsFloor);
        foreach (var floor in new[] { true, false })
        {
            var (h, m) = Start(hard with { RefusedWallsFloor = floor });
            var ai = m.Collective;
            var (_, shield) = WeakestShield(h);
            int today = h.Game.Day;
            Look(h, Charter, today - 10, null, 0);
            Note(h, AiNoteKind.WallsRefused, Charter, today - 11); // refused before the look: nothing new
            Assert.False(ai.AssaultForbiddenSeen(Charter));
            Assert.Equal(0, ai.ShieldStrengthSeen(Charter));
            Note(h, AiNoteKind.WallsRefused, Charter, today - 1); // refused since the look
            Assert.True(ai.AssaultForbiddenSeen(Charter));
            _out.WriteLine($"floor {floor}: shields seen {ai.ShieldStrengthSeen(Charter)} (weakest generator {shield})");
            Assert.Equal(floor ? 2 * shield : 0, ai.ShieldStrengthSeen(Charter));
        }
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
    // duels by day 1000 without it): with a Hand fleet placed over a Collective world, a leader standing there is worth sending on no mission elsewhere;
    // off, the same job is worth sending. (Whether the day's plan then sends him depends on the other jobs; the planner's value is the guard.)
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
            _out.WriteLine($"wait {wait}: leader {c.Id} at {origin}, Sabotage at {target} worth {worth?.ToString() ?? "none"}");
            if (wait) Assert.Null(worth);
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
    // ai tuning SiegeMusterPercent (Rooster 2026-11-30; m3-bombardment §2 hits = max(0, P - S), so only a combined pile breaks the walls).
    // Was SiegeMuster_GathersAPileThatBreaksCharter (Hard mirror seeds 41 and 110, pinned three times in a week). On seed 1 at day 3 the Hard
    // Collective holds its rally, one armed fleet stands there and one flies there. The muster is on only while the win target is walled as
    // seen and the fleets it can call shell SiegeMusterPercent of the siege's need (the shields seen + WinSiegeMarginPower + 1); off with no
    // walls seen, with the switch off, or one percent short.
    [Fact]
    public void M1_TheMusterGathersOnlyWhenTheCallableFleetsCanBreakTheWalls()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(70, hard.SiegeMusterPercent);
        var (h, m) = Start(hard);
        var ai = m.Collective;
        var (gen, shield) = WeakestShield(h);
        string rally = ai.Rally()!;
        Assert.Equal(Side.Collective, h.Game.State.SystemOwners[rally]);
        long power = ai.MusterCallablePower(rally);
        Assert.True(power > 0, "no callable shelling power on day 3");

        Look(h, Charter, h.Game.Day - 1, null, 0); // no walls seen: nothing to gather for
        Assert.Null(ai.SiegeMuster(fresh: true));

        Look(h, Charter, h.Game.Day - 1, gen, 2);
        int need = ai.ShieldStrengthSeen(Charter) + hard.WinSiegeMarginPower + 1;
        Assert.Equal(2 * shield + hard.WinSiegeMarginPower + 1, need);
        // the real Hard level: 70% of the need is far beyond two small fleets on day 3
        Assert.True(power * 100 < (long)need * hard.SiegeMusterPercent);
        Assert.Null(ai.SiegeMuster(fresh: true));

        int fits = (int)(power * 100 / need); // the largest percent the callable fleets meet
        Assert.True(fits >= 1, $"power {power} against need {need}");
        foreach (var (percent, on) in new[] { (fits, true), (fits + 1, false), (0, false) })
        {
            var (h2, m2) = Start(hard with { SiegeMusterPercent = percent, SiegeMusterCycleDays = 0 }); // the release window apart (M3)
            Look(h2, Charter, h2.Game.Day - 1, gen, 2);
            var sm = m2.Collective.SiegeMuster(fresh: true);
            _out.WriteLine($"percent {percent}: power {power}, need {need}, muster {(sm is { } x ? $"at {x.Rally} for {x.Need}" : "off")}");
            Assert.Equal(on, sm != null);
            if (sm is { } y) { Assert.Equal(rally, y.Rally); Assert.Equal(need, y.Need); }
        }
    }

    // ai tuning SiegeMusterPercent, the callable fleets (Ponytail #473): a fleet counts only while it can come. On seed 1 at day 3 a fleet stands
    // at the rally and one flies to it. A fleet whose hull is below RepairBelowPercent goes to repair, a fleet guarding the home world stays, and
    // a fleet flying elsewhere is out on its own errand: none of them counts, so a pile never waits at the rally for them.
    [Fact]
    public void M2_OnlyFleetsThatCanComeCount()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { SiegeMusterCountAll = false }; // the callable count (M5: the Hard level counts the whole fit navy)
        var (h, m) = Start(hard);
        var ai = m.Collective;
        string rally = ai.Rally()!;
        var fleets = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Ships.Count > 0 && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).ToList();
        var here = fleets.First(f => f.Transit == null && f.At == rally);
        var flying = fleets.First(f => f.Transit != null && f.Transit.Path[^1] == rally);
        string? guard = ai.GuardSystem();
        Assert.NotEqual(rally, guard);
        Assert.True(ai.MusterCallable(here, rally, guard));
        Assert.True(ai.MusterCallable(flying, rally, guard));
        string elsewhere = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != rally).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).First();
        // seen from another rally: a fleet idle on a held world comes, unless that world is the guard world (its home guard stays)
        Assert.True(ai.MusterCallable(here, elsewhere, guard: null));
        Assert.False(ai.MusterCallable(here, elsewhere, guard: here.At), "a fleet on the guard world was called away");
        Assert.True(ai.MusterCallable(here, rally, guard: here.At), "the rally is the guard world: its fleets are there already");
        Assert.False(ai.MusterCallable(flying, elsewhere, guard), "a fleet flying to another world was counted");
        long before = ai.MusterCallablePower(rally);
        foreach (var id in here.Ships) { var o = h.Economy.Find(id)!; o.Hull = o.Hull * (hard.RepairBelowPercent - 1) / 100; } // rule: ai tuning, RepairBelowPercent
        Assert.False(ai.MusterCallable(here, rally, guard), "a fleet due for repair was counted");
        Assert.Equal(before - h.Bombardment.Power(here), ai.MusterCallablePower(rally));
    }

    // ai tuning SiegeMusterCycleDays (#473, #476): at the Hard level the muster is off in the release window, so a pile never waits for good.
    // Same scenario as M1 with the percent met. Both arms are forced, whatever the day (Ponytail #480): a cycle of 1 clamps the hold to 0 days,
    // so every day is released and the muster is off; a cycle of 0 is no bound, so it is on. SiegeMuster_ReleaseWindowMovesWithTheGamePlan
    // pins the window's maths; this proves SiegeMuster consults it. The Hard window on this day is checked too, as a bonus.
    [Fact]
    public void M3_TheMusterReleasesItsPilesInTheWindow()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        var (h0, m0) = Start(hard);
        string rally = m0.Collective.Rally()!;
        long power = m0.Collective.MusterCallablePower(rally);
        var (gen, shield) = WeakestShield(h0);
        int need = 2 * shield + hard.WinSiegeMarginPower + 1;
        var p = hard with { SiegeMusterPercent = (int)(power * 100 / need) };
        (string Rally, int Need)? Muster(SimpleAiParams q, out SimpleAi ai)
        {
            var (h, m) = Start(q); // same seed and day as h0: the same fleets, so power and need hold here too
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            ai = m.Collective;
            return ai.SiegeMuster(fresh: true);
        }
        Assert.Null(Muster(p with { SiegeMusterCycleDays = 1 }, out _)); // released every day: off
        Assert.NotNull(Muster(p with { SiegeMusterCycleDays = 0 }, out _)); // no bound: on
        var hardDay = Muster(p, out var ai3);
        bool released = ai3.SiegeMusterReleased();
        _out.WriteLine($"Hard window: released {released}, muster {(hardDay != null ? "on" : "off")}");
        Assert.Equal(!released, hardDay != null);
    }

    // ai tuning SiegeMusterPercent, the piles (#473; was covered only by the seeded SiegeMuster_GathersAPileThatBreaksCharter, Ponytail #480).
    // With the muster on (M1's percent, no release window): a pile at the rally too weak to break the walls alone waits there (held, no order);
    // a weak armed pile on another held world is sent to the rally (a Move order there); a pile that shells the whole need on its own is not
    // held and goes its own way; with the muster off nothing is held.
    [Fact]
    public void M4_WeakPilesWaitAtTheRallyStrongOnesGo()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        var (h0, m0) = Start(hard);
        var ai0 = m0.Collective;
        string rally = ai0.Rally()!;
        long power = ai0.MusterCallablePower(rally);
        var (gen, shield) = WeakestShield(h0);
        int need = 2 * shield + hard.WinSiegeMarginPower + 1;
        var p = hard with { SiegeMusterPercent = (int)(power * 100 / need), SiegeMusterCycleDays = 0 };

        var (h, m) = Start(p); // same seed and day as h0: the same fleets
        var ai = m.Collective;
        Look(h, Charter, h.Game.Day - 1, gen, 2);
        var here = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Transit == null && f.At == rally && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).First();
        string? guard = ai.GuardSystem();
        string elsewhere = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != rally && kv.Key != guard).Select(kv => kv.Key)
            .OrderBy(x => x, StringComparer.Ordinal).First(s => h.Fleets.FindPath(s, rally, h.Fleets.SpeedOf(here)).Ok);
        var classes = here.Ships.Select(id => h.Economy.Find(id)!.Class).ToList();
        int copies = need / h.Bombardment.Power(here) + 1; // enough of the same ships to shell the whole need alone
        var weak = h.Game.State.Fleets[h.Fleets.AddFleet(Side.Collective, "Test weak pile", classes, elsewhere)];
        var strong = h.Game.State.Fleets[h.Fleets.AddFleet(Side.Collective, "Test strong pile", Enumerable.Repeat(classes, copies).SelectMany(c => c), elsewhere)];
        Assert.True(h.Bombardment.Power(weak) < need && h.Bombardment.Power(strong) >= need, $"weak {h.Bombardment.Power(weak)}, strong {h.Bombardment.Power(strong)}, need {need}");
        var sm = ai.SiegeMuster(fresh: true); // the new piles are callable too: still on, at the rally, for the need
        Assert.Equal((rally, need), sm);

        int orders = ai.Submitted.Count;
        Assert.True(ai.SiegeMusterHolds(here, new[] { here }, 1, rally), "a weak pile at the rally was not held");
        Assert.Equal(orders, ai.Submitted.Count); // held: no order
        Assert.False(ai.SiegeMusterHolds(strong, new[] { strong }, 1, elsewhere), "a pile that breaks the walls alone was held");
        Assert.Equal(orders, ai.Submitted.Count);
        Assert.True(ai.SiegeMusterHolds(weak, new[] { weak }, 1, elsewhere), "a weak pile elsewhere was not sent to the rally");
        var sent = ai.Submitted.Skip(orders).ToList();
        _out.WriteLine($"rally {rally}, need {need}; weak pile at {elsewhere}: {string.Join("; ", sent.Select(o => o.Kind + " " + o.Detail))}");
        Assert.Contains(sent, o => o.Kind == "Move" && o.Detail.StartsWith($"fleet {weak.Id} {elsewhere} -> ", StringComparison.Ordinal) && o.Detail.Contains(rally, StringComparison.Ordinal));
        Assert.False(ai.SiegeMusterHolds(here, new[] { here }, 0, rally), "an unarmed pile was held");

        var (h2, m2) = Start(p with { SiegeMusterPercent = 0 }); // the switch off: nothing waits
        Look(h2, Charter, h2.Game.Day - 1, gen, 2);
        var here2 = h2.Game.State.Fleets[here.Id];
        Assert.False(m2.Collective.SiegeMusterHolds(here2, new[] { here2 }, 1, rally));
    }

    // ai tuning SiegeMusterCountAll (Rooster 2026-12-01, rooster-log.md): at the Hard level the gate counts every armed fleet fit to fight but
    // the home guard, wherever it stands or flies: in open games the callable part was about a tenth of the navy, so the gate never opened.
    // Same scenario as M2: a fleet flying to another world now counts for this rally too; the home guard, a fleet flying to the guard world (it
    // joins the home guard there, Ponytail #484) and a fleet due for repair still do not; and the Hard count is at least the callable one.
    [Fact]
    public void M5_TheHardGateCountsTheWholeFitNavy()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.SiegeMusterCountAll);
        var (h, m) = Start(hard);
        var ai = m.Collective;
        string rally = ai.Rally()!;
        var fleets = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Ships.Count > 0 && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).ToList();
        var here = fleets.First(f => f.Transit == null && f.At == rally);
        var flying = fleets.First(f => f.Transit != null && f.Transit.Path[^1] == rally);
        string? guard = ai.GuardSystem();
        string elsewhere = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != rally).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).First();
        Assert.True(ai.MusterCallable(flying, elsewhere, guard), "a fleet flying to another world was not counted");
        Assert.True(ai.MusterCallable(here, elsewhere, guard: null));
        Assert.False(ai.MusterCallable(here, elsewhere, guard: here.At), "the home guard was counted");
        Assert.False(ai.MusterCallable(flying, elsewhere, guard: flying.Transit!.Path[^1]), "a fleet flying to the guard world was counted"); // Ponytail #484
        var (h1, m1) = Start(hard with { SiegeMusterCountAll = false }); // same seed and day: the same fleets
        long all = ai.MusterCallablePower(elsewhere), callable = m1.Collective.MusterCallablePower(elsewhere);
        _out.WriteLine($"for {elsewhere}: whole fit navy {all}, callable {callable}");
        Assert.True(all > callable, "the whole fit navy counted no more than the callable fleets");
        foreach (var id in flying.Ships) { var o = h.Economy.Find(id)!; o.Hull = o.Hull * (hard.RepairBelowPercent - 1) / 100; } // rule: ai tuning, RepairBelowPercent
        Assert.False(ai.MusterCallable(flying, elsewhere, guard), "a fleet due for repair was counted");
    }
    // ai tuning SiegeMusterStrike (Rooster 2026-12-01, rooster-log.md). Same scenario as M4 with the muster on: a pile at the rally that shells
    // the whole need and carries the regiments Charter wants goes to Charter (a Move order there). Short of the need, short of the regiments, or
    // with the switch off, it does not (it picks its target like any other, PickTarget, whose tie-break keeps the choice varied per game).
    [Fact]
    public void M6_AReadyPileStrikesCharter()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        var (h0, m0) = Start(hard);
        string rally = m0.Collective.Rally()!;
        long power = m0.Collective.MusterCallablePower(rally);
        var (gen, shield) = WeakestShield(h0);
        int need = 2 * shield + hard.WinSiegeMarginPower + 1;
        Assert.True(hard.SiegeMusterStrike);
        var p = hard with { SiegeMusterPercent = (int)(power * 100 / need), SiegeMusterCycleDays = 0 };
        foreach (var (strike, strong, troops, goes) in new[] { (true, true, true, true), (true, false, true, false), (true, true, false, false), (false, true, true, false) })
        {
            var (h, m) = Start(p with { SiegeMusterStrike = strike }); // same seed and day as h0: the same fleets
            var ai = m.Collective;
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            var here = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Transit == null && f.At == rally && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).First();
            var classes = here.Ships.Select(id => h.Economy.Find(id)!.Class).ToList();
            int copies = strong ? need / h.Bombardment.Power(here) + 1 : 1;
            var pile = h.Game.State.Fleets[h.Fleets.AddFleet(Side.Collective, "Test siege pile", Enumerable.Repeat(classes, copies).SelectMany(c => c), rally)];
            int boarded = 0;
            if (troops) // the test boards the Collective's regiments onto the pile's ships (the troops package loads them; set directly here)
            {
                var slots = pile.Ships.SelectMany(id => Enumerable.Repeat(id, h.Fleets.ClassOf(h.Economy.Find(id)!)!.TroopCapacity)).ToList();
                foreach (var o in h.Economy.Objects.Where(o => o.Side == Side.Collective && o.Category == Praedra.Core.Economy.ObjectCategory.Regiment && o.Completed && o.AboardShip == 0)
                             .OrderBy(o => o.Id).Take(slots.Count).ToList())
                { o.AboardShip = slots[boarded++]; o.System = null; }
            }
            Assert.Equal((rally, need), ai.SiegeMuster(fresh: true));
            int orders = ai.Submitted.Count;
            bool went = ai.SiegeMusterStrikes(pile, new List<Praedra.Core.Fleets.Fleet> { pile }, rally);
            var sent = ai.Submitted.Skip(orders).ToList();
            _out.WriteLine($"strike {strike}, shell {h.Bombardment.Power(pile)}/{need}, regiments aboard {boarded}: {(went ? string.Join("; ", sent.Select(o => o.Kind + " " + o.Detail)) : "stays")}");
            Assert.Equal(goes, went);
            if (goes) Assert.Contains(sent, o => o.Kind == "Move" && o.Detail.StartsWith($"fleet {pile.Id} {rally} -> ", StringComparison.Ordinal) && o.Detail.Contains(Charter, StringComparison.Ordinal));
            else Assert.Equal(orders, ai.Submitted.Count);
        }
    }
    // ai tuning SiegeMusterStrike through the day's plan (Dev lead on #485: M6 calls the check directly). Same scenario as M6's first case: on
    // the day's plan (PlanDay, DecideOwn) the pile at the rally that shells the need with regiments aboard is sent toward Charter; with the
    // switch off it is not sent there on this day. The fronts open from day one here (OpeningFrontDelayDays 0): with no front yet the day's
    // plan sends a pile toward Charter whatever the switch (Rooster 2026-12-02), so the contrast needs the fronts M7 was built with.
    [Fact]
    public void M7_TheDaysPlanSendsTheReadyPileToCharter()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { OpeningFrontDelayDays = 0 };
        var (h0, m0) = Start(hard);
        string rally = m0.Collective.Rally()!;
        long power = m0.Collective.MusterCallablePower(rally);
        var (gen, shield) = WeakestShield(h0);
        int need = 2 * shield + hard.WinSiegeMarginPower + 1;
        var p = hard with { SiegeMusterPercent = (int)(power * 100 / need), SiegeMusterCycleDays = 0 };
        foreach (var strike in new[] { true, false })
        {
            var (h, m) = Start(p with { SiegeMusterStrike = strike }); // same seed and day as h0: the same fleets
            var ai = m.Collective;
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            var here = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Transit == null && f.At == rally && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).First();
            var classes = here.Ships.Select(id => h.Economy.Find(id)!.Class).ToList();
            var pile = h.Game.State.Fleets[h.Fleets.AddFleet(Side.Collective, "Test siege pile", Enumerable.Repeat(classes, need / h.Bombardment.Power(here) + 1).SelectMany(c => c), rally)];
            var slots = pile.Ships.SelectMany(id => Enumerable.Repeat(id, h.Fleets.ClassOf(h.Economy.Find(id)!)!.TroopCapacity)).ToList();
            int boarded = 0;
            foreach (var o in h.Economy.Objects.Where(o => o.Side == Side.Collective && o.Category == Praedra.Core.Economy.ObjectCategory.Regiment && o.Completed && o.AboardShip == 0)
                         .OrderBy(o => o.Id).Take(slots.Count).ToList())
            { o.AboardShip = slots[boarded++]; o.System = null; }
            ai.PlanDay();
            var toCharter = ai.Submitted.Where(o => o.Kind == "Move" && o.Detail.Contains($" {rally} -> ", StringComparison.Ordinal) && o.Detail.Contains(Charter, StringComparison.Ordinal)).ToList();
            _out.WriteLine($"strike {strike}: {(toCharter.Count > 0 ? string.Join("; ", toCharter.Select(o => o.Detail)) : "no move toward Charter")}");
            Assert.Equal(strike, toCharter.Count > 0);
        }
    }
    // ai tuning SiegeMusterFinishing (Dev lead 2026-12-28). The Medium Collective gathers for Charter only once it is far ahead: it holds at least
    // FinishWhenAheadRatio (5) times the worlds it knows the Hand to hold. The picture is set to exactly a fifth of its own worlds (on) and to one
    // more (off); with the switch off the gathering does not ask. The size of the gathering and its release window are apart (M1, M3).
    [Fact]
    public void M9_TheMediumCollectiveGathersOnlyOnceItIsFarAhead()
    {
        var medium = AiLevels.For(AiLevel.Medium);
        Assert.True(medium.SiegeMusterPercent > 0 && medium.SiegeMusterFinishing);
        foreach (var (finishing, more, on) in new[] { (true, 0, true), (true, 1, false), (false, 1, true) })
        {
            var (h, m) = Start(medium with { SiegeMusterPercent = 1, SiegeMusterCycleDays = 0, SiegeMusterFinishing = finishing });
            var (gen, _) = WeakestShield(h);
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            var fog = h.Game.State.Fog.Of(Side.Collective).Systems;
            var owners = h.Game.State.SystemOwners; string rally = m.Collective.Rally()!, home = m.Collective.GuardSystem()!;
            foreach (var spare in owners.Where(kv => kv.Value == Side.Collective && kv.Key != rally && kv.Key != home).Select(kv => kv.Key).Reverse().Take(owners.Values.Count(o => o == Side.Collective) % medium.FinishWhenAheadRatio).ToList())
                owners.Remove(spare); // its worlds are a whole number of times five, so the edge is met to the world
            int held = owners.Values.Count(o => o == Side.Collective), keep = held / medium.FinishWhenAheadRatio + more;
            Assert.Equal(0, held % medium.FinishWhenAheadRatio);
            var known = fog.Where(kv => kv.Value.Owner == Side.Hand && kv.Key != Charter).Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToList();
            Assert.True(keep >= 1 && known.Count >= keep, $"{held} held, {known.Count} known beside Charter: the scenario needs {keep}");
            Assert.Equal(Side.Hand, fog[Charter].Owner);
            foreach (var other in known.Skip(keep - 1)) fog[other].Owner = null; // Charter is one of those kept
            bool gathers = m.Collective.SiegeMuster(fresh: true) != null;
            _out.WriteLine($"finishing {finishing}: {held} held against {keep} known: {(gathers ? "gathers" : "does not gather")}");
            Assert.Equal(on, gathers);
        }
    }

    // ai tuning SiegeMusterFinishing: while the Medium Collective gathers for Charter, far ahead, a fleet at the rally that is too weak to go alone
    // waits there. With a light Hand ship seen at the Hearth's world it goes there first; with the same ship at another held world it waits on.
    // Gathering as Hard does (the switch off) it waits in both cases.
    [Fact]
    public void M10_TheHearthIsRelievedBeforeTheGathering()
    {
        foreach (var (finishing, atHearth, goes) in new[] { (true, true, true), (true, false, false), (false, true, false) })
        {
            var (h, m) = Start(AiLevels.For(AiLevel.Medium) with { SiegeMusterPercent = 1, SiegeMusterCycleDays = 0, SiegeMusterFinishing = finishing });
            var ai = m.Collective; string rally = ai.Rally()!, guard = ai.GuardSystem()!;
            Assert.NotEqual(rally, guard);
            Look(h, Charter, h.Game.Day - 1, WeakestShield(h).Class, 2);
            var fog = h.Game.State.Fog.Of(Side.Collective).Systems;
            foreach (var k in fog.Where(kv => kv.Value.Owner == Side.Hand && kv.Key != Charter)) k.Value.Owner = null; // far ahead: it knows of Charter alone
            string light = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Hand && f.Ships.Count > 0).SelectMany(f => f.Ships).Select(id => h.Economy.Find(id)!)
                .OrderBy(o => h.Fleets.ClassOf(o)!.Hull).ThenBy(o => o.Class, StringComparer.Ordinal).First().Class;
            var here = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Transit == null && f.At == rally && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).First();
            string threatened = atHearth ? guard : h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != rally && kv.Key != guard).Select(kv => kv.Key)
                .OrderBy(x => x, StringComparer.Ordinal).First(sys => h.Fleets.FindPath(rally, sys, h.Fleets.SpeedOf(here)).Ok && !h.Fleets.FleetsAt(sys).Any(f => f.Side == Side.Collective));
            var pic = new Praedra.Core.Fog.FleetPicture { Side = Side.Hand }; pic.Ships[light] = 1;
            fog[threatened].Fleets.Add(pic);
            ai.PlanDay();
            Assert.NotNull(ai.SiegeMuster()); // the gathering is on
            var moves = ai.Submitted.Where(o => o.Kind == "Move" && o.Detail.Contains($" {rally} -> ", StringComparison.Ordinal)).Select(o => o.Detail).ToList();
            _out.WriteLine($"finishing {finishing}, enemy at {threatened}{(atHearth ? " (the Hearth)" : "")}: {(moves.Count > 0 ? string.Join("; ", moves) : "waits")}");
            Assert.Equal(goes, moves.Any(d => d.Contains(threatened, StringComparison.Ordinal)));
        }
    }

    // ai tuning SiegeStrikeFirst (Rooster 2026-12-01, rooster-log.md). M7's ready pile at the rally, and an enemy fleet seen on another held
    // world (m5-fog-and-hq §F3 group E) that the pile would relieve. On: the pile strikes Charter first. Off: it relieves that world first.
    // On with the enemy at the guard world (the Hearth's): the Hearth comes first, the pile relieves it.
    [Fact]
    public void M8_AReadyPileStrikesBeforeItRelievesUnlessTheHearth()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.SiegeStrikeFirst);
        var (h0, m0) = Start(hard);
        string rally = m0.Collective.Rally()!;
        long power = m0.Collective.MusterCallablePower(rally);
        var (gen, shield) = WeakestShield(h0);
        int need = 2 * shield + hard.WinSiegeMarginPower + 1;
        var p = hard with { SiegeMusterPercent = (int)(power * 100 / need), SiegeMusterCycleDays = 0 };
        string handClass = h0.Game.State.Fleets.Values.Where(f => f.Side == Side.Hand && f.Ships.Count > 0).SelectMany(f => f.Ships)
            .Select(id => h0.Economy.Find(id)!).OrderBy(o => h0.Fleets.ClassOf(o)!.Hull).ThenBy(o => o.Class, StringComparer.Ordinal).First().Class; // the lightest: the pile beats one
        foreach (var (first, atGuard, toCharter) in new[] { (true, false, true), (false, false, false), (true, true, false) })
        {
            var (h, m) = Start(p with { SiegeStrikeFirst = first }); // same seed and day as h0: the same fleets
            var ai = m.Collective;
            Look(h, Charter, h.Game.Day - 1, gen, 2);
            string guard = ai.GuardSystem()!;
            var here = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.Transit == null && f.At == rally && h.Bombardment.Power(f) > 0).OrderBy(f => f.Id).First();
            var classes = here.Ships.Select(id => h.Economy.Find(id)!.Class).ToList();
            var pile = h.Game.State.Fleets[h.Fleets.AddFleet(Side.Collective, "Test siege pile", Enumerable.Repeat(classes, need / h.Bombardment.Power(here) + 1).SelectMany(c => c), rally)];
            var slots = pile.Ships.SelectMany(id => Enumerable.Repeat(id, h.Fleets.ClassOf(h.Economy.Find(id)!)!.TroopCapacity)).ToList();
            int boarded = 0;
            foreach (var o in h.Economy.Objects.Where(o => o.Side == Side.Collective && o.Category == Praedra.Core.Economy.ObjectCategory.Regiment && o.Completed && o.AboardShip == 0)
                         .OrderBy(o => o.Id).Take(slots.Count).ToList())
            { o.AboardShip = slots[boarded++]; o.System = null; }
            string threatened = atGuard ? guard : h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != rally && kv.Key != guard).Select(kv => kv.Key)
                .OrderBy(x => x, StringComparer.Ordinal).First(sys => h.Fleets.FindPath(rally, sys, h.Fleets.SpeedOf(pile)).Ok && !h.Fleets.FleetsAt(sys).Any(f => f.Side == Side.Collective));
            var pic = new Praedra.Core.Fog.FleetPicture { Side = Side.Hand };
            pic.Ships[handClass] = 1;
            h.Game.State.Fog.Of(Side.Collective).Systems[threatened].Fleets.Add(pic);
            ai.PlanDay();
            var moves = ai.Submitted.Where(o => o.Kind == "Move" && o.Detail.Contains($" {rally} -> ", StringComparison.Ordinal)).Select(o => o.Detail).ToList();
            _out.WriteLine($"first {first}, enemy at {threatened}{(atGuard ? " (guard)" : "")}: {string.Join("; ", moves)}");
            Assert.Equal(toCharter, moves.Any(d => d.Contains(Charter, StringComparison.Ordinal)));
            if (!toCharter) Assert.Contains(moves, d => d.Contains(threatened, StringComparison.Ordinal));
        }
    }

    // ai tuning OpeningFrontChoices O1 (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md: the MedE first front fell in one of
    // three sectors in 109 of 128 games): the game's opening fronts draw from OpeningFrontChoices of the best sectors, later fronts still from
    // CampaignChoices. Seed 1, MedE, day 3: the Collective's picture already shows more than three sectors in reach.
    [Fact]
    public void O1_OpeningFrontsDrawFromMoreSectors()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        SortedSet<string> Picks(int openingChoices, bool opening)
        {
            var (_, m) = Start(hard with { OpeningFrontChoices = openingChoices, CampaignChoices = 3 });
            var picks = new SortedSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 120; i++) if (m.Collective.PickCampaignSector(null, Array.Empty<string>(), opening) is { } s) picks.Add(s);
            return picks;
        }
        var later = Picks(5, false); var off = Picks(0, true); var on = Picks(5, true);
        _out.WriteLine($"later: {string.Join(", ", later)}; opening off: {string.Join(", ", off)}; opening 5: {string.Join(", ", on)}");
        Assert.Equal(3, later.Count); // a later front: CampaignChoices
        Assert.Equal(later, off); // 0 = CampaignChoices, as before
        Assert.Equal(5, on.Count);
        Assert.Subset(on, later); // the wider draw keeps the best three
    }

    // ai tuning OpeningFrontDelayDays O2 (Rooster 2026-12-02, Dev lead's idea: commit to the first front after the first looks): no front
    // before the day; on it, the fronts open; off, they open on the first days.
    [Fact]
    public void O2_FirstFrontWaitsForTheDay()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        var (_, off) = Start(hard with { OpeningFrontDelayDays = 0 });
        Assert.Contains(off.Collective.CampaignsNow, c => c.Sector.Length > 0);
        var (_, m) = Start(hard with { OpeningFrontDelayDays = 30 }, days: 29);
        Assert.DoesNotContain(m.Collective.CampaignsNow, c => c.Sector.Length > 0);
        m.RunTo(32);
        Assert.Contains(m.Collective.CampaignsNow, c => c.Sector.Length > 0);
        Assert.All(m.Collective.CampaignsNow.Where(c => c.Sector.Length > 0), c => Assert.True(c.Number <= 2));
    }

    // ai tuning CampaignIdleDays I1 (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md, empty fronts): a front with no hit and
    // no visible mission in its sector for CampaignIdleDays ends and the next is picked; a front that acts there keeps running. Seed 1, MedE,
    // fronts from day one, a 40-day bar: off, the day-3 fronts still run on day 60; on and left idle, they are replaced; on with an act in
    // their sector every day (FrontActed, as a shelling there would), they still run.
    [Fact]
    public void I1_AnIdleFrontEndsAndAnActiveOneRuns()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { OpeningFrontDelayDays = 0 };
        Assert.Equal(150, hard.CampaignIdleDays);
        List<int> Numbers(int idle, bool act)
        {
            var (h, m) = Start(hard with { CampaignIdleDays = idle });
            var first = m.Collective.CampaignsNow.Where(c => c.Sector.Length > 0).Select(c => c.Number).OrderBy(n => n).ToList();
            Assert.NotEmpty(first);
            while (h.Game.Day < 60)
            {
                m.Step();
                if (act) foreach (var c in m.Collective.CampaignsNow.Where(c => c.Sector.Length > 0).ToList())
                    m.Collective.FrontActed(h.Data.Galaxy.Systems.Where(s => s.Sector == c.Sector).Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal).First());
            }
            var now = m.Collective.CampaignsNow.Where(c => c.Sector.Length > 0).Select(c => c.Number).OrderBy(n => n).ToList();
            _out.WriteLine($"idle {idle} act {act}: day 3 fronts {string.Join(",", first)}, day 60 fronts {string.Join(",", now)}");
            return now.Except(first).ToList(); // fronts opened since day 3
        }
        Assert.Empty(Numbers(0, false));
        Assert.NotEmpty(Numbers(40, false));
        Assert.Empty(Numbers(40, true));
    }

    // ai tuning CampaignIdleDays I2 (Ponytail #493, Dev lead): a save made before AiCampaign.LastAct loads it as 0; the front then counts its
    // idle bar from the load, so a live front past the bar is not dropped on the first day. Hard (bar 150), seed 1, MedE, fronts from day one
    // kept acting to day 210, saved, LastAct cut from the save as an old one lacks it, loaded: the next day the same fronts run, 200+ days old.
    [Fact]
    public void I2_AnOldSavesFrontRunsOnAfterTheLoad()
    {
        var p = AiLevels.For(AiLevel.Hard) with { OpeningFrontDelayDays = 0 };
        Assert.Equal(150, p.CampaignIdleDays);
        var (h, m) = Start(p);
        while (h.Game.Day < 210)
        {
            m.Step();
            foreach (var c in m.Collective.CampaignsNow.Where(c => c.Sector.Length > 0).ToList())
                m.Collective.FrontActed(h.Data.Galaxy.Systems.Where(s => s.Sector == c.Sector).Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal).First());
        }
        AiCampaign[] Fronts(GameHost g) { var mem = g.AiMemoryFor(Side.Collective, p.UseFog); return new[] { mem.Campaign }.Concat(mem.MoreCampaigns ?? new()).Where(c => c is { Sector.Length: > 0 }).Select(c => c!).ToArray(); }
        var old = Fronts(h).Where(c => h.Game.Day - c.Started >= 200).Select(c => c.Number).OrderBy(n => n).ToList();
        Assert.NotEmpty(old); // fronts from the first days, still running
        string save = h.SaveWithSettings();
        Assert.Contains("\"LastAct\"", save);
        string legacy = System.Text.RegularExpressions.Regex.Replace(save, ",\"LastAct\":\\d+", ""); // the last field of AiCampaign
        Assert.DoesNotContain("\"LastAct\"", legacy);
        var loaded = GameHost.Load(legacy);
        Assert.All(Fronts(loaded), c => Assert.Equal(0, c.LastAct));
        var lm = new AiMatch(loaded, AiLevels.For(AiLevel.Hard), p);
        lm.Step();
        var now = lm.Collective.CampaignsNow.Where(c => c.Sector.Length > 0).Select(c => c.Number).ToList();
        _out.WriteLine($"day {loaded.Game.Day}: old fronts {string.Join(",", old)}, after the load {string.Join(",", now)}");
        Assert.Subset(now.ToHashSet(), old.ToHashSet());
    }

    // ai tuning CampaignIdleDays I3 (Dev lead #493): the real hits mark their front, not only FrontActed. Hard, seed 1, MedE, fronts from day
    // one: every shelling, raid and landing the day's plan notes on a world of a running front's sector sets that front's LastAct to the day.
    [Fact]
    public void I3_AShellingInAFrontsSectorMarksTheFront()
    {
        var p = AiLevels.For(AiLevel.Hard) with { OpeningFrontDelayDays = 0 };
        var (h, m) = Start(p);
        var rx = new System.Text.RegularExpressions.Regex(@"(?:shells (?:the garrison of |the shields of )?|raids |lands on )(.+?)(?: bare.*)?$");
        int checkedHits = 0, military = 0; // military: the shellings, raids and landings of DecideAtTarget (not Neutralise's)
        while (h.Game.Day < 1500 && (checkedHits < 5 || military == 0))
        {
            m.Step();
            var mem = h.AiMemoryFor(Side.Collective, p.UseFog);
            var fronts = new[] { mem.Campaign }.Concat(mem.MoreCampaigns ?? new()).Where(c => c is { Sector.Length: > 0 }).Select(c => c!).ToList();
            foreach (var o in m.Collective.Submitted.Where(o => o.Kind is "Bombard" or "Raid" or "Assault"))
            {
                string at = rx.Match(o.Detail).Groups[1].Value;
                Assert.True(h.Data.Galaxy.TryFindSystem(at, out int i), o.Detail);
                var front = fronts.FirstOrDefault(c => c.Sector == h.Data.Galaxy.Systems[i].Sector);
                if (front == null) continue;
                _out.WriteLine($"day {h.Game.Day}: {o.Kind} {o.Detail}, front {front.Number} LastAct {front.LastAct}");
                Assert.InRange(front.LastAct, h.Game.Day - 1, h.Game.Day);
                checkedHits++;
                if (!o.Detail.Contains("(Neutralise)", StringComparison.Ordinal)) military++;
            }
        }
        Assert.True(checkedHits > 0 && military > 0, $"{checkedHits} hits checked, {military} military");
    }

    // ai tuning HeavyGunsSense (B7-bombardment §4: every Covenant fires one heavy-cannon shot at a shelling capital ship; a Covenant II's 5000 is
    // more than any Collective ship's hull and shields). Measured against the walled Hand with Covenant IIs (MedE 1813-1940, 128 Hard games):
    // the batteries destroyed 4044 shelling Collective ships, 32 a game. With the switch on, a Hand world the Collective sees with a Covenant
    // is no raid, Neutralise or garrison shelling target; a Lien alone (ion, it only grounds) does not count; Charter, the world that wins the
    // game, may still be shelled. Off, the guns change nothing.
    [Fact]
    public void H1_HeavyGunsSeenForbidShellingExceptAtTheWinningWorld()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.True(hard.HeavyGunsSense); // on at Hard (2026-12-09)
        Assert.False(AiLevels.For(AiLevel.Medium).HeavyGunsSense);
        string covenant = Praedra.Core.Economy.FacilityKinds.ClassName(Praedra.Core.Economy.FacilityKind.CovenantII);
        string lien = Praedra.Core.Economy.FacilityKinds.ClassName(Praedra.Core.Economy.FacilityKind.Lien150);
        foreach (var on in new[] { true, false })
        {
            var (h, m) = Start(hard with { HeavyGunsSense = on });
            var ai = m.Collective;
            int today = h.Game.Day;
            string world = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand && kv.Key != Charter && h.Game.State.Fog.Of(Side.Collective).Systems.TryGetValue(kv.Key, out var k) && k.Explored)
                .Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
            Look(h, world, today - 2, null, 0);
            h.Game.State.Fog.Of(Side.Collective).Systems[world].Facilities![lien] = 2;
            Assert.Equal(0, ai.HeavyGunsSeen(world));
            Assert.False(ai.GunsForbidShelling(world)); // ion only
            h.Game.State.Fog.Of(Side.Collective).Systems[world].Facilities![covenant] = 1;
            _out.WriteLine($"on {on}: {world} heavy guns seen {ai.HeavyGunsSeen(world)}, forbid {ai.GunsForbidShelling(world)}");
            Assert.Equal(1, ai.HeavyGunsSeen(world));
            Assert.Equal(on, ai.GunsForbidShelling(world));
            if (h.Game.State.Fog.Of(Side.Collective).Systems.TryGetValue(Charter, out var ck) && ck.Explored)
            {
                Look(h, Charter, today - 2, null, 0);
                h.Game.State.Fog.Of(Side.Collective).Systems[Charter].Facilities![covenant] = 2;
                Assert.False(ai.GunsForbidShelling(Charter)); // the world that wins the game is still shelled
            }
        }
    }
}
