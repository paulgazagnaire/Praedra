using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What he came for burns (order 223): --space-trial burnt [seed=5] [part=home|click|stay] [for=900]. Night Shift, he leads the Collective and sends everybody at the Tender; the guard runs but for its biggest ship, so that it does not take all night. When the Tender is gone nobody of his goes for another enemy by himself, a moment later the battle stands, once, and asks: everybody home, or stay.
public partial class SpaceFilm
{
    IEnumerable<int> Burnts()
    {
        string part = Opt("part", "home"); SpaceCommand.AsListed = true; /* he leads the raiders, as in the game; a trial leads the Hand if nothing is said */ RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "night-shift", Opens = false, StopsAtContact = true, ByHand = Dt, Led = false, Against = new Runs(0, 5, 9999), Seed = (ulong)F("seed", 5) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space); yield return 0;
        var duty = View.Scene.Task; bool Burns() => duty.Ships.All(i => _c.Log.Deaths.Any(d => d.Ship == i && d.At <= _c.Clock)); bool early = false; int[] was = []; float next = 0;
        void Goes() // everybody goes for the Tender: a leader of its own went home without it as soon as the rules had moved the start a little
        {
            if (_c.Clock < next) return; next = _c.Clock + 5; int t = duty.Ships[0]; foreach (int i in Mine().ToArray()) { var o = View.Ship(i).Order; if (View.Ship(t) != null) { if (o is not { Kind: Rules.SpaceOrderKind.Attack } || o.Target != t) _c.Host.Give(Rules.SpaceOrder.Attack(i, t)); } else if (o == null && View.Marks.Where(m => m.Id == t).ToArray() is [var m, ..]) _c.Host.Give(Rules.SpaceOrder.Move(i, (m.Motion.Xmm, m.Motion.Ymm))); }
        }
        while (View.Result == null && !Burns() && _c.Clock < F("for", 900)) { early |= _c.BurntAsked; if (_c.Paused) Hit(Key.Space); was = [.. _c.Chosen]; Goes(); yield return 0; }
        Check("the Tender burns", Burns() && View.Result == null, $"{_c.Clock:0} s, {View.Result}"); if (!Burns() || View.Result != null) yield break; Check("not a word of it before", !early, ""); _c.Led = false; float at = _c.Clock; bool on = false; void Look1() => on |= _c.News.Any(n => n.Contains(" on to the ") && n.Contains("Tender"));
        while (View.Result == null && !_c.AsksBurnt && _c.Clock < at + 25) { Look1(); if (_c.Paused) Hit(Key.Space); yield return 0; }
        Check("the battle stands and asks", _c.AsksBurnt && _c.Paused, $"{_c.Clock - at:0.0} s later"); if (!_c.AsksBurnt) yield break; Check("he sees it burn first", _c.Clock - at >= 1.2f, $"{_c.Clock - at:0.0} s"); Draws(true); foreach (int i in Wait(1.6f)) yield return i; var rest = _c.TheRest.ToHashSet(); string[] said = _c.Halves(); GD.Print($"     {_c.Clock:0.0} s: {_c.WaitsSays} | {_c.TakesSays} | {string.Join(" | ", said)} | {_c.TaskSays}");
        Check("the clock says what burns", _c.WaitsSays.Trim() == "The Tender burns.", _c.WaitsSays); Check("and what still counts", System.Text.RegularExpressions.Regex.IsMatch(_c.TakesSays, @"^Get home: \d+% of your fleet is left, 50% must get there\.$"), _c.TakesSays); Check("once, not in two lines", _c.TaskSays == "", _c.TaskSays);
        Check("everybody who can go is chosen", rest.Count > 0 && _c.Chosen.ToHashSet().SetEquals(rest) && Mine().Where(i => View.Ship(i).CannotLeave == null && View.Ship(i).Order?.Kind != Rules.SpaceOrderKind.Retreat).All(rest.Contains), string.Join(" ", _c.Chosen)); int can = rest.Count(i => !Rules.WayOut.TooLate(View, i)); Check("both answers stand there, the way home first, with this battle's own forecast", said.Length == 2 && said[0].StartsWith(rest.Count == 1 ? "Home: " : "Everybody home: ") && said[1] == Stays() && _c.HomeGets == can, $"{string.Join(" / ", said)}; {can} of {rest.Count}");
        Check("nobody went on to the next enemy by himself", !on && Mine().All(i => View.Ship(i).Order is not { Kind: Rules.SpaceOrderKind.Attack } o || !_c.Log.Deaths.Any(d => d.Ship == o.Target)), string.Join(" | ", _c.News)); foreach (int i in Keep($"burnt-{part}")) yield return i;
        string Stays() { int busy = rest.Count(i => View.Ship(i)?.Order is { Kind: not Rules.SpaceOrderKind.Escort } o && (o.Kind != Rules.SpaceOrderKind.Attack || View.Ship(o.Target) != null)); return busy == 0 ? "Stay: they hold here until you give an order." : busy == rest.Count ? "Stay: they go on as they are." : "Stay: some go on as they are, the others hold here."; }
        Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; Check("Escape lets go of the ships, and the question stays", _c.Chosen.Count == 0 && _c.Halves().SequenceEqual(said) && _c.Paused, string.Join(" / ", _c.Halves()));
        int given = _c.Given; if (part == "home") Hit(Key.R); else if (part == "stay") Hit(Key.Space); else { foreach (int i in Go(() => _c.ButtonAt("home"), 0.4f)) yield return i; foreach (int i in Wait(0.3f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; } yield return 0; yield return 0; Check("then the question is gone", _c.Halves().Length == 0, string.Join(" / ", _c.Halves()));
        if (part == "stay")
        {
            Check("Stay goes on, and orders nobody anything", !_c.Paused && _c.Given == given, $"stands {_c.Paused}, {_c.Given - given} orders"); var held = Mine().Where(i => View.Ship(i).Order == null).ToArray(); for (float t = _c.Clock; _c.Clock < t + 20 && View.Result == null;) { Look1(); if (_c.Paused) Hit(Key.Space); yield return 0; } if (View.Result != null) { GD.Print($"     over: {View.Result}"); yield break; }
            Check("they hold where they are for twenty seconds", held.Where(i => View.Ship(i) != null).All(i => View.Ship(i).Order is null or { Kind: Rules.SpaceOrderKind.Escort }) && !on, string.Join(" ", held.Where(i => View.Ship(i) != null).Select(i => $"{_c.Log.Ships[i].Class} {View.Ship(i).Order?.Kind}"))); Check("the line under the clock is back", _c.TaskSays.StartsWith("It burns. Get out: "), _c.TaskSays); foreach (int i in Keep("burnt-stay-20")) yield return i; yield break;
        }
        Check("everybody is sent home", rest.Where(i => View.Ship(i) != null).All(i => _c.NewestOf(i)?.Kind == Rules.SpaceOrderKind.Retreat), string.Join(" ", rest.Select(i => $"{_c.Log.Ships[i].Class} {_c.NewestOf(i)?.Kind}"))); if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(2)) yield return i; Check("and on the way", rest.Where(i => View.Ship(i) != null).All(i => View.Ship(i).Order?.Kind == Rules.SpaceOrderKind.Retreat), ""); foreach (int i in Keep($"burnt-{part}-goes")) yield return i;
        Draws(false); while (View.Result == null && _c.Clock < at + 400) { if (_c.Paused) Hit(Key.Space); yield return 0; } Check("and the raid is won", View.Result is { } r && r.Winner == 1, $"{View.Result} at {_c.Clock:0} s");
    }
}
