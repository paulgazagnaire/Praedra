using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The battle's pieces over the picture: the top bar (clock, pause, test speeds, fog, Begin, Leave), your roster on the left (each ship with its
// shield and hull bars), the panel of the picked ships at the bottom (state, reach, behaviour, Stop, Retreat), the messages bottom right, the list
// of a tile's units when several share it, and the report at the end (fight again).
public partial class TacticalScreen
{
    TacticalOverlay _overlay;
    Label _clock, _phase;
    Button _pauseBtn, _beginBtn, _fogBtn;
    readonly List<Button> _speedBtns = new();
    VBoxContainer _rosterBox;
    ScrollContainer _rosterScroll, _unitScroll;
    int _rosterRowCount;
    /// <summary>The unit panel's greatest height, frame included (Admiral, after the orders film).</summary>
    public const float UnitPanelMaxHeight = 280;
    PanelContainer _rosterPanel, _unitPanel, _hoverPanel, _topBar;
    VBoxContainer _unitBox, _hoverBox;
    VBoxContainer _feedBox;
    /// <summary>A line of the messages: its label, when it was said (or last repeated), how often, and its rank.</summary>
    sealed class FeedLine { public Label L; public double At; public string Text; public int Count = 1; public FeedRank Rank; public int Ship = -1, Focus = -1, FirstTick, AtTick; }
    readonly List<FeedLine> _feed = new();
    string _rosterKey = "";
    /// <summary>The roster's rows: one per ship, one per wing of squadrons (key "s12" or "w12"), with the units each row stands for.</summary>
    readonly Dictionary<string, (Control row, ProgressBar shield, ProgressBar hull, Label state, int[] ids)> _rosterRows = new();
    int _hoverListTile = int.MinValue;
    bool _retreatArmed;

    static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f };

    void BuildOverlay()
    {
        _overlay = new TacticalOverlay { Paint = PaintMarkers };
        AddChild(_overlay);
        MoveChild(_overlay, 1); // over the 3D picture, under the panels
    }

    void BuildHud()
    {
        // ---- top bar
        var top = Ui.Hud(10, 6);
        _topBar = top;
        top.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop);
        top.GrowHorizontal = GrowDirection.Both;
        top.OffsetTop = 8;
        var row = Ui.HBox(8);
        top.AddChild(row);
        row.AddChild(Ui.Button("Leave", () => Leave?.Invoke(), "Back to the battle setup. This battle is dropped (test mode: nothing is won or lost)."));
        _clock = Ui.Label("0:00", null, Look.Text, 24, wrap: false);
        _clock.CustomMinimumSize = new Vector2(72, 0);
        _clock.HorizontalAlignment = HorizontalAlignment.Center;
        row.AddChild(_clock);
        _pauseBtn = Ui.Button("Pause", TogglePause, "Pause or play (Space). You can give orders while paused.");
        _pauseBtn.CustomMinimumSize = new Vector2(80, 0);
        row.AddChild(_pauseBtn);
        var group = new ButtonGroup();
        foreach (var s in Speeds)
        {
            float sp = s;
            var b = Ui.Chip(s == 0.5f ? "½×" : $"{s:0}×", () => { _speed = sp; Setup.Speed = sp; }, "Test mode speed (the finished game has one speed).", Math.Abs(_speed - s) < 0.01f, group);
            _speedBtns.Add(b);
            row.AddChild(b);
        }
        _fogBtn = Ui.Chip("Fog", ToggleFog, "Fog of war on or off (test mode). Off shows both sides; the computer admirals still see only their own side.", !_fogOff);
        row.AddChild(_fogBtn);
        row.AddChild(Ui.Chip("Sound", () => { _muted = !_muted; if (_engine != null) _engine.VolumeDb = -80; }, "Battle sounds on or off.", true));
        var help = Ui.Button("?", () => _keys.Visible = !_keys.Visible, "Mouse, trackpad and keys: show or hide the help.");
        help.CustomMinimumSize = new Vector2(36, 0);
        row.AddChild(help);
        _phase = Ui.Label("", null, Look.Muted, 14, wrap: false);
        row.AddChild(_phase);
        AddChild(top);
        // Begin battle: the largest button on the screen, lit (Admiral, after the first-five film: it hid among the top bar's chips); right,
        // under the camera buttons: bottom centre covered your own deployment rows
        _beginBtn = Ui.Button("Begin battle", BeginBattle, "End deployment: the clock starts.", "Primary");
        _beginBtn.CustomMinimumSize = new Vector2(260, 56);
        _beginBtn.AddThemeFontSizeOverride("font_size", 22);
        BattleSetupScreen.Lit(_beginBtn, Ui.You);
        _beginBtn.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight);
        _beginBtn.GrowHorizontal = GrowDirection.Begin;
        _beginBtn.OffsetRight = -10; _beginBtn.OffsetLeft = -10 - 260;
        _beginBtn.OffsetTop = 150; _beginBtn.OffsetBottom = 150 + 56;
        AddChild(_beginBtn);
        BuildFightBar();
        BuildObjective();

        BuildWarnings();

        // ---- roster (left)
        _rosterPanel = Ui.Hud(8, 8);
        _rosterPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft);
        _rosterPanel.Position = new Vector2(8, 64);
        _rosterPanel.CustomMinimumSize = new Vector2(220, 0);
        var rv = Ui.VBox(4);
        rv.AddChild(Ui.Label(_you == null ? "Ships (watching)" : $"Your ships, {TacticalLook.SideName(_you.Value)}", null, Look.Text, 14, wrap: false));
        var scroll = _rosterScroll = new ScrollContainer { CustomMinimumSize = new Vector2(220, 0), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _rosterBox = Ui.VBox(3);
        scroll.AddChild(_rosterBox);
        rv.AddChild(scroll);
        _rosterPanel.AddChild(rv);
        AddChild(_rosterPanel);

        // ---- unit panel (bottom centre)
        _unitPanel = Ui.Hud(12, 8);
        // bottom left, under the roster (Admiral, #589 review: the picked ship must never be covered by its own panel; the camera centres it)
        _unitPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        _unitPanel.GrowHorizontal = GrowDirection.End;
        _unitPanel.OffsetLeft = 8;
        _unitPanel.GrowVertical = GrowDirection.Begin;
        _unitPanel.OffsetBottom = -8;
        _unitPanel.CustomMinimumSize = new Vector2(560, 0);
        _unitBox = Ui.VBox(4);
        // at most UnitPanelMaxHeight tall: a long hangar list scrolls (Admiral, after #604: the Edict's panel was 440 px and covered the roster)
        _unitScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(536, 0) };
        _unitBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _unitScroll.AddChild(_unitBox);
        _unitPanel.AddChild(_unitScroll);
        _unitPanel.Visible = false;
        AddChild(_unitPanel);

        // ---- messages (bottom right)
        _feedBox = Ui.VBox(2);
        _feedBox.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
        _feedBox.GrowHorizontal = GrowDirection.Begin;
        _feedBox.GrowVertical = GrowDirection.Begin;
        _feedBox.OffsetRight = -12; _feedBox.OffsetBottom = -12;
        _feedBox.CustomMinimumSize = new Vector2(420, 0);
        _feedBox.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_feedBox);

        // ---- the units of one tile
        _hoverPanel = Ui.Hud(6, 6);
        _hoverBox = Ui.VBox(2);
        _hoverPanel.AddChild(_hoverBox);
        _hoverPanel.Visible = false;
        AddChild(_hoverPanel);

        // ---- keys (right, under the fight bar)
        BuildKeys();
        BuildCameraButtons();
        UpdateHud();
    }

    void UpdateHud()
    {
        bool deploy = _b.Phase == Phase.Deployment;
        _beginBtn.Visible = deploy && _you != null;
        _pauseBtn.Text = _paused ? "Play" : "Pause";
        _pauseBtn.Disabled = deploy || _ended;
        _fogBtn.ButtonPressed = !_fogOff;
        // paused: one big word over the field instead of a small one in the bar (Admiral, after the orders film; PaintPaused)
        _phase.Text = deploy ? "Deployment" : _ended ? "Over" : "";
        // the panel shows the new state; an armed Retreat or Hold beam stays armed through pause and play (Admiral, after #604: only Esc,
        // a new pick or the order itself clears it)
        _viewDirty = true;
    }

    void HudProcess(float dt)
    {
        _clock.Text = TacticalLook.Clock(_view.Tick);
        KeysProcess();
        WarningsProcess(dt);
        CursorNoteProcess();
        ObjectiveProcess();
        LayoutPanels();
        // the mouse over a panel hovers nothing on the field: the last ship the mouse crossed kept its firing cards up (orders film after #605)
        if (GetViewport().GuiGetHoveredControl() is Control hc && hc != this && !_hoverPanel.IsAncestorOf(hc) && hc != _hoverPanel)
        {
            _hoverUnit = -1; _hover = null; _hoverPendingKey = int.MinValue;
            if (_hoverListTile != int.MinValue) { _hoverListTile = int.MinValue; foreach (Node c in _hoverBox.GetChildren()) c.QueueFree(); _hoverPanel.Visible = false; }
        }
        HoverListProcess();
        if (_viewDirty) { _viewDirty = false; RosterRefresh(); UnitPanelRefresh(); }
        double now = Time.GetTicksMsec() / 1000.0;
        for (int i = _feed.Count - 1; i >= 0; i--)
        {
            var (hold, fade) = FeedLife(_feed[i].Rank);
            double age = now - _feed[i].At;
            if (age > hold + fade) { _feed[i].L.QueueFree(); _feed.RemoveAt(i); continue; }
            _feed[i].L.Modulate = new Color(1, 1, 1, age < hold ? 1 : (float)(1 - (age - hold) / fade));
        }
    }

    /// <summary>
    /// The unit panel at most UnitPanelMaxHeight tall (its list scrolls), and the roster never reaching under it: the roster's list ends above the
    /// panel's top, and scrolls if the rows do not fit.
    /// </summary>
    float _unitContentWas;

    void LayoutPanels()
    {
        float view = GetViewportRect().Size.Y;
        float frame = 16; // the panel's own margins, top and bottom
        float content = _unitBox.GetCombinedMinimumSize().Y;
        float h = Math.Min(content, UnitPanelMaxHeight - frame);
        if (Math.Abs(_unitScroll.CustomMinimumSize.Y - h) > 0.5f) _unitScroll.CustomMinimumSize = new Vector2(536, h);
        // a panel taller than the cap shows its bottom, where the order buttons are; the player can still scroll up to the bars
        if (content > h && Math.Abs(content - _unitContentWas) > 0.5f) _unitScroll.ScrollVertical = (int)Math.Ceiling(content - h);
        _unitContentWas = content;
        // anchored to the bottom: the panel's top follows its height (a Size reset would keep the top and push the bottom off screen)
        float ph = _unitPanel.GetCombinedMinimumSize().Y;
        if (Math.Abs(_unitPanel.OffsetTop - (-8 - ph)) > 0.5f || Math.Abs(_unitPanel.OffsetBottom + 8) > 0.5f) { _unitPanel.OffsetBottom = -8; _unitPanel.OffsetTop = -8 - ph; }
        float panelTop = _unitPanel.Visible ? view - 8 - ph : view;
        float rosterTop = _rosterPanel.Position.Y + 16 + 24; // the panel's margin and its title line
        float room = Math.Max(37, panelTop - 10 - rosterTop - 8);
        float want = Math.Min(_rosterRowCount * 37, room);
        if (Math.Abs(_rosterScroll.CustomMinimumSize.Y - want) > 0.5f) { _rosterScroll.CustomMinimumSize = new Vector2(220, want); _rosterPanel.Size = Vector2.Zero; }
    }

    /// <summary>A line in the messages, bottom right; it fades after 10 s. Also kept in the script's log.</summary>
    /// <summary>Every message shown since the battle began (the scripted run checks them after they fade).</summary>
    readonly List<string> _said = new();

    /// <summary>The messages in three ranks (Admiral, after the film strips): kills and losses large and lasting; warnings as before; notices
    /// (refused orders, "cannot hurt yet", debris found...) small and grey, a repeat folded into the line before as "x3".</summary>
    /// <summary>Warning: a moment about one of your ships ("cannot reply", "under fire from an unseen ship"): one line per ship per 20 s, a
    /// repeat merged as "x3", at most two on screen (Admiral on #630, after six "cannot reply" lines stacked in a column).</summary>
    public enum FeedRank { Notice, Normal, Loss, Warning }

    /// <summary>A ship's warning line stands for this long (ticks, 20 s of battle): a repeat inside it is merged, never a second line.</summary>
    const int WarnMergeTicks = 200;
    /// <summary>A notice repeated inside this much battle time (6 s) is folded into the line before as "x3".</summary>
    const int NoticeMergeTicks = 60;
    const int WarnLinesMax = 2;
    /// <summary>The last warning line per ship (it may have faded: a repeat inside 20 s comes back as the same line with its count).</summary>
    readonly Dictionary<int, FeedLine> _warnOf = new();
    /// <summary>The feed's lines now, for the scripts: text and rank.</summary>
    internal IEnumerable<(string Text, FeedRank Rank)> FeedNow => _feed.Select(f => (f.L.Text, f.Rank));

    static (double Hold, double Fade) FeedLife(FeedRank r) => r switch { FeedRank.Loss => (8, 3), FeedRank.Notice => (5, 2), _ => (10, 4) };

    FeedLine Feed(string text, Color c, FeedRank rank = FeedRank.Normal, int focus = -1, int ship = -1)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        int tick = _view?.Tick ?? 0;
        Script?.Log($"[{TacticalLook.Clock(tick)}] {text}");
        _said.Add(text);
        if (ship < 0) ship = focus;
        int carried = 1;
        // merge windows count battle time (Admiral on #630: at 4x a merge covers 20 s of battle, not 80); fading counts real time (reading)
        if (rank == FeedRank.Warning && ship >= 0 && _warnOf.TryGetValue(ship, out var was) && tick - was.FirstTick < WarnMergeTicks)
        {
            carried = was.Text == text ? was.Count + 1 : 1;
            if (_feed.Contains(was))
            {
                was.Count = carried; was.At = now; was.Text = text;
                was.L.Text = carried > 1 ? $"{text}  x{carried}" : text;
                if (focus >= 0 && was.Focus < 0) { FeedFocus(was.L, focus); was.Focus = focus; }
                return was;
            }
        }
        if (rank == FeedRank.Notice && _feed.LastOrDefault(f => f.Rank == FeedRank.Notice && f.Text == text) is FeedLine same && tick - same.AtTick < NoticeMergeTicks)
        {
            same.Count++; same.At = now; same.AtTick = tick;
            same.L.Text = $"{text}  x{same.Count}";
            return same;
        }
        var l = Ui.Label(carried > 1 ? $"{text}  x{carried}" : text, null, rank == FeedRank.Notice ? Look.Muted : c, rank switch { FeedRank.Loss => 19, FeedRank.Notice => 12, _ => 14 });
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        l.CustomMinimumSize = new Vector2(420, 0);
        l.HorizontalAlignment = HorizontalAlignment.Right;
        l.AddThemeConstantOverride("outline_size", rank == FeedRank.Loss ? 6 : 4);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
        if (focus >= 0) FeedFocus(l, focus);
        _feedBox.AddChild(l);
        // one line per ship on screen: an older warning of this ship still fading out is replaced by the new one
        if (rank == FeedRank.Warning && ship >= 0 && _warnOf.TryGetValue(ship, out var old) && _feed.Contains(old)) { old.L.QueueFree(); _feed.Remove(old); }
        var line = new FeedLine { L = l, At = now, AtTick = tick, Text = text, Rank = rank, Count = carried, Ship = ship, Focus = focus };
        line.FirstTick = rank == FeedRank.Warning && ship >= 0 && _warnOf.TryGetValue(ship, out var prev) && tick - prev.FirstTick < WarnMergeTicks ? prev.FirstTick : tick;
        if (rank == FeedRank.Warning && ship >= 0) _warnOf[ship] = line;
        _feed.Add(line);
        // at most two warnings on screen: the oldest goes
        while (_feed.Count(f => f.Rank == FeedRank.Warning) > WarnLinesMax)
        {
            var drop = _feed.First(f => f.Rank == FeedRank.Warning);
            drop.L.QueueFree(); _feed.Remove(drop);
        }
        // too many lines: the oldest notice goes first, then the oldest warning, then other lines; kills and losses always keep their place
        while (_feed.Count > 7)
        {
            var drop = _feed.FirstOrDefault(f => f.Rank == FeedRank.Notice) ?? _feed.FirstOrDefault(f => f.Rank == FeedRank.Warning)
                ?? _feed.FirstOrDefault(f => f.Rank == FeedRank.Normal) ?? _feed[0];
            drop.L.QueueFree(); _feed.Remove(drop);
        }
        return _feed.Contains(line) ? line : null;
    }

    /// <summary>Squadron losses: one line per side with the side's running total for the battle ("You lost 3 squadrons", then 4, never back to
    /// 1). A loss within 10 s of battle time of the line's first moment counts up in that line; a later one starts a fresh line with the new
    /// total. Every capital ship keeps its own line, and the report lists the squadrons (Admiral on #630, after about 30 "destroyed" lines in
    /// one Fair fight, mostly fighters; running total: Ponytail and Admiral on #631).</summary>
    const int SquadFoldTicks = 100;
    readonly Dictionary<bool, (FeedLine Line, int FromTick)> _squadFold = new();
    /// <summary>For the scripts: squadron losses told, per side (yours, theirs); each squadron once.</summary>
    internal readonly int[] SquadLossesTold = new int[2];
    readonly HashSet<int> _squadTold = new();
    /// <summary>For the scripts: enemy squadrons that died before the screen ever drew them (seen and destroyed in the same tick), folded by
    /// their class from the engine (Ponytail on #631).</summary>
    internal int SquadUndrawnFolded;

    /// <summary>Whether a unit is a squadron: from its drawing, else from the class the engine lets this side know (a unit told of but never
    /// drawn). rule: m7-battle-tactical §18.4</summary>
    bool IsSquadronUnit(int id)
    {
        if (_draw.TryGetValue(id, out var dd)) return dd.C?.IsSquadron == true;
        var cls = _b.KnownClassName(_fogOff ? null : _eyes, id);
        return cls != null && SquadronClass(cls);
    }

    void FeedSquadronLost(int id)
    {
        if (!_squadTold.Add(id)) return; // one squadron counts once, whichever event told of it
        bool yours = IsYours(id);
        if (!_draw.ContainsKey(id)) SquadUndrawnFolded++;
        int n = ++SquadLossesTold[yours ? 0 : 1];
        int tick = _view?.Tick ?? 0;
        string words = $"{(yours ? "You" : "They")} lost {n} squadron{(n == 1 ? "" : "s")}.";
        if (_squadFold.TryGetValue(yours, out var f) && tick - f.FromTick <= SquadFoldTicks && f.Line != null && _feed.Contains(f.Line))
        {
            f.Line.Text = words; f.Line.L.Text = words; f.Line.At = Time.GetTicksMsec() / 1000.0; f.Line.AtTick = tick;
            Script?.Log($"[{TacticalLook.Clock(tick)}] {words}");
            _said.Add(words);
            return;
        }
        // one line per side on screen: the last window's line, if still fading out, gives way to the new one
        if (_squadFold.TryGetValue(yours, out var last) && last.Line != null && _feed.Contains(last.Line)) { last.Line.L.QueueFree(); _feed.Remove(last.Line); }
        var line = Feed(words, yours ? TacticalLook.Danger : Ui.Good, FeedRank.Loss);
        _squadFold[yours] = (line, tick);
    }
    // ---------------------------------------------------------------- roster

    void RosterRefresh()
    {
        var own = (_you == null ? _own : _own.Where(Mine)).OrderBy(u => u.Side).ThenBy(u => u.Id).ToList();
        // ships one row each; squadrons one row per wing (a wing is picked as one unit), after the ships
        // the hurt ships on top (Admiral, after the film strips), by tenths of hull left so a row does not hop at every hit
        static int Hurt(UnitView u) => u.HullMax <= 0 ? 10 : (int)Math.Ceiling(10.0 * u.Hull / u.HullMax);
        var rows = own.Where(u => !u.IsSquadron).OrderBy(u => u.Side).ThenBy(Hurt).ThenBy(u => u.Id).Select(u => (key: "s" + u.Id, ids: new[] { u.Id }, side: u.Side, name: NameOf(u.Id)))
            .Concat(own.Where(u => u.IsSquadron).GroupBy(u => (u.Side, u.Wing)).Select(g => g.OrderBy(x => x.Id).ToList())
                .Select(g => (key: "w" + g[0].Wing + "_" + (int)g[0].Side, ids: g.Select(x => x.Id).ToArray(), side: g[0].Side, name: WingTitle(g, true))))
            .ToList();
        string key = string.Join(";", rows.Select(r => r.key + ":" + string.Join(",", r.ids)));
        if (key != _rosterKey)
        {
            _rosterKey = key;
            foreach (Node c in _rosterBox.GetChildren()) c.QueueFree();
            _rosterRows.Clear();
            foreach (var r in rows)
            {
                var ids = r.ids;
                // not flat: a flat button draws no box, so the picked rows and the hit flash never showed (orders film, #604)
                var b = new Button { FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(210, 34), MouseDefaultCursorShape = CursorShape.PointingHand };
                b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
                b.GuiInput += ev =>
                {
                    if (ev is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                    {
                        if (mb.DoubleClick) FocusOn(ids);
                        else if (_you != null) SelectIds(ids, mb.ShiftPressed);
                        else { _inspect = ids[0]; HudSelectionChanged(); }
                    }
                };
                var v = Ui.VBox(1);
                v.MouseFilter = MouseFilterEnum.Ignore;
                v.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                v.OffsetLeft = 6; v.OffsetRight = -6; v.OffsetTop = 2;
                var head = Ui.HBox(6);
                head.MouseFilter = MouseFilterEnum.Ignore;
                head.AddChild(Ui.Label(r.name, null, SideColor(r.side), 13, wrap: false));
                var state = Ui.Label("", null, Look.Soft, 12, wrap: false);
                state.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                state.HorizontalAlignment = HorizontalAlignment.Right;
                head.AddChild(state);
                v.AddChild(head);
                var sh = (ProgressBar)Ui.Bar(1, new Color("9fd8ff"), 3, new Color(1, 1, 1, 0.06f));
                var hu = (ProgressBar)Ui.Bar(1, Ui.Good, 4, new Color(1, 1, 1, 0.06f));
                v.AddChild(sh); v.AddChild(hu);
                b.AddChild(v);
                _rosterBox.AddChild(b);
                _rosterRows[r.key] = (b, sh, hu, state, ids);
            }
            _rosterRowCount = rows.Count;
        }
        foreach (var (_, r) in _rosterRows)
        {
            var us = r.ids.Select(Unit).Where(u => u != null).ToList();
            if (us.Count == 0) continue;
            long shMax = us.Sum(u => u.ShieldMax), hMax = us.Sum(u => u.HullMax);
            r.shield.Value = shMax <= 0 ? 0 : 1000.0 * us.Sum(u => u.Shield) / shMax;
            float hs = hMax <= 0 ? 0 : (float)us.Sum(u => u.Hull) / hMax;
            r.hull.Value = hs * 1000;
            r.hull.AddThemeStyleboxOverride("fill", Look.Box(hs > 0.6f ? Ui.Good : hs > 0.3f ? Ui.Warn : Ui.Danger));
            r.state.Text = us[0].IsSquadron ? $"{us.Sum(CraftOf)} craft" : StateShort(us[0]) + Hangar(us[0]);
            bool decided = !us[0].IsSquadron && DecidedItself(us[0]); // the ship's own decision in its own tone and tagged (Admiral, 2026-12-13)
            if (decided) r.state.Text = $"{AutoTag} · {r.state.Text}";
            if (decided) r.state.AddThemeColorOverride("font_color", AutoTone); else r.state.AddThemeColorOverride("font_color", Look.Soft);
            bool picked = r.ids.Any(_sel.Contains) || r.ids.Contains(_inspect);
            ((Button)r.row).Modulate = picked ? Colors.White : new Color(1, 1, 1, 0.82f);
            // a row flashes red for half a second when its ship or wing is hit (Admiral, after the film strips)
            double hit = r.ids.Min(SinceHit);
            // picked: a lit row with a bar of your colour on its left (Admiral, after the orders film: the roster showed nothing)
            bool inSel = r.ids.Any(_sel.Contains);
            var back = inSel ? new Color(TacticalLook.You, 0.26f) : new Color(0, 0, 0, 0);
            if (hit < 0.6) back = back.Lerp(new Color(TacticalLook.Danger, 0.45f), (float)(1 - hit / 0.6));
            if (r.row is Button rb)
            {
                StyleBoxFlat Row(Color bg) => new() { BgColor = bg, BorderColor = TacticalLook.You, BorderWidthLeft = inSel ? 3 : 0, CornerRadiusTopLeft = 2, CornerRadiusBottomLeft = 2 };
                rb.AddThemeStyleboxOverride("normal", Row(back));
                rb.AddThemeStyleboxOverride("hover", Row(back.A > 0 ? back.Lightened(0.08f) : new Color(1, 1, 1, 0.05f)));
                rb.AddThemeStyleboxOverride("pressed", Row(back));
            }
        }
        _rosterPanel.Visible = own.Count > 0;
    }

    /// <summary>A carrier's hangar in a few words for its roster row: " · 3 aboard" (nothing for a ship that carries none).</summary>
    static string Hangar(UnitView u) => u.DockedSquadrons is { Count: > 0 } d ? $" · {d.Count} aboard" : "";

    /// <summary>A wing's name: "Mandate 2's wing" while it is the wing a carrier launched (the wing id is the carrier's id), else "Wing" and its
    /// squadrons ("Wing: 2 Sickle, Gleaner").</summary>
    string WingTitle(IReadOnlyList<UnitView> wing, bool brief = false)
    {
        var carrier = wing[0].Wing >= 0 ? Unit(wing[0].Wing) : null;
        string whose = carrier != null && !carrier.IsSquadron && carrier.Side == wing[0].Side ? $"{NameOf(carrier.Id)}'s wing" : "Wing";
        if (brief) return wing.Count == 1 ? $"{whose}: {NameOf(wing[0].Id)}" : $"{whose} ({wing.Count})";
        return $"{whose}: " + string.Join(", ", wing.GroupBy(x => x.ClassName).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key));
    }

    // a rearguard stays behind on purpose: "covering", not "attacking" (rules lead #609, CoveringWithdrawal)
    string StateShort(UnitView u) =>
        u.WaitingForWing ? "waiting for wing" : u.CountdownTicksLeft >= 0 ? $"jump {u.CountdownTicksLeft / 10 + 1} s"
        : _covering.Contains(u.Id) && u.Order != OrderKind.Retreat ? "covering the withdrawal"
        : u.SelfDefence ? (u.Order == OrderKind.Move ? "back to its post" : "self-defence")
        : u.OrderAuto && u.Order == OrderKind.Attack ? "attacking, own choice"
        : u.Order switch { OrderKind.Move => "moving", OrderKind.Attack => "attacking", OrderKind.Retreat => "retreating", OrderKind.Defend => "defending", OrderKind.Recall => "recalled", _ => u.Behaviour.ToString().ToLowerInvariant() };

    // ---------------------------------------------------------------- the panel of the picked ships

    void HudSelectionChanged() { _retreatArmed = false; _holdArmed = false; _viewDirty = true; }

    /// <summary>
    /// The panel of the picked ships. It is worked out again at every view change (10 a second while the battle runs), but the controls on the
    /// screen stay: when the new build has the same controls and buttons (same texts, same greyed or lit states), only the values are copied
    /// across (bars, numbers, words, tooltips, the buttons' actions). The controls are replaced only when the buttons change. A panel replaced
    /// at every tick lost the clicks: the button pressed was gone before the release (orders film, #604: 0 clicks of 24 taken while running).
    /// </summary>
    void UnitPanelRefresh()
    {
        var live = _unitBox;
        var fresh = Ui.VBox(4);
        _unitBox = fresh;
        Ui.PressByMeta = true;
        try { UnitPanelBuild(); }
        finally { Ui.PressByMeta = false; _unitBox = live; }
        if (SameShape(live, fresh)) { CopyValues(live, fresh); fresh.Free(); return; }
        // a button held down keeps its panel until the release, so the click lands (orders film after #605: Launch lost while a squadron docked)
        if (HeldButton(live)) { fresh.Free(); _viewDirty = true; return; }
        foreach (Node c in live.GetChildren()) { live.RemoveChild(c); c.QueueFree(); }
        foreach (Node c in fresh.GetChildren()) { fresh.RemoveChild(c); live.AddChild(c); }
        fresh.Free();
        PanelRebuilds++;
    }

    /// <summary>How often the panel's controls were replaced (the orders film logs it: it should move only when the buttons change).</summary>
    internal int PanelRebuilds;

    static bool HeldButton(Node n)
    {
        if (n is BaseButton b && !b.ToggleMode && b.ButtonPressed) return true;
        foreach (Node c in n.GetChildren()) if (HeldButton(c)) return true;
        return false;
    }

    static bool SameShape(Node a, Node b)
    {
        if (a.GetType() != b.GetType() || a.GetChildCount() != b.GetChildCount()) return false;
        if (a is BaseButton x && b is BaseButton y)
        {
            // a plain button reads as pressed while the mouse holds it down: only a toggle's state is part of the shape
            if (x.Disabled != y.Disabled || x.ToggleMode != y.ToggleMode || (x.ToggleMode && x.ButtonPressed != y.ButtonPressed)) return false;
            if (x is Button bx && y is Button by && bx.Text != by.Text) return false;
        }
        for (int i = 0; i < a.GetChildCount(); i++) if (!SameShape(a.GetChild(i), b.GetChild(i))) return false;
        return true;
    }

    static void CopyValues(Node old, Node neu)
    {
        if (old is Control co && neu is Control cn) { co.TooltipText = cn.TooltipText; co.Visible = cn.Visible; co.Modulate = cn.Modulate; }
        switch (old)
        {
            case Label lo when neu is Label ln:
                lo.Text = ln.Text;
                // both ways: a label that loses its colour must lose it on screen too (Ponytail on #605)
                if (ln.HasThemeColorOverride("font_color")) lo.AddThemeColorOverride("font_color", ln.GetThemeColor("font_color"));
                else lo.RemoveThemeColorOverride("font_color");
                break;
            case ProgressBar po when neu is ProgressBar pn:
                po.MaxValue = pn.MaxValue; po.Value = pn.Value;
                if (pn.HasThemeStyleboxOverride("fill")) po.AddThemeStyleboxOverride("fill", pn.GetThemeStylebox("fill"));
                else po.RemoveThemeStyleboxOverride("fill");
                break;
            case BaseButton bo when neu is BaseButton bn:
                if (bn.HasMeta("press")) bo.SetMeta("press", bn.GetMeta("press"));
                break;
        }
        for (int i = 0; i < old.GetChildCount(); i++) CopyValues(old.GetChild(i), neu.GetChild(i));
    }

    void UnitPanelBuild()
    {
        var picked = PickedOwn().ToList();
        UnitView shown = picked.Count == 0 && _inspect >= 0 ? Unit(_inspect) : null;
        if (picked.Count == 0 && shown == null) { _unitPanel.Visible = false; return; }
        _unitPanel.Visible = true;
        if (shown != null) { InspectPanel(shown); return; }

        var first = picked[0];
        var squads = picked.Where(u => u.IsSquadron).ToList();
        int ships = picked.Count - squads.Count;
        bool oneWing = squads.Count == picked.Count && squads.Select(u => u.Wing).Distinct().Count() == 1 && squads.Count == _own.Count(u => u.IsSquadron && u.Wing == first.Wing && u.Side == first.Side);
        string Count(int n, string one) => n == 1 ? $"1 {one}" : $"{n} {one}s";
        string title = picked.Count == 1 ? NameOf(first.Id) + (first.IsFlagship ? ", flagship" : "") + (first.IsSquadron ? $", {CraftOf(first)} craft" : "")
            : oneWing && squads.Count > 1 ? WingTitle(squads)
            : string.Join(", ", new[] { ships > 0 ? Count(ships, "ship") : null, squads.Count > 0 ? Count(squads.Count, "squadron") : null }.Where(x => x != null)) + ": "
                // up to four: each by its own name ("Decree 1, Decree 2"), so the panel says which (orders film: "2 ships: 2 Decree")
                + (picked.Count <= 4 ? string.Join(", ", picked.Select(u => NameOf(u.Id)))
                    : string.Join(", ", picked.GroupBy(u => u.ClassName).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}" : g.Key)));
        _unitBox.AddChild(Ui.Label(title, null, TacticalLook.You, 18, wrap: false));
        long hull = picked.Sum(u => u.Hull), hullMax = picked.Sum(u => u.HullMax), sh = picked.Sum(u => u.Shield), shMax = picked.Sum(u => u.ShieldMax);
        _unitBox.AddChild(BarRow("Shield", sh, shMax, new Color("9fd8ff")));
        _unitBox.AddChild(BarRow("Hull", hull, hullMax, hullMax > 0 && hull * 10 > hullMax * 6 ? Ui.Good : hull * 10 > hullMax * 3 ? Ui.Warn : Ui.Danger));
        if (picked.Count == 1)
        {
            var u = first;
            _unitBox.AddChild(OrderLine(u));
            if (u.Reach != null)
            {
                // the four firing sides: damage a second (working guns, before hits and shields) and reach; the strongest side in white
                var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 14);
                long max = u.FirepowerMilli?.Max() ?? 0;
                for (int k = 0; k < 4; k++)
                {
                    long f = u.FirepowerMilli?[k] ?? 0;
                    string t = f <= 0 ? $"{TacticalLook.ArcName((Arc)k)} -" : $"{TacticalLook.ArcName((Arc)k)} {TacticalLook.PerSecond(f)}/s @ {u.Reach[k]}";
                    row.AddChild(Ui.Label(t, null, f > 0 && f == max ? Colors.White : f > 0 ? Ui.Text2 : Look.Muted, 13, wrap: false));
                }
                row.AddChild(Ui.Label($"sees {u.Sight}", null, Look.Muted, 13, wrap: false));
                row.TooltipText = "Damage a second of each firing side (working guns, before hit chance and shields) @ reach in tiles. Turn your strongest side to the enemy.";
                _unitBox.AddChild(row);
            }
            if (u.Hits != null && u.Hits.Any(h => h > 0) && !u.IsSquadron)
            {
                string[] names = { "shield generator", "guns", "Hold beam", "engines", "jump drive" };
                _unitBox.AddChild(Ui.Label("Damaged: " + string.Join(", ", u.Hits.Select((h, i) => (h, i)).Where(x => x.h > 0).Select(x => $"{names[Math.Min(x.i, names.Length - 1)]} {x.h}/4")), null, Ui.Warn, 13));
            }
            if (u.IsSquadron) _unitBox.AddChild(Ui.Label(SquadronLine(u), null, Look.Soft, 13));
        }
        else if (picked.Select(u => (u.Order, u.OrderTarget)).Distinct().Count() == 1 && first.Order != OrderKind.None)
            _unitBox.AddChild(OrderLine(first, "All: ")); // one order for the lot (a wing defending a ship)
        // carrier and special buttons share one row that wraps, so the panel stays short (Admiral, after #604: max 280 px)
        _actionRow = new HFlowContainer();
        _actionRow.AddThemeConstantOverride("h_separation", 8);
        _actionRow.AddThemeConstantOverride("v_separation", 4);
        if (_you != null) CarrierRows(picked);
        if (_you != null) SpecialRows(picked);
        if (_actionRow.GetChildCount() > 0) _unitBox.AddChild(_actionRow); else _actionRow.QueueFree();
        if (_you != null) SpecialNotes(picked);
        if (_you == null) return;
        // behaviour: what a ship does with no order (m7-battle-tactical §12)
        var beh = Ui.HBox(6);
        beh.AddChild(Ui.Label("With no order:", null, Look.Muted, 13, wrap: false));
        var g2 = new ButtonGroup();
        foreach (var b in new[] { Behaviour.Aggressive, Behaviour.Defensive, Behaviour.Passive })
        {
            var bb = b;
            string tip = b switch
            {
                Behaviour.Aggressive => "Goes after any enemy it sees.",
                Behaviour.Defensive => "Holds its place and fires at what comes in reach.",
                _ => "Holds fire unless ordered to attack; harder to see while quiet.",
            };
            beh.AddChild(Ui.Chip(b.ToString(), () => OrderBehaviour(bb), tip, picked.All(u => u.Behaviour == b), g2));
        }
        _unitBox.AddChild(beh);
        var acts = Ui.HBox(8);
        acts.AddChild(Ui.Button("Stop (X)", OrderStop, "Cancel the orders of the picked ships (and a retreat): they stay where they are."));
        // squadrons: several picked become one wing (or a part of a wing flies on its own)
        if (squads.Count > 1 && !oneWing)
            acts.AddChild(Ui.Button("Make one wing", OrderWing, "The picked squadrons fly as one wing from now on: a click on any of them picks them all."));
        if (ships > 0)
        {
            // before a retreat order: the squadrons the picked ships leaving together would leave with no carrier to land on (engine, §13.6)
            var leaving = picked.Where(u => !u.IsSquadron).Select(u => u.Id).ToList();
            int strand = ships == 1 ? picked.First(u => !u.IsSquadron).StrandedIfLeaves : _b.StrandedIfTheseLeave(_you!.Value, leaving);
            // already retreating: a second retreat order makes a carrier that waits for its wing jump now (rules lead, QA-152)
            bool leavingAll = picked.Where(u => !u.IsSquadron).All(u => u.Order == OrderKind.Retreat);
            // Jump now only while a carrier waits at the edge for its wing (Admiral, after the orders film: it was offered when nothing waited
            // and did nothing); otherwise a leaving ship's slot just says it is leaving
            bool waiting = picked.Any(u => !u.IsSquadron && u.WaitingForWing);
            if (leavingAll && !waiting)
                acts.AddChild(Ui.Button("Retreating", null, "These ships are heading for the edge to jump out. Stop (X) cancels the retreat.", null, disabled: true));
            else
            {
                string label = leavingAll
                    ? (_retreatArmed ? "Jump now: click again" : "Jump now")
                    : _retreatArmed ? (strand > 0 ? $"Retreat: click again ({strand} stranded)" : "Retreat: click again or pick an edge") : "Retreat";
                acts.AddChild(Ui.Button(label, () =>
                {
                    if (!_retreatArmed) { _retreatArmed = true; _viewDirty = true; return; }
                    _retreatArmed = false;
                    if (leavingAll) JumpNowSaid(picked.Where(u => !u.IsSquadron && u.WaitingForWing).Select(u => u.Id));
                    OrderRetreat();
                }, leavingAll
                    ? "A carrier at the edge waits up to 10 s for its squadrons to land before it jumps. Jump now leaves without the ones still out. Click twice."
                    : "The picked ships head for the nearest edge and jump out after a 15 s countdown. A carrier calls its squadrons back and waits up to 10 s for them. An enemy interdiction field stops the countdown. Click twice: a retreat is never an accident. Or, after the first click, right-click a lit edge tile to leave there."));
            }
            if (_retreatArmed && strand > 0)
                _unitBox.AddChild(Ui.Label($"Warning: if {(ships == 1 ? "it leaves" : "they leave")}, {strand} squadron{(strand == 1 ? "" : "s")} will have no carrier with room to land on and will be lost at the end. Recall them first, or click again to leave anyway."
                    , null, TacticalLook.Danger, 13));
        }
        acts.AddChild(Ui.Button("Centre (F)", () => FocusOn(_sel)));
        _unitBox.AddChild(acts);
    }

    /// <summary>One squadron in a line: its carrier, torpedoes, docking.</summary>
    string SquadronLine(UnitView u)
    {
        var parts = new List<string>();
        if (u.Own)
        {
            parts.Add(u.Carrier >= 0 ? $"From {NameOf(u.Carrier)}" : "No carrier: it lands on any carrier with room at the end, or is lost");
            if (Class(u.ClassName)?.Torpedoes > 0) parts.Add($"{u.TorpedoesLeft} torpedo{(u.TorpedoesLeft == 1 ? "" : "es")} left");
            if (u.DockTicksLeft >= 0) parts.Add($"docking in {u.DockTicksLeft / 10 + 1} s");
        }
        return string.Join(". ", parts) + ".";
    }

    /// <summary>
    /// The picked carriers (m7-battle-tactical §13): Launch and Recall for all of them; with one carrier picked, its hangar too: each squadron
    /// aboard with its craft and its repair (in the hangar a squadron mends up to its living craft's full hull; lost craft are not replaced, §13.4).
    /// </summary>
    HFlowContainer _actionRow;

    void CarrierRows(List<UnitView> picked)
    {
        var carriers = picked.Where(u => !u.IsSquadron && Class(u.ClassName)?.FighterSquadrons > 0).ToList();
        // a hangar with nothing aboard and nothing out says nothing: no line, no greyed Launch and Recall (Admiral, after #605: a Decree's clutter)
        carriers = carriers.Where(c => c.DockedSquadrons is { Count: > 0 } || _own.Any(x => x.IsSquadron && x.Carrier == c.Id)).ToList();
        if (carriers.Count == 0) return;
        if (carriers.Count == 1)
        {
            var c = carriers[0];
            int room = Class(c.ClassName).FighterSquadrons;
            var aboard = (c.DockedSquadrons ?? Array.Empty<int>()).Select(Unit).Where(x => x != null).ToList();
            var outNow = _own.Where(x => x.IsSquadron && x.Carrier == c.Id).ToList();
            // one line for the hangar, the squadrons in its tooltip: the Edict's 12 rows pushed the buttons out of the panel (Admiral, after #604: max 280 px)
            int mendingN = 0, readyN = 0;
            var tip = new System.Text.StringBuilder();
            foreach (var q in aboard)
            {
                long cap = _p.DockReplacesCraft ? q.HullMax : Math.Min(q.HullMax, (long)CraftOf(q) * _p.CraftHullMilli); // §13.4
                bool mending = q.Hull < cap;
                if (mending) mendingN++; else readyN++;
                tip.AppendLine($"{NameOf(q.Id)}: {CraftOf(q)}/12 craft, " + (mending ? $"repairing, {q.Hull / 1000}/{cap / 1000}" : CraftOf(q) < 12 ? "repaired (lost craft are not replaced)" : "ready"));
            }
            // one line: "Hangar: 6 aboard, 0 out, room 12 (4 ready, 2 repairing)", each squadron in its tooltip
            var hl = Ui.Label($"Hangar: {aboard.Count} aboard, {outNow.Count} out, room {room}"
                + (aboard.Count > 0 ? $" ({readyN} ready" + (mendingN > 0 ? $", {mendingN} repairing" : "") + ")" : ""), null, mendingN > 0 ? Ui.Warn : Look.Text, 14);
            if (aboard.Count > 0) { hl.MouseFilter = MouseFilterEnum.Stop; hl.TooltipText = tip.ToString().TrimEnd(); }
            _unitBox.AddChild(hl);
        }
        var row2 = _actionRow;
        bool anyAboard = carriers.Any(c => c.DockedSquadrons is { Count: > 0 });
        bool anyOut = _own.Any(x => x.IsSquadron && carriers.Any(c => c.Id == x.Carrier));
        // the buttons say what is under way (Admiral, after the orders film: Launch and Recall barely answered)
        int launchLeft = carriers.Where(c => c.LaunchTicksLeft >= 0).Select(c => c.LaunchTicksLeft).DefaultIfEmpty(-1).Max();
        int launching = carriers.Where(c => c.LaunchTicksLeft >= 0).Sum(c => c.DockedSquadrons?.Count ?? 0);
        int homing = _own.Count(x => x.IsSquadron && x.Order == OrderKind.Recall && carriers.Any(c => c.Id == x.Carrier));
        if (launchLeft >= 0)
            row2.AddChild(Ui.Button($"Launching {launching}: {launchLeft / 10 + 1} s", null, "The squadrons aboard go out together when the count ends.", null, disabled: true));
        else
            row2.AddChild(Ui.Button("Launch", () => OrderLaunch(carriers.Where(c => c.DockedSquadrons is { Count: > 0 }).Select(c => c.Id)),
                anyAboard ? "Put every squadron aboard out on the field, as one wing, in 5 s." : "No squadron is aboard.", null, !anyAboard));
        if (homing > 0)
            row2.AddChild(Ui.Button($"Recalled: {homing} flying home", null, "They dock 2 s after reaching the carrier, then repair.", null, disabled: true));
        else
            row2.AddChild(Ui.Button("Recall", () => OrderRecall(carriers.Where(c => _own.Any(x => x.IsSquadron && x.Carrier == c.Id)).Select(c => c.Id)),
                anyOut ? "Call this carrier's squadrons home: they fly back and dock 2 s after reaching it, then repair." : "None of its squadrons is out.", null, !anyOut));
    }

    void InspectPanel(UnitView u)
    {
        _unitBox.AddChild(Ui.Label(NameOf(u.Id) + (u.IsFlagship ? ", flagship" : "") + $"  ({TacticalLook.SideName(u.Side)})", null, SideColor(u.Side), 18, wrap: false));
        _unitBox.AddChild(BarRow("Shield", u.Shield, u.ShieldMax, new Color("9fd8ff")));
        _unitBox.AddChild(BarRow("Hull", u.Hull, u.HullMax, u.HullMax > 0 && u.Hull * 10 > u.HullMax * 6 ? Ui.Good : Ui.Warn));
        if (u.Own) _unitBox.AddChild(OrderLine(u));
        else if (_you != null) _unitBox.AddChild(Ui.Label("Right-click it with your ships picked to attack it.", null, Look.Muted, 13));
    }

    static Control BarRow(string name, long v, long max, Color c)
    {
        var h = Ui.HBox(8);
        var l = Ui.Label(name, null, Look.Muted, 13, wrap: false);
        l.CustomMinimumSize = new Vector2(52, 0);
        h.AddChild(l);
        var bar = Ui.Bar(max <= 0 ? 0 : (float)v / max, c, 6, new Color(1, 1, 1, 0.06f));
        bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(bar);
        h.AddChild(Ui.Label(max <= 0 ? "none" : $"{v / 1000:N0} / {max / 1000:N0}", null, Look.Text, 13, wrap: false));
        return h;
    }

    /// <summary>The tone of what a ship decided on its own (self-defence, the way back to its post, an automatic attack), set apart from the
    /// white of what the player ordered: a player must always tell what they ordered from what the ship decided (Admiral, 2026-12-13).</summary>
    public static readonly Color AutoTone = new("b39af7");

    /// <summary>True when the words of OrderWords(u) are the ship's own decision, not the player's order.</summary>
    bool DecidedItself(UnitView u) =>
        OrderedWords(u) == null && !u.WaitingForWing && u.CountdownTicksLeft < 0 && (u.OrderAuto || u.SelfDefence);

    Color OrderTone(UnitView u) => DecidedItself(u) ? AutoTone : Look.Text;

    /// <summary>The order line of the panel. What the ship decided itself carries a small boxed "auto" tag before the words as well as
    /// the violet tone: a difference carried by hue alone fails anyone who does not see violet well (Admiral, 2026-12-13).</summary>
    Control OrderLine(UnitView u, string prefix = "")
    {
        var words = Ui.Label(prefix + OrderWords(u), null, OrderTone(u), 14);
        if (!DecidedItself(u)) return words;
        var row = Ui.HBox(6);
        var tag = Ui.Label(AutoTag, null, AutoTone, 11, wrap: false);
        tag.AddThemeStyleboxOverride("normal", Ui.Box(new Color(0, 0, 0, 0), 2, AutoTone, 1, 4, 0));
        tag.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        tag.TooltipText = "The ship decided this itself. Give it an order to take it back.";
        row.AddChild(tag);
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(words);
        return row;
    }

    /// <summary>The tag of a ship's own decision, in the panel (boxed) and at the start of its roster state.</summary>
    public const string AutoTag = "auto";

    string OrderWords(UnitView u)
    {
        if (OrderedWords(u) is string ordered) return ordered;
        if (u.WaitingForWing) return "At the edge: waiting up to 10 s for its squadrons to land.";
        if (u.CountdownTicksLeft >= 0) return JumpBlocked(u) ? "At the edge: the jump is blocked (interdiction field or Hold beam)." : $"At the edge: jumps out in {u.CountdownTicksLeft / 10 + 1} s.";
        // rule: m7-battle-tactical §12 self-defence: a Defensive ship hit by an enemy it sees but cannot reach closes on it, then goes back
        if (u.SelfDefence)
            return u.Order switch
            {
                OrderKind.Attack => $"Closing on the {NameOf(u.OrderTarget)} that is hitting it (self-defence).",
                OrderKind.Move => "Going back to its post: the firing has stopped (self-defence).",
                _ => "Self-defence: waits for the firing to stop, then goes back to its post.",
            };
        if (u.OrderAuto)
            return u.Order switch
            {
                OrderKind.Attack => $"Attacking {NameOf(u.OrderTarget)} on its own ({u.Behaviour.ToString().ToLowerInvariant()}).",
                OrderKind.Defend => $"Guarding {NameOf(u.OrderTarget)} on its own.",
                _ => $"{u.Order} on its own.",
            };
        return u.Order switch
        {
            OrderKind.Move => $"Moving{(u.Path?.Count > 0 ? $", {u.Path.Count} tile{(u.Path.Count == 1 ? "" : "s")} to the next waypoint" : ", planning its path")}{(u.Waypoints?.Count > 1 ? $" ({u.Waypoints.Count} waypoints)" : "")}.",
            OrderKind.Attack => $"Attacking {NameOf(u.OrderTarget)}.",
            OrderKind.Retreat => "Retreating: heading for the edge.",
            OrderKind.Defend => $"Defending {NameOf(u.OrderTarget)}.",
            OrderKind.HoldBeam => u.Holding >= 0 ? $"Hold beam on {NameOf(u.Holding)}: pulling it in." : $"Hold beam: closing on {NameOf(u.OrderTarget)}.",
            OrderKind.Recall => u.DockTicksLeft >= 0 ? $"Docking in {u.DockTicksLeft / 10 + 1} s." : $"Recalled: flying home to {NameOf(u.Carrier)}.",
            _ => $"No order: {u.Behaviour.ToString().ToLowerInvariant()}.",
        };
    }

    // ---------------------------------------------------------------- the units of one tile (hover list)

    /// <summary>Seconds the mouse rests on a crowded tile before its list opens.</summary>
    const double HoverDelay = 0.35;
    int _hoverPendingKey = int.MinValue; double _hoverPendingAt; Vector2 _hoverPendingPos; bool _hoverNow;

    /// <summary>Every frame: open a crowded tile's list once the mouse has rested on it for HoverDelay.</summary>
    void HoverListProcess()
    {
        if (_hoverPendingKey != int.MinValue && Time.GetTicksMsec() / 1000.0 - _hoverPendingAt >= HoverDelay) HoverList(_hoverPendingPos);
    }

    /// <summary>A click on a crowded tile opens its list at once.</summary>
    void OpenHoverListNow(Vector2 at) { _hoverNow = true; _hoverListTile = int.MinValue; HoverList(at); _hoverNow = false; }

    void HoverList(Vector2 at)
    {
        if (_hoverPanel.GetGlobalRect().HasPoint(at) && _hoverPanel.Visible) return;
        var units = _hover is Tile t ? AllUnits.Where(u => u.Tiles.Contains(t)).OrderBy(u => !Blue(u.Side)).ThenBy(u => u.IsSquadron).ThenBy(u => u.Id).ToList() : new List<UnitView>();
        var marks = _hover is Tile t2 ? _view.Markers.Where(m => m.Tiles.Contains(t2) && units.All(u => u.Id != m.Id)).ToList() : new List<MarkerView>();
        int key = units.Count + marks.Count > 1 && _hover is Tile k ? k.X * 1000 + k.Y : int.MinValue;
        if (key != _hoverPendingKey) _hoverPendingKey = int.MinValue; // the mouse left the tile it waited on: the wait starts again
        if (key == _hoverListTile) { if (key != int.MinValue) _hoverPanel.Position = at + new Vector2(18, 12); return; }
        // a crowded tile's list opens after the mouse rests on it a moment (Paul: on hover), or at once on a click (OpenHoverListNow)
        if (key != int.MinValue && !_hoverNow)
        {
            if (_hoverPendingKey != key) { _hoverPendingKey = key; _hoverPendingAt = Time.GetTicksMsec() / 1000.0; }
            _hoverPendingPos = at;
            if (Time.GetTicksMsec() / 1000.0 - _hoverPendingAt < HoverDelay) { if (_hoverListTile != int.MinValue) { _hoverListTile = int.MinValue; foreach (Node c in _hoverBox.GetChildren()) c.QueueFree(); _hoverPanel.Visible = false; } return; }
        }
        _hoverNow = false;
        _hoverPendingKey = int.MinValue;
        _hoverListTile = key;
        foreach (Node c in _hoverBox.GetChildren()) c.QueueFree();
        _hoverPanel.Visible = key != int.MinValue;
        if (!_hoverPanel.Visible) return;
        bool several = units.Count(Mine) > 1;
        _hoverBox.AddChild(Ui.Label(several ? "On this tile (Shift+click picks several):" : "On this tile:", null, Look.Muted, 12, wrap: false));
        foreach (var u in units)
        {
            int id = u.Id;
            // one line a unit, a squadron alone (not its wing): the way to pick one squadron out of a crowded tile
            string text = NameOf(id) + (u.IsSquadron ? $" ({CraftOf(u)} craft)" : "") + (Blue(u.Side) ? "" : $", {TacticalLook.SideName(u.Side)}");
            var b = Ui.Button(text, () =>
            {
                if (!Mine(u)) { _inspect = id; HudSelectionChanged(); return; }
                if (Input.IsKeyPressed(Key.Shift)) { if (!_sel.Remove(id)) _sel.Add(id); _inspect = -1; HudSelectionChanged(); }
                else SelectIds(new[] { id });
                HoverListMarks();
            });
            b.SetMeta("unit", id);
            if (!Blue(u.Side)) b.AddThemeColorOverride("font_color", TacticalLook.Enemy);
            _hoverBox.AddChild(b);
        }
        foreach (var m in marks) _hoverBox.AddChild(Ui.Label($"{m.ClassName} (last seen {TacticalLook.Clock(_view.Tick - m.LastSeenTick)} ago)", null, Look.Soft, 12, wrap: false));
        _hoverPanel.Position = at + new Vector2(18, 12);
        HoverListMarks();
    }

    /// <summary>Marks the picked units in the tile list ("> " before the name: the pixel font has no tick), so a Shift+click pick shows at once.</summary>
    void HoverListMarks()
    {
        foreach (var n in _hoverBox.GetChildren())
            if (n is Button b && b.HasMeta("unit"))
            {
                int id = (int)b.GetMeta("unit");
                string t = b.Text.StartsWith("> ") ? b.Text[2..] : b.Text;
                b.Text = (_sel.Contains(id) ? "> " : "") + t;
            }
    }

    // ---------------------------------------------------------------- the report

    ScrollContainer _reportScroll;
    Label _reportTable;

    static Label MonoLabel(string text, Color col)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", Ui.Mono ?? ThemeDB.FallbackFont);
        l.AddThemeFontSizeOverride("font_size", 13);
        l.AddThemeColorOverride("font_color", col);
        l.AddThemeConstantOverride("line_spacing", 2);
        return l;
    }

    void ShowReport()
    {
        _paused = true;
        UpdateHud();
        var r = _b.Result;
        var shade = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = MouseFilterEnum.Stop };
        shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(shade);
        var panel = Ui.Hud(20, 16);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        panel.GrowHorizontal = GrowDirection.Both; panel.GrowVertical = GrowDirection.Both;
        panel.CustomMinimumSize = new Vector2(840, 0);
        var v = Ui.VBox(8);
        panel.AddChild(v);
        Side me = _eyes;
        var (head, mood, line1, line2) = Verdict(r, me);
        if (_you == null) { head = FieldHeld(r); mood = 0; }
        v.AddChild(Ui.Label(head, null, mood == 2 ? Look.Text : mood > 0 ? Ui.Good : mood < 0 ? Ui.Danger : Ui.Warn, 28, wrap: false));
        // the amber headline while you still hold the field reads as a defeat without its consequence (Admiral on #610)
        if (_you != null && r.Outcome[(int)me] == TacticalOutcome.EnemyWithdrewWinningExchange) v.AddChild(Ui.Label("You hold the field.", null, Look.Text, 17));
        // the two-line verdict above the tables: what ended it, then the trade and its cause (Admiral, after the first-five film)
        if (_you != null)
        {
            v.AddChild(Ui.Label(line1, null, Look.Text, 17));
            v.AddChild(Ui.Label(line2, null, Look.Text, 17));
            v.AddChild(Ui.Label(FieldHeld(r), null, Look.Soft, 14));
        }
        v.AddChild(Ui.Label($"Battle time {TacticalLook.Clock(r.Ticks)}. Field {r.D} tiles across. First sighting {(r.FirstSightTick < 0 ? "never" : TacticalLook.Clock(r.FirstSightTick))}, first shot {(r.FirstShotTick < 0 ? "never" : TacticalLook.Clock(r.FirstShotTick))}." +
            (r.EndedByCap ? " Ended at the 20-minute cap." : "") + (r.EndedNoFight ? " Nobody can hurt anybody: the battle ends." : "") + (r.ForcedOutCount > 0 ? $" {r.ForcedOutCount} pushed out by the closing field." : ""), null, Look.Text, 14));
        // per side first: what each side brought, lost, took away and did (Admiral, step 2 review: totals per side)
        var tot = new System.Text.StringBuilder();
        // "Jumped out" and "On field", never a bare "Left" (Admiral, #599 review: "Left 0" beside End "OnField" read as no ships left)
        tot.AppendLine($"{"Side",-12}{"Ships",6}{"Lost",6}{"Jumped out",11}{"Pushed out",11}{"On field",9}{"Hull left",11}{"Dealt",9}{"Taken",9}{"Hits",13}{"Kills",6}");
        foreach (var side in new[] { me, me == Side.Hand ? Side.Collective : Side.Hand })
        {
            var us = r.Units.Where(x => x.Side == side).ToList();
            int lost = us.Count(x => x.End is UnitEnd.Destroyed or UnitEnd.LostNoBerth or UnitEnd.LostWithCarrier);
            int left = us.Count(x => x.End == UnitEnd.Retreated), pushed = us.Count(x => x.End == UnitEnd.ForcedOut); // the ship table's words (Ponytail, #600)
            int still = us.Count(x => x.End == UnitEnd.OnField);
            tot.AppendLine($"{(side == Side.Hand ? "Hand" : "Collective"),-12}{us.Count,6}{lost,6}{left,11}{pushed,11}{still,9}{us.Sum(x => x.Hull) / 1000,11:N0}" +
                $"{us.Sum(x => x.DealtHull + x.DealtShield) / 1000,9:N0}{us.Sum(x => x.TakenHull + x.TakenShield) / 1000,9:N0}" +
                $"{$"{us.Sum(x => x.ShotsHit)}/{us.Sum(x => x.Shots)}",13}{us.Sum(x => x.Kills),6}");
        }
        v.AddChild(MonoLabel(tot.ToString().TrimEnd(), Look.Text));

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"{"Ship",-24}{"Side",-12}{"End",-15}{"Hull left",10}{"Dealt",9}{"Taken",9}{"Hits",11}{"Kills",6}");
        var rows = ReportRows(r, me).ToList();
        foreach (var u in rows)
            sb.AppendLine($"{(u.Name.Length > 23 ? u.Name[..23] : u.Name),-24}{(u.Side == Side.Hand ? "Hand" : "Collective"),-12}{u.End,-15}{u.Hull / 1000,10:N0}{u.Dealt / 1000,9:N0}{u.Taken / 1000,9:N0}{$"{u.Hit}/{u.Shots}",11}{u.Kills,6}");
        var table = MonoLabel(sb.ToString().TrimEnd(), Look.Text);
        // every row fits: the height comes from the font's real line height; past 60% of the screen it scrolls
        float lineH = (Ui.Mono ?? ThemeDB.FallbackFont).GetHeight(13) + 2;
        float want = (rows.Count + 1) * lineH + 8, room = GetViewportRect().Size.Y * 0.6f - 160;
        var sc = new ScrollContainer { CustomMinimumSize = new Vector2(800, Math.Min(want, Math.Max(200, room))), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sc.AddChild(table);
        v.AddChild(sc);
        _reportScroll = sc; _reportTable = table;
        var row = Ui.HBox(10);
        // the buttons say what changes (Admiral, after the first-five film)
        row.AddChild(Ui.Button("Fight again: same fleets, same dice", () => Again?.Invoke(Setup), "The same battle: same fleets, field and seeds. Give other orders and see what changes.", "Primary"));
        row.AddChild(Ui.Button("Same fleets, new dice", () => { var s = Setup.Copy(); s.Seed++; Again?.Invoke(s); }, "Same fleets and field, the next battle seed: other shots hit and miss."));
        row.AddChild(Ui.Button("Change the setup", () => Leave?.Invoke()));
        v.AddChild(row);
        AddChild(panel);
        Script?.Log($"REPORT {head}; {TacticalLook.Clock(r.Ticks)}; hash {r.Hash:X16}");
    }

    static string Short(string s) => s.Length > 21 ? s[..21] : s;

    /// <summary>How a unit's battle ended, in plain words for the report's End column.</summary>
    static string EndWords(UnitEnd e) => e switch
    {
        UnitEnd.OnField => "On field",
        UnitEnd.Retreated => "Jumped out",
        UnitEnd.ForcedOut => "Pushed out",
        UnitEnd.LostNoBerth => "No berth",
        UnitEnd.LostWithCarrier => "Lost aboard",
        _ => e.ToString(),
    };

    /// <summary>A ship's name in the report: the name the feed used during the battle, so the two agree (film on #610: the feed's "Rake 2
    /// jumped out" was the report's "Rake 1"); a ship never seen gets its class and the next number after the ones that were seen.</summary>
    string NameOfRecord(UnitRecord u, TacticalResult r)
    {
        if (_names.TryGetValue(u.Id, out var n)) return n;
        var unseen = r.Units.Where(x => x.ClassName == u.ClassName && x.Side == u.Side && !_names.ContainsKey(x.Id)).Select(x => x.Id).OrderBy(x => x).ToList();
        int seen = _nameCount.GetValueOrDefault((u.Side, u.ClassName));
        return seen + unseen.Count > 1 ? $"{u.ClassName} {seen + unseen.IndexOf(u.Id) + 1}" : u.ClassName;
    }

    /// <summary>The camera's buttons, right edge (Admiral after Paul's first play: the camera must never depend on a gesture or a wheel).</summary>
    public readonly Dictionary<string, Button> CameraButtons = new();

    void BuildCameraButtons()
    {
        var panel = Ui.Hud(4, 4);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight);
        panel.GrowHorizontal = GrowDirection.Begin;
        panel.GrowVertical = GrowDirection.Both;
        panel.OffsetRight = -10;
        var box = Ui.VBox(4);
        panel.AddChild(box);
        Vector2 Mid() => GetViewportRect().Size / 2;
        void Add(string key, string text, Action act, string tip)
        {
            var b = Ui.Button(text, act, tip);
            b.CustomMinimumSize = new Vector2(44, 34);
            CameraButtons[key] = b;
            box.AddChild(b);
        }
        Add("in", "+", () => ZoomBy(0.7f, Mid()), "Zoom in (pinch, wheel, or =).");
        Add("out", "-", () => ZoomBy(1 / 0.7f, Mid()), "Zoom out (pinch, wheel, or -).");
        Add("left", "<", () => Turn(-1), $"Turn the view left ({TacticalLook.KeyLabel(Key.Q)}, or Option + two-finger scroll).");
        Add("right", ">", () => Turn(1), $"Turn the view right ({TacticalLook.KeyLabel(Key.E)}, or Option + two-finger scroll).");
        // words, not letters (Admiral, after the first-five film: "F" and "All" said nothing)
        Add("centre", "Centre", CentreKey, "Centre on the picked ships, or on your fleet (F).");
        Add("whole", "Whole field", ShowWholeField, "The whole field (H).");
        Add("fight", "Go to fight", GoToFight, "Go to the fight: centre on the latest exchange of fire you saw (G).");
        AddChild(panel);
    }
}
