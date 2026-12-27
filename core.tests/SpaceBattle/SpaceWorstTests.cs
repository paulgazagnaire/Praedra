using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The mark on the enemy that does the most harm. Rule sheet: m7-space-battle §17.7.</summary>
public class SpaceWorstTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T703 (§17.7, the Admiral's order 209): two named fights to their end, both sides. Every second the mark is on an enemy in sight or nowhere. As long as they have done next to nothing it is on the big one whose guns
    // threaten most, never on a small one; from then on nobody in sight has done half as much again in the last twenty seconds, counted here from the books of every ship and squadron, unless the mark came less than five seconds ago
    [Theory, InlineData("what-the-hand-left", 2), InlineData("rose-weather", 1)]
    public void TheMarkIsOnTheOneThatDoesTheMostHarm(string id, int n)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id); var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true);
        ISpaceCommander[] lead = { new SimpleEnemy(0), new SimpleEnemy(1) };
        var done = new Dictionary<int, long>(); var harm = b.Ships.Select(_ => new List<(int Tick, long By)>()).ToArray();
        var was = new[] { -1, -1 }; var since = new int[2]; int byGuns = 0, byHarm = 0, moved = 0;
        while (b.Result == null)
        {
            b.Step();
            foreach (var u in b.Ships.Concat(b.Fighters)) // what each did in this tick; a squadron's counts for the ship it flies from
            {
                long all = u.Tally.ShieldDone + u.Tally.HullDone, more = all - done.GetValueOrDefault(u.Id); done[u.Id] = all;
                int from = u.Squadron == null ? u.Id : u.Carrier; if (more > 0 && from >= 0) harm[from].Add((b.Tick, more));
            }
            for (int side = 0; side < 2; side++)
            {
                var v = b.View(side); foreach (var o in lead[side].Think(v)) b.Submit(o);
                if (b.Tick % 10 != 0) { Assert.Equal(was[side], v.Worst); continue; }
                var seen = v.Ships.Where(s => s.Side != side).ToList();
                long Lately(int ship) => harm[ship].Where(h => h.Tick >= b.Tick - 190).Sum(h => h.By);
                long all = seen.Sum(s => Lately(s.Id));
                if (v.Worst != was[side])
                {
                    if (was[side] >= 0 && seen.Exists(s => s.Id == was[side])) { moved++; Assert.True(b.Tick - since[side] >= 50, $"{b.Tick}: it jumps"); }
                    (was[side], since[side]) = (v.Worst, b.Tick);
                }
                if (v.Worst < 0) { Assert.True(all < 100_000 && seen.All(s => s.Class.Small), $"{b.Tick}: nobody is marked, and {all} harm was done"); continue; }
                Assert.Contains(seen, s => s.Id == v.Worst);
                Assert.Equal(all >= 100_000 ? Lately(v.Worst) : 0, v.WorstHarm);
                if (b.Tick - since[side] < 50) continue;
                if (all >= 100_000) { byHarm++; Assert.All(seen, s => Assert.True(Lately(s.Id) * 100 < Lately(v.Worst) * 150 || s.Id == v.Worst, $"{b.Tick}: {s.Class.Name} did {Lately(s.Id)}, the marked {v.Ship(v.Worst)!.Class.Name} {Lately(v.Worst)}")); }
                else
                {
                    byGuns++; var own = v.Ships.Where(s => s.Side == side).Select(s => s.Fighting).ToList(); long Guns(ShipView s) => SpaceDamage.Threat(Real, s.Fighting, own);
                    Assert.False(v.Ship(v.Worst)!.Class.Small); Assert.All(seen.Where(s => !s.Class.Small && s.Id != v.Worst), s => Assert.True(Guns(s) * 100 < Guns(v.Ship(v.Worst)!) * 150));
                }
            }
        }
        output.WriteLine($"{byGuns} s by guns, {byHarm} s by harm, it moved {moved} times in {b.Tick / 10} s");
        Assert.True(byGuns > 10 && byHarm > 100 && moved > 0);
    }
}
