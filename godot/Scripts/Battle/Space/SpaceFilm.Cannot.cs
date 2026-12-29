using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Your Rake cannot catch the Decree II any more": is it true, and does it stand in the news and in the row? --space-trial cannot [setup=rose-weather] [seeds=1,2] [own=1] [for=600].
// Whole battles without pictures. Every call is followed to its end: did the ship have that enemy in reach once more before it was gone?
public partial class SpaceFilm
{
    IEnumerable<int> Cannots()
    {
        string setup = Opt("setup", "rose-weather"); int told = 0, right = 0; foreach (ulong seed in Opt("seeds", "1").Split(',').Select(ulong.Parse))
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space);
            var near = new Dictionary<(int, int), float>(); int before = 0;
            while (View.Result == null && _c.Clock < F("for", 600))
            {
                if (_c.Paused) Hit(Key.Space); yield return 0; if (_c.CannotCatch.Count > before) { var (who, foe, _) = _c.CannotCatch[before]; before = _c.CannotCatch.Count; yield return 0; string line = $"cannot catch the {_c.Log.Ships[foe].Class} any more"; int same = _c.Corner.Count(n => n.Contains(line)); GD.Print($"     {setup}, seed {seed}, {_c.Clock:0} s, the corner: {string.Join(" | ", _c.Corner)}"); Check("once, however many are after it", same <= _c.CannotCatch.Select(c => c.Foe).Distinct().Count(f => _c.Log.Ships[f].Class == _c.Log.Ships[foe].Class), string.Join(" | ", _c.Corner)); Check("the news says it", _c.Corner.Any(n => n.Contains(line)), string.Join(" | ", _c.Corner)); Check("and its row", _c.Does(who).StartsWith("Cannot catch", StringComparison.Ordinal) && _c.LineOf(who).Length > 0, $"{_c.Does(who)} / {_c.LineOf(who)}"); }
                foreach (var (who, foe, at) in _c.CannotCatch) if (!near.ContainsKey((who, foe)) && View.Ship(who) is { } s && View.Ship(foe) is { } f && Math.Sqrt(Math.Pow(s.Motion.Xmm - f.Motion.Xmm, 2) + Math.Pow(s.Motion.Ymm - f.Motion.Ymm, 2)) < s.Class.LongReachMm) near[(who, foe)] = _c.Clock;
            }
            foreach (var (who, foe, at) in _c.CannotCatch) { bool dead = _c.Log.Deaths.Any(d => d.Ship == foe), had = near.TryGetValue((who, foe), out float when); told++; if (!had) right++; GD.Print($"     {setup}, seed {seed}, {at,4:0} s: the {_c.Log.Ships[who].Class} ({who}) cannot catch the {_c.Log.Ships[foe].Class} ({foe}): {(had ? $"had it in reach after {when - at:0} s" : "never had it in reach again")}, that one {(dead ? "was destroyed" : "got away or lives")}"); }
            GD.Print($"     {setup}, seed {seed}: {_c.CannotCatch.Count} calls in {_c.Clock:0} s");
        }
        Check("nine of ten calls are true", told == 0 || right * 10 >= told * 9, $"{right} of {told}");
    }
}
