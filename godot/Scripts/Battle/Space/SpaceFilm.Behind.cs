using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of three things a hand does while the picture is in its way (orders 83 to 85): --space-trial behind setup=two-lamps from=100 [part=panel|ride|rest]
public partial class SpaceFilm
{
    /// <summary>A ship under the panel takes the click; under the list the lines keep theirs. A click while the camera rides means the ship that was under the pointer, and the ride is over. The words at the pointer go after two seconds and come back with the next movement.</summary>
    IEnumerable<int> Behinds()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } for (int k = 0; k < 40 && !Foes().Any(); k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; } if (!_c.Paused) Hit(Key.Space); yield return 0; string part = Opt("part", ""); bool Does(string p) => part is "" || part == p;
        for (int n = 0; Does("panel") && n < 24 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); if (mine.Length == 0) break; int own = mine[n % mine.Length]; foreach (int i in Choose(own)) yield return i; foreach (int i in Wait(0.3f)) yield return i;
            var others = View.Ships.Where(s => s.Id != own).Select(s => s.Id).ToArray(); if (others.Length == 0) break; int on = others[n / 2 % others.Length]; bool foe = Foes().Contains(on); var at = _c.Scene.Ships[on].Flight.Place(_c.Clock);
            // the camera so that the ship lies under the panel at the lower right, or under a line of the list at the lower left
            bool list = n % 4 == 3; int line = mine[(n + 1) % mine.Length]; var box = list ? _c.ListBox : _c.PanelBox; var goal = list ? _c.RowAt(line) : box.Position + box.Size * new Vector2(Any(0.25f, 0.75f), Any(0.3f, 0.7f)); float wide = Any(6000, 9000); Over(at, wide, 0); yield return 0; yield return 0; for (int k = 0; k < 6; k++) { var off = _c.FieldAt(Spot(on)) - _c.FieldAt(goal); Over(_c.Eye.Look + off, wide, 0); yield return 0; yield return 0; }
            if (!box.HasPoint(Spot(on))) continue; foreach (int i in Go(() => Spot(on), 0.2f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; if (!(list ? _c.ListBox : _c.PanelBox).HasPoint(_at)) continue; if (Opt("shots", "") != "") foreach (int i in Keep($"behind-{n:00}")) yield return i;
            if (list) { foreach (int i in Go(() => _c.RowAt(line), 0.1f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; Check("a line of the list keeps its click", _c.Chosen.Count == 1 && _c.Chosen.Contains(line), $"line {line}, ship {on} behind it: {string.Join(",", _c.Chosen)}"); continue; }
            Check("no hole in the shade is so big that the words lose their ground", _c.Holes.All(h => h <= 100), $"{string.Join(" ", _c.Holes.Select(h => $"{h:0}"))}"); Check("the ship under the panel is meant", _c.Pointed == on, $"ship {on} at {Spot(on)}, pointer {_at}: {_c.PointerOn}"); if (_c.Pointed != on) continue; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.2f)) yield return i; var o = _c.NewestOf(own);
            Check("the click reaches it", o != null && o.Target == on && o.Kind == (foe ? Rules.SpaceOrderKind.Attack : Rules.SpaceOrderKind.Escort) || _c.Refused != null, $"ship {own} on {on}: {o?.Kind} {o?.Target}");
        }
        for (int n = 0; Does("ride") && n < 20 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); var foes = Foes().ToArray(); if (mine.Length == 0 || foes.Length == 0) break; int own = mine[n % mine.Length], on = foes[n / 2 % foes.Length]; foreach (int i in Choose(own)) yield return i; var at = _c.Scene.Ships[on].Flight.Place(_c.Clock); Over(at + new Vector3(Any(-1500, 1500), 0, Any(-900, 900)), 8000, 0); yield return 0; yield return 0;
            foreach (int i in Go(() => Spot(on), 0.2f)) yield return i; if (_c.Pointed != on) continue; _c.Eye.Go(look: _c.Eye.Look + new Vector3(Any(-1, 1) > 0 ? 3000 : -3000, 0, 1500)); int late = 0; while (late++ < 12 && _c.Pointed == on && Spot(on).DistanceTo(_at) < 3) yield return 0; foreach (int i in Go(() => Spot(on), 0.05f)) yield return i;
            bool rode = _c.Eye.Rides, was = _c.Pointed == on; Mouse(MouseButton.Right, true); foreach (int i in Wait(0.15f)) yield return i; bool rests = !_c.Eye.Rides; Mouse(MouseButton.Right, false); foreach (int i in Wait(0.2f)) yield return i; if (!rode || !was) continue; var o = _c.NewestOf(own);
            Check("a click during a ride means the ship", o is { Kind: Rules.SpaceOrderKind.Attack } && o.Target == on || _c.Refused != null, $"ship {own} on {on}: {o?.Kind} {o?.Target}"); Check("and ends the ride", rests, "");
        }
        for (int n = 0; Does("rest") && n < 6; n++)
        {
            foreach (int i in Choose(Mine().First())) yield return i; var p = FreeSpot(); foreach (int i in Go(() => p, 0.2f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; Check("words at the pointer", _c.TagShows, _c.TagSays); foreach (int i in Wait(2.2f)) yield return i; Check("they go when it rests", !_c.TagShows, _c.TagSays); foreach (int i in Go(() => p + new Vector2(5, 3), 0.1f)) yield return i; yield return 0; Check("they come back", _c.TagShows, _c.TagSays);
        }
    }
}
