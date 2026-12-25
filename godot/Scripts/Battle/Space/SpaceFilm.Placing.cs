using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of placing the ships before the clock starts (70-the-battle-screen, D2): --space-trial place setup=river-of-stone
public partial class SpaceFilm
{
    /// <summary>Every ship of the player is dragged to places anywhere on the field: it stands behind the line, where the rules allow it, there where the picture showed it, and the battle begins from there.</summary>
    IEnumerable<int> Places()
    {
        while (!_c.CanPlace) { if (_c.Raised && !_c.Opening) { Check("the player may place his ships", false, _c.Setup); yield break; } if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.5f)) yield return i; }
        var own = View.Scene.Third.Value; int moved = 0, held = 0, back = 0; foreach (int ship in Mine().ToArray()) for (int n = 0; n < 6; n++)
        {
            Hit(Key.O); foreach (int i in Wait(1.5f)) yield return i; Vector2 At() => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Flight.Place(_c.Clock)); if (_c.Covered(At())) { held++; continue; } int before = View.Ship(ship).Motion.H, turns = n % 3 == 2 ? _dice.RandiRange(-5, 5) : 0; var to = new Vector2(Any(380, Size.X - 380), Any(90, Size.Y - 90));
            foreach (int i in Go(At, 0.2f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => to, 0.4f)) yield return i; yield return 0; yield return 0; Check("the ship hangs on the pointer", _c.Puts == ship, $"{_c.Puts} instead of {ship}, from {At()}"); for (int k = 0; k < Math.Abs(turns); k++) { Hit(turns > 0 ? Key.E : Key.Q); yield return 0; } yield return 0; yield return 0;
            var shown = _c.Scene.Ships[ship].Flight.Place(_c.Clock); if (_c.PutAt == null) { back++; var home = View.Ship(ship).Motion; Check("it says why not", _c.PutNot != "", _c.PutNot); if (Opt("shots", "") != "") foreach (int i in Keep($"place-not-{ship}-{n}")) yield return i; Mouse(MouseButton.Left, false); foreach (int i in Wait(0.3f)) yield return i; var still = View.Ship(ship).Motion; Check("it goes back to where it stood", (still.Xmm, still.Ymm, still.H) == (home.Xmm, home.Ymm, home.H) && _c.Scene.Ships[ship].Flight.Place(_c.Clock).DistanceTo(SpaceLog.Place(home.Xmm, home.Ymm)) < 1, $"ship {ship}"); continue; } Mouse(MouseButton.Left, false); foreach (int i in Wait(0.3f)) yield return i; var now = View.Ship(ship).Motion; var stands = SpaceLog.Place(now.Xmm, now.Ymm); moved++; string where = $"ship {ship} at {now.Xmm / 1000}, {now.Ymm / 1000}, shown at {shown.X:0}, {-shown.Z:0}";
            Check("it stands where the picture showed it", stands.DistanceTo(shown) < 1 && _c.Scene.Ships[ship].Flight.Place(_c.Clock).DistanceTo(stands) < 1, where); Check("behind the line", own.Behind(now.Xmm, now.Ymm) >= -1000, where); Check("where the rules allow it", View.Scene.Why(ship, now.Xmm, now.Ymm, View.Data) == Rules.NoPlace.None, where);
            Check("turned as often as the key was pressed", Math.Abs(Mathf.AngleDifference(Mathf.DegToRad(before / 1e6f + 15 * turns), Mathf.DegToRad(now.H / 1e6f))) < 0.01f, $"{before / 1e6f:0} to {now.H / 1e6f:0}, {turns} times"); Check("it is chosen", _c.Chosen.SequenceEqual([ship]), string.Join(", ", _c.Chosen)); if (Opt("shots", "") != "") foreach (int i in Keep($"place-{ship}-{n}")) yield return i;
        }
        var from = Mine().ToDictionary(i => i, i => _c.Scene.Ships[i].Flight.Place(_c.Clock)); Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; Check("enough was tried", moved >= 6 && moved + back >= 10, $"{moved}, {back} times back, {held} times under a pane"); Check("nobody is placed once the clock runs", !_c.CanPlace && View.Tick > 0, $"tick {View.Tick}"); foreach (var (ship, at) in from) Check("the battle begins from there", _c.Scene.Ships[ship].Flight.Place(0).DistanceTo(at) < 1 && View.Ship(ship) is { } s && SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm).DistanceTo(at) < 60, $"ship {ship}");
    }
}
