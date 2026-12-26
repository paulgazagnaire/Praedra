using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.AI;
using Praedra.Core.Characters;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// Everything that sits over the screen and stops the clock: the battle and invasion reports, the "are you sure" question, How to play, the
/// goal, saving and loading (six slots and the autosave), the settings, the end screen; and the Menu's drop-down list. The dialogs have the
/// windows' look (Paul 2026-11-14, impeccable critique: one look in the whole game): the window's surface and edge, the name in pixel
/// capitals with × pinned right, outlined buttons, no fills.
/// </summary>
public partial class GameScreen
{
    Control _modalLayer;
    CenterContainer _modalCenter;
    readonly List<Control> _modalStack = new();
    PanelContainer _reportPanel, _confirmPanel, _howPanel, _victoryPanel, _goalPanel, _savePanel, _settingsPanel;
    Button _reportWatch; Label _reportTitle, _reportBody, _confirmTitle, _confirmBody;
    Button _confirmOk;
    Action _confirmAction;
    Message _reportMessage;
    PanelContainer _menuPopup;
    Control _menuCatcher;
    int _lastSlot = 1;

    void BuildModals()
    {
        // the Menu drop-down, with a catcher behind it that closes it on a click elsewhere
        _menuCatcher = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _menuCatcher.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _menuCatcher.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) ToggleMenu(); };
        AddChild(_menuCatcher);
        _menuPopup = Ui.Hud(6, 6);   // the HUD's window surface, opaque: nothing of the map or the layers shows through
        _menuPopup.Visible = false;
        _menuPopup.CustomMinimumSize = new Vector2(260, 0);
        AddChild(_menuPopup);
        var mv = Ui.VBox(2);
        _menuPopup.AddChild(mv);
        // the windows first (each with its key), then the game itself
        foreach (var (text, key, act, tip) in new (string, string, Action, string)[]
        {
            ("Needs you", "Q", () => ShowTab(DrawerTab.Needs), "Everything that needs a decision from you, worst first"),
            ("Fleets", "F", () => ShowTab(DrawerTab.Fleets), "All your fleets: where they are and where they go"),
            ("Leaders", "C", () => ShowTab(DrawerTab.Leaders), "Your leaders, and the enemy leaders you have seen"),
            ("Missions", "M", () => ShowTab(DrawerTab.Missions), "Your agents' missions"),
            ("Logs", "E", () => ShowTab(DrawerTab.Log), "Every message, by kind"),   // the tab's own name
            ("Sector", "S", ToggleSectorView, "Every system of a sector at a glance, with its planet, buildings, fleets and forces (or click a sector on the map)"),
        })
        {
            if (key == "S" && ZonesOn) continue;   // no sector window with influence zones
            mv.AddChild(MenuButton(text, key, act, tip));
        }
        mv.AddChild(new HSeparator());
        // the two headquarters (they were buttons at the bottom left until Paul's map declutter, 2026-11-18): H and Shift+H do the same
        _myHqMenu = MenuButton("Go to your HQ", "H", () => GoToCapital(S.Player), "Centre the map on your headquarters (H)");
        _myHqMenu.SetMeta(UiTest.FullName, "Go to your HQ");
        mv.AddChild(_myHqMenu);
        _enemyHqMenu = MenuButton("Go to enemy HQ", null, () => GoToCapital(S.Enemy), null);
        mv.AddChild(_enemyHqMenu);   // greyed until found: RefreshHq
        mv.AddChild(new HSeparator());
        foreach (var (text, act, tip) in new (string, Action, string)[]
        {
            ("Save game...", () => ShowSaves(true), "Six save slots. Ctrl/Cmd+S saves to the last slot you used."),
            ("Load game...", () => ShowSaves(false), "Load one of your saves, or the autosave (every 30 days)."),
            ("Goal...", ShowGoal, "How you win, and how close each side is (G)"),
            ("Settings...", ShowSettings, "Sibyl, your advisor; text and panel size; and which events stop the clock"),
            ("How to play", ShowHowTo, "Short instructions (F1)"),
            ("Back to the start screen...", AskMenu, "Leaves this game (asks first)"),
        })
        {
            var b = Ui.Button(text, () => { ToggleMenu(); act(); }, tip, "Flat");
            b.Alignment = HorizontalAlignment.Left;
            b.CustomMinimumSize = new Vector2(0, 34);
            mv.AddChild(b);
        }

        // the dialogs, over a dark veil, in the window look
        using var look = Ui.Window();
        _modalLayer = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
        _modalLayer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_modalLayer);
        var veil = new ColorRect { Color = new Color(0.01f, 0.015f, 0.03f, 0.66f), MouseFilter = MouseFilterEnum.Stop };
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _modalLayer.AddChild(veil);
        _modalCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore, Theme = Ui.WindowTheme };
        _modalCenter.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _modalLayer.AddChild(_modalCenter);

        // report
        _reportPanel = NewModal(DialogWide);   // dialogs keep the old one- and two-column widths, 344 and 698 (Paul 2026-11-15; the 2026-12-14 columns resize windows only)
        var rv = ModalBox(_reportPanel);
        _reportTitle = DialogHead(rv, "Report", DialogWide, () => HideModal(_reportPanel));
        _reportBody = Ui.Label("", null, Ui.Text2);
        DialogBody(_reportPanel, rv, most: ReportMost).AddChild(_reportBody);
        var go = Ui.Button("Go there", () => { if (_reportMessage?.System is string sys) { HideModal(_reportPanel); GoTo(sys, true); } }, "Centre the map on the place");
        _reportWatch = Ui.Button("Watch", () => Watch(_reportMessage), "See this battle again, from the first shot to the last");
        var row = Ui.HBox(8); row.AddChild(go); row.AddChild(_reportWatch); rv.AddChild(row);

        // confirm: no ×, Cancel says it (and Esc)
        _confirmPanel = NewModal(DialogNarrow);
        var cv = ModalBox(_confirmPanel);
        _confirmTitle = DialogHead(cv, "", DialogNarrow, null);
        _confirmBody = Ui.Label("", null, Ui.Text2);
        _confirmBody.CustomMinimumSize = new Vector2(DialogNarrow - 2 * WinPad, 0);
        cv.AddChild(_confirmBody);
        var crow = Ui.HBox(8);
        cv.AddChild(crow);
        var cancel = Ui.Button("Cancel", CloseConfirm);
        cancel.SizeFlagsHorizontal = SizeFlags.ExpandFill; cancel.CustomMinimumSize = new Vector2(0, 40);
        crow.AddChild(cancel);
        _confirmOk = Ui.Button("OK", () => { var a = _confirmAction; CloseConfirm(); a?.Invoke(); }, null, "Primary");
        _confirmOk.SizeFlagsHorizontal = SizeFlags.ExpandFill; _confirmOk.CustomMinimumSize = new Vector2(0, 40);
        crow.AddChild(_confirmOk);

        BuildHowTo();
        _goalPanel = NewModal(GoalWidth);
        _savePanel = NewModal(SaveWidth);
        _settingsPanel = NewModal(SettingsWidth);
        _victoryPanel = NewModal(DialogWide);
        _modalLayer.Resized += () => { foreach (var p in _modalStack) FitDialog(p); };   // a new window or text size (Settings)
    }

    const int GoalWidth = DialogWide, SaveWidth = DialogWide, SettingsWidth = DialogWide;
    const int DialogGap = 12;   // between the parts of a dialog; 24 under its head, as in a window
    const int DialogMargin = WinPad;   // a dialog keeps 16 px clear of the screen's top and bottom (QA-105)
    const int DialogBodyLeast = 120;   // a body that scrolls is never shorter than this
    const int BarReach = WinPad - 1;   // the body's scroll bar lies in the dialog's right padding, against its edge, as a window's does
    const int ReportMost = 420;        // a long report scrolls past this height even on a tall screen

    readonly Dictionary<Control, (Control Holder, ScrollContainer Scroll, MarginContainer Pad, Control Body, float Most)> _dialogBodies = new();

    /// <summary>A dialog: the window's surface and edge, square, 16 px inside (Paul's "styles" frame).</summary>
    PanelContainer NewModal(int width)
    {
        var p = new PanelContainer { Visible = false, CustomMinimumSize = new Vector2(width, 0), SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Stop };
        p.AddThemeStyleboxOverride("panel", Ui.WindowBox(WinPad, WinPad));
        _modalCenter.AddChild(p);
        return p;
    }

    static VBoxContainer ModalBox(PanelContainer p)
    {
        Ui.Clear(p);
        var v = Ui.VBox(DialogGap);
        p.AddChild(v);
        return v;
    }

    /// <summary>
    /// The part of a dialog under its head: as tall as what it holds, and it scrolls only when the dialog would run off the screen (QA-105:
    /// at 140% the Goal dialog was 628 px tall on a 579 px screen, so the end of "What the enemy needs" was cut off). The head and the
    /// buttons under the body stay put. The grabber lies in the dialog's right padding, against its edge as in a window, so the text keeps
    /// its width when the bar shows. `most` caps the body lower than the screen does (a long battle report).
    /// </summary>
    VBoxContainer DialogBody(PanelContainer panel, VBoxContainer v, int gap = DialogGap, float most = float.MaxValue)
    {
        var holder = new Control { MouseFilter = MouseFilterEnum.Ignore };   // the body's place in the dialog; the scroll reaches past it, into the padding
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scroll.OffsetRight = BarReach;
        holder.AddChild(scroll);
        var pad = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "margin_left", "margin_top", "margin_bottom" }) pad.AddThemeConstantOverride(side, 0);
        pad.AddThemeConstantOverride("margin_right", BarReach);
        scroll.AddChild(pad);
        var body = Ui.VBox(gap);
        pad.AddChild(body);
        v.AddChild(holder);
        _dialogBodies[panel] = (holder, scroll, pad, body, most);
        body.MinimumSizeChanged += () => FitDialog(panel);   // wrapped text knows its height only once it has its width
        return body;
    }

    void FitDialog(Control panel) => FitDialogIn(panel, GetViewportRect().Size.Y);

    /// <summary>The body at the height of what it holds, or of what the screen leaves under the head and over the buttons when that is less.</summary>
    void FitDialogIn(Control panel, float screen)
    {
        if (!_dialogBodies.TryGetValue(panel, out var b) || !IsInstanceValid(b.Body)) return;
        var full = b.Body.GetCombinedMinimumSize();
        float rest = panel.GetCombinedMinimumSize().Y - b.Holder.GetCombinedMinimumSize().Y;   // the head, the buttons, the gaps and the padding
        float h = Mathf.Ceil(Math.Min(full.Y, Math.Min(b.Most, Math.Max(DialogBodyLeast, screen - 2 * DialogMargin - rest))));
        // the bar takes its width from the padding, never from the text
        int right = full.Y > h ? BarReach - Mathf.CeilToInt(b.Scroll.GetVScrollBar().GetCombinedMinimumSize().X) : BarReach;
        if (b.Pad.GetThemeConstant("margin_right") != right) b.Pad.AddThemeConstantOverride("margin_right", right);
        b.Holder.CustomMinimumSize = new Vector2(full.X, h);
    }

    /// <summary>
    /// A dialog's head, like a window's: the name in Pixel Operator capitals (32 px, 24 when long), #B8C2E0, an optional piece beside it, and ×
    /// pinned right when the dialog can be closed (it does what Esc does). Returns the name, for dialogs that change it each time.
    /// </summary>
    Label DialogHead(VBoxContainer v, string name, int width, Action close, Control beside = null)
    {
        var row = Ui.HBox(NameGap);
        var t = Ui.Label("", null, Ui.WinText, 0, wrap: false);
        t.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        t.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        t.ClipText = true;
        t.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        float room = width - 2 - 2 * WinPad - (close != null ? NameGap + WinButton : 0) - (beside != null ? NameGap + beside.GetCombinedMinimumSize().X : 0);
        t.SetMeta("room", room);
        SetDialogName(t, name);
        row.AddChild(t);
        if (beside != null) { beside.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(beside); }
        if (close != null)
        {
            var x = Ui.Button("×", close, "Close (Esc)", "Clock");
            x.SetMeta(UiTest.FullName, "Close");
            x.CustomMinimumSize = new Vector2(WinButton, WinButton);
            x.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(x);
        }
        v.AddChild(row);
        v.AddChild(Ui.Space(WinGap - 2 * DialogGap));   // with the two gaps round it: 24 px under the head
        return t;
    }

    static void SetDialogName(Label t, string name)
    {
        string upper = (name ?? "").ToUpperInvariant();
        int size = Ui.TitleSize(upper, (float)t.GetMeta("room", 400f));
        t.Text = name ?? "";
        t.Uppercase = true;   // drawn in capitals; the text keeps its case (what the playtest and a screen reader read)
        t.AddThemeFontOverride("font", Ui.TitleFont);
        t.AddThemeFontSizeOverride("font_size", size);
        t.TooltipText = name ?? "";
        t.MouseFilter = MouseFilterEnum.Pass;   // the full name on hover, when a long one is cut
    }

    void ShowModal(Control p)
    {
        if (_dialogBodies.TryGetValue(p, out var b) && IsInstanceValid(b.Scroll)) b.Scroll.ScrollVertical = 0;   // the dialogs built once open at the top
        FitDialog(p);
        _modalStack.Remove(p);
        _modalStack.Add(p);
        p.Visible = true;
        _modalCenter.MoveChild(p, _modalCenter.GetChildCount() - 1);
        _modalLayer.Visible = true;
        _menuPopup.Visible = false; _menuCatcher.Visible = false;
        if (_playing) _playing = false;
        RefreshTop();
    }

    void HideModal(Control p)
    {
        if (p == null) return;
        p.Visible = false;
        _modalStack.Remove(p);
        _modalLayer.Visible = _modalStack.Count > 0;
        if (p == _reportPanel && _reportNote != null)
        {
            if (_pauseNote == _reportNote) _pauseNote = null;
            _reportNote = null;
            RefreshPill();
        }
    }

    bool OverlayOpen => _modalStack.Count > 0;

    /// <summary>Esc: close the dialog on top. The end screen stays.</summary>
    bool CloseTopModal()
    {
        if (_modalStack.Count == 0) return false;
        var top = _modalStack[^1];
        if (top == _victoryPanel) return false;
        if (top == _howPanel) CloseHowTo();
        else if (top == _confirmPanel) CloseConfirm();
        else HideModal(top);
        return true;
    }

    /// <summary>One line of the ≡ menu: closes the menu, then acts; its key, if any, at the right.</summary>
    Button MenuButton(string text, string key, Action act, string tip)
    {
        var b = Ui.Button(text, () => { ToggleMenu(); act(); }, tip, "Flat");
        b.Alignment = HorizontalAlignment.Left;
        b.CustomMinimumSize = new Vector2(0, 34);
        if (key == null) return b;
        var k = Ui.Label(key, "StatLabel", wrap: false);
        k.SetAnchorsPreset(LayoutPreset.RightWide);
        k.OffsetLeft = -28; k.OffsetRight = -10;
        k.HorizontalAlignment = HorizontalAlignment.Right; k.VerticalAlignment = VerticalAlignment.Center;
        b.AddChild(k);
        return b;
    }

    void ToggleMenu()
    {
        bool show = !_menuPopup.Visible;
        _menuPopup.Visible = show; _menuCatcher.Visible = show;
        if (!show) return;
        var r = _menuButton.GetParent<Control>().GetGlobalRect();   // the menu's box in the top bar
        _menuPopup.ResetSize();
        _menuPopup.Position = new Vector2(r.Position.X, r.End.Y + Ui.Block); // under the menu's box, at the top left, where the windows start
        MoveChild(_menuCatcher, GetChildCount() - 1);
        MoveChild(_menuPopup, GetChildCount() - 1);
    }

    // ================================================================== confirm, report

    void Confirm(string title, string body, string okText, Action ok, bool danger = false)
    {
        SetDialogName(_confirmTitle, title); _confirmBody.Text = body; _confirmOk.Text = okText; _confirmAction = ok;
        _confirmOk.ThemeTypeVariation = danger ? "DangerButton" : "Primary";
        ShowModal(_confirmPanel);
    }

    void CloseConfirm() { HideModal(_confirmPanel); _confirmAction = null; }

    void ShowReport(Message m)
    {
        _reportMessage = m;
        SetDialogName(_reportTitle, m.Title ?? "Report");
        _reportBody.Text = m.Detail != null && m.Kind == MsgKind.Battle ? "Battle rules: " + GameBoot.RulesName(S.Rules) + "\n\n" + m.Detail : m.Detail ?? m.Text;
        _reportWatch.Visible = CanWatch(m);
        ShowModal(_reportPanel);
        if (m.System != null && G.TryFindSystem(m.System, out int idx)) _view.Centre(idx);
    }

    void AskMenu() =>
        Confirm("Back to the start screen?", "The current game will be closed. Anything since your last save (or the autosave every 30 days) is lost.", "Yes, leave", () => BackToMenu?.Invoke());

    // ================================================================== how to play

    // The rules as the player meets them, in plain words, short enough to read in one go without scrolling (impeccable critique
    // 2026-11-14: the old 818 words were cut off on the first screen). The win conditions are the core's (rule: m5-setup-and-victory
    // §Victory); the numbers live in the Goal window (G), which reads them from the rules.
    // the second way to win, with this game's numbers (QA playthrough 2026-11-27: How to play left it out); empty when the rules turn it off
    const string ControlWin = "{control}";
    string ControlWinWords => Vm.Rules.DominanceSharePercent <= 0 ? null
        : $"Or, once the enemy capital has fallen, hold {Vm.Rules.DominanceSharePercent}% of the systems the two sides hold for {Vm.Rules.DominanceDays} days.";

    static readonly (string Head, string[] Lines)[] HowTo =
    {
        ("How you win", new[]
        {
            "Take the enemy capital and hold its two key leaders prisoner, at the same time. The Hand must first find the Hearth, the Collective's hidden headquarters. Goal (G) shows who, where, and how close each side is.",
            ControlWin,
        }),
        ("Time", new[]
        {
            "Space runs and stops the clock; 1-3 set the speed, N moves one day. Orders wait for the clock; until then each one has Cancel. The clock stops by itself when something happens, and the pill under the top bar says why.",
        }),
        ("The map", new[]
        {
            "Blue is you, orange the enemy, grey neutral; a hollow ring is a place you never explored. Away from your systems and fleets you see what you saw last. Click a sector for its window (S); Layers (top) opens the map layers and the Legend of the marks.",
        }),
        ("Doing things", new[]
        {
            "Move: click your fleet, then right-click a system. Double-click a fleet for its window.",
            "Build: click your planet, then Infra.",
            "Invade: Load troops, move, beat any fleet there, then Invade.",
            "Missions: Leaders (C), then pick a team, a kind and a target.",
            "Money: mines dig Raw, refineries make Refined, which you spend. Stay under the Upkeep limit.",
        }),
        ("Keys", new[] { "Q Needs you · F Fleets · C Leaders · M Missions · E Logs · S sector · V layer · L lanes · Home whole map · / search · G goal · Ctrl/Cmd+S save · Esc close" }),
    };

    void BuildHowTo()
    {
        _howPanel = NewModal(DialogWide);
        var v = ModalBox(_howPanel);
        DialogHead(v, "How to play", DialogWide, null, Ui.Label("Battle rules: " + GameBoot.RulesName(S.Rules), "Hint", wrap: false));   // Got it closes it
        var lines = DialogBody(_howPanel, v, 6);   // the text at its full height; it scrolls only when the screen is too short for it (a large text size)
        foreach (var (h, ls) in HowTo)
        {
            lines.AddChild(Ui.Space(4));
            lines.AddChild(Ui.Section(h));
            foreach (var l in ls)
                if ((l == ControlWin ? ControlWinWords : l) is string words) lines.AddChild(Ui.Label(ZonesOn ? NoSectorWords(words) : words, null, Ui.Text2));
        }
        var ok = Ui.Button("Got it", CloseHowTo, "Close (F1 opens it again)", "Primary");
        ok.CustomMinimumSize = new Vector2(160, 36);
        ok.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        v.AddChild(ok);
    }

    void ShowHowTo() => ShowModal(_howPanel);

    void CloseHowTo()
    {
        HideModal(_howPanel);
        if (_showHowToOnStart) { _showHowToOnStart = false; GameBoot.MarkHowToSeen(); }
    }

    void ToggleHowTo() { if (_howPanel.Visible) CloseHowTo(); else ShowHowTo(); }

    // ================================================================== saving and loading (L1, L2)

    void ShowSaves(bool save)
    {
        using var look = Ui.Window();
        var v = ModalBox(_savePanel);
        DialogHead(v, save ? "Save the game" : "Load a game", SaveWidth, () => HideModal(_savePanel));
        var body = DialogBody(_savePanel, v);
        body.AddChild(Ui.Label(save ? "Pick a slot. A used slot is overwritten (it asks first)." : $"Your current game (day {S.Game.Day}) is replaced by the one you load. It asks first.", "Hint"));
        void Row(string label, string path, bool isAuto)
        {
            string info = GameBoot.SlotInfo(path);
            var card = Ui.Card(Ui.Panel, Ui.Line, 12, 8);
            var h = Ui.HBox(10);
            card.AddChild(h);
            var tv = Ui.VBox(0);
            tv.AddChild(Ui.Label(label, "Strong", wrap: false));
            tv.AddChild(Ui.Label(info ?? "empty", "Hint", wrap: false));
            h.AddChild(tv);
            h.AddChild(Ui.Grow());
            string p = path;
            if (save)
            {
                int n = int.TryParse(label.Replace("Slot ", ""), out int k) ? k : 1;
                h.AddChild(Ui.Button($"Save here", () =>
                {
                    if (info == null) SaveTo(p, n);
                    else Confirm($"Overwrite {label}?", $"{label} holds: {info}. It will be replaced by this game (day {S.Game.Day}).", "Yes, overwrite", () => SaveTo(p, n));
                }, null, "Primary"));
            }
            else
            {
                var b = Ui.Button(isAuto ? "Load the autosave" : $"Load {label.ToLowerInvariant()}", () => Confirm($"Load {label.ToLowerInvariant()}?",
                    $"Your current game (day {S.Game.Day}) will be replaced by: {info}. Anything since your last save is lost.", "Yes, load it", () => LoadRequested?.Invoke(p)), null, "Primary", info == null);
                h.AddChild(b);
            }
            body.AddChild(card);
        }
        for (int i = 1; i <= GameBoot.Slots; i++) Row($"Slot {i}", GameBoot.SlotPath(i), false);
        if (!save) Row("Autosave", GameBoot.AutoSaveSlot, true);
        ShowModal(_savePanel);
    }

    void SaveTo(string path, int slot)
    {
        try
        {
            GameBoot.WriteSave(path, SaveText(), S.Player, S.Level, S.Game.Day, S.WorldsHeld);
            _lastSlot = slot;
            HideModal(_savePanel);
            Toast($"Game saved in slot {slot} (day {S.Game.Day}).", MsgKind.Info);
        }
        catch (Exception e) { Toast("Save failed: " + e.Message, MsgKind.Bad); }
    }

    /// <summary>Ctrl/Cmd+S: save to the slot used last (slot 1 at first).</summary>
    public void QuickSave() => SaveTo(GameBoot.SlotPath(_lastSlot), _lastSlot);

    // ================================================================== settings (G3, L4)

    void ShowSettings()
    {
        using var look = Ui.Window();
        var v = ModalBox(_settingsPanel);
        DialogHead(v, "Settings", SettingsWidth, () => HideModal(_settingsPanel));
        var body = DialogBody(_settingsPanel, v);
        if (S.HasAdvisor)
        {
            // Sibyl's two switches: game state, saved with this game (rule: m6-advisor-sibyl §Switches)
            body.AddChild(Ui.Section("Sibyl, your advisor (this game)"));
            void Job(SibylJob job, string text, string hint)
            {
                var cb = new CheckBox { Text = text, ButtonPressed = S.SibylOn(job), FocusMode = FocusModeEnum.None, TooltipText = hint };
                cb.Toggled += on => { S.SetSibyl(job, on); RefreshSibylStatus(); };   // her window's switches follow at once
                body.AddChild(Ui.HoverTick(cb));
                body.AddChild(Ui.Label(hint, "Hint"));
            }
            foreach (var (job, words) in SibylJobs) Job(job, words, SibylHint(job));   // the same words as her window's switches
            body.AddChild(Ui.Label($"She only uses yards you left idle, always keeps {SibylRoom} upkeep free, and starts the day after you switch her on.", "Hint"));
        }
        body.AddChild(Ui.Section("Size of text and panels"));
        var row = Ui.HBox(6);
        var group = new ButtonGroup();
        foreach (var sc in UiSettings.Scales)
        {
            float s = sc;
            row.AddChild(Ui.Chip($"{Mathf.RoundToInt(sc * 100)}%", () => { UiSettings.Scale = s; UiSettings.ApplyScale(GetTree().Root); UiSettings.Save(); }, null, Mathf.IsEqualApprox(sc, UiSettings.Scale), group));
        }
        body.AddChild(row);
        body.AddChild(Ui.Label("Everything grows together: the map, the text and the panels.", "Hint"));
        if (S.Rules == Praedra.Core.Battle.BattleRuleset.Space)
        {
            body.AddChild(Ui.Section("Ask me before a battle"));
            var asks = Ui.HBox(6);
            var one = new ButtonGroup();
            foreach (var (ask, words, hint) in new[] { (BattleAsk.Always, "Always", "Every battle of your ships."), (BattleAsk.WhenItMatters, "When it matters", "A fair fight, a chase, a leader of yours, your capital or your headquarters, or troop ships that can still run."), (BattleAsk.Never, "Never", "Your Admirals fight them all.") })
                asks.AddChild(Ui.Chip(words, () => { UiSettings.AskBattles = ask; UiSettings.Save(); }, hint, ask == UiSettings.AskBattles, one));
            body.AddChild(asks);
            body.AddChild(Ui.Label("The day stops, and you fight it yourself or let your Admiral do it.", "Hint"));
        }
        body.AddChild(Ui.Section("Stop the clock when"));
        void Check(string text, bool value, Action<bool> set)
        {
            var cb = new CheckBox { Text = text, ButtonPressed = value, FocusMode = FocusModeEnum.None };
            cb.Toggled += on => { set(on); UiSettings.Save(); };
            body.AddChild(Ui.HoverTick(cb));
        }
        Check("a battle is fought (and show its report)", UiSettings.PauseBattle, on => UiSettings.PauseBattle = on);
        if (S.Host.Pursuits.On) Check("an enemy fleet runs from you (to pursue it, or let it go)", UiSettings.PausePursuit, on => UiSettings.PausePursuit = on);
        Check("a system changes hands", UiSettings.PauseCapture, on => UiSettings.PauseCapture = on);
        Check("an invasion takes place", UiSettings.PauseInvasion, on => UiSettings.PauseInvasion = on);
        Check("a harvester destroys a system", UiSettings.PauseHarvest, on => UiSettings.PauseHarvest = on);
        Check("an enemy fleet arrives at one of your systems", UiSettings.PauseEnemyAtMine, on => UiSettings.PauseEnemyAtMine = on);
        Check("an uprising starts on one of your systems", UiSettings.PauseUprising, on => UiSettings.PauseUprising = on);
        Check("a Sensor Station sees an enemy fleet coming", UiSettings.PauseSensors, on => UiSettings.PauseSensors = on);
        Check("an enemy fleet threatens your capital", UiSettings.PauseCapitalThreat, on => UiSettings.PauseCapitalThreat = on);
        Check("a ship, troop or building is finished", UiSettings.PauseCompleted, on => UiSettings.PauseCompleted = on);
        Check("a mission succeeds or fails", UiSettings.PauseMission, on => UiSettings.PauseMission = on);
        ShowModal(_settingsPanel);
    }

    // ================================================================== the end

    void ShowVictory(Side winner)
    {
        using var scope = Ui.Window();
        var v = ModalBox(_victoryPanel);
        var body = DialogBody(_victoryPanel, v);   // the buttons stay in sight
        bool won = winner == S.Player;
        // the one name in green or red: good, or danger (Paul's meaning colours), in the windows' pixel capitals at twice their size
        var t = Ui.Label(won ? "VICTORY" : "DEFEAT", null, won ? Ui.Good : Ui.Danger, 96, wrap: false);
        t.AddThemeFontOverride("font", Ui.NameFont(96));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        body.AddChild(t);
        var why = Ui.Label($"The {S.NameOf(winner)} has won the war, on day {S.Game.Day}. ({GameBoot.WinReason(S.Host)})", null, Ui.Text);
        why.HorizontalAlignment = HorizontalAlignment.Center;
        body.AddChild(why);
        int mine = S.Game.State.SystemOwners.Count(kv => kv.Value == S.Player);
        int fleets = S.Game.State.Fleets.Values.Count(f => f.Side == S.Player);
        int ships = S.Game.State.Fleets.Values.Where(f => f.Side == S.Player).Sum(f => f.Ships.Count);
        int battles = _allMessages.Count(m => m.Kind == MsgKind.Battle);
        var card = Ui.Card(Ui.Panel, Ui.Line, 14, 10);
        var cv = Ui.VBox(4);
        card.AddChild(cv);
        cv.AddChild(Ui.Row("Days of war", S.Game.Day.ToString()));
        cv.AddChild(Ui.Row("Systems you hold", mine.ToString()));
        cv.AddChild(Ui.Row("Your fleets", $"{fleets} ({ships} ships)"));
        cv.AddChild(Ui.Row("Battles in your log", battles.ToString()));
        body.AddChild(card);
        var row = Ui.HBox(8);
        var look = Ui.Button("Look at the map", () => HideModal(_victoryPanel));
        look.SizeFlagsHorizontal = SizeFlags.ExpandFill; look.CustomMinimumSize = new Vector2(0, 40);
        row.AddChild(look);
        var back = Ui.Button("Back to the start screen", () => BackToMenu?.Invoke(), null, "Primary");
        back.SizeFlagsHorizontal = SizeFlags.ExpandFill; back.CustomMinimumSize = new Vector2(0, 40);
        row.AddChild(back);
        v.AddChild(row);
        ShowModal(_victoryPanel);
    }
}
