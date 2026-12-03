using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// SimpleAiParams.CrisisScrapsSpareYards (AI trainer 2026-11-30, QA-140): in an upkeep crisis the AI scraps its idle shipyards and training
/// facilities beyond CrisisKeepYards per family before any unit, and never a construction yard (m2-maintenance §Overdraft and autoscrap).
/// </summary>
public class CrisisSpareYardsTests
{
    private readonly ITestOutputHelper _out;
    public CrisisSpareYardsTests(ITestOutputHelper output) => _out = output;

    // Seed 1, MedA: the Hand gets extra advanced shipyards on its worlds, at least 6 and until its upkeep is over the capacity (29 on this
    // seed). Returns the classes
    // the Hand AI scrapped by order on that day, and the Hand's free upkeep after.
    private (List<(string Class, int Id)> Scrapped, int Free, HashSet<int> Added) Crisis(bool on)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = Praedra.Core.Tests.Setup.DealSettings.HandStartBefore1203 });
        var eco = host.Economy;
        var added = new HashSet<int>();
        var worlds = host.Data.Galaxy.Systems.Select(s => s.Name).Where(s => host.Fleets.OwnerOf(s) == Side.Hand && eco.FreeEnergy(s) >= 1)
            .OrderBy(s => s, StringComparer.Ordinal).ToList();
        for (int i = 0; eco.Free(Side.Hand) >= 0 || added.Count < 6; i++) added.Add(eco.AddFacility(worlds[i % worlds.Count], FacilityKind.AdvancedShipyard));
        _out.WriteLine($"added {added.Count} advanced shipyards, free {eco.Free(Side.Hand)}");
        var p = AiLevels.For(AiLevel.Hard) with { CrisisScrapsSpareYards = on };
        int seen = host.Game.Events.Count;
        new SimpleAi(host, Side.Hand, p).PlanDay();
        host.Game.Step(); // orders in, the scraps happen in the day's Step
        var scrapped = host.Game.Events.Skip(seen).OfType<ObjectScrapped>().Where(e => e.Side == Side.Hand && e.Reason == "Order")
            .Select(e => (e.Class, e.Object)).ToList();
        _out.WriteLine($"on={on}: scrapped {string.Join(", ", scrapped.Select(s => s.Class))}; free after {eco.Free(Side.Hand)}");
        return (scrapped, eco.Free(Side.Hand), added);
    }

    static bool IsYard(string cls) => FacilityKinds.TryParse(cls, out var k) && FacilityKinds.IsYard(k);

    // ai tuning CrisisScrapsSpareYards Y1: on, the overdraft is ended by an idle shipyard, not by a unit, and no construction yard goes. The
    // day's refit scraps (old ships replaced, RefitScraps) are the same with the switch off, so only the units off scraps on top count.
    [Fact]
    public void Y1_SpareYardsGoBeforeUnits()
    {
        var (on, free, _) = Crisis(on: true);
        var (off, _, _) = Crisis(on: false);
        Assert.Contains(on, s => IsYard(s.Class));
        Assert.DoesNotContain(on, s => s.Class.Contains("Construction"));
        var onUnits = on.Where(s => !IsYard(s.Class)).Select(s => s.Class).OrderBy(c => c, StringComparer.Ordinal).ToList();
        var offUnits = off.Select(s => s.Class).OrderBy(c => c, StringComparer.Ordinal).ToList();
        Assert.True(onUnits.Count < offUnits.Count, $"on scrapped {onUnits.Count} units, off {offUnits.Count}");
        Assert.All(onUnits, c => Assert.Contains(c, offUnits));
        Assert.True(free >= 0, $"free {free}");
    }

    // ai tuning CrisisScrapsSpareYards Y2: off (DEFAULT), the AI never offers a yard: the overdraft is paid with units
    [Fact]
    public void Y2_OffScrapsUnitsOnly()
    {
        Assert.False(new SimpleAiParams().CrisisScrapsSpareYards);
        Assert.False(new SimpleAiParams().OptionalBuildsPaid);
        Assert.Equal(2, new SimpleAiParams().CrisisKeepYards);
        var (scrapped, _, _) = Crisis(on: false);
        Assert.NotEmpty(scrapped);
        Assert.DoesNotContain(scrapped, s => IsYard(s.Class));
    }

    // ai tuning CrisisScrapsSpareYards Y3: only Hard sets both (Medium gained nothing, 192 games)
    [Fact]
    public void Y3_OnlyTheHardHand()
    {
        foreach (var l in new[] { AiLevel.Easy, AiLevel.Medium })
        {
            Assert.False(AiLevels.For(l).CrisisScrapsSpareYards);
            Assert.False(AiLevels.For(l).OptionalBuildsPaid);
        }
        Assert.True(AiLevels.For(AiLevel.Hard).CrisisScrapsSpareYards);
        Assert.True(AiLevels.For(AiLevel.Hard).OptionalBuildsPaid);
    }

    // ai tuning OptionalBuildsPaid P1, built scenario (Ponytail #474: the seed-scanned day-685 game lost its scenario under new switches): seed 1,
    // MedA, day 0, every ship class researched and the Hand's troop transports taken away (test setup), so the Hard Hand wants 2 more (Bond II, 15 refined each). With 0 refined
    // it orders them anyway when the switch is off; on, it orders none, and with the refined of one it orders exactly one: the count is cut to
    // what the pool pays and that refined is claimed for the day (two optional orders never pass on one pool).
    [Fact]
    public void P1_TransportsWaitForTheRefined()
    {
        int Transports(bool on, int refined)
        {
            var c = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = Praedra.Core.Tests.Setup.DealSettings.HandStartBefore1203 });
            var p = AiLevels.For(AiLevel.Hard) with { OptionalBuildsPaid = on };
            string transport = p.Transport(Side.Hand);
            foreach (var id in c.Economy.Objects.Where(o => o.Class == transport && c.Economy.OwnerOf(o) == Side.Hand).Select(o => o.Id).OrderBy(i => i).ToList())
                c.Economy.RemoveObject(id);
            c.Research.SetLevel(Side.Hand, Praedra.Core.Research.ResearchKind.Ship, 11); // every ship class researched, Bond II among them
            c.Economy.SetPools(Side.Hand, c.Economy.Raw(Side.Hand), refined);
            var ai = new SimpleAi(c, Side.Hand, p);
            ai.PlanDay();
            var orders = ai.Submitted.Where(o => o.Kind == "Build" && o.Detail.Contains($" x {transport} at ")).Select(o => o.Detail).ToList();
            _out.WriteLine($"on={on} refined {refined}: {string.Join(" | ", orders)}");
            return orders.Sum(d => int.Parse(d[..d.IndexOf(' ')]));
        }
        Assert.Equal(2, Transports(on: false, refined: 0));
        Assert.Equal(0, Transports(on: true, refined: 0));
        Assert.Equal(1, Transports(on: true, refined: 15));
        Assert.Equal(2, Transports(on: true, refined: 30));
    }
}
