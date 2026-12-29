using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// At the pointer: the verb and the one number that matters (70-the-battle-screen, B7), two to six words. In orange when it is a bad idea.
public partial class SpaceCommand
{
    /// <summary>What a click there does, a number, and whether it is a bad idea; null: nothing worth a word.</summary>
    (string Verb, string Word, bool Bad)? AtPointer()
    {
        if (MenuUp) return null; if (_no.Text != null && _real < _no.Until) return (_no.Text, "", _no.Text != OneTap); /* how to do it is no bad news: not in orange */ if ((SoundWords() ?? KeptWords()) is { } kept) return kept; if (Rests) return null; if (_mouse.X < 0 || _overPanel || _wreck >= 0 && _edgeOver < 0 || _wire.At(Pointer) is { Name: "fire" } || _balance.At(Pointer) is { Name: "follow" }) return null; if (_balance.At(Pointer) is { Name: "letgo" }) return ("Ends the battle", Runners == 1 ? "it gets away" : "they get away", false); /* "Move 40 s" stood at the pointer over this button (the critic, 28 December) */ if (_balance.At(Pointer) is { Name: "still" } && StillGets is { } still) return (still.Ships.Length > 1 ? $"Choose the {Few(still.Ships.Length)}" : $"Choose the {_log.Ships[still.Ships[0]].Class}", "", false); if (_balance.At(Pointer) is { Name: "clock" or "help" } top) return top.Name == "help" ? ("Controls", "", false) : _host.Paused ? null : ("Stop", "space bar", false);
        if (Watching) return _edgeOver >= 0 ? ("Look there", "", false) : _under >= 0 && !(_chosen.Count == 1 && _chosen[0] == _under) ? ("Choose", "", false) : null;
        if (_edgeOver >= 0) return _view.Ship(_edgeOver) == null ? ("Look there", _log.Deaths.Any(d => d.Ship == _edgeOver) ? "its wreck" : LostAt(_edgeOver) != null && !Nobody ? _chosen.Count > 0 && HuntOrders(_edgeOver) == null ? "two fingers: go there" : "two fingers: hunt it" : "seen there last", false) : ("Look there", Nobody || _chosen.Count == 1 && _loose.Count == 0 && _chosen[0] == _edgeOver ? "" : Mine(_edgeOver) ? LooseAlone ? "two fingers: guard it" : "two fingers: escort" : "two fingers: attack", false);
        if (OnPlace() is { } put) return put; if (_left && _drawn && _grip == Grip.Box) return null; if (_grip is Grip.End or Grip.Point && _drawn) return (CoverWords() ?? "Move", Seconds(), false); if (_grip == Grip.Look && _drawn) return ("Look there", Seconds(), false);
        if (_chosen.Count > 0 && _loose.Count == 0 && !_strikes && _chosen.All(Docked) && (_under < 0 ? _host.Paused : !_chosen.Contains(_under))) return (CannotFly, "", false); // before the tap, not only after it. rule: m7-space-battle §31.8
        if (_host.Paused && Learns && _ordered && _chosen.Count > 0 && !_right && !_strikes && !_holds && !_backing && !_turns && _movedAt < _gaveAt + 0.3f) return ("Space bar", _clock <= 0 ? "starts the battle" : "lets it go on", false); // he has just sent a ship for the first time, to a place or at an enemy, and nothing moves
        if (_strikes || JustStruck && _under >= 0 && !Mine(_under)) return OnStrike(); if (_holds) return OnHold(); if (_backing) return ("Back up: where to?", Seconds(), false); if (_turns) return ("Look there", Seconds(), false); if (LooseAlone) return OnLoose(); if (Nobody && _under < 0 && StrayAt(_mouse) >= 0) return ("Choose", "", false); if (_under >= 0 && !Mine(_under) && _view.Ship(_under) is { } foe) return OnFoe(foe) is var on && on is ({ } does, _, false) && !does.StartsWith("Attacking") && _host.Paused && Learns && _chosen.Count > 0 ? ("Two-finger tap", And($"attack the {foe.Class.Name}", PutAside()), false) : on;
        if (_under >= 0 && Mine(_under)) return _chosen.Count == 0 ? ("Choose", "", false) : _chosen.Count == 1 && _chosen[0] == _under ? null : ("Escort", And($"the {_log.Ships[_under].Class}", _chosen.Contains(_under) && PutAway(_under) ? "" : PutAside()), false);
        if (MarkAt(_right ? _pressed : _mouse) is >= 0 and int lost && !(_right && _drawn) && !Input.IsKeyPressed(Key.Shift)) return OnMark(lost, _want.Length > 0 ? Seconds() : "") is var there1 && there1 is ({ } hunt, { } takes, false) && !hunt.StartsWith("Hunting") && _host.Paused && Learns && _chosen.Count > 0 ? ("Two-finger tap", $"{char.ToLowerInvariant(hunt[0])}{hunt[1..]}, {takes}".TrimEnd(' ', ','), false) : there1; // "Hunt the Rake 105 s" told nobody how (the critic of build 29)
        if (_chosen.Count == 0) return _done.GetValueOrDefault("choose") < Knows ? ("Click one of your ships", "", false) : null; bool far = Ground(_mouse).Length() > Scene.Radius;
        if (!_left && Unknown(_mouse) is { } heard) { string about = And(_want.Length > 0 ? Seconds() : Big(heard.Size), Aside()); return _host.Paused && Learns ? ("Two-finger tap", $"go and look, {about}".TrimEnd(' ', ','), false) : ("Go and look", about, false); }
        if (_host.Paused && Learns && !_right && _want.Length > 0 && _want[0].Kind == Rules.SpaceOrderKind.Move && !far && UnderGuns() == null && !StaysAfter() && !Input.IsKeyPressed(Key.Shift)) { string there = CoverWords() is { } cover ? char.ToLowerInvariant(cover[0]) + cover[1..] : $"{They} there"; return ("Two-finger tap", And(there, _shown == null ? "" : Seconds(), PutAside()), false); } // at every stop, when the battle itself asks for orders, until he has done it: "Move, 37 s" tells a stranger nothing (QA-244)
        if (_want.Length > 0 && _want[0].Kind is Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Retreat) return _right && _drawn ? ("Move, look there", Seconds(), false) : UnderGuns() is { } guns ? (StaysAfter() ? "Stay, form up" : "Forms up", $"under the guns of the {guns}", true) : (CoverWords() ?? (StaysAfter() ? "Stay, move here" : Input.IsKeyPressed(Key.Shift) ? "Then move" : "Move"), And(far ? "as far as the edge" : Seconds(), PutAside()), far);
        if (_host.Paused) switch (Hold(_mouse).Grip) { case Grip.End: return ("Drag", "where it stops", false); case Grip.Look: return ("Drag", "where it looks", false); case Grip.Point: return ("Drag", "or two fingers: take it away", false); }
        return !_ordered && Learns ? ("Two-finger tap", "it goes there", false) : null; // until he has done it, over all battles; the right button is the same
        string Seconds() { int last = _shown == null ? -1 : _shown.Ways.Where(w => w.Plan != null && w.Ahead == 0).Select(w => Swing1(w.Order, w.Plan) ?? w.Plan.There - _view.Tick).DefaultIfEmpty(-1).Max(); return last < 0 ? "" : $"{Math.Max(0, last / 10)} s{(CoverWords() == null && RoundRock() ? ", round the rock" : "")}"; }
        // the straight way is shut by a rock: that is why it takes so long
        bool RoundRock() => _chosen.Count == 1 && _view.Ship(_chosen[0]) is { } s && _shown?.Ways.FirstOrDefault(w => w.Plan != null) is { } way && Place(s.Motion) is var a && Place(way.Plan.Rest) is var b && a.DistanceTo(b) > 500 && _view.Scene.InTheWay(s.Class).Any(r => Between(new(a.X, a.Z), new(b.X, b.Z), new(SpaceLog.Place(r.X, r.Y).X, SpaceLog.Place(r.X, r.Y).Z)) < r.R / 1000f);
    }

    string They => Called(_chosen).Count() + _loose.Count > 1 ? "they go" : "it goes";
    /// <summary>He has not sent a ship three times yet, over all battles since the game was started.</summary>
    static bool Learns => _done.GetValueOrDefault("move") + _done.GetValueOrDefault("attack") < Knows;
    /// <summary>One of those who would go there is leaving the battle: with this order it stays (silent powers of the Collective, 2).</summary>
    bool StaysAfter() => _want.Any(o => o.Kind == Rules.SpaceOrderKind.Move && Retreats(o.Ship));
    /// <summary>The enemy under whose guns the ships would come together before they fly on in their formation, the one that most of them name; null: nobody's. Forming up there loses battles (25 of 100 won, 70 without). The rules engine says so. rule: m7-space-battle §25.7</summary>
    string UnderGuns() => _shown?.Ways.Where(w => w.FormsUnder >= 0).GroupBy(w => w.FormsUnder).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => _log.Ships[g.Key].Class).FirstOrDefault();
    string _tagVerb = ""; float _tagSince = -99; const float TagStill = 0.15f, TagGlides = 18, TagRests = 2; /* the hand rests after so many seconds; how fast the words change sides; */ // seconds without a movement after which the words go; they come back with the next one, and when they say something else (order 84)
    bool Speaks((string Verb, string Word, bool Bad) t) { if (t.Verb != _tagVerb) (_tagVerb, _tagSince) = (t.Verb, _real); return _left || _right || _host.Paused && t.Verb is "Two-finger tap" or "Click one of your ships" or "Space bar" /* whoever still learns it reads it as long as he likes */ || _real - Math.Max(_movedAt, _tagSince) < TagRests || _no.Text != null && _real < _no.Until; }

    /// <summary>Those of the chosen ones that a tap on an enemy sends at it: whoever can shoot, and whoever has to come home only when nobody else is chosen. rule: m7-space-battle §19.6 (order 230)</summary>
    int[] Armed() { var can = _chosen.Where(c => _view.Ship(c)?.Armed == true).ToArray(); var go = can.Where(c => !_view.Ship(c).ComesHome).ToArray(); return go.Length > 0 ? go : can; }
    /// <summary>Only small ships of the chosen ones have guns, and that one is armoured: they go for its engines by themselves, close in or from afar. rule: m7-space-battle §10.7, §12.10, §23.1</summary>
    bool Hounds1(Rules.ShipView foe) => foe.Class.Armoured && Armed() is { Length: > 0 } armed && armed.All(c => _view.Ship(c).Class.Small);
    static bool EnginesDead(Rules.ShipView foe) => foe.Systems[(int)Rules.SpaceSystem.Engines] >= Rules.Flight.EnginesOut;
    /// <summary>What a click does there, and why: "CIWS harms only its engines" said what a gun cannot do, stood there with dead engines too, and in Out of the Dust beside "send your Wasps at its engines" (the critic of order 220).</summary>
    (string Word, bool Bad) AtEngines(Rules.ShipView foe, int[] armed)
    {
        string es = armed.Length == 1 ? "es" : "", s = es == "" ? "y" : "ies"; if (foe.Shield > 0) return ($"fl{s} in now, harmless until its shield is down", false); string goes = $"go{es} for its engines";
        if (DutyIs == Rules.SpaceTaskKind.Escort && !OnGuard && Duty.Ships.Contains(foe.Id)) return (goes + ": without them it cannot leave", false); return armed.All(c => Outrun(_view.Ship(c), foe)) ? ($"{goes}, but {(es == "" ? "are" : "is")} slower", true) : (goes + ", the hull is too thick", false);
    }
    /// <summary>It flies away from that ship, and faster than this one can.</summary>
    static bool Outrun(Rules.ShipView s, Rules.ShipView foe) => foe.Motion.Speed > Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) && (double)foe.Motion.VX * (foe.Motion.X - s.Motion.X) + (double)foe.Motion.VY * (foe.Motion.Y - s.Motion.Y) > 0;

    /// <summary>Whoever has no guns or has to come home does not attack with the others: the pointer says before the click with whom it stays, or that it goes on with what it does. rule: m7-space-battle §19.6 (order 230)</summary>
    (string, string, bool)? OnFoe(Rules.ShipView foe) => Foe1(foe) is var (verb, word, bad) ? (verb, And(word, Aside()), bad) : null;
    static string And(params string[] words) => string.Join(", ", words.Where(w => w != ""));
    string Aside()
    {
        var none = _chosen.Except(Armed()).Where(c => _view.Ship(c) != null).ToArray(); if (none.Length == 0 || none.Length == _chosen.Count) return ""; if (PutAside() is { Length: > 0 } put) { var others = none.Where(c => !PutAway(c)).ToArray(); return And(put, others.Length == 0 ? "" : With(others)); } return With(none);
    }
    /// <summary>"the Bond stays hidden": whom he has put out of the way himself no order for several fetches; when they see it, it "stays where it is". Empty: nobody, or he has chosen only such ships. rule: m7-space-battle §19.6 (order 244)</summary>
    string PutAside()
    {
        var put = _chosen.Where(PutAway).ToArray(); if (put.Length == 0 || _chosen.All(c => _view.Ship(c) is null or { ComesHome: true })) return ""; bool seen = put.Any(c => SeenByThem(_view.Ship(c))), one = put.Length == 1;
        return $"{ByClass(put)} {(one ? "stays" : "stay")} {(!seen ? "hidden" : one ? "where it is" : "where they are")}";
    }
    bool SeenByThem(Rules.ShipView s) => (s.SeenBy >> 1 - Side & 1) != 0;
    string With(int[] none)
    {
        var with = Rules.SpaceBattle.WhoGoes(Told(), _chosen).Behind.ToDictionary(o => o.Ship, o => o.Target); foreach (int c in none) if (OrderOf(c) is { Kind: Rules.SpaceOrderKind.Escort, Until: < 0 } o) with[c] = o.Target;
        if (with.Count == 0) return "without " + ByClass(none); bool one = none.Select(c => _log.Ships[c].Class).Distinct().Count() == 1;
        string who = with.Count == none.Length ? ByClass(none) : one ? $"{with.Count} of {none.Length} {_log.Ships[none[0]].Class}s" : ByClass(with.Keys); return $"{who} {(with.Count == 1 ? "stays" : "stay")} with {(with.Values.Distinct().ToArray() is { Length: 1 } friend ? $"the {_log.Ships[friend[0]].Class}" : "the big ships")}";
    }
    /// <summary>"the Bond", "the Bonds", "the Bond and the Bond II", "4 ships".</summary>
    string ByClass(IEnumerable<int> ships) => ships.GroupBy(c => _log.Ships[c].Class).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"the {g.Key}{(g.Count() > 1 ? "s" : "")}").ToArray() is { Length: < 3 } kinds ? string.Join(" and ", kinds) : $"{ships.Count()} ships";
    (string, string, bool)? Foe1(Rules.ShipView foe)
    {
        if (_chosen.Count == 0) return null; if (_chosen.Count == 1 && HoldsBy(_chosen[0]) == foe.Id && _view.Ship(_chosen[0]) is { } holder) return OnHeld(holder, foe); var armed = Armed(); bool already = (armed.Length > 0 ? armed : [.. _chosen]).All(c => GoesAt(c, foe.Id)); string verb = (already ? "Attacking" : "Attack") + (!Hounds1(foe) && _chosen.All(c => ClickManner(c, foe.Id) == Rules.AttackManner.KeepAway) ? " from afar" : ""); bool slow = _shown?.Ways.Any(w => w.TooSlow && w.Order.Target == foe.Id) == true || already && _chosen.Any(c => _view.Ship(c)?.TooSlow == true);
        if (armed.Length == 0) return (verb, (_chosen.Count == 1 ? $"your {_log.Ships[_chosen[0]].Class} has no guns" : "your ships have no guns") + (_chosen.Any(c => _view.Ship(c) is { Class.Batteries.IsDefaultOrEmpty: false }) ? " left" : ""), true); bool engines = Hounds1(foe); if (engines && EnginesDead(foe)) return (verb, "its engines are dead" + (_view.Ships.Any(s => s.Side == Side && !s.Class.Small && s.Armed) ? ": leave it to the big guns" : ", the hull is too thick"), true); /* what does work, as long as somebody there has it (the Admiral, 29 December) */ var wait = StayOut(foe.Id); if (wait.Length == armed.Length) return (verb, $"wait{(wait.Length == 1 ? "s" : "")} until its shield is down", true); if (engines) { var (word, bad1) = AtEngines(foe, armed); return (verb, word, bad1); }
        if (Arrivals(foe.Id) is var (when, bad)) return (verb, when, bad); if (_want.Where(o => o.Until == foe.Id).ToArray() is { Length: > 0 } cover) return (verb, $"{(cover.Select(o => _log.Ships[o.Ship].Class).Distinct().ToArray() is { Length: 1 } kind ? $"the {kind[0]}{(cover.Length == 1 ? " covers" : "s cover")}" : $"{cover.Length} cover")} the {_log.Ships[cover[0].Target].Class} first", false); if (wait.Length > 0) return (verb, $"{(wait.Select(c => _log.Ships[c].Class).Distinct().ToArray() is { Length: 1 } one ? wait.Length == 1 ? $"the {one[0]} waits" : $"the {one[0]}s wait" : $"{wait.Length} wait")} until its shield is down", false); if (slow) return (verb, "it is faster than you", true);
        // the guns that reach it from where they are now, the heavy ones first; else how long it takes until they do
        var kinds = new Dictionary<Rules.GunKind, int>(); foreach (var (ship, lines) in _shown?.Now ?? []) if (_view.Ship(ship) is { } s) foreach (var l in lines) if (l.Enemy == foe.Id && l.With is { } arc) for (int i = 0; i < s.Guns.Length; i++) if (s.Guns[i].Arc == arc && s.Class.Batteries[i].ReachMm >= Gap(s, foe)) kinds[s.Guns[i].Gun] = kinds.GetValueOrDefault(s.Guns[i].Gun) + s.Guns[i].ShellsLeft;
        foreach (var (gun, name) in new[] { (Rules.GunKind.Heavy, "heavy"), (Rules.GunKind.Pulse, "pulse"), (Rules.GunKind.Ciws, "CIWS") }) if (kinds.GetValueOrDefault(gun) is > 0 and int n) return (verb, $"{n} {name} in reach", false);
        var me = _chosen.Select(c => _view.Ship(c)).Where(s => s != null).MinBy(s => Gap(s, foe)); if (me == null) return (verb, "", false); if (_view.TaskHeld.Ship == foe.Id && Takes2(me) is { } takes and not InTime.There) return (verb, takes == InTime.Yes ? "can be there in time" : takes == InTime.Late ? "too late to stop it" : "may come too late", takes != InTime.Yes); float more = Math.Max(0, Gap(me, foe) - me.Class.LongReachMm) / 1e6f; return (verb, more < 0.05f ? "turns its guns there" : $"{more.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} km too far yet", false);
    }
    /// <summary>"first in 20 s, last in 1:25": when three ships or more are sent at one, how far apart they come within reach of it. By fives, so that it does not flicker under a moving pointer. Null: fewer, or their ways are not all laid out yet.</summary>
    (string Words, bool Bad)? Arrivals(int on)
    {
        if (_chosen.Count < 3 || _shown == null) return null; var ways = _shown.Ways.Where(w => w.Order.Kind == Rules.SpaceOrderKind.Attack && w.Order.Target == on && !w.Waits).ToArray(); if (ways.Length < 2 || ways.Any(w => w.Searching && w.Plan == null)) return null; var at = ways.Where(w => w.InRangeAt >= 0 && !w.TooSlow).Select(w => (Math.Max(0, w.InRangeAt - _view.Tick) + 25) / 50 * 5).ToArray(); var late = ways.Where(w => w.TooSlow).Select(w => _log.Ships[w.Order.Ship].Class).ToArray(); if (at.Length == 0 || late.Length == 0 && at.Length < 2) return null; int first = at.Min(), last = at.Max(); string soon = $"first {(first == 0 ? "now" : $"in {Time(first)}")}";
        if (late.Length > 0) return ($"in range {(first == 0 ? "now" : $"in {Time(first)}")}, {(late.Length == 1 ? $"the {late[0]}" : $"{late.Length} of them")} cannot catch it", true); /* "Attack first now, the Mule is too slow" was read four times and still not understood (order 223) */ return (last == 0 ? "all in range now" : first == last ? $"all in range in {Time(first)}" : $"{soon}, last in {Time(last)}", false); static string Time(int s) => s < 60 ? $"{s} s" : $"{s / 60}:{s % 60:00}";
    }
    /// <summary>From hull to hull, as reach is counted, in millimetres; roughly: both seen as round at half their length.</summary>
    static float Gap(Rules.ShipView a, Rules.ShipView b) => Math.Max(0, Place(a.Motion).DistanceTo(Place(b.Motion)) * 1000 - (a.Class.LengthMm + b.Class.LengthMm) / 4f); // of the hulls of the classes: how far guns and beams reach is not counted from the drawn ones. rule: m7-space-battle §6.1 (order 217), §12.2

    /// <summary>Where the words stand: to the right below the pointer, else on whichever side of it is free. They never lie over the news, the lists and the cards; in a corner full of those they stand under or over them.</summary>
    Vector2 Beside(float wide, float high, Vector2 size)
    {
        var all = new[] { _wire, _fleet, _orderBar, _ship, _foe, _balance, _face }.Where(q => q is { On: true } && q.Box.HasArea()).Select(q => q.Box).Concat(_lost.Select(l => l.Box)).Concat(_underClock.HasArea() ? [_underClock] : [] /* all of the lines under the clock: "Hunt the Tender" lay over "Burn the Tender" (the Admiral, 27 December) */).ToArray(); _tagWalls = all; float right = Pointer.X + 22, left = Pointer.X - 14 - wide, under = Pointer.Y + 18, over = Pointer.Y - 14 - high; bool Inside(Vector2 a) => a.X >= 4 && a.Y >= 4 && a.X + wide <= size.X - 4 && a.Y + high <= size.Y - 4;
        var tries = new List<Vector2> { new(right, under), new(left, under), new(right, over), new(left, over) }; foreach (var q in all) foreach (float x in new[] { right, left }) { tries.Add(new(x, q.End.Y + 4)); tries.Add(new(x, q.Position.Y - 4 - high)); } foreach (var q in all) foreach (float y in new[] { under, over }) { tries.Add(new(q.End.X + 6, y)); tries.Add(new(q.Position.X - 6 - wide, y)); }
        // no ring, no hull and no name under the words when one of the four sides is free of them: the side they stand on already first, so that they do not change it without need, and only when the hand rests: while it moves they stay on their side of the pointer ("Click one of your ships" lay across the Writ, 26 December)
        bool runs = _real - _movedAt < TagStill; var hulls = runs ? [] : _s.Ships.Where(s => s.Index != _under && Here(s)).Select(s => { var (mid, r) = Ring(s); float across = s.Long * RingWide / Pixel(); return new Rect2(mid - new Vector2(across, r), new Vector2(across, r) * 2); }).Concat(_nameBoxes).ToArray(); bool Clean(int i) { var b = new Rect2(tries[i].Round(), wide, high); return Inside(b.Position) && !all.Any(q => q.Intersects(b)) && !hulls.Any(q => q.Intersects(b)); }
        if (Clean(_tagSide)) return tries[_tagSide].Round(); for (int i = 0; i < 4; i++) if (Clean(i)) { _tagSide = i; return tries[i].Round(); }
        int beside = tries.Count; foreach (var q in hulls) { foreach (float x in new[] { right, left }) { tries.Add(new(x, q.End.Y + 3)); tries.Add(new(x, q.Position.Y - 3 - high)); } foreach (float y in new[] { under, over }) { tries.Add(new(q.End.X + 5, y)); tries.Add(new(q.Position.X - 5 - wide, y)); } } var near = Enumerable.Range(beside, tries.Count - beside).Where(i => new Rect2(tries[i], wide, high).GetCenter().DistanceTo(Pointer) < 170 * Math.Max(1, Tall) && Clean(i)).ToArray(); if (near.Length > 0) return tries[near.MinBy(i => new Rect2(tries[i], wide, high).GetCenter().DistanceTo(Pointer))].Round(); tries.RemoveRange(beside, tries.Count - beside);
        for (int i = 0; i < tries.Count; i++) { var a = tries[i].Round(); if (Inside(a) && (i < 4 || a.DistanceTo(Pointer) < 260) && !all.Any(q => q.Intersects(new Rect2(a, wide, high)))) return a; } var last = new Vector2(right + wide > size.X - 4 ? left : right, under + high > size.Y - 4 ? over : under); return last.Round();
    }

    /// <summary>For the check: where the words stand from the pointer, in the picture in which they were drawn last; and how often he has sent a ship.</summary>
    public Vector2 TagOff; public long TagShownIn; public static int SentSoFar { get => _done.GetValueOrDefault("move") + _done.GetValueOrDefault("attack"); set => _done["move"] = value; }
    Rect2[] _tagWalls = []; int _tagSide; // the panels round it; and right below the pointer, left below, right above, left above
    void WriteTag(SpacePane p, (string Verb, string Word, bool Bad) t)
    {
        const float Pad = 8, High2 = 25; float wide = SpacePane.Wide(t.Verb) + (t.Word == "" ? 0 : 8 + SpacePane.Wide(t.Word)) + 2 * Pad; var size = Wide; var to = Beside(wide, High2, size) - Pointer; long now = Engine.GetFramesDrawn(); TagOff = now - TagShownIn > 3 || TagOff.DistanceTo(to) < 1.5f ? to : TagOff.Lerp(to, Glide(TagGlides)); TagShownIn = now; bool on(Vector2 off) { var b = new Rect2((Pointer + off).Round(), wide, High2); return !new Rect2(Vector2.Zero, size).Encloses(b) || _tagWalls.Any(q => q.Intersects(b)); } if (on(TagOff) && !on(to)) TagOff = to; var at = (Pointer + TagOff).Round(); // they glide to their new side, they do not hop (order 171: what changes, glides); but never across a panel's words
        p.Fill(at.X, at.Y, wide, High2, new Color(Look.Band, 0.84f)); float x = at.X + Pad; x += p.Words(x, at.Y + 2, t.Verb, t.Bad && t.Word == "" ? Ui.Enemy : Bright); if (t.Word != "") p.Words(x + 8, at.Y + 2, t.Word, t.Bad ? Ui.Enemy : Look.Muted); p.Box = new Rect2(at, new Vector2(wide, High2));
    }
}
