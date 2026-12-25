using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>More than eight ships of a side: the others wait in the Deep and come out when there is room for them. rule: m7-space-battle §32</summary>
public class SpaceReserveTests
{
    private static readonly SpaceData Real = With(p => p);

    /// <summary>Eight Writs in a line against a Mandate far ahead of them, and these ships of the Collective wait.</summary>
    private static SB Eight(SpaceScene place, params SpaceStart[] waiting) => SB.Create(place with
    {
        Ships = Enumerable.Range(0, 8).Select(i => At("Wasp", -4900 + i * 1400, -4500, 0)).Append(At("Mandate", 0, 6500, 180)).Concat(waiting).ToImmutableArray(),
    }, Real, 1, true, true);
    private static SpaceStart Waits(string name, params string[] squadrons) => At(name, 0, 0, 0) with { Waits = true, Squadrons = squadrons.ToImmutableArray() };

    private static void Until(SB b, Func<bool> there, int most = 1500) { for (int end = b.Tick + most; !there() && b.Tick < end;) b.Step(); Assert.True(there(), $"not until tick {b.Tick}"); }
    /// <summary>The next shell is its last.</summary>
    private static void Kill(SB b, int ship, int by) { Put(b.Ships[ship], (b.Ships[by].M.X / 1_000_000), b.Ships[by].M.Y / 1_000_000 - 1500); b.Ships[ship].Hull = 1; b.Ships[ship].Shield = 0; Until(b, () => b.Ships[ship].Gone); }

    // m7-space-battle T395: while eight are there nobody comes, and only his own side knows of those that wait; 20 s after one is gone the next one is there, at rest, behind the middle of the place where its fleet
    // started, bow ahead, and stands for the one that went; then the next
    [Fact]
    public void OneByOne()
    {
        var b = Eight(Open, Waits("Rake"), Waits("Dodger"));
        for (int i = 0; i < 300; i++) b.Step();
        Assert.Equal((ShipFate.Waiting, ShipFate.Waiting), (b.Ships[9].Fate, b.Ships[10].Fate));
        Assert.Equal((2, -1, 0), (b.View(1).Reserve.Length, b.View(1).NextAt, b.View(0).Reserve.Length));
        Assert.Equal(new[] { 9, 10 }, b.View(1).Reserve);
        Assert.Null(b.View(1).Ship(9)); Assert.Null(b.View(null).Ship(9));
        Assert.DoesNotContain(b.View(0).Marks, m => m.Id is 9 or 10);
        b.Submit(SpaceOrder.Stop(9)); b.Step();
        Assert.Contains(b.DrainEvents(), e => e is OrderRefused { Order.Ship: 9 });

        Kill(b, 3, 8);
        int gone = b.Tick;
        b.Step();
        Assert.InRange(b.View(1).NextAt, gone + 199, gone + 201);
        Until(b, () => !b.Ships[9].Gone, 201);
        Assert.InRange(b.Tick, gone + 199, gone + 201);
        var rake = b.Ships[9];
        Assert.Equal((ShipFate.OnField, 0L, 0L, 0), (rake.Fate, rake.M.X / 1_000_000, rake.M.Speed, rake.M.H));
        Assert.InRange(rake.M.Y / 1_000_000, -7000, -4500);
        Assert.Contains(b.DrainEvents(), e => e is ShipArrived { Ship: 9, For: 3 });
        // the enemy sees the light: it knows where, not for whom
        Assert.Contains(b.DrainEvents(0), e => e is ShipArrived { Ship: 9, For: -1, Y: < -4_500_000 });
        Assert.Contains(b.View(0).Marks, m => m.Id == 9 && m.Motion.Ymm == rake.M.Ymm);
        Assert.NotNull(b.View(1).Ship(9));
        Assert.Equal((1, -1), (b.View(1).Reserve.Length, b.View(1).NextAt));

        Kill(b, 5, 8);
        Until(b, () => !b.Ships[10].Gone, 210);
        Assert.Contains(b.DrainEvents(), e => e is ShipArrived { Ship: 10, For: 5 });
        Assert.Equal(8, b.Ships.Count(s => !s.Gone && s.Side == 1));
    }

    // m7-space-battle T396: not within 3 km of an enemy: further back, or aside; where he is near all of it, as far from him as there is room; and never in a rock
    [Fact]
    public void NotIntoTheGuns()
    {
        var b = Eight(Open with { Rocks = Scene("five-wasps").Rocks }, Waits("Rake"));
        Kill(b, 3, 8);
        for (int i = 0; i < 150; i++) b.Step();
        Put(b.Ships[8], 0, -7000); // it stands where they came from
        Until(b, () => !b.Ships[9].Gone, 80);
        Assert.True(Apart(b.Ships[8], b.Ships[9]) >= 3000, $"{Apart(b.Ships[8], b.Ships[9])} m");
        Assert.All(b.Ships.Where(s => !s.Gone && s.Id != 9), s => Assert.True(Apart(s, b.Ships[9]) > 500, $"{s.Id}: {Apart(s, b.Ships[9])} m"));
    }

    private static long Apart(SpaceShip a, SpaceShip b) => SpaceMath.Length(a.M.X / 1_000_000 - b.M.X / 1_000_000, a.M.Y / 1_000_000 - b.M.Y / 1_000_000);

    // m7-space-battle T397: a side that runs gets nobody more: the battle is over when its last ship is gone, and those that waited were never in it
    [Fact]
    public void NobodyComesToRun()
    {
        var b = Eight(Open, Waits("Rake"), Waits("Dodger"));
        for (int i = 0; i < 8; i++) { Put(b.Ships[i], -3500 + i * 1000, -7000); b.Submit(SpaceOrder.Retreat(i)); }
        Until(b, () => b.Result != null, 3000);
        Assert.Equal(0, b.Result!.Winner);
        Assert.DoesNotContain(b.DrainEvents(), e => e is ShipArrived);
        Assert.Equal((ShipFate.Waiting, ShipFate.Waiting), (b.Ships[9].Fate, b.Ships[10].Fate));
        // with one that stays there is somebody to help
        var c = Eight(Open, Waits("Rake"));
        for (int i = 0; i < 7; i++) { Put(c.Ships[i], -3500 + i * 1000, -7000); c.Submit(SpaceOrder.Retreat(i)); }
        Until(c, () => !c.Ships[9].Gone, 3000);
    }

    // m7-space-battle T398: the last ship on the field is destroyed while others wait: the battle goes on, the next one comes and has the Admiral aboard
    [Fact]
    public void TheLastOneFalls()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Wasp", 0, 5000, 0), At("Mandate", 0, 6500, 180), Waits("Rake")) }, Real, 1, true, true);
        Kill(b, 0, 1);
        Assert.Null(b.Result);
        Assert.Equal(-1, b.Flagship(1));
        Until(b, () => !b.Ships[2].Gone, 210);
        Assert.Null(b.Result);
        Assert.Equal(2, b.Flagship(1));
        Kill(b, 2, 1); b.Step();
        Assert.Equal((0, SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason));
    }

    // m7-space-battle T399: squadrons come with their ship; and where only so many may be in the battle at once, the next one aboard is ready when one is lost; with their ship they go
    [Fact]
    public void SquadronsWaitToo()
    {
        var b = Eight(Open, Waits("Ark", "Ox", "Ox"));
        Assert.All(b.Fighters, f => Assert.Equal(ShipFate.Waiting, f.Fate));
        Kill(b, 3, 8);
        Until(b, () => !b.Ships[9].Gone, 210);
        Assert.All(b.Fighters, f => Assert.Equal((ShipFate.OnField, 9), (f.Fate, f.Squadron!.Carrier)));

        b = SB.Create(Open with { MostSquadrons = 2, Ships = ImmutableArray.Create(At("Ark", 0, -6000, 0) with { Squadrons = ImmutableArray.Create("Ox", "Ox", "Ox") }, At("Mandate", 0, 6500, 180)) }, Real, 1, true, true);
        b.Step();
        Assert.Equal(new[] { ShipFate.OnField, ShipFate.OnField, ShipFate.Waiting }, b.Fighters.Select(f => f.Fate));
        b.Fighters[0].Gone = true; b.Step();
        Assert.Equal(ShipFate.OnField, b.Fighters[2].Fate);

        b = SB.Create(b.Scene, Real, 1, true, true);
        Kill(b, 0, 1);
        Assert.Equal(ShipFate.Destroyed, b.Fighters[2].Fate); // the other two had been sent out
    }

    // m7-space-battle T400: written down and flown again it is the same battle, with those that waited
    [Fact]
    public void TheRecordKnowsThem()
    {
        var b = SB.Create(Scene("five-wasps") with { MostSquadrons = 1, Ships = ImmutableArray.Create(At("Wasp", 0, 4000, 0) with { HullMilli = 1000 }, At("Mandate", 0, 6000, 180), Waits("Ark", "Ox", "Ox")) }, Real, 1, true, true);
        b.Submit(SpaceOrder.Attack(1, 0)); b.Submit(SpaceOrder.Attack(0, 1));
        for (int end = 3000; b.Ships[2].Fate == ShipFate.Waiting && b.Tick < end;) b.Step();
        for (int k = 0; k < 100; k++) b.Step();
        Assert.Contains(b.DrainEvents(), e => e is ShipArrived { Ship: 2, For: 0 });
        Assert.Contains("squadrons 1", b.Record.Lines());
        var again = SpaceRecord.Of(b.Record.Lines().ToList());
        Assert.Equal(b.StateHash(), again.Again(Path.Combine(TestData.RepoRoot, "data", "design"), Real).StateHash());
        Assert.Null(again.PartsAt);
    }
}
