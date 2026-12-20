using Praedra.Core.Setup;

namespace Praedra.Core.Tests.Setup;

// QA-161 (by design, Dev lead 2026-12-20): saves from before #657 hold no FastEconomyBuildings key and load with the DEFAULT, on, so running
// games build mines, refineries and construction yards at the fast pace too (GameHost.UpgradeSettingsJson says why there is no loader).
// rule: m2-construction §Faster economy buildings
public class FastEconomyOldSavesTests
{
    // QA-162: only saves written before the switch (no FastEconomyBuildings key). Newer QA saves join saves/old too (crash-log rule),
    // and they carry the key, so they are skipped here, not failed.
    public static IEnumerable<object[]> Saves() =>
        Directory.GetFiles(Path.Combine(TestData.RepoRoot, "core.tests", "Setup", "saves", "old"))
                 .Where(f => !File.ReadAllText(f).Contains("FastEconomyBuildings", StringComparison.Ordinal))
                 .Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).Select(n => new object[] { n! });

    [Fact]
    public void ThereAreSavesFromBeforeTheSwitch() => Assert.NotEmpty(Saves()); // the theory must never run over nothing

    [Theory]
    [MemberData(nameof(Saves))]
    public void ASaveFromBeforeTheSwitchLoadsWithTheFastPace(string file)
    {
        string text = File.ReadAllText(Path.Combine(TestData.RepoRoot, "core.tests", "Setup", "saves", "old", file));
        var host = GameHost.Load(PlayerSaveHeader.CoreSave(text));
        Assert.True(host.Settings.FastEconomyBuildings);
        Assert.True(host.Construction.FastEconomyBuildings);
        Assert.Equal(20, host.Construction.FoundingDays(10)); // 2-day cycles, not 4
    }
}
