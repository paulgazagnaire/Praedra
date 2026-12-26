using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>All 29 classes in the free-flight battle, each by itself and all of them in one. Order: 74-every-ship §A.</summary>
public class SpaceClassTests
{
    private const int StandsTicks = 600; // a ship that wants to go somewhere never lies still for a minute

    /// <summary>Every class but the harvester, which never enters a battle.</summary>
    public static IEnumerable<object[]> Classes => SpaceData.Default.Names.Select(n => new object[] { n });
    private static readonly SpaceScene Every = Scene("every-class");

    // 74-every-ship A2, A5
    [Fact]
    public void EveryClassIsInTheBigScene()
    {
        var ships = SpaceData.Default.Names.Where(n => SpaceData.Default[n].Fighter == null).ToList(); // squadrons have a scene of their own, `wings`
        Assert.Equal(29, ships.Count);
        Assert.Equal(ships.Order(StringComparer.Ordinal), Every.Ships.Select(s => s.Class).Order(StringComparer.Ordinal));
        Assert.Equal(11_000 * M, Every.RadiusMm);
        Assert.All(Every.Ships, s => Assert.Equal(s.Y > 0 ? 1 : 0, SpaceData.Default[s.Class].Side)); // the Hand below, the Collective above
    }

    // m7-space-battle T272: an Edict has 7,500 points of hull in this battle (Paul, order 163) and 5,000 in the campaign's older ones; every other ship has the same in both
    [Fact]
    public void OnlyTheEdictHasAHullOfItsOwn()
    {
        var older = NewBattleData.Default.Classes;
        Assert.Equal((7_500_000, 5_000), (SpaceData.Default["Edict"].HullMilli, older["Edict"].Hull));
        Assert.All(SpaceData.Default.Classes.Where(c => c.Name != "Edict"), c => Assert.Equal((older[c.Name].Hull * 1000L, false), (c.HullMilli, c.OwnHull)));
    }

    // 74-every-ship A5: every class gets round and to a place behind it, the Edict too in a field of 22 km. m7-space-battle §7.7
    [Theory, MemberData(nameof(Classes))]
    public void EveryClassTurnsAndArrives(string name)
    {
        var b = SB.Create(Every with { Ships = ImmutableArray.Create(new SpaceStart(name, 0, -9000 * M, 0)) }, Harmless, 1);
        var to = (X: -8000 * M, Y: -4500 * M);
        b.Submit(SpaceOrder.Move(0, to));
        var s = b.Ships[0];
        do
        {
            b.Step();
            Assert.False(InRock(b, s), $"{name} in a rock at {b.Tick}");
            Assert.True(b.Tick < 6000, $"{name} is still under way after ten minutes");
        }
        while (s.CurrentPlan != null || s.Motion.Speed > 0);
        Assert.InRange(SpaceMath.Length(s.Motion.Xmm - to.X, s.Motion.Ymm - to.Y), 0, 130 * M);
    }

    // 74-every-ship A5: in ten minutes of a battle with every class once nobody lies still for a minute while it wants to go somewhere, and nobody flies through a rock.
    // Swinging the nose is not lying still: a quarter turn takes an Edict a minute (25-ship-specs), and between rocks it has no room to glide on meanwhile. But never longer than half a turn and that minute.
    [Fact, Trait("Category", "Play")]
    public void ABattleWithEveryClass()
    {
        var b = SB.Create(Every, SpaceData.Default, 1);
        var leaders = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        int[] still = new int[b.Ships.Count], stood = new int[b.Ships.Count];
        while (b.Result == null && b.Tick < 6000)
        {
            b.Step();
            foreach (var s in b.Ships)
            {
                bool stands = !s.Gone && !s.EnginesOut && s.CurrentOrder is { Kind: not SpaceOrderKind.Stop } && s.Motion.Speed * 20 < Flight.TopSpeed(s.Class, s.EngineHits);
                bool swings = Math.Abs(s.Motion.W) * 4L >= s.Class.SwingRate;
                still[s.Id] = stands && !swings ? still[s.Id] + 1 : 0;
                stood[s.Id] = stands ? stood[s.Id] + 1 : 0;
                Assert.True(still[s.Id] < StandsTicks, $"{s.Class.Name} has not moved for a minute at {b.Tick}");
                Assert.True(stood[s.Id] < 2 * s.Class.QuarterTicks + StandsTicks, $"{s.Class.Name} has turned on the spot for {stood[s.Id]} ticks at {b.Tick}");
                Assert.False(!s.Gone && InRock(b, s), $"{s.Class.Name} in a rock at {b.Tick}");
            }
            for (int side = 0; side < 2; side++) foreach (var order in leaders[side].Think(b.View(side))) b.Submit(order);
        }
    }

    // m7-space-battle §6.2 (order 150): a ship passes over a stone shorter than a fifth of itself. Written out here and not asked of the game: these three ships, and the twelve pebbles of this field (204 to 316 m; the Ark is too short for the longest one). Everybody else flies round every rock.
    private static long PebbleM(SpaceShip s) => s.Class.Name switch { "Edict" or "Barricade" => 316, "Ark" => 284, _ => 0 };
    private static bool InRock(SB b, SpaceShip s) => b.Scene.Rocks.Where(r => r.LengthMm / M > PebbleM(s)).SelectMany(r => r.Circles).Any(r => SpaceMath.Length(s.Motion.Xmm - r.X, s.Motion.Ymm - r.Y) < r.R + s.Class.RockRoomMm);
}
