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
        public string Target;
        public int? TargetChar;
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
        _plan = null; if (_pickMission) CancelMove();
        if (_drawer.Visible && _tab == DrawerTab.Missions) CloseDrawer(); else ShowTab(DrawerTab.Missions);
    }

    void MissionsPanel()
    {
        Lead("Send a team from Leaders, or from the system where it stands.");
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

    void OpenPlanner(string home, int? character = null, int? unit = null)
    {
        _plan = new MissionPlan { Home = home };
        if (character is int c) _plan.Chars.Add(c);
        if (unit is int u) _plan.Sfs.Add(u);
        ShowTab(DrawerTab.Missions);
    }

    /// <summary>The right-click menu of a special force's or a leader's card: one line per mission it can do alone from where it stands. Picking
    /// one opens the planner with it on the team and that kind chosen, then waits for the target click on the map, where the route and the
    /// arrival day show (Paul 2026-11-19: "a right click option to select the mission type and destination"). Classic's unit windows had it.</summary>
    void MissionMenu(Control card, string home, int? character, int? unit)
    {
        if (home == null) return;
        // worked out at the click: no planner checks on every rebuild, and never stale under a held hover card
        RightClickMenu(card, () => MissionKindsFor(home, character, unit)
            .Select(k => ($"{GameSession.KindWords(k, Me, MergedUprising)}...", (Action)(() => QuickMission(home, character, unit, k)))).ToArray());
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

    /// <summary>The kinds the planner would open for a team of just this one at <paramref name="home"/> (same filter and checks as the planner).</summary>
    List<MissionKind> MissionKindsFor(string home, int? character, int? unit)
    {
        var keep = _plan;
        _plan = new MissionPlan { Home = home };
        if (character is int c) _plan.Chars.Add(c);
        if (unit is int u) _plan.Sfs.Add(u);
        try
        {
            return OfferedKinds.Where(k => !FoldedKind(k) && Mm.Data.TryGet(k, out var rec) && !rec.Hidden && rec.AvailableTo(Me)
                && (k != MissionKind.BurnTheBooks || S.BooksOffered) && (KindRefusal(k) == null || (k == MissionKind.TrainTalent && TrainPartners(home, character) != null))).ToList();
        }
        finally { _plan = keep; }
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

    void QuickMission(string home, int? character, int? unit, MissionKind k)
    {
        if (_pickMission) CancelMove();
        CloseSectorView();
        if (k == MissionKind.TrainTalent)
        {
            // Train Talent trains where the team stands: tick the partners, target this planet, no map pick
            OpenPlanner(home, character, unit);
            foreach (var id in TrainPartners(home, character) ?? new List<int>()) _plan.Chars.Add(id);
            ChooseKind(k);
            _plan.Target = home;
            return;
        }
        OpenPlanner(home, character, unit);
        ChooseKind(k);
        if (k is not (MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination)) StartMissionPick();   // these pick a leader in the planner, not a system
    }

    void ClosePlanner()
    {
        if (_pickMission) CancelMove();
        _plan = null;
        _panelDirty = true; _panelTimer = 0;
    }

    StartMissionOrder PlanOrder(MissionKind kind, string target, int? targetChar) =>
        new(0, Me, kind, _plan.Chars.ToList(), _plan.Sfs.ToList(), new List<int>(), GameSession.SystemFor(kind, target, targetChar), targetChar);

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
        _ => "needs a skill",
    };

    void MissionPlanner()
    {
        var p = _plan;
        string home = p.Home;
        Title($"Send a mission from {home}", null);
        Note(MissionAdvice);

        // ---- 1. team: own characters and special forces at the home system
        Heading("1. Team (all at " + home + ")");
        // drop members who are no longer here or free (a day may have passed)
        p.Chars.RemoveWhere(id => Cm.Get(id) is not { } c || c.System != home || !CanJoin(c));
        var aboardHere = MySpecialForcesAboardAt(home);
        p.Sfs.RemoveWhere(id => S.Host.Economy.Find(id) is not { } o || !SfReady(o) || !(o.AboardShip == 0 ? o.System == home : aboardHere.Any(x => x.Sf.Id == id)));
        var here = S.MyCharacters.Where(c => c.Status != CharacterStatus.Dead && Cm.LocationOf(c) == home).ToList();
        foreach (var c in here)
        {
            string n = S.CharName(c.Id);
            string skills = $"diplomacy {Cm.EffectiveSkill(c, Skill.Diplomacy)}, espionage {Cm.EffectiveSkill(c, Skill.Espionage)}, combat {Cm.EffectiveSkill(c, Skill.Combat)}, leadership {Cm.EffectiveSkill(c, Skill.Leadership)}";
            if (CanJoin(c)) TeamBox($"{n}  ({skills})", p.Chars, c.Id);
            else Line($"{n} cannot go: {NotJoinReason(c)}", Dim, 13);
        }
        foreach (var o in MySpecialForcesAt(home))
        {
            if (SfReady(o)) TeamBox($"{S.SpecialForceName(o.Id)}  ({SpecialForceSkills(o)})", p.Sfs, o.Id);
            else Line($"{S.SpecialForceName(o.Id)} cannot go: {SpecialForceState(o)}", Dim, 13);
        }
        foreach (var (o, fl) in aboardHere)   // aboard your fleets here (m5-missions §Spying from orbit 1)
        {
            if (SfReady(o)) TeamBox($"{S.SpecialForceName(o.Id)}, aboard {S.NameOf(fl)}  ({SpecialForceSkills(o)})", p.Sfs, o.Id);
            else Line($"{S.SpecialForceName(o.Id)}, aboard {S.NameOf(fl)}, cannot go: {SpecialForceState(o)}", Dim, 13);
        }
        if (here.Count == 0 && MySpecialForcesAt(home).Count == 0 && aboardHere.Count == 0) Line("None of your characters or special forces is here.", Dim);

        // ---- 2. kind: what the core allows this team; the rest greyed with a one-line reason
        Heading("2. Mission");
        foreach (var k in OfferedKinds)
        {
            if (!Mm.Data.TryGet(k, out var rec) || rec.Hidden || !rec.AvailableTo(Me)) continue; // other side's kinds are not shown
            if (FoldedKind(k)) continue; // rule: m5-missions §Merged uprising mission: one entry
            if (k == MissionKind.BurnTheBooks && !S.BooksOffered) continue; // rule: m5-missions §6b: once burned (or switched off) the planner hides it
            var kk = k;
            string why = KindRefusal(k);
            bool chosen = p.Kind == k;
            var b = Act($"{(chosen ? "> " : "")}{GameSession.KindWords(k, Me, MergedUprising)}{(why != null ? " - " + why : "")}", () => ChooseKind(kk), GameSession.KindHelp(k, Me, MergedUprising, S.Fog.Params), why != null);
            if (chosen) b.AddThemeColorOverride("font_color", Pending);
        }
        if (p.Kind is MissionKind kind && KindRefusal(kind) != null) { p.Kind = null; p.Target = null; p.TargetChar = null; }

        // ---- 3. target
        if (p.Kind is not MissionKind sel) { CloseRow(); return; }
        if (sel == MissionKind.TrainTalent) { TrainingStep(p); CloseRow(); return; } // no map pick: the team trains where it stands
        Heading("3. Target");
        Line(GameSession.KindHelp(sel, Me, MergedUprising, S.Fog.Params), Dim, 13);
        if (sel == MissionKind.SpikeTheHarvester) Line(S.EnemyHarvesterNote, Dim, 13); // rule: m5-harvester §5
        if (sel == MissionKind.BurnTheBooks) Line("The target is Charter.", Dim, 13); // rule: m5-missions §6b Target
        if (sel == MissionKind.Rescue)
        {
            var prisoners = S.MyCharacters.Where(c => c.Status == CharacterStatus.Captured && c.HeldAt != null).ToList();
            if (prisoners.Count == 0) Line("None of your characters is a prisoner.", Dim);
            foreach (var c in prisoners)
            {
                var cc = c;
                Act($"Rescue {S.CharName(c.Id)} (held at {c.HeldAt})", () => { p.TargetChar = cc.Id; p.Target = cc.HeldAt; _panelDirty = true; _panelTimer = 0; });
            }
        }
        else if (sel is MissionKind.Abduction or MissionKind.Assassination) LeaderTargets(p, sel);
        else Act(_pickMission ? "Cancel target pick" : p.Target == null ? "Pick the target system..." : $"Change the target ({p.Target})...", () => { if (_pickMission) CancelMove(); else StartMissionPick(); },
            "Then click a system on the map. The route and the arrival day show before you choose.");

        if (p.Target != null)
        {
            var chk = Mm.CheckStart(PlanOrder(SendKind(sel, p.Target), p.Target, p.TargetChar));
            var rec = Mm.Data.Get(SendKind(sel, p.Target));
            if (chk.Reason != null) Line($"{p.Target}: {GameSession.WhyMission(chk.Reason)}.", Bad);
            else
            {
                Line(chk.Ticks == 0 ? $"Target: {chk.Target}. The team is already there and starts at once."
                    : $"Target: {chk.Target}. {chk.Ticks} days on the way, arrives day {chk.ArrivalDay}.", Good);
                // rule: m5-missions §Targets (Lying in wait): a team that lands before the leader it waits for counts from his arrival day
                int from = Wait(sel, p, chk.ArrivalDay) is int r ? r : chk.ArrivalDay;
                Line($"First result between day {from + rec.TimerMin} and day {from + rec.TimerMin + rec.TimerSpread}{(rec.Repeats ? "; then it keeps working until you cancel it" : "")}." +
                     (rec.Foilable ? " Enemy units at the target may catch the team." : ""), Dim, 13);
                // a team of special forces aboard one fleet (m5-missions §Spying from orbit 2, 3; Paul 2026-11-27, "Half chance")
                if (OrbitFleet(p) is { } of)
                    Line(chk.Target == of.At ? $"From orbit: the team works from {S.NameOf(of)} and never lands. Each guard's chance to spot it is halved while {S.NameOf(of)} stays over {of.At}."
                        : $"The team sets out from {S.NameOf(of)} and comes back to it, or to your nearest system if {S.NameOf(of)} is gone or full.", Good, 13);
            }
            if (chk.Reason == null && sel is MissionKind.Abduction or MissionKind.Assassination && p.TargetChar is int tc)
            {
                int max = Mm.Params.AmbushWaitMaxDays;
                if (S.InboundReachDay(tc, chk.Target) is int reach && reach > chk.ArrivalDay)
                    Line(Wait(sel, p, chk.ArrivalDay) != null
                        ? $"Spies saw {S.CharName(tc)} heading here, arriving day {reach}. The team lands day {chk.ArrivalDay} and lies in wait for them."
                        : $"Spies saw {S.CharName(tc)} heading here, arriving day {reach}. The team would land day {chk.ArrivalDay}, more than {max} days before them, and come home empty-handed.",
                        Wait(sel, p, chk.ArrivalDay) != null ? Good : Bad, 13);
                else Line($"You last saw {S.CharName(tc)} there. If they have left by the time the team lands, it comes home empty-handed.", Dim, 13);
            }
            Add(new Control { CustomMinimumSize = new Vector2(0, 4) });
            Act($"Send: {GameSession.KindWords(sel, Me, MergedUprising)} on {p.Target}", ConfirmMission, "Starts as soon as the clock moves. The core judges the order then; a refusal comes back in Logs (E).", chk.Reason != null);
        }
        CloseRow();
    }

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
                () => { p.TargetChar = cid; p.Target = at; _panelDirty = true; _panelTimer = 0; },
                S.KeyCap(k, id) is int c2
                    ? $"A key leader: each try succeeds at most {c2}% of the time, and never while they ride a fleet, or stand at their capital while its garrison is full enough to keep it calm (fighters based there count half a regiment each, adding at most half of what the regiments give, and nothing alone)."
                      // rule: m5-missions §6a.4: a success kills only with a member of combat and espionage both at least the minimum, else it injures
                      + (kill ? $" A success kills them only if someone on your team has combat {mp.KeyTeamMinCombat} and espionage {mp.KeyTeamMinEspionage} or more ({mp.KeyKidnapPercent}% of those take them prisoner instead); otherwise it only injures them." : "")
                    : kill && S.AssassinationOnlyInjures(id)
                        ? "The team goes to where you last saw them. A great leader of the other side: a success only injures them, it does not kill."
                        : "The team goes to where you last saw them.");
            if (p.TargetChar == id) b.AddThemeColorOverride("font_color", Pending);
        }
    }

    /// <summary>The arrival day of the leader the team would lie in wait for, when it lands before him within AmbushWaitMaxDays; else null. rule: m5-missions §Targets (Lying in wait).</summary>
    int? Wait(MissionKind k, MissionPlan p, int landing) =>
        k is MissionKind.Abduction or MissionKind.Assassination && p.TargetChar is int tc && p.Target is string t && S.InboundReachDay(tc, t) is int r
            && Mm.Params.AmbushWaitMaxDays > 0 && r > landing && r - landing <= Mm.Params.AmbushWaitMaxDays ? r : null;

    void CloseRow()
    {
        Add(new Control { CustomMinimumSize = new Vector2(0, 6) });
        Act("Close without sending", ClosePlanner, "Esc");
    }

    void TeamBox(string text, SortedSet<int> set, int id)
    {
        var cb = new CheckBox { Text = text, ButtonPressed = set.Contains(id), FocusMode = FocusModeEnum.None, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cb.AddThemeFontSizeOverride("font_size", 13);
        cb.Toggled += on => { if (on) set.Add(id); else set.Remove(id); _panelDirty = true; _panelTimer = 0; };
        Add(Ui.HoverTick(cb));
    }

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
        if (_plan.Kind != k) { _plan.Kind = k; _plan.TargetChar = null; if (k is MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination) _plan.Target = null; if (k == MissionKind.TrainTalent) _plan.Target ??= _plan.Home; }
        _panelDirty = true; _panelTimer = 0;
    }

    void StartMissionPick()
    {
        if (_plan?.Kind == null) return;
        _pickMission = true; _moveFleet = -1; _moveHq = false; _moveChar = -1;
        _view.PickMode = true;
        _mgLayer.Visible = true;   // only a fleet's move sets the windows aside (Ponytail on #348)
        _moveBanner = $"{GameSession.KindWords(_plan.Kind.Value, Me, MergedUprising)}: click the target system (Esc cancels)";
        _panelDirty = true; _panelTimer = 0;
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
    }

    void ConfirmMission()
    {
        var p = _plan;
        if (p?.Kind is not MissionKind k || p.Target == null) return;
        k = SendKind(k, p.Target); // the merged uprising mission sends Incite or Subdue, as the target says
        var chk = Mm.CheckStart(PlanOrder(k, p.Target, p.TargetChar));
        if (chk.Reason != null) { Toast(GameSession.WhyMission(chk.Reason)); return; }
        S.SubmitMission(k, p.Chars.ToList(), p.Sfs.ToList(), chk.Target, p.TargetChar, p.Home, chk.ArrivalDay);
        string team = S.TeamWords(p.Chars, p.Sfs);
        _plan = null;
        ShowTab(DrawerTab.Missions);
        Sent($"{GameSession.KindWords(k, Me, MergedUprising)} on {chk.Target} by {team}, arrives day {chk.ArrivalDay}", chk.Target);
    }
}
