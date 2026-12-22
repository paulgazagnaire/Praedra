using System;
using System.Collections.Generic;
using System.Linq;
using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Fog;
using Praedra.Core.Missions;
using Praedra.Core.Support;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Missions as the screens see them (rule: m5-missions): the player's own mission groups (own state), the words for the kinds, phases and
/// refusals, and the mission events of the fog-filtered feed turned into plain messages. It decides no rule: what a team may do is asked of the
/// core (<see cref="MissionModule.CheckStart"/>), and the orders are judged by the core as soon as the clock moves.
/// </summary>
public sealed partial class GameSession
{
    public MissionModule Missions => Host.Missions;

    /// <summary>One uprising mission per side ("Awareness campaign", "Word of mouth") instead of Incite and Subdue. rule: m5-missions §Merged uprising mission.</summary>
    public bool MergedUprising => Missions.Params.MergedUprisingMission;

    // Queued StartMission / CancelMission orders: their refusals use WhyMission; the queued starts are listed as "waiting" in the Missions list.
    readonly HashSet<long> _missionOrders = new();
    readonly Dictionary<long, PendingMission> _pendingMissions = new();
    // What each of the player's missions is (kind, target, team names), kept from the day before so the messages can name a team that is gone.
    readonly Dictionary<int, (MissionKind Kind, string Target, string Team)> _missionInfo = new();
    // Missions whose end line already said the team stays at the target, so its MissionReturned line is not repeated (Ponytail on #652).
    readonly HashSet<int> _endSaidStay = new();
    /// <summary>Outreach teams whose first success already said "sponsored by Alma" (the Lore Master 2026-11-26: only the first one says it).</summary>
    readonly HashSet<int> _sponsoredSaid = new();
    (int Mission, MissionKind Kind, string Target)? _lastSuccess;

    /// <summary>A StartMission order given today and not yet judged.</summary>
    public sealed record PendingMission(long Sequence, MissionKind Kind, IReadOnlyList<int> Characters, IReadOnlyList<int> SpecialForces, string Home, string Target, int ArrivalDay,
        IReadOnlyList<int> Decoys = null);

    public IEnumerable<PendingMission> PendingMissions => _pendingMissions.Values.OrderBy(p => p.Sequence);

    /// <summary>The player's running missions (own state), in mission id order; Move groups are left out (the screens do not give them).</summary>
    public IReadOnlyList<MissionGroup> MyMissions => Missions.Missions.Where(m => m.Side == Player && m.Kind != MissionKind.Move).OrderBy(m => m.Id).ToList();

    /// <summary>The player's mission group a character is in, or null.</summary>
    public MissionGroup MissionOf(int character) =>
        Missions.Missions.FirstOrDefault(m => m.Side == Player && (m.Characters.Contains(character) || m.DecoyCharacters.Contains(character)));

    public MissionGroup MissionOfSpecialForce(int unit) =>
        Missions.Missions.FirstOrDefault(m => m.Side == Player && (m.SpecialForces.Contains(unit) || m.DecoySpecialForces.Contains(unit)));

    /// <summary>Is the character in a queued (not yet judged) StartMission order?</summary>
    public PendingMission PendingMissionOf(int character) => _pendingMissions.Values.FirstOrDefault(p => p.Characters.Contains(character));
    public PendingMission PendingMissionOfSpecialForce(int unit) => _pendingMissions.Values.FirstOrDefault(p => p.SpecialForces.Contains(unit) || (p.Decoys?.Contains(unit) ?? false));

    /// <summary>Queue a StartMission order (the core judges it as soon as the clock moves; a refusal comes back in plain words).
    /// <paramref name="decoys"/>: special forces sent ahead of the team to pull the guards away (rule: m5-missions §Teams, decoys, limits; Paul 2026-12-20, the
    /// Mission window's Decoys tab). They never do the mission.</summary>
    public long SubmitMission(MissionKind kind, IReadOnlyList<int> chars, IReadOnlyList<int> sfs, string target, int? targetCharacter, string home, int arrivalDay,
        IReadOnlyList<int> decoys = null)
    {
        var d = decoys?.ToList() ?? new List<int>();
        long seq = Game.Submit(s => new StartMissionOrder(s, Player, kind, chars.ToList(), sfs.ToList(), d.ToList(), SystemFor(kind, target, targetCharacter), targetCharacter));
        _missionOrders.Add(seq);
        _pendingMissions[seq] = new PendingMission(seq, kind, chars.ToList(), sfs.ToList(), home, target, arrivalDay, d);
        return Track(seq, $"{KindWords(kind, Player, MergedUprising)} on {target} by {TeamWords(chars, sfs)}");
    }

    /// <summary>
    /// The order's system: none for a Rescue (the core knows where your prisoner is held), the system where you last saw the leader for an
    /// Abduction or Assassination (rule: m5-missions §Targets, Where a leader target is sought), the target for the rest.
    /// </summary>
    public static string SystemFor(MissionKind kind, string target, int? targetCharacter) =>
        targetCharacter == null || kind is MissionKind.Abduction or MissionKind.Assassination ? target : null;

    /// <summary>Queue a CancelMission order. rule: m5-missions §Orders (CancelMission): only while the team works at the target.</summary>
    public long SubmitCancelMission(MissionGroup m)
    {
        int id = m.Id;
        long seq = Game.Submit(s => new CancelMissionOrder(s, Player, id));
        _missionOrders.Add(seq);
        return Track(seq, $"Cancel the {KindWords(m.Kind, Player, MergedUprising)} mission on {m.Target}");
    }

    /// <summary>
    /// Queue a RecallMission order (Paul 2026-12-19): the team comes back at once (not yet left), turns back (flying out) or, working, faces one
    /// last guard check, then stays at the target if you hold it with support above the stay line, else comes home. rule: m5-missions §Orders (RecallMission).
    /// </summary>
    public long SubmitRecallMission(MissionGroup m)
    {
        int id = m.Id;
        long seq = Game.Submit(s => new RecallMissionOrder(s, Player, id));
        _missionOrders.Add(seq);
        _recallSeq[id] = seq;
        return Track(seq, $"Recall the {KindWords(m.Kind, Player, MergedUprising)} mission on {m.Target}");
    }

    // the queued recall order of each mission, by mission id (two teams on the same kind and target have the same words; Ponytail on #653)
    readonly Dictionary<int, long> _recallSeq = new();

    /// <summary>A recall order is waiting for this mission.</summary>
    public bool RecallPending(MissionGroup m) => _recallSeq.TryGetValue(m.Id, out long seq) && _pending.ContainsKey(seq);

    /// <summary>A cancel order is waiting for this mission.</summary>
    public bool CancelPending(MissionGroup m) => CancelSeqOf(m) >= 0;

    /// <summary>The queued cancel order of this mission (to take it back), or -1.</summary>
    public long CancelSeqOf(MissionGroup m) =>
        _pending.Where(kv => kv.Value == $"Cancel the {KindWords(m.Kind, Player, MergedUprising)} mission on {m.Target}").Select(kv => kv.Key).DefaultIfEmpty(-1).Max();

    // ------------------------------------------------------------------ words

    /// <summary>
    /// A mission kind in the words of the side that sends it. The Hand calls Diplomacy "Outreach", sponsored by Alma (Paul 2026-11-26, his pick on the
    /// Lore Master's card); the Collective keeps "Diplomacy". Only the words change: MissionKind.Diplomacy and the
    /// diplomacy skill stay as they are. With <paramref name="merged"/> (MergedUprisingMission) Incite and Subdue Uprising are one mission, the
    /// Hand's "Awareness campaign" and the Collective's "Word of mouth" (Paul 2026-12-04; rule: m5-missions §Merged uprising mission).
    /// </summary>
    public static string KindWords(MissionKind k, Side side, bool merged) => k switch
    {
        MissionKind.Diplomacy when side == Side.Hand => HandDiplomacy,
        MissionKind.InciteUprising or MissionKind.SubdueUprising when merged => MissionModule.UprisingMissionName(side),
        MissionKind.InciteUprising => "Incite uprising",
        MissionKind.SubdueUprising => "Subdue uprising",
        MissionKind.SpikeTheHarvester => "harvester sabotage",
        MissionKind.BurnTheBooks => "Burn the Books",
        MissionKind.TrainTalent => "Train Talent",
        MissionKind.ShipResearch => "Ship research",
        MissionKind.FacilityResearch => "Facility research",
        MissionKind.TroopResearch => "Troop research",
        _ => k.ToString(),
    };

    /// <summary>The Hand's word for Diplomacy (Paul 2026-11-26).</summary>
    public const string HandDiplomacy = "Outreach";

    static readonly Praedra.Core.Fog.FogParams DefaultOdds = new();

    /// <summary>What the mission does and where it may go, one line (from the rule sheet's effects and target legality). rule: m5-missions §Targets, §6.</summary>
    /// <param name="odds">This game's fog rules, for the Hearth tip odds the Hand's Espionage line states; null = the sheet's DEFAULTs.</param>
    public static string KindHelp(MissionKind k, Side side, bool merged, Praedra.Core.Fog.FogParams? odds = null) => k switch
    {
        // one mission, both ways (Paul 2026-12-04): Incite on an enemy world, Subdue on your own world in revolt. rule: m5-missions §Merged uprising mission
        MissionKind.InciteUprising or MissionKind.SubdueUprising when merged =>
            "On an enemy system: stirs up unrest against its holder, and keeps working until you cancel it. On one of your systems in revolt: calms the people and raises your support. Not on your calm systems or on neutral ones. Skill: leadership.",
        MissionKind.Diplomacy when side == Side.Hand => "Sponsored by Alma. Raises support for you at a neutral system or one of yours (not in revolt). Keeps trying until you cancel it. Skill: diplomacy.",
        MissionKind.Diplomacy => "Raises support for you at a neutral system or one of yours (not in revolt). Keeps trying until you cancel it. Skill: diplomacy.",
        // the Hearth odds are said, so a player knows spying on enemy worlds is how the Hearth is found (QA's UI game, 2026-11-27; m5-fog-and-hq §N6a)
        MissionKind.Espionage when side == Side.Hand => $"Any system: on success you see its facilities, troops and fleets (and maybe more of its side's systems). Each success on a world you don't hold has a {(odds ?? DefaultOdds).HearthTipPermille / 10}% chance to show where the Hearth is, or else {(odds ?? DefaultOdds).HearthTipSectorPermille / 10}% to name its sector. Skill: espionage.",
        MissionKind.Espionage => "Any system: on success you see its facilities, troops and fleets (and maybe more of its side's systems). Skill: espionage.",
        MissionKind.Reconnaissance => "Any system: a look at it. Succeeds by itself unless the team is caught. Skill: espionage.",
        MissionKind.Sabotage => "An enemy or neutral system: destroys one facility, its cannons and shields first. Very hard: the team is usually caught. Skill: combat and espionage.",
        MissionKind.InciteUprising => "An enemy system: stirs up unrest against its holder. Keeps working until you cancel it. Skill: leadership.",
        MissionKind.SubdueUprising => "One of your systems in revolt: calms the people and raises your support. Skill: leadership.",
        MissionKind.ShipResearch or MissionKind.FacilityResearch or MissionKind.TroopResearch =>
            "One of your systems with the matching yard (shipyard, construction yard or training facility): research points; repeats until you cancel it.",
        MissionKind.Rescue => "Frees one of your captured characters where the enemy holds him or her. Skill: combat.",
        MissionKind.Abduction => "Captures an enemy leader you have seen. The team goes where you last saw them; if they have left, it comes home empty-handed. Skill: combat.",
        MissionKind.Assassination => "Kills an enemy leader you have seen. The team goes where you last saw them; if they have left, it comes home empty-handed. Skill: combat.",
        MissionKind.Recruitment => "Brings a new leader to your side at one of your systems.",
        MissionKind.SpikeTheHarvester => "Destroys an enemy harvester.",
        MissionKind.BurnTheBooks => "Charter only, while the Hand holds it: burn the debt books on the Tabularium. Once per game; every populated world leans to you. The hardest mission there is. Skill: combat and espionage.",
        MissionKind.TrainTalent => "Trains your talented leaders.",
        _ => "",
    };

    /// <summary>
    /// A mission type in one short line, for the Mission window's type dropdown (Paul 2026-12-20: "a very simple and short explanation of what the
    /// mission type is"). The full explanation stays in <see cref="KindHelp"/>, shown in the hover.
    /// </summary>
    public static string KindShort(MissionKind k, Side side, bool merged) => k switch
    {
        MissionKind.InciteUprising or MissionKind.SubdueUprising when merged => "Stir unrest on an enemy world, or calm one of yours in revolt.",
        MissionKind.Diplomacy => "Win support at a neutral system or one of yours.",
        MissionKind.Espionage => side == Side.Hand ? "See what an enemy system holds. May show where the Hearth is." : "See what an enemy system holds.",
        MissionKind.Reconnaissance => "A quick look at any system.",
        MissionKind.Sabotage => "Destroy one building. Very hard: the team is often caught.",
        MissionKind.InciteUprising => "Stir unrest on an enemy world.",
        MissionKind.SubdueUprising => "Calm one of your worlds in revolt.",
        MissionKind.ShipResearch => "Speed up ship designs, at one of your shipyards.",
        MissionKind.FacilityResearch => "Speed up building designs, at one of your construction yards.",
        MissionKind.TroopResearch => "Speed up troop designs, at one of your training facilities.",
        MissionKind.Rescue => "Free one of your captured leaders.",
        MissionKind.Abduction => "Capture an enemy leader you have seen.",
        MissionKind.Assassination => "Kill or injure an enemy leader you have seen.",
        MissionKind.Recruitment => "Bring a new leader to your side.",
        MissionKind.SpikeTheHarvester => "Destroy an enemy harvester.",
        MissionKind.BurnTheBooks => "Burn the debt books on Charter. Once a game, and the hardest mission.",
        MissionKind.TrainTalent => "A teacher trains talented leaders where they stand.",
        _ => KindHelp(k, side, merged),
    };

    /// <summary>
    /// Why a kind cannot be ordered at all yet, whatever the team (the sheet's Missing rules, and character targets the side cannot see), or null.
    /// rule: m5-missions §Missing rules; Lead notes from the build 2, 3, 4, 6; m5-fog-and-hq §N8 (enemy leaders' whereabouts are not in the picture).
    /// </summary>
    public string KindBlockedReason(MissionKind k) => k switch
    {
        MissionKind.Recruitment when Missions.Recruit == null => "not available yet: the rule book does not say which leader gets recruited",
        MissionKind.SpikeTheHarvester when Missions.HasHarvester == null => "not available yet: there is no harvester in this game",
        // rule: m5-missions §Targets (Where a leader target is sought): a leader target is one your side has seen (m5-fog-and-hq §F1 group D)
        MissionKind.Abduction when SeenEnemyLeaders().Count == 0 => "first find an enemy leader: a successful Espionage mission shows the leaders on that world",
        // rule: m5-missions §Targets (Where a leader target is sought): Assassination opens for the Hand the same way (Paul 2026-11-28); the
        // Collective never has it (record mask, WrongSide), so its window never offers it
        MissionKind.Assassination when SeenEnemyLeaders().Count == 0 => "first find an enemy leader: a successful Espionage mission shows the leaders on that world",
        // rule: m5-missions §6b Target: Charter only, while the Hand holds it
        MissionKind.BurnTheBooks when OwnerOf(Praedra.Core.Control.ControlModule.CapitalSystem) != Side.Hand => "only while the Hand holds Charter",
        // rule: m5-missions §6b Target (BooksOneTeam, Paul 2026-11-06): one team at a time; QA round 137
        MissionKind.BurnTheBooks when Missions.Params.BooksOneTeam && Missions.Missions.Any(g => g.Kind == MissionKind.BurnTheBooks && g.Side == Player)
            => "a team is already out to burn the books",
        _ => null,
    };

    /// <summary>
    /// The enemy leaders an Abduction can go after: each one's newest word, from the player's pictures (group D: free or injured there) or from
    /// an inbound sighting (spies saw them heading to a system: the day is their arrival day there), not the player's own prisoner; by name.
    /// Only what the player's side knows (rule: m5-fog-and-hq §F1 group D, §N6d, §N8; m5-missions §Targets, Where a leader target is sought).
    /// </summary>
    public IReadOnlyList<(int Id, string System, int Day)> SeenEnemyLeaders() =>
        Fog.CharactersSeen(Player).Where(x => x.Character.Side != Player && x.Character.Status != CharacterStatus.Captured)
            .Select(x => (x.Character.Id, x.System, Day: x.Stamp, Learned: x.Stamp, Inbound: false))
            .Concat(Fog.LeadersInbound(Player).Select(x => (Id: x.Character, x.System, Day: x.ReachDay, Learned: x.Day, Inbound: true)))
            .GroupBy(x => x.Id)
            // the newest word by when it was learned (a picture taken on or after the spy's stamp wins: Ponytail on #439)
            .Select(g => g.OrderByDescending(x => x.Learned).ThenBy(x => x.Inbound).ThenBy(x => x.System, StringComparer.Ordinal).First())
            // a death is told to both sides (the Goal window reads it the same way), so a dead leader leaves the list (Ponytail on #420)
            .Where(x => Chars.Get(x.Id) is not { Status: CharacterStatus.Dead } && !(Chars.Get(x.Id) is { Status: CharacterStatus.Captured } c && c.Captor == Player))
            .Select(x => (x.Id, x.System, x.Day))
            .OrderBy(x => CharName(x.Id), StringComparer.Ordinal).ThenBy(x => x.Id).ToList();

    /// <summary>The day the player's spies said this enemy leader will stand at the system (an inbound sighting), or null. rule: m5-fog-and-hq §N6d.</summary>
    public int? InboundReachDay(int id, string system) => Fog.InboundReachDay(Player, id, system);

    /// <summary>
    /// Would a successful Assassination only injure this leader? True for a major who is not a key target while MajorsCanDie is off: the
    /// mission's kill falls back to an injury (rule: m5-missions §6 Assassination effect; m5-characters-and-talent MajorsCanDie; Ponytail on #449).
    /// </summary>
    public bool AssassinationOnlyInjures(int id) => Chars.Get(id) is { } c && (Chars.ClassOf(c).CannotDie
        || (!Missions.IsKeyTarget(MissionKind.Assassination, id, out _) && Chars.ClassOf(c).Kind == Praedra.Core.Characters.CharacterKind.Major && !Chars.Params.MajorsCanDie));

    /// <summary>The leader never dies (roster cannot_die; rule: m5-characters-and-talent §Capture, injury, death 3, Paul 2026-12-21).</summary>
    public bool CannotDie(int id) => Chars.Get(id) is { } c && Chars.ClassOf(c).CannotDie;

    /// <summary>The per-try cap of a key leader of the Abduction and Assassination rules (one file, one cap), or null (rule: m5-missions §6a, KeyTargetRules).</summary>
    public int? AbductionCap(int id) => KeyCap(MissionKind.Abduction, id);

    /// <summary>The per-try cap of a key leader for this kind (Ledger and Midwife are keys of Assassination only), or null (rule: m5-missions §6a).</summary>
    public int? KeyCap(MissionKind k, int id) => Missions.IsKeyTarget(k, id, out int cap) ? cap : null;

    /// <summary>Is Burn the Books still a mission the player can be offered? Off, or the books already burned: the planner hides it. rule: m5-missions §6b Target.</summary>
    public bool BooksOffered => Missions.Params.BurnTheBooks && !Game.State.Missions.BooksBurned;

    /// <summary>The words for a refused mission order (every MissionReject code, and the shared reasons the mission orders use). rule: m5-missions §Orders.</summary>
    public static string WhyMission(string reason) => reason switch
    {
        MissionReject.UnknownKind => "that kind of mission does not exist",
        MissionReject.HiddenKind => "that is a story mission and cannot be ordered",
        MissionReject.WrongSide => "your side cannot carry out that mission",
        MissionReject.UnknownMember => "a team member is no longer in the game",
        MissionReject.DuplicateMember => "a team member was picked twice",
        MissionReject.NoTrainer => "no trainer in the team", // rule: m5-characters-and-talent §Rule (New) 4b (the planner adds the side's trainers)
        MissionReject.NoStudent => "no student in the team: add a talented leader with less Talent than the trainer, on the same planet", // rule: m5-characters-and-talent §Talent (Train Talent: the team)
        MissionReject.NoTeam => "the team is empty (pick at least one character or special forces unit)",
        MissionReject.NotFree => "a team member is busy (injured, captured, travelling, aboard a fleet, a system General, or already on a mission)",
        MissionReject.NotTogether => "the team members are not all at the same system",
        MissionReject.NotAbleToDo => "a team member does not have the skill this mission needs",
        MissionReject.NotEligibleSpecialForce => "a special forces unit in the team cannot do this kind of mission",
        MissionReject.BadDecoy => "decoys cannot go on this mission",
        MissionReject.TooManyMembers => "the team is too big",
        MissionReject.BadTarget => "that target is not allowed for this mission",
        MissionReject.NoHarvester => "there is no enemy harvester there",
        MissionReject.UnknownMission => "that mission is already over",
        MissionReject.AlreadyReturning => "the team is already on its way home",
        MissionReject.RuleMissing => "the rule book does not cover this mission yet",
        MissionReject.TargetProtected => "that leader is out of reach: aboard a fleet, or at a capital whose garrison is full",
        MissionReject.BooksGone => "the books are already burned",
        MissionReject.BooksTeamOut => "a team is already out to burn the books",
        RejectReason.NotYours => "a team member is not yours",
        RejectReason.NotCompleted => "a special forces unit is still in training",
        RejectReason.Unreachable => "there is no route to the target",
        RejectReason.InTransit => "the team is still travelling (a mission can be cancelled once the team is at the target)",
        RejectReason.NothingToResearch => "there is nothing left to research on that track",
        RejectReason.NoMatchingYard => "research needs one of your systems with the matching yard",
        _ => Why(reason),
    };

    public string SpecialForceName(int unit)
    {
        var o = Host.Economy.Find(unit);
        string cls = o?.Class ?? (_classOf.TryGetValue(unit, out var c) ? c : "special forces");
        return $"{cls} #{unit}";
    }

    /// <summary>One special force by its name ("Listeners #12"), several as "3 special forces".</summary>
    string SpecialForcesWords(IEnumerable<int> ids)
    {
        var list = ids.ToList();
        return list.Count == 1 ? SpecialForceName(list[0]) : $"{list.Count} special forces";
    }

    public string TeamWords(IEnumerable<int> chars, IEnumerable<int> sfs)
    {
        var names = chars.Select(CharName).Concat(sfs.Select(SpecialForceName)).ToList();
        return names.Count == 0 ? "no one" : string.Join(", ", names);
    }

    public string TeamOf(MissionGroup m) => TeamWords(m.Characters, m.SpecialForces);

    /// <summary>The phase of one of the player's missions in words, with the day that matters. rule: m5-missions §Rule (Classic) phases.</summary>
    public string PhaseWords(MissionGroup m) => m.Phase switch
    {
        MissionPhase.Outbound when m.TotalTicks == 0 => $"already at {m.Target}, starting work",
        MissionPhase.Outbound => $"travelling out to {m.Target}, arrives day {m.ArrivalDay}",
        MissionPhase.Working => $"at {m.Target}, next result due day {m.Due}",
        MissionPhase.ReturnPending => $"finished ({OutcomeWords(m.Outcome)}), leaving for home",
        MissionPhase.Returning => $"returning to {m.Path[^1]}, arrives day {m.ArrivalDay}",
        _ => m.Phase.ToString(),
    };

    public static string OutcomeWords(MissionOutcome o) => o switch
    {
        MissionOutcome.Succeeded => "succeeded",
        MissionOutcome.Failed => "failed",
        MissionOutcome.Foiled => "foiled by the enemy",
        MissionOutcome.Cancelled => "cancelled",
        MissionOutcome.TargetInvalid => "called off: the target is no longer valid",
        MissionOutcome.TargetDestroyed => "the target system was destroyed",
        MissionOutcome.Recalled => "recalled",
        _ => "",
    };

    string MissionWhere(MissionGroup m) => $"on a {KindWords(m.Kind, Player, MergedUprising)} mission to {m.Target}: {PhaseWords(m)}";

    string MissionMapPlace(MissionGroup m) => m.Path.Count == 0 ? m.Target : m.Path[^1];

    void SnapshotMissions()
    {
        foreach (var m in Missions.Missions)
            if (m.Side == Player && m.Kind != MissionKind.Move) _missionInfo[m.Id] = (m.Kind, m.Target, TeamOf(m));
    }

    string TeamOfId(int mission) => _missionInfo.TryGetValue(mission, out var i) ? i.Team : "your team";

    // ------------------------------------------------------------------ events -> messages (only the fog-filtered feed: rule m5-fog-and-hq §N8)

    // The mission side's own events name the target as Target, so only that side reads them; the defender learns of agents only through
    // AgentDetected (fog §N7 3) or the visible effects. rule: m5-missions §Events (audience).
    IEnumerable<Message> DescribeMission(GameEvent e)
    {
        int d = e.Day;
        switch (e)
        {
            case MissionStarted s when Mine(s.Side) && s.MissionKind != MissionKind.Move:
            {
                string team = TeamWords(s.Characters.Items, s.SpecialForces.Items);
                _missionInfo[s.Mission] = (s.MissionKind, s.Target, team);
                yield return new Message(d, s.TotalTicks == 0
                    ? $"Mission started: {KindWords(s.MissionKind, Player, MergedUprising)} on {s.Target} by {team} (already there)."
                    : $"Mission started: {KindWords(s.MissionKind, Player, MergedUprising)} on {s.Target} by {team}: {s.TotalTicks} days, arrives day {s.ArrivalDay}.", s.Target, MsgKind.Info);
                break;
            }
            case MissionLanded l when Mine(l.Side) && _missionInfo.TryGetValue(l.Mission, out var li):
                yield return new Message(d, $"{li.Team} reached {l.Target} ({KindWords(li.Kind, Player, MergedUprising)}): first result due day {l.Due}.", l.Target, MsgKind.Info);
                break;
            case MissionSucceeded s when Mine(s.Side):
                _lastSuccess = (s.Mission, s.MissionKind, s.Target);
                yield return new Message(d, SuccessWords(s), s.Target, MsgKind.Good);
                break;
            case MissionIterationDone x when Mine(x.Side) && !x.Success && _missionInfo.TryGetValue(x.Mission, out var xi):
                yield return new Message(d, $"{KindWords(xi.Kind, Player, MergedUprising)} on {x.Target}: no success this time. The team keeps trying; next result due day {x.Due}.", x.Target, MsgKind.Info);
                break;
            case MissionFailed f when Mine(f.Side):
                yield return new Message(d, $"{KindWords(f.MissionKind, Player, MergedUprising)} on {f.Target} failed: {TeamOfId(f.Mission)} did not succeed and comes home.", f.Target, MsgKind.Bad);
                break;
            case MissionFoiled f when Mine(f.Side):
            {
                var kind = _missionInfo.TryGetValue(f.Mission, out var fi) ? KindWords(fi.Kind, Player, MergedUprising) : "Mission";
                yield return new Message(d, $"{kind} on {f.System} was foiled: the enemy ({f.DefenderClass}) detected {TeamOfId(f.Mission)}. The team comes home.", f.System, MsgKind.Bad);
                break;
            }
            case MissionEnded x when Mine(x.Side) && x.Outcome is MissionOutcome.Cancelled or MissionOutcome.TargetInvalid:
                yield return new Message(d, x.Outcome == MissionOutcome.Cancelled
                    ? $"{KindWords(x.MissionKind, Player, MergedUprising)} on {x.Target} cancelled: {TeamOfId(x.Mission)} comes home."
                    : $"{KindWords(x.MissionKind, Player, MergedUprising)} on {x.Target} called off: the target is no longer valid. The team comes home.", x.Target, MsgKind.Warn);
                break;
            case MissionEnded x when Mine(x.Side) && x.Outcome == MissionOutcome.Recalled:
                yield return new Message(d, $"{KindWords(x.MissionKind, Player, MergedUprising)} on {x.Target} recalled: {TeamOfId(x.Mission)} "
                    + "pulls out. Progress so far is kept.", x.Target, MsgKind.Info);
                break;
            case MissionEnded x when Mine(x.Side) && x.Outcome == MissionOutcome.TargetDestroyed:
                yield return new Message(d, $"{KindWords(x.MissionKind, Player, MergedUprising)} on {x.Target} failed: the system was destroyed by the harvester.", x.Target, MsgKind.Bad);
                break;
            // rule: m5-missions §6 Diplomacy (full support, Paul 2026-12-19): the mission stops and the team stays at the target
            case MissionEnded x when Mine(x.Side) && x.Outcome == MissionOutcome.Succeeded && x.MissionKind == MissionKind.Diplomacy:
            {
                string team = TeamOfId(x.Mission);
                _endSaidStay.Add(x.Mission);
                yield return new Message(d, $"{KindWords(x.MissionKind, Player, MergedUprising)} on {x.Target} done: full support. {team} "
                    + $"{(team.Contains(',') ? "stay" : "stays")} there, free for new orders.", x.Target, MsgKind.Good);
                break;
            }
            case MissionEnded x when Mine(x.Side) && x.Outcome == MissionOutcome.Succeeded:
                break; // the success line already said it
            case MissionReturned r when Mine(r.Side):
            {
                string team = TeamOfId(r.Mission);
                bool atTarget = _missionInfo.TryGetValue(r.Mission, out var ri) && ri.Target == r.At;
                _missionInfo.Remove(r.Mission);
                if (_endSaidStay.Remove(r.Mission)) break;
                bool many = team.Contains(',');
                yield return new Message(d, atTarget
                    ? $"{team} {(many ? "stay" : "stays")} at {r.At}, free for new orders."
                    : $"{team} {(many ? "are" : "is")} back at {r.At} and free for new orders.", r.At, MsgKind.Info);
                break;
            }
            case SabotageNoTarget n when Mine(n.Side):
                yield return new Message(d, $"Sabotage on {n.Target}: there was no finished facility to destroy.", n.Target, MsgKind.Warn);
                break;
            // rule: m5-missions §6 Assassination (QA-165): the strike landed but the Hurt roll missed, so the target is untouched
            case AssassinationNoHarm h when Mine(h.Side):
                yield return new Message(d, $"{KindWords(MissionKind.Assassination, Player, MergedUprising)} on {h.Target}: {CharName(h.Character)} came through unhurt. The strike changed nothing.", h.Target, MsgKind.Warn);
                break;
            case MissionSkillGained g when Mine(g.Side):
                yield return new Message(d, $"{CharName(g.Character)} learned from the research: {SkillWords(g.Skill)} now {g.NewValue}.", null, MsgKind.Good);
                break;
            case BooksBurned b: // rule: m5-missions §6b Effect 2: news to both sides
                yield return Player == Side.Hand
                    ? new Message(d, "Records incident at the Tabularium.", b.System, MsgKind.Bad)
                    : new Message(d, "The books are burning.", b.System, MsgKind.Good);
                break;
            case AgentDetected a when a.Viewer == Player:
                yield return new Message(d, $"Enemy agents detected at {a.System}! Your forces there foiled their mission.", a.System, MsgKind.Warn);
                break;
            case FacilityDestroyed f when f.Reason == DestroyReason.Sabotage && _lastSuccess is { Kind: MissionKind.Sabotage } ls && ls.Target == f.System:
                yield return new Message(d, $"Your agents destroyed a {(_classOf.TryGetValue(f.Facility, out var fc) ? fc : "facility")} on {f.System}.", f.System, MsgKind.Good);
                break;
            case SupportChanged sc when sc.Cause is SupportCause.Diplomacy or SupportCause.Subdue && _lastSuccess is { } ls2 && ls2.Target == sc.System:
            {
                int was = Player == Side.Collective ? sc.Old : 100 - sc.Old, now = Player == Side.Collective ? sc.New : 100 - sc.New;
                yield return new Message(d, $"Support for you on {sc.System}: now {now}% (was {was}%).", sc.System, now >= was ? MsgKind.Good : MsgKind.Bad);
                break;
            }
        }
    }

    static string SkillWords(Skill k) => k switch
    {
        Skill.ShipDesign => "ship design", Skill.FacilityDesign => "facility design", Skill.TroopTraining => "troop training",
        _ => k.ToString().ToLowerInvariant(),
    };

    string SuccessWords(MissionSucceeded s) => s.MissionKind switch
    {
        MissionKind.Espionage => $"Espionage on {s.Target} succeeded: you now see its facilities, troops and fleets.",
        MissionKind.Reconnaissance => $"Reconnaissance of {s.Target} succeeded: you now see the system.",
        MissionKind.Diplomacy when Player == Side.Hand => _sponsoredSaid.Add(s.Mission)
            ? $"{HandDiplomacy} at {s.Target}, sponsored by Alma, succeeded: support for you rises. The team keeps working."
            : $"{HandDiplomacy} at {s.Target} succeeded: support for you rises.",
        MissionKind.Diplomacy => $"Diplomacy on {s.Target} succeeded: support for you rises. The team keeps working.",
        MissionKind.Sabotage => $"Sabotage on {s.Target} succeeded.",
        MissionKind.InciteUprising => $"{KindWords(s.MissionKind, Player, MergedUprising)} on {s.Target} succeeded: unrest against the holder grows.",
        MissionKind.SubdueUprising => $"{KindWords(s.MissionKind, Player, MergedUprising)} on {s.Target} succeeded: the people calm down.",
        MissionKind.ShipResearch or MissionKind.FacilityResearch or MissionKind.TroopResearch => $"{KindWords(s.MissionKind, Player, MergedUprising)} at {s.Target} succeeded: research points gained.",
        MissionKind.Rescue => $"Rescue at {s.Target} succeeded: your character is free.",
        MissionKind.BurnTheBooks => $"Burn the Books on {s.Target} succeeded.",
        _ => $"{KindWords(s.MissionKind, Player, MergedUprising)} on {s.Target} succeeded.",
    };
}
