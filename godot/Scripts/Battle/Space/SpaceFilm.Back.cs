using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The second sight: --space-trial back [setup=no-cover seeds=1,6 for=500 shots=DIR]. "The Rake is back" stops the battle: then that Rake stands in the free part of the picture, whole, not under the ship's panel (the critic of build 28, 26 December, 22:50)
public partial class SpaceFilm
{
    IEnumerable<int> Backs()
    {
        string setup = Opt("setup", "no-cover"); var seeds = Opt("seeds", "1,6").Split(',').Select(int.Parse).ToArray(); int backs = 0; for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { ByHand = Dt, Led = true, Setup = setup, Seed = (ulong)seed, StopsForDying = false }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 20; i++) yield return 0; Hit(Key.Space); while (_c.Opening) yield return 0; foreach (int i in Wait(0.5f)) yield return i; if (_c.Paused) Hit(Key.Space);
            float until = F("for", 500); int asked = -1; while (View.Result == null && _c.Clock < until && Mine().Any())
            {
                if (!_c.Paused) _c.Hurry(_c.Clock + 0.2f); yield return 0; if (!Mine().Any()) break; int big = Mine().MaxBy(i => _c.Log.Ships[i].Length); if (_c.Chosen.Count == 0 && asked != big) { asked = big; foreach (int i in Choose(big)) yield return i; if (seed % 2 == 0) Hit(_c.KeyOf(big)); /* twice: the camera goes with it */ } if (!_c.Paused) continue;
                string says = _c.WaitsSays ?? ""; if (Foes().FirstOrDefault(f => says.StartsWith($"The {View.Ship(f).Class.Name} is back"), -1) is >= 0 and int foe)
                {
                    foreach (int i in Wait(1.7f)) yield return i; backs++; var those = Foes().Where(f => says.StartsWith($"The {View.Ship(f).Class.Name} is back")).ToArray(); string where = $"seed {seed}, {_c.Clock:0} s, \"{says}\": {string.Join(", ", those.Select(f => $"{Spot(f)}"))}, the {_c.Log.Ships[big].Class} {Spot(big)}, {_c.Eye.Across:0} m across, follows {_c.Eye.Follows}, panel {_c.Chosen.Count == 1}"; GD.Print($"     {where}");
                    Check("whoever is back is whole in the free part of the picture", those.Any(_c.Whole), where); Check("and its hull is under no panel", those.Any(_c.HullFree), where); Check("nor half gone in the shade beside one", those.Any(f => !_c.Shades().Any(q => q.Intersects(HullBox(f)))), where); Check("the biggest ship of the player is not under one either", _c.HullFree(big) || !new Rect2(Vector2.Zero, Size).HasPoint(Spot(big)), where); if (backs <= 6) foreach (int i in Keep($"back-{seed:00}-{_c.Clock:0}")) yield return i;
                }
                else foreach (int i in Wait(1)) yield return i; Hit(Key.Space); yield return 0; yield return 0;
            }
        }
        Check("somebody came back", backs > 0, "nobody");
    }

    /// <summary>--space-trial first: whoever has never sent a ship. At every stop the words at the pointer say how (QA-244); a click with one finger does not let the ship go but says it again, the second one does; after three orders the words are short. And no words at the pointer over a ship, a ring or a name as long as one of the four sides is free.</summary>
    IEnumerable<int> Firsts()
    {
        while (_c.Opening) { Hit(Key.Space); yield return 0; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; int own = Mine().First(); if (_c.Chosen.Count > 0) Hit(Key.Escape); yield return 0; yield return 0;
        int clean = 0; for (int n = 0; n < 60; n++)
        {
            int ship = Mine().ElementAt(n % Mine().Count()); var p = Spot(ship) + new Vector2(Any(-120, 120), Any(-90, 60)); if (!Clear(p)) continue; foreach (int i in Go(() => p, 0.1f)) yield return i; foreach (int i in Wait(0.5f)) yield return i; if (!_c.TagShows || _c.Pointed >= 0) continue; var tag = _c.HelpBox; var over = Mine().Where(s => tag.Intersects(HullBox(s))).Select(s => _c.Log.Ships[s].Class).ToArray(); int names = _c.NamesAt.Count(b => b.Intersects(tag)); clean++;
            Check("the words at the pointer lie on no ship and no name", over.Length == 0 && names == 0, $"\"{_c.TagSays}\" at {tag.Position:0} for {_at:0}: on {string.Join(", ", over)}, {names} names"); if (n < 4) foreach (int i in Keep($"first-{n}")) yield return i;
        }
        Check("words were seen beside ships", clean > 10, $"{clean}");
        for (int k = 0; k < 4; k++)
        {
            foreach (int i in Choose(own)) yield return i; if (!_c.Paused) Hit(Key.Space); var p = FreeSpot(); foreach (int i in Go(() => p, 0.3f)) yield return i; foreach (int i in Wait(1.2f)) yield return i; string says = _c.TagSays; GD.Print($"     after {k} orders: \"{says}\""); if (k < 3) { Check("at a stop it says how to send a ship", says.StartsWith("Two-finger tap it goes there") || says.Contains("form"), $"after {k} orders: \"{says}\""); foreach (int i in Wait(3)) yield return i; Check("and it stays while the pointer rests", _c.TagShows, $"after {k} orders"); } else Check("after three orders it is short", !says.StartsWith("Two-finger"), says); if (k == 0) foreach (int i in Keep("first-how")) yield return i;
            foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; if (k < 3) { Check("one finger keeps the ship and says how", _c.Chosen.Contains(own) && _c.TagSays.StartsWith("Two fingers:"), $"after {k}: {_c.Chosen.Count} chosen, \"{_c.TagSays}\""); if (k == 0) foreach (int i in Keep("first-one-finger")) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; }
            Check("and is let go with the next one", _c.Chosen.Count == 0, $"after {k}: {_c.Chosen.Count}"); foreach (int i in Choose(own)) yield return i; foreach (int i in Wait(2.6f)) yield return i; int before = _c.Given; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("two fingers send it", _c.Given == before + 1, $"after {k}: {_c.Given - before}"); Hit(Key.Space); foreach (int i in Wait(2)) yield return i; Hit(Key.Space); yield return 0; yield return 0;
        }
    }
    Rect2 HullBox(int ship) { var s = _c.Scene.Ships[ship]; var (at, bow) = (Spot(ship), s.Long / 2 / (_c.Eye.Across / Size.X)); return new Rect2(at - new Vector2(bow, bow * 0.6f), new Vector2(bow, bow * 0.6f) * 2); }
}
