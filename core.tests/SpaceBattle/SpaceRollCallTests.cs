using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The Roll Call: the one named fight in which the PLAYER takes a place. rule: m7-space-battle §31.9, §31.10</summary>
public class SpaceRollCallTests
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data);
    private static readonly SpaceFight Fight = SpaceFight.Load(Design, "the-roll-call");

    // m7-space-battle T694: every big ship of the player's can be the one that takes it. Sent there from the start, while nobody else does anything, it stands there and wins with the task, before four minutes are over; and the
    // player can see from the first moment on what he has to take and that nobody has it yet
    [Fact]
    public void AnyBigShipCanTakeIt()
    {
        var start = Fight.Scene(Design, Real, 1); var place = start.Task!.Place!.Value;
        Assert.Equal((SpaceTaskKind.Hold, 1 - Fight.Side), (start.Task.Kind, start.Task.Side)); // the other side guards it
        foreach (int who in Enumerable.Range(0, start.Ships.Length).Where(i => Real[start.Ships[i].Class] is { Small: false } c && c.Side == Fight.Side))
        {
            var b = SB.Create(start, Real, 1); string name = b.Ships[who].Class.Name;
            Assert.Equal((-1, 0), b.View(Fight.Side).TaskHeld);
            b.Submit(SpaceOrder.Move(who, (place.X, place.Y)));
            while (b.Result == null && b.Tick < 2400) b.Step();
            Assert.True(b.Result is { Reason: SpaceEndReason.Task } r && r.Winner == Fight.Side, $"{name}: {b.Result}, there for {b.Ships[who].Holds} ticks");
        }
    }

    // m7-space-battle T694: nobody wins it asleep (order 153, 31.10): no order at all against Normal, twelve starts, at most 3 won (the mark is 25 of 100 where the player attacks; counted over 12 starts: 0)
    [Fact, Trait("Category", "Play")]
    public void NobodyWinsItAsleep()
    {
        int won = 0;
        Parallel.For(1, 13, n =>
        {
            var b = SB.Create(Fight.Scene(Design, Real, (ulong)n), Real, (ulong)n); var they = SpaceFight.Enemy(b.Scene, 1 - Fight.Side, AdmiralGrade.Normal, (ulong)n);
            while (b.Result == null) { foreach (var o in they.Think(b.View(1 - Fight.Side))) b.Submit(o); b.Step(); }
            if (b.Result.Winner == Fight.Side) Interlocked.Increment(ref won);
        });
        Assert.InRange(won, 0, 3);
    }
}
