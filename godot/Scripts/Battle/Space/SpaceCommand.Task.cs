using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A fight with a task: what it is about stands in the corner at the start, how it stands under the clock, and what became of it on the card. Four kinds of words: a convoy or a ship that has to get
/// away, a raid that has to get home, a place that is to be held. rule: m7-space-battle §31.7 to §31.9
/// </summary>
public sealed partial class SpaceCommand
{
    Rules.SpaceTask Duty => _view.Scene.Task; bool OnGuard => Duty.Side == Side; Rules.SpaceTaskKind? DutyIs => Duty?.Kind;
    static string Clocked(float seconds) { int s = (int)MathF.Ceiling(seconds); return $"{s / 60}:{s % 60:00}"; }
    static string Lowered(string s) => s == "" ? s : char.ToLowerInvariant(s[0]) + s[1..];
    /// <summary>The ships it is about, as a part of a sentence: "the Bond and the Bond II".</summary>
    string Them => Lowered(Listed(Duty.Ships)); bool One => Duty.Ships.Length == 1;
    /// <summary>Two troop ships and more are a convoy; one alone, and anybody else, has a name: "Get the Bond out" stood on the page of White Lie, and in the battle nobody spoke of a Bond any more, only of a convoy (the critic of build 33).</summary>
    bool IsConvoy => !One && Duty.Ships.All(i => _view.Data[_log.Ships[i].Class] is { Small: true, Troops: > 0 });
    bool Lost(int ship) => _log.Deaths.Any(d => d.Ship == ship);
    /// <summary>The place it is about, with its article: "the Tabularium".</summary>
    string Place1 => $"the {Duty.Place?.Name}"; /// <summary>The same place in a sentence. "Take the Roll Call" told nobody that it is a wreck, and only the page said whose (the critic of The Roll Call).</summary>
    string Place2 => _called != null && !OnGuard && !Watching ? "the wreck" : Place1;
    /// <summary>How long one has to stand there: "60 s", "4 minutes", "2 min 15 s".</summary>
    string HoldsFor { get { int s = Duty.Ready / 10; return s < 120 ? $"{s} s" : s % 60 == 0 ? $"{s / 60} minutes" : Long(s); } }

    // ---------------------------------------------------------------- the corner

    string TaskAim() => DutyIs switch { Rules.SpaceTaskKind.Raid => RaidAim(), Rules.SpaceTaskKind.Hold => HoldAim(), _ => EscortAim() };

    /// <summary>"Keep the Bond and the Bond II alive until they can jump." With a field in the fight that is what it is about.</summary>
    string EscortAim()
    {
        string they = One ? "it" : "they", them = One ? "it" : "them"; if (Watching) return $"{Listed(Duty.Ships)}: one Admiral guards {them}, one hunts.";
        if (OnGuard) return _view.Trapped != null ? $"Get {Them} out of here. An enemy field holds {them}: find the ship that makes it and destroy it." : $"Keep {Them}{(One && Engined ? " and its engines" : "")} alive until {they} can jump.{(AllOrNone ? $" {Everyone} must get away." : "")}";
        if (AllOrNone && Jailer == null) return $"Stop {Them} before {they} jump: destroy one of them and you have won.";
    }
    /// <summary>Every one of them has to get away: one lost and it is over. rule: m7-space-battle §31.7 (`escort all`)</summary>
    bool AllOrNone => Duty.All && !One; string Everyone => Duty.Ships.Length == 2 ? "Both" : "All of them";
    /// <summary>The player's ship whose field keeps them here.</summary>
    Rules.ShipView Jailer => Watching ? null : _view.Ships.FirstOrDefault(s => s.Side == Side && s.Class.HasField && !ShotOut(s) && SwitchOf(s) != Rules.FieldSwitch.Off /* by itself it holds as soon as they could jump. rule: m7-space-battle §21.2 */);
    /// <summary>His own ship that could hold them and is told not to.</summary>
    Rules.ShipView Opener => Watching || Jailer != null ? null : _view.Ships.FirstOrDefault(s => s.Side == Side && s.Class.HasField && !ShotOut(s));

    string RaidAim() => Watching ? $"{Listed(Duty.Ships)}: one Admiral raids, one guards {(One ? "it" : "them")}." : OnGuard ? $"Keep {Them} alive. If {(One ? "it burns" : "they burn")}, let fewer than {Share} of them get home." : $"Burn {Them}, then get home with at least {Share} of your fleet.";
    string Share => Duty.Home == 50 ? "half" : $"{Duty.Home}%";

    string HoldAim() => Watching ? $"One Admiral wants {Place1}, one guards it." : OnGuard ? $"Keep them away from {Place1}. It is lost when {Takers} has stood there for {HoldsFor}.{Alone}" : _called != null ? $"Your dead are in the wreck marked {Duty.Place?.Name}. {Capital(Takers)} has to stand there for {HoldsFor}.{Alone}" : $"Take {Place1}: {Takers} has to stand there for {HoldsFor}.{Alone}";
    /// <summary>With more than one that could: the clock does not go on from one ship to the next (QA-234). rule: m7-space-battle §31.9</summary>
    string Alone => _log.Ships.Count(s => _view.Data[s.Class] is { Small: false } c && c.Side != Duty.Side) > 1 ? !Duty.OneCount ? " Each has its own clock." : _called != null ? " The names are read to one of them, to the flagship when it is there. If that one is lost or leaves, they begin again." : " One counts at a time, the flagship if it is there. When that one goes, the count begins again." : "";
    /// <summary>Who counts there: "the Ark or a Mender", and with more than two classes "one of their big ships". Small ships take no place.</summary>
    string Takers { get { var all = _log.Ships.Where((s, i) => _view.Data[s.Class] is { Small: false } c && c.Side != Duty.Side && (OnGuard || Watching || !Gone2(i) && (i == _view.TaskHeld.Ship || (_view.Ship(i)?.State & 4) is null or 0) /* its engines are shot out: it gets nowhere any more */) /* "Bring your Shiv, Grudge, Jubilee, Hauler or Rake" stood there when three of them were lost */).GroupBy(s => s.Class).OrderByDescending(g => g.First().Length).Select(g => g.Count() == 1 ? $"the {g.Key}" : $"{("AEIOU".Contains(g.Key[0]) ? "an" : "a")} {g.Key}").ToArray(); if (!OnGuard && !Watching && all.Length > 2) { var mine = all.Select(a => a[(a.IndexOf(' ') + 1)..]).ToArray(); return $"your {string.Join(", ", mine[..^1])} or {mine[^1]}"; } /* by name: which ones are big is written nowhere, and a Dodger that stands there takes nothing (the critic of The Roll Call) */ return all.Length > 2 ? $"one of {(OnGuard ? "their" : "your")} big ships" : all.Length < 2 ? string.Concat(all) : string.Join(", ", all[..^1]) + " or " + all[^1]; } }

    /// <summary>Destroyed, or jumped out: it takes no place any more.</summary>
    bool Gone2(int ship) => Lost(ship) || _log.Lefts.Any(l => l.Ship == ship);

    // ---------------------------------------------------------------- the dock

    /// <summary>What the raiders came for, where they know it to be: its outline is brighter than that of others out of sight. rule: m7-space-battle §31.8, "The dock is known"</summary>
    bool CameFor(Rules.MarkView m) => !Watching && DutyIs == Rules.SpaceTaskKind.Raid && !OnGuard && Duty.Ships.Contains(m.Id);
    /// <summary>Nobody has seen it there yet, but that it lies there was known before the battle: until it is in sight this place keeps its words, and has an arrow at the edge when the picture does not show it.</summary>
    bool InDock(Rules.MarkView m) => CameFor(m) && m.Tick == 0;

    // ---------------------------------------------------------------- under the clock

    /// <summary>What stands under the clock. Empty when there is nothing to say any more.</summary>
    public string TaskSays => TaskLine().Text;

    /// <summary>
    /// They are big ships: long before such a hull breaks its engines can be shot out, and then it is stopped for good and the battle is over. The Stones lead shot at a Mandate's hull for three minutes before anything said the word (order 224). A Bond is gone before its engines are. rule: m7-space-battle §31.7
    /// </summary>
    bool Engined => Duty.Ships.All(i => _view.Data[_log.Ships[i].Class] is { Small: false });
    /// <summary>", from 0:46 on": since when the last one was there, while he fought the others. Not when the guard can stop the count: then it was no whole stretch.</summary>
    string EnginesLeft => One && _log.Engines.Where(e => e.Ship == Duty.Ships[0]).Select(e => e.Hits).DefaultIfEmpty(0).Max() is > 0 and var hits ? $", {Math.Max(0, Rules.Flight.EnginesOut - hits)} of {Rules.Flight.EnginesOut} engines left" : "";
    /// <summary>"your Wasps": who of his can shoot at engines at all. Only CIWS aims at them (§12.10); "shoot out its engines from behind" sent the Rakes round, and whoever does that wins 46 instead of 59 of 96 (its critic). Nothing: he has nobody left for it.</summary>
    string Hounds => HoundsOf(_ => true);
    /// <summary>And whom of them he has not sent yet: the line told him from the first second to the last to do what he had done (Out of the Dust, 3:29, the Space lead's critic). Nothing: they are all on their way.</summary>
    string Unsent => HoundsOf(s => !Duty.Ships.Any(f => GoesAt(s.Id, f)));
    /// <summary>What has to be stopped is itself a big ship with guns: then it is a matter for everybody. "Send your Wasps at its engines" stood there alone, and whoever does only that wins 0 of 24 in Out of the Dust; everybody at the Mandate with one tap before the start 34 of 48 (its critic, 29 December). For a transport nobody has counted it: there the old words stay (the Screen lead).</summary>
    bool AllAtIt => Duty.Ships.All(i => _view.Data[_log.Ships[i].Class] is { Small: false, Batteries.IsDefaultOrEmpty: false });
    /// <summary>One of his big ships that can shoot and fly has not been sent yet. Whoever has to come home himself is not missed: a tap for all leaves him out too (order 230).</summary>
    bool BigUnsent => AllAtIt && _view.Ships.Any(s => s.Side == Side && s.Class is { Small: false, Fighter: null } && s is { Armed: true, ComesHome: false } && s.CannotLeave != "engines" && !Retreats(s.Id) && !Duty.Ships.Any(f => GoesAt(s.Id, f)));
    string HoundsOf(Func<Rules.ShipView, bool> which) => _view.Ships.Where(s => s.Side == Side && s.Class is { Small: true, Troops: 0, Batteries.IsDefaultOrEmpty: false } && which(s)).Select(s => s.Class.Name).ToArray() is { Length: > 0 } all ? all.Distinct().Count() > 1 ? "your small ships" : $"your {all[0]}{(all.Length > 1 ? "s" : "")}" : null;

    (string Text, Color Ink) TaskLine() => Over && _card is not { Visible: true } && Stuck(_view.Result) is { Length: > 0 } stuck ? ($"{(OnGuard && !Watching && stuck.Length == 1 ? $"Your {_log.Ships[stuck[0]].Class}" : Listed(stuck))} cannot jump any more", _view.Result.Winner == 0 && Watching || _view.Result.Winner == Side && !Watching ? Ui.You : Orange) /* the best second of the fight, and it was a small line in the corner (its critic) */ : Duty == null || Over ? ("", Bright) : DutyIs switch { Rules.SpaceTaskKind.Raid => RaidSays(), Rules.SpaceTaskKind.Hold => HoldSays(), _ => EscortSays() };
    {
        bool own = OnGuard || Watching; float left = FirstJump - _clock; string who = IsConvoy ? own ? "The convoy" : "Their convoy" : OnGuard ? $"Your {_log.Ships[Duty.Ships[0]].Class}" : Listed(Duty.Ships);
        if (!own && Jailer is { } j) return ($"Your {j.Class.Name} holds {(IsConvoy ? "their convoy" : Them)} here", Bright); if (OnGuard && _view.Trapped != null) return ("", Bright); // the line above says who keeps him here
        if (!own && Opener is { } shut) return ($"{who} can jump {(left > 0 ? $"in {Clocked(left)}" : "now")}: your {shut.Class.Name}'s field is off", left > 0 ? Amber : Ui.Enemy); string engines = !Engined ? "" : EnginesLeft is { Length: > 0 } some ? some + (own || Hounds != null ? "" : $": destroy {(One ? "it" : "them")}") : own ? "" : Hounds == null ? $": destroy {(One ? "it" : "them")}" : BigUnsent ? $": send all your ships at {(One ? "it" : "them")}" : Unsent is { } go ? $": send {go} at {(One ? "its" : "their")} engines" : "";
        if (OnGuard && !Watching) { var (text, ink) = BringsHome(who); return engines == "" || text == "" || text.Contains("press R") || text.Contains("cannot jump") ? (text, ink) : (text + engines, Amber); } // what the key brings stands alone: it is what he has to do now
        return left > 0 ? ($"{who} can jump in {Clocked(left)}{engines}", Bright) : (left > -6 || !IsConvoy ? $"{who} can jump now{engines}" : "", own ? Amber : Ui.Enemy);
    }

    /// <summary>So many percent of what the raiders came with are not destroyed: both sides can count the wrecks.</summary>
    int Raiders
    {
        get { long all = 0, left = 0; for (int i = 0; i < _view.Scene.Ships.Length; i++) if (_view.Data[_view.Scene.Ships[i].Class] is var c && c.Side != Duty.Side) { all += c.Cost; if (!Lost(i)) left += c.Cost; } return (int)(left * 100 / Math.Max(1, all)); }
    }
    bool Burnt => Duty.Ships.All(Lost);
    (string Text, Color Ink) TaskLine() => Over && _card is not { Visible: true } && Stuck(_view.Result) is { Length: > 0 } stuck ? ($"{(OnGuard && !Watching && stuck.Length == 1 ? $"Your {_log.Ships[stuck[0]].Class}" : Listed(stuck))} cannot jump any more", _view.Result.Winner == 0 && Watching || _view.Result.Winner == Side && !Watching ? Ui.You : Orange) /* the best second of the fight, and it was a small line in the corner (its critic) */ : Duty == null || Over ? ("", Bright) : DutyIs switch { Rules.SpaceTaskKind.Raid => RaidSays(), Rules.SpaceTaskKind.Hold => HoldSays(), _ => EscortSays() };
    {
        if (AsksBurnt) return ("", Bright); /* the question above says it */ int left = Raiders; bool enough = left >= Duty.Home; string count = $"{left}% of {(OnGuard || Watching ? "them" : "your fleet")} left, {Duty.Home}% must get home";
        if (!enough) return OnGuard || Watching ? ("They have lost too many: the raid has failed", OnGuard ? Ui.You : Bright) : ("Too few of you are left to go home: now only beating them all wins", Orange);
        if (!Burnt) return Watching ? ("", Bright) : OnGuard ? ($"Keep {Them} alive", Bright) : (left < 100 ? $"Burn {Them}: {count}" : $"Burn {Them}", Bright); return OnGuard || Watching ? ($"{Listed(Duty.Ships)} {(One ? "is" : "are")} lost: {count}", Orange) : ($"{(One ? "It burns" : "They burn")}. Get out: {count}", Amber);
    }

    /// <summary>The seconds that whoever stands there still needs.</summary>
    float HoldLeft => Math.Max(0, (Duty.Ready - _view.TaskHeld.Ticks) * SpaceLog.Tenth + (_view.TaskStops ? 0 : _view.Tick * SpaceLog.Tenth - _clock));
    (string Text, Color Ink) TaskLine() => Over && _card is not { Visible: true } && Stuck(_view.Result) is { Length: > 0 } stuck ? ($"{(OnGuard && !Watching && stuck.Length == 1 ? $"Your {_log.Ships[stuck[0]].Class}" : Listed(stuck))} cannot jump any more", _view.Result.Winner == 0 && Watching || _view.Result.Winner == Side && !Watching ? Ui.You : Orange) /* the best second of the fight, and it was a small line in the corner (its critic) */ : Duty == null || Over ? ("", Bright) : DutyIs switch { Rules.SpaceTaskKind.Raid => RaidSays(), Rules.SpaceTaskKind.Hold => HoldSays(), _ => EscortSays() };
    {
        if (_view.TaskHeld.Ship < 0 && !OnGuard && !Watching && Takers == "") return ("None of your big ships can get there any more: now only beating them all wins", Orange); if (_view.TaskHeld.Ship < 0) return (Watching ? "" : OnGuard ? $"Keep them off {Place1}" : $"Bring {Takers} to {Place2}{(_called != null ? " of your dead" : "")}", Bright); string who = $"{(OnGuard || Watching ? "The" : "Your")} {_log.Ships[_view.TaskHeld.Ship].Class}";
        if (!_view.TaskStops && LeavesPlace(_view.TaskHeld.Ship) is var off && off <= Leaves0) return ($"{who} leaves {Place2} in {Mathf.CeilToInt(off)} s, {Clocked(HoldLeft)} short{(_view.TaskThere > 1 ? $", {_view.TaskThere - 1} more there" : "")}", Amber);
        if (ReadTo && !_view.TaskStops) return ($"The names are read to {Lower1(who)}: {Clocked(HoldLeft)}{(_view.TaskThere > 1 ? $", {_view.TaskThere - 1} more there" : "")}", OnGuard ? Orange : Watching ? Amber : Blue);
        return _view.TaskStops ? ($"{who} is at {Place2}, a ship of {(OnGuard ? "yours" : "the guard")} stops it", Amber) : ($"{who} takes {Place2}: {Clocked(HoldLeft)}{(_view.TaskThere > 1 ? $", {_view.TaskThere - 1} more there" : "")}", OnGuard ? Orange : Watching ? Amber : Blue);
    }

    readonly Dictionary<int, (int Tick, float In)> _flysOut = new(); const float Leaves0 = 10; int _toldOut = -1; float _heldFor; // seconds ahead that he is told; the ship he has been told of, and how long the one that holds the place had stood there
    /// <summary>
    /// His own ship stands at the place he came to take and flies out of it on the way it has now: in so many seconds. An attack goes round its target and asks nobody for the place, and then its count begins again. NaN: it stays, or it has a new order that has no way yet.
    /// The Jubilee flew out after 1:18 of its 2:00, and nothing had said so (The Roll Call's critic, start 4177, 2:04). rule: m7-space-battle §31.9
    /// </summary>
    float LeavesPlace(int ship)
    {
        if (DutyIs != Rules.SpaceTaskKind.Hold || OnGuard || Watching || Over || Duty.Place is not { } at || !Yours(ship) || _newest.ContainsKey(ship) || _view.Ship(ship) is not { Class.Small: false } s || !at.Has(s.Motion.Xmm, s.Motion.Ymm)) return float.NaN;
        if (_flysOut.TryGetValue(ship, out var known) && known.Tick == _view.Tick) return known.In;
        float leaves = float.NaN; int k = 0; foreach (var (m, _) in s.FliesOn(_view.Tick)) { if (!at.Has(m.Xmm, m.Ymm)) { leaves = k * SpaceLog.Tenth; break; } if (++k > Leaves0 / SpaceLog.Tenth) break; }
        _flysOut[ship] = (_view.Tick, leaves); return leaves;
    }

    (string Text, Color Ink) TaskLine() => Over && _card is not { Visible: true } && Stuck(_view.Result) is { Length: > 0 } stuck ? ($"{(OnGuard && !Watching && stuck.Length == 1 ? $"Your {_log.Ships[stuck[0]].Class}" : Listed(stuck))} cannot jump any more", _view.Result.Winner == 0 && Watching || _view.Result.Winner == Side && !Watching ? Ui.You : Orange) /* the best second of the fight, and it was a small line in the corner (its critic) */ : Duty == null || Over ? ("", Bright) : DutyIs switch { Rules.SpaceTaskKind.Raid => RaidSays(), Rules.SpaceTaskKind.Hold => HoldSays(), _ => EscortSays() };
    float WriteTask(SpacePane p, float mid, float y)
    {
        var (says, ink) = TaskLine(); if (says == "") return 0; p.Words(mid, y, says, ink, middle: true); if (Duty.Ships.Any(IsAbout) || Duty.Place != null) Star(p, MathF.Round(mid - SpacePane.Wide(says) / 2) - 14, y + 7, ink, About); /* what the mark means stands behind it */ var (name, lit) = Called(); if (name == "") return 20; p.Words(mid, y + 20, name, new Color(Look.Muted, lit), middle: true); /* quieter than the line above it: orders and stops are written here, and "Ruk, first through the hatch" in white read like news of a boarding (its critic) */ return 40;
    }

    // ---------------------------------------------------------------- the place on the field

    // ---------------------------------------------------------------- the mark of whatever the fight is about

    /// <summary>The same small pennant everywhere (a shield looked like the button that says Defensive, and a pointed one like "play", right under "Space starts": so it has a notch; the critic of 27 December): at its name on the field and at the edge, in the list, on the card of an enemy, at the place, and before the line under the clock that says what it is about. In The Convoy a stranger did not find the two Bonds (order 187).</summary>
    static readonly string[] About = ["#######", "######.", "#####..", "######.", "#######", "#......", "#......"]; const float AboutWide = 12;
    /// <summary>The fight hangs on this ship: it has to get away, or it is what the raiders came for.</summary>
    public bool IsAbout(int ship) => Duty != null && !Over && (Duty.Ships.Contains(ship) || Duty.OneCount && _view.TaskHeld.Ship == ship) && !Lost(ship); // or it is the one that is counted: one sees at any moment to whom the names are read (the Admiral, 29 December, 06:06)
    static void Stamp(Overlay on, string[] of, Vector2 at, Color ink, bool ground = true) { if (ground) on.DrawRect(new Rect2(at - Vector2.One * 2, new Vector2(of[0].Length + 4, of.Length + 4)), new Color(Look.Bg, 0.6f)); for (int r = 0; r < of.Length; r++) for (int c = 0; c < of[r].Length; c++) if (of[r][c] == '#') on.DrawRect(new Rect2(at + new Vector2(c, r), Vector2.One), ink); }

    int _holder = -1; string _aboutPlace = ""; // what is written at the place the fight is about: it carries the small pennant too
    /// <summary>The place gets a dotted ring like the edge of the field; it fills up while somebody holds it.</summary>
    void MarkPlace() { if (Duty?.Place is not { } at) return; var mid = SpaceLog.Place(at.X, at.Y); _s.Rim.Mark(mid, at.ReachMm / 1000f); if (_called != null) _s.Roll(mid, _called.Names.Length, () => _view.TaskHeld.Ship < 0 ? 0 : _called.Read(_view.TaskHeld.Ticks, Duty.Ready)); }
    /// <summary>Its name stands on the near side of what lies there, not across it: the big wreck could not be told from the others under its own name (the critic of The Roll Call).</summary>
    Vector3 PlaceName(Rules.GroundMark at) => SpaceLog.Place(at.X, at.Y) + new Vector3(0, 0, at.ReachMm / 1000f * 0.42f).Rotated(Vector3.Up, Mathf.DegToRad(_eye.Turn));
    void DrawPlace()
    {
        if (Duty?.Place is not { } at) return; var mid = SpaceLog.Place(at.X, at.Y); bool held = _view.TaskHeld.Ship >= 0; var there = Screen(PlaceName(at)); bool atShip = held && Duty.OneCount && !_films; _aboutPlace = held && !atShip ? $"{at.Name} {Clocked(HoldLeft)}" : at.Name; _aboutShip = ""; if (atShip) ClockAtShip(_view.TaskHeld.Ship); var (name, lit) = Called(); if (!_films) name = ""; there.Y += Below(there, name); Say(there, _aboutPlace, held ? _view.TaskStops ? Amber : Yours(_view.TaskHeld.Ship) ? Blue : Orange : Grey1); if (!held) return;
        _over.Circle(mid, at.ReachMm / 1000f, (Yours(_view.TaskHeld.Ship) ? YourWay * 1.3f : Foe) * (_view.TaskStops ? 0.5f : 1), 2.4f, 0, Mathf.Tau * Math.Clamp(1 - HoldLeft / (Duty.Ready * SpaceLog.Tenth), 0.002f, 1));
        if (name != "") Say(there + new Vector2(0, NextLine * Tall), name, new Color(Bright, lit));
    }
    string _aboutShip = ""; Rect2 _shipClock; float _named1; /// <summary>For the check: the clock at the ship that is counted, and where it stands.</summary>
    public (string Text, Rect2 Box) ShipClock => (_aboutShip, _shipClock);
    /// <summary>
    /// One count at a time: its clock stands at the ship it belongs to, on the outer side of its name, and not at the place. With the ships close together the pennant alone, before the name, lay on the last letter of the next one's (the critic of The Roll Call, 29 December). Where another name is in the way it goes further out and says whose it is.
    /// </summary>
    void ClockAtShip(int ship)
    {
        var s = _s.Ships[ship]; if (!s.Node.Visible || _view.Ship(ship) == null) return; var ring = Ring(s); float k = Tall; var mid = ring.Mid + new Vector2(0, ring.R + 6 * k); float half = 0; Rect2 own = default;
        foreach (var n in _s.Names()) if (n.Ship == ship && n.Lit > 0.5f && n.Spots.All(q => InFront(new Vector3(q.X, 0, q.Y)))) { mid = Screen(new Vector3(n.Spots[n.Spots.Length / 2].X, 0, n.Spots[n.Spots.Length / 2].Y)); half = n.Half / Pixel(); own = new Rect2(mid, Vector2.Zero); foreach (var q in n.Spots) own = own.Expand(Screen(new Vector3(q.X, 0, q.Y))); own = own.Grow(half); }
        if (!Shown(mid)) return; var way = (mid - ring.Mid).LengthSquared() > 1 ? (mid - ring.Mid).Normalized() : Vector2.Down; string clock = Clocked(HoldLeft), whose = $"{_log.Ships[ship].Class} {clock}"; var others = _nameBoxes.Where(b => !own.HasPoint(b.GetCenter())).ToArray();
        Vector2 At(int n) => mid + way * (half + (13 + 14 * n) * k) + new Vector2(0, 7 * k); bool Free(Vector2 p, string text) => Covers(p, text, true).GrowSide(Godot.Side.Left, 18 * k) is var box && !others.Any(o => o.Intersects(box)) && !own.Grow(-2 * k).Intersects(box);
        bool free = Free(At(0), clock); _named1 = free ? Math.Max(0, _named1 - (float)GetProcessDeltaTime()) : 1; /* not to and fro while they pass one another */ _aboutShip = _named1 > 0 ? whose : clock; int far = Enumerable.Range(0, 6).FirstOrDefault(n => Free(At(n), _aboutShip), 0); var at = At(far); _shipClock = Covers(at, _aboutShip, true); Say(at, _aboutShip, _view.TaskStops ? Amber : Yours(ship) ? Blue : Orange);
    }
    float _below; const float NextLine = 28, FarBelow = 160, SlipsDown = 220; // points at 810 high: the name under the clock, as far as both of them make way, and so many in a second
    /// <summary>
    /// So far lower the name of the place stands because a ship or its name is there already: whoever is sent to the wreck stops right in front of it, and "Roll Call 1:43" lay across the word Rake. It slips down and back again, and where the names stand too thick it stays.
    /// </summary>
    float Below(Vector2 there, string name)
    {
        var box = Covers(there, _aboutPlace, true).GrowSide(Godot.Side.Left, 24 * Tall); if (name != "") box = box.Merge(Covers(there + new Vector2(0, NextLine * Tall), name, true)); float to = 0;
        var taken = _view.Ships.Select(s => _s.Ships[s.Id]).Where(s => s.Node.Visible).Select(Ring).Select(r => new Rect2(r.Mid - Vector2.One * r.R * 0.55f, Vector2.One * r.R * 1.1f)).Concat(_nameBoxes).Concat(_aboutShip == "" ? [] : new[] { _shipClock.GrowSide(Godot.Side.Left, 18 * Tall) }).ToArray(); // the hulls, not their rings; and the clock at the ship that is counted
        for (int n = 0; n < 4; n++) { var b = new Rect2(box.Position + new Vector2(0, to), box.Size); var under = taken.Where(o => o.Intersects(b)).ToArray(); if (under.Length == 0) break; to = under.Max(o => o.End.Y) - box.Position.Y + 3 * Tall; }
        return _below = Mathf.MoveToward(_below, to > FarBelow * Tall ? 0 : to, SlipsDown * Tall * (float)GetProcessDeltaTime());
    }

    Rules.SpaceRollCall _called; const float NameComes = 0.35f, NameGoes = 0.5f, LastFrom = 0.8f, LastTo = 3.4f, RollEnds = 6.4f; // seconds; the last name once more over the lit wreck, from when to when after the battle has ended; and then a moment of nothing before the card and what Old Debt says on it (the Lore Master: "about three seconds of nothing")
    /// <summary>
    /// The Roll Call: while a ship of theirs stands at the wreck, the names of those who died in it are read out, one after the other, each as long as every other, and from the first one again when the ship has left. No name was ever heard in a fight that is called after them (its critic).
    /// They always stand in the same place, under the line that says how long it takes: at the wreck they lay across the ships that fight there, and nobody could read them (the critic). In the film, where that line is not, they stand beside the wreck. rule: m7-space-battle §31.9
    /// </summary>
    (string Name, float Lit) Called()
    {
        if (_called == null || DutyIs != Rules.SpaceTaskKind.Hold || Over || _view.TaskHeld.Ship < 0) return ("", 0); float each = Duty.Ready * SpaceLog.Tenth / _called.Names.Length, stood = Duty.Ready * SpaceLog.Tenth - HoldLeft; int n = Math.Clamp((int)(stood / each), 0, _called.Names.Length - 1); float into = stood - n * each;
        return (_called.Names[n], _host.Paused ? 1 : Math.Clamp(Math.Min(into / NameComes, n == _called.Names.Length - 1 ? 1 : (each - into) / NameGoes), 0, 1));
    }
    /// <summary>He has it: the camera goes to the wreck, where all the lamps burn now, and to no ship that has fallen meanwhile; the card comes up below it.</summary>
    void ToRoll()
    {
        var at = Duty.Place.Value; var mid = SpaceLog.Place(at.X, at.Y); float across = at.ReachMm / 1000f * RollWide; var size = GetViewportRect().Size;
        _eye.Go(across: across, takes: Glides, near: true, follow: () => mid - From(across, _eye.Turn).On(size * new Vector2(0.5f, 0) + Vector2.Down * Mathf.Lerp(size.Y * Bursts, _card == null ? 0 : CardFrom / 2, Mathf.SmoothStep(0, 1, (_clock - _cardAt) / Rises + 1))));
    }
    /// <summary>The last name has been read and the card is not up yet: no ship is named, no news is told, only this name stands below the wreck.</summary>
    bool LastRead => AllRead && _card is not { Visible: true }; bool AllRead => Over && _view.Result is { } r && Called1(r);
    float LastLit => !LastRead || _page != null ? 0 : _clock - _view.Result.Tick * SpaceLog.Tenth is var since ? Math.Clamp(Math.Min((since - LastFrom) / NameComes, (LastTo - since) / NameGoes), 0, 1) : 0;
    /// <summary>Twice as tall as every other word on the picture: this once there is nothing else to read.</summary>
    void LastName(Overlay on)
    {
        float lit = LastLit; if (lit <= 0) return; var f = Ui.WinFace; int size = 2 * Mathf.RoundToInt(Letters * Tall); string name = _called.Names[^1]; var at = (GetViewportRect().Size * new Vector2(0.5f, Bursts + 0.23f) - new Vector2(SpacePane.Wide(name, size) / 2, 0)).Round();
        on.DrawStringOutline(f, at, name, HorizontalAlignment.Left, -1, size, Mathf.RoundToInt(16 * Tall), new Color(0, 0.01f, 0.02f, 0.9f * lit)); on.DrawString(f, at, name, HorizontalAlignment.Left, -1, size, new Color(Bright, lit));
    }
    const float RollWide = 1.7f; bool Called1(Rules.SpaceResult r) => _called != null && DutyIs == Rules.SpaceTaskKind.Hold && r is { Winner: >= 0, Reason: Rules.SpaceEndReason.Task } && r.Winner != Duty.Side;
    /// <summary>For the check: the name that is being read, and "" while nobody stands there.</summary>
    public string CalledNow => Called().Name; public string[] Names => [.. _called.Names]; public bool LastNameShows => LastLit > 0.9f && !_wire.On && !_balance.On;
    /// <summary>On the card: how far whoever stood there longest has got. No praise beside it (the Lore Master).</summary>
    string NamesRead(Rules.SpaceBattle ended)
    {
        if (_called == null || Duty == null || DutyIs != Rules.SpaceTaskKind.Hold || ended.Result is { } r && r.Winner == 1 - Duty.Side && r.Reason != Rules.SpaceEndReason.Task) return ""; /* who has beaten them all has the wreck and every name: "The Roll Call is yours. 3 of 24 names read." was a reproach for a victory */ int all = _called.Names.Length, stood = ended.Ships.Where(s => s.Side != Duty.Side).Max(s => s.Stood), read = stood >= Duty.Ready ? all : Math.Max(0, _called.Read(stood, Duty.Ready) - 1); /* the last one was begun and not read to its end: "You lost. 24 of 24 names read." (the critic of version 34) */ return read == 0 ? "" : read == all && ended.Result.Reason == Rules.SpaceEndReason.Task ? $" All {all} names read." : $" {read} of {all} names read.";
    }
    (int Ship, int Ticks) _atPlace = (-1, 0); // the longest that one of his stood at the place he came for
    /// <summary>He came for a place and has lost: how near he was to it, or that he never went there. "" for everybody else.</summary>
    public string StoodThere(Rules.SpaceResult r) => DutyIs != Rules.SpaceTaskKind.Hold || OnGuard || Watching || r.Winner != 1 - Side ? "" : _atPlace.Ship < 0 ? $"None of your big ships ever stood at {Place1}. " : ReadTo ? $"The names came furthest with your {_log.Ships[_atPlace.Ship].Class}: {Clocked(MathF.Floor(_atPlace.Ticks * SpaceLog.Tenth))} of the {Clocked(Duty.Ready * SpaceLog.Tenth)} it takes. " : $"Your {_log.Ships[_atPlace.Ship].Class} stood at {Place1} for {Clocked(MathF.Floor(_atPlace.Ticks * SpaceLog.Tenth))} of the {Clocked(Duty.Ready * SpaceLog.Tenth)} it takes. ";
    /// <summary>The one count there is a list of names, read to one ship.</summary>
    bool ReadTo => _called != null && Duty.OneCount; bool AtIt(int ship) => _view.Ship(ship) is { } s && Duty.Place is { } at && at.Has(s.Motion.Xmm, s.Motion.Ymm); string Anew => _called != null ? "The names begin again" : "The count begins again"; static string Lower1(string who) => char.ToLowerInvariant(who[0]) + who[1..];
    /// <summary>One line of news when somebody comes there, and one when he is out again.</summary>
    void TellPlace()
    {
        if (DutyIs != Rules.SpaceTaskKind.Hold) return; if (_view.TaskHeld is { Ship: >= 0 } now && now.Ticks > _atPlace.Ticks && Yours(now.Ship)) _atPlace = now; if (Over) return; float before = _heldFor; _heldFor = _view.TaskHeld.Ship >= 0 ? _view.TaskHeld.Ticks * SpaceLog.Tenth : 0;
        if (_view.TaskHeld.Ship == _holder) { if (_holder >= 0 && _toldOut != _holder && _heldFor >= 15 && LeavesPlace(_holder) <= Leaves0) { _toldOut = _holder; Put(_holder, $"Your {_log.Ships[_holder].Class} is leaving {Place2}: {(ReadTo ? $"after {Clocked(_heldFor)} the names begin again" : $"its count, {Clocked(_heldFor)}, " + (Retreats(_holder) && _view.TaskThere > 1 ? "ends. Whoever stands beside it goes on with its own" /* the Jubilee was one second behind it, and he was told to keep a dying ship there */ : "begins again"))}{(Retreats(_holder) ? "" : ". A right click on the place keeps it there")}.", true); } return; }
        int was = _holder; _toldOut = -1; _holder = _view.TaskHeld.Ship; if (_holder >= 0)
        {
            // who came in beside the one that is gone has his own time behind him: said as his own, or it reads as if one clock went on for all (QA-234)
            string who = $"{(Yours(_holder) ? "Your" : "The")} {_log.Ships[_holder].Class}", then = $"and it is {(OnGuard ? "lost" : "taken")}."; int stood = (int)(Duty.Ready * SpaceLog.Tenth - MathF.Ceiling(HoldLeft)); // whole seconds, so that both numbers add up
            if (Duty.OneCount && was >= 0 && (Lost(was) || !AtIt(was))) { Put(_holder, $"{(Yours(was) ? "Your" : "The")} {_log.Ships[was].Class} is {(Lost(was) ? "lost" : $"out of {Place2}")}. {Anew}, for {Lower1(who)}.", true); return; } // said as a loss: whoever loses here and does not know why it began anew hates this fight (the Admiral, 29 December, 06:06)
            if (Duty.OneCount && was >= 0) { Put(_holder, $"{(Yours(_holder) ? "Your" : "Their")} flagship is at {Place2}. {(_called != null ? "The names go on" : "The count goes on")}, for the {_log.Ships[_holder].Class}: {Clocked(HoldLeft)} more.", OnGuard); return; } // and he is not punished for the arrival of his own flagship (the Admiral, 06:58)
            if (ReadTo) { Put(_holder, $"The names are read to {Lower1(who)}: {HoldsFor}, {then}", OnGuard); return; }
            if (was >= 0 && !Lost(was) && stood >= 5) { Put(_holder, $"{(Yours(was) ? "Your" : "The")} {_log.Ships[was].Class} is out of {Place2}, its {Clocked(before)} are gone. {who} has been there for {Clocked(stood)}: {Clocked(HoldLeft)} more, {then}", OnGuard); return; }
            Put(_holder, stood < 5 ? $"{who} is at {Place2}: {HoldsFor}, {then}{(OnGuard && !_view.Data.Params.HoldGuardStops ? " A ship of yours beside it does not stop that: destroy it." : "")}" : $"{who} has been at {Place2} for {Clocked(stood)} already: {Clocked(HoldLeft)} more, {then}", OnGuard); return;
        }
        if (Lost(was) && Duty.OneCount && Yours(was)) Put(-1, $"Your {_log.Ships[was].Class} is lost at {Place2}, after {Clocked(before)}. {Anew}, for the next one there.", true);
        if (!Lost(was)) Put(was, $"{(Yours(was) ? "Your" : "The")} {_log.Ships[was].Class} is away from {Place2}{(Yours(was) && before >= 5 ? $", its {Clocked(before)} are gone" : "")}. The count begins again.", Yours(was)); /* his own count: kept as long as a loss, "Enemy Statute: shield down" had pushed it out after two seconds (its critic) */
    }

    string _placeWords = ""; const float NotJustNow = 3, NotSoSoon = 10, LastMinute = 60; int _lastFor = -1; /* seconds of the battle after another stop, and at a place that takes more than a minute: two stops within four seconds are one too many, and there ten seconds cost nothing; seconds to go: said once more, in a line of news, and of whom that was said last */ /// <summary>For the check: so often it has stopped because they take the place.</summary>
    public int PlaceStops { get; private set; }
    /// <summary>The second line under the clock while the battle stands for the place: what ends it, as the rules are now. A ship of his beside it does not, and whoever reads only "They are taking the Tabularium" sends one there to stand (the critic of 27 December). None of theirs goes home from there by itself. rule: m7-space-battle §31.9, §30.4</summary>
    string PlaceHelps() => _placeWords == "" || _stopFor != _placeWords || _view.TaskHeld.Ship is not (>= 0 and int who) || Yours(who) ? "" : PlaceEnds(who);
    string PlaceEnds(int who) => Own().Select(Takes2).OfType<InTime>().ToArray() is { Length: > 0 } all && all.All(i => i == InTime.Late) ? "None of your ships can be there in time." : _view.Data.Params.HoldGuardStops ? "A big ship of yours there stops the count." : _view.TaskThere > 1 ? $"Only destroying {(_view.TaskThere == 2 ? "both" : $"all {Said(_view.TaskThere)}")} there stops it." /* each has its own clock: the next one goes on */ : $"Only destroying the {_log.Ships[who].Class} stops it.";
    /// <summary>
    /// Whether this ship can be there in time (the critic of 27 December: "say who can"): it stands in the ship's row as long as the battle stands for the place and the ship has no other order from this stop. Null: it is about something else, or the ship has nothing but CIWS, or no engine.
    /// </summary>
    string HelpsIn(Rules.ShipView s)
    {
        if (_placeWords == "" || _stopFor != _placeWords || (s.State & 4) != 0 || Retreats(s.Id) || _newest.TryGetValue(s.Id, out var given) && given.Target != _view.TaskHeld.Ship || Takes2(s) is not { } takes) return null;
        string whom = _log.Ships[_view.TaskHeld.Ship].Class; return takes switch { InTime.There => $"The {whom} is in reach", InTime.Yes => $"Can reach the {whom} in time", InTime.Late => $"Too late for the {whom}", _ => $"May reach the {whom} too late" };
    }
    /// <summary>For the check: the enemy is in reach of its longest gun.</summary>
    public bool InReachNow(int ship, int foe) => _view.Ship(ship) is { } s && _view.Ship(foe) is { } f && InReach(s, f, 1, true) == 0;
    /// <summary>
    /// Whether this ship has the enemy who takes the place he guards in reach of its guns before the place is lost. Null: nobody takes it, or he is out of sight, or this ship can never reach or hurt him.
    /// No seconds: "in reach in 51 s" stood at two Mandates that were still 3 km short after sixty (the critic of 27 December). What is reckoned here is the straight way at full speed; under fire and among rocks it takes longer, and the longer the way the more is lost on it. So the measure is a share of the time that is left, not a number of seconds to spare: with 15 s to spare it said yes in Burn the Books, and hardly one of them came (counted over two fights together, where the other fight's four minutes hid it).
    /// Counted again fight by fight on the smaller ships (28 December, 144 battles, sent home from 4, 7 and 10 km away): of 361 that said yes 359 had him in reach in time or he was gone by then, of 18 that said too late none, of 70 between the two 24 (records/there-in-time-65.txt).
    /// </summary>
    InTime? Takes2(Rules.ShipView s) => DutyIs == Rules.SpaceTaskKind.Hold && OnGuard && _view.TaskHeld.Ship is >= 0 and int who && !Yours(who) && _view.Ship(who) is { } foe && s.Guns.Any(g => g.Gun != Rules.GunKind.Ciws) /* a Tender cannot help there */ && InReach(s, foe, 600, true) is var takes && !float.IsNaN(takes) ? takes <= 0 ? InTime.There : takes * Surely <= HoldLeft ? InTime.Yes : takes * Hopeless > HoldLeft ? InTime.Late : InTime.Perhaps : null;
    enum InTime { There, Yes, Perhaps, Late } const float Surely = 2.5f, Hopeless = 1.25f; // times the reckoned way
    /// <summary>
    /// Once in a battle (the Admiral, 27 December 10:58), as soon as it begins: one of their big ships stands where he is to keep them off, and none of his own stops its clock there. Then the battle stops and the place is in the picture, with whoever stands there and as many of the player's ships as there is room for, the nearest first.
    /// The Ark had stood at the Tabularium for its 60 seconds and the battle was lost without one stop (the critic of 27 December). Whoever switched off the stops for enemies in sight has none here either.
    /// Not later, although the wreck of Roll Call takes four minutes: with his ships 9 km away 15 of 24 battles were saved when he was told as it began, 3 with three minutes to go, none with two or one (69-the-big-night/records/place-stop-9km-away.txt). The last minute has a line of news.
    /// </summary>
    void StopForPlace()
    {
        if (Duty != null && DutyIs == Rules.SpaceTaskKind.Hold && OnGuard && !Watching && !Over && _ready && Duty.Ready * SpaceLog.Tenth > LastMinute && !_view.TaskStops && _view.TaskHeld.Ship is >= 0 and int last && !Yours(last) && last != _lastFor && HoldLeft is > 0 and <= LastMinute) { _lastFor = last; Put(last, $"{Capital(Place1)} is lost in {Mathf.CeilToInt(HoldLeft)} s. {PlaceEnds(last)}", true); }
        if (DutyIs != Rules.SpaceTaskKind.Hold || !OnGuard || Watching || Over || Opening || _host.Paused || !_ready || !StopsAtContact || !_stopsSight || _view.TaskStops || _view.TaskHeld.Ship is not (>= 0 and int who) || Yours(who)) return;
        if (PlaceStops > 0) return; bool slow = Duty.Ready * SpaceLog.Tenth > LastMinute; float apart = slow ? NotSoSoon : NotJustNow;
        if (_meets >= 0 || _clock - _sightStop < apart || _dyingStops > 0 && _clock - _dyingAt < apart) return; // it has just stopped, or is about to: a moment later, the clock at the place runs on meanwhile and says so
        PlaceStops++; _sightStop = _clock; _stoppedAt = _real; _host.Paused = true; _stopFor = _placeWords = slow ? $"{Capital(Place1)} is lost in {Clocked(HoldLeft)}. " : $"They are taking {Place1}. "; _closing[who] = -1; _restsAt = _mouse; _arrives = _real + SpaceEye.Takes * 0.8f; if (ShowPlace(who) is { } to) StopShows(to); if (!Chased) _ours = !_eye.Follows && _wasWith == null; _goal = null; _width = 0;
    }
    /// <summary>
    /// The place, whoever takes it, and as many of his own ships as fit, those nearest to the place first. At the widest one ship far behind has room only in the gap between the list and the buttons, and then the whole fight stands in the upper left corner, half of it under the news:
    /// Among the Dead, where the Hauler had stayed behind (five battles as a stranger, 29 December). So what it costs to leave out the farthest is weighed against how far the others stand from the middle and how many of theirs lie under a panel, as the view of the fight itself weighs it
    /// (<see cref="Seek"/>). Who is left out has a mark at the edge.
    /// </summary>
    (Vector3 Look, float Across)? ShowPlace(int who)
    {
        var mid = SpaceLog.Place(Duty.Place.Value.X, Duty.Place.Value.Y); var own = Own().Select(s => s.Id).OrderBy(i => _s.Ships[i].Flight.Place(_clock).DistanceTo(mid)).ToArray(); int[] there = _view.Ship(who) != null ? [who] : []; var from = (_eye.Look, _eye.Across); var blocks = Blocks(); var foes = Circles([.. _view.Ships.Where(s => s.Side != Side && s.Id != who && Here(_s.Ships[s.Id])).Select(s => s.Id)]);
        ((Vector3 Look, float Across) View, float Price)? best = null; foreach (int n in new[] { own.Length, own.Length - 1, own.Length - 2, own.Length / 2, 1, 0 }.Where(n => n >= 0).Distinct().OrderDescending())
        {
            (Vector3 At, float Reach)[] all = [.. Goal1, .. Circles([.. there, .. own[..n]])]; if (Frame(all, from, _screen.CameraWidestBig, blocks, LeastRoom) is not { } first) continue; if (n == own.Length) { PlaceViews = (first, first); if (first == from && Under1(first) == 0) return from; } // he sees them all already: the picture stays as it is
            var view = first; for (float across = first.Across * Step; across <= Math.Min(_screen.CameraWidestBig, first.Across * Widened); across *= Step) if (Best(all, blocks, across, LeastRoom * Tall, foes) is { } look && Price((look, across)) < Price(view)) view = (look, across);
            float price = Price(view), costs = price + LeftOut * (own.Length - n); if (best == null || costs < best.Value.Price) best = (view, costs); if (price < Middling) break;
            float Price((Vector3 Look, float Across) p) => From(p.Across, _eye.Turn).See(p.Look, all.Aggregate(Vector3.Zero, (sum, s) => sum + s.At) / all.Length).DistanceTo(GetViewportRect().Size / 2) / GetViewportRect().Size.X + 0.5f * MathF.Log(p.Across / first.Across) + 0.25f * Under1(p);
        }
        if (best is { } it) PlaceViews = (PlaceViews.First.Across > 0 ? PlaceViews.First : it.View, it.View); return best?.View ?? Frame(Goal1, from, _screen.CameraWidestBig, blocks);
        int Under1((Vector3 Look, float Across) p) => foes.Length == 0 ? 0 : Covered(foes, blocks, From(p.Across, _eye.Turn), p.Look, p.Across);
    }
    const float LeftOut = 0.08f; /* so much of the picture's width nearer to the middle must the others come for each ship that is left out. For the check: the first picture that just held them all, and the one that was taken */ public ((Vector3 Look, float Across) First, (Vector3 Look, float Across) Taken) PlaceViews { get; private set; } public Vector2 WouldSee((Vector3 Look, float Across) from, Vector3 at) => From(from.Across, _eye.Turn).See(from.Look, at) / GetViewportRect().Size;

    // ---------------------------------------------------------------- the card

    /// <summary>The title of a battle that ended with its task, and what became of the ships or the place.</summary>
    (string Title, Color Ink, string Why) HoldEnds()

    (string Title, Color Ink, string Why) HoldEnds()
    {
        var dead = Duty.Ships.Where(Lost).ToArray(); var stuck = Stuck(r); var away = Duty.Ships.Except(dead).Except(stuck).ToArray(); bool through = r.Winner == Duty.Side, all = dead.Length == 0; string part = all && stuck.Length == 0 ? "The convoy" : "Part of the convoy";
        string why = $"{(away.Length == 0 ? "" : $"{Listed(away)} got away. ")}{(all ? "" : $"{Listed(dead)} {(dead.Length == 1 ? "is" : "are")} {(OnGuard && !Watching ? "lost" : "destroyed")}. ")}{(stuck.Length == 0 ? "" : $"{Listed(stuck)} cannot leave any more.")}".Trim();
        if (AllOrNone && !through && dead.Concat(stuck).ToArray() is { Length: > 0 } gone)
        {
            away = [.. away.Where(i => _host.Ended?.Ships[i].Fate is Rules.ShipFate.Left or Rules.ShipFate.GotAway)]; // the others are still there: "the Bond II got away" stood over one that lay beside the Mandate
            string lost = away.Length > 0 ? $"Only {Lowered(Listed(away))} got away" : $"{Listed(gone)} {(gone.Length == 1 ? "is" : "are")} lost", rule = $"{Everyone} had to get away."; // one of them decides it: the others are still there, and nothing has happened to them
            if (dead.Length == 0) return Watching ? ($"{Listed(stuck)} {(stuck.Length == 1 ? "was" : "were")} stopped", r.Winner == 0 ? Ui.You : Orange, $"{Stopped1(stuck, r)} {rule}") : OnGuard ? ($"They stopped your {_log.Ships[stuck[^1]].Class}", Orange, $"{Stopped1(stuck, r)} {rule}") : ($"You stopped {Lowered(Listed(stuck))}", Ui.You, $"{Stopped1(stuck, r)} One of them was enough."); // it is still there with all its hull: "The Bond II is lost" stood beside "none lost"
            return Watching ? (lost, r.Winner == 0 ? Ui.You : Orange, rule) : OnGuard ? (lost, Orange, rule) : ($"You stopped {Lowered(Listed(gone))}", Ui.You, "One of them was enough.");
        }
        if (!IsConvoy)
        {
            if (stuck.Length > 0 && !through) return Watching ? ($"{Listed(stuck)} was stopped", r.Winner == 0 ? Ui.You : Orange, Stopped1(stuck, r)) : OnGuard ? ($"They stopped your {_log.Ships[stuck[^1]].Class}", Orange, Stopped1(stuck, r)) : ($"You stopped {Them}", Ui.You, Stopped1(stuck, r));
            string who = Listed(away.Length > 0 ? away : dead); int prison = _log.Deaths.Where(d => _view.Data[_log.Ships[d.Ship].Class].HasField && Yours(d.Ship) != OnGuard).Select(d => d.Ship).LastOrDefault(-1); /* the last ship that could hold it, and only of the side that wanted to */ string freed = through && prison >= 0 ? $"It could leave when {(Yours(prison) && !Watching ? "your" : "the")} {_log.Ships[prison].Class} was gone." : null, rest = through ? $"{(One ? "It" : "They")} jumped before anybody could stop {(One ? "it" : "them")}." : Remain(dead);
            return Watching ? (through ? $"{who} got away" : $"{who} was stopped", r.Winner == 0 ? Ui.You : Orange, freed ?? rest) : through ? ($"{who} got away", OnGuard ? Ui.You : Orange, freed ?? rest) : OnGuard ? ($"{who} is lost", Orange, rest) : ($"You stopped {Them}", Ui.You, rest);
        }
        if (Watching) return (through ? $"{part} got through" : "The convoy was stopped", r.Winner == 0 ? Ui.You : Orange, why); if (OnGuard) return through ? ($"{part} got through", Ui.You, why) : ("The convoy is lost", Orange, why); return through ? ($"{part} got away", Orange, why) : ("You stopped the convoy", Ui.You, why);
    }

    /// <summary>The ships it was all about that are still there and can never leave any more: that ended the battle. Nobody else's. rule: m7-space-battle §31.7</summary>
    int[] Stuck(Rules.SpaceResult r) => Duty == null || DutyIs != Rules.SpaceTaskKind.Escort || r.Reason != Rules.SpaceEndReason.Task || _host.Ended is not { } ended ? [] : [.. Duty.Ships.Where(i => ended.Ships[i].Fate == Rules.ShipFate.OnField && (!AllOrNone || ended.Ships[i].EnginesOut || ended.Ships[i].Hits(Rules.SpaceSystem.Jump) >= Rules.SpaceDamage.Broken))];
    /// <summary>"Its last engine died 12 s before it could jump."</summary>
    string Stopped1(int[] stuck, Rules.SpaceResult r)
    {
        var last = _host.Ended.Ships[stuck[^1]]; float left = FirstJump - r.Tick * SpaceLog.Tenth; /* the count under the clock runs to the same moment */ string its = stuck.Length == 1 ? "Its" : "Their"; string they = stuck.Length == 1 ? "it" : "they", what = last.EnginesOut ? "last engine died" : "jump drive broke";
        return $"{its} {what} {(left >= 1 ? $"{Long(left)} before {they} could jump" : $"before {they} got away")}. {TurnAway(stuck)}".TrimEnd();
    }

    /// <summary>What becomes of the others when the ship is gone that it was all about: they are still there, and the card must not say that nobody is left.</summary>
    string Remain(int[] dead)
    {
        return TurnAway(dead) is { Length: > 0 } rest ? $"{Listed(dead)} {(dead.Length == 1 ? "is" : "are")} gone. {rest}" : null;
    }
    /// <summary>"The other two turn away." Empty: there is nobody left.</summary>
    string TurnAway(int[] but)
    {
        var others = _host.Ended.Ships.Where(s => s.Side == Duty.Side && s.Fate is not (Rules.ShipFate.Destroyed or Rules.ShipFate.Left or Rules.ShipFate.GotAway) && !but.Contains(s.Id)).Select(s => s.Id).ToArray(); bool own = OnGuard && !Watching; if (others.Length == 0) return "";
        return $"{(others.Length == 1 ? $"{(own ? "Your" : "The")} {_log.Ships[others[0]].Class} turns away." : $"{(own ? "Your" : "The")} other {Said(others.Length)} turn away.")}";
    }

    (string Title, Color Ink, string Why) HoldEnds()
    {
        bool done = r.Winner != Duty.Side, own = !OnGuard && !Watching; int left = Raiders; string what = Listed(Duty.Ships), home = $"{left}% of {(own ? "your fleet" : "them")} got home, {Duty.Home}% {(done ? "were needed" : "had to")}.", is1 = One ? "is" : "are"; var good = Watching ? r.Winner == 0 ? Ui.You : Orange : r.Winner == Side ? Ui.You : Orange;
        if (done) return (own ? $"{what} {(One ? "burns" : "burn")}, and you are home" : $"{what} {is1} lost", good, home); return Burnt ? (own ? "The price was too high" : "They paid too much", good, $"{what} {is1} burnt, but only {home}") : (own || Watching ? "The raid has failed" : $"{what} {is1} safe", good, own ? $"{what} {is1} still there." : $"{left}% of them got home with nothing done.");
    }

    /// <summary>", from 0:46 on": since when the last one was there, while he fought the others. Not when the guard can stop the count: then it was no whole stretch.</summary>
    string Since { get { int from = Math.Max(0, _view.Tick - Duty.Ready) / 10; return _view.Data.Params.HoldGuardStops ? "" : $", from {from / 60}:{from % 60:00} on"; } }
    (string Title, Color Ink, string Why) HoldEnds()
    {
        int who = _view.TaskHeld.Ship; string name = who < 0 ? "ship" : _log.Ships[who].Class; string title = Capital(Place1); if (ReadTo) return (Watching ? $"{title} has fallen" : OnGuard ? $"{title} is lost" : $"{title} is yours", Watching || OnGuard ? Orange : Ui.You, $"The last name was read to {(OnGuard || Watching ? "the" : "your")} {name}."); /* not for how long it stood there: it may have come when half of them were read (the critic of 29 December) */ return Watching ? ($"{title} has fallen", Orange, $"The {name} stood there for {HoldsFor}.") : OnGuard ? ($"{title} is lost", Orange, $"The {name} stood there for {HoldsFor}{Since}, and nobody drove it out.") : ($"{title} is yours", Ui.You, $"Your {name} held it for {HoldsFor}.");
    }

    /// <summary>The enemy was beaten before it came to that: this is what the player was here for.</summary>
    string TaskTitle(Rules.SpaceResult r, string title)
    {
        if (Duty == null || Watching || r.Winner != Side) return title; if (DutyIs == Rules.SpaceTaskKind.Hold) return OnGuard ? $"{Capital(Place1)} is safe" : $"{Capital(Place1)} is yours"; if (!OnGuard) return DutyIs == Rules.SpaceTaskKind.Raid && Burnt && Raiders >= Duty.Home ? "The raid is a success" : title;
        bool all = !Duty.Ships.Any(Lost); return !IsConvoy || DutyIs == Rules.SpaceTaskKind.Raid ? all ? $"{Listed(Duty.Ships)} {(One ? "is" : "are")} safe" : title : all ? "The convoy is safe" : "Part of the convoy is safe";
    }
    /// <summary>The second in which the first shot was fired: from then on somebody held them.</summary>
    float FirstShot => _log.Shots.Count == 0 ? 0 : _log.Shots.Min(s => s.Fired);
}
        return Jailer is { } j ? $"Destroy {Them}. {(One ? "It" : "They")} cannot leave as long as your {j.Class.Name} holds {them} here." : $"Stop {Them} before {they} {(One ? "jumps" : "jump")}{(!Engined ? "" : Hounds is { } who ? AllAtIt ? $". Send all your ships at {them}: {who} {(who[^1] == 's' ? "go" : "goes")} for {(One ? "its engines when its shield is" : "their engines when their shields are")} down" : $". Break {(One ? "its shield" : "their shields")}, then send {who} at {(One ? "its" : "their")} engines" : $": destroy {them}")}.";
