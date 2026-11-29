using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Support;
using Praedra.Core.Tests.Control;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// QA-137: under SupportRuleset New the garrison planner weighs each regiment as the rule does (m2-uprisings-and-garrison §Garrison G: the
/// weight file's tenths, data/design/garrison-weights.csv), not 1.0 each; under Classic (10 tenths each) nothing changes.
/// </summary>
public class GarrisonWeightsAiTests
{
    const string T = "Loess";

    static SimpleAi World(GarrisonRuleset rule, Side side, string cls, int n)
    {
        var w = new DerivedWorld(1, DerivedWorld.Settings() with { SupportRuleset = rule });
        w.Hold(T, side, side == Side.Hand ? 70 : 30); // the holder's support 30: need 3
        for (int i = 0; i < n; i++) w.H.Economy.AddObject(side, cls, T);
        return new SimpleAi(w.H, side, new SimpleAiParams { ClassicGarrisonFloor = false });
    }

    // m2-uprisings-and-garrison §Garrison G, QA-137 W1: 3 Proxies weigh 3 x 4 = 12 tenths against a need of 30 under New, so the Hand orders
    // 2 Tranches (10 each: 32); under Classic they count 30 and it orders none
    [Fact]
    public void W1_LightRegimentsAreNotAFullGarrison()
    {
        var neu = World(GarrisonRuleset.New, Side.Hand, "Proxies", 3);
        Assert.Equal(3, neu.GarrisonTarget(T));
        Assert.Equal(2, neu.RegimentsToOrder(T));
        Assert.Equal(0, neu.RegimentsToOrder(T, new SimpleAi.InTraining(2, 20))); // 2 Tranches in training already cover it
        Assert.Equal(0, World(GarrisonRuleset.Classic, Side.Hand, "Proxies", 3).RegimentsToOrder(T));
    }

    // m2-uprisings-and-garrison §Garrison G, QA-137 W2: 3 Lictors weigh 48 tenths under New, so 2 (32) hold the need of 30 and the third is
    // spare; under Classic all 3 are needed
    [Fact]
    public void W2_HeavyRegimentsFreeASpare()
    {
        Assert.Single(World(GarrisonRuleset.New, Side.Hand, "Lictors", 3).SpareRegimentIds(T));
        Assert.Empty(World(GarrisonRuleset.Classic, Side.Hand, "Lictors", 3).SpareRegimentIds(T));
    }

    // m2-uprisings-and-garrison §Garrison G, QA-137 W3 (the QA case): the Collective's Deckhands weigh 6, so 3 of them (18) leave a need of 30
    // short: none is spare, and 2 Militia (10 each) are ordered; under Classic they hold it
    [Fact]
    public void W3_CollectiveDeckhandsAreWeighed()
    {
        var neu = World(GarrisonRuleset.New, Side.Collective, "Deckhands", 3);
        Assert.Equal(3, neu.GarrisonTarget(T));
        Assert.Empty(neu.SpareRegimentIds(T));
        Assert.Equal(2, neu.RegimentsToOrder(T));
        Assert.Equal(0, World(GarrisonRuleset.Classic, Side.Collective, "Deckhands", 3).RegimentsToOrder(T));
    }

    // m2-uprisings-and-garrison §Garrison G, QA-137 W4 (Ponytail on #459): regiments in training count at their own class's weight, so 2
    // Deckhands on their way (12 tenths) and 2 on the ground (12) leave a need of 30 short by one Militia; under Classic (40) none is ordered
    [Theory]
    [InlineData(GarrisonRuleset.New, 12, 1)]
    [InlineData(GarrisonRuleset.Classic, 20, 0)]
    public void W4_RegimentsInTrainingAreWeighed(GarrisonRuleset rule, int pending10, int order)
    {
        var w = new DerivedWorld(1, DerivedWorld.Settings() with { SupportRuleset = rule });
        w.Hold(T, Side.Collective, 90); // calm while the order goes in (no need, no uprising)
        w.H.Economy.AddObject(Side.Collective, "Deckhands", T);
        w.H.Economy.AddObject(Side.Collective, "Deckhands", T);
        w.H.Economy.AddFacility(T, Praedra.Core.Economy.FacilityKind.TrainingFacility);
        w.H.Construction.SubmitBuild(Side.Collective, T, Praedra.Core.Construction.YardFamily.Training, "Deckhands", 2, T);
        w.Step();
        w.Hold(T, Side.Collective, 30); // then support 30: need 3
        var ai = new SimpleAi(w.H, Side.Collective, new SimpleAiParams { ClassicGarrisonFloor = false });
        Assert.False(w.H.Support.IsUprising(T));
        Assert.Equal(3, w.H.Support.RequiredGarrison(T));
        Assert.Equal(new SimpleAi.InTraining(2, pending10), ai.PendingRegiments()[T]);
        Assert.Equal(order, ai.RegimentsToOrder(T));
    }
}
