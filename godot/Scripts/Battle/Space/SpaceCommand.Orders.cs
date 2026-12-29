using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What a click orders, what the player sees before he clicks, and what stays on the field afterwards. The way, the seconds, the lines of fire and the sight all come from the rules engine
// (Preview, FireLines, OutlineAt); this file only draws them. An answer that is not there yet shows nothing.
public partial class SpaceCommand
{
    readonly Dictionary<int, int> _given = new(); readonly Dictionary<int, Rules.SpaceOrder> _newest = new(); readonly Dictionary<int, SpaceHost.Way> _held = new(); // orders the battle's view does not know yet: given after this tick; the order; its way
    readonly Dictionary<int, float> _lie = new(); // how the outline lay in the moment of the click: it stays so until a way says better
    readonly List<(Vector3 At, float Born, bool Foe, int Ship)> _rings = new();

    static float Deg(int heading) => SpaceLog.Nose(heading); static float Degrees(int turn) => turn / 1e6f; // where a bow points in the picture; and a turn, or a heading beside the rules' own places
    static Vector3 Place(in Rules.Motion m) => SpaceLog.Place(m.Xmm, m.Ymm);
    static Vector3 Ahead(float nose) { float a = Mathf.DegToRad(nose); return new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)); }
    static int Facing(Vector3 from, Vector3 to) { var (x, y) = SpaceLog.Mm(to - from); return Rules.SpaceMath.Direction(x, y); }

    // ---------------------------------------------------------------- what a ship has been told

    Rules.SpaceOrder OrderOf(int ship) => _newest.TryGetValue(ship, out var o) ? o.Kind == Rules.SpaceOrderKind.Stop ? null : o : _view.Tick == 0 && _view.Scene.Ships[ship].Escorts is >= 0 and int friend ? Rules.SpaceOrder.Escort(ship, friend, _view.Scene.Ships[ship].Bearing) : _view.Ship(ship)?.Order; // before the first tick: what the set-up tells it, the battle takes it with the start
    Rules.Plan PlanOf(int ship) => _held.TryGetValue(ship, out var w) ? w.Plan : _newest.ContainsKey(ship) || _awaits.Contains(ship) ? null : _view.Ship(ship)?.Plan;
    readonly HashSet<int> _awaits = new(); // ships whose order has been taken and whose way to it is not laid out yet
    /// <summary>The waypoints that are left, the last one is where it ends. A retreat ends at the edge, at a place the rules choose: it stands here as the last one once they have taken the order (the waypoints alone: <see cref="Set"/>).</summary>
    ImmutableArray<(long X, long Y)> Left(int ship)
    {
        if (OrderOf(ship) is not { Kind: Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back or Rules.SpaceOrderKind.Retreat } o) return []; return _newest.ContainsKey(ship) ? o.Points : o.Points[Math.Min(_view.Ship(ship).Leg, o.Points.Length - 1)..];
    }

    /// <summary>How many waypoints the way of a ship does not reach yet.</summary>
    int Without(int ship) => _held.TryGetValue(ship, out var held) ? held.Ahead : _newest.TryGetValue(ship, out var o) ? o.Points.Length + (o.Kind == Rules.SpaceOrderKind.Retreat ? 1 : 0) : _view.Ship(ship)?.WayAhead.Length ?? 0;

    /// <summary>Where the way of a move ends, and how the ship lies there if that is known already.</summary>
    (Vector3 At, float Nose)? End(int ship)
    {
        var left = Left(ship); var plan = PlanOf(ship); if (left.IsEmpty && !Retreats(ship) || Retreats(ship) && _newest.ContainsKey(ship) && (plan == null || Without(ship) > 0)) return null; if (plan != null && Without(ship) == 0) return (Place(plan.Rest), Deg(OrderOf(ship).Facing ?? plan.Rest.H)); // the way ends when the ship is there, a last turn may still go on
        var last = SpaceLog.Place(left[^1].X, left[^1].Y); var from = left.Length > 1 ? SpaceLog.Place(left[^2].X, left[^2].Y) : _s.Ships[ship].Flight.Place(_clock); return (last, OrderOf(ship).Facing is int f ? Deg(f) : _lie.TryGetValue(ship, out float nose) ? nose : Deg(Facing(from, last)));
    }
    Vector3 Chevron(int ship, (Vector3 At, float Nose) end) => end.At + Ahead(end.Nose) * (_s.Ships[ship].Long * 0.5f + 24 * Pixel());

    (int Ship, int Point)? PointAt(Vector2 p)
    {
        foreach (int s in _chosen) { var left = Set(s); for (int i = 0; i < left.Length - (Retreats(s) ? 0 : 1); i++) if (Screen(SpaceLog.Place(left[i].X, left[i].Y)).DistanceTo(p) < 15) return (s, i); } return null;
    }

    // ---------------------------------------------------------------- what a click means

    /// <summary>The orders a right click there gives. look: the button is held and has been dragged to there: the ship will look that way.</summary>
    Rules.SpaceOrder[] OrdersAt(Vector2 p, bool add, Vector2? look)
    {
        if (_chosen.Count == 0) return []; int mark = _rightMark > -2 ? _rightMark : EdgeAt(p), on = mark >= 0 ? mark : add || _backing || _turns || look != null ? -1 : Under(p) is >= 0 and int hull ? hull : MarkAt(p) is >= 0 and int left ? left : Aims(p); if (_turns) return _chosen.Select(i => Turned(i, Ground(look ?? p))).ToArray(); if (mark >= 0 && (_chosen.Count == 1 && _chosen[0] == mark || _view.Ship(mark) == null && LostAt(mark) == null)) return []; // a mark at the edge is the ship, not the place behind it (59-played-again, point 4)
        if (on >= 0 && _chosen.Count == 1 && _chosen[0] == on) on = -1;
        bool lost = on >= 0 && _view.Ship(on) == null; if (_holds) return on >= 0 && !Mine(on) && !lost ? HoldOrders(on) : []; if (on >= 0 && !lost) return Mine(on) ? _chosen.Where(i => i != on).Select(i => Rules.SpaceOrder.Escort(i, on, Bearing(i, on))).ToArray() : Attacks(on, i => ClickManner(i, on)); // whoever holds it goes on holding it: only H lets go
        if (lost && !add && !_backing && look == null && HuntOrders(on) is { } hunt) return hunt; // it is after the ship, not the place (order 143)
        if (!lost && !add && !_backing && look == null && Unknown(p) is { } heard) return Rules.SpaceBattle.WhoGoes(Told(), _chosen) is var (go, behind) ? [.. go.Select(i => Rules.SpaceOrder.Towards(i, heard.Number, ClickManner(i, -1))), .. behind] : [];
        int? hides = null; var goal = lost ? Known(on) with { Y = 0 } /* an enemy nobody sees: to where it was seen last. rule: 69-the-big-night board, order 128 */ : _chosen.Count == 1 ? Snug(_chosen[0], Ground(p), out hides) : Ground(p); int[] who = [.. Free(_chosen)]; var mid = who.Select(From).Aggregate(Vector3.Zero, (a, b) => a + b) / who.Length; int? facing = look is Vector2 l ? Facing(goal, Ground(l)) : hides;
        if (_form is { } form && who.Length > 1 && !_backing && !add) { var to = SpaceLog.Mm(goal); return [.. Rules.Formation.Orders(_view, who, form, to.X, to.Y, facing)]; }
        var stand = InsidePlace(who, goal, i => From(i) - mid, _backing || add); var moves = who.Select(i =>
        {
            var at = SpaceLog.Mm(who.Length == 1 ? goal : stand.TryGetValue(i, out var there) ? there : goal + From(i) - mid); if (_backing) return Rules.SpaceOrder.Back(i, at.X, at.Y) with { Facing = facing };
            var before = add ? Set(i) : []; if (add && Retreats(i)) return Rules.SpaceOrder.Retreat(i, [.. before, at]); return Rules.SpaceOrder.Move(i, [.. before, at]) with { Facing = facing };
        }).ToArray();
        return add ? moves : [.. Rules.Formation.InTurn(_view, moves)]; // one after the other, so that nobody shuts another one in
        // several ships keep the places they have to one another; added waypoints count from the ends of their ways
        Vector3 From(int i) => add && Set(i) is { IsEmpty: false } left ? SpaceLog.Place(left[^1].X, left[^1].Y) : _s.Ships[i].Flight.Place(_clock);
    }

    const float WellInside = 0.7f, PlaceClick = 0.5f, Between1 = 250; // share of the ring's radius inside which the big ones are to stand, and inside which a click is one on the place itself; metres between two of them
    /// <summary>
    /// Several are sent to the place that a big ship has to hold: every big one of them gets a place inside its ring. They keep the places they have to one another, and whoever would come to lie outside comes in as far as it must,
    /// beside the others and not on them. With one click on the wreck of the Roll Call the Grudge had stopped outside the ring and the Hauler on it: the clock never counted for them (the critic of build 34). A small one counts for nothing there and stays where it is.
    /// </summary>
    Dictionary<int, Vector3> InsidePlace(int[] who, Vector3 goal, Func<int, Vector3> off, bool no)
    {
        var all = new Dictionary<int, Vector3>(); if (no || who.Length < 2 || DutyIs != Rules.SpaceTaskKind.Hold || Duty.Place is not { } ring) return all; var mid = SpaceLog.Place(ring.X, ring.Y); float most = ring.ReachMm / 1000f * WellInside; if (goal.DistanceTo(mid) > ring.ReachMm / 1000f * PlaceClick) return all;
        var big = who.Where(i => _view.Ship(i) is { Class.Small: false }).OrderBy(i => i).ToArray(); foreach (int i in big) all[i] = In(goal + off(i) - mid);
        for (int round = 0; round < 40; round++) { bool near = false; foreach (int i in big) foreach (int j in big) if (i < j && Need(i, j) is var need && all[i].DistanceTo(all[j]) is var far && far < need) { near = true; var way = far > 1 ? (all[j] - all[i]) / far : Vector3.Right.Rotated(Vector3.Up, i); all[i] = In(all[i] - way * (need - far) * 0.55f); all[j] = In(all[j] + way * (need - far) * 0.55f); } if (!near) break; }
        foreach (int i in big) all[i] += mid; return all;
        Vector3 In(Vector3 at) { at.Y = 0; return at.LimitLength(most); } float Need(int i, int j) => (_s.Ships[i].Long + _s.Ships[j].Long) / 2 + Between1;
    }

    /// <summary>All the chosen ones go at one enemy: the small ones cover the biggest of them until its shield is down. rule: m7-space-battle §19.6 (order 121)</summary>
    Rules.SpaceOrder[] Attacks(int on, Func<int, Rules.AttackManner> how) => [.. Rules.SpaceBattle.AttackTogether(Told(), _chosen, on, how).Select(o => HoldsBy(o.Ship) == on ? Rules.SpaceOrder.Hold(o.Ship, on) : o)]; // whoever holds it goes on holding it: only H lets go
    /// <summary>What he sees, with the orders that he has given since the last tick: while the battle is stopped a Bond that has just been told to go home still lies there without one. rule: m7-space-battle §19.6 (order 230)</summary>
    Rules.SpaceView Told() => _newest.Count == 0 ? _view : _view with { Ships = [.. _view.Ships.Select(s => s.Side == Side ? s with { Order = OrderOf(s.Id) } : s)] };
    bool GoesAt(int ship, int foe) => OrderOf(ship) is { } o && (o.Kind == Rules.SpaceOrderKind.Attack && o.Target == foe || o.Until == foe);

    /// <summary>An escort keeps the side of the friend it is on now, counted as the rules count it: from the friend's nearest seen enemy, or from its bow.</summary>
    int Bearing(int ship, int friend) => SideOf(friend, _view.Ship(ship).Motion);
    /// <summary>The side of a friend on which this place lies, counted the same way.</summary>
    int SideOf(int friend, Rules.Motion to)
    {
        var f = _view.Ship(friend).Motion; var foe = _view.Ships.Where(e => e.Side != Side).OrderBy(e => Rules.SpaceMath.Length(e.Motion.Xmm - f.Xmm, e.Motion.Ymm - f.Ymm)).FirstOrDefault();
        return Rules.SpaceMath.Delta(foe == null ? f.H : Rules.SpaceMath.Direction(foe.Motion.Xmm - f.Xmm, foe.Motion.Ymm - f.Ymm), Rules.SpaceMath.Direction(to.Xmm - f.Xmm, to.Ymm - f.Ymm));
    }

    /// <summary>What the left button would order if it let go of a way's end, its chevron or a waypoint there.</summary>
    Rules.SpaceOrder[] Dragged(Vector2 p)
    {
        if (Retreats(_gripShip)) { var set = Set(_gripShip); return _grip == Grip.Point && _gripPoint < set.Length ? [Rules.SpaceOrder.Retreat(_gripShip, [.. set.SetItem(_gripPoint, SpaceLog.Mm(Ground(p)))])] : []; } if (OrderOf(_gripShip) is not { Kind: Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back } o || End(_gripShip) is not { } end) return []; var left = Left(_gripShip); o = o with { Points = left }; var at = SpaceLog.Mm(Ground(p));
        return [_grip switch { Grip.Look => o with { Facing = Facing(end.At, Ground(p)) }, Grip.End => o with { Points = left.SetItem(left.Length - 1, SpaceLog.Mm(Snug(_gripShip, Ground(p) + _gripOff, out int? hides))), Facing = hides ?? o.Facing }, _ => _gripPoint < left.Length ? o with { Points = left.SetItem(_gripPoint, at) } : o }];
    }

    void Drop(int ship, int point) { var left = Set(ship); if (point < left.Length) Give([Retreats(ship) ? Rules.SpaceOrder.Retreat(ship, [.. left.RemoveAt(point)]) : OrderOf(ship) with { Points = left.RemoveAt(point) }]); }

    /// <summary>For the checks: how many orders the player has given.</summary>
    public int Given { get; private set; }
    /// <summary>The ship that a raid came for lies in its dock and flies for nobody (its guns, its field and its squadrons are free): a tap there is answered with a sentence, no outline of it lies at the pointer, and whoever takes all ships takes the others. rule: m7-space-battle §31.8</summary>
    bool Docked(int ship) => _view.Ship(ship)?.CannotLeave == "dock";
    string CannotFly => $"The {_log.Ships[_chosen.Find(Docked)].Class} lies in its dock and cannot fly";
    IEnumerable<int> Free(IEnumerable<int> ids) { var all = ids.ToArray(); return all.Any(i => i < _log.Ships.Length && !Docked(i)) ? all.Where(i => i >= _log.Ships.Length || !Docked(i)) : all; }
    Rules.SpaceOrder[] Flown(Rules.SpaceOrder[] orders) => orders.Any(o => Docked(o.Ship)) ? [.. orders.Where(o => o.Kind is Rules.SpaceOrderKind.Behaviour or Rules.SpaceOrderKind.Field or Rules.SpaceOrderKind.Stop || !Docked(o.Ship))] : orders;
    void Give(Rules.SpaceOrder[] orders)
    {
        if (Over || Watching) return;
        _ordered |= orders.Length > 0; if (orders.Length == 0) { if (_chosen.Count == 0) Refuse(NoShip, _mouse); return; } if (Flown(orders) is var fly && fly.Length < orders.Length) { if (fly.All(o => Docked(o.Ship))) { Refuse(CannotFly, Pointer); _backing = _turns = _holds = _strikes = false; _barUntil = -99; return; } orders = fly; } // told with others it stays silent, alone it says why, and the next click chooses again
        if (_stealthy.Count > 0) orders = Loud(orders);
        var did = new HashSet<string>(StringComparer.Ordinal); // one tap is one thing learnt, for however many ships
        foreach (var o in orders.Any(o => o.Leader >= 0) ? orders : orders.OrderByDescending(o => _log.Ships[o.Ship].Length).ThenBy(o => o.Ship).ToArray()) // the biggest first: the others lay their ways round it
        {
            _host.Give(o); Given++; if (_grip == Grip.None || _backing) did.Add(o.Kind switch { Rules.SpaceOrderKind.Attack => "attack", Rules.SpaceOrderKind.Escort => "escort", Rules.SpaceOrderKind.Back => "back", Rules.SpaceOrderKind.Move => o.Points.Length > 1 ? "more" : "move", Rules.SpaceOrderKind.Retreat => "retreat", _ => "" }); if (o.Kind == Rules.SpaceOrderKind.Behaviour) { _behaves[o.Ship] = (o.Behaviour, _view.Tick); continue; } if (o.Kind == Rules.SpaceOrderKind.Field) { _switched[o.Ship] = (o.Switch, _view.Tick); continue; } _manner.Remove(o.Ship); _given[o.Ship] = _view.Tick; _newest[o.Ship] = o; _held.Remove(o.Ship); if (_shown?.Ways.FirstOrDefault(w => Same(w.Order, o)) is { Plan: not null } way) _held[o.Ship] = way; else if (o.Kind is Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back && _shown?.Ways.FirstOrDefault(w => w.Order.Ship == o.Ship && w.Order.Kind == o.Kind && w.Order.Points.Length == o.Points.Length && w.Ahead == 0) is { Plan: not null } near) _held[o.Ship] = near with { Order = o, Plan = Bent(near.Plan, SpaceLog.Mm(_flows.TryGetValue(o.Ship, out var flow) ? flow.At : SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y))) }; if (_noses.TryGetValue(o.Ship, out float nose)) _lie[o.Ship] = nose; else _lie.Remove(o.Ship); _tapped.Remove(o.Ship); if (_flows.TryGetValue(o.Ship, out var lay) && _ghosts.Any(g => g.Ship == o.Ship) && Ground(_mouse) is var hand && hand.DistanceTo(lay.Hand) < _s.Ships[o.Ship].Long) _tapped[o.Ship] = (hand + lay.At - lay.Hand, lay.Nose); /* as it lay to the pointer; when the pointer has jumped since the last picture nobody saw it anywhere */ _sent[o.Ship] = _real; if (orders.All(q => q.Ship == o.Ship) && !GetsAway(o)) _alone1[o.Ship] = _real; _toldAt[o.Ship] = _clock; if (GetsAway(o)) _fledAt[o.Ship] = _clock; else if (_fledAt.Remove(o.Ship) && _third.Contains(o.Ship) && _onceMore.Add(o.Ship)) _third.Remove(o.Ship); /* sent back in after it was told to save itself: the battle may ask about it once more (the Admiral, order 176) */ // what was on the screen at the click stays there
            if (!o.Points.IsEmpty) _rings.Add((SpaceLog.Place(o.Points[^1].X, o.Points[^1].Y), _real, false, -1)); else if (LostAt(o.Target) is { } mark) _rings.Add((Place(mark.Motion), _real, true, -1)); else if (o.Target >= 0) _rings.Add((default, _real, o.Kind == Rules.SpaceOrderKind.Attack, o.Target)); _rings.Add((default, _real, false, o.Ship)); // the ship that takes the order answers
        }
        if (did.Count > 1) did.Remove("escort"); /* some cover, or stay with a big ship, while the others attack or go and look: he has not learnt to send an escort by that */ foreach (string what in did) Did(what); _backing = _turns = _holds = _strikes = false; _barUntil = -99; _gaveAt = _real; Restores(true);
    }
    /// <summary>How a ship behaves as the player set it last. The battle takes that with its next tick, and while it is stopped there is none.</summary>
    Rules.SpaceBehaviour? BehaviourOf(Rules.ShipView s) => s == null ? null : _behaves.TryGetValue(s.Id, out var b) ? b.Now : s.Behaviour; readonly Dictionary<int, (Rules.SpaceBehaviour Now, int Tick)> _behaves = new();
    static bool Same(Rules.SpaceOrder a, Rules.SpaceOrder b) => SpaceHost.Same(a, b); readonly Dictionary<int, float> _sent = new(); // when the player gave a ship its last order

    /// <summary>The battle's thread has worked out the way of an order that was given.</summary>
    void Took(SpaceHost.Way w)
    {
        int ship = w.Order.Ship; if (w.Why != null) { if (!Watching) Refuse(Why(w.Why), Vector2.Inf); if (w.Order.Kind == Rules.SpaceOrderKind.Behaviour) _behaves.Remove(ship); if (w.Order.Kind == Rules.SpaceOrderKind.Field) _switched.Remove(ship); } if (!_newest.TryGetValue(ship, out var o) || !ReferenceEquals(o, w.Order)) return; if (w.Why != null) { _newest.Remove(ship); _given.Remove(ship); _held.Remove(ship); } else if (w.Plan != null && !(w.Searching && _held.TryGetValue(ship, out var saw) && _real - _sent.GetValueOrDefault(ship, -9) < Late && w.Plan.Arrive - w.Tick > (saw.Plan.Arrive - saw.Tick) * 1.1f + 20)) _held[ship] = w; // what he saw stays until a way is there that is as good; refused at once, also in the pause: the old order stands
    }

    static string Why(string why) => why switch { "engines" => "Its engines are shot out", "jump" => "Its jump drive is broken", "dock" => "It lies in its dock", "burnt" => "Its jump drive is burnt out", "unseen" => "Nobody sees that ship now", "guns" => "It has no guns left", "noway" => "There is no way through to there", "gone" => "That ship is gone", "nofield" => "It has no field", "nobeam" => "It has no Hold beam", "broken" => "That is shot out", "size" => "Too big for this Hold beam", "friend" => "That is one of yours", "none" => "It carries no squadrons", "aboard" => "They are aboard already", "out" => "They are out already", "ready" => "They are ready and start when a shield falls", "nocarrier" => "There is no ship left to land on", "squadron" => "Squadrons guard ships only", "nocontact" => "Nothing is heard there any more", _ => "It cannot do that" };
    (string Text, Vector2 At, float Until) _no;
    void Refuse(string why, Vector2 at) => _no = (why, at.IsFinite() ? at : _mouse, _real + 2.5f);

    // ---------------------------------------------------------------- the answer before the click

    /// <summary>For whoever films: what the way in this picture was asked for.</summary>
    public string Asked => _shown == null ? "no way shown" : string.Join("; ", _shown.Ways.Select(w => $"{w.Order.Kind} of ship {w.Order.Ship} from ({_view.Ship(w.Order.Ship)?.Motion.Xmm / 1000},{_view.Ship(w.Order.Ship)?.Motion.Ymm / 1000}) to {string.Join(" ", w.Order.Points.Select(p => $"({p.X / 1000},{p.Y / 1000})"))} facing {w.Order.Facing / 1e6f}: {(w.Plan == null ? "none" : $"{(w.Plan.Arrive - _view.Tick) / 10f:0.0} s, tick {_view.Tick}")}"));
    /// <summary>For the check: what kind of order is under the pointer.</summary>
    public string Placing => string.Join(" ", _want.Select(o => $"{o.Kind} {o.Target}"));
    /// <summary>For the check: seconds since the last answer that held a way.</summary>
    public float AnswerAge => _real - _keptAt.When;
    /// <summary>For the check: how old the last answer with a way is, for what, and what is asked now.</summary>
    public string WhyGone => $"last answer {_real - _keptAt.When:0.00} s old, {(_keptWay == null ? "none" : _keptAt.Kind == _wantKind ? "same kind" : "another kind")}; asked {string.Join("; ", _want.Select(o => $"{o.Kind} {string.Join(" ", o.Points.Select(p => $"({p.X / 1000},{p.Y / 1000})"))}"))}; newest answer {_asked - (_host.Told?.Ask ?? 0)} questions back, {(_host.Told?.Ways.Any(w => w.Plan != null) == true ? "with" : "without")} a way";
    const float Late = 0.5f, First = 0.12f, Near2 = 24, Follows1 = 1500; // seconds after which an old answer goes; and after which the first one is shown that comes, however poor; pixels: an answer for a place so near is the answer for here; metres: so far a way is bent after the pointer at full light
    int _asked; readonly Dictionary<int, (Vector3 At, int Kind, float When)> _asks = new(); SpaceHost.Answer _shown, _keptWay; (Vector3 At, int Kind, float When) _keptAt; readonly Dictionary<int, float> _noses = new(); (Vector2 P, int Kind, int Tick) _last; Rules.SpaceOrder[] _want = []; float _lit, _wantSince; int _wantKind;
    /// <summary>The ships as they would lie: at the pointer in every picture, however long the answer takes.</summary>
    readonly List<(int Ship, Vector3 At, float Nose)> _ghosts = new(); bool _late;

    /// <summary>What the player could order with the pointer where it is: in the order view it follows the pointer, in the running battle it shows as long as the right button is down.</summary>
    Rules.SpaceOrder[] Wanted()
    {
        if (Watching || Rests) return []; if (OnRetreat) return LeaveOrders(Input.IsKeyPressed(Key.Shift)); if (OnPower() is { } would) return would; if (_strikes) return []; if (_overPanel || _onTop || _drop != null || _mouse.X < 0) return []; if (_left) return _drawn && _grip is Grip.End or Grip.Look or Grip.Point ? Dragged(_mouse) : []; bool add = Input.IsKeyPressed(Key.Shift);
        if (_right) return MenuUp && _menuOver >= 0 ? _menu[_menuOver].Orders : OrdersAt(_pressed, add, _drawn ? _mouse : null); return !_backing && !_turns && !_holds && !_strikes && (!_host.Paused || (_onEnd = (_onEnd || _calm > 0.5f) && Kept(_mouse))) ? [] : OrdersAt(_mouse, add, null);
    }

    bool _onEnd; // the pointer rested on the end of a given way and has not left it since. One that runs across it takes its ghost along, or that would flicker; but on the way from the tap to the arrow no second outline goes with it (review 56, seen again after order 171)
    const float Room = 15; // pixels round a thing on the field that still count as the thing
    /// <summary>On the end of a way that has been given, on its arrow, between the two, or on a waypoint: the player wants to take hold of it, so no new order is shown over it (review 56). A two-finger tap there still gives one.</summary>
    bool Kept(Vector2 p) => (_under < 0 || _chosen.Contains(_under)) && (PointAt(p) != null || _chosen.Any(s => !Retreats(s) && End(s) is { } e && (OnEnd(s, e, p) || Between(Screen(e.At), Screen(Chevron(s, e)), p) < Room)));
    bool OnEnd(int ship, (Vector3 At, float Nose) end, Vector2 p) => SpaceOutline.Off(SpaceOutline.Of(_s.Ships[ship].Kind, Pose(end.At, end.Nose), Towards(end.At)).Select(Screen).ToArray(), p) < Room;
    static float Between(Vector2 a, Vector2 b, Vector2 p) { var d = b - a; return p.DistanceTo(a + d * Math.Clamp((p - a).Dot(d) / Math.Max(1e-3f, d.LengthSquared()), 0, 1)); }
    /// <summary>The enemy the pointer rests on; the lines between it and the chosen ships are asked for where they are now.</summary>
    int Aim => _under >= 0 && !Mine(_under) && !_left && !Watching && !Rests ? _under : -1;

    void Ask()
    {
        _snugBy = Vector3.Zero; KeepMarks(); /* the marks of this picture: at under two pictures a second those of the last one count as gone, and the way of a flight to the place was shown under the words "Hunt the Rake" (the critic of build 29) */ _want = Flown(Wanted()); _ghosts.Clear(); _late = false; int aim = Aim; if (_want.Length == 0) _noses.Clear(); if (_want.Length == 0 && aim < 0) { _shown = null; _last = default; _wantKind = 0; _lit = Math.Max(0, _lit - _step * 2); /* the pointer only passes over the end of a way that he has given: what comes back within half a second has its way at once */ return; }
        int kind = HashCode.Combine(_want.Length, aim, _want.Length == 0 ? -1 : HashCode.Combine(_want[0].Ship, _want[0].Kind, _want[0].Target, _want[0].Points.Length, _want[0].Manner, _want[0].Switch), HashCode.Combine(_chosen.Count, _loose.Count), _right && _drawn, _left ? _grip : Grip.None); var on = Ground(_mouse); var now = (new Vector2(MathF.Round(on.X), MathF.Round(on.Z)), kind, _view.Tick); if (kind != _wantKind) { _wantKind = kind; _wantSince = _real; }
        if (now != _last) { _last = now; _asks[++_asked] = (Ground(_mouse), kind, _real); _host.Ask(_asked, _want, aim >= 0 ? _chosen.ToArray() : [], aim >= 0 && (_strikes || LooseAlone) ? Wings().Select(f => f.Id).ToArray() : null, aim); foreach (int old in _asks.Keys.Where(k => k < _asked - 200).ToArray()) _asks.Remove(old); }
        // the newest answer to this kind of question whose ways are worth showing; the ghost and the end of its way are led to the pointer meanwhile (Ghost, Flows). One that is flown only until a better one is found turns the ship round for a moment and is not shown,
        // unless there is nothing else for a while; when no answer comes at all, the last way goes after half a second and a small turning mark says that the battle is thinking (order 171)
        var told = _host.Told; bool real = told != null && (told.Ways.Length == 0 || told.Ways.Any(w => w.Plan != null || w.Field != null || w.Showing != null || w.Holds != null || w.Why != null && w.Order.Manner == Rules.AttackManner.Hold));
        if (real && told != _keptWay && _asks.TryGetValue(told.Ask, out var q) && (told.Ripe || (_keptWay != null && _keptAt.Kind == q.Kind && _real - _keptAt.When < Late ? _keptWay.Ask == told.Ask && !_keptWay.Ripe : _real - _wantSince > First))) { _keptWay = told; _keptAt = (q.At, q.Kind, _real); }
        _shown = null; float bright = 0; if (_keptWay != null && _keptAt.Kind == kind) { if (told == _keptWay && Screen(_keptAt.At).DistanceTo(_mouse) < Near2) _keptAt.When = _real; if (_real - _keptAt.When < Late) { _shown = _keptWay; bright = _keptAt.At.DistanceTo(Ground(_mouse)) < Follows1 ? 1 : Back; } }
        _lit = _shown == null ? Math.Max(0, _lit - _step) /* the pointer has come upon a ship or left one: the last way stays with the ghost until the next one is there, it does not go out */ : _lit == 0 ? bright : Mathf.MoveToward(_lit, bright, (float)GetProcessDeltaTime() * 8); _late = _shown == null && _want.Length > 0 && _real - _wantSince > Late;
        foreach (var o in _want) if (Ghost(o) is { } g) _ghosts.Add(g);
    }

    // ---------------------------------------------------------------- lines on the field

    static readonly Vector3 White = new(0.80f, 0.86f, 0.92f), YourWay = new(0.16f, 0.52f, 1.05f), YourDim = new(0.06f, 0.20f, 0.42f), Foe = new(0.95f, 0.30f, 0.07f), Pale = new(0.20f, 0.24f, 0.28f);
    bool _theirs; Vector3 Way => _theirs ? Foe : YourWay; Vector3 WayDim => _theirs ? Foe * 0.4f : YourDim; // the ways that are drawn now are those of the orange side: only for somebody who watches both
    readonly List<(Vector2 At, string Text, Color Ink, bool Middle)> _texts = new();
    static readonly Color Blue = new("a9ccff"), Orange = new("ffb98c"), Grey1 = new("b8c2e0");
    void Say(Vector2 at, string text, Color ink, bool middle = true) => _texts.Add((at, text, ink, middle));

    const float Back = 1 / 3f; // one thing is bright, the rest steps back to a third (review 53)

    /// <summary>What the player is doing decides what is bright: placing a move, its way, the ship's outline and the lines of fire; pointing at an enemy, that enemy's guns and the lines to it; neither, only the thin ways of the player's ships.</summary>
    void DrawOrders()
    {
        float scale = GetWindow().Size.X / 1920f * _s.Parts.Sharp, pixel = Pixel(); _ink.Begin(scale, pixel); _over.Begin(scale, pixel); _texts.Clear(); _lying.Clear(); _whens.Clear(); _ends.Clear(); _nameBoxes = NameBoxes(); if (Over || _page != null || _films) { if (_films && _called != null && !Over && _page == null && _view.TaskHeld.Ship >= 0) DrawPlace(); /* the dead are read out in the film too: their lamps burn there */ _ink.End(); _over.End(); return; } bool still = _host.Paused; int aim = Aim; bool places = aim < 0 && _want.Length > 0 && !SpaceHost.Aside(_want[0]), kept = still && !places && aim < 0 && Kept(_mouse); var asked = _want.Select(o => o.Ship).ToHashSet();
        bool all = Shows1; _aimed.Clear(); foreach (var s in _view.Ships.Where(s => s.Side == Side || Watching)) { bool chosen = _chosen.Contains(s.Id); _theirs = s.Side != Side; if (chosen || still || all) Told(s.Id, chosen, asked.Contains(s.Id), places || aim >= 0 ? Back : chosen ? kept ? 1 : 0.75f : 0.45f); } _theirs = false; Aimed1();
        if (_shown != null) foreach (var w in _shown.Ways) if (w.Plan != null) { float lit = places ? _lit : Back * _lit; Flows(w.Plan, w.Order.Ship, lit, w.Ahead == 0, aim >= 0); if (places && _shown.Ways.Length == 1 && w.Order.Kind != Rules.SpaceOrderKind.Retreat) Aids(w, lit); }
        else foreach (var (ship, _, _) in _ghosts) if (_flows.TryGetValue(ship, out var f) && f.Laid && f.Of != null) Flows(f.Of, ship, (places ? 1 : Back) * _lit, true, aim >= 0);
        foreach (var o in _want) { var way = _shown?.Ways.FirstOrDefault(w => w.Order.Ship == o.Ship); if (o.Kind == Rules.SpaceOrderKind.Retreat) Points(o, way?.Plan, way?.Ahead ?? o.Points.Length + 1, places); else if (o.Leader < 0) Points(o.Points, o.Ship, places, way?.Ahead ?? o.Points.Length); }
        foreach (var (ship, at, nose) in _ghosts)
        {
            var way = _shown?.Ways.FirstOrDefault(w => w.Order.Ship == ship); var plan = way?.Plan; bool leaves = way?.Order.Kind == Rules.SpaceOrderKind.Retreat; Lies(ship, at, nose, plan == null || way.Ahead > 0 ? null : leaves ? LeavesIn(way.LeavesAt) : null, places, places ? 1 : Back); if (places && !leaves && _ghosts.Count == 1) if (_calm > 0.5f) DrawCover(ship, at, nose); else _coverOf = [];
            if (places && !leaves && (_circles || Shows1) && _ghosts.Count == 1) Guns(_view.Ship(ship).Class, at, nose, Way * (Back * (0.15f + 0.85f * _calm)), null, Arcs(ship, Fires(plan == null ? null : _shown.Ways[0].Lines)), _calm); if (_late) _turning.Add(Beside(ship, at));
        }
        Seconds();
        if (aim >= 0)
        {
            var foe = _s.Ships[aim]; Guns(_view.Ship(aim).Class, Lifted(aim), foe.Flight.Nose(_clock), Foe * 0.75f, null);
            foreach (int i in _chosen) { var lines = _shown?.Now.FirstOrDefault(n => n.Ship == i).Lines; var me = _s.Ships[i]; if ((_circles || Shows1) && _chosen.Count == 1) Guns(_view.Ship(i).Class, Lifted(i), me.Flight.Nose(_clock), Way * Back, Fires(lines)); if (lines != null) foreach (var l in lines) if (l.Enemy == aim) Fire(l, Lifted(i), me.Flight.Nose(_clock), i, 1, true); }
        }
        FriendLines();
        foreach (var s in _s.Ships)
        {
            if (!Here(s)) continue; if (_chosen.Contains(s.Index)) Edge(s, White * (still ? 1 : 0.6f), still ? 1.8f : 1.3f); if (s.Index == _under) Edge(s, s.You ? Way : Foe, 1.3f + 2.2f * Math.Clamp(1.3f - _underFor, 0, 1));
        }
        PlaceShips(); if (!Opening) { DrawBeaten(); DrawLeaving(); LastSeen(); DrawUnknown(); DrawPlace(); } else if (Fetches) DrawPlace(); if (all) Everything();
        _rings.RemoveAll(r => _real - r.Born > 0.6f); foreach (var (at, born, foe, ship) in _rings) { float x = (_real - born) / 0.6f; var p = ship >= 0 ? Lifted(ship) : at; float r = ship >= 0 ? _s.Ships[ship].Long * 0.6f + 20 * pixel : 9 * pixel; _over.Circle(p, r + (1 - x) * (1 - x) * 46 * pixel, (foe ? Foe : Way * 1.4f) * (1.6f * (1 - x)), 2.6f); }
        CloseIn(); DrawFighterRing(); DrawLoose(); DrawSide(); _ink.End(); _over.End(); var parts = Taken().Concat(new[] { _tag, _face }.Where(p => p.On).Select(p => p == _tag ? p.Box.GrowIndividual(24, 0, 24, 0) : p.Box)).ToArray(); /* nor right beside the words at the pointer: "starts the battle" and the way's "84 s" read as one sentence */ _texts.RemoveAll(t => parts.Any(p => p.Intersects(Covers(t.At, t.Text, t.Middle)))); // under the lists and the buttons no word can be read
    }
    readonly List<(int[] Ships, string Text, Rect2 Box)> _lost = new(); /// <summary>For the checks: the words at the places where enemies were seen last, and whose they are.</summary>
    public IEnumerable<(int[] Ships, string Text, Rect2 Box)> LostWords => _lost; /// <summary>The same for everything else that is written on the field: seconds, names of guns.</summary>
    public IEnumerable<(string Text, Rect2 Box)> Others => _texts.Where(t => !_lost.Any(l => l.Text == t.Text)).Select(t => (t.Text, Covers(t.At, t.Text, t.Middle)));
    Rect2 Covers(Vector2 at, string text, bool middle) { float k = Tall, wide = SpacePane.Wide(text, Mathf.RoundToInt(Letters * k)); return new Rect2(at.X - (middle ? wide / 2 : 0), at.Y - 19 * k, wide, 24 * k); }
    /// <summary>
    /// The outline of every enemy that is out of sight where it was seen last, and in words when that was. Words that would touch become one line for all of them, with the time of the newest; the pointer on one of the outlines brings up its own
    /// (64-played-a-third-time, points 1 and 2). They come when the ship has faded away.
    /// </summary>
    void LastSeen()
    {
        KeepMarks(); int meant = _overPanel || _left ? -1 : _edgeOver >= 0 ? _edgeOver : MarkAt(_mouse); foreach (var m in _view.Marks) { var at = Place(m.Motion); bool hot = m.Id == meant; _over.Line(SpaceOutline.Of(SpaceShips.Get(m.Class.Name), Pose(at, Deg(m.Motion.H)), Towards(at)), Foe * (hot ? 1 : CameFor(m) ? 0.85f : _huntedNow.Contains(m.Id) ? 0.6f : 0.30f + 0.35f * JustCame(m)), hot ? 1.8f : CameFor(m) ? 1.5f : 1.1f, true); }
        float k = Tall; _lost.Clear(); var frame = new Rect2(Vector2.Zero, GetViewportRect().Size); var blocks = Taken().ToArray(); var said = _texts.Select(t => Covers(t.At, t.Text, t.Middle)).Concat(_view.Contacts.Select(c => { var p = Screen(At(c)); float r = Math.Max(Blur / Pixel(), 14); return new Rect2(p - Vector2.One * r, Vector2.One * r * 2); }) /* nor over the "?" of engines that burn: the words about where the Wasps came out covered two of the five that were coming */).ToArray(); var hulls = _view.Ships.Select(s => _s.Ships[s.Id]).Where(s => s.Node.Visible).Select(Ring).Select(r => new Rect2(r.Mid - Vector2.One * r.R * 0.8f, Vector2.One * r.R * 1.6f)).ToArray(); /* nor over a ship */ var all = _view.Marks.Where(m => !_s.Ships[m.Id].Node.Visible && frame.HasPoint(On(m))).ToArray(); if (all.Length == 0) return; var lines = all.Select(m => Of([m])).ToList(); float alone = lines.Max(l => l.Box.Size.X);
        for (int i = 0; i < lines.Count; i++) for (int j = lines.Count - 1; j > i; j--) if (lines[i].Box.Intersects(lines[j].Box) || lines[i].Of.Any(a => lines[j].Of.Any(b => On(a).DistanceTo(On(b)) < alone))) { lines[i] = Of([.. lines[i].Of, .. lines[j].Of]); lines.RemoveAt(j); j = lines.Count; } // the longer line may touch the next one
        var on = all.Where(m => On(m).DistanceTo(_mouse) < Math.Max(16 * k, m.Class.LengthMm / 2000f / Pixel())).MinBy(m => On(m).DistanceTo(_mouse)); if (on != null && !_overPanel && lines.FindIndex(l => l.Of.Length > 1 && l.Of.Contains(on)) is >= 0 and int shared) lines[shared] = Of([on], true);
        foreach (var (of, text, box) in lines.Where(l => l.Box.HasArea())) { Say(new Vector2(box.GetCenter().X, box.End.Y - 10 * k), text, new Color(Orange, of.Contains(on) ? 1 : Arrived(of))); _lost.Add((of.Select(m => m.Id).ToArray(), text, box)); }
        Vector2 On(Rules.MarkView m) => Screen(Place(m.Motion));
        float Arrived(Rules.MarkView[] of) => of.Any(m => !CameOutHere(m) || InDock(m)) ? 1 : of.Max(JustCame); // that they came out of the Deep here is old news after a while: the outlines stay, the words fade
        string Told(Rules.MarkView[] marks)
        {
            int last = marks.Max(m => m.Tick); string ago = _view.Tick - last < 10 ? "" : $" {Long((_view.Tick - last) / 10)} ago"; var names = marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).Select(m => m.Class.Name); bool crowd = names.Distinct().Count() > 2; // three kinds and more: their number says enough
            return marks.Any(m => !CameOutHere(m)) ? $"{(crowd ? $"{marks.Length} ships" : Counted(names))}, seen{(ago == "" ? " just now" : ago)}" : $"{(crowd ? $"{marks.Length} ships" : Capital(Counted(names, true)))} came out of the Deep here{ago}";
        }
        (Rules.MarkView[] Of, string Text, Rect2 Box) Of(Rules.MarkView[] marks, bool asked = false)
        {
            var docked = marks.Where(InDock).ToArray(); string text = docked.Length == 0 ? Told(marks) : $"{(docked.Length > 1 ? $"{Counted(docked.Select(m => m.Class.Name))} lie" : $"The {docked[0].Class.Name} lies")} here{(docked.Length < marks.Length ? $"; {Told([.. marks.Except(docked)])}" : "")}"; if (!asked && Arrived(marks) <= 0) return (marks, text, default);
            // below the outlines; above them where a panel, seconds or the name of a gun lie below; never over the edge
            float wide = SpacePane.Wide(text, Mathf.RoundToInt(Letters * k)) + 12 * k, high = 28 * k; var at = marks.Select(On).ToArray(); var box = new Rect2(Math.Clamp(at.Average(p => p.X) - wide / 2, 8, Math.Max(8, frame.Size.X - wide - 8)), at.Max(p => p.Y) + 14 * k, wide, high);
            float above = at.Min(p => p.Y) - 14 * k - high, step = 26 * k, under = box.Position.Y; var rows = new[] { under, above, under + step, above - step, under + 2 * step, above - 2 * step, under + 3 * step, above - 3 * step }; var places = new[] { new[] { 0, -0.5f, 0.5f }, [-1, 1] /* in a corner between the list and the line of help */ }.SelectMany(aside => rows.SelectMany(y => aside.Select(x => new Rect2(Math.Clamp(box.Position.X + x * wide, 8, Math.Max(8, frame.Size.X - wide - 8)), y, wide, high)))).Where(b => b.Position.Y > 0 && b.End.Y <= frame.Size.Y && !blocks.Any(o => o.Intersects(b))).ToArray();
            // where it stood before as long as nothing lies there: it does not jump to and fro while a ship flies past
            string who = string.Join(",", marks.Select(m => m.Id).Order()); bool Free(Rect2 b) => Clear2(b) && !said.Any(o => o.Intersects(b)); bool Clear2(Rect2 b) => !_nameBoxes.Any(o => o.Intersects(b)) && !hulls.Any(o => o.Intersects(b)); if (_noteAt.TryGetValue(who, out var last2) && new Rect2(box.Position + last2, box.Size) is var same && same.Position.Y > 0 && same.End.Y <= frame.Size.Y && !blocks.Any(o => o.Intersects(same)) && Free(same)) box = same;
            else
            {
                // no room at all: the outline alone says it, an old text gives way to a name (68-camera-and-last-points, C3); under the pointer it is written all the same
                int k1 = Array.FindIndex(places, Free); if (k1 < 0) k1 = Array.FindIndex(places, Clear2); if (k1 >= 0 || asked && places.Length > 0) { var from = box.Position; box = places[Math.Max(0, k1)]; _noteAt[who] = box.Position - from; } else if (!asked) box = default;
            }
            return (marks, text, box);
        }
    }
    const float ArrivalStays = 45; // seconds
    /// <summary>Alt is held down: everything at once (70-the-battle-screen, C5).</summary>
    static bool Shows1 => Input.IsKeyPressed(Key.Alt);
    /// <summary>Every way (see above), how far every ship in sight can hit with the guns that reach furthest, and how far each of the player's sees.</summary>
    void Everything()
    {
        var said = _texts.Select(t => Covers(t.At, t.Text, t.Middle)).Concat(_nameBoxes).ToList(); foreach (var s in _view.Ships)
        {
            if (!Here(_s.Ships[s.Id])) continue; bool own = s.Side == Side; var at = _s.Ships[s.Id].Flight.Place(_clock) with { Y = 0 }; float half = s.Class.LengthMm / 2000f; var ink = own ? Way : Foe;
            if (!s.Class.Batteries.IsDefaultOrEmpty) { var far = s.Class.Batteries.MaxBy(b => b.ReachMm); float r = far.ReachMm / 1000f + half; _over.Circle(at, r, ink * 0.6f, 1.5f); Word(at, r, Kinds.First(k => k.Gun == far.Gun).Name, new Color(own ? Blue : Orange, 0.8f)); }
            if (own) { float r = s.Class.SightMm / 1000f; _over.Circle(at, r, Pale * 0.9f, 1.2f); Word(at, r, "SEES", new Color(Look.Muted, 0.9f)); }
        }
        void Word(Vector3 at, float r, string text, Color colour)
        {
            for (int i = 0; i < 16; i++) { float a = (i % 2 == 0 ? i : -i - 1) * Mathf.Pi / 16; var p = Screen(at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * r) + new Vector2(0, -5); var box = Covers(p, text, true); if (!Open(at + new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * r) || said.Any(b => b.Intersects(box))) continue; said.Add(box); Say(p, text, colour); return; }
        }
    }
    readonly Dictionary<string, Vector2> _noteAt = new(StringComparer.Ordinal); // where the words of these marks stand, off their usual place
    static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
    /// <summary>"Rake and 5 Wasps", in the order they are named in; article: "a Rake and 5 Wasps".</summary>
    static string Counted(IEnumerable<string> names, bool article = false)
    {
        var kinds = names.GroupBy(n => n).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}s" : !article ? g.Key : (g.Key[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an " : "a ") + g.Key).ToArray(); return kinds.Length == 1 ? kinds[0] : string.Join(", ", kinds[..^1]) + " and " + kinds[^1];
    }
    Vector2 Beside(int ship, Vector3 at) => Screen(at) + new Vector2(_s.Ships[ship].Long * 0.5f / Pixel() + 22, 0);
    readonly List<Vector2> _turning = new(); // where the small turning marks stand in this picture
    static HashSet<Rules.GunArc> Fires(IReadOnlyList<Rules.FireLine> lines) => lines == null ? [] : lines.Where(l => l.With != null).Select(l => l.With.Value).ToHashSet();

    static Transform3D Pose(Vector3 at, float nose) => new(new Basis(Vector3.Up, -Mathf.DegToRad(nose)).Scaled(Vector3.One * SpaceShipSize.Share), at); // as big as the ship is drawn (order 216)
    void Edge(SpaceShip s, Vector3 colour, float wide) { var pose = s.Node.Transform; _over.Line(SpaceOutline.Of(s.Kind, pose, Towards(pose.Origin), 3 * Pixel(), s.Long > FineFrom * Pixel()), colour, wide, true); } const float FineFrom = 250; // pixels: a ship as long as that in the picture shows the corners of its hull

    /// <summary>What a ship is doing: the way it is on, its waypoints, its target. While the player looks for a new one, the old one steps back.</summary>
    void Told(int ship, bool chosen, bool asked, float strong)
    {
        var order = OrderOf(ship); if (order == null || !_ways && !Shows1) return; var plan = PlanOf(ship); var here = Lifted(ship);
        if (plan != null) Fading(plan, ship, order, false, strong); if (plan != null && Without(ship) == 0) { if (order.Kind != Rules.SpaceOrderKind.Attack && order.Kind != Rules.SpaceOrderKind.Escort) Rest(plan, ship, chosen && !asked, strong); }
        else if ((plan != null || _newest.ContainsKey(ship) || _awaits.Contains(ship)) && End(ship) is { } end) { var (at, nose) = ComesRound(ship, end.At, end.Nose); Lies(ship, at, nose, null, chosen && !asked, strong); if (plan == null && _real - _sent.GetValueOrDefault(ship, _real) > Late) _turning.Add(Beside(ship, end.At)); } // the outline is there with the click, its way as soon as it is found
        if (Retreats(ship)) Points(order, plan, Without(ship), chosen && !asked && strong > Back); else if (order.Leader < 0) Points(Left(ship), ship, chosen && !asked && strong > Back, Without(ship));
        if (order.Kind == Rules.SpaceOrderKind.Attack && _view.Ship(order.Target) != null) { _aimed[order.Target] = _aimed.TryGetValue(order.Target, out var on) ? (-1, Math.Max(on.Strong, strong)) : (ship, strong); if (plan == null) _over.Dashes(here, Lifted(order.Target), Foe * 0.4f * strong, 1.3f, 8, 7); }
        if (order.Kind == Rules.SpaceOrderKind.Escort && _view.Ship(order.Target) != null) _over.Dashes(here, Lifted(order.Target), WayDim * strong, 1.3f, 5, 9);
    }
    /// <summary>More than one of his attack it, chosen or not: with one of three chosen the mark said "1" in the running battle, and nothing at the next stop (the critic).</summary>
    bool Several(int foe) => _view.Ships.Count(s => s.Side == _view.Ship(_aimed[foe].By)?.Side && OrderOf(s.Id) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe) > 1;
    readonly SortedDictionary<int, (int By, float Strong)> _aimed = new(); // by enemy: the ship of his that attacks it, -1 for several
    /// <summary>One mark for each enemy that is attacked, with the number of the ship that does it. Where several do it stands empty: "2", "3" and "4" lay on top of one another, and a stranger took them for something of the enemy's (order 223). The number is blue, for it is his ship's.</summary>
    void Aimed1()
    {
        int aim = Aim; foreach (var (foe, (by, strong)) in _aimed) if (_view.Ship(foe) != null)
        {
            // the pointer rests on another enemy, and whom he has chosen shoots at this one: then its mark is as bright as it gets and has a heart. A stranger looked at the enemy under the pointer and took it for the one his ships were at (the critic)
            bool truly = aim >= 0 && aim != foe && _chosen.Any(c => OrderOf(c) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == foe), number = by >= 0 && !Several(foe); var at = Lifted(foe) + BesideNames(foe, _s.Ships[foe].Long * 0.35f + 26 * Pixel());
            Diamond(at, number ? Number(by) : "", truly ? Foe * 1.4f : Foe * (0.5f + 0.7f * strong), Yours(foe) ? Orange : Blue, truly ? 3 : 1.8f); if (truly && !number) for (int i = 1; i <= 3; i++) Diamond(at, "", Foe * 1.3f, Blue, 2.4f, i * 0.16f);
        }
    }
    /// <summary>Where the mark of the attackers stands: above the ship, else below it or at one of its sides, where it lies on no name, its own or another ship's.</summary>
    Vector3 BesideNames(int ship, float far)
    {
        var at = Lifted(ship); var up = Up(far); var right = new Vector3(-up.Z, 0, up.X); float r = 15 * Tall; foreach (var way in new[] { up, -up, right, -right }) { var p = Screen(at + way); if (!_nameBoxes.Any(b => b.Intersects(new Rect2(p - Vector2.One * r, Vector2.One * 2 * r)))) return way; } return up;
    }
    Rect2[] _nameBoxes = []; public IReadOnlyList<Rect2> NamesAt => _nameBoxes;
    /// <summary>Where the names of the ships lie in the picture, and the bars under them: notes and marks give way to them (65-first-fight-without-fighters, C8).</summary>
    Rect2[] NameBoxes() => _s.Names().Where(n => n.Spots.All(q => InFront(new Vector3(q.X, 0, q.Y)))).Select(n => { var p = n.Spots.Select(q => Screen(new Vector3(q.X, 0, q.Y))).ToArray(); var box = new Rect2(p[0], Vector2.Zero); foreach (var q in p) box = box.Expand(q); return box.Grow(n.Half / Pixel()); }).Concat(_hurt.Values).ToArray();
    string Number(int ship) => (Array.IndexOf(_numbered, ship) + 1).ToString();
    /// <summary>So many metres up in the picture, on the field.</summary>
    Vector3 Up(float metres) { float a = Mathf.DegToRad(_eye.Turn); return new Vector3(-Mathf.Sin(a), 0, -Mathf.Cos(a)) * metres; }

    const float Fades = 0.25f, Grows = 0.2f; // seconds: a better way takes over; a new way is drawn
    sealed class Drawn { public Rules.SpaceOrder Order; public Rules.Plan Plan, Old; public float Since = -9; public long Picture; }
    readonly Dictionary<(int Ship, bool Asked), Drawn> _drawnWays = new();
    /// <summary>The way of an order. The rules engine goes on looking while the player rests: a better way to the same place takes over softly, not with a jump.</summary>
    void Fading(Rules.Plan plan, int ship, Rules.SpaceOrder order, bool asked, float strong)
    {
        long now = Engine.GetFramesDrawn(); if (!_drawnWays.TryGetValue((ship, asked), out var d)) _drawnWays[(ship, asked)] = d = new Drawn(); bool goes = d.Order != null && now - d.Picture < 3 && Same(d.Order, order);
        if (!goes) { d.Old = null; if (!asked && _drawnWays.TryGetValue((ship, true), out var before) && now - before.Picture < 3 && before.Order != null && Same(before.Order, order)) (d.Old, d.Since) = (before.Old, before.Since); } else if (!ReferenceEquals(d.Plan, plan) && Differ(d.Plan, plan)) { d.Old = d.Plan; d.Since = _real; }
        (d.Plan, d.Order, d.Picture) = (plan, order, now); float x = Math.Clamp((_real - d.Since) / Fades, 0, 1); if (d.Old != null && x < 1) Path(d.Old, ship, strong * (1 - x)); else x = 1; Path(plan, ship, strong * x);
        // the same way flown again a tick later is another plan with the same end and the same middle
        bool Differ(Rules.Plan a, Rules.Plan b) { int mid = (_view.Tick + b.Arrive) / 2; return Math.Abs(a.Arrive - b.Arrive) > 3 || Place(a.Rest).DistanceTo(Place(b.Rest)) > 20 || Place(At(a, mid)).DistanceTo(Place(At(b, mid))) > 60; }
        static Rules.Motion At(Rules.Plan p, int tick) => p.Frames[Math.Clamp(tick - p.Start, 0, p.Frames.Length - 1)].M;
    }

    /// <summary>A way as the rules engine gives it: bright where the main engines burn, thin where the ship glides. It shows faintly through rocks.</summary>
    void Path(Rules.Plan plan, int ship, float strong)
    {
        int k = Math.Max(0, (int)(_clock / SpaceLog.Tenth) - plan.Start), n = plan.Frames.Length; if (k >= n - 1) return; var run = new List<Vector3> { Lifted(ship) }; bool burns = plan.Frames[k].T.Main != 0; int step = Math.Max(2, (int)(3 * Pixel() / Math.Max(1, _log.Ships[ship].TopSpeed) / SpaceLog.Tenth));
        n = Math.Min(n, k + 2 + (int)((n - k - 2) * Math.Clamp((_real - _sent.GetValueOrDefault(ship, -9)) / Grows, 0, 1))); // an order is felt: its way runs from the ship to its end (70-the-battle-screen, C6)
        void Flush() => Stroke(run.ToArray(), ship, burns, strong);
        for (int i = k + 1; i < n; i++) { bool b = plan.Frames[i].T.Main != 0; if (b != burns || (i - k) % step == 0 || i == n - 1) run.Add(Place(plan.Frames[i].M)); if (b != burns) { Flush(); run = [run[^1]]; burns = b; } } Flush();
    }

    /// <summary>The ship as it will lie at the end of its way.</summary>
    void Rest(Rules.Plan plan, int ship, bool full, float strong)
    {
        var at = Place(plan.Rest); float nose = Deg(OrderOf(ship)?.Facing ?? plan.Rest.H); if (at.DistanceTo(_s.Ships[ship].Flight.Place(_clock)) < 30 && Math.Abs(Mathf.AngleDifference(Mathf.DegToRad(nose), Mathf.DegToRad(_s.Ships[ship].Flight.Nose(_clock)))) < 0.03f) return; (at, nose) = ComesRound(ship, at, nose); Lies(ship, at, nose, !Retreats(ship) ? Arrives(plan) : Goes(ship) is { Counts: false, Seconds: >= 0 } going && !NearlyOut(ship) ? going.Words : null, full, strong);
    }

    readonly List<(int Ship, Vector3 At)> _lying = new();
    /// <summary>For the checks: the outlines of this picture, whose and where.</summary>
    public IReadOnlyList<(int Ship, Vector3 At)> Lying => _lying;
    string Arrives(Rules.Plan plan) => $"{Math.Max(0, (plan.There - _view.Tick) / 10)} s";
    /// <summary>A ship's outline, the chevron at its bow, and in how many seconds it is there or gone.</summary>
    void Lies(int ship, Vector3 at, float nose, string when, bool full, float strong)
    {
        _lying.Add((ship, at)); var hull = SpaceOutline.Of(_s.Ships[ship].Kind, Pose(at, nose), Towards(at)); _over.Line(hull, Way * strong, full ? 1.8f : 1.4f, true); if (!full) return;
        var tip = Chevron(ship, (at, nose)); var f = Ahead(nose) * (10 * Pixel()); var side = new Vector3(-f.Z, 0, f.X); Span<Vector3> v = [tip - f + side, tip + f * 0.4f, tip - f - side]; _over.Line(v, White * 0.9f, 2.6f);
        if (when == null) return; float low = 0, high = 1e9f; foreach (var p in hull) { low = Math.Max(low, Screen(p).Y); high = Math.Min(high, Screen(p).Y); } _ends.Add((ship, Screen(at), high, low, when));
    }
    readonly List<(int Ship, Vector2 Mid, float High, float Low, string When)> _ends = new(); // whoever leaves in this picture, and where its way ends
    readonly Dictionary<int, int> _whenSpot = new(); // where its seconds stood in the last picture: they stay there while it is as good
    /// <summary>
    /// The seconds at the ends of the ways, all of them together: under the outline, above it, beside it or a line further off. Never on a ship, nor on the seconds of a friend that leaves beside it (two Bonds sent home at once, the Admiral, 29 December), nor under the
    /// buttons, where they were wiped away again, nor across the ring of another ship, nor nearer to the end of another way than to their own: of three Bonds "Leaves in 43 s" stood under the third, which left in 37 (the critic). One after the other the first took the room
    /// that only the last could use; so every way of placing them is tried, up to a limit. Where there is no room the list has it.
    /// </summary>
    void Seconds()
    {
        if (_ends.Count == 0) { _whenSpot.Clear(); return; } var walls = Taken().ToArray(); float k = Tall, line = 28 * k; var rings = _s.Ships.Where(Here).Select(o => (Ship: o.Index, At: Screen(o.Node.Position), Far: o.Long * RingWide / Pixel() * 0.8f)).ToArray();
        var rooms = _ends.Select(e =>
        {
            float aside = Covers(e.Mid, e.When, true).Size.X / 2 + 18 * k, below = Math.Max(e.Low + 24 * k, e.Mid.Y + 36 * k), above = e.High - 12 * k; var spots = new Vector2[] { new(e.Mid.X, below), new(e.Mid.X, above), new(e.Mid.X + aside, e.Mid.Y), new(e.Mid.X - aside, e.Mid.Y), new(e.Mid.X + aside, above), new(e.Mid.X - aside, above), new(e.Mid.X + aside, below), new(e.Mid.X - aside, below), new(e.Mid.X, below + line), new(e.Mid.X, above - line), new(e.Mid.X, below + 2 * line), new(e.Mid.X, above - 2 * line) };
            return spots.Select((at, i) => (At: at, Box: Covers(at, e.When, true), Spot: i)).Where(p => Under(p.At + new Vector2(0, -6 * k)) < 0 && !walls.Any(o => o.Intersects(p.Box)) && !rings.Any(r => r.Ship != e.Ship && (p.Box.Grow(-2).HasPoint(r.At) || Off(p.Box, r.At) < r.Far)) && !_ends.Any(o => o.Ship != e.Ship && Off(p.Box, o.Mid) < Off(p.Box, e.Mid) + 6 * k)).Select(p => (p.At, p.Box, p.Spot, Price: p.Spot + (_nameBoxes.Any(o => o.Intersects(p.Box)) ? 4 : 0) - (_whenSpot.TryGetValue(e.Ship, out int was) && was == p.Spot ? 3 : 0))).OrderBy(p => p.Price).ToArray();
        }).ToArray();
        var now = new int[_ends.Count]; var best = Enumerable.Repeat(-1, _ends.Count).ToArray(); int cheapest = 1_000_000, looks = 0; Try(0, 0);
        for (int i = 0; i < best.Length; i++) { var e = _ends[i]; if (best[i] < 0) { _whenSpot.Remove(e.Ship); continue; } var p = rooms[i][best[i]]; Say(p.At, e.When, HardlyHome(e.Ship) ? Red : Blue); _whens[e.Ship] = p.Box; _whenSpot[e.Ship] = p.Spot; }
        static float Off(Rect2 box, Vector2 p) => p.DistanceTo(p.Clamp(box.Position, box.End));
        void Try(int i, int price)
        {
            if (price >= cheapest + 3 * (now.Length - i) || looks++ > 3000 && cheapest < 1_000_000) return; if (i == now.Length) { if (price < cheapest) { cheapest = price; now.CopyTo(best, 0); } return; }
            for (int n = 0; n < rooms[i].Length; n++) { bool free = true; for (int o = 0; o < i && free; o++) free = now[o] < 0 || !rooms[o][now[o]].Box.Intersects(rooms[i][n].Box); if (!free) continue; now[i] = n; Try(i + 1, price + rooms[i][n].Price); }
            now[i] = -1; Try(i + 1, price + 60); // none for this one
        }
    }
    readonly Dictionary<int, Rect2> _whens = new(); /// <summary>For the checks: where the seconds stand at the end of a ship's way in this picture.</summary>
    public IReadOnlyDictionary<int, Rect2> WhenBoxes => _whens;

    /// <summary>The numbered waypoints, and thin straight lines to those the ship has not laid out its way to yet.</summary>
    void Points(ImmutableArray<(long X, long Y)> points, int ship, bool full, int far, int least = 2)
    {
        if (points.Length < least) return; for (int i = 0; i < points.Length; i++)
        {
            var at = SpaceLog.Place(points[i].X, points[i].Y); if (i > 0 && i >= points.Length - far) _over.Line(SpaceLog.Place(points[i - 1].X, points[i - 1].Y), at, Way * 0.35f, 1.2f); Diamond(at, (i + 1).ToString(), Way * (full ? 1 : 0.5f), full ? Blue : new Color(Blue, 0.6f));
        }
    }

    void Diamond(Vector3 at, string number, Vector3 colour, Color ink, float thick = 1.8f, float size = 1)
    {
        float r = 17 * size * Pixel(); var up = Up(r * 1.27f); var side = new Vector3(-up.Z, 0, up.X).Normalized() * r; Span<Vector3> d = [at + up, at + side, at - up, at - side]; _over.Line(d, colour, thick, true); if (number != "") Say(Screen(at) + new Vector2(1, 8), number, ink.Lerp(Colors.White, 0.5f)); /* the dark ground of a number that is not there was a black box on the enemy's bow (the critic) */
    }

    /// <summary>One line for an enemy in sight, a paler one to where a lost enemy was seen last: blue when the ship could shoot it from there, orange when it could be shot there. Whole when the shots hurt (in long dashes while the pointer only rests on that enemy: nobody has sent them there), dotted when they reach and do nothing; when a rock stops them the line ends there with a short bar.</summary>
    void Fire(Rules.FireLine l, Vector3 at, float nose, int ship, float lit, bool asks = false)
    {
        Vector3 foe; float foeNose; if (_view.Ship(l.Enemy) != null) (foe, foeNose) = (_s.Ships[l.Enemy].Flight.Place(_clock), _s.Ships[l.Enemy].Flight.Nose(_clock)); else if (_view.Marks.FirstOrDefault(m => m.Id == l.Enemy) is { } mark) { (foe, foeNose) = (Place(mark.Motion), Deg(mark.Motion.H)); lit *= 0.45f; } else return; var d = (foe - at).Normalized(); var side = new Vector3(-d.Z, 0, d.X) * (3.5f * Pixel()); Vector3 a = at + d * Out(_s.Ships[ship].Kind, Pose(at, nose), d), b = foe - d * Out(_s.Ships[l.Enemy].Kind, Pose(foe, foeNose), -d); bool both = l.Out != Rules.FireAnswer.OutOfReach && l.Back != Rules.FireAnswer.OutOfReach;
        Shot(l.Out, l.OutStop, a + (both ? side : default), b + (both ? side : default), Way * 1.3f * lit); Shot(l.Back, l.BackStop, b - (both ? side : default), a - (both ? side : default), Foe * 1.1f * lit);
        float Out(SpaceShips.Kind k, Transform3D pose, Vector3 way) => SpaceOutline.Reach(SpaceOutline.Of(k, pose, Towards(pose.Origin)), pose.Origin, way) + 4 * Pixel(); // it begins at the edge of the hull
        void Shot(Rules.FireAnswer how, (long X, long Y)? stop, Vector3 from, Vector3 to, Vector3 colour)
        {
            if (stop is var (x, y)) { var way = (to - from).Normalized(); var end = from + way * Math.Max(0, (SpaceLog.Place(x, y) - from).Dot(way)); var bar = new Vector3(-way.Z, 0, way.X) * (8 * Pixel()); if (asks) _over.Dashes(from, end, colour * 0.7f, 1.8f, AskOn, AskOff); else _over.Line(from, end, colour * 0.55f, 1.6f); _over.Line(end - bar, end + bar, colour, 2.4f); return; } // a rock stops it there
            if (how == Rules.FireAnswer.Hurts) { if (asks) _over.Dashes(from, to, colour, 2.4f, AskOn, AskOff); else _over.Line(from, to, colour, 2.4f); } else if (how is not (Rules.FireAnswer.OutOfReach or Rules.FireAnswer.Covered)) /* it gets there and does nothing: a shield, or armour */ _over.Dashes(from, to, colour * 0.8f, 2.4f, 3, 8);
        }
    }

    static readonly (Rules.GunKind Gun, string Name)[] Kinds = [(Rules.GunKind.Heavy, "HEAVY"), (Rules.GunKind.Pulse, "PULSE"), (Rules.GunKind.Ciws, "CIWS")];

    /// <summary>How far the guns of a ship reach (check O4): a line around its hull for each kind, because reach counts from hull to hull; its name on it; and a thick arc on the sides that fire. fire null: the sides that are strongest.</summary>
    static readonly HashSet<Rules.GunArc> Every = [Rules.GunArc.Bow, Rules.GunArc.Port, Rules.GunArc.Starboard, Rules.GunArc.Stern];
    static readonly float[] Asides = [0, 0.15f, -0.15f, 0.3f, -0.3f, 0.45f, -0.45f, 0.65f, -0.65f, 0.9f, -0.9f];
    void Guns(Rules.SpaceClass c, Vector3 at, float nose, Vector3 colour, HashSet<Rules.GunArc> fire, float[] much = null, float calm = 1)
    {
        float half = c.LengthMm / 2000f; var bow = Ahead(nose); var right = new Vector3(-bow.Z, 0, bow.X); if (much != null) fire = Every; else if (fire == null) fire = c.SideOn ? [Rules.GunArc.Port, Rules.GunArc.Starboard] : [Rules.GunArc.Bow]; bool thick = false;
        Vector3 On(float a, float reach) => at + bow * (MathF.Cos(a) * reach + half * Math.Clamp(MathF.Cos(a) * 20, -1, 1)) + right * (MathF.Sin(a) * reach);
        foreach (var (gun, name) in Kinds)
        {
            var guns = c.Batteries.Where(b => b.Gun == gun).ToArray(); if (guns.Length == 0) continue; float reach = guns.Max(b => b.ReachMm) / 1000f; Around(0, Mathf.Tau, colour, 1.5f, reach);
            if (calm > 0.6f) { var way = -Up(1); float seen = Mathf.Atan2(way.Dot(right), way.Dot(bow)), aside = Asides.Append(9).First(d => d == 9 || Free(On(seen + d, reach))); if (aside < 9) Say(Screen(On(seen + aside, reach)) + new Vector2(0, -5), name, new Color(colour.Z > colour.X ? Blue : Orange, (colour.Z > colour.X ? 0.6f : 0.95f) * (calm - 0.6f) / 0.4f)); }
            if (gun == Rules.GunKind.Ciws && thick) continue; foreach (var arc in fire) if (guns.Any(b => b.Arc == arc) && (much?[(int)arc] ?? 1) is var m && m > 0.01f) { float mid = arc switch { Rules.GunArc.Bow => 0, Rules.GunArc.Starboard => Mathf.Pi / 2, Rules.GunArc.Stern => Mathf.Pi, _ => -Mathf.Pi / 2 }; Around(mid - Mathf.Pi / 4, mid + Mathf.Pi / 4, colour * (1.3f * m), 1.5f + 3.5f * m, reach); thick = true; }
        }
        // the word lies on its circle where it covers no ship and no name
        bool Free(Vector3 p) { if (!Open(p)) return false; var on = Screen(p); foreach (var s in _s.Ships) if (Here(s) && s.Flight.Place(_clock).DistanceTo(p) < s.Long * 0.57f + 70 + 34 * Pixel()) return false; foreach (var (_, spots, _, _) in _s.Names()) foreach (var q in spots) if (Screen(new Vector3(q.X, 0, q.Y)).DistanceTo(on) < 40) return false; return true; }
        void Around(float from, float to, Vector3 ink, float wide, float reach) { int n = Math.Clamp((int)(reach / Pixel() * (to - from) / 9), 12, 200); var p = new Vector3[n + 1]; for (int i = 0; i <= n; i++) p[i] = On(Mathf.Lerp(from, to, i / (float)n), reach); _ink.Line(p, ink, wide); }
    }
}
