using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Line: side by side, bow to the enemy. Column: one behind the other. Wedge: the biggest in front, the others behind it to both sides. rule: m7-space-battle §25.1</summary>
public enum FormationKind { Line, Column, Wedge }

/// <summary>
/// One click for several ships: a move for each, with a place of its own. They come together on the way, at paces that bring them there at the same time, and fly on as one, no faster than the
/// slowest. The orders are like any others: give the whole list to <see cref="SpaceBattle.Preview(IReadOnlyList{SpaceOrder}, IReadOnlyList{SpacePreview}?)"/>, and submit it in this order. The place
/// of a ship is the last of its Points. rule: m7-space-battle §25
/// </summary>
public static class Formation
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §25
    private const long SpareMm = 200_000;                       // between two neighbours, on top of the clear space that every ship keeps
    private const int WingPermille = 707;                       // the wings of a wedge run back at 45 degrees
    private const long InPlaceMm = 250_000;                     // so near to their places they are together already
    private const int SlantPercent = 120;                       // on the way to its place each ship flies at least so much ahead for what it goes to the side,
    private const long LeastAheadMm = 500_000;                  // and at least so far
    private const int LastPercent = 85;                         // when they would be together only after so much of the way, each flies straight to its last place
    private const int TurnPercent = 70, FullPercent = 95;       // how much of its turn a ship loses before it is under way; the pace of the ship that has the longest way
    private const int LeastPacePercent = 20;                     // of its top speed: nobody just lies there

    private sealed record One(int Id, SpaceClass Class, Motion M, int EngineHits) { public long Top => Flight.TopSpeed(Class, EngineHits) / 1000; }

    /// <summary>For the player: with the battle at hand no place lies in a rock.</summary>
    /// <param name="x">where the middle of a line, the head of a column or the tip of a wedge is to be, millimetres</param>
    /// <param name="facing">where the bows point at the end; null = to the nearest enemy that is seen or remembered from there, and with none the way they fly</param>
    public static ImmutableArray<SpaceOrder> Orders(SpaceBattle battle, IEnumerable<int> ships, FormationKind kind, long x, long y, int? facing = null)
    {
        var all = ships.Distinct().Where(i => i >= 0 && i < battle.Ships.Count && !battle.Ships[i].Gone).ToList();
        return all.Count == 0 ? ImmutableArray<SpaceOrder>.Empty : Orders(battle.View(battle.Ships[all[0]].Side), all, kind, x, y, facing, battle.Free);
    }

    /// <summary>For a commander, who knows no more than the view.</summary>
    public static ImmutableArray<SpaceOrder> Orders(SpaceView view, IEnumerable<int> ships, FormationKind kind, long x, long y, int? facing = null) => Orders(view, ships, kind, x, y, facing, (_, _, p) => p);

    private static ImmutableArray<SpaceOrder> Orders(SpaceView view, IEnumerable<int> ships, FormationKind kind, long x, long y, int? facing, Func<SpaceClass, Motion, (long X, long Y), (long X, long Y)> free)
    {
        // only ships of the side that can fly
        var all = ships.Distinct().Select(view.Ship).Where(s => s != null && s.Side == view.Side && s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut)
            .Select(s => new One(s!.Id, s.Class, s.Motion, s.Systems[(int)SpaceSystem.Engines])).OrderBy(s => s.Id).ToList();
        if (all.Count == 0) return ImmutableArray<SpaceOrder>.Empty;
        int to = facing ?? Facing(view, all, x, y);
        // the biggest first: it leads; of several as big, the one that is furthest ahead now
        all = all.OrderByDescending(s => s.Class.LengthMm).ThenByDescending(s => Ahead(s, to)).ThenBy(s => s.Id).ToList();
        var slots = Slots(all, kind, to, view.Data.Params.ClearSpaceM * 1000L + SpareMm);
        long ax = SpaceMath.Sin(to), ay = SpaceMath.Cos(to); // ahead; to the right is (ay, -ax)
        var places = all.Select((s, i) => free(s.Class, s.M, (x + SpaceMath.Scale(slots[i].Ahead, ax) + SpaceMath.Scale(slots[i].Right, ay), y + SpaceMath.Scale(slots[i].Ahead, ay) - SpaceMath.Scale(slots[i].Right, ax)))).ToArray();
        if (all.Count == 1) return ImmutableArray.Create(SpaceOrder.Move(all[0].Id, places[0]) with { Facing = to });
        int pace = (int)(all.Min(s => s.Top) * view.Data.Params.FormationPacePercent / 100), leader = all[0].Id;
        var join = Join(all, places);
        if (join == null) return all.Select((s, i) => SpaceOrder.Move(s.Id, places[i]) with { Facing = to, Leader = leader, Pace = pace }).ToImmutableArray();
        for (int i = 0; i < join.Length; i++) join[i] = free(all[i].Class, all[i].M, join[i]);
        bool last = join.SequenceEqual(places);
        var paces = Paces(all, join);
        return all.Select((s, i) => (last ? SpaceOrder.Move(s.Id, places[i]) with { Pace = paces[i] } : SpaceOrder.Move(s.Id, join[i], places[i]) with { Pace = pace, JoinPace = paces[i] }) with { Facing = to, Leader = leader }).ToImmutableArray();
    }

    private static long Ahead(One s, int to) => SpaceMath.Scale(s.M.Xmm, SpaceMath.Sin(to)) + SpaceMath.Scale(s.M.Ymm, SpaceMath.Cos(to));

    private static int Facing(SpaceView view, List<One> all, long x, long y)
    {
        var foes = view.Ships.Where(s => s.Side != view.Side).Select(s => (X: s.Motion.Xmm, Y: s.Motion.Ymm)).Concat(view.Marks.Select(m => (X: m.Motion.Xmm, Y: m.Motion.Ymm))).ToList();
        if (foes.Count > 0) { var f = foes.MinBy(f => SpaceMath.Length(f.X - x, f.Y - y)); if (f.X != x || f.Y != y) return SpaceMath.Direction(f.X - x, f.Y - y); }
        long mx = all.Sum(s => s.M.Xmm) / all.Count, my = all.Sum(s => s.M.Ymm) / all.Count;
        return mx == x && my == y ? all[0].M.H : SpaceMath.Direction(x - mx, y - my);
    }

    /// <summary>
    /// The place of each ship, to the right and ahead of where the click was. Nobody has to cross the way of another one to get there: whoever is further to the right now, or further ahead, is
    /// so in the formation. rule: m7-space-battle §25.2
    /// </summary>
    private static (long Right, long Ahead)[] Slots(List<One> all, FormationKind kind, int to, long between)
    {
        var slots = new (long Right, long Ahead)[all.Count];
        long Right(int i) => SpaceMath.Scale(all[i].M.Xmm, SpaceMath.Cos(to)) - SpaceMath.Scale(all[i].M.Ymm, SpaceMath.Sin(to));
        long Gap(int i, int j) => between + (all[i].Class.LengthMm + all[j].Class.LengthMm) / 2; // each can turn round in its place
        if (kind == FormationKind.Wedge)
        {
            int left = 0, right = 0; // the last ship of each wing
            for (int i = 1; i < all.Count; i += 2)
            {
                bool two = i + 1 < all.Count, first = two ? Right(i) > Right(i + 1) : Right(i) > Right(0); // the first of the two goes to the right
                Put(first, i);
                if (two) Put(!first, i + 1);
            }
            return slots;

            void Put(bool toRight, int i)
            {
                int before = toRight ? right : left;
                long step = Gap(before, i) * WingPermille / 1000;
                slots[i] = (slots[before].Right + (toRight ? step : -step), slots[before].Ahead - step);
                if (toRight) right = i; else left = i;
            }
        }
        var row = Enumerable.Range(0, all.Count).OrderBy(i => kind == FormationKind.Line ? Right(i) : -Ahead(all[i], to)).ThenBy(i => i).ToList();
        long at = 0;
        for (int k = 1; k < row.Count; k++)
        {
            at += Gap(row[k - 1], row[k]);
            slots[row[k]] = kind == FormationKind.Line ? (at, 0) : (0, -at);
        }
        if (kind == FormationKind.Line) for (int i = 0; i < slots.Length; i++) slots[i].Right -= at / 2;
        return slots;
    }

    /// <summary>Where on the way each of them has its place beside the others for the first time: the formation, moved back along the way it will fly. Null = they stand like that now. rule: m7-space-battle §25.3</summary>
    private static (long X, long Y)[]? Join(List<One> all, (long X, long Y)[] places)
    {
        // where the leader would have to be for the formation to fit best to where they are now
        long bx = 0, by = 0;
        for (int i = 0; i < places.Length; i++) { bx += all[i].M.Xmm - places[i].X + places[0].X; by += all[i].M.Ymm - places[i].Y + places[0].Y; }
        bx /= places.Length; by /= places.Length;
        long wx = places[0].X - bx, wy = places[0].Y - by, way = SpaceMath.Length(wx, wy), off = 0, ahead = 0;
        if (way == 0) return places;
        int to = SpaceMath.Direction(wx, wy);
        for (int i = 0; i < places.Length; i++)
        {
            long ex = all[i].M.Xmm - places[i].X + wx, ey = all[i].M.Ymm - places[i].Y + wy;
            long along = SpaceMath.Scale(ex, SpaceMath.Sin(to)) + SpaceMath.Scale(ey, SpaceMath.Cos(to)), side = Math.Abs(SpaceMath.Scale(ex, SpaceMath.Cos(to)) - SpaceMath.Scale(ey, SpaceMath.Sin(to)));
            off = Math.Max(off, SpaceMath.Length(ex, ey));
            ahead = Math.Max(ahead, along + Math.Max(side * SlantPercent / 100, LeastAheadMm));
        }
        if (off <= InPlaceMm) return null;
        if (ahead * 100 >= way * LastPercent) return places;
        long back = way - ahead;
        return places.Select(p => (p.X - SpaceMath.Scale(back, SpaceMath.Sin(to)), p.Y - SpaceMath.Scale(back, SpaceMath.Cos(to)))).ToArray();
    }

    /// <summary>The pace of each ship with which all of them are at these places at the same time, millimetres a tick: the one that needs longest flies nearly as fast as it can. rule: m7-space-battle §25.3</summary>
    private static int[] Paces(List<One> all, (long X, long Y)[] to)
    {
        var way = all.Select((s, i) => SpaceMath.Length(to[i].X - s.M.Xmm, to[i].Y - s.M.Ymm)).ToArray();
        // until it is under way: a part of its turn, and half of the time in which it gets up to speed
        var lost = all.Select((s, i) => way[i] == 0 ? 0 : (long)Planner.SwingTicks(s.Class, s.M, SpaceMath.Direction(to[i].X - s.M.Xmm, to[i].Y - s.M.Ymm)) * TurnPercent / 100 + s.Class.BurnTicks / 2).ToArray();
        long all_ = all.Select((s, i) => lost[i] + way[i] * 100 / (s.Top * FullPercent)).Max();
        return all.Select((s, i) => (int)Math.Clamp(way[i] / Math.Max(1, all_ - lost[i]), s.Top * LeastPacePercent / 100, s.Top)).ToArray();
    }
}

public sealed partial class SpaceShip
{
    internal Plan? Beside;  // the flight of its leader that its own plan copies. rule: m7-space-battle §25.4
    internal int Catches;   // it is behind its place and flies as fast as it can (1), or ahead of it and slower, the further the slower (-1 to -3). rule: m7-space-battle §25.5
    internal bool Together; // all of them have been in their places since they set out. rule: m7-space-battle §25.5
}

// Ships that fly as one. rule: m7-space-battle §25
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §25
    private const int BesideTicks = 5;              // so often a ship looks whether it can fly as its leader does
    private const long BesideMm = 600_000;          // it does when it is this near to its place,
    private const int BesideSpeedPercent = 30, BesideDegrees = 45; // its speed differs by no more than this share of its top speed, and its nose by no more than this
    private const long OffMm = 40_000, OnMm = 8_000; // further off its place than the one it corrects that, until it is nearer than the other
    private const int OffSpeed = 150_000, OnSpeed = 20_000; // the same for its speed, micrometres a tick
    private const int CorrectTicks = 100, CorrectPercent = 35; // how fast it corrects, and with how much of its push at most
    private const int WithDegrees = 20;             // the main engines take what lies so near to where the nose points
    private const int ComePercent = 80;             // of the pace of all: they fly so fast until everybody is with them
    private const long AheadMm = 200_000;           // a ship is so far ahead of its place, or a BesideMm further, or two:
    private static readonly int[] AheadPercent = { 65, 45, 25 }; // it flies so fast until the others are there
    private const long LastStretchMm = 2_000_000;  // so near to its last place nobody changes its pace any more
    private const int SettleTicks = 400;            // after its leader has come to rest it may take so much longer

    /// <summary>The nearest place to this one where a ship of this class can be. rule: m7-space-battle §8 (Move)</summary>
    internal (long X, long Y) Free(SpaceClass c, Motion from, (long X, long Y) p) => _planner.Reachable(c, p, from);

    /// <summary>No faster than its order allows on this stretch. rule: m7-space-battle §25.3</summary>
    private static SpaceClass? AtPace(SpaceShip s, SpaceOrder o, int leg)
    {
        int catches = o == s.Order ? s.Catches : 0;
        long pace = catches > 0 ? 0 : leg == 0 && o.Points.Length > 1 && o.JoinPace > 0 ? o.JoinPace : catches < 0 ? o.Pace * AheadPercent[-catches - 1] / 100 : o.Pace;
        if (o == s.Order && leg > 0 && catches == 0 && !s.Together) pace = pace * ComePercent / 100;
        return pace <= 0 || pace * 1000 >= s.Class.TopSpeed ? null : s.Class with { TopSpeed = pace * 1000 };
    }

    /// <summary>It flies in the formation for which the other one has this order.</summary>
    private static bool InFormation(SpaceShip s, SpaceOrder o) => o is { Kind: SpaceOrderKind.Move, Leader: >= 0 } && s.Order is { Kind: SpaceOrderKind.Move } x && x.Leader == o.Leader;

    /// <summary>
    /// Whoever is near its place beside its leader flies as that one does from now on, turn for turn and burn for burn, and takes out what is left of the difference on the way. When a rock or a
    /// ship is in the way of that it flies its own way, and comes back later. rule: m7-space-battle §25.4
    /// </summary>
    private void FlyAsOne()
    {
        foreach (var s in _ships)
        {
            if (s.Gone || s.Adrift || s.Order is not { Kind: SpaceOrderKind.Move, Leader: >= 0 } o || o.Leader == s.Id) continue;
            var g = _ships[o.Leader];
            if (g.Plan == s.Beside || (Tick + s.Id) % BesideTicks != 0 || !HasWay(g) || g.YieldsTo >= 0 || s.YieldsTo >= 0) continue;
            if (g.Order is not { Kind: SpaceOrderKind.Move } to || to.Leader != g.Id) continue;
            long dx = o.Points[^1].X - to.Points[^1].X, dy = o.Points[^1].Y - to.Points[^1].Y;
            if (g.Leg < to.Points.Length - 1)
            {
                // the others are there already: it hurries, and they wait for it
                if (s.Leg < o.Points.Length - 1) continue;
                if (g.Catches == 0 || g.Search == null && g.Plan!.Kind == PlanKind.GiveWay && Tick % LookTicks == 0) { g.Catches = 1; g.Helm = HelmOf(g, to); MakePlan(g, PlanReason.Onward); }
                ComeUp(s, o, g.M.Xmm + dx, g.M.Ymm + dy);
                continue;
            }
            if (g.Catches != 0) { g.Catches = 0; g.Helm = HelmOf(g, to); MakePlan(g, PlanReason.Onward); continue; }
            if (g.PlannedTo < to.Points.Length - 1) continue;
            if (Copy(s, g, dx, dy) is not { } plan) { ComeUp(s, o, g.M.Xmm + dx, g.M.Ymm + dy); continue; }
            s.Plan = plan; s.Beside = g.Plan; s.Catches = 0; s.Together = g.Together; s.Helm = HelmOf(s, o); s.Search = null; s.Leg = s.PlannedTo = o.Points.Length - 1;
            s.RetryAt = s.NoWaySince = s.ShutBy = -1; s.WaitsFor = null; s.Waits = null;
            Tell(new PlanMade(Tick, s.Id, PlanReason.Onward, plan), Own(s));
        }
        // everybody is there: from now on at the pace of the slowest
        foreach (var g in _ships)
        {
            if (g.Gone || g.Together || g.Order is not { Kind: SpaceOrderKind.Move, Points.Length: > 1 } o || o.Leader != g.Id || g.Leg < o.Points.Length - 1 || !HasWay(g)) continue;
            if (_ships.Any(s => s != g && !s.Gone && !s.Adrift && s.Order is { Kind: SpaceOrderKind.Move } x && x.Leader == g.Id && (s.Beside != g.Plan || OffPlace(s, g) > AheadMm))) continue;
            g.Together = true;
            g.Helm = HelmOf(g, o);
            if (LeftOf(g, o) > LastStretchMm) MakePlan(g, PlanReason.Onward);
        }
    }

    /// <summary>How far a ship is from its place beside its leader.</summary>
    private static long OffPlace(SpaceShip s, SpaceShip g) => SpaceMath.Length(g.M.Xmm + s.Order!.Points[^1].X - g.Order!.Points[^1].X - s.M.Xmm, g.M.Ymm + s.Order.Points[^1].Y - g.Order.Points[^1].Y - s.M.Ymm);

    /// <summary>Its leader, when it flies as that one does. rule: m7-space-battle §25.4</summary>
    private int? InStep(SpaceShip s) => s.Beside != null && s.Order is { Leader: >= 0 } o && _ships[o.Leader].Plan == s.Beside ? o.Leader : null;

    private static long LeftOf(SpaceShip s, SpaceOrder o) => SpaceMath.Length(o.Points[^1].X - s.M.Xmm, o.Points[^1].Y - s.M.Ymm);

    /// <summary>Its leader has passed the place where they were to come together, and it is not at (x, y) beside it: from here on it flies to its last place, faster or slower than the others. rule: m7-space-battle §25.5</summary>
    private void ComeUp(SpaceShip s, SpaceOrder o, long x, long y)
    {
        int to = SpaceMath.Direction(o.Points[^1].X - x, o.Points[^1].Y - y);
        long behind = SpaceMath.Scale(x - s.M.Xmm, SpaceMath.Sin(to)) + SpaceMath.Scale(y - s.M.Ymm, SpaceMath.Cos(to));
        int catches = behind > BesideMm ? 1 : behind < -AheadMm ? (int)Math.Max((behind + AheadMm) / BesideMm - 1, -AheadPercent.Length) : 0;
        bool joins = s.Leg < o.Points.Length - 1;
        if (!joins && (catches == s.Catches || LeftOf(s, o) < LastStretchMm)) return;
        s.Leg = o.Points.Length - 1; s.PlannedTo = -1; s.Catches = catches;
        s.Helm = HelmOf(s, o);
        MakePlan(s, PlanReason.Onward);
    }

    /// <summary>The flight of the leader, so far beside it, from where this ship is; null when it is not near enough, or when that way is not clear.</summary>
    private Plan? Copy(SpaceShip s, SpaceShip g, long dx, long dy)
    {
        var p = g.Plan!;
        var (c, m, was) = (s.Class, s.M, g.M);
        long top = Flight.TopSpeed(c, s.EngineHits), push = Math.Min(c.Push, Flight.MainPush(c, s.EngineHits)), most = push * CorrectPercent / 100;
        if (SpaceMath.Length(was.Xmm + dx - m.Xmm, was.Ymm + dy - m.Ymm) > BesideMm || SpaceMath.Length(was.VX - m.VX, was.VY - m.VY) * 100 > c.TopSpeed * BesideSpeedPercent
            || Math.Abs(SpaceMath.Delta(was.H, m.H)) > BesideDegrees * SpaceMath.Degree) return null;
        // the leader has a new flight: those that still copy the last one take the new one in the same second, so nobody has to mind the old one
        var movers = Request(s, s.Order!).Movers.Where(x => !(_ships[x.Id] is { Beside: { } old } mate && old != p && InFormation(mate, s.Order!))).ToList();
        var look = new Lookout(c, _planner.Rooms(c, movers, m), movers, m, Scene.RadiusMm, Data.Params);
        var (frames, burners, b) = (new List<Frame>(), new List<Burners>(), s.B);
        bool corrects = false;
        for (int k = _done - p.Start, n = 1; ; k++, n++)
        {
            bool rests = k >= p.Frames.Length;
            var now = rests ? p.Rest with { VX = 0, VY = 0 } : p.Frames[k].M;
            long ex = was.Xmm + dx - m.Xmm, ey = was.Ymm + dy - m.Ymm, vx = was.VX - m.VX, vy = was.VY - m.VY, e = SpaceMath.Length(ex, ey), v = SpaceMath.Length(vx, vy);
            if (rests && m.Speed == 0 && m.W == 0 && m.H == now.H && e <= OffMm) break;
            if (rests && k > p.Frames.Length + SettleTicks) return null;
            corrects = corrects ? e > OnMm || v > OnSpeed : e > OffMm || v > OffSpeed;
            long ax = now.VX - was.VX, ay = now.VY - was.VY; // what the leader does in this tick
            if (corrects)
            {
                // a spring that does not swing: back to its place, and to the speed of that
                long wx = ex * 1000 / CorrectTicks / CorrectTicks + 2 * vx / CorrectTicks, wy = ey * 1000 / CorrectTicks / CorrectTicks + 2 * vy / CorrectTicks, w = SpaceMath.Length(wx, wy);
                if (w > most) { wx = wx * most / w; wy = wy * most / w; }
                ax += wx; ay += wy;
            }
            else if (rests) { ax = -m.VX; ay = -m.VY; }
            long a = SpaceMath.Length(ax, ay);
            if (a > push) { ax = ax * push / a; ay = ay * push / a; a = push; }
            var t = Thrust.None;
            if (a > 0)
            {
                long main = Math.Abs(SpaceMath.Delta(m.H, SpaceMath.Direction(ax, ay))) <= WithDegrees * SpaceMath.Degree ? SpaceMath.Scale(ax, SpaceMath.Sin(m.H)) + SpaceMath.Scale(ay, SpaceMath.Cos(m.H)) : 0;
                t = new Thrust(main, ax - SpaceMath.Scale(main, SpaceMath.Sin(m.H)), ay - SpaceMath.Scale(main, SpaceMath.Cos(m.H)));
            }
            if (b.MainTicks < 10_000) b.MainTicks++;
            if (b.JetTicks < 10_000) b.JetTicks++;
            if (t.Main != 0) Pilot.Light(ref b.Main, ref b.MainTicks); else Pilot.Dark(ref b.Main, ref b.MainTicks);
            if (t.JetX != 0 || t.JetY != 0) Pilot.Light(ref b.Jets, ref b.JetTicks); else Pilot.Dark(ref b.Jets, ref b.JetTicks);
            Flight.Move(ref m, t, top);
            Flight.Swing(c, ref m, now.H);
            if (!look.Safe(m, n)) return null;
            frames.Add(new Frame(m, t)); burners.Add(b);
            was = now;
        }
        if (frames.Count == 0) return null;
        return new Plan
        {
            Frames = frames.ToArray(), Burners = burners.ToArray(), Start = _done, LastBurn = frames.FindLastIndex(f => f.T.Main != 0), Astern = p.Astern, Kind = PlanKind.Normal,
            GoalX = s.Order!.Points[^1].X, GoalY = s.Order.Points[^1].Y, FirstPoint = s.Order.Points.Length - 1, Passes = new[] { _done + frames.Count },
        };
    }
}
