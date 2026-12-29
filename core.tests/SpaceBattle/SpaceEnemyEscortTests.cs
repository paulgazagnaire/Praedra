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
    private static readonly SpaceData Without = With(p => p with { Fog = false, DamagePercent = 0, CiwsAtTorpedoes = false });
    private static SquadronStart Out(string cls, long xM, long yM) => new(cls, -1, xM * M, yM * M, 0);

    /// <summary>The computer has a Mandate, a Decree II and three Writs; far off lies an Ark that does nothing, and two squadrons fly round it. Nobody hurts anybody but the test.</summary>
    private static SB Field(string squadrons, SpaceData? data = null)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", -1200, -3000, 0), At("Decree II", 1200, -3000, 0), At("Writ", -3000, -4500, 0), At("Writ", 0, -5000, 0), At("Writ", 3000, -4500, 0), At("Ark", 0, 5500, 180)),
            Squadrons = ImmutableArray.Create(Out(squadrons, 0, 4500), Out(squadrons, 500, 4500)) }, data ?? Harmless, 1, false, true);
        b.Submit(SpaceOrder.Behave(5, SpaceBehaviour.Passive)); b.Submit(new[] { 6, 7 }, SpaceOrder.Escort(-1, 5));
        return b;
    }

    private static int[] Beside(SB b, int ward) => b.Ships.Where(s => s.Class.Name == "Writ" && s.Order is { Kind: SpaceOrderKind.Escort } o && o.Target == ward).Select(s => s.Id).ToArray();

    // m7-space-battle T785: as soon as it sees bombers, a small ship (two on Hard) is told to escort its dearest big one, and nothing calls it away as long as the bombers are out. When the shield of the other big one falls it stays
    // where it is on Normal, so the player can strike there; on Hard they go over to that one. Against fighters that carry no torpedoes nobody is told so, and on Easy nobody ever is
    [Theory, InlineData(AdmiralGrade.Easy, 0), InlineData(AdmiralGrade.Normal, 1), InlineData(AdmiralGrade.Hard, 2)]
    public void TheyStayBesideTheOneTheBombersAreFor(AdmiralGrade grade, int many)
    {
        var b = Field("Ox"); var head = new ComputerAdmiral(0, grade, 3);
        void Steps(int n, Action? each = null) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); each?.Invoke(); } }
        int dear = b.Ships[0].Class.Worth >= b.Ships[1].Class.Worth ? 0 : 1, other = 1 - dear;
        if (many == 0) { Steps(300, () => Assert.Empty(head.Escorting)); return; }
        Steps(30); Assert.Equal(many, head.Escorting.Count); Assert.Superset(head.Escorting.ToHashSet(), Beside(b, dear).ToHashSet());
        int then = grade == AdmiralGrade.Hard ? other : dear;
        Steps(600, () => { b.Ships[other].Shield = 0; b.Ships[other].LastHit = b.Tick; if (b.Tick > 60) { Assert.Equal(many, head.Escorting.Count); Assert.Superset(head.Escorting.ToHashSet(), Beside(b, then).ToHashSet()); } });
        // the bombers are in the north: the first of them lies on that side of it, within an eighth of a turn and what the big one has turned since
        var guard = b.Ships[head.Escorting.First()]; int to = SpaceMath.Direction(b.Fighters[0].M.Xmm - b.Ships[then].M.Xmm, b.Fighters[0].M.Ymm - b.Ships[then].M.Ymm);
        Assert.InRange(Math.Abs(SpaceMath.Delta(SpaceMath.Wrap(b.Ships[then].M.H + (long)guard.Order!.Bearing), to)) / Deg, 0, 90);
    }

    // m7-space-battle T785
    [Fact]
    public void AgainstFightersNobodyIsNeeded()
    {
        var b = Field("Fang"); var head = new ComputerAdmiral(0, AdmiralGrade.Normal, 3);
        for (int k = 0; k < 300; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); Assert.Empty(head.Escorting); }
    }

    // m7-space-battle T785: the bombers come from the east while the nearest enemy ship lies in the north, and a place beside a friend is counted from that one: the escort stands in the east all the same, within an eighth of a turn
    [Fact]
    public void ItStandsWhereTheBombersComeFrom()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Writ", -1500, -1500, 0), At("Ark", 0, 7000, 180)), Squadrons = ImmutableArray.Create(Out("Ox", 4500, 0)) }, Harmless, 1, false, true);
        b.Submit(SpaceOrder.Behave(2, SpaceBehaviour.Passive)); var head = new ComputerAdmiral(0, AdmiralGrade.Normal, 3); var off = new List<int>();
        for (int k = 0; k < 900; k++) // round the ship it has a minute and more to fly
        {
            b.Fighters[0].M = b.Fighters[0].M with { X = b.Ships[0].M.X + 4500L * M * 1000, Y = b.Ships[0].M.Y };
            b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o);
            if (k >= 700) off.Add(Math.Abs(SpaceMath.Delta(SpaceMath.Direction(b.Fighters[0].M.Xmm - b.Ships[0].M.Xmm, b.Fighters[0].M.Ymm - b.Ships[0].M.Ymm), SpaceMath.Direction(b.Ships[1].M.Xmm - b.Ships[0].M.Xmm, b.Ships[1].M.Ymm - b.Ships[0].M.Ymm))) / Deg);
        }
        output.WriteLine($"off the side they come from: middle {off.Order().ElementAt(off.Count / 2)}, most {off.Max()} degrees");
        Assert.Single(head.Escorting); Assert.InRange(off.Order().ElementAt(off.Count / 2), 0, 45);
    }

    // m7-space-battle T785: with the switch of order 201 off nobody is told to escort anybody for it, on no grade: the battle is the one from before
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void WithoutTheRuleNobodyIsSent(AdmiralGrade grade)
    {
        var b = Field("Ox", Without); var head = new ComputerAdmiral(0, grade, 3);
        for (int k = 0; k < 300; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); Assert.Empty(head.Escorting); }
    }

    // m7-space-battle T785: in a charge too. The Canyon and Thunderheads on Hard, start 1, where he charges: from the first moment on in which somebody escorts, and as long as the player's bombers are out, somebody does, and it is seldom another one. They were
    // sent anew every half second until there was no small ship left, and nobody escorted anybody for the rest of the battle
    [Theory, InlineData("the-canyon"), InlineData("thunderheads")]
    public void InAChargeTheyStay(string id)
    {
        var f = SpaceFight.All(Design).Single(x => x.Id == id).On(AdmiralGrade.Hard); int side = 1 - f.Side, looks = 0, nobody = 0, others = 0; var b = SB.Create(f.Scene(Design, Real, 1), Real, 1, false, true);
        ISpaceCommander you = new SimpleEnemy(f.Side); var foe = new ComputerAdmiral(side, AdmiralGrade.Hard, 1_000_004); string was = "";
        while (b.Result == null && b.Tick < 2500)
        {
            b.Step(); foreach (var o in you.Think(b.View(f.Side))) b.Submit(o); foreach (var o in foe.Think(b.View(side))) b.Submit(o); b.DrainEvents(); string now = string.Join(",", foe.Escorting); if (now == "" && was == "") continue;
            if (now != "" && now != was) { others++; was = now; } if (!b.View(side).Fighters.Any(x => x.Side != side && x.Motion != null && x.Class.Fighter!.Bomber) || b.Ships.Count(s => s.Side == side && s.Class.Small && !s.Gone) < 2) continue; looks++; if (now == "") nobody++;
        }
        output.WriteLine($"{foe.Plan}: bombers out for {looks / 10} s, nobody beside anybody for {nobody / 10} s of it, others {others} times"); Assert.Equal(AdmiralPlan.Charge, foe.Plan); Assert.True(looks > 100); Assert.InRange(nobody * 10, 0, looks); Assert.InRange(others, 1, 12);
    }

    // m7-space-battle T786: 20 s after the last bomber was seen they are free again, unless the shield of a big one is down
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

    // m7-space-battle T787: in the fights of the game: the same battles with the escorts and without, the player's bombers against his big ships; with them his small ships shoot down at least half as many more pairs of torpedoes
    // (24 battles each: 179 against 105 on Normal, 142 against 2 on Hard, 2026-12-29, since only whoever escorts shoots at torpedoes; without this rule some escort for other reasons)
    [Trait("Category", "Play"), Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void InTheFightsOfTheGame(AdmiralGrade grade)
    {
        var fights = new[] { "burn-the-books", "thunderheads", "the-canyon" }; var down = new int[2];
        Parallel.For(0, fights.Length * 16, j =>
        {
            var f = SpaceFight.All(Design).Single(x => x.Id == fights[j / 16]); int side = 1 - f.Side, with = j % 2; ulong n = (ulong)(j % 16 / 2) + 1;
            var b = SB.Create(f.Scene(Design, Real, n), Real, n, false, true);
            ISpaceCommander you = new SimpleEnemy(f.Side), foe = new ComputerAdmiral(side, Real.Admirals[(int)grade] with { Escorts = with * Real.Admirals[(int)grade].Escorts }, n + 1_000_003); int shot = 0;
            while (b.Result == null)
            {
                b.Step(); foreach (var o in you.Think(b.View(f.Side))) b.Submit(o); foreach (var o in foe.Think(b.View(side))) b.Submit(o);
                shot += b.DrainEvents().Count(e => e is TorpedoesShotAt { Down: true, Ship: >= 0 } t && b.Ships[t.Ship].Side == side);
            }
            Interlocked.Add(ref down[with], shot);
        });
        output.WriteLine($"pairs shot down in 24 battles: {down[0]} without escorts, {down[1]} with them");
        Assert.InRange(down[1], Math.Max(80, down[0] * 3 / 2), int.MaxValue);
    }
}
