using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;
using Side = Praedra.Core.Clock.Side;

namespace Praedra.Core.Tests.Battle;

/// <summary>What the card on the map stands on: is a battle that was left in the middle the same one afterwards. rule: 78-the-campaign-fights 4, 5, 11</summary>
public class CampaignCardTests
{
    private static readonly CampaignPlaces Places = GameData.Default.Space!.Value;
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");

    private static int _next = 500_000;
    private static BattleUnit Unit(string cls, int carrier = 0, double hull = 1)
    {
        var c = Fleets.World.Ships.Value[cls]; bool harvester = cls == EconomyModule.HarvesterClass, ship = harvester || Places.Data[cls].Fighter == null;
        var u = new BattleUnit { ObjectId = Interlocked.Increment(ref _next), Side = harvester ? Side.Hand : (Side)Places.Data[cls].Side, Class = c, IsCapital = ship, HullMax = ship ? c.Hull : 96, Carrier = carrier };
        u.Hull = Math.Floor(u.HullMax * hull);
        return u;
    }
    private static CampaignForce Force(params string[] classes) => Force(classes.Select(c => Unit(c)).ToArray());
    private static CampaignForce Force(params BattleUnit[] units)
    {
        for (int i = 0; i < units.Length; i++) units[i].Index = i;
        return new CampaignForce("Nowhere", 7, units);
    }

    // m7-campaign-battles CB51: whoever plays stands at the near edge, attacker or not; nobody changes sides for it, and the outcome speaks of the same units
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void CB51_ThePlayerStandsAtTheNearEdge(int defender)
    {
        var units = new[] { "Mandate", "Warrant", "Rake", "Wasp" }.Select(c => Unit(c)).Append(Unit("Sickle")).ToArray();
        var fight = CampaignFight.Of(Force(units) with { Defender = defender, Leadership = ImmutableArray.Create(40, 72) }, Places);
        foreach (int side in new[] { 0, 1 })
        {
            var his = fight.SeenBy(side);
            Assert.Equal(side, SideOf(his.Scene.Ships[0]));
            Assert.Equal(defender < 0 ? -1 : 1 - defender, his.Scene.Attacker);
            Assert.Equal((40, 72), (his.Scene.Admirals.Hand, his.Scene.Admirals.Collective));
            Assert.All(Enumerable.Range(0, his.Ships.Count), i => Assert.Equal(((int)his.Ships[i].Side, his.Ships[i].Class.Name), (SideOf(his.Scene.Ships[i]), his.Scene.Ships[i].Class)));
            // however the place is turned, its first start is the near one: its bows point to 0 degrees, up on the screen. rule: 78-the-campaign-fights §The rules 10
            long Middle(int s) => his.Scene.Ships.Where(x => SideOf(x) == s).Select(x => x.Y).ToList() is var own ? own.Sum() / own.Count : 0;
            Assert.True(Middle(side) < Middle(1 - side), $"side {side} stands at {Middle(side)}, the other one at {Middle(1 - side)}");
            var outcome = his.Outcome(his.Fight(AdmiralGrade.Easy));
            Assert.True(outcome.Fits(fight.Force));
        }
    }

    private static int SideOf(SpaceStart s) => Places.Data[s.Class].Side;


    // m7-campaign-battles CB51: in a chase the hunter stands behind them, whoever plays
    [Fact]
    public void CB51_AHuntStaysAHunt()
    {
        var fight = CampaignFight.Of(Force("Mandate", "Writ", "Rake") with { Hunted = 1, Defender = 1 }, Places);
        foreach (int side in new[] { 0, 1 }) Assert.Equal(fight.Scene.Ships.Select(s => (s.Class, s.X, s.Y, s.Heading)), fight.SeenBy(side).Scene.Ships.Select(s => (s.Class, s.X, s.Y, s.Heading)));
    }

    // m7-campaign-battles CB52: a battle that was left in the middle, its file cut off, is the same to the last number when it goes on, and the Admiral can bring it to its end
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CB52_LeftInTheMiddle(int side)
    {
        var fight = CampaignFight.Of(Force("Mandate", "Warrant", "Writ", "Rake", "Wasp", "Wasp") with { Defender = 0 }, Places).SeenBy(side);
        var b = fight.Battle(); var enemy = fight.Admiral(1 - side, AdmiralGrade.Normal);
        int own = Enumerable.Range(0, fight.Ships.Count).First(i => (int)fight.Ships[i].Side == side), foe = Enumerable.Range(0, fight.Ships.Count).First(i => (int)fight.Ships[i].Side != side);
        List<string> file = [];
        for (int tick = 0; tick < 700; tick++)
        {
            b.Step(); foreach (var o in enemy.Think(b.View(1 - side))) b.Submit(o);
            if (tick == 20) b.Submit(SpaceOrder.Attack(own, foe));
            if (tick == 600) file = b.Record.Lines().ToList();
        }
        Assert.Null(b.Result);
        file.RemoveAll(l => l.StartsWith("end", StringComparison.Ordinal)); // the game was shut off: no last line
        var left = SpaceRecord.Of(file);
        Assert.True(left.Fits(fight.Data));
        var again = left.Again(Design, fight.Data);
        Assert.Null(left.PartsAt);
        Assert.Equal(left.Ticks, again.Tick);
        Assert.InRange(left.Ticks, 500, 601);
        var twin = fight.Battle(); Assert.Equal(twin.Ships.Select(s => (s.Class.Name, s.M)), left.Begin(Design, fight.Data).Ships.Select(s => (s.Class.Name, s.M)));
        Assert.True(fight.Outcome(fight.Finish(again, AdmiralGrade.Easy)).Fits(fight.Force));
    }

    // m7-campaign-battles CB53: two Writs and two Wasps cannot hurt each other, so their battle is over after 30 s; whoever was told to leave has left all the same, and is not in it again the next day
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CB53_WhoeverIsToLeaveLeaves(int side)
    {
        var fight = CampaignFight.Of(Force("Writ", "Writ", "Wasp", "Wasp"), Places);
        var ended = fight.Fight(AdmiralGrade.Normal, side);
        Assert.Equal((-1, SpaceEndReason.Losses), (ended.Result!.Winner, ended.Result.Reason));
        var left = fight.Outcome(ended).Units.Items.Where(a => a.Left).Select(a => a.Unit);
        Assert.Equal(fight.Force.Units.Where(u => (int)u.Side == side).Select(u => u.ObjectId), left.Order());
        // shut in, they stay
        fight = CampaignFight.Of(Force("Writ", "Writ", "Wasp", "Wasp") with { Trapped = ImmutableArray.Create(side == 0, side == 1) }, Places);
        Assert.DoesNotContain(fight.Outcome(fight.Fight(AdmiralGrade.Normal, side)).Units.Items, a => a.Left);
        // told nothing, they stay
        fight = CampaignFight.Of(Force("Writ", "Writ", "Wasp", "Wasp"), Places);
        Assert.DoesNotContain(fight.Outcome(fight.Fight(AdmiralGrade.Normal)).Units.Items, a => a.Left);
    }

    // m7-campaign-battles CB47: whoever has put his waiting ships into another order and leaves the battle in the middle finds them in that order when he goes on, and each ship's fate is its own
    [Fact]
    public void CB47_HisOrderIsKeptInTheRecord()
    {
        var units = Enumerable.Repeat("Mandate", 8).Append("Writ").Append("Warrant").Append("Bond").Append("Rake").Append("Wasp").Select(c => Unit(c)).ToArray(); units[8].Hull /= 2;
        var fight = CampaignFight.Of(Force(units) with { Defender = 0 }, Places); int[] Waiting(CampaignFight f) => Enumerable.Range(0, f.Ships.Count).Where(i => f.Scene.Ships[i].Waits).Select(i => f.Ships[i].ObjectId).ToArray();
        var order = Waiting(fight).Reverse().ToArray(); Assert.Equal(3, order.Length);
        var b = fight.SeenBy(0, order).Battle(); for (int i = 0; i < 20; i++) b.Step();
        var left = SpaceRecord.Of(b.Record.Lines().ToList());
        var again = fight.AsBegun(0, left);
        Assert.Equal(order, Waiting(again));
        Assert.Equal(left.Ships.Select(s => (s.Class, s.HullMilli)), again.Scene.Ships.Select(s => (s.Class, s.HullMilli)));
        Assert.NotEqual(order, Waiting(fight.SeenBy(0)));
    }

    // m7-campaign-battles CB54: a battle that is over, fought again for whoever looks on: he steps it himself, the record says before every tick what was ordered then, and it ends the same to the last number
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CB54_LookedAtOnceMore(int side)
    {
        var fight = CampaignFight.Of(Force("Mandate", "Warrant", "Writ", "Rake", "Wasp", "Wasp") with { Defender = 1 }, Places).SeenBy(side);
        var b = fight.Fight(AdmiralGrade.Normal);
        var record = SpaceRecord.Of(b.Record.Lines()); var again = record.Begin(Design, fight.Data); var tell = record.Teller(); int steps = 0;
        while (again.Result == null && steps++ < b.Tick + 10) { tell(again); again.Step(); }
        Assert.Equal((b.Tick, b.Result, b.StateHash()), (again.Tick, again.Result, again.StateHash()));
    }

    // m7-campaign-battles CB58: a battle that a person leads from the screen knows his side, also when it was left in the middle; one that his Admiral fights has no person in it
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CB58_WhoLeadsIt(int side)
    {
        var fight = CampaignFight.Of(Force("Mandate", "Warrant", "Writ", "Rake", "Wasp", "Wasp") with { Defender = 1 }, Places).SeenBy(side);
        var b = fight.Battle(person: side); b.Step();
        Assert.Equal(side, b.Scene.Person);
        Assert.Equal(side, SpaceRecord.Of(b.Record.Lines().ToList()).Begin(Design, fight.Data).Scene.Person);
        Assert.Equal(-1, fight.Battle().Scene.Person);
    }
}
