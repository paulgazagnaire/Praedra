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
    /// <summary>The room of that pane with its three lines, also while fewer stand there or none: the arrows of the player's ships lay on "It kills what has lost its shield" (the Admiral, 27 December).</summary>
    Rect2 FoeRoom => new(Wide.X - 440, 8, 432, 128);
    public Rect2 FoeBox => _foe.Box; /// <summary>For the check: what his words, his picture and his bars really cover.</summary>
    public Rect2 FoeWords => _foe.On ? _foeWords : default; Rect2 _foeWords; /// <summary>What stands in the pane of the enemy: his class, his line, what is happening to him.</summary>
    public string FoeSays { get; private set; } = ""; public string AboutClass(string name) => _screen.ClassWords.GetValueOrDefault(name, "?");

    void WriteFoe(SpacePane p)
    {
        var s = _view.Ship(_foeShown); var c = s.Class; float right = Wide.X - 40, wide = Math.Max(156, SpacePane.Wide(c.Name, 32)), x = right - wide; var icon = SpaceIcons.Class(c.Name, "enemy"); p.Picture(x - 14 - icon.GetWidth() * 2, 20, icon, 2, 1, true); p.Words(x, 12, c.Name, Bright, 32); if (HasStar(s.Id)) Star(p, x - 26 - icon.GetWidth() * 2, 26, Ui.Enemy); if (IsAbout(s.Id)) Star(p, x - (HasStar(s.Id) ? 39 : 26) - icon.GetWidth() * 2, 26, Ui.Enemy, About); if (MostHarm(s.Id)) Star(p, x - 28 - (HasStar(s.Id) ? 13 : 0) - (IsAbout(s.Id) ? 13 : 0) - icon.GetWidth() * 2, 25, Alarm, Skull);
        p.Bar(x, 52, wide, 4, s.Hull / (float)c.HullMilli, s.Hull < c.HullMilli * Weak1 ? Red : Look.Text); if (c.ShieldMilli > 0) p.Bar(x, 58, wide, 3, s.Shield / (float)c.ShieldMilli, s.WarmAt != 0 ? Ui.Enemy.Lerp(Look.Dim, 0.55f) : Ui.Enemy); string good = _screen.ClassWords.GetValueOrDefault(c.Name, ""), now = Now(s) ?? (LoneBreaker() == s.Id ? "The only one here that can break a shield" : null), most = WorstNow(s.Id); if (most != null) now = now == null ? most : SpacePane.Wide($"{most}. {now}") <= 396 ? $"{most}. {now}" : now; /* its shield fell, and "Hurts you most" went just when all of his were at it (the critic of 27 December) */ float y = 72;
        float widest = wide; foreach (string line in Broken(good, 396)) { widest = Math.Max(widest, SpacePane.Wide(line)); p.Words(right, y, line, Look.Muted, right: true); y += High1; } if (now != null) { p.Words(right, y, now, Amber, right: true); y += High1; } FoeSays = $"{c.Name}. {good} {now}".Trim();
        p.Box = FoeRoom; _foeWords = new Rect2(right - widest, 12, widest, y - 12 - (High1 - 16)); p.Dark = new Rect2(right - widest - 16, -10, widest + 76, y + 14); p.Fades = new Vector4(130, 0, 0, 50); // dark to the foot of the last line: a blast behind it is as white as the letters
    }
    const float High1 = 20;

    /// <summary>Of all the enemy has here the one ship whose guns break a shield, while two or more others are left that cannot: it decides the fight, and five Wasps make more noise (65-first-fight-without-fighters, C3).
    /// -1: there is none, or somebody he has not met yet may be another, or squadrons fly. rule: m7-space-battle §12.10</summary>
    int LoneBreaker()
    {
        if (Watching || Chased) return -1; var left = _log.Ships.Where(s => !Yours(s.Id) && !_away.Contains(s.Id) && !_log.Deaths.Any(d => d.Ship == s.Id)).ToArray(); if (left.Length < 3 || left.Any(s => !Met(s.Id) || !_view.Scene.Ships[s.Id].Squadrons.IsDefaultOrEmpty) || Own().All(s => s.Class.ShieldMilli == 0)) return -1;
        var those = left.Where(s => _view.Data[s.Class].Batteries.Any(b => !_view.Data.Weapon(b.Gun).Light)).ToArray(); return those.Length == 1 ? those[0].Id : -1;
    }
    string _sightStops = "", _sightOf = ""; // what the stop for an enemy in sight says, and which class it names
    /// <summary>The same under the clock, before the battle starts and when it stops for the first of them: "The Rake is in sight. None of the others can break a shield."</summary>
    string BreakerSays() => (_begun && (_sightStops == "" || _stopFor != _sightStops)) || LoneBreaker() is not (>= 0 and var one) ? "" : !_begun ? $"Only the {_log.Ships[one].Class} out there can break a shield." : _sightOf == _log.Ships[one].Class ? "None of the others can break a shield." : $"Of theirs only the {_log.Ships[one].Class} can break a shield.";
    /// <summary>For the check.</summary>
    public string BreakerSaid { get; private set; } = "";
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
