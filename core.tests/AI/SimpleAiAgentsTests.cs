using Praedra.Core.AI;
using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Fog;
using Praedra.Core.Missions;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// The AI's characters and missions (SimpleAiParams.UseCharactersAndMissions, DEFAULT true; ai/05 characters, ai/07 §7 HQ search). Rules
// checked through the AI's own orders: m5-missions (StartMission, the Espionage and Reconnaissance successes that write HqHere), m5-fog-and-hq
// §N5 (KnownHq from the side's own picture), §N8 (the fogged AI reads only its KnowledgeView), §F6 (MoveHq), m5-characters (posts:
// AttachCharacter, AssignSystemGeneral). The thresholds are SimpleAiParams DEFAULTs; the limits below are measured with margin.
public class SimpleAiAgentsTests
{
    private readonly ITestOutputHelper _out;
    public SimpleAiAgentsTests(ITestOutputHelper o) { _out = o; }

    private static readonly SimpleAiParams Fog = new() { UseFog = true };

    private static (AiMatch M, GameHost H) Match(int seed, SimpleAiParams p, Side? passive = null, GameSettings? settings = null, int? startRefined = null)
    {
        var h = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = settings ?? Praedra.Core.Tests.Setup.DealSettings.FileOldVictory });
        if (startRefined is int r) foreach (var side in new[] { Side.Hand, Side.Collective }) h.Economy.SetPools(side, h.Economy.Raw(side), r);
        return (new AiMatch(h, p, p, passive), h);
    }

    /// <summary>The starting refined before Paul doubled it (2026-12-20, data/design/new-game-forces.csv start_refined 300 -> 600): the pins made
    /// before that day keep the old start, as they keep the switches of their day.</summary>
    private const int StartRefinedBefore20261220 = 300;

    private static int Sent(AiMatch m, string key) => m.Sent.GetValueOrDefault(key);

    // The switch: DEFAULT on; off gives the AI of before byte for byte. The hash is the one main (before this work package) prints for
    // `sim aivai --fog --seed 1 --days 1000`. The chase fix (m6/ai-chase, SimpleAiChaseTests) came later and is switched off here too, and so is the shelled-landing fix (m6/ai-stall, SimpleAiStallTests).
    // The cut-off Hearth's training yards (SimpleAiParams.CutOffTrainingYards, #636, 2026-12-18) are switched off here and below too: with them off the pins are unchanged.
    // So is the pursuit (SimpleAiParams.Pursue, m7-pursuit §7, 2026-12-25): with it off the pins are unchanged.
    // The Hand ferries (SimpleAiParams.HandFerryShips, #636, 2026-12-18) are switched off here and below too: with them off the pins are unchanged.
    [Fact]
    public void Switch_DefaultsOn_AndOffIsTheOldAi()
    {
        Assert.True(new SimpleAiParams().UseCharactersAndMissions);
        var (m, h) = Match(1, new SimpleAiParams { UseFog = true, UseCharactersAndMissions = false,
            RunnerRetreats = 0, RetreatCountsAsLoss = false, AvoidBlockedPaths = false, WinRushDefenders = -1, ShelledLandingNeed = false,
            FogAvoidEnemyStops = false, SplitHomeSurplus = false, DetourToHeldStop = false, InvasionBatchesOnly = false, ExplorerScouts = 0, FogGroundForgetDays = 0, LeaderMarks = false, ClassicGarrisonFloor = false,
            FinishWhenAheadRatio = 0, KeyHunt = false, TaskForces = false, CutOffTrainingYards = 0, HandFerryShips = 0, HandScoutRefusedDays = 0, Pursue = false });
        m.RunTo(1000);
        Assert.DoesNotContain(m.Sent.Keys, k => k.Contains("Mission", StringComparison.Ordinal) || k.Contains("Character", StringComparison.Ordinal) || k.Contains("General", StringComparison.Ordinal));
        // The pin moved when the harvester added saved state (m5-harvester: GameState.Harvester, SystemKnowledge.Destroyed). The game plays identically:
        // the old hash e8fb3f75...c779 is recovered exactly by removing those new fields from the hashed JSON (checked when the pin was moved).
        // v5 re-pin 2026-10-16: the v5 galaxy (555 systems, routes) changes every game, so the hash now pins this branch's old AI on the
        // v5 map; the new v5 AI fixes (FogAvoidEnemyStops, SplitHomeSurplus) and the AI trainer's fixes (DetourToHeldStop,
        // InvasionBatchesOnly, ExplorerScouts) are switched off above with the rest.
        // B2c re-pin 2026-10-17: the loyalty triggers add saved state (GameState.Loyalty, the per-system loss tallies) and one draw per capture
        // (the new owner's loyalty shift), so this game takes another course from its first capture. Unchanged after merging main (#57, #58).
        // B2e re-pin 2026-10-17: new saved character fields (injury points, leadership_adjustment 50 under the Seat of Power, the escape and
        // heal timers) and new rules this old AI cannot switch off (the Seat of Power raises Hand Admirals' and Generals' leadership, escape
        // delay draws at each capture, the Hurt roll on injuries) change the state and the game's course.
        // B4 re-pin 2026-10-18: setup now names fleets "Fleet n" and capital ships "<class> n" (B4 §12, display only; the ship name is saved
        // state). The game plays identically: with the naming step removed the hash is exactly B2e's 5e54e22f...e007 (checked when re-pinned).
        // B3 re-pin 2026-10-18: the Classic battle now follows the traced original (m4-battle-classic, batch B3) and AI sides use the AI threshold
        // of B6a §2, which changes every battle and so the game; the old AI is still the one played (all switches above unchanged).
        // Reveal re-pin 2026-10-18 (AI trainer, Dev lead's ask): FogParams.SetupRevealsFacilities is now DEFAULT on (Classic), so the day-0
        // pictures hold the core systems' facilities. With the reveal off the hash is exactly B3's 12fcdbf1...334b (checked when re-pinned).
        // B5b re-pin 2026-10-18: production and upkeep follow the Classic rules (batch B5b): build orders over the free upkeep are refused
        // (NoUpkeep), blockades and uprisings stop mines and refineries and take them out of capacity, every restart draws a startup
        // cycle, captured mines reset, shares are dealt incrementally (new saved fields WorkSide, Share, Startup), the autoscrap timer is
        // armed at the overdraft and new orders queue behind. These are core rules the old AI cannot switch off, so the game takes another course.
        // B5a re-pin 2026-10-17: derived control (ControlRule.Derived, the DEFAULT; the old AI cannot switch it off) recomputes every holder after
        // setup, lets worlds go neutral or join a side by support, hands a world over when its last regiment leaves, runs the sector steps, frees
        // and sends away characters at each flip, and adds saved state (ControlState.Contested, EverHeld): the game takes another course from
        // setup. Seed 1, 1000 days, as before (no seed change); re-measured on top of B3. The B6b garrison floor (ClassicGarrisonFloor) is off above
        // with the other AI switches; its off path keeps the B5a last-regiment guard (the hash is unchanged by that switch and by the squadrons
        // leaving a flipped world, checked 2026-10-18). Re-measured on top of B5b (main 682cd31), 2026-10-18.
        // AssaultOnly re-pin 2026-10-18 (Dev lead): ControlRule is DEFAULT AssaultOnly until the AI copes with Derived (QA 16-seed: 0/16 Hand
        // wins), so this game no longer runs derived control (the Derived hash was 78d21c94...d3ec). It still differs from main's edab04cb...c500
        // (the branch adds saved state, ControlState, and changes that run under both rules; not separated). Seed 1, 1000 days, on main 5437780 merged.
        // Blockade pause re-pin 2026-10-18 (Dev lead; Paul's economy/02 blockade rule is the DEFAULT, Classic is the switch): SuspendedLeaveCapacity is
        // now DEFAULT off and MineStopMode / YardStopMode DEFAULT Pause, core rules this old AI cannot switch off. With the three Classic switches set
        // (SuspendedLeaveCapacity on, both modes Abandon) the hash is exactly the AssaultOnly pin 1e675764...ba62 (checked when re-pinned, main eb722bd merged).
        // re-pinned 2026-10-18: battle default New (m4-battle-new) on top of fog group D storing characters (m5-fog-and-hq, was 9188df4d...05ff).
        // With Battle.Ruleset = Classic the battle part matched the previous pin exactly (checked when re-pinned on the battle branch).
        // Talented re-pin 2026-10-18 (Dev lead; Paul's random trainers, m5-characters-and-talent Rule New 4): TrainerPick is DEFAULT Random, so setup
        // draws 3 talented per side and their Talent (more draws, saved Talented, higher skills). With TrainerPick = Fixed the hash is exactly the
        // previous pin 55805ed7...c838 (checked when re-pinned, main 4691273).
        // Q17 re-pin 2026-10-18 (Dev lead; Paul's cards "Skip the strong" and "Leave out hunters"): the talented draw leaves out the already strong
        // and the never_talented hunters, so other characters are drawn. With TalentedSkipStrong and TalentedSkipFlagged off the hash is exactly
        // the previous pin 999219a6...fd00 (checked when re-pinned, main 71cc7b7).
        // Derived re-pin 2026-10-18 (AI trainer; Paul's card "Classic rule"): ControlRule is DEFAULT Derived again, a core rule this old AI cannot
        // switch off. FinishWhenAheadRatio (now DEFAULT 5) is switched off above with the other AI fixes. With ControlRule = AssaultOnly the hash
        // is exactly the previous pin 00e02e8c...701c (checked when re-pinned, main 2a9d16d).
        // B7 re-pin 2026-10-19 (Dev lead; the Classic bombardment, B7-bombardment): BombardWastedHits, BatteryReturnFire, BombardFleetsTogether,
        // BombardDamageScales and MilitaryCollateral are DEFAULT on, core rules this old AI cannot switch off. With those five switches off the hash
        // is exactly the previous pin ca568ccf...8252 (checked when re-pinned, main 07ff5e9; the gap fills C5, C7 and the C8 data do not touch this game).
        // v6 re-pin 2026-10-24 (Dev lead; Paul approved the two-arm spiral map, planets/16): every position, route and sector changed, and so
        // did the day-one deal, so this old AI plays another game on seed 1. All switches above unchanged.
        // Praedra names re-pin 2026-10-25 (Dev lead; Paul's order to remove every old placeholder name): systems are ordered by name, so the
        // renamed systems sort differently and seed 1 plays another game (the v6 pin was ca5216f4...e3be). All switches above unchanged.
        // QA-40 re-pin 2026-10-25 (the fixed v6 links; the rename pin was 48a89624...1270). All switches above unchanged.
        // Side words re-pin 2026-10-25 (Dev lead, Praedra names stage 3: Side.Hand -> Side.Hand...): the state JSON names its fields, so the hash
        // moved with the field names (QA-40 pin a492bf33...1d2e); the game is the same (a 1000-day campaign and 8 AI games print the same).
        // Harvester words re-pin 2026-10-25 (stage 3b: the harvester and Hold beam words in field and class names; side-words pin
        // 8b911e2b...634a); Talent words re-pin 2026-10-25 (stage 3d: the Talent words in field names; harvester pin f9bf473a...dad);
        // the game is the same each time (the campaign and 8 AI games print the same).
        // Harvester upkeep re-pin 2026-10-27 (Dev lead; Paul: upkeep 450, m5-harvester §1 Upkeep): this old AI builds its harvester and its upkeep
        // is now 450, a core rule it cannot switch off. With HarvesterParams.Upkeep = null (Classic 600) the hash is exactly the previous pin
        // bec66201...39a6 (checked when re-pinned, main bcce053).
        // Lone-regiment re-pin 2026-11-02 (Paul: "An unescorted regiment caught by an enemy fleet should be dead"; m3-troops-and-special-forces
        // §Sending a regiment alone, LoneRegimentsDie DEFAULT on, a core rule this old AI cannot switch off): 3 regiments on their way from the
        // yard are caught alone and destroyed in this game. With LoneRegimentsDie off the hash is exactly the previous pin fc9d696f...43ec
        // (checked when re-pinned, main 53bebfa).
        // Route thinning re-pin 2026-11-11 (Paul: "clean this mess of a route layout, reduce the number"; 394 links down to 280): the map
        // changes every path, so the game changes; the AI code does not. Previous pin affbf60b...a0c1.
        // Sector spread re-pin 2026-11-12 (Paul: "distribute some sectors a bit differently so they're using the galaxy a bit better"; 59 outer
        // sectors moved as whole blocks, the links unchanged): the sector spread changed the map, so every distance and many paths change and the
        // game changes; the AI code does not. Previous pin e7b86ea4...0b83.
        // Route stops re-pin 2026-11-12 (Paul, decision card "Add the stops", and Yard Road Fusoria-Commonhold): 8 great-route links now stop at
        // the system they were drawn through, so some paths change and the game changes; the AI code does not. Previous pin 8636bbfc...f01d.
        // Accent-free names re-pin 2026-11-15 (Paul: the pixel font has no é; Lore Master: Ciénaga -> Kelmeer): systems are ordered by name, so
        // Kelmeer now sorts before Gemshaft and seed 1 plays another game; the AI code does not change. Previous pin 8f68c3b5...5732.
        // Per-fleet OnContact re-pin 2026-11-21 (Dev lead; Paul: Defensive / Elusive per fleet, m4-battle-classic §1.3): the side-wide HandOnContact and
        // CollectiveOnContact left the battle state, so the state JSON changed; the AI always fights, so the game is the same (with the two fields
        // put back the hash is exactly the previous pin 79c342d3...2a4d, checked when re-pinned).
        // Fewer Hold beams re-pin 2026-11-22 (Dev lead; Paul's card "Fewer Hold beams", m4-retreat-damage-repair §6 HoldBeamMinPower DEFAULT 6): in this
        // game's New battles a Mandate or Decree no longer holds a leaving ship, so the game changes; the AI code does not. With HoldBeamMinPower 1
        // the hash is exactly the previous pin f07c1ab5...64b2 (checked when re-pinned).
        // Trainer pairs re-pin 2026-11-25 (Dev lead; Paul: "Only The Chair and Cassia for the Hand, and equivalent for the Collective", card "Match
        // the Hand"; m5-characters-and-talent Rule New 4b, TrainerPick DEFAULT Pair): Nobody and Ledger start aware at Talent 150 and 120 and the
        // talented draw leaves the four trainers out, a core rule this old AI cannot switch off. With TrainerPick = Random the hash is exactly the
        // previous pin af96c35e...c734 (checked when re-pinned).
        // Guarded-world re-pin 2026-11-28 (Dev lead; Paul's "Guarded world" on Maverick's card, m5-characters-and-talent §Autoroute step 3,
        // AutorouteToGuarded DEFAULT on): a leader whose world falls now walks to the nearest held world with an armed fleet of his side, a core
        // rule this old AI cannot switch off. With AutorouteToGuarded = false the hash is exactly the previous pin 762dab27...4879 (checked when
        // re-pinned).
        // Loyalty set-aside re-pin 2026-12-03 (Paul: "Let's remove the loyalty from the game for now"; Betrayal and LoyaltyTriggers DEFAULT off):
        // captures and battles no longer move leader loyalty, a core rule this old AI cannot switch off. With both on the hash is exactly the
        // previous pin 0d9652b3...a42b (checked when re-pinned).
        // Lane tolls re-pin 2026-12-03 (Dev lead; Paul's lane tolls build, m6-lane-tolls, LaneTolls DEFAULT on): great-route links held at both ends
        // add upkeep room (the Hand ends this game with the 500 cap), a core rule this old AI cannot switch off, so it builds more and the game
        // changes. With LaneTolls = false the hash is exactly the previous pin 62717f17...21ed, the loyalty set-aside pin (checked when re-pinned, and by the test below).
        // Raid ramp 2026-12-04 (Paul; m6-lane-tolls §T-5 Ramp, RaidCutRamp DEFAULT on): no re-pin: this old-AI game gives the same hash with
        // RaidCutRamp on and off (checked 2026-12-04), and the test below holds the ramp-off pin, so a later change that makes them differ shows
        // which rule moved.
        // Ox re-pin 2026-12-11 (Dev lead; Paul renamed the Plough to the Ox): the class name is saved state, so the hash moves; the game plays
        // identically (hashing with "Ox" mapped back to "Plough" gives exactly the previous pins dabe7812...d8d and 62717f17...21ed, checked when re-pinned).
        // Nine re-pin 2026-12-18 (Dev lead; Paul via the Lore Master: Nine combat 10 + 20, espionage 110 + 10, data/design/character-changes.csv): his
        // skills are saved state and roll differently, so the hash moves; with CharacterChanges off it is exactly the previous pin 7798cdf7...08b3
        // (main 357b2bf, checked when re-pinned). LaneTollsOff below runs with it off, so it keeps its pin from before the tolls.
        // Bond re-pin 2026-12-18 (Dev lead; Paul: Bond and Bond II carry twice the troops for half the cost and build time, m3-ships-and-fighters
        // §Troop ship changes, TroopShipChanges DEFAULT on, a core rule this old AI cannot switch off): the troop ships it builds cost less and carry
        // more, so the game changes. With TroopShipChanges off the hash is exactly the previous pin 7ebc30d5...9194 (main 63aaecb, checked when
        // re-pinned; Bond alone gave b529cbb1...a8f1). LaneTollsOff and RaidCutRampOff below run with it off.
        // Supply network re-pin 2026-12-18 (Dev lead; Paul: "YES! BUILD THIS", m6-supply-network, SupplyNetwork DEFAULT on, a core rule this old AI
        // cannot switch off): regiments trained for a world outside the network are refused, so the game changes. With SupplyNetwork off the hash is
        // exactly the previous pin 7ebc30d5...9194 (main 63aaecb, checked when re-pinned); the network alone gives 9223c5e8...2d63, the same with the
        // ramp off (RaidCutRampOff below). LaneTollsOff below runs with it off.
        // Both together (Bond and the network on, 2026-12-18) gave 8abc2c23...b429; with both off it is exactly 7ebc30d5...9194, checked when re-pinned.
        // Mule and Barge re-pin 2026-12-18 (Dev lead; Paul: "Apply the same treatment for troop transport for the collective", m3-ships-and-fighters
        // §Troop ship changes): the Collective's transports carry twice for half the price, so the game changes again; with TroopShipChanges off the
        // network-only hash 9223c5e8...2d63 is unchanged (RaidCutRampOff below still passes).
        // Starting refined re-pin 2026-12-20 (Dev lead; Paul: "Implement refined doubled at the start", data/design/new-game-forces.csv start_refined
        // 300 -> 600 for both sides): this old AI has more refined to spend, so the game changes; the AI code does not. With 300 starting refined
        // (Match's startRefined) the hash is exactly the previous pin aeaad57f...53f5 (main a8275dc, checked when re-pinned).
        // Harvested worlds re-pin 2026-12-21 (Paul: start every game with the lore's harvested worlds, m5-harvester §2b): five dead systems joined
        // the galaxy, which is ordered by name, so the game plays out differently; the AI code does not change. With the five rows and the list taken
        // out of the data this test and the three pins below give exactly their previous pins (checked when re-pinned). Previous pin 21ceabd8...c34d.
        // extra starting pairs re-pin 2026-12-25 (Paul: "Build it into the main game, not behind a switch", m5-setup-and-victory §Starting forces,
        // new-game-forces.csv extra_start_pairs Hand 20 / Collective 10): more room and income, so the game changes; the AI code does not. With both
        // rows at 0 this test and the two pins below give exactly their previous pins (checked when re-pinned). Previous pin 666d1bf4...6142.
        // Based squadrons re-pin 2026-12-25 (QA-206, m4-battle-new §10, §11.6): squadrons based on a planet now fight and live without a ship of
        // their side, a battle rule that this old AI's game meets, so it takes another course; the AI code does not change. With
        // NewBattleParams.BasedSquadronsFight off this test and the two pins below give exactly their previous pins (checked when re-pinned).
        // Previous pin 43eac84b...eff0.
        Assert.Equal("1138359d251611eeede97f7a12a2d29250aeecaf375b523383f7609d5f7d533f", h.StateHash());
    }

    // m6-lane-tolls T1 (the switch off changes nothing): the same old-AI game with LaneTolls off gives exactly the pin from before the tolls
    // (and with PriceChanges off, m3-ships-and-fighters §Price changes 2026-12-09: the Classic prices that pin was made with; likewise
    // CharacterChanges and TroopShipChanges off, 2026-12-18, and the 300 starting refined, 2026-12-20)
    [Fact]
    public void LaneTollsOff_IsThePinBeforeTheTolls()
    {
        var (m, h) = Match(1, new SimpleAiParams { UseFog = true, UseCharactersAndMissions = false,
            RunnerRetreats = 0, RetreatCountsAsLoss = false, AvoidBlockedPaths = false, WinRushDefenders = -1, ShelledLandingNeed = false,
            FogAvoidEnemyStops = false, SplitHomeSurplus = false, DetourToHeldStop = false, InvasionBatchesOnly = false, ExplorerScouts = 0, FogGroundForgetDays = 0, LeaderMarks = false, ClassicGarrisonFloor = false,
            FinishWhenAheadRatio = 0, KeyHunt = false, TaskForces = false, CutOffTrainingYards = 0, HandFerryShips = 0, HandScoutRefusedDays = 0, Pursue = false }, settings: Praedra.Core.Tests.Setup.DealSettings.FileOldVictory with { LaneTolls = false, PriceChanges = false, CharacterChanges = false, SupplyNetwork = false, TroopShipChanges = false }, startRefined: StartRefinedBefore20261220);
        m.RunTo(1000);
        Assert.Null(h.Game.State.Economy.Tolls);
        // harvested worlds re-pin 2026-12-21 (see above; without them exactly the previous pin c1824555...6bca)
        // extra starting pairs re-pin 2026-12-25 (see above; with both rows at 0 exactly the previous pin 37f04b2e...06df)
        // based squadrons re-pin 2026-12-25 (see above; with the switch off exactly the previous pin 30884fc6...7cce)
        Assert.Equal("0d11a9b6650b246961f4272ef2da53947433e625a309e270b74b07a94e1a9693", h.StateHash());
    }

    // m5-fog-and-hq §N8, FN3 in spirit: the agents code names no truth getter (all reads of the other side go through the "what the AI may see"
    // block of SimpleAi.cs, which reads the side's KnowledgeView with fog on). The behavioural FN tests in SimpleAiFogPlayTests are the real
    // proof; this catches a careless edit early.
    // m6-lane-tolls T29 (RaidCutRamp off is the 2026-12-03 rule): the same old-AI game with the ramp off gives exactly the pin from before the ramp
    // (with the 300 starting refined of its day, 2026-12-20)
    [Fact]
    public void RaidCutRampOff_IsThePinBeforeTheRamp()
    {
        var (m, h) = Match(1, new SimpleAiParams { UseFog = true, UseCharactersAndMissions = false,
            RunnerRetreats = 0, RetreatCountsAsLoss = false, AvoidBlockedPaths = false, WinRushDefenders = -1, ShelledLandingNeed = false,
            FogAvoidEnemyStops = false, SplitHomeSurplus = false, DetourToHeldStop = false, InvasionBatchesOnly = false, ExplorerScouts = 0, FogGroundForgetDays = 0, LeaderMarks = false, ClassicGarrisonFloor = false,
            FinishWhenAheadRatio = 0, KeyHunt = false, TaskForces = false, CutOffTrainingYards = 0, HandFerryShips = 0, HandScoutRefusedDays = 0, Pursue = false }, settings: Praedra.Core.Tests.Setup.DealSettings.FileOldVictory with { RaidCutRamp = false, TroopShipChanges = false }, startRefined: StartRefinedBefore20261220);
        m.RunTo(1000);
        Assert.False(h.Tolls.RaidCutRamp);
        // with the Bond changes on (2026-12-18) ramp on and off no longer give the same game, so this keeps them off: with the network on that is
        // the network's pin, the same with the ramp on and off
        // harvested worlds re-pin 2026-12-21 (see above; without them exactly the previous pin 9223c5e8...2d63)
        // extra starting pairs re-pin 2026-12-25 (see above; with both rows at 0 exactly the previous pin 3383973b...822a)
        // based squadrons re-pin 2026-12-25 (see above; with the switch off exactly the previous pin 2d179995...cf9f)
        Assert.Equal("9ac56e059a0bbdd299be95c375df4a7fa6ce744e735f7f70a9fe852bbb51ce37", h.StateHash());
    }

    [Fact]
    public void FN3_AgentsCodeNamesNoTruthGetter()
    {
        string src = File.ReadAllText(Path.Combine(TestData.RepoRoot, "core", "AI", "SimpleAiAgents.cs"));
        foreach (var bad in new[] { "HqSystem", "Game.Events", "SystemOwners", "TruthView", "Truth(", "RegimentsOnSystem", "Fleets.FleetsAt(", ".Hq.", "GameRng", "Rng.",
                                     "Missions.Defenders", "Missions.Missions", "SupportOf(", "IsUprising(", "Fog.Picture(" })
            Assert.False(src.Contains(bad, StringComparison.Ordinal), $"SimpleAiAgents.cs mentions {bad}");
    }

    // QA-8, B6c-15 in play (SimpleAiParams.LeaderMarks, DEFAULT off since 2026-10-18, QA-12; on here): while the Hand holds Charter The Chair is kept there (The Chair home),
    // so the Seat of Power stays on (m5-characters-and-talent §Seat of Power); the six story characters are never commanders and The Chair
    // is never a diplomat (B6c-14). Fogged Medium mirror, seeds 1 to 8, 1500 days: on 1500 of 1500 days on every seed with the
    // switch; 15 to 103 days without it, and The Chair held by the Collective on seeds 3, 4 and 6 (56, 203 and 84 days).
    [Trait("Category", "Play")]
    [Fact]
    public void LeaderMarks_ChairHome_TheSeatOfPowerStaysOn()
    {
        Assert.False(new SimpleAiParams().LeaderMarks);
        var games = MultiSeed.Play(new[] { 1, 2, 3, 4 }, seed =>
        {
            var (m, h) = Match(seed, Fog with { LeaderMarks = true }, startRefined: StartRefinedBefore20261220); // measured on 300; Paul kept it there 2026-12-20
            int on = 0, days = 0;
            while (h.Game.Day < 700 && h.Victory.Winner == null) { m.Step(); days++; if (h.Characters.SeatOfPowerOn) on++; }
            // B6c-14 in play: the six story characters are never made commanders, The Chair is never a diplomat
            var cp = h.Characters.Params;
            var story = new HashSet<int> { cp.Nobody, cp.Ledger, cp.Ravilla, cp.Chair, new SimpleAiParams().MaeAbaraId, h.Missions.Data.Numbers.MidwifeCharacterId };
            var ev = h.Game.Events;
            int commands = ev.OfType<CharacterAttached>().Count(e => e.Day > 0 && e.Post != CharacterPost.None && story.Contains(e.Character))
                         + ev.OfType<SystemGeneralAssigned>().Count(e => story.Contains(e.Character));
            int chairDiplomacy = ev.OfType<MissionStarted>().Count(e => e.MissionKind == MissionKind.Diplomacy && e.Characters.Items.Contains(cp.Chair));
            return (Seed: seed, On: on, Days: days, Commands: commands, ChairDiplomacy: chairDiplomacy);
        });
        foreach (var g in games)
        {
            _out.WriteLine($"seed {g.Seed}: Seat of Power on {g.On} of {g.Days} days; story commanders {g.Commands}; Chair diplomacy {g.ChairDiplomacy}");
            // 90%, not 95%: with ChairHomeAfterRecruiting (DEFAULT on) The Chair still recruits and subdues until the recruit pool is empty, so
            // one Subdue trip can take it away for weeks (seed 3 after Burn the Books, #248: a 48-day Subdue Uprising from day 362, 652 of 700 days)
            Assert.True(g.On * 10 >= g.Days * 9, $"seed {g.Seed}: Seat of Power on only {g.On} of {g.Days} days");
            Assert.Equal(0, g.Commands);
            Assert.Equal(0, g.ChairDiplomacy);
        }
    }

    // QA-7 follow-up (2026-10-18): since #69 a duel prisoner is held aboard the captor's fleet. The AI's Rescue planner looked only at held_at
    // (a planet). QA-13: Rescue at such a prisoner practically never succeeds (8 Medium mirrors: 458 tries, 3 rescues; only at fleets parked on
    // a captor-held world: 205 tries, 0), so the AI sends none and waits for that fleet to go (the RescueAboardFleets switch that tried it was
    // removed 2026-11-08, Ponytail audit). A Hand character is captured aboard a Collective fleet (Saltgreen on seed 1) on day 31.
    private static int RescuesAboard(SimpleAiParams p, out int prisonerId, out string? at)
    {
        // a passive Collective: its fleets stay put; LandPrisoners off, else New puts the prisoner ashore at the Collective-held system (CH38)
        var (m, h) = Match(1, p, passive: Side.Collective, settings: Praedra.Core.Tests.Setup.DealSettings.FileOldVictory with { Characters = new CharacterParams { LandPrisoners = false } });
        m.RunTo(30);
        var cp = h.Characters.Params;
        // the smallest Collective fleet standing away from the HQ (Saltgreen on seed 1; at the HQ the odds stay below the AI's floor)
        var fleet = h.Game.State.Fleets.Values.Where(f => f.Side == Side.Collective && f.At != null && f.At != h.HqSystem && f.Ships.Count > 0)
            .OrderBy(f => f.Ships.Count).ThenBy(f => f.Id).First();
        var prisoner = h.Characters.InPlay.Where(c => c.Side == Side.Hand && c.Status == CharacterStatus.Free && c.Transit == null && c.Id != cp.Chair
                                                      && !h.Missions.IsOnMission(c.Id))
            .OrderBy(c => c.Id).First();
        bool done = false;
        h.Game.RegisterHook("5.2", ctx =>
        {
            if (done) return; done = true;
            h.Characters.Capture(ctx, prisoner, Side.Collective, null, "test", canEscape: false, unit: new CaptorUnit(fleet.Id, fleet.At, MissionInvolved: true));
        });
        m.Step();
        Assert.Equal((CharacterStatus.Captured, fleet.Id, (string?)null), (prisoner.Status, prisoner.HeldAboard, prisoner.HeldAt));
        int rescues = 0;
        for (int d = 0; d < 150 && rescues == 0; d++)
        {
            m.Step();
            rescues += m.Hand.Submitted.Count(o => o.Kind == "MissionRescue" && o.Detail.Contains($"to {fleet.At} (character {prisoner.Id})", StringComparison.Ordinal));
        }
        prisonerId = prisoner.Id; at = fleet.At;
        return rescues;
    }

    [Fact]
    public void Rescue_LeavesAPrisonerHeldAboardTheCaptorFleet()
    {
        int rescues = RescuesAboard(new SimpleAiParams(), out int id, out var at);
        Assert.True(rescues == 0, $"{rescues} Rescue of {id} held aboard a fleet at {at}");
    }

    // ai/07 §7 (Hand: belief-map search with spies), m5-missions (Espionage writes the ground and HqHere), m5-fog-and-hq §N5. Against an
    // Collective that gives no orders the fogged Hand sends its spies to the best HQ candidates and takes the HQ. Measured on the 360-system
    // map (seed 1): KnownHq day 299, won day 352. On v5 the spies never find the HQ (Cutbank, beside Solacia, ranks low on the belief map: the
    // Collective would not hide there), on any of seeds 1 to 8, and the HQ falls to conquest; the old target (KnownHq by day 400) stays the
    // trainer's.
    // Over seeds 1 to 8 (MultiSeed), the day the HQ falls:
    //   8a378a8 (pre-B2e): 508, 634, 811, 514, 514, 616, 796, 787   (looks 15 to 36)
    //   9ec544f (B2e):     757, 475, 637, 745, 718, 814, 538, 643   (looks 17 to 31)
    // Floor: the HQ falls by day 1000 on at least 7 of 8. On every seed the spies keep looking (at least one look per 70 days, the old rate
    // of 20 looks in 1400 days) and at most 1 order in 20 is rejected.
    // Replaces (AI trainer, 2026-10-18, the Dev lead's ask) the seed-1 limit (1400, 700, then 800 on B2e), which moved with every new draw.
    [Fact]
    public void FoggedHand_AgainstPassiveCollective_SpiesSearchAndTheHqFalls()
    {
        var games = MultiSeed.Play(MultiSeed.OneToEight, seed =>
        {
            var (m, h) = Match(seed, Fog, passive: Side.Collective);
            while (h.Game.Day < 1000 && h.Victory.Winner == null) m.Step();
            var looks = h.Game.Events.OfType<MissionStarted>().Count(e => e.Side == Side.Hand && e.MissionKind is MissionKind.Espionage or MissionKind.Reconnaissance);
            bool fell = h.Victory.Winner == Side.Hand && h.Game.Events.Any(e => e is HqDestroyed);
            return (Seed: seed, Fell: fell, h.Game.Day, Looks: looks, m.TotalSent, m.TotalRejected);
        });
        foreach (var g in games) _out.WriteLine($"seed {g.Seed}: HQ fell {g.Fell} day {g.Day}; looks {g.Looks}; orders {g.TotalSent} rejected {g.TotalRejected}");
        Assert.True(games.Count(g => g.Fell) >= 7, $"the HQ fell by day 1000 on only {games.Count(g => g.Fell)} of 8 seeds");
        foreach (var g in games)
        {
            Assert.True(g.Looks * 70 >= g.Day, $"seed {g.Seed}: only {g.Looks} looks in {g.Day} days");
            Assert.True(g.TotalRejected * 20 <= g.TotalSent, $"seed {g.Seed}: {g.TotalRejected} of {g.TotalSent} orders rejected");
        }
    }

    // A moved HQ is found again (ai/07 §7; m5-fog-and-hq §F6 MoveHq, §N5). Against a passive Collective the test moves the HQ on day 0 (a
    // MoveHq order for the Collective) to the held system with HqMinLanes lanes or more that is farthest by travel; the Hand's picture must
    // later show the HQ at its new system, or the Hand takes it there. On the 360-system map the Hand knew the HQ first (seed 1: known
    // day 139, The Flats re-found 887 days after the move); on v5 the spies never find the first HQ (above), so the HQ moves before the
    // Hand knows it.
    // Over seeds 1 to 8 (MultiSeed; Cutbank -> The Rafts on every seed), the day the moved HQ is re-found or taken:
    //   8a378a8 (pre-B2e): taken 838, 781, 1480, 1006, 985, 982, 640, 724   (never re-found by a look)
    //   9ec544f (B2e):     taken 637, 886, 724, 682, re-found 1136, re-found 1237, taken 1063, 730
    // Floor: re-found or taken within 1300 days on at least 6 of 8. The spies seldom re-find it: what this pins is that the Hand gets
    // the moved HQ in the end, mostly by conquest.
    // Replaces (AI trainer, 2026-10-18, the Dev lead's ask) the seed-1 limit (1100, then 1200).
    [Trait("Category", "Play")]
    [Fact]
    public void FoggedHand_RefindsAMovedHq()
    {
        var games = MultiSeed.Play(MultiSeed.OneToEight, seed =>
        {
            var (m, h) = Match(seed, Fog, passive: Side.Collective);
            string from = h.HqSystem!; var g = h.Data.Galaxy;
            string dest = g.Systems.Select(s => s.Name)
                .Where(n => n != from && h.Fleets.OwnerOf(n) == Side.Collective && g.NearOf(g.Get(n).Index).Count >= Fog.HqMinLanes)
                .Select(n => (n, p: h.Fleets.FindPath(from, n, 100))).Where(t => t.p.Ok)
                .OrderByDescending(t => t.p.TotalTicks).ThenBy(t => t.n, StringComparer.Ordinal).First().n;
            h.Fog.SubmitMoveHq(Side.Collective, dest);
            int limit = h.Game.Day + 1300, refound = -1;
            while (h.Game.Day < limit && h.Victory.Winner == null)
            {
                m.Step();
                if (refound < 0 && h.HqSystem == dest && h.Fog.KnownHq(Side.Hand)?.System == dest) refound = h.Game.Day;
            }
            bool tookIt = h.Victory.Winner == Side.Hand && h.Game.Events.OfType<HqDestroyed>().Any();
            bool departed = h.Game.Events.Any(e => e is HqDeparted d && d.From == from);
            return (Seed: seed, From: from, Dest: dest, Departed: departed, Refound: refound, TookIt: tookIt, h.Game.Day, m.TotalSent, m.TotalRejected);
        });
        foreach (var g in games) _out.WriteLine($"seed {g.Seed}: HQ {g.From} -> {g.Dest}; re-found day {g.Refound}; taken {g.TookIt} day {g.Day}; orders {g.TotalSent} rejected {g.TotalRejected}");
        int got = games.Count(g => g.Refound > 0 || g.TookIt);
        Assert.True(got >= 6, $"the moved HQ was re-found or taken within 1300 days on only {got} of 8 seeds");
        foreach (var g in games)
        {
            Assert.True(g.Departed, $"seed {g.Seed}: the HQ did not leave {g.From}");
            Assert.True(g.TotalRejected * 20 <= g.TotalSent, $"seed {g.Seed}: {g.TotalRejected} of {g.TotalSent} orders rejected");
        }
    }

    // ai/05 (characters): both AIs put their best leaders on posts: fleet Admirals or Generals on strike fleets (AttachCharacter) and a
    // system General on the capital or HQ (AssignSystemGeneral); the core accepts them (m5-characters) and the posts are held (a system
    // General is released when the HQ moves away, so "held" is checked on any day).
    [Trait("Category", "Play")]
    [Fact]
    public void Leaders_GetPosts()
    {
        var (m, h) = Match(1, Fog);
        var held = new HashSet<Side>();
        // v5 re-pin 2026-10-16 (Paul chose re-pin on the map PR; the AI trainer owns restoring the old target): window 200 -> 700 days. On
        // the bigger map the Hand's first strike fleet strong enough for an officer (OfficerFleetStrength) forms later than day 200.
        while (h.Game.Day < 700 && h.Victory.Winner == null)
        {
            m.Step();
            foreach (var id in h.Game.State.Characters.SystemGenerals.Values) if (h.Characters.Get(id) is { } c) held.Add(c.Side);
        }
        foreach (var side in new[] { Side.Hand, Side.Collective })
        {
            int attach = Sent(m, $"{side} AttachCharacter"), general = Sent(m, $"{side} AssignSystemGeneral");
            int onPost = h.Characters.InPlay.Count(c => c.Side == side && c.Post != CharacterPost.None);
            int generals = h.Game.State.Characters.SystemGenerals.Values.Count(id => h.Characters.Get(id)?.Side == side);
            _out.WriteLine($"{side}: attach {attach}, system General {general}; now on posts {onPost}, system Generals {generals}");
            Assert.True(attach > 0, $"{side} gave no fleet posts");
            Assert.True(general > 0, $"{side} gave no system General");
            Assert.True(held.Contains(side), $"{side} never held a system General");
            Assert.Contains(h.Game.Events.OfType<CharacterAttached>(), e => e.Side == side && e.Post != CharacterPost.None);
        }
        Assert.DoesNotContain(m.Rejected.Keys, k => k.Contains("AttachCharacter", StringComparison.Ordinal) || k.Contains("AssignSystemGeneral", StringComparison.Ordinal));
    }

    // Both fogged AIs with characters and missions: missions are sent by both sides, and at most 5% of all AI orders are rejected, over
    // seeds 1 to 3 at 600 days.
    [Trait("Category", "Play")]
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void FogVsFog_MissionsSent_FewRejections(int seed)
    {
        var (m, h) = Match(seed, Fog);
        m.RunTo(600);
        int eMissions = m.Sent.Where(kv => kv.Key.StartsWith("Hand Mission", StringComparison.Ordinal)).Sum(kv => kv.Value);
        int aMissions = m.Sent.Where(kv => kv.Key.StartsWith("Collective Mission", StringComparison.Ordinal)).Sum(kv => kv.Value);
        _out.WriteLine($"seed {seed} day {h.Game.Day} winner {h.Victory.Winner}; missions Hand {eMissions} Collective {aMissions}; orders {m.TotalSent} rejected {m.TotalRejected}: " +
                       string.Join(", ", m.Rejected.Select(kv => kv.Key + " " + kv.Value)));
        Assert.True(eMissions > 0 && aMissions > 0);
        Assert.True(m.TotalRejected * 20 <= m.TotalSent, $"{m.TotalRejected} of {m.TotalSent} orders rejected");
    }

    // QA-6: B6c §7 (the Classic AI's Sabotage, Recon, espionage-team and Abduction/Assassination filters admit special forces, inferred from the
    // mask), B6b §9 (it keeps at least 8 special forces), m5-missions §Special forces (a special force is a team member only of the kinds whose
    // record mask holds its class bit). With SimpleAiParams.SpecialForceAgents (DEFAULT off) on, each side keeps SpecialForcesWanted special forces
    // of its agent classes and sends them alone on planned missions; off, no special force goes on a mission (the HQ-hunt speculators are Hard's).
    // Measured on 146027a + this change, seeds 1 to 4, fog, 1000 days (special-force missions Hand / Collective): 12/2, 0/1, 18/3, 16/3;
    // kinds Subdue (most), Espionage, Abduction. Floor: both sides send one on at least 3 of 4 seeds; only agent classes go; at most 1
    // order in 20 rejected. Off: none on seed 1. AI Recruitment (QA-12, MaxRecruiters 2) is off here: with it on, the recruited minors take
    // most jobs and the special forces go 0/0, 6/0, 1/0, 4/1 by day 1000 (1c3c353), so this test measures the special forces without it.
    [Trait("Category", "Play")]
    [Fact]
    public void SpecialForceAgents_AreBuiltAndGoOnMissionsTheirMaskAllows()
    {
        Assert.False(new SimpleAiParams().SpecialForceAgents);
        var p = Fog with { SpecialForceAgents = true, MaxRecruiters = 0 }; // recruits take the jobs first (QA-12 numbers below)
        var games = MultiSeed.Play(new[] { 1, 2, 3, 4 }, seed =>
        {
            var (m, h) = Match(seed, p);
            m.RunTo(1000);
            var sf = h.Game.Events.OfType<MissionStarted>().Where(e => e.SpecialForces.Items.Count > 0).ToList();
            var built = h.Game.Events.OfType<UnitCompleted>().ToDictionary(e => e.Object, e => e.Class); // a special force on a mission was built in play
            var classes = sf.SelectMany(e => e.SpecialForces.Items).Select(id => built.GetValueOrDefault(id, "start force")).Distinct().OrderBy(c => c, StringComparer.Ordinal).ToList();
            bool agentClassesOnly = sf.All(e => e.SpecialForces.Items.All(id => built.TryGetValue(id, out var c) && p.AgentForceClasses(e.Side).Contains(c)));
            return (Seed: seed, Hand: sf.Count(e => e.Side == Side.Hand), Collective: sf.Count(e => e.Side == Side.Collective),
                Kinds: string.Join(",", sf.Select(e => e.MissionKind).Distinct().OrderBy(k => k)), Classes: string.Join(",", classes),
                AgentOnly: agentClassesOnly, m.TotalSent, m.TotalRejected);
        });
        foreach (var g in games)
            _out.WriteLine($"seed {g.Seed}: special-force missions Hand {g.Hand} Collective {g.Collective}; kinds {g.Kinds}; classes {g.Classes}; orders {g.TotalSent} rejected {g.TotalRejected}");
        Assert.All(games, g => Assert.True(g.AgentOnly, $"seed {g.Seed}: a special force outside the agent classes went on a mission"));
        Assert.All(games, g => Assert.True(g.TotalRejected * 20 <= g.TotalSent, $"seed {g.Seed}: {g.TotalRejected} of {g.TotalSent} orders rejected"));
        Assert.True(games.Count(g => g.Hand > 0 && g.Collective > 0) >= 3, "both sides send special forces on at least 3 of 4 seeds");

        var (mo, ho) = Match(1, p with { SpecialForceAgents = false });
        mo.RunTo(1000);
        Assert.DoesNotContain(ho.Game.Events.OfType<MissionStarted>(), e => e.SpecialForces.Items.Count > 0);
    }

    // QA-12, B6c §7 list item 1 (Recruitment: up to 2 running while the side has anyone left to recruit, leadership at least 80) and The Chair-
    // home planner's start test (ctrl+0xa4 == 0: nobody left to recruit). m5-missions §6 Recruitment places the recruit at the target system.
    // Seed 1, fog, leader marks on, by day 700: the Hand's pool (19) empties on day 280, the Collective's (24) on day 357; at most 2 running per
    // side; the Seat of Power is on 360 of the 360 days from 60 days after the Hand's pool empties.
    // Checked: never more than MaxRecruiters Recruitments running per side; each recruiter has leadership at least RecruitMinLeadership when
    // sent; both pools empty by day 700; no Recruitment is sent once a side's pool is empty; after the Hand's pool empties the Seat of Power is on.
    [Trait("Category", "Play")]
    [Fact]
    public void Recruitment_TwoAtATime_UntilThePoolIsEmpty_ThenTheChairGoesHome()
    {
        var p = new SimpleAiParams();
        Assert.Equal((2, 80, true), (p.MaxRecruiters, p.RecruitMinLeadership, p.ChairHomeAfterRecruiting));
        var (m, h) = Match(1, Fog with { LeaderMarks = true }); // The Chair-home planner is a leader-marks rule (DEFAULT off)
        var running = new Dictionary<int, Side>(); // mission id -> side (lookup only)
        int maxE = 0, maxA = 0, weak = 0, afterEmpty = 0, seatDays = 0, seatOn = 0;
        int? emptyE = null, emptyA = null;
        int seen = 0;
        while (h.Game.Day < 700 && h.Victory.Winner == null)
        {
            m.Step();
            int today = h.Game.Day;
            var fresh = h.Game.Events.Skip(seen).ToList(); seen += fresh.Count;
            foreach (var e in fresh.OfType<MissionStarted>().Where(e => e.MissionKind == MissionKind.Recruitment))
            {
                running[e.Mission] = e.Side;
                if (e.Characters.Items.Any(id => h.Characters.EffectiveSkill(h.Characters.Get(id)!, Skill.Leadership) < p.RecruitMinLeadership)) weak++;
                if ((e.Side == Side.Hand ? emptyE : emptyA) != null) afterEmpty++;
            }
            foreach (var e in fresh.OfType<MissionEnded>()) running.Remove(e.Mission);
            maxE = Math.Max(maxE, running.Values.Count(s => s == Side.Hand));
            maxA = Math.Max(maxA, running.Values.Count(s => s == Side.Collective));
            if (emptyE == null && h.Characters.RecruitPoolOf(Side.Hand).Count == 0) emptyE = today;
            if (emptyA == null && h.Characters.RecruitPoolOf(Side.Collective).Count == 0) emptyA = today;
            if (emptyE is int d0 && today > d0 + 60) { seatDays++; if (h.Characters.SeatOfPowerOn) seatOn++; }
        }
        _out.WriteLine($"pools empty: Hand day {emptyE}, Collective day {emptyA}; most running {maxE}/{maxA}; weak recruiters {weak}; sent after empty {afterEmpty}; Seat of Power on {seatOn} of {seatDays} days");
        Assert.True(maxE <= p.MaxRecruiters && maxA <= p.MaxRecruiters, $"{maxE}/{maxA} Recruitments running at once");
        Assert.Equal(0, weak);
        Assert.Equal(0, afterEmpty);
        Assert.True(emptyE != null && emptyA != null, $"pools not empty by day 700: Hand {emptyE}, Collective {emptyA}");
        Assert.True(seatDays > 0 && seatOn * 20 >= seatDays * 19, $"Seat of Power on {seatOn} of {seatDays} days after the Hand's pool emptied");
    }

    // Key hunt (SimpleAiParams.KeyHunt, DEFAULT on; QA round 29). Fog, the Hand passive, seeds 1 to 4 (MultiSeed). On day 1 a test hook
    // hands Charter to the Collective (DebugApplyTroops: its place term; standard victory, the default settings), so the Collective is ahead and
    // still needs The Chair and Ravilla captured. With the hunt its spies look at systems its own picture shows Hand-held (or where its
    // picture last showed a key); the Collective plans no other Espionage, so without the hunt it sends none. rule: m5-fog-and-hq §N8 (the AI
    // reads only its side's knowledge), §F1 group D (an Espionage success writes the characters present).
    // Measured by day 800 (looks / first day a picture showed a key / Abductions at keys), AI trainer 2026-10-18 on main 4774ff7 plus the hunt:
    //   seed 1: 58 / never / 0;  seed 2: 68 / 642 / 5;  seed 3: 53 / 276 / 4;  seed 4: 40 / never / 0.  Off: 0 looks.
    // The Hand keeps all its ~140 systems here, so the sweep is slow; in a real endgame it holds far fewer.
    // Floor: at least 20 looks on every seed, none at a system the picture did not show Hand (or a key at); a key seen on at least 1 of 4.
    [Trait("Category", "Play")]
    [Fact]
    public void KeyHunt_AheadTheCollectiveLooksForTheChairAndRavilla_WhereItsPictureSays()
    {
        Assert.True(new SimpleAiParams().KeyHunt);
        var on = MultiSeed.Play(new[] { 1, 2, 3, 4 }, seed => Hunt(seed, Fog));
        foreach (var g in on) _out.WriteLine($"hunt on, seed {g.Seed}: {g.Looks} looks, {g.OffTarget} off target, a key first seen day {g.KeySeenDay}, {g.Abductions} Abductions at keys");
        foreach (var g in on)
        {
            Assert.True(g.Looks >= 20, $"seed {g.Seed}: only {g.Looks} looks");
            Assert.Equal(0, g.OffTarget);
        }
        Assert.True(on.Count(g => g.KeySeenDay != null) >= 1, $"a key seen on only {on.Count(g => g.KeySeenDay != null)} of 4 seeds");
        var off = Hunt(1, Fog with { KeyHunt = false });
        _out.WriteLine($"hunt off, seed 1: {off.Looks} looks");
        Assert.Equal(0, off.Looks);
    }

    private static (int Seed, int Looks, int OffTarget, int? KeySeenDay, int Abductions) Hunt(int seed, SimpleAiParams p)
    {
        var (m, h) = Match(seed, p, passive: Side.Hand, settings: new GameSettings()); // standard victory: Charter alone does not win
        var cp = h.Characters.Params; var keys = new[] { cp.Chair, cp.Ravilla };
        bool done = false;
        h.Game.RegisterHook("5.2", ctx => { if (!done) { done = true; h.Control.DebugApplyTroops(ctx, "Charter", Side.Collective, "Militia", 10); } });
        int looks = 0, offTarget = 0, abductions = 0, seen = 0; int? keySeen = null;
        while (h.Game.Day < 800 && h.Victory.Winner == null)
        {
            var view = h.Fog.ViewFor(Side.Collective);
            var pictured = view.CharactersSeen().Where(x => keys.Contains(x.Character.Id)).Select(x => x.System).ToHashSet(StringComparer.Ordinal); // lookup only
            var hand = h.Data.Galaxy.Systems.Select(x => x.Name).Where(n => view.Picture(n)?.Owner?.Value.Owner == Side.Hand).ToHashSet(StringComparer.Ordinal); // lookup only
            m.Step();
            var fresh = h.Game.Events.Skip(seen).ToList(); seen += fresh.Count;
            foreach (var e in fresh.OfType<MissionStarted>().Where(e => e.Side == Side.Collective))
            {
                if (e.MissionKind == MissionKind.Espionage) { looks++; if (!hand.Contains(e.Target) && !pictured.Contains(e.Target)) offTarget++; }
                if (e.MissionKind == MissionKind.Abduction && e.TargetCharacter is int t && keys.Contains(t)) abductions++;
            }
            if (keySeen == null && h.Fog.ViewFor(Side.Collective).CharactersSeen().Any(x => keys.Contains(x.Character.Id))) keySeen = h.Game.Day;
        }
        return (seed, looks, offTarget, keySeen, abductions);
    }

    // rule: ai tuning, SimpleAiParams.HandKeyHunt (AI trainer 2026-12-22, Dev lead's #678 review); m5-fog-and-hq §F7 (both sides learn the
    // HQ's destruction from HqDestroyed, and no picture keeps showing it), §F1 group D, §N8 (the AI reads only its side's knowledge).
    // Fog, seed 1, the Collective passive. On day 1 a test hook hands the Hearth's world to the Hand (the HQ falls), puts the Collective's two
    // standard keys on a Collective world A and gives the Hand an Espionage success at A (EspionageSuccess, the mission's own write). Then the keys
    // move to another Collective world B, unseen. The Hand's win target is A, where its picture last saw them, never B where they are; it stays
    // A even with a stale belief about the Hearth set by hand; and with the switch off there is no key target.
    [Fact]
    public void HandKeyHunt_TheStrikeGoesWhereThePictureLastSawTheKeys_NotWhereTheyAre()
    {
        Assert.True(new SimpleAiParams().HandKeyHunt);
        var (m, h) = Match(1, Fog, passive: Side.Collective, settings: new GameSettings());
        var keys = h.Victory.Keys.Where(k => k.Standard && k.Side == Side.Hand).Select(k => k.Character).Distinct().OrderBy(id => id).ToList();
        string hq = h.HqSystem!;
        var coll = h.Data.Galaxy.Systems.Select(s => s.Name).Where(n => h.Control.HolderOf(n) == Side.Collective && n != hq)
            .OrderBy(n => n, StringComparer.Ordinal).ToList();
        string a = coll[0], b = coll[1];
        bool done = false;
        h.Game.RegisterHook("5.2", ctx =>
        {
            if (done) return;
            done = true;
            foreach (var k in keys) h.Characters.Place(k, a);
            h.Fog.EspionageSuccess(ctx, Side.Hand, a);
            h.Control.DebugApplyTroops(ctx, hq, Side.Hand, "Tranches", 10);
        });
        m.Step();
        var view = h.Fog.ViewFor(Side.Hand);
        Assert.True(view.HqDestroyed);
        Assert.Null(view.KnownHq);
        Assert.Equal(Side.Collective, view.Picture(a)?.Owner?.Value.Owner);
        Assert.All(keys, k => Assert.Contains(view.CharactersSeen(), x => x.System == a && x.Character.Id == k));
        foreach (var k in keys) h.Characters.Place(k, b); // the keys move on; the Hand does not see it
        var hand = new SimpleAi(h, Side.Hand, Fog);
        hand.PlanDay(); // a whole day of the Hand's planning on its picture (its orders are never stepped)
        Assert.Equal(a, hand.WinTarget());
        hand.KnownEnemyHq = hq; // a stale belief about the dead Hearth does not hide the hunt
        Assert.Equal(a, hand.WinTarget());
        var off = new SimpleAi(h, Side.Hand, Fog with { HandKeyHunt = false });
        off.PlanDay();
        Assert.Null(off.WinTarget());
    }

    // rule: ai tuning, SimpleAiParams.HandHoldLanding (AI trainer 2026-12-22, Dev lead's #679 review); m2-uprisings-and-garrison §Required
    // garrison N (doubled in an uprising); m5-fog-and-hq §F1 group B, §N8 (the AI reads the support its picture last saw, not the truth).
    // Fog, seed 1, the Collective passive. On day 1 a test hook hands the Hearth's world to the Hand (the HQ falls), sets a Collective world W to
    // 80% Collective support and gives the Hand an Espionage success at W; afterwards W's true support drops to 30%. On day 2 a hook puts 20
    // spare regiments on the Hand's rally, so a landing may wait for its hold garrison (HoldCap). The Hand's hold need at W is the required
    // garrison at 20% Hand support (seen), doubled: 8; at the true 70% it would be 0. A pile with 2 aboard may not land; one with 8 may; a pile
    // that carries only 5 waits for 5; with the switch off nothing waits.
    [Fact]
    public void HandHoldLanding_APileWaitsForTheGarrisonThatEndsTheUprising_AtTheSupportItLastSaw()
    {
        Assert.True(new SimpleAiParams().HandHoldLanding);
        var (m, h) = Match(1, Fog, passive: Side.Collective, settings: new GameSettings());
        string hq = h.HqSystem!;
        string w = h.Data.Galaxy.Systems.Select(s => s.Name).Where(n => h.Control.HolderOf(n) == Side.Collective && n != hq)
            .OrderBy(n => n, StringComparer.Ordinal).First();
        bool done = false;
        h.Game.RegisterHook("5.2", ctx =>
        {
            if (done) return;
            done = true;
            h.Economy.SetCollectiveSupport(w, 80);
            h.Fog.EspionageSuccess(ctx, Side.Hand, w);
            h.Control.DebugApplyTroops(ctx, hq, Side.Hand, "Tranches", 10);
        });
        m.Step();
        var view = h.Fog.ViewFor(Side.Hand);
        Assert.True(view.HqDestroyed);
        Assert.Equal(80, view.Picture(w)?.Owner?.Value.CollectiveSupport);
        var first = new SimpleAi(h, Side.Hand, Fog);
        first.PlanDay();
        string rally = first.Rally()!;
        Assert.NotNull(rally);
        bool spares = false;
        h.Game.RegisterHook("5.2", ctx =>
        {
            if (spares) return;
            spares = true;
            h.Control.DebugApplyTroops(ctx, rally, Side.Hand, "Tranches", 20);
        });
        m.Step();
        h.Economy.SetCollectiveSupport(w, 30); // the truth moves on; the Hand's picture still says 80
        Assert.Equal(Side.Collective, h.Control.HolderOf(w));
        Assert.Equal(80, h.Fog.ViewFor(Side.Hand).Picture(w)?.Owner?.Value.CollectiveSupport);
        var sp = h.Support.Params;
        int seen = Praedra.Core.Support.SupportModule.RequiredGarrison(sp, 100 - 80, uprising: true, handInHarvesterSector: false);
        int truth = Praedra.Core.Support.SupportModule.RequiredGarrison(sp, 100 - 30, uprising: true, handInHarvesterSector: false);
        Assert.Equal(8, seen);
        Assert.Equal(0, truth);
        var hand = new SimpleAi(h, Side.Hand, Fog);
        hand.PlanDay();
        int cap = hand.HoldCap(12);
        Assert.Equal(8, cap); // HandHoldMax
        Assert.Equal(seen, hand.HoldNeed(w, cap));
        Assert.False(hand.HoldAllows(w, 2, cap));
        Assert.False(hand.HoldAllows(w, 7, cap));
        Assert.True(hand.HoldAllows(w, 8, cap));
        Assert.Equal(5, hand.HoldNeed(w, hand.HoldCap(5))); // a pile that carries 5 lands its 5
        var off = new SimpleAi(h, Side.Hand, Fog with { HandHoldLanding = false });
        off.PlanDay();
        Assert.Equal(0, off.HoldCap(12));
        Assert.True(off.HoldAllows(w, 2, off.HoldCap(12)));
    }

    // rule: m5-missions §6a.3 (a key target's chance is min(table, cap_percent)): with AbductionKeyCap (DEFAULT on) the planner reads the
    // The Chair's and Ravilla's Abduction chance as the core rolls it, so the odds floor (MissionMinOddsPercent) applies; off, the table alone.
    // Seed 1, the Collective's best fighter at day 0 against The Chair: 95 off, 2 on (the key-target file: The Chair 2, Ravilla 4).
    [Fact]
    public void AbductionOdds_OfAKeyTarget_ReadTheCap()
    {
        Assert.True(new SimpleAiParams().AbductionKeyCap);
        var (_, h) = Match(1, Fog);
        var cp = h.Characters.Params;
        var best = h.Characters.InPlay.Where(c => c.Side == Side.Collective).OrderByDescending(c => h.Characters.EffectiveSkill(c, Skill.Combat)).ThenBy(c => c.Id).First();
        var on = new SimpleAi(h, Side.Collective, Fog); var off = new SimpleAi(h, Side.Collective, Fog with { AbductionKeyCap = false });
        Assert.True(h.Missions.IsKeyTarget(MissionKind.Abduction, cp.Chair, out int capE));
        Assert.True(h.Missions.IsKeyTarget(MissionKind.Abduction, cp.Ravilla, out int capV));
        int e1 = on.AbductionPercentEstimate(best, cp.Chair, "Charter"), e0 = off.AbductionPercentEstimate(best, cp.Chair, "Charter");
        int v1 = on.AbductionPercentEstimate(best, cp.Ravilla, "Charter"), v0 = off.AbductionPercentEstimate(best, cp.Ravilla, "Charter");
        _out.WriteLine($"Chair {e0} -> {e1} (cap {capE}); Ravilla {v0} -> {v1} (cap {capV})");
        Assert.Equal(Math.Min(e0, capE), e1);
        Assert.Equal(Math.Min(v0, capV), v1);
        Assert.True(e0 > capE && e1 < new SimpleAiParams().MissionMinOddsPercent, $"Chair {e0} -> {e1}");
    }

    // Make every Collective non-major character a talented character (m5-missions §6b BooksNeedsTalent: the planner gives an untalented one 0).
    private static void TalentedCollective(GameHost h, bool aware = true)
    {
        foreach (var c in h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Collective && h.Characters.ClassOf(c).Kind != CharacterKind.Major))
            (c.TalentHolder, c.TalentDiscovered) = (true, aware);
    }

    // m5-missions §6b AI (SimpleAiParams.BurnTheBooks): seed 1, the Collective AI with fog sends one free non-major talented character on Burn the
    // Books to the Hand-held Charter on its first agents day; with the switch off it sends none; with no talented character it sends none
    // (BooksNeedsTalent, Decided by Paul 2026-11-04 20:47); with talented characters unaware of their Talent it sends none either (AI fair fog,
    // QA-93: a player sees Talent only once discovered).
    // BooksBlindPick (DEFAULT on, Paul 2026-11-06): the AI picks by skill alone, so it sends one with no talented or only unaware characters too.
    [Theory]
    [InlineData(true, true, 1, true, false)]
    [InlineData(false, true, 0, true, false)]
    [InlineData(true, false, 0, true, false)]
    [InlineData(true, true, 0, false, false)]
    [InlineData(true, false, 1, true, true)]
    [InlineData(true, true, 1, false, true)]
    public void BurnTheBooks_CollectiveAiSendsOneTeam(bool on, bool talented, int expected, bool aware, bool blind)
    {
        Assert.True(new SimpleAiParams().BooksBlindPick);
        Assert.True(new SimpleAiParams().BurnTheBooks); // DEFAULT on again since the AI trainer's 2026-11-05 run on the #254 rule; the test passes the switch
        var (_, h) = Match(1, Fog);
        Assert.Equal(Side.Hand, h.Fleets.OwnerOf(Praedra.Core.Control.ControlModule.CapitalSystem));
        if (talented) TalentedCollective(h, aware);
        // no talented non-major: since Rule New 4b (2026-11-25) the setup draw skips Nobody and Ledger, so on seed 1 it lands on non-majors; clear them
        else foreach (var c in h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Collective && h.Characters.ClassOf(c).Kind != CharacterKind.Major))
            (c.TalentHolder, c.TalentDiscovered) = (false, false);
        var ai = new SimpleAi(h, Side.Collective, Fog with { BurnTheBooks = on, BooksBlindPick = blind });
        List<StartMissionOrder> Books() => h.Game.Queue.OfType<StartMissionOrder>().Where(o => o.Kind == MissionKind.BurnTheBooks).ToList();
        for (int d = 0; d < 2 && Books().Count == 0; d++) { ai.PlanDay(); if (Books().Count == 0) h.Game.Step(); }
        var orders = Books();
        Assert.Equal(expected, orders.Count);
        if (expected == 0) return;
        var o = orders.Single();
        Assert.Equal((Side.Collective, Praedra.Core.Control.ControlModule.CapitalSystem, 1), (o.Side, o.TargetSystem, o.Characters.Count));
        var sent = h.Characters.Get(o.Characters[0])!;
        Assert.NotEqual(CharacterKind.Major, h.Characters.ClassOf(sent).Kind);
        if (!blind) Assert.True(sent.TalentHolder && sent.TalentDiscovered);
        if (blind && !talented) Assert.False(sent.TalentHolder); // picked by skill alone
    }

    // m5-missions §6b AI, BooksTalentWindow (AI trainer 2026-11-07; Paul: send Talented agents at the right moment): seed 1, fog on, one
    // non-major Collective character aware of his Talent (the last by id), the others with none. The Hand's public talented characters (The
    // Chair, Cassia Ravilla) are left where the setup puts them, with no word on them (so believed at Charter), or made Collective prisoners.
    // On: with a senser believed at Charter the aware one is never sent (another goes, blind); with none he goes first, before other jobs.
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    public void BurnTheBooks_TalentWindow_SendsKnownTalentOnlyWhenNoSenserIsAtCharter(bool on, bool senserThere, bool awareSent)
    {
        Assert.False(new SimpleAiParams().BooksTalentWindow);
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        var p = Fog;
        var (_, h) = Match(1, p);
        var mine = h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Collective && h.Characters.ClassOf(c).Kind != CharacterKind.Major && c.Placed && c.System != null)
            .OrderBy(c => c.Id).ToList();
        foreach (var c in mine) (c.TalentHolder, c.TalentDiscovered) = (false, false);
        var aware = mine.Last(); (aware.TalentHolder, aware.TalentDiscovered) = (true, true);
        var sensers = h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Hand && h.Characters.ClassOf(c).KnownTalent).ToList();
        Assert.NotEmpty(sensers);
        if (senserThere) Assert.Contains(sensers, e => e.System == charter && e.Status == CharacterStatus.Free); // where the setup puts The Chair
        else foreach (var e in sensers) (e.Status, e.Captor) = (CharacterStatus.Captured, Side.Collective); // no free known senser anywhere
        var ai = new SimpleAi(h, Side.Collective, p with { BurnTheBooks = true, BooksTalentWindow = on });
        List<StartMissionOrder> Books() => h.Game.Queue.OfType<StartMissionOrder>().Where(o => o.Kind == MissionKind.BurnTheBooks).ToList();
        for (int d = 0; d < 2 && Books().Count == 0; d++) { ai.PlanDay(); if (Books().Count == 0) h.Game.Step(); } // as BurnTheBooks_CollectiveAiSendsOneTeam
        var o = Books().Single();
        Assert.Equal(awareSent, o.Characters[0] == aware.Id);
    }

    // QA-97 (QA round 144): with fog the window trusted only five-day-fresh word on The Chair and Cassia Ravilla, so it never opened against a
    // Hand that kept them off Charter. BooksSenserInfoDays (DEFAULT 180): word that both stood elsewhere 30 days ago opens the window; with the
    // old 5 days it does not. Seed 1, fog, the notes put straight into the Collective's memory, as BurnTheBooks_AiWaitsAfterAFailedTry.
    [Theory]
    [InlineData(180, true)]
    [InlineData(5, false)]
    public void BurnTheBooks_TalentWindow_TrustsWordOnTheSensersForBooksSenserInfoDays(int infoDays, bool awareSent)
    {
        Assert.Equal(180, new SimpleAiParams().BooksSenserInfoDays);
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        var (_, h) = Match(1, Fog);
        var mine = h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Collective && h.Characters.ClassOf(c).Kind != CharacterKind.Major && c.Placed && c.System != null)
            .OrderBy(c => c.Id).ToList();
        foreach (var c in mine) (c.TalentHolder, c.TalentDiscovered) = (false, false);
        var aware = mine.Last(); (aware.TalentHolder, aware.TalentDiscovered) = (true, true);
        var elsewhere = mine.First().System!;
        Assert.NotEqual(charter, elsewhere);
        int day = h.Game.Day - 30;
        foreach (var e in h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Hand && h.Characters.ClassOf(c).KnownTalent).OrderBy(c => c.Id))
            h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = AiNoteKind.EnemyCharacterAt, Value = e.Id, Day = day, Floor = day, System = elsewhere });
        var ai = new SimpleAi(h, Side.Collective, Fog with { BurnTheBooks = true, BooksTalentWindow = true, BooksSenserInfoDays = infoDays });
        List<StartMissionOrder> Books() => h.Game.Queue.OfType<StartMissionOrder>().Where(o => o.Kind == MissionKind.BurnTheBooks).ToList();
        for (int d = 0; d < 2 && Books().Count == 0; d++) { ai.PlanDay(); if (Books().Count == 0) h.Game.Step(); } // as BurnTheBooks_CollectiveAiSendsOneTeam
        Assert.Equal(awareSent, Books().Single().Characters[0] == aware.Id);
    }

    // QA-97 (QA round 145): a failed roll by a blind agent kept the known-Talent agent home for BooksRetryDays. The aware pass now waits only
    // after a foiled try (note value 1: betrayed or sensed). Seed 1, fog, the sensers made Collective prisoners (window open), a failed try 10
    // days ago in the Collective's memory.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void BurnTheBooks_TalentWindow_OnlyAFoiledTryKeepsTheAwareAgentHome(int foiled, bool sent)
    {
        var (_, h) = Match(1, Fog);
        var aware = OneAwareCollective(h);
        foreach (var e in h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Hand && h.Characters.ClassOf(c).KnownTalent))
            (e.Status, e.Captor) = (CharacterStatus.Captured, Side.Collective);
        int day = h.Game.Day - 10;
        h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = AiNoteKind.BooksFailed, Day = day, Floor = day, Value = foiled, System = Praedra.Core.Control.ControlModule.CapitalSystem });
        var ai = new SimpleAi(h, Side.Collective, Fog with { BurnTheBooks = true, BooksTalentWindow = true });
        List<StartMissionOrder> Books() => h.Game.Queue.OfType<StartMissionOrder>().Where(o => o.Kind == MissionKind.BurnTheBooks).ToList();
        for (int d = 0; d < 2 && Books().Count == 0; d++) { ai.PlanDay(); if (Books().Count == 0) h.Game.Step(); }
        Assert.Equal(sent, Books().Count == 1 && Books()[0].Characters[0] == aware.Id);
        if (!sent) Assert.Empty(Books());
    }

    // QA-97 (QA round 145): the Collective rarely looked at Charter, so its window stayed shut. With a known-Talent agent free and no group D
    // picture of Charter within BooksCharterLookDays (DEFAULT 30), a spy looks at Charter; with 0 no look goes there. Seed 1, fog, day 0-1.
    [Theory]
    [InlineData(30, true)]
    [InlineData(0, false)]
    public void BurnTheBooks_TalentWindow_LooksAtCharterWhenItsPictureIsOld(int lookDays, bool look)
    {
        Assert.Equal(30, new SimpleAiParams().BooksCharterLookDays);
        const string charter = Praedra.Core.Control.ControlModule.CapitalSystem;
        var (_, h) = Match(1, Fog);
        OneAwareCollective(h);
        var ai = new SimpleAi(h, Side.Collective, Fog with { BurnTheBooks = true, BooksTalentWindow = true, BooksCharterLookDays = lookDays });
        bool Looked() => h.Game.Queue.OfType<StartMissionOrder>().Any(o => o.Kind == MissionKind.Espionage && o.TargetSystem == charter);
        for (int d = 0; d < 2 && !Looked(); d++) { ai.PlanDay(); if (!Looked()) h.Game.Step(); }
        Assert.Equal(look, Looked());
    }

    // one non-major Collective character aware of his Talent (the last by id), the others with none
    private static CharacterRecord OneAwareCollective(GameHost h)
    {
        var mine = h.Game.State.Characters.Characters.Values.Where(c => c.Side == Side.Collective && h.Characters.ClassOf(c).Kind != CharacterKind.Major && c.Placed && c.System != null)
            .OrderBy(c => c.Id).ToList();
        foreach (var c in mine) (c.TalentHolder, c.TalentDiscovered) = (false, false);
        var aware = mine.Last(); (aware.TalentHolder, aware.TalentDiscovered) = (true, true);
        return aware;
    }

    // m5-missions §6b AI (SimpleAiParams.BooksRetryDays, DEFAULT 180): a failed Burn the Books in the AI memory inside the window stops a new
    // try; one older than the window does not. Seed 1, fog, the note put straight into the Collective's memory.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-179, 0)]
    [InlineData(-181, 1)]
    public void BurnTheBooks_AiWaitsAfterAFailedTry(int ageDays, int expected)
    {
        Assert.Equal(180, new SimpleAiParams().BooksRetryDays);
        var (_, h) = Match(1, Fog);
        int day = h.Game.Day + ageDays;
        TalentedCollective(h);
        h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = AiNoteKind.BooksFailed, Day = day, Floor = day, System = Praedra.Core.Control.ControlModule.CapitalSystem });
        var ai = new SimpleAi(h, Side.Collective, Fog with { BurnTheBooks = true });
        List<StartMissionOrder> Books() => h.Game.Queue.OfType<StartMissionOrder>().Where(o => o.Kind == MissionKind.BurnTheBooks).ToList();
        for (int d = 0; d < 2 && Books().Count == 0; d++) { ai.PlanDay(); if (Books().Count == 0) h.Game.Step(); } // as BurnTheBooks_CollectiveAiSendsOneTeam
        Assert.Equal(expected, Books().Count);
    }

    // AfterCharterDiplomats (AI trainer 2026-10-27, slow wars): the Collective holding Charter keeps up to that many diplomats out (the cap the
    // mission planner applies), MaxDiplomats otherwise; the Hand never reads it. Seed 1 at setup, Charter given to the Collective or left to the
    // Hand (FleetModule.SetOwner). rule: ai tuning, SimpleAiParams.AfterCharterDiplomats.
    [Fact]
    public void AfterCharterDiplomats_MoreDiplomatsOnlyWhileTheCollectiveHoldsCharter()
    {
        int Wanted(Side side, int after, bool collectiveHoldsCharter)
        {
            var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });
            if (collectiveHoldsCharter) h.Fleets.SetOwner(Praedra.Core.Control.ControlModule.CapitalSystem, Side.Collective);
            return new SimpleAi(h, side, AiLevels.For(AiLevel.Medium) with { AfterCharterDiplomats = after }).DiplomatsWanted();
        }
        int max = new SimpleAiParams().MaxDiplomats;
        Assert.Equal(8, Wanted(Side.Collective, 8, true));
        Assert.Equal(max, Wanted(Side.Collective, 8, false));
        Assert.Equal(max, Wanted(Side.Collective, 0, true));
        Assert.Equal(max, Wanted(Side.Hand, 8, false));
        Assert.Equal(8, AiLevels.For(AiLevel.Medium).AfterCharterDiplomats);
    }
    // m5-fog-and-hq §N6b + SimpleAiParams.HarvesterYardValue (Paul 2026-10-27: spies spot a harvester being built, Spike teams go at that yard; m5-harvester §5 SpikeInYard)
    private static int YardSpikes(int value, out bool seen, int? floor = null, int goneDay = -1, int countFrom = 0, int seed = 1)
    {
        // tuned on the start of before 2026-11-20 (no big Hand start, the Collective's base at The Shoal), as DealSettings.FileOldVictory
        var h = NewGame.Create(new NewGameOptions { Seed = seed, Preset = StartPreset.MedA, Settings = new GameSettings { BigHandStart = false, CollectiveBaseDraw = false } });
        var p = AiLevels.For(AiLevel.Medium) with { HarvesterYardValue = value, BurnTheBooks = false }; // Burn the Books off: it would take the free Sabotage-capable agents this test counts
        if (floor is int f) p = p with { HarvesterYardMinOddsPercent = f };
        var m = new AiMatch(h, null, p, passive: Side.Hand);
        const string yard = "Navalia";
        h.Construction.SubmitBuild(Side.Hand, yard, YardFamily.Shipyard, Praedra.Core.Economy.EconomyModule.HarvesterClass, 1);
        bool looked = false;
        h.Game.RegisterHook("5.2", ctx => { if (looked) return; looked = true; h.Fog.EspionageSuccess(ctx, Side.Collective, yard); }); // m5-fog-and-hq §N6b
        int n = 0;
        for (int d = 0; d < 60; d++)
        {
            if (d == goneDay) // as AiMemory.Ingest notes a ProjectCancelled of that yard in the side's feed (QA-61)
                h.AiMemoryFor(Side.Collective, true).Notes.Add(new AiNote { Kind = AiNoteKind.HarvesterYardGone, System = yard, Day = h.Game.Day, Floor = h.Game.Day });
            m.Step();
            if (d >= countFrom) n += m.Collective.Submitted.Count(o => o.Kind == "MissionSpikeTheHarvester" && o.Detail.Contains($"to {yard} ", StringComparison.Ordinal));
        }
        seen = h.Fog.ViewFor(Side.Collective).HarvesterQueued(yard);
        return n;
    }

    [Fact]
    public void HarvesterYardValue_SendsASpikeTeamToAHarvesterSeenUnderConstruction_OnlyWithTheSwitch()
    {
        int on = YardSpikes(600, out bool seenOn), off = YardSpikes(0, out bool seenOff);
        Assert.True(seenOn && seenOff); // the spy's look shows the harvester in both games
        Assert.True(on > 0, $"on {on}");
        Assert.Equal(0, off);
    }

    // SimpleAiParams.HarvesterYardMinOddsPercent (QA-60): the yard hunt's Spike jobs use their own odds floor, not MissionMinOddsPercent
    [Fact]
    public void HarvesterYardMinOddsPercent_IsTheFloorForTheYardSpikes()
    {
        int low = YardSpikes(2000, out bool seenLow, floor: 1), shut = YardSpikes(2000, out bool seenShut, floor: 101);
        Assert.True(seenLow && seenShut);
        Assert.True(low > 0, $"floor 1: {low}");
        Assert.Equal(0, shut); // no chance reaches 101%
        Assert.Equal(1, new SimpleAiParams().HarvesterYardMinOddsPercent);
    }

    // AiNoteKind.HarvesterYardGone (QA-61): the end of the yard's build in the feed voids the older sighting, so no Spike goes to an empty yard
    [Fact]
    public void HarvesterYardGone_StopsTheSpikesAtThatYard()
    {
        // seed 4: old-tongue names 2026-11-16 reordered the systems, and seed 1's Collective no longer sends a second Spike after day 1
        int kept = YardSpikes(2000, out _, countFrom: 25, seed: 4), gone = YardSpikes(2000, out bool seen, goneDay: 20, countFrom: 25, seed: 4);
        Assert.True(seen); // the picture still shows the build: only the note voids it
        Assert.True(kept > 0, $"kept {kept}");
        Assert.Equal(0, gone);
    }

    // AiMemory.Ingest (QA-61): an enemy shipyard project that ends, or its harvester spiked in the yard, is noted; own projects and other yards are not
    [Fact]
    public void AiMemory_NotesTheEndOfAnEnemyShipyardProject()
    {
        var mem = new AiMemory { Side = Side.Collective, Fog = true };
        var none = new ValueList<int>(Array.Empty<int>());
        mem.Ingest(new GameEvent[]
        {
            new ProjectCancelled(0, 5, Side.Hand, "Navalia", YardFamily.Shipyard, "YardLost", none),
            new ProjectCancelled(1, 5, Side.Hand, "Charter", YardFamily.Training, "YardLost", none),
            new ProjectCancelled(2, 5, Side.Collective, "The Thaw", YardFamily.Shipyard, "Stop", none),
            new Praedra.Core.Harvester.HarvesterDestroyed(3, 6, Side.Hand, 7, "Charter", "SabotageInYard"),
            new Praedra.Core.Harvester.HarvesterDestroyed(4, 6, Side.Hand, 8, "Midway", "Battle"),
        }, _ => false);
        Assert.Equal(new[] { "Navalia", "Charter" }, mem.Notes.Where(n => n.Kind == AiNoteKind.HarvesterYardGone).Select(n => n.System!).ToArray());
    }
    // rule: ai tuning, SimpleAiParams.StrandedAgentsHome (AI trainer 2026-11-26; m5-missions §Foiled: an escaped member stands free at the place
    // of the check, and a mission is checked at its origin too). Seed 1 MedE, Medium mirror, to day 130: off, the Collective starts missions from
    // a system the Hand holds (measured 42, among them 11 Espionage from Charter in 22 days, each sensed before it left); on, none. Over 16 Medium mirrors to
    // day 800 (sim probe), 954 of 2993 Collective missions left from Hand worlds and 899 were sensed at the origin; on, 4 and 11.
    [Trait("Category", "Play")]
    [Fact]
    public void StrandedAgentsWalkHomeBeforeAnyMission()
    {
        int FromEnemy(bool on)
        {
            var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            var p = AiLevels.For(AiLevel.Medium) with { StrandedAgentsHome = on };
            var m = new AiMatch(h, p, p);
            int n = 0;
            while (h.Game.Day < 130)
            {
                int seen = h.Game.Events.Count;
                m.Step();
                for (int i = seen; i < h.Game.Events.Count; i++)
                    if (h.Game.Events[i] is MissionStarted ms && ms.Side == Side.Collective && h.Fleets.OwnerOf(ms.Home) == Side.Hand) n++;
            }
            return n;
        }
        int off = FromEnemy(false), on = FromEnemy(true);
        _out.WriteLine($"Collective missions started from Hand systems by day 130: off {off}, on {on}");
        // 2026-11-27: 3 off with the commander's plans at Medium (the walled Charter changes the early game); the case still arises
        Assert.True(off >= 1, $"off: {off} (the case this guards no longer arises on seed 1)");
        Assert.Equal(0, on);
    }
}
