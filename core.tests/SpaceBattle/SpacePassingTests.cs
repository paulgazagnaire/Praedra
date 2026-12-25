using System.Collections.Concurrent;
using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Friends pass over and under one another, and the two dials of speed and turning. rule: m7-space-battle §3, §6.1 (order 123)</summary>
public class SpacePassingTests
{
    private readonly ITestOutputHelper _out;
    public SpacePassingTests(ITestOutputHelper output) => _out = output;

    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceFleet[] Fleets = new[]
    {
        "Mandate+Decree+Warrant*2+Subpoena+Writ*2", "Homeward+Rake+Shiv+Grudge+Dodger*2+Wasp",
        "Edict+Mandate+Decree*2+Injunction+Writ*3", "Barricade+Homeward+Rake+Grudge+Hauler+Barge+Wasp*2",
        "Mandate+Warrant*2+Bond+Bond II", "Rake+Grudge+Dodger*2+Wasp",
    }.Select(SpaceFleet.Parse).ToArray();

    private const int Longest = 2400, ThereM = 400, BesideM = 1500; // it is there so near its place, or lies so near it because a friend has the place itself

    // m7-space-battle T441: one click for a whole fleet, 3.4 km to the side or 5.5 km ahead, on four grounds, 320 ships, nobody shoots. Each is there hardly later than it would be if it were alone in space
    // (its friends no hindrance to it, PassM 0): at most one in fifty is more than 30 s late (1 and 2 of 160 when this was written), and one in eight waits for a friend for 10 s (2 and 17). With a clear space of
    // a kilometre under way (PassM -1) 17 and 20 of 160 were late and 24 and 42 waited
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneClickMovesAWholeFleet(bool aside)
    {
        var (as_, alone) = (With(p => p), With(p => p with { PassM = 0 }));
        var ships = new ConcurrentBag<(int Late, int Waits)>();
        var jobs = from g in new[] { "yard", "shallows", "belt", "rings" } from f in Enumerable.Range(0, Fleets.Length) select (g, f);
        Parallel.ForEach(jobs, j =>
        {
            int side = j.f % 2;
            var scene = SpaceScene.Of(SpaceGround.Load(Design, j.g), Fleets[j.f - side], Fleets[j.f - side + 1], 1 - side, 3, as_);
            var (with, free) = (Fly(scene, as_, side, aside), Fly(scene, alone, side, aside));
            foreach (int id in with.Keys) if (free[id].At < Longest) ships.Add((with[id].At - free[id].At, with[id].Waits));
        });
        var late = ships.Select(s => s.Late).Order().ToArray();
        string says = $"{ships.Count} ships, later than alone: half {late[late.Length / 2] / 10} s, three quarters {late[late.Length * 3 / 4] / 10} s, nine tenths {late[late.Length * 9 / 10] / 10} s; "
            + $"{late.Count(l => l > 300)} more than 30 s, {ships.Count(s => s.Waits >= 100)} wait 10 s or more";
        _out.WriteLine(says);
        Assert.True(ships.Count >= 140 && late.Count(l => l > 300) * 50 <= ships.Count && ships.Count(s => s.Waits >= 100) * 8 <= ships.Count, says);
    }

    private static Dictionary<int, (int At, int Waits)> Fly(SpaceScene scene, SpaceData data, int side, bool aside)
    {
        var b = SB.Create(scene with { Ships = scene.Ships.Select(s => s with { Escorts = -1 }).ToImmutableArray() }, data, 7, false, true);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        b.Step();
        var own = b.Ships.Where(s => s.Side == side).ToArray();
        var foes = b.Ships.Where(s => s.Side != side).ToArray();
        long dx = (foes.Sum(s => s.Motion.Xmm) / foes.Length - own.Sum(s => s.Motion.Xmm) / own.Length) / M, dy = (foes.Sum(s => s.Motion.Ymm) / foes.Length - own.Sum(s => s.Motion.Ymm) / own.Length) / M;
        long l = SpaceMath.Length(dx, dy);
        (long X, long Y) by = aside ? ((dy * 3300 + dx * 825) / l * M, (-dx * 3300 + dy * 825) / l * M) : (dx * 5500 / l * M, dy * 5500 / l * M);
        foreach (var o in Formation.InTurn(b.View(side), own.Select(s => SpaceOrder.Move(s.Id, (s.Motion.Xmm + by.X, s.Motion.Ymm + by.Y))).ToArray())) b.Submit(o);
        var goal = new Dictionary<int, (long X, long Y)>();
        var at = own.ToDictionary(s => s.Id, _ => (At: Longest, Waits: 0));
        while (b.Tick < Longest && b.Result == null && at.Values.Any(a => a.At == Longest))
        {
            b.Step();
            foreach (var s in own)
            {
                var (there, waits) = at[s.Id];
                if (there < Longest) continue;
                if (!goal.ContainsKey(s.Id) && s.CurrentOrder is { Points.Length: > 0 } o) goal[s.Id] = o.Points[^1];
                if (b.View(side).Ship(s.Id)!.WaitsFor != null) waits++;
                long off = goal.TryGetValue(s.Id, out var g) ? Away(s.Motion, g.X, g.Y) : long.MaxValue;
                at[s.Id] = (off < ThereM * M || off < BesideM * M && s.Motion.Speed == 0 && s.CurrentPlan == null ? b.Tick : Longest, waits);
            }
        }
        return at;
    }

    // m7-space-battle T442: the two dials (Paul, 2026-12-25): every ship is 15% faster at the top and turns a quarter in 100/120 of the time, and is at full speed as soon as before. Squadrons fly as they did
    [Fact]
    public void ShipsAreFasterAndSquadronsAreNot()
    {
        var (now, was) = (With(p => p), With(p => p with { ShipSpeedPercent = 100, ShipTurnPercent = 100 }));
        Assert.Equal((115, 120), (now.Params.ShipSpeedPercent, now.Params.ShipTurnPercent));
        foreach (var c in now.Classes)
        {
            var old = was[c.Name];
            if (c.Fighter != null) { Assert.Equal((old.TopSpeed, old.SwingRate, old.Push), (c.TopSpeed, c.SwingRate, c.Push)); continue; }
            Assert.InRange(c.TopSpeed * 1000L / old.TopSpeed, 1149, 1151);
            Assert.InRange(c.SwingRate * 1000L / old.SwingRate, 1190, 1215);
            Assert.InRange(c.TopSpeed * 1000L / c.Push, old.TopSpeed * 990L / old.Push, old.TopSpeed * 1010L / old.Push);
        }
    }
}
