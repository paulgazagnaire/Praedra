using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Upper right: the enemy under the pointer, or the one the chosen ship attacks (70-the-battle-screen, B6): what it is good at and where it is weak in one line that is fixed for its class (data/design/space-class-words.csv), and in amber what is happening to it now.
public partial class SpaceCommand
{
    int _foeShown = -1;
    int FoeShown()
    {
        int on = _under >= 0 ? _under : _edgeOver; if (on >= 0 && !Yours(on) && _view.Ship(on) != null) return on; if (_overPanel && _fleet.At(Pointer) is { Name: "ship" } row && Target(row.Of) is >= 0 and int his) return his; return _chosen.Count > 0 ? Target(_chosen[0]) : -1;
        int Target(int ship) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null ? o.Target : -1;
    }
    public Rect2 FoeBox => _foe.Box; /// <summary>What stands in the pane of the enemy: his class, his line, what is happening to him.</summary>
    public string FoeSays { get; private set; } = ""; public string AboutClass(string name) => _screen.ClassWords.GetValueOrDefault(name, "?");

    void WriteFoe(SpacePane p)
    {
        var s = _view.Ship(_foeShown); var c = s.Class; float right = Wide.X - 40, wide = Math.Max(156, SpacePane.Wide(c.Name, 32)), x = right - wide; var icon = SpaceIcons.Class(c.Name, "enemy"); p.Picture(x - 14 - icon.GetWidth() * 2, 20, icon, 2, 1, true); p.Words(x, 12, c.Name, Bright, 32); if (HasStar(s.Id)) Star(p, x - 26 - icon.GetWidth() * 2, 26, Ui.Enemy);
        p.Bar(x, 52, wide, 4, s.Hull / (float)c.HullMilli, s.Hull < c.HullMilli * Weak1 ? Red : Look.Text); if (c.ShieldMilli > 0) p.Bar(x, 58, wide, 3, s.Shield / (float)c.ShieldMilli, s.WarmAt != 0 ? Ui.Enemy.Lerp(Look.Dim, 0.55f) : Ui.Enemy); string good = _screen.ClassWords.GetValueOrDefault(c.Name, ""), now = Now(s); float y = 72;
        float widest = wide; foreach (string line in Broken(good, 396)) { widest = Math.Max(widest, SpacePane.Wide(line)); p.Words(right, y, line, Look.Muted, right: true); y += High1; } if (now != null) { p.Words(right, y, now, Amber, right: true); y += High1; } FoeSays = $"{c.Name}. {good} {now}".Trim();
        p.Box = new Rect2(right - 400, 8, 408, 112); p.Dark = new Rect2(right - widest - 16, -10, widest + 76, y + 14); p.Fades = new Vector4(130, 0, 0, 50); // dark to the foot of the last line: a blast behind it is as white as the letters
    }
    const float High1 = 20;
    /// <summary>What is happening to an enemy at this moment, the gravest first.</summary>
    string Now(Rules.ShipView s)
    {
        if ((s.State & 4) != 0) return "Its engines are dead"; if (Special(s) is { } special) return special; if (Goes(s.Id) is { } going) return going.Words; if (s.WarmAt != 0 && s.Class.ShieldMilli > 0 && s.Systems[(int)Rules.SpaceSystem.ShieldGen] < Rules.SpaceDamage.Broken) return s.WarmAt < 0 ? "Its shield is cold" : $"Its shield is cold, warm in {(s.WarmAt - _view.Tick + 9) / 10} s"; /* rule: m7-space-battle §12.12 */ if (s.Class.ShieldMilli == 0 || s.Shield > 0) return s.Systems[(int)Rules.SpaceSystem.Engines] is > 0 and int e ? $"{e} of 4 engines out" : null; if (s.Systems[(int)Rules.SpaceSystem.ShieldGen] >= Rules.SpaceDamage.Broken) return "Its shield is gone for good";
        int last = _hits.GetValueOrDefault(s.Id)?.Select(h => h.Tick).DefaultIfEmpty(-999).Max() ?? -999, left = Pause - (_view.Tick - last); return left > Pause - 10 ? "Its shield is down" : left > 0 ? $"No shield for {(left + 9) / 10} s" : "Its shield comes back";
    }
    /// <summary>Words in lines no wider than that.</summary>
    internal static IEnumerable<string> Broken(string text, float wide)
    {
        string line = ""; foreach (string word in text.Split(' ')) { string more = line == "" ? word : line + " " + word; if (line != "" && SpacePane.Wide(more) > wide) { yield return line; line = word; } else line = more; } if (line != "") yield return line;
    }
}
