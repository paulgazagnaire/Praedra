using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of the ring that comes up under two fingers held still (70-the-battle-screen, C4): --space-trial ring setup=no-way-out from=60
public partial class SpaceFilm
{
    /// <summary>Every choice of the ring, on free space, on a friend and on an enemy, anywhere in the picture: all of it is in the picture, no two words touch, and letting go on it gives that order; in the middle it is the plain click, and a quick click never brings it up.</summary>
    IEnumerable<int> RingMenu()
    {
        var met = new Dictionary<string, int>(); while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } if (_c.Paused) Hit(Key.Space); for (int k = 0; k < 8 && !Foes().Any(); k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; } if (!_c.Paused) Hit(Key.Space); yield return 0;
        for (int n = 0; n < 60 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); if (mine.Length == 0) break; int own = mine[n % mine.Length]; foreach (int i in Choose(own)) yield return i; if (n % 4 == 3 && mine.Length > 1) foreach (int i in Beside(mine[(n + 1) % mine.Length])) yield return i; Check("it is chosen", _c.Chosen.Contains(own), $"{own}, but chosen {string.Join(" ", _c.Chosen)}, key {_c.KeyOf(own)}");
            var kinds = new List<int> { -1 }; if (Foes().Any()) kinds.Add(Foes().ElementAt(n % Foes().Count())); if (mine.Length > 1) kinds.Add(mine[(n + 2) % mine.Length]); int on = kinds[n % kinds.Count]; if (_c.Chosen.Contains(on)) on = -1; if (on >= 0) { Over(_c.Scene.Ships[on].Flight.Place(_c.Clock) + new Vector3(Any(-2500, 2500), 0, Any(-1200, 1200)), Any(6000, 9000), 0); yield return 0; yield return 0; }
            Vector2 At() => on >= 0 ? Spot(on) : _at; var free = new Vector2(Any(30, Size.X - 30), Any(30, Size.Y - 30)); foreach (int i in Go(() => on >= 0 ? Spot(on) : free, 0.2f)) yield return i; if (_c.Covered(_at) || on < 0 && _c.Nearest(_at) >= 0) continue; if (on >= 0 && _c.MeantAt(_at) is >= 0 and var meant && meant != on) continue; /* another ship lies over it there: the ring is that one's */ int given = _c.Given;
            Mouse(MouseButton.Right, true); foreach (int i in Wait(0.2f)) yield return i; Check("not before a third of a second", !_c.MenuShows.Any(), ""); foreach (int i in Wait(0.3f)) yield return i; var all = _c.MenuShows.ToArray(); if (all.Length == 0) { Mouse(MouseButton.Right, false); yield return 0; Check("it comes up", _c.Offered == 1 || _c.Offered == 0 && on >= 0 && !mine.Contains(on) && _c.Chosen.All(i => View.Ship(i)?.Class.Batteries.IsDefaultOrEmpty == true) /* no guns: nothing to choose from at an enemy */, $"on {on} at {_at}, {_c.Offered} choices, chosen {string.Join(" ", _c.Chosen)}"); continue; }
            var pick = n % 7 == 6 ? default : all[_dice.RandiRange(0, all.Length - 1)]; Check("all of it in the picture", all.All(a => new Rect2(Vector2.Zero, Size).HasPoint(a.At)), string.Join(", ", all)); Check("nobody is sent round behind any more, and a small ship not from afar at a big one", all.All(a => !a.Name.Contains("behind") && (a.Name != "From afar" || View.Ship(on)?.Class.Armoured != true || _c.Chosen.Any(i => View.Ship(i) is { Class.Small: false }))), string.Join(", ", all.Select(a => a.Name))); Check("it lies over nothing else that is written", _c.MenuOver < 0.02f, $"{_c.MenuOver:0.00} of it, {all.Length} choices, the button went down at {_at}"); if (Opt("shots", "") != "") foreach (int i in Keep($"ring-{n:00}")) yield return i;
            if (pick.Name != null) { foreach (int i in Go(() => pick.At + new Vector2(0, 12), 0.2f)) yield return i; foreach (int i in Go(() => pick.At, 0.1f)) yield return i; yield return 0; Check("the one under the pointer lights up", _c.MenuOn == pick.Name, $"{_c.MenuOn} instead of {pick.Name}"); if (Opt("shots", "") != "") foreach (int i in Keep($"ring-{n:00}-{pick.Name.Replace(' ', '-')}")) yield return i; }
            Mouse(MouseButton.Right, false); yield return 0; Check("it is gone", !_c.MenuShows.Any(), ""); foreach (int i in Wait(0.3f)) yield return i; string name = pick.Name ?? "the middle"; met[name] = met.GetValueOrDefault(name) + 1; Hit(Key.Space); foreach (int i in Wait(0.4f)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0;
            if (View.Ship(own) is not { } s) continue; var o = s.Order; string got = $"{name}: ship {own} of {string.Join(" ", _c.Chosen)} on {on}: {o?.Kind} {o?.Target} {o?.Manner} {s.Behaviour}, {_c.Refused}"; Check("an order went out", _c.Given > given || _c.Refused != null, got); if (_c.Refused != null) continue; bool wing = View.Ships.Any(x => x.Id == own) && name.StartsWith("Fighters"); if (wing) continue; // whom the squadrons go for is the wing's check
            bool right = name switch { "Attack" => o is { Kind: Rules.SpaceOrderKind.Attack, Manner: Rules.AttackManner.Close } && o.Target == on, "From afar" => o is { Kind: Rules.SpaceOrderKind.Attack, Manner: Rules.AttackManner.KeepAway } && o.Target == on, "Hold" => !s.Class.HasBeam || o is { Manner: Rules.AttackManner.Hold } && o.Target == on, "Escort" => o is { Kind: Rules.SpaceOrderKind.Escort } && o.Target == on, "Back up" => o is { Kind: Rules.SpaceOrderKind.Back }, "Move quietly" => o is { Kind: Rules.SpaceOrderKind.Move } && s.Behaviour == Rules.SpaceBehaviour.Passive, "Move" or "Move in formation" => o is { Kind: Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Escort }, _ => o != null }; Check("the order is the one he let go on", right || View.Ship(on) == null && on >= 0, got);
        }
        GD.Print("     " + string.Join(", ", met.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => $"{m.Key} {m.Value}"))); Check("enough was tried", met.Count >= 7, string.Join(", ", met.Keys));
    }
}
