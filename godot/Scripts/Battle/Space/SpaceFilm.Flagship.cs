using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// His flagship never goes without a question (the Admiral, 27 December, 18:39): --space-trial dying part=flag fights=made,black-morning seeds=1,2,3 (made: a battle in which an Edict is nearly always lost). When it dies in a battle he has been asked about it, or the battle has stood for it when it could not be saved any more; then both answers do what they say.
public partial class SpaceFilm
{
    int _flags1; // stops for a lost flagship so far: each answer gets its turn
    IEnumerable<int> LostFlags(string setup, ulong seed)
    {
        if (setup == "made") { RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "flagship", Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Seed = seed, Choice = new SpaceChoice { Place = "storm", Fleets = [Rules.SpaceFleet.Of("Edict", "Decree", "Decree", "Writ"), Rules.SpaceFleet.Of("Barricade", "Barricade", "Ark", "Rake")] } }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; } // a battle made for it: an Edict is the slowest to leave, and against two Barricades it does not last
        else foreach (int i in Fresh(setup, seed, true, false)) yield return i; _c.StopsForDying = true; if (_c.Paused) Hit(Key.Space); yield return 0; int star = View.Ships.First(s => s.Side == View.Side && s.Flagship).Id, lost = 0; bool asked = false, alone = false; string name = _c.Log.Ships[star].Class; foreach (int i in All1()) yield return i;
        while (View.Result == null && _c.Clock < F("for", 500) && Mine().Any())
        {
            var before = _c.Chosen.ToArray(); yield return 0; float died = _c.Log.Deaths.Where(d => d.Ship == star).Select(d => d.At).DefaultIfEmpty(9999).First(); if (died < 9000 && lost == 0) alone |= !Mine().Any(i => i != star && _c.CanGo(i) && View.Ship(i)?.Order?.Kind != Rules.SpaceOrderKind.Retreat); if (!_c.Paused) { if (_c.Clock > died + 12) break; continue; }
            asked |= _c.DyingOnes.Contains(star); if (_c.LostFlag < 0) { Hit(Key.Space); yield return 0; continue; }
            lost++; string where = $"{setup}, seed {seed}, {_c.Clock:0.0} s, {name}, {(died < 9000 ? $"gone at {died:0.0} s" : $"{View.Ship(star).Hull * 100 / View.Ship(star).Class.HullMilli} of 100 left")}"; foreach (int i in Wait(1.6f)) yield return i; var rest = _c.TheRest.ToHashSet(); string[] said = _c.Halves(); GD.Print($"     {where}: {_c.WaitsSays} | {string.Join(" | ", said)} | {_c.TakesSays}");
            Check("the clock says that the flagship is lost", _c.WaitsSays.StartsWith("Your flagship is lost. ") && _c.WaitsSays.EndsWith("Space goes on"), $"{where}: {_c.WaitsSays}"); Check("and asks what to do with the others", _c.TakesSays.StartsWith("Fight on, or bring "), $"{where}: {_c.TakesSays}"); Check("nobody had asked about it before", !asked, where); Check("the others are chosen, and only they", rest.Count > 0 && !rest.Contains(star) && _c.Chosen.ToHashSet().SetEquals(rest), $"{where}: {string.Join(" ", _c.Chosen)}"); Check("both answers stand there", said.Length == 2 && said[0].StartsWith("Bring ") && said[1].StartsWith("Fight on"), $"{where}: {string.Join(" / ", said)}"); foreach (int i in Keep($"flag-{setup}-{seed}")) yield return i;
            int way = _flags1++ % 3, given = _c.Given; if (way == 1) Hit(Key.R); else { foreach (int i in Go(() => _c.ButtonAt(way == 0 ? "home" : "go on"), 0.4f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; } yield return 0; yield return 0;
            if (way == 2) { Check("\"Fight on\" goes on, and orders nobody anything", !_c.Paused && _c.Given == given, $"{where}: stands {_c.Paused}, {_c.Given - given} orders"); yield return 0; yield return 0; var back = before.Where(i => View.Ship(i) != null); Check("whoever was chosen before is chosen again", _c.Chosen.ToHashSet().SetEquals(back), $"{where}: {string.Join(" ", _c.Chosen)} for {string.Join(" ", back)}"); }
            else { Check("\"Bring them home\" sends all the others out, and not the flagship", rest.Where(i => View.Ship(i) != null).All(i => _c.NewestOf(i)?.Kind == Rules.SpaceOrderKind.Retreat) && _c.NewestOf(star)?.Kind != Rules.SpaceOrderKind.Retreat, $"{where}: {string.Join(" ", rest.Select(i => $"{_c.Log.Ships[i].Class} {_c.NewestOf(i)?.Kind}"))}"); Check("then the question is gone", _c.Halves().Length == 0, $"{where}: {string.Join(" / ", _c.Halves())}"); _c.Led = false; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(2)) yield return i; Check("and they are on their way", rest.Where(i => View.Ship(i) != null).All(i => View.Ship(i).Order?.Kind == Rules.SpaceOrderKind.Retreat), $"{where}: {string.Join(" ", rest.Where(i => View.Ship(i) != null).Select(i => $"{_c.Log.Ships[i].Class} {View.Ship(i).Order?.Kind}"))}"); _c.Led = true; }
        }
        bool gone = _c.Log.Deaths.Any(d => d.Ship == star); GD.Print($"     {setup}, seed {seed}: the {name} {(gone ? "is gone" : "lives")}, {(asked ? "asked about" : lost > 0 ? "a question about the others" : "no question")}, at {_c.Clock:0} s"); if (gone && !alone) Check("no flagship goes without a question", asked || lost > 0, $"{setup}, seed {seed}: {string.Join(", ", _c.DyingWhy.Where(w => w.Ship == star).Select(w => $"{w.Why} {w.At:0.0}"))}"); Check("and only one", lost <= 1 && !(asked && lost > 0), $"{setup}, seed {seed}: {lost}, asked {asked}");
    }
}
