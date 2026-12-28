using System;
using System.Linq;
using Godot;
using Praedra.Core.Characters;
using Praedra.Core.Missions;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Playtest of the mission screens (rule: m5-missions): the Missions list (button and key M), a kind refused with a plain reason, Diplomacy on a
/// neutral system with its outcome message within the expected days, Espionage with its result, and cancelling a mission. The Hand sends an
/// espionage mission. Every action is a click on the real button; the core is only read to choose where to click and to check the result.
/// </summary>
public partial class Main
{
    void PlaytestMissions(GameScreen gs)
    {
        var s = gs.S; var me = s.Player; var mm = s.Missions; var cm = s.Host.Characters; var fm = s.Host.Fleets;
        GD.Print("--- missions");
        gs.View.Select(-1); gs.PlayRefresh();

        // every rejection code of the mission orders has words
        var codes = typeof(MissionReject).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()).ToList();
        Expect(codes.Count >= 16 && codes.All(c => GameSession.WhyMission(c) != c), $"every mission rejection code ({codes.Count}) has plain words");

        // ---------------------------------------------------------------- the Missions list: button and key M
        Expect(gs.Click("Missions") && gs.MissionsOpen, "click Missions in the top bar");
        gs.PlayRefresh();
        // the tab's name is in the strip now (Sibyl's window, Paul 2026-11-24); its first line says how to send a team
        Expect(gs.TabName == "Missions" && gs.PanelText().Contains("right-click a leader") && gs.PanelText().Contains("No mission under way") && gs.PanelText().Contains("Espionage"), "the Missions list opens, empty, with the advice line");
        gs.PressKey(Key.M); gs.PlayRefresh();
        Expect(!gs.MissionsOpen, "key M closes it");

        // the Hand calls Diplomacy "Outreach", sponsored by Alma (Paul 2026-11-26); the Collective keeps "Diplomacy"
        string dw = GameSession.KindWords(MissionKind.Diplomacy, me, s.MergedUprising);
        Expect(dw == (me == Side.Hand ? "Outreach" : "Diplomacy") && GameSession.KindHelp(MissionKind.Diplomacy, me, s.MergedUprising).Contains("Alma") == (me == Side.Hand),
            $"the Diplomacy mission is called {dw} for the {me}: " + GameSession.KindHelp(MissionKind.Diplomacy, me, s.MergedUprising));
        if (me == Side.Hand && s.MyCharacters.Where(Free).OrderBy(c => c.Id).FirstOrDefault() is { } hc)
        {
            string open = $"Send {s.CharName(hc.Id)} on a mission...";
            if (!gs.Has(open)) { gs.ClickViaMenu("Leaders"); gs.PlayRefresh(); }
            Expect(gs.Click(open) && gs.PlannerOpen, $"click '{open}': the Mission window opens");
            gs.PlayRefresh();
            Expect(!gs.PanelText().Contains("1. Team") && gs.MissionText().Contains("MISSION TYPE"), "the planner is the Mission window now, not Sibyl's panel (Paul 2026-12-20)");
            var kinds = gs.MissionTypes().Select(t => t.Name).ToList();
            Expect(kinds.Any(x => x.StartsWith("Outreach", StringComparison.Ordinal)) && !kinds.Any(x => x.StartsWith("Diplomacy", StringComparison.Ordinal)),
                "the Hand's planner offers Outreach, not Diplomacy: " + string.Join(" | ", kinds.Where(x => x.StartsWith("Outreach") || x.StartsWith("Diplomacy"))));
            // one uprising mission, "Awareness campaign", in place of Incite and Subdue (Paul 2026-12-04; m5-missions §Merged uprising mission)
            Expect(s.MergedUprising && kinds.Count(x => x.StartsWith("Awareness campaign", StringComparison.Ordinal)) == 1
                    && !kinds.Any(x => x.StartsWith("Incite", StringComparison.OrdinalIgnoreCase) || x.StartsWith("Subdue", StringComparison.OrdinalIgnoreCase)),
                "the Hand's planner offers one Awareness campaign, no Incite or Subdue: " + string.Join(" | ", kinds.Where(x => x.StartsWith("Awareness") || x.StartsWith("Incite") || x.StartsWith("Subdue"))));
            // every type in the list has a one-line explanation and the skill it needs (Paul 2026-12-20)
            Expect(gs.MissionTypes().All(t => !string.IsNullOrEmpty(t.Said) && t.Said.Length <= 90), "every type has a short line or a reason: "
                + string.Join(" | ", gs.MissionTypes().Where(t => string.IsNullOrEmpty(t.Said) || t.Said.Length > 90).Select(t => $"{t.Name}: {t.Said}")));
            Expect(gs.Click("Close Mission") && !gs.PlannerOpen, "the window's × closes it without sending"); gs.View.Select(-1); gs.PlayRefresh();
        }
        // the merged mission's name by side, and at an enemy world it is Incite (rule: m5-missions §Merged uprising mission)
        Expect(GameSession.KindWords(MissionKind.InciteUprising, me, s.MergedUprising) == (me == Side.Hand ? "Awareness campaign" : "Word of mouth")
                && GameSession.KindWords(MissionKind.SubdueUprising, me, s.MergedUprising) == GameSession.KindWords(MissionKind.InciteUprising, me, s.MergedUprising),
            $"the {me}'s uprising mission is called {GameSession.KindWords(MissionKind.InciteUprising, me, s.MergedUprising)}");
        if (s.Game.State.SystemOwners.Where(kv => kv.Value != me).Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault(n => !s.Host.Economy.IsDestroyed(n)) is string enemyWorld)
            Expect(s.Missions.UprisingKindFor(me, enemyWorld) == MissionKind.InciteUprising, $"the uprising mission at the enemy world {enemyWorld} is Incite");

        // Abduction goes after the enemy leaders your side has seen; so does Assassination, for the Hand only (m5-missions §Targets, Where a
        // leader target is sought; Paul 2026-11-27, card "Spies plus Abduction"; Paul 2026-11-28 "I want the hand to be able to assassinate a target", the Collective "No")
        var seenLeaders = s.SeenEnemyLeaders();
        string ab = s.KindBlockedReason(MissionKind.Abduction);
        Expect(seenLeaders.Count == 0 ? ab != null && ab.Contains("Espionage") : ab == null,
            $"Abduction is {(ab == null ? "open" : "shut: " + ab)} with {seenLeaders.Count} enemy leaders seen");
        string asn = s.KindBlockedReason(MissionKind.Assassination);
        bool asnSide = s.Missions.Data.Get(MissionKind.Assassination).AvailableTo(me);
        Expect(asnSide == (me == Side.Hand), $"Assassination is the Hand's only ({me}: {(asnSide ? "has it" : "not offered")})");
        if (asnSide)
            Expect(seenLeaders.Count == 0 ? asn != null && asn.Contains("Espionage") : asn == null,
                $"Assassination is {(asn == null ? "open" : "shut: " + asn)} with {seenLeaders.Count} enemy leaders seen");
        // Ledger and Midwife are key targets of Assassination only, at most 4% a try, so a success can kill them (Paul 2026-11-28, card "Kill, but
        // hard"); no other major of the other side is left that a success only injures; their Abduction stays uncapped (m5-missions §6a). The
        // only leaders a success merely injures are those who cannot die (Pip Okkel, Paul 2026-12-21; m5-characters-and-talent §Capture 3)
        if (asnSide)
        {
            var injureOnly = s.Host.Characters.Data.All.Where(c => c.Side != me && s.AssassinationOnlyInjures(c.Id)).Select(c => s.CharName(c.Id)).ToList();
            var deathless = s.Host.Characters.Data.All.Where(c => c.Side != me && c.CannotDie).Select(c => s.CharName(c.Id)).ToList();
            Expect(s.KeyCap(MissionKind.Assassination, 577) == 4 && s.KeyCap(MissionKind.Assassination, 579) == 4 && s.KeyCap(MissionKind.Abduction, 577) == null
                && injureOnly.SequenceEqual(deathless), $"Ledger and Midwife: Assassination capped at 4%, Abduction uncapped; leaders only injured: {(injureOnly.Count == 0 ? "none" : string.Join(", ", injureOnly))} (cannot die: {string.Join(", ", deathless)})");
        }
        // the Hand's planner lists the leaders seen as Assassination targets and lets the order through (Paul 2026-11-28)
        if (asnSide && asn == null && s.MyCharacters.Where(Free).Where(c => cm.EffectiveSkill(c, Praedra.Core.Characters.Skill.Combat) > 0).OrderBy(c => c.Id).FirstOrDefault() is { } ac)
        {
            string open = $"Send {s.CharName(ac.Id)} on a mission...";
            if (!gs.Has(open)) { gs.ClickViaMenu("Leaders"); gs.PlayRefresh(); }
            Expect(gs.Click(open) && gs.PlannerOpen, $"click '{open}'");
            gs.PlayRefresh();
            Expect(gs.MissionTypes().Any(t => t.Name == "Assassination" && t.Can) && gs.ChooseMissionType("Assassination"), "choose Assassination");
            gs.PlayRefresh();
            var (tid, tsys, _) = seenLeaders[0];
            string pick = gs.ButtonTexts().FirstOrDefault(t => t.StartsWith($"Assassinate {s.CharName(tid)} (", StringComparison.Ordinal));
            Expect(pick != null && gs.Click(pick), $"the target list offers Assassinate {s.CharName(tid)}: " + string.Join(" | ", gs.ButtonTexts().Where(t => t.StartsWith("Assassinate"))));
            gs.PlayRefresh();
            Expect(gs.Enabled($"Send: Assassination on {tsys}"), $"the planner offers Send: Assassination on {tsys}: " + gs.MissionText().Replace("\n", " / "));
            gs.Click("Close Mission"); gs.View.Select(-1); gs.PlayRefresh();
        }

        // a leader held aboard an enemy fleet (that is where a leader taken in a battle is): the red line, the list of types and the list of targets say the
        // same, that a team can go while the fleet stands at a world and cannot while it is under way. rule: m5-missions §Targets (Rescue, prisoner aboard a fleet, QA-7)
        void RescueFromAFleet()
        {
            var two = s.MyCharacters.Where(Free).Where(c => cm.EffectiveSkill(c, Praedra.Core.Characters.Skill.Combat) > 0).OrderBy(c => c.Id).Take(2).ToList();
            var prison = s.Game.State.Fleets.Values.Where(f => f.At != null).OrderBy(f => f.Side == me).ThenBy(f => f.Id).FirstOrDefault(); // with all of theirs under way one of yours plays the prison: only its place counts here
            Expect(two.Count == 2 && prison != null, $"two free leaders ({two.Count}) and a fleet at a world"); if (two.Count < 2 || prison == null) return;
            var (goes, held) = (two[0], two[1]); string name = s.CharName(held.Id), stood = held.System, key = s.Host.Victory.Keys.Any(k => k.Standard && k.Side != me && k.Character == held.Id) ? $"key-{held.Id}" : $"prisoner-{held.Id}";
            held.Status = CharacterStatus.Captured; held.Captor = s.Enemy; held.HeldAboard = prison.Id; held.System = null; gs.PlayRefresh();
            Expect(gs.AttentionTitles.Contains($"{name} is a prisoner aboard an enemy fleet at {prison.At}") && gs.AttentionWhy(key).Contains("Send a team on a Rescue mission"), "the red line says where the leader is held, and what to do: " + string.Join(" | ", gs.AttentionTitles) + " / " + gs.AttentionWhy(key));
            string open = $"Send {s.CharName(goes.Id)} on a mission...";
            if (!gs.Has(open)) { gs.ClickViaMenu("Leaders"); gs.PlayRefresh(); }
            Expect(gs.Click(open) && gs.PlannerOpen, $"click '{open}'"); gs.PlayRefresh();
            Expect(gs.MissionTypes().Any(t => t.Name == "Rescue" && t.Can) && gs.ChooseMissionType("Rescue"), "Rescue can be chosen: " + string.Join(" | ", gs.MissionTypes().Where(t => t.Name == "Rescue"))); gs.PlayRefresh();
            string pick = $"Rescue {name} (held aboard an enemy fleet at {prison.At}, which may move on)";
            Expect(gs.Click(pick), $"the target list offers it: " + string.Join(" | ", gs.ButtonTexts().Where(t => t.StartsWith("Rescue", StringComparison.Ordinal)))); gs.PlayRefresh();
            Expect(gs.Enabled($"Send: Rescue on {prison.At}"), $"the planner offers Send: Rescue on {prison.At}: " + gs.MissionText().Replace("\n", " / "));
            held.HeldAboard = -1; gs.PlayRefresh(); // a fleet that stands nowhere
            Expect(gs.AttentionTitles.Contains($"{name} is a prisoner aboard an enemy fleet on its way") && gs.AttentionWhy(key).Contains("No team can reach this leader"), "under way: the red line sends nobody: " + gs.AttentionWhy(key));
            Expect(gs.MissionTypes().Any(t => t.Name == "Rescue" && !t.Can && t.Said.Contains("under way")), "and so does the list of types: " + string.Join(" | ", gs.MissionTypes().Where(t => t.Name == "Rescue")));
            held.Status = CharacterStatus.Free; held.Captor = null; held.HeldAboard = 0; held.System = stood;
            gs.Click("Close Mission"); gs.View.Select(-1); gs.PlayRefresh();
        }

        bool Free(CharacterRecord c) => cm.IsAvailable(c) && c.Transit == null && c.System != null;
        int Ticks(string a, string b) => fm.FindPath(a, b, 100) is { Ok: true } p ? p.TotalTicks : int.MaxValue;

        PlaytestTrainTalent(gs);
        RescueFromAFleet();

        if (me == Side.Collective)
        {
            // ---------------------------------------------------------------- Mae Abara: a refused kind, then Diplomacy on a neutral system
            var mon = cm.Get(576);
            Expect(mon != null && Free(mon), "Mae Abara is free to go on a mission");
            if (mon == null || !Free(mon)) return;
            string neutral = gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == null && s.Picture(n)?.Owner != null
                    && mm.CheckStart(new StartMissionOrder(0, me, MissionKind.Diplomacy, new() { mon.Id }, new(), new(), n)).Reason == null)
                .OrderBy(n => Ticks(mon.System, n)).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
            Expect(neutral != null, "a known neutral system is in reach for Diplomacy");
            if (neutral == null) return;
            GD.Print($"  Mae Abara at {mon.System}: diplomacy on {neutral}");
            int dipId = SendThroughPlanner(gs, "Send Mae Abara on a mission...", null, MissionKind.Diplomacy, neutral, checkRefusedKind: true);
            if (dipId < 0) return;
            var dip = mm.Get(dipId);
            var rec = mm.Data.Get(MissionKind.Diplomacy);
            if (dip.Phase == MissionPhase.Outbound)
            {
                if (!gs.MissionsOpen) gs.ClickViaMenu("Missions");
                gs.PlayRefresh();
                Expect(gs.PanelText().Contains($"Travelling out to {neutral}, arrives day {dip.ArrivalDay}"), "the Missions list shows the trip out and its arrival day: " + gs.PanelText().Replace("\n", " / "));
                Expect(gs.Has($"Cancel the Diplomacy mission on {neutral}") && !gs.Enabled($"Cancel the Diplomacy mission on {neutral}"), "Cancel is greyed out while the team travels");
                if (gs.WindowOpen) gs.Click("Advisor");
            }
            Expect(OutcomeWithin(gs, "Diplomacy", neutral, dip.ArrivalDay + rec.TimerMin + rec.TimerSpread), $"an outcome message for Diplomacy on {neutral} within the expected days");

            // ---------------------------------------------------------------- cancel a working mission (the neutral one, or Diplomacy on an own system: no defenders there)
            var working = mm.Get(dipId) is { Phase: MissionPhase.Working } w ? w : null;
            if (working == null)
            {
                var ledger = cm.Get(577);
                string own = ledger != null && Free(ledger) ? ledger.System : null;
                if (own != null && s.OwnerOf(own) == me)
                {
                    int id2 = SendThroughPlanner(gs, "Send Ledger on a mission...", null, MissionKind.Diplomacy, own, checkRefusedKind: false);
                    if (id2 >= 0) { RunUntil(gs, () => mm.Get(id2)?.Phase == MissionPhase.Working, 30); working = mm.Get(id2); }
                }
            }
            Expect(working != null, "a mission is working at its target (to cancel it)");
            if (working != null) CancelThroughList(gs, working);

            // ---------------------------------------------------------------- Midwife: Espionage from the system panel
            var midwife = cm.Get(579);
            Expect(midwife != null && Free(midwife), "Midwife is free to go on a mission");
            if (midwife != null && Free(midwife))
            {
                string enemy = s.Game.State.SystemOwners.Where(kv => kv.Value == s.Enemy).Select(kv => kv.Key)
                    .Where(n => Ticks(midwife.System, n) < int.MaxValue).OrderBy(n => Ticks(midwife.System, n)).ThenBy(n => n, StringComparer.Ordinal).First();
                GD.Print($"  Midwife at {midwife.System}: espionage on {enemy}");
                for (int i = 0; i < 5 && gs.AnyModal; i++) gs.PressKey(Key.Escape);   // a report the days opened goes first
                gs.SelectSystem(midwife.System); gs.PlayRefresh();
                Expect(gs.Has($"Send a mission from {midwife.System}..."), "the system panel offers Send a mission from...");
                SpyAndCheck(gs, $"Send a mission from {midwife.System}...", "Midwife", enemy);
            }
            PlaytestSpecialForces(gs, "Listeners");
        }
        else
        {
            // ---------------------------------------------------------------- Hand: Cassia Ravilla (or any free spy) on Espionage
            var spy = s.MyCharacters.Where(c => Free(c) && mm.CanDo(c, MissionKind.Espionage)).OrderBy(c => c.Id == 641 ? 0 : 1).ThenByDescending(c => s.Chars.EffectiveSkill(c, Skill.Espionage)).FirstOrDefault();
            Expect(spy != null, "a free Hand character can spy");
            if (spy == null) return;
            string name = s.CharName(spy.Id);
            string target = s.Game.State.SystemOwners.Where(kv => kv.Value == s.Enemy).Select(kv => kv.Key)
                .Concat(gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == null))
                .Where(n => n != spy.System && Ticks(spy.System, n) < int.MaxValue).OrderBy(n => Ticks(spy.System, n)).ThenBy(n => n, StringComparer.Ordinal).First();
            GD.Print($"  {name} at {spy.System}: espionage on {target}");
            // the leader's card in the system window: right-click lists the missions they can do (Paul 2026-11-19)
            gs.ShotWindow("ground", spy.System); gs.PlayRefresh();
            var lmenu = gs.MenuOf("Leader " + name);
            Expect(lmenu.Contains("Send on a mission..."), $"right-click {name}'s card: Send on a mission... ({string.Join(" | ", lmenu)})");
            Expect(gs.RunMenu("Leader " + name, "Send on a mission...") && gs.PlannerOpen && gs.PlanTeam.Chars.SequenceEqual(new[] { spy.Id }),
                $"it opens the Mission window with {name} ticked");
            gs.Click("Close Mission");
            gs.MgCloseAll(); gs.PlayRefresh();
            gs.ClickViaMenu("Leaders"); gs.PlayRefresh();
            Expect(gs.Has($"Send {name} on a mission..."), $"the Characters list offers Send {name} on a mission...");
            // the result is checked later (FinishMissions), so the rest of the playtest keeps its usual days
            SpyAndCheck(gs, $"Send {name} on a mission...", null, target, checkRefusedKind: true, defer: true);
        }
        PlaytestRecall(gs);
        gs.View.Select(-1); gs.PlayRefresh();
    }

    /// <summary>
    /// Recall (Paul 2026-12-19, "Currently there is no way to interrupt a mission"; his A: by right-click): a leader on Outreach/Diplomacy at a
    /// world you hold with support above the stay line; right-click their card: Recall..., a confirm that says the team stays, then the
    /// mission ends and the leader is free there, with a "stays at" line. rule: m5-missions §Orders (RecallMission).
    /// </summary>
    void PlaytestRecall(GameScreen gs)
    {
        var s = gs.S; var cm = s.Host.Characters; var mm = s.Missions; var me = s.Player; int line = mm.Params.RecallStaySupport;
        var c = s.MyCharacters.Where(x => cm.IsAvailable(x) && x.Transit == null && x.System != null && s.PendingMissionOf(x.Id) == null && s.SystemPostOf(x) == null
                && s.OwnerOf(x.System) == me && s.Host.Economy.SupportOf(x.System, me) > line && mm.CanDo(x, MissionKind.Diplomacy)
                && mm.CheckStart(new StartMissionOrder(0, me, MissionKind.Diplomacy, new() { x.Id }, new(), new(), x.System)).Reason == null)
            .OrderBy(x => x.Id).FirstOrDefault();
        Expect(c != null, $"a free leader who can do {GameSession.KindWords(MissionKind.Diplomacy, me, s.MergedUprising)} stands on a world you hold above {line}% support");
        if (c == null) return;
        string name = s.CharName(c.Id), at = c.System;
        int from = s.Messages.Count;
        s.SubmitMission(MissionKind.Diplomacy, new[] { c.Id }, Array.Empty<int>(), at, null, at, s.Game.Day + 1);
        RunUntil(gs, () => s.MissionOf(c.Id) is { Phase: MissionPhase.Working }, 5);
        var m = s.MissionOf(c.Id);
        Expect(m is { Phase: MissionPhase.Working }, $"{name} works at {at}");
        if (m == null) return;
        int id = m.Id;
        try
        {
            gs.ShotWindow("ground", at); gs.PlayRefresh();
            // on a mission: the hourglass on the picture's bottom right, no chip (Paul 2026-12-20, "use the hourglass")
            var marks = gs.LeaderArtOf(name);
            Expect(marks.Contains("mission mark") && !marks.Any(x => x.StartsWith("chip", StringComparison.Ordinal)), $"{name}'s card shows the hourglass, no chip ({string.Join(", ", marks)})");
            var menu = gs.MenuOf("Leader " + name);
            Expect(menu.Contains("Recall..."), $"right-click {name} on a mission: Recall... ({string.Join(" | ", menu)})");
            Expect(gs.RunMenu("Leader " + name, "Recall...") && gs.ConfirmVisible && gs.ConfirmTitle.StartsWith("Recall", StringComparison.Ordinal)
                && gs.ConfirmBody.Contains("Progress so far is kept") && gs.ConfirmBody.Contains("stays there"), $"Recall asks first and says the team stays: {gs.ConfirmTitle} / {gs.ConfirmBody}");
            Expect(gs.Click("Recall") && !gs.ConfirmVisible && s.RecallPending(m), "confirm: the recall order is queued");
            Expect(!gs.MenuOf("Leader " + name).Contains("Recall..."), "no second Recall line while one is queued");
            RunUntil(gs, () => mm.Get(id) == null, 3);
            Expect(mm.Get(id) == null && c.System == at && cm.IsAvailable(c), $"the mission is over and {name} is free at {at}");
            Expect(s.Messages.Skip(from).Any(x => x.Text.Contains("recalled") && x.Text.Contains("Progress so far is kept"))
                && s.Messages.Skip(from).Any(x => x.Text.Contains($"stays at {at}")), "the news says it was recalled and the leader stays");
        }
        finally { gs.MgCloseAll(); gs.PlayRefresh(); }
    }

    /// <summary>
    /// Train Talent on screen (design specs/ui/train-talent-2026-11-25 rev 3, Paul 2026-11-25): a trainer and a weaker talented leader on one
    /// planet; the hovers say who trains whom, the trainer's right-click offers Train Talent, the planner opens with both ticked and says the
    /// odds read from the switches, the student alone is refused with the trainer named, and the Leaders tab has the training line. Nothing
    /// is sent, so the rest of the playtest keeps its days. rule: m5-characters-and-talent §Rule (New) 4b, §Talent (Train Talent).
    /// </summary>
    void PlaytestTrainTalent(GameScreen gs)
    {
        var s = gs.S; var cm = s.Host.Characters; var mm = s.Missions;
        bool Ready(CharacterRecord c) => cm.IsAvailable(c) && c.Transit == null && c.System != null && s.PendingMissionOf(c.Id) == null && s.SystemPostOf(c) == null;
        var trainer = s.MyCharacters.Where(c => cm.IsTrainer(c) && Ready(c) && s.OwnerOf(c.System) == s.Player).OrderByDescending(c => c.EffectiveTalent).ThenBy(c => c.Id).FirstOrDefault();
        Expect(trainer != null, "one of your trainers is free on a planet you hold");
        if (trainer == null) return;
        var student = s.MyCharacters.Where(c => c.Id != trainer.Id && Ready(c) && c.TalentHolder && c.TalentDiscovered && c.EffectiveTalent < trainer.EffectiveTalent)
            .OrderBy(c => c.System == trainer.System ? 0 : 1).ThenBy(c => c.Id).FirstOrDefault();
        Expect(student != null, "a free talented leader with less Talent than the trainer");
        if (student == null) return;
        string home = trainer.System, was = student.System, tn = s.CharName(trainer.Id), sn = s.CharName(student.Id);
        if (was != home) { student.System = home; GD.Print($"  {sn} put beside {tn} at {home} (test only, put back after)"); }
        try
        {
            gs.ShotWindow("ground", home); gs.PlayRefresh();
            string ttip = gs.CardTip("Leader " + tn), stip = gs.CardTip("Leader " + sn);
            Expect(ttip.Contains("Trains Talent.") && ttip.Contains($"Can train here: {sn} (") && ttip.Contains("Right-click: Send on a mission (Train Talent too)"), $"{tn}'s hover says who they can train here: {ttip}");
            Expect(stip.Contains($"Can learn from: {tn} (") && stip.Contains(") here"), $"{sn}'s hover names the trainer here: {stip}");
            var menu = gs.MenuOf("Leader " + tn);
            Expect(menu.Contains("Send on a mission..."), $"right-click {tn}: Send on a mission... ({string.Join(" | ", menu)})");
            Expect(gs.RunMenu("Leader " + tn, "Send on a mission...") && gs.PlannerOpen, "the Mission window opens");
            Expect(gs.ChooseMissionType("Train Talent"), "pick Train Talent in the type list");
            gs.PlayRefresh();
            string panel = gs.MissionText();
            var (team, _) = gs.PlanTeam;
            int gap = trainer.EffectiveTalent - student.EffectiveTalent;
            var (chance, most) = cm.TrainingOdds(gap);
            string odds = chance > 0 && most > 0 ? $"{chance}% chance to gain up to {most}, never reaching {trainer.EffectiveTalent}" : "no gain possible";
            Expect(team.Contains(trainer.Id) && team.Contains(student.Id), $"the team is ticked: {tn} and {sn}");
            Expect(panel.Contains($"Trainer: {tn} (Talent {trainer.EffectiveTalent}). Trains on {home}") && panel.Contains($"{sn} (Talent {student.EffectiveTalent}): {odds}")
                && panel.Contains("Lasts 60 to 90 days") && panel.Contains($"Stops if you lose {home}."), "step 3 says the trainer, the odds from the switches and how long: " + panel.Replace("\n", " / "));
            Expect(gs.Enabled($"Send: Train Talent on {home}"), "Send is open");
            Expect(gs.Click("Close Mission") && !gs.PlannerOpen, "close the Mission window without sending");
            // the student alone: Train Talent greyed in the planner with the free trainer here named
            gs.ClickViaMenu("Leaders"); gs.PlayRefresh();
            Expect(gs.PanelText().Contains($"Trains Talent: {sn} (") && gs.PanelText().Contains($"Learns from: {tn} ("), "the Leaders tab has a training line for both: " + gs.PanelText().Replace("\n", " / "));
            Expect(gs.Click($"Send {sn} on a mission..."), $"open the planner for {sn} alone");
            gs.PlayRefresh();
            var train = gs.MissionTypes().FirstOrDefault(x => x.Name == "Train Talent");
            Expect(train.Name != null && train.Said.Contains($"needs a trainer in the team ({tn}") && !train.Can, $"Train Talent is greyed with the trainer named: {train.Said}");
            gs.Click("Close Mission");
        }
        finally { student.System = was; gs.MgCloseAll(); gs.View.Select(-1); gs.PlayRefresh(); }
    }

    /// <summary>
    /// Special forces: build one at a Training Facility (Build, Troops), see it in the system panel, and pick it for a team in the planner: the
    /// kinds its mission bit allows are open, the others greyed with the unit named. rule: m5-missions §Special forces.
    /// </summary>
    void PlaytestSpecialForces(GameScreen gs, string cls)
    {
        var s = gs.S; var me = s.Player; var eco = s.Host.Economy;
        string yard = eco.Objects.Where(o => o.Category == Praedra.Core.Economy.ObjectCategory.Facility && o.Completed && o.System != null && o.Class.Contains("Training") && s.OwnerOf(o.System) == me)
            .Select(o => o.System).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault();
        Expect(yard != null, "you hold a system with a Training Facility");
        if (yard == null) return;
        for (int i = 0; i < 5 && gs.AnyModal; i++) gs.PressKey(Key.Escape);   // a report the days opened goes first
        // trained from the Infrastructure window's training facility (Paul 2026-11-24: the Selected tab sums up, the windows act)
        gs.OpenMgmt(GameScreen.MgKind.Infra, yard); gs.Click($"Yard {yard} Training"); gs.PlayRefresh();
        var st = gs.InfraState(yard);   // the window rebuilt on its training facility
        Expect(gs.Click($"Build {cls}"), $"click {cls}'s card at the training facility of {yard}: {st?.Cell} / " + string.Join(", ", st?.Cards.Select(c => c.Name + (c.Usable ? "" : " (no)")) ?? new string[0]));
        gs.MgCloseAll();
        gs.PlayRefresh();
        bool Ready() => eco.Objects.Any(o => o.Category == Praedra.Core.Economy.ObjectCategory.SpecialForce && o.Side == me && o.Class == cls && o.Completed && o.System == yard);
        Expect(RunUntil(gs, Ready, 120), $"{cls} trained at {yard} (day {s.Game.Day})");
        if (!Ready()) return;
        var unit = eco.Objects.First(o => o.Category == Praedra.Core.Economy.ObjectCategory.SpecialForce && o.Side == me && o.Class == cls && o.Completed && o.System == yard);
        string uname = s.SpecialForceName(unit.Id);
        gs.SelectSystem(yard); gs.PlayRefresh();
        Expect(gs.PanelText().Contains("Special forces", StringComparison.OrdinalIgnoreCase) && gs.PanelText().Contains($"{uname} - ready"), $"the system panel lists {uname} under Special forces");
        Expect(gs.Click($"Send a mission from {yard}..."), "open the planner from the system panel");
        gs.PlayRefresh();
        Expect(gs.SetTeam(uname, true), $"tick {uname} in the team");
        gs.PlayRefresh();
        var types = gs.MissionTypes();
        string dw = GameSession.KindWords(MissionKind.Diplomacy, me, s.MergedUprising);
        Expect(types.Any(t => t.Name == "Espionage" && t.Can) && types.Any(t => t.Name == dw && !t.Can && t.Said.Contains(uname) && t.Said.Contains("cannot do")),
            $"{uname} can spy, and {dw} is greyed with the unit named: " + string.Join(" | ", types.Where(t => t.Name is "Espionage" || t.Name == dw).Select(t => $"{t.Name}: {t.Said}")));
        Expect(gs.Click("Close Mission") && !gs.PlannerOpen, "close the Mission window");
        PlaytestDecoys(gs, unit.Id, uname, yard);
        gs.View.Select(-1); gs.PlayRefresh();

        // the unit's own card (Paul 2026-11-19: "a right click option to select the mission type and destination"): right-click it in the
        // system window's Command tab (Paul 2026-11-27: special forces only in Command tabs), pick Espionage, click the target on the map, send
        gs.ShotWindow("ground", yard); gs.PlayRefresh();
        Expect(gs.Click($"Tab Ground {yard} Command"), "open the Command tab of the system window");
        gs.PlayRefresh();
        string card = $"F:{unit.Id}";
        var menu = gs.MenuOf(card);
        Expect(menu.Contains("Send on a mission..."), $"right-click {uname}: Send on a mission... ({string.Join(" | ", menu)})");
        Expect(gs.RunMenu(card, "Send on a mission...") && gs.PlannerOpen && gs.PlanTeam.Sfs.Contains(unit.Id), $"the Mission window opens with {uname} on the team");
        Expect(gs.ChooseMissionType("Espionage") && gs.Click("Mission pick target") && gs.Banner.Contains("Espionage: click the target system"), "pick Espionage, then Pick on the map: the map waits for the target: " + gs.Banner);
        gs.PlayRefresh();
        var mm = s.Missions;
        string target = s.Game.State.SystemOwners.Where(kv => kv.Value == s.Enemy).Select(kv => kv.Key).Concat(gs.G.Systems.Select(x => x.Name).Where(n => s.OwnerOf(n) == null))
            .Where(n => n != yard && mm.CheckStart(new StartMissionOrder(0, me, MissionKind.Espionage, new(), new() { unit.Id }, new(), n)).Reason == null)
            .OrderBy(n => s.Host.Fleets.FindPath(yard, n, 100) is { Ok: true } p ? p.TotalTicks : int.MaxValue).ThenBy(n => n, StringComparer.Ordinal).FirstOrDefault();
        Expect(target != null, $"{uname} can spy somewhere");
        if (target == null) { gs.Click("Close Mission"); return; }
        gs.HoverTextFor(target);
        Expect(gs.Banner.Contains($"Espionage on {target}") && (gs.Banner.Contains("arrives day") || gs.Banner.Contains("already there")), "the map shows the route and the arrival day: " + gs.Banner);
        gs.PickSystem(target); gs.PlayRefresh();
        Expect(gs.MissionText().Contains(target) && gs.MissionText().Contains("Odds:") && gs.Click($"Send: Espionage on {target}"), $"click {target}, then Send (the odds show): " + gs.MissionText().Replace("\n", " / "));
        gs.PlayRefresh();
        gs.PlayDay();
        Expect(s.MyMissions.Any(x => x.Kind == MissionKind.Espionage && x.Target == target && x.SpecialForces.Contains(unit.Id)), $"{uname} left on Espionage to {target}");
        gs.MgCloseAll(); gs.View.Select(-1); gs.PlayRefresh();
    }

    /// <summary>Espionage through the planner, then its result in Messages within the expected days (and the facilities shown on success).</summary>
    void SpyAndCheck(GameScreen gs, string open, string tick, string target, bool checkRefusedKind = false, bool defer = false)
    {
        var s = gs.S; var mm = s.Missions;
        int id = SendThroughPlanner(gs, open, tick, MissionKind.Espionage, target, checkRefusedKind);
        if (id < 0) return;
        var m = mm.Get(id); var rec = mm.Data.Get(MissionKind.Espionage);
        if (m.Departed && m.TotalTicks > 0 && m.Phase == MissionPhase.Outbound)   // Paul 2026-11-17: everything that moves shows on the map
            Expect(gs.MoverLabels().Any(l => l.Contains($"to {target}")), $"the map shows the team travelling to {target}: {string.Join(" | ", gs.MoverLabels())}");
        int lastDay = m.ArrivalDay + rec.TimerMin + rec.TimerSpread, from = s.Messages.Count;
        if (defer) { _missionFinish = () => FinishSpy(gs, id, target, lastDay, from); return; }
        Expect(OutcomeWithin(gs, "Espionage", target, lastDay), $"an Espionage result on {target} within the expected days");
        AfterSpy(gs, id, target);
    }

    Action _missionFinish;

    /// <summary>The deferred checks of PlaytestMissions (run later in the playtest).</summary>
    void FinishMissions() { var f = _missionFinish; _missionFinish = null; f?.Invoke(); }

    void FinishSpy(GameScreen gs, int id, string target, int lastDay, int from)
    {
        var s = gs.S;
        // a result may already have come in while the other checks ran (seen with the big Hand start: day 48, checked from day 63), so read
        // the messages since the mission was sent before waiting for more days
        bool already = s.Messages.Skip(Math.Min(from, s.Messages.Count)).Any(m => m.Text.StartsWith($"Espionage on {target}", StringComparison.Ordinal));
        if (s.Game.Day < lastDay && !already) { Expect(OutcomeWithin(gs, "Espionage", target, lastDay), $"an Espionage result on {target} within the expected days"); }
        else
        {
            var got = s.Messages.Skip(Math.Min(from, s.Messages.Count)).FirstOrDefault(m => m.Text.StartsWith($"Espionage on {target}", StringComparison.Ordinal));
            GD.Print($"  espionage outcome: {got?.Text ?? "none"} (day {got?.Day}, last expected {lastDay})");
            Expect(got != null && got.Day <= lastDay, $"an Espionage result on {target} within the expected days");
        }
        AfterSpy(gs, id, target);
    }

    void AfterSpy(GameScreen gs, int id, string target)
    {
        var s = gs.S; var mm = s.Missions;
        if (s.Messages.Any(x => x.Text.StartsWith($"Espionage on {target} succeeded", StringComparison.Ordinal)))
        {
            gs.SelectSystem(target); gs.PlayRefresh();
            // the scripted invasion can take the spied system before the result comes back; then the panel is the live view of our own system
            bool ours = s.OwnerOf(target) == s.Player;
            Expect(ours ? gs.PanelText().Contains("Held by you") : gs.PanelText().Contains("(seen day"),
                "after the success the system panel shows what was seen (or the live view if we took it meanwhile): " + gs.PanelText().Replace("\n", " / "));
        }
        RunUntil(gs, () => mm.Get(id) == null, 120);
        Expect(mm.Get(id) == null && s.Messages.Any(x => x.Text.Contains("back at") && x.Text.Contains("free for new orders")), "the team came home (message)");
    }

    /// <summary>
    /// The Decoys tab (Paul 2026-12-20: Classic's decoys, "with a clear explanation"): a leader with espionage stands at the yard beside the new
    /// special force (moved there for the test, put back after); the special force goes in as a decoy, not on the team; the tab explains what
    /// decoys are; the order with the decoy passes the core's dry run, and Send opens once a target is picked. Nothing is sent.
    /// rule: m5-missions §Teams, decoys, limits.
    /// </summary>
    void PlaytestDecoys(GameScreen gs, int unit, string uname, string yard)
    {
        var s = gs.S; var cm = s.Host.Characters; var mm = s.Missions; var me = s.Player;
        var spy = s.MyCharacters.Where(c => cm.IsAvailable(c) && c.Transit == null && c.System != null && s.PendingMissionOf(c.Id) == null && s.SystemPostOf(c) == null
                && mm.CanDo(c, MissionKind.Espionage)).OrderBy(c => c.Id).FirstOrDefault();
        Expect(spy != null, "a free leader who can spy (for the decoy test)");
        if (spy == null) return;
        string was = spy.System, name = s.CharName(spy.Id);
        spy.System = yard;
        try
        {
            gs.SelectSystem(yard); gs.PlayRefresh();
            Expect(gs.Click($"Send a mission from {yard}...") && gs.PlannerOpen, "open the Mission window from the system panel");
            Expect(gs.SetTeam(name, true) && gs.ChooseMissionType("Espionage"), $"{name} on the team, Espionage picked");
            Expect(gs.Click("Tab Mission Decoys"), "open the Decoys tab");
            gs.PlayRefresh();
            string text = gs.MissionText();
            Expect(text.Contains("WHAT ARE DECOYS?") && text.Contains("pull the guards away") && text.Contains("never do the mission"), "the tab says what decoys are: " + text.Replace("\n", " / "));
            Expect(gs.SetDecoy(uname, true) && gs.PlanDecoys.Contains(unit) && !gs.PlanTeam.Sfs.Contains(unit), $"{uname} goes in as a decoy, not on the team");
            gs.Click("Tab Mission Team"); gs.PlayRefresh();
            Expect(!gs.SetTeam(uname, true), $"{uname} can't be ticked on the team while it is a decoy");
            string target = s.Game.State.SystemOwners.Where(kv => kv.Value == s.Enemy).Select(kv => kv.Key).OrderBy(n => n, StringComparer.Ordinal)
                .FirstOrDefault(n => mm.CheckStart(new StartMissionOrder(0, me, MissionKind.Espionage, new() { spy.Id }, new(), new() { unit }, n)).Reason == null);
            Expect(target != null, "the core takes an Espionage order with the decoy");
            if (target != null)
            {
                Expect(gs.Click("Mission pick target"), "Pick on the map");
                gs.PickSystem(target); gs.PlayRefresh();
                Expect(gs.Enabled($"Send: Espionage on {target}") && gs.MissionText().Contains("Odds:"), $"Send opens for {target}, with the odds: " + gs.MissionText().Replace("\n", " / "));
            }
            Expect(gs.Click("Close Mission") && !gs.PlannerOpen, "close without sending");
        }
        finally { spy.System = was; gs.MgCloseAll(); gs.View.Select(-1); gs.PlayRefresh(); }
    }

    /// <summary>
    /// Open the planner with a button, optionally tick one more member, check a refused kind's reason, pick the kind and the target (hover shows
    /// route and arrival day), send, and run one day. Returns the mission id, or -1.
    /// </summary>
    int SendThroughPlanner(GameScreen gs, string open, string tick, MissionKind kind, string target, bool checkRefusedKind)
    {
        var s = gs.S; var mm = s.Missions;
        string kw = GameSession.KindWords(kind, s.Player, s.MergedUprising);
        if (!gs.Has(open)) { gs.ClickViaMenu("Leaders"); gs.PlayRefresh(); }
        Expect(gs.Click(open) && gs.PlannerOpen, $"click '{open}'");
        gs.PlayRefresh();
        if (tick != null) { Expect(gs.SetTeam(tick, true), $"tick {tick} in the team"); gs.PlayRefresh(); }
        var types = gs.MissionTypes();
        if (checkRefusedKind)
        {
            // Train Talent runs since 2026-11-25 (m5-characters-and-talent Rule New 4b): without a trainer and a weaker talented leader it is greyed
            // with a plain reason that names who is missing, never the old "rule book" refusal (Train Talent design piece 2)
            var tt = types.FirstOrDefault(t => t.Name == "Train Talent");
            string train = tt.Said;
            Expect(tt.Name != null && !train.Contains("rule book") && (tt.Can || train.Contains("trainer") || train.Contains("student") || train.Contains("Talent is here")
                || train.Contains("only leaders train") || train.Contains("planet you hold")),
                "Train Talent is offered, or greyed out with a plain reason: " + train);
            // review 28: no Train Talent line uses a trainer's bare name as subject or object ("needs Nobody" reads as "needs no one"), for each side
            var cd = s.Host.Characters.Data;
            foreach (var side in new[] { Side.Hand, Side.Collective })
            {
                var names = cd.Trainers.Where(x => cd.TryGet(x.Character, out var k) && k.Side == side).Select(x => s.CharName(x.Character)).ToList();
                Expect(names.Count == 2, $"two {side} trainers in data: " + string.Join(", ", names));
                if (names.Count < 2) continue;
                foreach (var line in TrainWords.AllLines(names[0], names[1], "Lucrio Vance"))
                    Expect(TrainWords.BareTrainer(line, names) == null, $"no bare trainer name in: {line}");
            }
            Expect(!types.Any(t => t.Name.StartsWith(s.Player == Side.Collective ? "Assassination" : "harvester", StringComparison.Ordinal)), "the other side's kind is not offered");
        }
        Expect(types.Any(t => t.Name == kw && t.Can), $"{kw} is allowed for this team");
        Expect(gs.ChooseMissionType(kw), $"choose {kw}");
        gs.PlayRefresh();
        Expect(gs.MissionText().Contains("Needs:"), "the window says the skill the type needs");
        Expect(gs.Click("Mission pick target"), "click Pick on the map");
        var (team, units) = gs.PlanTeam;
        var chk = mm.CheckStart(new StartMissionOrder(0, s.Player, kind, team, units, new(), target));
        gs.HoverTextFor(target);
        Expect(gs.Banner.Contains($"{kw} on {target}") && (gs.Banner.Contains("arrives day") || gs.Banner.Contains("already there")), "the target preview shows the route and arrival day: " + gs.Banner);
        gs.PickSystem(target);
        gs.PlayRefresh();
        Expect(gs.MissionText().Contains($"on the way to {target}") || gs.MissionText().Contains($"already at {target}"), "the window shows the chosen target: " + gs.MissionText().Replace("\n", " / "));
        Expect(gs.Click($"Send: {kw} on {target}"), "click Send");
        gs.PlayRefresh();
        Expect(!gs.PlannerOpen && gs.MissionsOpen && gs.PanelText().Contains($"{kw} on {target}") && gs.PanelText().Contains("as soon as the clock moves, arrives day"), "the Missions list shows the mission as given");
        int before = s.Messages.Count;
        gs.PlayDay();
        var news = s.Messages.Skip(before).Select(x => x.Text).ToList();
        var started = s.MyMissions.LastOrDefault(x => x.Kind == kind && x.Target == target);
        Expect(started != null, $"the core started the {kw} mission: " + string.Join(" | ", news));
        if (started == null) return -1;
        Expect(news.Any(t => t.StartsWith($"Mission started: {kw} on {target}", StringComparison.Ordinal) && (t.Contains($"arrives day {started.ArrivalDay}") || t.Contains("already there"))),
            "message: mission started with its arrival day");
        if (chk.Reason == null) Expect(chk.ArrivalDay == started.ArrivalDay, $"the announced arrival day {chk.ArrivalDay} is the core's");
        return started.Id;
    }

    /// <summary>Runs days until a message about the mission's outcome ("KIND on TARGET ...") appears; true if it did by the last expected day.</summary>
    bool OutcomeWithin(GameScreen gs, string kind, string target, int lastDay)
    {
        var s = gs.S;
        int before = s.Messages.Count;
        bool Got() => s.Messages.Skip(before).Any(m => m.Text.StartsWith($"{kind} on {target}", StringComparison.Ordinal));
        RunUntil(gs, Got, Math.Max(1, lastDay - s.Game.Day + 1));
        var got = s.Messages.Skip(before).FirstOrDefault(m => m.Text.StartsWith($"{kind} on {target}", StringComparison.Ordinal));
        GD.Print($"  outcome (day {s.Game.Day}, last expected {lastDay}): {got?.Text ?? "none"}; also: " + string.Join(" | ", s.Messages.Skip(before).Where(m => m != got && (m.Text.Contains(target) || m.Text.Contains("agents"))).Select(m => m.Text).Take(6)));
        return got != null && got.Day <= lastDay;
    }

    void CancelThroughList(GameScreen gs, MissionGroup m)
    {
        var s = gs.S; var mm = s.Missions;
        string kw = GameSession.KindWords(m.Kind, s.Player, s.MergedUprising), target = m.Target; int id = m.Id;
        // the working mission may have just won its target over ("System captured" pop-up): close any pop-up so the list takes the clicks
        for (int i = 0; i < 5 && gs.AnyModal; i++) gs.PressKey(Key.Escape);
        gs.View.Select(-1);
        if (!gs.MissionsOpen) gs.ClickViaMenu("Missions");
        gs.PlayRefresh();
        Expect(gs.PanelText().Contains($"At {target}, next result due day {m.Due}"), "the Missions list shows the team at the target and the next result day");
        Expect(gs.Click($"Cancel the {kw} mission on {target}"), "click Cancel");
        gs.PlayRefresh();
        Expect(gs.PanelText().Contains("Ordered: cancel this mission"), "the list shows the cancel as ordered");
        int before = s.Messages.Count;
        gs.PlayDay();
        Expect(s.Messages.Skip(before).Any(x => x.Text.StartsWith($"{kw} on {target} cancelled", StringComparison.Ordinal)), "message: the mission was cancelled: " + string.Join(" | ", s.Messages.Skip(before).Select(x => x.Text)));
        Expect(RunUntil(gs, () => mm.Get(id) == null, 120), "the team came home");
        Expect(s.Messages.Any(x => x.Text.Contains("free for new orders")), "message: the team is back");
        if (gs.WindowOpen) gs.Click("Advisor"); gs.PlayRefresh();
    }
}
