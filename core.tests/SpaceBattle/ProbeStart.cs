using System.IO; using System.Linq; using Praedra.Core.SpaceBattle; using Xunit; using Xunit.Abstractions; using SB = Praedra.Core.SpaceBattle.SpaceBattle;
namespace Praedra.Core.Tests.SpaceBattle;
public class ProbeStart(ITestOutputHelper output)
{
    [Fact] public void Five()
    {
        var real = SpaceFirstFightTests.ProbeReal; var scene = SpaceFirstFightTests.ProbeNamed("five-wasps");
        foreach (bool far in new[] { false, true })
        {
            var b = SB.Create(scene, real, 5, false, true); var foe = RaidEnemy.Leads(scene); ISpaceCommander hand = new SimpleEnemy(0);
            for (int t = 0; t < 60; t++)
            {
                if (t == 0 && far) foreach (var s in b.Ships) if (s.Side == 0 && s.Class.Small) s.M.X = 2_500_000_000 - s.M.X;
                b.Step(); foreach (var o in hand.Think(b.View(0))) { output.WriteLine($"  {far} t{b.Tick} order {o}"); b.Submit(o); } foreach (var o in foe.Think(b.View(1))) b.Submit(o);
                if (t % 3 == 0 || t < 16) foreach (var s in b.Ships.Where(x => x.Side == 0)) output.WriteLine($"{far} t{b.Tick:00} {s.Class.Name} {s.M.Xmm/1000},{s.M.Ymm/1000} v{s.M.Speed} plan {(s.Plan == null ? "-" : $"{s.Plan.Kind} {s.Plan.Frames?.Length}")} search {s.Search != null} waitsfor {s.WaitsFor} waits {s.Waits != null} noway {s.NoWaySince}");
            }
        }
    }
}
