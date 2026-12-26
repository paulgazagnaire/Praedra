using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>What whoever reckons ahead believes about shells that fly straight on (sheet §12.16), and friends in the line of fire on the sand table (§11.9, §30.2).</summary>
public class SpaceOddsTests(ITestOutputHelper output)
{
    private const int Hand = 0, Foe = 1;
    private static readonly SpaceData Real = With(p => p with { RealShells = true });

    // m7-space-battle T567: whole battles between the simple leaders: how many heavy and pulse shells strike whom they were meant for, and how many the reckoning says; together, near and far, at small ships and at big ones
    [Fact]
    public void TheReckoningAgreesWithTheShells()
    {
        const int Starts = 2, Near = 0, Far = 1, Small = 2, Big = 3, All = 4;
        var fights = new[] { "what-the-hand-left", "five-wasps", "the-canyon", "burn-the-books" };
        var fired = new long[5]; var struck = new long[5]; var said = new long[5];
        Parallel.For(0, fights.Length * Starts, k => // only sums, so the order in which the battles are fought changes nothing
        {
            var scene = SpaceFight.Load(Path.Combine(TestData.RepoRoot, "data", "design"), fights[k % fights.Length]).Scene(Path.Combine(TestData.RepoRoot, "data", "design"), Real, (ulong)(k / fights.Length + 1));
            var b = SB.Create(scene, Real, (ulong)(k / fights.Length + 1), false, true);
            var heads = new[] { new SimpleEnemy(0), new SimpleEnemy(1) }; var turns = new Dictionary<int, (int Target, bool Near, bool Small)>(); // lookup only
            while (b.Result == null)
            {
                b.Step();
                foreach (var head in heads) foreach (var o in head.Think(b.View(Array.IndexOf(heads, head)))) b.Submit(o);
                foreach (var e in b.DrainEvents())
                    if (e is TurnFired { Ways.Length: > 0 } t && t.Target < b.Ships.Count)
                    {
                        SpaceShip s = b.Ships[t.Ship], x = b.Ships[t.Target];
                        long gap = SB.Gap(s.Class, s.M, x.Class, x.M), odds = ShellOdds.Milli(Real.Params, t.Gun, x.Class, ShotLine.Of(s.M, x.M, gap));
                        turns[t.N] = (t.Target, gap < 2_000_000, x.Class.Small);
                        foreach (int i in Kinds(turns[t.N])) { Interlocked.Add(ref fired[i], t.Ways.Length); Interlocked.Add(ref said[i], t.Ways.Length * odds / 10); }
                    }
                    else if (e is TurnLanded { Strikes.Length: > 0 } l && l.End != ShellEnd.Rock && turns.TryGetValue(l.N, out var turn) && turn.Target == l.Target)
                        foreach (int i in Kinds(turn)) Interlocked.Add(ref struck[i], l.Strikes.Length);
            }
        });
        var names = new[] { "under 2 km", "further off", "at small ships", "at big ships", "all" };
        for (int i = 0; i <= All; i++)
        {
            output.WriteLine($"{names[i]}: {fired[i]} shells, {struck[i] * 100 / fired[i]} of 100 strike, reckoned {said[i] / fired[i]}");
            Assert.InRange(said[i] / fired[i] - struck[i] * 100 / fired[i], -8, 8);
        }

        static int[] Kinds((int Target, bool Near, bool Small) t) => new[] { t.Near ? Near : Far, t.Small ? Small : Big, All };
    }

    // m7-space-battle T568: near is better than far, a flank is easier to strike than a bow, and at a squadron far off nearly every shell is lost
    [Fact]
    public void NearAndBroadsideOnIsEasyToHit()
    {
        const int Side = SpaceMath.QuarterTurn;
        foreach (var gun in new[] { GunKind.Heavy, GunKind.Pulse })
            foreach (string name in new[] { "Wasp", "Rake", "Warrant", "Mandate", "Edict" })
            {
                int Odds(long km10, int off) => ShellOdds.Milli(Real.Params, gun, Real[name], new ShotLine(km10 * 100_000, off, 0));
                for (int at = 10; at < 45; at += 5) Assert.InRange(Odds(at + 5, 0), 1, Odds(at, 0));
                Assert.True(Odds(40, 0) < Odds(10, 0));
                Assert.True(Odds(30, 0) <= Odds(30, Side), $"{gun} at {name}");
            }
        var squadron = Real.Classes.First(c => c.Fighter != null);
        Assert.InRange(ShellOdds.Milli(Real.Params, GunKind.Heavy, squadron, ShotLine.Common(squadron) with { GapMm = 3_500_000 }), 0, 120);
    }

    // m7-space-battle T569: on the sand table a ship does not fire through its friend: a Rake 3.5 km from a Mandate hurts it; with another Rake across its line it hardly does; with that one beside the line, or right over it, it does as before
    [Fact]
    public void TheTableKnowsWhoStandsInTheLine()
    {
        long Hurt(int x, int y, int degrees)
        {
            var b = Fight(Real, 1, Open, At("Rake", 0, 0, 0), At("Mandate", 0, 3500, 90), At("Rake", 6000, -3000, 0));
            b.Step();
            b.Ships[2].M = new Motion { X = x * 1_000_000L, Y = y * 1_000_000L, H = degrees * Deg };
            var p = new Picture(Foe); p.Look(b.View(Foe));
            var table = new SandTable(Real, b.Scene);
            table.Set(p.Own, p.Foes, _ => true);
            table.Play(p.Own.Select(s => new Job(Errand.Hold)).ToArray(), 3);
            return table.After[p.Own.FindIndex(x => x.Id == 0)].Done;
        }
        long alone = Hurt(6000, -3000, 0);
        Assert.True(alone > 0);
        Assert.InRange(Hurt(0, 1700, 90), 0, alone / 3);    // across the line
        Assert.InRange(Hurt(2500, 1700, 90), alone * 9 / 10, alone * 11 / 10); // beside it
        Assert.InRange(Hurt(0, 200, 0), alone * 9 / 10, alone * 11 / 10);      // over it: friends pass over one another
    }
}
