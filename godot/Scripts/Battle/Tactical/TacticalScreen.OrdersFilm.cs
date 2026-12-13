using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// The player's hands on film (Admiral, after #602: "I have never seen how it feels to COMMAND"). `-- --battle-script film-orders DIR`: you command
// the Hand against the computer admiral, fog on, 1x, and the script plays like a person: the mouse and keys go through the screen's own input,
// buttons are clicked where they are. Around each action it takes 4 pictures a second, from 1 s before to 2 s after, with the script's mouse
// drawn in (a screenshot has no cursor) and a line saying what the hands do; then one sheet per action. The log says, for each action, what the
// engine has afterwards and what the messages said. Pictures and facts only: no checks.
public partial class TacticalScreen
{
    Label _ofStamp, _ofHands;
    Control _ofCursor;
    bool _ofRec;
    double _ofNext, _ofStart;
    readonly List<(double T, string File)> _ofFrames = new();
    string _ofName = "";
    int _ofSaid;

    double Now => Time.GetTicksMsec() / 1000.0;

    async Task WaitSeconds(double s) { double end = Now + s; while (Now < end) await Frames(1); }

    /// <summary>The recorder: every frame, a picture once a quarter second has passed while an action is filmed.</summary>
    async Task OfRecorder(TacticalScript sc)
    {
        while (!_ofDone)
        {
            await Frames(1);
            if (!_ofRec || Now < _ofNext) continue;
            double t = Now - _ofStart - 1.0;
            _ofStamp.Text = $"{_ofName}   {(t < 0 ? "" : "+")}{t:0.00} s   battle {TacticalLook.Clock(_view.Tick)}";
            _ofCursor.QueueRedraw();
            await Frames(1);
            string file = $"{_ofName.Split('.')[0].PadLeft(2, '0')}-{_ofFrames.Count:00}.png";
            GetViewport().GetTexture().GetImage().SavePng(sc.Path(file));
            _ofFrames.Add((t, file));
            _ofNext += 0.25;
            if (_ofNext < Now) _ofNext = Now + 0.05; // a slow frame: take the next as soon as possible, never a burst
        }
    }
    bool _ofDone;

    /// <summary>One action: what is set up before (not filmed), then 1 s of pictures, the action with its hands line, 2 s more, the sheet.</summary>
    async Task Action(TacticalScript sc, string name, Func<Task> act, Func<string> after, Func<Task> setup = null)
    {
        if (_b.Phase != Phase.Running && !_paused) { sc.Log($"{name}: SKIPPED, the battle is over"); return; }
        if (setup != null) await setup();
        _ofName = name; _ofFrames.Clear(); _ofSaid = _said.Count; _ofClicks.Clear();
        _ofHands.Text = "";
        _ofStart = Now; _ofNext = Now; _ofRec = true;
        await WaitSeconds(1.0);
        await act();
        await WaitSeconds(2.0);
        _ofRec = false;
        _ofHands.Text = "";
        await Frames(2);
        string facts = after();
        var said = _said.Skip(_ofSaid).ToList();
        sc.Log($"ACTION {name}: {facts}");
        sc.Log($"   messages during it: {(said.Count == 0 ? "none" : string.Join(" | ", said))}");
        if (_ofClicks.Count > 0) sc.Log($"   panel clicks: {string.Join(" | ", _ofClicks)}");
        OfSheet(sc, name);
    }

    void OfSheet(TacticalScript sc, string name)
    {
        if (_ofFrames.Count == 0) return;
        var imgs = _ofFrames.Select(f => Image.LoadFromFile(sc.Path(f.File))).ToList();
        int w = imgs[0].GetWidth() / 2, h = imgs[0].GetHeight() / 2, gap = 6, cols = 4, rows = (imgs.Count + cols - 1) / cols;
        var sheet = Image.CreateEmpty(cols * w + (cols + 1) * gap, rows * h + (rows + 1) * gap, false, Image.Format.Rgb8);
        sheet.Fill(new Color(0.1f, 0.1f, 0.12f));
        for (int i = 0; i < imgs.Count; i++)
        {
            var im = imgs[i]; im.Convert(Image.Format.Rgb8); im.Resize(w, h, Image.Interpolation.Bilinear);
            sheet.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(gap + (i % cols) * (w + gap), gap + (i / cols) * (h + gap)));
        }
        string file = $"sheet-{name.Split('.')[0].PadLeft(2, '0')}-{new string(string.Concat(name.Split(' ').Skip(1).Take(4)).ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray())}.png";
        sheet.SavePng(sc.Path(file));
        sc.Log($"sheet {file} ({imgs.Count} pictures, {string.Join(" ", _ofFrames.Select(f => f.T.ToString("+0.00;-0.00")))})");
    }

    void Hands(string s) { _ofHands.Text = s; }

    /// <summary>The script's mouse, drawn: the screen's own cursor for what it points at (move, attack, defend, blocked), else an arrow; a ring while a button is held.</summary>
    void PaintScriptCursor(Control c)
    {
        var p = _scriptMouse;
        if (p.X < 0) return;
        var tex = TacticalLook.CursorTexture(TacticalLook.Current);
        if (_scriptButton != MouseButton.None)
        {
            var col = _scriptButton == MouseButton.Left ? new Color(1, 1, 1, 0.9f) : new Color(1, 0.85f, 0.3f, 0.95f);
            c.DrawArc(p, 18, 0, Mathf.Tau, 24, new Color(0, 0, 0, 0.8f), 5);
            c.DrawArc(p, 18, 0, Mathf.Tau, 24, col, 2.5f);
        }
        if (tex != null) { c.DrawTextureRect(tex, new Rect2(p - new Vector2(16, 16), new Vector2(32, 32)), false); return; }
        var arrow = new[] { p, p + new Vector2(0, 22), p + new Vector2(6, 16), p + new Vector2(10, 25), p + new Vector2(14, 23), p + new Vector2(10, 15), p + new Vector2(17, 15) };
        c.DrawColoredPolygon(arrow, Colors.White);
        c.DrawPolyline(arrow.Append(p).ToArray(), Colors.Black, 1.5f);
    }

    Vector2 MarkerOf(int id) => _draw.TryGetValue(id, out var d) && MarkerAt(d) is Vector2 m ? m : ScreenOf(Unit(id)?.Anchor ?? new Tile(0, 0));

    /// <summary>
    /// A panel button clicked like a person: press, about a tenth of a second, release. If the click did nothing the hands click again (a
    /// player would), up to four times; the log says how many clicks it took and whether the button pressed was still on the screen when the
    /// button was let go (the panel is built again while the battle runs). Returns the number of clicks, or 0 if none took.
    /// </summary>
    async Task<int> ClickButton(string startsWith, string hands, Func<bool> took = null, bool keepPaused = false)
    {
        for (int n = 1; n <= 4; n++)
        {
            await Frames(1);
            var b = PanelButton(startsWith);
            if (b == null) { Hands($"{hands} (no \"{startsWith}\" button)"); _ofClicks.Add($"{startsWith}: no button"); return 0; }
            var at = b.GetGlobalRect().GetCenter();
            bool wasOn = !b.Disabled;
            Hands(n == 1 ? hands : $"{hands} (click {n})");
            MoveMouse(at, Vector2.Zero); await WaitSeconds(n == 1 ? 0.3 : 0.15);
            // the hand rests on the button, then presses whatever button is there now (the panel may have been built again meanwhile)
            if (!IsInstanceValid(b) || b.IsQueuedForDeletion()) { _ofClicks.Add($"{startsWith}: the button under the mouse was replaced by a new one while the hand moved to it"); b = PanelButton(startsWith); if (b == null) return 0; }
            Mouse(MouseButton.Left, true, at); await WaitSeconds(0.1);
            bool same = IsInstanceValid(b) && !b.IsQueuedForDeletion();
            Mouse(MouseButton.Left, false, at); await WaitSeconds(0.3);
            bool ok = took != null ? took() : same;
            if (!_paused) { _ofRunClicks++; if (ok) _ofRunTaken++; }
            _ofClicks.Add($"{startsWith} click {n}: {(ok ? "TAKEN" : "did nothing")}{(same ? "" : " (the panel was built again between press and release)")}{(wasOn ? "" : " (button greyed)")}");
            if (ok) return n;
            if (!wasOn) return 0;
        }
        // four clicks lost: the hands pause the battle (Space), click once more, and play on, so the order's own feedback can still be judged
        // (keepPaused: the battle stays paused for the next step of the same order; pressing Space drops an armed Retreat or Hold beam)
        Hands(keepPaused ? $"{hands}: SPACE to pause, click" : $"{hands}: SPACE to pause, click, SPACE");
        if (!_paused) await PressKey(Godot.Key.Space);
        await WaitSeconds(0.3);
        var pb = PanelButton(startsWith);
        if (pb == null) { _ofClicks.Add($"{startsWith} paused: no button"); if (!keepPaused) await PressKey(Godot.Key.Space); return 0; }
        var pat = pb.GetGlobalRect().GetCenter();
        MoveMouse(pat, Vector2.Zero); await WaitSeconds(0.3);
        string before = $"button \"{pb.Text}\", armed {_retreatArmed}/{_holdArmed}, picked {string.Join(" ", _sel.Select(NameOf))}";
        Mouse(MouseButton.Left, true, pat); await WaitSeconds(0.1);
        Mouse(MouseButton.Left, false, pat); await WaitSeconds(0.3);
        bool pokNow = took != null && took();
        if (keepPaused) { _ofClicks.Add($"{startsWith} click while PAUSED ({before}): {(pokNow ? "TAKEN" : "did nothing")}, still paused"); return pokNow ? 5 : 0; }
        await WaitSeconds(0.4);
        await PressKey(Godot.Key.Space);
        await WaitSeconds(0.5); // the engine takes the order at its next step: judge it once the battle runs again
        bool pok = pokNow || (took != null ? took() : true);
        _ofClicks.Add($"{startsWith} click while PAUSED ({before}): {(pok ? "TAKEN" : "did nothing")}");
        return pok ? 5 : 0;
    }
    readonly List<string> _ofClicks = new();
    int _ofRunClicks, _ofRunTaken;

    async Task PlayOn(string hands) { if (!_paused) return; Hands(hands); await WaitSeconds(0.4); await PressKey(Godot.Key.Space); }

    async Task SlowClick(MouseButton btn, Vector2 at, string hands, bool shift = false)
    {
        Hands(hands);
        MoveMouse(at, Vector2.Zero); await WaitSeconds(0.35);
        if (shift) HoldKey(Godot.Key.Shift, true);
        Mouse(btn, true, at, shift); await WaitSeconds(0.12);
        Mouse(btn, false, at, shift); await Frames(2);
        if (shift) HoldKey(Godot.Key.Shift, false);
    }

    Tile FreeNear(Tile near)
    {
        var used = new HashSet<Tile>(_own.SelectMany(u => u.Tiles).Concat(_view.Enemies.SelectMany(u => u.Tiles)));
        var debris = new HashSet<Tile>(_view.KnownDebris);
        return _b.Field.Tiles.Where(t => !debris.Contains(t) && !used.Contains(t)).OrderBy(t => Field.Dist2(t, near)).ThenBy(t => t.South).ThenBy(t => t.X).First();
    }

    string Orders(IEnumerable<int> ids) => string.Join("; ", ids.Select(id => Own(id) is UnitView u
        ? $"{NameOf(id)} {u.Order}{(u.OrderTarget >= 0 ? " on " + NameOf(u.OrderTarget) : "")}{(u.Waypoints is { Count: > 0 } w ? " via " + string.Join(" ", w) : "")}{(u.Interdicting ? ", interdicting" : "")}{(u.Holding >= 0 ? ", holding " + NameOf(u.Holding) : "")}{(u.CountdownTicksLeft >= 0 ? $", jump {u.CountdownTicksLeft / 10 + 1} s" : "")}"
        : $"{NameOf(id)} gone"));

    public async Task ScriptOrdersFilm(TacticalScript sc)
    {
        await Frames(10);
        Directory.CreateDirectory(ProjectSettings.GlobalizePath(sc.OutDir));
        var layer = new CanvasLayer { Layer = 100 };
        AddChild(layer);
        Label Lab(int size, Color c, float bottom)
        {
            var l = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", c);
            l.AddThemeColorOverride("font_outline_color", Colors.Black);
            l.AddThemeConstantOverride("outline_size", 8);
            if (Ui.Operator != null) l.AddThemeFontOverride("font", Ui.Operator);
            l.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom);
            l.OffsetTop = bottom - 36; l.OffsetBottom = bottom; l.OffsetLeft = -520; l.OffsetRight = 520;
            layer.AddChild(l);
            return l;
        }
        _ofStamp = Lab(24, new Color(1, 0.92f, 0.55f), -8);
        _ofHands = Lab(26, Colors.White, -44);
        _ofCursor = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _ofCursor.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _ofCursor.Draw += () => PaintScriptCursor(_ofCursor);
        layer.AddChild(_ofCursor);
        _ = OfRecorder(sc);
        sc.Log($"orders film: you command the Hand, fog on, 1x; field {_b.D} tiles; play camera at {_distGoal:0} m");
        float play = _distGoal;
        var you = _you!.Value;
        int toward = _b.View(you).North ? 1 : -1;
        int Id(string cls, int n = 1) => _own.Where(u => u.ClassName == cls && Mine(u)).OrderBy(u => u.Id).Skip(n - 1).FirstOrDefault()?.Id ?? -1;
        int carrier = _view.Own.Where(u => u.Docked && u.Carrier >= 0).GroupBy(u => u.Carrier).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefault(-1);
        int edict = Id("Edict"), subpoena = Id("Subpoena"), m1 = Id("Mandate"), m2 = Id("Mandate", 2), d1 = Id("Decree"), d2 = Id("Decree", 2), writ = Id("Writ"), warrant = Id("Warrant");
        async Task Look(IEnumerable<int> ids) { var list = ids.Where(i => Unit(i) != null).ToList(); if (list.Count == 0) return; var c = list.Select(i => TacticalLook.World(Unit(i).Anchor)).Aggregate(Vector3.Zero, (a, b) => a + b) / list.Count; _pivotGoal = c; _distGoal = play; await WaitSeconds(0.8); }
        async Task LookAt(Tile t) { _pivotGoal = TacticalLook.World(t); _distGoal = play; await WaitSeconds(0.8); }

        // 1. pick one ship
        await Action(sc, "1. Pick one ship (left click)", async () => await SlowClick(MouseButton.Left, MarkerOf(m1), "LEFT CLICK on the Mandate's marker"),
            () => $"picked: {string.Join(", ", _sel.Select(NameOf))}", () => Look(new[] { m1 }));

        // 2. a group: a box over two neighbours (a box that holds no other ship), then Shift + click adds a third
        var ships = _own.Where(u => Mine(u) && !u.IsSquadron && u.Id != edict && u.Id != m1 && u.Id != m2).Select(u => u.Id).ToList();
        Rect2 BoxOf(int a, int b) { var r = new Rect2(MarkerOf(a), Vector2.Zero).Expand(MarkerOf(b)); return r.Grow(26); }
        bool Clean(int a, int b) { var r = BoxOf(a, b); return _own.Where(u => Mine(u) && u.Id != a && u.Id != b).All(u => !r.HasPoint(MarkerOf(u.Id))); }
        await Look(new[] { d1, d2, writ, warrant });
        var pair = ships.SelectMany(a => ships.Where(b => b > a).Select(b => (a, b))).Where(x => Clean(x.a, x.b))
            .OrderBy(x => (MarkerOf(x.a) - MarkerOf(x.b)).Length()).FirstOrDefault((a: -1, b: -1));
        int third = ships.Where(i => i != pair.a && i != pair.b).OrderBy(i => i == warrant ? 0 : 1).First();
        await Action(sc, "2. Pick a group (box, then Shift click)", async () =>
        {
            var r = pair.a >= 0 ? BoxOf(pair.a, pair.b) : BoxOf(d1, d2);
            Hands($"LEFT DRAG a box over the {NameOf(pair.a)} and the {NameOf(pair.b)}");
            MoveMouse(r.Position, Vector2.Zero); await WaitSeconds(0.25);
            Mouse(MouseButton.Left, true, r.Position);
            for (int i = 1; i <= 8; i++) { MoveMouse(r.Position.Lerp(r.End, i / 8f), r.Size / 8); await WaitSeconds(0.07); }
            Mouse(MouseButton.Left, false, r.End); await WaitSeconds(0.5);
            await SlowClick(MouseButton.Left, MarkerOf(third), $"SHIFT + LEFT CLICK on the {NameOf(third)} adds it", shift: true);
        }, () => $"picked: {string.Join(", ", _sel.Select(NameOf))}");

        // 3. a move with its path preview: hover, hold the right button (the ghosts show where each goes), release
        var group = _sel.ToList();
        var lead = Unit(group.FirstOrDefault(d1)) ?? Unit(d1);
        Tile dest = FreeNear(new Tile(lead.Anchor.X, lead.Anchor.Y + toward * 4));
        await Action(sc, "3. Move order with path preview (right click)", async () =>
        {
            var p = ScreenOf(dest);
            Hands("MOUSE over an empty hex ahead");
            MoveMouse(p, Vector2.Zero); await WaitSeconds(0.4);
            Hands("RIGHT BUTTON held: where each ship will go");
            Mouse(MouseButton.Right, true, p); MoveMouse(p + new Vector2(2, 0), new Vector2(2, 0)); await WaitSeconds(0.6);
            Mouse(MouseButton.Right, false, p + new Vector2(2, 0)); Hands("RIGHT BUTTON released: the move is given");
        }, () => Orders(group), () => Look(group));

        // 4. Shift + right click adds waypoints
        var wp1 = FreeNear(new Tile(dest.X + 3, dest.Y));
        var wp2 = FreeNear(new Tile(dest.X + 3, dest.Y + toward * 3));
        await Action(sc, "4. Shift waypoints (Shift + right click)", async () =>
        {
            await SlowClick(MouseButton.Right, ScreenOf(wp1), "SHIFT + RIGHT CLICK: waypoint 2", shift: true);
            await SlowClick(MouseButton.Right, ScreenOf(wp2), "SHIFT + RIGHT CLICK: waypoint 3", shift: true);
        }, () => Orders(group), () => LookAt(wp1));

        // 5. a right drag: the arrival facing
        var spot = FreeNear(new Tile((Unit(m2)?.Anchor.X ?? 0) - 2, (Unit(m2)?.Anchor.Y ?? 0) + toward * 3));
        await Action(sc, "5. Arrival facing (right drag)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(m2), "LEFT CLICK the second Mandate");
            var a = ScreenOf(spot); var b2 = ScreenOf(new Tile(spot.X - 2, spot.Y));
            Hands("RIGHT DRAG from the hex toward the facing you want");
            MoveMouse(a, Vector2.Zero); await WaitSeconds(0.2);
            Mouse(MouseButton.Right, true, a);
            for (int i = 1; i <= 8; i++) { MoveMouse(a.Lerp(b2, i / 8f), (b2 - a) / 8); await WaitSeconds(0.08); }
            await WaitSeconds(0.3);
            Mouse(MouseButton.Right, false, b2); Hands("RIGHT BUTTON released");
        }, () => Orders(new[] { m2 }), () => Look(new[] { m2 }));

        // the enemy must be in sight for an attack: the battle runs on (the camera follows the picked ships as a player's would)
        // 7. Launch: the carrier with squadrons aboard
        sc.Log($"the squadrons are aboard the {NameOf(carrier)}");
        int Out() => _own.Count(u => u.IsSquadron && u.Carrier == carrier);
        await Action(sc, "6. Launch squadrons (panel button)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(carrier), $"LEFT CLICK the {NameOf(carrier)}");
            await ClickButton("Launch", "LEFT CLICK Launch in the panel", () => Own(carrier)?.LaunchTicksLeft >= 0 || Out() > 0);
        }, () => Orders(new[] { carrier }) + $"; out: {Out()} squadrons", () => Look(new[] { carrier }));
        for (int i = 0; i < 600 && _view.Own.Any(u => u.Docked && u.Carrier == carrier); i++) await Frames(1);
        await WaitSeconds(1);

        // as a player would: every ship picked (the roster's ships, unfilmed) and sent toward the middle of the field
        var all = _own.Where(u => Mine(u) && !u.IsSquadron).Select(u => u.Id).ToList();
        var mid = FreeNear(new Tile(0, -toward * 2));
        await LookAt(mid);
        SelectIds(all); await WaitSeconds(0.5);
        await SlowClick(MouseButton.Right, ScreenOf(mid), "RIGHT CLICK: the whole fleet forward");
        await WaitSeconds(0.5);
        sc.Log($"the fleet goes forward ({_sel.Count} picked, to {mid}): {Orders(all)}; said: {string.Join(" | ", _said.Skip(Math.Max(0, _said.Count - 3)))}");
        sc.Log($"waiting for an enemy in sight (battle {TacticalLook.Clock(_view.Tick)})");
        for (int i = 0; i < 5400 && _view.Enemies.Count(e => !e.IsSquadron) == 0 && _b.Phase == Phase.Running; i++) await Frames(1);
        sc.Log($"enemy in sight at {TacticalLook.Clock(_view.Tick)}: {string.Join(", ", _view.Enemies.Select(e => NameOf(e.Id)))}");

        // 6. attack: the Decrees right click a seen enemy ship
        int target = _view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => Field.Dist2(e.Anchor, Unit(d1)?.Anchor ?? e.Anchor)).Select(e => e.Id).FirstOrDefault(-1);
        await Action(sc, "7. Attack order (right click an enemy)", async () =>
        {
            SelectIds(new[] { d1, d2 }); await Frames(2);
            Hands("(the two Decrees are picked)"); await WaitSeconds(0.3);
            if (target >= 0) await SlowClick(MouseButton.Right, MarkerOf(target), $"RIGHT CLICK on the enemy {NameOf(target)}");
        }, () => Orders(new[] { d1, d2 }), () => target >= 0 ? Look(new[] { d1, target }) : Task.CompletedTask);

        // 8. the wing defends a capital: click the wing, right click a Mandate (the shield cursor)
        var wing = _own.Where(u => u.IsSquadron && u.Carrier == carrier).Select(u => u.Id).ToList();
        int ward = carrier == m1 ? m2 : m1;
        await Action(sc, "8. Squadrons defend a capital (right click own ship)", async () =>
        {
            if (wing.Count > 0) await SlowClick(MouseButton.Left, MarkerOf(wing[0]), "LEFT CLICK a squadron: its whole wing");
            if (wing.Count > 0 && !_sel.Contains(wing[0]))
            {
                _ofClicks.Add("the click on a flying squadron missed: nothing picked");
                var row = _rosterRows.Values.FirstOrDefault(r => r.ids.Contains(wing[0])).row;
                if (row != null) await SlowClick(MouseButton.Left, row.GetGlobalRect().GetCenter(), "MISSED (it flies): LEFT CLICK the wing's row in the roster");
                _ofClicks.Add($"after the roster row: picked {string.Join(" ", _sel.Select(NameOf))}");
            }
            await SlowClick(MouseButton.Right, MarkerOf(ward), $"RIGHT CLICK on the {NameOf(ward)} (shield cursor): defend it");
        }, () => Orders(wing), () => Look(wing.Append(ward)));

        // 9. Recall
        await Action(sc, "9. Recall squadrons (panel button)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(carrier), $"LEFT CLICK the {NameOf(carrier)}");
            await ClickButton("Recall", "LEFT CLICK Recall in the panel", () => wing.Any(id => Own(id)?.Order == OrderKind.Recall));
        }, () => Orders(wing) + $"; {Orders(new[] { carrier })}", () => Look(new[] { carrier }));

        // 10. interdiction on: the Subpoena's switch
        await Action(sc, "10. Interdiction on (panel switch)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(subpoena), "LEFT CLICK the Subpoena");
            await ClickButton("Interdiction", "LEFT CLICK Interdiction: off -> on", () => Own(subpoena)?.Interdicting == true);
        }, () => $"picked: {string.Join(", ", _sel.Select(NameOf))}; " + Orders(new[] { subpoena }), () => Look(new[] { subpoena }));

        // 11. Hold beam: the Edict arms it, a right click on the nearest enemy ship in sight
        int held = _view.Enemies.Where(e => !e.IsSquadron).OrderBy(e => Field.Dist2(e.Anchor, Unit(edict)?.Anchor ?? e.Anchor)).Select(e => e.Id).FirstOrDefault(-1);
        await Action(sc, "11. Hold beam on a target (panel, then right click)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(edict), "LEFT CLICK the Edict");
            await ClickButton("Hold beam", "LEFT CLICK Hold beam in the panel", () => _holdArmed, keepPaused: true);
            if (held >= 0) await SlowClick(MouseButton.Right, MarkerOf(held), $"RIGHT CLICK on the enemy {NameOf(held)}");
            for (int k = 0; k < 2 && held >= 0 && _holdArmed && Unit(held) != null; k++)
            {
                _ofClicks.Add($"the aim at the {NameOf(held)} missed (it moves): still armed, aim again");
                await SlowClick(MouseButton.Right, MarkerOf(held), $"MISSED: RIGHT CLICK on the {NameOf(held)} again");
            }
            await PlayOn("SPACE: play");
        }, () => Orders(new[] { edict }) + (held >= 0 ? $" (target {NameOf(held)}, {Field.Steps(Unit(edict)?.Anchor ?? default, Unit(held)?.Anchor ?? default)} hexes)" : " (no enemy ship in sight)"), () => held >= 0 ? Look(new[] { edict, held }) : Look(new[] { edict }));

        int Alive(params int[] ids) => ids.FirstOrDefault(i => Own(i) != null && !Own(i).IsSquadron, ids[0]);
        warrant = Alive(warrant, writ, d2, d1, m2, m1, subpoena);
        writ = Alive(writ, m2, d2, m1, subpoena, warrant);
        // 12. an order the engine refuses: a move onto debris you know
        var rock = _view.KnownDebris.OrderBy(t => Field.Dist2(t, Unit(warrant)?.Anchor ?? t)).FirstOrDefault();
        await Action(sc, "12. A refused order (move onto known debris)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(warrant), $"LEFT CLICK the {NameOf(warrant)}");
            await SlowClick(MouseButton.Right, ScreenOf(rock), "RIGHT CLICK on a debris hex");
        }, () => Orders(new[] { warrant }), () => LookAt(rock));

        // 13. pause, order, unpause
        await Action(sc, "13. Pause, order, unpause (Space)", async () =>
        {
            Hands("SPACE: pause"); await PressKey(Godot.Key.Space); await WaitSeconds(0.5);
            await SlowClick(MouseButton.Left, MarkerOf(writ), "LEFT CLICK the Writ (paused)");
            var t = FreeNear(new Tile((Unit(writ)?.Anchor.X ?? 0) + 2, (Unit(writ)?.Anchor.Y ?? 0) + toward * 2));
            await SlowClick(MouseButton.Right, ScreenOf(t), "RIGHT CLICK a hex (paused)");
            await WaitSeconds(0.5);
            Hands("SPACE: play"); await PressKey(Godot.Key.Space);
        }, () => Orders(new[] { writ }) + $"; paused now {_paused}", () => Look(new[] { writ }));

        // the wing goes out again (unfilmed), so the carrier has squadrons to wait for at the edge
        if (_view.Own.Any(u => u.Docked && u.Carrier == carrier))
        {
            SelectIds(new[] { carrier }); await Frames(2);
            OrderLaunch(new[] { carrier });
            for (int i = 0; i < 900 && _view.Own.Any(u => u.Docked && u.Carrier == carrier); i++) await Frames(1);
            sc.Log($"the wing is out again: {_own.Count(u => u.IsSquadron && u.Carrier == carrier)} squadrons");
        }
        // 14. Retreat (two clicks), then Jump now (two clicks): the carrier, which waits for its wing
        await Action(sc, "14. Retreat (two clicks)", async () =>
        {
            await SlowClick(MouseButton.Left, MarkerOf(carrier), $"LEFT CLICK the {NameOf(carrier)}");
            await ClickButton("Retreat", "LEFT CLICK Retreat (first click arms it)", () => _retreatArmed, keepPaused: true);
            await WaitSeconds(0.3);
            // an armed Retreat survives a pause (Admiral, after #604)
            if (!_paused) { Hands("SPACE, SPACE: pause and play (Retreat stays armed)"); await PressKey(Godot.Key.Space); await WaitSeconds(0.6); await PressKey(Godot.Key.Space); await WaitSeconds(0.3); }
            _ofClicks.Add($"after pause and play: Retreat armed {_retreatArmed}");
            await ClickButton("Retreat", "LEFT CLICK Retreat again: it leaves", () => !_retreatArmed, keepPaused: true);
            await PlayOn("SPACE: play");
        }, () => Orders(new[] { carrier }), () => Look(new[] { carrier }));
        // Jump now is offered only while the carrier waits at the edge for its wing (Admiral, after #604). Set the stage, unfilmed: once the
        // carrier counts down at the edge, put its wing out, send it 6 tiles inward (the edge of the wait, §14.3), and call it home as the count ends, so the carrier waits
        for (int i = 0; i < 3600 && Own(carrier) is UnitView ce && ce.CountdownTicksLeft < 0 && !ce.WaitingForWing && _b.Phase == Phase.Running; i++) await Frames(1);
        if (Own(carrier) is UnitView ca && ca.CountdownTicksLeft >= 0 && ca.DockedSquadrons is { Count: > 0 })
        {
            OrderLaunch(new[] { carrier });
            for (int i = 0; i < 900 && _view.Own.Any(u => u.Docked && u.Carrier == carrier); i++) await Frames(1);
            var outWing = _view.Own.Where(u => u.IsSquadron && !u.Docked && u.Carrier == carrier).Select(u => u.Id).ToList();
            if (outWing.Count > 0 && Own(carrier) is UnitView cm)
            {
                int d = Field.Steps(cm.Anchor, new Tile(0, 0));
                double k = d <= 6 ? 0 : (d - 6) / (double)d;
                OrderMove(outWing, new Tile((int)Math.Round(cm.Anchor.X * k), (int)Math.Round(cm.Anchor.Y * k)), -1, false);
                for (int i = 0; i < 1800 && Own(carrier) is UnitView cc && cc.CountdownTicksLeft > 3 && _b.Phase == Phase.Running; i++) await Frames(1);
                OrderRecall(new[] { carrier });
            }
            sc.Log($"the wing went out at the edge and was called home: {outWing.Count} squadrons");
        }
        for (int i = 0; i < 3600 && Own(carrier) is UnitView cw && !cw.WaitingForWing && _b.Phase == Phase.Running; i++) await Frames(1);
        sc.Log($"the carrier waits for its wing at the edge: {Own(carrier)?.WaitingForWing} (battle {TacticalLook.Clock(_view.Tick)})");
        await Action(sc, "15. Jump now (second retreat, two clicks)", async () =>
        {
            await ClickButton("Jump now", "LEFT CLICK Jump now (arms it)", () => _retreatArmed, keepPaused: true);
            await WaitSeconds(0.2);
            await ClickButton("Jump now", "LEFT CLICK Jump now again", () => !_retreatArmed, keepPaused: true);
            await PlayOn("SPACE: play");
        }, () => Orders(new[] { carrier }), () => Look(new[] { carrier }));

        sc.Log($"PANEL CLICKS WHILE RUNNING: {_ofRunTaken} of {_ofRunClicks} taken; panel controls replaced {PanelRebuilds} times");
        _ofDone = true;
        await Frames(3);
        sc.Log($"end of the orders film at battle {TacticalLook.Clock(_view.Tick)}, phase {_b.Phase}");
        sc.Finish(GetTree());
    }
}
