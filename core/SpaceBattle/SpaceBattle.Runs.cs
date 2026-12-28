namespace Praedra.Core.SpaceBattle;

// The Deep is shut: who wants to leave and has come to the edge does not lie there and wait to be shot. It flies on along the edge, away from the guns, and is still at the edge when the field is gone. rule: m7-space-battle §21.7
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §21.7
    private const long RunMm = 2_800_000;           // so far along the edge at a time: on a straight way of this length it never leaves the strip in which its drive counts, on the smallest field either
    private static readonly int[] RunPercents = [100, 50, 150]; // of that: a shorter and a longer stretch, where a stone or a friend lies at the end of the usual one
    private const int RunLooks = 4;                 // so many stretches ahead it looks who has it in reach there
    private const long RunSpareMm = 1_500_000;      // so much further than an enemy's guns reach today it counts as near them: that one flies too
    private const long TurnsBackMm = 8_000_000;     // the other way round must be so much better: a big one that turns back lies there for more than a minute
    private const long OddRunMm = 300_000;          // and a stretch of another length so much
    private const int RunsOnTicks = 40;             // so long before it would have to brake it looks for the next stretch
    private const int RunStuckTicks = 50;           // so often it asks whether its way gets it anywhere: one that waits for a friend, lies still in its plan or has only the last way left takes another stretch

    // turning in on the way to the edge. rule: m7-pursuit §C12
    private const int TurnsInFrom = 70 * SpaceMath.Degree; // so far or less from straight out it comes to the edge too steeply: a Mandate at full speed that has to turn further than that flies 300 m outwards meanwhile, as deep as the strip is
    private const int TurnsInPercent = 150;         // of the time one turn of it takes: after so long it stops turning in and flies straight to the edge, or among stones it would go round and round and never leave
    private const long DetourMm = 100_000;          // it turns in only where hardly a stone lies on its way

    /// <summary>
    /// A field holds this ship at the edge: on along it, before it comes to rest. One that is still on its way there under a field turns in before it arrives, or it would lie at the edge for the whole turn. A Hold
    /// beam is another thing: that one drags it. The same for one whose drive is still hot, until it is gone: whoever lies still is struck by every shell. rule: m7-space-battle §21.7, m7-pursuit §C12
    /// </summary>
    private void RunsOn(SpaceShip s)
    {
        if (s.Caught || Tick % ThinkTicks != 0 || s.Search != null || s.YieldsTo >= 0) return;
        bool there = s.JumpHeld == JumpHold.Field || s.HotRun;
        bool early = !there && Holder(s) != JumpHold.Field; // on its way, and only its hot drive holds it there: it has the time to turn in long before
        bool stuck = there && (s.Plan is { } plan ? plan.Kind == PlanKind.LastWay && s.M.Speed == 0 || LiesIn(plan) : s.RetryAt >= 0);
        int turn = s.Class.BurnTicks + s.Class.QuarterTicks; // so long it takes to slow down and turn once
        bool steep = early && s.Plan != null && ComesIn(s.Plan);
        // a small one flies along the edge now: when a stone sends it outwards again later, it has the time to turn in anew. rule: m7-pursuit §C12
        if (early && !steep && s.Class.Small && s.TurnsIn >= 0 && Math.Abs(SpaceMath.Delta(SpaceMath.Direction(s.M.Xmm, s.M.Ymm), s.M.H)) >= TurnsInFrom) s.TurnsIn = Tick;
        bool waits = stuck ? Tick % RunStuckTicks != 0
            : there ? s.Plan != null && Left(s.Plan) > s.Class.BurnTicks + RunsOnTicks
            : early ? !steep || s.TurnsIn >= 0 && Tick > s.TurnsIn + turn * TurnsInPercent / 100
            : s.Plan == null || Left(s.Plan) > turn || !BowOut(s.Plan.Frames[^1].M);
        if (waits) return;
        long radius = Scene.RadiusMm - EdgeRestMm, top = Math.Max(1000, Flight.TopSpeed(s.Class, s.EngineHits));
        int at = SpaceMath.Direction(s.M.Xmm, s.M.Ymm), step = (int)(RunMm * SpaceMath.Turn / (radius * 710 / 113)); // 2 pi = 710 / 113
        var guns = _ships.Where(x => x.Side != s.Side && Seen(s.Side, x)).Select(x => (x.M, Reach: (long)HurtsFrom(x, s))).Where(g => g.Reach > 0).ToArray();
        var rests = _ships.Where(f => f != s && f.Side == s.Side && !f.Gone && f.Order is null or { Goes: true }).Select(f => (At: f.Order is { } go ? go.Points[^1] : (X: f.M.Xmm, Y: f.M.Ymm), Room: Clear(s, f) * EdgeRoomPercent / 100)).ToList();
        int counts = s.JumpAt, since = early && s.TurnsIn < 0 ? Tick : s.TurnsIn; bool hot = s.HotRun;
        var was = s.Order!.Points[^1];
        bool turning = early && s.TurnsIn >= 0; // it has begun to turn in, and that is its way round now
        int nose = SpaceMath.Delta(at, turning ? SpaceMath.Direction(was.X, was.Y) : s.M.H) >= 0 ? 1 : -1; // which way round it looks now
        (long X, long Y)? best = null;
        long least = long.MaxValue;
        foreach (int round in new[] { nose, -nose })
        {
            if (turning && round != nose) continue; // it has begun to turn in: turning back among stones takes longer than straight on to the edge. rule: m7-pursuit §C12
            long danger = Danger(round) + (round == nose || !there && !turning ? 0 : TurnsBackMm);
            foreach (int percent in RunPercents)
            {
                long off = round * (long)step * percent / 100;
                var p = Place(off);
                if (stuck && SpaceMath.Length(p.X - was.X, p.Y - was.Y) < RunMm / 4 || rests.Any(r => SpaceMath.Length(p.X - r.At.X, p.Y - r.At.Y) < r.Room) || _planner.ShortestWay(s.Class, s.M, p) is not { } route) continue;
                long detour = Detour(route, s.M, p);
                if (early && (detour > DetourMm || TooLate(p))) continue; // straight to the edge it is sooner there
                // and from there on: a stretch that ends before a stone leads nowhere. rule: m7-pursuit §C12
                var on = s.M with { X = p.X * 1000, Y = p.Y * 1000, H = SpaceMath.Wrap(at + off + round * SpaceMath.QuarterTurn) };
                var beyond = Place(off + round * (long)step);
                long further = _planner.ShortestWay(s.Class, on, beyond) is { } next ? Detour(next, on, beyond) : RunMm;
                long turns = top / 1000 * s.Class.QuarterTicks * Math.Abs(SpaceMath.Delta(s.M.H, SpaceMath.Direction(route.X[0] - s.M.Xmm, route.Y[0] - s.M.Ymm))) / SpaceMath.QuarterTurn;
                long costs = danger + detour + further + turns + (percent == 100 ? 0 : OddRunMm);
                if (costs < least) (least, best) = (costs, p);
            }
        }
        if (early && best == null) return;
        Begins(s, SpaceOrder.Retreat(s.Id) with { Points = [best ?? _planner.Reachable(s.Class, Place(nose * (long)step), s.M)] });
        s.HotRun = hot; s.TurnsIn = since; s.JumpAt = counts; // its count stands still and goes on where it was. rule: m7-space-battle §21.1
        MakePlan(s, PlanReason.Onward);

        int Left(Plan p) => p.Arrive - Tick;
        // how much longer than the straight one this way is
        long Detour(Route r, in Motion from, (long X, long Y) to)
        {
            long x = from.Xmm, y = from.Ymm, length = -SpaceMath.Length(to.X - x, to.Y - y);
            for (int i = 0; i < r.X.Length; i++) { length += SpaceMath.Length(r.X[i] - x, r.Y[i] - y); (x, y) = (r.X[i], r.Y[i]); }
            return length;
        }
        bool BowOut(in Motion m) => AtEdge(m) && Math.Abs(SpaceMath.Delta(SpaceMath.Direction(m.Xmm, m.Ymm), m.H)) < SpaceMath.Turn / 8; // it would come to rest looking out of the field
        // within the time it takes to turn it comes into the strip in which its drive counts, too steeply to turn along the edge in there. It is the way in that counts, not how it would lie at the end
        bool ComesIn(Plan p)
        {
            for (int k = Math.Max(0, Tick - p.Start), end = Math.Min(p.Frames.Length, k + turn); k < end; k++)
                if (AtEdge(p.Frames[k].M)) { var m = p.Frames[k].M; return Math.Abs(SpaceMath.Delta(SpaceMath.Direction(m.Xmm, m.Ymm), m.H)) < TurnsInFrom; }
            return false;
        }
        // that way it would come into the strip only after its drive is cold, and be gone later than it said
        bool TooLate((long X, long Y) to)
        {
            long far = SpaceMath.Length(to.X - s.M.Xmm, to.Y - s.M.Ymm), strip = Scene.RadiusMm - Data.Params.EdgeM * 1000L, flies = far;
            while (flies > 0 && SpaceMath.Length(s.M.Xmm + (to.X - s.M.Xmm) * (flies / 1000) / Math.Max(1, far / 1000), s.M.Ymm + (to.Y - s.M.Ymm) * (flies / 1000) / Math.Max(1, far / 1000)) >= strip) flies -= LookEveryMm;
            long turns = s.Class.QuarterTicks * (long)Math.Abs(SpaceMath.Delta(s.M.H, SpaceMath.Direction(to.X - s.M.Xmm, to.Y - s.M.Ymm))) / SpaceMath.QuarterTurn;
            return Tick + turns + flies * 1000 / top > Scene.HotUntil(s.Id, s.Side, Data.Params);
        }
        bool LiesIn(Plan p) => s.M.Speed == 0 && Left(p) > RunStuckTicks && p.Frames[Tick - p.Start + RunStuckTicks].M is { Speed: 0 } then && then.H == s.M.H; // one that turns on the spot is on its way
        (long X, long Y) Place(long off) { int way = SpaceMath.Wrap(at + off); return (SpaceMath.Scale(radius, SpaceMath.Sin(way)), SpaceMath.Scale(radius, SpaceMath.Cos(way))); }
        // how deep it would be among their guns that way round, all stretches together
        long Danger(int round)
        {
            long deep = 0;
            for (int k = 1; k <= RunLooks; k++) { var p = Place(round * (long)k * step); foreach (var (m, reach) in guns) deep += Math.Max(0, reach + RunSpareMm - SpaceMath.Length(m.Xmm - p.X, m.Ymm - p.Y)); }
            return deep;
        }
    }
}
