using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>
/// The first fight a player gets, `five-wasps`: our ships in the middle, the Rake ahead of them, five Wasps behind. It has to be lost by sitting still, open for whoever chases the
/// nearest, and won by going for the big one with the Writ beside the Mandate. Every change to how ships fly or hurt can break that. The same numbers come from `sim space fights`.
/// rule: m7-space-battle §2.3 (65-first-fight-without-fighters §B2)
/// </summary>
public class SpaceFirstFightTests(ITestOutputHelper output)
{
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Path.Combine(TestData.RepoRoot, "data", "design")));

    /// <summary>How many of the battles 1 to n the Hand wins; battle k has the dice k, and when asked for the start k as well.</summary>
    private int Wins(string who, int n, bool varied, Func<ISpaceCommander?> hand, bool writ = true)
    {
        var scene = Scene("five-wasps");
        if (!writ)
        {
            Assert.Equal("Writ", scene.Ships[1].Class); // and nobody else escorts anybody
            scene = scene with { Ships = scene.Ships.RemoveAt(1) };
        }
        int wins = 0;
        Parallel.For(1, n + 1, k =>
        {
            var b = SB.Create(varied ? scene.Start((ulong)k, Real) : scene, Real, (ulong)k);
            var led = new[] { hand(), new SimpleEnemy(1) };
            while (b.Result == null)
            {
                b.Step(); b.DrainEvents();
                for (int side = 0; side < 2; side++)
                    if (led[side] is { } leader) foreach (var order in leader.Think(b.View(side))) b.Submit(order);
            }
            if (b.Result.Winner == 0) Interlocked.Increment(ref wins);
        });
        output.WriteLine($"{who}{(varied ? ", varied starts" : "")}: {wins} of {n}");
        return wins;
    }

    // m7-space-battle T136: from its exact start, 40 dice: what each player makes of the first fight
    [Fact, Trait("Category", "Play")]
    public void TheFirstFightFromItsOwnStart()
    {
        int idle = Wins("nobody", 40, false, () => null), nearest = Wins("the nearest", 40, false, () => new NearestPlayer());
        int big = Wins("the big one", 40, false, () => new BigPlayer()), alone = Wins("the big one, without the Writ", 40, false, () => new BigPlayer(), false);
        int late10 = Wins("the big one, 10 s late", 40, false, () => new BigPlayer(100)), late20 = Wins("the big one, 20 s late", 40, false, () => new BigPlayer(200));
        Assert.True(idle <= 8 && nearest is >= 10 and <= 22 && big >= 32 && alone <= big - 8 && late10 >= 32 && late20 >= 24,
            $"nobody {idle}, nearest {nearest}, the big one {big}, without the Writ {alone}, 10 s late {late10}, 20 s late {late20}");
    }

    // m7-space-battle T137: the same from varied starts, 200 each for the two whose mark is close, 100 for the others
    [Fact, Trait("Category", "Play")]
    public void TheFirstFightFromOtherStarts()
    {
        int idle = Wins("nobody", 200, true, () => null), nearest = Wins("the nearest", 200, true, () => new NearestPlayer());
        int big = Wins("the big one", 100, true, () => new BigPlayer()), alone = Wins("the big one, without the Writ", 100, true, () => new BigPlayer(), false);
        Assert.True(idle <= 40 && nearest is >= 70 and <= 110 && big >= 75 && alone <= big - 20, $"of 200: nobody {idle}, nearest {nearest}; of 100: the big one {big}, without the Writ {alone}");
    }

    // m7-space-battle T138: start 0 is the one in the data; every other number gives another start, always the same for the same number, each ship within 300 m and 10 degrees
    [Fact]
    public void AnotherStartFromANumber()
    {
        foreach (string name in new[] { "five-wasps", "first" })
        {
            var scene = Scene(name);
            Assert.Same(scene, scene.Start(0, Real));
            var seen = new HashSet<string>();
            for (ulong n = 1; n <= 50; n++)
            {
                var it = scene.Start(n, Real);
                Assert.True(it.Ships.SequenceEqual(Scene(name).Start(n, Real).Ships));
                Assert.True(seen.Add(string.Join(" ", it.Ships.Select(s => $"{s.X} {s.Y} {s.Heading}"))));
                foreach (var (s, own) in it.Ships.Zip(scene.Ships))
                {
                    Assert.True(Math.Abs(s.X - own.X) <= 300 * M && Math.Abs(s.Y - own.Y) <= 300 * M && Math.Abs((long)SpaceMath.Delta(own.Heading, s.Heading)) <= 10L * Deg);
                    Assert.Equal((own.Class, own.Escorts), (s.Class, s.Escorts));
                }
                SB.Create(it, Real, n);
            }
        }
        // two ships 100 m apart are never 1,000 m apart after 300 m each: it says so instead of drawing for ever
        var tight = Scene("first") with { Name = "tight", Ships = ImmutableArray.Create(At("Rake", 0, -6000, 0), At("Writ", 100, -6000, 0)) };
        Assert.Contains("tight", Assert.Throws<InvalidOperationException>(() => tight.Start(1, Real)).Message);
    }
}
