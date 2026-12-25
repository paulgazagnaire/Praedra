using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Setup;

/// <summary>
/// The extra starting pairs (Paul 2026-12-25, "Build it into the main game, not behind a switch"): after the economy systems, each side gets
/// extra_start_pairs more mine and refinery pairs, one per system, on its held systems that got none, richest in raw slots first; no draw.
/// rule: m5-setup-and-victory §Starting forces (Extra starting pairs).
/// </summary>
public class ExtraStartPairsTests
{
    private static int Count(GameHost h, string system, string cls) =>
        h.Economy.Objects.Count(o => o.Category == ObjectCategory.Facility && o.Completed && o.System == system && o.Class == cls);

    // m5-setup-and-victory SV53
    [Theory]
    [InlineData(StartPreset.MedA, 1)]
    [InlineData(StartPreset.MedE, 2)]
    [InlineData(StartPreset.HardA, 3)]
    public void SV53_EachSideGetsItsExtraPairsOnePerSystem(StartPreset preset, int seed)
    {
        var h = NewGame.Create(new NewGameOptions { Seed = seed, Preset = preset });
        var forces = NewGameData.Default.Forces;
        foreach (var side in new[] { Side.Hand, Side.Collective })
        {
            // the economy step's order: held systems with raw, richest first, ties by ordinal name; its systems come first
            var byRaw = h.Game.State.SystemOwners.Where(kv => kv.Value == side).Select(kv => kv.Key).Where(s => h.Economy.EffectiveRaw(s) > 0)
                .OrderByDescending(s => h.Economy.EffectiveRaw(s)).ThenBy(s => s, StringComparer.Ordinal).ToList();
            int economy = NewGame.ScaledEconomySystems(h, forces.Int(side, "economy_systems"));
            var after = byRaw.Skip(economy).ToList();
            var paired = after.Where(s => Count(h, s, "Mine") == 1 && Count(h, s, "Refinery") == 1).ToList();
            Assert.Equal(forces.Int(side, "extra_start_pairs"), paired.Count);
            // nothing else past the economy systems: no lone mine or refinery, no second pair
            Assert.All(after.Except(paired), s => Assert.True(Count(h, s, "Mine") == 0 && Count(h, s, "Refinery") == 0, s));
            // the pairs take the richest systems that can hold both: every skipped system before the last pair lacked the slots
            int last = after.IndexOf(paired[^1]);
            Assert.All(after.Take(last).Except(paired), s => Assert.True(h.Economy.SlotsOf(s).Energy - h.Economy.EnergyUsed(s) < 2 || h.Economy.FreeRaw(s) < 1, s));
            // room = 50 x the smaller of mines and refineries (m2-maintenance §Capacity)
            var (mines, refineries) = h.Economy.CapacityCounts(side);
            Assert.Equal(h.Economy.Params.CapacityPerFacility * Math.Min(mines, refineries), h.Economy.BaseCapacity(side));
        }
        Assert.Equal(20, forces.Int(Side.Hand, "extra_start_pairs"));
        Assert.Equal(10, forces.Int(Side.Collective, "extra_start_pairs"));
    }

    // m5-setup-and-victory SV53: the same seed places the same pairs (no draw)
    [Fact]
    public void SV53_SameSeedSamePairs()
    {
        static string Layout(GameHost h) => string.Join(";", h.Economy.Objects
            .Where(o => o.Category == ObjectCategory.Facility && (o.Class == "Mine" || o.Class == "Refinery"))
            .OrderBy(o => o.Id).Select(o => $"{o.Id}:{o.Class}@{o.System}"));
        var a = NewGame.Create(new NewGameOptions { Seed = 7, Preset = StartPreset.MedA });
        var b = NewGame.Create(new NewGameOptions { Seed = 7, Preset = StartPreset.MedA });
        Assert.Equal(Layout(a), Layout(b));
        Assert.Equal(a.StateHash(), b.StateHash());
    }
}
