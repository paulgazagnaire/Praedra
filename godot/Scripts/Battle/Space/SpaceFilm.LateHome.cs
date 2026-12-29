using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Leaving, 81 s: hardly lives that long" (River of Stone as a stranger, 29 December: the ship was dead 15 s after he had sent it home, and nothing said so): --space-trial latehome [setup=rose-weather] [seed=1].
public partial class SpaceFilm
{
    IEnumerable<int> LateHomes()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = Opt("setup", "rose-weather"), Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        const string Late = ": hardly lives that long"; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(2)) yield return i; int well = Mine().First(i => View.Ship(i).CannotLeave == null); _c.Led = false;
        foreach (int i in Choose(well)) yield return i; Hit(Key.R); bool wrong = false; string row = ""; for (float t = 0; t < 6; t += Dt) { if (_c.Paused) Hit(Key.Space); yield return 0; row = _c.LineOf(well); wrong |= row.Contains(Late); } Check("a ship that is well and sent home: its seconds, and nothing more", row.StartsWith("Leav") && !wrong, row); Hit(Key.X); yield return 0; _c.Led = true;
        int asked = 0, said = 0, died = 0, changed = 0; var sent = new HashSet<int> { well };
        while (View.Result == null && asked < 3 && _c.Clock < F("for", 600))
        {
            if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; int late = Mine().Where(i => !sent.Contains(i) && View.Ship(i) is { CannotLeave: null, HeldBy: null } s && SpaceCommand.Hurt(s) && s.Order?.Kind != Rules.SpaceOrderKind.Retreat && Rules.WayOut.TooLate(View, i)).DefaultIfEmpty(-1).First(); if (late < 0) continue;
            sent.Add(late); asked++; _c.Led = false; for (int n = 0; n < 3 && View.Ship(late) is { } s1 && s1.Order?.Kind != Rules.SpaceOrderKind.Retreat; n++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.9f)) yield return i; /* just after a stop a key sends nobody */ foreach (int i in Choose(late)) yield return i; Hit(Key.R); foreach (int i in Wait(0.3f)) yield return i; } float at = _c.Clock, told = -1; int hull = (int)(View.Ship(late)?.Hull * 100L / View.Ship(late)?.Class.HullMilli ?? 0); string first = ""; int step = 0; bool opens = false; for (float t = 0; t < 7 && View.Ship(late) != null && View.Result == null; t += Dt) { if (_c.Paused) Hit(Key.Space); yield return 0; if (++step % 20 == 0 && t < 5.5f && View.Ship(late) != null) opens |= !Rules.WayOut.TooLate(View, late); /* the forecast itself, beside the row */ if (View.Ship(late) != null && _c.LineOf(late) is var now && now.Contains(Late) && told < 0) { told = _c.Clock - at; first = now; } } if (told >= 0 && asked == 1) foreach (int i in Keep("late-home")) yield return i;
            _c.Led = true; bool again = false; while (View.Ship(late) != null && View.Result == null) { if (_c.Paused) Hit(Key.Space); yield return 0; if (View.Ship(late)?.Order?.Kind != Rules.SpaceOrderKind.Retreat) { again = true; break; } } float after = _c.Clock - at; bool dead = _c.Log.Deaths.Any(d => d.Ship == late); died += dead ? 1 : 0; if (told < 0 && opens) { asked--; if (++changed > 4) break; GD.Print($"     {_c.Log.Ships[late].Class}, {hull} of 100, sent home at {at:0} s: turned away, it can live that long after all, and nothing was said"); continue; } if (told >= 0 || after < 5) said++;
            GD.Print($"     {_c.Log.Ships[late].Class}, {hull} of 100, sent home at {at:0} s: \"{first}\" after {told:0.0} s; {(dead ? "dead" : again ? "got another order" : "away")} after {after:0} s"); Check("the row says it within five seconds", told is >= 0 and <= 5.5f || after < 5, $"{told:0.0} s, {(View.Ship(late) != null ? _c.LineOf(late) : "")}");
        }
        Check("there was such a ship", asked > 0, $"{asked}"); GD.Print($"     asked about {asked}, said {said}, dead {died}");
    }
}
