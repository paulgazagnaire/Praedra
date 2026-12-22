using Praedra.Core.Clock;

namespace Praedra.Core.Missions;

// ---- orders. rule: m5-missions §Orders (all step 1, in order sequence; a rejection changes nothing; the same entry point for player and AI).
// Id lists are plain lists so a queued order saves and loads.

/// <summary>
/// Start a mission: the team (characters by record id, special forces by object id), the decoys, and the target (a system, or a character for
/// Rescue, Abduction and Assassination; a facility id only with SabotageTargetMode Chosen). rule: m5-missions §Orders (StartMission).
/// </summary>
public sealed record StartMissionOrder(long Sequence, Side Side, MissionKind Kind, List<int> Characters, List<int> SpecialForces,
    List<int> Decoys, string? TargetSystem, int? TargetCharacter = null, int? Facility = null, List<int>? DecoyCharacters = null) : Order(Sequence, Side);

/// <summary>Move a group of characters and special forces like a mission group (record 0x01): no table, no detection. rule: m5-missions §Orders (MoveGroup).</summary>
public sealed record MoveGroupOrder(long Sequence, Side Side, List<int> Characters, List<int> SpecialForces, string Destination) : Order(Sequence, Side);

/// <summary>
/// Put special forces standing on the fleet's system aboard it (its lowest-id ship; leader section, not troop slots), all or nothing, at most
/// FleetSpecialForcesMax aboard. rule: m5-missions §Spying from orbit 1 (Paul 2026-11-27).
/// </summary>
public sealed record LoadSpecialForcesOrder(long Sequence, Side Side, int Fleet, List<int> SpecialForces) : Order(Sequence, Side);

/// <summary>Special forces aboard the fleet stand on the system it is at, held or not (as leaders, QA-120). rule: m5-missions §Spying from orbit 1.</summary>
public sealed record UnloadSpecialForcesOrder(long Sequence, Side Side, int Fleet, List<int> SpecialForces) : Order(Sequence, Side);

/// <summary>Cancel a working mission: the iteration is dropped and the team returns. rule: m5-missions §Orders (CancelMission).</summary>
public sealed record CancelMissionOrder(long Sequence, Side Side, int Mission) : Order(Sequence, Side);

/// <summary>
/// Recall a mission at any time before its team is on the way home: gains so far are kept, nothing is refunded. Not yet left: free at home at
/// once; flying out: turns back; working: one last guard check, then it stays at the target if its side holds it with support above
/// RecallStaySupport, else it goes home. Decided (Paul 2026-12-19). rule: m5-missions §Orders (RecallMission).
/// </summary>
public sealed record RecallMissionOrder(long Sequence, Side Side, int Mission) : Order(Sequence, Side);

/// <summary>The rejection reasons of the mission orders (the sheet's names; RuleMissing marks a mission the rule book cannot run yet). rule: m5-missions §Orders.</summary>
public static class MissionReject
{
    public const string UnknownKind = "UnknownKind", HiddenKind = "HiddenKind", WrongSide = "WrongSide", UnknownMember = "UnknownMember",
        DuplicateMember = "DuplicateMember", NoTeam = "NoTeam", NotFree = "NotFree", NotTogether = "NotTogether", NotAbleToDo = "NotAbleToDo",
        NotEligibleSpecialForce = "NotEligibleSpecialForce", BadDecoy = "BadDecoy", TooManyMembers = "TooManyMembers", BadTarget = "BadTarget",
        NoHarvester = "NoHarvester", TargetProtected = "TargetProtected", UnknownMission = "UnknownMission", RuleMissing = "RuleMissing",
        BooksGone = "BooksGone", // rule: m5-missions §6b (Target: the books not yet burned)
        BooksTeamOut = "BooksTeamOut", // rule: m5-missions §6b (Target: one team at a time, BooksOneTeam)
        NoTrainer = "NoTrainer", NoStudent = "NoStudent", // rule: m5-characters-and-talent §Talent (Train Talent: the team, Paul 2026-11-25)
        OrbitOff = "OrbitOff", // rule: m5-missions §Spying from orbit (switch OrbitMissions off: special forces never board)
        AlreadyReturning = "AlreadyReturning"; // rule: m5-missions §Orders (RecallMission: the team is already on its way home)
}

/// <summary>Why the character sheet's exposure hook is called. rule: m5-missions §4.</summary>
public enum ExposureCause { Foiled, Failed }

// ---- events. rule: m5-missions §1 to §6 (MissionLanded, MissionFoiled, MissionFailed, MissionIterationDone, MissionEnded, MissionReturned,
// SystemRevealed, SabotageNoTarget, AssassinationNoHarm). Audience (m5-fog-and-hq §N8): the fog shows an event to its Side and to a side with live access to its
// System. The mission side's own events name the target as Target (not System) so only that side sees them: the defender learns of an agent only
// through a detection (fog §N7 3, AgentDetected) or the visible effects (support, facilities, characters). MissionFoiled carries System: the
// defender caught the team and sees it if it has live access there. Day is the hook time K + 1, except MissionStarted and MissionDeparted (Day K).

/// <summary>Step 1: a mission (or a MoveGroup) was accepted. Home is where the team stands (the order's home), named Home so only the mission side sees the event (fog §N7).</summary>
public sealed record MissionStarted(int Index, int Day, int Mission, Side Side, MissionKind MissionKind, string Home, string Target,
    int? TargetCharacter, ValueList<int> Characters, ValueList<int> SpecialForces, ValueList<int> Decoys, int TotalTicks, int ArrivalDay)
    : GameEvent(Index, Day, nameof(MissionStarted));

/// <summary>Step 2: the group left on its way out (Returning false) or home (Returning true).</summary>
public sealed record MissionDeparted(int Index, int Day, int Mission, Side Side, string From, string Destination, bool Returning, int TotalTicks, int ArrivalDay)
    : GameEvent(Index, Day, nameof(MissionDeparted));

/// <summary>Step 3: the group landed at its target; the first iteration is due on <see cref="Due"/>. rule: §1.</summary>
public sealed record MissionLanded(int Index, int Day, int Mission, Side Side, string Target, int Due) : GameEvent(Index, Day, nameof(MissionLanded));

/// <summary>One decoy's try against one defender (a = the decoy draw). rule: §3 decoy phase.</summary>
public sealed record MissionDecoyRoll(int Index, int Day, int Mission, Side Side, int Defender, int Decoy, int X, int Chance, int Roll, bool Decoyed)
    : GameEvent(Index, Day, nameof(MissionDecoyRoll));

/// <summary>One defender's detection roll on the walk. rule: §3 detection walk.</summary>
public sealed record MissionDetectionRoll(int Index, int Day, int Mission, Side Side, int Defender, int X, int Chance, int Roll, bool Detected)
    : GameEvent(Index, Day, nameof(MissionDetectionRoll));

/// <summary>What foiled a mission. rule: m5-missions §3 (B2b §1: sensing, betrayal, then the detection walk).</summary>
public enum MissionFoilCause { Detected, TalentSensed, Betrayed }

/// <summary>
/// The mission was foiled: no success roll, no effect; the mission ends Foiled. Detected: Defender and DefenderClass name the unit (Character 0).
/// TalentSensed: Character is the first senser whose hit foiled it; Betrayed: Character is the traitor (Defender 0, DefenderClass ""). rule: §4.
/// </summary>
public sealed record MissionFoiled(int Index, int Day, int Mission, Side Side, string System, int Defender, string DefenderClass,
    MissionFoilCause Cause = MissionFoilCause.Detected, int Character = 0, int EndCode = 4)
    : GameEvent(Index, Day, nameof(MissionFoiled));

/// <summary>
/// The escape duel of one spotted member (a failed decoy, or a team member of a foiled check) against one guard: x = member combat - combat of the
/// guard's commander, p = RLEVADTB(x), escaped if Roll &lt; p; else a character is captured and a special force destroyed. System is the place of
/// the check. rule: m5-missions §4 (Traced B2d §5: 0x5888f0).
/// </summary>
public sealed record MissionDuel(int Index, int Day, int Mission, Side Side, string System, int Member, bool IsCharacter, bool Decoy, int Guard,
    int X, int Chance, int Roll, bool Escaped)
    : GameEvent(Index, Day, nameof(MissionDuel));

/// <summary>
/// The cap roll of a key character who lost the escape duel under <see cref="KeyDuelCapture.Capped"/>: captured if Roll &lt; Cap (his cap_percent
/// in the key-target file), else not captured (he keeps the duel's Hurt). rule: m5-missions §4, §6a (KeyDuelCapture, 2026-10-18).
/// </summary>
public sealed record MissionKeyDuelCaptureRoll(int Index, int Day, int Mission, Side Side, string System, int Member, Side Captor, int Cap, int Roll,
    bool Captured)
    : GameEvent(Index, Day, nameof(MissionKeyDuelCaptureRoll));

/// <summary>One Talent sensing draw: group talented character Member against enemy Senser, chance p = Talent + Talent - 100 (only drawn when p > 0). rule: §3 Talent sensing.</summary>
public sealed record MissionTalentSenseRoll(int Index, int Day, int Mission, Side Side, string Target, int Member, int Senser, int Chance, int Roll, bool Sensed)
    : GameEvent(Index, Day, nameof(MissionTalentSenseRoll));

/// <summary>A senser sensed a group member. A team member foils the mission (Foiled true); a sensed decoy foils nothing. rule: §3 Talent sensing step 4.</summary>
public sealed record MissionTalentSensed(int Index, int Day, int Mission, Side Side, string Target, int Member, bool Decoy, int Senser, bool Foiled)
    : GameEvent(Index, Day, nameof(MissionTalentSensed));

/// <summary>
/// Two talented characters learned of each other (0x55ff60): each records the other and both sides are told, so the event has no Side field.
/// rule: §3 Talent sensing step 4.
/// </summary>
public sealed record TalentHolderDiscovered(int Index, int Day, int Mission, int Member, Side MemberSide, int Senser, Side SenserSide)
    : GameEvent(Index, Day, nameof(TalentHolderDiscovered));

/// <summary>One member's betrayal draw: chance 100 - loyalty, drawn even when 0. rule: §3 Betrayal.</summary>
public sealed record MissionBetrayalRoll(int Index, int Day, int Mission, Side Side, string Target, int Member, bool IsCharacter, int Chance, int Roll, bool Betrays)
    : GameEvent(Index, Day, nameof(MissionBetrayalRoll));

/// <summary>A member betrayed the mission (it is foiled). rule: §3 Betrayal.</summary>
public sealed record MissionBetrayed(int Index, int Day, int Mission, Side Side, string Target, int Member, bool IsCharacter)
    : GameEvent(Index, Day, nameof(MissionBetrayed));

/// <summary>A member identified the traitor (information only; both sides are told, so no Side field). rule: §3 Betrayal (0x4ee5c0).</summary>
public sealed record TraitorIdentified(int Index, int Day, int Mission, int Identifier, int Traitor, bool TraitorIsCharacter, Side MissionSide)
    : GameEvent(Index, Day, nameof(TraitorIdentified));

/// <summary>One member's success roll (Member = character id or special force object id). Chance -1 = automatic (Reconnaissance). rule: §2 step 2.</summary>
public sealed record MissionMemberRoll(int Index, int Day, int Mission, Side Side, int Member, bool IsCharacter, int Input, int Chance, int Roll, bool Success)
    : GameEvent(Index, Day, nameof(MissionMemberRoll));

/// <summary>An iteration succeeded (Effects = how many times its effect applies). rule: §2 step 3.</summary>
public sealed record MissionSucceeded(int Index, int Day, int Mission, Side Side, MissionKind MissionKind, string Target, int Effects)
    : GameEvent(Index, Day, nameof(MissionSucceeded));

/// <summary>A non-repeating mission was not detected and no member succeeded. rule: §4 Failed.</summary>
public sealed record MissionFailed(int Index, int Day, int Mission, Side Side, MissionKind MissionKind, string Target) : GameEvent(Index, Day, nameof(MissionFailed));

/// <summary>A repeating mission finished an iteration and stays Working; the next one is due on <see cref="Due"/>. rule: §2 step 5.</summary>
public sealed record MissionIterationDone(int Index, int Day, int Mission, Side Side, string Target, bool Success, int Due) : GameEvent(Index, Day, nameof(MissionIterationDone));

/// <summary>The mission ended (its group now returns). rule: §5.</summary>
public sealed record MissionEnded(int Index, int Day, int Mission, Side Side, MissionKind MissionKind, string Target, MissionOutcome Outcome) : GameEvent(Index, Day, nameof(MissionEnded));

/// <summary>The returning group arrived (or stayed: no system held) and its members are free at <see cref="At"/>. rule: §5.</summary>
public sealed record MissionReturned(int Index, int Day, int Mission, Side Side, string At) : GameEvent(Index, Day, nameof(MissionReturned));

/// <summary>A MoveGroup arrived; its members are free at <see cref="At"/>. rule: §Orders (MoveGroup).</summary>
public sealed record MissionGroupArrived(int Index, int Day, int Mission, Side Side, string At) : GameEvent(Index, Day, nameof(MissionGroupArrived));

/// <summary>An Espionage or Reconnaissance success taught the side about the target (the fog wrote the picture). rule: §6.</summary>
public sealed record SystemRevealed(int Index, int Day, int Mission, Side Side, string Target, MissionKind Source) : GameEvent(Index, Day, nameof(SystemRevealed));

/// <summary>A Sabotage success found no completed facility to destroy (no draw). rule: §6 Sabotage.</summary>
public sealed record SabotageNoTarget(int Index, int Day, int Mission, Side Side, string Target) : GameEvent(Index, Day, nameof(SabotageNoTarget));

/// <summary>An Assassination success left its target unharmed: the kill became an injury (a protected major, a leader who cannot die) and the
/// Hurt roll on the target's own combat missed. Named Target, so only the team's side sees it. rule: m5-missions §6 Assassination (QA-165).</summary>
public sealed record AssassinationNoHarm(int Index, int Day, int Mission, Side Side, string Target, int Character) : GameEvent(Index, Day, nameof(AssassinationNoHarm));

/// <summary>A Recruitment success brought a pool character into play (the character module also raises CharacterCreated). rule: §6 Recruitment.</summary>
public sealed record CharacterRecruited(int Index, int Day, int Mission, Side Side, int Character, string Target) : GameEvent(Index, Day, nameof(CharacterRecruited));

/// <summary>A research member's skill rose (GNPRTB 6158). rule: §6 Research.</summary>
public sealed record MissionSkillGained(int Index, int Day, int Mission, Side Side, int Character, Characters.Skill Skill, int NewValue)
    : GameEvent(Index, Day, nameof(MissionSkillGained));

/// <summary>
/// Burn the Books succeeded at <see cref="System"/> (Charter): the books are burned (once per game). Both sides are told: the Hand reads "Records
/// incident at the Tabularium.", the Collective "The books are burning." rule: m5-missions §6b Effect 2.
/// </summary>
public sealed record BooksBurned(int Index, int Day, string System) : GameEvent(Index, Day, nameof(BooksBurned));

/// <summary>
/// Special forces went aboard a fleet (LoadSpecialForces, or a team back from a mission it was launched on from that fleet). Day K for the order,
/// K + 1 for a return. Fields: side, special forces, fleet, ship, system. rule: m5-missions §Spying from orbit 1.
/// </summary>
public sealed record SpecialForcesLoaded(int Index, int Day, Side Side, ValueList<int> SpecialForces, int Fleet, int Ship, string System)
    : GameEvent(Index, Day, nameof(SpecialForcesLoaded));

/// <summary>UnloadSpecialForces: the special forces stand on the fleet's system. Fields: side, special forces, fleet, system. rule: m5-missions §Spying from orbit 1.</summary>
public sealed record SpecialForcesUnloaded(int Index, int Day, Side Side, ValueList<int> SpecialForces, int Fleet, string System)
    : GameEvent(Index, Day, nameof(SpecialForcesUnloaded));
