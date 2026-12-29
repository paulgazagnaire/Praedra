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
    /// <summary>`part=once setup=what-the-hand-left`: "from afar" chosen with N is for one attack, and a plain click is a plain one again, also on another enemy while it still attacks the first (the Admiral, 28 December, order 223).</summary>
    IEnumerable<int> ForOneAttack()
    {
        foreach (int i in Fresh(Opt("setup", "what-the-hand-left"), (ulong)F("seed", 1), false, true)) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; bool Big(int i) => View.Ship(i) is { Class.Small: false }; int foe = -1; foreach (int i in All1()) yield return i;
        while (foe < 0 && View.Result == null && _c.Clock < 200) { yield return 0; if (_c.Paused) Hit(Key.Space); foe = Foes().Where(f => Big(f) && Clear(Spot(f))).DefaultIfEmpty(-1).First(); } if (foe < 0 || !Mine().Any(Big)) { Check("a big enemy in sight and a big ship", false, $"{foe}"); yield break; } if (!_c.Paused) Hit(Key.Space); Draws(true); yield return 0; int one = Mine().First(Big);
        foreach (int i in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Stop(i)); yield return 0; string tag = ""; IEnumerable<int> Points() { foreach (int i in Go(FreeSpot, 0.1f)) yield return i; foreach (int i in Go(() => Spot(foe), 0.1f)) yield return i; for (int k = 0; k < 6; k++) yield return 0; tag = _c.TagSays; }
        foreach (int i in Choose(one)) yield return i; foreach (int i in Points()) yield return i; Check("a plain click attacks close in", tag.StartsWith("Attack ") && !tag.Contains("afar"), tag); Hit(Key.N); yield return 0; yield return 0; foreach (int i in Points()) yield return i; Check("after N the pointer says from afar", tag.StartsWith("Attack from afar"), tag);
        foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("and so the order goes out", _c.NewestOf(one) is { Kind: Rules.SpaceOrderKind.Attack, Manner: Rules.AttackManner.KeepAway } o && o.Target == foe, $"{_c.NewestOf(one)?.Kind} {_c.NewestOf(one)?.Manner}"); foreach (int i in Points()) yield return i; Check("on its way there it says so too", tag.StartsWith("Attacking from afar"), tag);
        Hit(Key.X); yield return 0; yield return 0; foreach (int i in Points()) yield return i; Check("it was for one attack: a plain click is a plain one again", tag.StartsWith("Attack ") && !tag.Contains("afar"), tag);
        _c.Host.Give(Rules.SpaceOrder.Attack(one, foe, Rules.AttackManner.KeepAway)); int first = foe, other = -1; float t0 = _c.Clock; while (other < 0 && View.Result == null && _c.Clock - t0 < 120 && View.Ship(one) != null) { if (_c.Paused) Hit(Key.Space); yield return 0; other = Foes().Where(f => f != first && Clear(Spot(f))).DefaultIfEmpty(-1).First(); } if (!_c.Paused) Hit(Key.Space); yield return 0; if (other < 0 || _c.NewestOf(one)?.Target != first) { GD.Print("     no second enemy in sight while the first is attacked"); yield break; }
        foe = other; foreach (int i in Choose(one)) yield return i; foreach (int i in Points()) yield return i; Check("another enemy, while it attacks the first from afar: a plain click is a plain one", tag.StartsWith("Attack ") && !tag.Contains("afar"), tag);
    }

    /// <summary>`part=small [setup=out-of-the-dust]`: what the pointer says when only small ships are chosen and it is on a big one: with its shield up, low and down, and with dead engines; a ship without guns has its own words; "from afar" is offered to nobody for whom it does nothing (order 220, its critic).</summary>
    IEnumerable<int> SmallAtBig()
    {
        string setup = Opt("setup", ""); if (setup != "") { foreach (int i in Fresh(setup, (ulong)F("seed", 1), false, true)) yield return i; }
        else { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "small at big", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "belt"), Fleets = [Rules.SpaceFleet.Of("Mandate", "Mandate", "Writ", "Writ", "Bond"), Rules.SpaceFleet.Of("Rake")] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; }
        Draws(false); _c.StopsForDying = false; bool Big(int i) => View.Ship(i) is { Class.Small: false }; int[] Armed(bool small) => Mine().Where(i => Big(i) != small && !View.Ship(i).Class.Batteries.IsDefaultOrEmpty).ToArray(); int bond = Mine().Where(i => View.Ship(i).Class.Batteries.IsDefaultOrEmpty).DefaultIfEmpty(-1).First(); var task = View.Scene.Task; bool Prey(int i) => task != null ? task.Ships.Contains(i) : Big(i);
        foreach (int i in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(i, task != null ? (View.Scene.Ships[task.Ships[0]].X * (Big(i) ? 8 : 4) / 10, View.Scene.Ships[task.Ships[0]].Y * (Big(i) ? 8 : 4) / 10) /* most of the way to where it starts, the small ones behind */ : (-View.Ship(i).Motion.Xmm / 10, -View.Ship(i).Motion.Ymm / 10))); int foe = -1; while (foe < 0 && View.Result == null && _c.Clock < 240) { if (_c.Paused) Hit(Key.Space); yield return 0; foe = Foes().Where(Prey).DefaultIfEmpty(-1).First(); } if (foe < 0 || Armed(true).Length == 0) { Check("a big enemy in sight, and a small ship", false, $"{foe} after {_c.Clock:0} s, {View.Result?.Reason}, small ones {Armed(true).Length}, in sight {string.Join(" ", Foes().Select(f => View.Ship(f)?.Class.Name))}"); yield break; }
        string tag = ""; int Hits() => View.Ship(foe).Systems[(int)Rules.SpaceSystem.Engines]; long Percent() => View.Ship(foe).Shield * 100 / View.Ship(foe).Class.ShieldMilli;
        IEnumerable<int> Says(string state, string words, params int[] who)
        {
            if (!_c.Paused) Hit(Key.Space); Draws(true); yield return 0; foreach (int i in Choose(who[0])) yield return i; foreach (int more in who.Skip(1)) { Shift(true); Hit(_c.KeyOf(more)); Shift(false); yield return 0; } Over(_c.Scene.Ships[foe].Flight.Place(_c.Clock), 7000, 0); yield return 0; yield return 0; foreach (int i in Go(FreeSpot, 0.1f)) yield return i; foreach (int i in Go(() => Spot(foe), 0.1f)) yield return i; for (int k = 0; k < 10; k++) yield return 0; tag = _c.TagSays;
            Check($"{state}: \"{words}\"", tag.Contains(words) && !tag.Contains("afar"), $"{string.Join("+", _c.Chosen.Select(c => _c.Log.Ships[c].Class))}, shield {Percent()}%, engines hit {Hits()}: \"{tag}\""); if (Opt("shots", "") != "") foreach (int i in Keep($"small-{state.Replace(' ', '-')}")) yield return i; Draws(false);
        }
        int one = Armed(true)[0]; foreach (int i in Says("shield up", "until its shield is down", one)) yield return i; if (bond >= 0) { foreach (int i in Says("no guns", "your Bond has no guns", bond)) yield return i; foreach (int i in Says("one of them without guns", "until its shield is down", one, bond)) yield return i; }
        Draws(true); foreach (int i in Choose(one)) yield return i; Hit(Key.N); yield return 0; yield return 0; Check("N says for whom it is", _c.Helps.Contains("only small ships"), _c.Helps); foreach (int i in Says("after N the same", "until its shield is down", one)) yield return i;
        Draws(true); Mouse(MouseButton.Right, true); foreach (int i in Wait(0.5f)) yield return i; var ring = _c.MenuShows.Select(m => m.Name).ToArray(); int offers = _c.Offered; Mouse(MouseButton.Right, false); foreach (int i in Wait(0.2f)) yield return i; Check("the ring has nothing but the attack to offer, so it does not come up", ring.Length == 0 && offers == 1, $"{offers}: {string.Join(", ", ring)}"); Draws(false);
        foreach (int i in Armed(true)) _c.Host.Give(Rules.SpaceOrder.Stop(i)); foreach (int i in Armed(false)) _c.Host.Give(Rules.SpaceOrder.Attack(i, foe)); bool low = false, down = false, dead = false; float t0 = _c.Clock;
        while (View.Result == null && !dead && _c.Clock - t0 < 400 && !_c.Log.Deaths.Any(d => d.Ship == foe))
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; if (View.Ship(foe) == null) continue; if (View.Ship(one) == null) { if (Armed(true).Length == 0) break; one = Armed(true)[0]; }
            if (!low && Percent() is > 3 and < 45) { low = true; foreach (int i in Says("shield low", "flies in now, harmless until its shield is down", one)) yield return i; }
            if (!down && View.Ship(foe).Shield == 0 && Hits() < Rules.Flight.EnginesOut) { down = true; if (!_c.Paused) Hit(Key.Space); yield return 0; var at = View.Ship(foe).Motion; var me = View.Ship(one); bool away = at.Speed > me.Class.TopSpeed && new Vector2(at.VX, at.VY).Dot(new Vector2(at.X - me.Motion.X, at.Y - me.Motion.Y)) > 0; foreach (int i in Says("shield down", task != null ? "goes for its engines: without them it cannot leave" : away ? "goes for its engines, but is slower" : "goes for its engines, the hull is too thick", one)) yield return i; }
            if (down && task == null) { _c.Host.Lame(foe); while (View.Ship(foe) != null && Hits() < Rules.Flight.EnginesOut && View.Result == null) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (View.Ship(foe) == null) break; dead = true; foreach (int i in Says("engines dead", "its engines are dead: leave it to the big guns", one)) yield return i; } if (down) break;
        }
        Check("the shield was seen low and down, and then the engines were dead", low && down && (dead || task != null), $"low {low}, down {down}, dead {dead}, {_c.Clock:0} s");
    }

    /// <summary>A ship under the panel takes the click; under the list the lines keep theirs. A click while the camera rides means the ship that was under the pointer, and the ride is over. The words at the pointer go after two seconds and come back with the next movement.</summary>
    IEnumerable<int> Behinds()
    {
        if (Opt("part", "") == "came") { foreach (int i in Came()) yield return i; yield break; } if (Opt("part", "") == "joins") { foreach (int i in Joins1()) yield return i; yield break; } if (Opt("part", "") == "small") { foreach (int i in SmallAtBig()) yield return i; yield break; } if (Opt("part", "") == "once") { foreach (int i in ForOneAttack()) yield return i; yield break; }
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
