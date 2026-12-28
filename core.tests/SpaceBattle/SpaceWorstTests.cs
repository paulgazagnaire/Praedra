using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The mark on the enemy that does the most harm. Rule sheet: m7-space-battle §17.7.</summary>
public class SpaceWorstTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T703 (§17.7, the Admiral's order 209): two named fights to their end, both sides, every tick. The mark is on an enemy in sight or nowhere, and it moves only once a second, and until they have done harm also when an enemy comes into
    // sight. As long as they have done next to nothing it is on the big one whose guns threaten most, never on a small one, from the first look on. From then on nobody in sight has done half as much again in the last
    // twenty seconds, unless the mark came less than five seconds ago, and it is never on one that has hit nobody for ten. All counted here from the books of every ship and squadron, and only what that side can know:
    // nothing by a shooter out of its sight, and nothing for a ship by a squadron that it did not see start there
    [Theory, InlineData("what-the-hand-left", 2), InlineData("rose-weather", 1), InlineData("thunderheads", 1), InlineData("night-shift", 1)]
    public void TheMarkIsOnTheOneThatDoesTheMostHarm(string id, int n)
    {
        var fight = SpaceFight.All(Design).Single(f => f.Id == id); var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true);
        ISpaceCommander[] lead = { new SimpleEnemy(0), new SimpleEnemy(1) };
        var units = b.Ships.Concat(b.Fighters).ToList(); var done = new long[units.Count]; var known = new bool[units.Count]; var aboard = units.Select(u => u.Squadron?.State != FighterState.Launching).ToArray();
        var harm = b.Ships.Select(_ => new List<(int Tick, long By)>()).ToArray(); var doubt = b.Ships.Select(_ => -1000).ToArray();
        var before = new[] { new HashSet<int>(), new HashSet<int>() }; var was = new[] { -1, -1 }; var since = new int[2]; var met = new bool[2]; int byGuns = 0, byHarm = 0, moved = 0, atOnce = 0, unseen = 0, strange = 0;
        while (b.Result == null)
        {
            b.Step();
            for (int side = 0; side < 2; side++)
            {
                var v = b.View(side); foreach (var o in lead[side].Think(v)) b.Submit(o);
                var now = v.Ships.Select(s => s.Id).Concat(v.Fighters.Select(f => f.Id)).ToHashSet();
                foreach (var u in units.Where(u => u.Side != side))
                {
                    if (u.Squadron is { } q) { if (aboard[u.Id] && q.State == FighterState.Launching) known[u.Id] = before[side].Contains(q.Carrier); aboard[u.Id] = q.State != FighterState.Launching; }
                    long all = u.Tally.ShieldDone + u.Tally.HullDone, more = all - done[u.Id]; done[u.Id] = all; if (more == 0) continue;
                    int from = u.Squadron?.Carrier ?? u.Id;
                    if (u.Gone) { if (from >= 0) doubt[from] = b.Tick; } // it was shot down in this tick, before or after it hit
                    else if (!now.Contains(u.Id)) unseen++;
                    else if (u.Squadron != null && !known[u.Id]) strange++;
                    else harm[from].Add((b.Tick, more));
                }
                var seen = v.Ships.Where(s => s.Side != side).ToList(); bool came = seen.Exists(s => !before[side].Contains(s.Id)); before[side] = now; if (met[side]) came = false; // in a lull ships blink in the fog
                if (v.Worst >= 0) Assert.Contains(seen, s => s.Id == v.Worst); else Assert.Equal(0, v.WorstHarm);
                if (b.Tick % 10 != 0 && !came) { Assert.True(v.Worst == was[side] || v.Worst < 0 && !now.Contains(was[side]), $"{b.Tick}: it moves between two looks"); continue; }
                long Since(int ship, int s) => harm[ship].Where(h => h.Tick > ((b.Tick + 9) / 10 - s) * 10).Sum(h => h.By);
                long Lately(int ship) => Since(ship, 10) > 0 ? Since(ship, 20) : 0;
                long sum = seen.Sum(s => Lately(s.Id)); bool shot = sum >= 100_000, sure = seen.All(s => b.Tick - doubt[s.Id] > 200); met[side] |= shot;
                var own = v.Ships.Where(s => s.Side == side).Select(s => s.Fighting).ToList(); long Of(ShipView s) => shot ? Lately(s.Id) : s.Class.Small ? 0 : SpaceDamage.Threat(Real, s.Fighting, own);
                if (v.Worst != was[side])
                {
                    if (sure && seen.Find(s => s.Id == was[side]) is { } old && Of(old) > 0) { moved++; Assert.True(!met[side] || b.Tick - since[side] >= 50, $"{b.Tick}: it jumps"); if (b.Tick % 10 != 0) atOnce++; }
                    (was[side], since[side]) = (v.Worst, b.Tick);
                }
                if (!sure) continue;
                if (v.Ship(v.Worst) is not { } marked) { Assert.All(seen, s => Assert.Equal(0, Of(s))); continue; }
                Assert.True(Of(marked) > 0, $"{b.Tick}: {marked.Class.Name} is marked and {(shot ? "has hit nobody for ten seconds" : "is small or unarmed")}");
                Assert.Equal(shot ? Lately(v.Worst) : 0, v.WorstHarm);
                if (shot) byHarm++; else byGuns++;
                if (met[side] && b.Tick - since[side] < 50) continue;
                Assert.All(seen, s => Assert.True(Of(s) * 100 < Of(marked) * 150 || s == marked, $"{b.Tick}: {s.Class.Name} {Of(s)}, the marked {marked.Class.Name} {Of(marked)}, {(shot ? "harm" : "guns")}"));
            }
        }
        output.WriteLine($"{byGuns} looks by guns, {byHarm} by harm, it moved {moved} times in {b.Tick / 10} s, {atOnce} of them at once; hits by somebody unseen {unseen}, by a squadron of nobody knows whom {strange}");
        Assert.True(byGuns > 10 && byHarm > 100 && moved > 0);
    }

    // m7-space-battle T703, second part: the moment at which the game stops, 0.9 s after the first enemy came into sight, in every named fight from three starts, both sides: whenever a big enemy is in sight one is marked,
    // and none beside it could do half as much again (the first hand-in had the wrong one in 5 of 65)
    [Fact]
    public void AtTheFirstStopItIsOnTheRightOne()
    {
        int stops = 0; var wrong = new List<string>();
        foreach (var (fight, n) in SpaceFight.All(Design).SelectMany(f => new[] { 1, 2, 3 }.Select(n => (f, n))))
        {
            var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, false); ISpaceCommander[] lead = { new SimpleEnemy(0), new SimpleEnemy(1) }; var first = new[] { -1, -1 };
            while (b.Result == null && b.Tick < 900 && (first.Min() < 0 || b.Tick < first.Max() + 9))
            {
                b.Step();
                for (int side = 0; side < 2; side++)
                {
                    var v = b.View(side); foreach (var o in lead[side].Think(v)) b.Submit(o);
                    if (first[side] < 0 && v.Ships.Any(s => s.Side != side)) first[side] = b.Tick;
                    if (first[side] < 0 || b.Tick != first[side] + 9 || v.WorstHarm > 0) continue;
                    var own = v.Ships.Where(s => s.Side == side).Select(s => s.Fighting).ToList(); long Guns(ShipView s) => SpaceDamage.Threat(Real, s.Fighting, own);
                    if (v.Ships.Where(s => s.Side != side && !s.Class.Small).MaxBy(Guns) is not { } best || Guns(best) == 0) continue;
                    stops++; if (v.Ship(v.Worst) is not { } marked || Guns(best) * 100 >= Guns(marked) * 150) wrong.Add($"{fight.Id} {n} side {side}: {v.Ship(v.Worst)?.Class.Name ?? "nobody"} and not {best.Class.Name}");
                }
            }
        }
        output.WriteLine($"{stops} stops");
        Assert.True(stops > 40); Assert.Empty(wrong);
    }
}
