using Praedra.Core.Data;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.Economy;

/// <summary>rule: m3-ships-and-fighters §Price changes: GameSettings.PriceChanges, DEFAULT on (Paul 2026-12-09, "All A"); off = Classic prices.</summary>
public class PriceChangesTests
{
    // m3-ships-and-fighters PC1
    [Fact]
    public void PC1_ByDefaultDecreeIIAndGleanerTakeTheirNewPrices()
    {
        var h = GameHost.New(1);
        var d = h.Economy.Costs.Get("Decree II"); var g = h.Economy.Costs.Get("Gleaner");
        Assert.Equal((63, 51), (d.Cost, d.Maintenance));
        Assert.Equal((2, 2), (g.Cost, g.Maintenance));
        // only the listed classes change; the data's own copy keeps Classic's numbers
        Assert.Equal(h.Data.Costs.Get("Mandate").Cost, h.Economy.Costs.Get("Mandate").Cost);
        Assert.Equal((72, 63), (h.Data.Costs.Get("Decree II").Cost, h.Data.Costs.Get("Decree II").Maintenance));
    }

    // m3-ships-and-fighters PC2
    [Fact]
    public void PC2_OffKeepsTheClassicPrices()
    {
        var h = GameHost.New(1, new GameSettings { PriceChanges = false });
        var d = h.Economy.Costs.Get("Decree II"); var g = h.Economy.Costs.Get("Gleaner");
        Assert.Equal((72, 63), (d.Cost, d.Maintenance));
        Assert.Equal((3, 3), (g.Cost, g.Maintenance));
    }

    // m3-ships-and-fighters PC3: a save from before the change (no PriceChanges key) loads at the Classic prices; a new save keeps its prices
    [Fact]
    public void PC3_OldSaveWithoutTheKeyKeepsClassicPrices()
    {
        var h = GameHost.New(1);
        string text = h.SaveWithSettings();
        Assert.Contains("\"PriceChanges\":true", text);
        Assert.Equal(63, GameHost.Load(text, null, h.Data).Economy.Costs.Get("Decree II").Cost);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"PriceChanges\":true,?", "");
        Assert.DoesNotContain("\"PriceChanges\"", text);
        var l = GameHost.Load(text, null, h.Data);
        Assert.False(l.Settings.PriceChanges);
        Assert.Equal(72, l.Economy.Costs.Get("Decree II").Cost);
        Assert.Equal(3, l.Economy.Costs.Get("Gleaner").Maintenance);
    }

    // m3-ships-and-fighters PC4: the file names only known classes, once each, with sane numbers
    [Theory]
    [InlineData("name,cost,maint,source\nNo Such Ship,5,5,x\n")]
    [InlineData("name,cost,maint,source\nGleaner,2,2,x\nGleaner,3,3,x\n")]
    [InlineData("name,cost,maint,source\nGleaner,0,2,x\n")]
    [InlineData("name,cost,maint,source\nGleaner,2,-1,x\n")]
    [InlineData("name,cost,maint\nGleaner,2,2\n")]
    public void PC4_BadRowsAreRejected(string csv)
    {
        Assert.Throws<DataLoadException>(() => PriceChanges.Parse(csv, GameData.Default.Costs));
    }
}
