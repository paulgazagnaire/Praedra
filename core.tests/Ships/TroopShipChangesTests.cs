using Praedra.Core.Clock;
using Praedra.Core.Construction;
using Praedra.Core.Data;
using Praedra.Core.Setup;
using Praedra.Core.Ships;
using Xunit;

namespace Praedra.Core.Tests.Ships;

/// <summary>rule: m3-ships-and-fighters §Troop ship changes: GameSettings.TroopShipChanges, DEFAULT on (Paul 2026-12-18: twice the troops, half the
/// cost and build time for Bond and Bond II, and the same for the Collective's Mule and Barge); off = the Classic numbers.</summary>
public class TroopShipChangesTests
{
    // m3-ships-and-fighters TS1: Bond 5 refined and 4 regiments, Bond II 8 and 6, upkeep unchanged; the data's own copies keep Classic's numbers
    [Fact]
    public void TS1_ByDefaultBondsCarryTwiceForHalfThePrice()
    {
        var h = GameHost.New(1);
        Assert.Equal(4, h.Fleets.ShipClasses["Bond"].TroopCapacity);
        Assert.Equal(6, h.Fleets.ShipClasses["Bond II"].TroopCapacity);
        Assert.Equal((5, 10), (h.Economy.Costs.Get("Bond").Cost, h.Economy.Costs.Get("Bond").Maintenance));
        Assert.Equal((8, 20), (h.Economy.Costs.Get("Bond II").Cost, h.Economy.Costs.Get("Bond II").Maintenance));
        Assert.Equal(2, h.Data.Ships["Bond"].TroopCapacity);
        Assert.Equal(10, h.Data.Costs.Get("Bond").Cost);
        int f = h.Fleets.AddFleet(Side.Hand, "Lift", new[] { "Bond", "Bond II" }, "Charter");
        Assert.Equal(10, h.Fleets.FreeTroopSlots(h.Game.State.Fleets[f]));
    }

    // m3-ships-and-fighters TS6: the Collective's troop transports get the same treatment (Paul 2026-12-18): Mule 5 refined and 4 regiments,
    // Barge 12 and 12, upkeep unchanged; the data's own copies keep Classic's numbers
    [Fact]
    public void TS6_TheCollectiveTransportsGetTheSameTreatment()
    {
        var h = GameHost.New(1);
        Assert.Equal((4, 12), (h.Fleets.ShipClasses["Mule"].TroopCapacity, h.Fleets.ShipClasses["Barge"].TroopCapacity));
        Assert.Equal((5, 12), (h.Economy.Costs.Get("Mule").Cost, h.Economy.Costs.Get("Mule").Maintenance));
        Assert.Equal((12, 22), (h.Economy.Costs.Get("Barge").Cost, h.Economy.Costs.Get("Barge").Maintenance));
        Assert.Equal((2, 6), (h.Data.Ships["Mule"].TroopCapacity, h.Data.Ships["Barge"].TroopCapacity));
        Assert.Equal((10, 24), (h.Data.Costs.Get("Mule").Cost, h.Data.Costs.Get("Barge").Cost));
        var off = GameHost.New(1, new GameSettings { TroopShipChanges = false });
        Assert.Equal((2, 6), (off.Fleets.ShipClasses["Mule"].TroopCapacity, off.Fleets.ShipClasses["Barge"].TroopCapacity));
        Assert.Equal((10, 24), (off.Economy.Costs.Get("Mule").Cost, off.Economy.Costs.Get("Barge").Cost));
    }

    // m3-ships-and-fighters TS2: build time follows the price (m2-construction), so a Bond takes half as long at one yard
    [Fact]
    public void TS2_HalfThePriceIsHalfTheBuildTime()
    {
        var on = GameHost.New(1); var off = GameHost.New(1, new GameSettings { TroopShipChanges = false });
        int rate = on.Construction.Params.StandardCycleDays;
        Assert.Equal(2 * ConstructionModule.BuildDays(on.Economy.Costs.Get("Bond").Cost, 1, rate),
            ConstructionModule.BuildDays(off.Economy.Costs.Get("Bond").Cost, 1, rate));
    }

    // m3-ships-and-fighters TS3: off keeps Classic's 2 and 3 regiments at 10 and 15 refined
    [Fact]
    public void TS3_OffKeepsTheClassicBonds()
    {
        var h = GameHost.New(1, new GameSettings { TroopShipChanges = false });
        Assert.Equal((2, 3), (h.Fleets.ShipClasses["Bond"].TroopCapacity, h.Fleets.ShipClasses["Bond II"].TroopCapacity));
        Assert.Equal((10, 15), (h.Economy.Costs.Get("Bond").Cost, h.Economy.Costs.Get("Bond II").Cost));
    }

    // m3-ships-and-fighters TS4: a save from before the change (no TroopShipChanges key) loads off, the ships it was played with
    [Fact]
    public void TS4_OldSaveWithoutTheKeyLoadsOff()
    {
        var h = GameHost.New(1);
        string text = h.SaveWithSettings();
        Assert.Contains("\"TroopShipChanges\":true", text);
        Assert.Equal(4, GameHost.Load(text, null, h.Data).Fleets.ShipClasses["Bond"].TroopCapacity);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"TroopShipChanges\":true,?", "");
        var l = GameHost.Load(text, null, h.Data);
        Assert.False(l.Settings.TroopShipChanges);
        Assert.Equal(2, l.Fleets.ShipClasses["Bond"].TroopCapacity);
        Assert.Equal(10, l.Economy.Costs.Get("Bond").Cost);
    }

    // m3-ships-and-fighters TS5: the file names only known classes, once each, with sane numbers and a source
    [Theory]
    [InlineData("name,cost,maint,troop_capacity,source\nNo Such Ship,5,10,4,x\n")]
    [InlineData("name,cost,maint,troop_capacity,source\nBond,5,10,4,x\nBond,6,10,4,x\n")]
    [InlineData("name,cost,maint,troop_capacity,source\nBond,0,10,4,x\n")]
    [InlineData("name,cost,maint,troop_capacity,source\nBond,5,-1,4,x\n")]
    [InlineData("name,cost,maint,troop_capacity,source\nBond,5,10,-1,x\n")]
    [InlineData("name,cost,maint,troop_capacity\nBond,5,10,4\n")]
    public void TS5_BadRowsAreRejected(string csv)
    {
        Assert.Throws<DataLoadException>(() => TroopShipChanges.Parse(csv, GameData.Default.Ships, GameData.Default.Costs));
    }
}
