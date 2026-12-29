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
        int asked = 0, said = 0, died = 0, away = 0; var sent = new HashSet<int> { well };
        while (View.Result == null && asked < 3 && _c.Clock < F("for", 600))
        {
            if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; int late = Mine().Where(i => !sent.Contains(i) && View.Ship(i) is { CannotLeave: null, HeldBy: null } s && SpaceCommand.Hurt(s) && s.Order?.Kind != Rules.SpaceOrderKind.Retreat && Rules.WayOut.TooLate(View, i)).DefaultIfEmpty(-1).First(); if (late < 0) continue;
            sent.Add(late); asked++; _c.Led = false; bool stands = asked % 2 == 1; string name = _c.Log.Ships[late].Class; int hull = (int)(View.Ship(late).Hull * 100L / View.Ship(late).Class.HullMilli); if (stands) { Hit(Key.Space); foreach (int i in Wait(0.9f)) yield return i; } // the first and the third while the battle stands: there the warning was missing altogether (its critic: 0 of 5)
            foreach (int i in Choose(late)) yield return i; Hit(Key.R); float at = _c.Clock; if (stands) { foreach (int i in Wait(2)) yield return i; row = _c.LineOf(late); Check("sent home while the battle stands: its row says so before it goes on", !Rules.WayOut.TooLate(View, late) || row.Contains(Late), row); foreach (int i in Keep($"late-home-{asked}")) yield return i; Hit(Key.Space); }
            // until it is gone, with the forecast itself asked beside the row: what it has said for three seconds must stand there, and go when it has said the other thing for seven and a half, also while the jump drive counts
            string bad = "", last = ""; bool told = false, counts = false; float yes = 0, no = 0; int step = 0; while (View.Ship(late) != null && View.Result == null && _c.Clock < at + 240)
            {
                if (_c.Paused) Hit(Key.Space); yield return 0; if (++step % 10 != 0 || View.Ship(late) is not { } s) continue; row = _c.LineOf(late); if (Rules.WayOut.TooLate(View, late)) { yes += Dt * 10; no = 0; } else { no += Dt * 10; yes = 0; }
                bool has = row.Contains(Late), says = row.StartsWith("Leaving") || row.StartsWith("Jumps"); told |= has; counts |= s.JumpLeft >= 0; if (has != last.Contains(Late) && says) { GD.Print($"       {name} +{_c.Clock - at:0.0} s, {s.Hull * 100L / s.Class.HullMilli} of 100: \"{row}\""); last = row; } if (says && (yes > 3 && !has || no > 7.5f && has)) bad = $"+{_c.Clock - at:0.0} s {row}, the forecast says {(yes > 0 ? "too late" : "it lives")}";
            }
            bool dead = _c.Log.Deaths.Any(d => d.Ship == late); died += dead ? 1 : 0; away += !dead && View.Ship(late) == null ? 1 : 0; said += told ? 1 : 0; GD.Print($"     {name}, {hull} of 100, sent home at {at:0} s {(stands ? "while the battle stood" : "")}: {(told ? "told" : "not told")}, {(dead ? "dead" : View.Ship(late) == null ? "away" : "still there")} after {_c.Clock - at:0} s{(counts ? ", its jump drive had begun to count" : "")}"); Check("the row says what the forecast says, until it is gone", bad == "", bad); _c.Led = true;
        }
        Check("there was such a ship", asked > 0, $"{asked}"); GD.Print($"     asked about {asked}, told of {said}, {died} dead, {away} away");
    }
}
