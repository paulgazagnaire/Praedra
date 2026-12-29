using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>Line: side by side, bow to the enemy. Column: one behind the other. Wedge: one in front, the others behind it to both sides. rule: m7-space-battle §25.1</summary>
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
    private const int SwapRounds = 8;                            // so often at most every two ships look whether they had better swap their places
    private const int NearWeight = 100;                          // so much more a metre counts by which two ships come too near on the way than a metre that a ship has to fly
    private const int NearerPercent = 95;                        // a ship that lies near another one from the start is in its way only when it would come nearer still, to so much of that
    private const int FreeRounds = 6;                            // so often the whole formation moves away from rocks
    private const long InsideMm = 600_000;                       // the places stay so far inside the edge of the field
    private const int StrongPercent = 90;                        // who has so much of the most hull left may stand in front as well: the one that lies better there does
    private const int CarrierHangar = 12;                        // a ship with room for so many squadrons is there for them, not to stand in front
    private const int WingPermille = 707;                       // the wings of a wedge run back at 45 degrees
    private const long InPlaceMm = 250_000;                     // so near to their places they are together already
    private const int SlantPercent = 120;                       // on the way to its place each ship flies at least so much ahead for what it goes to the side,
    private const long LeastAheadMm = 500_000;                  // and at least so far
    private const int LastPercent = 60;                         // when they would be together only after so much of the way, each flies straight to its last place
    private const int TurnPercent = 70, FullPercent = 95;       // how much of its turn a ship loses before it is under way; the pace of the ship that has the longest way
    private const int LeastPacePercent = 20;                     // of its top speed: nobody just lies there

    private const int HeldPercent = 80, GuardPercent = 50, HeldSteps = 16;         // a big ship sent to the place that has to be held is ordered no further from its middle than so much of its reach: a wreck, or a friend, may push it outwards a little; so finely the click moves there

    private sealed record One(int Id, SpaceClass Class, Motion M, int EngineHits, long Hull) { public long Top => Flight.TopSpeed(Class, EngineHits) / 1000; }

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

    /// <summary>
    /// Moves that several ships get with one click, each to a place of its own and as fast as it can: they set out one after the other, so that nobody shuts another one in. Orders of other kinds
    /// come back as they were. rule: m7-space-battle §25.7
    /// </summary>
    public static ImmutableArray<SpaceOrder> InTurn(SpaceView view, IReadOnlyList<SpaceOrder> orders)
    {
        var moves = orders.Where(o => o is { Kind: SpaceOrderKind.Move, Leader: < 0 } && !o.Points.IsDefaultOrEmpty && view.Ship(o.Ship) is { } s && s.Side == view.Side && s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut).ToList();
        if (moves.Count < 2) return orders.ToImmutableArray();
        var all = moves.Select(o => view.Ship(o.Ship)!).Select(s => new One(s.Id, s.Class, s.Motion, s.Systems[(int)SpaceSystem.Engines], s.Hull)).ToList();
        var turns = Turns(all, moves.Select(o => o.Points[0]).ToArray(), view.Data.Params);
        return orders.Select(o => moves.IndexOf(o) is >= 0 and var i ? o with { Turn = turns[i] } : o).ToImmutableArray();
    }

    /// <summary>
    /// The places of one ordinary click for several ships. Each keeps its place to the others, unless the click is on the place that the battle is about: then they move together, and as far as it
    /// takes towards the middle of that place, until every big ship comes to rest inside it. Whoever guards the place does so only with a click on its inner half (GuardPercent): nearer to the rim he wants to stand before it. rule: m7-space-battle §25.7, §31.9
    /// </summary>
    /// <param name="from">where each of them is now, or the end of the way it has already, millimetres</param>
    /// <param name="at">where the click was</param>
    public static ImmutableArray<(long X, long Y)> Around(SpaceView view, IReadOnlyList<int> ships, IReadOnlyList<(long X, long Y)> from, (long X, long Y) at)
    {
        if (from.Count == 0) return ImmutableArray<(long X, long Y)>.Empty;
        long mx = from.Sum(p => p.X) / from.Count, my = from.Sum(p => p.Y) / from.Count;
        var off = from.Select(p => (X: p.X - mx, Y: p.Y - my)).ToArray();
        if (view.Scene.Task is { Kind: SpaceTaskKind.Hold, Place: { } place } task && SpaceMath.Length(at.X - place.X, at.Y - place.Y) <= (task.Side == view.Side ? place.ReachMm * GuardPercent / 100 : place.ReachMm))
        {
            var big = Enumerable.Range(0, off.Length).Where(i => view.Ship(ships[i]) is { } s && !s.Class.Small).ToArray();
            long most = place.ReachMm * HeldPercent / 100, far = big.Length == 0 ? 0 : big.Max(i => SpaceMath.Length(off[i].X, off[i].Y));
            if (far > most) off = off.Select(o => (o.X * most / far, o.Y * most / far)).ToArray();
            var click = at;
            for (int k = 1; k <= HeldSteps && big.Any(i => SpaceMath.Length(at.X + off[i].X - place.X, at.Y + off[i].Y - place.Y) > most); k++)
                at = (click.X + (place.X - click.X) * k / HeldSteps, click.Y + (place.Y - click.Y) * k / HeldSteps);
        }
        return off.Select(o => (at.X + o.X, at.Y + o.Y)).ToImmutableArray();
    }

    private static ImmutableArray<SpaceOrder> Orders(SpaceView view, IEnumerable<int> ships, FormationKind kind, long x, long y, int? facing, Func<SpaceClass, Motion, (long X, long Y), (long X, long Y)> free)
    {
        // only ships of the side that can fly
        var all = ships.Distinct().Select(view.Ship).Where(s => s != null && s.Side == view.Side && s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut)
            .Select(s => new One(s!.Id, s.Class, s.Motion, s.Systems[(int)SpaceSystem.Engines], s.Hull)).OrderBy(s => s.Id).ToList();
        if (all.Count == 0) return ImmutableArray<SpaceOrder>.Empty;
        int to = facing ?? Facing(view, all, x, y);
        // the biggest first: it leads, wherever its place is; of several as big, the one that is furthest ahead now
        all = all.OrderByDescending(s => s.Class.LengthMm).ThenByDescending(s => Ahead(s, to)).ThenBy(s => s.Id).ToList();
        var slots = Slots(all, kind, to, view.Data.Params.ClearSpaceM * 1000L);
        long ax = SpaceMath.Sin(to), ay = SpaceMath.Cos(to); // ahead; to the right is (ay, -ax)
        var places = Free(all, slots.Select(s => (X: x + SpaceMath.Scale(s.Ahead, ax) + SpaceMath.Scale(s.Right, ay), Y: y + SpaceMath.Scale(s.Ahead, ay) - SpaceMath.Scale(s.Right, ax))).ToArray(), view.Scene.RadiusMm - InsideMm, free);
        if (all.Count == 1) return ImmutableArray.Create(SpaceOrder.Move(all[0].Id, places[0]) with { Facing = to });
        int pace = (int)(all.Min(s => s.Top) * view.Data.Params.FormationPacePercent / 100), leader = all[0].Id;
        var join = Join(all, places);
        if (join == null) return all.Select((s, i) => SpaceOrder.Move(s.Id, places[i]) with { Facing = to, Leader = leader, Pace = pace }).ToImmutableArray();
        for (int i = 0; i < join.Length; i++) join[i] = free(all[i].Class, all[i].M, join[i]);
        bool last = join.SequenceEqual(places);
        // straight to the last place each flies as fast as it can: then those in front are out of the way before the others come
        var paces = last ? all.Select(s => (int)s.Top).ToArray() : Paces(all, join);
        var turns = Turns(all, join, view.Data.Params);
        return all.Select((s, i) => (last ? SpaceOrder.Move(s.Id, places[i]) : SpaceOrder.Move(s.Id, join[i], places[i])) with { Pace = pace, JoinPace = paces[i], Facing = to, Leader = leader, Turn = turns[i] }).ToImmutableArray();
    }

    /// <summary>
    /// Places without a rock. When one of them has to move for that, the whole formation moves with it, a few times over: otherwise two would end up side by side. Taken is where the one that has to
    /// leave its place in the formation the furthest does so the least. rule: m7-space-battle §25.1
    /// </summary>
    private static (long X, long Y)[] Free(List<One> all, (long X, long Y)[] places, long most, Func<SpaceClass, Motion, (long X, long Y), (long X, long Y)> free)
    {
        var (best, least) = (places, long.MaxValue);
        for (int k = 0; k < FreeRounds; k++)
        {
            places = Inside(places, most);
            var to = places.Select((p, i) => free(all[i].Class, all[i].M, p)).ToArray();
            var (dx, dy) = to.Select((p, i) => (X: p.X - places[i].X, Y: p.Y - places[i].Y)).MaxBy(d => SpaceMath.Length(d.X, d.Y));
            long far = SpaceMath.Length(dx, dy);
            if (far < least) (best, least) = (to, far);
            if (far == 0) break;
            places = places.Select(p => (p.X + dx, p.Y + dy)).ToArray();
        }
        return best;
    }

    /// <summary>A formation that would reach over the edge of the field moves inwards as a whole: otherwise its last ships would all get the same place there. rule: m7-space-battle §25.1</summary>
    private static (long X, long Y)[] Inside((long X, long Y)[] places, long most)
    {
        for (int k = 0; k < places.Length; k++)
        {
            var (fx, fy) = places.MaxBy(p => SpaceMath.Length(p.X, p.Y));
            long far = SpaceMath.Length(fx, fy);
            if (far <= most) break;
            long dx = fx - fx * most / far, dy = fy - fy * most / far;
            for (int i = 0; i < places.Length; i++) places[i] = (places[i].X - dx, places[i].Y - dy);
        }
        return places;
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
    /// The place of each ship, to the right and ahead of where the click was: the one that lies best to where it is now. The ships and the places are laid round their middles, and any two ships swap
    /// their places while that makes the sum of the squared distances smaller; after each swap the places are worked out again, because the room between two neighbours depends on who they are.
    /// Then nobody's way crosses another one's: of two ships that set out together none comes near the other. rule: m7-space-battle §25.2
    /// </summary>
    private static (long Right, long Ahead)[] Slots(List<One> all, FormationKind kind, int to, long clear)
    {
        long between = clear + SpareMm;
        int n = all.Count;
        var now = all.Select(s => (Right: SpaceMath.Scale(s.M.Xmm, SpaceMath.Cos(to)) - SpaceMath.Scale(s.M.Ymm, SpaceMath.Sin(to)), Ahead: Ahead(s, to))).ToArray();
        // who stands where to begin with: in a line from left to right, in a column and a wedge from the first to the last
        var first = Enumerable.Range(0, n).OrderBy(i => kind == FormationKind.Line ? now[i].Right : -now[i].Ahead).ThenBy(i => i).ToArray();
        // in a wedge those furthest to the right stand on the right wing, each wing from the first to the last
        int[] Wings(int[] first, bool leftFirst)
        {
            var across = first.Skip(1).OrderBy(i => leftFirst ? now[i].Right : -now[i].Right).ThenBy(i => i).ToList();
            var (one, other) = (across.Take(n / 2).OrderBy(i => Array.IndexOf(first, i)).ToList(), across.Skip(n / 2).OrderBy(i => Array.IndexOf(first, i)).ToList());
            return Enumerable.Range(0, n).Select(k => k == 0 ? first[0] : k % 2 == 1 ? one[k / 2] : other[k / 2 - 1]).ToArray();
        }
        // the place where the enemy is met first, the tip of a wedge and the middle of a line, is for the ship with the most hull left; one that is there for its squadrons stands there only when no
        // other big ship is with it. In a column anybody may be the first
        int front = kind == FormationKind.Line ? n / 2 : 0;
        var lead = Enumerable.Range(0, n).ToList();
        if (kind != FormationKind.Column)
        {
            if (all.Any(Leads)) lead.RemoveAll(i => !Leads(all[i]));
            long most = lead.Max(i => all[i].Hull);
            lead.RemoveAll(i => all[i].Hull * 100 < most * StrongPercent);
        }
        ((long Right, long Ahead)[] Slots, long Off) best = (Array.Empty<(long, long)>(), long.MaxValue);
        foreach (int strong in lead)
        {
            var others = first.Where(i => i != strong).ToArray();
            var row = others.Take(front).Append(strong).Concat(others.Skip(front)).ToArray();
            // a wedge with an even number of ships has one more on one of its wings: it tries both
            for (int side = 0; side < (kind == FormationKind.Wedge ? 2 : 1); side++)
            {
                var who = kind == FormationKind.Wedge ? Wings(row, side == 1) : row.ToArray();
                var slots = Stand(all, who, kind, side == 1, between);
                long off = Off(all, now, slots, clear);
                for (int round = 0, swaps = 1; round < SwapRounds && swaps > 0; round++)
                {
                    swaps = 0;
                    for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
                    {
                        if (i == front || j == front) continue;
                        (who[i], who[j]) = (who[j], who[i]);
                        var other = Stand(all, who, kind, side == 1, between);
                        long then = Off(all, now, other, clear);
                        if (then < off) { slots = other; off = then; swaps++; }
                        else (who[i], who[j]) = (who[j], who[i]);
                    }
                }
                if (off < best.Off) best = (slots, off);
            }
        }
        return best.Slots;

        static bool Leads(One s) => !s.Class.Small && s.Class.Hangar < CarrierHangar;
    }

    /// <summary>The places when the ships stand in this order: each can turn round in its own. rule: m7-space-battle §25.2</summary>
    private static (long Right, long Ahead)[] Stand(List<One> all, int[] who, FormationKind kind, bool leftFirst, long between)
    {
        var slots = new (long Right, long Ahead)[who.Length];
        long Gap(int i, int j) => between + (all[i].Class.LengthMm + all[j].Class.LengthMm) / 2;
        if (kind == FormationKind.Wedge)
        {
            // the first is the tip, the others stand by turns on the one wing and the other
            for (int k = 1; k < who.Length; k++)
            {
                int before = who[Math.Max(0, k - 2)];
                long step = Gap(before, who[k]) * WingPermille / 1000;
                slots[who[k]] = (slots[before].Right + (k % 2 == 1 == leftFirst ? -step : step), slots[before].Ahead - step);
            }
            return slots;
        }
        long at = 0;
        for (int k = 1; k < who.Length; k++)
        {
            at += Gap(who[k - 1], who[k]);
            slots[who[k]] = kind == FormationKind.Line ? (at, 0) : (0, -at);
        }
        if (kind == FormationKind.Line) for (int i = 0; i < slots.Length; i++) slots[i].Right -= at / 2;
        return slots;
    }

    /// <summary>
    /// How badly these places lie: the squared distances between where the ships are and their places, when the one middle lies on the other, square metres; and for any two of them, many times over, how
    /// much too near they come to one another when all fly there in the same time. rule: m7-space-battle §25.2
    /// </summary>
    private static long Off(List<One> all, (long Right, long Ahead)[] now, (long Right, long Ahead)[] slots, long clear)
    {
        long right = 0, ahead = 0, sum = 0;
        for (int i = 0; i < now.Length; i++) { right += now[i].Right - slots[i].Right; ahead += now[i].Ahead - slots[i].Ahead; }
        right /= now.Length; ahead /= now.Length;
        for (int i = 0; i < now.Length; i++)
        {
            long r = (now[i].Right - slots[i].Right - right) / 1000, a = (now[i].Ahead - slots[i].Ahead - ahead) / 1000;
            sum += r * r + a * a;
            for (int j = 0; j < i; j++)
            {
                // from the one to the other, metres: now, and how that changes on the way. Nearest where the way passes the first one
                long x = (now[j].Right - now[i].Right) / 1000, y = (now[j].Ahead - now[i].Ahead) / 1000;
                long dx = (slots[j].Right - slots[i].Right) / 1000 - x, dy = (slots[j].Ahead - slots[i].Ahead) / 1000 - y, whole = dx * dx + dy * dy, at = -(x * dx + y * dy);
                if (at <= 0 || whole == 0) continue; // they only part
                if (at >= whole) continue;           // they are nearest in their places
                long nx = x + dx * at / whole, ny = y + dy * at / whole, need = Math.Min((clear + (all[i].Class.LengthMm + all[j].Class.LengthMm) / 2) / 1000, SpaceMath.Length(x, y));
                if (nx * nx + ny * ny >= need * need) continue;
                long lacks = need - SpaceMath.Length(nx, ny);
                sum += NearWeight * lacks * lacks;
            }
        }
        return sum;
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

    /// <summary>
    /// Who sets out first, 1, 2, 3 ...: always the one whose way the fewest of those still waiting lie in, and whose place lies in the way of the fewest of them. rule: m7-space-battle §25.3
    /// </summary>
    private static int[] Turns(List<One> all, (long X, long Y)[] to, SpaceParams p)
    {
        int n = all.Count;
        var turns = new int[n];
        var lost = new int[n, n]; // when i goes before j: j still lies in the way of i, and i lies in its place in the way of j
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) if (i != j) lost[i, j] = (Shuts(i, j, (all[j].M.Xmm, all[j].M.Ymm)) ? 1 : 0) + (Shuts(j, i, to[i]) ? 1 : 0);
        for (int turn = 1; turn <= n; turn++)
        {
            var waiting = Enumerable.Range(0, n).Where(i => turns[i] == 0).ToArray();
            turns[waiting.MinBy(i => waiting.Sum(j => lost[i, j]))] = turn;
        }
        return turns;

        // the other one lies at this place, and this ship comes too near to it on its way, nearer than it is now
        bool Shuts(int i, int other, (long X, long Y) at)
        {
            long x = (all[i].M.Xmm - at.X) / 1000, y = (all[i].M.Ymm - at.Y) / 1000;
            return Least(x, y, (to[i].X - at.X) / 1000, (to[i].Y - at.Y) / 1000) * 1000 < Math.Min(p.ClearMm(all[i].Class, all[other].Class) + SpareMm, SpaceMath.Length(x, y) * NearerPercent * 10);
        }
    }

    /// <summary>How near something comes that goes straight from (x, y) to (tx, ty).</summary>
    private static long Least(long x, long y, long tx, long ty)
    {
        long dx = tx - x, dy = ty - y, whole = dx * dx + dy * dy, at = whole == 0 ? 0 : Math.Clamp(-(x * dx + y * dy), 0, whole);
        return SpaceMath.Length(x + (whole == 0 ? 0 : dx * at / whole), y + (whole == 0 ? 0 : dy * at / whole));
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

    /// <summary>
    /// The seen enemy whose guns would hurt this ship where it is to come together with the others, as things stand: of several the one that has it the deepest in its reach; -1 for none, and for
    /// ships that are together already. rule: m7-space-battle §25.7
    /// </summary>
    private int FormsUnder(SpaceShip s, SpaceOrder o)
    {
        if (o is not { Kind: SpaceOrderKind.Move, Leader: >= 0, JoinPace: > 0 }) return -1;
        var (x, y) = o.Points[0];
        int nose = FacingAt(o, 0) ?? s.M.H;
        var there = new Motion { X = x * 1000, Y = y * 1000, H = nose };
        int by = -1;
        long deepest = 0;
        foreach (var e in _ships) // by id
        {
            if (e.Side == s.Side || !Seen(s.Side, e)) continue;
            long deep = HurtsFrom(e, s) - Gap(e.Class, e.M, s.Class, there);
            if (deep > deepest && Routes.Clear(e.M.Xmm, e.M.Ymm, x, y, Scene.RockCircles)) (by, deepest) = (e.Id, deep);
        }
        return by;
    }

    /// <summary>No faster than its order allows on this stretch. rule: m7-space-battle §25.3</summary>
    private static SpaceClass? AtPace(SpaceShip s, SpaceOrder o, int leg)
    {
        int catches = o == s.Order ? s.Catches : 0;
        long pace = catches > 0 ? 0 : leg == 0 && o.JoinPace > 0 ? o.JoinPace : catches < 0 ? o.Pace * AheadPercent[-catches - 1] / 100 : o.Pace;
        if (o == s.Order && o.Leader >= 0 && leg > 0 && catches == 0 && !s.Together) pace = pace * ComePercent / 100;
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
            // it is in its last place already: it does not leave it again to turn as the leader does
            if (s.Beside == null && LeftOf(s, o) <= OffMm && s.M.Speed == 0) continue;
            if (Copy(s, g, dx, dy) is not { } plan) { if (o.Points.Length > 1 || o.JoinPace == 0) ComeUp(s, o, g.M.Xmm + dx, g.M.Ymm + dy); continue; }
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
