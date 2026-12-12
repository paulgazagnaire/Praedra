using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>Read-only helpers the battle screen draws from (fog shading, facing help). rule: m7-battle-tactical §18.2</summary>
public class TacticalScreenViewTests
{
    private static TB Fix(string[] coll, string[] hand, int debris = 0, ulong fieldSeed = 1)
    {
        static SideSetup S(params string[] ships) => new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, Commander.None);
        return TB.Create(new TacticalSetup
        {
            Collective = S(coll), Hand = S(hand), Diameter = 30, DebrisPercent = debris, BattleSeed = 1, FieldSeed = fieldSeed,
        }, null, new TacticalParams { ClosingField = false });
    }

    // m7-battle-tactical SV1: the sight tiles are exactly what an ordinary (not hiding) enemy would be seen on
    [Fact]
    public void SV1_SightTilesMatchTheEnginesSightTest()
    {
        var b = Fix(new[] { "Rake" }, new[] { "Mandate", "Warrant" }, debris: 8, fieldSeed: 3);
        b.Begin();
        var tiles = b.SightTiles(Side.Hand).ToHashSet();
        var own = b.View(Side.Hand).Own;
        Assert.NotEmpty(tiles);
        foreach (var t in b.Field.Tiles)
        {
            bool expect = own.Any(u => (Math.Abs(t.X - u.Anchor.X) <= 1 && Math.Abs(t.Y - u.Anchor.Y) <= 1)
                || (Field.Within(u.Anchor, t, u.Sight) && b.Field.Clear(u.Anchor, t)));
            Assert.Equal(expect, tiles.Contains(t));
        }
        // a line through debris is not seen: with 8% debris at least one tile in radius is hidden behind it
        var m = own[0];
        Assert.Contains(b.Field.Tiles, t => Field.Within(m.Anchor, t, m.Sight) && !tiles.Contains(t));
    }

    // m7-battle-tactical SV2: firepower per side = guns x shot damage / reload of the working guns, by side
    [Fact]
    public void SV2_FirepowerPerSideFromTheData()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate" });
        var ark = b.View(Side.Collective).Own.Single();
        Assert.NotNull(ark.FirepowerMilli);
        // weapons.csv: Ark fore = heavy 6 x 40 / 20 s + ion 4 x 20 / 10 s = 20/s; port = heavy 12 x 40 / 20 + ion 6 x 20 / 10 = 36/s
        Assert.Equal(20_000, ark.FirepowerMilli![(int)Arc.Fore]);
        Assert.Equal(20_000, ark.FirepowerMilli[(int)Arc.Aft]);
        Assert.Equal(36_000, ark.FirepowerMilli[(int)Arc.Port]);
        Assert.Equal(36_000, ark.FirepowerMilli[(int)Arc.Starboard]);
        // seen enemies carry no firepower (own units only)
        Assert.Null(b.View(Side.Hand).Enemies.FirstOrDefault()?.FirepowerMilli);
    }

    // m7-battle-tactical SV3: the move preview gives the same tiles the order then sets (group offsets, blocked and taken tiles)
    [Fact]
    public void SV3_MovePreviewEqualsTheOrdersWaypoints()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = Fix(new[] { "Rake" }, new[] { "Mandate", "Warrant", "Writ", "Decree" }, debris: 10, fieldSeed: seed);
            b.Begin();
            var own = b.View(Side.Hand).Own.Select(u => u.Id).ToList();
            // a destination near the middle, then each neighbour of it, so some members land on debris or on each other
            foreach (var dest in new[] { new Tile(0, 0), new Tile(1, 0), new Tile(0, -2), new Tile(-3, 1) })
            {
                if (!b.Field.In(dest) || b.View(Side.Hand).KnownDebris.Contains(dest)) continue;
                var preview = b.PreviewMove(Side.Hand, own, dest);
                b.Submit(Side.Hand, new MoveOrder(own, new[] { dest }));
                b.Step();
                var after = b.View(Side.Hand).Own.ToDictionary(u => u.Id);
                foreach (var (id, t) in preview) Assert.Equal(t, after[id].Waypoints![^1]);
            }
        }
    }
}
