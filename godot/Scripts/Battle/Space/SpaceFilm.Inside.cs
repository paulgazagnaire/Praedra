using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// One click on the place that a big ship has to hold, with the whole fleet: every big one of them stands inside its ring at the end. --space-trial inside [setup=the-roll-call|burn-the-books] [side=1 or 0: whom the list gives the player] [seed=1] [for=170]
public partial class SpaceFilm
{
    /// <summary>The other side stays where it is and holds its fire.</summary>
    sealed class Asleep(int side) : Rules.ISpaceCommander { public IReadOnlyList<Rules.SpaceOrder> Think(Rules.SpaceView v) => v.Ships.Where(s => s.Side == side && s.Behaviour != Rules.SpaceBehaviour.Passive).Select(s => Rules.SpaceOrder.Behave(s.Id, Rules.SpaceBehaviour.Passive)).ToArray(); }

    IEnumerable<int> Inside()
    {
        string setup = Opt("setup", "the-roll-call"); int me = (int)F("side", setup == "the-roll-call" ? 1 : 0); SpaceCommand.AsListed = true; /* he leads whom the list gives him */ RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Against = new Asleep(1 - me), Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        if (View.Scene.Task is not { Kind: Rules.SpaceTaskKind.Hold, Place: { } ring }) { Check("there is a place to hold", false, setup); yield break; } Check("the player is who the trial means", _c.Side == me, $"{_c.Side}, not {me}"); var mid = SpaceLog.Place(ring.X, ring.Y); float reach = ring.ReachMm / 1000f; if (!_c.Paused) Hit(Key.Space); yield return 0;
        var big = Mine().Where(i => View.Ship(i).Class.Small == false).ToArray(); string Name1(int i) => $"{_c.Which(i)} {(_c.Scene.Ships[i].Flight.Place(_c.Clock) with { Y = 0 }).DistanceTo(mid):0} m"; Draws(true); foreach (int i in Choose(big[0])) yield return i; _ctrl = true; Hit(Key.A); _ctrl = false; yield return 0; Check("all of them are chosen", _c.Chosen.Count == Mine().Count(), $"{_c.Chosen.Count}");
        Over(mid, 14000, 0); foreach (int i in Wait(0.3f)) yield return i; int given = _c.Given; foreach (int i in Go(() => _c.Scene.Cam.UnprojectPosition(mid), 0.3f)) yield return i; foreach (int i in Wait(1)) yield return i; foreach (int i in Keep($"inside-{setup}-before")) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; yield return 0; yield return 0;
        Check("the click is an order for all of them", _c.Given > given && big.All(i => _c.NewestOf(i)?.Kind == Rules.SpaceOrderKind.Move), string.Join(", ", big.Select(i => $"{_c.Which(i)} {_c.NewestOf(i)?.Kind}"))); foreach (int i in big) if (_c.NewestOf(i) is { Points.IsDefaultOrEmpty: false } o) { float off = SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y).DistanceTo(mid); Check("every big one is sent to a place inside the ring", off <= reach, $"{_c.Which(i)}: {off:0} of {reach:0} m"); }
        Draws(false); /* the flight itself needs no pictures, Keep draws its own: beside other work this check ran out of its nine minutes */ Hit(Key.Space); yield return 0; float till = _c.Clock + F("for", 170), next = 0; while (View.Result == null && _c.Clock < till && !big.All(i => View.Ship(i) == null || In1(i))) { if (_c.Paused) Hit(Key.Space); if (_c.Clock >= next) { next = _c.Clock + 30; GD.Print($"     {_c.Clock,5:0} s  {string.Join(", ", big.Where(i => View.Ship(i) != null).Select(Name1))}"); } yield return 0; } float came = _c.Clock; foreach (int i in Wait(15)) yield return i; foreach (int i in Keep($"inside-{setup}-there")) yield return i;
        GD.Print($"     {setup}: after {came:0} s, and 15 s later {string.Join(", ", big.Where(i => View.Ship(i) != null).Select(Name1))}; the ring is {reach:0} m"); foreach (int i in big) if (View.Ship(i) != null) Check("and there it stands, and stays", In1(i), Name1(i));
        bool In1(int i) => (_c.Scene.Ships[i].Flight.Place(_c.Clock) with { Y = 0 }).DistanceTo(mid) <= reach;
    }
}
