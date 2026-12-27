using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of the squadrons without a ship (board orders 92 and QA-246): --space-trial strays
public partial class SpaceFilm
{
    /// <summary>
    /// First those of the world below: their line, one click for all of them, one of them on the field, Ctrl+A, and what the others obey: go there, guard, attack, go in now, come home. Then those whose carrier dies in the middle of the battle:
    /// they get a line, the news says that they fly on, and they land on the ship that has room. rule: m7-space-battle §14.18
    /// </summary>
    IEnumerable<int> StraysLed()
    {
        foreach (int i in Begin("Mandate(Sickle*3)+Decree+Writ", ["Thresher", "Thresher", "Gleaner", "Gleaner", "Gleaner"], new Nobody())) yield return i;
        int[] Up() => [.. View.Fighters.Where(f => f.Side == View.Side && f.Carrier < 0).Select(f => f.Id)]; int big = Class("Mandate"), decree = Class("Decree"), writ = Class("Writ"), foe = Class("Homeward"); Rules.SpaceOrder Of(int unit) => View.Fighters.First(f => f.Id == unit).Order; int[] all = Up();
        Check("the line names them", _c.FlockLine(true).StartsWith("3 Gleaners, 2 Threshers without a ship. 5 guard the Mandate"), _c.FlockLine(true)); Check("it stands below the ships", _c.FlockAt(true).Y > Mine().Max(s => _c.RowAt(s).Y), $"{_c.FlockAt(true)}"); foreach (int i in Shot("strays-line")) yield return i;
        Hit(Key.Escape); foreach (int i in Go(() => _c.FlockAt(true), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("a click on it takes them all, and no ship", _c.ChosenLoose.Order().SequenceEqual(all.Order()) && _c.Chosen.Count == 0, Who());
        Hit(Key.Escape); yield return 0; Check("Escape lets them go", _c.ChosenLoose.Count == 0, Who()); Check("no ship has lost its number", Mine().Select(_c.KeyOf).Distinct().Count() == Mine().Count() && !Mine().Select(_c.KeyOf).Contains(_c.KeyOfFlock(true)), $"{_c.KeyOfFlock(true)}"); Hit(_c.KeyOfFlock(true)); yield return 0; yield return 0; Check("their number takes them too", _c.ChosenLoose.Count == all.Length, Who());
        // go there, while the battle stands: the line answers at once
        var free = FreeSpot(); foreach (int i in Go(() => free, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0; Check("in the pause the line answers at once", _c.FlockLine(true).EndsWith("5 go there"), _c.FlockLine(true)); foreach (int i in Shot("strays-go")) yield return i; foreach (int i in Ticks()) yield return i;
        Check("they fly there, all to one place", all.All(u => Of(u) is { Kind: Rules.SpaceOrderKind.Move }) && all.Select(u => Of(u).Points[^1]).Distinct().Count() == 1, Orders1()); Check("no ship went along", Mine().All(s => View.Ship(s).Order?.Kind != Rules.SpaceOrderKind.Move), "a ship moves");
        foreach (int i in Wait(1)) yield return i; int one = all[0]; foreach (int i in Go(() => _c.CraftAt(one), 0.1f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("a click on one on the field takes that one", _c.ChosenLoose.Count == 1 && all.Contains(_c.ChosenLoose[0]), Who()); if (_c.ChosenLoose.Count == 1) one = _c.ChosenLoose[0];
        foreach (int i in Go(() => Spot(writ), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Ticks()) yield return i; Check("it guards the ship, the others go on", Of(one) is { Kind: Rules.SpaceOrderKind.Escort } g && g.Target == writ && all.Where(u => u != one).All(u => Of(u).Kind == Rules.SpaceOrderKind.Move), Orders1());
        _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; Check("Ctrl+A takes them along", _c.Chosen.Count == Mine().Count() && _c.ChosenLoose.Count == all.Length, $"{_c.Chosen.Count} ships, {Who()}"); foreach (int i in Shot("strays-all")) yield return i;
        // kept under a number, two points in a row, a box and a double click on the field
        Hit(Key.Escape); Hit(_c.KeyOfFlock(true)); _ctrl = true; Hit(Key.Key9); _ctrl = false; yield return 0; Hit(Key.Escape); yield return 0; Hit(Key.Key9); yield return 0; Check("a number keeps them", _c.ChosenLoose.Count == all.Length && _c.Chosen.Count == 0, Who());
        var p1 = FreeSpot(); foreach (int i in Go(() => p1, 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; var p2 = FreeSpot(); foreach (int i in Go(() => p2, 0.2f)) yield return i; Shift(true); foreach (int i in Click(MouseButton.Right)) yield return i; Shift(false); yield return 0; yield return 0; foreach (int i in Shot("strays-ways")) yield return i; foreach (int i in Ticks()) yield return i; Check("Shift adds a second point to their way", all.All(u => Of(u) is { Kind: Rules.SpaceOrderKind.Move, Points.Length: 2 }), Orders1());
        Hit(Key.Escape); yield return 0; var where = all.Select(_c.CraftAt).Where(p => p.X > 0).ToArray(); if (where.Length > 0)
        {
            Vector2 from = new(where.Min(p => p.X) - 14, where.Min(p => p.Y) - 14), to = new(where.Max(p => p.X) + 14, where.Max(p => p.Y) + 14); bool ships = Mine().Any(s => new Rect2(from, to - from).Grow(40).HasPoint(Spot(s))); foreach (int i in Go(() => from, 0.2f)) yield return i; Mouse(MouseButton.Left, true); foreach (int i in Go(() => to, 0.3f)) yield return i; Mouse(MouseButton.Left, false); yield return 0; yield return 0; Check("a box takes them", _c.ChosenLoose.Count > 0 && (ships || _c.Chosen.Count == 0), $"{Who()} in {from} to {to}");
        }
        // attack: they wait for the shield, told a second time they go in
        Hit(Key.Escape); Hit(_c.KeyOfFlock(true)); foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 1_500_000))); while (!View.Ships.Any(s => s.Id == foe) && _c.Clock < 200) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (!View.Ships.Any(s => s.Id == foe)) { Check("the enemy comes in sight", false, $"{_c.Clock:0} s"); yield break; }
        if (!_c.Paused) Hit(Key.Space); Over(_c.Scene.Ships[foe].Flight.Place(_c.Clock), 9000, 0); yield return 0; yield return 0; Check("they are still chosen", _c.ChosenLoose.Count == all.Length, Who()); foreach (int i in Go(() => Spot(foe), 0.2f)) yield return i; foreach (int i in Shot("strays-strike")) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Ticks()) yield return i; Check("they are sent at the enemy", all.All(u => Of(u) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe), Orders1()); Check("and nobody goes in under its shield", View.Fighters.All(f => !f.GoesIn), Orders1());
        foreach (int i in Go(() => Spot(foe), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Ticks()) yield return i; Check("told a second time they go in now", Up().All(u => View.Fighters.First(f => f.Id == u).GoesIn), Orders1());
        // home: only as many as there is room for
        int room = Mine().Sum(s => View.FreePlaces(View.Ship(s))); Check("there is room for them", room >= 1, $"{room}"); Hit(Key.L); yield return 0; yield return 0; int called = System.Math.Min(room, Up().Length); foreach (int i in Ticks()) yield return i; Check("so many come home as there is room for", Up().Count(u => Of(u)?.Kind == Rules.SpaceOrderKind.Recall) == called, $"room for {room}: {Orders1()}"); foreach (int i in Shot("strays-home")) yield return i;
        for (float until = _c.Clock + 90; _c.Clock < until && Up().Length > all.Length - called;) { if (_c.Paused) Hit(Key.Space); yield return 0; } Check("they belong to the ship they landed on", Up().Length <= all.Length - called && View.Fighters.Count(f => f.Side == View.Side && f.Carrier >= 0) >= 3 + called, $"{Up().Length} without a ship"); yield return 0; yield return 0; Check("and the news says so", _c.NewsSays("aboard your"), string.Join(" / ", _c.Corner));

        // a carrier dies, and its squadrons are out
        foreach (int i in Begin("Decree(Gleaner*2)+Mandate", [], null, 90)) yield return i; decree = Class("Decree"); big = Class("Mandate"); foreach (int i in Choose(decree)) yield return i; Hit(Key.L); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(3)) yield return i; Check("nobody is without a ship yet", _c.FlockLine(false) == "" && _c.FlockLine(true) == "", _c.FlockLine(false));
        _c.Host.Give(Rules.SpaceOrder.Move(decree, (0, 0))); while (View.Ship(decree) != null && View.Result == null && _c.Clock < 300) { if (_c.Paused) Hit(Key.Space); yield return 0; } int flew = View.Fighters.Count(f => f.Side == View.Side && f.Carrier == decree); if (View.Ship(decree) != null || flew == 0 || View.Result != null) { Check("the Decree falls and somebody flies on", false, $"{_c.Clock:0} s, {flew}"); yield break; }
        yield return 0; yield return 0; Check("the news says that they fly on", _c.NewsSays(flew == 1 ? "One of its squadrons flies on" : $"{flew} of its squadrons fly on"), string.Join(" / ", _c.Corner)); Check("they have a line now", _c.FlockLine(false).StartsWith($"{flew} Gleaner{(flew == 1 ? "" : "s")} without a carrier"), _c.FlockLine(false)); foreach (int i in Shot("strays-orphans")) yield return i;
        if (_c.Chosen.Count > 0) Hit(Key.Escape); Hit(_c.KeyOfFlock(false)); yield return 0; yield return 0; Check("their number takes them", _c.ChosenLoose.Count == flew, Who()); Hit(Key.L); foreach (int i in Ticks()) yield return i; for (float until = _c.Clock + 60; _c.Clock < until && View.Ship(big) != null && View.Fighters.Any(f => f.Side == View.Side && f.Carrier == decree);) { if (_c.Paused) Hit(Key.Space); yield return 0; } Check("and they land on the other ship", !View.Fighters.Any(f => f.Side == View.Side && f.Carrier == decree) && View.Fighters.Any(f => f.Carrier == big), Orders1());

        IEnumerable<int> Begin(string own, ImmutableArray<string> based, Rules.ISpaceCommander foes, int hurt = 0)
        {
            var mine = Rules.SpaceFleet.Parse(own); if (hurt > 0) mine = mine with { Ships = mine.Ships.SetItem(0, mine.Ships[0] with { HullMilli = 1_800_000 * (100 - hurt) / 100 }) }; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "strays", Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Against = foes, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "shallows"), Fleets = [mine, Rules.SpaceFleet.Parse(Opt("foe", hurt > 0 ? "Rake*2" : "Homeward+Hauler"))], Based = based } }); MoveChild(_c, 0);
            while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        }
        int Class(string name) => _c.Log.Ships.First(s => s.Class == name).Id; string Who() => $"{_c.ChosenLoose.Count} squadrons, {_c.Chosen.Count} ships"; string Orders1() => string.Join(", ", View.Fighters.Where(f => f.Side == View.Side).Select(f => $"{f.Class.Name} {f.Id} of {f.Carrier}: {f.Order?.Kind.ToString() ?? "-"} {f.Order?.Target}{(f.GoesIn ? " now" : "")}{(f.Lands ? " lands" : "")}"));
        IEnumerable<int> Ticks() { bool stood = _c.Paused; if (stood) Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; if (stood) Hit(Key.Space); yield return 0; }
        IEnumerable<int> Shot(string name) { if (Opt("shots", "") != "") foreach (int i in Keep(name)) yield return i; }
    }
}
