using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The checks of order 143: --space-trial hunt setup=no-cover seeds=1,2 [part=start|lost|back]
public partial class SpaceFilm
{
    IEnumerable<int> Hunting()
    {
        string part = Opt("part", ""), setup = _c.Setup; foreach (ulong seed in Opt("seeds", "1").Split(',').Select(ulong.Parse))
        {
            if (part is "" or "start") foreach (int i in FromTheStart(setup, seed)) yield return i; if (part is "" or "lost") foreach (int i in HuntsLost(setup, seed)) yield return i; if (part is "" or "back") foreach (int i in ComesAgain(setup, seed)) yield return i;
        }
        if (part is "" or "start" or "lost") Check("somebody was hunted", _hunts1 > 0, $"{setup}: {_hunts1}"); if (part is "" or "back") Check("a big one came back and the battle stopped for it", _stops1 > 0, $"{setup}: {_stops1}"); // a trial in which nothing happens has tried nothing
    }
    int _hunts1, _stops1;
    IEnumerable<int> Fresh(string setup, ulong seed, bool led, bool stops) { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = stops, ByHand = Dt, Led = led, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; }
    IEnumerable<int> All1() { if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; yield return 0; }
    Vector2 MarkOn(int ship) => _c.Scene.Cam.UnprojectPosition(View.Marks.First(m => m.Id == ship) is var m ? SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm) : default);
    int[] Shooters() => Mine().Where(i => View.Ship(i).Class.LongReachMm > 0).ToArray();

    /// <summary>Real hands: all ships, the pointer on the mark, the right button. Then every ship that can shoot has the attack, and nobody a flight to a place.</summary>
    IEnumerable<int> Sends(int lost, string how)
    {
        string name = _c.Log.Ships[lost].Class; foreach (int i in All1()) yield return i; var at = View.Marks.First(m => m.Id == lost); Over(SpaceLog.Place(at.Motion.Xmm, at.Motion.Ymm) with { Y = 0 }, 9000, 0); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Go(() => MarkOn(lost), 0.3f)) yield return i;
        foreach (int i in Wait(2.5f)) yield return i; foreach (int i in Go(() => MarkOn(lost) + new Vector2(2, 2), 0.1f)) yield return i; yield return 0; Check("the hand says what the click does", _c.TagSays.StartsWith($"Hunt the {name}"), $"{how}: \"{_c.TagSays}\""); Check("with the time it takes", System.Text.RegularExpressions.Regex.IsMatch(_c.TagSays, @"\d s\b"), $"{how}: \"{_c.TagSays}\", {_c.Asked}"); foreach (int i in Keep($"hunt-{how}-1")) yield return i;
        _hunts1++; int before = _c.Given; var those = Shooters(); foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("one order for each ship that can shoot", _c.Given == before + those.Length, $"{how}: {_c.Given - before} for {those.Length}"); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i;
        foreach (int s in those) Check("it is an attack on that ship", View.Ship(s)?.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == lost, $"{how}, {View.Ship(s)?.Class.Name}: {View.Ship(s)?.Order?.Kind} {View.Ship(s)?.Order?.Target}, refused \"{_c.Refused}\""); if (View.Ship(lost) == null && View.Marks.Any(m => m.Id == lost)) foreach (int s in those) Check("the list says it", _c.RowSays(s).StartsWith($"Hunting the {name}") || _c.RowSays(s).StartsWith("Held up") || _c.RowSays(s).StartsWith("Making way"), $"{how}: {_c.RowSays(s)}");
    }
    /// <summary>Until it is seen or its place turns out to be empty: then they attack it, or a line says so and they lie still.</summary>
    IEnumerable<int> Ends(int lost, string how)
    {
        string name = _c.Log.Ships[lost].Class; var those = Shooters(); float t0 = _c.Clock; bool shot = false; while (_c.Clock - t0 < 300 && View.Result == null && View.Ship(lost) == null && View.Marks.Any(m => m.Id == lost)) { yield return 0; if (!shot && _c.Clock - t0 > 8) { shot = true; foreach (int i in Keep($"hunt-{how}-2")) yield return i; } }
        those = those.Where(s => View.Ship(s) != null).ToArray(); if (View.Result != null || those.Length == 0) { GD.Print($"     {how}: the battle ended first"); yield break; }
        if (View.Ship(lost) != null) { foreach (int i in Wait(0.5f)) yield return i; if (View.Ship(lost) == null) yield break; Check("they attack it as soon as it is seen", those.Where(s => View.Ship(s) != null).All(s => View.Ship(s).Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == lost), $"{how}: {string.Join(", ", those.Select(s => $"{View.Ship(s)?.Order?.Kind} {View.Ship(s)?.Order?.Target}"))}"); GD.Print($"     {how}: the {name} is seen after {_c.Clock - t0:0} s"); foreach (int i in Keep($"hunt-{how}-3")) yield return i; yield break; }
        yield return 0; yield return 0; Check("an empty place is told", _c.News.Any(n => n == $"The {name} is not here."), $"{how}: {string.Join(" / ", _c.News)}"); GD.Print($"     {how}: empty after {_c.Clock - t0:0} s, {_c.RowSays(those[0])}"); foreach (int i in Keep($"hunt-{how}-3")) yield return i;
        float t1 = _c.Clock; while (_c.Clock - t1 < 240 && View.Result == null && View.Ship(lost) == null && those.Any(s => View.Ship(s) is { Order: not null })) yield return 0; if (View.Result != null || View.Ship(lost) != null) yield break; Check("then they lie still", those.All(s => View.Ship(s) is not { Order: not null }), $"{how}, {_c.Clock - t1:0} s later: {string.Join(" / ", those.Select(s => _c.RowSays(s)))}"); GD.Print($"     {how}: still {_c.Clock - t1:0} s later");
    }

    /// <summary>Before the first shot the biggest enemy has a mark where it came out of the Deep: that is a ship to hunt as well.</summary>
    IEnumerable<int> FromTheStart(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, false, false)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0; if (!View.Marks.Any()) { GD.Print($"     seed {seed}: no marks at the start"); yield break; }
        int lost = View.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).First().Id; foreach (int i in Sends(lost, $"start-{seed}")) yield return i; foreach (int i in Ends(lost, $"start-{seed}")) yield return i;
    }
    /// <summary>In the middle of a battle: the first big enemy that has been out of sight for ten seconds.</summary>
    IEnumerable<int> HuntsLost(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, false)) yield return i; if (_c.Paused) Hit(Key.Space); Rules.MarkView Lost1() => View.Marks.Where(m => m.Tick > 0 && !m.Class.Small && View.Tick - m.Tick > 100).OrderByDescending(m => m.Class.LengthMm).FirstOrDefault();
        while (View.Result == null && _c.Clock < 420 && Lost1() == null) yield return 0; if (View.Result != null || Lost1() is not { } lost || Shooters().Length == 0) { GD.Print($"     seed {seed}: no big enemy went out of sight"); yield break; }
        _c.Led = false; Hit(Key.Space); yield return 0; foreach (int i in Sends(lost.Id, $"lost-{seed}")) yield return i; foreach (int i in Ends(lost.Id, $"lost-{seed}")) yield return i;
    }
    /// <summary>A whole battle, led by the game, with the stops on: whenever a big enemy comes back after twenty seconds or more a line says where; near a ship of the player the battle stops, but never twice within a minute.</summary>
    IEnumerable<int> ComesAgain(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, true, true)) yield return i; if (_c.Paused) Hit(Key.Space); var gone = new Dictionary<int, float>(); var here = new HashSet<int>(); float stop = -999, due = float.MaxValue; string who = ""; int dueShip = -1, backs = 0, stops = 0, early = 0; bool Big(int i) => !View.Data[_c.Log.Ships[i].Class].Small;
        while (View.Result == null && _c.Clock < 480)
        {
            yield return 0; float now = View.Tick * 0.1f; if (_c.Paused) { if (stop > 0 && now - stop < 60 && _c.WaitsSays.Contains(" is back")) early++; if (dueShip >= 0) { stops++; _stops1++; Check("it says who is back", _c.WaitsSays.StartsWith($"The {who} is back"), $"seed {seed}, {now:0} s: {_c.WaitsSays}"); if (stops <= 2) { foreach (int i in Wait(1.2f)) yield return i; foreach (int i in Keep($"back-{seed}-{stops}")) yield return i; } } stop = now; dueShip = -1; due = float.MaxValue; Hit(Key.Space); yield return 0; continue; }
            foreach (int f in _c.Log.Ships.Where(s => !s.Hand && Big(s.Id)).Select(s => s.Id))
            {
                bool sees = View.Ship(f) != null; if (!sees) { if (here.Remove(f)) gone[f] = now; if (dueShip == f) { dueShip = -1; due = float.MaxValue; } continue; } if (!here.Add(f)) continue; if (!gone.TryGetValue(f, out float since) || now - since < 20.3f) continue;
                backs++; yield return 0; yield return 0; string name = _c.Log.Ships[f].Class; if (View.Ship(f) == null) continue; float near = Mine().Min(i => Math.Max(0, _c.Scene.Ships[i].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[f].Flight.Place(_c.Clock)) - (_c.Log.Ships[i].Length + _c.Log.Ships[f].Length) / 4)); Check("a line says where it is again", _c.News.Any(n => n.StartsWith($"The {name} again, ") && n.Contains(" off your ")), $"seed {seed}, {now:0} s, {near:0} m: {string.Join(" / ", _c.News)}");
                if (near < 7800 && now - stop >= 60 && dueShip < 0) (dueShip, due, who) = (f, now + 1.5f, name);
            }
            if (now > due) { Check("the battle stops for it", false, $"seed {seed}: the {who}, {now:0} s, last stop {stop:0} s"); dueShip = -1; due = float.MaxValue; }
        }
        Check("never twice within a minute", early == 0, $"seed {seed}: {early}"); GD.Print($"     seed {seed}: {backs} big ones came back, {stops} stops for them");
    }
}
