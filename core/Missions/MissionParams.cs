using Praedra.Core.Characters;

namespace Praedra.Core.Missions;

/// <summary>How a *MSTB (and the decoy) table is read between rows. rule: m5-missions §Mission tables (MstbLookup).</summary>
public enum MstbLookupMode
{
    /// <summary>DEFAULT, the classic: the last row whose threshold is at or below x, for every table (Traced B2a: 0x55bed0 -> 0x58b7e0 -> 0x595090).</summary>
    Step,
    /// <summary>Piecewise linear between rows, truncating toward zero (wording unverified vs Classic).</summary>
    Linear,
}

/// <summary>Below the first row of a table. FirstRowValue (DEFAULT) is the original (Traced B2a: 0x595090; 0x53e340 always finds a row). rule: m5-missions §Mission tables (MstbBelowFirstRow).</summary>
public enum MstbBelowFirstRow { FirstRowValue, Zero, Always }

/// <summary>How the members' rolls combine. rule: m5-missions §2 step 3 (SuccessRule).</summary>
public enum SuccessRule
{
    /// <summary>DEFAULT: success if any member succeeded; the effect is applied once.</summary>
    AnyMember,
    /// <summary>The effect is applied once per successful member.</summary>
    EachMember,
}

/// <summary>The Incite input. rule: m5-missions §Mission records (Incite), Contradictions 1.</summary>
public enum InciteInputMode
{
    /// <summary>DEFAULT: leadership - controller support.</summary>
    LeadershipMinusControllerSupport,
    /// <summary>missions/01 as written: (leadership - support) - rival support = leadership - 100.</summary>
    Documented,
}

/// <summary>When the Incite support effect lands. rule: m5-missions §6 (Incite Uprising).</summary>
public enum InciteSupportTiming
{
    /// <summary>DEFAULT: at the end of each successful iteration.</summary>
    PerIteration,
    /// <summary>In slot 6.3, once for every incident of a system with a working Incite mission, instead of at iteration end.</summary>
    PerIncident,
}

/// <summary>The skill fed to SBTGMSTB. rule: m5-missions §Mission records (Sabotage), Missing 11.</summary>
public enum SabotageSkill { Average, Combat }

/// <summary>
/// Which facility a Sabotage destroys. rule: m5-missions §6 (Sabotage). DefencesFirst (Paul 2026-11-26: "Target defense infrastructures first
/// (cannons and shields), then yards and mines equally"): the pick is among the system's completed defences and shields when it has any, else
/// among all its completed facilities, with the same single draw as RandomFacility (the Classic pick).
/// </summary>
public enum SabotageTargetMode { RandomFacility, Chosen, DefencesFirst }

/// <summary>Where Talent sensers of a mission check stand. rule: m5-missions §3 Talent sensing (B2b §2 "Where"; the scopes per kind and phase: B2d §3).</summary>
public enum TalentSenseScope
{
    /// <summary>
    /// DEFAULT: the check's own scopes (B2b §2 "Where" read with B2d §3): characters on the planet when the check guards the planet, aboard fleets at
    /// the place when it guards the orbit.
    /// </summary>
    CheckScope,
    /// <summary>Every qualified character at the place of the check, on the planet or aboard any fleet there (B2b's interim DEFAULT).</summary>
    Both,
    /// <summary>Only characters on the planet (riding no fleet).</summary>
    Planet,
    /// <summary>Only characters aboard fleets at the system.</summary>
    Fleets,
}

/// <summary>Which mission kinds run the betrayal check (Classic's test, mission vtable +0x1c8, was not read). rule: m5-missions §3 Betrayal.</summary>
public enum BetrayalKinds
{
    /// <summary>DEFAULT: the kinds with Foilable = true.</summary>
    Foilable,
    /// <summary>Every kind that iterates.</summary>
    All,
}

/// <summary>
/// A key character (one in the key-target file) who loses the escape duel. rule: m5-missions §4, §6a (KeyDuelCapture, 2026-10-18; Paul's caps
/// apply to duel captures).
/// </summary>
public enum KeyDuelCapture
{
    /// <summary>
    /// DEFAULT, Paul's rule (Decided 2026-10-16 "Close it"; Classic rules never override a decided feature, 2026-10-18): the loser's Hurt roll as
    /// usual, then, if he is alive and the capture would happen, one extra roll <c>rand(0..99) &lt; cap_percent</c> (his cap in the key-target
    /// file): captured if it passes, else not captured (he keeps the duel's Hurt and leaves the group as a loser who is not captured does).
    /// </summary>
    Capped,
    /// <summary>The Classic duel (Traced B2d §5, B2e §2): a loser who survives his Hurt roll is captured outright.</summary>
    Classic,
}

/// <summary>
/// The guards of the job check of a key-target mission (Assassination or Abduction of a character in the key-target file, KeyTargetRules on).
/// rule: m5-missions §3, §6a (Key-target protections, 2026-10-18).
/// </summary>
public enum KeyTargetGuards
{
    /// <summary>
    /// DEFAULT, the guard set Paul's key-target decision (2026-10-16) was weighed against: the B2d guards of the job check, plus every completed
    /// capital ship of a fleet at the target, fighter squadron (aboard those ships, in a fleet there, or based there) and regiment (landed, or
    /// aboard with CountAboardUnits) not of the mission's side, by object id (the walk before B2d, PR #61).
    /// </summary>
    Full,
    /// <summary>The B2d guards only (Traced B2d §3), as for every other mission.</summary>
    Classic,
}

/// <summary>
/// Every switch and number of m5-missions §Defaults for undecided items, with the sheet's DEFAULT. Settings, not saved (pass them again on load
/// through <see cref="Setup.GameSettings.Missions"/>). A switch whose other value has no rule in the sheet ("no rule exists") is refused at attach
/// with <see cref="RuleMissingException"/>. rule: m5-missions §Defaults for undecided items; CLAUDE.md hard rule 7.
/// </summary>
public sealed record MissionParams
{
    public MstbLookupMode MstbLookup { get; init; } = MstbLookupMode.Step;
    public MstbBelowFirstRow MstbBelowFirstRow { get; init; } = MstbBelowFirstRow.FirstRowValue;
    public SuccessRule SuccessRule { get; init; } = SuccessRule.AnyMember;
    /// <summary>
    /// The mission check runs at all four points (leaving: planet then orbit; arriving: orbit; each job: next to the target). DEFAULT true (Traced
    /// B2d §1, §2). False: only the job check, for comparison runs. rule: m5-missions §1.
    /// </summary>
    public bool MissionGuardChecks { get; init; } = true;
    /// <summary>
    /// The guard lists carry no side filter, so own units in scope guard too (Traced B2d §3 at code level, not seen in play). DEFAULT true; false = enemy
    /// units only. rule: m5-missions §3 Guards.
    /// </summary>
    public bool GuardsAnySide { get; init; } = true;
    /// <summary>Only special forces may be decoys. DEFAULT true (Traced for the AI path only).</summary>
    public bool DecoysFromSpecialForcesOnly { get; init; } = true;
    /// <summary>Team size cap, 0 = none. DEFAULT 0 (Missing).</summary>
    public int MaxTeamMembers { get; init; }
    /// <summary>Decoy cap, 0 = none. DEFAULT 0 (Missing; the original probably caps at (field + 2) / 2, field not identified).</summary>
    public int MaxDecoys { get; init; }
    /// <summary>Regiments aboard guarding ships are guards (Traced B2d §3: flag +0x2c of the orbit scope). DEFAULT true; false = ships only.</summary>
    public bool CountAboardUnits { get; init; } = true;
    /// <summary>
    /// Special forces ride fleets and work from orbit (Paul 2026-11-27: "carry special forces in a fleet to ensure low cost/risk espionage missions
    /// from orbit"). DEFAULT true; false = Classic: special forces never board (m3-troops-and-special-forces). rule: m5-missions §Spying from orbit.
    /// </summary>
    public bool OrbitMissions { get; init; } = true;
    /// <summary>Most special forces aboard one fleet, in its leader section, not in troop slots. Paul 2026-11-27 ("9 max per fleet"). rule: m5-missions §Spying from orbit 1.</summary>
    public int FleetSpecialForcesMax { get; init; } = 9;
    /// <summary>
    /// A team launched from a fleet and working over that fleet's own system: each guard's detection chance times this percent (rounded down).
    /// Paul 2026-11-27, decision card "Half chance": 50. rule: m5-missions §Spying from orbit 3.
    /// </summary>
    public int OrbitSpotPercent { get; init; } = 50;
    /// <summary>
    /// Most days a team launched from a fleet waits for that fleet to stop before it gives up on it and goes home (or to the nearest held system).
    /// DEFAULT 30 (Dev lead 2026-11-27, Ponytail on #412). rule: m5-missions §Spying from orbit 5.
    /// </summary>
    public int OrbitWaitDays { get; init; } = 30;
    /// <summary>Diplomacy needs the uprising flag off. DEFAULT true ("calm" is Missing).</summary>
    public bool DiplomacyNeedsCalm { get; init; } = true;
    /// <summary>
    /// A Diplomacy (the Hand's Outreach) team stops once its side holds the target and has full support there (SupportMax): the mission ends
    /// Succeeded and the team stays at the target, free, instead of going home. New, Decided (Paul 2026-12-19, bug report: "The mission must end
    /// and the leader is stationed at the newly fully suportive system"). Off = Classic (the mission repeats). DEFAULT on; saves from before the
    /// rule load on, as it is a fix. rule: m5-missions §6 Diplomacy (full support).
    /// </summary>
    public bool DiplomacyEndsAtFullSupport { get; init; } = true;
    /// <summary>
    /// A recalled working team stays at its target when its side holds the target with support strictly above this (0..SupportMax); otherwise it
    /// goes home. Decided (Paul 2026-12-19: "Stays at the conquered system if support >60%, otherwise go back to the previous station").
    /// rule: m5-missions §Orders (RecallMission).
    /// </summary>
    public int RecallStaySupport { get; init; } = 60;
    /// <summary>The target-system term of the Recruitment success input, not read yet. rule: m5-missions §Defaults (RecruitSystemTerm), Missing rules 10.</summary>
    public const int RecruitSystemTermDefault = 0;
    /// <summary>Subtracted from leadership in the Recruitment input. DEFAULT <see cref="RecruitSystemTermDefault"/> (Missing).</summary>
    public int RecruitSystemTerm { get; init; } = RecruitSystemTermDefault;
    public InciteInputMode InciteInputMode { get; init; } = InciteInputMode.LeadershipMinusControllerSupport;
    public InciteSupportTiming InciteSupportTiming { get; init; } = InciteSupportTiming.PerIteration;
    /// <summary>A Subdue success clears the uprising flag at once. DEFAULT false.</summary>
    public bool SubdueEndsUprising { get; init; }
    public SabotageSkill SabotageSkill { get; init; } = SabotageSkill.Average;
    /// <summary>DEFAULT DefencesFirst (Paul 2026-11-26; our rule stays default, the Classic random pick is RandomFacility).</summary>
    public SabotageTargetMode SabotageTargetMode { get; init; } = SabotageTargetMode.DefencesFirst;
    /// <summary>Call the character sheet's OnTeamExposed for a failed team (a foiled team duels instead, B2d §6). DEFAULT true (a no-op until that sheet defines a rule).</summary>
    public bool ExposureHooks { get; init; } = true;

    /// <summary>
    /// Where a team sent after an enemy leader flies (Abduction, Assassination). On: an order that names a system with the leader goes to that
    /// system (where the side last saw the leader), and the order checks only what the side knows; if the leader is not there on landing the
    /// mission ends TargetInvalid. Off, or an order without a system: the team flies to the leader's position at order time.
    /// DEFAULT on (Decided Paul 2026-11-28, "Where seen"). rule: m5-missions §Targets (Where a leader target is sought).
    /// </summary>
    public bool CharacterTargetWhereSeen { get; init; } = true;
    /// <summary>
    /// Lying in wait: a team that lands where its side's spies saw the target leader heading (an inbound sighting, m5-fog-and-hq §N6d) before he
    /// arrives waits for him when his reach day is at most this many days after the landing; the first timer then counts from the reach day.
    /// 0 = off. DEFAULT 90 (Decided Paul 2026-12-04: "90"; was 30, Lead 2026-11-28). rule: m5-missions §Targets (Lying in wait).
    /// </summary>
    public int AmbushWaitMaxDays { get; init; } = 90;

    /// <summary>
    /// One uprising mission per side: the Hand's "Awareness campaign", the Collective's "Word of mouth". Ordered at a world the other side holds it
    /// is Incite Uprising; at the side's own world in revolt it is Subdue Uprising; nowhere else (the two kinds' own target rules). Both kinds and
    /// all their rules stay; the switch merges what the player sees and orders. Off: the two missions as before. DEFAULT on (Decided Paul
    /// 2026-12-04: "For the Hand, this is the same mission: Propaganda campaign. it works both ways."; "the collective should only have one also"; the Hand's
    /// name then Awareness campaign, Paul's pick on the Lore Master's card).
    /// rule: m5-missions §Merged uprising mission.
    /// </summary>
    public bool MergedUprisingMission { get; init; } = true;

    /// <summary>Key targets of Assassination (the exposure gate, one capped roll, kidnap or kill). DEFAULT true (Decided Paul 2026-10-16). rule: m5-missions §6a.</summary>
    public bool KeyTargetRules { get; init; } = true;
    /// <summary>A key-target team qualifies for kill or kidnap if one character has at least this combat. Proposal, m5-missions §6a, missions/09 §4.</summary>
    public int KeyTeamMinCombat { get; init; } = 60;
    /// <summary>... and at least this espionage (the same character). Proposal, m5-missions §6a, missions/09 §4.</summary>
    public int KeyTeamMinEspionage { get; init; } = 60;
    /// <summary>Percent of successful qualified attempts that kidnap instead of kill. Decided Paul 2026-10-16 ("very very low"), value 3 Proposal; m5-missions §6a.</summary>
    public int KeyKidnapPercent { get; init; } = 3;
    /// <summary>
    /// A key character who loses the escape duel (guard or Talent encounter). DEFAULT <see cref="Missions.KeyDuelCapture.Capped"/>; applies only
    /// while <see cref="KeyTargetRules"/> is on. rule: m5-missions §4, §6a (KeyDuelCapture, 2026-10-18; Paul's caps apply to duel captures).
    /// </summary>
    public KeyDuelCapture KeyDuelCapture { get; init; } = KeyDuelCapture.Capped;
    /// <summary>
    /// The job check's guards of a key-target mission. DEFAULT <see cref="Missions.KeyTargetGuards.Full"/>; applies only while
    /// <see cref="KeyTargetRules"/> is on. rule: m5-missions §3, §6a (Key-target protections, 2026-10-18).
    /// </summary>
    public KeyTargetGuards KeyTargetGuards { get; init; } = KeyTargetGuards.Full;
    /// <summary>
    /// A key-target mission reads its characters' skills without Talent term (espionage <c>B</c>, combat <c>max(0, B - Injury)</c>) in the
    /// step-4 qualification and in the decoy pass and detection walk of its checks. DEFAULT true; false = the Classic effective skills (B2e §1).
    /// Applies only while <see cref="KeyTargetRules"/> is on. rule: m5-missions §3, §6a (Key-target protections, 2026-10-18).
    /// </summary>
    public bool KeyTargetBaseSkills { get; init; } = true;

    // ---- Burn the Books. rule: m5-missions §6b. Source of each: New, m5-missions §6b (Paul picked the mission 2026-11-04; numbers DEFAULT).
    /// <summary>
    /// The Collective can order Burn the Books against Charter. DEFAULT true. Off: the kind is refused UnknownKind and never offered.
    /// Source: New, m5-missions §6b (Paul picked the mission 2026-11-04; numbers DEFAULT).
    /// </summary>
    public bool BurnTheBooks { get; init; } = true;
    /// <summary>The cap of the one success roll: chance = min(SBTGMSTB(input), this). DEFAULT 1 (was 3). Source: New, m5-missions §6b (Decided by Paul 2026-11-04 20:47: "make it more like 1%").</summary>
    public int BooksCapPercent { get; init; } = 1;
    /// <summary>
    /// Burn the Books meets no guards: every check pass of the mission has an empty guard set, so no decoy pass, no detection walk and no guard duel
    /// (Talent sensing, betrayal and the Talent encounter still run). DEFAULT true. Off: the §6a Full guard set at the job check and the §3 walk.
    /// Source: New, m5-missions §6b (Decided by Paul 2026-11-04 20:47: "Skip the guards").
    /// </summary>
    public bool BooksSkipDetection { get; init; } = true;
    /// <summary>
    /// The hidden requirement: the success roll is made only when at least one non-decoy team member is a talented character (TalentHolder, any
    /// rank, aware or not); otherwise the iteration fails with no draw. No screen text reveals it. DEFAULT true. Off: the roll is always made.
    /// Source: New, m5-missions §6b (Decided by Paul 2026-11-04 20:47: "needs to be lead by someone talented").
    /// </summary>
    public bool BooksNeedsTalent { get; init; } = true;
    /// <summary>
    /// A side may have only one Burn the Books mission out at a time: a second order is refused BooksTeamOut while the first is still out.
    /// DEFAULT true. Off: no limit on concurrent teams. Source: New, m5-missions §6b (Decided by Paul 2026-11-06, card: "One team at a time").
    /// </summary>
    public bool BooksOneTeam { get; init; } = true;
    /// <summary>Taken from the input per completed Hand defence facility or shield at Charter. DEFAULT 5. Source: New, m5-missions §6b (Paul picked the mission 2026-11-04; numbers DEFAULT).</summary>
    public int BooksDefencePenalty { get; init; } = 5;
    /// <summary>Collective support added on every non-destroyed populated system by a success. DEFAULT 5 (Paul kept +5 on 2026-11-06 after the +10 study). Source: New, m5-missions §6b (Paul picked the mission 2026-11-04; numbers DEFAULT).</summary>
    public int BooksSupportSwing { get; init; } = 5;

    // ---- Talent sensing and betrayal (B2b). rule: m5-missions §3 Talent sensing, Betrayal.
    /// <summary>Enemy talented characters at the target can sense the group (0x589e40). DEFAULT true (Traced B2b).</summary>
    public bool TalentSensing { get; init; } = true;
    /// <summary>Every member may betray on each check (0x589f10; Traced B2b, Classic = true). DEFAULT false: Paul 2026-12-03 "Let's remove the loyalty
    /// from the game for now. Put the entire feature aside" (with Classic's loyalty drain, traitors caused about 90% of the Hand's foiled missions).</summary>
    public bool Betrayal { get; init; }
    /// <summary>
    /// The most a mission can be betrayed in one check, in percent: when the members' chances (100 - loyalty) add up to more than this, each
    /// is scaled to chance x this / that sum (rounded down), so a whole team never passes this. The draws are made as before.
    /// New, Decided (Paul 2026-11-25, pick 3A after the espionage stats: a losing side's own spies betrayed up to 6 missions in 10). DEFAULT 25;
    /// 0 = no cap (Classic). rule: m5-missions §3 Betrayal (BetrayalCapPercent).
    /// </summary>
    public int BetrayalCapPercent { get; init; } = 25;
    /// <summary>DEFAULT CheckScope (the planet and fleet scopes of 0x589a40, B2d §3).</summary>
    public TalentSenseScope TalentSenseScope { get; init; } = TalentSenseScope.CheckScope;
    /// <summary>DEFAULT Foilable.</summary>
    public BetrayalKinds BetrayalKinds { get; init; } = BetrayalKinds.Foilable;
    /// <summary>Lowest Talent of a group member who can be sensed. GNPRTB 3585 = 1 (Traced B2b, 0x5888a0).</summary>
    public int SensedMinTalent { get; init; } = 1;
    /// <summary>Lowest Talent of a senser. GNPRTB 3586 = 60 (Traced B2b, 0x588840).</summary>
    public int SenserMinTalent { get; init; } = 60;
    /// <summary>Sensing chance constant: p = Talent(member) + Talent(senser) + this. GNPRTB 3587 = -100 (Traced B2b, 0x55e4d0).</summary>
    public int SenseConstant { get; init; } = -100;
    /// <summary>Nobody, taken first among sensers and among group talented characters (key 0x32000242: record 0x242 = 578). Traced B2b, 0x58a9e0.</summary>
    public int SenseFirstCharacter { get; init; } = 578;
    /// <summary>Cassia Ravilla, taken second (key 0x35000281: record 0x281 = 641). Traced B2b, 0x58ac50.</summary>
    public int SenseSecondCharacter { get; init; } = 641;

    // ---- switches whose other value has no rule (refused)
    /// <summary>DEFAULT true; false has no rule (refused).</summary>
    public bool MissionsIgnoreForcedStop { get; init; } = true;
    /// <summary>DEFAULT false; true has no rule (refused).</summary>
    public bool UprisingFailsMissions { get; init; }
    /// <summary>DEFAULT false; true has no rule (refused).</summary>
    public bool InformantIncident { get; init; }
    /// <summary>DEFAULT false; true has no rule (refused).</summary>
    public bool StoryMissions { get; init; }
    /// <summary>DEFAULT false; the New (later) missions are proposals only (refused).</summary>
    public bool NewMissions { get; init; }

    /// <summary>Throw <see cref="RuleMissingException"/> for every value the sheet has no rule for. rule: §Defaults ("no rule exists").</summary>
    public void Validate()
    {
        const string sheet = "m5-missions";
        if (!MissionsIgnoreForcedStop) throw new RuleMissingException("MissionsIgnoreForcedStop=false", sheet);
        if (UprisingFailsMissions) throw new RuleMissingException("UprisingFailsMissions", sheet);
        if (InformantIncident) throw new RuleMissingException("InformantIncident", sheet);
        if (StoryMissions) throw new RuleMissingException("StoryMissions", sheet);
        if (NewMissions) throw new RuleMissingException("NewMissions", sheet);
        if (MaxTeamMembers < 0 || MaxDecoys < 0) throw new ArgumentException("MaxTeamMembers and MaxDecoys must be 0 (no cap) or more.");
        if (FleetSpecialForcesMax < 0 || OrbitSpotPercent is < 0 or > 100) throw new ArgumentException("FleetSpecialForcesMax must be 0 or more, OrbitSpotPercent 0 to 100.");
    }
}
