using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>What became of a ship. GotAway: its side had lost, and it was still there. rule: m7-space-battle §15.4, §19.5</summary>
public enum ShipFate { OnField, Destroyed, Left, GotAway, Waiting }

// Leaving the field: only by order, from the edge, 15 s after the ship has come there. rule: m7-space-battle §19.1 to §19.5
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §19.1
    private const int EdgeWays = 24;                // so many directions to the edge are weighed against each other
    private const long EdgeRestMm = 50_000;         // the ship comes to rest so far inside the edge
    private const long LookEveryMm = 100_000;       // so often on the way it is asked who has the ship in reach
    private const int EdgeRoomPercent = 110;        // of the clear space: so far from where a friend comes to rest

    /// <summary>
    /// The waypoints of a retreat, and after them the place at the edge that costs least: the ticks until it is gone from there, by the length of the way round the rocks at top speed and
    /// the turn at its start, and once more those of them in which an enemy in sight that can hurt it now has it in reach, from where that one is now. An order whose preview is on the
    /// screen goes where that one shows. rule: m7-space-battle §19.1
    /// </summary>
    private SpaceOrder ToEdge(SpaceOrder o, SpacePreview? shown)
    {
        if (shown != null && shown.Shows(o)) return o with { Points = shown.Ship.Order!.Points };
        var s = _ships[o.Ship]; var starts = Starts(s);
        var by = o.Points.IsDefaultOrEmpty ? ImmutableArray<(long X, long Y)>.Empty : o.Points.Select(p => _planner.Reachable(s.Class, p, starts)).ToImmutableArray();
        var from = by.IsEmpty ? starts : new Motion { X = by[^1].X * 1000, Y = by[^1].Y * 1000 };
        int nose = by.IsEmpty ? s.M.H : by.Length > 1 ? SpaceMath.Direction(by[^1].X - by[^2].X, by[^1].Y - by[^2].Y) : SpaceMath.Direction(by[0].X - s.M.Xmm, by[0].Y - s.M.Ymm);
        long top = Math.Max(1000, Flight.TopSpeed(s.Class, s.EngineHits)), radius = Scene.RadiusMm - EdgeRestMm;
        var rests = _ships.Where(f => f != s && f.Side == s.Side && !f.Gone && f.Order is null or { Goes: true }).Select(f => (At: f.Order is { } go ? go.Points[^1] : (X: f.M.Xmm, Y: f.M.Ymm), Room: Clear(s, f) * EdgeRoomPercent / 100)).ToList(); // where friends lie or will lie
        var guns = _ships.Where(x => x.Side != s.Side && Seen(s.Side, x)).Select(x => (x.M, Reach: (long)HurtsFrom(x, s))).Where(g => g.Reach > 0).ToArray();
        (long X, long Y)? best = null;
        long least = long.MaxValue;
        for (int i = 0; i < EdgeWays; i++)
        {
            int way = SpaceMath.Wrap(nose + i * (long)SpaceMath.Turn / EdgeWays);
            long x = from.Xmm, y = from.Ymm, along = SpaceMath.Scale(x, SpaceMath.Sin(way)) + SpaceMath.Scale(y, SpaceMath.Cos(way));
            long far = Math.Max(0, SpaceMath.Root(Math.Max(0, along * along + radius * radius - x * x - y * y)) - along);
            (long X, long Y) p = (x + SpaceMath.Scale(far, SpaceMath.Sin(way)), y + SpaceMath.Scale(far, SpaceMath.Cos(way)));
            if (rests.Any(r => SpaceMath.Length(p.X - r.At.X, p.Y - r.At.Y) < r.Room) || _planner.ShortestWay(s.Class, from, p) is not { } route) continue;
            var (length, exposed) = Along(from, route);
            bool here = InReach(x, y);
            long counts = InReach(p.X, p.Y) ? Data.Params.JumpTicks : 0;
            int turn = Math.Abs(SpaceMath.Delta(nose, SpaceMath.Direction(p.X - x, p.Y - y)));
            long ticks = Costs(top, turn);
            if (Planner.IsStepBack(new Motion { X = from.X, Y = from.Y, H = nose }, p)) ticks = Math.Min(ticks, Costs(top * Data.Params.BackSpeedPercent / 100, SpaceMath.HalfTurn - turn));
            if (ticks < least) (least, best) = (ticks, p);

            long Costs(long speed, int toTurn)
            {
                long turns = s.Class.QuarterTicks * (long)toTurn / SpaceMath.QuarterTurn, flies = Takes(length, speed);
                return turns + flies + (here ? turns : 0) + flies * exposed / Math.Max(1, length) + counts;
            }
        }
        // shut in on all sides, or friends all round: straight out, and the planner finds the nearest free place
        return o with { Points = by.Add(best ?? _planner.Reachable(s.Class, Outward(from, radius), from)) };

        bool InReach(long x, long y)
        {
            foreach (var (m, reach) in guns) if (SpaceMath.Length(m.Xmm - x, m.Ymm - y) <= reach) return true;
            return false;
        }

        // how long the way is, and how much of it lies in reach of such an enemy
        (long Length, long Exposed) Along(in Motion m, Route r)
        {
            long x = m.Xmm, y = m.Ymm, length = 0, exposed = 0;
            for (int i = 0; i < r.X.Length; i++)
            {
                long dx = r.X[i] - x, dy = r.Y[i] - y, d = SpaceMath.Length(dx, dy);
                long parts = guns.Length == 0 ? 0 : d / LookEveryMm + 1;
                for (int k = 0; k < parts; k++) if (InReach(x + dx * (2 * k + 1) / (2 * parts), y + dy * (2 * k + 1) / (2 * parts))) exposed += d / parts;
                length += d; (x, y) = (r.X[i], r.Y[i]);
            }
            return (length, exposed);
        }

        // to where the count begins: from rest up to this speed, and on at it
        long Takes(long length, long speed)
        {
            long flies = Math.Max(0, length - Data.Params.EdgeM * 1000L + EdgeRestMm) * 1000, gains = speed * s.Class.BurnTicks / 2;
            return flies < gains ? SpaceMath.Root(2 * flies / speed * s.Class.BurnTicks) : flies / speed + s.Class.BurnTicks / 2;
        }
    }

    private static (long X, long Y) Outward(in Motion m, long radius)
    {
        int way = SpaceMath.Direction(m.Xmm, m.Ymm);
        return (SpaceMath.Scale(radius, SpaceMath.Sin(way)), SpaceMath.Scale(radius, SpaceMath.Cos(way)));
    }

    /// <summary>The ship that a raid came for lies in its dock: it goes for nobody by its own will and clears the way for nobody, friends go round it. (An order that a person gives it is refused by the screen, with a sentence.) rule: m7-space-battle §31.8</summary>
    private bool Docked(SpaceShip s) => Scene.Task?.Docks(s.Id) == true;

    /// <summary>Why this ship can never leave this battle, as things stand: "dock" (a raid came for it, it lies there cold), "engines", "jump"; null when it can. rule: m7-space-battle §19.3, §31.8</summary>
    private string? CannotLeave(SpaceShip s) => Docked(s) ? ShipView.Dock : s.EnginesOut ? "engines" : s.Hits(SpaceSystem.Jump) >= SpaceDamage.Broken ? "jump" : null;

    /// <summary>Its jump drive can count down now: nothing holds it, and it is not hot from a flight. rule: m7-space-battle §19.2, §21.1, m7-pursuit §C4</summary>
    private bool CountsDown(SpaceShip s) => s.JumpHeld == JumpHold.None && Tick >= Scene.HotUntil(s.Id, s.Side, Data.Params);
    /// <summary>Its way comes to the edge before its drive is cold: it would lie there and wait. rule: m7-pursuit §C12</summary>
    private bool TooSoon(SpaceShip s)
    {
        if (s.JumpHeld != JumpHold.None) return false;
        int cold = Scene.HotUntil(s.Id, s.Side, Data.Params), k = Math.Max(0, cold - s.Plan!.Start - 1); // where it is in the tick in which the drive is cold
        return s.Plan.Arrive < cold || k < s.Plan.Frames.Length && AtEdge(s.Plan.Frames[k].M);
    }
    /// <summary>It lies at the edge, at the end of its way. rule: m7-space-battle §19.2</summary>
    private bool AtItsEnd(SpaceShip s) => s.Leg == s.Order!.Points.Length - 1 && AtEdge(s.M);

    private bool AtEdge(in Motion m) => SpaceMath.Length(m.Xmm, m.Ymm) >= Scene.RadiusMm - Data.Params.EdgeM * 1000L;
    private static bool Retreats(SpaceShip s) => s.Order?.Kind == SpaceOrderKind.Retreat;

    /// <summary>
    /// The tick in which a ship that retreats will be gone: that of its count when it runs, else by the way it flies; -1 while the way to the edge is not laid out yet, and for
    /// everybody else. rule: m7-space-battle §19.4
    /// </summary>
    private int LeavesAt(SpaceShip s)
    {
        if (!Retreats(s) || Holder(s) != JumpHold.None) return -1; // held: nobody knows. rule: m7-space-battle §21.1
        if (s.JumpAt >= 0) return s.JumpAt;
        int cold = Scene.HotUntil(s.Id, s.Side, Data.Params);
        if (s.HotRun || AtItsEnd(s)) return Math.Max(Tick + 1, cold) + Data.Params.JumpTicks; // it waits there for its drive. rule: m7-pursuit §C4
        if (!HasWay(s) || s.PlannedTo < s.Order!.Points.Length - 1) return -1;
        var p = s.Plan!;
        // as the flight will go: the last waypoint is passed, then it comes to the edge
        for (int k = Math.Max(0, _done - p.Start), leg = s.Leg; k < p.Frames.Length; k++)
        {
            while (leg < s.Order.Points.Length - 1 && Passes(s, leg, p.Frames[k].M, p.Start + k + 1)) leg++;
            if (leg == s.Order.Points.Length - 1 && AtEdge(p.Frames[k].M)) return Math.Max(p.Start + k + 1, cold) + Data.Params.JumpTicks;
        }
        return -1;
    }

    /// <summary>Who leaves is seen to; who has come to the edge counts down, and is gone when the count is over. rule: m7-space-battle §19.2 to §19.4</summary>
    private void Jumps()
    {
        foreach (var s in _ships)
        {
            if (s.Gone) continue;
            if (Retreats(s) && CannotLeave(s) is { } why) EndOrder(s, why);
            bool leaves = Retreats(s);
            if (leaves != s.Leaving) { s.Leaving = leaves; Tell(new ShipLeaving(Tick, s.Id, leaves), Seers(s)); }
            HoldCount(s);
            if (!leaves) continue;
            if (s.JumpAt < 0 && s.JumpHeld != JumpHold.Field && (s.HotRun || AtItsEnd(s)))
            {
                if (CountsDown(s)) { s.JumpAt = Tick + Data.Params.JumpTicks; s.HotRun |= s.TurnsIn >= 0; Tell(new ShipJumps(Tick, s.Id, s.JumpAt), Seers(s)); } // who turned in for a hot drive flies on, also when it is cold just as it comes there
                else if (s.JumpHeld == JumpHold.None) { s.HotRun = true; RunsOn(s); } // it waits for its drive, on the move. rule: m7-pursuit §C12
            }
            else if (s.JumpAt >= 0 && Tick >= s.JumpAt) Leave(s);
            else if (s.HotRun && s.JumpHeld == JumpHold.None || s.JumpHeld == JumpHold.Field || s.JumpAt < 0 && s.Plan != null && s.Leg == s.Order!.Points.Length - 1 && (Holder(s) == JumpHold.Field || TooSoon(s))) RunsOn(s); // rule: m7-space-battle §21.7, m7-pursuit §C12
            // a friend lay where it was going, and its way ended short of the edge: to the place that costs least now. rule: m7-space-battle §19.1
            else if (s.JumpAt < 0 && s.JumpHeld == JumpHold.None && Tick % ThinkTicks == 0 && s.Plan == null && s.Search == null && s.RetryAt < 0 && !s.Caught) { Begins(s, ToEdge(SpaceOrder.Retreat(s.Id), null)); MakePlan(s, PlanReason.Blocked); }
        }
    }

    private void Leave(SpaceShip s)
    {
        s.Tally.GoneAt = Tick; WithItsHangar(s);
        Tell(new ShipLeft(Tick, s.Id), Seers(s));
        for (int side = 0; side < 2; side++) if (Seen(side, s)) _marks[side][s.Id] = default; // who did not see it leave keeps the mark
        foreach (var x in _ships)
            if (x != s && !x.Gone && x.Order is { Kind: SpaceOrderKind.Attack or SpaceOrderKind.Escort } o && o.Target == s.Id && (x.Side == s.Side || Seen(x.Side, s))) EndOrder(x, "left");
        foreach (var f in _fighters)
        {
            if (f.Gone) continue;
            // those aboard go with it; who is out stays behind. rule: m7-space-battle §14.3
            if (f.Squadron!.Carrier == s.Id && f.Squadron.Home) { f.Left = f.Gone = true; f.SeenBy = 0; f.Tally.GoneAt = Tick; Tell(new ShipLeft(Tick, f.Id), Own(f)); }
            else if (Means(f, s) && (f.Side == s.Side || Seen(f.Side, s))) OrderOver(f, "left", s);
        }
        DropOrder(s);
        s.GoneFor = s.SeenBy;
        s.Left = s.Gone = true; s.Leaving = false; s.SeenBy = 0; s.Thrust = Thrust.None; s.M.VX = s.M.VY = 0; s.M.W = 0;
        MakesRoom(s);
    }
}
