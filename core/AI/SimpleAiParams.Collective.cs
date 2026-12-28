namespace Praedra.Core.AI;

/// <summary>
/// The Collective commander's later plans (AI trainer "Rooster", from 2026-11-27; design specs/engine/ai-notes/2026-11-26-adaptive-commander.md
/// §3, the Collective's plans 11 to 16 and 1 to 8). AI tuning values, not rules of the game: each is a DEFAULT chosen here, off unless a level
/// turns it on. Kept apart from SimpleAiParams.cs so two AI trainers can work at once.
/// </summary>
public sealed partial record SimpleAiParams
{
    /// <summary>
    /// Neutralise (the commander's Collective plan 11, "Hollow out"): Hand worlds whose people half side with the Collective (its support
    /// NeutraliseMinSupport or more) and that hold few regiments are shelled with the Military target until no regiment stands there. Then
    /// control is worked out from support alone (m2-control-and-capture §Control: no troops, 60 or more joins that side, 41 to 59 neutral), so
    /// the world goes neutral or joins the Collective with no landing and no Collective garrison. A front whose sector fits it best runs it
    /// (FrontPlans). Off = no such plan (DEFAULT).
    /// </summary>
    public bool Neutralise { get; init; }
    /// <summary>Neutralise: the least Collective support seen on a Hand world for it to be shelled bare (41 = it goes at least neutral).</summary>
    public int NeutraliseMinSupport { get; init; } = 41;
    /// <summary>Neutralise: the most Hand regiments seen on a world for it to be worth shelling bare.</summary>
    public int NeutraliseMaxDefenders { get; init; } = 3;
    /// <summary>Neutralise: the most shellings of one world in 30 days (the fog hides whether the last regiment died).</summary>
    public int NeutraliseShellsPer30Days { get; init; } = 8;
    /// <summary>Neutralise: a world in a Neutralise front is worth this percent of a plain invasion target there (the troops it saves).</summary>
    public int NeutraliseFrontPercent { get; init; } = 300;
    /// <summary>Neutralise: a world outside a Neutralise front is worth this percent of a plain invasion target (0 = only inside the front).</summary>
    public int NeutraliseElsewherePercent { get; init; }
    /// <summary>
    /// Refit away (Rooster 2026-11-27, after #416: Neutralise keeps the warships out shelling, so the refit, which scrapped only idle ships on
    /// held worlds, found half as many; Paul 2026-11-26: the best navy): the refit (RefitBelowPercent) may also scrap a weak warship of a fleet
    /// standing on a world the side does not hold, when the ship carries nothing, no enemy fleet is seen there, no regiment is aboard and no landing of that fleet is pending (a shelling is no
    /// bar: the scrapped ship only stops adding its power). Off = only idle ships on held worlds (DEFAULT, the AI before 2026-11-27).
    /// </summary>
    public bool RefitAway { get; init; }
    /// <summary>
    /// Raid past the shields (Rooster 2026-11-27; QA of #416: RaidTarget never read the shields, so a pile under them shelled for no hits,
    /// m3-bombardment §2 hits = max(0, P - S), and Maverick's GuardRaidedShields beat the raids that way): a raid is picked and made only where
    /// the pile's power beats the shields seen, or the pile carries Wreckers (WreckShields); a garrison is shelled only where the power there beats
    /// them. Off = shellings ignore the shields (DEFAULT).
    /// </summary>
    public bool RaidShieldsSeen { get; init; }
    /// <summary>
    /// Wreck the shields (Paul 2026-11-27 on #412, special forces aboard fleets: "a raiding fleet carrying 9 saboteurs could be nasty", use it
    /// hard): armed Collective fleets take Wreckers aboard at held worlds; a pile carrying them may pick a raid or Neutralise target whose shields
    /// its power does not beat, and over it launches the Wreckers from orbit one at a time (Sabotage, half the spot chance, defences first)
    /// until the shields fall or no Wrecker is left, then shells. The preparation is visible: shields fall before the strike. Off = no Wrecker
    /// boards (DEFAULT).
    /// </summary>
    public bool WreckShields { get; init; }
    /// <summary>
    /// Heavy guns sense (Rooster 2026-12-09, after #541 put Covenant IIs on the Hand's walled worlds): a Covenant fires one heavy-cannon shot at a
    /// shelling capital ship each strike (B7-bombardment §4); a Covenant II's 5000 is more than the hull and shields of any Collective ship, so
    /// every shelling day there costs one ship per Covenant, with the troops aboard. With the switch on, the Collective does not raid or
    /// Neutralise a world where it sees heavy guns, does not shell such a world's garrison unless it is the world that wins the game (it lands
    /// at once when the troops aboard suffice, else it leaves), counts such a world's full garrison when it picks a target, and launches its
    /// Wreckers there before any shelling (Sabotage, defences first). Off = the AI before (DEFAULT).
    /// </summary>
    public bool HeavyGunsSense { get; init; }
    /// <summary>
    /// Hearth walls (Rooster 2026-12-10, after #545 the Hard Hand pins the Hearth with 14 ships, shells its two old Escrow I shields (80) and its
    /// garrison away in one or two days, and lands): the Hearth's world keeps <see cref="SimpleAiParams.FortifyShields"/> shield generators of the
    /// best class it has researched (Escrow II, 80 each, cheaper to keep than an Escrow I), its Lien-150s, and this many Covenant IIs (each one
    /// destroys a shelling ship a day, B7-bombardment §4). An older shield there is scrapped once the better ones stand; with no energy slot
    /// free, a mine or refinery there makes room. 0 = off (DEFAULT).
    /// </summary>
    public int HearthCovenants { get; init; }
    /// <summary>
    /// FighterAnswer (Paul 2026-12-11, "Yes!" to an AI that answers the Hand's fighter mix): the Collective picks the fighter for its bays by
    /// short New battles, fought to the end, of its own carriers (the classes it fields, weighted by their bays) with their bays full of each
    /// fighter against the Hand line it has sighted (BattleYardstick's line and battles, fog only). Its warships keep the strength formula.
    /// Off (DEFAULT).
    /// </summary>
    public bool FighterAnswer { get; init; }
    /// <summary>
    /// The value of a facility research job (0 = <see cref="ResearchValue"/>). AI trainer "Rooster" 2026-12-10: the Collective starts with no
    /// facility designer, and the one it later recruits goes on Diplomacy or Recruitment at the plain value, so at day 1000 its facility level is
    /// still 1 or 2 (no Covenant II, no Escrow II) while the Hand's is 6. The Collective's only. DEFAULT 0.
    /// </summary>
    public int FacilityResearchValue { get; init; }
    /// <summary>
    /// Spare the designers (AI trainer "Rooster" 2026-12-10): a character with a research skill (ship, troop or facility design) of at least
    /// <see cref="ResearchMinSkill"/> in a track the side has not finished counts this many leadership points less when the Hearth's General is chosen and when fleet officers are
    /// ranked, and never waits at the rally for a fleet, so he researches instead (seed 5030: the only facility designer, leadership 96, sat as the
    /// Hearth's General, then waited at the rally, all game, while a leader of 93 stood idle). The Collective's only. 0 = off (DEFAULT).
    /// </summary>
    public int SpareDesigners { get; init; }
    /// <summary>WreckShields: Wreckers wanted aboard each armed fleet (the rule's cap is 9 special forces a fleet, FleetSpecialForcesMax).</summary>
    public int WreckShieldsForces { get; init; } = 3;
    /// <summary>WreckShields: free Wreckers walk to the rally world while fewer than this many ride fleets or stand there (0 = they board only where they stand).</summary>
    public int WreckShieldsPool { get; init; } = 6;
    /// <summary>
    /// Shields felt (Rooster 2026-11-27; with fog a fleet in orbit sees no facilities, m5-fog-and-hq §F2, so the AI shelled shields it did not
    /// know of again and again for no hits: seed 1 vs the walled Hand, 24 Neutralise shellings in 1200 days): for this many days the side reads
    /// the shields its own last shelling of a world met (BombardmentStarted S) when that is newer than its picture; an own Sabotage success
    /// there since reads as no shields until the next shelling tells. The Collective only for now (the Hand is Maverick's to measure). 0 = the
    /// picture only (DEFAULT).
    /// </summary>
    public int ShieldsFeltDays { get; init; }
    /// <summary>
    /// Fighters wait aboard (Rooster 2026-11-28; Medium mirror, seeds 1-8, 3000 days: 269 Collective squadrons based at its shipyards with no
    /// ship there were wiped out in 61 battles that cost the Hand nothing, most of the Collective's battle losses): no new fighter order while
    /// this many of the side's squadrons set down within the last 120 days wait on the ground (older strays no longer count, Ponytail #432).
    /// The Collective reads this one. 0 = no cap (DEFAULT).
    /// </summary>
    public int FighterWaitMax { get; init; }
    /// <summary>FighterWaitMax for the Hand (Maverick's to measure: the Hand builds about 32 Threshers a game by day 1000). 0 = no cap (DEFAULT).</summary>
    public int FighterWaitMaxHand { get; init; }
    /// <summary>
    /// Forget Charter's walls (as QA-5 forgets an old garrison, FogGroundForgetDays): with fog, the Collective reads a picture of the win
    /// target's facilities older than this many days as unknown, so an old look's shield generators no longer forbid the strike; an assault or
    /// shelling there tells the truth again (ShieldsFelt). 0 = keep the old look (DEFAULT).
    /// </summary>
    public int WinWallsForgetDays { get; init; }
    /// <summary>
    /// Siege Charter (adaptive commander §3 plan 15; Rooster 2026-11-28): with fog the Collective's strike picker never chose a win target whose
    /// walls it believes stand (m3-assault check 4: two shield generators forbid a landing), though SiegeShields loads the troops for a pile
    /// that beats those shields and shells them down once there. Grinder seeds 192 and 227: a Collective holding 325 and 371 worlds sat 1000
    /// days outside Charter's two shield generators (120 to 160 shields). On: a pile whose bombardment power beats the shields seen there by
    /// WinSiegeMarginPower may pick the walled win target (shelling it with Military, m3-bombardment §2 hits = max(0, P - S), shields are
    /// Military targets); and an own shelling there since the last look that met shields below what the assault gate's generators give (with
    /// no refused landing since) reads as walls down, so the pile lands. Off = walled win targets are never picked (DEFAULT).
    /// </summary>
    public bool WinSiege { get; init; }
    /// <summary>WinSiege: the bombardment power a pile must have above the shields seen at the win target to pick it (the hits that do the work; ai tuning).</summary>
    public int WinSiegeMarginPower { get; init; } = 40;
    /// <summary>
    /// Guarded origin (QA-136, Rooster 2026-11-28): no mission team of the side sets out to another system from a world where it sees enemy
    /// fleets in orbit and owns no completed Lien-150, since the orbit leaving check puts every member through those ships (m5-missions
    /// §Guards, orbit check: members on the planet count when the mission travels); and its free leaders standing there walk to the nearest
    /// held world with no enemy fleet seen. QA seed 8383 (Hard mirror, MedA, New battle): Hand Tranches over Natalis foiled every departure and
    /// 15 Collective characters were captured in the duels, days 556 to 782. The Collective only for now. Off = missions leave from anywhere
    /// (DEFAULT).
    /// </summary>
    public bool GuardedOriginWait { get; init; }
    /// <summary>
    /// Mission risk (Rooster 2026-11-28; with GuardedOriginWait the leaders no longer caught leaving died at defended targets instead, and with #443
    /// the Hand's guards see teams coming and its Abduction teams wait for them): the planner takes this percent of the chance the leader is lost on
    /// the job (LeaderRisk: foiled and caught in the escape duel, or seen coming by the guards) off the job's chance before the odds floor and the
    /// score. Only what the side can reckon: the defenders and regiments it sees. The Collective only. 0 = no cost (DEFAULT).
    /// </summary>
    public int MissionRiskPercent { get; init; }
    /// <summary>MissionRiskPercent: the percent of the leaders seen coming by the target's guards that the planner counts as lost (ai tuning).</summary>
    public int MissionSeenLossPercent { get; init; } = 50;

    /// <summary>
    /// CampaignSkipWon (Rooster 2026-11-30, plan-sense review of a Hard game): a new front never goes to a sector the side already holds
    /// <see cref="CampaignHoldPercent"/> of (the review would end it the next day). Without it, from about day 1300 of seed 7 two slots picked
    /// and dropped two such sectors every day for 50 days, so the fronts a player could read flickered and no front went where worlds were
    /// still to take. Off = such sectors may be picked (DEFAULT).
    /// </summary>
    public bool CampaignSkipWon { get; init; }

    /// <summary>
    /// SiegeMusterPercent (Rooster 2026-11-30, needs <see cref="WinSiege"/>): with the win target walled as seen, once the side's armed fleets
    /// it can call (not due for repair; idle on a held world other than the home guard's, or flying to the rally) together shell this percent of
    /// what the siege needs (the shields seen there plus <see cref="WinSiegeMarginPower"/>), its piles too weak to
    /// siege alone gather at the rally (the shipyard nearest the enemy's capital) and wait there as one pile until it can; then it picks the
    /// walled win target (m3-bombardment §2 hits = max(0, P - S), so only a combined pile breaks the walls). Hard mirror games left open at
    /// day 2000: the Collective's fleets out-shelled Charter's 160-200 shields together from about day 1250, but the best one system held
    /// 8-60. 0 = no muster (DEFAULT).
    /// </summary>
    public int SiegeMusterPercent { get; init; }
    /// <summary>
    /// SiegeMusterFinishing (Dev lead 2026-12-28): the muster only while the side is far ahead (<see cref="FinishWhenAheadRatio"/>: five times the
    /// systems it knows the enemy to hold), to end a game that is won. MedE seed 5, Medium mirror: at day 2800 the Hand held Charter alone and had
    /// no ship left, the Collective 480 systems and 149 ships; at day 3000 its ships flew in 71 fleets, the biggest of ten, and Charter had never changed hands. A pile that can
    /// relieve the Hearth goes there first. Off = whenever the muster's gate opens (DEFAULT, and Hard).
    /// </summary>
    public bool SiegeMusterFinishing { get; init; }

    /// <summary>
    /// SiegeMusterCycleDays / SiegeMusterMaxDays (Ponytail and Dev lead on #473): a stateless bound on the muster. It holds piles only for
    /// SiegeMusterMaxDays of every SiegeMusterCycleDays, from a per-game offset; the rest of each cycle the piles act as without it (relief, targets, task forces), so a
    /// pile never waits at the rally for good while the Hand's walls grow as fast as the Collective's fleets. Nothing new in the save.
    /// CycleDays 0 = no bound (DEFAULT).
    /// </summary>
    public int SiegeMusterCycleDays { get; init; }
    /// <summary>SiegeMusterCycleDays: the days of each cycle the muster may hold piles (ai tuning); held below CycleDays. The cycle starts at a
    /// per-game offset drawn from the game plan (AiMemory.Plan), so the release window falls on other days in every game.</summary>
    public int SiegeMusterMaxDays { get; init; }

    /// <summary>
    /// SiegeMusterCountAll (Rooster 2026-12-01): the muster's gate counts every armed fleet fit to fight (hull at RepairBelowPercent or more)
    /// except the home guard, wherever it stands or flies, not only the fleets idle on held worlds or flying to the rally. In 8 MedE Hard games
    /// left open at day 2000 with 70%+ of the worlds and Charter walled (160 shields, need 201), the Collective's whole navy shelled 186-315 but
    /// the callable part averaged 14-32: every fleet that came home was sent out again at once, so the gate never opened and no pile gathered.
    /// The release window (SiegeMusterCycleDays) still frees the piles. A fleet at an enemy or neutral world counts too (the whole fit navy); one
    /// flying to the guard world does not (it joins the home guard there). Off = callable fleets only (DEFAULT).
    /// </summary>
    public bool SiegeMusterCountAll { get; init; }

    /// <summary>
    /// SiegeMusterStrike (Rooster 2026-12-01, rooster-log.md): with the muster on, a pile that shells its whole need and carries the regiments
    /// Charter wants (WinTroopsWanted) goes to Charter, from any held world (not only the rally), outside MaxOffensives (only Easy sets one). In 94 of 144 muster spells that ended in a release (MedE Hard, seeds 1-96) a pile at
    /// the rally had reached the need; on seed 12 day 1455 Charter scored 24181 and a world next to it 23069, so the tie-break among targets
    /// within 5% sent the pile there. Before the pile is ready the target choice is unchanged, so it still varies per game.
    /// Off = the pile picks its target like any other (DEFAULT).
    /// </summary>
    public bool SiegeMusterStrike { get; init; }

    /// <summary>
    /// RefusedWallsFloor (Rooster 2026-12-01, rooster-log.md): when a landing was refused for the shields since the last look (WallsRefused) and
    /// the picture shows no shields or fewer (the look forgotten after WinWallsForgetDays, or older than the generators), the shields seen are at
    /// least two of the weakest shield generator class, the fewest that forbid a landing (m3-assault check 4). Without it the siege muster's
    /// need fell to WinSiegeMarginPower + 1 (41) and piles far too weak went to shell 160 shields. An own shelling since (ShieldsFelt) still
    /// overrides. Off = a refusal forbids the landing but adds no shields (DEFAULT).
    /// </summary>
    public bool RefusedWallsFloor { get; init; }

    /// <summary>
    /// SiegeStrikeFirst (Rooster 2026-12-01, rooster-log.md): a pile ready for Charter (SiegeMusterStrike) strikes before relieving a threatened
    /// world, unless that world is the Hearth's. On MedE Hard seeds 1-96, of the days a pile at the rally was ready, 96 sent it to Charter and
    /// 92 sent it elsewhere, mostly to relieve a world. Off = relief first (DEFAULT).
    /// </summary>
    public bool SiegeStrikeFirst { get; init; }

    /// <summary>
    /// HearthRefugeStronger (Rooster 2026-12-01, rooster-log.md): the Hearth takes a refuge (QA-54: risk at HqMoveRisk and no world safe
    /// enough) only when its own world is short (HearthShortHere) or the refuge stands on more regiments than its own world. Against Maverick's
    /// evolved Hand e0042 (MedE, seeds 1301-1396) 121 of 272 ordered moves were refuges, on 0 or 1 regiment, most from worlds of 8 to 15
    /// regiments after a Hand agent was seen; 6 of the 8 Hearths lost fell on such a refuge. Off = any refuge (DEFAULT).
    /// </summary>
    public bool HearthRefugeStronger { get; init; }

    /// <summary>
    /// HearthGuardInTransit (Rooster 2026-12-01): while the Hearth is on its way (m5-fog-and-hq §F6), its destination is the Collective's
    /// critical world (CriticalSystem): its CriticalGarrison regiments stay and are built toward, a relief call for it ranks as the Hearth's
    /// (SiegeStrikeFirst, PickRelief), the home guard goes there. Off = no critical world while it travels (DEFAULT).
    /// </summary>
    public bool HearthGuardInTransit { get; init; }

    /// <summary>
    /// HearthBesiegedLeaves (Rooster 2026-12-02, rooster-log.md): with enemy fleets on the Hearth's world weighing HearthBesiegedPinPercent or more
    /// of what pins it (m5-fog-and-hq §F6 departure refusal, 100 - 5 x ships - 2 x fighters &lt; 31: 14 ships pin it, so 50% is 7 ships) the
    /// Hearth leaves without waiting out HqMoveCooldownDays (MoveHq): one more day there may bring the pin. A lighter visit does not skip the
    /// cooldown, so a lone warship cannot make the Hearth flee again and again, each arrival costing its sector 10 support (Ponytail #490). It
    /// does not override HearthRefugeStronger: that override saved more Hearths (Hard mirror seeds 1-288, 30 lost -> 21) but cost 14 Collective
    /// wins (112 -> 98), the Hearth landing on bare refuges. Off = as before (DEFAULT).
    /// </summary>
    public bool HearthBesiegedLeaves { get; init; }
    /// <summary>HearthBesiegedLeaves: the share of the §F6 pin, in percent, that enemy ships seen on the Hearth's world must weigh before it skips the move cooldown (Rooster 2026-12-02, DEFAULT 50: 7 ships).</summary>
    public int HearthBesiegedPinPercent { get; init; } = 50;

    /// <summary>
    /// OpeningFrontChoices (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md): the game's opening fronts (the first
    /// CampaignsAtOnce) draw their sector from this many of the best-scoring sectors in reach instead of CampaignChoices, so the first blow is
    /// not foretold by the map (Paul 2026-11-19: not predictable). The audit found the MedE first front in one of three sectors in 109 of 128
    /// games (Excubia 42, Charter 34, Castra 33). 0 = CampaignChoices, as before (DEFAULT).
    /// </summary>
    public int OpeningFrontChoices { get; init; }

    /// <summary>
    /// OpeningFrontDelayDays (Rooster 2026-12-02, Dev lead's idea): the first front opens only on this day, after the Collective's first scouts
    /// and spies have widened its picture of the Hand (m5-fog-and-hq), so OpeningFrontChoices can draw from more sectors than the 5 seen at the
    /// start. 0 = from day one, as before (DEFAULT). With no front, Charter's WinTargetValue could draw a strong pile early (Ponytail #492):
    /// counted before day 60 on Hard, 1365-1492, Collective fleets arriving at Charter: MedE 1 with the 60-day wait vs 3 without, MedA 0 vs 3,
    /// landings 0 vs 1 (MedA) - the wait draws fewer, not more.
    /// </summary>
    public int OpeningFrontDelayDays { get; init; }

    /// <summary>
    /// CampaignIdleDays (Rooster 2026-12-02, ai-notes/2026-12-02-collective-plan-audit.md, empty fronts): a front ends when the side has not
    /// shelled, raided, landed on, sabotaged or incited any world of its sector for this many days (from its start or its last such act), and the
    /// next front is picked. The audit found 132 of 2151 MedE fronts ran their whole CampaignMaxDays with nothing done in their sector, 70 of
    /// them a game's first or second front after #492. 0 = off, a front runs to CampaignMaxDays (DEFAULT).
    /// </summary>
    public int CampaignIdleDays { get; init; }

    /// <summary>
    /// Area fronts (Rooster 2026-12-04; Paul 2026-12-04, influence zones replace sectors, answer 8B: a sector's walk becomes the area within 60 map
    /// units): with InfluenceZones on, a front is the area within this many map units of its anchor world (SimpleAiZoneFronts.cs), and the game
    /// plan's likings use a hidden grid of this side. Read only with the switch on; 0 = sector fronts even then (kept to measure).
    /// DEFAULT 60 (the rules' area).
    /// </summary>
    public int FrontAreaRadius { get; init; } = 60;

    /// <summary>
    /// FerryShips (Rooster 2026-12-18, #636; rule: m6-supply-network §N-6, "AI transport work: AI trainers"): with the supply network on, regiments
    /// reach alone only the worlds the network joins to a training yard. The Collective keeps up to this many lone troop ships (Transport) as
    /// ferries: regiments for the worlds no yard reaches (their garrison, and the rally's invasion regiments) train at the nearest yard, a ferry
    /// loads them there and lands them on the world (SimpleAiFerry.cs). A missing ferry is ordered like any troop ship. Collective only, never
    /// the advisor. 0 = off: those worlds get no new regiments (DEFAULT).
    /// </summary>
    public int FerryShips { get; init; }

    /// <summary>
    /// CutOffTrainingYards (Rooster 2026-12-18, #636; rule: m6-supply-network §N-6): with the supply network on, the side's critical world (the
    /// Collective's Hearth, the Hand's capital) that no training yard reaches through the network, while its garrison is short, gets up to this
    /// many training facilities of its own, so its garrison trains on the spot instead of never arriving. Seen on MedA without influence zones (SimpleAiOpponentTests, seeds
    /// 1-8): the Hearth sat ten lanes inside Hand space, its garrison orders could not reach it, lone ferries died on the way, and the Hand took
    /// it with one regiment on day 208 in 7 of 8 games. One facility trained too slowly (the Hearth fell by day 232-283 to shelling and 4
    /// regiments); two held 4 of 8 games to day 700. Read for both sides, but never for a fogged Collective: its Hearth is safe by hiding, and yards
    /// on its world showed the Hand where it was (Hard MedE mirror 5001-5128: Hearths lost 58 -> 67). Every shipped level plays fogged, so
    /// there the rule is Hand-only, at Charter; the Collective half runs only in fog-off games (tests). 0 = off. DEFAULT 2: the network is on by
    /// default and the AI must cope.
    /// </summary>
    public int CutOffTrainingYards { get; init; } = 2;

    /// <summary>
    /// FastPaceRaidValuePerFacility (Rooster 2026-12-20, #657; rule: m2-construction §Faster economy buildings): while mines, refineries and
    /// construction yards build at the fast pace (FastEconomyBuildings on), a raid's worth per facility seen, in place of RaidValuePerFacility.
    /// A shelled mine or refinery then comes back in half the time, so a pile sent to raid buys less than a world taken, which stays taken; a
    /// low value keeps the raids for worlds worth them and sends the rest of the piles to conquer. Medium mirror, MedE 5001-5128, day 3000
    /// (raids = civilian shellings per year after day 1000; Hand / Collective / open; Hearths lost): 40 (the Classic-pace value) 14.3,
    /// 7 / 49 / 72, 24; 20 14.2, 4 / 50 / 74, 17; 10 13.9, 4 / 64 / 60, 21; 5 12.0, 4 / 67 / 57, 23; 0 4.7, 1 / 60 / 67, 20 (0 all but ends
    /// the guerrilla's raids: Ponytail on #657). Unwalled-Hand floor (Medium vs Medium, Hand FortifyWorlds 0, MedE 1-24): 40 6 wins, 20 and 10
    /// 10, 5 13, 0 16 (bar 12); Medium mirror 1-8: 40 1, 10 5, 5 5 (Hand 0), 0 3 (Hand 1). At the Classic pace 0 was no gain (12 wins vs 15),
    /// so only the fast pace reads it. Hard keeps 40 (AiLevels.HardFastPaceRaidValue: there 0 cost Hearths). A pile at a world it cannot take
    /// still raids there (RaidTarget; leaving instead was worse: unwalled 12 of 24). DEFAULT 5.
    /// </summary>
    public int FastPaceRaidValuePerFacility { get; init; } = 5;
}
