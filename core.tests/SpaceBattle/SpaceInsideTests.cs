using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Big friends pass over one another and do not fly inside one another. rule: m7-space-battle §6.1 (order 184)</summary>
public class SpaceInsideTests(ITestOutputHelper output)
{
    private const int Long = 80; // ticks: the Admiral's 8 s

    /// <summary>For how long, stretch by stretch, the hulls of two big friends lay over one another.</summary>
    private sealed class Stretches(SB b)
    {
        private readonly (SpaceShip A, SpaceShip B)[] _pairs = (from x in b.Ships from y in b.Ships where x.Id < y.Id && x.Side == y.Side && !x.Class.Small && !y.Class.Small select (x, y)).ToArray();
        private readonly Dictionary<(int, int), int> _now = new();
        public readonly List<int> All = new();

        public void Look(bool over = false)
        {
            foreach (var (x, y) in _pairs)
                if (!over && !x.Gone && !y.Gone && Away(x.Motion, y.Motion) * 2 < x.Class.LengthMm + x.Class.WidthMm + y.Class.LengthMm + y.Class.WidthMm && Air(x, y) < 0) _now[(x.Id, y.Id)] = _now.GetValueOrDefault((x.Id, y.Id)) + 1;
                else if (_now.Remove((x.Id, y.Id), out int ticks)) All.Add(ticks);
        }
    }

    // m7-space-battle T643: a faster big ship is sent past a longer one that is under way ahead of it on the same line, 24 starts each: it flies past beside it, and not along the whole ship over it. It is not
    // late for that
    [Theory]
    [InlineData("Edict", "Mandate")]
    [InlineData("Barricade", "Ark")]
    public void PastALongerOne(string first, string second)
    {
        (int Long, int Middle) Fly(int insideTicks)
        {
            var data = With(p => p with { Fog = false, DamagePercent = 0, InsideTicks = insideTicks });
            var said = new (int Long, int There)[24];
            Parallel.For(0, said.Length, k =>
            {
                var rng = new GameRng((ulong)k + 643);
                var b = Fight(data, 1, Open, At(first, 0, -1500, 0), At(second, rng.NextInt(-300, 300), -6000, rng.NextInt(-10, 10)), At(first == "Edict" ? "Rake" : "Writ", 0, 7300, 180));
                b.Submit(SpaceOrder.Move(0, (0, 1500 * M))); b.Submit(SpaceOrder.Move(1, (0, 5000 * M)));
                var seen = new Stretches(b);
                for (int t = 1; t <= 2400; t++) { b.Step(); seen.Look(); if (said[k].There == 0 && b.Ships[1].Motion.Speed == 0 && t > 10) said[k].There = t; }
                seen.Look(true);
                said[k].Long = seen.All.Count(ticks => ticks > Long);
            });
            return (said.Sum(s => s.Long), said.Select(s => s.There).Order().ElementAt(12));
        }
        var (now, before) = (Fly(50), Fly(-1));
        output.WriteLine($"{second} past the {first}: longer than 8 s inside it {now.Long} times, there after {now.Middle / 10} s; without the rule {before.Long} times, {before.Middle / 10} s");
        Assert.True(before.Long >= 20 && now.Long == 0, $"{now.Long} times, without the rule {before.Long}");
        Assert.True(now.Middle * 100 <= before.Middle * 110, $"there after {now.Middle / 10} s, without the rule {before.Middle / 10} s");
    }

    // m7-space-battle T644: a ship that slides aside is never faster than it can, asks no more of its jets than they give and half as much again, keeps its nose, and still ends at the place of its order
    [Theory]
    [InlineData("Ark")]
    [InlineData("Decree")]
    [InlineData("Mandate")]
    [InlineData("Edict")]
    public void ASlide(string name)
    {
        var b = Fight(Harmless, 1, Open, At(name, 0, -5000, 0), At("Mandate", 4500, 4500, 0), At("Rake", -4500, 4500, 0));
        b.Submit(SpaceOrder.Move(0, (1500 * M, 4000 * M)));
        int slid = 0;
        for (int t = 1; t <= 900; t++)
        {
            b.Step();
            if (t % 50 != 0 || b.Ships[0].Plan is not { } p) continue;
            foreach (int side in new[] { 90, 270 })
                foreach (long aside in new[] { 150, 450, 900 })
                {
                    if (b.Slid(b.Ships[0], p, b.Tick - p.Start, SpaceMath.Wrap(b.Ships[0].M.H + (long)side * Deg), aside * M * 1000) is not { } plan) continue;
                    slid++;
                    var was = b.Ships[0].M;
                    long far = 0;
                    foreach (var (m, _) in plan.Frames)
                    {
                        Assert.InRange(m.Speed, 0, b.Ships[0].Class.TopSpeed + 10);
                        Assert.Equal((m.X, m.Y), (was.X + m.VX, was.Y + m.VY));
                        far = Math.Max(far, p.Frames.Min(f => Away(f.M, m)));
                        was = m;
                    }
                    Assert.True(plan.Frames.All(f => f.T.Jet * 2 <= b.Ships[0].Class.Push * 3));
                    Assert.InRange(far, aside * M / 2, aside * M * 11 / 10); // from the nearest point of the plan, which may bend after it
                    Assert.Equal(0, was.Speed);
                    Assert.True(Away(was, p.Rest) <= M, $"{Away(was, p.Rest) / M} m from the place of its order");
                }
        }
        output.WriteLine($"{name}: {slid} slides");
        Assert.True(slid >= 20, $"only {slid} slides");
    }

    // m7-space-battle T649: all fourteen named fights, two starts each, both sides led: less than one stretch of more than 8 s a battle (2.2 a battle without the rule)
    [Fact, Trait("Category", "Play")]
    public void InTheNamedFights()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(design));
        var fights = SpaceFight.All(design).ToArray();
        var said = new (string What, int Long)[fights.Length * 2];
        Parallel.For(0, said.Length, k =>
        {
            var f = fights[k / 2];
            ulong start = 649 + (ulong)(k % 2);
            var scene = f.Scene(design, real, start);
            var b = SB.Create(scene, real, start, false, true);
            var (mine, foe) = (new SimpleEnemy(f.Side), SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, start));
            var seen = new Stretches(b);
            while (b.Result == null && b.Tick < 9000)
            {
                b.Step(); b.DrainEvents(); seen.Look();
                foreach (var o in mine.Think(b.View(f.Side)).Concat(foe.Think(b.View(1 - f.Side)))) b.Submit(o);
            }
            seen.Look(true);
            var row = seen.All.Where(t => t > Long).OrderDescending().ToList();
            said[k] = ($"{f.Id} {start}: {seen.All.Sum() / 10} s, longer than 8 s: {string.Join(" ", row.Select(t => t / 10))}", row.Count);
        });
        foreach (var (what, _) in said) output.WriteLine(what);
        int all = said.Sum(s => s.Long);
        output.WriteLine($"{all} in {said.Length} battles");
        Assert.True(all < said.Length, $"{all} in {said.Length} battles");
    }
}
