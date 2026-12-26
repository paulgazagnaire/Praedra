using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Choosing a destination (Paul, 26 December, 21:13 and 21:15): --space-trial flow part=lines shots=DIR takes the pictures of the lines
public partial class SpaceFilm
{
    IEnumerable<int> Flows()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "flow", Opens = false, StopsAtContact = false, ByHand = Real ? 0 : Dt, Seed = (ulong)F("seed", 1), Choice = new SpaceChoice { Place = Opt("place", "graveyard"), Fleets = [Rules.SpaceFleet.Parse(Opt("own", "Mandate II(Winnower*3 Thresher*3)+Decree*2+Writ")), Rules.SpaceFleet.Parse(Opt("foe", "Grudge+Rake+Dodger"))] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; foreach (int i in Opt("part", "") == "lines" ? LinesTaken() : LinesTaken()) yield return i;
    }

    /// <summary>One picture with nearly every line of the battle's screen: rings and shields, the chosen ship, ways that are given, the ghost with its bow mark, its way, its reach and its wedges; and one with the pointer on an enemy.</summary>
    IEnumerable<int> LinesTaken()
    {
        int big = Mine().OrderByDescending(s => View.Ship(s).Class.LengthMm).First(); foreach (int i in Choose(big)) yield return i; if (_c.Paused) Hit(Key.Space);
        foreach (int s in Mine().ToArray()) _c.Host.Give(Rules.SpaceOrder.Move(s, (0, 0))); while (!Foes().Any() && _c.Clock < 200) { _c.Hurry(_c.Clock + 1); yield return 0; } foreach (int i in Wait(3)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0;
        var at = _c.Scene.Ships[big].Flight.Place(_c.Clock); foreach (float wide in new[] { 5000f, 9000f })
        {
            Over(at, wide, 0); foreach (int i in Wait(0.3f)) yield return i; var p = Size * new Vector2(0.63f, 0.42f); for (int k = 0; k < 400 && !(Clear(p) && Open(_c.FieldAt(p))); k++) p = Size * new Vector2(Any(0.55f, 0.72f), Any(0.3f, 0.6f)); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Wait(2)) yield return i;
            Check("a ghost is in the picture", _c.Lying.Any(l => l.Ship == big), _c.WhyGone); foreach (int i in Keep($"ghost-{wide:0}")) yield return i;
        }
        if (Foes().Any()) { int foe = Foes().First(); Over((at + _c.Scene.Ships[foe].Flight.Place(_c.Clock)) / 2, 11000, 0); foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Go(On(foe), 0.3f)) yield return i; foreach (int i in Wait(2)) yield return i; foreach (int i in Keep("enemy")) yield return i; }
    }
}
