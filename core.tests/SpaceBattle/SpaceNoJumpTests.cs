using System.Collections.Concurrent;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>
/// Every tick a ship is where its own speed has brought it, to the last digit: nobody is moved to a way that begins somewhere else. A search that lasts many ticks once put its first request back at the end: the way that it found
/// after that began where the ship had been, and it jumped there, or the battle stopped when that way was over already. rule: m7-space-battle §4.1
/// </summary>
public class SpaceNoJumpTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static readonly SpaceFight[] Led = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();

    /// <summary>One tick; says who has jumped, and how far. Whoever comes out of the Deep in this tick comes from nowhere (§32).</summary>
    private static string Step(SB b)
    {
        var was = b.Ships.Select(s => (s.M, s.InDeep)).ToArray();
        b.Step();
        string all = "";
        foreach (var s in b.Ships)
        {
            if (s.Gone || s.Id >= was.Length || was[s.Id].InDeep) continue;
            long x = s.M.X - was[s.Id].M.X - s.M.VX, y = s.M.Y - was[s.Id].M.Y - s.M.VY;
            if (x != 0 || y != 0) all += $" {s.Class.Name} {s.Id} at tick {b.Tick}: {SpaceMath.Length(x / 1000, y / 1000) / 1000} m;";
        }
        return all;
    }

    // m7-space-battle T721: a big ship is sent from behind at an Ark that lies still among the rocks of The Canyon. It does not jump on its way: before the cure it did, by 377, 306, 282 and 134 m in these four starts
    [Theory]
    [InlineData("Decree II", 4000, 2000, 315)]
    [InlineData("Mandate", 4000, 0, 315)]
    [InlineData("Decree II", 2000, 2000, 315)]
    [InlineData("Mandate", 0, 0, 315)]
    public void AShipSentBehindAnEnemyAtRestDoesNotJump(string who, long xM, long yM, int heading)
    {
        var data = With(p => p with { Guns = false, Fog = false, GoInShieldPercent = 0 });
        var b = Fight(data, 1, Led.Single(f => f.Id == "the-canyon").Scene(Design, data, 1) with { Task = null }, At("Ark", xM, yM, heading), At(who, -5500, -3000, 0));
        b.Submit(SpaceOrder.Stop(0)); b.Submit(SpaceOrder.Attack(1, 0, AttackManner.FromBehind));
        for (int k = 0; k < 300; k++) Assert.Equal("", Step(b));
    }

    // m7-space-battle T722: nobody jumps in any fight of the list, led by the simple leader, whose big ships attack from behind or as they always do. The start with which it was found is in it: The Canyon, number 5, from behind,
    // where the battle stopped after 178 s. Before the cure somebody jumped in 9 of the 16 fights from behind (Five Wasps has no fleets and is not in it), first by up to 656 m, and in none of the others
    [Fact, Trait("Category", "Play")]
    public void NobodyJumpsInTheFightsOfTheList()
    {
        var jobs = Led.SelectMany(f => new (SpaceFight Fight, ulong Number, bool Behind)[] { (f, f.Id == "the-canyon" ? 5UL : 1UL, true), (f, 2, false) }).ToArray();
        var bad = new ConcurrentBag<string>();
        Parallel.ForEach(jobs, job =>
        {
            var b = SB.Create(job.Fight.Scene(Design, Real, job.Number), Real, job.Number, false, true); int side = job.Fight.Side;
            var you = new SimpleEnemy(side); var they = new ComputerAdmiral(1 - side, AdmiralGrade.Normal, job.Number + 1_000_003);
            while (b.Result == null)
            {
                if (Step(b) is { Length: > 0 } jump) { bad.Add($"{job.Fight.Id} {job.Number}{(job.Behind ? " from behind" : "")}:{jump}"); return; }
                foreach (var o in you.Think(b.View(side))) b.Submit(job.Behind && o.Kind == SpaceOrderKind.Attack && b.Ships.Any(s => s.Id == o.Ship && !s.Class.Small) ? o with { Manner = AttackManner.FromBehind } : o);
                foreach (var o in they.Think(b.View(1 - side))) b.Submit(o);
            }
        });
        foreach (string x in bad.Order()) output.WriteLine(x);
        Assert.Empty(bad);
    }
}
