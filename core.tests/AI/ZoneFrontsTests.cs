using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// ai tuning FrontAreaRadius (Rooster 2026-12-04; Paul 2026-12-04, influence zones replace sectors, answer 8B: a sector's walk becomes the area
// within 60 map units). With InfluenceZones on, the Collective's fronts are areas around an anchor world; off, sectors as before.
public class ZoneFrontsTests
{
    private readonly ITestOutputHelper _out;
    public ZoneFrontsTests(ITestOutputHelper output) => _out = output;

    private static (GameHost Host, AiMatch M) Start(bool zones, SimpleAiParams collective)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE, Settings = new GameSettings { InfluenceZones = zones } });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), collective);
        m.RunTo(3);
        return (host, m);
    }

    // F1: zones on, every pick is an area key ("@" and a Collective-reachable Hand world); zones off, every pick is a sector name.
    [Fact]
    public void F1_ZonesOnPickAreasOffPickSectors()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { CampaignChoices = 6 };
        foreach (bool zones in new[] { false, true })
        {
            var (h, m) = Start(zones, hard);
            var picks = new SortedSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 60; i++) if (m.Collective.PickCampaignSector(null, Array.Empty<string>()) is { } s) picks.Add(s);
            _out.WriteLine($"zones {zones}: {string.Join(", ", picks)}");
            Assert.NotEmpty(picks);
            var g = h.Data.Galaxy;
            foreach (var p in picks)
            {
                if (zones)
                {
                    Assert.StartsWith("@", p);
                    Assert.True(g.TryFindSystem(p[1..], out _), p);
                    Assert.Equal(Side.Hand, h.Fleets.OwnerOf(p[1..]));
                }
                else Assert.Contains(g.Systems, x => x.Sector == p);
            }
        }
    }

    // F2: the areas drawn among are different places: no two picks of one draw list lie within FrontAreaRadius of each other, and a pick never
    // lands in the area of the front given as previous (when another is there).
    [Fact]
    public void F2_AreaPicksAreApartAndAvoidThePreviousFront()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { CampaignChoices = 6 };
        var (h, m) = Start(true, hard);
        var g = h.Data.Galaxy;
        var picks = new SortedSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 80; i++) if (m.Collective.PickCampaignSector(null, Array.Empty<string>()) is { } s) picks.Add(s);
        Assert.True(picks.Count >= 2, string.Join(", ", picks));
        bool Within(string a, string b)
        {
            g.TryFindSystem(a[1..], out int i); g.TryFindSystem(b[1..], out int j);
            long dx = g.Systems[i].MapX - g.Systems[j].MapX, dy = g.Systems[i].MapY - g.Systems[j].MapY;
            return dx * dx + dy * dy <= (long)hard.FrontAreaRadius * hard.FrontAreaRadius;
        }
        var list = picks.ToList();
        for (int a = 0; a < list.Count; a++) for (int b = a + 1; b < list.Count; b++) Assert.False(Within(list[a], list[b]), $"{list[a]} and {list[b]}");
        string previous = list[0];
        for (int i = 0; i < 40; i++)
            if (m.Collective.PickCampaignSector(previous, Array.Empty<string>()) is { } s) Assert.False(Within(s, previous), $"{s} is in the area of {previous}");
    }

    // F3: a running front in an area is reported as "around" its anchor, and its key is an area key.
    [Fact]
    public void F3_RunningFrontsAreAreas()
    {
        var (h, m) = Start(true, AiLevels.For(AiLevel.Hard));
        m.RunTo(200);
        var fronts = m.Collective.FrontsNow;
        _out.WriteLine(string.Join("; ", fronts.Select(f => $"{f.Sector} {f.Plan}")));
        Assert.NotEmpty(fronts);
        Assert.All(fronts, f => Assert.StartsWith("@", f.Sector));
    }

    // F4 (Ponytail #513): when every enemy world in reach lies in the previous front's area, the pick stays there (as a sector front keeps its
    // only sector) instead of leaving the Collective with no front. Here every Hand world outside one area is handed to the Collective.
    [Fact]
    public void F4_TheLastPocketKeepsItsFront()
    {
        var hard = AiLevels.For(AiLevel.Hard) with { CampaignChoices = 6, UseFog = false };
        var (h, m) = Start(true, hard);
        var g = h.Data.Galaxy;
        string? first = m.Collective.PickCampaignSector(null, Array.Empty<string>());
        Assert.NotNull(first);
        g.TryFindSystem(first![1..], out int a);
        long r2 = (long)hard.FrontAreaRadius * hard.FrontAreaRadius;
        bool Inside(Praedra.Core.Map.StarSystem s) { long dx = s.MapX - g.Systems[a].MapX, dy = s.MapY - g.Systems[a].MapY; return dx * dx + dy * dy <= r2; }
        foreach (var s in g.Systems.Where(s => h.Fleets.OwnerOf(s.Name) == Side.Hand && !Inside(s)).ToList()) h.Fleets.SetOwner(s.Name, Side.Collective);
        Assert.Contains(g.Systems, s => h.Fleets.OwnerOf(s.Name) == Side.Hand); // the pocket
        m.Collective.PlanDay(); // a new day pass: the caches see the new owners
        string? again = m.Collective.PickCampaignSector(first, Array.Empty<string>());
        _out.WriteLine($"first {first}, with only its pocket left: {again ?? "none"}");
        Assert.NotNull(again);
        g.TryFindSystem(again![1..], out int b);
        Assert.True(Inside(g.Systems[b]));
    }
}
