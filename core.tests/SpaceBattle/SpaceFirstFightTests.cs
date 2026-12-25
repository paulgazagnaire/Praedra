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

    private int Wins(string who, int n, Func<ISpaceCommander?> hand, bool writ = true)
    {
        int wins = FirstFight.Wins(Scene(FirstFight.Scene), Real, 1, n, true, hand, writ);
        output.WriteLine($"{who}, varied starts: {wins} of {n}");
        return wins;
    }

    // m7-space-battle T136: from its exact start, 40 dice: what each player makes of the first fight. This start is a picked showcase: when T137 holds and this does not, the fight is
    // as good as before, and `sim space pick` finds the next start
    [Fact, Trait("Category", "Play")]
    public void TheFirstFightFromItsOwnStart()
    {
        var fight = FirstFight.From(Scene(FirstFight.Scene), Real);
        output.WriteLine($"{fight}");
        Assert.True(fight.Room >= 0, $"{fight}");
    }

    // m7-space-battle T137: the same from varied starts, 200 each for the two whose mark is close, 100 for the others
    [Fact, Trait("Category", "Play")]
    public void TheFirstFightFromOtherStarts()
    {
        int idle = Wins("nobody", 200, () => null), nearest = Wins("the nearest", 200, () => new NearestPlayer());
        int big = Wins("the big one", 100, () => new BigPlayer()), alone = Wins("the big one, without the Writ", 100, () => new BigPlayer(), false);
        Assert.True(idle <= 40 && nearest is >= 70 and <= 110 && big >= 75 && alone <= big - 20, $"of 200: nobody {idle}, nearest {nearest}; of 100: the big one {big}, without the Writ {alone}");
    }

    // m7-space-battle T319: the enemy of the first fight starts with the Rake; its Wasps get their first order 6 s after the start, so the player sees the big one first. In a scene that does not say so they
    // get it at once, and a player's own small ships never wait
    [Theory]
    [InlineData(FirstFight.Scene, 60)]
    [InlineData("first", 0)]
    public void ItsSmallShipsStartLater(string name, int wait)
    {
        var scene = Scene(name);
        Assert.Equal((wait, wait), (scene.SmallWaitTicks, scene.Start(7, Real).Without("Writ").SmallWaitTicks));
        var b = SB.Create(scene, Real, 1);
        var foe = new SimpleEnemy(1); int big = -1, small = -1;
        while (b.Tick < 200)
        {
            b.Step();
            foreach (var o in foe.Think(b.View(1))) { if (Real[scene.Ships[o.Ship].Class].Small) { if (small < 0) small = b.Tick; } else if (big < 0) big = b.Tick; b.Submit(o); }
        }
        output.WriteLine($"{name}: the first order to a big one in tick {big}, to a small one in tick {small}");
        Assert.InRange(big, 1, 20);
        Assert.InRange(small, Math.Max(1, wait), wait + 20);
    }

    // m7-space-battle T143: nobody lies still in the first fight. 300 battles from varied starts for every way to play (100 were too few: one battle in which four Wasps turn round gave 4 of 15): a ship with an order, big or small, and one without that has fought
    // and sees an enemy, stays on one spot for longer than 10 s at most 15 times in 100 battles, and never for longer than 25 s. On one spot is below 5% of its top speed: a ship that turns there counts,
    // for the player sees one that does not move. One whose engines are hit does not count, nor one whose jump drive is counting down
    [Theory, Trait("Category", "Play")]
    [InlineData("script")]
    [InlineData("big")]
    [InlineData("alone")]
    [InlineData("nearest")]
    [InlineData("once")]
    [InlineData("nobody")]
    public void NobodyLiesStill(string hand)
    {
        const int Battles = 300;
        var scene = Scene(FirstFight.Scene);
        if (hand == "alone") scene = scene.Without("Writ");
        int stands = 0, longest = 0;
        Parallel.For(1, Battles + 1, k =>
        {
            var still = new int[scene.Ships.Length];
            ISpaceCommander? led = hand switch { "script" => new SimpleEnemy(0), "nearest" => new NearestPlayer(), "once" => new OncePlayer(), "nobody" => null, _ => new BigPlayer() };
            FirstFight.Play(scene.Start((ulong)k, Real), Real, (ulong)k, led, b =>
            {
                foreach (var s in b.Ships)
                {
                    bool lies = !s.Gone && s.EngineHits == 0 && s.M.Speed * 20 < s.Class.TopSpeed && b.Tick > 50 && (s.CurrentOrder != null && s.JumpAt < 0 || FirstFight.Idle(b, s));
                    int n = still[s.Id] = lies ? still[s.Id] + 1 : 0;
                    if (n == 101) Interlocked.Increment(ref stands);
                    for (int l = longest; n > l && Interlocked.CompareExchange(ref longest, n, l) != l; l = longest) { }
                }
            });
        });
        output.WriteLine($"{hand}: {stands} at rest for more than 10 s, the longest {longest / 10.0} s");
        Assert.True(stands * 100 <= 15 * Battles && longest <= 250, $"{hand}: {stands} at rest for more than 10 s, the longest {longest / 10.0} s");
    }

    // m7-space-battle T278: a side-on ship creeps on with its flank on its target only while it can fire at it from there. As soon as a rock lies between them or it has come out of reach it looks for a whole way, within
    // 3 s. Start 145: the Rake crept on for 20 s beside the great rock, until there was no more room, and then turned for 26 s on the spot
    [Fact]
    public void NobodyCreepsOnForNothing()
    {
        var says = new System.Collections.Concurrent.ConcurrentBag<(int Ticks, string What)>();
        Parallel.ForEach(new[] { 145, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }, k =>
        {
            var idle = new int[Scene(FirstFight.Scene).Ships.Length];
            FirstFight.Play(Scene(FirstFight.Scene).Start((ulong)k, Real), Real, (ulong)k, new OncePlayer(), b =>
            {
                foreach (var s in b.Ships)
                {
                    bool creeps = !s.Gone && s.Class.SideOn && Planner.Crawls(s.Class, s.EngineHits, s.M) && s.Attack is { Pressing: true, Lost: false } && s.CurrentOrder is { Kind: SpaceOrderKind.Attack } o && b.Ships[o.Target] is { Gone: false } t
                        && !(SB.Gap(s.Class, s.M, t.Class, t.M) <= s.Class.LongReachMm && Routes.Clear(s.M.Xmm, s.M.Ymm, t.M.Xmm, t.M.Ymm, b.Scene.RockCircles));
                    idle[s.Id] = creeps ? idle[s.Id] + 1 : 0;
                    if (idle[s.Id] > 0) says.Add((idle[s.Id], $"start {k}, {s.Class.Name} {s.Id}, tick {b.Tick}"));
                }
            });
        });
        var (ticks, what) = says.DefaultIfEmpty().Max();
        output.WriteLine($"creeps on without a target for {ticks} ticks at most ({what})");
        Assert.True(ticks <= 30, $"{what}: it creeps on for {ticks} ticks although it cannot fire at its target");
    }

    // m7-space-battle T138: start 0 is the one in the data; every other number gives another start, always the same for the same number, each ship within 300 m and 10 degrees
    // of its place in `about`, or of its own where the scene has none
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
                foreach (var (s, own) in it.Ships.Zip(scene.About.IsEmpty ? scene.Ships : scene.About))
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
