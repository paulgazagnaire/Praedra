using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Tests.Control;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// SimpleAiParams.GarrisonCountsFighters (AI trainer 2026-11-28, Paul "make sure they do"): the garrison planner counts the squadrons on the
/// ground as the rule does (m2-uprisings-and-garrison §Fighters back the garrison: half a regiment each, at most half the regiments, none alone).
/// </summary>
public class GarrisonCountsFightersTests
{
    const string T = "Loess";

    static (DerivedWorld W, SimpleAi Ai, SimpleAi Off) World(int regiments, int squadrons)
    {
        var w = new DerivedWorld();
        w.Hold(T, Side.Hand, 70); // Hand support 30
        w.Regiments(T, Side.Hand, regiments);
        for (int i = 0; i < squadrons; i++) w.H.Economy.AddObject(Side.Hand, "Gleaner", T);
        var on = new SimpleAi(w.H, Side.Hand, new SimpleAiParams { ClassicGarrisonFloor = false, GarrisonCountsFighters = true });
        var off = new SimpleAi(w.H, Side.Hand, new SimpleAiParams { ClassicGarrisonFloor = false, GarrisonCountsFighters = false });
        return (w, on, off);
    }

    // ai tuning GarrisonCountsFighters F1 (m2-uprisings-and-garrison §Fighters back the garrison): target 3; 2 regiments + 2 squadrons give
    // 20 + min(10, 10) = 30, so the world wants 2 regiments, not 3, and a third one there is spare; off, it wants 3
    [Fact]
    public void F1_SquadronsOnTheGroundCutTheRegimentsWanted()
    {
        var (w, on, off) = World(3, 2);
        Assert.Equal(3, on.GarrisonTarget(T));
        Assert.Single(on.SpareRegimentIds(T));
        Assert.Empty(off.SpareRegimentIds(T));
        // with one regiment there: 2 more reach 30 with the squadrons, 2 more without them
        var (_, on1, off1) = World(1, 2);
        Assert.Equal(1, on1.RegimentsToOrder(T, 0));
        Assert.Equal(2, off1.RegimentsToOrder(T, 0));
        // none alone: with no squadrons the target stands
        var (_, bare, _) = World(1, 0);
        Assert.Equal(2, bare.RegimentsToOrder(T, 0));
    }

    // ai tuning GarrisonCountsFighters F2: with 2 regiments (20 tenths) left the garrison leans on both squadrons (20 + 5 = 25 < 30 with one), so neither
    // may leave; with 3 regiments none is needed; off, none is ever kept
    [Fact]
    public void F2_SquadronsTheGarrisonLeansOnStay()
    {
        var (_, on, off) = World(3, 2);
        Assert.Equal(2, on.FightersToKeep(T, 20));
        Assert.Equal(0, on.FightersToKeep(T, 30));
        Assert.Equal(0, off.FightersToKeep(T, 20));
    }

    // ai tuning GarrisonCountsFighters F3 (Ponytail on #458): fighters back the uprising check only, never an assault (m3-assault), so the
    // capital's CriticalGarrison 8 stays 8 regiments with 8 squadrons there, while its calm part alone would want fewer
    [Fact]
    public void F3_DefenceFloorsStayInRegiments()
    {
        var w = new DerivedWorld();
        string cap = Praedra.Core.Control.ControlModule.CapitalSystem;
        w.Hold(cap, Side.Hand, 70);
        w.Regiments(cap, Side.Hand, 8);
        for (int i = 0; i < 8; i++) w.H.Economy.AddObject(Side.Hand, "Gleaner", cap);
        var ai = new SimpleAi(w.H, Side.Hand, new SimpleAiParams { ClassicGarrisonFloor = false, CriticalGarrison = 8, GarrisonCountsFighters = true });
        Assert.Equal(8, ai.GarrisonTarget(cap));
        Assert.Equal(0, ai.RegimentsToOrder(cap, 0));
        Assert.Empty(ai.SpareRegimentIds(cap));
        Assert.Equal(0, ai.FightersToKeep(cap, 80));
    }
}
