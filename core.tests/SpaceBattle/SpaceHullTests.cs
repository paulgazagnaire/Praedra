using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using System.Collections.Immutable;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A ship at its place takes the room of its own hull, length by width, turned as it lies, and 40 m of air. rule: m7-space-battle §6.1, §7.5 (order 127)</summary>
public class SpaceHullTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { StartLeastM = 100_000 }); // both sides start where the file of the place has them: room for a crowd between them

    private static SB Quiet(string place, string own, string foe, ulong seed)
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, place), SpaceFleet.Parse(own), SpaceFleet.Parse(foe), 1, seed, Real);
        var b = SB.Create(scene with { Ships = scene.Ships.Select(s => s with { Escorts = -1 }).ToImmutableArray() }, Real, seed, true, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        b.Step();
        return b;
    }

    // m7-space-battle T444: an Edict lies still, six ships are sent close round it, side by side and one behind the other: everybody lies within 25 m of its click, no hull touches another
    [Fact]
    public void SixClicksRoundAnEdict()
    {
        var b = Quiet("shallows", "Edict+Mandate+Decree+Injunction+Writ*3", "Rake*2", 3);
        var own = b.Ships.Where(s => s.Side == 0).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).ToList();
        var edict = own[0];
        int bow = SpaceMath.Direction(-edict.Motion.Xmm, -edict.Motion.Ymm);
        (long X, long Y) At(long right, long ahead, (long X, long Y) from) =>
            (from.X + (SpaceMath.Scale(ahead, SpaceMath.Sin(bow)) + SpaceMath.Scale(right, SpaceMath.Cos(bow))) * M, from.Y + (SpaceMath.Scale(ahead, SpaceMath.Cos(bow)) - SpaceMath.Scale(right, SpaceMath.Sin(bow))) * M);
        var middle = At(0, 3500, (edict.Motion.Xmm, edict.Motion.Ymm));
        var clicks = new (long, long)[] { (0, 0), (600, 200), (-600, 600), (560, -700), (-480, -200), (-480, -600), (600, 1000) }.Select(c => At(c.Item1, c.Item2, middle)).ToArray();
        for (int i = 0; i < own.Count; i++) b.Submit(SpaceOrder.Move(own[i].Id, clicks[i]) with { Facing = bow });
        for (int t = 0; t < 2400; t++) b.Step();
        for (int i = 0; i < own.Count; i++)
        {
            long off = Away(own[i].Motion, clicks[i].X, clicks[i].Y), air = own.Where(o => o != own[i]).Min(o => Air(own[i], o));
            output.WriteLine($"{own[i].Class.Name}: {off / M} m from its click, {air / M} m of air");
            Assert.True(own[i].Motion.Speed == 0 && off <= 25 * M && air > 0, $"{own[i].Class.Name}: {off / M} m from its click, {air / M} m of air, {own[i].Motion.Speed} mm a tick");
        }
    }

    // m7-space-battle T445: 24 fleets, every ship sent to a random place within 1.5 km of one point: in the end every one lies still, no hull lies over a friend's, and more than half of them lie where the click was
    [Fact]
    public void ACrowdOfClicks()
    {
        string[] places = ["shallows", "rings", "ice", "belt"], fleets = ["Decree+Decree II+Statute+Warrant*2+Writ", "Mandate*2+Injunction+Writ*2", "Mandate+Decree*2+Writ*2", "Edict+Mandate+Writ*2"];
        var off = new System.Collections.Concurrent.ConcurrentBag<long>();
        Parallel.For(0, 24, k =>
        {
            var b = Quiet(places[k % 4], fleets[k / 4 % 4], "Rake*2", (ulong)k + 1);
            var own = b.Ships.Where(s => s.Side == 0).ToList();
            var rng = new GameRng((ulong)k + 445);
            // 4 km on from the middle of the fleet towards the middle of the field
            long mx = (long)own.Average(s => s.Motion.Xmm), my = (long)own.Average(s => s.Motion.Ymm), far = SpaceMath.Length(mx, my);
            (long X, long Y) to = (mx - (long)(4000.0 * M * mx / far), my - (long)(4000.0 * M * my / far));
            var clicks = own.ToDictionary(s => s.Id, _ =>
            {
                int way = rng.NextInt(0, 359) * SpaceMath.Degree;
                long r = (long)(Math.Sqrt(rng.NextInt(0, 10_000) / 10_000.0) * 1500 * M);
                return (X: to.X + SpaceMath.Scale(r, SpaceMath.Sin(way)), Y: to.Y + SpaceMath.Scale(r, SpaceMath.Cos(way)));
            });
            foreach (var s in own) b.Submit(SpaceOrder.Move(s.Id, clicks[s.Id]));
            for (int t = 0; t < 2400; t++) b.Step();
            foreach (var s in own)
            {
                off.Add(Away(s.Motion, clicks[s.Id].X, clicks[s.Id].Y));
                long air = own.Where(o => o != s).Min(o => Air(s, o));
                Assert.True(s.Motion.Speed == 0 && air >= 0, $"{k}: {s.Class.Name} {s.Id}: {air / M} m of air, {s.Motion.Speed} mm a tick");
            }
        });
        var row = off.Order().ToList();
        output.WriteLine($"{row.Count} ships: {row[row.Count / 2] / M} m from the click in the middle, {row[row.Count * 9 / 10] / M} m nine tenths, {row.Count(o => o > 25 * M)} more than 25 m");
        Assert.True(row[row.Count / 2] <= 25 * M, $"{row[row.Count / 2] / M} m in the middle");
    }

    // m7-space-battle T446: the lines at which the middle of a ship may lie are those at which the hulls, worked out corner by corner, are the wanted air apart, whatever the two noses
    [Fact]
    public void TheHullsAreMeasuredRight()
    {
        var b = Quiet("shallows", "Edict+Mandate+Decree+Writ", "Rake*2", 3);
        var rng = new GameRng(446);
        for (int n = 0; n < 4000; n++)
        {
            var (p, q) = (b.Ships[rng.NextInt(0, 3)], b.Ships[rng.NextInt(0, 3)]);
            if (p == q) continue;
            p.M = new Motion { X = 0, Y = 0, H = rng.NextInt(0, 359) * SpaceMath.Degree };
            q.M = new Motion { X = (rng.NextInt(0, 3000) - 1500) * M * 1000, Y = (rng.NextInt(0, 3000) - 1500) * M * 1000, H = rng.NextInt(0, 359) * SpaceMath.Degree };
            long mine = Air(p, q), theirs = new Hulls(p.Class, p.M.H, q.Class, q.M.H).Air(p.M.Xmm - q.M.Xmm, p.M.Ymm - q.M.Ymm);
            Assert.True(Math.Abs(theirs - mine) <= 5, $"{n}: {p.Class.Name} {p.M.H / SpaceMath.Degree}, {q.Class.Name} {q.M.H / SpaceMath.Degree}, {(q.M.Xmm - p.M.Xmm) / M} {(q.M.Ymm - p.M.Ymm) / M}: {theirs} mm, corner by corner {mine}");
        }
    }
}
