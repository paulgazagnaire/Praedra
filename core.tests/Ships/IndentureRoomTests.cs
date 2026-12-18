using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.Ships;

/// <summary>rule: m3-ships-and-fighters §Carrying (Indenture room): IndentureTroopRoom, DEFAULT 2 (Paul 2026-12-08); null = Classic 1.</summary>
public class IndentureRoomTests
{
    // m3-ships-and-fighters IR1
    [Fact]
    public void IR1_ByDefaultAnIndentureCarriesTwoRegiments()
    {
        var h = GameHost.New(1);
        Assert.Equal(2, h.Fleets.ShipClasses["Indenture"].TroopCapacity);
        int f = h.Fleets.AddFleet(Side.Hand, "Landing", new[] { "Indenture" }, "Charter");
        Assert.Equal(2, h.Fleets.FreeTroopSlots(h.Game.State.Fleets[f]));
        // the Indenture room leaves other classes alone (Bond II's 6 is §Troop ship changes); Classic's own data copy keeps 1
        Assert.Equal(6, h.Fleets.ShipClasses["Bond II"].TroopCapacity);
        Assert.Equal(3, h.Data.Ships["Bond II"].TroopCapacity);
        Assert.Equal(1, h.Data.Ships["Indenture"].TroopCapacity);
    }

    // m3-ships-and-fighters IR2
    [Fact]
    public void IR2_NullKeepsClassicsOneRegiment()
    {
        var h = GameHost.New(1, new GameSettings { IndentureTroopRoom = null, TroopShipChanges = false });
        Assert.Equal(1, h.Fleets.ShipClasses["Indenture"].TroopCapacity);
        Assert.Same(h.Data.Ships, h.Fleets.ShipClasses);
    }

    // m3-ships-and-fighters IR3 (QA-146): a save from before #532 (no IndentureTroopRoom key) loads at Classic's 1; a new save keeps its room
    [Fact]
    public void IR3_OldSaveWithoutTheKeyKeepsRoomOne()
    {
        var h = GameHost.New(1);
        string text = h.SaveWithSettings();
        Assert.Contains("\"IndentureTroopRoom\":2", text);
        Assert.Equal(2, GameHost.Load(text, null, h.Data).Fleets.ShipClasses["Indenture"].TroopCapacity);
        text = System.Text.RegularExpressions.Regex.Replace(text, "\"IndentureTroopRoom\":2,?", "");
        Assert.DoesNotContain("\"IndentureTroopRoom\"", text);
        var l = GameHost.Load(text, null, h.Data);
        Assert.Null(l.Settings.IndentureTroopRoom);
        Assert.Equal(1, l.Fleets.ShipClasses["Indenture"].TroopCapacity);
    }
}
