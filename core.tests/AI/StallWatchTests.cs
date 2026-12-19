using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.AI;

// When an AI-against-AI test game stops (Paul 2026-12-19): on a win, on a 1000-day stall (neither side's held worlds move by 2% of the
// galaxy), or at day 5000; scored at day 3000 either way. core/AI/StallWatch.cs. The watch is fed the same day again and again here, which is
// enough to test its window: it counts observations, and the game never steps.
public class StallWatchTests
{
    private static GameHost Host() => NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });

    [Fact]
    public void ADefaultWatch_StopsAt5000_StallsFrom3000_AfterA1000DayWindow()
    {
        var w = new StallWatch();
        Assert.Equal((1000, 5000, 3000, 3000, 2), (w.StallDays, w.MaxDays, w.ScoreDay, w.StallFrom, w.StallPercent));
        var host = Host();
        for (int i = 0; i < 1500; i++) Assert.False(w.Observe(host)); // day 0 is before day 3000: never a stall, however flat
        Assert.Null(w.AtScoreDay);
    }

    [Fact]
    public void FlatHoldings_StallAfterExactlyTheWindow()
    {
        var host = Host();
        var w = new StallWatch { StallFrom = 0, StallDays = 10 };
        for (int i = 0; i < 10; i++) Assert.False(w.Observe(host));
        Assert.True(w.Observe(host)); // the 11th observation closes a 10-day window
        Assert.Equal("stall", w.EndReason);
    }

    [Fact]
    public void AMoveOf2PercentOfTheGalaxy_IsNotAStall_ButLessIs()
    {
        var host = Host();
        int total = host.Data.Galaxy.Systems.Count;
        var unowned = host.Data.Galaxy.Systems.Select(s => s.Name).Where(n => !host.Game.State.SystemOwners.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        int big = (2 * total + 99) / 100; // the smallest whole number of worlds that is at least 2% of the galaxy
        Assert.True(unowned.Count >= big);

        var w = new StallWatch { StallFrom = 0, StallDays = 10 };
        w.Observe(host);
        foreach (var n in unowned.Take(big)) host.Game.State.SystemOwners[n] = Side.Hand; // test-only: the Hand gains 2%
        for (int i = 0; i < 9; i++) w.Observe(host);
        Assert.False(w.Observe(host)); // the window still holds the day before the gain
        Assert.True(w.Observe(host)); // and now it has slid past it

        foreach (var n in unowned.Take(big)) host.Game.State.SystemOwners.Remove(n);
        var v = new StallWatch { StallFrom = 0, StallDays = 10 };
        v.Observe(host);
        foreach (var n in unowned.Take(big - 1)) host.Game.State.SystemOwners[n] = Side.Collective; // just under 2%
        for (int i = 0; i < 9; i++) v.Observe(host);
        Assert.True(v.Observe(host));
    }

    [Fact]
    public void TheCap_StopsTheGame_AndTheScoreDayIsRecorded()
    {
        var host = Host();
        var w = new StallWatch { MaxDays = 0, ScoreDay = 0 };
        Assert.True(w.Observe(host));
        Assert.Equal("cap", w.EndReason);
        int Held(Side s) => host.Game.State.SystemOwners.Values.Count(x => x == s);
        Assert.Equal(new StallWatch.Score(null, 0, Held(Side.Hand), Held(Side.Collective)), w.AtScoreDay);
    }

    [Fact]
    public void ZeroStallDaysOff_NeverStalls()
    {
        var host = Host();
        var w = new StallWatch { StallFrom = 0, StallDays = int.MaxValue, MaxDays = 1 };
        for (int i = 0; i < 2000; i++) Assert.False(w.Observe(host));
    }
}
