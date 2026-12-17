using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.TacticalBattle;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// What a newcomer needs in the first minute (Admiral, after the first-five film, #607): what he is here to do, where the enemy comes from,
// how long before his own edge closes, and an order given while paused that shows at once. The engine's view says who attacks and who
// defends, which side deploys where (both sides know 12 and 6 o'clock) and the closing clock; the screen decides nothing.
public partial class TacticalScreen
{
    VBoxContainer _fightBox;
    Label _objLine, _objClock;
    PanelContainer _objBanner;
    double _objShownAt = -1;

    /// <summary>The objective, a short title and one sentence (null when watching).</summary>
    (string Title, string Line)? Objective()
    {
        if (_you == null) return null;
        // the enemy breaking off changes the job: catch it before it jumps (rules lead #609)
        if (_breakOff is (Side bs, _) && !Blue(bs)) return ("They break off", $"{Cap(TacticalLook.SideName(bs))} is leaving: hit it before it jumps out.");
        if (_view.IsDefender) return ("You defend", "You defend. Hold your ground: the enemy must come to you.");
        if (_view.IsAttacker) return ("You attack", "You attack. The enemy holds the far side. Engage before your edge closes.");
        return ("Fight", "Destroy the enemy fleet or drive it off.");
    }

    /// <summary>Under the fight bar: the objective that stays, and the calm closing clock (the warning banner below takes over in its last minute).</summary>
    void BuildObjective()
    {
        _fightPanel.RemoveChild(_fightBar);
        _fightBox = Ui.VBox(2);
        _fightBox.MouseFilter = MouseFilterEnum.Ignore;
        _fightBox.AddChild(_fightBar);
        _objLine = Ui.Label("", null, Look.Text, 15, wrap: false);
        _objClock = Ui.Label("", null, Look.Soft, 14, wrap: false);
        foreach (var l in new[] { _objLine, _objClock })
        {
            l.HorizontalAlignment = HorizontalAlignment.Center;
            l.MouseFilter = MouseFilterEnum.Ignore;
            l.Visible = false;
            _fightBox.AddChild(l);
        }
        _fightPanel.AddChild(_fightBox);

        // the opening banner: the objective, big, mid-screen, for 5 s
        _objBanner = Ui.Hud(28, 18);
        _objBanner.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
        _objBanner.GrowHorizontal = GrowDirection.Both; _objBanner.GrowVertical = GrowDirection.Both;
        _objBanner.MouseFilter = MouseFilterEnum.Ignore;
        _objBanner.Visible = false;
        AddChild(_objBanner);
    }

    const double ObjBannerSeconds = 5, ObjBannerFade = 0.8;

    void ObjectiveProcess()
    {
        bool running = _view.Phase == Phase.Running && !_ended;
        var obj = Objective();
        if (obj is var (dTitle, dLine) && _view.Phase == Phase.Deployment)
        {
            // deploying: the objective line already, the banner comes with Begin battle
            if (_objLine.Text != dLine) _objLine.Text = dLine;
            _objLine.Visible = true; _objClock.Visible = false; _objBanner.Visible = false;
            return;
        }
        if (obj is not var (title, line) || !running)
        {
            _objLine.Visible = _objClock.Visible = false;
            _objBanner.Visible = false;
            return;
        }
        double now = Time.GetTicksMsec() / 1000.0;
        if (_objShownAt < 0)
        {
            _objShownAt = now;
            foreach (Node c in _objBanner.GetChildren()) { _objBanner.RemoveChild(c); c.QueueFree(); }
            var v = Ui.VBox(6);
            v.MouseFilter = MouseFilterEnum.Ignore;
            var t = Ui.Label(title, null, _view.IsDefender ? TacticalLook.YouLight : Ui.Warn, 34, wrap: false);
            var s = Ui.Label(line.Substring(line.IndexOf('.') + 1).Trim(), null, Look.Text, 20, wrap: false);
            foreach (var l in new[] { t, s }) { l.HorizontalAlignment = HorizontalAlignment.Center; l.MouseFilter = MouseFilterEnum.Ignore; v.AddChild(l); }
            _objBanner.AddChild(v);
            _objBanner.Visible = true;
        }
        double age = now - _objShownAt;
        _objBanner.Visible = age < ObjBannerSeconds + ObjBannerFade;
        _objBanner.Modulate = new Color(1, 1, 1, (float)Math.Clamp((ObjBannerSeconds + ObjBannerFade - age) / ObjBannerFade, 0, 1));

        if (_objLine.Text != line) _objLine.Text = line;
        _objLine.Visible = true;
        // the closing clock, calm, from the start (Admiral: not only as a late warning); the quiet clock restarts when your side fires
        int eyes = (int)_eyes, left = _view.TicksToClose[eyes];
        bool fire = SideCanFire(_eyes); // a side that cannot fire is not told to (Admiral on #630)
        bool hulked = _b.HulkStretch is (Side hs, _) && hs == _eyes; // the hulk warning says it ends in seconds: no clock beside it
        string clock = left < 0 || hulked ? "" : _view.ClosedRows[eyes] > 0 ? (fire ? "Your edge is closing: fire or advance." : "Your edge is closing: advance or retreat.")
            : fire ? $"Your edge starts closing in {Countdown(left)} unless your ships fire." : $"Your edge starts closing in {Countdown(left)}: advance or retreat.";
        if (_objClock.Text != clock) _objClock.Text = clock;
        _objClock.Visible = clock.Length > 0;
        _objClock.AddThemeColorOverride("font_color", left >= 0 && left <= BannerTicks ? Ui.Warn : Look.Soft);
    }

    /// <summary>Until the first enemy is seen: an arrow to the enemy's side of the field (both sides know who deploys at 12 and 6 o'clock).</summary>
    void PaintEnemySide(CanvasItem ci, Font font)
    {
        // running: until the first sighting; deploying (you defend): you saw them arrive, so the arrow says where
        bool deploying = _view.Phase == Phase.Deployment;
        if (_you == null || _ended || (!deploying && (_view.Phase != Phase.Running || _enemySeen.Count > 0))) return;
        int r = _b.Field.Radius;
        var tile = _view.North ? new Tile(0, r) : new Tile(0, -r);
        while (!_b.Field.In(tile) && r-- > 0) tile = _view.North ? new Tile(0, r) : new Tile(0, -r);
        var w = TacticalLook.World(tile);
        var screen = GetViewportRect().Size;
        // inside the field's clear part of the screen: below the fight bar and its lines, right of the roster, left of the camera buttons
        var view = new Rect2(new Vector2(250, 215), screen - new Vector2(250 + 110, 215 + 70));
        var centre = view.GetCenter();
        var p = _cam.IsPositionBehind(w) ? centre + (centre - _cam.UnprojectPosition(w)) * 4 : _cam.UnprojectPosition(w);
        // no clock words: the field's 12 and 6 o'clock are not the screen's top and bottom once the view turns (film-refused: "6 o'clock" at the top)
        string words = deploying ? "The enemy arrived here" : "The enemy comes from here";
        var col = TacticalLook.EnemyLight;
        Vector2 at = p, dir = (p - centre).Normalized();
        if (!view.HasPoint(p))
        {
            // walk from the centre toward the point to the edge of the view
            var step = (p - centre) / 128f;
            at = centre;
            for (int i = 0; i < 128 && view.HasPoint(at + step); i++) at += step;
        }
        float pulse = 0.65f + 0.35f * Mathf.Sin((float)Time.GetTicksMsec() / 1000f * 3f);
        var tip = at + dir * 22;
        var side = new Vector2(-dir.Y, dir.X) * 12;
        ci.DrawColoredPolygon(new[] { tip, at - dir * 6 + side, at - dir * 6 - side }, new Color(col, pulse));
        var size = font.GetStringSize(words, HorizontalAlignment.Left, -1, 18);
        var tAt = at - dir * 24 - new Vector2(size.X / 2, -6);
        tAt.X = Math.Clamp(tAt.X, 12, screen.X - size.X - 12);
        tAt.Y = Math.Clamp(tAt.Y, 215 + 18, screen.Y - 12);
        // never under the PAUSED word (first-five film: the two ran into each other at 12 o'clock)
        var paused = new Rect2(screen.X / 2 - 100, 205, 200, 56);
        if (_paused && new Rect2(tAt - new Vector2(0, 18), size).Intersects(paused)) tAt.Y = paused.End.Y + 20;
        Text(ci, font, tAt, words, col, 18);
    }

    // ---------------------------------------------------------------- orders given while paused show at once (Admiral, after #607)

    /// <summary>Orders given while paused, per unit: the words and what to draw (a goal tile or a target), until the engine takes them.</summary>
    readonly Dictionary<int, (string Words, Tile? Dest, int Target)> _ordered = new();
    readonly HashSet<long> _toldRefused = new();

    /// <summary>Called by Send while the battle is paused: the engine takes the order at its next step, so the screen shows it now; an order
    /// the engine would refuse is refused now, once.</summary>
    void OrderedWhilePaused(TacticalOrder o, long seq, string words)
    {
        if (_you is not Side y) return;
        string why = _b.WouldReject(y, o);
        if (why != null)
        {
            _toldRefused.Add(seq);
            PlayUi("ui-refused", -8);
            Feed($"Order refused ({words}): {TacticalLook.RejectWords(why)}.", TacticalLook.Danger);
            CursorNote($"Refused: {TacticalLook.RejectWords(why)}", TacticalLook.Danger);
            return;
        }
        switch (o)
        {
            case MoveOrder mo when mo.Waypoints.Count > 0:
                foreach (var (id, t) in _b.PreviewMove(y, mo.Units, mo.Waypoints[^1])) _ordered[id] = ($"move{(mo.Append ? ", added waypoint" : "")}", t, -1);
                break;
            case AttackOrder ao: foreach (int id in ao.Units) _ordered[id] = ($"attack {NameOf(ao.Target)}", null, ao.Target); break;
            case DefendOrder dfo: foreach (int id in dfo.Units) _ordered[id] = ($"defend {NameOf(dfo.Ship)}", null, dfo.Ship); break;
            case RetreatOrder: foreach (int id in o.Units) _ordered[id] = ("retreat to the edge", null, -1); break;
            case StopOrder: foreach (int id in o.Units) _ordered[id] = ("stop", null, -1); break;
            case HoldBeamOrder hb: _ordered[hb.Ship] = (hb.Target < 0 ? "let go" : $"Hold beam on {NameOf(hb.Target)}", null, hb.Target); break;
            case InterdictionOrder or SetBehaviourOrder: break; // the panel's own switch shows these
            default: foreach (int id in o.Units) _ordered[id] = (words, null, -1); break;
        }
        _viewDirty = true;
    }

    /// <summary>The panel's order line for a unit with an order waiting for play.</summary>
    string OrderedWords(UnitView u) => _ordered.TryGetValue(u.Id, out var o) ? $"Ordered: {o.Words} (starts when you play)." : null;

    /// <summary>On the field: a goal hex and a line from the ship for a move, a line to the target for an attack or a defend.</summary>
    void DrawOrdered()
    {
        if (_ordered.Count == 0) return;
        foreach (var (id, o) in _ordered.OrderBy(k => k.Key))
        {
            if (!_draw.TryGetValue(id, out var d)) continue;
            if (o.Dest is Tile t)
            {
                var c = TacticalLook.World(t);
                TacticalLook.TileOutline(_over, c, new Color(TacticalLook.YouLight, 0.95f), 0.86f, 8f);
                TacticalLook.TileOutline(_over, c, new Color(TacticalLook.YouLight, 0.6f), 0.4f, 8f);
                _over.SurfaceSetColor(new Color(TacticalLook.YouLight, 0.7f));
                _over.SurfaceAddVertex(d.Shown with { Y = 8 }); _over.SurfaceAddVertex(c with { Y = 8 });
            }
            else if (o.Target >= 0 && TargetPoint(o.Target) is Vector3 tp)
            {
                _over.SurfaceSetColor(new Color(IsYours(o.Target) ? TacticalLook.YouLight : TacticalLook.Danger, 0.85f));
                _over.SurfaceAddVertex(d.Shown with { Y = 8 }); _over.SurfaceAddVertex(tp with { Y = 8 });
            }
        }
    }

    // ------------------------------------------------------------------ keys (item 3)

    PanelContainer _keys;
    string _keysText = "";
    internal const string KeysSeenFile = "user://battle-keys-seen";

    /// <summary>The help: one small panel at the right, left of the camera buttons and under the fight bar, never over mid-field; grouped, the
    /// keys a MacBook has, one name per key (Admiral, #607 review: half the size of the first one). Shown by itself once, on the first battle
    /// ever, after the objective banner; that one goes on the first click or key, or after KeysAutoSeconds.</summary>
    void BuildKeys()
    {
        var groups = new (string Title, (string Key, string Does)[] Rows)[]
        {
            ("CAMERA", new[]
            {
                (TacticalLook.SlideKeys, "slide"),
                (TacticalLook.TurnKeys, "turn"),
                ("Pinch", "zoom"),
                ("F / G / H", "centre / fight / whole field"),
            }),
            ("SELECT", new[]
            {
                ("Click", "pick"),
                ("Shift + click", "add to the pick"),
                ("Drag", "box pick"),
                ("Double click", "the whole class"),
                ("Command + 1-9", "keep a group"),
            }),
            ("ORDERS", new[]
            {
                ("Two-finger click", "move, or attack"),
                ("Shift + two-finger", "add a waypoint"),
                ("Option + two-finger", "set the facing"),
                ("X", "stop"),
                ("Space", "pause: orders still work"),
                ("Hold R", "gun reach"),
            }),
            ("SPECIALS", new[]
            {
                ("Ship panel", "Retreat, Hold beam, Launch"),
                ("Esc", "cancel"),
            }),
        };
        var panel = _keys = Ui.Hud(12, 8);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight);
        panel.GrowHorizontal = GrowDirection.Begin;
        panel.OffsetRight = -140; // left of the camera buttons
        panel.OffsetTop = 200;    // under the fight bar and the objective
        var v = Ui.VBox(4);
        var head = Ui.HBox(8);
        var title = Ui.Label("Keys", null, Look.Text, 16, wrap: false);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        head.AddChild(Ui.Button("Close", () => _keys.Visible = false, "Hide this help. The ? button at the top brings it back."));
        v.AddChild(head);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 0);
        var lines = new List<string>();
        bool first = true;
        foreach (var (t, rows) in groups)
        {
            if (!first) { grid.AddChild(Ui.Space(5)); grid.AddChild(Ui.Space(5)); }
            first = false;
            grid.AddChild(Ui.Label(t, null, Look.Muted, 14, wrap: false));
            grid.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore });
            foreach (var (k, d) in rows)
            {
                grid.AddChild(Ui.Label(k, null, Look.Text, 14, wrap: false));
                grid.AddChild(Ui.Label(d, null, Look.Soft, 14, wrap: false));
                lines.Add($"{k} {d}");
            }
        }
        v.AddChild(grid);
        _keysText = string.Join("\n", lines);
        panel.AddChild(v);
        panel.Visible = false;
        _keysFirstTime = Script == null && !FileAccess.FileExists(KeysSeenFile); // the old scripts click by place: they never had the help open
        if (_keysFirstTime) using (var f = FileAccess.Open(KeysSeenFile, FileAccess.ModeFlags.Write)) f?.StoreString("seen");
        AddChild(panel);
    }

    const double KeysAutoSeconds = 12;
    bool _keysFirstTime, _keysAuto;
    double _keysAutoAt;

    /// <summary>Every frame: the first battle's help comes up after the objective banner (never while deploying), and goes after 12 s.</summary>
    void KeysProcess()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_keysAuto && (!_keys.Visible || now - _keysAutoAt >= KeysAutoSeconds)) { _keysAuto = false; _keys.Visible = false; }
        if (!_keysFirstTime) return;
        bool bannerDone = (_objShownAt >= 0 && !_objBanner.Visible) || (_view.Phase == Phase.Running && Objective() == null);
        if (!bannerDone) return;
        _keysFirstTime = false;
        _keys.Visible = true;
        _keysAuto = true; _keysAutoAt = now;
    }

    /// <summary>The help that came up by itself goes on the first click or key (it stays when the ? button opened it).</summary>
    public override void _Input(InputEvent e)
    {
        if (EndingSkip(e)) return;
        if (!_keysAuto || !_keys.Visible) return;
        if (e is InputEventMouseButton { Pressed: true } || e is InputEventKey { Pressed: true, Echo: false })
        {
            _keysAuto = false;
            _keys.Visible = false;
        }
    }

}
