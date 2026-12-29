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
        string part = Opt("part", ""), setup = _c.Setup; var seeds = Opt("seeds", "1").Split(',').Select(ulong.Parse).ToArray();
        if (part is "" or "start") foreach (ulong seed in seeds) foreach (int i in FromTheStart(setup, seed)) yield return i; if (part is "" or "lost") foreach (ulong seed in seeds) foreach (int i in HuntsLost(setup, seed)) yield return i; if (part is "" or "back") foreach (ulong seed in seeds) foreach (int i in ComesAgain(setup, seed)) yield return i;
        if (part is "" or "start" or "lost") Check("somebody was hunted", _hunts1 > 0, $"{setup}: {_hunts1}"); if (part is "" or "back") Check("a big one came back and the battle stopped for it", _stops1 > 0, $"{setup}: {_stops1}"); // a trial in which nothing happens has tried nothing
    }

    /// <summary>A big enemy that flies where the check sends it, while the rest of its fleet does nothing. In a battle that is really fought a big one goes out of sight for long in one of six, and which one changes with every change of the rules.</summary>
    sealed class Sent : Rules.ISpaceCommander
    {
        readonly Nobody _rest = new(); public Rules.SpaceView Seen; public Rules.SpaceOrder Next; public int Who = -1;
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            Seen = v; if (Who < 0) Who = v.Ships.Where(s => s.Side == 1 && !s.Class.Small).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).First().Id; var all = _rest.Think(v).Where(o => o.Ship != Who).ToList(); /* one that keeps quiet is seen only from near */ if (Next is { } o) { all.Add(o); Next = null; } return all;
        }
    }
    /// <summary>It comes to within three kilometres of the nearest ship of the player: nobody has shorter eyes but troop ships.</summary>
    Rules.SpaceOrder Comes(Sent foe) { var (a, b) = Two(foe); double d = Math.Max(1, a.DistanceTo(b)), k = Math.Max(0, 1 - 3000 / d); return Rules.SpaceOrder.Move(foe.Who, Spot(a + (b - a) * (float)k)); }
    /// <summary>It flies straight away from there, almost as far as the edge of the field.</summary>
    Rules.SpaceOrder Goes(Sent foe) { var (a, b) = Two(foe); var far = (a - b).Normalized(); float edge = _c.Scene.Radius - 1500, along = a.Dot(far); return Rules.SpaceOrder.Move(foe.Who, Spot(a + far * Math.Max(0, MathF.Sqrt(Math.Max(0, edge * edge - a.LengthSquared() + along * along)) - along))); }
    static (long, long) Spot(Vector2 p) => ((long)(p.X * 1000), (long)(p.Y * 1000));
    (Vector2 It, Vector2 Nearest) Two(Sent foe) { static Vector2 At(Rules.ShipView s) => new(s.Motion.Xmm / 1000f, s.Motion.Ymm / 1000f); var it = At(foe.Seen.Ship(foe.Who)); return (it, View.Ships.Where(s => s.Side == 0).Select(At).DefaultIfEmpty(default).MinBy(p => p.DistanceTo(it))); }

    int _hunts1, _stops1;
    IEnumerable<int> Fresh(string setup, ulong seed, bool led, bool stops, Sent foe = null) { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = stops, ByHand = Dt, Led = led, Idle = foe != null, Against = foe, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; }
    IEnumerable<int> All1() { if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; yield return 0; }
    Vector2 MarkOn(int ship) => _c.Scene.Cam.UnprojectPosition(View.Marks.First(m => m.Id == ship) is var m ? SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm) : default);
    int[] Shooters() => Mine().Where(i => View.Ship(i).Class.LongReachMm > 0 && !Guarded(i)).ToArray();
    /// <summary>One of those he has to bring home: sent at an enemy with all the others it goes with the biggest friend instead (order 230).</summary>
    bool Guarded(int ship) => View.Scene.Task is { Kind: Rules.SpaceTaskKind.Escort } t && t.Side == View.Side && t.Ships.Contains(ship);

    /// <summary>A small ship sent at a big one with its shield up stays with the biggest friend until the shield breaks (m7-space-battle §19.6, §35.5): the order is still the one on that ship.</summary>
    bool Covers(int s, int lost) => View.Ship(s) is { Class.Small: true, Order: { Kind: Rules.SpaceOrderKind.Escort } c } && c.Until == lost;

    /// <summary>Real hands: all ships, the pointer on the mark, the right button. Then every ship that can shoot has the attack, and nobody a flight to a place.</summary>
    IEnumerable<int> Sends(int lost, string how)
    {
        string name = _c.Log.Ships[lost].Class; foreach (int i in All1()) yield return i; var at = View.Marks.First(m => m.Id == lost); Over(SpaceLog.Place(at.Motion.Xmm, at.Motion.Ymm) with { Y = 0 }, 9000, 0); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Go(() => MarkOn(lost), 0.3f)) yield return i;
        foreach (int i in Wait(2.5f)) yield return i; foreach (int i in Go(() => MarkOn(lost) + new Vector2(2, 2), 0.1f)) yield return i; yield return 0; Check("the hand says what the click does", _c.TagSays.StartsWith($"Hunt the {name}"), $"{how}: \"{_c.TagSays}\""); Check("with the time it takes", System.Text.RegularExpressions.Regex.IsMatch(_c.TagSays, @"\d s\b"), $"{how}: \"{_c.TagSays}\", {_c.Asked}"); foreach (int i in Keep($"hunt-{how}-1")) yield return i;
        _hunts1++; int before = _c.Given; var those = Shooters(); foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("one order for each ship that can shoot", _c.Given - before - those.Length is var more && more >= 0 && more <= Mine().Count(Guarded), $"{how}: {_c.Given - before} for {those.Length}"); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i;
        foreach (int s in those) Check("it is an attack on that ship", View.Ship(s)?.Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == lost || Covers(s, lost), $"{how}, {View.Ship(s)?.Class.Name}: {View.Ship(s)?.Order?.Kind} {View.Ship(s)?.Order?.Target}, refused \"{_c.Refused}\""); if (View.Ship(lost) == null && View.Marks.Any(m => m.Id == lost)) foreach (int s in those) Check("the list says it", _c.RowSays(s).StartsWith($"Hunting the {name}") || _c.RowSays(s).StartsWith("Held up") || _c.RowSays(s).StartsWith("Making way") || Covers(s, lost) && (_c.RowSays(s).StartsWith("Covering the ") || _c.RowSays(s).StartsWith("With the ") && _c.RowSays(s).EndsWith(": enemy shield is up")), $"{how}: {_c.RowSays(s)}");
    }
    /// <summary>Until it is seen or its place turns out to be empty: then they attack it, or a line says so and they lie still.</summary>
    IEnumerable<int> Ends(int lost, string how)
    {
        string name = _c.Log.Ships[lost].Class; var those = Shooters(); float t0 = _c.Clock; bool shot = false; while (_c.Clock - t0 < 300 && View.Result == null && View.Ship(lost) == null && View.Marks.Any(m => m.Id == lost)) { yield return 0; if (!shot && _c.Clock - t0 > 8) { shot = true; foreach (int i in Keep($"hunt-{how}-2")) yield return i; } }
        those = those.Where(s => View.Ship(s) != null).ToArray(); if (View.Result != null || those.Length == 0) { GD.Print($"     {how}: the battle ended first"); yield break; }
        if (View.Ship(lost) != null) { foreach (int i in Wait(0.5f)) yield return i; if (View.Ship(lost) == null) yield break; Check("they attack it as soon as it is seen", those.Where(s => View.Ship(s) != null).All(s => View.Ship(s).Order is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == lost || Covers(s, lost)), $"{how}: {string.Join(", ", those.Select(s => $"{View.Ship(s)?.Order?.Kind} {View.Ship(s)?.Order?.Target}"))}"); GD.Print($"     {how}: the {name} is seen after {_c.Clock - t0:0} s"); foreach (int i in Keep($"hunt-{how}-3")) yield return i; yield break; }
        foreach (int i in Wait(0.25f)) yield return i; /* the hunt ends in the tick after the one that saw the place empty (35.5), and the pictures between two ticks are three */ Check("an empty place is told", _c.News.Any(n => n == $"The {name} is not here.") || those.Any(s => _c.RowSays(s) == $"Hunting the {name}, something is there"), $"{how}: {string.Join(" / ", _c.News)}"); GD.Print($"     {how}: empty after {_c.Clock - t0:0} s, {_c.RowSays(those[0])}"); foreach (int i in Keep($"hunt-{how}-3")) yield return i;
        float t1 = _c.Clock; while (_c.Clock - t1 < 240 && View.Result == null && View.Ship(lost) == null && those.Any(s => View.Ship(s) is { Order: not null })) yield return 0; if (View.Result != null || View.Ship(lost) != null) yield break; Check("then they lie still", those.All(s => View.Ship(s) is not { Order: not null }), $"{how}, {_c.Clock - t1:0} s later: {string.Join(" / ", those.Select(s => _c.RowSays(s)))}"); GD.Print($"     {how}: still {_c.Clock - t1:0} s later");
    }

    /// <summary>Before the first shot the biggest enemy has a mark where it came out of the Deep: that is a ship to hunt as well.</summary>
    IEnumerable<int> FromTheStart(string setup, ulong seed)
    {
        foreach (int i in Fresh(setup, seed, false, false)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0; if (!View.Marks.Any()) { GD.Print($"     seed {seed}: no marks at the start"); yield break; }
        int lost = View.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).First().Id; foreach (int i in Sends(lost, $"start-{seed}")) yield return i; foreach (int i in Ends(lost, $"start-{seed}")) yield return i;
    }
    /// <summary>A big enemy has been seen and went out of sight ten seconds ago. With an odd seed it stops there, and whoever hunts it finds it; with an even one it flies on, and at the place there is nobody.</summary>
    IEnumerable<int> HuntsLost(string setup, ulong seed)
    {
        var foe = new Sent(); foreach (int i in Fresh(setup, seed, true, false, foe)) yield return i; if (_c.Paused) Hit(Key.Space); foreach (int i in Leads(foe, 10.5f)) yield return i; if (View.Marks.FirstOrDefault(m => m.Id == foe.Who) is not { Tick: > 0 } || Shooters().Length == 0) { Check("a big enemy went out of sight", false, $"seed {seed}, {_c.Clock:0} s"); yield break; }
        if (seed % 2 == 1) foe.Next = Rules.SpaceOrder.Stop(foe.Who); _c.Led = false; Hit(Key.Space); yield return 0; foreach (int i in Sends(foe.Who, $"lost-{seed}")) yield return i; foreach (int i in Ends(foe.Who, $"lost-{seed}")) yield return i;
    }
    /// <summary>The biggest enemy comes until it has been in sight for three seconds, and flies away again until nobody has seen it for this long.</summary>
    IEnumerable<int> Leads(Sent foe, float gone)
    {
        foreach (int i in Wait(0.5f)) yield return i; if (foe.Seen == null) yield break; foe.Next = Comes(foe); float t0 = _c.Clock, seen = -1, last = -1; bool turned = false; while (View.Result == null && _c.Clock - t0 < 400)
        {
            yield return 0; if (_c.Paused) { Hit(Key.Space); yield return 0; } if (View.Ship(foe.Who) != null) { last = _c.Clock; if (seen < 0) seen = _c.Clock; if (!turned && _c.Clock - seen > 3) { turned = true; foe.Next = Goes(foe); } } else if (turned && _c.Clock - last > gone) yield break; else if (!turned) seen = -1;
        }
    }
    /// <summary>A big enemy comes, goes, and comes back after twenty seconds or more, with the stops on: a line says where it is, and near a ship of the player the battle stops, but never twice within a minute.</summary>
    IEnumerable<int> ComesAgain(string setup, ulong seed)
    {
        var foe = new Sent(); foreach (int i in Fresh(setup, seed, true, true, foe)) yield return i; if (_c.Paused) Hit(Key.Space); var gone = new Dictionary<int, float>(); var here = new HashSet<int>(); float stop = -999, due = float.MaxValue; string who = ""; int dueShip = -1, backs = 0, stops = 0, early = 0; bool Big(int i) => !View.Data[_c.Log.Ships[i].Class].Small;
        float met = -1, left = -1; int leg = 0; // it is sent in, out and in again
        while (View.Result == null && _c.Clock < 480)
        {
            yield return 0; float now = View.Tick * 0.1f; bool there = foe.Who >= 0 && View.Ship(foe.Who) != null; if (leg == 0 && foe.Seen != null) (leg, foe.Next) = (1, Comes(foe)); else if (leg is 1 or 3 && there) { if (met < 0) met = now; if (now - met > 6) { if (leg == 3) break; (leg, left, foe.Next) = (2, -1, Goes(foe)); } } else if (leg == 2 && !there) { if (left < 0) left = now; if (now - left > 22 && now - stop > 66) (leg, met, foe.Next) = (3, -1, Comes(foe)); } else if (leg == 2) left = -1;
            if (_c.Paused) { if (stop > 0 && now - stop < 60 && _c.WaitsSays.Contains(" is back")) early++; if (dueShip >= 0) { stops++; _stops1++; Check("it says who is back", _c.WaitsSays.StartsWith($"The {who} is back"), $"seed {seed}, {now:0} s: {_c.WaitsSays}"); if (stops <= 2) { foreach (int i in Wait(1.2f)) yield return i; foreach (int i in Keep($"back-{seed}-{stops}")) yield return i; } } stop = now; dueShip = -1; due = float.MaxValue; Hit(Key.Space); yield return 0; continue; }
            foreach (int f in _c.Log.Ships.Where(s => !s.Hand && Big(s.Id)).Select(s => s.Id))
            {
                bool sees = View.Ship(f) != null; if (!sees) { if (here.Remove(f)) gone[f] = now; if (dueShip == f) { dueShip = -1; due = float.MaxValue; } continue; } if (!here.Add(f)) continue; if (!gone.TryGetValue(f, out float since) || now - since < 20.3f) continue;
                backs++; yield return 0; yield return 0; string name = _c.Log.Ships[f].Class; if (View.Ship(f) == null) continue; float near = Mine().Min(i => Math.Max(0, _c.Scene.Ships[i].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[f].Flight.Place(_c.Clock)) - (_c.Log.Ships[i].Length + _c.Log.Ships[f].Length) / 4)); Check("a line says where it is again", _c.News.Any(n => n.StartsWith($"The {name} again, ") && n.Contains(" off your ")), $"seed {seed}, {now:0} s, {near:0} m: {string.Join(" / ", _c.News)}");
                bool goes = View.Ship(f).Leaving; if (goes) GD.Print($"     seed {seed}, {now:0} s: the {name} is back on its way out: no stop is due (#1088)"); if (near < 7800 && now - stop >= 60 && dueShip < 0 && !goes) (dueShip, due, who) = (f, now + 1.5f, name);
            }
            if (now > due) { Check("the battle stops for it", false, $"seed {seed}: the {who}, {now:0} s, last stop {stop:0} s"); dueShip = -1; due = float.MaxValue; }
        }
        Check("never twice within a minute", early == 0, $"seed {seed}: {early}"); GD.Print($"     seed {seed}: {backs} big ones came back, {stops} stops for them");
    }
}
