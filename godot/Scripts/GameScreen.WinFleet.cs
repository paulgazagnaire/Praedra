using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;
using Praedra.Core.Missions;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Battle;
using Praedra.Core.Defenses;
using RejectReason = Praedra.Core.Clock.RejectReason;
using UnloadRegimentsOrder = Praedra.Core.Clock.UnloadRegimentsOrder;
using LoadRegimentsOrder = Praedra.Core.Clock.LoadRegimentsOrder;
using UnloadSquadronsOrder = Praedra.Core.Clock.UnloadSquadronsOrder;
using LoadSquadronsOrder = Praedra.Core.Clock.LoadSquadronsOrder;
using TransferShipsOrder = Praedra.Core.Clock.TransferShipsOrder;
using MergeFleetsOrder = Praedra.Core.Clock.MergeFleetsOrder;
using SplitFleetOrder = Praedra.Core.Clock.SplitFleetOrder;
using SendRegimentOrder = Praedra.Core.Clock.SendRegimentOrder;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// A fleet's window, Paul's Paper design (fleet-new-frame-1 to -4, 2026-11-23; export praedra/specs/ui/paper/fleet-new-2026-11-23/), in
/// the Infrastructure window's look. One column, so three fleets stand side by side. The head: the name, the window buttons, the status with
/// a 2 px bar (where it is, or how far along its trip). A strip of tabs: Command (its orders, its behaviour, its three posts, its
/// passengers), Ships, Fighters and Troops. Everything it holds is a card, three a row: a picture on the darker surface, the name under it
/// (a ship adds its cargo and hull). The buttons of a tab sit under its cards (Unload, Load, Ground at the planet). What the design left out
/// is a plain button (2026-11-22): Merge under the actions, Split and Scrap under the ship cards; right-clicks on the head and on a ship are
/// shortcuts to the same.
/// Several fleets are picked on the map with Shift+click, and a right-click on a system sends them there (Paul's pick: move only). Every
/// order is one the core already has, judged when the clock moves. Screens only.
/// </summary>
public partial class GameScreen
{
    const int FleetListW = 150;   // the Ground window's fleet rows, two to a row
    const int FleetBodyW = MgWidth - 34 - 4;   // the window's page (BodyWidth of a one-column window)
    // a card, as Paul's frame of 2026-12-14 ("ui-update-dec-14-columns"): its picture tile 136 x 80 on the darker surface, 4 px, its name;
    // three a row, 16 px between rows. Across, the design's page is 425 px (8.5 px between cards); here the scroll grabber keeps 4 px of it
    const int CardW = 136, CardPicH = 80;
    const int CardGapX = (FleetBodyW - 3 * CardW) / 2, CardGapY = 16;
    const int LeaderNameH = 2 * 20;   // a leader's name area: two 20 px lines, whatever the name (Paul 2026-12-19, "card-leader-reference")
    // a leader's card, Paul's CardLeader component (Paper "CardLeaderUpdated", 2026-12-19): 128 x 133, the card colour in a 1 px line,
    // radius 2; the picture 120 x 72 4 px in, 8 px, the name's two 20 px lines, 9 px under them (8 and the line). An empty post is as big.
    const int LeaderCardW = 128, LeaderCardH = 4 + LeaderArt.H + 8 + LeaderNameH + 9;
    const int WideEmptyH = 100;   // the design's full-width "Drop regiments here to load them" (the frames of 2026-11-28: 100 px)

    static readonly string[] HitNames = { "shield generator", "weapons", "hold beam", "sub-light engines", "jump drive", "damage control" };

    List<Fleet> MyFleets() => S.Game.State.Fleets.Values.Where(f => f.Side == Me).OrderBy(f => f.Id).ToList();

    /// <summary>F: the window of the fleet selected on the map; with none selected, the drawer's list of fleets.</summary>
    internal void OpenFleets()
    {
        if (S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var f) && f.Side == Me) OpenMgmt(MgKind.Fleet, fleet: f.Id);
        else ShowTab(DrawerTab.Fleets);
    }

    // ================================================================== several fleets on the map (Paul 2026-11-21: move only)

    /// <summary>Shift+click on one of your fleets on the map: it joins the fleets picked, or leaves them. The fleet selected before counts
    /// as the first one picked.</summary>
    void ShiftPickOnMap(int id)
    {
        if (!S.Game.State.Fleets.TryGetValue(id, out var f) || f.Side != Me) return;
        var picks = _view.PickedFleets;
        if (picks.Count == 0 && _view.SelectedFleet >= 0 && _view.SelectedFleet != id && S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var sel) && sel.Side == Me)
            picks.Add(_view.SelectedFleet);
        if (!picks.Add(id)) picks.Remove(id);
        _view.QueueRedraw(); _fleets.QueueRedraw();
        if (picks.Count > 1) Toast($"{Ui.Count(picks.Count, "fleet", "fleets")} picked: right-click a system to send them there. Esc lets them go.", MsgKind.Info);
    }

    /// <summary>Shift+click on a marker several fleets of yours share (Paul 2026-11-22): they all join the fleets picked, or all leave when
    /// they all were. The fleet selected before counts as the first one picked, as for one fleet.</summary>
    void ShiftPickGroup(IReadOnlyList<int> ids)
    {
        var mine = ids.Where(id => S.Game.State.Fleets.TryGetValue(id, out var f) && f.Side == Me).ToList();
        if (mine.Count == 0) return;
        var picks = _view.PickedFleets;
        if (picks.Count == 0 && _view.SelectedFleet >= 0 && !mine.Contains(_view.SelectedFleet) && S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var sel) && sel.Side == Me)
            picks.Add(_view.SelectedFleet);
        if (mine.All(picks.Contains)) foreach (int id in mine) picks.Remove(id);
        else foreach (int id in mine) picks.Add(id);
        _view.QueueRedraw(); _fleets.QueueRedraw();
        if (picks.Count > 1) Toast($"{Ui.Count(picks.Count, "fleet", "fleets")} picked: right-click a system to send them there. Esc lets them go.", MsgKind.Info);
    }

    (string Text, Action Do)[] _groupMenu;
    PopupMenu _groupPopup;

    /// <summary>
    /// A click on a marker several fleets of yours share (Paul's pick 2026-11-22, "Open a list of the fleets"): a short list of them by the
    /// click, each with its ships and its behaviour; picking one selects it and opens its Fleet window (Paul 2026-11-23: "the fleet window
    /// opens", not the window on the right).
    /// </summary>
    void ShowFleetGroup(IReadOnlyList<int> ids, Vector2 at)
    {
        var items = ids.Select(id => S.Game.State.Fleets.TryGetValue(id, out var f) && f.Side == Me ? f : null).Where(f => f != null)
            .Select(f => ($"{S.NameOf(f)}   {Ui.Count(f.Ships.Count, "ship", "ships")} · {(IsElusive(f) ? "Elusive" : "Defensive")}", (Action)(() => OpenFleetFromMap(f.Id))))
            .ToArray();
        if (items.Length == 0) return;
        _groupMenu = items;
        var pm = new PopupMenu { Theme = Ui.WindowTheme };   // the windows' look, as the window menus
        for (int i = 0; i < items.Length; i++) pm.AddItem(items[i].Item1, i);
        pm.IdPressed += id => items[(int)id].Item2();
        pm.PopupHide += () => { if (_groupPopup == pm) _groupPopup = null; pm.QueueFree(); };
        AddChild(pm);
        _groupPopup = pm;
        pm.Popup(new Rect2I((Vector2I)(_view.GetGlobalTransform() * at + new Vector2(10, 6)), Vector2I.Zero));
    }

    /// <summary>A fleet of yours opened from the map (a row of a group's list, or a double-click on its marker, Paul 2026-11-23): it is
    /// selected on the map and its Fleet window opens; the window on the right stays as it was.</summary>
    void OpenFleetFromMap(int id)
    {
        if (!S.Game.State.Fleets.TryGetValue(id, out var f) || f.Side != Me) return;
        _view.SelectedFleet = id;
        OnViewChanged();
        OpenMgmt(MgKind.Fleet, fleet: id);
    }

    /// <summary>Let the fleets picked on the map go. True if there were any.</summary>
    bool ClearMapPicks()
    {
        if (_view.PickedFleets.Count == 0) return false;
        _view.PickedFleets.Clear();
        _view.QueueRedraw(); _fleets.QueueRedraw();
        return true;
    }

    /// <summary>
    /// A right-click on a system sends the fleets picked on the map there (the selected fleet leads if it is one of them), or the fleet
    /// selected when none is picked, each its own way, as Move and a click would: a path through a known trap still waits for a choice.
    /// Shift+right-click starts the move with that system as a waypoint; while a fleet move is being chosen, a right-click is a left click
    /// (Shift adds a waypoint, a plain one sends). rule: m1-travel §Path rule.
    /// </summary>
    void OnMapRightClick(int idx)
    {
        if (idx < 0) return;
        if (InMoveMode) { if (_moveFleet >= 0) OnSystemPicked(idx); return; }
        var picks = _view.PickedFleets;
        var ids = picks.Count == 0 ? (_view.SelectedFleet >= 0 ? new List<int> { _view.SelectedFleet } : new List<int>())
            : picks.OrderBy(x => x == _view.SelectedFleet ? 0 : 1).ThenBy(x => x).ToList();   // a fleet Shift+clicked out stays out (Ponytail on #348)
        string to = G.Systems[idx].Name;
        var fs = ids.Select(i => S.Game.State.Fleets.TryGetValue(i, out var f) ? f : null).Where(f => f != null && f.Side == Me && Still(f) && f.At != to).ToList();
        if (fs.Count == 0) return;
        StartMoveMany(fs);
        OnSystemPicked(idx);
    }

    // ================================================================== the window

    /// <summary>
    /// Paul's design: the head (name, buttons, status), the strip of tabs, then the open tab on the lighter surface. Command is first: the
    /// orders are there. A ship picked keeps the Ships tab in front; Shift+click picks several, to split them off or scrap them together.
    /// </summary>
    void FleetWin(MgWin w, Fleet f)
    {
        bool still = Still(f);
        FleetHead(w, f, still);
        if (w.Min) return;

        var aboardF = FightersAboard(f);
        var aboardR = S.Host.Troops.RegimentsAboard(f);
        var riders = Cm.AttachedTo(f.Id).Where(c => c.Post == CharacterPost.None).OrderBy(c => S.CharName(c.Id), StringComparer.Ordinal).ToList();
        var eco = S.Host.Economy;
        var picked = LivePicks().Where(d => d.Kind == 'S' && f.Ships.Contains(d.Id)).Select(d => eco.Find(d.Id)).Where(o => o != null).ToList();
        int fighters = aboardF.Count + f.Squadrons.Count, regiments = aboardR.Count;
        // the tab counts, as the design: ships, and fighters and troops out of their room ("8/16"). The ship count takes the colour of its
        // most damaged ship (amber under half its hull, red under a quarter), as the ship rows do, so damage shows on any tab (UI review 6)
        float worst = WorstHull(f);
        Color? shipsInk = HullInk(worst);
        FleetStrip(w,
            ("Command", null, null, () => CommandTab(f, riders)),
            ("Ships", f.Ships.Count.ToString(), shipsInk, () => ShipsTab(f, still, picked)),
            ("Fighters", RoomCount(fighters, Fm.FreeBerths(f) + aboardF.Count), null, () => FightersAboardTab(f, aboardF)),
            ("Troops", RoomCount(regiments, Fm.FreeTroopSlots(f) + regiments), null, () => TroopsAboardTab(f, aboardR.Select(a => a.Regiment).ToList())));
        // the tinted count is never colour alone (C6, UI review 7): its cell says the damage in words, as the side panel's Ships line
        if (shipsInk != null && w.Pages.TryGetValue("Ships", out var shipsTab))
            shipsTab.Tab.TooltipText = Ui.Wrap(HullWords(HullState(f)).Trim() + " Amber: a ship under half its hull. Red: under a quarter.");
    }

    /// <summary>A hull's colour from what is left of it: red under a quarter, amber under half, else none (the caller's own ink).</summary>
    internal static Color? HullInk(float share) => share < 0.25f ? Ui.Danger : share < 0.5f ? Ui.Warn : null;

    /// <summary>"8/16" (what it carries out of its room); just the number with no room; nothing with neither.</summary>
    static string RoomCount(int have, int room) => room <= 0 ? (have == 0 ? null : have.ToString()) : $"{have}/{room}";

    // ================================================================== the head

    /// <summary>
    /// The head, on the darker surface, 16 px above and 24 px on the other sides (the frames of 2026-11-28): the name in Pixel Operator 32
    /// capitals with ⋮⋮ – × in #54638A, then 16 px under it the status line and its bar. The ⋮⋮ moves the window, as on every other window. A right-click anywhere on the head is a shortcut to Merge (also
    /// in Command) and to scrapping the fleet (also on Ships).
    /// </summary>
    void FleetHead(MgWin w, Fleet f, bool still)
    {
        var head = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };   // a left drag still moves the window (the head under it)
        head.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg));
        head.SetMeta(UiTest.FullName, $"Fleet head {f.Id}");
        RightClickMenu(head, () => HeadMenu(f).ToArray());
        var pad = Pad(FleetHeadPad, FleetHeadPad, HeadTop, FleetHeadPad);
        head.AddChild(pad);
        var parts = Boxed(new VBoxContainer(), HeadGap);
        pad.AddChild(parts);

        // ⋮⋮ moves the window, as on every other window (it no longer drags to merge: Merge is a button in Command, 2026-11-22); its dots
        // stay the mono ⋮⋮, Pixel Operator has no such glyph
        var grip = MoveGrip();

        var row = Boxed(new HBoxContainer(), NameGap);
        string upper = S.NameOf(f).ToUpperInvariant();
        float room = WidthOf(w) - 2 * EdgeW - 2 * FleetHeadPad - NameGap - 3 * WinButton - 2 * 4;
        int size = Ui.TitleSize(upper, room);
        if (Renaming(w)) row.AddChild(RenameBox(f, size));   // its name is being typed (GameScreen.FleetRename)
        else
        {
            var font = Ui.TitleFont;
            var name = Look.Words(upper, size, Look.Text);
            name.AddThemeFontOverride("font", font);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.SetMeta(UiTest.FullName, $"Fleet name {f.Id}");
            float wordsW = font.GetStringSize(upper, HorizontalAlignment.Left, -1, size).X;
            RenameOnDoubleClick(name, w, f, wordsW, cut: wordsW > room);
            row.AddChild(name);
        }
        row.AddChild(WinButtons(w, grip));
        parts.AddChild(row);
        if (!w.Min) parts.AddChild(FleetStatus(f, still, WidthOf(w) - 2 * EdgeW - 2 * FleetHeadPad));
        w.Head.AddChild(head);
    }

    /// <summary>
    /// "Status:" on the left and what the fleet is doing on the right, then at most one countdown ("Moving to Tiryal / ETA: 29 days",
    /// "Repairing at Charter / 8 days left"). The 2 px bar shows only under a countdown and measures it (Paul 2026-11-22: "In orbit shouldn't
    /// have a progress bar... Damaged, should display a repair progress bar"); with none its 2 px stay empty so the tabs never jump. Then each
    /// order it has, with Cancel. Its strength, slowest ship and anything else that holds are in the hover. Design:
    /// praedra/specs/ui/fleet-status-2026-11-22/status-design.md (UI review 6).
    /// </summary>
    /// <summary>A head's padding on the sides and below (the frames' 24 px) and above (16 px), the gap between the name and the status
    /// (16 px), the window's edge (1 px each side) and the gap between the status words.</summary>
    const int FleetHeadPad = 24, HeadTop = 16, HeadGap = 16, EdgeW = 1, StatusGap = 8;

    Control FleetStatus(Fleet f, bool still, float lineW)
    {
        var st = StatusOf(f, still);
        var v = Boxed(new VBoxContainer(), 8);   // the words, then 8 px down the bar (the frames of 2026-11-28)
        v.MouseFilter = MouseFilterEnum.Pass;
        v.TooltipText = Ui.Wrap(st.Tip);
        v.SetMeta(UiTest.FullName, $"Fleet status {f.Id}");
        var line = Boxed(new HBoxContainer(), StatusGap);
        line.AddChild(Look.Words("Status:", 12, Look.Text, true));
        // what and where, then the countdown on the same line when both fit ("Repairing at Charter / 12 days left"); when they don't
        // ("Blockading Brushfield / Repair: 240 days"), the countdown drops to a line of its own, so the place is never cut for it
        float Wide(string t) => Look.Width(t, 12);
        float need = Wide("Status:") + st.Words.Select((t, i) => StatusGap + Wide(t) + (i > 0 ? Wide("/") + StatusGap : 0)).Sum();
        bool split = st.Words.Count > 1 && need > lineW;
        Label Part(int i)
        {
            var l = Look.Words(st.Words[i], 12, i == 0 && st.Note ? Ui.Warn : Look.Quiet);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            l.HorizontalAlignment = HorizontalAlignment.Right;
            if (i == 0)
            {
                // the first part takes the room left, against the right edge, and is cut with "…" rather than widen the window
                l.ClipText = true;
                l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            }
            else l.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            return l;
        }
        line.AddChild(Part(0));
        for (int i = 1; i < st.Words.Count && !split; i++)
        {
            line.AddChild(Look.Words("/", 12, Look.Quiet));
            line.AddChild(Part(i));
        }
        v.AddChild(line);
        for (int i = 1; i < st.Words.Count && split; i++) v.AddChild(Part(i));
        var bar = new ThinBar { Share = st.Share ?? 0, Fill = st.Ink, Track = st.Share == null ? Colors.Transparent : Look.Divider, CustomMinimumSize = new Vector2(0, 2) };
        bar.SetMeta(UiTest.FullName, $"Fleet status bar {f.Id}");
        bar.SetMeta("shown", st.Share != null);
        v.AddChild(bar);
        // a pursuit is the one trip that can be called off on the way. rule: m7-pursuit §4
        if (S.PursuitOf(f) is { } chase && f.At == null && !S.TurningBack(f))
        {
            var back = Ui.Button("Turn back", () => TurnBack(f), TurnBackTip(chase), "Chip");
            back.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
            v.AddChild(Ui.Space(4));
            v.AddChild(back);
        }
        var orders = S.PendingOrdersOf(f.Id, incoming: true).ToList();
        if (orders.Count > 0)
        {
            var ov = Boxed(new VBoxContainer(), 4);
            foreach (var (seq, pend) in orders) OrderLine(seq, $"Ordered: {pend}", 12, ov);
            v.AddChild(Ui.Space(4));
            v.AddChild(ov);
        }
        return v;
    }

    /// <summary>A fleet's status: the words (what and where, then one countdown), the bar's share (null = no bar) and colour, whether the
    /// first words are today's amber note, and the hover.</summary>
    record struct FleetState(List<string> Words, float? Share, Color Ink, bool Note, string Tip);

    /// <summary>
    /// What the fleet is doing. The first part is the first that holds: moving, merging, leaving, today's note (retreated, held, stopped,
    /// could not join), blockading, repairing, in orbit. The countdown is the trip, else the repair, else the harvest wait. Everything else
    /// that holds goes in the hover. Design: specs/ui/fleet-status-2026-11-22/status-design.md §2.
    /// </summary>
    FleetState StatusOf(Fleet f, bool still)
    {
        string slow = SlowestShip(f);
        var rep = RepairOf(f);
        int hurt = DamagedShips(f);
        string more = $"\nStrength {Fm.StrengthOf(f):0}: how hard it hits, its damage rate against three Mandates with its damage counted (three Decrees score about 65)."
            + (slow != null ? $"\nSlowest ship: {slow}, which sets the fleet's speed." : "");
        if (f.Transit is { } t)
        {
            string to = t.Path[^1];
            int total = Math.Max(1, t.HopTicks.Sum()), left = DaysLeft(t);
            string go = f.JoinFleet is int j && j > 0 && S.Game.State.Fleets.TryGetValue(j, out var jf) && jf.Side == Me ? $"Moving to join {S.NameOf(jf)}" : S.PursuitOf(f) is { } chase ? $"Chasing them to {chase.To}" : $"Moving to {to}";
            // rule: m4-retreat-damage-repair §5: no repair while moving
            string hurtWords = hurt > 0 ? $" Its {Ui.Count(hurt, "damaged ship", "damaged ships")} repair only once it stops." : "";
            return new(new List<string> { go, left <= 1 ? "ETA: tomorrow" : $"ETA: {left} days" }, 1f - left / (float)total, Ui.You, false,
                $"{S.NameOf(f)} is flying to {to}: it arrives on day {GameSession.ArrivalDay(t)}. The bar shows how far along it is." + hurtWords + more);
        }
        if (_moved.TryGetValue(new Drag('M', f.Id).Key, out var mto))
            return new(new List<string> { char.ToUpperInvariant(mto.Words[0]) + mto.Words[1..] }, null, Ui.You, false, $"{S.NameOf(f)} {mto.Words} when the clock moves." + more);
        // every ship moved into other fleets here: it acts as a merge (Paul 2026-11-24). rule: m3-fleets §Fleet invariant 1
        if (AllShipsLeave(f))
            return new(new List<string> { $"Merges into {LeavesInto(f)}" }, null, Ui.You, false,
                $"All of {S.NameOf(f)}'s ships join {LeavesInto(f)} when the clock moves, so {S.NameOf(f)} is then gone, as after a merge; its leaders join the fleet its last ship joins. Cancel a ship's move to keep it." + more);
        if (S.PlannedMoveOf(f.Id) is { } pm)
        {
            int days = Math.Max(1, pm.ArrivalDay - S.Game.Day);
            string stops = rep is { } r0 && Math.Max(r0.Days, r0.FighterDays) > 0 ? $" Leaving stops its repairs ({Ui.Count(Math.Max(r0.Days, r0.FighterDays), "day", "days")} from whole here)." : "";
            return new(new List<string> { $"Leaves for {pm.To}", $"ETA: {Ui.Count(days, "day", "days")}" }, null, Ui.You, false,
                $"{S.NameOf(f)} leaves for {pm.To} when the clock moves and arrives on day {pm.ArrivalDay}." + stops + more);
        }

        // at a system: the first words, then the countdown (the repair, else the harvest wait)
        string first, tip;
        bool note = false;
        if (S.HuntOf(f.Id) is { } hunt)
        {
            first = $"Stuck until day {hunt.ArrivalDay}"; note = true;
            tip = $"The jump drives of {S.NameOf(f)} are hot from its flight and the enemy is after it: they reach {f.At} on day {hunt.ArrivalDay}, and it cannot leave before then. It repairs, and you can bring help.";
        }
        else if (TodayNote(f) is { } tn) { first = tn.Words; tip = tn.Tip; note = true; }
        else if (Blockading(f)) { first = $"Blockading {f.At}"; tip = $"{S.NameOf(f)} blockades {f.At}: the enemy's mines, refineries and yards there are stopped while it stays."; }
        else if (rep != null) { first = $"Repairing at {f.At}"; tip = ""; }
        else { first = $"In orbit at {f.At}"; tip = $"{S.NameOf(f)} is in orbit at {f.At}."; }
        var words = new List<string> { first };
        float? share = null;
        var ink = Ui.You;
        if (rep is { } r)
        {
            string where = r.Fast ? $"{S.NameOf(f)} is repaired at your shipyard at {f.At}, every {Ui.Count(r.Period, "day", "days")}"
                : $"No working shipyard of yours at {f.At}, so a repair comes only every {r.Period} days";
            string Countdown(int d) => first.StartsWith("Repairing", StringComparison.Ordinal) ? $"{Ui.Count(d, "day", "days")} left" : $"Repair: {Ui.Count(d, "day", "days")}";
            string craft = r.FighterDays > 0 ? $" Its fighters get one craft back per repair: {Ui.Count(r.CraftLost, "craft", "craft")} short, all back on day {S.Game.Day + r.FighterDays}." : "";
            // the design's order (UI review 7): the hull's days with the most damaged ship's bar; else the broken parts, no bar; else the
            // fighters' days, no bar (the bar is a ship's hull, never the fighters)
            if (r.Days > 0)
            {
                // the bar is the most damaged ship's hull: the one the days count for, coloured as the Ships tab and the side panel (UI review 6)
                words.Add(Countdown(r.Days));
                share = r.Worst;
                ink = HullInk(r.Worst) ?? Ui.You;
                tip += (tip == "" ? "" : " ") + $"{where}: its hull is whole on day {S.Game.Day + r.Days}. The bar is its most damaged ship's hull." + (r.Fast ? " Leaving stops the repairs." : "")
                    + (r.Broken > 0 ? $" {Ui.Count(r.Broken, "broken part", "broken parts")}: each repair may fix one, by chance." : "") + craft;
            }
            else if (r.Broken > 0)
            {
                // hull whole, only broken parts: each repair fixes one only on a dice roll (rule: m4-retreat-damage-repair §5), so no day
                words.Add(Ui.Count(r.Broken, "part broken", "parts broken"));
                tip += (tip == "" ? "" : " ") + $"The hull is whole. {where}, and each may fix one broken part, by chance." + craft;
            }
            else
            {
                words.Add(Countdown(r.FighterDays));
                tip += (tip == "" ? "" : " ") + $"Every ship is whole. {where}." + craft;
            }
        }
        else if (S.HarvesterRechargingUntil(f) is int ready && ready > S.Game.Day)
        {
            int cd = Math.Max(1, S.Host.Harvester.Params.CooldownDays);
            words.Add($"Harvest in {Ui.Count(ready - S.Game.Day, "day", "days")}");
            share = 1f - (ready - S.Game.Day) / (float)cd;
            tip += " " + S.HarvestWaitText(ready);
        }
        return new(words, share, ink, note, tip + more);
    }

    /// <summary>The lowest hull share among the fleet's ships (1 when all are whole or it has none).</summary>
    float WorstHull(Fleet f) => f.Ships.Select(S.Host.Economy.Find)
        .Select(o => o != null && Fm.ClassOf(o) is { } c && c.Hull > 0 ? o.Hull / (float)c.Hull : 1f).DefaultIfEmpty(1f).Min();

    /// <summary>Ships of the fleet that have lost hull or have a broken part.</summary>
    int DamagedShips(Fleet f) => f.Ships.Select(S.Host.Economy.Find).Count(o => o != null && Fm.ClassOf(o) is { } c && (o.Hull < c.Hull || (o.Hits?.Any(h => h > 0) ?? false)));

    /// <summary>
    /// The fleet's repair, read from the core: none while moving; a ship mends a tenth of its class hull per repair, every 2 days at a
    /// working shipyard of yours and every 30 days anywhere else; fighters get one craft back per repair; broken parts come back only by
    /// chance. Days = until its slowest ship's hull is whole (0 when only parts are broken); FighterDays = until every craft is back;
    /// Worst = the lowest hull share of its ships. rule: m4-retreat-damage-repair §5 (RepairModule.DaysToRepair, FastRepair, Period).
    /// </summary>
    (int Days, float Worst, int Broken, int FighterDays, int CraftLost, bool Fast, int Period)? RepairOf(Fleet f)
    {
        if (!Still(f)) return null;
        var rp = S.Host.Repair;
        var eco = S.Host.Economy;
        bool fast = rp.FastRepair(f.At, f.Side);
        if (rp.Rules.RepairNeedsYard && !fast) return null;
        int days = 0, broken = 0, fdays = 0, lost = 0;
        float worst = 1f;
        bool any = false;
        // the days come from the core's own repair query (Ponytail on #358: the screen never copies the timer)
        foreach (var o in f.Ships.Select(eco.Find))
        {
            if (o == null || Fm.ClassOf(o) is not { Hull: > 0 } c) continue;
            int hits = o.Hits?.Sum() ?? 0;
            broken += hits;
            if (hits > 0) any = true;
            if (o.Hull >= c.Hull) continue;
            any = true;
            days = Math.Max(days, rp.DaysToRepair(o, f.At) ?? 0);
            worst = Math.Min(worst, o.Hull / (float)c.Hull);
        }
        foreach (var q in FightersAboard(f).Concat(f.Squadrons.Select(eco.Find)))
        {
            if (q == null || q.CraftLost <= 0) continue;
            any = true;
            lost += q.CraftLost;
            fdays = Math.Max(fdays, rp.DaysToRepair(q, f.At) ?? 0);
        }
        return any ? (days, worst, broken, fdays, lost, fast, rp.Period(true, fast)) : null;
    }

    /// <summary>Your fleet stops the enemy's economy where it stands. rule: m1-forced-stop-and-blockade §Update 2026-10-12 (economic blockade).</summary>
    bool Blockading(Fleet f) => Still(f) && S.OwnerOf(f.At) is Side owner && owner != Me && S.Host.Fleets.IsEconomicBlockade(f.At, owner);

    /// <summary>
    /// What happened to the fleet on the last day, in amber words, until the clock moves on: it retreated, Hold beams kept it in a battle,
    /// an enemy stopped it, or the fleet it was to join had gone. The news keeps the story after that.
    /// </summary>
    (string Words, string Tip)? TodayNote(Fleet f)
    {
        var events = S.Fog.EventsFor(Me);
        int day = S.Game.Day - 1;
        (int Rank, string Words, string Tip)? best = null;
        void Take(int rank, string words, string tip) { if (best == null || rank < best.Value.Rank) best = (rank, words, tip); }
        for (int k = events.Count - 1; k >= 0 && events[k].Day >= day; k--)
            switch (events[k])
            {
                case FleetRetreated r when r.Fleet == f.Id:
                    Take(0, $"Retreated to {r.To}", $"{S.NameOf(f)} left the battle at {r.From} today and jumped to {r.To}. Its order is cancelled."); break;
                case FleetCreated c when c.Fleet == f.Id && c.Cause == FleetCreateCause.HoldBeamHeld:
                    Take(1, $"Held at {c.System}", $"Enemy Hold beams kept these ships in the battle at {c.System} when the rest of their fleet jumped away. They are now {S.NameOf(f)}."); break;
                case ForcedStop x when x.Fleet == f.Id:
                    Take(2, $"Stopped at {x.System}", $"An enemy fleet stopped {S.NameOf(f)} at {x.System} today. Its trip is cancelled: give it a new order."); break;
                case FleetJoinFailed j when j.Fleet == f.Id:
                    string into = S.Game.State.Fleets.TryGetValue(j.Into, out var jf) ? S.NameOf(jf) : "its fleet";
                    Take(3, $"Could not join {into}", $"{S.NameOf(f)} reached {j.System}, but {into} was not there, so they did not merge."); break;
            }
        return best is { } b ? (b.Words, b.Tip) : null;
    }

    /// <summary>Days until a trip ends: what is left of this hop and the hops after it.</summary>
    int DaysLeft(FleetTransit t) => t == null ? 0 : Math.Max(0, t.DueDay - S.Game.Day) + t.HopTicks.Skip(t.HopIndex + 1).Sum();

    /// <summary>The class of the fleet's slowest ship: the one with the largest trip time (rule: m1-travel §Rule, the slowest ship sets the speed).</summary>
    string SlowestShip(Fleet f)
    {
        var eco = S.Host.Economy;
        return f.Ships.Select(eco.Find).Where(o => o != null).OrderByDescending(Fm.SpeedOfShip).ThenBy(o => o.Class, StringComparer.Ordinal).FirstOrDefault()?.Class;
    }

    /// <summary>The head's right-click: merge another fleet into this one (those here join at once, the others fly here, closest first),
    /// then scrap the whole fleet. A shortcut: the same is on the Merge and Scrap fleet buttons.</summary>
    List<(string Text, Action Do)> HeadMenu(Fleet f)
    {
        if (!S.Game.State.Fleets.TryGetValue(f.Id, out var live) || !Still(live)) return new List<(string, Action)>();
        var lines = MergeLines(live);
        var ships = live.Ships.Select(S.Host.Economy.Find).Where(o => o != null && !_scrapped.Contains(o.Id)).ToList();
        if (ships.Count > 0) lines.Add(("Scrap the whole fleet...", () => AskScrap(ships, $"all {ships.Count} ships of {live.Name}", live.At)));
        return lines;
    }

    // ================================================================== the strip of tabs

    /// <summary>
    /// A strip cell's name and count: light (#B8C2E0) on the open cell and under the mouse, #54638A on the others, as the frames of
    /// 2026-11-28 draw them (R16, Paul: "the open tab is barely lighter than the rest"). A count in a meaning colour (a hull's amber) keeps
    /// it. Returns the repaint, for a cell pressed with no signal.
    /// </summary>
    static Action CellWords(Button cell, Label words, Label count = null)
    {
        bool over = false;
        void Paint()
        {
            var ink = cell.ButtonPressed || over ? Look.Text : Look.Soft;
            words.AddThemeColorOverride("font_color", ink);
            if (count != null) count.AddThemeColorOverride("font_color", ink);
        }
        cell.Toggled += _ => Paint();
        cell.MouseEntered += () => { over = true; Paint(); };
        cell.MouseExited += () => { over = false; Paint(); };
        Paint();
        return Paint;   // for a cell pressed without its signal
    }

    /// <summary>
    /// The tabs as the design's strip: cells 1 px apart on the line colour, the open one on the lighter surface so it joins the page under
    /// it; the name, and its count in the dim grey. Every page is built (so every drop place exists), only the open one shows. While a unit
    /// is dragged over a cell, it opens, so a drop can reach a page that was hidden.
    /// </summary>
    void FleetStrip(MgWin w, params (string Name, string Count, Color? Ink, Action Build)[] tabs)
    {
        if (w.Tab == null || !tabs.Any(t => t.Name == w.Tab)) w.Tab = tabs[0].Name;
        var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var lines = Look.Box(Look.Line);
        lines.ContentMarginTop = 1;   // the line above the cells
        strip.AddThemeStyleboxOverride("panel", lines);
        var h = Boxed(new HBoxContainer(), 1);   // the line between cells
        strip.AddChild(h);
        var group = new ButtonGroup();
        var prev = _into;
        foreach (var (name, count, ink, build) in tabs)
        {
            string tabName = name;
            var b = new Button { ToggleMode = true, ButtonGroup = group, ButtonPressed = name == w.Tab, FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand };
            b.AddThemeStyleboxOverride("normal", Look.Box(Look.Bg));
            b.AddThemeStyleboxOverride("hover", Look.Box(Look.CellHover));
            b.AddThemeStyleboxOverride("pressed", Look.Box(Look.Band));
            b.AddThemeStyleboxOverride("hover_pressed", Look.Box(Look.Band));
            b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            b.SetMeta(UiTest.FullName, $"Tab {w.Key} {name}");
            var row = Boxed(new HBoxContainer(), 8);
            var l = Look.Words(name, 12, Look.Text);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(l);
            Label c = null;
            if (count != null)
            {
                c = Look.Words(count, 12, ink ?? Look.Soft);
                c.SetMeta(UiTest.FullName, $"Tab {w.Key} {name} count");
                row.AddChild(c);
            }
            CellWords(b, l, ink == null ? c : null);
            // as the design: Command and Ships fit their words, the others share the rest (Fighters, Troops, Fleets); 8 px in from the
            // sides, 10 from the top (the frames of 2026-11-28)
            Fill(b, row, 8, 10);
            b.SizeFlagsHorizontal = name is "Fighters" or "Troops" or "Fleets" or "Team" or "Decoys" ? SizeFlags.ExpandFill : SizeFlags.Fill;   // the Mission window's two share the strip
            b.Pressed += () => { w.Tab = tabName; Fit(w); };
            // spring-loaded: hovering a dragged unit over a cell opens it
            b.SetDragForwarding(new Callable(),
                Callable.From((Func<Vector2, Variant, bool>)((_, _) =>
                {
                    if (w.Tab != tabName) { w.Tab = tabName; Callable.From(() => { if (IsInstanceValid(w.Panel)) Fit(w); }).CallDeferred(); }
                    return false;
                })), new Callable());
            h.AddChild(b);
            var page = Boxed(new VBoxContainer(), WinGap);
            page.SetMeta("page", name);
            w.Body.AddChild(page);
            w.Pages[name] = (page, b);
            _into = page;
            try { build(); } finally { _into = prev; }
        }
        w.Head.AddChild(strip);
        foreach (var (name, (page, _)) in w.Pages) page.Visible = name == w.Tab;
    }

    /// <summary>A part of a page: its title (16 px, with a dim count or note beside it) and what is under it, <paramref name="gap"/> apart.</summary>
    VBoxContainer FleetSection(string title, int gap, string note = null, string tip = null)
    {
        var v = Boxed(new VBoxContainer(), gap);
        var hd = Heading2(title, note);
        if (tip != null) { hd.TooltipText = Ui.Wrap(tip); hd.MouseFilter = MouseFilterEnum.Pass; }
        v.AddChild(hd);
        Add(v);
        return v;
    }

    // ================================================================== Command: orders, behaviour, posts, passengers

    void CommandTab(Fleet f, List<CharacterRecord> riders)
    {
        FleetSection("Fleet actions", 8).AddChild(FleetActions(f));

        // each fleet keeps its own answer (rule: m4-battle-classic §1.3, SetFleetOnContact {fleet, mode}, per fleet, Paul 2026-11-21)
        FleetSection("Fleet behavior", 8, tip: "What this fleet does when an enemy fleet arrives. Each fleet has its own setting.")
            .AddChild(BehaviorRow(f));

        var cmd = FleetSection("Fleet command", 16);
        var posts = Boxed(new HBoxContainer(), CardGapX);
        foreach (var post in S.FleetPosts)
        {
            var p = post;
            var col = Boxed(new VBoxContainer(), 8);
            col.CustomMinimumSize = new Vector2(CardW, 0);
            // the post's name, then Paul's info mark 4 px after it (his frame, 2026-11-28 evening): its hover card says what the post does
            var title = Boxed(new HBoxContainer(), 4);
            var cap = Look.Words(GameSession.PostWords(post), 12, Look.Text);
            cap.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            title.AddChild(cap);
            title.AddChild(InfoMark(PostTip(post), $"Post info {f.Id} {post}"));
            col.AddChild(title);
            var z = DropZone($"Fleet {f.Id} {post}", $"make {GameSession.PostWords(post)}", d => RefuseFleetPost(d, f, p), d => DropFleetPost(d, f, p));
            if (Cm.HolderOf(f.Id, post) is { } holder) z.Flow.AddChild(PostLeader(holder, f));
            else z.Flow.AddChild(EmptyCard(DropLeader));
            DragOnly(z.Box, f, $"to make them {GameSession.PostWords(post)}");
            col.AddChild(z.Box);
            posts.AddChild(col);
        }
        cmd.AddChild(posts);

        var pas = FleetSection("Passengers", 16, null, "Leaders who ride the fleet with no post: they travel with it.");
        var pz = DropZone($"Fleet {f.Id} Passengers", "take aboard", d => RefuseFleetPost(d, f, CharacterPost.None), d => DropFleetPost(d, f, CharacterPost.None));
        CardFlow(pz.Flow);
        foreach (var c in riders) pz.Flow.AddChild(PostLeader(c, f));
        if (riders.Count == 0) pz.Flow.AddChild(EmptyCard(DropLeader));
        DragOnly(pz.Box, f, "to take them aboard");
        pas.AddChild(pz.Box);

        if (Mm.Params.OrbitMissions) FleetSpecialForces(f);

        // leaders and fleets sent to join it from other systems (m5 §Moving a character alone, m3 §Joining a fleet on arrival)
        var ls = Cm.All.Where(c => c.Side == Me && c.JoinFleet == f.Id && c.JoinByOrder && c.Transit != null).OrderBy(c => c.Id).ToList();
        var fs = S.Game.State.Fleets.Values.Where(x => x.Side == Me && x.JoinFleet == f.Id && x.Transit != null).OrderBy(x => x.Id).ToList();
        if (ls.Count + fs.Count > 0)
        {
            var way = FleetSection("On the way", 16, (ls.Count + fs.Count).ToString(), $"Sent to join {S.NameOf(f)} from other systems. They take their place when they arrive.");
            var flow = CardFlow(new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore });
            bool hand = Me == Side.Hand;
            foreach (var c in ls)
            {
                string name = S.CharName(c.Id);
                flow.AddChild(FleetCard(LeaderFacePic(c.Id), GameSession.CardName(name), Arrives(c.Transit, c.JoinPost != CharacterPost.None ? $"to be {GameSession.PostWords(c.JoinPost)}" : null), ghost: true, leader: true));
            }
            foreach (var x in fs) flow.AddChild(FleetCard(UnitPic(UnitIcon.Kind.Ship, hand, 2, Ui.You), S.NameOf(x), Arrives(x.Transit, $"{Ui.Count(x.Ships.Count, "ship", "ships")}, to merge"), ghost: true));
            way.AddChild(flow);
        }
        // where the leaders to drag stand, and where they land (UI review 4), as the design's Ground button of the other tabs
        if (GroundButton(f, "Command") is { } ground) Add(ground);
    }

    /// <summary>
    /// The special forces riding the fleet, in its leader section (New: m5-missions §Spying from orbit 1, Paul 2026-11-27): at most
    /// FleetSpecialForcesMax, the count beside the title. A drag from the planet's Command tab takes one aboard where the fleet stands; a drag
    /// back onto any planet's Command tab here lands it, held or not (Paul 2026-11-27: special forces only in Command tabs). A team of them sent on a mission from here works from orbit: over the
    /// fleet's own system each guard's chance to spot it is halved (§Spying from orbit 3).
    /// </summary>
    void FleetSpecialForces(Fleet f)
    {
        var aboard = Mm.SpecialForcesAboard(f).OrderBy(o => o.Id).ToList();
        int max = Mm.Params.FleetSpecialForcesMax;
        bool still = Still(f) && !S.IsDestroyed(f.At);
        var sec = FleetSection("Special forces", 16, $"{aboard.Count}/{max}",
            $"Agents riding the fleet, at most {max} a fleet. They take no troop room and don't slow the fleet. Right-click one to send it on a mission: a team made only of "
            + $"special forces aboard this fleet works from orbit, where each guard's chance to spot it is halved while the fleet stays.");
        var sz = DropZone($"Fleet {f.Id} SpecialForces", "take aboard", d => RefuseSfOnto(d, f), d => DropSfOnto(d, f));
        CardFlow(sz.Flow);
        int shown = 0;
        foreach (var o in aboard)
        {
            Drag? d = SfReady(o) && still ? new Drag('F', o.Id) : null;
            if (d is { } dd && _moved.ContainsKey(dd.Key)) continue;
            string name = S.SpecialForceName(o.Id);
            var card = FleetCard(UnitPic(UnitIcon.Kind.Agent, Me == Side.Hand, 1, SfReady(o) ? Ui.You : Look.Soft, o.Class), name, SpecialForceState(o));
            card.TooltipText = Ui.Wrap(name + (ClassTip(o.Class) is string ct ? "\n" + ct : "")
                + (d != null ? $"\nRight-click to send it on a mission from orbit. Drag it onto the Command tab of {f.At} to land it." : ""));
            if (d is { } drag) { card.SetMeta(UiTest.FullName, drag.Key); MakeDraggable(card, new List<Drag> { drag }, name); MissionMenu(card, f.At, null, o.Id); }
            else if (S.MissionOfSpecialForce(o.Id) != null) RecallMenu(card, null, o.Id);
            sz.Flow.AddChild(card);
            shown++;
        }
        if (shown == 0) sz.Flow.AddChild(EmptyCard("Drop special forces here", FleetBodyW, WideEmptyH));
        sz.Box.TooltipText = Ui.Wrap(!still ? $"{S.NameOf(f)} is travelling: special forces board where it stands."
            : f.Ships.Count == 0 ? $"{S.NameOf(f)} has no ships: special forces ride ships, not fighters."
            : $"Drag special forces here from the Command tab of {f.At} to take them aboard.");
        sec.AddChild(sz.Box);
        if (still && aboard.Any(SfReady))
        {
            var bar = ButtonRow();   // as the planet's Command tab: the button hugs its words
            bar.AddChild(FleetAction("Send a mission...", $"Mission from {S.NameOf(f)}", () => { CloseSectorView(); OpenPlanner(f.At); },
                $"Pick a team from the special forces aboard (and anyone standing at {f.At}), the kind of mission and the target."));
            Add(bar);
        }
    }

    /// <summary>
    /// The fleet's orders, as the design: Bombardment ▾ (military, civilian or everything), Invasion, Move; and the harvester's strike when
    /// it is in the fleet. A button that can't act is greyed and its hover says why. The core judges each order when the clock moves.
    /// rule: m3-fleets §Orders, m4-bombardment, m4-invasion, m5-harvester §2.
    /// </summary>
    Control FleetActions(Fleet f)
    {
        // Paul's row (2026-11-22, Q2 B): Bombardment ▾, Invasion, Move; Merge alone under it (and the harvester's strike beside it)
        var bar = Boxed(new VBoxContainer(), 8);
        var hit = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        var go = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var row in new[] { hit, go }) { row.AddThemeConstantOverride("h_separation", 8); row.AddThemeConstantOverride("v_separation", 8); bar.AddChild(row); }
        bool still = Still(f);
        string travelling = $"Travelling: give this order when it reaches {f.Transit?.Path[^1] ?? "its destination"}.";
        // a fleet that merges away today takes no order of its own: the core would refuse it once the fleet is gone (P2, review 18)
        string gone = MergesAwayWhy(f);
        bool canHit = gone == null && CanAttackHere(f);
        int regs = S.Host.Troops.RegimentsAboard(f).Count;
        string hitWhy = gone ?? (canHit ? null : AttackWhyNot(f));

        hit.AddChild(MenuAction("Bombardment", "Fleet Bombard", !canHit ? Array.Empty<(string, Action)>() : new (string, Action)[]
        {
            ("Military targets: regiments and defences", () => { Bombard(f, BombardCategory.Military); MgRefreshSoon(); }),
            ("Civilian targets: the planet's support", () => { Bombard(f, BombardCategory.Civilian); MgRefreshSoon(); }),
            ("Everything", () => { Bombard(f, BombardCategory.General); MgRefreshSoon(); }),
        }, hitWhy ?? "Bombard the system from orbit: its regiments and defences, its support, or everything."));
        hit.AddChild(FleetAction("Invasion", "Fleet Invade", () => { Invade(f); MgRefreshSoon(); },
            hitWhy ?? (regs > 0 ? $"Lands the {Ui.Count(regs, "regiment", "regiments")} aboard to take the planet: land more than the defenders have." : "No regiments aboard: load some at one of your planets first (Troops tab)."),
            !canHit || regs == 0));
        int fid = f.Id;
        string stuck = S.HuntOf(f.Id) is { } hunt ? $"Its jump drives are still hot and the enemy is after it: it cannot leave before day {hunt.ArrivalDay}." : null;   // rule: m7-pursuit §4
        hit.AddChild(FleetAction("Move", "Fleet Move", () => { if (S.Game.State.Fleets.TryGetValue(fid, out var ff)) { CloseSectorView(); StartMove(ff); } },
            gone ?? stuck ?? (still ? "Pick a destination on the map. To send several fleets at once, Shift+click them on the map and right-click a system." : travelling), !still || gone != null || stuck != null));
        // Merge, as Bombardment: a short list, the fleets here first (they join at once), then the others closest first (they fly here)
        var merge = still && gone == null ? MergeLines(f) : new List<(string Text, Action Do)>();
        go.AddChild(MenuAction("Merge", "Fleet Merge", merge.Select(l => (l.Text, (Action)(() => { l.Do(); MgRefreshSoon(); }))).ToArray(),
            gone != null ? gone
            : !still ? travelling
            : merge.Count == 0 ? "No other fleet of yours can join this one now: none can reach it, or each already has an order today."
            : $"Another fleet joins {S.NameOf(f)}: a fleet here joins at once, one elsewhere flies here and joins when it arrives."));

        // the harvester's strike
        if (still && S.HoldsHarvester(f))
        {
            bool struck = S.PendingOf(f.Id).Any(p => p.StartsWith("Destroy System", StringComparison.Ordinal));
            int? readyDay = S.HarvesterRechargingUntil(f);
            go.AddChild(FleetAction("Destroy System...", "Fleet Destroy", () => AskDestroySystem(f.Id),
                gone ?? (S.IsDestroyed(f.At) ? $"{f.At} is already destroyed." + (readyDay is int rd0 ? " " + S.HarvestWaitText(rd0) : "") : struck ? "The strike is ordered: it happens as soon as the clock moves." : readyDay is int rd ? S.HarvestWaitText(rd) : "Wipes out the system the harvester is at. Asks first."),
                gone != null || S.IsDestroyed(f.At) || struck || readyDay != null, Ui.Danger));
        }
        return bar;
    }

    /// <summary>This fleet's choice when an enemy fleet arrives, Defensive (fight) or Elusive (pull back), as the frames' switch (2026-11-28):
    /// a #05060A well in a #182139 outline, 2 px in, the chosen half filled #182139, the other's word #54638A (#7893C5 on #0D1019 under the mouse, so it never looks chosen); each word has Paul's info mark, whose hover card explains it. rule: m4-battle-classic §1.3 (per fleet; in a battle with both, the Elusive
    /// fleets leave in their first step and the rest fight).</summary>
    Control BehaviorRow(Fleet f)
    {
        bool Elusive() => IsElusive(f);
        bool retreat = Elusive();
        var sw = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(0, ButtonH) };
        var frame = ButtonBox(Look.Outline, Look.ButtonFill);
        frame.ContentMarginLeft = frame.ContentMarginRight = frame.ContentMarginTop = frame.ContentMarginBottom = 2;
        sw.AddThemeStyleboxOverride("panel", frame);
        var row = Boxed(new HBoxContainer(), 2);
        sw.AddChild(row);
        foreach (var (word, on, tip) in new[] { ("Defensive", false, DefensiveTip), ("Elusive", true, ElusiveTip) })
        {
            bool r = on, chosen = retreat == on;
            var b = new Button { FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = chosen ? CursorShape.Arrow : CursorShape.PointingHand, SizeFlagsVertical = SizeFlags.ExpandFill };
            var clear = new Color(0, 0, 0, 0);
            StyleBoxFlat Seg(Color fill) { var x = Look.Box(fill); x.SetCornerRadiusAll(SegmentRadius); x.AntiAliasing = SegmentRadius > 0; return x; }
            var rest = chosen ? Look.Outline : clear;
            b.AddThemeStyleboxOverride("normal", Seg(rest));
            b.AddThemeStyleboxOverride("hover", Seg(chosen ? Look.Outline : Look.CellHover));   // never the chosen #182139 (review 40)
            b.AddThemeStyleboxOverride("pressed", Seg(Look.Outline));
            b.AddThemeStyleboxOverride("hover_pressed", Seg(Look.Outline));
            b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            // the word, then the info mark 4 px after it (Paul's frame, 2026-11-28 evening): the explanation shows on the mark, not on the
            // whole half, so a click on the switch never pops a card
            var h = Boxed(new HBoxContainer(), 4);
            // the unchosen word in #54638A, as the frames mark a shut tab: the #182139 half alone is 1.3:1 on the well (review 39)
            var l = Look.Words(word, 12, chosen ? Look.Text : Look.Soft, true);
            l.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            h.AddChild(l);
            var mark = InfoMark(tip, $"Behavior info {word}");
            mark.MouseDefaultCursorShape = b.MouseDefaultCursorShape;   // a click on the mark is a click on the half
            h.AddChild(mark);
            Fill(b, h, 8, 7);
            if (!chosen) { b.MouseEntered += () => l.AddThemeColorOverride("font_color", Look.Muted); b.MouseExited += () => l.AddThemeColorOverride("font_color", Look.Soft); }
            b.Pressed += () => { if (r != Elusive()) { SetRetreat(f, r); MgRefreshSoon(); } };
            b.SetMeta(UiTest.FullName, $"Behavior {word}");
            b.SetMeta("chosen", chosen);
            row.AddChild(b);
        }
        return sw;
    }

    // rule: m4-battle-classic §1.3 and m4-retreat-damage-repair §1, §3, §6: a Defensive side leaves only when nothing it has can hurt the
    // enemy; an Elusive fleet leaves in its first step, to the system it came from when that is friendly or neutral with no enemy there,
    // else the nearest such neighbour; a gravity well, a big Hold beam (New) or no such neighbour keeps it in the fight
    const string DefensiveTip = "Stays and fights when an enemy fleet arrives. It pulls back only when its ships can no longer hurt the enemy.";
    const string ElusiveTip = "Pulls back at once when an enemy fleet arrives, to the system it came from when that is safe. Some enemy ships, or no safe system next door, can keep it in the fight.";

    // rule: m5-characters-and-talent §Posts: the Admiral's leadership L multiplies bombardment by L / 40 + 1 (m3-bombardment) and, in the
    // New battle, adds L / 4 percent to the fleet's squadrons' damage (m4-battle-new §8); the fleet's General adds L / 30 to each landing regiment's
    // duel roll (m3-assault §3); the Commander (Classic switch only) does nothing in the strategic game
    string PostTip(CharacterPost post) => post switch
    {
        CharacterPost.Admiral => "Leads the fleet. The higher their leadership, the harder the fleet bombards"
            + (S.Rules == Praedra.Core.Battle.BattleRuleset.New ? " and the harder its fighters hit in battle." : "."),
        CharacterPost.General => "Leads the fleet's troops when it invades. The higher their leadership, the better its regiments fight as they land.",
        _ => "The Commander has no effect on the fleet.",
    };

    /// <summary>
    /// Paul's info mark (Paper "cell-Info-8", 2026-11-28 evening): an 8 px i in a ring, flat #54638A, #7893C5 under the mouse; its hover
    /// card explains the thing beside it. It lets clicks through to the button it sits in.
    /// </summary>
    static Control InfoMark(string tip, string key)
    {
        var hold = new CenterContainer { MouseFilter = MouseFilterEnum.Pass, TooltipText = Ui.Wrap(tip), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var icon = IconPic.Of(PixelIconData.Bar["info8"], 1, Look.Soft, flat: true);
        hold.AddChild(icon);
        hold.MouseEntered += () => icon.Recolor(Look.Muted);
        hold.MouseExited += () => icon.Recolor(Look.Soft);
        hold.SetMeta(UiTest.FullName, key);
        return hold;
    }

    bool CanAttackHere(Fleet f) => Still(f) && !S.IsDestroyed(f.At) && S.OwnerOf(f.At) != Me
        && !S.PendingOf(f.Id).Any(p => p.StartsWith("Bombard", StringComparison.Ordinal) || p.StartsWith("Invade", StringComparison.Ordinal));

    string AttackWhyNot(Fleet f)
    {
        if (!Still(f)) return $"Travelling: give this order when it reaches {f.Transit?.Path[^1] ?? "its destination"}.";
        if (S.IsDestroyed(f.At)) return $"{f.At} is destroyed: there is nothing left to attack.";
        if (S.OwnerOf(f.At) == Me) return $"{f.At} is yours. Move to a system you don't hold to bombard or invade it.";
        return "One attack at a time: press Play (or N for one day) so this one starts, then give the next.";
    }

    /// <summary>
    /// The fleets that can merge with this one, closest first: those standing with it join at once, the others fly to it and join on
    /// arrival, each line with its trip time and a known trap on the way. rule: m3-fleets §Orders (MergeFleets; MoveFleet joining a fleet).
    /// </summary>
    List<(string Text, Action Do)> MergeLines(Fleet f)
    {
        var others = MyFleets().Where(x => x.Id != f.Id && Still(x) && !_moved.ContainsKey(new Drag('M', x.Id).Key) && RefuseShipsInto(new Drag('M', x.Id), f) == null).ToList();
        var here = others.Where(x => x.At == f.At).ToList();
        var far = others.Where(x => x.At != f.At).Select(x => (F: x, Plan: S.Host.PlanMove(Me, x.Id, f.At, null))).Where(p => p.Plan.Ok)
            .OrderBy(p => p.Plan.HopTicks.Sum()).ThenBy(p => p.F.Id).ToList();
        var lines = new List<(string, Action)>();
        // each line says who moves and when (UI review 1, 2026-11-22): the other fleet comes to this one, this one stays
        if (here.Count > 1) lines.Add(($"All {here.Count} fleets here join now", () => MergeInto(f, here)));
        foreach (var x in here) lines.Add(($"{S.NameOf(x)} joins now (here)", () => MergeInto(f, new List<Fleet> { x })));
        foreach (var (x, plan) in far)
            lines.Add(($"{S.NameOf(x)} flies from {x.At}, joins in {Ui.Count(plan.HopTicks.Sum(), "day", "days")}" + (plan.Red ? " (known trap on the way)" : ""), () => MergeInto(f, new List<Fleet> { x })));
        return lines;
    }

    /// <summary>
    /// Merge fleets into one: those standing with it join at once (MergeFleets), the others fly to it and join on arrival (MoveFleet with
    /// a fleet to join). rule: m3-fleets §Orders (MergeFleets; MoveFleet: joining a fleet on arrival).
    /// </summary>
    void MergeInto(Fleet into, List<Fleet> others)
    {
        int sent = 0;
        foreach (var from in others)
        {
            var d = new Drag('M', from.Id);
            if (_moved.TryGetValue(d.Key, out var already)) { Toast($"{S.NameOf(from)} already {already.Words}.", MsgKind.Warn); continue; }
            string why = RefuseShipsInto(d, into);
            if (why == "") continue;
            if (why != null) { Toast($"{S.NameOf(from)}: {why}", MsgKind.Warn); continue; }
            DropShipsInto(d, into);
            sent++;
        }
        if (sent > 0) RefreshMgmt();
    }

    // ================================================================== buttons and cards in the design's look

    /// <summary>The design's button: a 1 px #182139 outline, square, 16 px in from the sides and 10 from the top, 16 px words (the frames of
    /// 2026-11-28). Brighter outline under the mouse, the words greyed
    /// with the reason in the hover when it can't act; <paramref name="ink"/> for a meaning colour (the harvester's red).</summary>
    static Button FleetAction(string words, string key, Action act, string tip, bool disabled = false, Color? ink = null, bool menu = false, Color? hoverInk = null, string[] icon = null)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, Disabled = disabled, TooltipText = Ui.Wrap(tip),
            MouseDefaultCursorShape = disabled ? CursorShape.Arrow : CursorShape.PointingHand };
        foreach (var (state, line) in new[] { ("normal", Look.Outline), ("hover", Look.Soft), ("pressed", Look.Text), ("hover_pressed", Look.Text), ("disabled", Look.Line) })
            b.AddThemeStyleboxOverride(state, ButtonBox(line));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        var c = disabled ? Look.Dim : ink ?? Look.Text;
        var h = Boxed(new HBoxContainer(), 8);
        if (icon != null)
        {
            // the design's 16 px glyph before the words, flat in the words' grey (the Ground button's turret)
            var pic = IconPic.Of(icon, 1, c, flat: true);
            pic.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            h.AddChild(pic);
        }
        var text = Look.Words(words, 12, c, true);
        text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(text);
        if (menu) { var arrow = Look.Words("▾", 12, c, true); arrow.SizeFlagsVertical = SizeFlags.ShrinkCenter; h.AddChild(arrow); }
        if (hoverInk is Color hi && !disabled)
        {
            // a button whose harm is only shown at the moment you commit (Scrap: red under the mouse, normal ink at rest; UI review 1)
            b.MouseEntered += () => text.AddThemeColorOverride("font_color", hi);
            b.MouseExited += () => text.AddThemeColorOverride("font_color", c);
        }
        Fill(b, h, 16, 10, new Vector2(0, ButtonH));
        b.Pressed += act;
        b.SetMeta(UiTest.FullName, key);
        return b;
    }

    /// <summary>A button's outline: 1 px, square (the frames of 2026-11-28, square as Sibyl's panel; the 4 px corners came from the frames of
    /// 2026-11-24).</summary>
    static StyleBoxFlat ButtonBox(Color line, Color? fill = null, int radius = ButtonRadius)
    {
        var b = Look.Box(fill ?? new Color(0, 0, 0, 0), line, 1, 1, 1, 1);
        b.SetCornerRadiusAll(radius);
        b.AntiAliasing = radius > 0;   // a rounded corner needs it; square edges stay on whole pixels
        return b;
    }

    /// <summary>The frames' button: 40 px high, square, and square inside a switch.</summary>
    const int ButtonH = 40, ButtonRadius = 0, SegmentRadius = 0;

    /// <summary>An order button that opens a short list of choices under it (the bombard targets).</summary>
    Button MenuAction(string words, string key, (string Text, Action Do)[] lines, string tip)
    {
        Button b = null;
        b = FleetAction(words, key, () => PopMenu(b, lines), tip, lines.Length == 0, menu: true);
        _menus.AddOrUpdate(b, () => lines);   // for the playtest: RunMenu
        return b;
    }

    /// <summary>A short list under <paramref name="at"/>. With no line, <paramref name="none"/> shows greyed, so the click still answers.</summary>
    void PopMenu(Control at, (string Text, Action Do)[] items, string none = null)
    {
        if (items.Length == 0 && none == null) return;
        var pm = new PopupMenu { Theme = ThemeAt(at) };   // the window's look
        if (items.Length == 0) { pm.AddItem(none, 0); pm.SetItemDisabled(0, true); }
        for (int i = 0; i < items.Length; i++) pm.AddItem(items[i].Text, i);
        pm.IdPressed += id => items[(int)id].Do();
        pm.PopupHide += () => pm.QueueFree();
        AddChild(pm);
        var r = at.GetGlobalRect();
        pm.Popup(new Rect2I((Vector2I)(r.Position + new Vector2(0, r.Size.Y + 2)), Vector2I.Zero));
    }

    /// <summary>A card's frame: none at rest, as the design (a card is its picture tile and its words); picked, a 1 px line in your blue
    /// drawn 3 px outside it, so the card never moves and the line clears the picture.</summary>
    static StyleBoxFlat CardBox(Color line)
    {
        var b = Look.Box(new Color(0, 0, 0, 0), line, 1, 1, 1, 1);
        b.ContentMarginLeft = b.ContentMarginRight = b.ContentMarginTop = b.ContentMarginBottom = 0;
        b.SetExpandMarginAll(3);
        return b;
    }

    /// <summary>
    /// A card from the design (a ship, a post, a passenger, a squadron, a regiment): its picture centred on the darker surface, 96 x 48,
    /// then its name, centred, two lines at most; a short dim line under that when it has something to say.
    /// </summary>
    PanelContainer FleetCard(Control pic, string name, string sub = null, bool ghost = false, int nameLines = 2, bool leader = false, string chip = null, bool hurt = false, bool away = false, params Control[] more)
    {
        // a ship or squadron: its hover carries its illustration (Paul 2026-12-15); a leader's is built by LeaderTip
        PanelContainer p = pic.HasMeta("ship") ? new ShipHoverCard { Cls = pic.GetMeta("ship").AsString() } : new HoverCard();
        p.MouseFilter = MouseFilterEnum.Pass; p.CustomMinimumSize = new Vector2(CardW, 0);
        p.SetMeta("card", "card");
        p.AddThemeStyleboxOverride("panel", CardBox(new Color(0, 0, 0, 0)));
        if (leader) return LeaderFace(p, pic, name, sub, ghost, chip, hurt, away);
        var v = Boxed(new VBoxContainer(), 4);
        p.AddChild(v);
        // the dark tile behind the picture (Paul 2026-11-24, "I need the dark tile behind pictures everywhere for now"); the sprite itself
        // stays transparent
        var tile = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(CardW, CardPicH) };
        // a leader's picture sits in a 1 px #182139 line, as on every card of Paul's leader frame (2026-12-18)
        tile.AddThemeStyleboxOverride("panel", pic.HasMeta("leader_art") ? Look.Box(Look.PicTile, Look.Edge, 1, 1, 1, 1) : Look.Box(Look.PicTile));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.AddChild(pic);
        tile.AddChild(center);
        // the picture's corner, then 4 px in
        if (chip != null) tile.AddChild(StatusChip(chip, (CardW - LeaderArt.W) / 2 + 4, (CardPicH - LeaderArt.H) / 2 + 4));
        if (hurt || away) tile.AddChild(CornerMarks(hurt, away, (CardW - LeaderArt.W) / 2 + 4, (CardPicH - LeaderArt.H) / 2 + 4));
        v.AddChild(tile);
        v.AddChild(CardLine(KeepNumeral(name), Look.Text, nameLines));
        if (sub != null) v.AddChild(CardLine(sub, ghost ? Pending : Look.Soft, 1));
        foreach (var m in more) v.AddChild(m);
        if (ghost) p.Modulate = new Color(1, 1, 1, 0.62f);
        return p;
    }

    /// <summary>
    /// A leader's card as Paul's CardLeader component (Paper "CardLeaderUpdated", 2026-12-19): one box of the card colour #0C0F17 in a
    /// 1 px #182139 line, radius 2, holding the picture (120 x 72, 4 px in) and, 8 px under it, the name in two 20 px lines, centred, so
    /// the name is IN the card (Paul 2026-12-20: "Make sure the leader's name is in the card"). The status chip and the injured icon sit
    /// on the picture, 4 px in from its edges. The picked line stays 3 px outside, as every card.
    /// </summary>
    PanelContainer LeaderFace(PanelContainer p, Control pic, string name, string sub, bool ghost, string chip, bool hurt, bool away = false)
    {
        p.CustomMinimumSize = new Vector2(LeaderCardW, 0);
        p.SetMeta("leader_card", name);
        p.AddChild(LeaderFaceBox(pic, name, chip, hurt, sub, ghost, away));
        if (ghost) p.Modulate = new Color(1, 1, 1, 0.62f);
        return p;
    }

    /// <summary>A leader's picture by id, as their card shows it now (portrait over where they are, or the role sprite): for the cards
    /// that stand in for a leader, a drop shown before the day applies it and a leader on the way.</summary>
    Control LeaderFacePic(int id) =>
        Cm.Get(id) is { } c ? LeaderPicture(c, true, BackgroundOf(c)) : LeaderPic(id, Ui.You);

    /// <summary>The face of a leader's card (also the drag preview's): the box, the picture with its marks, the name.</summary>
    static PanelContainer LeaderFaceBox(Control pic, string name, string chip, bool hurt, string sub = null, bool ghost = false, bool away = false)
    {
        var face = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(LeaderCardW, LeaderCardH) };
        var look = Look.Box(Look.PicTile, Look.Edge, 1, 1, 1, 1);
        look.SetCornerRadiusAll(2);
        look.ContentMarginLeft = look.ContentMarginRight = look.ContentMarginTop = 4; look.ContentMarginBottom = 9;
        face.AddThemeStyleboxOverride("panel", look);
        var v = Boxed(new VBoxContainer(), 8);
        face.AddChild(v);
        var tile = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(LeaderArt.W, LeaderArt.H) };
        tile.AddThemeStyleboxOverride("panel", Look.Box(Look.PicTile));   // behind a role sprite while a leader has no portrait
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.AddChild(pic);
        tile.AddChild(center);
        if (chip != null) tile.AddChild(StatusChip(chip, 4, 4));
        if (hurt || away) tile.AddChild(CornerMarks(hurt, away, 4, 4));
        v.AddChild(tile);
        v.AddChild(LeaderName(name));
        // a status line (arrives day N, a drop shown before the day applies it) goes on the picture's dark bottom, so every card keeps
        // one height (Paul's card 2026-12-19, "On the picture's dark bottom")
        if (sub != null) tile.AddChild(PictureFoot(sub, ghost ? Pending : Look.Text));
        return face;
    }

    /// <summary>Words on the picture's dark bottom (under the shade), 4 px in, on the chip's dark fill so they read over any background;
    /// one line, cut with "…".</summary>
    static Control PictureFoot(string words, Color ink)
    {
        var place = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        foreach (var side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) place.AddThemeConstantOverride(side, 4);
        var t = Look.Words(words, 12, ink);
        var box = Look.Box(new Color(Look.Band, 0.85f));
        box.ContentMarginLeft = box.ContentMarginRight = 4; box.ContentMarginTop = box.ContentMarginBottom = 0;
        t.AddThemeStyleboxOverride("normal", box);
        t.AddThemeConstantOverride("line_spacing", 0);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.ClipText = true; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        t.SizeFlagsHorizontal = SizeFlags.Fill; t.SizeFlagsVertical = SizeFlags.ShrinkEnd;   // a band across the picture, the words centred
        t.SetMeta("picture_foot", words);
        place.AddChild(t);
        return place;
    }

    /// <summary>
    /// A leader's status on their picture (Paul 2026-12-19: "a placeholder" until his status chip, tomorrow): words in a rectangle at the
    /// picture's top right, 4 px in from its edges, so the card keeps one height. Dark fill a little see-through and a quiet 1 px line,
    /// the words in the cards' ink: it reads at a glance without being the brightest thing on the screen.
    /// </summary>
    internal static Control StatusChip(string words, int inX, int inY)
    {
        var place = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        place.AddThemeConstantOverride("margin_right", inX); place.AddThemeConstantOverride("margin_top", inY);
        place.AddThemeConstantOverride("margin_left", inX); place.AddThemeConstantOverride("margin_bottom", inY);
        var t = Look.Words(words, 12, Look.Text);
        var box = Look.Box(new Color(Look.Band, 0.85f), Look.Soft, 1, 1, 1, 1);
        box.ContentMarginLeft = box.ContentMarginRight = 4; box.ContentMarginTop = box.ContentMarginBottom = 0;
        t.AddThemeStyleboxOverride("normal", box);
        t.AddThemeConstantOverride("line_spacing", 0);
        t.ClipText = true; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        t.SizeFlagsHorizontal = SizeFlags.ShrinkEnd; t.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        t.SetMeta("status_chip", words);
        place.AddChild(t);
        return place;
    }

    /// <summary>A leader's status in a word or two for the chip; null when they are free and not on a mission, and when injured: the
    /// injured icon says it (Paul's CardLeaderUpdated frame, 2026-12-19, shows the icon and no chip).</summary>
    /// <summary>The status chip's words: captured or dead. Injured and on a mission are icons (<see cref="CornerMarks"/>), no chip.</summary>
    static string ChipWords(CharacterRecord c) => c.Status switch
    {
        CharacterStatus.Captured => "captured", CharacterStatus.Dead => "dead",
        _ => null,
    };

    /// <summary>
    /// The injured icon on a leader's picture, as Paul drew it on his CardLeaderUpdated frame (2026-12-19): the green heartbeat line at
    /// 2x in a 32 x 32 box of the card colour at 70%, radius 1, at the picture's bottom right, 4 px in from its edges.
    /// <para>On a mission (Paul 2026-12-20, "use the hourglass"): the hourglass in the same 32 x 32 box, in the window's text colour, its sand
    /// a shade darker. Both at once (a leader hurt while on a mission): the hourglass keeps the corner and the injured icon stands 4 px to its
    /// left, so neither hides the other (our pick, told Paul).</para>
    /// </summary>
    internal static Control CornerMarks(bool hurt, bool away, int inX, int inY)
    {
        var place = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        place.AddThemeConstantOverride("margin_right", inX); place.AddThemeConstantOverride("margin_bottom", inY);
        place.AddThemeConstantOverride("margin_left", inX); place.AddThemeConstantOverride("margin_top", inY);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkEnd, SizeFlagsVertical = SizeFlags.ShrinkEnd };
        row.AddThemeConstantOverride("separation", 4);
        if (hurt) row.AddChild(MarkBox(IconPic.Of(PixelIconData.Status["injured"], 2, PixelIconData.InjuredInk, flat: true), "injured_mark", "injured"));
        if (away) row.AddChild(MarkBox(IconPic.Of(PixelIconData.Bar["days"], 2, Look.Text), "mission_mark", "on a mission"));
        place.AddChild(row);
        return place;
    }

    /// <summary>One mark's box: 32 x 32, the card colour at 70%, radius 1 (Paul's injured icon, 2026-12-19).</summary>
    static PanelContainer MarkBox(Control icon, string meta, string what)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(32, 32) };
        var fill = Look.Box(new Color(Look.PicTile, 0.7f));
        fill.SetCornerRadiusAll(1);
        fill.ContentMarginLeft = fill.ContentMarginRight = fill.ContentMarginTop = fill.ContentMarginBottom = 0;
        box.AddThemeStyleboxOverride("panel", fill);
        box.AddChild(icon);
        box.SetMeta(meta, what);
        return box;
    }

    /// <summary>A leader's name on their card: always two lines high, a one-line name centred in it, so every leader card is the same height
    /// (Paul 2026-12-19, his "card-leader-reference" in Paper: the name area a fixed 40 px, two 20 px lines, centred both ways).</summary>
    internal static Label LeaderName(string name)
    {
        var t = CardLine(KeepNumeral(name), Look.Text, 2);
        t.AddThemeConstantOverride("line_spacing", 0);   // the windows' 20 px line is in the face, wherever the label is measured
        t.CustomMinimumSize = new Vector2(LeaderArt.W, LeaderNameH);   // the picture's width, inside the card's box
        t.VerticalAlignment = VerticalAlignment.Center;
        t.SetMeta("card_name", "leader");
        return t;
    }

    /// <summary>A line of a card: 16 px, centred on the card's width, cut with "…" past <paramref name="lines"/> lines.</summary>
    static Label CardLine(string words, Color ink, int lines, int width = CardW)
    {
        var t = Look.Words(words, 12, ink);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.CustomMinimumSize = new Vector2(width, 0);
        if (lines > 1) { t.AutowrapMode = TextServer.AutowrapMode.Word; t.MaxLinesVisible = lines; }
        else t.ClipText = true;
        t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return t;
    }

    /// <summary>An empty place: dashed #182139, its words centred. A card's size by default (the design's "Drop a leader here", 96 x 84);
    /// the Fighters and Troops tabs pass the page's width (the design's "Drop regiments here to load them", 80 px high). A label, so a drop
    /// shown before the day applies it takes its place.</summary>
    static Label EmptyCard(string words, float width = LeaderCardW, float height = LeaderCardH)
    {
        var box = new DashedBox { Ink = Look.Outline };
        box.ContentMarginLeft = box.ContentMarginRight = 12; box.ContentMarginTop = box.ContentMarginBottom = 8;
        var l = Look.Words(words, 12, Look.Text);
        l.AddThemeStyleboxOverride("normal", box);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center;
        l.CustomMinimumSize = new Vector2(width, height);
        return l;
    }

    /// <summary>Cards in a flow, three a row: <see cref="CardGapX"/> across, 16 px between rows.</summary>
    static HFlowContainer CardFlow(HFlowContainer flow)
    {
        flow.AddThemeConstantOverride("h_separation", CardGapX); flow.AddThemeConstantOverride("v_separation", CardGapY);
        return flow;
    }

    /// <summary>A leader's picture: their role's sprite at 2 px a pixel, on nothing (Paul 2026-11-23: a hero has a character picture,
    /// transparent background). It replaced the initials in a ring.</summary>
    Control LeaderPic(int id, Color ink) =>
        LeaderSprite(id) is { } grid ? IconPic.Of(grid, 2, ink) : new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(32, 32) };

    /// <summary>A unit's pixel icon at 2 px a pixel (icons are code only, Paul 2026-11-18): its class's own sprite when one is drawn
    /// (Paul 2026-11-23, one picture per class), else its kind's.
    /// A ship or fighter class with a model shows its illustration instead, filling the card's picture place (Paul 2026-12-15: "remove
    /// the pixel art icons and add the real ship 3D images"), drawn from the model, so still no picture file.</summary>
    static Control UnitPic(UnitIcon.Kind kind, bool hand, int size4, Color ink, string cls = null, Vector2I? box = null)
    {
        var size = box ?? new Vector2I(CardW, CardPicH);   // a ship card's picture is 120 x 72 (Paul's CardShip frame, 2026-12-19)
        if (ShipPortrait.For(cls, size) is { } drawn)
        {
            var pic = ShipPortrait.Rect(drawn, size);
            pic.SetMeta("ship", cls);
            if (ink != Ui.You) pic.Modulate = new Color(1, 1, 1, 0.45f); // a unit that cannot act now: dimmed, as its icon was drawn in the soft grey
            return pic;
        }
        return UnitPicIcon(kind, hand, size4, ink, cls);
    }

    static Control UnitPicIcon(UnitIcon.Kind kind, bool hand, int size4, Color ink, string cls = null) =>
        PixelIcons.Unit(kind, hand, size4, cls) is { } grid ? IconPic.Of(grid, 2, ink) : new Control { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(32, 32) };

    /// <summary>
    /// Where a leader is, as the background of their picture (Paul 2026-12-18, his CardLeader component): the ship window on board a fleet
    /// (moving while the fleet travels or they fly alone), the office on a system's General post, the city on the ground. The Ground
    /// window says Office for its General itself. Everyone aboard a moving fleet gets the moving window, not only its Admiral (our pick;
    /// Paul's frame shows only the Admiral's).
    /// </summary>
    /// <summary>The background of a leader's card: the cell while captured (Paul 2026-12-19: "a captured leader is a big moment"), the
    /// hospital while injured, wherever they are, aboard a moving fleet or on a post (Paul 2026-12-19, "change the background when a leader
    /// is injured and unavailable for a mission"); else what the caller knows (<paramref name="where"/>, the Ground window's General post:
    /// the office), else <see cref="WhereOf"/>. The one place this is decided.</summary>
    LeaderArt.Setting BackgroundOf(CharacterRecord c, LeaderArt.Setting? where = null) =>
        ByStatus(c.Status) ?? where ?? WhereOf(c);

    /// <summary>The background a status forces, whoever holds the leader: captured = the cell (the Hand's interview room, used for both
    /// sides until a Collective cell is painted), injured = the hospital; else none.</summary>
    static LeaderArt.Setting? ByStatus(CharacterStatus s) => s switch
    {
        CharacterStatus.Captured => LeaderArt.Setting.Captured,
        CharacterStatus.Injured => LeaderArt.Setting.Hospital,
        _ => null,
    };

    LeaderArt.Setting WhereOf(CharacterRecord c)
    {
        if (c.AttachedFleet != 0 && S.Game.State.Fleets.TryGetValue(c.AttachedFleet, out var f))
            return Still(f) ? LeaderArt.Setting.ShipWindow : LeaderArt.Setting.ShipWindowMoving;
        if (c.Transit != null) return LeaderArt.Setting.ShipWindowMoving;
        return S.SystemPostOf(c) != null ? LeaderArt.Setting.Office : LeaderArt.Setting.City;   // a system's General, wherever their card shows
    }

    /// <summary>A leader's picture on a card: their portrait over where they are, 120 x 72 in the 136 x 80 tile, or their role's sprite when no
    /// portrait is drawn yet (Paul drew the Hand's first). Dimmed like a unit that cannot act.</summary>
    Control LeaderPicture(CharacterRecord c, bool can, LeaderArt.Setting where)
    {
        if (LeaderArt.For(S.CharName(c.Id), where) is not { } tex) return LeaderPic(c.Id, can ? Ui.You : Look.Soft);
        var pic = new TextureRect { Texture = tex, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Keep, CustomMinimumSize = new Vector2(LeaderArt.W, LeaderArt.H) };
        pic.SetMeta("leader_art", where.ToString());
        if (!can) pic.Modulate = new Color(1, 1, 1, 0.45f);
        return pic;
    }

    /// <summary>A leader as a card: their picture and name. Drags unless an order already moves them today, or they cannot act; their
    /// skills and the posts they can hold are in the hover. <paramref name="where"/>: the background, when the caller knows it better
    /// (the Ground window's General post: the office).
    /// <paramref name="landing"/>: how a leader aboard a fleet gets off, the hover's last line.</summary>
    Control LeaderCard(CharacterRecord c, LeaderArt.Setting? where = null, string landing = null)
    {
        string name = S.CharName(c.Id);
        var d = new Drag('L', c.Id);
        if (_moved.ContainsKey(d.Key)) return new Control { Visible = false };   // it already stands where it was dropped
        bool can = c.Status == CharacterStatus.Free && c.Transit == null && !Cm.IsOnMission(c.Id);
        // the status sits on the picture as a chip, so a leader with one is as high as any other (Paul 2026-12-19)
        var card = FleetCard(LeaderPicture(c, can, BackgroundOf(c, where)), GameSession.CardName(name), leader: true, chip: ChipWords(c), hurt: c.Status == CharacterStatus.Injured,
            away: Cm.IsOnMission(c.Id) && c.Status is CharacterStatus.Free or CharacterStatus.Injured);   // the hourglass (Paul 2026-12-20)
        bool mission = CanJoin(c);
        // the hover is Paul's card (Paper "Character-tooltip-info", 2026-12-18); the words stay as the tooltip's text, which shows it
        card.TooltipText = LeaderHover(c, null, can, mission) + (landing != null ? "\n" + landing : "");
        if (card is HoverCard hover) hover.Make = () => LeaderTip(c, can, mission, landing);
        card.SetMeta(UiTest.FullName, "Leader " + name);
        if (can) MakeDraggable(card, new List<Drag> { d }, name);
        if (mission) MissionMenu(card, c.System, c.Id, null);
        else if (S.MissionOf(c.Id) != null) RecallMenu(card, c.Id, null);
        return card;
    }

    /// <summary>A leader on a post or among the passengers: their card; they leave the fleet by being dragged off it.</summary>
    Control PostLeader(CharacterRecord c, Fleet f)
    {
        string land = LeadersHere(f) is { } at ? $"To land them, drag them onto {at}."
            : Still(f) ? $"Nothing is left of {f.At} to land on." : "They can land once the fleet stops.";
        return LeaderCard(c, landing: land);
    }

    /// <summary>Where this fleet's leaders come from and land, in the words on screen ("Leaders in Ground at Charter"): the Command tab
    /// of the Ground window of the planet where the fleet stands, yours or not (the core lets a passenger off anywhere a fleet stands still,
    /// rule: m5-characters §Posts, DetachCharacter; QA on #357). Null in flight or at a harvested world: no leader lands there.</summary>
    string LeadersHere(Fleet f) => Still(f) && !S.IsDestroyed(f.At) ? $"Leaders in Ground at {f.At}" : null;

    /// <summary>
    /// A post or Passengers takes a leader only by a drag, never by a click or a menu (Paul 2026-11-22: moving a leader is too important to
    /// be quick or automatic). Its hover says how.
    /// </summary>
    void DragOnly(Control zone, Fleet f, string what) =>
        zone.TooltipText = Ui.Wrap(LeadersHere(f) is { } at ? $"Drag a leader here from {at} {what}. One from another system flies here first."
            : $"Drag a leader here {what}. One from another system flies here first.");

    /// <summary>A squadron or regiment as a card (the Fighters and Troops tabs): its icon, its class, and a short line (a damaged hull,
    /// "flies along").</summary>
    PanelContainer UnitCard(EconObject o, string sub, bool can) =>
        FleetCard(UnitPic(KindOf(o.Category, o.Class), Me == Side.Hand, SizeOfClass(o.Class), can ? Ui.You : Look.Soft, o.Class), o.Class, sub);

    /// <summary>What a drop into one of this window's places shows until the clock moves: the card or row it will be, faded.</summary>
    Control FleetGhost(Drag d, string sub)
    {
        bool hand = Me == Side.Hand;
        switch (d.Kind)
        {
            case 'L': string name = S.CharName(d.Id); return FleetCard(LeaderFacePic(d.Id), GameSession.CardName(name), sub, ghost: true, leader: true);
            case 'M': return FleetCard(UnitPic(UnitIcon.Kind.Ship, hand, 2, Ui.You), ThingName(d), sub, ghost: true);
            case 'S' when S.Host.Economy.Find(d.Id) is { } ship: { var r = ShipCard(ship); r.Modulate = new Color(1, 1, 1, 0.62f); return r; }
            default:
                var o = S.Host.Economy.Find(d.Id);
                return FleetCard(UnitPic(o == null ? UnitIcon.Kind.Regiment : KindOf(o.Category, o.Class), hand, SizeOfClass(o?.Class), Ui.You, o?.Class), o?.Class ?? "unit", sub, ghost: true);
        }
    }

    // ================================================================== Ships: one card per ship

    /// <summary>
    /// One card per ship, three a row (Paul's frame 2, 2026-11-23): its picture, its class, what it carries out of its room, its hull. A
    /// click picks it, Shift+click picks several: split them off or scrap them together (the buttons under the cards), or drag them onto
    /// another fleet's window. A right-click splits it off or scraps it. Its damage, in words, is in its hover. While one of its ships is
    /// dragged, a dashed place under the cards takes it as a new fleet.
    /// </summary>
    void ShipsTab(Fleet f, bool still, List<EconObject> picked)
    {
        var eco = S.Host.Economy;
        var sz = DropZone($"Fleet {f.Id} Ships", "join", d => RefuseShipsInto(d, f), d => DropShipsInto(d, f));
        CardFlow(sz.Flow);
        sz.Flow.AddThemeConstantOverride("h_separation", ShipGapX);   // Paul's 128 px ship cards, still three to the page
        var ships = f.Ships.Select(eco.Find).Where(o => o != null && !_moved.ContainsKey(new Drag('S', o.Id).Key) && !_scrapped.Contains(o.Id)).ToList();
        foreach (var o in ships.GroupBy(o => o.Class).SelectMany(g => g))
        {
            var d = new Drag('S', o.Id);
            var card = ShipCard(o);
            card.SetMeta(UiTest.FullName, d.Key);
            // this ship first, then the same class beside it: a plain drag takes this one, Shift takes them all
            var same = ships.Where(x => x.Class == o.Class && x.Id != o.Id).ToList();
            var drags = new List<Drag> { d };
            drags.AddRange(same.Select(x => new Drag('S', x.Id)));
            MakeDraggable(card, drags, o.Class);
            card.TooltipText = Ui.Wrap(ShipTip(o) + "\nClick to pick it; Shift+click to pick several. Drag to another fleet's window"
                + (same.Count > 0 ? $" (hold Shift as you start the drag to move all {same.Count + 1} {o.Class})" : "") + "."
                + (still ? "\nRight-click: split it off or scrap it." : ""));
            var one = o;
            if (still) RightClickMenu(card, () => ShipMenu(f, one).ToArray());
            sz.Flow.AddChild(card);
        }
        Add(sz.Box);
        // the place to split ships off: shown only while one of its ships is dragged (the design has no slot for it)
        if (still && f.Ships.Count > 1)
        {
            var nz = DropZone($"Fleet {f.Id} NewFleet", "split off", d => RefuseSplit(d, f), d => DropSplit(d, f), dashed: true);
            nz.Box.SetMeta("dragonly", true);
            nz.Box.Visible = false;
            nz.Box.TooltipText = Ui.Wrap("Drop ships here to split them off into a new fleet.");
            nz.Flow.AddChild(EmptyCard("Drop here to split them off into a new fleet", FleetBodyW - 12, 64));
            Add(nz.Box);
        }
        ShipActions(f, picked, still);
    }

    // Paul's "CardShip" frame (Paper, 2026-12-19): 128 x 173, the picture 120 x 72 on #242424, then four 20 px rows
    const int ShipCardW = 128, ShipPicW = 120, ShipPicH = 72, ShipRowW = 102, ShipRowH = 20;
    const int ShipGapX = (FleetBodyW - 3 * ShipCardW) / 2;
    static readonly Color ShipPicFill = new("242424"), ShipArrowInk = new("a1adce");

    /// <summary>
    /// A ship as Paul's "CardShip" frame (2026-12-19): a card of the picture tile's colour in a 1 px line, radius 2; its illustration
    /// at 120 x 72 (Paul: "keep your illustrations, just make them the same size"); then four rows: an arrow and its class, Squadrons,
    /// Troops and Hull, the words in the quiet grey on the left, the numbers in the text colour on the right. A hull under half is amber,
    /// under a quarter red. A ship with no room for fighters or regiments says "none", so every ship card has the same height.
    /// </summary>
    PanelContainer ShipCard(EconObject o)
    {
        var sc = Fm.ClassOf(o);
        var pic = UnitPic(UnitIcon.Kind.Ship, Me == Side.Hand, SizeOfClass(o.Class), Ui.You, o.Class, new Vector2I(ShipPicW, ShipPicH));
        PanelContainer p = pic.HasMeta("ship") ? new ShipHoverCard { Cls = pic.GetMeta("ship").AsString() } : new HoverCard();
        p.MouseFilter = MouseFilterEnum.Pass; p.CustomMinimumSize = new Vector2(ShipCardW, 0);
        p.SetMeta("card", "card");
        p.SetMeta("ship_card", o.Class);
        p.AddThemeStyleboxOverride("panel", CardBox(new Color(0, 0, 0, 0)));   // picked: the blue line 3 px outside, as every card
        var face = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var look = Look.Box(Look.PicTile, Look.Edge, 1, 1, 1, 1);
        look.SetCornerRadiusAll(2);
        look.ContentMarginLeft = look.ContentMarginRight = look.ContentMarginTop = 4; look.ContentMarginBottom = 9;   // the frame's padding inside its line
        face.AddThemeStyleboxOverride("panel", look);
        p.AddChild(face);
        var v = Boxed(new VBoxContainer(), 8);
        face.AddChild(v);
        var tile = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(ShipPicW, ShipPicH) };
        tile.AddThemeStyleboxOverride("panel", Look.Box(ShipPicFill));
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.AddChild(pic);
        tile.AddChild(center);
        v.AddChild(tile);
        var rows = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("margin_left", 9); rows.AddThemeConstantOverride("margin_right", 9);
        var col = Boxed(new VBoxContainer(), 0);
        rows.AddChild(col);
        v.AddChild(rows);
        Label Word(string words, Color ink)
        {
            var t = Look.Words(words, 12, ink);
            t.AddThemeConstantOverride("line_spacing", 0);
            t.VerticalAlignment = VerticalAlignment.Center;
            t.ClipText = true; t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            return t;
        }
        // the class, after the frame's arrow (6 x 10, 8 px before the words)
        var head = Boxed(new HBoxContainer(), 8);
        head.CustomMinimumSize = new Vector2(ShipRowW, ShipRowH);
        var arrow = IconPic.Of(PixelIconData.Tile["arrow-right"], 2, ShipArrowInk, flat: true);
        arrow.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(arrow);
        var cls = Word(KeepNumeral(o.Class), Look.Text);
        cls.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cls.SetMeta("ship_name", o.Class);
        head.AddChild(cls);
        col.AddChild(head);
        void Row(string label, string value, Color? ink = null)
        {
            var h = Boxed(new HBoxContainer(), 4);
            h.CustomMinimumSize = new Vector2(ShipRowW, ShipRowH);
            var l = Word(label, Look.Soft);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            h.AddChild(l);
            var n = Word(value, ink ?? Look.Text);
            n.HorizontalAlignment = HorizontalAlignment.Right; n.ClipText = false; n.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;   // the number always whole
            h.AddChild(n);
            col.AddChild(h);
        }
        string Room(ObjectCategory cat, int room) => room <= 0 ? "none" : $"{Fm.UnitsAboard(o.Id, cat).Count()}/{room}";
        Row("Squadrons", Room(ObjectCategory.Fighter, sc?.FighterCapacity ?? 0));
        Row("Troops", Room(ObjectCategory.Regiment, sc?.TroopCapacity ?? 0));
        int max = sc?.Hull ?? o.Hull;
        Row("Hull", $"{o.Hull}/{max}", HullInk(max <= 0 ? 1 : o.Hull / (float)max));
        return p;
    }

    /// <summary>A ship's hover: its class and number, its damage in words, whether it is being repaired, and what its class is for.
    /// rule: m3-ships-and-fighters §Damaged state; m4-retreat-damage-repair §5.</summary>
    string ShipTip(EconObject o)
    {
        var hits = (o.Hits ?? new List<int>()).Select((h, i) => (h, i)).Where(x => x.h > 0 && x.i < HitNames.Length).Select(x => $"{HitNames[x.i]} ({x.h})").ToList();
        string tip = $"{o.Class} #{o.Id}. " + (hits.Count == 0 ? "No damage." : $"Damaged: {string.Join(", ", hits)}." + (o.Hits is { Count: > 4 } hh && hh[4] > 0 ? " A damaged jump drive makes it slower." : ""));
        if (o.RepairMode != 0) tip += " Being repaired.";
        if (ClassTip(o.Class) is string ct) tip += "\n" + ct;
        return tip;
    }

    /// <summary>A ship's right-click: split it (or the ships picked with it) off into a new fleet here, or scrap it, all of its class, or
    /// the ships picked. rule: m3-fleets §Orders (SplitFleet); m2-maintenance §Scrapping and refunds.</summary>
    List<(string Text, Action Do)> ShipMenu(Fleet f, EconObject o)
    {
        var lines = new List<(string, Action)>();
        if (!S.Game.State.Fleets.TryGetValue(f.Id, out var live) || !Still(live) || !live.Ships.Contains(o.Id)) return lines;
        var d = new Drag('S', o.Id);
        var picks = IsPicked(d) ? LivePicks().Where(x => x.Kind == 'S' && live.Ships.Contains(x.Id)).ToList() : new List<Drag>();
        var many = picks.Count > 1 ? picks : new List<Drag> { d };
        bool keepsOne = many.Count < live.Ships.Count - ShipsLeaving(live);
        if (keepsOne && many.All(x => !_moved.ContainsKey(x.Key) && RefuseSplit(x, live) == null))
            lines.Add((many.Count > 1 ? $"Split the {many.Count} picked off into a new fleet" : "Split it off into a new fleet",
                () => { foreach (var x in many) if (!_moved.ContainsKey(x.Key) && RefuseSplit(x, live) == null) DropSplit(x, live); _picked.RemoveAll(many.Contains); RefreshMgmt(); }));
        if (many.Count > 1)
        {
            var all = many.Select(x => S.Host.Economy.Find(x.Id)).Where(x => x != null && Scrappable(x)).ToList();
            if (all.Count > 0) lines.Add(($"Scrap the {all.Count} picked...", () => AskScrap(all, PickedWords(all), live.At)));
        }
        if (Scrappable(o)) lines.Add(("Scrap this one...", () => AskScrap(new[] { o }, $"one {o.Class}", live.At)));
        var same = live.Ships.Select(S.Host.Economy.Find).Where(x => x != null && x.Class == o.Class && Scrappable(x) && !_scrapped.Contains(x.Id)).ToList();
        if (same.Count > 1) lines.Add(($"Scrap all {same.Count} {o.Class}...", () => AskScrap(same, Tally(new[] { (o.Class, same.Count) }), live.At)));
        return lines;
    }

    /// <summary>
    /// Under the ship cards, always (where the design puts a tab's buttons): Split and Scrap, so nobody has to find them in a right-click (2026-11-22). With no ship picked, Split
    /// says how to pick and Scrap takes the whole fleet; with ships picked, both act on those, and their words say how many.
    /// rule: m3-fleets §Orders (SplitFleet), m2-maintenance §Scrapping and refunds.
    /// </summary>
    void ShipActions(Fleet f, List<EconObject> picked, bool still)
    {
        var bar = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeConstantOverride("h_separation", 8); bar.AddThemeConstantOverride("v_separation", 8);
        string travelling = $"Travelling: give this order when it reaches {f.Transit?.Path[^1] ?? "its destination"}.";
        if (picked.Count == 0)
        {
            bar.AddChild(FleetAction("Split off", "Fleet Split", () => { },
                !still ? travelling : f.Ships.Count < 2 ? "A fleet of one ship can't be split." : "Click a ship to pick it (Shift+click for more), then split them off into a new fleet here.", true));
            var all = f.Ships.Select(S.Host.Economy.Find).Where(o => o != null && Scrappable(o) && !_scrapped.Contains(o.Id)).ToList();
            bar.AddChild(FleetAction("Scrap fleet...", "Fleet Scrap fleet", () => AskScrap(all, $"all {Ui.Count(all.Count, "ship", "ships")} of {S.NameOf(f)}", f.At),
                !still ? travelling : $"Scraps every ship of {S.NameOf(f)}. Asks first. Half the refined cost comes back and their upkeep is freed.", !still || all.Count == 0, hoverInk: Ui.Danger));
        }
        else
        {
            var ds = picked.Select(o => new Drag('S', o.Id)).ToList();
            string n = Ui.Count(picked.Count, "ship", "ships");
            string why = !still ? travelling : picked.Count >= f.Ships.Count - ShipsLeaving(f) ? "A fleet keeps at least one ship: leave one out of the pick." : null;
            bar.AddChild(FleetAction($"Split {n} off", "Fleet Split", () => { foreach (var d in ds) if (!_moved.ContainsKey(d.Key) && RefuseSplit(d, f) == null) DropSplit(d, f); _picked.RemoveAll(ds.Contains); RefreshMgmt(); },
                why ?? $"They become a new fleet here: {PickedWords(picked)}. Or drag them onto another fleet's window to send them there.", why != null));
            bar.AddChild(FleetAction($"Scrap {n}...", "Fleet Scrap ships", () => AskScrap(picked, PickedWords(picked), f.At),
                still ? "Asks first. Half the refined cost comes back and their upkeep is freed." : travelling, !still, hoverInk: Ui.Danger));
        }
        FleetSection("Actions", 8).AddChild(bar);   // the tab's buttons under ACTIONS, as the frames of 2026-11-28 put them
    }

    // ================================================================== Fighters and Troops: what it carries

    void FightersAboardTab(Fleet f, List<EconObject> aboard)
    {
        var eco = S.Host.Economy;
        int berths = Fm.FreeBerths(f);
        var qz = DropZone($"Fleet {f.Id} Fighters", "load", d => RefuseOnto(d, f, 'Q'), d => DropOnto(d, f));
        CardFlow(qz.Flow);
        UnitTiles(qz.Flow, aboard.Select(o => ((Drag?)new Drag('Q', o.Id), o, HullWords(o)))
            .Concat(f.Squadrons.Select(id => eco.Find(id)).Where(o => o != null).Select(o => ((Drag?)null, o, "flies along"))), f.At, UnitCard);
        if (aboard.Count + f.Squadrons.Count == 0)
            qz.Flow.AddChild(EmptyCard(berths > 0 ? "Drop squadrons here to load them" : "No carrier in this fleet", FleetBodyW, WideEmptyH));
        Add(qz.Box);
        CargoActions(f, fighters: true, aboard);
    }

    /// <summary>The design's "Ground at Charter" (its turret before the words): the planet's window, where the fleet takes its leaders,
    /// fighters and troops from, opened on the matching tab (every planet's window has the same tabs, 2026-11-24). Null while the fleet
    /// travels.</summary>
    Button GroundButton(Fleet f, string tab)
    {
        if (!Still(f)) return null;
        // leaders land and board on any planet (its Command tab); troops and fighters only on one you hold
        bool leaders = tab == "Command";
        bool held = leaders ? LeadersHere(f) != null : !S.IsDestroyed(f.At) && S.OwnerOf(f.At) == Me;
        string what = leaders ? (Mm.Params.OrbitMissions ? "leaders and special forces" : "leaders") : tab == "Fighters" ? "fighters" : "troops";
        var b = FleetAction($"Ground at {f.At}", $"Ground at {f.At}", () => OpenMgmt(MgKind.Ground, f.At, tab: S.IsDestroyed(f.At) ? null : tab),
            held ? $"Opens {tab} in Ground at {f.At}: drag its {what} onto this fleet, and this fleet's back onto the planet."
                 : S.IsDestroyed(f.At) ? $"Nothing is left of {f.At}: nothing lands or boards here."
                 : $"The Ground window of {f.At}, with what your side last saw there. You don't hold this planet: your {what} don't land on it or board from it (your leaders{(Mm.Params.OrbitMissions ? " and special forces" : "")} do, in its Command tab).",
            icon: PixelIconData.Tile["troops"]);
        b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        return b;
    }

    void TroopsAboardTab(Fleet f, List<EconObject> aboard)
    {
        int room = Fm.FreeTroopSlots(f);
        var tz = DropZone($"Fleet {f.Id} Troops", "load", d => RefuseOnto(d, f, 'R'), d => DropOnto(d, f));
        CardFlow(tz.Flow);
        UnitTiles(tz.Flow, aboard.Select(o => ((Drag?)new Drag('R', o.Id), o, (string)null)), f.At, UnitCard);
        if (aboard.Count == 0) tz.Flow.AddChild(EmptyCard(room > 0 ? "Drop regiments here to load them" : "No transport in this fleet", FleetBodyW, WideEmptyH));
        Add(tz.Box);
        CargoActions(f, fighters: false, aboard);
    }

    /// <summary>
    /// Under the cards of the Fighters and Troops tabs, as the design: one click loads what stands at the planet, or lands what is aboard
    /// (these were in the side panel's fleet page, 2026-11-22), then Ground at the planet. Troops load leaving the garrison the planet needs; "Load all" takes the rest too and says
    /// the planet may revolt. rule: m2-support (garrison), m3-fleets §Orders (load and unload).
    /// </summary>
    void CargoActions(Fleet f, bool fighters, List<EconObject> aboard)
    {
        if (!Still(f)) return;
        string at = f.At;
        bool mine = S.OwnerOf(at) == Me;
        var bar = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        bar.AddThemeConstantOverride("h_separation", 8); bar.AddThemeConstantOverride("v_separation", 8);
        if (fighters)
        {
            var based = FightersBasedAt(at);
            int berths = Fm.FreeBerths(f), n = Math.Min(based.Count, berths);
            if (n > 0)
                bar.AddChild(FleetAction($"Load {n}", $"Load fighters: {n}", () => { LoadFighters(f, based.Take(n).Select(o => o.Id).ToList()); MgRefreshSoon(); },
                    $"Puts {Ui.Count(n, "squadron", "squadrons")} based at {at} aboard the fleet's carriers" + (based.Count > n ? $" ({based.Count} are based here, room for {berths})." : ".")));
            if (aboard.Count > 0)
                bar.AddChild(FleetAction($"Unload {aboard.Count} at {at}", "Unload fighters", () => { UnloadFighters(f, aboard.Select(o => o.Id).ToList()); MgRefreshSoon(); },
                    mine ? $"Bases the {Ui.Count(aboard.Count, "squadron", "squadrons")} aboard on {at}." : $"Fighters are based only on a planet you hold, and {at} isn't yours.", !mine));
        }
        else
        {
            int room = Fm.FreeTroopSlots(f);
            if (mine && room > 0)
            {
                var avail = S.Host.Economy.Objects.Where(o => o.Category == ObjectCategory.Regiment && o.Completed && o.Side == Me && o.System == at && o.AboardShip == 0)
                    .OrderBy(o => o.Id).Select(o => o.Id).ToList();
                int nAll = Math.Min(avail.Count, room);
                int need = S.Host.Support.RequiredGarrison(at); // rule: m2-support (garrison); taking regiments below it risks a revolt
                int nSafe = Math.Min(Math.Max(0, avail.Count - need), room);
                if (nAll == 0)
                    bar.AddChild(FleetAction("Load", "Load troops: none", () => { }, $"No regiments of yours stand at {at} to load.", true));
                if (nSafe > 0)
                    bar.AddChild(FleetAction($"Load {nSafe}, keep the garrison", $"Load troops: {nSafe}", () => { LoadTroops(f, avail.Take(nSafe).ToList()); MgRefreshSoon(); },
                        $"Takes {nSafe} of the {avail.Count} regiments here (room for {room}) and leaves the {need} that {at} needs to keep order."));
                if (nAll > nSafe)
                    bar.AddChild(FleetAction($"Load all {nAll}", $"Load every regiment: {nAll}", () => { LoadTroops(f, avail.Take(nAll).ToList()); MgRefreshSoon(); },
                        $"Takes every regiment there is room for. {at} needs {need} to keep order: with fewer, its people can rise up and its mines and yards stop.", false, Ui.Warn));
            }
            if (aboard.Count > 0)
                bar.AddChild(FleetAction($"Unload {aboard.Count} at {at}", "Unload all troops", () => { UnloadTroops(f, aboard.Select(o => o.Id).ToList()); MgRefreshSoon(); },
                    mine ? $"Lands the {Ui.Count(aboard.Count, "regiment", "regiments")} on {at}: they join its garrison."
                    : S.IsDestroyed(at) ? $"Nowhere to land them: {at} is destroyed."
                    : $"Regiments land only on a planet you hold. To take {at}, use Invasion in Command.", !mine));
        }
        if (GroundButton(f, fighters ? "Fighters" : "Troops") is { } ground) bar.AddChild(ground);
        if (bar.GetChildCount() > 0) FleetSection("Actions", 8).AddChild(bar);   // under ACTIONS (the frames of 2026-11-28)
    }

    string Arrives(FleetTransit t, string what)
    {
        int left = DaysLeft(t);
        return (what != null ? what + ", " : "") + (left <= 1 ? "arrives tomorrow" : $"{left} days");
    }
}
