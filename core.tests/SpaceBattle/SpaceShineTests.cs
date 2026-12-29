using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The drive of a ship that an escort is about shines from the order to leave on. rule: m7-space-battle §31.7</summary>
public class SpaceShineTests
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design)), Dark = SpaceData.Load(Data, SpaceParams.Load(Design) with { GuardedShine = false });

    /// <summary>A Mandate and a Bond at one edge, a Rake at the other, too far away to see them; the Bond (1) is what the escort is about, its drive is ready after 270 s.</summary>
    private static SB Far(SpaceData data, int guard = 0, SpaceTaskKind kind = SpaceTaskKind.Escort, ImmutableArray<SpaceShape>? rocks = null) => SB.Create(Open with
    {
        Rocks = rocks ?? ImmutableArray<SpaceShape>.Empty,
        Ships = guard == 0 ? ImmutableArray.Create(At("Mandate", 3000, -6000, 0), At("Bond", 0, -6500, 0), At("Rake", 0, 6500, 180)) : ImmutableArray.Create(At("Rake", 3000, -6000, 0), At("Hauler", 0, -6500, 0), At("Mandate", 0, 6500, 180)),
        Task = kind == SpaceTaskKind.Escort ? new SpaceTask(kind, guard, ImmutableArray.Create(1), 2700) : null,
    }, data, 1, true, true);

    private static bool Seen(SB b, int ship, int side) => (b.Ships[ship].SeenBy & 1 << side) != 0;
    private static void Steps(SB b, int n) { for (; n > 0; n--) b.Step(); }

    // m7-space-battle T811: nobody sees the Bond from the other side of the field, until it has the order to leave; with the order taken back it is dark again. Without the rule, without a task, and for the Mandate beside it nothing shines
    [Fact]
    public void WhoIsSentOffIsSeen()
    {
        var b = Far(Real); Steps(b, 20); Assert.False(Seen(b, 1, 1));
        b.Submit(SpaceOrder.Retreat(1)); Steps(b, 20); Assert.True(Seen(b, 1, 1)); Assert.False(Seen(b, 0, 1));
        b.Submit(SpaceOrder.Move(1, (0, -6_000_000))); Steps(b, 20); Assert.False(Seen(b, 1, 1));
        foreach (var other in new[] { Far(Dark), Far(Real, kind: SpaceTaskKind.Hold) }) { other.Submit(SpaceOrder.Retreat(1)); Steps(other, 40); Assert.False(Seen(other, 1, 1)); }
        var guard = Far(Real); guard.Submit(SpaceOrder.Retreat(0)); Steps(guard, 40); Assert.False(Seen(guard, 0, 1));
    }

    // m7-space-battle T812: the same for whoever guards: the Collective's Hauler shines for the Hand
    [Fact]
    public void TheSameForBothSides()
    {
        var b = Far(Real, 1); Steps(b, 20); Assert.False(Seen(b, 1, 0));
        b.Submit(SpaceOrder.Retreat(1)); Steps(b, 20); Assert.True(Seen(b, 1, 0));
    }

    // m7-space-battle T815: the ship knows since when it shines and how long they saw it by that light alone, for the card of a lost battle; the order taken back, and nothing of it stays. Without the rule there is nothing to tell
    [Fact]
    public void TheCardKnowsSinceWhen()
    {
        var b = Far(Real); Steps(b, 20); Assert.Equal((-1, 0), (b.Ships[1].LitAt, b.Ships[1].LitSeen));
        b.Submit(SpaceOrder.Retreat(1)); Steps(b, 120); Assert.InRange(b.Ships[1].LitAt, 20, 22); Assert.InRange(b.Ships[1].LitSeen, 115, 120); Assert.Equal(-1, b.Ships[0].LitAt);
        b.Submit(SpaceOrder.Move(1, (0, -6_000_000))); Steps(b, 20); Assert.Equal((-1, 0), (b.Ships[1].LitAt, b.Ships[1].LitSeen));
        var dark = Far(Dark); dark.Submit(SpaceOrder.Retreat(1)); Steps(dark, 40); Assert.Equal((-1, 0), (dark.Ships[1].LitAt, dark.Ships[1].LitSeen));
    }

    // m7-space-battle T813: a rock in between hides the light
    [Fact]
    public void ARockHidesTheLight()
    {
        var b = Far(Real, rocks: ImmutableArray.Create(new SpaceShape(0, "large", ImmutableArray.Create(new Circle(0, 0, 2500 * M)))));
        b.Submit(SpaceOrder.Retreat(1)); Steps(b, 40); Assert.False(Seen(b, 1, 1));
    }
}
