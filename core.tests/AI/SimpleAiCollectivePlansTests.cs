using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Control;
using Praedra.Core.Defenses;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// rule: ai tuning, the Collective commander's later plans (AI trainer "Rooster", 2026-11-27; design
// specs/engine/ai-notes/2026-11-26-adaptive-commander.md §3). Switches in core/AI/SimpleAiParams.Collective.cs.
public class SimpleAiCollectivePlansTests
{
    private readonly ITestOutputHelper _out;
    public SimpleAiCollectivePlansTests(ITestOutputHelper o) { _out = o; }

    [Fact]
    public void TheLaterCollectivePlansAreOffByDefault()
    {
        var p = new SimpleAiParams();
        Assert.False(p.Neutralise);
        Assert.False(p.RefitAway);
        Assert.Equal(0, p.NeutraliseElsewherePercent);
        Assert.False(p.RaidShieldsSeen);
        Assert.False(p.WreckShields);
        Assert.Equal(0, p.ShieldsFeltDays);
        Assert.Equal(0, p.FighterWaitMax);
        Assert.Equal(0, p.FighterWaitMaxHand);
        Assert.Equal(0, p.WinWallsForgetDays);
        Assert.False(p.WinSiege);
        Assert.Equal(40, p.WinSiegeMarginPower);
        Assert.False(p.GuardedOriginWait);
        Assert.Equal(0, p.MissionRiskPercent);
        Assert.Equal(50, p.MissionSeenLossPercent);
        Assert.Equal(0, p.FoundYardSystems);
        Assert.Equal(2, p.FoundYardsAtOnce);
        Assert.False(p.CampaignSkipWon);
        Assert.Equal(0, p.SiegeMusterPercent);
        Assert.Equal(0, p.SiegeMusterCycleDays); // no bound
    }

    // Rooster 2026-11-27 (specs/engine/ai-notes/rooster-log.md): Neutralise anywhere at Medium and Hard, not at Easy.
    [Theory]
    [InlineData(AiLevel.Easy, false)]
    [InlineData(AiLevel.Medium, true)]
    [InlineData(AiLevel.Hard, true)]
    public void NeutraliseIsOnAtMediumAndHard(AiLevel level, bool on)
    {
        var p = AiLevels.For(level);
        Assert.Equal(on, p.Neutralise);
        Assert.Equal(on ? 100 : 0, p.NeutraliseElsewherePercent);
        Assert.Equal(on, p.RefitAway); // keeps the navy renewing while the warships shell (Dev lead after #416)
        Assert.Equal(on ? 120 : 0, p.ShieldsFeltDays); // Rooster 2026-11-27 evening: shields felt and seen, Wreckers aboard
        Assert.Equal(on, p.RaidShieldsSeen);
        Assert.Equal(on, p.WreckShields);
        Assert.Equal(on ? 2 : 0, p.FighterWaitMax); // Rooster 2026-11-28: fighters wait aboard
        Assert.Equal(0, p.FighterWaitMaxHand); // the Hand's is Maverick's to measure
        Assert.Equal(on ? 365 : 0, p.WinWallsForgetDays); // Rooster 2026-11-28: Charter's old walls are forgotten
        Assert.Equal(on, p.WinSiege); // Rooster 2026-11-28: a pile that out-shells Charter's walls may siege it
        Assert.Equal(on, p.GuardedOriginWait); // QA-136: no team sets out past enemy ships in orbit
        Assert.Equal(on ? 50 : 0, p.MissionRiskPercent); // and the planner weighs losing the leader
        Assert.Equal(on ? 8 : 0, p.FoundYardSystems); // Rooster 2026-11-29: the Collective spends its refined on yard worlds
    }

    // Plan 11, Neutralise. m2-control-and-capture §Control: a world with no regiments is held by the side with 60 support, neutral at 41 to 59.
    // With Neutralise on, Collective fleets shell thin Hand garrisons on half-loyal worlds bare (Military, no landing) in most games, and the Hand loses
    // worlds to "troops left" (seeds 1-4, Medium mirror, MedE, day 800; the counts are printed, not asserted: one game swings too much).
    [Fact]
    public void NeutraliseShellsThinGarrisonsBare()
    {
        var r = MultiSeed.Play(new[] { 1, 2, 3, 4 }, seed =>
        {
            int Run(bool on, out int shells)
            {
                var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE });
                var c = AiLevels.For(AiLevel.Medium) with { Neutralise = on, NeutraliseElsewherePercent = on ? 100 : 0, WreckShields = false, RaidShieldsSeen = false, ShieldsFeltDays = 0 };
                var m = new AiMatch(host, AiLevels.For(AiLevel.Medium), c);
                shells = 0;
                while (host.Game.Day < 800 && host.Victory.Winner == null)
                {
                    m.Step();
                    shells += m.Collective.Submitted.Count(o => o.Detail.Contains("(Neutralise)", StringComparison.Ordinal));
                }
                return host.Game.Events.OfType<SystemCaptured>().Count(x => x.From == Side.Hand && x.Cause == CaptureCause.TroopsLeft);
            }
            int off = Run(false, out int s0), on = Run(true, out int s1);
            return (off, on, s0, s1);
        });
        foreach (var x in r) _out.WriteLine($"Hand worlds lost to troops left: off {x.off}, on {x.on}; Neutralise shellings off {x.s0}, on {x.s1}");
        Assert.All(r, x => Assert.Equal(0, x.s0));
        Assert.True(r.Count(x => x.s1 > 0) >= 3, "the Collective shelled no thin garrison bare in 2 or more of 4 games");
    }

    // ShelledSitePenalty pinned off (AI trainer 2026-11-29): the walled-Hand seeds were read before the Hand stopped rebuilding on shelled worlds;
    // on, seeds 1-8 of WreckersRideFleetsAndSabotageShieldsFromOrbit launch fewer orbit Sabotages
    private static SimpleAiParams WalledHand() => AiLevels.For(AiLevel.Medium) with { FortifyWorlds = 4, FortifyBatteries = 2, ShelledSitePenalty = 0, DeepSitePenalty = 0 }; // DeepSitePenalty apart (2026-11-30)
    private static SimpleAiParams ShieldWise(bool wreck) => AiLevels.For(AiLevel.Medium) with { ShieldsFeltDays = 120, RaidShieldsSeen = true, WreckShields = wreck };

    // m3-bombardment §2 (hits = max(0, P - S)) and m5-fog-and-hq §F2 (a fleet in orbit sees no facilities): with fog the Collective shelled
    // shields it did not know of for no hits again and again. ShieldsFeltDays (it reads the shields its last shelling met) and RaidShieldsSeen
    // (it shells only where its power beats them) cut those shellings (seed 1, walled Medium Hand, day 1200: 8 with the switches off, 1 on).
    [Fact]
    public void ShieldsFeltStopsShellingForNoHits()
    {
        int NoHits(SimpleAiParams c)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            new AiMatch(host, WalledHand(), c).RunTo(1200);
            return host.Game.Events.OfType<Praedra.Core.Defenses.BombardmentStarted>().Count(b => b.Side == Side.Collective && b.S > 0 && b.Hits == 0);
        }
        int off = NoHits(ShieldWise(false) with { ShieldsFeltDays = 0, RaidShieldsSeen = false }), on = NoHits(ShieldWise(false));
        _out.WriteLine($"Collective shellings for no hits: off {off}, on {on}");
        Assert.True(off > 0, "the walled Hand's shields absorbed no shelling: the test no longer checks anything");
        Assert.True(on * 2 <= off, $"the shields felt did not halve the shellings for no hits ({off} -> {on})");
    }

    // m5-missions §Spying from orbit (#412): with WreckShields, Wreckers board armed Collective fleets and are launched from orbit on
    // Sabotage over shielded Hand worlds (seeds 1-8, walled Medium Hand, day 1200). One seed was too thin: since the AI's leader missions aim at
    // the last sighting, seed 1 swung between 0 and 3 orbit launches (Rooster 2026-11-28). Four seeds were too few too: with MissionRiskPercent on (#450)
    // seeds 1-4 launched none while 5-8 launched 3 to 14 each, so 8 seeds; Wreckers must board in at least 4 and launch in at least 3 (Ponytail #450).
    [Fact]
    public void WreckersRideFleetsAndSabotageShieldsFromOrbit()
    {
        var r = MultiSeed.Play(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, seed =>
        {
            var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE });
            var m = new AiMatch(host, WalledHand(), ShieldWise(true));
            int loads = 0, launches = 0;
            while (host.Game.Day < 1200 && host.Victory.Winner == null)
            {
                m.Step();
                loads += m.Collective.Submitted.Count(o => o.Kind == "LoadSpecialForces" && o.Detail.Contains("(wreck the shields)", StringComparison.Ordinal));
                launches += m.Collective.Submitted.Count(o => o.Kind == "MissionSabotage" && o.Detail.Contains("(wreck the shields)", StringComparison.Ordinal));
            }
            var orbit = host.Game.Events.OfType<Praedra.Core.Missions.MissionStarted>()
                .Count(x => x.Side == Side.Collective && x.MissionKind == Praedra.Core.Missions.MissionKind.Sabotage && x.Home == x.Target);
            return (seed, loads, launches, orbit);
        });
        foreach (var g in r) _out.WriteLine($"seed {g.seed}: Wrecker loads {g.loads}, orbit sabotage orders {g.launches}, started {g.orbit}");
        Assert.True(r.Count(g => g.loads > 0) >= 4, "Wreckers boarded a fleet in fewer than 4 of 8 games");
        Assert.True(r.Count(g => g.launches > 0 && g.orbit > 0) >= 3, "Sabotage was launched from orbit in fewer than 3 of 8 games");
    }

    // m1-clock-and-orders K12 with the shields felt: the notes ride in the AI memory of the save, so a loaded game decides as the uninterrupted one.
    [Trait("Category", "Play")]
    [Fact]
    public void ShieldsFeltGameContinuesTheSameAfterSaveAndLoad()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        new AiMatch(host, WalledHand(), ShieldWise(true)).RunTo(700);
        var loaded = GameHost.Load(host.SaveWithSettings());
        var a = new AiMatch(host, WalledHand(), ShieldWise(true));
        var b = new AiMatch(loaded, WalledHand(), ShieldWise(true));
        for (int i = 0; i < 60; i++)
        {
            a.Step(); b.Step();
            Assert.True(host.StateHash() == loaded.StateHash(), $"diverged on day {host.Game.Day}");
        }
    }

    // AiMemory.Ingest, ShieldsFelt (m3-bombardment §2 and §Resolution 4, 5.1; Ponytail on #426): a shelling with hits notes the shields S; one
    // with none notes what the shelling side knows, that fleets of their power do nothing there: their power now, at least the strike's P (the
    // batteries ground ships before P is counted). Nothing is noted while the note is not kept (ShieldsFeltDays 0), nor for the enemy's shellings.
    [Fact]
    public void AiMemory_NotesTheShieldsAShellingFelt()
    {
        var fleets = new ValueList<int>(new[] { 7 });
        GameEvent[] feed =
        {
            new Praedra.Core.Defenses.BombardmentStarted(0, 5, "Navalia", 7, Side.Collective, Praedra.Core.Defenses.BombardCategory.Civilian, 50, 40, 10, fleets),
            new Praedra.Core.Defenses.BombardmentStarted(1, 6, "Midway", 7, Side.Collective, Praedra.Core.Defenses.BombardCategory.Civilian, 30, 80, 0, fleets),
            new Praedra.Core.Defenses.BombardmentStarted(2, 6, "Charter", 9, Side.Hand, Praedra.Core.Defenses.BombardCategory.Civilian, 30, 80, 0, fleets),
        };
        var off = new AiMemory { Side = Side.Collective, Fog = true };
        off.Ingest(feed, _ => false, _ => 55);
        Assert.DoesNotContain(off.Notes, n => n.Kind == AiNoteKind.ShieldsFelt);
        var on = new AiMemory { Side = Side.Collective, Fog = true };
        on.KeepAtLeast(0, 0, 0, 0, 0, 0, shieldsFelt: 120);
        on.Ingest(feed, _ => false, _ => 55);
        Assert.Equal(new[] { ("Navalia", 40), ("Midway", 55) }, on.Notes.Where(n => n.Kind == AiNoteKind.ShieldsFelt).Select(n => (n.System!, n.Value)).ToArray());
    }

    // FighterWaitMax (m3-fleets: a squadron moves only aboard a carrier; m4-battle-classic §1.3: a based squadron with no ship there fights):
    // with it the Collective orders no fighter while two of its squadrons set down within the last 120 days wait on the ground, so far fewer
    // of them die at its yards for nothing; older strays no longer count (Ponytail #432). Seed 2, Medium mirror, to day 1500; counts printed.
    [Fact]
    public void NoNewFightersWhileTwoWaitOnTheGround()
    {
        (int orders, int lateOrders, int strayOrders) Run(int max)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 2, Preset = StartPreset.MedE });
            var m = new AiMatch(host, AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium) with { FighterWaitMax = max, GuardedOriginWait = false, MissionRiskPercent = 0 }); // QA-136 apart: its own test
            var fighters = host.Economy.Costs.Rows.Where(r => r.Category == Praedra.Core.Economy.ObjectCategory.Fighter).Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
            var since = new Dictionary<int, int>(); // lookups only
            int orders = 0, late = 0, stray = 0;
            while (host.Game.Day < 1500 && host.Victory.Winner == null)
            {
                int day = host.Game.Day;
                var ground = host.Economy.Objects.Where(o => o.Category == Praedra.Core.Economy.ObjectCategory.Fighter && o.Side == Side.Collective && o.AboardShip == 0 && o.System != null).Select(o => o.Id).ToHashSet();
                foreach (int id in ground) since.TryAdd(id, day);
                foreach (int id in since.Keys.Where(id => !ground.Contains(id)).ToList()) since.Remove(id);
                int fresh = since.Values.Count(d0 => day - d0 < 119); // set down within the window (a day's margin: the note is the event's day)
                m.Step();
                int n = m.Collective.Submitted.Count(o => o.Kind == "Build" && fighters.Any(f => o.Detail.Contains(" x " + f + " at ", StringComparison.Ordinal)));
                orders += n;
                if (fresh >= 2) late += n;
                else if (ground.Count >= 2) stray += n;
            }
            return (orders, late, stray);
        }
        var off = Run(0); var on = Run(2);
        _out.WriteLine($"fighter orders off {off.orders} ({off.lateOrders} with 2+ fresh waiting), on {on.orders} ({on.lateOrders}; {on.strayOrders} with 2+ waiting, under 2 fresh)");
        Assert.True(off.lateOrders > 0, "no fighter was ordered with squadrons waiting: the test no longer checks anything");
        Assert.Equal(0, on.lateOrders);
    }

    // AiMemory.Ingest, FighterGrounded (FighterWaitMax): an own squadron built (UnitCompleted), delivered from another yard (DeliveryArrived,
    // dated the day it lands), unloaded (SquadronsUnloaded, one note per squadron) or based when its carrier is scrapped (SquadronsBased, Rooster
    // 2026-11-29) is noted with its system; the enemy's, ships, and anything while the note is not kept are not.
    [Fact]
    public void AiMemory_NotesTheSquadronsSetDown()
    {
        bool Fighter(int id) => id is 11 or 12 or 13;
        GameEvent[] feed =
        {
            new Praedra.Core.Construction.UnitCompleted(0, 5, 11, "Sting", Side.Collective, "Navalia", "Navalia", 1),
            new Praedra.Core.Construction.UnitCompleted(1, 5, 30, "Lancer", Side.Collective, "Navalia", "Navalia", 2),
            new Praedra.Core.Fleets.SquadronsUnloaded(2, 7, new ValueList<int>(new[] { 12, 13 }), 4, new ValueList<int>(new[] { 30 }), "Midway"),
            new Praedra.Core.Construction.DeliveryArrived(3, 9, 1, 11, "Sting", "Tessera"),
            new Praedra.Core.Construction.DeliveryArrived(4, 9, 2, 30, "Lancer", "Tessera"),
            new Praedra.Core.Fleets.SquadronsBased(5, 11, new ValueList<int>(new[] { 12, 30 }), 4, new ValueList<int>(new[] { 30, 0 }), "Rustwell"),
        };
        var off = new AiMemory { Side = Side.Collective, Fog = true };
        off.Ingest(feed, _ => false, null, Fighter);
        Assert.DoesNotContain(off.Notes, n => n.Kind == AiNoteKind.FighterGrounded);
        var on = new AiMemory { Side = Side.Collective, Fog = true };
        on.KeepAtLeast(0, 0, 0, 0, 0, 0, fighterGrounded: 120);
        on.Ingest(feed, _ => false, null, Fighter);
        var g = on.Notes.Where(n => n.Kind == AiNoteKind.FighterGrounded).Select(n => (n.Value, n.System, n.Day)).ToList();
        Assert.Equal(new[] { (11, (string?)"Navalia", 5), (12, "Midway", 7), (13, "Midway", 7), (11, "Tessera", 9), (12, "Rustwell", 11) }, g);
        var hand = new AiMemory { Side = Side.Hand, Fog = true };
        hand.KeepAtLeast(0, 0, 0, 0, 0, 0, fighterGrounded: 120);
        hand.Ingest(feed, _ => false, null, _ => false);
        Assert.DoesNotContain(hand.Notes, n => n.Kind == AiNoteKind.FighterGrounded);
    }

    // WinWallsForgetDays (m5-fog-and-hq §F2: only Espionage writes a system's facilities; as QA-5 forgets an old garrison): Hard mirror seed 24.
    // Kept: the Collective holds 554 of 555 worlds by day 2750 and never strikes Charter, which has no shields and no regiments left, because
    // its look from about day 775 still shows two shield generators. Forgotten after 365 days: it takes Charter and wins (day 2127).
    // Re-pinned to seed 29 (Dev lead 2026-11-28, #440: the squadron delivery note, AiMemory FighterGrounded on DeliveryArrived, moved seed 24 to
    // no winner either way). Hard mirror seeds 1-32 by day 2400: kept, the Hand still holds Charter on 9 seeds; forgotten, on 6; seed 29
    // is kept no winner (Charter the Hand's), forgotten the Collective wins on day 1915. Not traced on seed 29 that the kept look shows shields.
    [Trait("Category", "Play")]
    [Fact]
    public void ForgottenWallsLetTheCollectiveStrikeAnEmptyCharter()
    {
        (Side? winner, int day) Play(int forget)
        {
            // #442's leader rules pinned to before (MultiSeed.LeaderRulesBefore442): with them seed 29 is won both ways (kept day 1992, forgotten 2336)
            // §N6e's guards pinned off too (MultiSeed.LeaderRulesBeforeGuards): with them on as well, both ways the Collective wins on day 2021
            // CapitalDefencesLast pinned off (Dev lead 2026-11-29, QA-138): the seed was scanned before it; on, an overdraft no longer strips Charter's walls
            var host = NewGame.Create(new NewGameOptions { Seed = 29, Preset = StartPreset.MedE, Settings = MultiSeed.LeaderRulesBeforeGuards with { CapitalDefencesLast = false } });
            // GarrisonCountsFighters pinned off on both sides (AI trainer 2026-11-29, #458): the seed was scanned before it; on, the kept-walls
            // game is won by the Collective on day 2012. Not the capital: Hard mirror seeds 1-32 by day 2400, off -> on, Hand / Collective / open
            // 3/20/9 -> 3/19/10, Charter taken 32 -> 30 times, 22 of 32 games identical, the first fall earlier on 5 seeds and later on 3.
            // ShelledSitePenalty, CharterShields and the upkeep-crisis switches pinned off on the Hand too (AI trainer 2026-11-29/30): the seed was scanned before them
            var m = new AiMatch(host, AiLevels.For(AiLevel.Hard) with { GarrisonCountsFighters = false, ShelledSitePenalty = 0, CharterShields = 0, CrisisScrapsSpareYards = false, OptionalBuildsPaid = false }, AiLevels.For(AiLevel.Hard) with { WinWallsForgetDays = forget, WinSiege = false, GuardedOriginWait = false, MissionRiskPercent = 0, GarrisonCountsFighters = false, FoundYardSystems = 0, CampaignSkipWon = false }); // QA-136 apart, the yard foundings apart, the won-sector fronts apart (2026-11-30) // WinSiege apart: SiegesTheWalledCharter
            while (host.Game.Day < 2400 && host.Victory.Winner == null) m.Step();
            return (host.Victory.Winner, host.Game.Day);
        }
        var off = Play(0); var on = Play(365);
        _out.WriteLine($"walls kept: winner {off.winner?.ToString() ?? "none"} by day {off.day}; forgotten: {on.winner?.ToString() ?? "none"} on day {on.day}");
        Assert.Null(off.winner);
        Assert.Equal(Side.Collective, on.winner);
    }

    // WinSiege (m3-assault check 4: two shield generators forbid a landing; m3-bombardment §2 hits = max(0, P - S), shields are Military
    // targets): the strike picker never chose a win target whose walls it believed up, though SiegeShields shells them down once a pile stands
    // there. Medium Collective vs Maverick's Grinder Hand (SparringBots), seed 11, main 2c98fbc, by day 2000 (Grinder seeds 1-24 scanned):
    // off, no winner (Charter still the Hand's); on, a pile that out-shells the walls sieges Charter and the Collective wins on day 1910.
    [Trait("Category", "Play")]
    [Fact]
    public void SiegesTheWalledCharter()
    {
        (Side? winner, int day) Play(bool siege)
        {
            // #442's leader rules pinned to before (MultiSeed.LeaderRulesBefore442), as the seed was scanned on main 2c98fbc
            var host = NewGame.Create(new NewGameOptions { Seed = 11, Preset = StartPreset.MedE, Settings = MultiSeed.LeaderRulesBefore442 });
            // UseInboundSightings pinned off on both sides (AI trainer #445): the seed was scanned with it off; on, seed 11 has no winner by day 2000 either way
            // ShelledSitePenalty pinned off on the Grinder (AI trainer 2026-11-29): the seed was scanned before it
            var m = new AiMatch(host, SparringBots.For("Grinder")! with { UseInboundSightings = false, ShelledSitePenalty = 0, DeepSitePenalty = 0 }, AiLevels.For(AiLevel.Medium) with { WinSiege = siege, UseInboundSightings = false, GuardedOriginWait = false, MissionRiskPercent = 0, FoundYardSystems = 0 }); // QA-136 apart, the yard foundings apart
            while (host.Game.Day < 2000 && host.Victory.Winner == null) m.Step();
            return (host.Victory.Winner, host.Game.Day);
        }
        var off = Play(false); var on = Play(true);
        _out.WriteLine($"no siege: winner {off.winner?.ToString() ?? "none"} by day {off.day}; siege: {on.winner?.ToString() ?? "none"} on day {on.day}");
        Assert.Null(off.winner);
        Assert.Equal(Side.Collective, on.winner);
    }

    // WinWallsForgetDays with WallsRefused (Ponytail #436; m3-assault check 4): a landing refused because the world is fully shielded teaches the
    // AI the walls stand. Hard mirror seed 13: an old look at Charter is forgotten, a fleet lands on day 1754 and is refused; without the note it
    // landed and was refused every day from about day 1820 to day 3000 (1180 refusals). With it: one refusal, then the fleet shells or leaves.
    [Trait("Category", "Play")]
    [Fact]
    public void ARefusedLandingTeachesTheWallsStand()
    {
        // #442's leader rules pinned to before (MultiSeed.LeaderRulesBefore442): with them no landing is refused on seed 13 by day 2000
        // §N6e's guards pinned off too (MultiSeed.LeaderRulesBeforeGuards): with them on as well, still no landing refused by day 2000
        // ShelledSitePenalty and CharterShields pinned off on the Hand (AI trainer 2026-11-29): the seed was scanned before them
        var host = NewGame.Create(new NewGameOptions { Seed = 13, Preset = StartPreset.MedE, Settings = MultiSeed.LeaderRulesBeforeGuards });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard) with { ShelledSitePenalty = 0, CharterShields = 0, CrisisScrapsSpareYards = false, OptionalBuildsPaid = false, DeepSitePenalty = 0 }, AiLevels.For(AiLevel.Hard) with { FoundYardSystems = 0 }); // the yard foundings apart (2026-11-29)
        int run = 0, longest = 0, last = -10;
        while (host.Game.Day < 2000 && host.Victory.Winner == null)
        {
            int before = m.Rejected.GetValueOrDefault("Collective Assault FullyShielded");
            m.Step();
            if (m.Rejected.GetValueOrDefault("Collective Assault FullyShielded") > before) { run = host.Game.Day - last <= 2 ? run + 1 : 1; last = host.Game.Day; longest = Math.Max(longest, run); }
        }
        int refused = m.Rejected.GetValueOrDefault("Collective Assault FullyShielded");
        _out.WriteLine($"landings refused for the shields by day 2000: {refused}, longest run of days in a row {longest}");
        Assert.True(refused > 0, "no landing was refused: the test no longer checks anything");
        Assert.True(longest <= 1, $"the Collective landed into the same walls {longest} days in a row");
        Assert.Contains(host.AiMemoryFor(Side.Collective, true).Notes, n => n.Kind == AiNoteKind.WallsRefused);
    }

    // AiMemory.Ingest, WallsRefused: an own assault refused as FullyShielded is noted at its system; other refusals, orders that are not own
    // assaults, and anything while the note is not kept are not.
    [Fact]
    public void AiMemory_NotesALandingRefusedForTheShields()
    {
        string? At(long seq) => seq is 5 or 6 ? "Charter" : null;
        GameEvent[] feed =
        {
            new OrderRejected(0, 9, 5, Praedra.Core.Assault.AssaultReject.FullyShielded),
            new OrderRejected(1, 9, 6, Praedra.Core.Assault.AssaultReject.NoTroops),
            new OrderRejected(2, 9, 7, Praedra.Core.Assault.AssaultReject.FullyShielded),
        };
        var off = new AiMemory { Side = Side.Collective, Fog = true };
        off.Ingest(feed, _ => false, null, null, At);
        Assert.DoesNotContain(off.Notes, n => n.Kind == AiNoteKind.WallsRefused);
        var on = new AiMemory { Side = Side.Collective, Fog = true };
        on.KeepAtLeast(0, 0, 0, 0, 0, 0, wallsRefused: 365);
        on.Ingest(feed, _ => false, null, null, At);
        var w = on.Notes.Where(n => n.Kind == AiNoteKind.WallsRefused).Select(n => (n.System, n.Day)).ToList();
        Assert.Equal(new[] { ((string?)"Charter", 9) }, w);
    }

    // AiMemory.Ingest, ShieldsHit (WinSiege; m3-bombardment §2 hits = max(0, P - S)): an own shelling that got hits notes the shields it met,
    // beside its ShieldsFelt note; one with no hits, the other side's, and anything while the note is not kept are not.
    [Fact]
    public void AiMemory_NotesTheShieldsAShellingGotThrough()
    {
        var fleets = new ValueList<int>(new List<int> { 7 });
        GameEvent[] feed =
        {
            new BombardmentStarted(0, 9, "Charter", 7, Side.Collective, BombardCategory.Military, 200, 80, 120, fleets),
            new BombardmentStarted(1, 10, "Charter", 7, Side.Collective, BombardCategory.Military, 60, 160, 0, fleets),
            new BombardmentStarted(2, 11, "Charter", 7, Side.Hand, BombardCategory.Military, 200, 0, 200, fleets),
        };
        var off = new AiMemory { Side = Side.Collective, Fog = true };
        off.KeepAtLeast(0, 0, 0, 0, 0, 0, shieldsFelt: 120);
        off.Ingest(feed, _ => false);
        Assert.DoesNotContain(off.Notes, n => n.Kind == AiNoteKind.ShieldsHit);
        Assert.Equal(2, off.Notes.Count(n => n.Kind == AiNoteKind.ShieldsFelt));
        var on = new AiMemory { Side = Side.Collective, Fog = true };
        on.KeepAtLeast(0, 0, 0, 0, 0, 0, shieldsFelt: 120, shieldsHit: 120);
        on.Ingest(feed, _ => false);
        Assert.Equal(new[] { ((string?)"Charter", 9, 80) }, on.Notes.Where(n => n.Kind == AiNoteKind.ShieldsHit).Select(n => (n.System, n.Day, n.Value)).ToList());
        Assert.Equal(2, on.Notes.Count(n => n.Kind == AiNoteKind.ShieldsFelt));
    }

    // WinSiege readback (m3-bombardment §2 hits = max(0, P - S); m3-assault check 4, Ponytail #444 and #448): an own shelling of Charter that got
    // hits through shields below what the gate's generators give reads as walls down; a later shelling with no hits reads them back up only when
    // its power (the ShieldsFelt value of a no-hit shelling: the shields are at least that) reaches the gate's least, since a weak raid that
    // failed proves nothing about the walls.
    [Fact]
    public void WinSiege_AFailedShellingReadsTheWallsBackUpOnlyWithPowerEnough()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium));
        m.RunTo(10);
        var ai = m.Collective;
        var mem = host.AiMemoryFor(Side.Collective, true);
        string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        int gate = ai.GateShieldsLeast(), d = host.Game.Day;
        Assert.True(gate > 1);
        void Note(AiNoteKind k, int day, int value) => mem.Notes.Add(new AiNote { Kind = k, System = charter, Day = day, Floor = day, Value = value });
        Assert.False(ai.WinWallsFeltDown(charter, null)); // no shelling yet
        Note(AiNoteKind.ShieldsFelt, d - 3, gate - 1);
        Note(AiNoteKind.ShieldsHit, d - 3, gate - 1); // hits through shields below the gate's: walls down
        Assert.True(ai.WinWallsFeltDown(charter, null));
        Note(AiNoteKind.ShieldsFelt, d - 2, gate / 2); // a weak raid got no hits: proves only S >= its power
        Assert.True(ai.WinWallsFeltDown(charter, null));
        Note(AiNoteKind.ShieldsFelt, d - 1, gate); // a shelling the gate's walls would stop got no hits: walls up
        Assert.False(ai.WinWallsFeltDown(charter, null));
    }

    // MissionRiskPercent (m5-missions §3 and §4: a foiled member fights the escape duel, RLEVADTB(combat - commander); m5-fog-and-hq §N6e: the
    // guards of a world the enemy holds may see a team coming, per regiment, capped): the Collective planner reckons the chance of losing the leader
    // from what it sees. A job at Charter (enemy-held, defended, regiments believed there) carries a risk; one at the leader's own held world none;
    // the Hand's planner and a planner with the switch off reckon none.
    [Fact]
    public void MissionRisk_ALeaderSentToADefendedEnemyWorldCarriesARisk()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium));
        m.RunTo(10);
        string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        var c = host.Characters.InPlay.Where(x => x.Side == Side.Collective).OrderBy(x => x.Id).First();
        string own = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).First();
        int there = m.Collective.LeaderRiskAt(c, Praedra.Core.Missions.MissionKind.Sabotage, charter);
        Assert.InRange(there, 1, 50);
        Assert.Equal(0, m.Collective.LeaderRiskAt(c, Praedra.Core.Missions.MissionKind.Diplomacy, own)); // an own world: no guards, no defenders
        Assert.Equal(0, m.Hand.LeaderRiskAt(c, Praedra.Core.Missions.MissionKind.Sabotage, charter)); // the Collective only
        var off = new AiMatch(NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE }), AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium) with { MissionRiskPercent = 0 });
        off.RunTo(10);
        Assert.Equal(0, off.Collective.LeaderRiskAt(c, Praedra.Core.Missions.MissionKind.Sabotage, charter));
    }

    // MissionRiskPercent behaviour (Dev lead on #450): two jobs equal but for the risk, the riskier one scores lower, and by the risk in the
    // chance (value x (chance - risk) / travel: linear in the risk), on the plain branch and on the victory-key branch (VictoryKeysSkipOddsFloor,
    // basis points) alike; the planner's own value is the one with the leader's LeaderRisk. rule: m5-missions §Guards checks, §4.
    [Fact]
    public void MissionRisk_TheRiskierOfTwoEqualJobsScoresLowerByItsRisk()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Medium), AiLevels.For(AiLevel.Medium));
        m.RunTo(1);
        var ai = m.Collective;
        var sab = Praedra.Core.Missions.MissionKind.Sabotage;
        var abd = Praedra.Core.Missions.MissionKind.Abduction;
        const int value = 1000;
        void Linear(long? s0, long? s1, long? s2)
        {
            Assert.True(s0 is > 0 && s1 is > 0 && s2 is > 0, $"scores {s0} {s1} {s2}");
            Assert.True(s1 < s0 && s2 < s1, $"riskier must score lower: {s0} {s1} {s2}");
            Assert.InRange((s0!.Value - s2!.Value) - 2 * (s0.Value - s1!.Value), -2, 2); // the drop is the risk's share of the chance
        }
        // the plain branch: a free leader's Sabotage of a Hand world with a risk and room above the odds floor (day 1: all stand free)
        var free = host.Characters.InPlay.Where(x => x.Side == Side.Collective && x.Status == Praedra.Core.Characters.CharacterStatus.Free && x.System != null && x.Transit == null).OrderBy(x => x.Id).ToList();
        var hand = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var (c, t) = free.SelectMany(x => hand.Select(h => (x, h)))
            .First(p => ai.LeaderRiskAt(p.x, sab, p.h) > 0 && ai.ExpectedAt(p.x, sab, p.h, null, value, 0) is > 0 && ai.ExpectedAt(p.x, sab, p.h, null, value, 10) is > 0);
        Linear(ai.ExpectedAt(c, sab, t, null, value, 0), ai.ExpectedAt(c, sab, t, null, value, 5), ai.ExpectedAt(c, sab, t, null, value, 10));
        int risk = ai.LeaderRiskAt(c, sab, t);
        Assert.Equal(ai.ExpectedAt(c, sab, t, null, value, risk), ai.ExpectedAt(c, sab, t, null, value)); // the planner takes the leader's own risk
        // the victory-key branch: an Abduction of a Hand key the Collective must capture, where he stands
        var key = host.Victory.Keys.Where(k => k.Standard && k.Side == Side.Collective).Select(k => k.Character).OrderBy(i => i)
            .Select(i => host.Characters.Get(i)).First(k => k != null && host.Characters.LocationOf(k) != null)!;
        string at = host.Characters.LocationOf(key)!;
        // (a key at Charter is a long shot under 1%, so a 1% risk already takes the whole chance: the riskier job scores lower or not at all)
        var a = free.First(x => ai.ExpectedAt(x, abd, at, key.Id, value, 0) is > 0 && ai.LeaderRiskAt(x, abd, at) > 0);
        long k0 = ai.ExpectedAt(a, abd, at, key.Id, value, 0)!.Value;
        Assert.True((ai.ExpectedAt(a, abd, at, key.Id, value, 1) ?? 0) < k0);
        int keyRisk = ai.LeaderRiskAt(a, abd, at);
        Assert.True((ai.ExpectedAt(a, abd, at, key.Id, value) ?? 0) < k0, "the key branch takes the leader's risk off too");
        Assert.Equal(ai.ExpectedAt(a, abd, at, key.Id, value, keyRisk), ai.ExpectedAt(a, abd, at, key.Id, value));
    }

    // GuardedOriginWait (QA-136; m5-missions §Guards, orbit leaving check: a team setting out to another system from a world with enemy fleets
    // and no own Lien-150 is checked by every ship there). QA's game: seed 8383, MedA, Hard mirror, New battle, QA's base parameters, to day
    // 1000, with the leader rules of main ba6a7f7 (no fleet catch, no inbound sightings, plain Autoroute): Hand ships over Natalis foiled every
    // departure and 15 Collective leaders were taken in the mission duels, 14 at Natalis. With the switch none.
    [Trait("Category", "Play")]
    [Fact]
    public void NoMissionSetsOutPastEnemyShips()
    {
        int Duels(bool wait)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 8383, Preset = StartPreset.MedA, Settings = new GameSettings
            {
                Battle = new Praedra.Core.Battle.BattleParams { Ruleset = Praedra.Core.Battle.BattleRuleset.New },
                Characters = new Praedra.Core.Characters.CharacterParams { AutorouteToGuarded = false, FleetsCatchLoneLeaders = false },
                Fog = new Praedra.Core.Fog.FogParams { EspionageSeesInbound = false, GuardsSeeInbound = false }, // and no §N6e guards' sightings (#443)
            } });
            var b = new SimpleAiParams { UseFog = true, LeaderMarks = false, SpecialForceAgents = false, TaskForces = true };
            // CharterShields pinned off on the Hand (AI trainer 2026-11-29): the seed was scanned before it
            var m = new AiMatch(host, AiLevels.For(AiLevel.Hard, b) with { CharterShields = 0, CrisisScrapsSpareYards = false, OptionalBuildsPaid = false, DeepSitePenalty = 0 }, AiLevels.For(AiLevel.Hard, b) with { GuardedOriginWait = wait, FoundYardSystems = 0 }); // the yard foundings apart (2026-11-29)
            while (host.Game.Day < 1000 && host.Victory.Winner == null) m.Step();
            return host.Game.Events.OfType<Praedra.Core.Characters.CharacterCaptured>().Count(c => c.Side == Side.Collective && c.Cause == "MissionDuel");
        }
        int off = Duels(false), on = Duels(true);
        _out.WriteLine($"Collective leaders taken in mission duels by day 1000: {off} without, {on} with GuardedOriginWait");
        Assert.True(off >= 10, $"only {off} duel captures: the test no longer shows QA-136");
        Assert.True(on <= 2, $"{on} duel captures with GuardedOriginWait");
    }

    // Rooster 2026-11-29 (Paul: "ai must SPEND"): m2-construction §Founding a construction yard. With FoundYardSystems the Collective founds
    // construction yards on several worlds at once, so by day 400 it owns more of them and holds less refined unspent than without (seeds 1-4,
    // Hard mirror, MedE; 8 seeds measured: day 500 refined 1947 -> 441).
    [Fact]
    public void FoundYardSystems_TheCollectiveSpendsItsRefinedOnYardWorlds()
    {
        var r = MultiSeed.Play(new[] { 1, 2, 3, 4 }, seed =>
        {
            (int Yards, int Refined, int HandFoundings, int HandAtOnce) Run(int n)
            {
                var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE });
                var m = new AiMatch(host, AiLevels.For(AiLevel.Hard) with { FoundYardSystems = n }, AiLevels.For(AiLevel.Hard) with { FoundYardSystems = n });
                int handFound = 0, handAtOnce = 0;
                while (host.Game.Day < 400 && host.Victory.Winner == null)
                {
                    m.Step();
                    handFound += m.Hand.Submitted.Count(o => o.Detail.Contains("founded at", StringComparison.Ordinal));
                    int now = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Count(kv => host.Construction.ProjectAt(kv.Key, Praedra.Core.Construction.YardFamily.Construction) is { Founding: true });
                    handAtOnce = Math.Max(handAtOnce, now);
                }
                int yards = host.Economy.Objects.Count(o => o.Category == Praedra.Core.Economy.ObjectCategory.Facility && o.Completed
                    && host.Economy.OwnerOf(o) == Side.Collective && o.Class == "Construction Yard");
                return (yards, host.Economy.Refined(Side.Collective), handFound, handAtOnce);
            }
            var off = Run(0); var on = Run(8);
            return (off, on);
        });
        foreach (var x in r) _out.WriteLine($"Collective construction yards at day 400 off {x.off.Yards}, on {x.on.Yards}; refined off {x.off.Refined}, on {x.on.Refined}; Hand foundings on {x.on.HandFoundings} (only with no yard left)");
        Assert.True(r.Count(x => x.on.Yards > x.off.Yards) >= 3, "the Collective did not own more construction yards with FoundYardSystems in 3 of 4 games");
        Assert.True(r.Count(x => x.on.Refined < x.off.Refined) >= 3, "the Collective did not hold less refined with FoundYardSystems in 3 of 4 games");
        // the switch is the Collective's only: the Hand founds by FoundYardsBelow alone, one at a time, and on these seeds it keeps its yards and founds none
        Assert.All(r, x => Assert.Equal(0, x.on.HandFoundings));
        Assert.All(r, x => Assert.True(x.on.HandAtOnce <= 1, $"the Hand had {x.on.HandAtOnce} foundings at once"));
    }

    // Ponytail #466 (Rooster 2026-11-29): rule: m2-uprisings-and-garrison §Required garrison N. The parallel foundings take the upkeep margin,
    // so they wait while any held world is below the rule's required garrison (regiments in training counted), read from the worlds that day
    // (GarrisonsFirst off, so the garrison pass keeps no shortfall). The AI's own wishes and floors above N do not stop them.
    // Seed 1 MedE, Hard Collective with FoundYardSystems 8 and no refined reserve: the first day a parallel
    // founding starts while some world needs a garrison (N > 0), the same game with one world's regiments taken away the day before (test setup) starts none.
    [Fact]
    public void FoundYardSystems_NoFoundingWhileAWorldIsShortOfItsGarrison()
    {
        var p = AiLevels.For(AiLevel.Hard) with { FoundYardSystems = 8, ExtraYardRefinedReserve = 0, GarrisonsFirst = false };
        AiMatch Start(out GameHost host) { host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE }); return new AiMatch(host, AiLevels.For(AiLevel.Hard), p); }
        int Foundings(GameHost h) => h.Data.Galaxy.Systems.Count(s => h.Fleets.OwnerOf(s.Name) == Side.Collective
            && h.Construction.ProjectAt(s.Name, Praedra.Core.Construction.YardFamily.Construction) is { Founding: true });
        int Yards(GameHost h) => h.Economy.Objects.Count(o => o.Category == Praedra.Core.Economy.ObjectCategory.Facility && o.Completed && o.Class == "Construction Yard"
            && h.Economy.OwnerOf(o) == Side.Collective);

        var m = Start(out var host);
        int day = -1;
        while (host.Game.Day < 1500 && host.Victory.Winner == null)
        {
            int before = Foundings(host), yards = Yards(host), d = host.Game.Day;
            bool needs = host.Data.Galaxy.Systems.Any(s => host.Fleets.OwnerOf(s.Name) == Side.Collective && host.Support.RequiredGarrison(s.Name) > 0);
            m.Step();
            if (yards > 0 && needs && Foundings(host) > before) { day = d; break; } // a side with a yard founds only by FoundYardSystems; a world with a need N > 0
        }
        Assert.True(day >= 0, "no parallel founding while a world needs a garrison by day 1500: the test no longer shows the guard");

        var m2 = Start(out var host2);
        while (host2.Game.Day < day) m2.Step();
        var eco = host2.Economy;
        string? shortWorld = null;
        foreach (var w in host2.Data.Galaxy.Systems.Select(s => s.Name).Where(s => host2.Fleets.OwnerOf(s) == Side.Collective && host2.Support.RequiredGarrison(s) > 0)
                     .OrderBy(s => s, StringComparer.Ordinal))
        {
            foreach (var id in eco.ObjectsAt(w).Where(o => o.Category == Praedra.Core.Economy.ObjectCategory.Regiment && o.Completed && o.Side == Side.Collective && o.AboardShip == 0)
                         .Select(o => o.Id).OrderBy(i => i).ToList())
                eco.RemoveObject(id);
            if (host2.Support.GarrisonShort(w)) { shortWorld = w; break; } // below the rule's N (G < N), not only the AI's own wish
        }
        Assert.NotNull(shortWorld);
        int before2 = Foundings(host2);
        m2.Step();
        _out.WriteLine($"parallel founding on day {day}; with {shortWorld} short of its garrison: foundings {before2} -> {Foundings(host2)}");
        Assert.Equal(before2, Foundings(host2));
    }

    // CampaignSkipWon (Rooster 2026-11-30, plan-sense review): rule: ai tuning, SimpleAiParams.CampaignSkipWon. A new front never goes to a
    // sector the Collective already holds CampaignHoldPercent of, so no front opens one day and ends the next. Seed 7 MedE, Hard mirror, to
    // day 1600: off, the two slots open one-day fronts in won sectors (49 on main ce7d57c, 9 after #471); on, at most two.
    [Trait("Category", "Play")]
    [Fact]
    public void CampaignSkipWon_NoFrontOpensInASectorAlreadyWon()
    {
        int OneDayFronts(bool skip)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 7, Preset = StartPreset.MedE });
            var m = new AiMatch(host, AiLevels.For(AiLevel.Hard) with { DeepSitePenalty = 0 }, AiLevels.For(AiLevel.Hard) with { CampaignSkipWon = skip, SiegeMusterPercent = 0 }); // the Hand's deep economy and the siege muster apart (2026-11-30)
            var started = new Dictionary<int, int>(); // lookups only
            int brief = 0;
            while (host.Game.Day < 1600 && host.Victory.Winner == null)
            {
                m.Step();
                var now = m.Collective.FrontsNow;
                foreach (var f in now) started.TryAdd(f.Number, host.Game.Day);
                foreach (var n in started.Keys.Where(k => !now.Any(f => f.Number == k)).OrderBy(k => k).ToList())
                {
                    if (host.Game.Day - started[n] <= 1) brief++;
                    started.Remove(n);
                }
            }
            return brief;
        }
        int off = OneDayFronts(false), on = OneDayFronts(true);
        _out.WriteLine($"one-day fronts by day 1600: off {off}, on {on}");
        Assert.True(off >= 5, $"only {off} one-day fronts without the switch: the test no longer shows the flicker");
        Assert.True(on <= 2, $"{on} one-day fronts with CampaignSkipWon");
    }

    // SiegeMusterPercent at Hard only (Rooster 2026-11-30, rooster-log.md): the Medium Collective lost a little against the Grinder Hand.
    [Fact]
    public void SiegeMuster_IsOnAtHardOnly()
    {
        Assert.Equal(70, AiLevels.For(AiLevel.Hard).SiegeMusterPercent);
        Assert.Equal(240, AiLevels.For(AiLevel.Hard).SiegeMusterCycleDays); // #473: the muster holds piles 180 days of every 240, never for good
        Assert.Equal(180, AiLevels.For(AiLevel.Hard).SiegeMusterMaxDays);
        Assert.Equal(0, AiLevels.For(AiLevel.Medium).SiegeMusterPercent);
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).SiegeMusterPercent);
    }

    // SiegeMusterPercent (Rooster 2026-11-30): rule: ai tuning, SimpleAiParams.SiegeMusterPercent; m3-bombardment §2 hits = max(0, P - S), so
    // only a combined pile breaks Charter's walls. Hard mirror seeds 40 and 112 (MedE, main 6dbb939), left open at day 2000 by Charter's 160
    // shields (#467): off, the Collective's fleets out-shell the walls together but never gather (no held system ever hosts a pile above the
    // shields plus WinSiegeMarginPower); on (70, Hard), they gather at the rally and break the walls, or win outright.
    [Trait("Category", "Play")]
    [Fact]
    public void SiegeMuster_GathersAPileThatBreaksCharter()
    {
        var r = MultiSeed.Play(new[] { 40, 112 }, seed =>
        {
            (bool Gathered, int ShieldsAtEnd, Side? Winner) Run(int percent)
            {
                var host = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedE });
                var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard) with { SiegeMusterPercent = percent }); // off (0) is the Hard level without it
                string charter = ControlModule.CapitalSystem; bool gathered = false;
                int margin = AiLevels.For(AiLevel.Hard).WinSiegeMarginPower;
                while (host.Game.Day < 2000 && host.Victory.Winner == null)
                {
                    m.Step();
                    if (gathered || host.Game.Day % 10 != 0) continue;
                    int walls = host.Defenses.ShieldStrength(charter);
                    if (walls == 0) continue;
                    gathered = host.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.At != null && host.Fleets.OwnerOf(f.At) == Side.Collective)
                        .GroupBy(f => f.At!, StringComparer.Ordinal).Any(g => g.Sum(f => host.Bombardment.Power(f)) > walls + margin);
                }
                return (gathered, host.Defenses.ShieldStrength(charter), host.Victory.Winner);
            }
            return (Seed: seed, Off: Run(0), On: Run(70));
        });
        foreach (var x in r) _out.WriteLine($"seed {x.Seed}: off gathered {x.Off.Gathered}, Charter shields {x.Off.ShieldsAtEnd}, winner {x.Off.Winner?.ToString() ?? "none"}; on gathered {x.On.Gathered}, shields {x.On.ShieldsAtEnd}, winner {x.On.Winner?.ToString() ?? "none"}");
        Assert.All(r, x => Assert.False(x.Off.Gathered));
        Assert.All(r, x => Assert.Null(x.Off.Winner)); // both left open without the muster
        Assert.All(r, x => Assert.True(x.On.Gathered || x.On.Winner == Side.Collective, $"seed {x.Seed}: no siege pile gathered and no win"));
        Assert.All(r, x => Assert.True(x.On.ShieldsAtEnd == 0 || x.On.Winner == Side.Collective, $"seed {x.Seed}: Charter's walls still stand"));
    }
}
