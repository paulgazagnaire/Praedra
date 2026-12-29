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
        static Vector3 Flat3(Vector3 p) => p with { Y = 0 }; /* one of two hulls that would touch is drawn a little higher (SpaceLevels) */
        if (Opt("part", "") == "close") { foreach (int i in Close1()) yield return i; yield break; }
        while (!_c.CanPlace) { if (_c.Raised && !_c.Opening) { Check("the player may place his ships", false, _c.Setup); yield break; } if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.5f)) yield return i; }
        var own = View.Scene.Third.Value; int moved = 0, held = 0, back = 0; foreach (int ship in Mine().ToArray()) for (int n = 0; n < 6; n++)
        {
            Hit(Key.O); foreach (int i in Wait(1.5f)) yield return i; Vector2 At() => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[ship].Flight.Place(_c.Clock)); if (_c.Covered(At())) { held++; continue; } int before = View.Ship(ship).Motion.H, turns = n % 3 == 2 ? _dice.RandiRange(-5, 5) : 0; var to = new Vector2(Any(380, Size.X - 380), Any(90, Size.Y - 90));
            foreach (int i in Go(At, 0.2f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => to, 0.4f)) yield return i; yield return 0; yield return 0; Check("the ship hangs on the pointer", _c.Puts == ship, $"{_c.Puts} instead of {ship}, from {At()}"); for (int k = 0; k < Math.Abs(turns); k++) { Hit(turns > 0 ? Key.E : Key.Q); yield return 0; } yield return 0; yield return 0;
            var shown = _c.Scene.Ships[ship].Flight.Place(_c.Clock); if (_c.PutAt == null) { back++; var home = View.Ship(ship).Motion; Check("it says why not", _c.PutNot != "", _c.PutNot); if (Opt("shots", "") != "") foreach (int i in Keep($"place-not-{ship}-{n}")) yield return i; Mouse(MouseButton.Left, false); foreach (int i in Wait(0.3f)) yield return i; var still = View.Ship(ship).Motion; Check("it goes back to where it stood", (still.Xmm, still.Ymm, still.H) == (home.Xmm, home.Ymm, home.H) && Flat3(_c.Scene.Ships[ship].Flight.Place(_c.Clock)).DistanceTo(SpaceLog.Place(home.Xmm, home.Ymm)) < 1, $"ship {ship}"); continue; } Mouse(MouseButton.Left, false); foreach (int i in Wait(0.3f)) yield return i; var now = View.Ship(ship).Motion; var stands = SpaceLog.Place(now.Xmm, now.Ymm); moved++; string where = $"ship {ship} at {now.Xmm / 1000f:0.0}, {now.Ymm / 1000f:0.0}, shown at {shown.X:0.0}, {-shown.Z:0.0}";
            Check("it stands where the picture showed it", Flat3(shown).DistanceTo(stands) < 1 && Flat3(_c.Scene.Ships[ship].Flight.Place(_c.Clock)).DistanceTo(stands) < 1, where); Check("behind the line", own.Behind(now.Xmm, now.Ymm) >= -1000, where); Check("where the rules allow it", View.Scene.Why(ship, now.Xmm, now.Ymm, View.Data) == Rules.NoPlace.None, where);
            Check("turned as often as the key was pressed", Math.Abs(Mathf.AngleDifference(Mathf.DegToRad(before / 1e6f + 15 * turns), Mathf.DegToRad(now.H / 1e6f))) < 0.01f, $"{before / 1e6f:0} to {now.H / 1e6f:0}, {turns} times"); Check("it is chosen, or one that can fight when it can not", _c.Chosen.Count == 1 && _c.HasGuns(_c.Chosen[0]) && (_c.Chosen[0] == ship || !_c.HasGuns(ship)), string.Join(", ", _c.Chosen)); if (Opt("shots", "") != "") foreach (int i in Keep($"place-{ship}-{n}")) yield return i;
        }
        var from = Mine().ToDictionary(i => i, i => _c.Scene.Ships[i].Flight.Place(_c.Clock)); Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; Check("enough was tried", moved >= 6 && moved + back >= 10, $"{moved}, {back} times back, {held} times under a pane"); Check("nobody is placed once the clock runs", !_c.CanPlace && View.Tick > 0, $"tick {View.Tick}"); foreach (var (ship, at) in from) Check("the battle begins from there", _c.Scene.Ships[ship].Flight.Place(0).DistanceTo(at) < 1 && View.Ship(ship) is { } s && SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm).DistanceTo(at) < 60, $"ship {ship}");
    }

    /// <summary>Order 216, close beside a rock and beside a friend: --space-trial place part=close setup=river-of-stone shots=DIR. Each big ship is put down 45 m beside a rock behind the line, then beside the biggest friend, and after the start it is sent alongside a rock and away again.</summary>
    IEnumerable<int> Close1()
    {
        while (!_c.CanPlace) { if (_c.Raised && !_c.Opening) { Check("the player may place his ships", false, _c.Setup); yield break; } if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.5f)) yield return i; }
        int rocks = 0, friends = 0, sent = 0; Vector2 On(Vector3 p) => _c.Scene.Cam.UnprojectPosition(p); Vector3 Now(int s) => _c.Scene.Ships[s].Flight.Place(_c.Clock) with { Y = 0 }; long Air(int s) { var m = View.Ship(s).Motion; return Rules.SpaceScene.RockAir(View.Ship(s).Class, m.Xmm, m.Ymm, m.H, View.Scene.RockSeen) / 1000; }
        // the hull along the rock: to both sides of the bow, the nearest one that is allowed
        (long X, long Y)? Beside(int s, bool before) { var c = View.Ship(s).Class; var m = View.Ship(s).Motion; (long X, long Y)? best = null; double least = 1e18; foreach (var r in View.Scene.RockCircles.Where(r => r.R > 200_000)) for (int k = -1; k <= 1; k += 2) { double a = (m.H / 1e6 + 90 * k) * Math.PI / 180; long off = r.R + c.BoxWidthMm / 2 + 45_000; (long X, long Y) p = default; for (int far1 = 0; far1 <= 500_000; far1 += 5_000) { p = (r.X + (long)((off + far1) * Math.Sin(a)), r.Y + (long)((off + far1) * Math.Cos(a))); if (Rules.SpaceScene.RockAir(c, p.X, p.Y, m.H, View.Scene.RockSeen) >= 40_000) break; } double far = Math.Pow(p.X - m.Xmm, 2) + Math.Pow(p.Y - m.Ymm, 2); if (far < least && far > 1e12 && (before ? View.Scene.Why(s, p.X, p.Y, View.Data, m.H) == Rules.NoPlace.None : Rules.SpaceScene.RockAir(c, p.X, p.Y, m.H, View.Scene.RockSeen) >= 40_000)) { least = far; best = p; } } return best; }
        var mine = Mine().Where(s => !View.Ship(s).Class.Small).OrderByDescending(s => View.Ship(s).Class.LengthMm).ToArray(); foreach (int ship in mine)
        {
            if (Beside(ship, true) is { } spot) { var to = Place1(spot); foreach (int i in Drag(ship, to)) yield return i; rocks++; Check("it lies alongside the rock, hull to rock 40 to 60 m", Air(ship) is >= 40 and <= 60 && Now(ship).DistanceTo(to) < 30, $"{View.Ship(ship).Class.Name}: {Air(ship)} m, {Now(ship).DistanceTo(to):0} m from the pointer"); foreach (int i in Picture(ship, "rock")) yield return i; }
            if (ship == mine[0]) continue; var big = View.Ship(mine[0]); var me = View.Ship(ship); float side = (big.Class.BoxWidthMm + me.Class.BoxWidthMm) / 2000f + View.Data.Params.HullGapM + 2; bool put = false;
            for (int k = -1; k <= 1 && !put; k += 2) { double a = (me.Motion.H / 1e6 + 90 * k) * Math.PI / 180; var by = Now(mine[0]) + new Vector3((float)Math.Sin(a), 0, -(float)Math.Cos(a)) * side; var (x, y) = SpaceLog.Mm(by); if (big.Motion.H != me.Motion.H || View.Scene.Why(ship, x, y, View.Data, me.Motion.H) != Rules.NoPlace.None) continue; foreach (int i in Drag(ship, by)) yield return i; put = true; friends++; Check("it lies hull to hull with the friend", Now(ship).DistanceTo(Now(mine[0])) < side + 30, $"{Now(ship).DistanceTo(Now(mine[0])):0} m from middle to middle, {side:0} asked"); foreach (int i in Picture(ship, "friend")) yield return i; }
        }
        var from = mine.ToDictionary(s => s, Now); Hit(Key.Space); foreach (int i in Wait(5)) yield return i; foreach (int s in mine) Check("it lies still where he put it", Now(s).DistanceTo(from[s]) < 1, $"{View.Ship(s).Class.Name} {Now(s).DistanceTo(from[s]):0} m");
        foreach (int ship in mine)
        {
            if (Beside(ship, false) is not { } spot) continue; if (!_c.Paused) Hit(Key.Space); yield return 0; var to = Place1(spot); foreach (int i in Choose(ship)) yield return i; Over(to, 5000, 0); yield return 0; yield return 0; foreach (int i in Go(() => On(to), 0.3f)) yield return i; if (_c.Covered(_at) || _c.Nearest(_at) >= 0) continue; foreach (int i in Wait(1.5f)) yield return i; var ghost = _c.GhostNow; Draws(true); foreach (int i in Keep($"close-{ship}-ghost")) yield return i;
            foreach (int i in Click(MouseButton.Right)) yield return i; if (_c.Paused) Hit(Key.Space); float began = _c.Clock, still = began; var last = Now(ship); int says = (View.Ship(ship)?.Plan?.There ?? 0) - View.Tick; while (_c.Clock < began + 400 && View.Ship(ship) is { } v && (v.Plan != null || v.Motion.Speed > 0 || _c.Clock < Math.Max(still + 3, began + 12))) { if (Now(ship).DistanceTo(last) > 0.5f || v.Motion.W != 0 /* outside its berth it turns its nose first */) { last = Now(ship); still = _c.Clock; } yield return 0; } if (View.Ship(ship) == null) break; sent++;
            Check("it lies alongside where the outline lay", Now(ship).DistanceTo(ghost.At with { Y = 0 }) < 40 && Air(ship) is >= 20 and <= 150, $"{View.Ship(ship).Class.Name}: {Now(ship).DistanceTo(ghost.At with { Y = 0 }):0} m from the outline, {Air(ship)} m from the rock, {(View.Result != null ? "the battle is over, " : "")}after {still - began:0} s, said {says / 10f:0} s, told {View.Ship(ship).Order}, waits for {View.Ship(ship).WaitsFor}"); foreach (int i in Picture(ship, "sent")) yield return i;
        }
        GD.Print($"     {rocks} put beside a rock, {friends} beside a friend, {sent} sent alongside"); Check("enough was tried", rocks >= 1 && sent >= 1, $"{rocks}, {friends}, {sent}");
        Vector3 Place1((long X, long Y) p) => SpaceLog.Place(p.X, p.Y) with { Y = 0 };
        IEnumerable<int> Drag(int s, Vector3 to) { Over((Now(s) + to) / 2, Math.Max(7000, Now(s).DistanceTo(to) * 2.6f), 0); yield return 0; yield return 0; yield return 0; foreach (int i in Go(() => On(_c.Scene.Ships[s].Flight.Place(_c.Clock)), 0.3f)) yield return i; Mouse(MouseButton.Left, true); yield return 0; foreach (int i in Go(() => On(to), 0.5f)) yield return i; yield return 0; yield return 0; Mouse(MouseButton.Left, false); foreach (int i in Wait(0.4f)) yield return i; }
        IEnumerable<int> Picture(int s, string what) { Over(Now(s), 2600, 0); foreach (int i in Wait(0.6f)) yield return i; foreach (int i in Keep($"close-{s}-{what}")) yield return i; }
    }
}
