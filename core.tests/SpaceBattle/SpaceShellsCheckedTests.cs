using System.Text;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>
/// The shells of whole battles, reckoned a second time by somebody who has read the rule and not the code (tactical/80-real-shells.md, 3 to 5): a shell flies straight on from where it left the barrel, a hull is a box of its
/// length and width as it lies, and the first thing on the way is struck, whoever that is. In doubles, with the places that the ships had after each tick. rule: m7-space-battle §12.15, §11.9 (order 162)
/// </summary>
public class SpaceShellsCheckedTests(ITestOutputHelper output)
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data);

    /// <summary>Where a unit lay after a tick, metres and radians, the heading from north to the right.</summary>
    private readonly record struct Lies(bool Out, double X, double Y, double Turned);
    private readonly record struct Hull(double HalfLong, double HalfWide);
    private sealed record Shell(TurnFired Turn, int K, double X, double Y, double VX, double VY, int Last, HashSet<int> Passed, HashSet<int> Perhaps, HashSet<int> OnLine, HashSet<int> OnBarrel, HashSet<int> Out);

    private sealed class Count
    {
        public int Shells, Struck, Rocks, Away, Own, Others, Uncertain;
        public readonly List<string> Wrong = new();
        public readonly SortedDictionary<string, int> Why = new(StringComparer.Ordinal);
    }

    /// <summary>The part of the way, 0 to 1, at which a point that moves from a to b, as seen from the middle of the box, comes into it; null = it passes.</summary>
    private static double? Enters(double ax, double ay, double bx, double by, double turned, double halfLong, double halfWide)
    {
        if (halfLong <= 0 || halfWide <= 0) return null;
        double s = Math.Sin(turned), c = Math.Cos(turned), into = 0, outOf = 1;
        foreach (var (from, to, half) in new[] { (ax * s + ay * c, bx * s + by * c, halfLong), (ax * c - ay * s, bx * c - by * s, halfWide) })
        {
            double way = to - from;
            if (Math.Abs(way) < 1e-9) { if (Math.Abs(from) > half) return null; continue; }
            double p = (-half - from) / way, q = (half - from) / way;
            into = Math.Max(into, Math.Min(p, q)); outOf = Math.Min(outOf, Math.Max(p, q));
        }
        return into <= outOf ? into : null;
    }

    /// <summary>Two boxes lie over one another when no line along a side of either parts them.</summary>
    private static bool Over(in Lies a, in Hull p, in Lies b, in Hull q, double air)
    {
        foreach (double h in new[] { a.Turned, a.Turned + Math.PI / 2, b.Turned, b.Turned + Math.PI / 2 })
        {
            double nx = Math.Sin(h), ny = Math.Cos(h), apart = Math.Abs((b.X - a.X) * nx + (b.Y - a.Y) * ny);
            double Reach(double turned, in Hull o) => o.HalfLong * Math.Abs(Math.Cos(turned - h)) + o.HalfWide * Math.Abs(Math.Sin(turned - h));
            if (apart > Reach(a.Turned, p) + Reach(b.Turned, q) + air) return false;
        }
        return true;
    }

    private static Count Fought(SB b, ISpaceCommander[] led, int most = int.MaxValue)
    {
        var units = b.Ships.Concat(b.Fighters).OrderBy(u => u.Id).ToArray();
        var hulls = units.Select(u => new Hull(u.Class.LengthMm / 2000.0, u.Class.WidthMm / 2000.0)).ToArray();
        Lies[] Now() => units.Select(u => new Lies(u.Out, u.M.X / 1e6, u.M.Y / 1e6, u.M.H * 2 * Math.PI / SpaceMath.Turn)).ToArray();
        var count = new Count(); var flying = new List<Shell>(); var was = Now();
        while (b.Result == null && b.Tick < most)
        {
            b.Step();
            var now = Now(); int tick = b.Tick;
            var strikes = new Dictionary<(int, int), (int Unit, bool Rock, ShellStrike At)>();
            foreach (var e in b.DrainEvents())
                switch (e)
                {
                    case TurnFired { Ways.IsEmpty: false } f:
                        for (int k = 0; k < f.Ways.Length; k++)
                        {
                            var w = f.Ways[k];
                            // whoever lies over or under the shooter now is passed; where that is a matter of a metre either will do
                            var over = Enumerable.Range(0, units.Length).Where(i => i != f.Target && now[i].Out && (i == f.Ship || Over(now[f.Ship], hulls[f.Ship], now[i], hulls[i], 1))).ToHashSet();
                            var sure = over.Where(i => i == f.Ship || Over(now[f.Ship], hulls[f.Ship], now[i], hulls[i], -1)).ToHashSet();
                            flying.Add(new Shell(f, k, w.X / 1000.0, w.Y / 1000.0, w.VX / 1e6, w.VY / 1e6, w.Last, sure, over.Except(sure).ToHashSet(),
                                Enumerable.Range(0, units.Length).Where(i => i != f.Ship && now[i].Out && units[i].Side == units[f.Ship].Side && Enters(f.FromX / 1000.0 - now[i].X, f.FromY / 1000.0 - now[i].Y, f.ToX / 1000.0 - now[i].X, f.ToY / 1000.0 - now[i].Y, now[i].Turned, hulls[i].HalfLong, hulls[i].HalfWide) != null).ToHashSet(),
                                Enumerable.Range(0, units.Length).Where(i => i != f.Ship && now[i].Out && units[i].Side == units[f.Ship].Side && OnItsWay(i)).ToHashSet(),
                                Enumerable.Range(0, units.Length).Where(i => now[i].Out).ToHashSet()));
                            // the way that this very shell will fly, as far as its target, while the friend flies on as he does
                            bool OnItsWay(int i)
                            {
                                double vx = w.VX / 1e6, vy = w.VY / 1e6, one = Math.Sqrt(vx * vx + vy * vy), t = Math.Sqrt(Math.Pow((f.ToX - w.X) / 1000.0, 2) + Math.Pow((f.ToY - w.Y) / 1000.0, 2)) / one, mx = f.Gun == GunKind.Pulse ? 0 : units[i].M.VX / 1e6, my = f.Gun == GunKind.Pulse ? 0 : units[i].M.VY / 1e6;
                                return Enters(w.X / 1000.0 - now[i].X, w.Y / 1000.0 - now[i].Y, w.X / 1000.0 + vx * t - now[i].X - mx * t, w.Y / 1000.0 + vy * t - now[i].Y - my * t, now[i].Turned, hulls[i].HalfLong, hulls[i].HalfWide) != null;
                            }
                            count.Shells++;
                        }
                        break;
                    case TurnLanded { Strikes.IsEmpty: false } l:
                        foreach (var q in l.Strikes) strikes[(l.N, q.Shell)] = (l.Target, l.End == ShellEnd.Rock, q);
                        break;
                }
            var on = new List<Shell>();
            foreach (var s in flying)
            {
                bool pulse = s.Turn.Gun == GunKind.Pulse;
                int n = pulse ? 1 : tick - s.Turn.FromTick;
                if (n == 0) { on.Add(s); if (strikes.ContainsKey((s.Turn.N, s.K))) count.Wrong.Add($"t{tick} turn {s.Turn.N}: strikes in the tick it is fired"); continue; }
                double ax = s.X + s.VX * (n - 1), ay = s.Y + s.VY * (n - 1), bx = s.X + s.VX * n, by = s.Y + s.VY * n, long_ = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                bool struck = strikes.Remove((s.Turn.N, s.K), out var said);
                double at = struck ? Math.Sqrt(Math.Pow(said.At.X / 1000.0 - ax, 2) + Math.Pow(said.At.Y / 1000.0 - ay, 2)) : long_; // so far it flew in this tick
                string who = $"t{tick} turn {s.Turn.N}.{s.K} of {units[s.Turn.Ship].Class.Name} {s.Turn.Ship} at {units[s.Turn.Target].Class.Name} {s.Turn.Target} ({s.Turn.Gun})";
                bool found = false;
                for (int i = 0; i < units.Length; i++)
                {
                    if (!was[i].Out && !now[i].Out) continue;
                    bool sure = was[i].Out && now[i].Out && !s.Perhaps.Contains(i); // who came or went in this very tick may count or not
                    bool fresh = !was[i].Out; // it has just come out: where it was before says nothing, its speed does
                    double dx = pulse ? 0 : fresh ? units[i].M.VX / 1e6 : now[i].X - was[i].X, dy = pulse ? 0 : fresh ? units[i].M.VY / 1e6 : now[i].Y - was[i].Y;
                    double turned = Math.Abs(Math.IEEERemainder(now[i].Turned - was[i].Turned, 2 * Math.PI)), room = 1 + turned * hulls[i].HalfLong; // it turns a little while the shell comes
                    double? In(double more) => Enters(ax - now[i].X + dx, ay - now[i].Y + dy, bx - now[i].X, by - now[i].Y, now[i].Turned, hulls[i].HalfLong + more, hulls[i].HalfWide + more);
                    if (struck && !said.Rock && said.Unit == i)
                    {
                        found = true;
                        if (s.Passed.Contains(i)) count.Wrong.Add($"{who}: strikes {units[i].Class.Name} {i}, which it flew over");
                        else if (In(room) is not { } p || p * long_ > at + 2 * room + 1) count.Wrong.Add($"{who}: strikes {units[i].Class.Name} {i} at {at:F0} m of {long_:F0}, and does not touch it there ({In(room) * long_:F0})");
                        continue;
                    }
                    if (s.Passed.Contains(i)) continue;
                    if (In(-room) is { } q && q * long_ < at - 2 * room - 1)
                        if (sure) count.Wrong.Add($"{who}: goes through {units[i].Class.Name} {i} at {q * long_:F0} m, and {(struck ? said.Rock ? "strikes a rock" : $"strikes {units[said.Unit].Class.Name} {said.Unit}" : "flies on")} at {at:F0} of {long_:F0}"); else count.Uncertain++;
                }
                if (struck)
                {
                    if (said.Rock) count.Rocks++;
                    else
                    {
                        if (!found) count.Wrong.Add($"{who}: strikes {said.Unit}, which is not on the field");
                        count.Struck++; if (said.Unit != s.Turn.Target) count.Others++; if (units[said.Unit].Side == units[s.Turn.Ship].Side)
                        {
                            count.Own++;
                            double flown = pulse ? at : long_ * (n - 1) + at, aim = Math.Sqrt(Math.Pow(s.Turn.ToX / 1000.0 - s.X, 2) + Math.Pow(s.Turn.ToY / 1000.0 - s.Y, 2));
                            string why = $"{(units[said.Unit].Squadron != null ? "squadron" : units[said.Unit].Class.Small ? "small ship" : "big ship")}, {s.Turn.Gun}: {(!s.Out.Contains(said.Unit) ? "took off after the shot" : s.OnLine.Contains(said.Unit) ? "stood in the line when it was fired" : s.OnBarrel.Contains(said.Unit) ? "stood where the BARREL pointed" : flown > aim + 100 ? "behind the target" : "flew into it")}";
                            count.Why[why] = count.Why.GetValueOrDefault(why) + 1;
                        }
                    }
                    double side = Math.Abs((said.At.X / 1000.0 - ax) * s.VY - (said.At.Y / 1000.0 - ay) * s.VX) / Math.Max(1e-9, Math.Sqrt(s.VX * s.VX + s.VY * s.VY));
                    if (side > 1) count.Wrong.Add($"{who}: strikes {side:F1} m beside its way");
                }
                else if (tick < s.Last) on.Add(s); else count.Away++;
            }
            foreach (var x in strikes) count.Wrong.Add($"t{tick}: shell {x.Key} strikes and was not in the air");
            (flying, was) = (on, now);
            for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
        }
        return count;
    }

    [Theory]
    [InlineData("what-the-hand-left")]
    [InlineData("among-the-dead")]
    [InlineData("five-wasps")]
    [InlineData("the-canyon")]
    public void EveryShellStrikesTheFirstThingOnItsWay(string id)
    {
        var f = SpaceFight.Load(Design, id); var scene = f.Scene(Design, Real, 1); var b = SB.Create(scene, Real, 1, false, true);
        var led = new ISpaceCommander[2]; led[f.Side] = new SimpleEnemy(f.Side); led[1 - f.Side] = SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, 1);
        var c = Fought(b, led);
        var say = new StringBuilder($"{id}: {c.Shells} shells, {c.Struck} on hulls ({c.Others} not the one they were meant for, {c.Own} friends), {c.Rocks} on rocks, {c.Away} away; {c.Uncertain} uncertain; {c.Wrong.Count} wrong\n");
        foreach (string w in c.Wrong.Take(12)) say.AppendLine("  " + w);
        output.WriteLine(say.ToString());
        Assert.True(c.Shells > 300, say.ToString());
        Assert.True(c.Wrong.Count == 0, say.ToString());
    }

    [Fact]
    public void ZzCount()
    {
        if (Environment.GetEnvironmentVariable("OUT") is not { } path) return;
        var fights = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray(); int starts = int.Parse(Environment.GetEnvironmentVariable("STARTS") ?? "2");
        var got = new Count[fights.Length * starts];
        Parallel.For(0, got.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, k =>
        {
            var f = fights[k / starts]; ulong seed = (ulong)(k % starts) + 1; var scene = f.Scene(Design, Real, seed); var b = SB.Create(scene, Real, seed, false, true);
            var led = new ISpaceCommander[2]; led[f.Side] = new SimpleEnemy(f.Side); led[1 - f.Side] = SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, seed);
            got[k] = Fought(b, led);
        });
        var say = new StringBuilder(); var all = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < fights.Length; i++)
        {
            var mine = got.Skip(i * starts).Take(starts).ToArray();
            say.AppendLine($"{fights[i].Id,-24} shells {mine.Sum(c => c.Shells),6} struck {mine.Sum(c => c.Struck),6} others {mine.Sum(c => c.Others),5} own {mine.Sum(c => c.Own),4} = {mine.Sum(c => c.Own) * 100.0 / Math.Max(1, mine.Sum(c => c.Struck)):F1} of 100, wrong {mine.Sum(c => c.Wrong.Count)}");
            foreach (var c in mine) { foreach (var (w, n) in c.Why) all[w] = all.GetValueOrDefault(w) + n; foreach (string w in c.Wrong.Take(3)) say.AppendLine("   " + w); }
        }
        say.AppendLine($"all: shells {got.Sum(c => c.Shells)} struck {got.Sum(c => c.Struck)} own {got.Sum(c => c.Own)} wrong {got.Sum(c => c.Wrong.Count)}");
        foreach (var (w, n) in all.OrderByDescending(x => x.Value)) say.AppendLine($"  {n,5} {w}");
        File.WriteAllText(path, say.ToString());
    }
}
