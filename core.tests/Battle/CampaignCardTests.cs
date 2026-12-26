using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;
using Side = Praedra.Core.Clock.Side;

namespace Praedra.Core.Tests.Battle;

/// <summary>What the card on the map stands on: is this battle one to ask about, where does the player stand, and is a battle that was left in the middle the same one afterwards. rule: 78-the-campaign-fights 4, 5, 11</summary>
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
    private static CampaignStakes Stakes(CampaignForce force, int side = 0) => CampaignStakes.Of(force, Places.Data, side);

    // 78-the-campaign-fights 5: which battles he is asked about: a fair fight of two against two, a chase, a leader, home, the harvester, and troop ships that can still run from somebody stronger
    [Fact]
    public void Rule5_WhichBattlesMatter()
    {
        var fair = Stakes(Force("Mandate", "Warrant", "Rake", "Wasp"));
        Assert.Equal((2, 2, true, true), (fair.OurShips, fair.TheirShips, fair.Even, fair.Matters(false, false)));
        Assert.Equal((fair.Ours, fair.Theirs), Stakes(Force("Mandate", "Warrant", "Rake", "Wasp"), 1) is var other ? (other.Theirs, other.Ours) : default);

        Assert.False(Stakes(Force("Writ", "Wasp")).Even); // one against one
        var easy = Stakes(Force("Mandate", "Mandate", "Mandate", "Wasp", "Wasp"));
        Assert.False(easy.Even); Assert.False(easy.Matters(false, false));
        Assert.True(easy.Matters(true, false)); Assert.True(easy.Matters(false, true));
        Assert.True(Stakes(Force("Mandate", "Mandate", "Mandate", "Wasp", "Wasp") with { Hunted = 1 }).Matters(false, false));

        var guarded = Stakes(Force(EconomyModule.HarvesterClass, "Mandate", "Mandate", "Mandate", "Wasp"));
        Assert.True(guarded.Harvester); Assert.True(guarded.Matters(false, false)); Assert.Equal(3, guarded.OurShips);
        Assert.False(Stakes(Force(EconomyModule.HarvesterClass, "Mandate", "Wasp"), 1).Harvester);
    }

    // 78-the-campaign-fights 5: troop ships: asked while they can run, not when they are shut in, their jump drive is broken or their escort is the stronger one
    [Fact]
    public void Rule5_TroopShips()
    {
        var alone = Stakes(Force("Bond", "Rake", "Rake"));
        Assert.Equal((1, true, true), (alone.CanRun, alone.OnlyTroops, alone.Matters(false, false)));
        Assert.False(Stakes(Force("Bond", "Rake", "Rake") with { Trapped = ImmutableArray.Create(true, false) }).Matters(false, false));
        var broken = Unit("Bond"); broken.Hits[(int)SpaceSystem.Jump] = SpaceDamage.Broken;
        Assert.False(Stakes(Force(broken, Unit("Rake"), Unit("Rake"))).Matters(false, false));
        var escorted = Stakes(Force("Bond", "Mandate", "Mandate", "Mandate", "Wasp"));
        Assert.Equal((1, false, false), (escorted.CanRun, escorted.OnlyTroops, escorted.Matters(false, false)));
    }

    // 78-the-campaign-fights 6: what a ship is worth goes with its hull, and those that wait count
    [Fact]
    public void Rule5_AsHurtAsTheyAre()
    {
        long whole = Stakes(Force("Mandate", "Rake")).Ours;
        Assert.InRange(Stakes(Force(Unit("Mandate", hull: 0.5), Unit("Rake"))).Ours, whole * 49 / 100, whole / 2);
        Assert.Equal(10 * whole, Stakes(Force(Enumerable.Repeat("Mandate", 10).Append("Rake").ToArray())).Ours);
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
}
