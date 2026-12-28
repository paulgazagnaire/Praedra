using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// A place alongside a rock, nearer than the ship could turn there. X, Y: where its middle lies, and its nose; OutX, OutY: the place straight beside it from which it may turn and fly as everywhere. It moves
/// between the two on its jets, with its nose where it is. Millimetres. rule: m7-space-battle §6.2 (order 216)
/// </summary>
public sealed record Berth(long X, long Y, int Heading, long OutX, long OutY)
{
    internal Motion Out => new() { X = OutX * 1000, Y = OutY * 1000, H = Heading };
    internal Motion Lies => new() { X = X * 1000, Y = Y * 1000, H = Heading };
}

// Where a hull may lie beside a rock. rule: m7-space-battle §6.2, §26.2 (order 216)
public sealed partial record SpaceScene
{
    private const long SlideStepMm = 20_000;        // the way out is looked at in such steps,
    private const long OutMostMm = 800_000;         // no further than this beyond the room in which the ship may turn,
    private const int OutTurnDegrees = 10;          // and in so many directions

    /// <summary>The air between the hull that lies so and the nearest rock; less than 0: it lies in one.</summary>
    public static long RockAir(SpaceClass c, long x, long y, int heading, IEnumerable<Circle> rocks)
    {
        long sin = SpaceMath.Sin(heading), cos = SpaceMath.Cos(heading), least = long.MaxValue;
        foreach (var r in rocks)
        {
            long dx = r.X - x, dy = r.Y - y;
            long along = Math.Max(0, Math.Abs(SpaceMath.Scale(dx, sin) + SpaceMath.Scale(dy, cos)) - c.BoxLengthMm / 2), across = Math.Max(0, Math.Abs(SpaceMath.Scale(dx, cos) - SpaceMath.Scale(dy, sin)) - c.BoxWidthMm / 2);
            least = Math.Min(least, SpaceMath.Length(along, across) - r.R);
        }
        return least;
    }

    /// <summary>The rocks near a place as they are seen from above, their rims with them: nobody lies on one of those.</summary>
    internal List<Circle> SeenAt(SpaceClass c, long x, long y, long more)
    {
        long room = c.RockRoomMm + more;
        var near = new List<Circle>();
        foreach (var r in RockSeen) if (Math.Abs(r.X - x) < r.R + room && Math.Abs(r.Y - y) < r.R + room) near.Add(r);
        return near;
    }

    /// <summary>The rocks near a place, as far as they are in the way there, for the question where a ship may turn.</summary>
    internal List<Circle> RocksAt(SpaceClass c, long x, long y, long more) => RockCircles.Where(r => SpaceMath.Length(r.X - x, r.Y - y) < Planner.Easy(r.R + c.RockRoomMm + Planner.RockSpareMm) + c.RockRoomMm + more).ToList();

    /// <summary>
    /// The berth at this place: clear of every rock with so much air, and with a way straight out of it to where the ship may turn. Null: there is none, or it needs none, for it may turn there.
    /// </summary>
    internal Berth? BerthAt(SpaceClass c, long x, long y, int heading, long airMm, Func<long, long, bool>? free = null)
    {
        if (SpaceMath.Length(x, y) > RadiusMm - c.RockRoomMm) return null;
        if (RockAir(c, x, y, heading, SeenAt(c, x, y, airMm)) < airMm) return null;
        List<Circle> rocks = RocksAt(c, x, y, OutMostMm), seen = SeenAt(c, x, y, c.RockRoomMm + OutMostMm);
        for (long d = SlideStepMm; d <= c.RockRoomMm + OutMostMm; d += SlideStepMm)
            for (int k = 0; k < 360 / OutTurnDegrees; k++)
            {
                int way = SpaceMath.Wrap(heading + SpaceMath.QuarterTurn + (k % 2 == 0 ? k / 2 : k / 2 + 180 / OutTurnDegrees) * (long)OutTurnDegrees * SpaceMath.Degree); // straight to the side first
                long sin = SpaceMath.Sin(way), cos = SpaceMath.Cos(way), px = x + SpaceMath.Scale(d, sin), py = y + SpaceMath.Scale(d, cos);
                if (SpaceMath.Length(px, py) > RadiusMm - c.RockRoomMm || rocks.Any(r => SpaceMath.Length(px - r.X, py - r.Y) < Planner.Easy(r.R + c.RockRoomMm + Planner.RockSpareMm))) continue;
                bool clear = true;
                for (long at = SlideStepMm; at < d && clear; at += SlideStepMm) clear = RockAir(c, x + SpaceMath.Scale(at, sin), y + SpaceMath.Scale(at, cos), heading, seen) >= airMm / 2 + 1;
                if (clear && free?.Invoke(px, py) != false) return new Berth(x, y, heading, px, py);
            }
        return null;
    }
}

public sealed partial class SpaceShip
{
    /// <summary>It lies alongside a rock, or moves in or out there: until it is out it neither turns nor flies as elsewhere. rule: m7-space-battle §6.2 (order 216)</summary>
    internal Berth? Berth;
    internal SpaceOrder? BerthFor;  // the order that brought it there; any other one takes it out again
    internal bool EasesIn;          // it is to lie there, and is not there yet
    internal int EaseAt;            // somebody was in its way: not before this it goes on
    /// <summary>Its order as its side is told it: one that goes alongside a rock ends where the ship will lie, not outside it.</summary>
    internal SpaceOrder? Said
    {
        get
        {
            if (Order is not { Berth: { } b } o) return Order;
            if (!ReferenceEquals(_saidOf, o)) (_saidOf, _said) = (o, o with { Points = o.Points.SetItem(o.Points.Length - 1, (b.X, b.Y)) });
            return _said;
        }
    }
    private SpaceOrder? _saidOf, _said;
    private Plan? _plan;
    /// <summary>The flight it is on. One that ends where an order wants to go alongside a rock says where the ship will lie in the end.</summary>
    internal Plan? Plan
    {
        get => _plan;
        set
        {
            _plan = value;
            if (value is { Lies: null } && Berth == null && Order is { Berth: { } b } && value.GoalX == b.OutX && value.GoalY == b.OutY) (value.Lies, value.Eases) = (b.Lies, (int)(Math.Abs((long)SpaceMath.Delta(value.Rest.H, b.Heading)) * Class.QuarterTicks / SpaceMath.QuarterTurn) + SpaceBattle.EaseTicks(Class, SpaceMath.Length(b.X - b.OutX, b.Y - b.OutY))); // it turns its nose outside first
        }
    }
}

// A person puts and sends ships close beside rocks. rule: m7-space-battle §6.2 (order 216)
public sealed partial class SpaceBattle
{
    // the numbers of this part. rule: m7-space-battle §6.2 (order 216)
    private const long BerthStepMm = 25_000;    // a berth is looked for round the wanted place in rings so far apart,
    private const int BerthTurnDegrees = 15;    // in so many directions, and
    private const int BerthTries = 4;           // of so many places the way out is asked for;
    private const long BerthWorthMm = 25_000;   // it has to be this much nearer than where the ship may turn,
    private const long OffRimMm = 250_000;      // or no further off than this and as far as it would lie over the rim of a rock there (QA-262),
    private const long AlongWorthMm = 50_000;   // and this much more to turn the nose along the rock when nobody has said where it is to point
    private const int EasePercent = 25;         // of its top speed: no faster it moves in and out
    private const long AtOutMm = 60_000;        // so near the place outside its flight has to end, or somebody lies there

    /// <summary>From where its next flight begins: outside the berth.</summary>
    private Motion Starts(SpaceShip s) => s.Berth == null ? s.M : WayOut(s).Out;

    /// <summary>Nobody lies in the way between a berth and the place outside it, or at its end. An enemy its side does not see is not known here.</summary>
    private bool Slides(SpaceShip s, long x, long y, long toX, long toY) => _ships.All(f => f.Id == s.Id || f.Gone || f.Side != s.Side && !Seen(s.Side, f)
        || (RestOf(f) ?? f.M) is var m && Routes.Near(x, y, toX, toY, m.Xmm, m.Ymm) >= Data.Params.PassMm(s.Class, f.Class));

    /// <summary>The way out of its berth. Where it went in somebody may lie by now, or a person has put a friend beside it: then any other way out, along the rock too.</summary>
    private Berth WayOut(SpaceShip s)
    {
        var b = s.Berth!;
        long x = s.M.Xmm, y = s.M.Ymm;
        return Slides(s, x, y, b.OutX, b.OutY) ? b : Scene.BerthAt(s.Class, x, y, s.M.H, 0, (ox, oy) => Slides(s, x, y, ox, oy)) ?? b;
    }

    /// <summary>The same order of a person with a place alongside a rock, when it was sent nearer to one than it could turn; null: none that is worth it.</summary>
    private SpaceOrder? Alongside(SpaceShip s, SpaceOrder told, SpaceOrder to, SpacePreview? shown)
    {
        if (Data.Params.BerthGapM < 0 || told.Kind != SpaceOrderKind.Move || s.Side != Scene.Person || told.Contact > 0 || told.Leader >= 0 || s.EnginesOut) return null;
        var c = s.Class;
        var starts = Starts(s);
        SpaceOrder To((long X, long Y) p) => to with { Points = to.Points.SetItem(to.Points.Length - 1, p) };
        SpaceOrder At(Berth b)
        {
            // where it may turn it needs no berth: a place like any other, or a few metres beside it
            var free = _planner.Reachable(c, (b.X, b.Y), starts);
            return SpaceMath.Length(free.X - b.X, free.Y - b.Y) <= BerthWorthMm ? To(free) with { Facing = b.Heading } : In(b); // the place was tried with this heading: with the nose it arrives with it may lie over the rock's foot after all (T750)
        }
        SpaceOrder In(Berth b) => To((b.OutX, b.OutY)) with { Facing = b.Heading, Berth = b };
        if (shown != null && shown.Shows(told) && shown.Ship.Order is { Points.IsDefaultOrEmpty: false } was) return was.Berth is { } known ? In(known) : To(was.Points[^1]) with { Facing = was.Facing }; // what was shown is what is flown, the nose too. rule: m7-space-battle §17.3
        var want = _planner.OnField(told.Points[^1]);
        long room = c.RockRoomMm + Planner.RockSpareMm;
        var near = Scene.RockCircles.Where(r => SpaceMath.Length(want.X - r.X, want.Y - r.Y) < Planner.Easy(r.R + room)).ToList();
        var goes = to.Points[^1];
        var under = Scene.SeenAt(c, goes.X, goes.Y, 0);
        if (near.Count == 0 && under.Count == 0) return null;
        var from = told.Points.Length > 1 ? told.Points[^2] : (starts.Xmm, starts.Ymm);
        int comes = SpaceMath.Length(want.X - from.Item1, want.Y - from.Item2) > Planner.ComesFromMm ? SpaceMath.Direction(want.X - from.Item1, want.Y - from.Item2) : starts.H;
        // where it may turn it may still lie over what is seen of a rock below it: then a place beside that, even one that is a little further off
        long air = under.Count == 0 ? 0 : SpaceScene.RockAir(c, goes.X, goes.Y, told.Facing ?? comes, under);
        bool over = air < 0;
        if (near.Count == 0) { if (!over) return null; near = under; }
        long most = SpaceMath.Length(goes.X - want.X, goes.Y - want.Y) + (over ? OffRimMm - air : -BerthWorthMm);
        Berth? best = null;
        if (told.Facing is int asked) best = Nearest(asked, most);
        else
        {
            best = Nearest(comes, most);
            if (best != null) most = SpaceMath.Length(best.X - want.X, best.Y - want.Y);
            var rock = near.MinBy(r => SpaceMath.Length(want.X - r.X, want.Y - r.Y) - r.R);
            int off = SpaceMath.Length(want.X - rock.X, want.Y - rock.Y) > 1000 ? SpaceMath.Direction(want.X - rock.X, want.Y - rock.Y) : SpaceMath.Wrap((long)comes + SpaceMath.HalfTurn);
            int along = SpaceMath.Wrap((long)off + SpaceMath.QuarterTurn), other = SpaceMath.Wrap((long)off - SpaceMath.QuarterTurn);
            if (Math.Abs(SpaceMath.Delta(comes, other)) < Math.Abs(SpaceMath.Delta(comes, along))) along = other;
            best = Nearest(along, most - AlongWorthMm) ?? best;
        }
        return best == null ? null : At(best);

        Berth? Nearest(int nose, long within)
        {
            var rocks = Scene.SeenAt(c, want.X, want.Y, Math.Max(0, within) + Data.Params.BerthGapM * 1000L);
            var friends = _ships.Where(f => f != s && f.Side == s.Side && !f.Gone).Select(f => (Lies: RestOf(f) ?? f.M, f.Class)).Select(f => (f.Lies, Room: new Hulls(f.Class, f.Lies.H, c, nose))).ToList();
            int tries = 0;
            for (long r = 0; r <= within; r += BerthStepMm)
                for (int k = 0; k < 360 / BerthTurnDegrees; k++)
                {
                    int way = SpaceMath.Wrap(comes + SpaceMath.HalfTurn + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * (long)BerthTurnDegrees * SpaceMath.Degree); // the side it comes from first
                    long x = want.X + SpaceMath.Scale(r, SpaceMath.Sin(way)), y = want.Y + SpaceMath.Scale(r, SpaceMath.Cos(way));
                    if (SpaceMath.Length(x, y) <= Scene.RadiusMm - c.RockRoomMm && SpaceScene.RockAir(c, x, y, nose, rocks) >= Data.Params.BerthGapM * 1000L
                        && friends.All(f => f.Room.Air(x - f.Lies.Xmm, y - f.Lies.Ymm) >= Math.Max(0, Data.Params.HullGapM) * 1000L))
                    {
                        if (Scene.BerthAt(c, x, y, nose, Data.Params.BerthGapM * 1000L, (ox, oy) => Slides(s, x, y, ox, oy) && _planner.Reachable(c, (ox, oy), starts) == (ox, oy)) is { } b) return b;
                        if (++tries == BerthTries) return null;
                    }
                    if (r == 0) break;
                }
            return null;
        }
    }

    /// <summary>Its flight is over, it lies outside its berth with its nose as ordered: now it goes in.</summary>
    private void GoesAlongside(SpaceShip s)
    {
        if (s.Order is not { Berth: { } b } o || s.Plan != null || s.Search != null || s.YieldsTo >= 0 || s.ShutBy >= 0 || s.RetryAt >= 0 || s.PlannedTo < o.Points.Length - 1 || Tick < s.EaseAt) return;
        if (s.M.Speed > 0 || s.M.W != 0 || s.M.H != b.Heading || SpaceMath.Length(s.M.Xmm - b.OutX, s.M.Ymm - b.OutY) > AtOutMm) return;
        if (_ships.Any(f => f != s && f.Side == s.Side && !f.Gone && RestOf(f) is { } m && new Hulls(f.Class, m.H, s.Class, b.Heading).Air(b.X - m.Xmm, b.Y - m.Ymm) < 0) || !Slides(s, b.OutX, b.OutY, b.X, b.Y))
        {
            // a friend has come to lie there meanwhile, or in the way: another berth or another way in, or it stays outside
            var there = s.Said! with { Berth = null };
            s.Order = s.PlanFor = Alongside(s, there, o with { Berth = null }, null) ?? o with { Berth = null };
            if (s.Order.Berth != null) MakePlan(s, PlanReason.Order);
            return;
        }
        s.Berth = b; s.BerthFor = o; s.EasesIn = true;
    }

    /// <summary>A ship in its berth, or on the way in or out: straight in, there it lies, and straight out again when it is told anything else.</summary>
    private void MindBerth(SpaceShip s)
    {
        var b = s.Berth!;
        s.RetryAt = -1; s.Search = null;
        if (s.Caught) { s.EasesIn = false; return; }
        bool leaves = s.Order != null && s.Order != s.BerthFor && !s.EnginesOut;
        if (s.EasesIn && s.Order != s.BerthFor) { s.EasesIn = false; s.Plan = null; } // told anything else, or to stop: it brakes first
        if (s.Plan != null || s.M.Speed > 0) return;
        if (!s.EasesIn && s.Order != s.BerthFor && Clear(Scene, s.Class, s.M))
        {
            // out: it may turn here
            s.Berth = null; s.BerthFor = null;
            if (leaves) MakePlan(s, PlanReason.Order);
            return;
        }
        if (Tick < s.EaseAt) return;
        if (s.EasesIn) { if (s.M.Xmm == b.X && s.M.Ymm == b.Y) s.EasesIn = false; else s.Plan = Ease(s, b.X, b.Y); }
        else if (leaves)
        {
            s.Berth = b = WayOut(s);
            if (!Slides(s, s.M.Xmm, s.M.Ymm, b.OutX, b.OutY)) { AsksOut(s, b); return; }
            s.Plan = Ease(s, b.OutX, b.OutY);
        }
    }

    /// <summary>No way out of its berth is free: it says who lies there, and a friend that has nothing to do there but lie in the way goes as far aside as the ship needs, and stays there. rule: m7-space-battle §6.2 (order 216)</summary>
    private void AsksOut(SpaceShip s, Berth b)
    {
        s.EaseAt = Tick + Data.Params.RetryTicks;
        long x = s.M.Xmm, y = s.M.Ymm, dx = b.OutX - x, dy = b.OutY - y, far = Math.Max(1, SpaceMath.Length(dx, dy));
        var f = _ships.Where(f => f.Id != s.Id && !f.Gone && (f.Side == s.Side || Seen(s.Side, f))).MinBy(f => Routes.Near(x, y, b.OutX, b.OutY, f.M.Xmm, f.M.Ymm) - Clear(s, f));
        if (f == null) return;
        WaitFor(s, f.Id);
        bool idle = f.Order == null || f.Order == f.BerthFor || f.Berth == null && f.Order is { Goes: true } o && f.PlannedTo >= o.Points.Length - 1 && f.RetryAt < 0 && f.ShutBy < 0;
        if (f.Side != s.Side || !idle || f.Adrift || f.EnginesOut || f.Plan != null || f.Search != null || f.YieldsTo >= 0 || f.JumpAt >= 0) return;
        bool told = f.Told; long off = far + 2 * NearMm;
        f.OwnWill = true; Begins(f, SpaceOrder.Move(f.Id, _planner.Reachable(f.Class, (f.M.Xmm + dx * off / far, f.M.Ymm + dy * off / far), Starts(f))) with { Facing = f.M.H }); f.Told = told;
        if (f.Berth == null) MakePlan(f, PlanReason.Blocked);
    }

    /// <summary>How fast it moves in and out, tick by tick: up on the jets, no faster than a part of its top speed, and down again to a full stop. left: what is still to go, in thousandths of a millimetre.</summary>
    private static long EaseSpeed(SpaceClass c, long v, long left) => Math.Min(left, Math.Max(c.Push, Math.Min(Math.Min(Math.Max(c.Push, c.TopSpeed * EasePercent / 100), v + c.Push), SpaceMath.Root(2 * c.Push * left))));

    internal static int EaseTicks(SpaceClass c, long farMm)
    {
        int ticks = 0;
        for (long left = farMm * 1000, v = 0; left > 0; ticks++) left -= v = EaseSpeed(c, v, left);
        return ticks;
    }

    /// <summary>Straight to that place on the jets, with the nose where it is, and to a full stop there.</summary>
    private Plan Ease(SpaceShip s, long x, long y)
    {
        var began = s.M;
        long dx = x * 1000 - began.X, dy = y * 1000 - began.Y, far = Math.Max(1, SpaceMath.Length(dx / 1000, dy / 1000)), left = far * 1000, v = 0;
        var frames = new List<Frame>(); var burners = new List<Burners>();
        var was = began; var b = s.B;
        while (true)
        {
            v = EaseSpeed(s.Class, v, left);
            left -= v;
            var m = began with { W = 0 };
            long gone = far - left / 1000;
            m.X = left == 0 ? x * 1000 : began.X + dx / far * gone; m.Y = left == 0 ? y * 1000 : began.Y + dy / far * gone;
            (m.VX, m.VY) = left == 0 ? (0, 0) : (m.X - was.X, m.Y - was.Y);
            b.MainTicks = b.Main ? 0 : b.MainTicks + 1; b.Main = false; b.JetTicks = b.Jets ? b.JetTicks + 1 : 0; b.Jets = true;
            frames.Add(new Frame(m, new Thrust(0, m.VX - was.VX, m.VY - was.VY))); burners.Add(b);
            was = m;
            if (left == 0) break;
        }
        return new Plan { Frames = frames.ToArray(), Burners = burners.ToArray(), Start = _done, LastBurn = -1, Astern = false, Kind = PlanKind.Normal, GoalX = x, GoalY = y, Passes = [_done + frames.Count] };
    }

    private static void AddBerth(ref StateMark h, SpaceShip s)
    {
        if (s.Order?.Berth is { } o) { h.Add(-3); h.Add(o.X); h.Add(o.Y); }
        if (s.Berth is not { } b) return;
        h.Add(-4); h.Add(b.X); h.Add(b.Y); h.Add(b.Heading); h.Add(b.OutX); h.Add(b.OutY); h.Add((s.EasesIn ? 1 : 0) + (s.BerthFor == s.Order ? 2 : 0)); h.Add(s.EaseAt);
    }
}
