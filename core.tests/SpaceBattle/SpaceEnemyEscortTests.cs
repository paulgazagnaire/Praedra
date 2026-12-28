using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer's small ships shoot torpedoes down too: they stay beside the big ship that the bombers are for. Rule sheet: m7-space-battle §30.15 (board order 201, condition 3).</summary>
public class SpaceEnemyEscortTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static SquadronStart Out(string cls, long xM, long yM) => new(cls, -1, xM * M, yM * M, 0);

    /// <summary>The computer has a Mandate, a Decree II and three Writs; far off lies an Ark that does nothing, and two squadrons fly round it. Nobody hurts anybody but the test.</summary>
    private static SB Field(string squadrons)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", -1200, -3000, 0), At("Decree II", 1200, -3000, 0), At("Writ", -3000, -4500, 0), At("Writ", 0, -5000, 0), At("Writ", 3000, -4500, 0), At("Ark", 0, 5500, 180)),
            Squadrons = ImmutableArray.Create(Out(squadrons, 0, 4500), Out(squadrons, 500, 4500)) }, Harmless, 1, false, true);
        b.Submit(SpaceOrder.Behave(5, SpaceBehaviour.Passive)); b.Submit(new[] { 6, 7 }, SpaceOrder.Escort(-1, 5));
        return b;
    }

    private static int[] Beside(SB b, int ward) => b.Ships.Where(s => s.Class.Name == "Writ" && s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == ward).Select(s => s.Id).ToArray();

    // m7-space-battle T770: as soon as it sees bombers, a small ship (two on Hard) is told to escort its dearest big one, and nothing calls it away as long as the bombers are out. When the shield of the other big one falls it stays
    // where it is on Normal, so the player can strike there; on Hard they go over to that one. Against fighters that carry no torpedoes nobody is told so
    [Theory, InlineData(AdmiralGrade.Easy, 1), InlineData(AdmiralGrade.Normal, 1), InlineData(AdmiralGrade.Hard, 2)]
    public void TheyStayBesideTheOneTheBombersAreFor(AdmiralGrade grade, int many)
    {
        var b = Field("Ox"); var head = new ComputerAdmiral(0, grade, 3);
        void Steps(int n, Action? each = null) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); each?.Invoke(); } }
        int dear = b.Ships[0].Class.Worth >= b.Ships[1].Class.Worth ? 0 : 1, other = 1 - dear;
        Steps(30); Assert.Equal(many, head.Escorting.Count); Assert.Superset(head.Escorting.ToHashSet(), Beside(b, dear).ToHashSet());
        if (grade == AdmiralGrade.Easy) { Steps(300, () => Assert.Single(head.Escorting)); return; } // a beginner's stays with the one that rushes ahead, whatever happens
        int then = grade == AdmiralGrade.Hard ? other : dear;
        Steps(600, () => { b.Ships[other].Shield = 0; b.Ships[other].LastHit = b.Tick; if (b.Tick > 60) { Assert.Equal(many, head.Escorting.Count); Assert.Superset(head.Escorting.ToHashSet(), Beside(b, then).ToHashSet()); } });
        // the bombers are in the north: the first of them lies on that side of it, within an eighth of a turn and what the big one has turned since
        var guard = b.Ships[head.Escorting.First()]; int to = SpaceMath.Direction(b.Fighters[0].M.Xmm - b.Ships[then].M.Xmm, b.Fighters[0].M.Ymm - b.Ships[then].M.Ymm);
        Assert.InRange(Math.Abs(SpaceMath.Delta(SpaceMath.Wrap(b.Ships[then].M.H + (long)guard.Order!.Bearing), to)) / Deg, 0, 90);
    }

    // T770
    [Fact]
    public void AgainstFightersNobodyIsNeeded()
    {
        var b = Field("Fang"); var head = new ComputerAdmiral(0, AdmiralGrade.Normal, 3);
        for (int k = 0; k < 300; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); Assert.Empty(head.Escorting); }
    }

    // m7-space-battle T771: 20 s after the last bomber was seen they are free again, unless the shield of a big one is down
    [Theory, InlineData(false, 0), InlineData(true, 1)]
    public void WhenTheyAreGoneTheEscortsAreFree(bool bare, int stay)
    {
        var b = Field("Ox"); var head = new ComputerAdmiral(0, AdmiralGrade.Normal, 3);
        void Steps(int n) { for (int k = 0; k < n; k++) { b.Step(); if (bare) { b.Ships[0].Shield = 0; b.Ships[0].LastHit = b.Tick; } foreach (var o in head.Think(b.View(0))) b.Submit(o); } }
        Steps(30); Assert.Single(head.Escorting);
        foreach (int i in new[] { 6, 7 }) b.Fighters[i - b.Ships.Count].HullLost = b.Fighters[i - b.Ships.Count].Hull;
        Steps(150); Assert.Single(head.Escorting);
        Steps(80); Assert.Equal(stay, head.Escorting.Count);
    }

    // m7-space-battle T772: in the fights of the game: the same battles with the escorts and without, the player's bombers against his big ships; with them his small ships shoot down at least half as many more pairs of torpedoes
    [Fact]
    public void InTheFightsOfTheGame()
    {
        var fights = new[] { "burn-the-books", "thunderheads", "the-canyon" }; var down = new int[2];
        Parallel.For(0, fights.Length * 4, j =>
        {
            var f = SpaceFight.All(Design).Single(x => x.Id == fights[j / 4]); int side = 1 - f.Side, with = j % 2; ulong n = (ulong)(j % 4 / 2) + 1;
            var b = SB.Create(f.Scene(Design, Real, n), Real, n, false, true);
            ISpaceCommander you = new SimpleEnemy(f.Side), foe = new ComputerAdmiral(side, Real.Admirals[1] with { Escorts = with * Real.Admirals[1].Escorts }, n + 1_000_003); int shot = 0;
            while (b.Result == null)
            {
                b.Step(); foreach (var o in you.Think(b.View(f.Side))) b.Submit(o); foreach (var o in foe.Think(b.View(side))) b.Submit(o);
                shot += b.DrainEvents().Count(e => e is TorpedoesShotAt { Down: true, Ship: >= 0 } t && b.Ships[t.Ship].Side == side);
            }
            Interlocked.Add(ref down[with], shot);
        });
        output.WriteLine($"pairs shot down in 6 battles: {down[0]} without escorts, {down[1]} with them");
        Assert.InRange(down[1], Math.Max(20, down[0] * 3 / 2), int.MaxValue);
    }
}
