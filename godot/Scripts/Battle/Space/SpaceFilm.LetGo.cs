using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Let them go" (order 219): --space-trial letgo [setup=no-cover] [seed=1] [click=1]. A battle led by the plain leader until all that is left of theirs runs: before that neither the words nor the key; then they stand under the clock, clear of everything, the news names a ship that can still catch one, and one key (or one click) ends it.
public partial class SpaceFilm
{
    IEnumerable<int> LetsGo()
    {
        string setup = Opt("setup", "no-cover"); foreach (int i in Fresh(setup, (ulong)F("seed", 1), true, true)) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; Draws(false); int early = 0; float next = 20;
        while (View.Result == null && !_c.CanLetGo && _c.Clock < F("for", 900)) { if (_c.Paused) Hit(Key.Space); else if (_c.Clock > next && !View.MayLetGo) { next += 40; Hit(Key.Y); early++; } yield return 0; }
        if (View.Result != null || !_c.CanLetGo) { GD.Print($"     {setup}: nobody ran, {View.Result?.Reason} at {_c.Clock:0} s"); Check("they run", false, setup); yield break; } Check("before that the key does nothing", early > 0 && View.Result == null, $"{early} times"); int runs = Foes().Count(); var own = Mine().ToArray(); float at = _c.Clock; Draws(true); for (int i = 0; i < 8 / Dt && View.Result == null && _c.CanLetGo && !_c.Corner.Any(n => n.Contains(" can still catch ")); i++) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        string catches = _c.Corner.FirstOrDefault(n => n.Contains(" can still catch ")); yield return 0; var box = _c.LetGoBox; Check("it stands under the clock, whole in the picture", box.HasArea() && new Rect2(Vector2.Zero, Size).Encloses(box), $"{box}"); Check("and it still runs, no stop", !_c.Paused, $"{_c.Clock:0.0} s"); foreach (int i in Keep($"letgo-{setup}")) yield return i;
        GD.Print($"     {setup}: all of them run since {at:0} s, {runs} in sight; {catches ?? "nobody can catch one"}"); if (View.Result != null) { Check("it was over before he could press", false, $"{View.Result.Reason}"); yield break; }
        own = Mine().ToArray(); int pressed = View.Tick; if (F("click", 0) > 0) foreach (int i in Press("letgo")) yield return i; else Hit(Key.Y); for (int i = 0; i < 2 / Dt && View.Result == null; i++) yield return 0;
        Check("one key ends it", View.Result is { LetGo: true, Reason: Rules.SpaceEndReason.Left } r && r.Winner == View.Side && r.Tick - pressed <= 20, $"{View.Result} {(View.Result?.Tick ?? 0) - pressed} ticks later"); var ended = _c.Host.Ended; Check("he keeps what he had, and they got away", own.All(i => ended.Ships[i].Fate == Rules.ShipFate.OnField) && ended.Ships.Where(s => s.Side != View.Side).All(s => s.Fate is Rules.ShipFate.GotAway or Rules.ShipFate.Destroyed or Rules.ShipFate.Left or Rules.ShipFate.Waiting), string.Join(", ", ended.Ships.Select(s => $"{s.Class.Name} {s.Fate}")));
        for (int i = 0; i < 40 / Dt && !_c.CardStands; i++) yield return 0; Check("the card stands there and says who got away", _c.CardStands && _c.CardSays.Contains("got away"), _c.CardSays); foreach (int i in Wait(1)) yield return i; foreach (int i in Keep($"letgo-{setup}-card")) yield return i;
    }
}
