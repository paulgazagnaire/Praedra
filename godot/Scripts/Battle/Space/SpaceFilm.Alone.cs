using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Alone in its dock (order 242): --space-trial alone [seed=406] [own=1] [from=600] [for=1200]. Night Shift on Hard, both sides led by the rules engine, seen by the raiders (own=1) or by the guard. When the Tender is all that is left of the guard the line under
// the clock counts down to the moment in which its crew gives up; then the news and the card at the end say so.
public partial class SpaceFilm
{
    IEnumerable<int> Alones()
    {
        int me = (int)F("own", 1); ulong seed = (ulong)F("seed", 406); var hard = Rules.AdmiralGrade.Hard; Rules.ISpaceCommander Guard(Rules.SpaceScene scene) => Rules.SpaceFight.Enemy(scene, 0, hard, seed);
        SpaceCommand.AsListed = false; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "night-shift", Side = me, Opens = false, StopsAtContact = false, ByHand = Dt, Fought = 0, Led = true, Seed = seed, Leader = new Both(me == 1 ? null : Guard, 1), Against = new Both(me == 1 ? Guard : null, 1) }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; var lines = new List<string>(); string last = ""; bool kept = false, away = false; int least = int.MaxValue; bool down = true;
        while (View.Result == null && _c.Clock < F("for", 1200))
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; if (View.DockAlone is not { } dock) continue; down &= dock.In <= least; least = dock.In; string says = System.Text.RegularExpressions.Regex.Replace(_c.TaskSays, @"\d+ s", "N s"); if (says != last) { lines.Add($"{_c.Clock:0.0} s: {_c.TaskSays}"); last = says; }
            if (dock.Runs && dock.In < 450 && !kept) { kept = true; foreach (int i in Keep($"alone-{me}")) yield return i; } if (!dock.Runs && !away) { away = true; foreach (int i in Keep($"alone-{me}-away")) yield return i; }
        }
        foreach (string l in lines) GD.Print($"     {l}"); GD.Print($"     {View.Result} at {_c.Clock:0} s; news: {string.Join(" | ", _c.News)}"); Check("the line under the clock counts down to it", least < 20 && down && lines.Any(l => l.Contains("is alone: its crew gives up in")), $"{least} ticks were left");
        Check("the news says that its crew gave up", _c.News.Any(n => n.EndsWith("Tender's crew gives up and blows it up")), string.Join(" | ", _c.News)); Check("and nobody is told that it runs", !_c.News.Any(n => n.Contains("The Tender runs")), ""); Draws(true); for (int i = 0; i < 12 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(3)) yield return i; foreach (int i in Keep($"alone-{me}-end")) yield return i;
        Check("and the card at the end too", _c.Card.Says.Contains("Tender was alone in its dock, and its crew gave up."), _c.Card.Says);
    }

    /// <summary>The Admiral who guards, made when his scene is known, or the plain leader.</summary>
    sealed class Both(System.Func<Rules.SpaceScene, Rules.ISpaceCommander> guard, int side) : Rules.ISpaceCommander
    {
        Rules.ISpaceCommander _leads; public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v) => (_leads ??= guard?.Invoke(v.Scene) ?? new Rules.SimpleEnemy(side)).Think(v);
    }
}
