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

    // m7-space-battle T860: his whole fleet and one ordinary click on the wreck, in the middle of the ring and near its rim on four sides: every big ship of his comes to rest inside. Nobody leads the other side.
    // With each keeping its place to the others (25.7) one to three of the five lay outside after every one of 52 clicks
    [Theory, InlineData(0, 0), InlineData(0, 90), InlineData(90, 90), InlineData(180, 90), InlineData(270, 90), InlineData(0, 0, 2), InlineData(0, 0, 13)] // starts 2 and 13: the wreck on the western rim had pushed the Grudge out of the ring
    public void OneClickPutsEveryBigShipInside(int degrees, int percent, int number = 1)
    {
        var start = Fight.Scene(Design, Real, (ulong)number); var place = start.Task!.Place!.Value; var b = SB.Create(start, Real, (ulong)number); b.Step(); var view = b.View(Fight.Side);
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        var own = view.Ships.Where(s => s.Side == Fight.Side).ToList(); long r = place.ReachMm * percent / 100; int to = degrees * SpaceMath.Degree;
        var ends = Formation.Around(view, own.Select(s => s.Id).ToList(), own.Select(s => (s.Motion.Xmm, s.Motion.Ymm)).ToList(), (place.X + SpaceMath.Scale(r, SpaceMath.Sin(to)), place.Y + SpaceMath.Scale(r, SpaceMath.Cos(to))));
        foreach (var o in Formation.InTurn(view, own.Select((s, i) => SpaceOrder.Move(s.Id, ends[i])).ToList())) b.Submit(o);
        var big = b.Ships.Where(s => s.Side == Fight.Side && !s.Class.Small).ToList(); Assert.Equal(5, big.Count); bool There(SpaceShip s) => place.Has(s.Motion.Xmm, s.Motion.Ymm);
        while (b.Result == null && b.Tick < 1400 && !big.All(s => There(s) && s.Motion.Speed == 0)) b.Step();
        Assert.All(big, s => Assert.True(There(s), $"{s.Class.Name} {SpaceMath.Length(s.Motion.Xmm - place.X, s.Motion.Ymm - place.Y) / 1000000.0:0.0} km from the middle, tick {b.Tick}, {b.Result}"));
    }

    // m7-space-battle T862: one count at a time, in this fight only: the first that comes is counted; when the flagship comes it takes the count over as it stands; when that one leaves the strongest of the others begins
    // at nothing, and when it is back they go on with it. In a fight without these words each has its own (T371)
    [Fact]
    public void TheNamesAreReadToOneShip()
    {
        var start = Fight.Scene(Design, Real, 1); var place = start.Task!.Place!.Value; Assert.Equal(new[] { Fight.Id }, SpaceFight.All(Design).Where(f => f.Scene(Design, Real, 1).Task is { OneCount: true }).Select(f => f.Id));
        var b = SB.Create(start, Real, 1); foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive)); var big = b.Ships.Where(s => s.Side == Fight.Side && !s.Class.Small).ToList();
        int flag = b.Flagship(Fight.Side); Assert.Equal("Jubilee", b.Ships[flag].Class.Name);
        bool There(SpaceShip s) => place.Has(s.Motion.Xmm, s.Motion.Ymm); (int Ship, int Ticks) Held() => b.View(Fight.Side).TaskHeld;
        void Until(Func<bool> so, int most) { for (int end = b.Tick + most; b.Tick < end && !so();) { b.Step(); Assert.Equal(big.Any(There) ? 1 : 0, big.Count(s => s.Holds > 0)); } Assert.True(so(), $"tick {b.Tick}"); }
        foreach (var s in big.Where(s => s.Id != flag)) b.Submit(SpaceOrder.Move(s.Id, (place.X, place.Y))); Until(() => big.Any(There), 900); int first = Held().Ship; Assert.True(first >= 0 && first != flag);
        b.Submit(SpaceOrder.Move(flag, (place.X, place.Y))); int had = 0; Until(() => { if (There(b.Ships[flag])) return true; had = b.Ships[first].Holds; return false; }, 900); Assert.True(had > 1); Assert.Equal((flag, had + 1), Held()); Assert.Equal((0, had), (b.Ships[first].Holds, b.Ships[first].Stood));
        Until(() => big.All(There), 900); Assert.Equal(flag, Held().Ship); Assert.Equal(5, b.View(Fight.Side).TaskThere);
        b.Submit(SpaceOrder.Move(flag, (place.X, place.Y + 2L * place.ReachMm))); Until(() => !There(b.Ships[flag]), 900); Assert.Equal((big.Where(s => s.Id != flag).OrderByDescending(s => s.Hull).ThenBy(s => s.Id).First().Id, 1), Held());
        b.Submit(SpaceOrder.Move(flag, (place.X, place.Y))); Until(() => { if (There(b.Ships[flag])) return true; had = Held().Ticks; return false; }, 900); Assert.Equal((flag, had + 1), Held());
    }

    // m7-space-battle T864 (§16, §31.9): the record keeps that there is one count: the flagship has had a minute of it beside four others and leaves, and the battle fought again from its lines goes the same way
    [Fact]
    public void WrittenDownItIsStillOneCount()
    {
        var start = Fight.Scene(Design, Real, 1); var place = start.Task!.Place!.Value; var b = SB.Create(start, Real, 1); int flag = b.Flagship(Fight.Side); foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        foreach (var s in b.Ships.Where(s => s.Side == Fight.Side && !s.Class.Small)) b.Submit(SpaceOrder.Move(s.Id, (place.X, place.Y)));
        while (b.Result == null && b.Tick < 2400) { b.Step(); if (b.Ships[flag].Holds == 600) b.Submit(SpaceOrder.Move(flag, (place.X, place.Y + 2L * place.ReachMm))); }
        var read = SpaceRecord.Of(b.Record.Lines()); Assert.True(read.Task!.OneCount); var again = read.Again(Design, Real); Assert.Null(read.PartsAt); Assert.Equal((b.Tick, b.Result, b.StateHash()), (again.Tick, again.Result, again.StateHash()));
    }

    // m7-space-battle T863: his whole fleet goes to the wreck with one click and Normal leads the other side: whenever the ship that is counted is shot down while others stand there, the strongest of those begins at nothing in the same tick, and never does another one's
    // count go on for it. Two starts, at least two such losses
    [Fact]
    public void WhenItIsLostTheNextOneBegins()
    {
        int lost = 0; string said = "";
        for (ulong seed = 1; seed <= 2; seed++)
        {
            var start = Fight.Scene(Design, Real, seed); var place = start.Task!.Place!.Value; var b = SB.Create(start, Real, seed); var foe = SpaceFight.Enemy(start, 1 - Fight.Side, AdmiralGrade.Normal, seed + 1_000_003); bool There(SpaceShip s) => s.Side == Fight.Side && !s.Class.Small && s.Fate == ShipFate.OnField && place.Has(s.Motion.Xmm, s.Motion.Ymm);
            var view = b.View(Fight.Side); var own = view.Ships.Where(s => s.Side == Fight.Side).ToList(); var ends = Formation.Around(view, own.Select(s => s.Id).ToList(), own.Select(s => (s.Motion.Xmm, s.Motion.Ymm)).ToList(), (place.X, place.Y)); foreach (var o in Formation.InTurn(view, own.Select((s, i) => SpaceOrder.Move(s.Id, ends[i])).ToList())) b.Submit(o);
            while (b.Result == null && b.Tick < 4000)
            {
                var had = b.Ships.FirstOrDefault(s => s.Holds > 0); int count = had?.Holds ?? 0; foreach (var o in foe.Think(b.View(1 - Fight.Side))) b.Submit(o); b.Step(); if (had == null || had.Fate != ShipFate.Destroyed || b.Result != null) continue;
                var there = b.Ships.Where(There).ToList(); if (there.Count == 0) { Assert.DoesNotContain(b.Ships, s => s.Holds > 0); continue; }
                lost++; var next = b.Ships.Single(s => s.Holds > 0); Assert.Equal(1, next.Holds); Assert.True(next.Id == b.Flagship(Fight.Side) || next.Id == there.OrderByDescending(s => s.Hull).ThenBy(s => s.Id).First().Id, $"seed {seed}, tick {b.Tick}: {next.Class.Name} after {had.Class.Name} with {count}");
            }
            said += $"start {seed}, tick {b.Tick}, {b.Result}, lost {string.Join(", ", b.Ships.Where(s => s.Side == Fight.Side && s.Fate == ShipFate.Destroyed).Select(s => $"{s.Class.Name} {s.Stood}"))}; ";
        }
        Assert.True(lost >= 2, $"{lost}: {said}");
    }

    // m7-space-battle T861: beside the ring, for the side that guards it nearer to the rim than to the middle, and in a fight about no place nothing has changed: each keeps its place to the others, to the millimetre
    [Fact]
    public void ElsewhereEachKeepsItsPlace()
    {
        var start = Fight.Scene(Design, Real, 1); var place = start.Task!.Place!.Value; var b = SB.Create(start, Real, 1); var other = SpaceFight.Load(Design, "no-cover"); var none = SB.Create(other.Scene(Design, Real, 1), Real, 1);
        void Same(SpaceView v, int side, long x, long y)
        {
            var own = v.Ships.Where(s => s.Side == side).ToList(); var from = own.Select(s => (X: s.Motion.Xmm, Y: s.Motion.Ymm)).ToList(); long mx = from.Sum(p => p.X) / from.Count, my = from.Sum(p => p.Y) / from.Count;
            Assert.Equal(from.Select(p => (p.X - mx + x, p.Y - my + y)), Formation.Around(v, own.Select(s => s.Id).ToList(), from, (x, y)));
        }
        Same(b.View(Fight.Side), Fight.Side, place.X, place.Y + place.ReachMm + 1000); Same(b.View(1 - Fight.Side), 1 - Fight.Side, place.X, place.Y + place.ReachMm * 6 / 10); Same(none.View(other.Side), other.Side, 0, 0);
    }

    // m7-space-battle T694: the names of the dead: twenty-four, each once, each as long as every other, the first at once and the last before the place is taken; whoever leaves begins at the first again, and the
    // longest stretch is what the card counts. Only this fight has them, and who has the last word leads the fleet that comes for the wreck
    [Fact]
    public void TheDeadAreCalledWhileSomebodyStandsThere()
    {
        var roll = SpaceRollCall.Load(Design, Fight.Id)!; var start = Fight.Scene(Design, Real, 1); var place = start.Task!.Place!.Value; int takes = start.Task.Ready; int Begins(int n) => (n * takes + 23) / 24 + 1; // the first tick of the name after so many others: 135 s are not 24 whole names of ticks
        Assert.Equal((24, 24), (roll.Names.Length, roll.Names.Distinct().Count()));
        Assert.Equal((0, 1, 1, 2, 23, 24, 24), (roll.Read(0, takes), roll.Read(1, takes), roll.Read(Begins(1) - 1, takes), roll.Read(Begins(1), takes), roll.Read(Begins(23) - 1, takes), roll.Read(Begins(23), takes), roll.Read(takes, takes)));
        Assert.Equal(SpaceLeaders.Load(Data).Pair(Fight.Id).Collective, roll.By); Assert.NotEmpty(roll.Last);
        Assert.All(SpaceFight.All(Design).Where(f => f.Id != Fight.Id), f => Assert.Null(SpaceRollCall.Load(Design, f.Id)));

        var b = SB.Create(start, Real, 1); int who = Enumerable.Range(0, start.Ships.Length).First(i => Real[start.Ships[i].Class] is { Small: false } c && c.Side == Fight.Side);
        b.Submit(SpaceOrder.Move(who, (place.X, place.Y))); while (b.Ships[who].Holds < 300 && b.Tick < 2400) b.Step();
        int stood = b.Ships[who].Holds; Assert.Equal((300, stood), (stood, b.Ships[who].Stood)); b.Submit(SpaceOrder.Move(who, (place.X, place.Y + 2L * place.ReachMm))); while (b.Ships[who].Holds > 0 && b.Tick < 4800) { stood = b.Ships[who].Holds; b.Step(); }
        Assert.Equal((0, stood), (b.Ships[who].Holds, b.Ships[who].Stood)); Assert.InRange(stood, 300, takes - 1);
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
