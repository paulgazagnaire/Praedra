using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big side-on ship that creeps with its target in reach does not turn its nose back for little. Rule sheet: m7-space-battle §10.11.</summary>
public class SpaceCalmNoseTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T721: the fifteen fights of the list, the first five minutes, the simple leader against the computer. A big side-on ship on an attack, its target in reach, takes a new flight that
    // nothing forces on it, and its nose, which had turned 30 degrees one way less than 45 s ago, turns 30 degrees back within the next 15 s. Some of that must be: somebody is in the way, or the target flies past. With the rule at least a tenth less of it (counted: 130 and 184)
    [Fact, Trait("Category", "Play")]
    public void ABigShipDoesNotTurnBackForLittle()
    {
        Assert.True(Real.Params.SwingBackPercent > 0);
        int with = TurnsBack(Real), without = TurnsBack(SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), Real.Params with { SwingBackPercent = 0 }));
        output.WriteLine($"{with} with the rule, {without} without it, in {SpaceFight.All(Design).Count() * Starts} battles");
        Assert.True(with * 10 <= without * 9, $"{with} with the rule, {without} without");
    }

    // m7-space-battle T722: the memory of a nose. Following a target by 20 degrees to and fro is no swing; 40 to starboard is one, and then a flight that turns to port turns it back, one that goes on
    // to starboard does not, and after 45 s nothing does any more
    [Fact]
    public void ANoseKnowsItsLastSwing()
    {
        const int Degree = SpaceMath.Degree;
        var nose = new NoseSwing();
        int h = 0, tick = 0;
        void Turn(int degrees) { for (int k = 0; k < Math.Abs(degrees); k++) { int to = SpaceMath.Wrap((long)h + Math.Sign(degrees) * Degree); nose.Turned(h, to, ++tick); h = to; } }
        bool Back(int degrees, int after = 0) => nose.Back(h, new Plan
        {
            Frames = Enumerable.Range(1, 100).Select(k => new Frame(new Motion { H = SpaceMath.Wrap(h + (long)degrees * Degree * Math.Min(k, 50) / 50) }, Thrust.None)).ToArray(),
            Start = tick + after, LastBurn = -1, Astern = false, Kind = PlanKind.Normal, GoalX = 0, GoalY = 0,
        });

        Turn(10); Turn(-20); Turn(20); Turn(-20); Turn(10);
        Assert.False(Back(40));
        Assert.False(Back(-40));
        Turn(40);
        Assert.True(Back(-40));
        Assert.True(Back(-40, 440));
        Assert.False(Back(-40, 460));
        Assert.False(Back(-20));
        Assert.False(Back(40));
        Turn(-40); // through north
        Assert.True(Back(40));
        Assert.False(Back(-40));
    }

    private const int Starts = 2;

    private static int TurnsBack(SpaceData data)
    {
        var fights = SpaceFight.All(Design).ToArray();
        int back = 0;
        Parallel.For(0, fights.Length * Starts, k =>
        {
            ulong n = 61 + (ulong)(k % Starts);
            var fight = fights[k / Starts];
            var scene = fight.Scene(Design, data, n);
            var b = SB.Create(scene, data, n, false, true);
            ISpaceCommander you = new SimpleEnemy(fight.Side), foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, n);
            var noses = b.Ships.Select(s => new Swings(s.M.H)).ToArray();
            while (b.Result == null && b.Tick < 3000)
            {
                b.Step();
                foreach (var e in b.DrainEvents())
                    if (e is PlanMade { Why: PlanReason.Target } p && b.Ships[p.Ship] is { Class: { Small: false, SideOn: true }, CurrentOrder: { Kind: SpaceOrderKind.Attack } o } s
                        && SB.Gap(s.Class, s.M, b.Ships[o.Target].Class, b.Ships[o.Target].M) <= s.Class.LongReachMm) noses[s.Id].Anew(b.Tick);
                foreach (var s in b.Ships.Take(noses.Length)) if (!s.Gone && noses[s.Id].TurnedBack(s.M.H, b.Tick)) Interlocked.Increment(ref back);
                foreach (var o in you.Think(b.View(fight.Side))) b.Submit(o);
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
            }
        });
        return back;
    }

    /// <summary>The swings of one nose.</summary>
    private sealed class Swings(int heading)
    {
        private const long Counts = 30L * SpaceMath.Degree;
        private long _sum, _far;                      // how far it has turned in all, and at the furthest point of this swing
        private int _last = heading, _way, _farAt, _anewAt = -1_000;

        /// <summary>A new flight, and the last swing has only just ended or goes on.</summary>
        public void Anew(int tick) { if (_way != 0 && tick - _farAt <= 450) _anewAt = tick; }

        public bool TurnedBack(int h, int tick)
        {
            _sum += SpaceMath.Delta(_last, h);
            _last = h;
            if (_way == 0) { if (Math.Abs(_sum) >= Counts) (_way, _far, _farAt) = (Math.Sign(_sum), _sum, tick); return false; }
            if ((_sum - _far) * _way > 0) (_far, _farAt) = (_sum, tick);
            if ((_far - _sum) * _way < Counts) return false;
            (_way, _far, _farAt) = (-_way, _sum, tick);
            return tick - _anewAt <= 150;
        }
    }
}
