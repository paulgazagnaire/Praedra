using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// ai tuning FighterAnswer (Paul 2026-12-11: the Collective answers the Hand's fighter mix). The Collective picked one fighter by the strength
/// formula whatever the Hand flew (mostly Breakers). With the switch it picks the fighter for its own carriers by trial New battles against the
/// Hand line it has sighted (fog only).
/// </summary>
public class FighterAnswerTests
{
    private readonly ITestOutputHelper _out;
    public FighterAnswerTests(ITestOutputHelper output) => _out = output;

    // FA1: seed 5013 MedE, Hard mirror, day 700 (the Hand flies Threshers and Gleaners): off, the formula's fighter only (Oxen), no trial
    // battle; on (for both AIs: the Hand's never reads it), trial battles against the sighted line and Fangs in the Collective's bays.
    [Fact]
    public void FA0_OnAtMediumAndHard()
    {
        Assert.True(AiLevels.For(AiLevel.Hard).FighterAnswer);
        Assert.True(AiLevels.For(AiLevel.Medium).FighterAnswer); // Paul 2026-12-11 card "Medium too"
        Assert.False(AiLevels.For(AiLevel.Easy).FighterAnswer);
    }

    [Fact]
    public void FA1_TheCollectiveAnswersTheLineItHasSeen()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        int Fangs(bool on, out int battles)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 5013, Preset = StartPreset.MedE });
            var m = new AiMatch(host, hard with { FighterAnswer = on }, hard with { FighterAnswer = on });
            m.RunTo(700);
            battles = m.Collective.TrialBattles;
            var fighters = host.Economy.Objects.Where(o => o.Category == ObjectCategory.Fighter && host.Economy.OwnerOf(o) == Side.Collective).ToList();
            _out.WriteLine($"on {on}: trial battles {battles}, Collective fighters " + string.Join(" ", fighters.GroupBy(o => o.Class).Select(g => g.Key + ":" + g.Count())));
            return fighters.Count(o => o.Class == "Fang");
        }
        Assert.Equal(0, Fangs(false, out int offBattles));
        Assert.Equal(0, offBattles);
        Assert.True(Fangs(true, out int onBattles) > 0);
        Assert.True(onBattles > 0);
    }
}
