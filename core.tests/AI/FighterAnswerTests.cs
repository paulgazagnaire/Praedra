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
    // battle; on (for both AIs: the Hand's never reads it), trial battles against the sighted line and a fighter the formula never picks
    // (Fangs on main 357b2bf, Swifts since Nine's new skills on #633: the pick between two interceptors of the same price and hull tips on the
    // game's dice, so the test checks what the switch promises, not which fighter wins; Rooster 2026-12-18).
    [Fact]
    public void FA0_OnAtHardOnly()
    {
        Assert.True(AiLevels.For(AiLevel.Hard).FighterAnswer);
        Assert.False(AiLevels.For(AiLevel.Medium).FighterAnswer);
    }

    [Fact]
    public void FA1_TheCollectiveAnswersTheLineItHasSeen()
    {
        var hard = AiLevels.For(AiLevel.Hard);
        HashSet<string> Classes(bool on, out int battles)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 5013, Preset = StartPreset.MedE });
            var m = new AiMatch(host, hard with { FighterAnswer = on }, hard with { FighterAnswer = on });
            m.RunTo(700);
            battles = m.Collective.TrialBattles;
            var fighters = host.Economy.Objects.Where(o => o.Category == ObjectCategory.Fighter && host.Economy.OwnerOf(o) == Side.Collective).ToList();
            _out.WriteLine($"on {on}: trial battles {battles}, Collective fighters " + string.Join(" ", fighters.GroupBy(o => o.Class).Select(g => g.Key + ":" + g.Count())));
            return fighters.Select(o => o.Class).ToHashSet(StringComparer.Ordinal);
        }
        var off = Classes(false, out int offBattles);
        Assert.Equal(0, offBattles);
        var on = Classes(true, out int onBattles);
        Assert.True(onBattles > 0);
        Assert.True(on.Except(off).Any(), "on: the Collective flies a fighter the formula never picks");
    }
}
