using System.Collections.Immutable;
using System.Diagnostics;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A whole battle on the sand table: who wins and what is left of the ships, in a few thousandths of a second. rule: m7-space-battle §34</summary>
public class SpaceTableTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private static SpaceScene Meet(string ground, string hand, string collective, ulong n, int attacker = -1) => SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), attacker, n, Real);

    private static readonly string[] Grounds = { "belt", "drain", "graveyard", "harvested", "ice", "moon", "night", "rings", "shallows", "storm", "veil", "yard" };

    private static string Told(TableResult r) => $"{r.Winner} {r.Seconds} {string.Join(",", r.SquadronsGone)} {string.Join(" ", r.Ships.Select(s => $"{s.Class.Name} {s.Fate} {s.Hull} {string.Join("", s.Hits)} {s.GoneAt} {s.Done}"))}";

    // m7-space-battle T430: the same number gives the same battle to the last hit, another number another one
    [Fact]
    public void SameNumberSameBattle()
    {
        var scene = Meet("belt", "Mandate+Decree+Writ*2", "Rake*2+Wasp*2", 5);
        var told = Enumerable.Range(0, 20).Select(i => Told(TableBattle.Fight(scene, Real, (ulong)i))).ToList();
        Assert.Equal(told, Enumerable.Range(0, 20).Select(i => Told(TableBattle.Fight(scene, Real, (ulong)i))));
        Assert.Equal(20, told.Distinct().Count());
        int wins = told.Count(t => t.StartsWith('0'));
        Assert.InRange(wins, 1, 19); // even fleets: it is not always the same side
    }

    // m7-space-battle T431: what goes in comes out: a ship keeps its damage, gets none back, and whoever nobody shot at is as it was
    [Fact]
    public void DamageGoesInAndComesOut()
    {
        var scene = Meet("shallows", "Mandate+Decree+Writ*2", "Rake*2+Wasp*2", 8);
        int mandate = scene.Ships.IndexOf(scene.Ships.First(s => s.Class == "Mandate"));
        scene = scene with { Ships = scene.Ships.SetItem(mandate, scene.Ships[mandate] with { HullMilli = 900_000, Hits = ImmutableArray.Create(1, 2, 3, 1, 2) }) };
        for (ulong n = 0; n < 40; n++)
        {
            var r = TableBattle.Fight(scene, Real, n);
            var hurt = r.Ships[mandate];
            Assert.InRange(hurt.Hull, 0, 900_000);
            foreach (var (was, now) in scene.Ships[mandate].Hits.Zip(hurt.Hits)) Assert.InRange(now, was, SpaceDamage.Broken);
            Assert.Equal(scene.Ships.Length, r.Ships.Length);
            foreach (var s in r.Ships)
            {
                Assert.InRange(s.Hull, s.Fate == ShipFate.Destroyed ? 0 : 1, s.Class.HullMilli);
                Assert.Equal(s.Fate == ShipFate.OnField, s.GoneAt < 0);
                Assert.True(s.GoneAt <= r.Seconds);
            }
            Assert.Contains(r.Ships, s => s.Done > 0);
        }
    }

    // m7-space-battle T432: whoever is clearly stronger wins, for either side, wherever they meet
    [Theory]
    [InlineData("Mandate+Decree+Writ*2", "Rake+Wasp*2", 0)]
    [InlineData("Decree+Writ", "Homeward+Rake+Dodger*2", 1)]
    [InlineData("Mandate*2+Decree*2+Writ*2", "Homeward+Grudge", 0)]
    [InlineData("Warrant+Writ", "Homeward*2+Wasp*2", 1)]
    public void TheStrongerSideWins(string hand, string collective, int side)
    {
        int won = 0, all = 0;
        foreach (string ground in new[] { "shallows", "belt", "ice", "moon" })
            for (ulong n = 1; n <= 10; n++) { all++; if (TableBattle.Fight(Meet(ground, hand, collective, n, attacker: 1 - (int)(n % 2)), Real, n).Winner == side) won++; }
        output.WriteLine($"{won} of {all}");
        Assert.True(won * 100 >= all * 85, $"{won} of {all}");
    }

    // m7-space-battle T433: no rock keeps two fleets apart: wherever they start, shells hit, and the battle ends long before the limit
    [Fact]
    public void NobodyIsStuckBehindARock()
    {
        var bad = new List<string>();
        foreach (string ground in Grounds)
            for (ulong n = 1; n <= 8; n++)
            {
                var r = TableBattle.Fight(Meet(ground, "Mandate+Decree+Warrant", "Homeward+Rake*2", n, (int)(n % 2)), Real, n);
                if (r.Winner < 0 || r.Seconds >= Real.Params.TickCap / 10 || r.Ships.All(s => s.Done == 0)) bad.Add($"{ground} {n}: {Told(r)}");
            }
        Assert.Empty(bad);
    }

    // m7-space-battle T434: whoever only leaves flies to the edge and jumps; with a dead jump drive it stays; and nobody sends an unhurt ship away
    [Fact]
    public void WhoLeavesIsGone()
    {
        var scene = Meet("shallows", "Mandate+Writ", "Hauler*2", 3, attacker: 0);
        var runs = Enumerable.Range(0, scene.Ships.Length).Where(i => scene.Ships[i].Class == "Hauler").ToImmutableSortedSet();
        var away = Enumerable.Range(0, 20).Select(n => TableBattle.Fight(scene, Real, (ulong)n, runs)).ToList();
        Assert.Contains(away, r => runs.Any(i => r.Ships[i].Fate == ShipFate.Left));
        Assert.All(away, r => Assert.All(r.Ships.Where((_, i) => !runs.Contains(i)), s => Assert.Equal(ShipFate.OnField, s.Fate)));
        Assert.All(away.SelectMany(r => runs.Where(i => r.Ships[i].Fate == ShipFate.Left).Select(i => r.Ships[i])), s => Assert.True(s.GoneAt * 10 > Real.Params.JumpTicks));
        int dead = runs.First();
        var stuck = scene with { Ships = scene.Ships.SetItem(dead, scene.Ships[dead] with { Hits = ImmutableArray.Create(0, 0, 0, 0, SpaceDamage.Broken) }) };
        for (ulong n = 0; n < 20; n++) Assert.True(TableBattle.Fight(stuck, Real, n, runs).Ships[dead] is { Fate: ShipFate.Destroyed } or { Fate: ShipFate.Left, GoneAt: >= 0 }); // it can only get away as whoever is helpless does
    }

    // m7-space-battle T435: two that can do nothing to each other part after the time without a fight, and nobody has won
    [Fact]
    public void NothingToFightWith()
    {
        var r = TableBattle.Fight(Meet("shallows", "Bond", "Mule", 2), SpaceFights.Toothless(Real), 1);
        Assert.Equal((-1, true), (r.Winner, r.Ships.All(s => s.Fate == ShipFate.OnField)));
        Assert.InRange(r.Seconds, Real.Params.NoFightTicks / 10 - 5, Real.Params.NoFightTicks / 10 + 10);
    }

    // m7-space-battle T447: who waits in the Deep is not in the battle, nor are the squadrons aboard: it comes 20 s after one is lost, to a side that has not given the field up, and else it is as it was
    [Fact]
    public void WhoWaitsIsNotThere()
    {
        SpaceScene With(string hand, string collective, string waits, ulong n) => Meet("shallows", hand, collective, n).WithReserve(0, SpaceFleet.Parse(waits).Ships, Real);
        int came = 0, won = 0, wonAlone = 0;
        for (ulong n = 0; n < 20; n++)
        {
            // one Mule that runs from eight Warrants: four more wait and have nothing to do
            var scene = With("Warrant*8", "Mule", "Mandate(Sickle*2)*4", n) with { MostSquadrons = 24 };
            var r = TableBattle.Fight(scene, Real, n, ImmutableSortedSet.Create(8));
            Assert.All(r.Ships.Skip(9), s => Assert.Equal((ShipFate.Waiting, Real["Mandate"].HullMilli, -1, 0L), (s.Fate, s.Hull, s.GoneAt, s.Done)));
            Assert.Equal(8, r.SquadronsGone.Length); Assert.All(r.SquadronsGone, at => Assert.Equal(-1, at));
            Assert.NotEqual(1, r.Winner);
            // eight Writs against three Rakes lose one after the other, and four Mandates come for them
            scene = With("Writ*8", "Rake*3", "Mandate*4", n); r = TableBattle.Fight(scene, Real, n);
            var there = r.Ships.Skip(11).Where(s => s.Fate != ShipFate.Waiting).ToList(); came += there.Count;
            Assert.True(there.Count <= r.Ships.Where((_, i) => i is < 8 or >= 11).Count(s => s.GoneAt >= 0 && s.GoneAt + Real.Params.ReliefTicks / 10 <= r.Seconds)); // also for one that came itself
            if (r.Winner == 0) won++;
            if (TableBattle.Fight(Meet("shallows", "Writ*8", "Rake*3", n), Real, n).Winner == 0) wonAlone++;
            // a side of which all leave gets nobody more
            r = TableBattle.Fight(scene, Real, n, Enumerable.Range(0, 8).ToImmutableSortedSet());
            Assert.All(r.Ships.Skip(11), s => Assert.Equal(ShipFate.Waiting, s.Fate));
        }
        output.WriteLine($"{came} of 80 came; won {won} of 20 with them, {wonAlone} without");
        Assert.True(came > 40 && won > wonAlone + 5, $"{came} came, {won} won, {wonAlone} without them");
    }

    // m7-space-battle T436: every squadron of the scene is told of, by its number; in a long fight some fall, and seldom all of both sides
    [Fact]
    public void SquadronsAreCounted()
    {
        int gone = 0, all = 0;
        for (ulong n = 0; n < 40; n++)
        {
            var scene = Meet("shallows", "Decree(Sickle Thresher)+Mandate(Sickle*2 Thresher*2)+Writ", "Ark(Fang Ox*2)+Rake+Mender(Fang)", n);
            var r = TableBattle.Fight(scene, Real, n);
            Assert.Equal(scene.AllSquadrons.Count(), r.SquadronsGone.Length);
            Assert.All(r.SquadronsGone, at => Assert.InRange(at, -1, r.Seconds));
            gone += r.SquadronsGone.Count(at => at >= 0); all += r.SquadronsGone.Length;
        }
        output.WriteLine($"{gone} of {all} squadrons lost");
        Assert.InRange(gone * 100 / all, 20, 90);
    }

    // m7-space-battle T437: the chance adds up over both sides, is high for the strong one, and is never "sure"
    [Fact]
    public void TheChance()
    {
        var even = Meet("shallows", "Mandate+Decree+Writ*2", "Rake*2+Wasp*2", 5);
        Assert.InRange(TableBattle.Chance(even, Real, 0, 1) + TableBattle.Chance(even, Real, 1, 1), 99, 101);
        var uneven = Meet("shallows", "Mandate*2+Decree+Writ*2", "Rake+Wasp", 5);
        Assert.InRange(TableBattle.Chance(uneven, Real, 0, 1), 90, 99);
        Assert.InRange(TableBattle.Chance(uneven, Real, 1, 1), 1, 10);
    }

    // m7-space-battle T438: a class without a number of its own fires as the table has it, and a row that nobody knows is refused
    [Fact]
    public void TheDialsAreRead()
    {
        Assert.Equal(100, Real.Table.FireOf(Real["Tender"]));
        Assert.All(Real.Table.Fire.Keys, k => Assert.True(Real.Has(k), k));
        string dir = Directory.CreateTempSubdirectory("dials").FullName;
        try
        {
            string file = Path.Combine(dir, TableDials.File), good = File.ReadAllText(Path.Combine(Design, TableDials.File));
            File.WriteAllText(file, good + "Fear,3,DEFAULT,test\n"); Assert.Throws<DataLoadException>(() => TableDials.Load(dir));
            File.WriteAllText(file, good.Replace("\nWing,", "\nWong,")); Assert.Throws<DataLoadException>(() => TableDials.Load(dir));
            File.WriteAllText(file, good); Assert.Equal(Real.Table.Wing, TableDials.Load(dir).Wing);
        }
        finally { Directory.Delete(dir, true); }
    }

    // m7-space-battle T439: sixteen ships and their squadrons in under 50 ms, by the clock of the machine that runs the test
    [Fact, Trait("Category", "Speed")]
    public void FastEnoughForADay()
    {
        var scene = Meet("belt", "Mandate*2+Decree*2+Tender+Writ*3", "Homeward*2+Rake*2+Ark+Wasp*3", 4);
        TableBattle.Fight(scene, Real, 0);
        var watch = Stopwatch.StartNew();
        for (ulong n = 1; n <= 40; n++) TableBattle.Fight(scene, Real, n);
        output.WriteLine($"{watch.Elapsed.TotalMilliseconds / 40:F1} ms");
        Assert.True(watch.ElapsedMilliseconds < 40 * 50, $"{watch.ElapsedMilliseconds / 40} ms");
    }

    private static int InEarnest(SpaceScene scene, ulong seed)
    {
        var b = SB.Create(scene, Real, seed, false, true); var heads = new[] { new ComputerAdmiral(0, AdmiralGrade.Normal, seed), new ComputerAdmiral(1, AdmiralGrade.Normal, seed + 1) };
        while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o); }
        return b.Result.Winner;
    }

    // m7-space-battle T440: uneven battles, fought in earnest by two Normal admirals and on the table: the same winner nine times of ten
    [Fact, Trait("Category", "Play")]
    public void TheSameWinnerAsInEarnest()
    {
        var pairs = new[] { ("Mandate+Decree+Writ*2", "Rake+Wasp*2"), ("Decree+Writ", "Homeward+Rake+Dodger*2"), ("Mandate*2+Decree*2+Writ*2", "Homeward+Grudge"), ("Warrant+Writ", "Homeward*2+Wasp*2"), ("Subpoena+Writ*2", "Rake*3"), ("Mandate+Statute+Writ", "Rake+Shiv*2") };
        var told = new string[24]; var same = new bool[24];
        Parallel.For(0, 24, i =>
        {
            var (hand, coll) = pairs[i % pairs.Length]; ulong n = (ulong)(100 + i);
            var scene = Meet(new[] { "shallows", "belt", "ice", "moon" }[i / pairs.Length], hand, coll, n, i / 2 % 2);
            int real = InEarnest(scene, n);
            int table = TableBattle.Chance(scene, Real, 0, n) >= 50 ? 0 : 1;
            same[i] = table == real; told[i] = $"{scene.Name}: {hand} v {coll}: in earnest {real}, on the table {table}";
        });
        foreach (string t in told) output.WriteLine(t);
        Assert.True(same.Count(s => s) >= 21, $"{same.Count(s => s)} of 24");
    }
}
