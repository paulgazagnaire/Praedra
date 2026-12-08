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
        // only the Indenture changes; Classic's own data copy keeps 1
        Assert.Equal(3, h.Fleets.ShipClasses["Bond II"].TroopCapacity);
        Assert.Equal(1, h.Data.Ships["Indenture"].TroopCapacity);
    }

    // m3-ships-and-fighters IR2
    [Fact]
    public void IR2_NullKeepsClassicsOneRegiment()
    {
        var h = GameHost.New(1, new GameSettings { IndentureTroopRoom = null });
        Assert.Equal(1, h.Fleets.ShipClasses["Indenture"].TroopCapacity);
        Assert.Same(h.Data.Ships, h.Fleets.ShipClasses);
    }
}
