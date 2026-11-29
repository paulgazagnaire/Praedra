using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// SimpleAiParams.CharterShields (AI trainer 2026-11-29): the Hand's Fortify wants more shield generators on Charter than on its other key
/// worlds (m3-bombardment §2: each one absorbs its strength from a bombarding pile's power).
/// </summary>
public class CharterShieldsTests
{
    static string Charter => Praedra.Core.Control.ControlModule.CapitalSystem;

    // ai tuning CharterShields C1: seed 1, MedA. With CharterShields 4 the Hand wants 4 shields on Charter and FortifyShields (2) elsewhere; the
    // Collective and a default Hand want FortifyShields on Charter too
    [Fact]
    public void C1_OnlyTheHandsCharterWantsMore()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });
        var on = new SimpleAiParams { CharterShields = 4 };
        string other = h.Data.Galaxy.Systems.Select(s => s.Name).Where(s => s != Charter).OrderBy(s => s, StringComparer.Ordinal).First();
        Assert.Equal(4, new SimpleAi(h, Side.Hand, on).ShieldsWanted(Charter));
        Assert.Equal(2, new SimpleAi(h, Side.Hand, on).ShieldsWanted(other));
        Assert.Equal(2, new SimpleAi(h, Side.Collective, on).ShieldsWanted(Charter));
        Assert.Equal(2, new SimpleAi(h, Side.Hand, new SimpleAiParams()).ShieldsWanted(Charter));
    }

    // ai tuning CharterShields C2: AiLevels sets 4 at Hard only
    [Fact]
    public void C2_HardWallsCharter()
    {
        Assert.Equal(0, new SimpleAiParams().CharterShields);
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).CharterShields);
        Assert.Equal(0, AiLevels.For(AiLevel.Medium).CharterShields);
        Assert.Equal(4, AiLevels.For(AiLevel.Hard).CharterShields);
    }
}
