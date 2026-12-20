using Praedra.Core.Clock;
using Praedra.Core.Missions;
using Xunit;
using static Praedra.Core.Tests.Missions.MissionWorld;

namespace Praedra.Core.Tests.Missions;

/// <summary>The Mission window's odds estimate (Paul 2026-12-20, "a word with a range"): read only, from the side's picture. rule: m5-missions §2, §3.</summary>
public class MissionOddsTests
{
    static StartMissionOrder Order(MissionKind k, List<int> team, string? target, List<int>? decoys = null) =>
        new(0, Side.Collective, k, team, new(), decoys ?? new(), target);

    // m5-missions §2 step 2: at a world of your own with no enemy fleet there is no guard, so the range is one value: the member's table chance
    [Fact]
    public void OwnWorldHasNoGuardsAndOneValue()
    {
        var w = new MissionWorld();
        w.Agent(Ledger, H, esp: 50);
        w.Hold(H, Side.Collective, 60);
        string hash = w.Host.StateHash();
        var odds = w.M.Odds(Order(MissionKind.Espionage, new() { Ledger }, H), w.Host.Fog.Picture(Side.Collective, H));
        Assert.NotNull(odds);
        Assert.True(odds!.GuardsKnown);
        Assert.Equal(odds.Low, odds.High);
        Assert.Equal(w.M.Lookup(w.M.Data.Table(w.M.Data.Get(MissionKind.Espionage).Table!), 50), odds.High);
        Assert.Equal(hash, w.Host.StateHash());   // read only
    }

    // a target the side has never looked at: its guards are unknown, so the low end is 0 and GuardsKnown is false
    [Fact]
    public void NeverSeenTargetHasUnknownGuards()
    {
        var w = new MissionWorld();
        w.Agent(Ledger, H, esp: 50, com: 50);
        w.Hold(T, Side.Hand, 30);
        var odds = w.M.Odds(Order(MissionKind.Sabotage, new() { Ledger }, T), null);
        Assert.NotNull(odds);
        Assert.False(odds!.GuardsKnown);
        Assert.Equal(0, odds.Low);
        Assert.InRange(odds.High, 0, 100);
    }

    // no odds for a refused order or for Train Talent (it rolls Talent, not success)
    [Fact]
    public void NoOddsForARefusedOrderOrTrainTalent()
    {
        var w = new MissionWorld();
        w.Agent(Ledger, H, esp: 50);
        Assert.Null(w.M.Odds(Order(MissionKind.Espionage, new() { Ledger }, null), null));
        Assert.Null(w.M.Odds(Order(MissionKind.TrainTalent, new() { Ledger }, H), null));
    }
}
