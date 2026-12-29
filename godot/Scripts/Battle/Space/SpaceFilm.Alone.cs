using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Alone in its dock (order 242): --space-trial alone [seed=1] [own=1] [for=700]. Night Shift, seen by the raiders (own=1) or by the guard (own=0). The whole guard goes home at once, and of the raiders everybody small; the big ones lie down before the Tender and
// hold their fire. When it is all that is left of the guard, the line under the clock counts down to the moment in which its crew gives up; then the news and the card at the end say so.
public partial class SpaceFilm
{
    IEnumerable<int> Alones()
    {
        int me = (int)F("own", 1); Rules.ISpaceCommander guard = new Leaves(), raiders = new LiesBefore(); SpaceCommand.AsListed = false;
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "night-shift", Side = me, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1), Leader = me == 1 ? raiders : guard, Against = me == 1 ? guard : raiders }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; var lines = new List<string>(); string last = ""; bool kept = false, away = false; int least = int.MaxValue; bool down = true, field = false;
        while (View.Result == null && _c.Clock < F("for", 700))
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; if (View.DockAlone is not { } dock) continue; field |= _c.KeepsWho != "" || _c.News.Any(n => n.Contains("field does not let")); down &= dock.In <= least; least = dock.In; string says = System.Text.RegularExpressions.Regex.Replace(_c.TaskSays, @"\d+ s", "N s"); if (says != last) { lines.Add($"{_c.Clock:0.0} s: {_c.TaskSays}"); last = says; }
            if (dock.Runs && dock.In < 450 && !kept) { kept = true; foreach (int i in Keep($"alone-{me}")) yield return i; } if (!dock.Runs && !away) { away = true; foreach (int i in Keep($"alone-{me}-away")) yield return i; }
        }
        foreach (string l in lines) GD.Print($"     {l}"); GD.Print($"     {View.Result} at {_c.Clock:0} s; news: {string.Join(" | ", _c.News)}"); Check("the line under the clock counts down to it", least < 20 && down && lines.Any(l => l.Contains("is alone: its crew gives up in")), $"{least} ticks were left");
        Check("no field is said to keep a ship that lies in its dock", !field, ""); Check("the news says that its crew gave up", _c.News.Any(n => n.EndsWith("Tender's crew gives up and blows it up")), string.Join(" | ", _c.News)); Check("and nobody is told that it runs", !_c.News.Any(n => n.Contains("The Tender runs")), ""); Draws(true); for (int i = 0; i < 12 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(3)) yield return i; foreach (int i in Keep($"alone-{me}-end")) yield return i;
        Check("and the card at the end too, in the line and at the ship itself", _c.Card.Says.Contains("Tender was alone in its dock, and its crew gave up.") && _c.Card.Says.Contains("Tender: its crew gave up, "), _c.Card.Says);
    }

    /// <summary>Everybody of the guard who can goes home from the first second on.</summary>
    sealed class Leaves : Rules.ISpaceCommander
    {
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v) => v.Tick % 50 != 1 ? [] : [.. v.Ships.Where(s => s.Side == 0 && s.CannotLeave == null && s.Order?.Kind != Rules.SpaceOrderKind.Retreat).Select(s => Rules.SpaceOrder.Retreat(s.Id))];
    }
    /// <summary>The small ones go home, the big ones to the Tender: they hold their fire there.</summary>
    sealed class LiesBefore : Rules.ISpaceCommander
    {
        public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v)
        {
            if (v.Tick % 50 != 1) return []; var dock = v.Scene.Ships[v.Scene.Task.Ships[0]]; var orders = new List<Rules.SpaceOrder>(); int n = 0;
            foreach (var s in v.Ships.Where(s => s.Side == 1))
            {
                if (!s.Class.Armoured) { if (s.CannotLeave == null && s.Order?.Kind != Rules.SpaceOrderKind.Retreat) orders.Add(Rules.SpaceOrder.Retreat(s.Id)); continue; }
                if (s.Behaviour != Rules.SpaceBehaviour.Passive) orders.Add(Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive));
                if (v.Tick == 1) orders.Add(Rules.SpaceOrder.Move(s.Id, (dock.X / 2 + (n++ - 2) * 1_100_000L, dock.Y * 7 / 10)));
            }
            return orders;
        }
    }
}
