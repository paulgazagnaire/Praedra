using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// "Let them go" (order of 28 December, 18:27): --space-trial letgo [setup=no-cover] [seed=1] [after=60] [click=1]; real=1: the game by the clock, for hands. So many seconds after the first sight all of theirs run but the biggest: neither the words nor the key. Fifteen seconds later that one runs too: now they stand under the clock, whole and over nothing else, with the ship that can still destroy one of them when there is one, and one key (or one click) ends the battle.
public partial class SpaceFilm
{
    /// <summary>The enemy of the rules, whose ships run at that second, and the biggest of them later.</summary>
    sealed class Runs(int side, float after, float later) : Rules.ISpaceCommander
    {
        readonly Rules.SimpleEnemy _script = new(side); readonly HashSet<int> _sent = new(); int _from = -1; public volatile int Stage;
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            if (_from < 0 && v.Ships.Any(s => s.Side == side && (s.SeenBy & 2 >> side) != 0)) _from = v.Tick + (int)(after / SpaceLog.Tenth); var mine = v.Ships.Where(s => s.Side == side).ToArray(); if (_from >= 0 && v.Tick >= _from) Stage = v.Tick >= _from + (int)(later / SpaceLog.Tenth) ? 2 : 1;
            int last = Stage == 1 ? mine.OrderByDescending(s => s.Class.HullMilli).ThenBy(s => s.Id).First().Id : -1; var orders = _script.Think(v).Where(o => !_sent.Contains(o.Ship)).ToList(); if (Stage > 0) foreach (var s in mine.Where(s => s.Id != last && s.CannotLeave == null && _sent.Add(s.Id))) { orders.RemoveAll(o => o.Ship == s.Id); orders.Add(Rules.SpaceOrder.Retreat(s.Id)); } return orders;
        }
    }

    IEnumerable<int> LetsGo()
    {
        string setup = Opt("setup", "no-cover"); int me = F("own", 0) > 0 ? 1 : 0; var foe = new Runs(1 - me, F("after", 60), 15); RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = true, ByHand = Real ? 0 : Dt, Led = F("led", 1) > 0, Against = foe, Seed = (ulong)F("seed", 1), Choice = Opt("foe", "") is { Length: > 0 } theirs ? new SpaceChoice { Place = Opt("place", "shallows"), Side = me, Fleets = me == 0 ? [Rules.SpaceFleet.Parse(Opt("fleet", "Subpoena+Mandate")), Rules.SpaceFleet.Parse(theirs)] : [Rules.SpaceFleet.Parse(theirs), Rules.SpaceFleet.Parse(Opt("fleet", "Barricade+Rake"))] } : null /* a battle of its own: fleet=Subpoena+Mandate foe=Rake+Dodger place=shallows */ }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; me = _c.Side; if (Real) { Draws(true); while (true) yield return 0; } if (_c.Paused) Hit(Key.Space); yield return 0; Draws(false); int early = 0; float next = 0; bool stood = false;
        while (View.Result == null && !_c.CanLetGo && _c.Clock < F("for", 900)) { if (_c.Paused) Hit(Key.Space); else if (_c.Clock > next && !View.MayLetGo) { next = _c.Clock + 10; Hit(Key.Y); if (foe.Stage == 1) early++; } if (foe.Stage < 2) stood |= _c.CanLetGo; yield return 0; }
        Check("not while one of them stays, and the key does nothing", !stood && early > 0, $"{early} times"); if (View.Result != null || !_c.CanLetGo) { Check("they run", false, $"{setup}: {View.Result} at {_c.Clock:0} s"); yield break; }
        int runs = Foes().Count(); float at = _c.Clock; for (int i = 0; i < 8 / Dt && View.Result == null && _c.CanLetGo && _c.StillGets == null; i++) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        Draws(true); for (int i = 0; i < 3; i++) yield return 0; string still = _c.StillSays; var box = _c.LetGoBox; Check("it stands under the clock, whole in the picture", box.HasArea() && new Rect2(Vector2.Zero, Size).Encloses(box), $"{box}"); Check("and it still runs, no stop", !_c.Paused, $"{_c.Clock:0.0} s"); foreach (int i in Keep($"letgo-{setup}")) yield return i;
        GD.Print($"     {setup}: all of them run since {at:0} s, {runs} in sight; {(still == "" ? "nobody can destroy one" : still)}"); if (View.Result != null) { Check("it was over before he could press", false, $"{View.Result.Reason}"); yield break; }
        int left = View.Scene.Ships.Length - Mine().Count() - _c.Log.Ships.Count(s => !s.Hand && (_c.Log.Deaths.Any(d => d.Ship == s.Id) || _c.Log.Lefts.Any(l => l.Ship == s.Id))) - _c.Log.Ships.Count(s => s.Hand && !Mine().Contains(s.Id)); Check("one of them or more", _c.LetGoWords == (left == 1 ? "Let it go" : "Let them go"), $"{_c.LetGoWords}: {left}");
        Hit(Key.Space); for (int i = 0; i < 3; i++) yield return 0; Check("stopped: it stands where it stood", _c.Paused && _c.LetGoBox == box, $"{_c.LetGoBox}"); Hit(Key.Space); for (int i = 0; i < 3; i++) yield return 0; Check("and again when it goes on", !_c.Paused && (!_c.CanLetGo || _c.LetGoBox == box), $"{_c.LetGoBox}");
        Hit(Key.Key1); foreach (int i in Go(() => _c.LetGoBox.GetCenter(), 0.2f)) yield return i; for (int i = 0; i < 3; i++) yield return 0; if (_c.CanLetGo) Check("at the pointer: that it ends the battle, and no order for a ship", _c.Helps.StartsWith("Ends the battle"), _c.Helps); foreach (int i in Keep($"letgo-{setup}-hand")) yield return i;
        int given = _c.Given; if (_c.CanLetGo) { foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; Check("a right click on it sends nobody and ends nothing", _c.Given == given && View.Result == null, $"{_c.Given - given} orders"); }
        if (_c.StillGets != null) { Hit(Key.Space); for (int i = 0; i < 3; i++) yield return 0; /* it stands still: a Wasp was out of reach before the hand was there */ } if (_c.StillGets is { } it) { foreach (int i in Press("still")) yield return i; yield return 0; Check("a click on the second line chooses that ship and gives no order", _c.Chosen.SequenceEqual([it.Ship]) && _c.Given == given, $"{string.Join(",", _c.Chosen)}, {_c.Given - given} orders"); } if (_c.Paused) { Hit(Key.Space); yield return 0; }
        var own = Mine().ToArray(); int pressed = View.Tick, flew = _c.Scene.Wing.All.Count(q => !q.You && q.Flies(_c.Clock) && q.Seen(_c.Clock)); if (F("click", 0) > 0) foreach (int i in Press("letgo")) yield return i; else Hit(Key.Y); Draws(false); for (int i = 0; i < 2 / Dt && View.Result == null; i++) yield return 0;
        Check("one key ends it", View.Result is { LetGo: true, Reason: Rules.SpaceEndReason.Left } r && r.Winner == me && r.Tick - pressed <= 20, $"{View.Result} {(View.Result?.Tick ?? 0) - pressed} ticks later"); var ended = _c.Host.Ended; Check("he keeps what he had, and they got away", ended != null && own.All(i => ended.Ships[i].Fate == Rules.ShipFate.OnField) && ended.Ships.Where(s => s.Side != me).All(s => s.Fate != Rules.ShipFate.OnField), ended == null ? "" : string.Join(", ", ended.Ships.Select(s => $"{s.Class.Name} {s.Fate}")));
        for (int i = 0; i < 40 / Dt && !_c.CardStands; i++) yield return 0; Check("they jump: none of them hangs behind the card", _c.Log.Ships.Where(s => !s.Hand).All(s => !_c.Scene.Ships[s.Id].Node.Visible), string.Join(", ", _c.Log.Ships.Where(s => !s.Hand && _c.Scene.Ships[s.Id].Node.Visible).Select(s => s.Class))); Check("nor one of their squadrons", !_c.Scene.Wing.All.Any(q => !q.You && q.Flies(_c.Clock) && q.Seen(_c.Clock)), string.Join(", ", _c.Scene.Wing.All.Where(q => !q.You && q.Flies(_c.Clock) && q.Seen(_c.Clock)).Select(q => q.Kind.Name))); GD.Print($"     {flew} of their squadrons flew in sight when he pressed"); Check("the card stands there and says who got away", _c.CardStands && _c.CardSays.Contains("got away"), _c.CardSays); foreach (int i in Wait(1)) yield return i; Draws(true); foreach (int i in Keep($"letgo-{setup}-card")) yield return i;
    }
}
