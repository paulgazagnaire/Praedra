using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A big ship passes over a stone that is much shorter than itself. rule: m7-space-battle §6.2 (order 150)</summary>
public class SpacePebbleTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Quiet = With(p => p with { Guns = false, Fog = false });

    /// <summary>One stone in the middle, so many metres long, and these ships.</summary>
    private static SB Stone(int long_, params SpaceStart[] ships)
        => Fight(Quiet, 1, Open with { RadiusMm = 100_000 * M, Rocks = ImmutableArray.Create(new SpaceShape(1, "small", ImmutableArray.Create(new Circle(0, 0, long_ * M / 2)))) }, ships);

    // m7-space-battle T514: a stone right in the way. Shorter than a fifth of the ship: straight over it, and the battle lets it. A longer one is flown round, and so is every stone by a small ship
    [Theory]
    [InlineData("Edict", 580, true)]
    [InlineData("Edict", 600, false)]
    [InlineData("Barricade", 310, true)]
    [InlineData("Barricade", 330, false)]
    [InlineData("Mandate", 170, true)]
    [InlineData("Mandate", 190, false)]
    [InlineData("Writ", 50, false)]
    public void OverAStoneMuchShorterThanItself(string name, int stone, bool over)
    {
        var b = Stone(stone, At(name, 0, -5000, 0), At(name is "Barricade" ? "Writ" : "Wasp", 0, 60_000, 180));
        b.Submit(SpaceOrder.Move(0, (0, 5000 * M)));
        long aside = 0, nearest = long.MaxValue;
        for (int k = 0; k < 3000 && !(k > 100 && b.Ships[0].Motion.Speed == 0); k++)
        {
            b.Step();
            aside = Math.Max(aside, Math.Abs(b.Ships[0].Motion.Xmm));
            nearest = Math.Min(nearest, SpaceMath.Length(b.Ships[0].Motion.Xmm, b.Ships[0].Motion.Ymm));
        }
        Assert.InRange(b.Ships[0].Motion.Ymm, 4900 * M, 5100 * M);
        if (over) Assert.True(aside < 100 * M && nearest < 100 * M, $"{aside / M} m aside");
        else Assert.True(nearest >= stone * M / 2 + b.Ships[0].Class.RockRoomMm, $"{nearest / M} m from its middle");
    }

    // m7-space-battle T515: it does not lie down over it: sent there it takes a place beside it, with the room it has beside every rock. In all places of the game too, wherever one clicks
    [Fact]
    public void ItDoesNotLieDownOverIt()
    {
        var b = Stone(400, At("Edict", 0, -5000, 0), At("Wasp", 0, 60_000, 180));
        b.Submit(SpaceOrder.Move(0, (0, 0)));
        for (int k = 0; k < 3000 && !(k > 100 && b.Ships[0].Motion.Speed == 0); k++) b.Step();
        Assert.True(SpaceMath.Length(b.Ships[0].Motion.Xmm, b.Ships[0].Motion.Ymm) >= 200 * M + b.Ships[0].Class.RockRoomMm);

        foreach (var ground in SpaceGround.All(Design))
        {
            var scene = SpaceScene.Of(ground, SpaceFleet.Of("Edict"), SpaceFleet.Of("Barricade"), 0, 0, Quiet);
            var planner = new Planner(scene, Quiet.Params);
            foreach (var s in SB.Create(scene, Quiet, 1, false, true).Ships)
                foreach (var stone in scene.Rocks)
                {
                    var (x, y) = planner.Reachable(s.Class, stone.Middle, s.Motion);
                    foreach (var c in scene.RockCircles) Assert.True(SpaceMath.Length(x - c.X, y - c.Y) >= c.R + s.Class.RockRoomMm, $"{ground.Id}: {s.Class.Name} at stone {stone.Id}");
                }
        }
    }

    // m7-space-battle T516: a stone between two ships stops their shells and hides them as ever. A ship that is above it looks and shoots over it, and is seen and hit there
    [Fact]
    public void AboveAStoneOneSeesAndIsSeen()
    {
        (int Seen, int Open) From(int edict)
        {
            var b = Stone(500, At("Edict", 0, edict, 90), At("Rake", 0, 1900, 90));
            var sight = new Sight(b.Scene, Quiet.Params);
            var (giant, rake) = (b.Ships[0], b.Ships[1]);
            int seen = 0, open = 0;
            foreach (var (eye, at) in new[] { (giant, rake), (rake, giant) })
            {
                var (from, to) = (eye.Motion, at.Motion);
                var looks = sight.From(eye.Class, from.Xmm, from.Ymm);
                if (edict == 0 ? sight.Sees(looks, at.Class, to) : sight.Sees(looks, to.Xmm, to.Ymm)) seen++; // behind the stone its middle: the ends of a giant stick out
                if (b.Scene.Open(from, eye.Class, to, at.Class)) open++;
            }
            return (seen, open);
        }
        Assert.Equal((0, 0), From(-1900));
        Assert.Equal((2, 2), From(0));
    }
}
