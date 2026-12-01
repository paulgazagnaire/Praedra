using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// InciteMinSupport (AI trainer 2026-12-01): the Collective sends Incite Uprising only where its own support, as last seen, is at least the
/// floor, from InciteFloorFromDay on. Built scenario: the test writes the Collective's look at a Hand world's owner and support (m5-fog-and-hq §F1 group B) and asks the
/// planner's own check. rule: ai tuning, SimpleAiParams.InciteMinSupport; m2-uprisings-and-garrison.
/// </summary>
public class InciteFloorTests
{
    private static (GameHost Host, AiMatch M) Start(SimpleAiParams collective, int day = 3)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), collective);
        m.RunTo(day);
        return (host, m);
    }

    // A Hand world the Collective does not hold, with its look at it rewritten: held by the Hand, the Collective's support as given.
    private static string HandWorldSeenAt(GameHost h, int collectiveSupport)
    {
        var fog = h.Game.State.Fog.Of(Side.Collective).Systems;
        string s = fog.Keys.Where(n => h.Fleets.OwnerOf(n) == Side.Hand).OrderBy(n => n, StringComparer.Ordinal).First();
        var k = fog[s];
        k.StampB = h.Game.Day; k.Owner = Side.Hand; k.CollectiveSupport = collectiveSupport;
        return s;
    }

    // ai tuning InciteMinSupport I1: the Hard Collective's floor is 41; below it no Incite, at it Incite is allowed; Medium (floor 0) incites anywhere.
    [Fact]
    public void I1_HardCollectiveIncitesOnlyWhereItsSupportReachesTheFloor()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(41, hard.InciteMinSupport);
        Assert.Equal(0, AiLevels.For(AiLevel.Medium).InciteMinSupport);

        var (h, m) = Start(hard with { InciteFloorFromDay = 0 }); // the floor itself; its start day is I2
        Assert.False(m.Collective.InciteAllowedAt(HandWorldSeenAt(h, 40)));
        Assert.True(m.Collective.InciteAllowedAt(HandWorldSeenAt(h, 41)));

        var (hm, mm) = Start(AiLevels.For(AiLevel.Medium));
        Assert.True(mm.Collective.InciteAllowedAt(HandWorldSeenAt(hm, 10)));
    }

    // ai tuning InciteFloorFromDay I2: the floor applies only from InciteFloorFromDay on (Hard 1000); before that day the Collective incites
    // anywhere. Shown with the start day moved to 5: on day 3 a support-10 world is allowed, on day 6 it is not.
    [Fact]
    public void I2_TheFloorAppliesOnlyFromItsStartDay()
    {
        Assert.Equal(1000, AiLevels.For(AiLevel.Hard).InciteFloorFromDay);
        Assert.Equal(0, AiLevels.For(AiLevel.Medium).InciteFloorFromDay);
        var p = AiLevels.For(AiLevel.Hard) with { InciteFloorFromDay = 5 };

        var (h, m) = Start(p);
        Assert.Equal(3, h.Game.Day);
        Assert.True(m.Collective.InciteAllowedAt(HandWorldSeenAt(h, 10)));

        var (h6, m6) = Start(p, 6);
        Assert.Equal(6, h6.Game.Day);
        Assert.False(m6.Collective.InciteAllowedAt(HandWorldSeenAt(h6, 10)));
        Assert.True(m6.Collective.InciteAllowedAt(HandWorldSeenAt(h6, 41)));
    }
}
