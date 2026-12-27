using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A battle can be fought again, exactly. rule: m7-space-battle §16.12 (65-first-fight-without-fighters §B4)</summary>
public class SpaceRecordTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));

    /// <summary>From the lines of its record it is the same battle: the same end, and every ship in the same place with the same hull.</summary>
    private static SB Same(SB b, SpaceData data)
    {
        var record = SpaceRecord.Of(b.Record.Lines());
        var again = record.Again(Design, data);
        Assert.Null(record.PartsAt);
        Assert.Equal((b.Tick, b.Result, b.StateHash()), (again.Tick, again.Result, again.StateHash()));
        Assert.Equal(b.Ships.Select(s => (s.M, s.Hull, s.Shield, s.Gone)), again.Ships.Select(s => (s.M, s.Hull, s.Shield, s.Gone)));
        Assert.Equal(b.Record.Lines(), again.Record.Lines()); // it writes the same record itself
        return again;
    }

    // m7-space-battle T139: twenty battles led by the script, written down and fought again
    [Fact]
    public void TheSameBattleOnceMore()
    {
        Parallel.For(1, 21, k =>
        {
            var b = SB.Create(Scene(k % 2 == 0 ? "five-wasps" : "first").Start((ulong)k / 2, Real), Real, (ulong)k);
            var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
            Same(b, Real);
        });
    }

    // m7-space-battle T273: a record says with which hulls it was fought. One with an Edict of 5,000 does not fit today's rules; one without an Edict fits both, and has the number it always had
    [Fact]
    public void ARecordSaysWithWhichHullsItWasFought()
    {
        string dir = Directory.CreateTempSubdirectory("hulls").FullName;
        try
        {
            foreach (string part in new[] { "design", "classic" })
            {
                Directory.CreateDirectory(Path.Combine(dir, part));
                foreach (string f in Directory.GetFiles(Path.Combine(TestData.RepoRoot, "data", part), "*.csv")) File.Copy(f, Path.Combine(dir, part, Path.GetFileName(f)));
            }
            string ships = Path.Combine(dir, "design", SpaceData.ShipsFile), text = File.ReadAllText(ships);
            Assert.Contains("Edict,300,600,2964,716,on,5,7500,", text);
            File.WriteAllText(ships, text.Replace("Edict,300,600,2964,716,on,5,7500,", "Edict,300,600,2964,716,on,5,,"));
            var before = SpaceData.Load(dir);
            Assert.Equal(5_000_000, before["Edict"].HullMilli);
            SpaceRecord With(string hand, SpaceData data) => SB.Create(SpaceScene.Of(SpaceGround.All(Design)[0], SpaceFleet.Parse(hand), SpaceFleet.Parse("Rake+Wasp"), -1, 1, data), data, 1).Record;
            Assert.Equal((true, false, true, false), (With("Edict", before).Fits(before), With("Edict", before).Fits(Real), With("Edict", Real).Fits(Real), With("Edict", Real).Fits(before)));
            Assert.Equal((Real.Params.Mark, true), (With("Mandate", before).Numbers, With("Mandate", before).Fits(Real)));
        }
        finally { Directory.Delete(dir, true); }
    }

    // m7-space-battle §26.1 (QA-256): fought again, the defender's front lies where it lay, and with it the edge that closes: at every place, whoever attacks from whichever start, turned round as well, in the
    // wide field as well. It lies across the way between the two starts, and The Ice Ring has starts of its own for an attacker from the north: its records had the other ones
    [Fact]
    public void TheFrontLiesWhereItLay()
    {
        var (hand, collective, huge) = (SpaceFleet.Parse("Mandate+Writ*2"), SpaceFleet.Parse("Rake+Wasp*2"), SpaceFleet.Parse("Edict+Writ"));
        int own = 0;
        foreach (var place in SpaceGround.All(Design)) foreach (int turn in new[] { 0, 90, 180, 270 }) foreach (var (first, second) in new[] { (hand, collective), (collective, hand), (huge, collective), (collective, huge) })
            for (int attacker = 0; attacker < 2; attacker++)
            {
                var ground = place.Turned(turn, false); var b = SB.Create(SpaceScene.Of(ground, first, second, attacker, 1, Real), Real, 1);
                Assert.Equal((place.Id, turn, attacker, b.Scene.Third), (place.Id, turn, attacker, SpaceRecord.Of(b.Record.Lines()).Begin(Design, Real).Scene.Third));
                if (ground.Between(first, second, attacker, Real).Sides.SequenceEqual(ground.Comes)) own++;
            }
        Assert.True(own > 0, "no place has starts of its own for its attackers: this test looks at nothing");
    }

    // m7-space-battle T140: a person with a pointer: previews that move, wait, take in several ships and several points, orders with the way that was shown, at once, late or
    // after a look elsewhere, with the clock stopped or running. What was only looked at leaves nothing in the record
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(22)]
    public void WithTheWaysThatWereShown(int seed) => Person(seed);

    // m7-space-battle T140: the same for forty people. In one of the six above a look had changed the battle: a search that waited for its next turn read what the search for a
    // preview had left in the planner
    [Fact, Trait("Category", "Play")]
    public void WithTheWaysThatWereShownFortyTimes() => Parallel.For(7, 47, Person);

    private static void Person(int seed)
    {
        var rng = new GameRng((ulong)seed);
        var b = SB.Create(Scene("five-wasps").Start((ulong)seed, Real), Real, (ulong)seed);
        var foe = new SimpleEnemy(1);
        int given = 0, asked = 0;
        while (b.Result == null && b.Tick < 1500)
        {
            // one stretch of a hand on the mouse
            int pointer = rng.NextInt(1, 12), wait = rng.NextInt(0, 2) * rng.NextInt(0, 25);
            bool runs = rng.NextInt(0, 2) > 0, both = rng.NextInt(0, 3) == 0;
            int ship = rng.NextInt(0, 1), kind = rng.NextInt(0, 9);
            var goal = (X: rng.NextInt(-5000, 5000) * M, Y: rng.NextInt(-5000, 5000) * M);
            var enemies = b.View(0).Ships.Where(s => s.Side == 1).ToList();
            var orders = new List<SpaceOrder>(); IReadOnlyList<SpacePreview?>? shown = null;
            for (int k = 0; k < pointer + wait; k++)
            {
                if (k < pointer) goal = (goal.X + rng.NextInt(-150, 150) * M, goal.Y + rng.NextInt(-150, 150) * M);
                orders.Clear();
                foreach (int s in both ? new[] { 0, 1 } : new[] { ship })
                    orders.Add(kind switch
                    {
                        <= 4 => SpaceOrder.Move(s, (goal.X + s * 900 * M, goal.Y)),
                        5 when seed % 2 == 0 => SpaceOrder.Move(s, (goal.X + s * 900 * M, goal.Y), (goal.Y, goal.X + s * 900 * M)) with { Facing = 90 * Deg },
                        5 => SpaceOrder.Move(s, (goal.X + s * 900 * M, goal.Y), (goal.Y, goal.X + s * 900 * M), (-goal.X, s * 900 * M), (0, -goal.Y)),
                        6 => SpaceOrder.Back(s, goal.X, goal.Y + s * 900 * M),
                        7 when s == 1 => SpaceOrder.Escort(1, 0, rng.NextInt(0, 1) * 180 * Deg),
                        8 => SpaceOrder.Retreat(s, (goal.X / 2, goal.Y / 2)), // it changes its mind before the ship is gone, or it is gone
                        _ when enemies.Count > 0 => SpaceOrder.Attack(s, enemies[(int)((ulong)(goal.X & 0xffff) % (ulong)enemies.Count)].Id),
                        _ => SpaceOrder.Move(s, goal),
                    });
                shown = b.Preview(orders, shown); asked++;
                if (runs) Step();
            }
            int click = rng.NextInt(0, 9);
            if (click <= 7)
            {
                if (click == 0) for (int k = 0; k < 5; k++) Step(); // late
                if (click == 1) b.Preview(SpaceOrder.Move(ship, (-goal.X, goal.Y)));
                for (int i = 0; i < orders.Count; i++) { b.Submit(click == 2 ? orders[i] : orders[i] with { Shown = shown![i] }); given++; }
                if (click == 3) b.Preview(orders, shown); // and looks once more before the battle has taken them
            }
            for (int k = rng.NextInt(1, 80); k > 0; k--) Step();
        }
        Assert.True(given > 10 && asked > 100, $"{given} orders, {asked} previews");
        Same(b, Real);

        void Step() { b.Step(); foreach (var o in foe.Think(b.View(1))) b.Submit(o); }
    }

    // m7-space-battle T140: two battles side by side, in one of them a pointer that asks for a way in every tick and never clicks, while the Mandate flies lists of four points. Not one
    // state number differs. (The search for the way on from a point goes on over several ticks and lost what it had worked out for its turn when a look came between: QA-186)
    [Theory]
    [InlineData("two-rakes", 1)] [InlineData("two-rakes", 12)] [InlineData("five-wasps", 2)] [InlineData("five-wasps", 3)]
    public void ALookChangesNothing(string scene, int seed)
    {
        SB[] two = Enumerable.Range(0, 2).Select(_ => SB.Create(Scene(scene), Real, (ulong)seed)).ToArray();
        var foes = two.Select(_ => new SimpleEnemy(1)).ToArray();
        GameRng goals = new((ulong)seed), hand = new((ulong)seed + 100);
        var points = new (long, long)[4];
        long x = 0, y = 0;
        while (two[0].Result == null && two[0].Tick < 600)
        {
            int at = two[0].Tick % 80;
            if (at == 40) for (int i = 0; i < points.Length; i++) points[i] = (goals.NextInt(-5000, 5000) * M, goals.NextInt(-5000, 5000) * M);
            for (int k = 0; k < 2; k++)
            {
                two[k].Step();
                foreach (var o in foes[k].Think(two[k].View(1))) two[k].Submit(o);
                if (at == 40) two[k].Submit(SpaceOrder.Move(0, points));
            }
            if (two[1].Tick % 20 == 0) (x, y) = (hand.NextInt(-5000, 5000) * M, hand.NextInt(-5000, 5000) * M);
            x += hand.NextInt(-60, 60) * M;
            two[1].Preview(SpaceOrder.Move(hand.NextInt(0, 1), (x, y)));
            Assert.True(two[0].StateHash() == two[1].StateHash(), $"a look changed the battle at tick {two[0].Tick}");
        }
    }

    // m7-space-battle T672 (the Admiral, 2026-12-27): five whole battles led to their end, and beside each the same one with a pointer that never rests and never clicks: in every tick it asks for the ways of one
    // to three units to a place, at an enemy, beside a friend, backwards or away. Not one state number differs from the first tick to the last. A small ship's search for a lively way read what such a look had left
    [Theory, Trait("Category", "Play")]
    [InlineData("five-wasps", 9)] [InlineData("five-wasps", 10)] [InlineData("five-wasps", 20)] [InlineData("night-shift", 5)] [InlineData("thunderheads", 8)]
    public void APointerThatNeverRests(string fight, int seed)
    {
        var f = SpaceFight.Load(Design, fight);
        // the searches get a sixth of their time a tick, so each waits for its next turn many times and a look comes in between: with all of it 72 whole battles did not find the fault, that is how seldom they wait; so the first three parted at once
        var slow = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { PlanStepsPerTick = 1000 });
        SB[] two = Enumerable.Range(0, 2).Select(_ => SB.Create(f.Scene(Design, slow, (ulong)seed), slow, (ulong)seed)).ToArray();
        var led = two.Select(_ => new ISpaceCommander[] { new SimpleEnemy(f.Side), new ComputerAdmiral(1 - f.Side, AdmiralGrade.Normal, (ulong)seed) }).ToArray();
        GameRng hand = new((ulong)seed + 100);
        var orders = new List<SpaceOrder>(); IReadOnlyList<SpacePreview?>? shown = null;
        int asked = 0, rests = 0, kind = 0; long x = 0, y = 0; int[] mine = Array.Empty<int>();
        while (two[0].Result == null)
        {
            for (int k = 0; k < 2; k++) { two[k].Step(); foreach (var who in led[k]) foreach (var o in who.Think(two[k].View(who == led[k][0] ? f.Side : 1 - f.Side))) two[k].Submit(o); }
            Assert.True(two[0].StateHash() == two[1].StateHash(), $"a look changed the battle at tick {two[0].Tick}, {asked} looks before it");
            var v = two[1].View(f.Side);
            if (rests-- <= 0)
            {
                var own = v.Ships.Where(q => q.Side == f.Side).Select(q => q.Id).Concat(v.Fighters.Where(q => q.Side == f.Side && q.Motion != null).Select(q => q.Id)).ToList();
                if (own.Count == 0) continue;
                mine = Enumerable.Range(0, hand.NextInt(1, 3)).Select(_ => own[hand.NextInt(0, own.Count - 1)]).Distinct().ToArray();
                (rests, kind, x, y, shown) = (hand.NextInt(1, 40), hand.NextInt(0, 7), hand.NextInt(-6000, 6000) * M, hand.NextInt(-6000, 6000) * M, null);
            }
            (x, y) = (x + hand.NextInt(-100, 100) * M, y + hand.NextInt(-100, 100) * M);
            var foes = v.Ships.Where(q => q.Side != f.Side).Select(q => q.Id).ToList(); var friends = v.Ships.Where(q => q.Side == f.Side && !mine.Contains(q.Id)).Select(q => q.Id).ToList();
            int foe = foes.Count == 0 ? -1 : foes[rests % foes.Count], friend = friends.Count == 0 ? -1 : friends[rests % friends.Count];
            orders.Clear();
            foreach (int s in mine)
                orders.Add(kind switch
                {
                    <= 3 when foe >= 0 => SpaceOrder.Attack(s, foe),
                    4 when friend >= 0 => SpaceOrder.Escort(s, friend, rests * 9 * Deg),
                    5 when s < two[1].Ships.Count => SpaceOrder.Back(s, x, y),
                    6 when s < two[1].Ships.Count => SpaceOrder.Retreat(s, (x, y)),
                    _ => SpaceOrder.Move(s, (x, y), (y, x)),
                });
            shown = two[1].Preview(orders, shown); asked++;
        }
        output.WriteLine($"{fight} {seed}: {two[0].Tick / 10} s, {asked} looks");
        Assert.True(asked > 1000, $"{asked} looks");
    }

    // m7-space-battle T141: an order a tenth of a second late, or other rules: it says where it parts. A file goes there and back
    [Fact]
    public void ItSaysWhereItParts()
    {
        var b = SB.Create(Scene("five-wasps"), Real, 4);
        var led = new ISpaceCommander[] { new BigPlayer(), new SimpleEnemy(1) };
        while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        b.Record.Version = "build 23,\nfirst fight";
        string file = Path.Combine(Path.GetTempPath(), $"space-record-{Environment.ProcessId}.txt");
        try
        {
            b.Record.Write(file);
            var read = SpaceRecord.Read(file);
            Assert.Equal(("five-wasps", 0UL, 4UL, "build 23, first fight", b.Tick), (read.Scene, read.Start, read.Dice, read.Version, read.Ticks));
            Assert.Equal(b.Record.Lines(), read.Lines());
        }
        finally { File.Delete(file); }

        var lines = b.Record.Lines().ToList();
        int at = lines.FindIndex(l => l.StartsWith("order ") && l.Contains(" Attack 0 2 "));
        int tick = int.Parse(lines[at].Split(' ')[1]);
        lines[at] = lines[at].Replace($"order {tick} ", $"order {tick + 1} ");
        var late = SpaceRecord.Of(lines);
        late.Again(Design, Real);
        Assert.InRange(late.PartsAt!.Value, tick + 1, tick + 100);

        var other = SpaceRecord.Of(b.Record.Lines());
        other.Again(Design, With(p => p with { CiwsThinPercent = p.CiwsThinPercent + 1 }));
        Assert.Equal(0, other.PartsAt);

        // cut off in the middle: the same battle as far as it goes, and it says that the end is missing
        var half = SpaceRecord.Of(b.Record.Lines().SkipLast(3).ToList());
        half.Again(Design, Real);
        Assert.Null(half.PartsAt);
        Assert.True(b.Record.Whole && SpaceRecord.Of(b.Record.Lines()).Whole && !half.Whole);

        Assert.Throws<FormatException>(() => SpaceRecord.Of(new[] { "nothing" }));
        lines[at] = "order 12 -1 Attack zero";
        Assert.Contains($"line {at + 1}", Assert.Throws<FormatException>(() => SpaceRecord.Of(lines).Again(Design, Real)).Message);
    }
}
