using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>One tap on a mark for the whole fleet: the big ships come abreast, and nobody turns back or flies a circle to keep out of a friend. rule: m7-space-battle §35.2, §6.1 (order 184)</summary>
public class SpaceAbreastTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Calm = With(p => p with { DamagePercent = 0, RevealTicks = 0 }); // nobody is hurt, and a shot shows nobody
    private static readonly SpaceStart[] Fleet = { At("Edict", 0, -6500, 0), At("Mandate", 1900, -5500, 0), At("Decree", -1800, -5500, 0), At("Writ", 700, -4500, 0), At("Rake", 0, 5500, 90) };

    // m7-space-battle T654: four starts of What the Hand Left, everything chosen and one tap on the biggest mark after nine seconds, then never another order: in the first hundred seconds no big ship of ours that is more
    // than 5 km from its target has its back to it for as long as five seconds. Before, one that found a friend's place in its way turned round and flew a circle, or crept after the others: up to 30 s
    [Fact]
    public void NobodyTurnsItsBackForAFriend()
    {
        var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
        var fight = SpaceFight.All(Design).Single(f => f.Id == "what-the-hand-left");
        var starts = new ulong[] { 9, 14, 21, 302 };
        var longest = new (int Ticks, string What)[starts.Length];
        Parallel.For(0, starts.Length, k =>
        {
            var scene = fight.Scene(Design, real, starts[k]);
            var b = SB.Create(scene, real, starts[k], false, true);
            var foe = SpaceFight.Enemy(scene, 1 - fight.Side, AdmiralGrade.Normal, starts[k]);
            var away = new int[b.Ships.Count];
            while (b.Result == null && b.Tick < 1000)
            {
                b.Step(); b.DrainEvents();
                if (b.Tick == 88)
                {
                    var v = b.View(fight.Side);
                    var mark = v.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).First();
                    foreach (var o in SB.HuntTogether(v, v.Ships.Where(s => s.Side == fight.Side).Select(s => s.Id), mark.Id, _ => AttackManner.Close)) b.Submit(o);
                }
                foreach (var o in foe.Think(b.View(1 - fight.Side))) b.Submit(o);
                foreach (var s in b.Ships.Where(s => s.Side == fight.Side && !s.Class.Small))
                {
                    bool back = !s.Gone && !s.EnginesOut && s.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: >= 0 } o && o.Target < b.Ships.Count && Away(s.Motion, b.Ships[o.Target].Motion) > 5 * Km
                        && Math.Abs(SpaceMath.Delta(s.Motion.H, SpaceMath.Direction(b.Ships[o.Target].Motion.Xmm - s.Motion.Xmm, b.Ships[o.Target].Motion.Ymm - s.Motion.Ymm))) > 100 * SpaceMath.Degree;
                    away[s.Id] = back ? away[s.Id] + 1 : 0;
                    if (away[s.Id] > longest[k].Ticks) longest[k] = (away[s.Id], $"start {starts[k]}: {s.Class.Name} {s.Id} at {b.Tick / 10} s");
                }
            }
        });
        output.WriteLine(string.Join("; ", longest.Select(l => $"{l.Ticks / 10.0} s {l.What}")));
        Assert.All(longest, l => Assert.True(l.Ticks < 50, $"{l.What} has had its back to its target for {l.Ticks / 10.0} s"));
    }

    private static List<(long X, long Y)> Places(SB b, params int[] ships)
    {
        var orders = b.Hunt(ships, 4);
        IReadOnlyList<SpacePreview?>? shown = null;
        for (int k = 0; k < 40 && (k < 4 || shown!.Any(p => p is { Searching: true })); k++) shown = b.Preview(orders, shown);
        Assert.All(shown!, p => Assert.NotNull(p?.Plan));
        return shown!.Select(p => (p!.Plan!.Rest.Xmm, p.Plan.Rest.Ymm)).ToList();
    }

    // m7-space-battle T665: big ships that hunt one enemy together are shown, and fly, to places side by side at its mark, in the order in which they lie now, none within half of both lengths of the next; one that hunts alone
    // goes to the mark itself, and so does a small one
    [Fact]
    public void BigShipsHuntAbreast()
    {
        var b = Fight(Calm, 1, Open, Fleet);
        b.Step();
        var at = Places(b, 0, 1, 2, 3);
        output.WriteLine(string.Join(" ", at.Select(p => $"({p.X / M}, {p.Y / M})")));
        Assert.True(at[2].X < at[0].X && at[0].X < at[1].X, $"they cross: {string.Join(" ", at)}");
        foreach (var (i, j) in new[] { (0, 1), (0, 2), (1, 2) })
            Assert.True(SpaceMath.Length(at[i].X - at[j].X, at[i].Y - at[j].Y) >= (b.Ships[i].Class.LengthMm + b.Ships[j].Class.LengthMm) / 2, $"{b.Ships[i].Class.Name} and {b.Ships[j].Class.Name} lie in one another");
        var mark = b.View(0).Marks.Single(m => m.Id == 4).Motion;
        Assert.All(at, p => Assert.True(SpaceMath.Length(p.X - mark.Xmm, p.Y - mark.Ymm) < 2500 * M, $"{p} is far from the mark"));
        Assert.True(SpaceMath.Length(at[3].X - mark.Xmm, at[3].Y - mark.Ymm) < 500 * M, "the Writ is no part of the line");
        foreach (int i in new[] { 0, 1, 2 })
        {
            var alone = Places(b, i)[0];
            Assert.True(SpaceMath.Length(alone.X - mark.Xmm, alone.Y - mark.Ymm) < 200 * M, $"{b.Ships[i].Class.Name} alone goes to {alone}");
        }
        foreach (var o in b.Hunt(new[] { 0, 1, 2, 3 }, 4)) b.Submit(o);
        for (int k = 0; k < 300; k++) b.Step();
        for (int i = 0; i < 3; i++)
        {
            var rest = b.Ships[i].CurrentPlan!.Rest;
            Assert.True(SpaceMath.Length(rest.Xmm - at[i].X, rest.Ymm - at[i].Y) < 400 * M, $"{b.Ships[i].Class.Name} was shown {at[i]} and flies to {(rest.Xmm, rest.Ymm)}");
        }
    }
}
