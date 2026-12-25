using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Construction;
using Praedra.Core.Missions;

namespace PraedraViewer;

/// <summary>Finds and clicks real buttons in a node tree (used by the headless --playtest mode).</summary>
public static class UiTest
{
    public static T Find<T>(Node root, string prefix) where T : BaseButton
    {
        foreach (var c in root.GetChildren())
        {
            if (c is T b && b.IsVisibleInTree() && TextOf(b).StartsWith(prefix, StringComparison.Ordinal)) return b;
            var r = Find<T>(c, prefix);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>The button whose full words are exactly <paramref name="name"/>: "Build Decree" must not find "Build Decree II".</summary>
    public static T FindExact<T>(Node root, string name) where T : BaseButton
    {
        foreach (var c in root.GetChildren())
        {
            if (c is T b && b.IsVisibleInTree() && TextOf(b) == name) return b;
            var r = FindExact<T>(c, name);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>Meta key for a short button's full words ("Move..." on a leader's card is "Move Nobody..."); the finder matches either.</summary>
    public const string FullName = "full_name";

    /// <summary>A button's full words.</summary>
    public static string TextOf(BaseButton b) => b.HasMeta(FullName) ? b.GetMeta(FullName).AsString() : b switch { Button x => x.Text ?? "", LinkButton l => l.Text ?? "", _ => "" };

    public static bool Has(Node root, string prefix) => Find<BaseButton>(root, prefix) != null;

    /// <summary>Click the first visible button starting with <paramref name="prefix"/>: sets the toggle state like a click would, then raises Pressed.
    /// Returns false if there is none or it is disabled (a real click would do nothing).</summary>
    public static bool Click(Node root, string prefix)
    {
        var b = Find<BaseButton>(root, prefix);   // a button or a link (the windows' links, 2026-11-14)
        if (b == null || b.Disabled) return false;
        if (b.ToggleMode && !b.ButtonPressed) b.SetPressedNoSignal(true);
        b.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    public static IEnumerable<string> Texts(Node root)
    {
        foreach (var c in root.GetChildren())
        {
            if (c is BaseButton b && (b is Button or LinkButton) && b.IsVisibleInTree()) yield return TextOf(b);
            foreach (var t in Texts(c)) yield return t;
        }
    }
}

/// <summary>Test hooks used by the headless --playtest mode: they click the real buttons of the real panels (the same Pressed signal a mouse click raises).</summary>
public partial class GameScreen
{
    /// <summary>Where a mouse can click now: only the dialog on top while one is open (the veil blocks the rest), else the whole screen.</summary>
    Node ClickRoot => _modalStack.Count > 0 ? _modalStack[^1] : this;
    internal bool Has(string prefix) { Dismiss(prefix); return UiTest.Has(ClickRoot, prefix) || (_menuPopup.Visible && UiTest.Has(_menuPopup, prefix)); }
    internal bool Enabled(string prefix) { Dismiss(prefix); return (UiTest.Find<BaseButton>(MenuFirst, prefix) ?? UiTest.Find<BaseButton>(ClickRoot, prefix)) is { Disabled: false }; }
    internal bool Click(string prefix) { Dismiss(prefix); return (_menuPopup.Visible && _modalStack.Count == 0 && UiTest.Click(_menuPopup, prefix)) || UiTest.Click(ClickRoot, prefix); }

    /// <summary>A report that opened by itself on a day (a battle, a capture) and is not what the next step looks for is closed first, as a
    /// player closes it before clicking elsewhere. A step that looks at the report itself (Close, Go there) still finds it open. The enemy's
    /// bigger fights since the Hand's bigger start (2026-11-19) open such reports in the middle of steps that are about something else.</summary>
    void Dismiss(string prefix)
    {
        if (_modalStack.Count == 0 || _modalStack[^1] != _reportPanel || UiTest.Has(_reportPanel, prefix)) return;
        GD.Print($"  (day {S.Game.Day}: closed the report \"{_reportTitle.Text}\" to reach '{prefix}')");
        HideModal(_reportPanel);
    }

    /// <summary>What a player does for a window that is not open: open the menu and click it there (the menu closes itself).
    /// Kept apart from Click so a button dropped from the screen still fails its check.</summary>
    internal bool ClickViaMenu(string prefix)
    {
        if (_modalStack.Count > 0 || _menuPopup.Visible) return false;
        ToggleMenu();
        if (UiTest.Click(_menuPopup, prefix)) return true;
        ToggleMenu();
        return false;
    }
    Node MenuFirst => _menuPopup.Visible && _modalStack.Count == 0 ? _menuPopup : ClickRoot;
    internal IEnumerable<string> ButtonTexts() => UiTest.Texts(ClickRoot);

    /// <summary>What the frame loop does for a dirty panel, at once.</summary>
    internal void PlayRefresh()
    {
        _panelDirty = false; _fleetListDirty = false; _attentionDirty = false;
        RefreshAttention(); RebuildPanel(); RefreshTop();
        if (MissionWin() is { Stale: true } mw) RebuildMg(mw);   // the Mission window follows its plan at once, as the next frame would
    }

    internal bool PlayDay() { var r = RunDay(); PlayRefresh(); return r; }
    internal bool HowToVisible => _howPanel.Visible;
    internal bool CharactersOpen => _drawer.Visible && _tab == DrawerTab.Leaders;
    internal bool MissionsOpen => _drawer.Visible && _tab == DrawerTab.Missions && _plan == null;
    internal bool PlannerOpen => _plan != null && MissionWindowOpen;
    internal string TabName => _tab.ToString();
    internal void OpenTab(string name) { if (Enum.TryParse<DrawerTab>(name, out var t)) ShowTab(t); PlayRefresh(); }
    internal (System.Collections.Generic.List<int> Chars, System.Collections.Generic.List<int> Sfs) PlanTeam => (_plan?.Chars.ToList() ?? new(), _plan?.Sfs.ToList() ?? new());
    /// <summary>Tick or untick a team member in the mission planner (the CheckBox's toggle, as a click would).</summary>
    /// <summary>Tick or untick a member in the Mission window's Team tab (its row, by name), as a click on the row does.</summary>
    internal bool SetTeam(string prefix, bool on) => SetMissionRow("Team " + prefix, on);

    /// <summary>Tick or untick a special force in the Mission window's Decoys tab.</summary>
    internal bool SetDecoy(string prefix, bool on) => SetMissionRow("Decoy " + prefix, on);

    bool SetMissionRow(string key, bool on)
    {
        if (MissionWin() is not { } w) return false;
        if (UiTest.Find<Button>(w.Panel, key) is not { } b || b.Disabled) return false;
        if (b.GetMeta("ticked").AsBool() != on) b.EmitSignal(BaseButton.SignalName.Pressed);
        RebuildMg(w);
        return true;
    }

    /// <summary>The Mission window's words (labels), or "" when it is shut.</summary>
    internal string MissionText() => MissionWin() is { } w ? LabelsIn(w.Panel) : "";

    /// <summary>Pick a type in the Mission window's dropdown, as a player does: open the list, click the type. False when it is not listed.</summary>
    internal bool ChooseMissionType(string words)
    {
        if (MissionWin() is not { } w) return false;
        if (_plan is { ListOpen: false }) { _plan.ListOpen = true; RebuildMg(w); }
        bool ok = UiTest.Click(w.Panel, $"Mission type {words}");
        if (!ok) { _plan.ListOpen = false; }
        RebuildMg(w);
        return ok;
    }

    /// <summary>The open list's lines: each type's name, whether it can go now, and its one-liner or the reason it can't.</summary>
    internal List<(string Name, bool Can, string Said)> MissionTypes()
    {
        if (!MissionWindowOpen || _plan == null) return new();
        // what the open list draws (TypeRow), read without building it: the headless playtest never drains Godot's message queue
        return ListedKinds().Select(k => KindRefusal(k) is string why ? (KindName(k), false, why) : (KindName(k), true, GameSession.KindShort(k, Me, MergedUprising))).ToList();
    }

    internal System.Collections.Generic.List<int> PlanDecoys => _plan?.Decoys.ToList() ?? new();
    internal void PressKey(Key k, bool ctrl = false, bool shift = false) { var e = new InputEventKey { Keycode = k, Pressed = true, CtrlPressed = ctrl, ShiftPressed = shift }; _UnhandledKeyInput(e); }
    internal bool ConfirmVisible => _confirmPanel.Visible;
    internal string ConfirmTitle => _confirmTitle.Text;
    internal string ConfirmBody => _confirmBody.Text;
    internal string ConfirmText => _confirmBody.Text;
    internal bool ReportVisible => _reportPanel.Visible;
    internal string ReportText => _reportTitle.Text + "\n" + _reportBody.Text;
    internal bool VictoryVisible => _victoryPanel.Visible;
    internal string VictoryText => LabelsIn(_victoryPanel);
    internal bool GoalVisible => _goalPanel.Visible;
    internal string GoalText => LabelsIn(_goalPanel);
    internal string GoalButtonText => _goalButton.GetMeta(UiTest.FullName).AsString();
    internal bool SavesVisible => _savePanel.Visible;
    internal bool SettingsVisible => _settingsPanel.Visible;
    internal bool MenuVisible => _menuPopup.Visible;
    internal bool AnyModal => OverlayOpen;
    internal bool Playing => _playing;
    internal int SpeedValue => Speeds[_speedIndex];
    internal string Banner => InMoveMode ? _moveBanner ?? "" : _banner.GetParent<Control>().Visible ? _banner.Text : "";
    internal string TopText => $"Day {_dayLabel.Text} | {_rawLabel.Text} | {_refinedLabel.Text} | {_upkeepLabel.Text} | {(_ordersLabel.IsVisibleInTree() ? _ordersLabel.Text : "")}";
    /// <summary>The mark shown by Refined now, read from the picture on screen (null: none shows).</summary>
    internal RefinedWay? RefinedWayShown => !_refinedMark.Visible ? null
        : _refinedMark.Texture == WayPicture(RefinedWay.Falling) ? RefinedWay.Falling
        : _refinedMark.Texture == WayPicture(RefinedWay.Rising) ? RefinedWay.Rising : RefinedWay.Steady;
    /// <summary>The Refined stock's width now, and the frame's width it must keep while the names show (none on a narrow bar).</summary>
    internal (float Now, float Room) RefinedCellWidth => (Math.Max(_refinedCell.Size.X, _refinedCell.GetCombinedMinimumSize().X), _barLevel < 1 ? RefinedW : float.PositiveInfinity);
    /// <summary>Shows the mark whatever the flow says, until the next refresh: its width is checked even on a game whose stock is not falling.</summary>
    internal void ForceRefinedMark() => ShowRefinedWay(RefinedWay.Falling);
    /// <summary>Every idle shipyard and training yard of yours gets an order for <paramref name="count"/> of its cheapest unit, so the yards
    /// use refined (the red ▼ by Refined). Returns how many orders were given.</summary>
    internal int PlayBusyYards(int count)
    {
        var eco = S.Host.Economy; var cons = S.Host.Construction; int given = 0;
        foreach (var n in S.Game.State.SystemOwners.Where(kv => kv.Value == Me).Select(kv => kv.Key).OrderBy(k => k, StringComparer.Ordinal).ToList())
            foreach (var fam in IdleYardFamilies(n).Where(f => f != Praedra.Core.Construction.YardFamily.Construction))
            {
                var row = eco.Costs.Rows.Where(r => (Me == Praedra.Core.Clock.Side.Hand ? r.Hand : r.Collective) && r.Cost > 0
                        && Praedra.Core.Construction.Yards.BuiltBy(r.Category) == fam && cons.IsResearched(Me, r.Name))
                    .OrderBy(r => r.Cost).ThenBy(r => r.Name, StringComparer.Ordinal).FirstOrDefault();
                if (row == null) continue;
                cons.SubmitBuild(Me, n, fam, row.Name, count);
                given++;
            }
        return given;
    }
    internal string[] TopTips => new[] { _rawLabel.TooltipText, _refinedCell.TooltipText, _upkeepCell.TooltipText, _dayLabel.TooltipText };   // Refined and Upkeep: the cell's words (the number shows the card)
    internal string PanelText() => LabelsIn(_pv);
    static string LabelsIn(Node n) => string.Join("\n", AllNodes(n).OfType<Label>().Where(l => l.IsVisibleInTree() || !l.IsInsideTree()).Select(l => l.Text));
    internal void PickSystem(string name) { if (G.TryFindSystem(name, out int i)) OnSystemPicked(i); }
    /// <summary>A shift-click on a system, as the map's Shift+click would do.</summary>
    internal void ShiftPickSystem(string name) { if (G.TryFindSystem(name, out int i)) OnSystemPicked(i, shift: true); }
    /// <summary>Withdraws the move order given to a fleet today, as a new order for it would.</summary>
    internal void TakeBackMove(int fleet) => ReplaceFleetMove(fleet);
    internal void Frame(double seconds) => _Process(seconds);
    internal int LogRows => _log.ItemCount;
    internal string ToastText => string.Join("\n", _toasts.SelectMany(t => AllNodes(t.Card).OfType<Label>()).Select(l => l.Text));
    internal string HqStatusText => _hqStatusLabel.GetParent<Control>().Visible ? _hqStatusLabel.Text : "";
    internal IReadOnlyList<string> AttentionTitles => _attention.Select(a => a.Title).ToList();
    internal string AttentionWhy(string key) => _attention.FirstOrDefault(a => a.Key == key)?.Why ?? "";
    /// <summary>The order bar is drawn over the windows (a later sibling of their layer) and shows now.</summary>
    internal bool OrderBarOverWindows => _orderBar.IsVisibleInTree() && _orderBar.GetParent() is Control p && p.GetParent() == _mgLayer.GetParent() && p.GetIndex() > _mgLayer.GetIndex();
    internal string OrderBarText => _orderBar.Visible ? _orderTitle.Text + "\n" + _orderBody.Text : "";
    /// <summary>The colour of the order bar's second line (amber when a leader heading alone may be caught on arrival).</summary>
    internal Color OrderBodyColor => _orderBody.GetThemeColor("font_color");
    /// <summary>The systems the sector window shows, in card order.</summary>
    internal IReadOnlyList<string> SectorViewCards => _secCards.Keys.ToList();
    /// <summary>The words on one card (owner, numbers, links), for the playtest.</summary>
    // the tile draws its name (Ui/SystemTile.cs): read it from the tile's data, with any labels it still holds
    internal string SectorCardText(string system) => _secCards.TryGetValue(system, out var c)
        ? string.Join("\n", c.GetChildren().OfType<SystemTile>().Select(t => t.D.Name).Append(LabelsIn(c)).Where(x => !string.IsNullOrEmpty(x))) : null;
    /// <summary>What one sector tile draws (colours, name), for the playtest.</summary>
    internal SystemTile.Data SectorTileData(string system) => _secCards.TryGetValue(system, out var c) ? c.GetChildren().OfType<SystemTile>().FirstOrDefault()?.D : null;
    internal string SectorCardTip(string system) => _secCards.TryGetValue(system, out var c) ? c.TooltipText : null;
    internal bool SectorOnLeft => _secWin != null && _secWin.Position.X < _secLayer.Size.X / 4;
    internal float SectorWindowWidth => _secWin?.Size.X ?? 0;
    internal string MarkedSectorName => _view.SectorName(_view.MarkedSector);
    internal bool BottomLeftShown => _bottomLeft.Visible;

    /// <summary>
    /// Paul's top bar (ui-update-nov-24): the stocks, the day and the clock are in it; it and what it opens (search results, the layers
    /// list) are over the windows and under the notes and dialogs; the windows start under it. At the widths the interface sizes leave
    /// (1440 px at 100%, then 110%, 125%, 140%) its two sides fit without overlapping: at full width as drawn, narrower by shrinking the
    /// search until it reaches the stocks' line, then dropping the stocks' names. Null, or what is wrong.
    /// </summary>
    internal string TopBarProblem()
    {
        int Layer(Node n) { while (n != null && n.GetParent() != this) n = n.GetParent(); return n?.GetIndex() ?? -1; }
        bool InBar(Control c) => c != null && c.FindParent("TopBar") == _barLayer;
        if (!InBar(_rawLabel) || !InBar(_refinedLabel) || !InBar(_upkeepLabel) || !InBar(_dayLabel) || !InBar(_playButton) || !InBar(_goalButton) || !InBar(_search) || !InBar(_advisorButton))
            return "the stocks, day, clock, goal, search and advisor are not all in the top bar";
        if (_speedChips.Count != 3) return $"{_speedChips.Count} speed buttons, not 1x 2x 5x";
        if (!(Layer(_mgLayer) < Layer(_barLayer) && Layer(_barLayer) < Layer(_noteLayer) && Layer(_noteLayer) < Layer(_modalLayer)))
            return "the top bar is not between the windows and the notes";
        if (_searchResults.GetParent() != _barLayer || _layersCard.GetParent() != _barLayer) return "the search results or the layers list do not hang from the top bar";
        if (ClampWin(new Vector2(100, 0), new Vector2(400, 300)).Y <= _searchBox.GetCombinedMinimumSize().Y)
            return "a window dragged to the top would cover the bar's boxes";
        foreach (var l in new[] { _goalCaption, _rawCaption, _refinedCaption, _upkeepCaption, _sideLabel, _dayLabel })
            if (l.GetCombinedMinimumSize().X <= 0) return $"the bar's word \"{l.Text}\" has no width";
        // an open drop-down lets a dragged chip through to the window under it (the short notes are in the bottom-right corner, away from it)
        bool wasOpen = _layersCard.Visible;
        if (!wasOpen) ToggleLayers();
        SyncNoteLayer(true);
        bool through = _layersCard.MouseBehaviorRecursive == MouseBehaviorRecursiveEnum.Disabled && _searchResults.MouseBehaviorRecursive == MouseBehaviorRecursiveEnum.Disabled;
        SyncNoteLayer(false);
        bool back = _layersCard.MouseBehaviorRecursive != MouseBehaviorRecursiveEnum.Disabled;
        if (!wasOpen) ToggleLayers();
        if (!through || !back) return "the drop-downs do not let a dragged chip through (or keep blocking it after)";
        // the Layers chip's stacked-sheets icon (Paul 2026-11-25, "B") is lit with its word: light while the list is open, grey when shut
        if (_layersCard.Visible) ToggleLayers();
        bool iconRest = _layersIcon.Texture == _layersTex[0];
        ToggleLayers();
        bool iconLit = _layersIcon.Texture == _layersTex[2];
        ToggleLayers();
        if (wasOpen) ToggleLayers();
        if (_layersIcon.GetParent() != _layersButton || !iconRest || !iconLit) return "the Layers chip has no icon, or its icon does not light with the word";
        // one drop-down at a time: they hang side by side and the results are wider than the search box
        if (_layersCard.Visible) ToggleLayers();
        ToggleLayers();
        SetSearch("a");
        bool searchClosedLayers = _searchResults.Visible && !_layersCard.Visible;
        ToggleLayers();
        bool layersClosedSearch = _layersCard.Visible && !_searchResults.Visible;
        ToggleLayers();
        CloseSearch();
        if (wasOpen) ToggleLayers();
        if (!searchClosedLayers || !layersClosedSearch) return "the search results and the layers list can be open together, one over the other";
        // the drop-downs speak the bar's pixel words (Paul 2026-11-15, "Yes A"), and a hit reached with the arrow keys is lit
        foreach (var lb in _layerButtons.Append(_routesChip).Append(_deliveriesChip).Append(_legendButton))
            if (lb.GetThemeFont("font") != BarFont) return $"the layers list's \"{lb.Text}\" is not in the bar's pixel font";
        // Pixel Operator has é and ñ, so "Ciénaga" stays in it; a word with ł is set on Pixel Operator's line (the second font's line
        // trimmed to it), so it stands level with its neighbours
        if (BarFontFor("Ciénaga") != BarFont) return "a name with é (Ciénaga) leaves the bar's pixel font, though Pixel Operator has é";
        var plainLine = new TextLine(); plainLine.AddString("Charter", BarFont, BarTextSize);
        var wideLine = new TextLine(); wideLine.AddString("Wisła", BarFontFor("Wisła"), BarTextSize);
        if (BarFontFor("Wisła") != BarFontWide || BarFontWide is not FontVariation { Fallbacks.Count: > 0 })
            return "a name with a letter Pixel Operator lacks (ł) has no second font for it";
        if (Math.Abs(wideLine.GetLineAscent() - plainLine.GetLineAscent()) > 0.5f || Math.Abs(wideLine.GetLineDescent() - plainLine.GetLineDescent()) > 0.5f)
            return $"a word with ł sits on another line ({wideLine.GetLineAscent():0}+{wideLine.GetLineDescent():0} px) than Pixel Operator's ({plainLine.GetLineAscent():0}+{plainLine.GetLineDescent():0})";
        SetSearch("chart");
        var hit = _searchList.GetChildCount() > 0 ? _searchList.GetChild(0) as Button : null;
        var hitWords = hit?.FindChildren("*", "Label", true, false).OfType<Label>().ToList();
        bool pixel = hitWords is { Count: 2 } && hitWords.All(l => l.GetThemeFont("font") == BarFontWide) && ((FontVariation)BarFontWide).BaseFont == BarFont;
        hit?.GrabFocus();
        bool lit = hitWords is { Count: 2 } && hitWords[1].GetThemeColor("font_color") == BarValue;
        hit?.ReleaseFocus();
        bool unlit = hitWords is { Count: 2 } && hitWords[1].GetThemeColor("font_color") == BarLabel;
        CloseSearch();
        if (wasOpen && !_layersCard.Visible) ToggleLayers();   // the search closed it
        if (!pixel) return "the search results are not in the bar's pixel font";
        if (!lit || !unlit) return "a search hit reached with the arrow keys is not lit, or stays lit after";
        string why = null;
        foreach (float w in new[] { 1440f, 1440f / 1.1f, 1440f / 1.25f, 1440f / 1.4f })
        {
            PlaceBarIn(w);
            float left = _barLeft.GetCombinedMinimumSize().X, right = _barRight.GetCombinedMinimumSize().X;
            bool joined = !_searchEnd.Visible;   // a narrowed search reaches the stocks' line (review 24)
            if (left + (joined ? 0 : BarMinGap) + right > w + 0.5f) { why = $"at {w:0} px the bar's sides overlap ({left:0} + {right:0})"; break; }
            if (joined && left + right < w - 1f) { why = $"at {w:0} px a narrowed search leaves {w - left - right:0} px of strip before the stocks"; break; }
            if (w == 1440f && (_barLevel != 0 || SearchWidth != SearchWide || joined)) { why = "at 1440 px the bar is not as Paul drew it"; break; }
        }
        PlaceBar();
        return why;
    }

    /// <summary>The dialogs that hold a body, each with a way to open it (a long report for the report).</summary>
    IEnumerable<(string Name, Action Open, Control Panel)> Dialogs() => new (string, Action, Control)[]
    {
        ("How you win", ShowGoal, _goalPanel), ("Load a game", () => ShowSaves(false), _savePanel), ("Save the game", () => ShowSaves(true), _savePanel),
        ("Settings", ShowSettings, _settingsPanel), ("How to play", ShowHowTo, _howPanel), ("Victory", () => ShowVictory(S.Player), _victoryPanel),
        ("Report", () => ShowReport(new Message(S.Game.Day, "A long report", null, MsgKind.Info, "A long report", string.Join("\n", Enumerable.Range(1, 60).Select(i => $"Line {i} of a long report."))) ), _reportPanel),
    };

    /// <summary>
    /// QA-105: at 140% the screen is 1029 x 579 and the Goal dialog was 628 px tall, Load 581. Every dialog must fit that screen less its
    /// margins, its body scrolling for the rest, with the head and the buttons still in it. Null, or what is wrong. Puts the dialogs back as they were.
    /// </summary>
    internal string DialogFitProblem(float screen = 579)
    {
        var open = _modalStack.ToList();
        string why = null;
        foreach (var (name, show, panel) in Dialogs())
        {
            show();
            if (!_dialogBodies.TryGetValue(panel, out var b) || b.Holder.GetParent()?.GetParent() != panel) { why = $"\"{name}\" has no body that can scroll"; break; }
            FitDialogIn(panel, screen);
            float tall = panel.GetCombinedMinimumSize().Y, room = screen - 2 * DialogMargin;
            if (tall > room + 1) { why = $"\"{name}\" is {tall:0} px tall on a {screen:0} px screen (room {room:0})"; break; }
            bool scrolls = b.Body.GetCombinedMinimumSize().Y > b.Holder.CustomMinimumSize.Y;
            int right = (int)b.Pad.GetThemeConstant("margin_right");
            if (scrolls && right >= BarReach) { why = $"\"{name}\" scrolls but its text runs under the bar"; break; }
        }
        foreach (var (_, _, panel) in Dialogs()) HideModal(panel);
        foreach (var p in open) if (!_modalStack.Contains(p)) { _modalStack.Add(p); p.Visible = true; }
        _modalLayer.Visible = _modalStack.Count > 0;
        foreach (var p in _modalStack) FitDialog(p);
        return why;
    }
    internal float ScreenWidth => _secLayer?.Size.X ?? 0;
    internal string LayerName => _layer.ToString();
    internal Praedra.Core.Clock.Side Player => S.Player;
    internal GalaxyView.MapMark? MarkOf(string system) => G.TryFindSystem(system, out int i) ? LayerMarkOf(i) : null;
    internal void SetSearch(string text) { _search.Text = text; RefreshSearch(); }
    internal IReadOnlyList<string> SearchHits => _hits.Select(h => $"{h.Name}   {h.Detail}").ToList();
    internal void SubmitSearch() { if (_hits.Count > 0) PickHit(0); }
    internal int SelectedSystemIndex => _view.Selected;
    /// <summary>The rows of the Build tab now: name, can it be ordered here, and the reason shown when not (or the warning when it can).</summary>
    internal string SelectedSystemName => _view.Selected >= 0 ? G.Systems[_view.Selected].Name : null;
    internal IReadOnlyList<string> EnemyMarkerSystems() => _fleets.EnemyMarkerSystems();
    internal IReadOnlyList<int> DrawnFleetIds() => _fleets.DrawnFleetIds();
    internal IReadOnlyList<string> MoverLabels() => _fleets.MoverLabels();
    /// <summary>Press Layers > Deliveries as a click would; returns whether the row is now lit.</summary>
    internal bool PressDeliveries() { _deliveriesChip.EmitSignal(BaseButton.SignalName.Pressed); return _deliveriesChip.ButtonPressed; }
    internal bool DrawnDestroyed(string system) => G.TryFindSystem(system, out int i) && _view.DrawsDestroyed(i);
    internal bool DrawnUnknown(string system) => G.TryFindSystem(system, out int i) && _view.IsUnknown(i);
    internal string HoverTextFor(string system) { if (!G.TryFindSystem(system, out int i)) return ""; _view.ShotHover(i); OnViewChanged(); return _hoverLabel.Text; }
    internal bool SetCheck(string prefix, bool on)
    {
        foreach (var c in AllNodes(ClickRoot == this ? _pv : ClickRoot))
            if (c is CheckButton or CheckBox && c is Button cb && cb.Text.StartsWith(prefix, StringComparison.Ordinal)) { cb.ButtonPressed = on; return true; }
        return false;
    }
    static IEnumerable<Node> AllNodes(Node n) { foreach (var c in n.GetChildren()) { yield return c; foreach (var d in AllNodes(c)) yield return d; } }

    /// <summary>Click the newest log row for which <paramref name="pred"/> holds (the row click handler, as a mouse would).</summary>
    internal bool ClickLog(Func<Message, bool> pred)
    {
        for (int i = _logMessages.Count - 1; i >= 0; i--)
            if (pred(_logMessages[i])) { OnLogClicked(i, Vector2.Zero, 1); return true; }
        return false;
    }
    internal void SetFilter(string name) { var b = _filterButtons.FirstOrDefault(x => x.Text == name); if (b != null) { b.SetPressedNoSignal(true); b.EmitSignal(BaseButton.SignalName.Pressed); } }
}

public partial class GameScreen
{
    // Screenshot helpers (command-line options of the exporter, see README).
    public void ShotShowHowTo() => ShowHowTo();
    /// <summary>Screenshot helper: open a drawer tab (Needs, Selected, Fleets, Leaders, Missions, Log) .</summary>
    public void ShotOpenSection(string name)
    {
        if (Enum.TryParse<DrawerTab>(name, out var t)) ShowTab(t);
        _panelDirty = true; _panelTimer = 0;
    }
    public int SelectedFleetId => _view.SelectedFleet;
    public void ShotMove(string to) { if (_view.SelectedFleet >= 0 && S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var f)) { StartMove(f); PickSystem(to); } }
    /// <summary>Screenshot helper: the selected fleet's move preview to a system, as if the mouse were over it (underscores stand for spaces).</summary>
    public void ShotPreview(string to)
    {
        if (_view.SelectedFleet < 0 || !S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var f) || !G.TryFindSystem(to.Replace('_', ' '), out int i)) return;
        StartMove(f); _view.ShotHover(i); OnViewChanged();
    }
    /// <summary>Playtest: the move banner for a fleet hovering a destination, then the move is cancelled.</summary>
    internal string PreviewBannerFor(int fleetId, string to)
    {
        SelectFleet(fleetId, false);
        ShotPreview(to);
        string text = _moveBanner + (_view.PathPreview is { Count: > 1 } ? "" : " [no line drawn]");
        CancelMove();
        return text;
    }
    internal bool RoutesShown => _view.ShowRoutes;

    /// <summary>Playtest: plan a fleet move with shift-click waypoints, hover the destination, and report the banner and what the map draws.
    /// With <paramref name="confirm"/> the plain click sends the order; otherwise the move is cancelled.</summary>
    internal (string Banner, bool Red, IReadOnlyList<string> Traps, IReadOnlyList<string> Path) PlanWithWaypoints(int fleetId, IReadOnlyList<string> waypoints, string to, bool confirm)
    {
        SelectFleet(fleetId, false);
        if (!S.Game.State.Fleets.TryGetValue(fleetId, out var f)) return ("", false, Array.Empty<string>(), Array.Empty<string>());
        StartMove(f);
        foreach (var w in waypoints) if (G.TryFindSystem(w, out int wi)) AddWaypoint(wi);
        if (!G.TryFindSystem(to, out int ti)) { CancelMove(); return ("", false, Array.Empty<string>(), Array.Empty<string>()); }
        _view.ShotHover(ti); OnViewChanged();
        var result = (_moveBanner, _moveWarn,
            (IReadOnlyList<string>)(_view.PathTraps?.Select(i => G.Systems[i].Name).ToList() ?? new List<string>()),
            (IReadOnlyList<string>)(_view.PathPreview?.Select(i => G.Systems[i].Name).ToList() ?? new List<string>()));
        if (confirm) OnSystemPicked(ti); else CancelMove();
        return result;
    }

    /// <summary>Screenshot helper: plant a seen enemy interdictor on the selected fleet's path to a system (the system is handed to the player so the
    /// picture is live), then show the preview. Underscores stand for spaces.</summary>
    public void ShotTrap(string to)
    {
        to = to.Replace('_', ' ');
        if (_view.SelectedFleet < 0 || !S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var f)) return;
        var plan = S.Host.PlanMove(Me, f.Id, to);
        if (!plan.Ok || plan.Path.Count < 3) return;
        string trap = plan.Path[plan.Path.Count / 2];
        S.OpponentIdle = true; // keep the planted ship where it is
        Fm.SetOwner(trap, Me);
        Fm.AddFleet(Me == Praedra.Core.Clock.Side.Hand ? Praedra.Core.Clock.Side.Collective : Praedra.Core.Clock.Side.Hand, "Net", new[] { "Subpoena" }, trap);
        StepOne(); // the side's picture is taken in the day step
        ShotPreview(to);
    }

    /// <summary>Screenshot helper: shift-click a waypoint in the move being planned (underscores stand for spaces).</summary>
    /// <summary>"auto" picks the system nearest the first known trap that steers the hovered move around every trap.</summary>
    public void ShotWaypoint(string name)
    {
        if (name == "auto")
        {
            if (_view.PathTraps is not { Count: > 0 } traps || _view.Hovered < 0 || !S.Game.State.Fleets.TryGetValue(_moveFleet, out var f)) return;
            string to = G.Systems[_view.Hovered].Name;
            var tp = new Vector2(G.Systems[traps[0]].MapX, G.Systems[traps[0]].MapY);
            var pick = G.Systems.Where(x => x.Name != f.At && x.Name != to)
                .OrderBy(x => tp.DistanceSquaredTo(new Vector2(x.MapX, x.MapY))).ThenBy(x => x.Name, StringComparer.Ordinal)
                .FirstOrDefault(x => S.Host.PlanMove(Me, f.Id, to, _waypoints.Append(x.Name).ToList()) is { Ok: true, Red: false });
            if (pick != null) AddWaypoint(pick.Index);
            return;
        }
        if (G.TryFindSystem(name.Replace('_', ' '), out int i)) AddWaypoint(i);
    }

    /// <summary>Screenshot helper: centre and zoom the map on a system without selecting it (underscores stand for spaces).</summary>
    public void ShotLookAt(string name, float zoom) { if (G.TryFindSystem(name.Replace('_', ' '), out int i)) _view.FocusOn(i, zoom); }
    public void ShotFilter(string name) => SetFilter(name);
    public void ShotCharacters() { ShowTab(DrawerTab.Leaders); PlayRefresh(); }
    public void ShotMissions() { ShowTab(DrawerTab.Missions); PlayRefresh(); }
    public void ShotSectorHover(string name) { _view.ShotHoverSector(name.Replace('_', ' ')); OnViewChanged(); }
    internal string HoverCardText => _hoverCard.Visible ? _hoverLabel.Text : "";
    internal void ClickSector(string name) => _view.ShotClickSector(name);
    public void ShotCloseWindow() => CloseDrawer();
    public void ShotOpenMenu() => Callable.From(() => { if (!_menuPopup.Visible) ToggleMenu(); }).CallDeferred();
    internal bool WindowOpen => _drawer.Visible;
    /// <summary>The advisor button right of the clock (Paul 2026-11-24) is lit while the window on the right is open.</summary>
    internal bool AdvisorLit => _advisorButton.ButtonPressed;
    internal string AdvisorTip => _advisorButton.TooltipText;
    internal string AdvisorHead => _sibylName.Text;
    /// <summary>Her two switches in the window's head, as shown: "Manage garrisons off · Manage production on"; empty with no advisor.</summary>
    internal string AdvisorStatus => _sibylStatusRow is { Visible: true } ? string.Join(" · ", _sibylSwitches.Values.Select(c => $"{c.Text} {(c.ButtonPressed ? "on" : "off")}")) : "";
    /// <summary>Tick or untick one of her switches in the window's head, as a click would.</summary>
    internal bool AdvisorSwitch(string words, bool on)
    {
        var cb = _sibylSwitches.Values.FirstOrDefault(c => c.Text == words && c.IsVisibleInTree());
        if (cb == null) return false;
        cb.ButtonPressed = on;
        return true;
    }
    internal bool SelectionCardOpen => _selCard.Visible;
    internal string SelectionCardText => _selCard.Visible ? LabelsIn(_selCard) : "";
    internal string PillText => _pill.Visible ? _banner.Text : "";
    // ---- the map declutter (Paul's All A, 2026-11-18)
    internal void HoldAlt(bool down) => _Input(new InputEventKey { Keycode = Key.Alt, Pressed = down });
    internal void LoseFocus() => _Notification((int)NotificationApplicationFocusOut);
    internal bool AllNamesShown => _view.ShowAllNames;
    internal string EnemyHqEntry => _enemyHqMenu.GetMeta(UiTest.FullName).AsString();
    /// <summary>Does the map want this system's name now (the names rule, before any room is looked for)?</summary>
    internal bool NameWanted(string system) => G.TryFindSystem(system, out int i) && _view.NameWanted(i);
    /// <summary>The words on fleets and movers placed now.</summary>
    internal IReadOnlyList<string> MapWords => _fleets.WordsShown();
    /// <summary>Two of those words on each other, or one past the screen's edge: what, or null.</summary>
    internal string MapWordsProblem()
    {
        var w = _fleets.WordsPlaced();
        var view = new Rect2(Vector2.Zero, _view.Size);
        foreach (var a in w) if (!view.Encloses(a.Box)) return $"\"{a.Text}\" runs past the screen's edge";
        for (int i = 0; i < w.Count; i++)
            for (int j = i + 1; j < w.Count; j++)
                if (w[i].Box.Intersects(w[j].Box)) return $"\"{w[i].Text}\" and \"{w[j].Text}\" print over each other";
        return null;
    }
    internal Vector2? FleetMarker(int id) => _fleets.MarkerOf(id);
    /// <summary>How far above a system's centre its outermost ring reaches, in px on the map.</summary>
    internal float ReachLeft(string system) => G.TryFindSystem(system, out int i) ? _view.ReachLeft(i) : 0;
    internal float RingTop(string system) => G.TryFindSystem(system, out int i) ? _view.SystemRadius + _view.RingOut(i) : 0;
    internal Vector2 SystemOnScreen(string system) => G.TryFindSystem(system, out int i) ? _view.SystemScreen(i) : Vector2.Zero;
    /// <summary>The hover card's words, set at once (shown or not).</summary>
    internal string HoverWords => _hoverLabel.Text;
    internal bool HoverCardShown => _hoverCard.Visible;
    internal void RestHover(double seconds) => TickHover(seconds);
    /// <summary>Would a message of this kind (and tag) pop up as a note?</summary>
    internal static bool PopsUp(MsgKind kind, string tag = null) => ToastWorthy(new Message(1, "x", null, kind) { Tag = tag });
    /// <summary>The short notes in the bottom-right corner, one line each, and no card left on the map from older news: or what is wrong.</summary>
    internal string NotesCornerProblem()
    {
        if (_toastBox.AnchorLeft != 1 || _toastBox.AnchorTop != 1 || _toastBox.AnchorRight != 1 || _toastBox.AnchorBottom != 1)
            return "the notes are not anchored to the bottom-right corner";
        Toast(new string('w', 200) + " the end", MsgKind.Bad);
        var card = _toasts[^1].Card;
        var label = AllNodes(card).OfType<Label>().First();
        string why = label.AutowrapMode != TextServer.AutowrapMode.Off ? "a note wraps onto more lines"
            : label.GetCombinedMinimumSize().X > NoteMaxWidth + 1 ? $"a long note is {label.GetCombinedMinimumSize().X:0} px wide"
            : string.IsNullOrEmpty(card.TooltipText) ? "a cut note does not say it all in its tooltip" : null;
        card.QueueFree(); _toasts.RemoveAt(_toasts.Count - 1);
        if (why != null) return why;
        if (AllNodes(_mapHolder).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.StartsWith("PRODUCTION ·", StringComparison.Ordinal)))
            return "the old message card is still on the map";
        return null;
    }
    /// <summary>The sector the mouse finds when it points at this system's spot on the map (the real hit test).</summary>
    internal string SectorUnder(string system) =>
        G.TryFindSystem(system, out int i) ? _view.SectorName(_view.SectorAt(_view.SystemScreen(i))) : null;
    internal string SectorUnderScreen(Vector2 p) => _view.SectorName(_view.SectorAt(p));
    public void ShotLayer(string name) { if (Enum.TryParse<MapLayer>(name, out var l)) SetLayer(l); }
    public void ShotSectors() { if (!SectorViewOpen) ToggleSectorView(); }
    public void ShotSector(string name) => OpenSector(name.Replace('_', ' '));
    internal void TileClick(string system, string hot) => OpenFromTile(system, hot);

    /// <summary>--window ground|troops|fighters|fleets|infra Charter[:Ships], or --window fleet 3[:Ships] (or top4: your four biggest): open a management window (for
    /// infra, the build tab to show).</summary>
    public void ShotWindow(string kind, string what)
    {
        if (kind.Equals("pair", StringComparison.OrdinalIgnoreCase))
        {
            // a leader who can command and a fleet of yours at the same system: open both and hold the leader as if dragged
            var cm = S.Host.Characters;
            var pair = S.Game.State.Fleets.Values.Where(f => f.Side == S.Player && f.At != null && f.Transit == null).OrderBy(f => f.Id)
                .SelectMany(f => S.MyCharacters.Where(c => c.AttachedFleet == 0 && c.Transit == null && cm.LocationOf(c) == f.At && cm.ClassOf(c).Can(Praedra.Core.Characters.CharacterPost.Admiral))
                    .OrderBy(c => c.Id).Select(c => (f, c))).FirstOrDefault();
            if (pair.f == null) { GD.PrintErr("no leader stands with a fleet"); return; }
            OpenMgmt(MgKind.Ground, pair.f.At); OpenMgmt(MgKind.Fleet, fleet: pair.f.Id);
            if (what != "-") MgShowDrag($"L:{pair.c.Id}");
            return;
        }
        if (kind.Equals("mission", StringComparison.OrdinalIgnoreCase))
        {
            // the Mission window: "auto[:Kind[:Target|auto[:Team|Decoys|list]]]". auto = the system of yours with the most leaders and special
            // forces free to go (special forces first, so the Decoys tab has some); the first leader who can do the kind is ticked, and one
            // special force goes in as a decoy; target auto = the nearest enemy system the team can reach
            var bits = what.Split(':');
            string home = bits[0] == "auto" ? S.MyCharacters.Where(CanJoin).Select(c => c.System).Distinct()
                .OrderByDescending(h => MySpecialForcesAt(h).Count(SfReady)).ThenByDescending(h => S.MyCharacters.Count(c => c.System == h && CanJoin(c))).ThenBy(h => h, StringComparer.Ordinal).FirstOrDefault()
                : bits[0].Replace('_', ' ');
            if (home == null) { GD.PrintErr("no leader of yours is free"); return; }
            // a fifth part "sf": three special forces trained at home first, so the Decoys tab has some (screenshots only, never in a game)
            if (bits.Length > 4 && bits[4] == "sf" && S.Player == Praedra.Core.Clock.Side.Hand)
                foreach (var cls in new[] { "Auditors", "Closers", "Notaries" }) S.Host.Economy.AddObject(S.Player, cls, home);
            OpenPlanner(home);
            if (bits.Length > 1 && Enum.TryParse<MissionKind>(bits[1], out var mk))
            {
                if (S.MyCharacters.Where(c => c.System == home && CanJoin(c) && Mm.CanDo(c, mk)).OrderByDescending(c => Cm.EffectiveSkill(c, Praedra.Core.Characters.Skill.Espionage)).FirstOrDefault() is { } shotLead)
                    _plan.Chars.Add(shotLead.Id);
                ChooseKind(mk);
                if (Mm.Data.Get(mk).Foilable && MySpecialForcesAt(home).Where(SfReady).OrderByDescending(o => S.Host.Troops.Data.SpecialForce(o.Class)?.Espionage ?? 0).FirstOrDefault() is { } dec)
                    _plan.Decoys.Add(dec.Id);
                if (bits.Length > 2)
                    _plan.Target = bits[2] != "auto" ? bits[2].Replace('_', ' ') : S.Game.State.SystemOwners.Where(kv => kv.Value == S.Enemy).Select(kv => kv.Key)
                        .Select(n => (n, c: Mm.CheckStart(PlanOrder(SendKind(mk, n), n, null)))).Where(x => x.c.Reason == null).OrderBy(x => x.c.Ticks).ThenBy(x => x.n, StringComparer.Ordinal)
                        .Select(x => x.n).FirstOrDefault();
                if (bits.Length > 3 && MissionWin() is { } mw) { if (bits[3] == "list") _plan.ListOpen = true; else mw.Tab = bits[3]; }
            }
            if (MissionWin() is { } w)
            {
                RebuildMg(w);
                // a sixth part: scroll the page down by that many pixels, once it is laid out
                if (bits.Length > 5 && int.TryParse(bits[5], out int down)) GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(w.Scroll)) w.Scroll.ScrollVertical = down; };
            }
            return;
        }
        if (kind.Equals("fleet", StringComparison.OrdinalIgnoreCase)) 
        {
            // a fleet id, or a system name: then your first fleet standing there; "any": your first fleet standing anywhere
            // "3" or "Charter", optionally ":Ships" for the tab
            string ftab = what.Contains(':') ? what[(what.IndexOf(':') + 1)..] : null;
            if (ftab != null) what = what[..what.IndexOf(':')];
            // "top4": your four biggest fleets, side by side ("top4:Command,Ships,Fighters,Troops": a tab for each, in that order)
            if (what.StartsWith("top", StringComparison.Ordinal) && int.TryParse(what[3..], out int top))
            {
                var each = ftab?.Split(',');
                int k = 0;
                foreach (var tf in S.Game.State.Fleets.Values.Where(f => f.Side == S.Player && f.Ships.Count > 0).OrderByDescending(f => f.Ships.Count).ThenBy(f => f.Id).Take(top).ToList())
                    OpenMgmt(MgKind.Fleet, fleet: tf.Id, tab: each?[Math.Min(k++, each.Length - 1)]);
                return;
            }
            // "sel": the fleet selected on the map (--fleet NAME first)
            int id = what == "sel" ? _view.SelectedFleet : int.TryParse(what, out int n) ? n : S.Game.State.Fleets.Values
                .Where(f => f.Side == S.Player && f.At != null && f.Transit == null && (what == "any" || f.At == what.Replace('_', ' ')))
                .OrderByDescending(f => f.Ships.Count).ThenBy(f => f.Id).Select(f => f.Id).FirstOrDefault();
            if (id > 0) OpenMgmt(MgKind.Fleet, fleet: id, tab: ftab);
            return;
        }
        // ground (Leaders), infra or build, troops, fighters, fleets: a system's window on that tab
        if (what == "HQ") what = S.MyHqSystem ?? what;   // your own headquarters, wherever it stands
        if (kind.ToLowerInvariant() is "infra" or "build")
        {
            // "Charter" or "Charter:Troops": the build tab to show (Facilities, Ships, Fighters, Troops)
            // or a cell of your own planet's window: "Charter:Mines" (Construction, Shipyard, Training, Mines, Refineries, Defences)
            InfraTab? cell = null;
            // "Charter:Shipyard>Akousma": that yard's builds sent to Akousma; ">pick": the Destination pick running (screenshots only)
            string sendTo = null;
            if (what.Contains('>')) { sendTo = what[(what.IndexOf('>') + 1)..].Replace('_', ' '); what = what[..what.IndexOf('>')]; }
            if (what.Contains(':'))
            {
                string sec = what[(what.IndexOf(':') + 1)..];
                if (Enum.TryParse<InfraTab>(sec, out var t)) cell = t; else _buildSection = sec;
                what = what[..what.IndexOf(':')];
            }
            if (what == "HQ") what = S.MyHqSystem ?? what;
            OpenMgmt(MgKind.Infra, what.Replace('_', ' '));
            if (cell is InfraTab c && _mgWins.FirstOrDefault(x => x.Kind == MgKind.Infra && x.System == what.Replace('_', ' ')) is { } iw)
            {
                iw.Shows = c; iw.Page = (int)c / CellsPerPage;
                if (sendTo != null && c is InfraTab.Construction or InfraTab.Shipyard or InfraTab.Training)
                {
                    var fam = c == InfraTab.Construction ? YardFamily.Construction : c == InfraTab.Shipyard ? YardFamily.Shipyard : YardFamily.Training;
                    string yard = what.Replace('_', ' ');
                    if (sendTo == "pick") StartDestPick(yard, fam); else _buildDest[(yard, fam)] = sendTo == "HQ" ? S.MyHqSystem : sendTo;
                }
                RebuildMg(iw);
            }
            return;
        }
        string tab = kind.ToLowerInvariant() switch { "troops" => "Troops", "fighters" => "Fighters", "fleets" => "Fleets", _ => "Command" };
        OpenMgmt(MgKind.Ground, what.Replace('_', ' '), tab: tab);
        // "dragleader": also the drag preview of the first leader there, as the mouse would carry it (screenshots only)
        if (kind.Equals("dragleader", StringComparison.OrdinalIgnoreCase)
            && S.MyCharacters.Where(c => c.AttachedFleet == 0 && c.Transit == null && S.Host.Characters.LocationOf(c) == what.Replace('_', ' ')).OrderBy(c => c.Id).FirstOrDefault() is { } lead)
        {
            using var look = Ui.Window();
            var prev = DragTile(new Drag('L', lead.Id), null, 1, ghost: false);
            prev.Theme = Ui.WindowTheme; prev.Modulate = new Color(1, 1, 1, 0.9f); prev.Rotation = -0.03f;
            prev.Position = new Vector2(620, 420);
            _mgLayer.AddChild(prev);
        }
    }
    public void ShotGoal() => ShowGoal();
    /// <summary>--dialog NAME (screenshots only): opens that dialog ("How you win", "Load a game", "Settings", "Victory", "Report"...).</summary>
    public void ShotDialog(string name)
    {
        foreach (var (n, show, _) in Dialogs()) if (n.StartsWith(name.Replace('_', ' '), StringComparison.OrdinalIgnoreCase)) { show(); return; }
        GD.PrintErr("no dialog " + name);
    }

    /// <summary>--strike SYSTEM (screenshots only): a harvester fleet of yours appears there and destroys it, then one day runs, to show a harvested system.</summary>
    public void ShotStrike(string system)
    {
        system = system.Replace('_', ' ');
        int id = S.Host.Fleets.AddFleet(S.Player, "Strike", new[] { Praedra.Core.Harvester.HarvesterModule.ShipClass }, system);
        S.SubmitDestroySystem(S.Game.State.Fleets[id]);
        StepOne();
        HideModal(_reportPanel);   // the shot shows the window, not the harvest report the strike opens
    }
    /// <summary>For a screenshot: the selected fleet's first ship down to SHARE of its hull and its second (if any) to three quarters.</summary>
    public void ShotDamage(float share)
    {
        if (_view.SelectedFleet < 0 || !S.Game.State.Fleets.TryGetValue(_view.SelectedFleet, out var f)) { GD.PrintErr("--damage: no fleet selected"); return; }
        for (int k = 0; k < Math.Min(2, f.Ships.Count); k++)
            if (S.Host.Economy.Find(f.Ships[k]) is { } o && Fm.ClassOf(o) is { } c) o.Hull = Math.Max(1, (int)(c.Hull * (k == 0 ? share : 0.75f)));
        PlayRefresh();
    }
    public void ShotClick(string prefix) { PlayRefresh(); if (!Click(prefix)) GD.PrintErr("no button " + prefix); PlayRefresh(); }

    /// <summary>For a screenshot: the hover card of a build card in an open window (--infocard Mandate), drawn where its tooltip would be.</summary>
    public void ShotInfoCard(string cls)
    {
        PlayRefresh();
        foreach (var k in MgmtKeys.ToList()) MgText(k);   // rebuild the open windows as the next frame would, so a tab just clicked has its cards
        if (UiTest.Find<Button>(this, "Build " + cls) is not InfoButton b || b.Make?.Invoke() is not Control card) { GD.PrintErr("no build card " + cls); return; }
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 100 };
        panel.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg, Look.Edge, 1, 1, 1, 1, 12));
        panel.AddChild(card);
        AddChild(panel);
        var at = b.GetGlobalRect().Position + new Vector2(b.Size.X * 0.5f, b.Size.Y * 0.6f);
        var size = panel.GetCombinedMinimumSize();
        var screen = GetViewportRect().Size;
        panel.Position = new Vector2(Mathf.Min(at.X, screen.X - size.X - 8), Mathf.Min(at.Y, screen.Y - size.Y - 8));   // kept on screen, as a tooltip is
    }

    /// <summary>Screenshot: the hover card of this leader's first card in the open windows, on its box beside the card, as the mouse shows it.</summary>
    public void ShotLeaderTip(string name)
    {
        name = name.Replace('_', ' ');
        PlayRefresh();
        foreach (var k in MgmtKeys.ToList()) MgText(k);
        if (LeaderCardNamed(name) is not { Make: not null } c || c.Make() is not Control card) { GD.PrintErr("no leader card " + name); return; }
        var panel = TipCard.Framed(card);
        panel.ZIndex = 100;
        AddChild(panel);
        var at = c.GetGlobalRect().Position + new Vector2(c.Size.X * 0.5f, c.Size.Y * 0.6f);
        var size = panel.GetCombinedMinimumSize();
        var screen = GetViewportRect().Size;
        panel.Position = new Vector2(Mathf.Min(at.X, screen.X - size.X - 8), Mathf.Min(at.Y, screen.Y - size.Y - 8));   // kept on screen, as a tooltip is
    }

    /// <summary>Playtest: the words of this leader's hover card in the open windows, top to bottom, one per line (null with no card).</summary>
    internal List<string> LeaderTipWords(string name)
    {
        foreach (var k in MgmtKeys.ToList()) MgText(k);
        if (LeaderCardNamed(name) is not { Make: not null } c || c.Make() is not Control card) return null;
        var words = new List<string>();
        void Walk(Node n) { if (n is Label l) words.Add(l.Text); foreach (var k in n.GetChildren()) Walk(k); }
        Walk(card);
        card.Free();
        return words;
    }

    /// <summary>This leader's first card in the open windows, one shown on screen first, else one on a tab not open (null with none).</summary>
    HoverCard LeaderCardNamed(string name)
    {
        HoverCard Walk(Node n, bool shown)
        {
            foreach (var k in n.GetChildren())
            {
                if (k is HoverCard h && (!shown || h.IsVisibleInTree()) && h.HasMeta(UiTest.FullName) && h.GetMeta(UiTest.FullName).AsString() == "Leader " + name) return h;
                if (Walk(k, shown) is { } f) return f;
            }
            return null;
        }
        if (Walk(this, true) is { } seen) return seen;
        foreach (var w in _mgWins.ToList())
        {
            RebuildMg(w);   // as the next frame would
            foreach (var root in new Node[] { w.Head, w.Body }.Concat(w.Pages.Values.Select(pg => (Node)pg.Page)))
                if (root != null && Walk(root, false) is { } f) return f;
        }
        return null;
    }
}
