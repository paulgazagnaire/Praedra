using System.Collections.Immutable;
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
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");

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
            var data = With(p => p with { Fog = false, DamagePercent = 0, InsideTicks = insideTicks, BoxPercent = 100 }); // the box of before order 216: with the smaller one these two pass beside one another anyway, and the rule is seen in T666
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

    // m7-space-battle T650: passing over is no travelling: a big ship whose straight way leads right across a big friend that lies there flies over it, 24 starts each, and comes there as soon as without the rule. That takes
    // it longer than 5 s, and longer than 8 for the long ones
    [Theory]
    [InlineData("Mandate", "Mandate")]
    [InlineData("Decree", "Edict")]
    [InlineData("Ark", "Barricade")]
    public void StraightAcrossAFriendThatLies(string flies, string lies)
    {
        int[] There(int insideTicks)
        {
            var data = With(p => p with { Fog = false, DamagePercent = 0, InsideTicks = insideTicks });
            var there = new int[24];
            Parallel.For(0, there.Length, k =>
            {
                var rng = new GameRng((ulong)k + 650);
                var b = Fight(data, 1, Open, At(flies, 0, -5000, 0), At(lies, rng.NextInt(-300, 300), 0, 90 + rng.NextInt(-30, 30)), At(lies == "Barricade" ? "Writ" : "Rake", 7300, 0, 270));
                b.Submit(SpaceOrder.Move(0, (0, 5000 * M)));
                for (int t = 1; t <= 2400 && there[k] == 0; t++) { b.Step(); if (t > 10 && b.Ships[0].Motion.Speed == 0) there[k] = t; }
            });
            return there;
        }
        var (now, before) = (There(50), There(-1));
        output.WriteLine($"{flies} over the {lies}: there after {string.Join(" ", now)}; without the rule {string.Join(" ", before)}");
        Assert.All(now.Zip(before), x => Assert.True(x.First > 0 && x.First <= x.Second + 20, $"{x.First} for {x.Second}"));
    }

    /// <summary>The four fights of T652 with the fleets that they had when it was written, in the morning of 2026-12-27 and whoever attacked in them (the Admiral, 17:57: other fleets are another question).</summary>
    private static readonly (string Id, int Attacker, string Hand, string Collective)[] ThatMorning =
    {
        ("among-the-dead", 0, "Mandate(Sickle*3 Thresher*3)+Decree II(Sickle Thresher)+Statute(Sickle)+Warrant*2+Writ*2", "Jubilee(Swift*2 Fang*2 Ox*2)+Rake+Shiv+Grudge(Fang)+Dodger*2"),
        ("what-the-hand-left", 1, "Edict(Winnower*4 Sickle*2 Thresher*6)+Mandate(Sickle*3 Thresher*3)+Decree(Sickle Thresher)*2+Injunction(Sickle)+Writ*3", "Barricade(Fang*4 Swift*2 Breaker*4)+Rake*2+Shiv+Ark(Fang Ox*2)*3+Wasp"),
        ("no-cover", 0, "Decree II(Sickle Thresher)+Injunction(Sickle)+Writ*2", "Ark(Fang Ox)*2+Wasp"),
        ("the-canyon", 0, "Mandate(Sickle*3 Thresher*3)+Decree(Sickle Thresher)+Decree II(Sickle Thresher)+Warrant+Writ*2", "Ark(Fang Ox*2)*2+Rake+Mender(Fang)+Wasp*3"),
    };

    // m7-space-battle T652: the fleets of four named fights are sent 6 km ahead with left and right changed, so that their big ships cross one another while they all fly, four starts each, nobody shoots. A big ship that has a
    // flight does not give it up for a friend's sake for one that comes later and leads stern first or stops half way: no more often than without the rule (8 times of 50 there, 25 of 106 before that was so)
    [Fact]
    public void ForAFriendNobodyTurnsRound() => NobodyTurnsRound(ThatMorning.Select(f => SpaceFight.Load(Design, f.Id) with { Attacker = f.Attacker, Fleets = ImmutableArray.Create(SpaceFleet.Parse(f.Hand), SpaceFleet.Parse(f.Collective)) }).ToArray(), 4);

    // m7-space-battle T673: the same question, with the same marks, to the fleets that these fights have in the file, whichever that are, 24 starts each: with four they answer 29 against 36, with 24 279 against 233
    [Fact, Trait("Category", "Play")]
    public void ForAFriendNobodyTurnsRoundToday() => NobodyTurnsRound(ThatMorning.Select(f => SpaceFight.Load(Design, f.Id)).ToArray(), 24);

    private void NobodyTurnsRound(SpaceFight[] fights, int starts)
    {
        (int Taken, int Worse) Fly(int insideTicks)
        {
            var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { Guns = false, InsideTicks = insideTicks });
            var said = new (int Taken, int Worse)[fights.Length * starts];
            Parallel.For(0, said.Length, k =>
            {
                var f = fights[k / starts];
                ulong start = 7000 + (ulong)(k % starts);
                var b = SB.Create(f.Scene(Design, data, start), data, start, false, true);
                var own = b.Ships.Where(s => s.Side == f.Side && !s.Gone && !s.InDeep).ToList();
                long x = (long)own.Average(s => s.M.Xmm), ahead = (f.Side == 0 ? 6000 : -6000) * M;
                foreach (var s in own) b.Submit(SpaceOrder.Move(s.Id, (2 * x - s.M.Xmm, s.M.Ymm + ahead)));
                for (int t = 0; t < 1000; t++)
                {
                    var was = b.Ships.Select(s => s.CurrentPlan).ToArray();
                    b.Step();
                    foreach (var made in b.DrainEvents().OfType<PlanMade>().Where(e => e.Why == PlanReason.Blocked && was[e.Ship] != null && own.Any(s => s.Id == e.Ship && !s.Class.Small)))
                    {
                        said[k].Taken++;
                        if (made.Plan.Arrive <= was[made.Ship]!.Arrive + 50) continue; // at most 5 s later: that is no loss
                        var speeds = made.Plan.Frames.Select(x => x.M.Speed * 100 / b.Ships[made.Ship].Class.TopSpeed).ToList();
                        int slow = speeds.FindIndex(Math.Max(0, speeds.FindIndex(v => v > 40)), v => v < 10);
                        if (made.Plan.Astern || slow >= 0 && speeds.Skip(slow).Any(v => v > 40)) said[k].Worse++;
                    }
                }
            });
            return (said.Sum(s => s.Taken), said.Sum(s => s.Worse));
        }
        var (now, before) = (Fly(50), Fly(-1));
        output.WriteLine($"another way {now.Taken} times, {now.Worse} of them later and stern first or with a stop; without the rule {before.Taken} and {before.Worse}");
        Assert.True(now.Taken > before.Taken && now.Worse <= before.Worse + 5, $"{now}, without the rule {before}");
    }

    // m7-space-battle T741: the crossing fleets of T652, twelve starts each: a bigger friend lays out a flight across the way of a big ship that has a good one. While it looks for another one it flies on
    // on that and does not take a slow one along its nose for a second: 0 of 83 (6 of 92 before)
    [Fact]
    public void WhileItLooksItKeepsItsFlight()
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { Guns = false });
        var fights = ThatMorning.Select(f => SpaceFight.Load(Design, f.Id) with { Attacker = f.Attacker, Fleets = ImmutableArray.Create(SpaceFleet.Parse(f.Hand), SpaceFleet.Parse(f.Collective)) }).ToArray();
        var said = new (int New, int Dropped)[fights.Length * 12];
        Parallel.For(0, said.Length, k =>
        {
            var f = fights[k / 12];
            ulong start = 7000 + (ulong)(k % 12);
            var b = SB.Create(f.Scene(Design, data, start), data, start, false, true);
            var own = b.Ships.Where(s => s.Side == f.Side && !s.Gone && !s.InDeep).ToList();
            long x = (long)own.Average(s => s.M.Xmm), ahead = (f.Side == 0 ? 6000 : -6000) * M;
            foreach (var s in own) b.Submit(SpaceOrder.Move(s.Id, (2 * x - s.M.Xmm, s.M.Ymm + ahead)));
            for (int t = 0; t < 1000; t++)
            {
                var was = b.Ships.Select(s => s.CurrentPlan).ToArray();
                b.Step();
                foreach (var made in b.DrainEvents().OfType<PlanMade>().Where(e => e.Why == PlanReason.Blocked && was[e.Ship] is { Rest.Speed: 0, OnlyStops: false } && own.Any(s => s.Id == e.Ship && !s.Class.Small)))
                {
                    said[k].New++;
                    if (made.Plan.Rest.Speed > 0) said[k].Dropped++;
                }
            }
        });
        output.WriteLine($"another way {said.Sum(s => s.New)} times, {said.Sum(s => s.Dropped)} of them a slow one along the nose");
        Assert.True(said.Sum(s => s.New) > 40 && said.Sum(s => s.Dropped) <= 2, $"{said.Sum(s => s.Dropped)} of {said.Sum(s => s.New)}");
    }

    // m7-space-battle T666: three big ships one behind the other are sent at one enemy that lies there: each takes a place of its own to fire from, not the one where a friend that
    // goes first will be, 24 starts each: their hulls lie over one another for less than 1 s a fight (3 to 5 s without that)
    [Theory]
    [InlineData("Mandate", "Barricade")]
    [InlineData("Decree", "Barricade")]
    public void EachItsOwnPlaceToFireFrom(string three, string enemy)
    {
        var data = With(p => p with { Fog = false, DamagePercent = 0, ShellDamagePercent = 0 });
        var said = new (int Ticks, int Fire)[24];
        Parallel.For(0, said.Length, k =>
        {
            var rng = new GameRng((ulong)k + 666);
            var b = Fight(data, 1, Open, At(three, rng.NextInt(-100, 100), -3300, 0), At(three, rng.NextInt(-100, 100), -4800, 0), At(three, rng.NextInt(-100, 100), -6300, 0), At(enemy, 0, 3000, 180));
            for (int id = 0; id < 3; id++) b.Submit(SpaceOrder.Attack(id, 3));
            var seen = new Stretches(b);
            for (int t = 1; t <= 1800; t++) { b.Step(); seen.Look(); }
            seen.Look(true);
            said[k] = (seen.All.Sum(), Enumerable.Range(0, 3).Count(id => Away(b.Ships[id].Motion, b.Ships[3].Motion) < b.Ships[id].Class.LongReachMm));
        });
        output.WriteLine($"three {three}: {said.Sum(s => s.Ticks) / 240.0:0.0} s a fight inside one another, {said.Sum(s => s.Fire)} of 72 in reach");
        Assert.True(said.Sum(s => s.Ticks) < 240 && said.All(s => s.Fire == 3), string.Join(" ", said));
    }

    // m7-space-battle T644: all fourteen named fights, four starts each, both sides led: less than one stretch of more than 8 s a battle (2.4 a battle without the rule)
    [Fact, Trait("Category", "Play")]
    public void InTheNamedFights()
    {
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
        var fights = SpaceFight.All(Design).ToArray();
        var said = new (string What, int Long)[fights.Length * 4];
        Parallel.For(0, said.Length, k =>
        {
            var f = fights[k / 4];
            ulong start = 649 + (ulong)(k % 4);
            var scene = f.Scene(Design, real, start);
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
