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

    /// <summary>
    /// A field holds this ship at the edge: on along it, before it comes to rest. One that is still on its way there under a field turns in before it arrives, or it would lie at the edge for the whole turn. A Hold
    /// beam is another thing: that one drags it. The same for one whose drive is still hot, until it is gone: whoever lies still is struck by every shell. rule: m7-space-battle §21.7, m7-pursuit §C12
    /// </summary>
    private void RunsOn(SpaceShip s)
    {
        if (s.Caught || Tick % ThinkTicks != 0 || s.Search != null || s.YieldsTo >= 0) return;
        bool there = s.JumpHeld == JumpHold.Field || s.HotRun;
        bool stuck = there && (s.Plan is { } plan ? plan.Kind == PlanKind.LastWay && s.M.Speed == 0 || LiesIn(plan) : s.RetryAt >= 0);
        if (stuck ? Tick % RunStuckTicks != 0 : there ? s.Plan != null && Left(s.Plan) > s.Class.BurnTicks + RunsOnTicks : s.Plan == null || Left(s.Plan) > s.Class.BurnTicks + s.Class.QuarterTicks || !BowOut(s.Plan.Frames[^1].M)) return;
        long radius = Scene.RadiusMm - EdgeRestMm, top = Math.Max(1000, Flight.TopSpeed(s.Class, s.EngineHits));
        int at = SpaceMath.Direction(s.M.Xmm, s.M.Ymm), step = (int)(RunMm * SpaceMath.Turn / (radius * 710 / 113)); // 2 pi = 710 / 113
        var guns = _ships.Where(x => x.Side != s.Side && Seen(s.Side, x)).Select(x => (x.M, Reach: (long)HurtsFrom(x, s))).Where(g => g.Reach > 0).ToArray();
        var rests = _ships.Where(f => f != s && f.Side == s.Side && !f.Gone && f.Order is null or { Goes: true }).Select(f => (At: f.Order is { } go ? go.Points[^1] : (X: f.M.Xmm, Y: f.M.Ymm), Room: Clear(s, f) * EdgeRoomPercent / 100)).ToList();
        int nose = SpaceMath.Delta(at, s.M.H) >= 0 ? 1 : -1, counts = s.JumpAt; bool on = s.HotRun; // which way round it looks now
        var was = s.Order!.Points[^1];
        (long X, long Y)? best = null;
        long least = long.MaxValue;
        foreach (int round in new[] { nose, -nose })
        {
            long danger = Danger(round) + (round == nose || !there ? 0 : TurnsBackMm);
            foreach (int percent in RunPercents)
            {
                var p = Place(round * (long)step * percent / 100);
                if (stuck && SpaceMath.Length(p.X - was.X, p.Y - was.Y) < RunMm / 4 || rests.Any(r => SpaceMath.Length(p.X - r.At.X, p.Y - r.At.Y) < r.Room) || _planner.ShortestWay(s.Class, s.M, p) is not { } route) continue;
                long x = s.M.Xmm, y = s.M.Ymm, length = -SpaceMath.Length(p.X - x, p.Y - y); // only what it is longer than the straight one
                for (int i = 0; i < route.X.Length; i++) { length += SpaceMath.Length(route.X[i] - x, route.Y[i] - y); (x, y) = (route.X[i], route.Y[i]); }
                long costs = danger + length + (percent == 100 ? 0 : OddRunMm) + top / 1000 * s.Class.QuarterTicks * Math.Abs(SpaceMath.Delta(s.M.H, SpaceMath.Direction(route.X[0] - s.M.Xmm, route.Y[0] - s.M.Ymm))) / SpaceMath.QuarterTurn;
                if (costs < least) (least, best) = (costs, p);
            }
        }
        Begins(s, SpaceOrder.Retreat(s.Id) with { Points = [best ?? _planner.Reachable(s.Class, Place(nose * (long)step), s.M)] });
        s.HotRun = on; s.JumpAt = counts; // its count stands still and goes on where it was. rule: m7-space-battle §21.1
        MakePlan(s, PlanReason.Onward);

        int Left(Plan p) => p.Arrive - Tick;
        bool BowOut(in Motion m) => AtEdge(m) && Math.Abs(SpaceMath.Delta(SpaceMath.Direction(m.Xmm, m.Ymm), m.H)) < SpaceMath.Turn / 8; // it would come to rest looking out of the field
        bool LiesIn(Plan p) => s.M.Speed == 0 && Left(p) > RunStuckTicks && p.Frames[Tick - p.Start + RunStuckTicks].M is { Speed: 0 } then && then.H == s.M.H; // one that turns on the spot is on its way
        (long X, long Y) Place(long off) { int to = SpaceMath.Wrap(at + off); return (SpaceMath.Scale(radius, SpaceMath.Sin(to)), SpaceMath.Scale(radius, SpaceMath.Cos(to))); }
        // how deep it would be among their guns that way round, all stretches together
        long Danger(int round)
        {
            long deep = 0;
            for (int k = 1; k <= RunLooks; k++) { var p = Place(round * (long)k * step); foreach (var (m, reach) in guns) deep += Math.Max(0, reach + RunSpareMm - SpaceMath.Length(m.Xmm - p.X, m.Ymm - p.Y)); }
            return deep;
        }
    }
}
