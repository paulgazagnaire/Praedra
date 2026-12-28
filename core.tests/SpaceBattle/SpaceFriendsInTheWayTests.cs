using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Friends before the guns, with ships that really fly: nobody is nailed down, everybody has an order as a player gives it. rule: m7-space-battle §11.9, §12.15 (order 162)</summary>
public class SpaceFriendsInTheWayTests(ITestOutputHelper output)
{
    // off, nobody waits for a friend (§12.17, T617). And InsideTicks as before order 184: these scenes are about guns that wait while a friend flies along the whole ship that fires, over it or ahead of it in its own line, and
    // two big friends do not fly like that any more (§6.1, T643). And the hulls as big as before order 216: a Mandate at 65 of 100 no longer stands in the line of the one behind it
    private static readonly SpaceData Real = With(p => p with { Fog = false, FriendsStopShells = true, InsideTicks = -1, BoxPercent = 100 });

    /// <summary>What one ship did in a scene: shells fired and how many struck a friend, seconds in which it said that a friend stands in the way, and its longest wait in one go.</summary>
    private sealed record Did(string Name, int Turns, int Shells, int Own, double Waits, double Longest, double First, double Last);

    private static Did[] Fly(SB b, double seconds, Action<SB>? each = null)
    {
        int n = b.Ships.Count; var turns = new int[n]; var shells = new int[n]; var waits = new int[n]; var run = new int[n]; var longest = new int[n]; var first = new int[n]; var last = new int[n];
        for (int k = 0; k < seconds * 10 && b.Result == null; k++)
        {
            b.Step(); each?.Invoke(b);
            foreach (var s in b.Ships) if (!s.Gone) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; Array.Clear(s.Systems); } // everybody whole again, so that it can be looked at
            foreach (var e in b.DrainEvents()) if (e is TurnFired { Ways.IsEmpty: false } f && f.Ship < n) { turns[f.Ship]++; shells[f.Ship] += f.Ways.Length; if (first[f.Ship] == 0) first[f.Ship] = b.Tick; last[f.Ship] = b.Tick; }
            foreach (int side in new[] { 0, 1 })
                foreach (var v in b.View(side).Ships.Where(v => v.Side == side))
                    if (v.FriendInTheWay >= 0) { waits[v.Id]++; longest[v.Id] = Math.Max(longest[v.Id], ++run[v.Id]); } else run[v.Id] = 0;
        }
        return b.Ships.Select(s => new Did(s.Class.Name, turns[s.Id], shells[s.Id], s.Tally.OwnHits, waits[s.Id] / 10.0, longest[s.Id] / 10.0, first[s.Id] / 10.0, last[s.Id] / 10.0)).ToArray();
    }

    private void Say(string what, IEnumerable<Did> all) { output.WriteLine(what); foreach (var d in all) output.WriteLine($"   {d.Name,-10} turns {d.Turns,4} shells {d.Shells,4} own {d.Own,3} waits {d.Waits,6:F1} s, longest {d.Longest,5:F1}, first {d.First:F1}, last {d.Last:F1}"); }

    /// <summary>A Mandate that lies still and shoots at a Barricade 3 km off, for 90 s, and a friend that flies past; Alone: the same without that friend.</summary>
    private static (Did With, Did Alone, double From, double To) Past(string who, long startX, long y, ulong n)
    {
        SB Scene(params SpaceStart[] more) => Fight(Real, n, Open, new[] { At("Mandate", 0, 0, 90), At("Barricade", 0, 3000, 270) }.Concat(more).ToArray());
        var b = Scene(At(who, startX, y, 90));
        b.Submit(SpaceOrder.Move(2, (5000 * M, y * M)));
        double from = 0, to = 0; long near = b.Ships[2].Class.LengthMm / 2 / M + 200; // its hull, and a little more: the turrets of a Mandate stand up to 400 m from its middle
        var all = Fly(b, 90, x => { long wx = x.Ships[2].M.Xmm / M; if (from == 0 && wx > -near - 450) from = x.Tick / 10.0; if (to == 0 && wx > near + 450) to = x.Tick / 10.0; });
        return (all[0], Fly(Scene(), 90)[0], from, to);
    }

    // m7-space-battle T580: two Mandates one behind the other, both told to attack the Barricade ahead. The second one does not shoot through the first: it says that a friend stands in the way, finds a free line within
    // three quarters of a minute, and then does its part
    [Theory]
    [InlineData(1500, 1)] [InlineData(1500, 2)] [InlineData(2500, 1)] [InlineData(2500, 2)]
    public void TwoOneBehindTheOther(int gap, int n)
    {
        var b = Fight(Real, (ulong)n, Open, At("Mandate", 0, 0, 0), At("Mandate", 0, -gap, 0), At("Barricade", 0, 5500, 180));
        b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Attack(1, 2));
        var all = Fly(b, 120); Say($"{gap} m behind", all);
        Assert.All(all, d => Assert.Equal(0, d.Own));
        Assert.True(all[1].Waits > 5 && all[1].Longest < 45, $"{all[1]}");
        Assert.True(all[1].Shells * 3 >= all[0].Shells, $"{all[1]} beside {all[0]}");
    }

    // m7-space-battle T581: a friend flies across the line of fire, half way to the target. Nobody strikes it; the guns wait only while it is there, and what they lose is no more than that
    [Theory]
    [InlineData("Writ", 1)] [InlineData("Writ", 2)] [InlineData("Warrant", 1)] [InlineData("Warrant", 2)] [InlineData("Statute", 1)]
    public void OneFliesAcross(string who, int n)
    {
        var (d, alone, from, to) = Past(who, -4000, 1500, (ulong)n);
        output.WriteLine($"{who} there from {from:F1} to {to:F1} s: {d}; alone {alone}");
        Assert.Equal(0, d.Own);
        Assert.InRange(d.Waits, who == "Writ" ? 0 : 1, to - from); // a Writ is too short to stand before half of the turrets for two seconds: a few wait, and nothing is said (the Admiral, 2026-12-26 17:28)
        Assert.True(d.First < from && d.Last > to + 5, $"{d}");
        Assert.True(d.Shells * 100 >= alone.Shells * 80, $"{d} beside {alone}");
    }

    // m7-space-battle T582: a friend flies over the ship that fires. Whoever lies over it is in nobody's way: it goes on as if it were alone, and strikes nobody
    [Theory]
    [InlineData("Writ", 1)] [InlineData("Warrant", 1)] [InlineData("Statute", 1)] [InlineData("Statute", 2)]
    public void OneFliesOver(string who, int n)
    {
        var (d, alone, _, _) = Past(who, -2500, 0, (ulong)n);
        output.WriteLine($"{who}: {d}; alone {alone}");
        Assert.Equal((0, 0.0), (d.Own, d.Waits));
        Assert.True(d.Shells * 100 >= alone.Shells * 95, $"{d} beside {alone}");
    }

    // m7-space-battle T583: a chase in one line, the one that runs, a friend, and behind that a Mandate. The Mandate does not shoot into the stern of its friend; it says why it is silent, and is past that within 25 s
    [Theory]
    [InlineData("Barricade", "Warrant")] [InlineData("Barricade", "Statute")] [InlineData("Jubilee", "Warrant")] [InlineData("Mule", "Statute")]
    public void AFriendIsBetweenInAChase(string prey, string between)
    {
        for (ulong n = 1; n <= 3; n++)
        {
            var b = Fight(Real, n, Open, At("Mandate", 0, -5000, 0), At(between, 0, -3500, 0), At(prey, 0, -1200, 0));
            b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Attack(1, 2)); b.Submit(SpaceOrder.Move(2, (0L, 11_000 * M)));
            var all = Fly(b, 100); Say($"start {n}", all);
            Assert.Equal((0, 0), (all[0].Own, all[1].Own));
            Assert.True(all[0].Waits > 5 && all[0].First is > 0 and < 25, $"{all[0]}");
        }
    }
}
