using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;
using Praedra.Core.Fleets;

namespace PraedraViewer;

/// <summary>
/// Characters on the screen: the Characters list, the officers of a fleet, the General of a system, and moving a character alone. The rules are
/// the core's (rule: m5-characters-and-talent); this only reads the player's own characters and queues the five orders. Characters of the other
/// side are never shown in the panels: the fog of war API does not say where they are (rule: m5-fog-and-hq §N8).
/// </summary>
public partial class GameScreen
{
    int _moveChar = -1; // a character waiting for its destination click

    CharacterModule Cm => S.Host.Characters;

    static readonly Color RouteBlue = Ui.LeaderRoute;

    const string LeaderHelp = "Leaders give bonuses: a fleet's Admiral multiplies its bombardment and makes its fighters hit harder in battle, a fleet's General helps its regiments in an invasion, and a system's General helps the defenders.";

    // ================================================================== the Leaders tab

    /// <summary>C: open the Leaders tab, or go back to Needs you when it is open.</summary>
    void ToggleCharacters()
    {
        _plan = null; if (_pickMission) CancelMove();
        if (_drawer.Visible && _tab == DrawerTab.Leaders) CloseDrawer(); else ShowTab(DrawerTab.Leaders);
    }

    void CharactersPanel()
    {
        var list = S.MyCharacters;
        var alive = list.Where(c => c.Status != CharacterStatus.Dead).ToList();

        // the race for the key leaders, both ways (rule: m5-setup-and-victory §Victory)
        var mineNeeded = EnemyTerms.ToList();
        if (mineNeeded.Count > 0)
        {
            Heading("Key leaders");   // a title is a few words, the reason a note (review 23: a sentence in pixel capitals is slow to read)
            Note("The enemy needs them to win: keep them free.").AddThemeColorOverride("font_color", Look.Soft);
            using (Card(Ui.Panel, Ui.Line))
                foreach (int id in mineNeeded)
                {
                    var c = Cm.Get(id);
                    bool caught = c is { Status: CharacterStatus.Captured };
                    Stat(S.CharName(id), c == null ? "?" : caught ? "PRISONER" : GameSession.StatusWords(c), caught ? Bad : c?.Status == CharacterStatus.Dead ? Dim : Good,
                        caught ? $"Held{(c.HeldAt != null ? $" at {c.HeldAt}" : "")}. Send a team on a Rescue mission." : "If the enemy captures this leader it is one step from winning.");
                }
        }

        Heading($"Your leaders ({alive.Count})");
        if (alive.Count == 0) Line("none", Dim);
        foreach (var c in alive.OrderBy(c => c.Status != CharacterStatus.Free).ThenBy(c => S.CharName(c.Id), StringComparer.Ordinal)) CharacterBlock(c);

        EnemyLeadersSection();

        var dead = list.Where(c => c.Status == CharacterStatus.Dead).ToList();
        if (dead.Count > 0)
        {
            Heading("Fallen");
            foreach (var c in dead) Line($"{S.CharName(c.Id)} - dead ({S.WhereIsCharacter(c)})", Dim, Ui.Small);
        }
    }

    /// <summary>
    /// Enemy leaders: the ones you must capture first, then every other one your side has seen, each where it was last seen. Only what the
    /// pictures show (group D) and your own prisoners (rule: m5-fog-and-hq §N8).
    /// </summary>
    void EnemyLeadersSection()
    {
        var seen = S.Fog.CharactersSeen(Me).Where(x => x.Character.Side != Me)
            .GroupBy(x => x.Character.Id).Select(g => g.OrderByDescending(x => x.Stamp).ThenBy(x => x.System, StringComparer.Ordinal).First())
            .ToDictionary(x => x.Character.Id);
        var prisoners = Cm.All.Where(c => c.Side != Me && c.Status == CharacterStatus.Captured && c.Captor == Me).Select(c => c.Id).ToHashSet();
        var keys = MyTerms.ToList();
        var others = seen.Keys.Concat(prisoners).Where(id => !keys.Contains(id)).Distinct().OrderBy(id => S.CharName(id), StringComparer.Ordinal).ToList();

        Heading("Enemy leaders");
        using (Card(Ui.Panel, Ui.Line))
        {
            foreach (int id in keys.Concat(others))
            {
                bool key = keys.Contains(id);
                string name = S.CharName(id) + (key ? "  (you must capture)" : "");
                string where; Color color; string sys = null;
                if (prisoners.Contains(id)) { where = $"in your prison{(Cm.Get(id)?.HeldAt is string at ? $" at {at}" : "")}"; color = Good; sys = Cm.Get(id)?.HeldAt; }
                else if (KeyDead(id) && key) { where = "dead"; color = Dim; }
                else if (seen.TryGetValue(id, out var s)) { where = $"seen at {s.System}, day {s.Stamp}"; color = Ui.Enemy; sys = s.System; }
                else { where = "not seen yet"; color = Dim; }
                var h = Ui.HBox(8);
                var n = Ui.Label(name, key ? "Strong" : null, key ? Ui.Gold : Ui.Text, Ui.Small);
                h.AddChild(n);
                var w = Ui.Label(where, null, color, Ui.Small, wrap: false);
                w.HorizontalAlignment = HorizontalAlignment.Right;
                h.AddChild(w);
                if (sys != null)
                {
                    var target = sys;
                    h.AddChild(Ui.Button("Show", () => GoTo(target, true), $"Centre the map on {target}", "Link"));
                }
                Add(h);
            }
            if (keys.Count + others.Count == 0) Line("You have not seen any enemy leader yet. Spies (Espionage) and fleets at enemy systems see who stands there.", Dim, Ui.Small);
        }
    }

    /// <summary>Gives a short button its full words (what it does to whom), which the playtest clicks by.</summary>
    static Button Small(Button b) { b.CustomMinimumSize = new Vector2(0, 32); return b; }   // the Fleet window's button: as wide as its words
    static Button Named(Button b, string full) { b.SetMeta(UiTest.FullName, full); return b; }

    void CharacterBlock(CharacterRecord c)
    {
        string name = S.CharName(c.Id);
        var status = c.Status;
        int id = c.Id;
        bool needed = EnemyTerms.Contains(id);
        using (Card(Ui.Panel, needed ? new Color(Ui.Gold, 0.5f) : Ui.Line, Ui.Gap))
        using (BesidePicture(LeaderPic(id, status == CharacterStatus.Free ? Ui.You : Look.Soft)))
        {
            // the name, its state and a way to find it on the map; then where and what, one line each
            var h = Ui.HBox(Ui.Block);
            var n = Ui.Label(name, "Strong", status != CharacterStatus.Free ? Bad : null, wrap: false);
            n.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            n.ClipText = true;
            h.AddChild(n);
            if (status != CharacterStatus.Free) h.AddChild(Ui.Tag(GameSession.StatusWords(c).ToUpperInvariant(), Bad)); // free is the normal case: no tag
            h.AddChild(Ui.Button("Show", () => GoToCharacter(id), "Centre the map where this leader is", "Link"));
            Add(h);
            // where they are, and their post only when they hold one (impeccable critique 2026-11-14: "Where: ... · Role: no post" on every card)
            string role = S.RoleOf(c);
            Line(S.WhereIsCharacter(c) + (role != "no post" ? $"   ·   {role}" : ""), status == CharacterStatus.Free ? Ui.Text2 : Bad, Ui.Small);
            var skills = Line(S.SkillsOf(c), Dim, Ui.Small);
            skills.TooltipText = Ui.Wrap(S.CapabilityOf(c) + "\n" + LeaderHelp);
            skills.MouseFilter = MouseFilterEnum.Stop;
            skills.MouseDefaultCursorShape = CursorShape.Help;
            if (TrainTabLine(c) is string train) Line(train, Look.Quiet, Ui.Small); // who they train or learn from (Train Talent design piece 4)
            foreach (var (seq, p) in S.PendingOrdersOfCharacter(id)) OrderLine(seq, $"Ordered: {p}", Ui.Small);
            // two small buttons on one line; the card already names the leader (the full words stay on the button for the playtest)
            var acts = Ui.HBox(Ui.Block);
            if (CanMoveAlone(c)) acts.AddChild(Small(Named(Ui.Button("Move...", () => StartCharMove(id), $"Move {name} alone: then click a destination system. The route and the arrival day are shown before you confirm."), $"Move {name}...")));
            if (CanJoin(c)) acts.AddChild(Small(Named(Ui.Button("Mission...", () => OpenPlanner(c.System, id), $"Send {name} on a mission: pick the kind, more team members at the same system, and the target."), $"Send {name} on a mission...")));
            else if (S.PendingMissionOf(id) is { } pm) OrderLine(pm.Sequence, $"Ordered: {GameSession.KindWords(pm.Kind, Me, MergedUprising)} on {pm.Target}", Ui.Small);
            if (acts.GetChildCount() > 0) { Add(Ui.Space(Ui.Gap)); Add(acts); }
            else acts.Free(); // never added to the tree: free it, or it leaks a node on every refresh (QA-70)
        }
    }

    /// <summary>What the core's MoveCharacter accepts (free or injured, standing alone, not travelling); the core still judges the order.</summary>
    bool CanMoveAlone(CharacterRecord c) =>
        (c.Status is CharacterStatus.Free or CharacterStatus.Injured) && c.AttachedFleet == 0 && c.Transit == null && c.System != null && !Cm.IsOnMission(c.Id);

    void GoToCharacter(int id)
    {
        if (Cm.Get(id) is not { } c) return;
        string sys = S.MapPlaceOf(c);
        if (sys != null && G.TryFindSystem(sys, out int idx)) _view.Centre(idx);
    }

    string LeaderLine(CharacterRecord c) =>
        c == null ? "none" : $"{S.CharName(c.Id)} (leadership {Cm.EffectiveSkill(c, Skill.Leadership)}){(c.Status == CharacterStatus.Free ? "" : " - " + GameSession.StatusWords(c) + ", gives no bonus")}";

    // ================================================================== a fleet's officers: the fleet window's posts take a leader by drag only (Paul 2026-11-22)

    void Attach(CharacterRecord c, Fleet f, CharacterPost post)
    {
        string name = S.CharName(c.Id);
        string what = post == CharacterPost.None ? $"Attach {name} to {S.NameOf(f)} as a passenger" : $"Attach {name} to {S.NameOf(f)} as {GameSession.PostWords(post)}";
        int cid = c.Id, fid = f.Id;
        S.TrackCharacter(cid, fid, S.Game.Submit(seq => new AttachCharacterOrder(seq, Me, cid, fid, post)), what);
        Sent(char.ToLowerInvariant(what[0]) + what[1..], f.At);
    }

    void Detach(CharacterRecord c, Fleet f)
    {
        string name = S.CharName(c.Id);
        int cid = c.Id;
        S.TrackCharacter(cid, f.Id, S.Game.Submit(seq => new DetachCharacterOrder(seq, Me, cid)), $"Detach {name} from {S.NameOf(f)}");
        Sent($"detach {name} from {S.NameOf(f)}", f.At);
    }

    // ================================================================== a system's General and the characters there

    void CharactersAtSystem(string name, bool mine)
    {
        var here = S.MyCharacters.Where(c => c.Status != CharacterStatus.Dead && Cm.LocationOf(c) == name).ToList();
        var gen = Cm.SystemGeneralOf(name);
        if (gen != null && gen.Side != Me) gen = null; // only the player's own
        if (!mine && here.Count == 0 && gen == null) return;
        Heading("Leaders here");   // the word of the Leaders tab, Needs you and the Ground window (review 21)
        if (mine || gen != null)
        {
            // a General takes or leaves the post only by a drag in the Ground window, never by a click here (Paul 2026-11-22, UI review 4)
            var g = Line($"System General: {LeaderLine(gen)}", gen == null ? Dim : Good, 13);
            if (mine) Tip(g, gen == null ? $"Drag a leader onto the General post in Ground at {name}." : $"Drag them off the General post in Ground at {name} to release them.");
            if (gen != null) foreach (var (seq, p) in S.PendingOrdersOfCharacter(gen.Id)) OrderLine(seq, $"Ordered: {p}", 13);
        }
        if (here.Count == 0) { Line("None of your leaders is here.", Dim, 13); return; }
        foreach (var c in here)
        {
            var rc = c;
            string cname = S.CharName(c.Id);
            string where = c.Status == CharacterStatus.Captured ? "prisoner of the enemy" : c.AttachedFleet != 0 ? S.RoleOf(c) : S.RoleOf(c) == "no post" ? "standing here" : S.RoleOf(c);
            Line($"{cname} - {GameSession.StatusWords(c)}, {where}. Leadership {Cm.EffectiveSkill(c, Skill.Leadership)}.", c.Status == CharacterStatus.Free ? null : Bad, 13);
            if (c.Id != gen?.Id) foreach (var (seq, p) in S.PendingOrdersOfCharacter(c.Id)) OrderLine(seq, $"Ordered: {p}", 13);
            if (CanMoveAlone(c)) Act($"Move {cname}...", () => StartCharMove(rc.Id), "Then click a destination system. The route and the arrival day are shown before you confirm.");
        }
    }

    void AssignGeneral(CharacterRecord c, string system)
    {
        string name = S.CharName(c.Id);
        int cid = c.Id;
        S.TrackCharacter(cid, -1, S.Game.Submit(seq => new AssignSystemGeneralOrder(seq, Me, cid, system)), $"Make {name} the General of {system}");
        Sent($"make {name} the General of {system}", system);
    }

    void ReleaseGeneral(CharacterRecord c, string system)
    {
        string name = S.CharName(c.Id);
        S.TrackCharacter(c.Id, -1, S.Game.Submit(seq => new ReleaseSystemGeneralOrder(seq, Me, system)), $"Release {name} as General of {system}");
        Sent($"release {name} as General of {system}", system);
    }

    // ================================================================== moving a character alone (rule: m5-characters-and-talent §Moving a character alone)

    void StartCharMove(int id)
    {
        _moveChar = id; _moveFleet = -1; _moveHq = false;
        _view.PickMode = true;
        _mgLayer.Visible = true;   // only a fleet's move sets the windows aside (Ponytail on #348)
        _moveBanner = $"Move {S.CharName(id)}: click a destination system (Esc cancels)";
        _panelDirty = true; _panelTimer = 0;
        RefreshTop();
    }

    void UpdateCharPreview()
    {
        if (Cm.Get(_moveChar) is not { } c || c.System == null || c.Transit != null) { CancelMove(); return; }
        string name = S.CharName(c.Id);
        _moveWarn = false;
        int h = _view.Hovered;
        if (h < 0 || G.Systems[h].Name == c.System)
        {
            _view.PathPreview = null;
            _moveBanner = $"Move {name}: click a destination system (Esc cancels)";
        }
        else
        {
            string to = G.Systems[h].Name;
            var pr = Fm.FindPath(c.System, to, Cm.Params.CharacterSpeed); // the path the core's MoveCharacter will use
            if (pr.Ok)
            {
                _view.PathPreview = pr.Systems;
                _view.PathColor = RouteBlue;
                // what the player's picture shows at the end of the trip, on its own amber line (rule: m5-characters-and-talent §Moving a character alone, Caught on arrival)
                string caught = CaughtWarning(name, to);
                _moveWarn = caught != null;
                _moveBanner = $"{name} to {to}: {pr.TotalTicks} days, arrives day {S.Game.Day + pr.TotalTicks}. Click to confirm." + (caught != null ? "\n" + caught : "");
            }
            else { _view.PathPreview = null; _moveBanner = $"No route from {c.System} to {to}."; }
        }
        RefreshTop();
    }

    void OnCharPicked(int idx)
    {
        if (Cm.Get(_moveChar) is not { } c || c.System == null) { CancelMove(); return; }
        string to = G.Systems[idx].Name;
        if (to == c.System) return;
        string name = S.CharName(c.Id);
        int cid = c.Id;
        var pr = Fm.FindPath(c.System, to, Cm.Params.CharacterSpeed);
        ReplaceLeaderMove(cid); // the last move given wins (QA-99)
        long moveSeq = S.TrackCharacter(cid, -1, S.Game.Submit(seq => new MoveCharacterOrder(seq, Me, cid, to)), $"Move {name} to {to}");
        if (pr.Ok) S.PlanCharacterMove(cid, new GameSession.PlannedMove(to, pr.Systems.Select(i => G.Systems[i].Name).ToList(), pr.TotalTicks, S.Game.Day + pr.TotalTicks, moveSeq));
        S.Say($"Order sent: move {name} to {to}.", MsgKind.Info, to);
        AddLogItem(S.Messages[^1], false);
        CancelMove();
    }

    /// <summary>Routes of the player's characters travelling alone (and the trips just ordered), for the map. Own side only.</summary>
    IEnumerable<(IReadOnlyList<string> Path, int HopIndex, bool Planned)> CharacterRoutes()
    {
        foreach (var c in S.MyCharacters)
        {
            if (c.AttachedFleet == 0 && c.Transit is { } t)
                yield return (t.Path, t.HopIndex, false);
            else if (S.PlannedCharacterMoveOf(c.Id) is { } pm)
                yield return (pm.Path, 0, true);
        }
    }
}
