using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Missions;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Missions on the screen (rule: m5-missions): "Send on a mission..." (pick the team at one system, the kind, the target with its route and
/// arrival day, confirm), the Missions list with Cancel, and the special forces at a system. What a team may do is asked of the core's read-only
/// dry run (<see cref="MissionModule.CheckStart"/>); the core still judges the order when the clock moves. Only the player's own missions
/// and units are shown (rule: m5-fog-and-hq §N8).
/// </summary>
public partial class GameScreen
{
    MissionPlan _plan;  // the "Send on a mission" planner, or null
    bool _pickMission;  // waiting for the target click

    MissionModule Mm => S.Missions;

    /// <summary>Incite and Subdue are one mission in the planner (rule: m5-missions §Merged uprising mission, MergedUprisingMission).</summary>
    bool MergedUprising => S.MergedUprising;

    /// <summary>
    /// The kind a planner entry sends at <paramref name="target"/>. The merged uprising mission is listed as Incite Uprising and resolves at the target
    /// to Incite (a world the enemy holds) or Subdue (your own world in revolt); where it resolves to neither it stays Incite, whose refusal the
    /// planner shows. rule: m5-missions §Merged uprising mission.
    /// </summary>
    MissionKind SendKind(MissionKind k, string target) =>
        MergedUprising && MissionModule.IsUprisingKind(k) && target != null && Mm.UprisingKindFor(Me, target) is MissionKind r ? r : k;

    /// <summary>Is this kind left out of the lists? With the merged uprising mission on, Subdue (its one entry is the Incite one).</summary>
    bool FoldedKind(MissionKind k) => MergedUprising && k == MissionKind.SubdueUprising;

    /// <summary>The planner's choices. Home is where the team stands; the team members must all be there (rule: m5-missions §Orders NotTogether).</summary>
    sealed class MissionPlan
    {
        public string Home;
        public MissionKind? Kind;
        public readonly SortedSet<int> Chars = new(), Sfs = new();
        /// <summary>Special forces sent ahead as decoys (the Mission window's Decoys tab); never also in the team.</summary>
        public readonly SortedSet<int> Decoys = new();
        public string Target;
        public int? TargetChar;
        /// <summary>The type dropdown is open.</summary>
        public bool ListOpen;
    }

    string MissionAdvice => $"Worth it now: Espionage (see what an enemy system holds) and {DiplomacyWord} (win a neutral system's support before you take it). Sabotage is very hard: the team is usually caught.";

    /// <summary>The Diplomacy mission in your side's words: "Outreach" for the Hand (Paul 2026-11-26), "Diplomacy" for the Collective.</summary>
    string DiplomacyWord => GameSession.KindWords(MissionKind.Diplomacy, Me, MergedUprising);

    /// <summary>The kinds the screens offer, in this order; story and travel records are never offered (rule: m5-missions §Mission records: hidden).</summary>
    static readonly MissionKind[] OfferedKinds =
    {
        MissionKind.Espionage, MissionKind.Diplomacy, MissionKind.Reconnaissance, MissionKind.Sabotage, MissionKind.InciteUprising, MissionKind.SubdueUprising,
        MissionKind.Rescue, MissionKind.ShipResearch, MissionKind.FacilityResearch, MissionKind.TroopResearch,
        MissionKind.Recruitment, MissionKind.Abduction, MissionKind.Assassination, MissionKind.SpikeTheHarvester, MissionKind.BurnTheBooks, MissionKind.TrainTalent,
    };

    // ================================================================== Missions list (menu, key M)

    /// <summary>M: open the Missions tab, or go back to Needs you when it is open.</summary>
    void ToggleMissions()
    {
        if (_drawer.Visible && _tab == DrawerTab.Missions) CloseDrawer(); else ShowTab(DrawerTab.Missions);
    }

    void MissionsPanel()
    {
        Lead("To send a team, right-click a leader or a special force: Send on a mission.");
        var pending = S.PendingMissions.ToList();
        var list = S.MyMissions;
        if (pending.Count == 0 && list.Count == 0) { Line("No mission under way.", Dim); Note(MissionAdvice); } // the empty list says what is worth trying
        foreach (var p in pending)
        {
            Line($"{GameSession.KindWords(p.Kind, Me, MergedUprising)} on {p.Target}", Pending, 16);
            Line($"Team: {S.TeamWords(p.Characters, p.SpecialForces)}", null, 13);
            OrderLine(p.Sequence, $"Leaves {p.Home} as soon as the clock moves, arrives day {p.ArrivalDay}.", 13);
        }
        foreach (var m in list) MissionBlock(m);
        // no Close button of its own: the window's ×, M and Esc close it (impeccable critique 2026-11-14: one exit, not two)
    }

    void MissionBlock(MissionGroup m)
    {
        Add(new Control { CustomMinimumSize = new Vector2(0, 4) });
        string target = m.Target;
        Act($"{GameSession.KindWords(m.Kind, Me, MergedUprising)} on {target}", () => { if (G.TryFindSystem(target, out int i)) _view.Centre(i); }, "Centre the map on the target");
        Line($"Team: {S.TeamOf(m)}", null, 13);
        Line(char.ToUpperInvariant(S.PhaseWords(m)[0]) + S.PhaseWords(m)[1..] + ".", m.Phase == MissionPhase.Working ? Good : null, 13);
        if (m.Phase is MissionPhase.ReturnPending or MissionPhase.Returning) return;
        long cancelSeq = S.CancelSeqOf(m);
        if (cancelSeq >= 0) { OrderLine(cancelSeq, "Ordered: cancel this mission.", 13); return; }
        var mm = m;
        Act($"Cancel the {GameSession.KindWords(m.Kind, Me, MergedUprising)} mission on {target}", () => CancelMission(mm),
            m.Phase == MissionPhase.Working ? "The team stops and comes home. Starts as soon as the clock moves." : "A mission can be cancelled once the team is at the target.",
            m.Phase != MissionPhase.Working);
    }

    void CancelMission(MissionGroup m)
    {
        S.SubmitCancelMission(m);
        Sent($"cancel the {GameSession.KindWords(m.Kind, Me, MergedUprising)} mission on {m.Target}", m.Target);
    }

    // ================================================================== special forces at a system (own units only)

    void SpecialForcesAtSystem(string name)
    {
        var units = MySpecialForcesAt(name);
        if (units.Count == 0) return;
        Heading("Special forces");
        Line("Agents trained at a Training Facility. They can go on missions with or without characters.", Dim, 13);
        foreach (var o in units) Line($"{S.SpecialForceName(o.Id)} - {SpecialForceState(o)}. {SpecialForceSkills(o)}", SfReady(o) ? null : Dim, 13);
    }

    List<EconObject> MySpecialForcesAt(string name) =>
        S.Host.Economy.Objects.Where(o => o.Category == ObjectCategory.SpecialForce && o.Side == Me && o.System == name && o.AboardShip == 0).OrderBy(o => o.Id).ToList();

    /// <summary>Your special forces aboard your fleets standing at a system, fleet by fleet (New: m5-missions §Spying from orbit 1): they can go
    /// on missions from there, and a team made only of those aboard one fleet works from orbit (§Spying from orbit 2, 3).</summary>
    List<(EconObject Sf, Fleet Fleet)> MySpecialForcesAboardAt(string name) =>
        S.Game.State.Fleets.Values.Where(f => f.Side == Me && f.At == name && f.Transit == null).OrderBy(f => f.Id)
            .SelectMany(f => Mm.SpecialForcesAboard(f).OrderBy(o => o.Id).Select(o => (o, f))).ToList();

    /// <summary>The fleet a planned team works from: every member a special force aboard that one fleet (no leader), else null.
    /// rule: m5-missions §Spying from orbit 2 ("launched from the fleet" only when it is all special forces aboard that one fleet).</summary>
    Fleet OrbitFleet(MissionPlan p)
    {
        if (p.Chars.Count > 0 || p.Sfs.Count == 0) return null;
        var aboard = MySpecialForcesAboardAt(p.Home);
        var fleets = p.Sfs.Select(id => aboard.FirstOrDefault(x => x.Sf.Id == id).Fleet).Distinct().ToList();
        return fleets.Count == 1 ? fleets[0] : null;
    }

    bool SfReady(EconObject o) => o.Completed && !Mm.IsSpecialForceBusy(o.Id) && S.PendingMissionOfSpecialForce(o.Id) == null;

    string SpecialForceState(EconObject o) =>
        !o.Completed ? "in training"
        : S.MissionOfSpecialForce(o.Id) is { } m ? $"on a {GameSession.KindWords(m.Kind, Me, MergedUprising)} mission"
        : S.PendingMissionOfSpecialForce(o.Id) is { } p ? $"leaves on a {GameSession.KindWords(p.Kind, Me, MergedUprising)} mission"
        : "ready";

    string SpecialForceSkills(EconObject o)
    {
        var k = S.Host.Troops.Data.SpecialForce(o.Class);
        if (k == null) return "";
        var kinds = OfferedKinds.Where(x => Mm.Data.TryGet(x, out var r) && r.AvailableTo(Me) && (k.MissionBit & r.SpecialForceMask) != 0).Select(x => GameSession.KindWords(x, Me, MergedUprising)).Distinct().ToList();
        return $"Espionage {k.Espionage}, combat {k.Combat}, leadership {k.Leadership}. Missions: {(kinds.Count == 0 ? "none" : string.Join(", ", kinds))}.";
    }

    // ================================================================== the planner

    /// <summary>Characters who can join a team now: the core's availability (free, placed, not aboard a fleet, no system post, not on a mission) and standing still. rule: m5-missions §Who can go.</summary>
    bool CanJoin(CharacterRecord c) => Cm.IsAvailable(c) && c.Transit == null && c.System != null && S.PendingMissionOf(c.Id) == null;

    bool CanSendFrom(string system) =>
        S.MyCharacters.Any(c => c.System == system && CanJoin(c)) || MySpecialForcesAt(system).Any(SfReady) || MySpecialForcesAboardAt(system).Any(x => SfReady(x.Sf));

    /// <summary>
    /// Open the Mission window for a team at <paramref name="home"/>, with this leader or special force ticked. An open window for the same system
    /// keeps its choices and adds them; one for another system starts afresh (a team leaves from one place: m5-missions §Teams, decoys, limits).
    /// </summary>
    void OpenPlanner(string home, int? character = null, int? unit = null)
    {
        if (_plan == null || _plan.Home != home)
        {
            if (_pickMission) CancelMove();
            _plan = new MissionPlan { Home = home };
        }
        if (character is int c) _plan.Chars.Add(c);
        if (unit is int u) { _plan.Sfs.Add(u); _plan.Decoys.Remove(u); }
        OpenMgmt(MgKind.Mission, home);   // builds it
    }

    /// <summary>The right-click menu of a special force's or a leader's card: one line, "Send on a mission...", which opens the Mission window with
    /// them on the team (Paul 2026-12-20: "a new mission window that opens when the player wants to send a leader on a mission").</summary>
    void MissionMenu(Control card, string home, int? character, int? unit)
    {
        if (home == null) return;
        RightClickMenu(card, () => new[] { ("Send on a mission...", (Action)(() => { CloseSectorView(); OpenPlanner(home, character, unit); })) });
    }

    /// <summary>
    /// The right-click menu of a leader or special forces unit on a mission: one line, Recall, then a confirm that says what will happen
    /// (Paul 2026-12-19: "Currently there is no way to interrupt a mission", his A: recall by right-click). No line once the team is on its way
    /// home or a recall is already queued. rule: m5-missions §Orders (RecallMission).
    /// </summary>
    void RecallMenu(Control card, int? character, int? unit)
    {
        RightClickMenu(card, () =>
        {
            var m = character is int c ? S.MissionOf(c) : unit is int u ? S.MissionOfSpecialForce(u) : null;
            if (m == null || m.Kind == MissionKind.Move || m.Phase is MissionPhase.ReturnPending or MissionPhase.Returning || S.RecallPending(m))
                return Array.Empty<(string, Action)>();
            return new[] { ("Recall...", (Action)(() => AskRecall(m))) };
        });
    }

    void AskRecall(MissionGroup m)
    {
        string kind = GameSession.KindWords(m.Kind, Me, MergedUprising), team = S.TeamOf(m);
        string what = m.Phase switch
        {
            MissionPhase.Outbound when !m.Departed => $"The team has not left yet: it stays at {m.Home}.",
            MissionPhase.Outbound => $"The team turns back to {m.Path[0]} (if you lose it meanwhile, it goes on to your nearest world).",
            _ when S.OwnerOf(m.Target) == Me && S.Host.Economy.SupportOf(m.Target, Me) > Mm.Params.RecallStaySupport
                => $"You hold {m.Target} with {S.Host.Economy.SupportOf(m.Target, Me)}% support, so the team stays there.",
            _ => (m.FromFleet != 0 ? "The team goes back to its fleet" : $"The team heads home to {m.Home}, or your nearest world if that has fallen")
                + $" (it stays only at a world you hold with more than {Mm.Params.RecallStaySupport}% support).",
        };
        if (m.Phase == MissionPhase.Working && S.OwnerOf(m.Target) != Me) what += " Pulling out is risky: enemy guards get one last chance to catch it.";
        Confirm($"Recall {team}?", $"{kind} on {m.Target} ends. Progress so far is kept; nothing is refunded. {what}", "Recall",
            () => { S.SubmitRecallMission(m); MgRefreshSoon(); });
    }

    /// <summary>
    /// Train Talent from one leader's card: the leaders here who would make it a legal team with them (the students for a trainer, the trainer for a
    /// student), or null when there are none. The planner opens with them ticked. rule: m5-characters-and-talent §Talent (Train Talent: the team).
    /// </summary>
    List<int> TrainPartners(string home, int? character)
    {
        if (character is not int me || Cm.Get(me) is not { } self || !CanJoin(self)) return null; // Ponytail on #387: a leader who cannot go offers nothing
        var here = S.MyCharacters.Where(c => c.Id != me && Cm.LocationOf(c) == home && CanJoin(c)).Select(c => c.Id).ToList();
        var all = here.Append(me).ToList();
        if (Mm.TrainerOf(all) is not { } t) return null;
        var students = Mm.StudentsOf(all, t).Select(c => c.Id).ToList();
        if (students.Count == 0) return null;
        if (t.Id == me) return students;
        return students.Contains(me) ? new List<int> { t.Id } : null;
    }

    /// <summary>Close the Mission window without sending (its ×, or Esc).</summary>
    void ClosePlanner()
    {
        if (MissionWin() is { } w) CloseMgmt(w);   // CloseMgmt forgets the plan
        else { if (_pickMission) CancelMove(); _plan = null; }
        _panelDirty = true; _panelTimer = 0;
    }

    MgWin MissionWin() => _mgWins.FirstOrDefault(w => w.Kind == MgKind.Mission);

    StartMissionOrder PlanOrder(MissionKind kind, string target, int? targetChar) =>
        new(0, Me, kind, _plan.Chars.ToList(), _plan.Sfs.ToList(), _plan.Decoys.ToList(), GameSession.SystemFor(kind, target, targetChar), targetChar);

    // Target-stage reasons: everything before the target passed, so the team can do this kind somewhere.
    static bool TargetStage(string reason) => reason is null or MissionReject.BadTarget or MissionReject.NoHarvester or Praedra.Core.Clock.RejectReason.Unreachable
        or Praedra.Core.Clock.RejectReason.NoMatchingYard or Praedra.Core.Clock.RejectReason.NothingToResearch;

    /// <summary>Why this team cannot do the kind (plain words, naming the member), or null when it can (the target is picked next).</summary>
    string KindRefusal(MissionKind k)
    {
        // the merged uprising mission can go when either of its kinds can (rule: m5-missions §Merged uprising mission)
        if (MergedUprising && k == MissionKind.InciteUprising && KindRefusalOf(MissionKind.SubdueUprising) == null) return null;
        return KindRefusalOf(k);
    }

    string KindRefusalOf(MissionKind k)
    {
        if (S.KindBlockedReason(k) is string blocked) return blocked;
        // rule: m5-missions §Targets (Rescue: a character of the side held prisoner): said before the team, as the wireframe's list does
        if (k == MissionKind.Rescue && !S.MyCharacters.Any(c => c.Status == CharacterStatus.Captured)) return "none of your leaders is a prisoner";
        if (k == MissionKind.Rescue && !S.MyCharacters.Any(c => c.Status == CharacterStatus.Captured && Cm.LocationOf(c) != null)) return "your prisoners are under way: no team can reach them";
        if (_plan.Chars.Count + _plan.Sfs.Count == 0) return "pick at least one team member first";
        if (k == MissionKind.TrainTalent && TrainRefusal() is string train) return train; // who is missing and where (design piece 2)
        var r = Mm.CheckStart(PlanOrder(k, null, null)).Reason;
        if (TargetStage(r)) return null;
        if (r == MissionReject.NotAbleToDo)
        {
            var who = _plan.Chars.Where(id => Cm.Get(id) is { } c && !Mm.CanDo(c, k)).Select(S.CharName).ToList();
            return $"{string.Join(", ", who)} {(who.Count == 1 ? "has" : "have")} no skill for it ({SkillFor(k)})";
        }
        if (r == MissionReject.NotEligibleSpecialForce)
        {
            var rec = Mm.Data.Get(k);
            var who = _plan.Sfs.Where(id => S.Host.Economy.Find(id) is { } o && (S.Host.Troops.Data.SpecialForce(o.Class) is not { } sf || (sf.MissionBit & rec.SpecialForceMask) == 0)).Select(S.SpecialForceName).ToList();
            return $"{string.Join(", ", who)} cannot do this kind of mission";
        }
        if (r == MissionReject.RuleMissing) return "not available yet: the rule book does not cover it";
        return GameSession.WhyMission(r);
    }

    static string SkillFor(MissionKind k) => k switch
    {
        MissionKind.Diplomacy => "needs diplomacy",
        MissionKind.Espionage or MissionKind.Reconnaissance => "needs espionage",
        MissionKind.Sabotage or MissionKind.SpikeTheHarvester or MissionKind.BurnTheBooks => "needs combat and espionage",
        MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination => "needs combat",
        MissionKind.InciteUprising or MissionKind.SubdueUprising or MissionKind.Recruitment => "needs leadership",
        MissionKind.ShipResearch => "needs ship design",
        MissionKind.FacilityResearch => "needs facility design",
        MissionKind.TroopResearch => "needs troop training",
        MissionKind.TrainTalent => "needs a teacher",
        _ => "needs a skill",
    };

    /// <summary>
    /// The Abduction or Assassination target list: every enemy leader your side has seen, where and when it last saw them; a key leader says its
    /// per-try cap and when it cannot be reached. rule: m5-missions §Targets (Where a leader target is sought), §6a (key targets); m5-fog-and-hq §F1 group D.
    /// </summary>
    void LeaderTargets(MissionPlan p, MissionKind k)
    {
        bool kill = k == MissionKind.Assassination;
        var mp = Mm.Params;
        var seen = S.SeenEnemyLeaders();
        if (seen.Count == 0) { Line("You have not seen any enemy leader. A successful Espionage mission shows the leaders on that world.", Dim); return; }
        foreach (var (id, sys, day) in seen)
        {
            int cid = id; string at = sys;
            string cap = S.KeyCap(k, id) is int c ? $" - at most {c}% a try" : "";
            string when = S.InboundReachDay(id, sys) == day ? $"heading to {sys}, arrives day {day}" : $"seen at {sys}, day {day}"; // §N6d
            var b = Act($"{(p.TargetChar == id ? "> " : "")}{(kill ? "Assassinate" : "Abduct")} {S.CharName(id)} ({when}){cap}",
                () => { p.TargetChar = cid; p.Target = at; PlanChanged(); },
                S.KeyCap(k, id) is int c2
                    ? $"A key leader: each try succeeds at most {c2}% of the time, and never while they ride a fleet, or stand at their capital while its garrison is full enough to keep it calm (fighters based there count half a regiment each, adding at most half of what the regiments give, and nothing alone)."
                      // rule: m5-missions §6a.4: a success kills only with a member of combat and espionage both at least the minimum, else it injures
                      + (kill ? $" A success kills them only if someone on your team has combat {mp.KeyTeamMinCombat} and espionage {mp.KeyTeamMinEspionage} or more ({mp.KeyKidnapPercent}% of those take them prisoner instead); otherwise it can only injure them, and the better their combat, the more often it does nothing." : "")
                    // QA-164: a Kill turned into Injure is the Hurt roll on their own combat, max(1, 100 - combat)% (m5-characters-and-talent §Capture 1)
                    : kill && S.AssassinationOnlyInjures(id)
                        ? (S.CannotDie(id) ? "The team goes to where you last saw them. This leader never dies: a success can only injure them, and the better their combat, the more often it does nothing."
                            : "The team goes to where you last saw them. A great leader of the other side: a success never kills them; it can only injure them, and the better their combat, the more often it does nothing.")
                        : "The team goes to where you last saw them.");
            if (p.TargetChar == id) b.AddThemeColorOverride("font_color", Pending);
        }
    }

    /// <summary>The arrival day of the leader the team would lie in wait for, when it lands before him within AmbushWaitMaxDays; else null. rule: m5-missions §Targets (Lying in wait).</summary>
    int? Wait(MissionKind k, MissionPlan p, int landing) =>
        k is MissionKind.Abduction or MissionKind.Assassination && p.TargetChar is int tc && p.Target is string t && S.InboundReachDay(tc, t) is int r
            && Mm.Params.AmbushWaitMaxDays > 0 && r > landing && r - landing <= Mm.Params.AmbushWaitMaxDays ? r : null;

    string NotJoinReason(CharacterRecord c)
    {
        if (c.Status != CharacterStatus.Free) return GameSession.StatusWords(c);
        if (S.MissionOf(c.Id) != null) return "already on a mission";
        if (S.PendingMissionOf(c.Id) != null) return "already ordered on a mission";
        if (c.AttachedFleet != 0) return "aboard a fleet (detach first)";
        if (S.SystemPostOf(c) != null) return "system General here (release the post first)";
        if (c.Transit != null) return "about to travel";
        return "busy";
    }

    void ChooseKind(MissionKind k)
    {
        if (_plan == null) return;
        if (_plan.Kind != k)
        {
            if (_pickMission) CancelMove();
            bool wasTraining = _plan.Kind == MissionKind.TrainTalent, wasLeader = _plan.TargetChar != null;
            _plan.Kind = k; _plan.TargetChar = null;
            // a system target carries over from one type to the next (the window then says if it won't do); a leader target or Train Talent's own planet don't
            if (k is MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination || wasTraining || wasLeader) _plan.Target = null;
            if (k == MissionKind.TrainTalent)
            {
                // Train Talent trains where the team stands: the partners here are ticked too (the trainer for a student, the students for a trainer)
                _plan.Target = _plan.Home;
                foreach (var id in _plan.Chars.ToList().SelectMany(id => TrainPartners(_plan.Home, id) ?? new List<int>()).Distinct().ToList()) _plan.Chars.Add(id);
            }
        }
        PlanChanged();
    }

    void StartMissionPick()
    {
        if (_plan?.Kind == null) return;
        _pickMission = true; _moveFleet = -1; _moveHq = false; _moveChar = -1;
        _pickDest = null; _moveFighters = null;   // a yard's Destination pick or a squadron move left open must not steer this pick (Ponytail on #658)
        _view.PickMode = true;
        _mgLayer.Visible = true;   // only a fleet's move sets the windows aside (Ponytail on #348)
        _moveBanner = $"{GameSession.KindWords(_plan.Kind.Value, Me, MergedUprising)}: click the target system (Esc cancels)";
        PlanChanged();
        RefreshTop();
    }

    void UpdateMissionPreview()
    {
        if (_plan?.Kind is not MissionKind k) { CancelMove(); return; }
        int h = _view.Hovered;
        string kw = GameSession.KindWords(k, Me, MergedUprising);
        if (h < 0) { _view.PathPreview = null; _moveBanner = $"{kw}: click the target system (Esc cancels)"; RefreshTop(); return; }
        string to = G.Systems[h].Name;
        var chk = Mm.CheckStart(PlanOrder(SendKind(k, to), to, null));
        if (chk.Reason != null) { _view.PathPreview = null; _moveBanner = $"{kw} on {to}: {GameSession.WhyMission(chk.Reason)}."; }
        else
        {
            _view.PathPreview = chk.Path.Select(n => G.TryFindSystem(n, out int i) ? i : -1).Where(i => i >= 0).ToList();
            _view.PathColor = new Color(0.8f, 0.6f, 1f, 0.95f);
            _moveBanner = chk.Ticks == 0 ? $"{kw} on {to}: the team is already there. Click to choose." : $"{kw} on {to}: {chk.Ticks} days, arrives day {chk.ArrivalDay}. Click to choose.";
        }
        RefreshTop();
    }

    void OnMissionPicked(int idx)
    {
        if (_plan?.Kind is not MissionKind k) { CancelMove(); return; }
        string to = G.Systems[idx].Name;
        var chk = Mm.CheckStart(PlanOrder(SendKind(k, to), to, null));
        if (chk.Reason != null) { Toast($"{GameSession.KindWords(k, Me, MergedUprising)} on {to}: {GameSession.WhyMission(chk.Reason)}."); return; }
        _plan.Target = to; _plan.TargetChar = null;
        CancelMove();
        PlanChanged();
    }

    void ConfirmMission()
    {
        var p = _plan;
        if (p?.Kind is not MissionKind k || p.Target == null) return;
        k = SendKind(k, p.Target); // the merged uprising mission sends Incite or Subdue, as the target says
        var chk = Mm.CheckStart(PlanOrder(k, p.Target, p.TargetChar));
        if (chk.Reason != null) { Toast(GameSession.WhyMission(chk.Reason)); return; }
        S.SubmitMission(k, p.Chars.ToList(), p.Sfs.ToList(), chk.Target, p.TargetChar, p.Home, chk.ArrivalDay, p.Decoys.ToList());
        string team = S.TeamWords(p.Chars, p.Sfs) + (p.Decoys.Count > 0 ? $" ({p.Decoys.Count} decoy{(p.Decoys.Count == 1 ? "" : "s")} ahead)" : "");
        ClosePlanner();
        ShowTab(DrawerTab.Missions);   // the mission under way shows in Sibyl's Missions tab (Paul 2026-12-20: "This goes back to Sybil")
        Sent($"{GameSession.KindWords(k, Me, MergedUprising)} on {chk.Target} by {team}, arrives day {chk.ArrivalDay}", chk.Target);
    }
}
