using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of a click beside an enemy, of the click after K, and of the ones that stay quiet (orders 100 and 102): --space-trial beside part=click|strike setup=the-convoy, part=still setup=what-the-hand-left from=150
public partial class SpaceFilm
{
    /// <summary>
    /// Within 60 points of an enemy, with no rock and no other ship nearer, that enemy is meant: the pointer says so before the click, the right click attacks it, a left click keeps the chosen ship. Farther away or nearer to a rock it is a place as ever.
    /// K sends the squadrons at their carrier's target; a click on another enemy within two seconds sends them there, and later it does not.
    /// A quiet ship is hit: the news names exactly those that are quiet still, the button on it makes exactly those fire, and then the line is gone.
    /// </summary>
    IEnumerable<int> Besides()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } string part = Opt("part", "");
        if (part is "" or "still") foreach (int i in Stills()) yield return i; if (part is "" or "click") foreach (int i in Clicks1()) yield return i; if (part is "" or "strike") foreach (int i in StruckLate()) yield return i;
    }

    IEnumerable<int> Clicks1()
    {
        for (int k = 0; k < 60 && !Foes().Any(); k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; } if (!_c.Paused) Hit(Key.Space); yield return 0; int meant = 0, not = 0;
        for (int n = 0; n < 400 && (meant < 40 || not < 25) && View.Result == null; n++)
        {
            if (n % 20 == 19) { Hit(Key.Space); foreach (int i in Wait(5)) yield return i; Hit(Key.Space); yield return 0; } var mine = Mine().ToArray(); var foes = Foes().ToArray(); if (mine.Length == 0) break; if (foes.Length == 0) continue; int own = mine[n % mine.Length], foe = foes[n / 2 % foes.Length];
            foreach (int i in Choose(own)) yield return i; Over(_c.Scene.Ships[foe].Flight.Place(_c.Clock) + new Vector3(Any(-1500, 1500), 0, Any(-900, 900)), Any(6000, 13000), 0); yield return 0; yield return 0; var way = Vector2.FromAngle(Any(0, Mathf.Tau)); float goal = Any(8, 85); var p = Spot(foe); for (int k = 0; k < 400 && _c.OffHull(foe, p) < goal; k++) p += way * 2; if (!Clear(p) || _c.FieldAt(p).Length() > _c.Scene.Radius - 400) continue;
            float off = _c.OffHull(foe, p), other = View.Ships.Where(s => s.Id != foe).Select(s => _c.OffHull(s.Id, p)).DefaultIfEmpty(999).Min(), rock = View.Scene.RockCircles.Min(r => Rock1(r, p)); float to = _c.MeantWithin; if (Math.Abs(off - to) < 4 || Math.Abs(other - off) < 4 || Math.Abs(rock - off) < 6 || _c.Nearest(p) >= 0 || _c.Grips(p)) continue; // too near to call, or a name, a way's end or a mark lies there
            bool should = off < to && other > off && rock > off; if (!should && other < to && other < rock || should && meant >= 40 || !should && not >= 25) continue; if (should) meant++; else not++; string where = $"{off:0} beside the {_c.Log.Ships[foe].Class}, ship {other:0}, rock {rock:0}";
            foreach (int i in Go(() => p, 0.1f)) yield return i; yield return 0; yield return 0; if (_c.Refused != null) foreach (int i in Wait(2.6f)) yield return i; if (_c.ContactAt(p) || _c.EdgeMarks.Any(e => e.Box.Grow(8).HasPoint(p))) continue; /* the name of a ship outside the picture lies there: that one is meant */ Check(should ? "the pointer says who is meant" : "a place stays a place", _c.Pointed == (should ? foe : -1), $"{where}: {_c.PointerOn}, {_c.TagSays}"); if (Opt("shots", "") != "" && should && meant < 4) foreach (int i in Keep($"beside-{n:00}")) yield return i;
            string there = $"{where}: {_c.PointerOn}, {_c.TagSays}"; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check(should ? "a left click there keeps the ship" : "a left click on a place lets it go", _c.Chosen.Contains(own) == should, there); if (!_c.Chosen.Contains(own)) { Hit(_c.KeyOf(own)); yield return 0; yield return 0; }
            var before = _c.NewestOf(own); foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; var o = _c.NewestOf(own); bool attacks = o is { Kind: Rules.SpaceOrderKind.Attack } && o.Target == foe; Check(should ? "a right click attacks it" : "a right click goes there", should ? attacks || _c.Refused != null : !ReferenceEquals(o, before) && !(attacks && !ReferenceEquals(o, before)) || _c.Refused != null, $"{where}: {o?.Kind} {o?.Target} {_c.Refused}");
        }
        Check("enough of both", meant >= 20 && not >= 12, $"{meant} and {not}");
        float Rock1(Rules.Circle r, Vector2 p) { var mid = SpaceLog.Place(r.X, r.Y) with { Y = 0 }; if (_c.FieldAt(p).DistanceTo(mid) < r.R / 1000f) return 0; return Enumerable.Range(0, 180).Min(i => _c.Scene.Cam.UnprojectPosition(mid + new Vector3(Mathf.Cos(i * Mathf.Pi / 90), 0, Mathf.Sin(i * Mathf.Pi / 90)) * (r.R / 1000f)).DistanceTo(p)); }
    }

    IEnumerable<int> StruckLate()
    {
        for (int k = 0; k < 90 && Foes().Count() < 2; k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; }
        for (int n = 0, tries = 0; n < 6 && tries < 60 && View.Result == null; tries++)
        {
            if (_c.Paused) Hit(Key.Space); int own = Mine().FirstOrDefault(m => View.Fighters.Any(f => f.Carrier == m), -1); var foes = Foes().OrderByDescending(f => _c.Log.Ships[f].Length).ToArray(); if (own < 0) break; if (foes.Length < 2) { foreach (int i in Wait(3)) yield return i; continue; } bool late = n > 3; int a = foes[n < 5 ? 0 : 1], b = foes[n < 5 ? 1 : 0]; /* so that they never are on their way to a already: then K goes on asking */ foreach (int i in Choose(own)) yield return i;
            Over((_c.Scene.Ships[a].Flight.Place(_c.Clock) + _c.Scene.Ships[b].Flight.Place(_c.Clock)) / 2, 12000, 0); yield return 0; if (!Clear(Spot(a)) || !Clear(Spot(b))) { foreach (int i in Wait(3)) yield return i; continue; } foreach (int i in Go(() => Spot(a), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.5f)) yield return i;
            if (_c.NewestOf(own) is not { Kind: Rules.SpaceOrderKind.Attack } o || o.Target != a) { foreach (int i in Wait(2)) yield return i; continue; } n++; foreach (int i in Go(() => Spot(b), 0.2f)) yield return i; if (View.Ship(a) == null) continue; int given = _c.Given; Hit(Key.K); foreach (int i in Wait(0.3f)) yield return i; Check("K alone sends nobody", _c.Given == given, $"{_c.Given - given} orders, {string.Join(",", Goals())}"); if (View.Ship(a) == null) { Hit(Key.Escape); continue; } Hit(Key.K); foreach (int i in Wait(0.5f)) yield return i; if (View.Ship(a) == null) { Hit(Key.Escape); continue; } /* gone in that half second: they are after the next one already */ int[] at = Goals(); if (at.Length == 0 && View.Fighters.Where(f => f.Carrier == own).All(f => f.Order is { Kind: Rules.SpaceOrderKind.Recall })) { Hit(Key.Escape); foreach (int i in Wait(5)) yield return i; continue; } /* beaten ones go home whatever they are told */ if (at.Length == 0 || at.Any(t => t != a)) { Check("K twice sends them at the target of their ship", false, $"{string.Join(",", at)}, not {a}; {string.Join(" ", View.Fighters.Where(f => f.Carrier == own).Select(f => $"{f.State} {f.Order?.Kind} {f.Order?.Target}"))}; {_c.PointerOn} {_c.TagSays}; the ship {View.Ship(own)?.Order?.Kind} {View.Ship(own)?.Order?.Target}, in sight {View.Ship(a) != null}; {_c.Refused}; {string.Join(" / ", _c.News)}"); continue; } Check("K twice sends them at the target of their ship", true, ""); if (late) { foreach (int i in Wait(2)) yield return i; if (View.Ship(a) == null || View.Ship(b) == null || Goals() is not [var still] || still != a) continue; } // it died meanwhile: they are after the next one
            foreach (int i in Go(() => Spot(b), 0.1f)) yield return i; string on = $"the pointer on {_c.Pointed}, {_c.PointerOn} {_c.TagSays}"; int gave = _c.Given; foreach (int i in Click(MouseButton.Left)) yield return i; foreach (int i in Wait(0.4f)) yield return i; at = Goals(); Check(late ? "two seconds later a click sends nobody" : "a click right after it sends them there", at.All(t => t == (late ? a : b)), $"{string.Join(",", at)}: {a}, then {b}; {on}; {_c.Given - gave} orders, {_c.Refused}; {string.Join(" ", View.Fighters.Where(f => f.Carrier == own).Select(f => $"{f.State} {f.Order?.Kind} {f.Order?.Target}"))}"); Check("the ship stays chosen", _c.Chosen.Contains(own), string.Join(",", _c.Chosen)); foreach (int i in Wait(2)) yield return i;
            int[] Goals() => View.Fighters.Where(f => f.Carrier == own && f.Order is { Kind: Rules.SpaceOrderKind.Attack }).Select(f => f.Order.Target).Distinct().ToArray();
        }
    }

    IEnumerable<int> Stills()
    {
        while (!Foes().Any() && View.Result == null && _c.Clock < 250) { if (_c.Paused) Hit(Key.Space); yield return 0; } /* an enemy is in sight and nobody has been hit yet: whoever is told under fire means it, and no hit ends that (24.7) */ if (!_c.Paused) Hit(Key.Space); yield return 0; var all = Mine().ToArray(); foreach (int i in Choose(all[0])) yield return i; Shift(true); foreach (int o in all.Skip(1)) { foreach (int i in Go(() => _c.RowAt(o), 0.05f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; } Shift(false); yield return 0; Check("all are chosen", _c.Chosen.Count == all.Length, $"{_c.Chosen.Count} of {all.Length}"); Hit(Key.C); yield return 0; Hit(Key.Escape); var p = FreeSpot(); foreach (int i in Go(() => p, 0.1f)) yield return i; Hit(Key.Space);
        string Line() => _c.News.FirstOrDefault(n => n.Contains("still hold")); for (int k = 0; k < 9000 && Line() == null && View.Result == null; k++) yield return 0; Check("the news names them", Line() != null, $"at {_c.Clock:0} s: {string.Join(" / ", _c.News)}"); if (Line() == null) yield break;
        foreach (int i in Wait(0.4f)) yield return i; Hit(Key.Space); yield return 0; var quiet = View.Ships.Where(s => s.Side == 0 && s.Behaviour == Rules.SpaceBehaviour.Passive && s.Class.LongReachMm > 0).Select(s => s.Id).ToArray(); var awake = Mine().Except(quiet).ToArray(); GD.Print($"     {_c.Clock:0} s: {Line()}"); if (Opt("shots", "") != "") foreach (int i in Keep("still")) yield return i;
        Check("exactly those", quiet.Length > 0 && (quiet.All(s => Line().Contains(_c.Log.Ships[s].Class)) || Line().StartsWith($"{quiet.Length} of your ships")) && awake.Length > 0, $"{Line()} quiet {string.Join(",", quiet)}"); var given = _c.Given; var box = _c.ButtonAt("fire"); Check("a button stands on it", box.X > 0, $"{box}"); if (box.X < 0) yield break; Hit(Key.Space); foreach (int i in Wait(5.5f)) yield return i; Hit(Key.Space); yield return 0; if (Line() == null) yield break; Check("the button stays where it is while older lines go", _c.ButtonAt("fire").DistanceTo(box) < 1, $"{box}, now {_c.ButtonAt("fire")}"); quiet = View.Ships.Where(s => s.Side == 0 && s.Behaviour == Rules.SpaceBehaviour.Passive && s.Class.LongReachMm > 0).Select(s => s.Id).ToArray(); foreach (int i in Go(() => box, 0.2f)) yield return i; yield return 0; Check("nothing on the field is meant there", _c.Placing == "" && !_c.TagShows, $"{_c.Placing} {_c.TagSays}");
        if (Opt("shots", "") != "") foreach (int i in Keep("still-over")) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; yield return 0; Check("one order for each of them and no other", _c.Given - given == quiet.Length, $"{_c.Given - given} for {quiet.Length}"); Check("the line is gone", Line() == null, Line() ?? ""); Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i;
        Check("they fire again", quiet.All(s => View.Ship(s) is not { } v || v.Behaviour == Rules.SpaceBehaviour.Defensive), string.Join(",", quiet.Select(s => View.Ship(s)?.Behaviour))); foreach (int i in Wait(3)) yield return i; Check("and the line does not come back", Line() == null, Line() ?? "");
    }
}
