using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of three things a hand does while the picture is in its way (orders 83 to 85): --space-trial behind setup=two-lamps from=100 [part=panel|ride|rest]; and of the arrow for one that comes out of the Deep outside the picture: setup=what-the-hand-left part=came
public partial class SpaceFilm
{
    /// <summary>The late ships of the other side come out of the Deep while the picture shows another part of the field: an arrow at its edge names one of them within a second, is gone when its time is over, and a click on it brings the picture there.</summary>
    IEnumerable<int> Came()
    {
        foreach (int i in Fresh(_c.Setup, (ulong)F("seed", 1), true, false)) yield return i; _c.StopsForDying = false; if (_c.Paused) Hit(Key.Space); float from = F("from", 0); while (View.Result == null && _c.Clock < 420 && !_c.Log.Arrivals.Any(a => a.At > from && !_c.Log.Ships[a.Ship].Hand)) { yield return 0; if (_c.Paused) Hit(Key.Space); }
        var came = _c.Log.Arrivals.Where(a => a.At > from && !_c.Log.Ships[a.Ship].Hand).ToArray(); Check("late ships of theirs came", came.Length > 0, $"{_c.Clock:0.0} s"); if (came.Length == 0) yield break; var away = came[0].Place + (came[0].Place.Length() < 1 ? Vector3.Right : -came[0].Place.Normalized()) * 14000;
        float told = -1, last = -1; bool looks = false, clicked = false; string says = ""; int ship = -1; float t0 = came[0].At; while (_c.Clock - t0 < SpaceCommand.CameStays + 3 && View.Result == null)
        {
            if (!clicked) Over(away, 8000, 0); yield return 0; if (_c.Paused) Hit(Key.Space); var marks = _c.EdgeMarks.Where(m => _c.Log.Arrivals.Any(a => a.Ship == m.Ship && a.At >= t0) && _c.WordsOn(m.Ship).Contains("out of the Deep")).ToArray();
            if (marks.Length > 0) { if (told < 0) told = _c.Clock - t0; last = Mathf.Max(last, marks.Max(m => _c.Clock - _c.Log.Arrivals.Last(a => a.Ship == m.Ship).At)) /* each by its own time: they come one after the other */; ship = marks[0].Ship; if (!looks && _c.Clock - t0 > 1) { looks = true; foreach (int i in Go(() => _c.EdgeMarks.FirstOrDefault(m => m.Ship == ship).At, 0.2f)) yield return i; var stood = _at; foreach (int i in Wait(0.3f)) yield return i; var lies = _c.EdgeMarks.FirstOrDefault(m => m.Ship == ship); Check("it lies still under the hand", lies.Box.HasPoint(stood), $"{stood}, now at {lies.At}"); says = _c.WordsOn(ship) + " | " + _c.TagSays; if (Opt("shots", "") != "") foreach (int i in Keep("came")) yield return i; if (Opt("click", "") == "1") { foreach (int i in Click(MouseButton.Left)) yield return i; clicked = true; } } }
        }
        Check("an arrow at the edge within a second", told is >= 0 and <= 1, $"{told:0.0} s"); Check("its words name the ship and say where it comes from, those at the pointer what a click does", ship >= 0 && says.StartsWith(_c.Log.Ships[ship].Class) && says.Contains("out of the Deep |") && says.Contains("Look there"), says); if (clicked) { var at = _c.Log.Arrivals.First(a => a.Ship == ship).Place; Check("a click brings the picture there", _c.Shows(at), $"{_c.Eye.Look} for {at}"); } else Check("and gone when its time is over", last <= SpaceCommand.CameStays + 0.1f, $"{last:0.0} s");
    }
    /// <summary>`part=joins setup=river-of-stone`: he sends a ship without guns home, and the big one that waited comes: the battle stops once, says so, shows it and has the Admiral say it; the first enemy keeps his own stop, their Admiral his face. With home=0 he keeps them all: nothing stops for a ship that has not come. rule: m7-space-battle §32.2</summary>
    IEnumerable<int> Joins1()
    {
        foreach (int i in Fresh(Opt("setup", "river-of-stone"), (ulong)F("seed", 1), false, true)) yield return i; bool home = F("home", 1) > 0; int side = _c.Side; int goes = Mine().First(i => View.Ship(i).Class.Batteries.IsEmpty); if (home) _c.Host.Give(Rules.SpaceOrder.Retreat(goes)); if (_c.Paused) Hit(Key.Space); yield return 0;
        int stops = 0, mine = 0, theirs = 0; bool stood = false, shown = false, faced = false, foe = false; string says = "", line = ""; while (View.Result == null && _c.Clock < 110 && theirs == 0)
        {
            yield return 0; if (!_c.Paused) { stood = false; continue; } if (stood) continue; stood = true; stops++; int ship = _c.Joins; bool his = _c.WaitsSays.StartsWith("Your ", StringComparison.Ordinal);
            for (float t = 0; t < 3; t += Dt) { yield return 0; if (_c.FaceNow is { } f) { if (his && f.Side == side) { faced = true; line = f.Line; } if (!his && f.Side != side) foe = true; } } if (his) { mine++; says = _c.WaitsSays; shown = ship >= 0 && _c.InPicture(ship); if (Opt("shots", "") != "") foreach (int i in Keep("joins")) yield return i; } else theirs++; Hit(Key.Space); yield return 0;
        }
        if (!home) { Check("he kept them all: no stop for one that has not come", mine == 0, $"{mine} of {stops}"); yield break; }
        string big = _c.Joins < 0 ? "?" : _c.Log.Ships[_c.Joins].Class; Check("the ship he waited for stops the battle, once", mine == 1 && says == $"Your {big} is here. Space goes on", $"{mine} times: \"{says}\""); Check("it is in the picture", shown, big); Check("his Admiral says it", faced && line == $"The {big} is here.", line); Check("the first enemy has his own stop after it", theirs == 1, $"{theirs}, {_c.Clock:0} s");
        for (float t = 0; !foe && t < 6 && View.Result == null && _c.Clock < 160; t += _c.FlagOf(1 - side) >= 0 ? Dt : 0) { yield return 0; if (_c.Paused) Hit(Key.Space); foe |= _c.FaceNow is { } f && f.Side != side; } if (_c.FlagOf(1 - side) < 0 && !foe) GD.Print("     their flagship did not come into sight"); else Check("their Admiral's face comes when their flagship is seen", foe, $"{_c.Clock:0} s");
    }
    /// <summary>`part=bow setup=what-the-hand-left`: what "from behind" is for and what it costs (the Admiral, 28 December, 19:43): the words at the pointer and at the button say it with and without a second big ship before that bow, and advise nothing; small ships have their own.</summary>
    IEnumerable<int> ForEngines()
    {
        const string Says = "for its engines, out of reach on the way round"; foreach (int i in Fresh(Opt("setup", "what-the-hand-left"), (ulong)F("seed", 1), false, true)) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; bool Big(int i) => View.Ship(i) is { Class.Small: false }; IEnumerable<int> Bigs() => Mine().Where(Big); int foe = -1; foreach (int i in All1()) yield return i;
        while (foe < 0 && View.Result == null && _c.Clock < 200) { yield return 0; if (_c.Paused) Hit(Key.Space); foe = Foes().Where(f => Big(f) && Clear(Spot(f))).DefaultIfEmpty(-1).First(); } if (foe < 0 || Bigs().Count() < 2) { Check("a big enemy in sight and two big ships", false, $"{foe}, {Bigs().Count()}"); yield break; } if (!_c.Paused) Hit(Key.Space); Draws(true); yield return 0; int one = Bigs().First(), two = Bigs().Skip(1).First(), small = Mine().Where(i => !Big(i)).DefaultIfEmpty(-1).First();
        foreach (int i in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Stop(i)); yield return 0; string tag = ""; IEnumerable<int> Points() { foreach (int i in Go(FreeSpot, 0.1f)) yield return i; foreach (int i in Go(() => Spot(foe), 0.1f)) yield return i; for (int k = 0; k < 6; k++) yield return 0; tag = _c.TagSays; }
        IEnumerable<int> Behind1() { for (int k = 0; k < 3 && _c.MannerNow(_c.Chosen[0]) != Rules.AttackManner.FromBehind; k++) { Hit(Key.N); yield return 0; yield return 0; } }
        foreach (int i in Choose(one)) yield return i; foreach (int i in Points()) yield return i; Check("close in: not a word of it", !tag.Contains(Says), tag); foreach (int i in Behind1()) yield return i; foreach (int i in Points()) yield return i; Check("from behind: the pointer says what it is for and what it costs", tag.Contains("from behind") && tag.Contains(Says), tag); bool Button() => _c.PowerWords("Attack", View.Ship(one)) is var w && w.Contains("for the engines") && w.Contains("out of reach on the way round") && !w.Contains("another", StringComparison.OrdinalIgnoreCase); Check("and the button, without advice", Button(), _c.PowerWords("Attack", View.Ship(one))); foreach (int i in Keep("bow-alone")) yield return i;
        foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; foreach (int i in Points()) yield return i; Check("on its way there: how far it is", tag.Contains("Attacking from behind") && !tag.Contains(Says), tag);
        foreach (int i in Choose(two)) yield return i; foreach (int i in Points()) yield return i; Check("the second one, close in: not a word", !tag.Contains(Says), tag); foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("it goes there", _c.NewestOf(two) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe, $"{_c.NewestOf(two)?.Kind}");
        foreach (int i in Choose(one)) yield return i; Hit(Key.X); yield return 0; yield return 0; foreach (int i in Points()) yield return i; Check("from behind was for one attack: a plain click is a plain one again (order 223)", tag.StartsWith("Attack ") && !tag.Contains("behind"), tag); foreach (int i in Behind1()) yield return i; foreach (int i in Points()) yield return i; Check("another one is at its bow: the same words", tag.Contains("Attack from behind") && tag.Contains(Says), tag); Check("the same at the button", Button(), _c.PowerWords("Attack", View.Ship(one))); foreach (int i in Keep("bow-held")) yield return i;
        if (small >= 0) { foreach (int i in Choose(small)) yield return i; foreach (int i in Behind1()) yield return i; _c.Host.Give(Rules.SpaceOrder.Stop(two)); yield return 0; foreach (int i in Points()) yield return i; Check("a small one from behind: other business", !tag.Contains(Says), $"{View.Ship(small)?.Class.Name}: {tag}"); }
    }

    /// <summary>A ship under the panel takes the click; under the list the lines keep theirs. A click while the camera rides means the ship that was under the pointer, and the ride is over. The words at the pointer go after two seconds and come back with the next movement.</summary>
    IEnumerable<int> Behinds()
    {
        if (Opt("part", "") == "came") { foreach (int i in Came()) yield return i; yield break; } if (Opt("part", "") == "joins") { foreach (int i in Joins1()) yield return i; yield break; } if (Opt("part", "") == "bow") { foreach (int i in ForEngines()) yield return i; yield break; }
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } for (int k = 0; k < 40 && !Foes().Any(); k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; } if (!_c.Paused) Hit(Key.Space); yield return 0; string part = Opt("part", ""); bool Does(string p) => part is "" || part == p;
        for (int n = 0; Does("panel") && n < 24 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); if (mine.Length == 0) break; int own = mine[n % mine.Length]; foreach (int i in Choose(own)) yield return i; foreach (int i in Wait(0.3f)) yield return i;
            var others = View.Ships.Where(s => s.Id != own).Select(s => s.Id).ToArray(); if (others.Length == 0) break; int on = others[n / 2 % others.Length]; bool foe = Foes().Contains(on); var at = _c.Scene.Ships[on].Flight.Place(_c.Clock);
            // the camera so that the ship lies under the panel at the lower right, or under a line of the list at the lower left
            bool list = n % 4 == 3; int line = mine[(n + 1) % mine.Length]; var box = list ? _c.ListBox : _c.PanelBox; var goal = list ? _c.RowAt(line) : box.Position + box.Size * new Vector2(Any(0.25f, 0.75f), Any(0.3f, 0.7f)); float wide = Any(6000, 9000); Over(at, wide, 0); yield return 0; yield return 0; for (int k = 0; k < 6; k++) { var off = _c.FieldAt(Spot(on)) - _c.FieldAt(goal); Over(_c.Eye.Look + off, wide, 0); yield return 0; yield return 0; }
            if (!box.HasPoint(Spot(on))) continue; foreach (int i in Go(() => Spot(on), 0.2f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; if (!(list ? _c.ListBox : _c.PanelBox).HasPoint(_at)) continue; if (Opt("shots", "") != "") foreach (int i in Keep($"behind-{n:00}")) yield return i;
            if (list) { foreach (int i in Go(() => _c.RowAt(line), 0.1f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("a line of the list keeps its click", _c.Chosen.Count == 1 && _c.Chosen.Contains(line), $"line {line}, ship {on} behind it: {string.Join(",", _c.Chosen)}"); continue; }
            Check("no hole in the shade is so big that the words lose their ground", _c.Holes.All(h => h <= 100), $"{string.Join(" ", _c.Holes.Select(h => $"{h:0}"))}"); Check("the ship under the panel is meant", _c.Pointed == on, $"ship {on} at {Spot(on)}, pointer {_at}: {_c.PointerOn}"); if (_c.Pointed != on) continue; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.2f)) yield return i; var o = _c.NewestOf(own);
            Check("the click reaches it", o != null && o.Target == on && o.Kind == (foe ? Rules.SpaceOrderKind.Attack : Rules.SpaceOrderKind.Escort) || _c.Refused != null, $"ship {own} on {on}: {o?.Kind} {o?.Target}");
        }
        for (int n = 0; Does("ride") && n < 20 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); var foes = Foes().ToArray(); if (mine.Length == 0 || foes.Length == 0) break; int own = mine[n % mine.Length], on = foes[n / 2 % foes.Length]; foreach (int i in Choose(own)) yield return i; var at = _c.Scene.Ships[on].Flight.Place(_c.Clock); Over(at + new Vector3(Any(-1500, 1500), 0, Any(-900, 900)), 8000, 0); yield return 0; yield return 0;
            foreach (int i in Go(() => Spot(on), 0.2f)) yield return i; if (_c.Pointed != on) continue; _c.Eye.Go(look: _c.Eye.Look + new Vector3(Any(-1, 1) > 0 ? 3000 : -3000, 0, 1500)); int late = 0; while (late++ < 12 && _c.Pointed == on && Spot(on).DistanceTo(_at) < 3) yield return 0; foreach (int i in Go(() => Spot(on), 0.05f)) yield return i;
            bool rode = _c.Eye.Rides, was = _c.Pointed == on; Mouse(MouseButton.Right, true); foreach (int i in Wait(0.15f)) yield return i; bool rests = !_c.Eye.Rides; Mouse(MouseButton.Right, false); foreach (int i in Wait(0.2f)) yield return i; if (!rode || !was) continue; var o = _c.NewestOf(own);
            Check("a click during a ride means the ship", o is { Kind: Rules.SpaceOrderKind.Attack } && o.Target == on || _c.Refused != null, $"ship {own} on {on}: {o?.Kind} {o?.Target}"); Check("and ends the ride", rests, "");
        }
        for (int n = 0; Does("rest") && n < 6; n++)
        {
            foreach (int i in Choose(Mine().First())) yield return i; var p = FreeSpot(); foreach (int i in Go(() => p, 0.2f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; Check("words at the pointer", _c.TagShows, _c.TagSays); foreach (int i in Wait(2.2f)) yield return i; Check("they go when it rests", !_c.TagShows, _c.TagSays); foreach (int i in Go(() => p + new Vector2(5, 3), 0.1f)) yield return i; yield return 0; Check("they come back", _c.TagShows, _c.TagSays);
        }
    }
}
