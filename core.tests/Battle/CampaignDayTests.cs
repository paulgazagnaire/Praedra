using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Praedra.Core.SpaceBattle;

namespace Praedra.Core.Tests.Battle;

/// <summary>A player fights a battle of the campaign himself: the day stops before its battles, takes the outcome and goes on as if it had worked it out. rule: m7-campaign-battles §How the day waits</summary>
public class CampaignDayTests
{
    /// <summary>Two battles on one day, at B and at C.</summary>
    private static BattleWorld TwoBattles()
    {
        var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space }, 3);
        w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand); w.Fleets.SetOwner("C", Side.Hand);
        foreach (string sys in new[] { "C", "B" }) { w.Fleets.AddFleet(Side.Collective, "raiders", new[] { "Wasp", "Wasp" }, sys); w.Fleets.AddFleet(Side.Hand, "guard", new[] { "Writ", "Bond" }, sys); }
        return w;
    }

    private static IEnumerable<string> Told(Game g) => g.Events.Where(e => e is not OrderAccepted).Select(e => (e with { Index = 0 }).ToString()!);

    // m7-campaign-battles CB13: the day stops before its battles; handed in, the same outcomes give the same day to the last number as when it works them out; what nobody hands in it works out
    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void CB13_FoughtByHand(int handedIn)
    {
        var alone = TwoBattles(); alone.Run();
        var w = TwoBattles();
        w.Battles.Asks = _ => true;
        Assert.True(w.Battles.MayWaitToday());
        w.Run();
        Assert.True(w.Game.Waits);
        Assert.Equal(0, w.Game.Day);
        Assert.Equal(new[] { "B", "C" }, w.Battles.Waiting.Select(f => f.Force.System));
        Assert.Empty(w.Events<BattleStarted>()); Assert.Equal(2, w.Events<Praedra.Core.Fleets.Contact>().Count);
        Assert.Equal(0, w.Game.Rng.Draws);
        // the one on the card first, whichever that is
        foreach (var f in w.Battles.Waiting.Reverse().Take(handedIn)) w.Battles.HandIn(f, f.Fight(AdmiralGrade.Normal), Side.Hand);
        w.Run();
        Assert.False(w.Game.Waits); Assert.Empty(w.Battles.Waiting);
        Assert.Equal(1, w.Game.Day);
        Assert.Equal(Told(alone.Game), Told(w.Game));
        Assert.Equal(World(alone.Game), World(w.Game)); // all but the number of the next order
    }

    private static string World(Game g) => System.Text.Json.JsonSerializer.Serialize(g.State) + g.Day + g.Rng.Export();

    // m7-campaign-battles CB14: the save is the one of the morning; played again with the outcomes among its orders, the day does not wait and ends the same, and the orders of the morning are judged once
    [Fact]
    public void CB14_TheMorningIsTheSave()
    {
        GameHost New()
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 6, Preset = StartPreset.MedA, Settings = new GameSettings { Battle = new BattleParams { Ruleset = BattleRuleset.Space } } });
            string sys = host.HqSystem!;
            host.Fleets.AddFleet(Side.Hand, "raid", new[] { "Decree", "Writ" }, sys); host.Fleets.AddFleet(Side.Collective, "guard", new[] { "Wasp", "Wasp" }, sys);
            host.Game.Submit(Side.Hand, "morning", 1);
            return host;
        }
        var live = New(); string morning = live.SaveWithSettings();
        live.Battles.Asks = f => f.Force.Units.Any(u => u.Class.Name == "Decree");
        live.Game.Step();
        Assert.True(live.Game.Waits);
        Assert.Throws<InvalidOperationException>(() => live.SaveWithSettings());
        live.Game.Submit(Side.Hand, "evening", 1); // given while he looks at the card: an order of tomorrow
        foreach (var f in live.Battles.Waiting) live.Battles.HandIn(f, f.Fight(AdmiralGrade.Easy), Side.Hand);
        var handed = live.Game.Queue.OfType<BattleFoughtOrder>().ToList();
        Assert.Single(handed);
        live.Game.Step();
        Assert.Single(live.Game.Queue);
        Assert.Equal(1, live.Game.State.Markers["morning"]); Assert.False(live.Game.State.Markers.ContainsKey("evening"));

        var again = GameHost.Load(morning);
        again.Battles.Asks = _ => true;
        again.Game.Submit(_ => handed[0]);
        string withOutcome = again.SaveWithSettings(); // it lies in the queue of a save as any other order
        again = GameHost.Load(withOutcome);
        Assert.Equal(handed[0], Assert.Single(again.Game.Queue.OfType<BattleFoughtOrder>()));
        again.Battles.Asks = _ => true;
        again.Game.Step();
        Assert.False(again.Game.Waits);
        Assert.Equal(World(live.Game), World(again.Game));
    }

    // m7-campaign-battles CB15: an outcome of other forces, of another day, of no battle at all or one that cannot be is not taken: it is told, and the battle is worked out as always
    [Fact]
    public void CB15_WhatDoesNotFitIsRefused()
    {
        var alone = TwoBattles(); alone.Run();
        string Refused(Action<BattleWorld, CampaignFight, CampaignOutcome> hand)
        {
            var w = TwoBattles(); w.Battles.Asks = f => f.Force.System == "B"; w.Run();
            var fight = w.Battles.Waiting.Single(); hand(w, fight, fight.Outcome(fight.Fight(AdmiralGrade.Easy)));
            w.Run();
            Assert.Equal(World(alone.Game), World(w.Game));
            Assert.Empty(w.Game.Queue);
            return string.Join(" ", w.Game.Events.Select(e => e switch { BattleOutcomeRefused r => $"{r.System}:{r.Reason}", OrderRejected r => r.Reason, _ => "" }).Where(t => t != ""));
        }
        CampaignOutcome With(CampaignOutcome o, Func<UnitAfter, UnitAfter> change) => o with { Units = new ValueList<UnitAfter>(o.Units.Items.Select(change).ToList()) };
        static long Hand(BattleWorld w, int day, string sys, ulong mark, CampaignOutcome o) => w.Game.Submit(n => new BattleFoughtOrder(n, Side.Hand, day, sys, mark, o));

        Assert.Equal("B:OtherForces", Refused((w, f, o) => Hand(w, 0, "B", f.Force.Mark + 1, o)));
        Assert.Equal("WrongDay", Refused((w, f, o) => Hand(w, 1, "B", f.Force.Mark, o)));
        Assert.Equal("A:NoBattle", Refused((w, f, o) => Hand(w, 0, "A", f.Force.Mark, o)));
        Assert.Equal("B:Impossible", Refused((w, f, o) => Hand(w, 0, "B", f.Force.Mark, With(o, a => a with { Hull = 99_999, Loss = null }))));
        Assert.Equal("B:Impossible", Refused((w, f, o) => Hand(w, 0, "B", f.Force.Mark, o with { Units = new ValueList<UnitAfter>(o.Units.Items.Skip(1).ToList()) })));
        Assert.Equal("AlreadyChanged B:OtherForces", Refused((w, f, o) => { Hand(w, 0, "B", 1, o); Hand(w, 0, "B", f.Force.Mark, o); }));
    }

    // m7-campaign-battles CB16: nobody asks, or the battles are today's: no day ever waits
    [Theory]
    [InlineData(BattleRuleset.New, true)]
    [InlineData(BattleRuleset.Classic, true)]
    [InlineData(BattleRuleset.Space, false)]
    public void CB16_NoDayWaits(BattleRuleset rules, bool asks)
    {
        var w = new BattleWorld(new BattleParams { Ruleset = rules }, 3);
        w.Fleets.AddFleet(Side.Collective, "raiders", new[] { "Wasp" }, "B"); w.Fleets.AddFleet(Side.Hand, "guard", new[] { "Writ" }, "B");
        w.Battles.Asks = asks ? _ => true : _ => false;
        Assert.Equal(!asks, w.Battles.MayWaitToday());
        w.Run();
        Assert.Equal((1, false), (w.Game.Day, w.Game.Waits));
        Assert.Single(w.Events<Praedra.Core.Battle.BattleEnded>());
    }

    // m7-campaign-battles CB23: the wrecks of a battle he fought himself lie there next time as well, also when the outcome waited in a save; wrecks that this battle cannot have left are refused with it
    [Fact]
    public void CB23_TheWrecksOfHisOwnBattle()
    {
        static BattleWorld Morning()
        {
            var w = new BattleWorld(new BattleParams { Ruleset = BattleRuleset.Space }, 1);
            w.Fleets.SetOwner("B", Side.Hand); w.Fleet(Side.Hand, "B", "Mandate", 2); w.Fleet(Side.Collective, "B", "Grudge", 3); w.Fleet(Side.Collective, "B", "Wasp", 1);
            return w;
        }
        var alone = Morning(); alone.Run();
        var w = Morning(); w.Battles.Asks = _ => true; w.Run();
        var fight = Assert.Single(w.Battles.Waiting); var outcome = fight.Outcome(fight.Fight(AdmiralGrade.Normal));
        // as if a Grudge and the Wasp had been lost: what the fight was like is not what this test asks
        int Of(string cls) => fight.Force.Units.First(u => u.Class.Name == cls).ObjectId;
        UnitAfter Dead(int id) => new(id, 0, new ValueList<int>(new List<int>()), false, 0, UnitLossReason.Combat, 60);
        CampaignOutcome Left(params string[] wrecks) => outcome with { Units = new ValueList<UnitAfter>(outcome.Units.Items.Select(a => a.Unit == Of("Grudge") || a.Unit == Of("Wasp") ? Dead(a.Unit) : a.Loss != null ? Whole(a.Unit) : a).ToList()), Wrecks = new ValueList<string>(wrecks) };
        UnitAfter Whole(int id) => fight.Force.Units.First(u => u.ObjectId == id) is var u ? new(id, (int)u.Hull, new ValueList<int>(u.IsCapital ? u.Hits.ToList() : new List<int>()), false, u.Carrier, null, 60) : null!;
        const string grudge = "Grudge:100:-200:45:-138";
        var saved = System.Text.Json.JsonSerializer.Deserialize<CampaignOutcome>(System.Text.Json.JsonSerializer.Serialize(Left(grudge)))!;
        Assert.Equal(Left(grudge), saved); Assert.NotEqual(Left(), saved);
        w.Battles.HandIn(fight, saved, Side.Hand); w.Run();
        Assert.Empty(w.Events<BattleOutcomeRefused>());
        Assert.Equal(new LeftWreck(0, grudge), Assert.Single(w.Game.State.Battle.Wrecks!["B"]));

        foreach (var wrong in new[] { new[] { grudge, grudge }, new[] { "Mandate:0:0:0:0" }, new[] { "Wasp:0:0:0:0" }, new[] { "Grudge:1001:0:0:0" }, new[] { "Grudge" }, new[] { "Nobody:0:0:0:0" } })
        {
            var other = Morning(); other.Battles.Asks = _ => true; other.Run();
            other.Battles.HandIn(other.Battles.Waiting.Single(), Left(wrong), Side.Hand); other.Run();
            Assert.Equal(BattleRefused.Impossible, Assert.Single(other.Events<BattleOutcomeRefused>()).Reason);
            Assert.Equal(World(alone.Game), World(other.Game));
        }
    }
}
