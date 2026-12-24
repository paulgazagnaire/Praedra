using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>How plain a way is: how long against the straight line or the shortest way round the rocks, where the nose points in the end, which end goes first. rule: m7-space-battle §7.10</summary>
internal static class SpacePlain
{
    /// <summary>One way that was shown for one point.</summary>
    /// <param name="Percent">Length of the way: against the straight line when that is free, else against the shortest way round.</param>
    public readonly record struct Way(string Name, bool None, bool Straight, bool Ships, long Percent, int NoseOff, bool Astern, long LineM, int OffStern, int Ticks, int FirstLook, int Looks, string Note);

    public const int MostLooks = 30;

    /// <summary>The preview of a Move, asked for again until its search is over.</summary>
    public static (SpacePreview? P, int First, int Looks) Look(SB b, int ship, (long X, long Y) to, SpacePreview? before = null, int most = MostLooks)
    {
        var o = SpaceOrder.Move(ship, to);
        var p = before;
        int first = 0, k = 0;
        while (k < most)
        {
            p = b.Preview(o, p);
            k++;
            if (first == 0 && p?.Plan != null) first = k;
            if (p == null || !p.Searching) break;
        }
        return (p, first, k);
    }

    private static long Room(SpaceShip s) => s.Class.RockRoomMm;

    public static List<Circle> Rocks(SB b, SpaceShip s) => b.Scene.RockCircles.Select(c => c with { R = c.R + Room(s) }).ToList();

    /// <summary>The shortest way from here past the rocks, the direction of its last kilometre, and whether it is a straight line.</summary>
    public static (long Length, int Last, bool Straight) Shortest(SB b, SpaceShip s, long x, long y, long gx, long gy)
    {
        long lines = 0;
        var r = Routes.Find(x, y, gx, gy, Rocks(b, s), b.Scene.RadiusMm, 1, true, ref lines);
        if (r.Count == 0) return (0, 0, false);
        var way = r[0];
        return (Routes.Length(x, y, way), Routes.LastStretch(x, y, way), way.Last == 0);
    }

    public static Way Judge(SB b, int ship, (long X, long Y) to)
    {
        var s = b.Ships[ship];
        var (p, first, looks) = Look(b, ship, to);
        string at = $"{s.Class.Name} {s.M.Xmm / M},{s.M.Ymm / M} h {s.M.H / Deg} v {s.M.Speed / 1000} to {to.X / M},{to.Y / M}";
        if (p?.Plan is not { } plan) return new Way(s.Class.Name, true, false, false, 0, 0, false, 0, 0, 0, 0, looks, at + ": no way");
        long gx = plan.GoalX, gy = plan.GoalY, x = s.M.Xmm, y = s.M.Ymm, v = s.M.Speed, slide = Flight.Slide(s.Class, v);
        long sx = v == 0 ? x : x + s.M.VX * slide / v, sy = v == 0 ? y : y + s.M.VY * slide / v; // where it would come to rest if it braked now
        var from = Shortest(b, s, x, y, gx, gy);
        var stop = v == 0 ? from : Shortest(b, s, sx, sy, gx, gy);
        bool straight = from.Straight && stop.Straight;
        long line = Math.Max(1, Math.Max(from.Length, v == 0 ? 0 : slide + stop.Length));
        long way = 0; var a = s.M;
        foreach (var f in plan.Frames) { way += SpaceMath.Length(f.M.X - a.X, f.M.Y - a.Y) / 1000; a = f.M; }
        // bigger friends and enemies near the line now or while it is flown: another matter than the rocks
        bool ships = b.Ships.Any(o => o != s && !o.Gone && !(o.Side == s.Side && o.Class.LengthMm < s.Class.LengthMm && !o.EnginesOut) && Enumerable.Range(0, plan.Frames.Length / 10 + 1).Any(k => Close(o, k * 10, plan, x, y, gx, gy)));
        var own = plan.Pieces.IsEmpty ? null : plan.Pieces[^1].Route; // the way it took itself
        // the last stretch: its last leg, or its last kilometre when that is a bend
        int nose = Math.Min(NoseOff(own == null ? from.Last : Routes.LastStretch(x, y, own)), NoseOff(own == null ? stop.Last : Routes.LastStretch(sx, sy, own)));
        if (own is { Last: > 0 }) nose = Math.Min(nose, NoseOff(SpaceMath.Direction(own.X[^1] - own.X[^2], own.Y[^1] - own.Y[^2])));
        int NoseOff(int last) => Off(plan.Rest.H, plan.Astern ? SpaceMath.Wrap((long)last + SpaceMath.HalfTurn) : last) / Deg;
        int stern = SpaceMath.Wrap((long)s.M.H + SpaceMath.HalfTurn);
        long short1 = SpaceMath.Length(gx - x, gy - y), short2 = SpaceMath.Length(gx - sx, gy - sy);
        int off = Math.Min(Off(stern, SpaceMath.Direction(gx - x, gy - y)), Off(stern, SpaceMath.Direction(gx - sx, gy - sy))) / Deg;
        long percent = way * 100 / line;
        return new Way(s.Class.Name, false, straight, ships, percent, nose, plan.Astern, Math.Min(short1, short2) / M, off, plan.Arrive - plan.Start, first, looks,
            $"{at}: {(straight ? "straight" : "round")}{(ships ? " ships" : "")} {percent}% nose {nose} {(plan.Astern ? $"astern {Math.Min(short1, short2) / M} m, {off} off" : "")} {(plan.Arrive - plan.Start) / 10} s {plan.Kind}{(plan.Bold ? " bold" : "")} goal {gx / M},{gy / M} rest h {plan.Rest.H / Deg}");
    }

    private static bool Close(SpaceShip o, int k, Plan plan, long x, long y, long gx, long gy)
    {
        long ox = o.M.Xmm + o.M.VX * Math.Min(k, 300) / 1000, oy = o.M.Ymm + o.M.VY * Math.Min(k, 300) / 1000;
        if (o.CurrentPlan is { } p && k > 0) { var m = p.Frames[Math.Min(p.Frames.Length - 1, k)].M; (ox, oy) = (m.Xmm, m.Ymm); }
        return Routes.Near(x, y, gx, gy, ox, oy) < 1100 * M;
    }

    /// <summary>The marks of the order, counted.</summary>
    public static string Marks(IReadOnlyCollection<Way> all)
    {
        var ways = all.Where(w => !w.None).ToList();
        var line = ways.Where(w => w.Straight && !w.Ships && w.LineM >= 300).ToList();
        var round = ways.Where(w => !w.Straight && !w.Ships && w.LineM >= 300).ToList();
        var nose = ways.Where(w => w.LineM >= 300).ToList();
        var stern = ways.Where(w => w.Astern).ToList();
        string Share(int n, int of) => $"{n} of {of} ({(of == 0 ? 0 : n * 1000 / of) / 10.0:0.0}%)";
        return $"{all.Count} points, no way {all.Count - ways.Count}\n"
            + $"  straight free: over 110%: {Share(line.Count(w => w.Percent > 110), line.Count)}, worst {(line.Count == 0 ? 0 : line.Max(w => w.Percent))}%\n"
            + $"  rocks between: over 125%: {Share(round.Count(w => w.Percent > 125), round.Count)}, over 160%: {round.Count(w => w.Percent > 160)}, worst {(round.Count == 0 ? 0 : round.Max(w => w.Percent))}%\n"
            + $"  nose over 45 off the last stretch: {Share(nose.Count(w => w.NoseOff > 45), nose.Count)}\n"
            + $"  stern first: {stern.Count}, of them beyond 3 km or 45 degrees: {stern.Count(w => w.LineM > 3000 || w.OffStern > 45)}\n"
            + $"  first way at look 1/2/3-5/later: {ways.Count(w => w.FirstLook == 1)}/{ways.Count(w => w.FirstLook == 2)}/{ways.Count(w => w.FirstLook is > 2 and < 6)}/{ways.Count(w => w.FirstLook > 5)}; looks until done {ways.Average(w => w.Looks):0.0}\n"
            + $"  seconds on average {ways.Average(w => w.Ticks) / 10:0.0}";
    }

    // ---- the pointer sweeps

    /// <summary>One sweep: how often the way changed sides at one rock, for how many rocks, and jumps of the time without a change.</summary>
    public sealed class Sweep { public int Steps, Nothing, Changes, Rocks, Twice, Jumps; public List<string> Notes = new(); }

    public static Sweep Sweeping(SB b, int ship, (long X, long Y) a, (long X, long Y) z, int looks = 10)
    {
        var s = b.Ships[ship];
        var w = new Sweep();
        var rocks = b.Scene.RockCircles.ToList();
        var sides = new int[rocks.Count];
        long len = SpaceMath.Length(z.X - a.X, z.Y - a.Y);
        SpacePreview? before = null;
        Plan? last = null;
        for (long d = 0; d <= len; d += 50 * M)
        {
            var to = (a.X + (z.X - a.X) * d / len, a.Y + (z.Y - a.Y) * d / len);
            var (p, _, _) = Look(b, ship, to, before, looks);
            w.Steps++;
            if (p?.Plan is not { } plan) { w.Nothing++; before = p ?? before; continue; }
            before = p;
            if (last != null)
            {
                var turned = Enumerable.Range(0, rocks.Count).Where(i => Between(last, plan, s.M, rocks[i])).ToList();
                foreach (int i in turned) if (++sides[i] == 2) { w.Twice++; w.Notes.Add($"side of rock {rocks[i].X / M},{rocks[i].Y / M} changes twice, now at {to.Item1 / M},{to.Item2 / M}"); }
                if (turned.Count > 0) w.Changes++;
                int t0 = last.Arrive - last.Start, t1 = plan.Arrive - plan.Start;
                if (turned.Count == 0 && Math.Max(t0, t1) * 100L > Math.Min(t0, t1) * 130L && Math.Max(t0, t1) - Math.Min(t0, t1) > 30)
                {
                    w.Jumps++;
                    w.Notes.Add($"{s.Class.Name} from {s.M.Xmm / M},{s.M.Ymm / M} to {to.Item1 / M},{to.Item2 / M}: {t0 / 10} s {last.Kind}{(last.Astern ? " astern" : "")} -> {t1 / 10} s {plan.Kind}{(plan.Astern ? " astern" : "")}, its place moves {SpaceMath.Length(plan.GoalX - last.GoalX, plan.GoalY - last.GoalY) / M} m");
                }
            }
            last = plan;
        }
        w.Rocks = sides.Count(n => n > 0);
        return w;
    }

    /// <summary>The rock lies between the two ways: one passes it on the left, the other on the right.</summary>
    public static bool Between(Plan p, Plan q, in Motion from, Circle rock)
    {
        var line = new List<(long X, long Y)> { (from.Xmm, from.Ymm) };
        for (int k = 0; k < p.Frames.Length; k += 10) line.Add((p.Frames[k].M.Xmm, p.Frames[k].M.Ymm));
        line.Add((p.Rest.Xmm, p.Rest.Ymm));
        line.Add((q.Rest.Xmm, q.Rest.Ymm));
        for (int k = (q.Frames.Length - 1) / 10 * 10; k >= 0; k -= 10) line.Add((q.Frames[k].M.Xmm, q.Frames[k].M.Ymm));
        int winds = 0;
        for (int i = 0; i < line.Count; i++)
        {
            var (ax, ay) = line[i]; var (bx, by) = line[(i + 1) % line.Count];
            if (ay <= rock.Y == by <= rock.Y) continue;
            long side = (bx - ax) * (rock.Y - ay) - (by - ay) * (rock.X - ax);
            if (by > ay ? side > 0 : side < 0) winds += by > ay ? 1 : -1;
        }
        return winds != 0;
    }
}
