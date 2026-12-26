using Praedra.Core.Characters;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The most powerful ship of each side carries its Admiral. rule: m7-space-battle §28 (77-ground-and-specials part I)</summary>
public class SpaceFlagshipTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Data = SpaceSpecials.With();
    private static readonly SpaceGround Shallows = SpaceGround.Load(Design, "shallows");

    private static SB Fight(SpaceFleet hand, SpaceFleet collective, ulong seed, int attacker = 0) => SB.Create(SpaceScene.Of(Shallows, hand, collective, 0, seed, Data) with { Attacker = attacker }, Data, seed, true, true);
    private static int Best(SB b, int side) => b.Ships.Where(s => !s.Gone && s.Side == side).OrderByDescending(s => s.Class.Cost).ThenBy(s => s.Id).Select(s => s.Id).DefaultIfEmpty(-1).First();

    // m7-space-battle T259: the ship that cost the most carries the Admiral, of two equal ones the first; a fleet without an Admiral has no flagship. Its own side sees the mark from the start, the enemy when it
    // sees the ship; nobody is told how good the enemy's Admiral is
    [Fact]
    public void TheMostPowerfulShipCarriesTheAdmiral()
    {
        Assert.True(Data["Mandate"].Cost > Data["Writ"].Cost && Data["Rake"].Cost > Data["Wasp"].Cost);
        var b = Fight(SpaceFleet.Of("Writ", "Mandate", "Mandate") with { Leadership = 80 }, SpaceFleet.Of("Wasp", "Rake"), 1);
        Assert.Equal((1, 4), (b.Flagship(0), b.Flagship(1)));
        Assert.Equal((20, 0), (b.AdmiralPercent(0), b.AdmiralPercent(1)));
        Assert.Equal((20, 0), (b.View(0).AdmiralPercent, b.View(1).AdmiralPercent));
        Assert.Equal(new[] { 1 }, b.View(0).Ships.Where(s => s.Flagship).Select(s => s.Id));
        foreach (int s in new[] { 0, 1, 2 }) b.Submit(SpaceOrder.Move(s, (b.Ships[4].Motion.Xmm, b.Ships[4].Motion.Ymm)));
        while (b.Tick < 3000 && b.View(0).Ship(4) == null) b.Step();
        Assert.True(b.View(0).Ship(4)!.Flagship);
        Assert.False(b.View(0).Ship(1) is { Flagship: false });
        Assert.Contains("\"flagships\":[1,4],\"admirals\":[80,0]", b.Log!.Lines[0]);

        var none = Fight(SpaceFleet.Of("Mandate") with { Leadership = -1 }, SpaceFleet.Of("Rake"), 1);
        Assert.Equal((-1, 1), (none.Flagship(0), none.Flagship(1)));
        Assert.Equal(0, none.AdmiralPercent(0));
    }

    // m7-space-battle T260: with leadership 100 every shell of the side does a quarter more, with 83 a fifth, with 3 the same as without; the other side's shells do what they always did
    [Theory]
    [InlineData(100, 25)]
    [InlineData(83, 20)]
    [InlineData(3, 0)]
    public void AllGunsOfTheSideHitHarder(int leadership, int percent)
    {
        (long[] Hand, long[] Collective) Turns(int led)
        {
            var b = Fight(SpaceFleet.Of("Mandate", "Writ") with { Leadership = led }, SpaceFleet.Of("Rake", "Wasp"), 3, attacker: -1); // nobody comes out of the Deep: a cold shield takes less than a shell has
            var (hand, enemy) = (new SimpleEnemy(0), new SimpleEnemy(1));
            var by = new Dictionary<int, int>();
            List<long> mine = new(), theirs = new();
            // up to the first turn that lands: from then on the two battles go different ways
            while (b.Tick < 4000 && (mine.Count == 0 || theirs.Count == 0))
            {
                b.Step();
                foreach (var e in b.DrainEvents())
                    if (e is TurnFired f) by[f.N] = b.Ships[f.Ship].Side;
                    else if (e is TurnLanded { Hits: > 0 } l && l.Shield > 0 && l.Hull == 0) (by[l.N] == 0 ? mine : theirs).Add(l.Shield * 1000 / (l.Hits - l.Bounced));
                foreach (var o in hand.Think(b.View(0))) b.Submit(o);
                foreach (var o in enemy.Think(b.View(1))) b.Submit(o);
            }
            return (mine.ToArray(), theirs.ToArray());
        }
        var (plain, foe) = Turns(0);
        var (led, same) = Turns(leadership);
        Assert.InRange(led[0], plain[0] * (100 + percent) / 100 - 1000, plain[0] * (100 + percent) / 100 + 1000);
        Assert.Equal(foe[0], same[0]);
    }

    // m7-space-battle T261: whole battles, four ships a side: in every tick the Admiral is on the most powerful ship that is left, and moves in the very tick in which the last one went; the enemy is told when it
    // sees the new flagship, with the old one only when it saw that go. The record holds who led and fights the same battle
    [Fact]
    public void TheAdmiralMovesOn()
    {
        int moves = 0, toldEnemy = 0, untold = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = Fight(SpaceFleet.Of("Mandate", "Mandate", "Writ", "Writ") with { Leadership = 60 }, SpaceFleet.Of("Rake", "Rake", "Rake", "Wasp") with { Leadership = 100 }, seed);
            var leaders = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            while (b.Result == null)
            {
                var before = new[] { b.Flagship(0), b.Flagship(1) };
                b.Step();
                var all = b.DrainEvents();
                var known = new[] { b.DrainEvents(0), b.DrainEvents(1) };
                for (int side = 0; side < 2; side++)
                {
                    Assert.Equal(Best(b, side), b.Flagship(side));
                    var told = all.OfType<FlagshipMoved>().Where(e => e.Side == side).ToArray();
                    if (b.Flagship(side) == before[side]) { Assert.Empty(told); continue; }
                    moves++;
                    Assert.Equal(new FlagshipMoved(b.Tick, side, before[side], b.Flagship(side)), Assert.Single(told));
                    Assert.Equal(b.Flagship(side) < 0 ? 0 : side == 0 ? 15 : 25, b.AdmiralPercent(side));
                }
                for (int side = 0; side < 2; side++)
                    foreach (var e in known[1 - side].OfType<FlagshipMoved>().Where(e => e.Side == side))
                    {
                        toldEnemy++;
                        Assert.True(b.View(1 - side).Ship(e.To)!.Flagship);
                        Assert.True(e.From == before[side] || e.From == -1);
                        if (e.From < 0) untold++;
                    }
                for (int side = 0; side < 2; side++) foreach (var o in leaders[side].Think(b.View(side))) b.Submit(o);
            }
            var again = SpaceRecord.Of(b.Record.Lines());
            Assert.Equal(new Admirals(60, 100), again.Admirals);
            Assert.Equal(b.StateHash(), again.Again(Design, Data).StateHash());
            Assert.Null(again.PartsAt);
        }
        Assert.True(moves > 12 && toldEnemy > 0, $"{moves} moves, {toldEnemy} told to the enemy, {untold} without the old one");
    }

    // m7-space-battle T287: the Collective leaves before anybody has lost a ship: the Hand's Admiral is spared a fight and does not speak of good shooting. When a ship is lost it is a victory like any other. A battle
    // that still goes on has no victor
    [Theory]
    [InlineData(true, AdmiralMoment.Spared)]
    [InlineData(false, AdmiralMoment.Won)]
    public void WhoeverWonSpeaksOfWhatHappened(bool runs, AdmiralMoment says)
    {
        var b = Fight(SpaceFleet.Of("Mandate", "Mandate", "Writ"), SpaceFleet.Of("Rake"), 1);
        var hand = new SimpleEnemy(0); var rake = new SimpleEnemy(1);
        Assert.Null(SpaceLeaders.AtTheEnd(b));
        if (runs) b.Submit(SpaceOrder.Retreat(3));
        while (b.Result == null)
        {
            b.Step();
            if (!runs) foreach (var o in hand.Think(b.View(0)).Concat(rake.Think(b.View(1)))) b.Submit(o);
        }
        Assert.Equal((0, runs ? ShipFate.Left : ShipFate.Destroyed), (b.Result.Winner, b.Ships[3].Fate));
        Assert.Equal(says, SpaceLeaders.AtTheEnd(b));
    }

    // m7-space-battle T292: nobody who can be a fleet's Admiral in the campaign is silent in its battles, the Commanders of old neither
    [Fact]
    public void WhoeverCanBeAdmiralSpeaks()
    {
        string data = Path.Combine(TestData.RepoRoot, "data");
        var all = SpaceLeaders.Load(data);
        var can = CharacterData.Load(Path.Combine(data, "classic"), Design).All.Where(c => c.CanAdmiral || c.CanCommander).ToList();
        Assert.All(can, c => Assert.Equal(c.Side == Side.Hand ? 0 : 1, all[c.ShownName]?.Side));
        Assert.Equal(can.Count, all.All.Length);
    }

    // m7-space-battle T285: whoever has a line may be an Admiral in the campaign, has all eight of them, none longer than 60 letters, and nobody but who goes over names a ship; every fight on offer has a pair, one of each
    // side. As long as FightAdmirals is off a fight is the very same with and without them; on, both bring the leadership of their record, and somebody else, or nobody, can take their place
    [Fact]
    public void EveryFightHasItsTwoAdmirals()
    {
        var all = SpaceLeaders.Load(Path.Combine(TestData.RepoRoot, "data"));
        Assert.True(all.All.Count(l => l.Side == 0) >= 9 && all.All.Count(l => l.Side == 1) >= 6);
        Assert.All(all.All, l => Assert.Equal(8, l.Lines.Length));
        Assert.Equal("The Injunction? I suppose it will have to do.", all["Lucan Mordant"]!.Says(AdmiralMoment.Over, "Injunction"));
        Assert.Null(all["Mae Abara"]);
        Assert.Equal(("", ""), all.Pair("no such fight"));

        var on = SpaceSpecials.With(p => p with { FightAdmirals = true });
        foreach (var f in SpaceFight.All(Design))
        {
            var (hand, collective) = all.Pair(f.Id);
            Assert.Equal((0, 1), (all[hand]!.Side, all[collective]!.Side));
            Assert.Equal(default, f.Scene(Design, Data).Admirals);
            if (f.Fleets.IsEmpty) continue;
            Assert.Equal(new Admirals(all[hand]!.Leadership, all[collective]!.Leadership), f.Scene(Design, on).Admirals);
            Assert.InRange(all[hand]!.Leadership, 1, 100); Assert.InRange(all[collective]!.Leadership, 1, 100);
        }
        var convoy = SpaceFight.Load(Design, "the-convoy");
        Assert.Equal(new Admirals(all["Hostilia Saxa"]!.Leadership, -1), convoy.Scene(Design, on, 1, ("Hostilia Saxa", "")).Admirals);
        Assert.Equal(SB.Create(convoy.Scene(Design, Data), Data, 1).StateHash(), SB.Create(convoy.Scene(Design, Data, null, ("Hostilia Saxa", "")), Data, 1).StateHash());
    }
}
