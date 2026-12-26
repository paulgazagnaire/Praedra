using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A fight about a place: who came for it wins when one of his big ships has stood there long enough. rule: m7-space-battle §31.9</summary>
public class SpaceHoldTests
{
    private static readonly string Data = Path.Combine(TestData.RepoRoot, "data"), Design = Path.Combine(Data, "design");
    private static readonly SpaceData Real = SpaceData.Load(Data, SpaceParams.Load(Design)), Stops = SpaceData.Load(Data, SpaceParams.Load(Design) with { HoldGuardStops = true });
    private const int Needs = 300;

    /// <summary>The place is in the south, 2 km round 0, -5000. The Hand guards it and stands far away in the north, out of sight; ship 1 and 2 are big, 3 is a Dodger, all of the Collective.</summary>
    private static SB Moon(SpaceData? data = null, (long X, long Y)? guard = null, params (string Class, long X, long Y)[] comers) => SB.Create(Open with
    {
        Ships = comers.Select(c => At(c.Class, c.X, c.Y, 180)).Prepend(At("Mandate", guard?.X ?? 0, guard?.Y ?? 6500, 0)).ToImmutableArray(),
        Task = new SpaceTask(SpaceTaskKind.Hold, 0, ImmutableArray<int>.Empty, Needs) { Place = new GroundMark("Tabularium", 0, -5_000_000, 2_000_000) },
    }, data ?? Real, 1, true, true);

    private static void Go(SB b, int ticks) { for (int k = 0; k < ticks && b.Result == null; k++) b.Step(); }

    // m7-space-battle T370: a big ship of theirs stands there for so long: won, in that very tick; both sides know who it is and how long already, and the guard sees it, though none of his ships is near
    [Fact]
    public void LongEnough()
    {
        var b = Moon(comers: ("Rake", 0, -3500));
        Assert.Equal((-1, 0), b.View(0).TaskHeld);
        Go(b, Needs - 1);
        Assert.Null(b.Result);
        Assert.Equal(((1, Needs - 1), (1, Needs - 1), (1, Needs - 1)), (b.View(0).TaskHeld, b.View(1).TaskHeld, b.View(null).TaskHeld));
        Assert.NotNull(b.View(0).Ship(1)); Assert.Null(b.View(1).Ship(0));
        b.Step();
        Assert.Equal(new SpaceResult(1, SpaceEndReason.Task, Needs), b.Result! with { LongestSilence = 0 });
        Assert.False(SpaceChase.Can(b, 1));
    }

    // m7-space-battle T371: who leaves begins again, and each counts for itself: when the one that has been there longest is gone, the next one still needs its own time
    [Fact]
    public void EachForItself()
    {
        var b = Moon(comers: new[] { ("Rake", 0L, -3500L), ("Rake", 1500L, -2500L) }); // the second one is 2.9 km away
        Go(b, 100);
        Assert.Equal((1, 100), b.View(0).TaskHeld);
        Put(b.Ships[2], 1200, -4500); Go(b, 150);
        Assert.Equal((250, 150, 2, 2), (b.Ships[1].Holds, b.Ships[2].Holds, b.View(0).TaskThere, b.View(1).TaskThere)); // and both sides are told that there are two
        b.Ships[1].Hull = 0; Go(b, 40);
        Assert.Equal((null, (2, 190), 1), (b.Result, b.View(1).TaskHeld, b.View(1).TaskThere));
        Put(b.Ships[2], 1200, -2000); Go(b, 1);
        Assert.Equal((-1, 0), b.View(1).TaskHeld);
        Put(b.Ships[2], 1200, -4500); Go(b, Needs - 1);
        Assert.Null(b.Result);
        Go(b, 1);
        Assert.Equal((1, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
    }

    // m7-space-battle T372: a small ship takes no moon, but it is seen there; so it is with the guard's own ships: they hold nothing, and the enemy does not see them for it
    [Fact]
    public void SmallShipsDoNotCount()
    {
        var b = Moon(guard: (0, -4000), comers: new[] { ("Dodger", 0L, 7000L), ("Rake", 3000L, 6500L) });
        Go(b, 5);
        Assert.Equal(((-1, 0), true), (b.View(0).TaskHeld, b.View(1).Ship(0) == null));
        Put(b.Ships[0], 0, 5000); Put(b.Ships[2], -7000, 0); Put(b.Ships[1], 0, -5500);
        Go(b, Needs + 50);
        Assert.Equal((null, (-1, 0), true), (b.Result, b.View(0).TaskHeld, b.View(0).Ship(1) != null));
    }

    // m7-space-battle T373: the guard is there as well: it changes nothing, he has to destroy or drive out whoever holds it. With the switch HoldGuardStops the count stands still, and goes on when he is gone
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGuardIsThereToo(bool stops)
    {
        var quiet = stops ? Stops : Real;
        var b = Moon(quiet, (1500, -5500), ("Rake", -1200, -5500));
        void Mended(int ticks) { for (int k = 0; k < ticks && b.Result == null; k++) { foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; } b.Step(); } }
        Mended(100);
        Assert.Equal((stops ? 0 : 100, stops), (b.Ships[1].Holds, b.View(0).TaskStops));
        if (!stops) return;
        Put(b.Ships[0], 0, 6000); Mended(100);
        Assert.Equal((100, false), (b.Ships[1].Holds, b.View(1).TaskStops));
        Put(b.Ships[0], 1500, -5500); Mended(20);
        Assert.Equal(100, b.Ships[1].Holds);
    }

    // m7-space-battle T374: the file of the place gives it a name, the row of the fight says how long; an unknown name, a fight that nobody attacks and a mark without a name are errors. In a wide
    // field the mark goes out with everything else and is as big as before
    [Fact]
    public void TheFilesSayIt()
    {
        string dir = Directory.CreateTempSubdirectory("praedra-hold").FullName;
        var plain = SpaceData.Load(Path.GetDirectoryName(Design)!, Real.Params with { FightAdmirals = false }); // this folder holds a place and no Admirals
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, SpaceGround.Folder));
            string from = Path.Combine(Design, SpaceGround.Folder, "shallows.csv"), to = Path.Combine(dir, SpaceGround.Folder, "shallows.csv");
            void Write(string row) => File.WriteAllText(to, File.ReadAllText(from).TrimEnd() + "\n" + row + "\n");
            Write("shallows,mark,0,Tabularium,300,-4500,2800,,\"test\"");
            var ground = SpaceGround.Load(dir, "shallows");
            Assert.Equal(new[] { new GroundMark("Tabularium", 300_000, -4_500_000, 2_800_000) }, ground.Marks);
            Assert.Equal(new[] { new GroundMark("Tabularium", 440_000, -6_600_000, 2_800_000) }, ground.Wide.Marks);
            var fight = SpaceFight.All(Design).First(f => f.Ground == "shallows" && !f.Fleets.IsEmpty) with { Attacker = 1 };
            var scene = (fight with { Task = "hold: Tabularium for 60 s" }).Scene(dir, plain);
            Assert.Equal((SpaceTaskKind.Hold, 0, 600, ground.Marks[0]), (scene.Task!.Kind, scene.Task.Side, scene.Task.Ready, scene.Task.Place!.Value));
            Assert.Empty(scene.Task.Ships);
            foreach (string wrong in new[] { "hold: Archive for 60 s", "hold: Tabularium", "hold: Tabularium for 0 s" }) Assert.Throws<DataLoadException>(() => (fight with { Task = wrong }).Scene(dir, plain));
            Assert.Throws<DataLoadException>(() => (fight with { Attacker = -1, Task = "hold: Tabularium for 60 s" }).Scene(dir, plain));
            Write("shallows,mark,0,,300,-4500,2800,,\"test\"");
            Assert.Throws<DataLoadException>(() => SpaceGround.Load(dir, "shallows"));
        }
        finally { Directory.Delete(dir, true); }
    }

    // m7-space-battle T375: the record keeps the place, and the same battle ends in the same tick when it is fought again
    [Fact]
    public void WrittenDownAndFoughtAgain()
    {
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Of("Mandate"), SpaceFleet.Of("Ark", "Rake"), 1, 1, Real);
        var ark = scene.Ships[1];
        scene = scene with { Task = new SpaceTask(SpaceTaskKind.Hold, 0, ImmutableArray<int>.Empty, Needs) { Place = new GroundMark("Old Moon", ark.X, ark.Y - 3_000_000, 2_000_000) } };
        var b = SB.Create(scene, Real, 5);
        b.Submit(SpaceOrder.Move(1, (ark.X, ark.Y - 3_000_000)));
        Go(b, 6000);
        Assert.Equal((1, SpaceEndReason.Task), (b.Result!.Winner, b.Result.Reason));
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(scene.Task, record.Task! with { Ships = scene.Task!.Ships });
        var again = record.Again(Design, Real);
        Assert.Null(record.PartsAt);
        Assert.Equal((b.StateHash(), b.Result), (again.StateHash(), again.Result));
    }

    // m7-space-battle T376: another start of a fight has the same task, about the same ships; without a class of ships it is still about the same ones, and without its own ships there is no task
    [Fact]
    public void AnotherStartHasTheSameTask()
    {
        foreach (var fight in SpaceFight.All(Design).Where(f => f.Task != ""))
        {
            var scene = fight.Scene(Design, Real);
            var other = scene.Start(7, Real);
            Assert.NotEqual(scene.Ships.Select(s => (s.X, s.Y)), other.Ships.Select(s => (s.X, s.Y)));
            Assert.Equal(scene.Ships.Select(s => s.Class), other.Ships.Select(s => s.Class));
            Assert.Same(scene.Task, other.Task);
string[] About(SpaceScene s) => s.Task!.Ships.Select(i => s.Ships[i].Class).ToArray();
            foreach (string cls in scene.Ships.Select(s => s.Class).Distinct().Except(About(scene))) Assert.Equal(About(scene), About(scene.Without(cls)));
            foreach (string cls in About(scene).Distinct()) Assert.True(scene.Without(cls).Task is null || !About(scene.Without(cls)).Contains(cls));
        }
    }

    // m7-space-battle T525: every named fight about a place, twelve starts: nobody who comes for it starts inside, and every big ship of theirs has room to stand there. In Among the Dead the guard starts more than 5 km from the
    // middle, further than any gun reaches: he has to go there (order 153, nobody wins a named fight asleep)
    [Fact]
    public void ThePlaceIsNotWonFromTheStart()
    {
        var fights = SpaceFight.All(Design).Where(f => f.Task.StartsWith("hold:", StringComparison.Ordinal)).ToList();
        Assert.Contains(fights, f => f.Id == "among-the-dead");
        foreach (var fight in fights)
            for (ulong n = 0; n < 12; n++)
            {
                var scene = fight.Scene(Design, Real, n); var place = scene.Task!.Place!.Value;
                Assert.Equal(place, SpaceTask.Prize(fight.Task, scene.Ground!)); // what the chart shows before there is a battle
                Assert.DoesNotContain(scene.Ships, s => Real[s.Class].Side != scene.Task.Side && place.Has(s.X, s.Y));
                if (fight.Id == "among-the-dead") Assert.All(scene.Ships.Where(s => Real[s.Class].Side == scene.Task.Side), s => Assert.True(SpaceMath.Length(s.X - place.X, s.Y - place.Y) > 5000 * M, $"{s.Class}, start {n}"));
                foreach (var c in scene.Ships.Select(s => Real[s.Class]).Where(c => c.Side != scene.Task.Side && !c.Small).Distinct())
                    Assert.True(Room(scene, place, c), $"{fight.Id}: no room for a {c.Name} at the {place.Name}");
            }

        static bool Room(SpaceScene scene, GroundMark place, SpaceClass c)
        {
            for (long x = -place.ReachMm; x <= place.ReachMm; x += 200_000)
                for (long y = -place.ReachMm; y <= place.ReachMm; y += 200_000)
                    if (place.Has(place.X + x, place.Y + y) && scene.RockCircles.All(q => SpaceMath.Length(place.X + x - q.X, place.Y + y - q.Y) >= q.R + c.RockRoomMm)) return true;
            return false;
        }
    }

    // m7-space-battle T526: nobody wins Among the Dead asleep (order 153): no order at all against Normal, 12 starts, at most 4 won (the mark is 40 of 100; counted over 32 starts: 1)
    [Fact, Trait("Category", "Play")]
    public void NobodyWinsAsleep()
    {
        var fight = SpaceFight.Load(Design, "among-the-dead"); int won = 0;
        Parallel.For(1, 13, n =>
        {
            var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n); var they = SpaceFight.Enemy(b.Scene, 1 - fight.Side, AdmiralGrade.Normal, (ulong)n);
            while (b.Result == null) { foreach (var o in they.Think(b.View(1 - fight.Side))) b.Submit(o); b.Step(); }
            if (b.Result.Winner == fight.Side) Interlocked.Increment(ref won);
        });
        Assert.InRange(won, 0, 4);
    }
}
