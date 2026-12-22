using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The goal (user story G3: "how close am I to winning, and how close is the enemy?"). The top bar's Goal button says it in a few words;
/// the Goal window lists each win condition with a tick or a cross. The conditions are the core's (rule: m5-setup-and-victory §Victory);
/// what is shown about the enemy is only what the player's side knows (rule: m5-fog-and-hq §N8): the enemy's systems are counted from the
/// picture, enemy leaders are placed where they were last seen, and the race to win by control is told to both sides (DominanceChanged).
/// </summary>
public partial class GameScreen
{
    Praedra.Core.Victory.VictoryModule Vm => S.Host.Victory;

    /// <summary>The key leaders the player must hold prisoner (k.Side is the side that needs them captive).</summary>
    IEnumerable<int> MyTerms => Vm.Keys.Where(k => k.Standard && k.Side == Me).Select(k => k.Character).OrderBy(x => x);
    /// <summary>The player's own key leaders the enemy must hold.</summary>
    IEnumerable<int> EnemyTerms => Vm.Keys.Where(k => k.Standard && k.Side == S.Enemy).Select(k => k.Character).OrderBy(x => x);

    bool InMyPrison(int id) => Cm.Get(id) is { Status: CharacterStatus.Captured } c && c.Captor == Me;
    // rule: m5-missions §6a: a key leader's per-try Abduction cap, as the Mission window says it
    string CapWords(int id) => S.AbductionCap(id) is int c ? $" (at most {c}% a try)" : "";
    // rule: m5-missions §6a (Assassination is the Hand's; Paul 2026-11-28 opened it to the player) and m5-setup-and-victory KeyDeathFallback:
    // a dead key leader meets the term only while the fallback waives it
    string AssassinWords => Me == Side.Hand && Vm.Rules.KeyDeathFallback == Praedra.Core.Victory.KeyDeathFallback.WaiveCondition
        && Mm.Data.TryGet(Praedra.Core.Missions.MissionKind.Assassination, out var r) && r.AvailableTo(Me) ? " Or an Assassination: a dead leader counts too." : "";
    bool KeyDead(int id) => Cm.Get(id) is { Status: CharacterStatus.Dead };
    bool KeyMet(int id) => InMyPrison(id) || (KeyDead(id) && Vm.Rules.KeyDeathFallback == Praedra.Core.Victory.KeyDeathFallback.WaiveCondition);

    /// <summary>Whether the capital term of the standard win is met, as far as the player's side knows: the Hand needs the Hearth gone
    /// (HqDestroyed is told to both sides, rule: m5-fog-and-hq §F7); the Collective needs Charter held or destroyed
    /// (rule: m5-setup-and-victory §Victory, Charter held by the Collective OR destroyed).</summary>
    bool CapitalTermMet() => Me == Side.Hand
        ? S.Game.State.Scenario.Hq.Status == Praedra.Core.Fog.HqStatus.Destroyed
        : S.KnownOwnerOf(GameBoot.HandCapital) is (true, var o) && o == Me || S.IsDestroyed(GameBoot.HandCapital);

    /// <summary>Whether this game's rules make the enemy capital a win term for the player (rule switches HandWinsOnHqLost, CollectiveWinsOnCharter).</summary>
    bool CapitalTermOn => Me == Side.Hand ? Vm.Rules.HandWinsOnHqLost : Vm.Rules.CollectiveWinsOnCharter;

    /// <summary>Where the player last saw an enemy leader: (system, day), or null.</summary>
    (string System, int Day)? LastSeen(int id) =>
        S.Fog.CharactersSeen(Me).Where(x => x.Character.Id == id).OrderByDescending(x => x.Stamp).ThenBy(x => x.System, StringComparer.Ordinal)
            .Select(x => ((string, int)?)(x.System, x.Stamp)).FirstOrDefault();

    void RefreshGoalButton()
    {
        if (_goalButton == null) return;
        string text; string variation = null; string tip;
        if (Vm.DominanceDueDay is int due && Vm.DominanceLeader is Side lead)
        {
            int left = Math.Max(0, due - S.Game.Day);
            if (lead == Me) { text = $"You win in {Ui.Count(left, "day", "days")}"; variation = "Primary"; tip = $"Hold {Vm.Rules.DominanceSharePercent}% of the systems the two sides hold until day {due} and you win."; }
            else { text = $"Enemy wins in {Ui.Count(left, "day", "days")}"; variation = "DangerButton"; tip = $"The {S.NameOf(lead)} holds {Vm.Rules.DominanceSharePercent}% of the systems after your capital fell. Take systems back before day {due}."; }
        }
        else
        {
            // every term of the standard win: the enemy capital and each key leader (impeccable critique 2026-11-14: counting only the
            // leaders could read 2/2 while the capital still stood)
            var terms = Vm.Rules.StandardVictory ? MyTerms.ToList() : new List<int>();
            int total = terms.Count + (CapitalTermOn ? 1 : 0);
            int met = terms.Count(KeyMet) + (CapitalTermOn && CapitalTermMet() ? 1 : 0);
            text = total > 0 ? $"Goal: {met}/{total} terms met" : "Goal";
            tip = text + ". How you win, and how close each side is (G).";
        }
        // the top bar keeps it short, a grey label and a light value (GOAL 0/2, WIN IN 12D); the full words are the tooltip's and the
        // playtest's. The countdown's value is blue when you are the one winning, red when the enemy is.
        _goalButton.SetMeta(UiTest.FullName, text);
        if (Vm.DominanceDueDay is int d2 && Vm.DominanceLeader is Side l2)
        {
            _goalCaption.Text = l2 == Me ? "WIN IN" : "LOSE IN";
            _goalValue.Text = $"{Math.Max(0, d2 - S.Game.Day)}D";
        }
        else
        {
            _goalCaption.Text = "GOAL";
            _goalValue.Text = text.StartsWith("Goal: ", StringComparison.Ordinal) ? text[6..].Split(' ')[0] : "";
        }
        _goalValue.Visible = _goalValue.Text.Length > 0;
        _goalValue.AddThemeColorOverride("font_color", variation == "Primary" ? Ui.You : variation == "DangerButton" ? Ui.Danger : BarValue);
        _goalButton.TooltipText = Ui.Wrap(tip);
        FitGoalButton();
    }

    void ShowGoal()
    {
        using var look = Ui.Window();   // the dialogs have the windows' look (Paul 2026-11-14)
        var v = ModalBox(_goalPanel);
        bool hand = Me == Side.Hand;
        DialogHead(v, "How you win", GoalWidth, () => HideModal(_goalPanel), Ui.Tag(hand ? "YOU ARE THE HAND" : "YOU ARE THE COLLECTIVE", Ui.You));
        var body = DialogBody(_goalPanel, v);   // the three cards scroll under the head when the screen is short (QA-105)

        // ---- the standard win: the enemy capital AND its key leaders
        var c1 = GoalCard(body, "Win: take their capital and hold their leaders", "All of these at once. Capture a leader in a battle where they stand, or with an Abduction mission. Find them first: a successful Espionage mission shows the leaders on that world.");
        if (hand)
        {
            var hq = S.Fog.KnownHq(Me);
            // HqDestroyed is told to both sides (rule: m5-fog-and-hq §F7), so the Hand may know the Hearth is gone
            var truth = S.Game.State.Scenario.Hq;
            bool gone = CapitalTermMet();
            Check(c1, gone, "Take the Hearth, the Collective headquarters",
                gone ? $"Done: it fell at {truth.System}."
                : hq == null ? HearthSearchWords()
                : $"Last seen at {hq.System}, day {hq.Stamp}. It can move: look again before you strike.", gone ? truth.System : hq?.System);
        }
        else
        {
            bool held = CapitalTermMet();
            Check(c1, held, "Take Charter, the Hand capital",
                held ? (S.IsDestroyed(GameBoot.HandCapital) ? "Destroyed." : "You hold it.") : "Charter is heavily defended: bring a large fleet and many regiments.", GameBoot.HandCapital);
        }
        foreach (int id in MyTerms)
        {
            string name = S.CharName(id);
            string how = InMyPrison(id) ? $"In your prison{(Cm.Get(id)?.HeldAt is string at ? $" at {at}" : "")}. Keep them there."
                : KeyDead(id) ? "Dead: no longer needed."
                : LastSeen(id) is { } ls ? $"Free. Last seen at {ls.System}, day {ls.Day}. Send an Abduction there{CapWords(id)}.{AssassinWords}"
                : "Free, whereabouts unknown. Spy on enemy worlds: a successful Espionage mission shows the leaders there.";
            Check(c1, KeyMet(id), $"Hold {name} prisoner", how, LastSeen(id)?.System);
        }

        // ---- capital and control
        int mine = S.Game.State.SystemOwners.Count(kv => kv.Value == Me);
        int theirs = 0, unknown = 0;
        foreach (var sys in G.Systems)
        {
            var (known, owner) = S.KnownOwnerOf(sys.Name);
            if (!known) unknown++;
            else if (owner == S.Enemy) theirs++;
        }
        int pct = Vm.Rules.DominanceSharePercent;
        var c2 = GoalCard(body, "Or: hold the galaxy", $"Once the enemy capital has fallen, hold {pct}% of the systems the two sides hold, for {Vm.Rules.DominanceDays} days.");
        if (pct > 0)
        {
            // the run counts only once the enemy capital is gone (rule: m5-setup-and-victory §Victory, capital and control)
            bool capitalGone = hand ? S.Game.State.Scenario.Hq.Status == Praedra.Core.Fog.HqStatus.Destroyed : S.KnownOwnerOf(GameBoot.HandCapital) is (true, var co) && co != S.Enemy;
            if (capitalGone || Vm.DominanceDueDay != null)
            {
                // counted only once they can matter: before that "108 of 555" invites a sum the rule does not make
                c2.AddChild(Ui.Row("Systems you hold", $"{mine} of {G.Systems.Count(x => x.InPlay)}")); // the worlds harvested before the game were never in play (m5-harvester §2b)
                c2.AddChild(Ui.Row("Enemy systems you know of", theirs.ToString(), null, $"Only what your side has seen: {unknown} systems you have never explored or whose owner you do not know."));
            }
            if (Vm.DominanceDueDay is int due && Vm.DominanceLeader is Side lead)
                c2.AddChild(Ui.Label(lead == Me ? $"Running: you win on day {due} ({Ui.InDays(due - S.Game.Day)}) if you keep it."
                    : $"DANGER: the {S.NameOf(lead)} wins on day {due} ({Ui.InDays(due - S.Game.Day)}). Take systems back to break its hold.", "Strong", lead == Me ? Ui.Good : Ui.Danger));
            else if (!capitalGone)
                c2.AddChild(Ui.Label(hand ? "Not running yet: the Hearth still stands." : "Not running yet: the Hand still holds Charter.", "Hint"));
            else
            {
                int share = mine + theirs == 0 ? 0 : mine * 100 / (mine + theirs);
                c2.AddChild(Ui.Bar(share / 100f, Ui.You, 8, new Color(Ui.Enemy, 0.55f)));
                c2.AddChild(Ui.Label($"Your share by what you know: about {share}% (need {pct}%). The count that decides is the true one, so take more than you need.", "Hint"));
            }
        }
        else c2.AddChild(Ui.Label("Off in this game.", "Hint"));
        c2.AddChild(Ui.Label("Either side also wins at once when the other holds no system.", "Hint"));

        // ---- what the enemy needs from you
        var c3 = GoalCard(body, "What the enemy needs", hand ? "The Collective wins by taking Charter and holding these leaders prisoner." : "The Hand wins by taking the Hearth and holding these leaders prisoner.");
        if (hand)
        {
            var (known, owner) = S.KnownOwnerOf(GameBoot.HandCapital);
            Check(c3, !(known && owner == Me), "Charter", known && owner == Me ? "Still yours." : "Lost!", GameBoot.HandCapital, danger: true);
        }
        else
        {
            var h = S.OwnHq;
            Check(c3, h == null, "The Hearth", h == null ? "Lost!" : h.Status == Praedra.Core.Fog.HqStatus.InTransit ? HqMovingText(h) + "." : $"Safe at {h.System}.", h?.System, danger: true);
        }
        foreach (int id in EnemyTerms)
        {
            var c = Cm.Get(id);
            bool caught = c is { Status: CharacterStatus.Captured };
            string how = caught ? $"Prisoner{(c.HeldAt != null ? $" at {c.HeldAt}" : "")}. Send a Rescue mission." : c is { Status: CharacterStatus.Dead } ? "Dead: no longer counts." : $"Free, {S.WhereIsCharacter(c)}.";
            Check(c3, caught, S.CharName(id), how, caught ? c.HeldAt : S.MapPlaceOf(c), danger: true);
        }

        ShowModal(_goalPanel);
    }

    VBoxContainer GoalCard(VBoxContainer into, string title, string sub)
    {
        var card = Ui.Card(Ui.Panel, Ui.Line, 14, 8);
        var cv = Ui.VBox(6);
        card.AddChild(cv);
        cv.AddChild(Ui.Label(title, "Subtitle"));
        if (sub != null) cv.AddChild(Ui.Label(sub, "Hint"));
        into.AddChild(card);
        return cv;
    }

    /// <summary>How the Hand finds the Hearth while it is unknown: the spy odds, and the sectors its spies already named (QA's UI game, 2026-11-27,
    /// "no path to the win"; Paul's pick: better spy odds). rule: m5-fog-and-hq §N6a.</summary>
    string HearthSearchWords()
    {
        var fp = S.Fog.Params;
        var clues = S.Fog.Clues(Me);
        bool areas = clues.Any(c => c.Radius > 0); // influence zones on: "within N of world X" (rule: m6-influence-zones §Areas S5)
        string odds = $"Send Espionage missions to worlds you don't hold: each success has a {fp.HearthTipPermille / 10}% chance to show where it is, or else {fp.HearthTipSectorPermille / 10}% to {(areas || S.Host.Settings.InfluenceZones ? "name a nearby world" : "name its sector")}.";
        if (areas)
        {
            var near = clues.Where(c => c.Radius > 0).Select(c => $"in the vicinity of {c.Sector}").Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            return $"Your spies place it {string.Join(", or ", near)} (it can move). Spy on worlds there. " + odds;
        }
        var sectors = clues.Select(c => c.Sector).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        return sectors.Count == 0 ? "Where it is: unknown. " + odds
            : $"Your spies place it in {(sectors.Count == 1 ? "the sector " + sectors[0] : "one of the sectors " + string.Join(", ", sectors))} (it can move). Spy on worlds there. " + odds;
    }

    /// <summary>One condition: a tick (done) or an empty ring, the condition, how it stands, and a link to the place.</summary>
    void Check(VBoxContainer into, bool done, string what, string how, string system, bool danger = false)
    {
        var h = Ui.HBox(10);
        var color = danger ? (done ? Ui.Danger : Ui.Good) : done ? Ui.Good : Ui.Text3;
        h.AddChild(new Glyph(done ? (danger ? Glyph.Kind.Cross : Glyph.Kind.DoubleRing) : Glyph.Kind.Ring, color, 14));
        var tv = Ui.VBox(1);
        tv.AddChild(Ui.Label(what, "Strong", danger && done ? Ui.Danger : null));
        tv.AddChild(Ui.Label(how, null, Ui.Text2, Ui.Small));
        h.AddChild(tv);
        if (system != null)
        {
            var sys = system;
            var go = Ui.Button("Show", () => { HideModal(_goalPanel); GoTo(sys, true); }, $"Centre the map on {sys}", "Link");
            go.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            h.AddChild(go);
        }
        into.AddChild(h);
    }
}
