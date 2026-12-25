using System.Collections.Concurrent; using System.Linq; using System.Threading.Tasks; using Praedra.Core.SpaceBattle; using Xunit; using Xunit.Abstractions;
namespace Praedra.Core.Tests.SpaceBattle;
public class ProbeLong(ITestOutputHelper output)
{
    [Fact] public void Once()
    {
        var scene = SpaceFirstFightTests.ProbeScene(); var said = new ConcurrentBag<string>(); string hand = System.Environment.GetEnvironmentVariable("HAND") ?? "once";
        Parallel.For(1, 301, k => {
            var still = new int[scene.Ships.Length]; ISpaceCommander? led = hand == "script" ? new SimpleEnemy(0) : new OncePlayer();
            FirstFight.Play(scene.Start((ulong)k, SpaceFirstFightTests.ProbeReal), SpaceFirstFightTests.ProbeReal, (ulong)k, led, b => { foreach (var s in b.Ships) {
                bool lies = !s.Gone && s.EngineHits == 0 && s.M.Speed * 20 < s.Class.TopSpeed && b.Tick > 50 && (s.CurrentOrder != null && s.JumpAt < 0 || FirstFight.Idle(b, s));
                int was = still[s.Id], n = still[s.Id] = lies ? was + 1 : 0; if (n is 60 or 150 or 250) said.Add($"{k:000} t{b.Tick:0000} n{n} {s.Class.Name}{s.Id} side{s.Side} at {s.M.Xmm/1000},{s.M.Ymm/1000} head {s.M.H} spd {s.M.Speed} waitsfor {s.WaitsFor} waiting {s.Waiting} waits {s.Waits != null} plan {s.Plan != null} search {s.Search != null} noway {s.NoWaySince} shut {s.ShutBy} order {s.CurrentOrder?.Kind} {s.CurrentOrder?.Target} | " + string.Join("; ", b.Ships.Where(x => !x.Gone && x.Id != s.Id).Select(x => $"{x.Class.Name}{x.Id} {x.M.Xmm/1000},{x.M.Ymm/1000} v{x.M.Speed}")));
                if (n == 0 && was > 100) said.Add($"{k:000} t{b.Tick:0000} END after {was} {s.Class.Name}{s.Id}"); } }); });
        foreach (var l in said.OrderBy(x => x)) output.WriteLine(l);
    }
}
