using System.Collections.Immutable;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Who sees whom, what each side may know, and that nobody uses more. rule: m7-space-battle §13, §16.7, §18</summary>
public class SpaceSightTests
{
    private static readonly SpaceData Real = SpaceData.Default;
    private static readonly SpaceData Quiet = With(p => p with { DamagePercent = 0 });
    private static ImmutableArray<SpaceShape> One(long xM, long yM, long rM) => ImmutableArray.Create(new SpaceShape(0, "", ImmutableArray.Create(new Circle(xM * M, yM * M, rM * M))));

    /// <summary>Inside a closed line: how often a line to the right of the point crosses it. Written apart from the rule.</summary>
    private static bool InPolygon(IReadOnlyList<(long X, long Y)> line, long x, long y)
    {
        bool inside = false;
        for (int i = 0, j = line.Count - 1; i < line.Count; j = i++)
        {
            var (a, b) = (line[i], line[j]);
            if (a.Y > y == b.Y > y) continue;
            decimal at = a.X + (decimal)(b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
            if (x < at) inside = !inside;
        }
        return inside;
    }

    private static double ToEdge(IReadOnlyList<(long X, long Y)> line, double x, double y)
    {
        double best = double.MaxValue;
        for (int i = 0, j = line.Count - 1; i < line.Count; j = i++)
        {
            double ax = line[j].X, ay = line[j].Y, dx = line[i].X - ax, dy = line[i].Y - ay, l = dx * dx + dy * dy, t = l == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1);
            best = Math.Min(best, Math.Sqrt(Math.Pow(ax + t * dx - x, 2) + Math.Pow(ay + t * dy - y, 2)));
        }
        return best;
    }

    // m7-space-battle T51: "seen" is "inside the drawn outline", for 2,000 random places of every class
    [Fact]
    public void SeenIsInsideTheOutline()
    {
        var sight = new Sight(First, Real.Params);
        var rng = new GameRng(51);
        int seen = 0, hidden = 0;
        for (int k = 0; k < 2000; k++)
            foreach (string name in Four)
            {
                var (ex, ey) = RandomPlace(rng);
                if (First.RockCircles.Any(q => SpaceMath.Length(q.X - ex, q.Y - ey) <= q.R)) continue; // no ship is ever in a rock
                var c = Real[name];
                var eye = sight.From(c, ex, ey);
                var line = sight.Outline(eye);
                var t = Real[Four[rng.NextInt(0, 3)]];
                int far = eye.RangeMm / 1000 + 300;
                var m = new Motion { X = (ex + rng.NextInt(-far, far) * M) * 1000, Y = (ey + rng.NextInt(-far, far) * M) * 1000, H = rng.NextInt(0, 359) * Deg };
                var points = Sight.HullPoints.Select(a => Sight.OnHull(t, m, a)).ToList();
                if (points.Any(p => ToEdge(line, p.X, p.Y) < 1000)) continue; // within a metre of the line the last digit decides
                bool any = points.Any(p => InPolygon(line, p.X, p.Y));
                Assert.Equal(any, sight.Sees(eye, t, m));
                Assert.Equal(InPolygon(line, points[2].X, points[2].Y), sight.Sees(eye, points[2].X, points[2].Y));
                if (any) seen++; else hidden++;
            }
        Assert.True(seen > 1000 && hidden > 1000, $"{seen} {hidden}");
    }

    // m7-space-battle T52
    [Fact]
    public void RocksAndCloudsCutTheOutline()
    {
        var c = Real["Mandate"]; // sees 3 km
        double Far(Sight s, Eye e, int degrees) => s.Outline(e).Where(p => Off(SpaceMath.Direction(p.X - e.X, p.Y - e.Y), degrees * Deg) < Deg / 2).Select(p => (double)SpaceMath.Length(p.X - e.X, p.Y - e.Y) / 1000).Average();
        var rock = new Sight(Open with { Rocks = One(0, 1500, 500) }, Real.Params);
        var eye = rock.From(c, 0, 0);
        Assert.InRange(Far(rock, eye, 0), 999, 1001); Assert.InRange(Far(rock, eye, 90), 2999, 3001);
        Assert.False(rock.Sees(eye, 0, 2200 * M)); Assert.True(rock.Sees(eye, 2200 * M, 0));

        var gas = new Sight(Open with { Gas = One(0, 1500, 900) }, Real.Params);
        eye = gas.From(c, 0, 0);
        Assert.InRange(Far(gas, eye, 0), 599, 601); Assert.InRange(Far(gas, eye, 90), 2999, 3001);
        Assert.False(gas.Sees(eye, 0, 1500 * M)); Assert.False(gas.Sees(eye, 0, 2700 * M)); // in the cloud, behind it

        eye = gas.From(c, 0, 1500 * M); // in the cloud: a quarter all round, and that far also inside the cloud
        Assert.All(gas.Outline(eye), p => Assert.InRange(SpaceMath.Length(p.X - eye.X, p.Y - eye.Y) / M, 749, 751));
        Assert.True(gas.Sees(eye, 700 * M, 1500 * M)); Assert.False(gas.Sees(eye, 800 * M, 1500 * M));
    }

    // m7-space-battle T53: who fires from gas is seen for 100 ticks after its last shot
    [Fact]
    public void FiringFromGasShowsTheShip()
    {
        // the Rake lies in a cloud, 2.7 km from the Mandate; the Wasp off to the side sees the Mandate for it
        var b = Fight(Quiet, 1, Open with { Gas = One(0, 3000, 800) }, At("Mandate", 0, 300, 0), At("Rake", 0, 3000, 90), At("Wasp", 3500, 2500, 0));
        Nailed(b, 1);
        Assert.Equal(0, b.Ships[1].SeenBy & 1);
        int first = -1, last = -1;
        bool wrong = false;
        void Look(IEnumerable<SpaceEvent> all)
        {
            foreach (var f in all.OfType<TurnFired>().Where(f => f.Ship == 1)) { if (first < 0) first = f.Tick; last = f.Tick; }
            bool seen = (b.Ships[1].SeenBy & 1) != 0;
            if (first >= 0 && b.Tick > first && seen != b.Tick <= last + 100) wrong = true;
            if (seen) Assert.True(b.Ships[1].ShownByFire);
        }
        for (int k = 0; k < 400; k++) Look(Nailed(b, 1));
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        for (int k = 0; k < 200; k++) Look(Nailed(b, 1));
        Assert.True(first > 0 && last < b.Tick - 150, $"{first} {last}");
        Assert.False(wrong);
        Assert.Equal(0, b.Ships[1].SeenBy & 1);
    }

    // m7-space-battle T77: who fires is seen for 100 ticks after its last shot from anywhere on the field, but not through a rock
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FiringShowsTheShipHoweverFar(bool rock)
    {
        var b = Fight(Quiet, 1, rock ? Open with { Rocks = One(0, 0, 500) } : Open, At("Mandate", 0, -6000, 0), At("Rake", 0, 6000, 180));
        Nailed(b, 1);
        Assert.Equal(0, b.Ships[1].SeenBy & 1);
        b.Ships[1].FiredUntil = b.Tick + b.Data.Params.RevealTicks; // it has just fired, at whomever
        for (int k = 1; k <= 120; k++)
        {
            Nailed(b, 1);
            Assert.Equal(!rock && k <= b.Data.Params.RevealTicks, (b.Ships[1].SeenBy & 1) != 0);
            Assert.Equal((b.Ships[1].SeenBy & 1) != 0, b.Ships[1].ShownByFire);
        }
        // and in whole battles every shot shows the ship to all that have a free line to it
        foreach (var o in Whole)
            foreach (var f in o.All.OfType<TurnFired>().Where(f => f.Ship >= 0 && f.Tick + 1 < o.Moments.Count))
            {
                var m = o.Moments[f.Tick + 1]; // sight comes before the guns in a tick
                int side = o.B.Ships[f.Ship].Side;
                if ((m.SeenBy[f.Ship] >> (1 - side) & 1) != 0 || m.Gone[f.Ship]) continue;
                for (int e = 0; e < o.B.Ships.Count; e++)
                    if (o.B.Ships[e].Side != side && !m.Gone[e])
                        Assert.False(Routes.Clear(m.Where[e].Xmm, m.Where[e].Ymm, m.Where[f.Ship].Xmm, m.Where[f.Ship].Ymm, o.B.Scene.RockCircles), $"ship {f.Ship} fires unseen at tick {f.Tick}");
            }
    }

    // m7-space-battle T54, T50: no cheating. Two battles with the same seed; in the second every Hand ship that the Collective does not see is moved
    // elsewhere. The script gives the same orders, and its ships fly and fire the same, until it sees something different
    [Theory]
    [InlineData("three-rocks", 0)] [InlineData("three-rocks", 300)] [InlineData("five-wasps", 0)] [InlineData("five-wasps", 100)] [InlineData("two-rakes", 0)] [InlineData("two-rakes", 350)]
    [InlineData("raid", 0)] [InlineData("raid", 100)]
    public void TheScriptDoesNotCheat(string scene, int at)
    {
        // the first fight from its own start and from four others: from one of them alone a friend that is in sight may soon fly otherwise for the ship that was moved, and that ends the comparison
        var starts = scene == FirstFight.Scene ? Enumerable.Range(0, 5).Select(n => n == 0 ? Scene(scene) : Scene(scene).Start((ulong)n, Real)).ToArray() : new[] { Scene(scene) };
        int longest = starts.Max(s => TicksAlike(s, at));
        Assert.True(longest > at + 20, $"the views part after {longest} ticks");
    }

    private static int TicksAlike(SpaceScene scene, int at)
    {
        (SB B, ISpaceCommander Foe, SimpleEnemy Hand) New() => (SB.Create(scene, Real, 5, false, true), RaidEnemy.Leads(scene), new SimpleEnemy(0));
        var (a, foeA, handA) = New(); var (c, foeC, handC) = New();
        int same = 0, orders = 0;
        bool moved = false;
        for (; same < 3000; same++)
        {
            if (a.Tick == at)
                foreach (var s in c.Ships)
                    if (s.Side == 0 && (s.SeenBy & 2) == 0) { s.M.X = 2_500_000_000 - s.M.X; moved |= SpaceMath.Length(s.M.Xmm, s.M.Ymm) < First.RadiusMm - Km; }
            a.Step(); c.Step();
            SpaceView va = a.View(1), vc = c.View(1);
            if (!Same(va, vc)) break;
            var oa = foeA.Think(va); var oc = foeC.Think(vc);
            Assert.Equal(oa.Select(o => (o.Ship, o.Kind, o.Target, o.Bearing, string.Join(" ", o.Points))), oc.Select(o => (o.Ship, o.Kind, o.Target, o.Bearing, string.Join(" ", o.Points))));
            orders += oa.Count;
            foreach (var o in oa) { a.Submit(o); c.Submit(o); }
            foreach (var o in handA.Think(a.View(0))) a.Submit(o);
            foreach (var o in handC.Think(c.View(0))) c.Submit(o);
        }
        Assert.True(moved);
        Assert.True(orders > 0 || at > 0);
        // what made the difference is an enemy in sight, a hit or the last mark of one, never a ship's own way
        SpaceView la = a.View(1), lc = c.View(1);
        bool news = !la.Ships.Where(s => s.Side == 0).Select(Known).SequenceEqual(lc.Ships.Where(s => s.Side == 0).Select(Known))
            || !la.Marks.SequenceEqual(lc.Marks) || la.Ships.Where(s => s.Side == 1).Zip(lc.Ships.Where(s => s.Side == 1)).Any(p => p.First.Hull != p.Second.Hull || p.First.Shield != p.Second.Shield);
        Assert.True(same == 3000 || news, $"tick {a.Tick}: the Collective's ships part before they can know");
        return same;

        static (int, Motion, long, long) Known(ShipView s) => (s.Id, s.Motion, s.Hull, s.Shield);
        static bool Same(SpaceView x, SpaceView y) => x.Ships.Select(Known).SequenceEqual(y.Ships.Select(Known)) && x.Marks.SequenceEqual(y.Marks);
    }

    // m7-space-battle T50: a target out of sight: to its last place, then the order ends with a notice
    [Fact]
    public void ALostTargetIsLookedForAtItsLastPlace()
    {
        var b = Fight(With(p => p with { DamagePercent = 0, RevealTicks = 0 }), 1, Open, At("Mandate", 0, -4000, 0), At("Rake", 0, -1500, 90)); // its shots do not show it (T77)
        b.Submit(SpaceOrder.Attack(0, 1));
        for (int k = 0; k < 20; k++) b.Step();
        long x = b.Ships[1].Motion.Xmm, y = b.Ships[1].Motion.Ymm;
        Put(b.Ships[1], 6000, 3500); // gone from sight at once
        b.DrainEvents();
        OrderEnded? end = null;
        long nearest = long.MaxValue;
        for (int k = 0; k < 4000 && end == null; k++)
        {
            b.Step();
            end = b.DrainEvents().OfType<OrderEnded>().FirstOrDefault();
            nearest = Math.Min(nearest, Away(b.Ships[0].Motion, x, y));
        }
        Assert.Equal("lost", end?.Why);
        Assert.True(nearest < 200 * M, $"{nearest / M} m from the last place");
        Assert.Null(b.Ships[0].CurrentOrder);
    }

    // m7-space-battle T58: what a side is told holds nothing about an enemy it does not see
    [Fact]
    public void ASideIsToldOnlyWhatItSees()
    {
        foreach (var o in Whole)
        {
            Assert.Empty(o.Leaks);
            for (int side = 0; side < 2; side++)
            {
                var own = o.B.Ships.Select(s => s.Side == side).ToArray();
                bool Seen(int ship, int t) => own[ship] || (o.Moments[t].SeenBy[ship] >> side & 1) != 0 || (o.Moments[t - 1].SeenBy[ship] >> side & 1) != 0 && o.Moments[t].Gone[ship];
                var shots = new HashSet<int>(o.All.OfType<TurnFired>().Where(f => own[f.Ship]).Select(f => f.N));
                foreach (var e in o.Side[side])
                {
                    bool ok = e switch
                    {
                        OrderTaken x => own[x.Order.Ship], OrderRefused x => own[x.Order.Ship], OrderEnded x => own[x.Order.Ship], PlanMade x => own[x.Ship], PlanDone x => own[x.Ship], ShipWaits x => own[x.Ship] && (x.For < 0 || Seen(x.For, e.Tick)),
                        TurretAims x => Seen(x.Ship, e.Tick), ShieldChanged x => Seen(x.Ship, e.Tick), SystemHit x => Seen(x.Ship, e.Tick) && (x.By < 0 || Seen(x.By, e.Tick)), GasChanged x => Seen(x.Ship, e.Tick),
                        TurnFired x => x.Ship >= 0 ? Seen(x.Ship, e.Tick) : x.Mount == "" && own[x.Target],
                        TurnLanded x => own[x.Target] || shots.Contains(x.N) || x.Strikes.Length > 0 && x.End != ShellEnd.Rock && Seen(x.Target, e.Tick), // a stray on a ship that it sees, §12.15
                        SightChanged x => x.Side == side, ContactChanged x => x.Side == side && (x.Ship < 0 || Seen(x.Ship, e.Tick)), BattleEnded or ShipGotAway => true,
                        ShipDestroyed x => (Seen(x.Ship, e.Tick) || x.By >= 0 && own[x.By]) && (x.By < 0 || Seen(x.By, e.Tick)),
                        FrontMoves or FrontGone or HidingEnded => true, // both see the edge, §27.5
                        FlagshipMoved x => x.Side == side || Seen(x.To, e.Tick) && (x.From < 0 || Seen(x.From, e.Tick)), // §28.4
                        _ => false,
                    };
                    Assert.True(ok, $"side {side}, tick {e.Tick}: {e}");
                }
            }
        }
    }

    // m7-space-battle T62: a Rake waits in a cloud in the Mandate's way. Nothing brakes the Mandate before the safe stop does, and then both see each other
    [Fact]
    public void NobodyBrakesForAShipItDoesNotSee()
    {
        SB Fly(params SpaceStart[] ships)
        {
            var b = Fight(Quiet, 1, Open with { Gas = One(0, 0, 1100) }, ships);
            if (ships.Length > 1) b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
            b.Submit(SpaceOrder.Move(0, (0, 5000 * M)));
            return b;
        }
        var alone = Fly(At("Mandate", 0, -5000, 0)); var b = Fly(At("Mandate", 0, -5000, 0), At("Rake", 0, 0, 90));
        int held = -1;
        for (int k = 1; k < 2000 && held < 0; k++)
        {
            alone.Step(); b.Step();
            if (b.Ships[0].HeldBy >= 0) { held = k; break; }
            Assert.Equal(alone.Ships[0].Motion, b.Ships[0].Motion);
            Assert.Equal(0, b.Ships[1].SeenBy & 1);
        }
        Assert.True(held > 0);
        Assert.Equal((3, 3), (b.Ships[0].SeenBy, b.Ships[1].SeenBy));
        Assert.True(b.Ships[1].ShownByStop);

        // one that passes at a distance sees nothing
        var past = Fight(Quiet, 1, Open with { Gas = One(0, 0, 1100) }, At("Mandate", 2300, -5000, 0), At("Rake", 0, 0, 90));
        past.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        past.Submit(SpaceOrder.Move(0, (2300 * M, 5000 * M)));
        for (int k = 0; k < 1500; k++) { past.Step(); Assert.Equal((0, -1), (past.Ships[1].SeenBy & 1, past.Ships[0].HeldBy)); }
    }
}
