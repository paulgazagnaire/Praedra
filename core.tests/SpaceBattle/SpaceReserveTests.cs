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

    // m7-space-battle T293: while a field is there nobody comes out of the Deep, neither the enemies of the ship that makes it nor its friends: the seconds stand still, both sides know it, and go on when it is off
    [Fact]
    public void AFieldKeepsThemOut()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Rake", 0, -6500, 0), At("Subpoena", 0, 6500, 180), Waits("Wasp"), Waits("Writ")) }, Real, 1, true, true);
        b.Submit(SpaceOrder.Stop(0)); b.Submit(SpaceOrder.Stop(1));
        for (int i = 0; i < 60; i++) b.Step();
        int left = b.View(1).NextAt - b.Tick;
        Assert.InRange(left, 130, 145); // both have room for one more: they have been on their way for six seconds
        Assert.False(b.View(0).Shut || b.View(1).Shut);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On));
        for (int i = 0; i < 400; i++) b.Step();
        Assert.True(b.View(0).Shut && b.View(1).Shut);
        Assert.Equal((ShipFate.Waiting, ShipFate.Waiting), (b.Ships[2].Fate, b.Ships[3].Fate));
        int stands = b.View(1).NextAt - b.Tick;
        Assert.InRange(left - stands, Real.Params.FieldBuildTicks - 2, Real.Params.FieldBuildTicks + 2);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.Off));
        for (int i = 0; i < stands - 3; i++) b.Step();
        Assert.Equal((ShipFate.Waiting, ShipFate.Waiting), (b.Ships[2].Fate, b.Ships[3].Fate));
        for (int i = 0; i < 6; i++) b.Step();
        Assert.Equal((ShipFate.OnField, ShipFate.OnField), (b.Ships[2].Fate, b.Ships[3].Fate));
    }

    // m7-space-battle T294: the last ship on the field is destroyed under an enemy field: nobody can come to its help, the battle is over, and those that waited were never in it
    [Fact]
    public void ShutOutIsLost()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Wasp", 0, 5000, 0), At("Mandate", 0, 6500, 180), At("Subpoena", 2500, 6500, 180), Waits("Rake")) }, Real, 1, true, true);
        b.Submit(SpaceOrder.Field(2, FieldSwitch.On));
        for (int i = 0; i < Real.Params.FieldBuildTicks + 2; i++) { Put(b.Ships[0], 0, -7000); b.Step(); }
        Kill(b, 0, 1); b.Step();
        Assert.Equal((0, SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason));
        Assert.Equal(ShipFate.Waiting, b.Ships[3].Fate);
    }

    // m7-space-battle T295: the computer's Subpoena shuts the door as soon as the first of eight enemies is lost, in the campaign, where more of them may wait; where nobody has more than eight, or while a ship of
    // its own waits, it does not
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void TheComputerShutsTheDoor(bool campaign, bool ownWaits, bool shuts)
    {
        var data = With(p => p with { Fog = false });
        var ships = Enumerable.Range(0, 8).Select(i => At("Wasp", -4900 + i * 1400, -4500, 180)).Append(At("Mandate", 0, 6500, 180)).Append(At("Subpoena", 2500, 6500, 180));
        if (ownWaits) ships = ships.Concat(Enumerable.Range(0, 6).Select(i => At("Writ", -3500 + i * 1400, 4500, 180))).Append(Waits("Writ"));
        var b = SB.Create(Open with { MostSquadrons = campaign ? 24 : 0, Ships = ships.ToImmutableArray() }, data, 1, true, true);
        var admiral = new ComputerAdmiral(0, data.Admirals[(int)AdmiralGrade.Normal], 1);
        void Lead(int n) { for (int k = 0; k < n; k++) { b.Step(); foreach (var o in admiral.Think(b.View(0))) if (o.Kind == SpaceOrderKind.Field) b.Submit(o); } }
        Lead(30);
        Assert.NotEqual(FieldSwitch.On, b.View(0).Ship(9)!.Field!.Switch);
        b.Ships[3].Hull = 1; b.Ships[3].Shield = 0; Put(b.Ships[3], 0, 5000);
        for (int k = 0; k < 600 && !b.Ships[3].Gone; k++) Lead(1);
        Assert.True(b.Ships[3].Gone);
        Lead(70);
        Assert.Equal(shuts, b.View(0).Shut);
        if (ownWaits) Assert.Equal(FieldSwitch.Off, b.View(0).Ship(9)!.Field!.Switch);
    }

    // m7-space-battle T701 (§31.1, §32): what stands behind `then` in a fleet of space-fights.csv waits in the Deep: it is in none of the two fleets that meet, it comes 20 s after the first of its side is lost, the enemy
    // is told of nobody, and it makes another fight of it for the count (31.11). While there is room for them among the eight nobody waits: that row is refused
    [Fact]
    public void SomeOfANamedFightComeLater()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design"); var plain = SpaceFight.Load(design, "what-the-hand-left") with { Later = Behind("") }; var fight = plain with { Later = Behind("Ark(Fang Ox)+Shiv") };
        static ImmutableArray<ImmutableArray<FleetShip>> Behind(string line) => ImmutableArray.Create(ImmutableArray<FleetShip>.Empty, line.Length == 0 ? ImmutableArray<FleetShip>.Empty : SpaceFleet.Parse(line).Ships);
        Assert.NotEqual(plain.Print, fight.Print);
        var scene = fight.Scene(design, Real); int all = plain.Fleets[0].Ships.Length + plain.Fleets[1].Ships.Length;
        Assert.Equal(8, plain.Fleets[1].Ships.Length); Assert.Equal((all, all + 2), (plain.Scene(design, Real).Ships.Length, scene.Ships.Length));
        Assert.Equal(new[] { ("Ark", true), ("Shiv", true) }, scene.Ships.Skip(all).Select(s => (s.Class, s.Waits))); Assert.All(scene.Ships.Take(all), s => Assert.False(s.Waits));
        var again = scene.Start(5, Real); Assert.Equal(scene.Ships.Select(s => (s.Class, s.Waits)), again.Ships.Select(s => (s.Class, s.Waits))); Assert.NotEqual(scene.Ships[0], again.Ships[0]); // the same ones from another start
        Assert.Equal((8, 10, "Shiv"), (scene.Fleet(0, Real).Ships.Length, scene.Fleet(1, Real).Ships.Length, scene.Fleet(1, Real).Ships[^1].Class)); // the picture before a battle of the campaign shows a player his own waiting ones too

        var b = SB.Create(scene, Real, 1, true, true); b.Step(); Assert.Equal((2, 0), (b.View(1).Reserve.Length, b.View(0).Reserve.Length)); Assert.Equal(2, b.Fighters.Count(f => f.Squadron!.Carrier == all));
        int lost = b.Ships.First(s => s.Side == 1 && s.Class.Small).Id; b.Ships[lost].Hull = 0; Until(b, () => b.Ships[lost].Gone, 5); int gone = b.Tick;
        Until(b, () => !b.Ships[all].Gone, 210); Assert.InRange(b.Tick - gone, 199, 201); Assert.True(b.Ships[all + 1].Gone);
    }

    // m7-space-battle T701: the file itself
    [Theory, InlineData("Barricade+Rake*7 then Ark*2", 2), InlineData("Barricade+Rake*7", 0), InlineData("Barricade+Rake*6 then Ark", -1), InlineData("Barricade+Rake*7 then Ark then Ark", -1)]
    public void TheWordForItInTheFile(string fleet, int later)
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string[] rows = File.ReadAllLines(Path.Combine(TestData.RepoRoot, "data", "design", SpaceFight.File)); string row = rows.Single(r => r.StartsWith("what-the-hand-left,", StringComparison.Ordinal)); int from = row.IndexOf("Barricade", StringComparison.Ordinal);
            File.WriteAllLines(Path.Combine(dir, SpaceFight.File), [rows[0], row[..from] + fleet + row[row.IndexOf(',', from)..]]);
            if (later < 0) { Assert.Throws<Praedra.Core.Data.DataLoadException>(() => SpaceFight.All(dir)); return; }
            var fight = Assert.Single(SpaceFight.All(dir)); Assert.Equal((8, later, 0), (fight.Fleets[1].Ships.Length, fight.Later[1].Length, fight.Later[0].Length));
        }
        finally { Directory.Delete(dir, true); }
    }
}
