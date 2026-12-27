using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>No hull jumps: the turn rate never does, and what the picture shows a moment ahead of the battle is what the battle then has. rule: m7-space-battle §5.2, §5.3 (order 170)</summary>
public class SpaceNoseTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T619: every fight a player is offered, three minutes of it. The simple enemy leads the player's side, and every two seconds one of its ships gets another order instead: a Move, one with a heading, one
    // past a second place, Back up, Stop. No ship of either side ever turns faster than its class may or changes its turn rate by more than its class may; and where its own side was told that it would be a tick later, there it is
    [Fact]
    public void NoHullJumpsInAnyFight()
    {
        var fights = SpaceFight.All(Design);
        var said = new string[fights.Length];
        Parallel.For(0, fights.Length, n =>
        {
            var f = fights[n];
            var b = SB.Create(f.Scene(Design, Real, 1), Real, 1, false, true);
            var dice = new GameRng(170);
            ISpaceCommander mine = new SimpleEnemy(f.Side), foe = SpaceFight.Enemy(b.Scene, 1 - f.Side, AdmiralGrade.Normal, 1);
            long far = 0, wide = 0, freed = 0;
            while (b.Result == null && b.Tick < 1800)
            {
                var views = new[] { b.View(0), b.View(1) };
                var was = b.Ships.Select(s => s.Motion).ToArray();
                b.Step();
                foreach (var s in b.Ships.Where(s => !s.Gone))
                {
                    string who = $"{f.Id}, {b.Tick / 10.0:0.0} s, the {s.Class.Name} {s.Id}";
                    Assert.True(Off(was[s.Id].H, s.Motion.H) <= s.Class.SwingRate, $"{who} turned by {Off(was[s.Id].H, s.Motion.H) / (double)Deg:0.00} degrees in a tick, {s.Class.SwingRate / (double)Deg:0.00} is the most");
                    Assert.True(Math.Abs(s.Motion.W - was[s.Id].W) <= s.Class.SwingGain, $"{who} changed its turn rate by {(s.Motion.W - was[s.Id].W) / (double)Deg:0.000} degrees, {s.Class.SwingGain / (double)Deg:0.000} is the most");
                    if (views[s.Side].Ship(s.Id) is not { } told) continue;
                    var next = told.FliesOn(b.Tick - 1).First().M;
                    int off = Off(next.H, s.Motion.H);
                    long away = SpaceMath.Length(next.X - s.Motion.X, next.Y - s.Motion.Y) / 1000;
                    (wide, far) = (Math.Max(wide, off), Math.Max(far, away));
                    if (told.Plan is { } p && b.Tick - p.Start is > 0 and var k && k <= p.Frames.Length && p.Frames[k - 1].M.H != s.Motion.H) freed++;
                    Assert.True(off <= 2 * s.Class.SwingGain, $"{who}: told to point {off / (double)Deg:0.00} degrees from where it points a tick later");
                    Assert.True(away <= 4 * s.Class.Push / 1000 || s.Motion.Speed == 0, $"{who}: told to be {away} mm from where it is a tick later"); // engines and jets told, engines and jets lit; or a hull stopped it dead
                }
                var orders = mine.Think(b.View(f.Side)).Concat(foe.Think(b.View(1 - f.Side))).ToList();
                var own = b.Ships.Where(s => s.Side == f.Side && !s.Gone).ToArray();
                if (b.Tick % 20 == 0 && own.Length > 0)
                {
                    var s = own[dice.NextInt(0, own.Length - 1)];
                    (long X, long Y) Near() => (s.Motion.Xmm + dice.NextInt(-3000, 3000) * M, s.Motion.Ymm + dice.NextInt(-3000, 3000) * M);
                    orders.Add(dice.NextInt(0, 5) switch
                    {
                        0 => SpaceOrder.Stop(s.Id), 1 => SpaceOrder.Move(s.Id, Near()), 2 => SpaceOrder.Move(s.Id, Near(), Near()),
                        3 => SpaceOrder.Back(s.Id, s.Motion.Xmm - SpaceMath.Scale(1000 * M, SpaceMath.Sin(s.Motion.H)), s.Motion.Ymm - SpaceMath.Scale(1000 * M, SpaceMath.Cos(s.Motion.H))),
                        _ => SpaceOrder.Move(s.Id, Near()) with { Facing = dice.NextInt(0, 359) * Deg },
                    });
                }
                foreach (var o in orders) b.Submit(o);
            }
            said[n] = $"{f.Id}: {b.Tick / 10} s, foretold at most {wide / (double)Deg:0.000} degrees and {far} mm off; {freed} ship ticks with the bow off its plan";
        });
        foreach (string s in said) output.WriteLine(s);
    }

    // m7-space-battle T651: a big ship turns on the spot, and in mid-swing it is told twice a second to go where it lies, as a commander does who holds his line. Its nose swings out in one go: in every tick it turns as
    // far as its turn rate says (found by T619: it stood still for one tick at every such order)
    [Theory]
    [InlineData("Mandate")]
    [InlineData("Edict")]
    public void ToldToStayWhereItLiesItSwingsOut(string name)
    {
        var b = In(Open, new SpaceStart(name, 0, 0, 0));
        b.Submit(SpaceOrder.Move(0, (0, 0)) with { Facing = 180 * Deg });
        for (int t = 0; t < 100; t++) b.Step();
        Assert.NotEqual(0, b.Ships[0].Motion.W);
        for (int t = 0; t < 200; t++)
        {
            if (t % 5 == 0) b.Submit(SpaceOrder.Move(0, (0, 0)));
            var was = b.Ships[0].Motion;
            b.Step();
            var now = b.Ships[0].Motion;
            Assert.True(SpaceMath.Delta(was.H, now.H) == now.W, $"{t / 10.0:0.0} s: its turn rate says {now.W / (double)Deg:0.000} degrees, and it turned by {SpaceMath.Delta(was.H, now.H) / (double)Deg:0.000}");
        }
        Assert.Equal(0, b.Ships[0].Motion.W);
    }
}
