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

    // ai tuning DeepSitePenalty D1: seed 3, MedA, the opening map (no AI plays a day, so no AI tuning on either side can move the fixture;
    // Dev lead 2026-12-02, after Collective switches twice moved the old day-600 mirror), from the Hand's first construction yard: off, the
    // best mine and refinery sites lie near the Collective (Skopia, depth 3); with a big penalty they are as deep as the switch counts
    // (DeepSiteHops: Sigillum, depth 4)
    [Fact]
    public void D1_DeepSitesFirst()
    {
        var h = NewGame.Create(new NewGameOptions { Seed = 3, Preset = StartPreset.MedA });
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
        Assert.True(AiLevels.For(AiLevel.Hard).DeepSiteShelledFront); // QA-141, D4
        Assert.False(AiLevels.For(AiLevel.Medium).DeepSiteShelledFront);
    }

    // ai tuning DeepSiteShelledFront D4 (QA-141): seed 1, MedA, Hard mirror to day 600, a deep-economy Hand; the test notes a Collective
    // shelling today on each deepest mine site the Hand picks, until it picks one already shelled. Off, the deep penalty (1000 a lane here)
    // swamps the shelled one (10), so the Hand builds on a world shelled today; on, a shelled world counts as next to the enemy and the Hand
    // picks a world not shelled. Off by DEFAULT; on at Hard (D3).
    // The fixture game is played with LaneTolls off (Dev lead's m6/lane-tolls, 2026-12-03): tolls give the Hand more room, so the day-600 mirror
    // is another game, and in it (and at days 400 and 500, seeds 1 to 3, checked) the Hand's fogged picture lets it pick a mine site the truth
    // puts 1 or 2 lanes from the enemy, so the fixture's own depth check fails; the switch under test is not about tolls. With LaneTolls off
    // this is exactly the game the test was written on; every assertion below is unchanged.
    // The same for AmbushWaitMaxDays (Paul 2026-12-04: 90, was 30; m5-missions §Targets, Lying in wait): with 90 the day-600 mirror is another
    // game whose first pick fails the fixture's depth check (1 lane, not 4); the fixture keeps 30, the game the test was written on.
    [Fact]
    public void D4_AJustShelledWorldIsOnTheFront()
    {
        Assert.False(new SimpleAiParams().DeepSiteShelledFront);
        var loyalty = Praedra.Core.Tests.Setup.DealSettings.ClassicLoyalty;
        var h = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedA, Settings = loyalty with { LaneTolls = false, InfluenceZones = false, TroopShipChanges = false,
            FastEconomyBuildings = false, Missions = loyalty.Missions! with { AmbushWaitMaxDays = 30 } } }); // the seed was picked with leader loyalty on and before lane tolls, influence zones, the 90-day wait, the Bond changes (2026-12-18) and the faster economy buildings (2026-12-20)
        new AiMatch(h, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard)).RunTo(600);
        var eco = h.Economy;
        string from = eco.Objects.Where(o => o.Completed && o.Class == "Construction Yard" && eco.OwnerOf(o) == Side.Hand)
            .Select(o => o.System!).OrderBy(s => s, StringComparer.Ordinal).First();
        var p = AiLevels.For(AiLevel.Hard) with { DeepSitePenalty = 1000, DeepSiteShelledFront = false };
        Assert.True(p.ShelledSitePenalty > 0);
        string Pick(SimpleAiParams q) { var ai = new SimpleAi(h, Side.Hand, q); ai.PlanDay(); return ai.PickSite(from, FacilityKind.Mine)!; }
        int today = h.Game.Day;
        var shelled = new SortedSet<string>(StringComparer.Ordinal);
        for (string s = Pick(p); shelled.Add(s); s = Pick(p))
        {
            Assert.Equal(p.DeepSiteHops, Depth(h, s, p.DeepSiteHops));
            h.AiMemoryFor(Side.Hand, true).Notes.Add(new AiNote { Kind = AiNoteKind.Bombardment, System = s, Day = today, Floor = today, Bomber = Side.Collective });
        }
        string off = Pick(p), on = Pick(p with { DeepSiteShelledFront = true });
        _out.WriteLine($"shelled {string.Join(", ", shelled)}: off {off} (depth {Depth(h, off, p.DeepSiteHops)}), on {on} (depth {Depth(h, on, p.DeepSiteHops)})");
        Assert.Contains(off, shelled);
        Assert.DoesNotContain(on, shelled);
    }
}
