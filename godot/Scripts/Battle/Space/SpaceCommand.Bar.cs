using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Lower middle: what the chosen ships can be told (70-the-battle-screen, B4). First what every ship can do, then what only this one can. Over it one line for the button under the pointer, with the numbers of this moment.
public partial class SpaceCommand
{
    /// <summary>One button. Works: how far it has come, 0 to 1, below 0: nothing is going on.</summary>
    readonly record struct Can(string Name, Key Key, string[] Icon, bool On = false, bool Not = false, float Works = -1, bool Own = false); // Own: only some ships have it
    Rules.FormationKind? _form; /* how several ships fly together when they are sent somewhere; null: as they stand */ bool _turns; // the next click says which way to look

    IEnumerable<Can> Orders()
    {
        var ships = _chosen.Select(i => _view.Ship(i)).Where(s => s != null).ToArray(); if (ships.Length == 0) { foreach (var c in LooseButtons()) yield return c; yield break; } bool moves = ships.Any(s => (s.State & 4) == 0), docked = ships.All(s => Docked(s.Id));
        yield return new("Stop", Key.X, SpaceIcons.Stop, Not: !moves || ships.All(s => OrderOf(s.Id) == null && s.Motion.Speed == 0));
        yield return new("Back up", Key.B, SpaceIcons.Back, On: _backing || ships.All(s => OrderOf(s.Id)?.Kind == Rules.SpaceOrderKind.Back), Not: !moves || docked);
        yield return new("Turn", Key.T, SpaceIcons.Turn, On: _turns, Not: docked);
        yield return AttackButton(ships); yield return new("Defensive", Key.V, BehaviourOf(ships[0]) switch { Rules.SpaceBehaviour.Aggressive => SpaceIcons.Aggressive, Rules.SpaceBehaviour.Passive => SpaceIcons.Passive, _ => SpaceIcons.Defensive });
        yield return QuietButton(ships); bool leaves = ships.All(s => Retreats(s.Id)); float counts = leaves ? ships.Max(s => Goes(s.Id) is { Counts: true } g ? g.Share(CountsFor) : 0) : -1; yield return new("Retreat", Key.R, SpaceIcons.Retreat, On: leaves, Not: ships.All(s => s.CannotLeave != null), Works: counts);
        if (ships.Length > 1) yield return new("Formation", Key.G, _form switch { Rules.FormationKind.Column => SpaceIcons.Column, Rules.FormationKind.Line => SpaceIcons.Line, _ => SpaceIcons.Formation }, On: _form != null, Not: !moves);
        foreach (var c in WingButtons()) yield return c; foreach (var c in Powers(ships)) yield return c;
    }

    /// <summary>For the check: where the line over the buttons stands.</summary>
    public Rect2 BarLine { get; private set; } const float HalfHigh = 20, HalvesWide = 484; // the two lines at the stop for a dying ship: from one to the next, and as wide as they usually are
    void WriteBar(SpacePane p)
    {
        if (Watching) { WritePaces(p); return; }
        const float Side1 = 52, Step = 56, Apart = 14; var all = Orders().ToArray(); float high = Wide.Y, x = MathF.Round(Wide.X / 2 - (all.Length * Step - 4 + (all.Any(c => c.Own) ? Apart : 0)) / 2), x0 = x, y = high - 70; string over = null, spoken = _overPanel && _orderBar.Box.HasPoint(Pointer) ? null : Spoken(); bool own = false; foreach (var c in all)
        {
            if (c.Own && !own) { own = true; x += Apart; } var box = new Rect2(x, y, Side1, Side1); bool hot = _overPanel && box.HasPoint(Pointer); if (hot) over = c.Name; else if (over == null && c.Name == spoken) over = c.Name; p.Fill(x, y, Side1, Side1, c.On ? new Color(0.106f, 0.192f, 0.286f, 0.8f) : new Color(0.035f, 0.043f, 0.067f, 0.62f)); if (c.Works >= 0) p.Picture(x, y, SpaceIcons.Dots(c.Works));
            p.Frame(box, c.On ? Ui.You : hot ? Look.Muted : Line1); p.Picture(x + 8, y + 6, SpaceIcons.Of(c.Icon, c.On ? "you" : "words"), 2, c.Not ? 0.4f : 1); p.Words(x + 48, y + 32, TacticalLook.KeyLabel(c.Key), c.Not ? Look.Dim : c.On ? Pulse1 : Look.Muted, right: true); p.Spots.Add(new(box, c.Name, 0)); x += Step;
        }
        if ((Pleads || AsksRest) && Rests) over = null; /* the battle has stopped by itself under a pointer that lay on a button: what counts now is said first, the button's own words when he stirs */ string[] halves = over == null && _side == null ? Halves() : [];
        _barSays = over != null ? over == spoken && _barOff != null ? _barOff : HelpWords(over) ?? BarWords(over) : _side is { } arc ? SideWords(arc) : halves.Length > 0 ? string.Join(' ', halves) : Pleads ? StuckSays() : ""; string late = over == "Retreat" ? Doomed() : ""; float to = x - 4, left = x0; BarLine = default; if (halves.Length > 0) { string[] press = AsksRest && !AsksBurnt ? ["Space", RestMeant ? TacticalLook.KeyLabel(Key.R) : ""] : [AsksRest && !RestMeant ? "" : TacticalLook.KeyLabel(Key.R), "Space"]; float keys = press.Max(k => SpacePane.Wide(k)) + 14, wide = keys + halves.Max(h => SpacePane.Wide(h)), from = Math.Min(x0, MathF.Round(Wide.X / 2 - HalvesWide / 2)); /* what to press for either: the buttons are pictures, and none of them is called Stay. The lines begin where they begin, however long they are: the numbers come a moment later */ float apart = AsksRest ? 30 : HalfHigh; /* room for a frame: these two are buttons */ BarLine = new Rect2(from, high - 100 - apart * (halves.Length - 1), wide, 18 + apart * (halves.Length - 1)); for (int k = 0; k < halves.Length; k++) { int head = halves[k].IndexOf(':') + 1; float line = BarLine.Position.Y + k * apart; if (AsksRest) { var frame = new Rect2(from - 10, line - 5, wide + 20, 27); p.Fill(frame.Position.X, frame.Position.Y, frame.Size.X, frame.Size.Y, new Color(0.035f, 0.043f, 0.067f, 0.62f)); p.Frame(frame, _overPanel && frame.HasPoint(Pointer) ? Look.Muted : Line1); p.Spots.Add(new(frame, k == 0 != AsksBurnt ? "go on" : "home", 0)); } p.Words(from + keys - 14, line, press[k], Look.Muted, right: true); p.Words(from + keys + p.Words(from + keys, line, halves[k][..head], Amber), line, halves[k][head..], Bright); } to = Math.Max(to, from + wide); left = Math.Min(left, from); }
        else if (_barSays != "") { int dot = _barSays.IndexOf('.') is >= 0 and var d ? d + 1 : _barSays.Length; float wide = SpacePane.Wide(_barSays) + (late == "" ? 0 : 10 + SpacePane.Wide(late)), from = Math.Min(x0, MathF.Round(Wide.X / 2 - wide / 2)), begins = from; from += p.Words(from, high - 100, _barSays[..dot], Bright); if (dot < _barSays.Length) from += p.Words(from, high - 100, _barSays[dot..], Look.Muted); if (late != "") p.Words(from + 10, high - 100, late, Amber); to = Math.Max(to, begins + wide); BarLine = new Rect2(begins, high - 100, wide, 18); if (late != "") _barSays += " " + late; }
        p.Box = new Rect2(x0 - 12, high - 78, x - 4 - x0 + 24, 78); if (AsksRest) p.Box = p.Box.Merge(BarLine.Grow(10)); p.Dark = new Rect2(left + 10, BarLine.HasArea() ? BarLine.Position.Y + 2 : high - 72, to - left - 10, 120); p.Fades = new Vector4(110, _barSays != "" ? 48 : 28, 110, 0);
    }

    /// <summary>What a button does, in one line: its name, then what comes of it now.</summary>
    string BarWords(string name)
    {
        if (_chosen.Count == 0) return WingWords(name); var s = _view.Ship(_chosen[0]); switch (name)
        {
            case "Stop": { float brakes = _chosen.Select(i => _view.Ship(i)).Max(q => q.Motion.Speed / (float)q.Class.Push * SpaceLog.Tenth); return brakes < 1 ? "Stop. It holds its place." : $"Stop. {(_chosen.Count > 1 ? "They stand" : "It stands")} in {Mathf.CeilToInt(brakes)} s, and {(_chosen.Count > 1 ? "hold their places" : "holds its place")}."; }
            case "Back up" when !_backing && _chosen.All(i => OrderOf(i)?.Kind == Rules.SpaceOrderKind.Back): return "Back up. It is on its way, stern first. Press again to say where to.";
            case "Back up": return $"Back up. Then tap where to, or press {TacticalLook.KeyLabel(Key.B)} again: straight away from whoever hurts it.";
            case "Turn": return "Turn. Then tap which way to look. It takes " + (_chosen.Count == 1 ? $"{s.Class.QuarterTicks * SpaceLog.Tenth:0} s for a quarter." : "a while.");
            case "Defensive" when _chosen.Select(i => BehaviourOf(_view.Ship(i))).Distinct().Count() > 1: return $"They differ: {string.Join(", ", _chosen.GroupBy(i => BehaviourOf(_view.Ship(i))).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}"))}. Click: all {NextBehaviour().ToString().ToLowerInvariant()}.";
            case "Defensive": return BehaviourOf(s) switch { Rules.SpaceBehaviour.Aggressive => "Aggressive. Attacks the nearest enemy it sees.", Rules.SpaceBehaviour.Passive => "Passive. Holds its fire until it is hit or you order an attack.", _ => "Defensive. Keeps its place and fires at all in reach." };
            case "Formation": return _form switch { Rules.FormationKind.Wedge => "Formation: wedge, the strongest ahead, carriers behind. The next move flies in it. Click: line.", Rules.FormationKind.Line => "Formation: line, side by side, bows ahead. Click: column.", Rules.FormationKind.Column => "Formation: column, one behind the other. Click: none.", _ => "Formation: none, each keeps its place to the others. Click: wedge." };
            case "Retreat": return OnLeave(); case "Attack": case "Quiet": case "Field": case "Hold beam": return PowerWords(name, s); case "Launch": case "Come home": case "Strike": return WingWords(name);
        }
        return name + ".";
    }
    /// <summary>The button a key was pressed for, as it stands now, for as long as its line stays: whoever plays with the keys reads the same words as the one whose pointer is on it (69-the-big-night, silent powers 4).</summary>
    string Spoken() => _real < _barUntil ? Orders().FirstOrDefault(c => c.Key == _barKey).Name : null; Key _barKey; string _barOff; /* the key switched it off: that, and not what it would do once more (QA-225) */ float _barUntil = -99; const float SpeaksFor = 2.5f; // seconds
    /// <summary>What it says when its key has just switched it off; null: its usual words say it.</summary>
    string OffWords(string name, int held) => name switch
    {
        "Quiet" => $"Quiet off. {(_chosen.Count == 1 ? "It fires" : "They fire")} at all in reach again.",
        "Hold beam" => held >= 0 ? $"Hold off. The beam lets the {_log.Ships[held].Class} go, the ship fights on." : "Hold off. The beam takes nobody.",
        "Strike" => _struckAt == _real ? _struckSays : "Strike off. The squadrons go on as before.", "Come home" => HomeWords(), "Turn" or "Back up" => $"{name}: no. {(_chosen.Count == 1 ? "It goes" : "They go")} on as before.", _ => null
    };
    /// <summary>A button is pressed, with the mouse or by its key.</summary>
    void Do(string name)
    {
        if (Watching) return; if (name == "Retreat" && AsksRest && Nobody) name = "home"; if (name is "Retreat" or "home" && AsksRest && JustStopped) return; /* on its way before the question stood there: a click into the open field would have sent everybody home (the critic) */ if (LooseAlone && name is not ("Launch" or "Come home" or "Strike")) { Refuse(name == "Retreat" ? $"They cannot jump: {TacticalLook.KeyLabel(Key.L)} sends them to a ship" : NoShip, Pointer); return; } var pressed = Orders().FirstOrDefault(c => c.Name == name || c.Key == Key.L && name is "Launch" or "Come home"); if (name is "Back up" or "Turn" && _chosen.Count > 0 && _chosen.All(Docked)) { Refuse(CannotFly, Pointer); return; } int held = name == "Hold beam" ? _chosen.Select(HoldsBy).FirstOrDefault(i => i >= 0, -1) : -1; if (name is not "Hold beam") _holds = false; if (name is not "Strike") _strikes = false; switch (name)
        {
            case "Attack": NextManner(); break; case "Formation": _form = _form switch { null => Rules.FormationKind.Wedge, Rules.FormationKind.Wedge => Rules.FormationKind.Line, Rules.FormationKind.Line => Rules.FormationKind.Column, _ => null }; break; case "Quiet": Hush(); break; case "Field": SwitchField(); break; case "Hold beam": Holds1(); break; case "Launch": case "Come home": LaunchOrHome(); break; case "Strike": Strike1(); break;
            case "Stop": _turns = false; Give(_chosen.Select(Rules.SpaceOrder.Stop).ToArray()); break;
            case "Back up": _turns = false; if (_backing || Pleads) BackAway(); else _backing = _chosen.Count > 0; break; // pressed twice, or while the battle stands for a dying ship: straight away from whoever hurts it (order 152)
            case "Turn": _backing = false; if (!TurnsFresh()) _turns = !_turns && _chosen.Count > 0; break;
            case "Defensive": Behave(); break;
            case "Retreat": _turns = false; Retreat(Input.IsKeyPressed(Key.Shift)); break; case "home": _turns = false; Choose(_rest1.Where(i => _view.Ship(i) != null)); Retreat(false); break; case "go on": if (!JustStopped && _host.Paused) TogglePause(); return;
        }
        _barUntil = -99; if (pressed.Name != null) (_barKey, _barUntil, _barOff) = (pressed.Key, _real + SpeaksFor, pressed.On && !Orders().Any(c => c.Key == pressed.Key && c.On) ? OffWords(pressed.Name, held) : null); // the next click that orders something ends it
    }
    /// <summary>For the checks: how a button of the bar stands.</summary>
    public string Says(string button) => button == "Defensive" ? $"{BehaviourOf(_view.Ship(_chosen[0]))}" : Orders().FirstOrDefault(c => c.Name == button) is { Name: not null } c ? c.Not ? "not now" : c.On ? "on" : "possible" : null;

    // ---------------------------------------------------------------- turning on the spot

    /// <summary>Where a ship comes to rest when it brakes now: there it turns.</summary>
    (long X, long Y) Stands(int ship)
    {
        var s = _view.Ship(ship); var m = s.Motion; double v = Math.Sqrt((double)m.VX * m.VX + (double)m.VY * m.VY); if (v < 1) return (m.Xmm, m.Ymm); double far = v * v / (2.0 * s.Class.Push) / 1000; return ((long)(m.Xmm + m.VX / v * far), (long)(m.Ymm + m.VY / v * far));
    }
    Rules.SpaceOrder Turned(int ship, Vector3 to) { var at = Stands(ship); return Rules.SpaceOrder.Move(ship, at) with { Facing = Facing(SpaceLog.Place(at.X, at.Y), to) }; }
}
