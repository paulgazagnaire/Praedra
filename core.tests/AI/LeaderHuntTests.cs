using Praedra.Core.AI;
using Praedra.Core.Clock;
using Praedra.Core.Setup;
using Xunit;
using Xunit.Abstractions;

namespace Praedra.Core.Tests.AI;

// ai tuning LeaderHuntLooks (Rooster 2026-12-04; Paul 2026-12-04: the Collective "can still kidnap enemy leaders" late in the game). The Collective's
// spies look at the Hand's worlds near its own so their pictures feed its Abductions. Off (0, DEFAULT): no such look.
public class LeaderHuntTests
{
    private readonly ITestOutputHelper _out;
    public LeaderHuntTests(ITestOutputHelper output) => _out = output;

    private static (GameHost Host, AiMatch M) Run(int looks, int days)
    {
        var host = NewGame.Create(new NewGameOptions { Seed = 1, Preset = StartPreset.MedE });
        var m = new AiMatch(host, AiLevels.For(AiLevel.Hard), AiLevels.For(AiLevel.Hard) with { LeaderHuntLooks = looks });
        m.RunTo(days);
        return (host, m);
    }

    // L1: on, the worlds to look at are worlds not held by the Collective within LeaderHuntHops lanes of one it holds; off, there are none.
    [Fact]
    public void L1_TargetsAreNearbyEnemyWorldsOnlyWhenOn()
    {
        var (_, off) = Run(0, 200);
        Assert.Empty(off.Collective.LeaderHuntTargetsNow());
        var (h, on) = Run(6, 200);
        var list = on.Collective.LeaderHuntTargetsNow();
        _out.WriteLine(string.Join(", ", list.Select(x => x.System + (x.LastSeen ? "*" : ""))));
        Assert.NotEmpty(list);
        int reach = AiLevels.For(AiLevel.Hard).LeaderHuntHops;
        var held = h.Game.State.SystemOwners.Where(kv => kv.Value == Side.Collective).Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var (s, _) in list)
        {
            Assert.DoesNotContain(s, held);
            Assert.InRange(LanesFrom(h, held, s), 1, reach);
        }
        Assert.Equal(list.Count, list.Select(x => x.System).Distinct().Count());
    }

    // L2: on, the Collective sends more Espionage teams in its first 400 days than off (the hunt's looks come on top).
    [Fact]
    public void L2_TheHuntSendsSpies()
    {
        static int Looks(int looks)
        {
            var (h, m) = Run(looks, 3); int n = 0; // Submitted holds the day's orders only
            while (h.Game.Day < 400) { m.Step(); n += m.Collective.Submitted.Count(o => o.Kind == "MissionEspionage"); }
            return n;
        }
        int off = Looks(0), on = Looks(6);
        _out.WriteLine($"Espionage orders off {off}, on {on}");
        Assert.True(on > off, $"off {off}, on {on}");
    }

    // hops as the AI counts them (Galaxy.NearOf, from every world the side holds)
    private static int LanesFrom(GameHost h, HashSet<string> from, string to)
    {
        var g = h.Data.Galaxy; var dist = new int[g.Systems.Count]; Array.Fill(dist, int.MaxValue); var q = new Queue<int>();
        foreach (var s in from.OrderBy(x => x, StringComparer.Ordinal)) if (g.TryFindSystem(s, out int i)) { dist[i] = 0; q.Enqueue(i); }
        while (q.Count > 0) { int c = q.Dequeue(); foreach (var n in g.NearOf(c)) if (dist[n] == int.MaxValue) { dist[n] = dist[c] + 1; q.Enqueue(n); } }
        return g.TryFindSystem(to, out int t) ? dist[t] : int.MaxValue;
    }
}
