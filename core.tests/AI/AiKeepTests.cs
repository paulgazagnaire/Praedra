using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// QA-144 (round r310): a save keeps each kind of AI note only as long as AiKeepDays says (rule: m1-clock-and-orders §DEFAULT, events are not
/// saved; QA-1), so every look-back the AI reads must fit inside its kind's keep, or a loaded game reads fewer notes and plays differently
/// (Reader seed 8103, Hard, MedE, saved on day 600, split on day 617: ReadTellsDays 90 and GuardRaidedDays 360 against a 60-day keep).
/// </summary>
public class AiKeepTests
{
    private readonly ITestOutputHelper _out;
    public AiKeepTests(ITestOutputHelper output) => _out = output;

    // QA-144 K1: every level and sparring bot plays 400 days on both sides of a mirror with the look-backs recorded; each one fits its kind's keep.
    [Trait("Category", "Play")]
    [Fact]
    public void K1_EveryLookBackFitsInsideItsKindsKeep()
    {
        var setups = new List<(string Name, SimpleAiParams P)>();
        foreach (var level in new[] { AiLevel.Easy, AiLevel.Medium, AiLevel.Hard }) setups.Add((level.ToString(), AiLevels.For(level)));
        foreach (var bot in SparringBots.Names) setups.Add((bot + " Hard", SparringBots.For(bot, AiLevel.Hard)!));
        foreach (var (name, p) in setups)
        {
            var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
            var m = new AiMatch(host, p, p);
            m.Hand.WindowsRead = new(); m.Collective.WindowsRead = new();
            m.RunTo(400);
            foreach (var (side, ai) in new[] { (Side.Hand, m.Hand), (Side.Collective, m.Collective) })
            {
                var keep = host.AiMemoryFor(side, p.UseFog).Keep;
                foreach (var (kind, days) in ai.WindowsRead!.OrderBy(kv => kv.Key))
                {
                    _out.WriteLine($"{name} {side} {kind}: reads {days}, keeps {keep.For(kind)}");
                    Assert.True(days <= keep.For(kind), $"{name} {side}: {kind} read back {days} days, kept {keep.For(kind)}");
                }
            }
        }
    }
}
