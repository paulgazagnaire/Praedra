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
        var ships = _chosen.Select(i => _view.Ship(i)).Where(s => s != null).ToArray(); if (ships.Length == 0) yield break; bool moves = ships.Any(s => (s.State & 4) == 0);
        yield return new("Stop", Key.X, SpaceIcons.Stop, Not: !moves || ships.All(s => OrderOf(s.Id) == null && s.Motion.Speed == 0));
        yield return new("Back up", Key.B, SpaceIcons.Back, On: _backing || ships.All(s => OrderOf(s.Id)?.Kind == Rules.SpaceOrderKind.Back), Not: !moves);
        yield return new("Turn", Key.T, SpaceIcons.Turn, On: _turns);
        yield return AttackButton(ships); yield return new("Defensive", Key.V, BehaviourOf(ships[0]) switch { Rules.SpaceBehaviour.Aggressive => SpaceIcons.Aggressive, Rules.SpaceBehaviour.Passive => SpaceIcons.Passive, _ => SpaceIcons.Defensive });
        yield return QuietButton(ships); bool leaves = ships.All(s => Retreats(s.Id)); float counts = leaves ? ships.Max(s => Goes(s.Id) is { Counts: true } g ? g.Share(CountsFor) : 0) : -1; yield return new("Retreat", Key.R, SpaceIcons.Retreat, On: leaves, Not: ships.All(s => s.CannotLeave != null), Works: counts);
        if (ships.Length > 1) yield return new("Formation", Key.G, _form switch { Rules.FormationKind.Column => SpaceIcons.Column, Rules.FormationKind.Line => SpaceIcons.Line, _ => SpaceIcons.Formation }, On: _form != null, Not: !moves);
        foreach (var c in WingButtons()) yield return c; foreach (var c in Powers(ships)) yield return c;
    }

    /// <summary>For the check: where the line over the buttons stands.</summary>
    public Rect2 BarLine { get; private set; }
    void WriteBar(SpacePane p)
    {
        if (Watching) { WritePaces(p); return; }
        const float Side1 = 52, Step = 56, Apart = 14; var all = Orders().ToArray(); float high = Wide.Y, x = MathF.Round(Wide.X / 2 - (all.Length * Step - 4 + (all.Any(c => c.Own) ? Apart : 0)) / 2), x0 = x, y = high - 70; string over = null; bool own = false; foreach (var c in all)
        {
            if (c.Own && !own) { own = true; x += Apart; } var box = new Rect2(x, y, Side1, Side1); bool hot = _overPanel && box.HasPoint(Pointer); if (hot) over = c.Name; p.Fill(x, y, Side1, Side1, c.On ? new Color(0.106f, 0.192f, 0.286f, 0.8f) : new Color(0.035f, 0.043f, 0.067f, 0.62f)); if (c.Works >= 0) p.Picture(x, y, SpaceIcons.Dots(c.Works));
            p.Frame(box, c.On ? Ui.You : hot ? Look.Muted : Line1); p.Picture(x + 8, y + 6, SpaceIcons.Of(c.Icon, c.On ? "you" : "words"), 2, c.Not ? 0.4f : 1); p.Words(x + 48, y + 32, TacticalLook.KeyLabel(c.Key), c.Not ? Look.Dim : c.On ? Pulse1 : Look.Muted, right: true); p.Spots.Add(new(box, c.Name, 0)); x += Step;
        }
        _barSays = over != null ? BarWords(over) : _side is { } arc ? SideWords(arc) : ""; string late = over == "Retreat" ? Doomed() : ""; float to = x - 4; BarLine = default; if (_barSays != "") { int dot = _barSays.IndexOf('.') is >= 0 and var d ? d + 1 : _barSays.Length; float wide = SpacePane.Wide(_barSays) + (late == "" ? 0 : 10 + SpacePane.Wide(late)), from = Math.Min(x0, MathF.Round(Wide.X / 2 - wide / 2)), begins = from; from += p.Words(from, high - 100, _barSays[..dot], Bright); if (dot < _barSays.Length) from += p.Words(from, high - 100, _barSays[dot..], Look.Muted); if (late != "") p.Words(from + 10, high - 100, late, Amber); to = Math.Max(to, begins + wide); BarLine = new Rect2(begins, high - 100, wide, 18); if (late != "") _barSays += " " + late; }
        p.Box = new Rect2(x0 - 12, high - 78, x - 4 - x0 + 24, 78); p.Dark = new Rect2(x0 + 10, _barSays != "" ? high - 98 : high - 72, to - x0 - 10, 120); p.Fades = new Vector4(110, _barSays != "" ? 48 : 40, 110, 0);
    }

    /// <summary>What a button does, in one line: its name, then what comes of it now.</summary>
    string BarWords(string name)
    {
        var s = _view.Ship(_chosen[0]); switch (name)
        {
            case "Stop": { float brakes = _chosen.Select(i => _view.Ship(i)).Max(q => q.Motion.Speed / (float)q.Class.Push * SpaceLog.Tenth); return brakes < 1 ? "Stop. It holds its place." : $"Stop. {(_chosen.Count > 1 ? "They stand" : "It stands")} in {Mathf.CeilToInt(brakes)} s, and {(_chosen.Count > 1 ? "hold their places" : "holds its place")}."; }
            case "Back up": return "Back up. Then tap where to: stern first, the bow stays on the enemy.";
            case "Turn": return "Turn. Then tap which way to look. It takes " + (_chosen.Count == 1 ? $"{s.Class.QuarterTicks * SpaceLog.Tenth:0} s for a quarter." : "a while.");
            case "Defensive": return BehaviourOf(s) switch { Rules.SpaceBehaviour.Aggressive => "Aggressive. Attacks the nearest enemy it sees.", Rules.SpaceBehaviour.Passive => "Passive. Holds its fire until it is hit or you order an attack.", _ => "Defensive. Keeps its place and fires at all in reach." };
            case "Formation": return _form switch { Rules.FormationKind.Wedge => "Formation: wedge, the strongest ahead, carriers behind. The next move flies in it. Click: line.", Rules.FormationKind.Line => "Formation: line, side by side, bows ahead. Click: column.", Rules.FormationKind.Column => "Formation: column, one behind the other. Click: none.", _ => "Formation: none, each keeps its place to the others. Click: wedge." };
            case "Retreat": return OnLeave(); case "Attack": case "Quiet": case "Field": case "Hold beam": return PowerWords(name, s); case "Launch": case "Come home": case "Strike": return WingWords(name);
        }
        return name + ".";
    }
    /// <summary>A button is pressed, with the mouse or by its key.</summary>
    void Do(string name)
    {
        if (Watching) return; if (name is not "Hold beam") _holds = false; if (name is not "Strike") _strikes = false; switch (name)
        {
            case "Attack": NextManner(); break; case "Formation": _form = _form switch { null => Rules.FormationKind.Wedge, Rules.FormationKind.Wedge => Rules.FormationKind.Line, Rules.FormationKind.Line => Rules.FormationKind.Column, _ => null }; break; case "Quiet": Hush(); break; case "Field": SwitchField(); break; case "Hold beam": Holds1(); break; case "Launch": case "Come home": LaunchOrHome(); break; case "Strike": Strike1(); break;
            case "Stop": _turns = false; Give(_chosen.Select(Rules.SpaceOrder.Stop).ToArray()); break;
            case "Back up": _turns = false; _backing = !_backing && _chosen.Count > 0; break;
            case "Turn": _backing = false; _turns = !_turns && _chosen.Count > 0; break;
            case "Defensive": Behave(); break;
            case "Retreat": _turns = false; Retreat(Input.IsKeyPressed(Key.Shift)); break;
        }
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
