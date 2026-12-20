using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Fleets;

namespace PraedraViewer;

/// <summary>
/// Map clicks and the move order (user stories B1-B6): pick a destination and the order bar at the bottom of the map shows the days, the
/// arrival day and how the path travels. A clean path is sent with one click. A path through a known trap is never sent by the click: the
/// bar turns red, names the trap and offers Go anyway, Go around (a path the game found that avoids every known trap, offered, never taken
/// for you) or Cancel. Shift-click adds a waypoint, Backspace drops it. rule: m1-travel §Path rule (3), (5); Paul 2026-10-16.
/// </summary>
public partial class GameScreen
{
    int _moveFleet = -1;
    readonly List<int> _moveAlso = new();   // the other fleets picked on the map, sent with _moveFleet (Paul 2026-11-21)
    bool _moveHq;
    List<int> _moveFighters;        // based fighters flying on their own (MoveSquadrons), null when not choosing
    string _moveFightersFrom;
    string _moveBanner;
    readonly Dictionary<int, bool> _retreatPending = new();   // fleet id -> Elusive chosen today, shown before the day runs the order
    int _lastSelectedSystem = -2, _lastSelectedFleet = -2;

    // Waypoints of the fleet move being planned (shift-click adds one, Backspace drops the last).
    readonly List<string> _waypoints = new();
    bool _moveWarn;
    static readonly Color TrapRed = new(1f, 0.32f, 0.27f, 0.95f);
    /// <summary>A trapped destination the player clicked: the bar waits for Go anyway / Go around / Cancel.</summary>
    string _lockedTo;
    (List<string> Via, MovePlan Plan)? _around;

    // ================================================================== view events

    void OnViewChanged()
    {
        if (_moveFleet >= 0 && _lockedTo == null) UpdatePreview();
        if (_moveHq) UpdateHqPreview();
        if (_moveFighters != null) UpdateFighterPreview();
        if (_moveChar >= 0) UpdateCharPreview();
        if (_pickMission) UpdateMissionPreview();
        if (_pickDest != null) UpdateDestPreview();
        // the card only over a dot (pick 8): over a sector's open space its outline, name and system names already say it all
        int h = _view.Hovered;
        if (h >= 0 && !InMoveMode) { HideLaneHover(); ShowHover(HoverText(h), h); }
        else if (_view.HoveredLane >= 0 && !InMoveMode) ShowLaneHover(_view.HoveredLane);   // a great-route link: what it gains you (GameScreen.Lanes.cs)
        else { HideLaneHover(); ShowHover(null); }

        if (_view.Selected != _lastSelectedSystem || _view.SelectedFleet != _lastSelectedFleet)
        {
            _lastSelectedSystem = _view.Selected; _lastSelectedFleet = _view.SelectedFleet;
            if (_moveFleet >= 0 && _view.SelectedFleet != _moveFleet) CancelMove();
            if (!Input.IsKeyPressed(Key.Shift)) ClearMapPicks();   // a plain click lets the fleets picked on the map go
            if (_view.Selected >= 0 || _view.SelectedFleet >= 0)
            {
                if (_plan != null && !_pickMission) _plan = null; // a map selection closes the planner
                if (_drawer.Visible) ShowTab(DrawerTab.Selected); // a map click fills the selection card; the window follows only when open
            }
            _panelDirty = true; _panelTimer = 0;
            RefreshSelectionCard();
        }
    }

    /// <summary>The hover card's one line (pick 8): the system, whose it is, then for yours its support and troops, for the others the
    /// routes through it. The sector is on the map (its outline and name light up), the rest is one click away.</summary>
    string HoverText(int h)
    {
        string hn = G.Systems[h].Name;
        var (known, owner) = S.KnownOwnerOf(hn);
        if (S.IsDestroyed(hn)) return $"{hn} · {S.DestroyedWords(hn).ToLowerInvariant()}";
        if (owner == Me)
        {
            int have = S.Host.Support.RegimentCount(hn), need = S.Host.Support.RequiredGarrison(hn);
            string troops = need > 0 ? $"troops {HoldWords(hn)} of {need}" : $"{Ui.Count(have, "troop", "troops")}, none needed"; // fighters back the regiments (rule: m2-uprisings-and-garrison §Fighters back the garrison)
            return $"{hn} · yours · support {S.Host.Economy.SupportOf(hn, Me)}% · {troops}" + (S.Host.Support.IsUprising(hn) ? " · uprising" : "");
        }
        int? seen = S.LastSeenDay(hn);
        string whose = !S.Explored(hn) ? "unexplored" : !known ? "owner unknown" : owner == null ? "neutral" : S.You(owner.Value);
        string age = S.Sees(hn) || seen == null ? "" : $" (seen day {seen})";
        return $"{hn} · {whose}{age} · {RouteShort(h)}";
    }

    /// <summary>The routes through a system in a few words, for the hover line: its named major routes, else "minor route", else none.</summary>
    string RouteShort(int sys)
    {
        var links = G.NeighboursOf(sys);
        if (links.Count == 0) return "no lane here";
        var named = RouteNames(links);
        return named.Count == 0 ? "minor lane" : $"{string.Join(", ", named)} (major lane)";
    }

    static List<string> RouteNames(IEnumerable<Praedra.Core.Map.Neighbour> links) =>
        links.SelectMany(nb => nb.Lane.Routes.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();

    /// <summary>The lanes through a system, for the system window: named major routes, else "minor route", else open space.</summary>
    string RouteWords(int sys)
    {
        var links = G.NeighboursOf(sys);
        if (links.Count == 0) return "No lane here: ships reach it by a free jump through the open deep";
        var named = RouteNames(links);
        bool minor = links.Any(nb => nb.Lane.Tier != 1);
        if (named.Count == 0) return "Minor lane (1.5x speed)";
        return $"{string.Join(", ", named)} (major lane, 3x speed){(minor ? "; also minor lanes (1.5x)" : "")}";
    }

    /// <summary>How a path travels, for the order bar: legs along a route versus free jumps through open space.</summary>
    static string LegWords(IReadOnlyList<bool> routeHop)
    {
        int onRoute = routeHop.Count(r => r);
        int free = routeHop.Count - onRoute;
        if (onRoute == 0) return free == 1 ? " (one free jump, no lane)" : $" ({free} free jumps, no lane)";
        string r = onRoute == 1 ? "1 stretch on a lane" : $"{onRoute} stretches on lanes";
        return free == 0 ? $" ({r})" : $" ({r}, {free} free {(free == 1 ? "jump" : "jumps")})";
    }

    // ================================================================== the fleet move

    void StartMove(Fleet f)
    {
        CancelMove();
        _moveFleet = f.Id;
        _waypoints.Clear(); _view.Waypoints = null;
        _view.PickMode = true;
        _mgLayer.Visible = false;   // the windows step aside while a destination is picked: four fleet windows side by side cover the map
        _moveBanner = $"Move {S.NameOf(f)}: click a destination system (Esc cancels)";
        _panelDirty = true; _panelTimer = 0;
        RefreshTop();
    }

    /// <summary>Several fleets to one destination: the first shows the path, every one flies its own way there and stays its own fleet.</summary>
    void StartMoveMany(List<Fleet> fs)
    {
        if (fs.Count == 0) return;
        StartMove(fs[0]);
        _moveAlso.AddRange(fs.Skip(1).Select(f => f.Id));
        if (_moveAlso.Count > 0) { _moveBanner = $"Move {fs.Count} fleets: click a destination system (Esc cancels)"; RefreshTop(); }
    }

    /// <summary>
    /// The other fleets picked whose own path to `to` crosses a known trap: each flies its own path, so each is checked, and none is sent
    /// into a trap by the click alone. rule: m1-travel §Path rule.
    /// </summary>
    List<(Fleet F, MovePlan Plan)> RedOthers(string to) => _moveAlso
        .Select(id => S.Game.State.Fleets.TryGetValue(id, out var o) ? o : null)
        .Where(o => o != null && Still(o) && o.At != to)
        .Select(o => (o, S.Host.PlanMove(Me, o.Id, to, new List<string>())))
        .Where(x => x.Item2.Ok && x.Item2.Red).ToList();

    /// <summary>"Fleet 1", or "Fleet 1 and 2 other fleets" when several move together.</summary>
    string MovingWho(Fleet f) => _moveAlso.Count == 0 ? S.NameOf(f) : $"{S.NameOf(f)} and {Ui.Count(_moveAlso.Count, "other fleet", "other fleets")}";

    void CancelMove()
    {
        if (_mgLayer != null) _mgLayer.Visible = true;
        _moveFleet = -1; _moveAlso.Clear(); _moveHq = false; _moveChar = -1; _pickMission = false; _pickDest = null; _moveFighters = null; _view.PickMode = false; _view.PathPreview = null;
        _waypoints.Clear(); _view.Waypoints = null; _view.PathTraps = null; _view.PathRouteHop = null; _moveWarn = false;
        _lockedTo = null; _around = null;
        _panelDirty = true; _panelTimer = 0;
        RefreshTop();
    }

    void UpdatePreview(string forcedTo = null)
    {
        if (!S.Game.State.Fleets.TryGetValue(_moveFleet, out var f) || f.At == null) { CancelMove(); return; }
        _view.Waypoints = _waypoints.Count == 0 ? null : _waypoints.Select(w => G.TryFindSystem(w, out int i) ? i : -1).Where(i => i >= 0).ToList();
        int h = _view.Hovered;
        // nothing useful under the mouse: show the path through the waypoints so far, if any
        bool hovering = forcedTo != null || (h >= 0 && G.Systems[h].Name != f.At);
        string to = forcedTo ?? (hovering ? G.Systems[h].Name : _waypoints.Count > 0 ? _waypoints[^1] : null);
        var via = hovering ? _waypoints : _waypoints.Take(Math.Max(0, _waypoints.Count - 1)).ToList();
        // "Not sent yet" in so many words: a shift-click (Paul's habit from picking fleets) only adds a waypoint, and a bar that read like a
        // confirmed order left a fleet sitting at home (Paul 2026-11-24, "my fleet doesn't leave")
        string tail = _waypoints.Count == 0 ? "Not sent yet: click to send it. Shift-click adds a waypoint."
            : $"Not sent yet: click to send it, or press Enter to send it to {_waypoints[^1]}. Shift-click adds another waypoint, Backspace drops the last.";
        _moveWarn = false; _view.PathTraps = null; _around = null;
        if (to == null)
        {
            _view.PathPreview = null; _view.PathRouteHop = null;
            _moveBanner = $"Move {MovingWho(f)}: click a destination system (Esc cancels)";
        }
        else
        {
            var plan = S.Host.PlanMove(Me, f.Id, to, via);
            // the other fleets picked are checked even when the first has no route there (Ponytail on #348)
            var redOthers = _moveAlso.Count == 0 ? new List<(Fleet F, MovePlan Plan)>() : RedOthers(to);
            bool leadRed = plan.Ok && plan.Red;
            if (plan.Ok || redOthers.Count > 0)
            {
                _view.PathPreview = plan.Ok ? plan.Path.Select(n => G.TryFindSystem(n, out int i) ? i : -1).ToList() : null;
                _view.PathRouteHop = plan.Ok ? plan.RouteHop : null;
                string trip = plan.Ok ? $"{plan.HopTicks.Sum()} days, arrives day {plan.ArrivalDay}{LegWords(plan.RouteHop)}" : $"{S.NameOf(f)} has no route there and stays";
                string through = via.Count == 0 ? "" : " via " + string.Join(", ", via);
                if (leadRed || redOthers.Count > 0)
                {
                    _moveWarn = true;
                    _view.PathColor = leadRed ? TrapRed : new Color(1f, 1f, 1f, 0.9f);
                    var reds = (leadRed ? new[] { (F: f, Plan: plan) } : Array.Empty<(Fleet F, MovePlan Plan)>()).Concat(redOthers).ToList();
                    var traps = reds.SelectMany(r => r.Plan.Traps).GroupBy(t => t.System).Select(g => g.First()).OrderBy(t => t.System, StringComparer.Ordinal).ToList();
                    _view.PathTraps = traps.Select(t => G.TryFindSystem(t.System, out int i) ? i : -1).Where(i => i >= 0).ToList();
                    string where = string.Join(", ", traps.Select(t => $"{t.System} (seen day {t.SeenDay})"));
                    string who = reds.Count == 1 ? reds[0].F.Name : string.Join(", ", reds.Take(reds.Count - 1).Select(r => r.F.Name)) + " and " + reds[^1].F.Name;
                    _moveBanner = $"TRAP: an enemy interdictor was seen at {where}. It can stop {who} there, on a lane or off it.\n"
                        + $"{MovingWho(f)} to {to}{through}: {trip}. " + (_lockedTo != null ? "Choose below." : "Click to choose, or Shift-click a waypoint to steer around it.");
                    // a waypoint steers the first fleet only: offered when it alone is in danger
                    if (_lockedTo != null && leadRed && redOthers.Count == 0) _around = GoAround(f, to, via, plan);
                }
                else
                {
                    _view.PathColor = new Color(1f, 1f, 1f, 0.9f);
                    _moveBanner = $"{MovingWho(f)} to {to}{through}: {trip}.\n{tail}";
                }
            }
            else { _view.PathPreview = null; _view.PathRouteHop = null; _moveBanner = $"No route from {f.At} to {to} for this fleet."; }
        }
        RefreshTop();
    }

    /// <summary>A way past every known trap on a red path: one more waypoint (or the game's own trap-free path as waypoints), never taken without a click.</summary>
    (List<string> Via, MovePlan Plan)? GoAround(Fleet f, string to, List<string> via, MovePlan red)
    {
        if (!G.TryFindSystem(f.At, out int from) || !G.TryFindSystem(to, out int dest)) return null;
        var avoid = red.Traps.Select(t => G.TryFindSystem(t.System, out int i) ? i : -1).Where(i => i >= 0 && i != dest).ToHashSet();
        var p = Fm.FindPathAvoiding(from, dest, Fm.SpeedOf(f), avoid);
        if (!p.Ok || p.Systems.Count < 3) return null;
        var mids = p.Systems.Skip(1).Take(p.Systems.Count - 2).Select(i => G.Systems[i].Name).ToList();
        // the simplest steer first: one waypoint, tried from the middle of the trap-free path outwards
        foreach (var w in mids.OrderBy(m => Math.Abs(mids.IndexOf(m) - mids.Count / 2)).ThenBy(m => m, StringComparer.Ordinal))
        {
            var v = via.Append(w).ToList();
            var plan = S.Host.PlanMove(Me, f.Id, to, v);
            if (plan.Ok && !plan.Red) return (v, plan);
        }
        var all = via.Concat(mids).ToList();
        var full = S.Host.PlanMove(Me, f.Id, to, all);
        return full.Ok && !full.Red ? (all, full) : null;
    }

    /// <summary>The order bar at the bottom of the map: what the move will do, and its buttons when a choice is needed.</summary>
    void RefreshOrderBar()
    {
        if (_orderBar == null) return;
        bool show = InMoveMode;
        _orderBar.Visible = show;
        if (_selCard != null) _selCard.Visible = !show && SelectionCardWanted; // the order bar takes the bottom centre while a move is planned
        if (!show) return;
        string text = _moveBanner ?? "";
        int nl = text.IndexOf('\n');
        _orderTitle.Text = nl < 0 ? text : text[..nl];
        _orderBody.Text = nl < 0 ? "" : text[(nl + 1)..];
        _orderBody.Visible = _orderBody.Text.Length > 0;
        bool red = _moveFleet >= 0 && _moveWarn;
        // the HUD's window surface like every floating box (Paul 2026-11-14); a path through a known trap keeps its red frame
        _orderBar.AddThemeStyleboxOverride("panel", red ? Look.Box(new Color(Ui.DangerDeep, 0.97f), Ui.Danger, 2, 2, 2, 2, 16) : Look.Box(Look.Bg, Look.Frame, 1, 1, 1, 1, 16));
        _orderTitle.AddThemeColorOverride("font_color", red ? new Color("ffb4b4") : Look.Text);
        // a leader heading alone for an armed enemy fleet: the second line in amber, as the drag hint says it (caught on arrival)
        _orderBody.AddThemeColorOverride("font_color", _moveChar >= 0 && _moveWarn ? Ui.Warn : Look.Muted);
        Ui.Clear(_orderActions);
        if (_moveFleet >= 0 && _lockedTo != null && red)
        {
            bool many = _moveAlso.Count > 0;
            var anyway = OrderButton("Go anyway", many ? "Send every fleet picked, the ones on a red path too: they may be pulled out of the deep at the trap."
                : "Send the fleet on the red path: it may be pulled out of the deep at the trap.", () => SendMove(_lockedTo, _waypoints.ToList()), Ui.Danger);
            _orderActions.AddChild(anyway);
            if (many && S.Game.State.Fleets.TryGetValue(_moveFleet, out var first))
            {
                // the fleets with a route there and no known trap on it
                int safe = (S.Host.PlanMove(Me, first.Id, _lockedTo, _waypoints.ToList()) is { Ok: true, Red: false } ? 1 : 0)
                    + _moveAlso.Count(id => S.Game.State.Fleets.TryGetValue(id, out var o) && Still(o) && o.At != _lockedTo
                        && S.Host.PlanMove(Me, o.Id, _lockedTo, new List<string>()) is { Ok: true, Red: false });
                if (safe > 0)
                    _orderActions.AddChild(OrderButton($"Send only the {Ui.Count(safe, "fleet", "fleets")} with no trap",
                        "The fleets whose path crosses a known trap stay where they are.", () => SendMove(_lockedTo, _waypoints.ToList(), safeOnly: true), Look.Text));
            }
            if (_around is { } a)
            {
                string w = a.Via.Count == _waypoints.Count + 1 ? a.Via[^1] : string.Join(", ", a.Via.Skip(_waypoints.Count));
                _orderActions.AddChild(OrderButton($"Go around via {w}: {a.Plan.HopTicks.Sum()} days, no trap",
                    $"Arrives day {a.Plan.ArrivalDay}{LegWords(a.Plan.RouteHop)}. No known trap on the way.", () => SendMove(_lockedTo, a.Via), Look.Text));
            }
            else _orderActions.AddChild(Look.Words("No way around every known trap was found.", 16, Look.Muted));
        }
        _orderActions.AddChild(Ui.Grow());
        _orderActions.AddChild(OrderButton("Cancel (Esc)", "Stop picking: nothing is ordered.", CancelMove));
        _orderActions.Visible = true;
    }

    /// <summary>A button of the order bar in the windows' face: square, outlined, Pixel Operator 16, 8 px either side of its words; a line in
    /// <paramref name="line"/> (the danger red, or the words' colour for the way the bar recommends) when given.</summary>
    static Button OrderButton(string text, string tip, Action act, Color? line = null)
    {
        var b = StepButton(text, tip, act);
        b.CustomMinimumSize = new Vector2(0, 32);
        if (line is Color c)
        {
            b.AddThemeStyleboxOverride("normal", ButtonBox(c));
            foreach (var k in new[] { "font_color", "font_hover_color" }) b.AddThemeColorOverride(k, c == Look.Text ? Look.Text : new Color("ffb4b4"));
        }
        Padded(b);
        b.CustomMinimumSize = new Vector2(0, 32);
        return b;
    }

    /// <summary>Shift-click in move mode: the system becomes the next waypoint (not the fleet's own system). A shift-click on the last
    /// waypoint again sends the move there, as a plain click does: it used to do nothing, so a player holding Shift could never send it.</summary>
    void AddWaypoint(int idx)
    {
        if (!S.Game.State.Fleets.TryGetValue(_moveFleet, out var f) || f.At == null) return;
        string w = G.Systems[idx].Name;
        if (w == f.At || (_waypoints.Count > 0 && _waypoints[^1] == w)) return;
        _waypoints.Add(w);
        _lockedTo = null;
        UpdatePreview();
    }

    void DropWaypoint()
    {
        if (_waypoints.Count == 0) return;
        _waypoints.RemoveAt(_waypoints.Count - 1);
        _lockedTo = null;
        UpdatePreview();
    }

    void OnSystemPicked(int idx) => OnSystemPicked(idx, Input.IsKeyPressed(Key.Shift));

    /// <summary>Enter in move mode with waypoints: the move is sent to the last waypoint.</summary>
    void SendToLastWaypoint()
    {
        if (_waypoints.Count > 0 && G.TryFindSystem(_waypoints[^1], out int i)) OnSystemPicked(i, shift: false);
    }

    void OnSystemPicked(int idx, bool shift)
    {
        if (_moveHq) { OnHqPicked(idx); return; }
        if (_moveFighters != null) { OnFightersPicked(idx); return; }
        if (_moveChar >= 0) { OnCharPicked(idx); return; }
        if (_pickMission) { OnMissionPicked(idx); return; }
        if (_pickDest != null) { OnDestPicked(idx); return; }
        if (_moveFleet < 0) return;
        if (!S.Game.State.Fleets.TryGetValue(_moveFleet, out var f) || f.At == null) { CancelMove(); return; }
        if (shift && !(_waypoints.Count > 0 && _waypoints[^1] == G.Systems[idx].Name)) { AddWaypoint(idx); return; }
        string to = G.Systems[idx].Name;
        if (to == f.At) return;
        var via = _waypoints.ToList();
        if (via.Count > 0 && via[^1] == to) via.RemoveAt(via.Count - 1);   // sent to its last waypoint: no "to Alumen via Alumen" (Ponytail on #382)
        var plan = S.Host.PlanMove(Me, f.Id, to, via); // the same path the order will fly
        if ((plan.Ok && plan.Red) || (_moveAlso.Count > 0 && RedOthers(to).Count > 0))
        {
            // a known trap on the way of any fleet picked: never sent by the click alone (the bar offers Go anyway / Go around or
            // Send only the fleets with no trap / Cancel)
            _lockedTo = to;
            UpdatePreview(to);
            return;
        }
        SendMove(to, via);
    }

    /// <summary>Sends the move; with safeOnly, a fleet whose path crosses a known trap stays where it is.</summary>
    void SendMove(string to, List<string> via, bool safeOnly = false)
    {
        if (!S.Game.State.Fleets.TryGetValue(_moveFleet, out var f) || f.At == null) { CancelMove(); return; }
        var also = _moveAlso.ToList();
        // with several fleets, one with no route there stays (and says so); with safeOnly, so does one whose path crosses a known trap
        bool Stays(Fleet x, List<string> v)
        {
            var p = S.Host.PlanMove(Me, x.Id, to, v);
            if (also.Count > 0 && !p.Ok) { Toast($"{S.NameOf(x)} has no route to {to}: it stays.", MsgKind.Warn); return true; }
            return safeOnly && p is { Ok: true, Red: true };
        }
        if (!Stays(f, via)) SendFleetMove(f, to, via);
        // the other fleets picked: each its own path to the same place (the waypoints are the first fleet's; the others take theirs)
        foreach (var id in also)
            if (S.Game.State.Fleets.TryGetValue(id, out var o) && Still(o) && o.At != to && !Stays(o, new List<string>())) SendFleetMove(o, to, new List<string>());
        CancelMove();
        _fleetListDirty = true;
        if (also.Count > 0) MgRefreshSoon();
    }

    void SendFleetMove(Fleet f, string to, List<string> via)
    {
        if (MergesAwayWhy(f) is string gone) { Toast(gone, MsgKind.Warn); return; }   // the core would refuse it: the fleet is gone by then
        var plan = S.Host.PlanMove(Me, f.Id, to, via);
        // the last move given wins: the core would keep the first and refuse the second (QA-99). rule: m1-clock-and-orders §Orders in (withdraw)
        ReplaceFleetMove(f.Id);
        long seq = Fm.SubmitMove(Me, f.Id, to, via);
        S.TrackFleet(f.Id, seq, $"Move {S.NameOf(f)} to {to}");
        if (plan.Ok) S.PlanMove(f.Id, new GameSession.PlannedMove(to, plan.Path.ToList(), plan.HopTicks.Sum(), plan.ArrivalDay, seq));
        string viaWords = via.Count == 0 ? "" : " via " + string.Join(", ", via);
        string trapWords = plan.Red ? $" (warned: interdictor seen at {string.Join(", ", plan.Traps.Select(t => t.System))})" : "";
        S.Say($"Order sent: move {S.NameOf(f)} to {to}{viaWords}{trapWords}.", plan.Red ? MsgKind.Warn : MsgKind.Info, to);
        AddLogItem(S.Messages[^1], false);
        Toast(plan.Ok ? $"{S.NameOf(f)} to {to}: arrives day {plan.ArrivalDay}." : $"Order sent: move {S.NameOf(f)} to {to}.", plan.Red ? MsgKind.Warn : MsgKind.Info);
    }

    // ================================================================== the Hearth's move (Collective)

    void StartHqMove()
    {
        CancelMove();
        _moveHq = true;
        _view.PickMode = true;
        _moveBanner = "Move HQ: click one of your systems (Esc cancels)";
        _panelDirty = true; _panelTimer = 0;
        RefreshTop();
    }

    void UpdateHqPreview()
    {
        string at = S.MyHqSystem;
        if (at == null) { CancelMove(); return; }
        int h = _view.Hovered;
        if (h < 0 || G.Systems[h].Name == at) { _view.PathPreview = null; _moveBanner = "Move HQ: click one of your systems (Esc cancels)"; }
        else
        {
            string to = G.Systems[h].Name;
            var pr = Fm.FindPath(at, to, S.Fog.HqRules.Speed);
            if (!pr.Ok) { _view.PathPreview = null; _moveBanner = $"No route from {at} to {to} for the HQ."; }
            else
            {
                _view.PathPreview = pr.Systems;
                _view.PathColor = new Color(Ui.Gold, 0.9f);
                bool held = S.OwnerOf(to) == Me;
                _moveBanner = held ? $"HQ to {to}: {pr.TotalTicks} days, arrives day {S.Game.Day + pr.TotalTicks}.\nClick to confirm. On the way the HQ cannot be attacked."
                                   : $"{to} is not yours: the HQ can only move to a system you hold.";
            }
        }
        RefreshTop();
    }

    void OnHqPicked(int idx)
    {
        string at = S.MyHqSystem;
        string to = G.Systems[idx].Name;
        if (at == null || to == at) return;
        S.SubmitMoveHq(to); // the core judges it when the clock moves: refusals come back in Messages with the reason
        S.Say($"Order sent: move the HQ to {to}.", MsgKind.Info, to);
        AddLogItem(S.Messages[^1], false);
        CancelMove();
    }

    // ================================================================== fighters flying on their own (rule: m3-fleets §Unescorted squadrons)

    void StartFighterMove(string from, List<int> squadrons)
    {
        CancelMove();
        _moveFighters = squadrons;
        _moveFightersFrom = from;
        _view.PickMode = true;
        _moveBanner = $"Fly {Ui.Count(squadrons.Count, "fighter squadron", "fighter squadrons")} from {from}: click a destination system (Esc cancels)";
        _panelDirty = true; _panelTimer = 0;
        RefreshTop();
    }

    /// <summary>The squadrons fly as one group at the speed of the slowest: the largest rating (rule: m3-fleets §Unescorted squadrons, §Fleet speed).</summary>
    int FighterSpeed => Praedra.Core.Travel.TravelFormula.FleetSpeed(Array.Empty<int>(), _moveFighters.Select(S.Host.Economy.Find).Where(o => o != null).Select(Fm.SpeedOfShip));

    void UpdateFighterPreview()
    {
        int h = _view.Hovered;
        string from = _moveFightersFrom;
        if (h < 0 || G.Systems[h].Name == from) { _view.PathPreview = null; return; }
        string to = G.Systems[h].Name;
        var pr = Fm.FindPath(from, to, FighterSpeed);
        if (!pr.Ok) { _view.PathPreview = null; _moveBanner = $"No way from {from} to {to} for these fighters."; }
        else
        {
            _view.PathPreview = pr.Systems;
            _view.PathColor = new Color(Ui.You, 0.9f);
            _moveBanner = $"Fighters to {to}: {pr.TotalTicks} days, arrive day {S.Game.Day + pr.TotalTicks}. Click to send. They land and stay based there.";
        }
        RefreshTop();
    }

    void OnFightersPicked(int idx)
    {
        string to = G.Systems[idx].Name;
        if (to == _moveFightersFrom) return;
        var ids = _moveFighters;
        S.Track(Fm.SubmitMoveSquadrons(Me, ids, to), $"Fly fighters to {to}");
        Sent($"fly {Ui.Count(ids.Count, "fighter squadron", "fighter squadrons")} from {_moveFightersFrom} to {to}", to);
        CancelMove();
        _fleetListDirty = true;
    }
}
