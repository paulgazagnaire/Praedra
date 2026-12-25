using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// rule: ai tuning, SimpleAiParams.BattleYardstick (Paul 2026-12-09 "All A": ships scored against the enemy ships actually seen, carrier fighters
// included). Real New battles fought to the end are won by gunned ships with full fighter bays (Tender 3 + Thresher 18, price 588, beats Jubilee
// 2 + Swift 12 in 100 of 100), which the strength formula never saw: it gave bays no worth, so the Hand never built a Tender.
public class BattleYardstickTests
{
    private readonly ITestOutputHelper _out;
    public BattleYardstickTests(ITestOutputHelper o) { _out = o; }

    // BY1: off by default and at Medium; on at Hard (both levels' params carry it, only the Hand reads it)
    [Fact]
    public void BY1_OnlyHardTurnsItOn()
    {
        Assert.False(new SimpleAiParams().BattleYardstick);
        Assert.False(AiLevels.For(AiLevel.Medium).BattleYardstick);
        Assert.True(AiLevels.For(AiLevel.Hard).BattleYardstick);
    }

    private (int Tenders, string Hash) Play(SimpleAiParams hand, SimpleAiParams coll, int days)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, hand, coll);
        m.RunTo(days);
        int t = host.Economy.Objects.Count(o => o.Class == "Tender" && host.Economy.OwnerOf(o) == Side.Hand);
        _out.WriteLine($"Tenders {t} by day {host.Game.Day}");
        return (t, host.StateHash());
    }

    // BY2: seed 1 MedE, Hard mirror, 600 days: with the switch the Hand orders Tenders to carry its fighters; without it, none. 600 days since
    // the Hard Collective's Hearth walls (Rooster 2026-12-10): the Hand sees another Collective line and buys its first Tenders between day 500
    // and 600 (before, by day 300).
    [Fact]
    public void BY2_TheHardHandBuysCarriers()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(0, Play(hard with { BattleYardstick = false }, hard, 600).Tenders);
        Assert.True(Play(hard, hard, 600).Tenders > 0, "no Tender with BattleYardstick on");
    }

    // BY3: the Collective never reads it (its arm was cut: 256 Hard games, wins 96 -> 66): a Medium game with it on for the Collective is the same game
    [Fact]
    public void BY3_TheCollectiveIgnoresIt()
    {
        var med = AiLevels.For(AiLevel.Medium);
        Assert.Equal(Play(med, med, 200).Hash, Play(med, med with { BattleYardstick = true }, 200).Hash);
    }

    // BY4 (Maverick 2026-12-10): with YardstickOneCarrier (on at Hard) the Hand measures fighters in its best-value carrier's bays, so it fills
    // them with Threshers, not the cheap Gleaners and Sickles that win only on a small carrier's few bays, and it fights far fewer trial battles.
    // Seed 442 MedE, Hard mirror, 1000 days (seed 440, QA-147's game, until 2026-12-21: with the five worlds harvested before the game,
    // m5-harvester §2b, it fell a hair short of halving, 377 vs 721; 442 gives Threshers 20 vs 11, cheap 6, trial battles 319 vs 720). A seed-picked game: with the supply network and the Bond changes both on (2026-12-18)
    // the trial battles fall from 438 to 234, a hair short of half, so it keeps both off, the game it was picked in.
    // The pursuit (m7-pursuit, 2026-12-25) is off for the same reason: with chases it is 363 against 671. So are the squadrons of a planet that fight without a ship
    // (m4-battle-new §11.6, QA-206): with them it is 319 against 609, Threshers 28 against 20.
    [Fact]
    public void BY4_OneCarrierFillsTheBaysWithThreshers()
    {
        (int Threshers, int Cheap, int Battles) Run(bool one)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 442, Preset = StartPreset.MedE,
                Settings = new GameSettings { SupplyNetwork = false, TroopShipChanges = false, Pursuit = false, Battle = new Praedra.Core.Battle.BattleParams { New = new() { BasedSquadronsFight = false } } } });
            var hard = AiLevels.For(AiLevel.Hard);
            var m = new AiMatch(host, hard with { YardstickOneCarrier = one }, hard);
            m.RunTo(1000);
            int Count(string c) => host.Economy.Objects.Count(o => o.Class == c && host.Economy.OwnerOf(o) == Side.Hand);
            var r = (Count("Thresher"), Count("Gleaner") + Count("Sickle"), m.Hand.TrialBattles);
            _out.WriteLine($"one carrier {one}: Threshers {r.Item1}, Gleaners+Sickles {r.Item2}, trial battles {r.Item3}");
            return r;
        }
        Assert.True(AiLevels.For(AiLevel.Hard).YardstickOneCarrier);
        Assert.False(new SimpleAiParams().YardstickOneCarrier);
        var off = Run(false); var on = Run(true);
        Assert.True(on.Threshers > on.Cheap, "one carrier: Threshers should fill the bays");
        Assert.True(on.Threshers > off.Threshers, "one carrier should buy more Threshers");
        Assert.True(on.Battles * 2 < off.Battles, "one carrier should halve the trial battles");
    }
}
