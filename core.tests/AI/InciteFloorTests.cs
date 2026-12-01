using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// InciteMinSupport (AI trainer 2026-12-01): the Collective sends Incite Uprising only where its own support, as last seen, is at least the
/// floor. Built scenario: the test writes the Collective's look at a Hand world's owner and support (m5-fog-and-hq §F1 group B) and asks the
/// planner's own check. rule: ai tuning, SimpleAiParams.InciteMinSupport; m2-uprisings-and-garrison.
/// </summary>
public class InciteFloorTests
{
    private static (GameHost Host, AiMatch M) Start(SimpleAiParams collective)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), collective);
        m.RunTo(3);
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

    // ai tuning InciteMinSupport I1: the Medium and Hard Collective's floor is 41; below it no Incite, at it Incite is allowed; Easy (floor 0) incites anywhere.
    [Fact]
    public void I1_CollectiveIncitesOnlyWhereItsSupportReachesTheFloor()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        Assert.Equal(41, hard.InciteMinSupport);
        Assert.Equal(41, AiLevels.For(AiLevel.Medium).InciteMinSupport);
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).InciteMinSupport);

        var (h, m) = Start(hard);
        Assert.False(m.Collective.InciteAllowedAt(HandWorldSeenAt(h, 40)));
        Assert.True(m.Collective.InciteAllowedAt(HandWorldSeenAt(h, 41)));

        var (hm, mm) = Start(AiLevels.For(AiLevel.Easy));
        Assert.True(mm.Collective.InciteAllowedAt(HandWorldSeenAt(hm, 10)));
    }
}
