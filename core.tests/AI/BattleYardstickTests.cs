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
}
