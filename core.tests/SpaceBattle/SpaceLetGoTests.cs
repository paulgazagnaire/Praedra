using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>"Let them go": who has won ends the battle when all that are left run. Rule sheet: m7-space-battle §19.11 (board order of 28 December, 18:27).</summary>
public class SpaceLetGoTests
{
    /// <summary>A Mandate and a Writ of the Hand in the south; a Rake, a Dodger and an Ox with its squadrons of the Collective in the north, 9 km apart; nobody hurts anybody but the test.</summary>
    private static SB Even(SpaceScene? on = null) => Fight(Harmless, 1, on ?? Open, At("Mandate", 0, -4500, 0), At("Writ", 1500, -4500, 0), At("Rake", 0, 4500, 180), At("Dodger", 1500, 4500, 180), At("Ark", -1800, 4500, 180));
    private static void Steps(SB b, int n) { for (int k = 0; k < n && b.Result == null; k++) b.Step(); }
    private static bool Refused(SB b, SpaceOrder o) { b.DrainEvents(); b.Submit(o); b.Step(); return b.DrainEvents().OfType<OrderRefused>().Any(e => e.Order.Kind == SpaceOrderKind.LetGo && e.Why == "stay"); }

    // m7-space-battle T770: as long as one of them stays nobody lets them go: the word is refused and nothing changes. When the last one has turned for home the battle ends with it, in the next tick: he has
    // won, they got away, and his own ships keep the order they have
    [Fact]
    public void WhenAllOfThemRun()
    {
        var b = Even(); b.Submit(SpaceOrder.Attack(0, 2)); Steps(b, 10);
        Assert.False(b.View(0).MayLetGo); Assert.True(Refused(b, SpaceOrder.LetGo(0)));
        b.Submit(SpaceOrder.Retreat(2)); b.Submit(SpaceOrder.Retreat(3)); Steps(b, 10);
        Assert.False(b.View(0).MayLetGo); Assert.True(Refused(b, SpaceOrder.LetGo(1))); Assert.Null(b.Result);
        b.Submit(SpaceOrder.Retreat(4)); Steps(b, 1);
        Assert.True(b.View(0).MayLetGo); Assert.False(b.View(1).MayLetGo); Assert.True(Refused(b, SpaceOrder.LetGo(2))); Assert.Null(b.Result); // who runs cannot let the others go
        Assert.Null(b.Preview(SpaceOrder.LetGo(1))); // the screen asks for the way of every order that waits for the next tick
        b.Submit(SpaceOrder.LetGo(1)); int at = b.Tick; b.Step();
        Assert.Equal(new SpaceResult(0, SpaceEndReason.Left, at + 1) { LongestSilence = b.Result!.LongestSilence, LetGo = true }, b.Result);
        Assert.All(new[] { 2, 3, 4 }, i => Assert.Equal(ShipFate.GotAway, b.Ships[i].Fate));
        Assert.All(new[] { 0, 1 }, i => Assert.Equal(ShipFate.OnField, b.Ships[i].Fate));
        Assert.Equal(SpaceOrderKind.Attack, b.Ships[0].Order!.Kind); Assert.False(b.View(0).MayLetGo);
        Assert.Equal(3, b.DrainEvents().OfType<ShipGotAway>().Count());
    }

    // m7-space-battle T771: one whose engines are dead cannot run: it can be had, and until it is destroyed the battle goes on. One that turns round again stops it too
    [Fact]
    public void NotWhileOneIsLeftBehind()
    {
        var b = Even(); Steps(b, 2); b.SetEngineHits(2, 4); foreach (int i in new[] { 2, 3, 4 }) b.Submit(SpaceOrder.Retreat(i)); Steps(b, 3);
        Assert.False(b.View(0).MayLetGo);
        b.Ships[2].HullLost = b.Ships[2].Hull; Steps(b, 2); Assert.True(b.Ships[2].Gone);
        Assert.True(b.View(0).MayLetGo);
        b.Submit(SpaceOrder.Attack(3, 0)); Steps(b, 1); Assert.False(b.View(0).MayLetGo); Assert.True(Refused(b, SpaceOrder.LetGo(0))); Assert.Null(b.Result);
    }

    // m7-space-battle T772: not in a hunt, which is about nothing but those who run, and not where a battle is about a ship or a place
    [Fact]
    public void NotInAHunt()
    {
        var b = Even(Open with { HotSide = 1 }); Steps(b, 2); foreach (int i in new[] { 2, 3, 4 }) b.Submit(SpaceOrder.Retreat(i)); Steps(b, 3);
        Assert.False(b.View(0).MayLetGo); Assert.True(Refused(b, SpaceOrder.LetGo(0)));
    }

    // m7-space-battle T773: the record of such a battle plays the same battle again, to the word that ended it
    [Fact]
    public void TheRecordKnowsIt()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design"); var real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
        var b = SB.Create(Scene("first").Start(3, real), real, 3); Steps(b, 5); foreach (var s in b.Ships.Where(s => s.Side == 1)) b.Submit(SpaceOrder.Retreat(s.Id)); Steps(b, 60); b.Submit(SpaceOrder.LetGo(b.Ships.First(s => s.Side == 0).Id)); b.Step();
        Assert.True(b.Result!.LetGo);
        var again = SpaceRecord.Of(b.Record.Lines()).Again(design, real); Assert.Equal(b.Result, again.Result); Assert.Equal(b.StateHash(), again.StateHash());
    }
}
