using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;
using Praedra.Core.Battle;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The six-sided grid (Paul 2026-12-12: "Update with a six-sided grid"; the Admiral's hex rulings): distances, directions, the sight line and the
/// firing cones, checked against plain floating-point geometry. rule: m7-battle-tactical §2, §3, §6.2, §8.1
/// </summary>
public class HexGridTests
{
    // the centre of hex (q, r) on the screen plane, neighbours 1 apart, north = -y: x = 1.5 q / sqrt 3, y = r + q / 2 (sheet §18.5, scaled)
    private static (double X, double Y) Pos(Tile t) => (1.5 * t.X / Math.Sqrt(3), t.Y + t.X / 2.0);

    [Fact] // m7-battle-tactical T2b: six neighbours one step and one unit away, flat sides to 12 and 6 o'clock
    public void NeighboursAndDirections()
    {
        var o = new Tile(0, 0);
        var bearings = new List<double>();
        for (int d = 0; d < Dirs.Count; d++)
        {
            var n = o.Step(d);
            Assert.Equal(1, Field.Steps(o, n));
            Assert.Equal(1, Field.Dist2(o, n));
            Assert.Equal(d, Dirs.Of(o, n));
            Assert.Equal(Dirs.Opposite(d), Dirs.Of(n, o));
            var (x, y) = Pos(n);
            Assert.InRange(Math.Sqrt(x * x + y * y), 0.999, 1.001);
            bearings.Add((Math.Atan2(x, -y) * 180 / Math.PI + 360) % 360);
        }
        // N, NE, SE, S, SW, NW at 0, 60, 120, 180, 240, 300 degrees clockwise from north
        for (int d = 0; d < Dirs.Count; d++) Assert.InRange(bearings[d], d * 60 - 0.01, d * 60 + 0.01);
        // half rows: a N/S step changes South by 2, every other step by 1; Dirs.At inverts (column, South)
        for (int d = 0; d < Dirs.Count; d++) Assert.Equal(d is 0 or 3 ? 2 : 1, Math.Abs(o.Step(d).South));
        for (int q = -5; q <= 5; q++) for (int s = -9; s <= 9; s++) if (((s - q) & 1) == 0) Assert.Equal((q, s), (Dirs.At(q, s).X, Dirs.At(q, s).South));
        // across the way: Perp is 90 degrees clockwise of the facing, two steps long
        for (int d = 0; d < Dirs.Count; d++)
        {
            var p = Dirs.Perp(d);
            Assert.Equal(2, Field.Steps(o, p));
            Assert.Equal(0, Dirs.Dot2(Dirs.Vec(d), p));
            Assert.True(Dirs.Cross(Dirs.Vec(d), p) > 0);
        }
    }

    [Fact] // m7-battle-tactical T2c: steps are the hex distance; Dist2 is the true squared distance
    public void StepsAndDistances()
    {
        var o = new Tile(0, 0);
        for (int q = -8; q <= 8; q++)
            for (int r = -8; r <= 8; r++)
            {
                var t = new Tile(q, r);
                // the hex distance: the fewest neighbour steps (a breadth-first count)
                Assert.Equal(Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(q + r))), Field.Steps(o, t));
                var (x, y) = Pos(t);
                Assert.InRange(Field.Dist2(o, t), x * x + y * y - 1e-6, x * x + y * y + 1e-6);
            }
    }

    [Fact] // m7-battle-tactical T3b: turning takes ceil(ceil(50 / maneuver) x 4 / 3) ticks per 60 degrees, then the size percent
    public void TurnTimes()
    {
        var p = new TacticalParams();
        foreach (var (cls, expect) in new[] { ("Mandate", 67), ("Rake", 34), ("Wasp", 18), ("Writ", 23) })
            Assert.Equal(expect, TB.TurnTicksOf(TacticalData.Default.Class(cls), p));
        Assert.Equal(1, Dirs.TurnsBetween(0, 1));
        Assert.Equal(3, Dirs.TurnsBetween(0, 3));
        Assert.Equal(2, Dirs.TurnsBetween(1, 5));
        Assert.Equal(5, Dirs.TurnStep(0, 4)); // the short way round
    }

    [Fact] // m7-battle-tactical T19b: the integer sight line equals a dense floating-point walk along the centre line
    public void SightLineMatchesTheGeometry()
    {
        for (int q = -9; q <= 9; q++)
            for (int r = -9; r <= 9; r++)
            {
                var b = new Tile(q, r);
                if (Field.Steps(new Tile(0, 0), b) < 2 || Field.Steps(new Tile(0, 0), b) > 9) continue;
                var g = HexLine.Of(b);
                var inside = g.Inside.ToHashSet();
                var edgeHexes = g.Edges.SelectMany(e => new[] { e.Item1, e.Item2 }).ToHashSet();
                // every hex the line passes strictly through (sampled points well inside a hex) is in Inside
                var hit = new HashSet<Tile>();
                const int N = 4000;
                for (int i = 1; i < N; i++)
                {
                    double t = (double)i / N, fq = q * t, fr = r * t, fs = -fq - fr;
                    double rq = Math.Round(fq), rr = Math.Round(fr), rs = Math.Round(fs);
                    double dq = Math.Abs(rq - fq), dr = Math.Abs(rr - fr), ds = Math.Abs(rs - fs);
                    if (dq > dr && dq > ds) rq = -rr - rs; else if (dr > ds) rr = -rq - rs;
                    // skip points within a hair of a hex boundary (|cube difference| near 1)
                    double m = Math.Max(Math.Abs((fq - rq) - (fr - rr)), Math.Max(Math.Abs((fr - rr) - (fs - (-rq - rr))), Math.Abs((fs - (-rq - rr)) - (fq - rq))));
                    if (m > 0.999) continue;
                    var h = new Tile((int)rq, (int)rr);
                    if (h != new Tile(0, 0) && h != b) hit.Add(h);
                }
                Assert.True(hit.SetEquals(inside), $"offset {b}: sampled [{string.Join(",", hit.OrderBy(Field.Order))}] v [{string.Join(",", inside.OrderBy(Field.Order))}]");
                // an edge pair only where the line runs exactly along hex sides: (q - r), (r - s) or (s - q) is 0 for the direction
                if (g.Edges.Count > 0) Assert.True(q == r || 2 * r + q == 0 || 2 * q + r == 0, $"offset {b}: edges off an axis");
                Assert.Empty(edgeHexes.Intersect(inside));
                // the same line seen from the other end
                var back = HexLine.Of(new Tile(-q, -r));
                Assert.True(back.Inside.Select(o => o + b).ToHashSet().SetEquals(inside));
            }
    }

    [Fact] // m7-battle-tactical T25b: the four firing cones are 90 degrees on the true bearing, for every facing
    public void FiringConesOnTheTrueBearing()
    {
        for (int f = 0; f < Dirs.Count; f++)
            for (int q = -7; q <= 7; q++)
                for (int r = -7; r <= 7; r++)
                {
                    var off = new Tile(q, r);
                    var side = Dirs.SideOf(f, off);
                    if (q == 0 && r == 0) { Assert.Null(side); continue; }
                    var (x, y) = Pos(off);
                    double bearing = (Math.Atan2(x, -y) * 180 / Math.PI - 60 * f + 720) % 360;
                    Assert.True(Math.Abs(bearing % 90 - 45) > 1e-6, "no hex lies on a cone boundary");
                    var expect = bearing < 45 || bearing > 315 ? Arc.Fore : bearing < 135 ? Arc.Starboard : bearing < 225 ? Arc.Aft : Arc.Port;
                    Assert.Equal(expect, side);
                }
    }

    [Fact] // m7-battle-tactical T3c: the field is a disc in true distance
    public void FieldIsADisc()
    {
        var f = new Field(30, Array.Empty<(Tile, int)>());
        Assert.All(f.Tiles, t => Assert.True(Field.Dist2(new Tile(0, 0), t) <= 15 * 15));
        Assert.Equal(f.Tiles.Count, Field.DiscTiles(15).Count);
        Assert.Equal(f.Tiles.OrderBy(Field.Order), f.Tiles); // the field's tile list is in tile order
        Assert.All(f.Tiles.Where(f.IsEdge), t => Assert.Contains(Enumerable.Range(0, 6), d => !f.In(t.Step(d))));
    }
}
