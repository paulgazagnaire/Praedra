using Praedra.Core.AI;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Research;
using Praedra.Core.Setup;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// rule: ai tuning (Rooster 2026-12-08; Paul 2026-12-08: the AIs research and use all the available tech and ships). Census of 64 Hard and 64
// Medium mirrors (MedE, main c1de933): research reaches the top of every ladder, but the Collective never trains Nhal Lookouts, Kiru Sparks
// or Ilmar Shade Guard (fixed classes Militia and Deckhands) and never builds a Snare (its only gravity-well ship). Notes:
// specs/engine/ai-notes/2026-12-08-tech-census.md.
public class CollectiveTechUseTests
{
    private readonly ITestOutputHelper _out;
    public CollectiveTechUseTests(ITestOutputHelper o) { _out = o; }

    [Fact]
    public void T0_SwitchesAreOffByDefault()
    {
        var p = new SimpleAiParams();
        Assert.False(p.RegimentRoles);
        Assert.Equal(0, p.GravityShipPercent);
    }

    // RegimentRoles: with the troop ladder researched (test setup), the Collective's garrison on its critical world is the toughest class
    // (Ilmar Shade Guard: defense 8 + bombardment defense 9), elsewhere the most weight in G per price (Nhal Lookouts: 8 tenths for 3 refined
    // and 1 upkeep), and its invasion regiments the most attack (Kiru Sparks, 8). Off: Militia and Deckhands, whatever is researched.
    [Fact]
    public void T1_RegimentClassesFollowTheJob()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        host.Research.SetLevel(Side.Collective, ResearchKind.Troop, 3);
        var on = new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Hard) with { RegimentRoles = true });
        var off = new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Hard) with { RegimentRoles = false });
        on.PlanDay(); off.PlanDay();
        string critical = on.GuardSystem()!;
        string other = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective && kv.Key != critical).Select(kv => kv.Key)
            .OrderBy(s => s, StringComparer.Ordinal).First();
        _out.WriteLine($"critical {critical}: {on.GarrisonClass(critical)}; {other}: {on.GarrisonClass(other)}; invasion {on.InvasionClass()}");
        Assert.Equal("Ilmar Shade Guard", on.GarrisonClass(critical));
        Assert.Equal("Nhal Lookouts", on.GarrisonClass(other));
        Assert.Equal("Kiru Sparks", on.InvasionClass());
        Assert.Equal("Militia", off.GarrisonClass(other));
        Assert.Equal("Deckhands", off.InvasionClass());
    }

    // RegimentRoles never trains a class not yet researched: at troop level 0 only Militia and Deckhands are open, so it keeps them.
    [Fact]
    public void T2_UnresearchedClassesAreNotPicked()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        host.Research.SetLevel(Side.Collective, ResearchKind.Troop, 0);
        var on = new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Hard) with { RegimentRoles = true });
        on.PlanDay();
        string any = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective).Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Contains(on.GarrisonClass(any), new[] { "Militia", "Deckhands" });
        Assert.Contains(on.InvasionClass(), new[] { "Militia", "Deckhands" });
    }

    // GravityShipPercent: seed 1 MedE, Medium mirror, both sides given the ship ladder and 5,000 refined on day 0, no transports wanted (test
    // setup): the Snare (gravity well 1, strength per price far below the Homeward) is ordered only with the share on.
    // The day was picked before the supply network (2026-12-18): with it seed 1's first Snare comes on day 200 instead of 150 (seeds 1-3 by days
    // 150/200/300: 1/1/2, 1/1/1, 0/0/2 off; 0/1/2, 1/1/1, 0/0/2 on), so the scenario keeps the network off.
    private int SnaresBy(int day, int percent)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE, Settings = new GameSettings { SupplyNetwork = false } });
        foreach (var side in new[] { Side.Hand, Side.Collective })
        {
            host.Research.SetLevel(side, ResearchKind.Ship, 11);
            host.Economy.SetPools(side, host.Economy.Raw(side), 5000);
        }
        var p = AiLevels.For(AiLevel.Medium) with { MaxBuildDays = 5000, GravityShipPercent = percent, RefitBelowPercent = 0, TroopCapacityTarget = 0 };
        var m = new AiMatch(host, p, p);
        m.RunTo(day);
        int n = host.Economy.Objects.Count(o => o.Class == "Snare" && host.Economy.OwnerOf(o) == Side.Collective);
        _out.WriteLine($"gravity {percent}%: {n} Snares by day {host.Game.Day}");
        return n;
    }

    [Fact]
    public void T3_GravityShipsAreBuiltOnlyWithTheShareOn()
    {
        Assert.Equal(0, SnaresBy(150, 0));
        Assert.True(SnaresBy(150, 20) > 0, "no Snare with GravityShipPercent 20");
    }

    // GravityShipPercent (Ponytail #535): in an upkeep crisis the Snare within the share goes after every other ship, so the AI never
    // scraps it only to rebuild it at the next review. Seed 1 MedE: the test gives the Collective 9 Arks and 1 Snare in one fleet at a
    // held world, then more Arks until its load is 3,000 over its capacity.
    [Fact]
    public void T6_TheShareSnareOutlastsAnUpkeepCrisis()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        host.Research.SetLevel(Side.Collective, ResearchKind.Ship, 11);
        var eco = host.Economy;
        string at = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective).Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
        var ids = new List<int>();
        int snare = eco.AddObject(Side.Collective, "Snare", at);
        ids.Add(snare);
        for (int i = 0; i < 9 || eco.Free(Side.Collective) >= -3000; i++) ids.Add(eco.AddObject(Side.Collective, "Ark", at));
        host.Fleets.AddFleetOf(Side.Collective, "Test", at, ids);
        Assert.True(eco.Free(Side.Collective) < 0, "the test did not create an overdraft");
        var ai = new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Hard));
        Assert.Contains(snare, ai.GravityShipsKept());
        ai.PlanDay();
        var scrapped = ai.Submitted.Where(o => o.Kind == "Scrap").Select(o => o.Detail).ToList();
        _out.WriteLine($"{ids.Count} ships, {scrapped.Count} scraps: {string.Join("; ", scrapped.Take(5))}");
        Assert.NotEmpty(scrapped);
        Assert.DoesNotContain(scrapped, d => d.StartsWith($"object {snare} ", StringComparison.Ordinal));
        // off: the Snare, weakest gun per upkeep, goes first
        var off = new SimpleAi(host, Side.Collective, AiLevels.For(AiLevel.Hard) with { GravityShipPercent = 0 });
        off.PlanDay();
        Assert.Contains(off.Submitted.Where(o => o.Kind == "Scrap"), o => o.Detail.StartsWith($"object {snare} ", StringComparison.Ordinal));
    }

    // Both switches are the Collective's: the Hand keeps Tranches and Pacifiers with them on (its troops are Maverick's switches).
    [Fact]
    public void T4_TheHandKeepsItsClasses()
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        host.Research.SetLevel(Side.Hand, ResearchKind.Troop, 3);
        var hand = new SimpleAi(host, Side.Hand, AiLevels.For(AiLevel.Hard) with { RegimentRoles = true });
        hand.PlanDay();
        string any = host.Game.State.SystemOwners.Where(kv => kv.Value == Side.Hand).Select(kv => kv.Key).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Equal("Tranches", hand.GarrisonClass(any));
        Assert.Equal("Pacifiers", hand.InvasionClass());
    }

    // The Hard level sets both for the Collective; Medium and Easy do not (not measured there).
    [Fact]
    public void T5_HardSetsBoth()
    {
        Assert.True(AiLevels.For(AiLevel.Hard).RegimentRoles);
        Assert.Equal(10, AiLevels.For(AiLevel.Hard).GravityShipPercent);
        Assert.False(AiLevels.For(AiLevel.Medium).RegimentRoles);
        Assert.Equal(0, AiLevels.For(AiLevel.Medium).GravityShipPercent);
    }
}
