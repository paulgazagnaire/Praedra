using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Economy;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

/// <summary>
/// SimpleAiParams.DeepSitePenalty (AI trainer 2026-11-30): the Hand builds new mines and refineries away from the enemy's reach, a site losing
/// the penalty for each lane it lies short of being more than DeepSiteHops lanes from the nearest enemy-held world (m1-galaxy-data Nearby).
/// </summary>
public class DeepSiteTests
{
    private readonly ITestOutputHelper _out;
    public DeepSiteTests(ITestOutputHelper output) => _out = output;

    // Lanes from a system to the nearest Collective-held one on the Nearby graph less one (a neighbour gives 0), up to cap (the test's own count, no fog).
    static int Depth(GameHost h, string system, int cap)
    {
        var g = h.Data.Galaxy;
        g.TryFindSystem(system, out int start);
        var seen = new HashSet<int> { start }; var ring = new List<int> { start };
        for (int d = 0; d < cap; d++)
        {
            var next = new List<int>();
            foreach (int i in ring)
                foreach (int n in g.NearOf(i))
                {
                    if (!seen.Add(n)) continue;
                    if (h.Fleets.OwnerOf(g.Systems[n].Name) == Side.Collective) return d;
                    next.Add(n);
                }
            ring = next;
        }
        return cap;
    }

    // ai tuning DeepSitePenalty D1: seed 1, MedA, Hard mirror to day 600, from the Hand's first construction yard: off, the best mine and
    // refinery sites lie near the Collective; with a big penalty they are as deep as the switch counts (DeepSiteHops)
    [Fact]
    public void D1_DeepSitesFirst()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });
        new AiMatch(h, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard)).RunTo(600);
        var eco = h.Economy;
        string from = eco.Objects.Where(o => o.Completed && o.Class == "Construction Yard" && eco.OwnerOf(o) == Side.Hand)
            .Select(o => o.System!).OrderBy(s => s, StringComparer.Ordinal).First();
        var p = new SimpleAiParams();
        foreach (var kind in new[] { FacilityKind.Mine, FacilityKind.Refinery })
        {
            string off = new SimpleAi(h, Side.Hand, p).PickSite(from, kind)!;
            string on = new SimpleAi(h, Side.Hand, p with { DeepSitePenalty = 1000 }).PickSite(from, kind)!;
            int dOff = Depth(h, off, p.DeepSiteHops), dOn = Depth(h, on, p.DeepSiteHops);
            _out.WriteLine($"{kind}: off {off} (depth {dOff}), on {on} (depth {dOn})");
            Assert.True(dOn > dOff, $"{kind}: on {on} depth {dOn}, off {off} depth {dOff}");
            Assert.Equal(p.DeepSiteHops, dOn); // a site as deep as the switch counts exists on this seed and is taken
        }
    }

    // ai tuning DeepSitePenalty D2: Hand only, off by default: the Collective's pick is the same with the switch on
    [Fact]
    public void D2_HandOnly()
    {
        Assert.Equal(0, new SimpleAiParams().DeepSitePenalty);
        Assert.Equal(4, new SimpleAiParams().DeepSiteHops);
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA });
        var eco = h.Economy;
        string from = eco.Objects.Where(o => o.Completed && o.Class == "Construction Yard" && eco.OwnerOf(o) == Side.Collective)
            .Select(o => o.System!).OrderBy(s => s, StringComparer.Ordinal).First();
        var p = new SimpleAiParams();
        Assert.Equal(new SimpleAi(h, Side.Collective, p).PickSite(from, FacilityKind.Mine),
                     new SimpleAi(h, Side.Collective, p with { DeepSitePenalty = 1000 }).PickSite(from, FacilityKind.Mine));
    }

    // ai tuning DeepSitePenalty D3: Medium 5, Hard 15, Easy off (AiLevels.MediumDeepSite, HardDeepSite; 384 Hard and 192 Medium games)
    [Fact]
    public void D3_Levels()
    {
        Assert.Equal(0, AiLevels.For(AiLevel.Easy).DeepSitePenalty);
        Assert.Equal(5, AiLevels.For(AiLevel.Medium).DeepSitePenalty);
        Assert.Equal(15, AiLevels.For(AiLevel.Hard).DeepSitePenalty);
    }
}
