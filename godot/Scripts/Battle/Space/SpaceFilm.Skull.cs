using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The mark on the enemy that does the most harm (order 209): --space-trial skull [setup=what-the-hand-left] [seed=1]. It answers and does not play: nothing while the pointer is elsewhere or on another enemy, at no stop a word; with the pointer on that one it stands in its ring and on its card. And after a lost battle on the end card, at the one that took the most hull.
public partial class SpaceFilm
{
    IEnumerable<int> Skulls()
    {
        string setup = Opt("setup", "what-the-hand-left"); foreach (int i in Fresh(setup, (ulong)F("seed", 1), true, true)) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; foreach (int i in All1()) yield return i; int asked = 0, quiet = 0, other = 0, ring = 0; Draws(false); bool Says() => _c.FoeSays.Contains("Hurts you most") || _c.FoeSays.Contains("Heaviest guns");
        while (View.Result == null && _c.Clock < 300 && asked < 6)
        {
            if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(8)) yield return i; if (View.Worst < 0 || View.Result != null) continue; if (!_c.Paused) Hit(Key.Space); Draws(true); foreach (int i in Go(FreeSpot, 0.1f)) yield return i; yield return 0; yield return 0;
            if (_c.Pointed < 0) { quiet++; Check("nobody asks: no skull", !_c.SkullStands && !_c.MostHarm(View.Worst) && !_c.TakesSays.Contains("skull"), $"{_c.Clock:0.0} s: {_c.TakesSays}"); }
            foreach (int foe in Foes().OrderBy(f => f != View.Worst).ThenBy(f => f).Take(2).ToArray())
            {
                for (int k = 0; k < 2; k++) { Over(_c.Scene.Ships[foe].Flight.Place(_c.Clock), 9000, 0); yield return 0; yield return 0; } if (!Clear(Spot(foe))) continue;
                foreach (int i in Go(() => Spot(foe), 0.1f)) yield return i; yield return 0; yield return 0; if (_c.Pointed != foe) continue; bool worst = foe == View.Worst; string at = $"{_c.Clock:0.0} s, pointer on {View.Ship(foe)?.Class.Name}, most harm {View.Ship(View.Worst)?.Class.Name}: {_c.FoeSays}";
                if (worst) { asked++; if (_c.SkullStands) ring++; Check("the pointer on the one that hurts most: its card says so", Says(), at); Check("with the right words", _c.FoeSays.Contains(View.WorstHarm > 0 ? "Hurts you most" : "Heaviest guns"), at); if (asked == 2) foreach (int i in Keep($"skull-{setup}")) yield return i; } else { other++; Check("the pointer on another one: nothing", !_c.SkullStands && !Says(), at); }
            }
            if (_c.Paused) Hit(Key.Space); Draws(false);
        }
        GD.Print($"     {setup}: asked {asked} times, in the ring {ring}, on others {other}, nowhere {quiet}"); Check("all three were tried", asked > 1 && quiet > 1, $"{asked}, {other}, {quiet}"); Check("in the ring too, but for a corner full of words", ring * 3 >= asked * 2, $"{ring} of {asked}");
        // the end card
        Draws(false); float told = _c.Clock; int stood = 0; while (View.Result == null) { stood = _c.Paused ? stood + 1 : 0; if (stood % 30 == 1) Hit(Key.Space); if (stood == 300) GD.Print($"     {_c.Clock:0.0} s: it stands: {_c.TakesSays}"); if (_c.Clock > told + 60) { told = _c.Clock; GD.Print($"     {_c.Clock:0} s: {Mine().Count()} of his, {Foes().Count()} of theirs"); } yield return 0; } Draws(true); for (int i = 0; i < 40 / Dt && _c.Card is not { Visible: true }; i++) yield return 0; for (int i = 0; i < 1 / Dt; i++) yield return 0; var card = _c.Card; bool lost = View.Result.Winner == 1 - View.Side; var most = _c.Host.Ended.Ships.Where(s => s.Side != View.Side).MaxBy(s => s.Tally.HullDone + _c.Host.Ended.Fighters.Where(f => f.Carrier == s.Id).Sum(f => f.Tally.HullDone));
        GD.Print($"     {(lost ? "lost" : "not lost")}, {card?.Hurt?.Class ?? "no skull"}, most hull taken by {most.Class.Name}: {_c.CardSays}"); Check(lost ? "lost: the skull stands on the card at the one that took the most hull" : "not lost: no skull on the card", card != null && (lost ? card.Hurt?.Id == most.Id && card.SkullsDrawn.Count > 0 : card.Hurt == null && card.SkullsDrawn.Count == 0), $"{card?.Hurt?.Class}, {card?.SkullsDrawn.Count}"); Check("one number for the same two ships", SameNumbers(), card?.More); foreach (int i in Keep($"skull-{setup}-card")) yield return i;
    }
}
