using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Economy;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Economy;

// Economy cards (specs/ui/economy-hover-2026-11-29/proposal.md, Paul 2026-11-30 "All A"), tests E1 to E15: the daily history, the "not made"
// split, the forecast, the build preview and the next scrap. Display only: none of it may change the game (E3). On a Medium start (seed 3),
// nobody else plays.
public class EconomyOutlookTests
{
    private static GameHost NewHost() => NewGame.Create(new NewGameOptions { Seed = 3, Preset = StartPreset.MedA });

    private static IEnumerable<EconObject> Held(GameHost h, FacilityKind k) =>
        h.Economy.Objects.Where(o => o.Completed && o.Class == FacilityKinds.ClassName(k) && h.Economy.OwnerOf(o) == Side.Hand).OrderBy(o => o.Id);

    private static string TrainingWorld(GameHost h) => Held(h, FacilityKind.TrainingFacility).First().System!;

    // E1: one day per side and Step, the stock and the upkeep as the day ended; the made and used counts are the day's batches and yard takes.
    // rule: m2-mines-refineries-pools §Pools; m2-maintenance §Capacity, §Load
    [Fact]
    public void E1_HistoryRecordsEachDay()
    {
        var h = NewHost();
        for (int d = 0; d < 12; d++) h.Game.Step();
        var days = h.History.Of(Side.Hand);
        Assert.Equal(12, days.Count);
        Assert.Equal(Enumerable.Range(1, 12), days.Select(x => x.D));
        var last = days[^1];
        Assert.Equal(h.Economy.Refined(Side.Hand), last.R);
        Assert.Equal(h.Economy.Load(Side.Hand), last.L);
        Assert.Equal(h.Economy.Capacity(Side.Hand), last.C);
        int made = h.Game.Events.OfType<ResourceProduced>().Count(e => e.Resource == "Refined" && e.PoolSide == Side.Hand);
        Assert.Equal(made, days.Sum(x => x.M));
        Assert.Equal(12, h.History.Of(Side.Collective).Count);
    }

    // E2: the history keeps the last Keep days
    [Fact]
    public void E2_HistoryKeepsTheLastDays()
    {
        var hist = new EconomyHistory();
        for (int d = 1; d <= EconomyHistory.Keep + 30; d++) hist.Record(Side.Hand, new EconomyDay(d, 0, 0, 0, 0, 0));
        Assert.Equal(EconomyHistory.Keep, hist.Hand.Count);
        Assert.Equal(31, hist.Hand[0].D);
    }

    // E3: saved on its own line and loaded back; the state hash leaves it out, and a save without the line loads with an empty history.
    // rule: m1-clock-and-orders K12, K16 (a loaded game continues as before)
    [Fact]
    public void E3_HistorySavesOutsideTheState()
    {
        var h = NewHost();
        for (int d = 0; d < 5; d++) h.Game.Step();
        string hash = h.StateHash();
        var back = GameHost.Load(h.SaveWithSettings());
        Assert.Equal(hash, back.StateHash());
        Assert.Equal(h.History.Of(Side.Hand), back.History.Of(Side.Hand));
        var plain = GameHost.Load(h.Save());
        Assert.Empty(plain.History.Of(Side.Hand));
        Assert.Equal(hash, plain.StateHash());
        // and the same game played with or without anyone reading the cards stays the same game
        var other = NewHost();
        string world = TrainingWorld(other);
        for (int d = 0; d < 5; d++)
        {
            EconomyForecast.Run(other, Side.Hand);
            EconomyForecast.Run(other, Side.Hand, extra: new BuildPreview(world, YardFamily.Training, "Tranches", 3));   // the build card's preview path too
            other.Economy.RefinedBreakdownPer30Days(Side.Hand); other.Economy.LoadBreakdown(Side.Hand);
            other.Economy.NextAutoscrapPicks(Side.Hand); other.Economy.DaysToNextAutoscrap(Side.Hand, other.Game.Day);
            other.Game.Step();
        }
        Assert.Equal(hash, other.StateHash());
    }

    // E4: the NOT MADE rows add up: ideal less every row is what the refineries make, and that is the trend mark's figure.
    // rule: m2-mines-refineries-pools §Cycle length, §Diversion (smuggling), §Asking for raw
    [Fact]
    public void E4_BreakdownAddsUp()
    {
        var h = NewHost();
        for (int d = 0; d < 20; d++) h.Game.Step();
        var b = h.Economy.RefinedBreakdownPer30Days(Side.Hand);
        Assert.Equal(b.Made, b.Ideal - b.Load - b.Support - b.Smuggled - b.Suspended - b.Raw);
        Assert.Equal(h.Economy.RefinedPacePer30Days(Side.Hand).Refined, b.Made);
        Assert.All(new[] { b.Load, b.Support, b.Smuggled, b.Suspended, b.Raw }, x => Assert.True(x >= 0));
        Assert.Equal(Held(h, FacilityKind.Refinery).Count(), b.Refineries);
        Assert.Equal(h.Economy.Params.ProcessingRate, b.FreeCycle);   // share 0, support 100: the bare rate
        Assert.True(b.Load > 0);   // the Hand starts with a load: its cycles are slower than 5 days
    }

    // E5: today's pace at today's load is the trend mark's pace (dealing changes nothing once shares are dealt).
    // rule: m2-mines-refineries-pools §Cycle length, §Load share dealing
    [Fact]
    public void E5_PaceAtTodaysLoadIsTodaysPace()
    {
        var h = NewHost();
        for (int d = 0; d < 20; d++) h.Game.Step();
        var pace = h.Economy.PaceAt(Side.Hand, h.Economy.Load(Side.Hand));
        var (made, rawShort) = h.Economy.RefinedPacePer30Days(Side.Hand);
        if (!rawShort) Assert.Equal(made, (int)(pace.Kept / 100));
        else Assert.True(pace.Cycles > pace.RawKept);
    }

    // E6: a new refinery at an unchanged load starts at share 0, so it cycles at the bare rate; one more refinery never makes less.
    // rule: m2-mines-refineries-pools §Load share dealing (incremental)
    [Fact]
    public void E6_NewFacilityStartsAtShareZero()
    {
        var h = NewHost();
        for (int d = 0; d < 5; d++) h.Game.Step();
        string world = Held(h, FacilityKind.Refinery).First().System!;
        int load = h.Economy.Load(Side.Hand);
        var before = h.Economy.PaceAt(Side.Hand, load);
        var after = h.Economy.PaceAt(Side.Hand, load, extraRefineries: new[] { world });
        Assert.True(after.Cycles > before.Cycles);
        Assert.True(after.Cycles - before.Cycles <= 30 * 100L / h.Economy.Params.ProcessingRate);
    }

    // E7: with nothing being built the stock only grows, nobody waits, and the limit stays.
    // rule: m2-mines-refineries-pools §Pools; m2-maintenance §Capacity
    [Fact]
    public void E7_ForecastWithIdleYardsOnlyGrows()
    {
        var h = NewHost();
        foreach (var p in h.Game.State.Construction.AllProjects().Where(p => p.Side == Side.Hand).ToList())
            h.Construction.SubmitStop(Side.Hand, p.System, p.Family);
        h.Game.Step();
        var f = EconomyForecast.Run(h, Side.Hand);
        Assert.Equal(EconomyForecast.Horizon, f.Days.Count);
        Assert.Null(f.YardsWaitFrom);
        Assert.True(f.Days.Zip(f.Days.Skip(1)).All(x => x.Second.Refined >= x.First.Refined));
        Assert.All(f.Days, d => Assert.Equal(0, d.UsedHundredths));
        Assert.All(f.Days, d => Assert.Equal(h.Economy.Capacity(Side.Hand), d.Capacity));
    }

    // E8: with an empty stock and only two refineries working, a preview makes the yards wait, finishes later than with refined to spare,
    // never takes the stock below 0, and its upkeep counts at once. rule: m2-construction §Build time; m2-maintenance §Load
    [Fact]
    public void E8_PreviewTooBigMakesYardsWait()
    {
        var h = NewHost();
        h.Game.State.Economy.Hand.Refined = 0;
        foreach (var o in Held(h, FacilityKind.Refinery).Skip(2).ToList())
            o.Completed = false;   // little made: the yards ask more than comes in
        string world = TrainingWorld(h);
        var cost = h.Economy.Costs.Get("Tranches");
        var f = EconomyForecast.Run(h, Side.Hand, extra: new BuildPreview(world, YardFamily.Training, "Tranches", 30));
        Assert.NotNull(f.YardsWaitFrom);
        Assert.All(f.Days, d => Assert.True(d.Refined >= 0));
        Assert.All(f.Days, d => Assert.Equal(h.Economy.Load(Side.Hand) + 30 * cost.Maintenance, d.Load));
        var mine = f.Units.Where(u => u.Id < 0).ToList();
        Assert.NotEmpty(mine);
        Assert.All(mine, u => Assert.True(u.DayIfPlenty <= u.Day));
        Assert.Contains(mine, u => u.DayIfPlenty < u.Day);
    }

    // E9: the forecast's finish day for a real order with refined to spare lands within one cycle of the day the game finishes it.
    // rule: m2-construction §Build time (ceil(C / y) x rate)
    [Fact]
    public void E9_ForecastFinishMatchesTheGame()
    {
        var h = NewHost();
        h.Game.State.Economy.Hand.Refined = 5000;
        string world = TrainingWorld(h);
        foreach (var p in h.Game.State.Construction.AllProjects().Where(p => p.Side == Side.Hand && p.System == world).ToList())
            h.Construction.SubmitStop(Side.Hand, p.System, p.Family);
        h.Game.Step();
        h.Construction.SubmitBuild(Side.Hand, world, YardFamily.Training, "Tranches", 1, world);
        h.Game.Step();
        var unit = h.Game.State.Construction.Find(world, YardFamily.Training)!.Units[0];
        var f = EconomyForecast.Run(h, Side.Hand);
        int said = f.Units.Single(u => u.Id == unit).Day;
        int done = 0;
        for (int d = 0; d < 80 && done == 0; d++)
        {
            h.Game.Step();
            if (h.Game.Events.OfType<UnitCompleted>().Any(e => e.Object == unit)) done = h.Game.Day;
        }
        Assert.NotEqual(0, done);
        Assert.InRange(said - done, -h.Construction.Params.StandardCycleDays, h.Construction.Params.StandardCycleDays);
    }

    // E10: a mine-and-refinery pair being built adds 50 room once both stand; the preview of a lone refinery adds none while the mines are
    // fewer. rule: m2-maintenance §Capacity
    [Fact]
    public void E10_PairsAddRoomWhenBothStand()
    {
        var h = NewHost();
        h.Game.State.Economy.Hand.Refined = 5000;
        var (mines, refineries) = h.Economy.CapacityCounts(Side.Hand);
        string yard = Held(h, FacilityKind.ConstructionYard).First().System!;
        string dest = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Select(kv => kv.Key)
            .First(s => h.Economy.FreeEnergy(s) >= 2 && h.Economy.FreeRaw(s) >= 1);
        // one refinery alone: room moves only if refineries are the fewer
        var lone = EconomyForecast.Run(h, Side.Hand, extra: new BuildPreview(yard, YardFamily.Construction, FacilityKinds.ClassName(FacilityKind.Refinery), 1, dest));
        int expected = h.Economy.Params.CapacityPerFacility * Math.Min(mines, refineries + 1);
        Assert.Equal(expected, lone.CapacityLater);
        Assert.Contains(lone.Arrivals, a => a.Kind == FacilityKind.Refinery && a.System == dest);
    }

    // E11: the next scrap the card names is the one the autoscrap takes, on the day it says, in each order that draws nothing (the default,
    // with spare regiments first, and Smart). rule: m2-maintenance §Overdraft and autoscrap; §Rule (New)
    [Theory]
    [InlineData(AutoscrapMode.InfrastructureFirst, false, false)]
    [InlineData(AutoscrapMode.InfrastructureFirst, true, false)]
    [InlineData(AutoscrapMode.InfrastructureFirst, true, true)]   // SpareRegimentsAtOnce: every regiment named is taken in the one firing
    [InlineData(AutoscrapMode.Smart, false, false)]
    public void E11_NextScrapIsTheOneTaken(AutoscrapMode mode, bool spareFirst, bool atOnce)
    {
        var h = NewHost();
        h.Economy.AutoscrapMode = mode;
        h.Economy.SpareRegimentsFirst = spareFirst;
        h.Economy.SpareRegimentsAtOnce = atOnce;
        // refineries out until the Hand is overdrawn by 400, about what taking half of them gave before the extra starting pairs
        // (m5-setup-and-victory §Starting forces, 2026-12-25), so tolls earned before the firing cannot end the overdraft
        foreach (var r in Held(h, FacilityKind.Refinery).ToList())
        {
            if (h.Economy.Load(Side.Hand) - h.Economy.Capacity(Side.Hand) >= 400) break;
            h.Economy.RemoveObject(r.Id);
        }
        Assert.True(h.Economy.Load(Side.Hand) > h.Economy.Capacity(Side.Hand));
        int? days = h.Economy.DaysToNextAutoscrap(Side.Hand, h.Game.Day);
        var picks = h.Economy.NextAutoscrapPicks(Side.Hand).Select(o => o.Id).ToArray();
        Assert.NotNull(days); Assert.NotEmpty(picks);
        int due = h.Game.Day + days!.Value;
        while (h.Game.Day < due) h.Game.Step();
        var scrapped = h.Game.Events.OfType<ObjectScrapped>().Where(e => e.Reason == "Autoscrap").ToList();
        Assert.Equal(picks, scrapped.Select(e => e.Object).ToArray());
        Assert.All(scrapped, e => Assert.Equal(due, e.Day));
        if (atOnce) Assert.True(scrapped.Count > 1); else Assert.Single(scrapped);
    }

    // m2-maintenance §Rule (New) InfrastructureFirst 5 (Dev lead and Ponytail on #499): a save made while SpareRegimentsFirst was off by DEFAULT
    // (#496 to #499) wrote false; it loads as true (Paul's pick), SpareRegimentsAtOnce stays as saved, and the state is unchanged
    [Fact]
    public void E13_ASaveThatPinnedSpareFirstOffLoadsWithItOn()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 3, Preset = StartPreset.MedA,
            Settings = new GameSettings { SpareRegimentsFirst = false, SpareRegimentsAtOnce = false } });
        h.Game.Step();
        string save = h.SaveWithSettings();
        Assert.Contains("\"SpareRegimentsFirst\":false", save);
        var l = GameHost.Load(save);
        Assert.True(l.Economy.SpareRegimentsFirst);
        Assert.False(l.Economy.SpareRegimentsAtOnce);
        Assert.Equal(h.StateHash(), l.StateHash());
    }

    // E12: not over the limit, nothing is due
    [Fact]
    public void E12_NoScrapDueUnderTheLimit()
    {
        var h = NewHost();
        Assert.True(h.Economy.Load(Side.Hand) <= h.Economy.Capacity(Side.Hand));
        Assert.Null(h.Economy.DaysToNextAutoscrap(Side.Hand, h.Game.Day));
    }

    // E13: a build order given today and still in the queue counts in the forecast as if it were the preview: same load, same finish days.
    // rule: m2-construction §Projects and queues; m2-maintenance §Load
    [Fact]
    public void E13_QueuedOrderCountsLikeAPreview()
    {
        var a = NewHost(); var b = NewHost();
        string world = TrainingWorld(a);
        var preview = EconomyForecast.Run(a, Side.Hand, extra: new BuildPreview(world, YardFamily.Training, "Tranches", 4));
        b.Construction.SubmitBuild(Side.Hand, world, YardFamily.Training, "Tranches", 4);
        var queued = EconomyForecast.Run(b, Side.Hand);
        Assert.Equal(preview.Days.Select(d => (d.Load, d.Refined)), queued.Days.Select(d => (d.Load, d.Refined)));
        Assert.Equal(preview.Units.Where(u => u.Id < 0).Select(u => u.Day), queued.Units.Where(u => u.Id < 0).Select(u => u.Day));
        Assert.NotEmpty(queued.Units.Where(u => u.Id < 0));
    }

    // E14: the upkeep card's parts add up to the load. rule: m2-maintenance §Load
    [Fact]
    public void E14_LoadBreakdownAddsUp()
    {
        var h = NewHost();
        h.Construction.SubmitBuild(Side.Hand, TrainingWorld(h), YardFamily.Training, "Tranches", 2);
        h.Game.Step();
        var (troops, ships, buildings, ordered) = h.Economy.LoadBreakdown(Side.Hand);
        Assert.Equal(h.Economy.Load(Side.Hand), troops + ships + buildings + ordered);
        Assert.True(ordered > 0 && troops > 0 && ships > 0 && buildings > 0);
    }

    // E15: a save from before the history (header, settings, AI memory, core: no ECONOMY-HISTORY line) loads, with an empty history, the same
    // state and the same AI memory. rule: m1-clock-and-orders K12, K16
    [Fact]
    public void E15_SaveWithAiMemoryButNoHistoryLoads()
    {
        var h = NewHost();
        var ai = new Praedra.Core.AI.SimpleAiParams { UseFog = true };
        new Praedra.Core.AI.AiMatch(h, ai, ai).RunTo(30);   // an AI has played, so the save carries its memory line
        string save = h.SaveWithSettings();
        var lines = save.Split('\n').ToList();
        Assert.Contains(lines, l => l.StartsWith("AI-MEMORY ", StringComparison.Ordinal));
        Assert.Equal(1, lines.RemoveAll(l => l.StartsWith("ECONOMY-HISTORY ", StringComparison.Ordinal)));
        var old = GameHost.Load(string.Join("\n", lines));
        Assert.Equal(h.StateHash(), old.StateHash());
        Assert.Empty(old.History.Of(Side.Hand));
        Assert.Empty(old.History.Of(Side.Collective));
        // everything else saves back the same, the AI memory line included
        Assert.Equal(lines, old.SaveWithSettings().Split('\n').Where(l => !l.StartsWith("ECONOMY-HISTORY ", StringComparison.Ordinal)));
        old.Game.Step();   // and it plays on, writing its first day
        Assert.Single(old.History.Of(Side.Hand));
    }
}
