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

    // m7-battle-tactical SV1: an enemy (not hiding) is shown to a side exactly when one of its tiles is among that side's sight tiles. Checked
    // against the engine's own sighting (the side view's enemy list) while two ships close on each other across debris, not against a copy of
    // the formula
    // (the Edict covers 3 tiles and sees from each of them: the shading must follow its whole footprint, QA-151)
    [Theory]
    [InlineData("Mandate")]
    [InlineData("Edict")]
    public void SV1_SightTilesAgreeWithTheEnginesSighting(string viewer)
    {
        int seenTicks = 0, unseenTicks = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var b = Fix(new[] { "Rake" }, new[] { viewer }, debris: 8, fieldSeed: seed);
            b.Begin();
            int hand = b.View(Side.Hand).Own.Single().Id, coll = b.View(Side.Collective).Own.Single().Id;
            b.Submit(Side.Hand, new SetBehaviourOrder(new[] { hand }, Behaviour.Aggressive));
            b.Submit(Side.Collective, new SetBehaviourOrder(new[] { coll }, Behaviour.Aggressive));
            var centre = b.Field.Tiles.Where(t => b.Field.Open(t)).OrderBy(t => Field.Dist2(t, new Tile(0, 0))).First();
            b.Submit(Side.Hand, new MoveOrder(new[] { hand }, new[] { centre }));
            b.Submit(Side.Collective, new MoveOrder(new[] { coll }, new[] { centre }));
            for (int i = 0; i < 1500 && b.Phase == Phase.Running; i++)
            {
                b.Step();
                if (i % 5 != 0) continue;
                var enemy = b.ObserverView().Own.FirstOrDefault(u => u.Id == coll);
                if (enemy == null) break;
                bool shown = b.View(Side.Hand).Enemies.Any(u => u.Id == coll);
                var sight = b.SightTiles(Side.Hand).ToHashSet();
                Assert.Equal(shown, enemy.Tiles.Any(sight.Contains));
                if (shown) seenTicks++; else unseenTicks++;
            }
        }
        // the check covered both cases
        Assert.True(seenTicks > 0 && unseenTicks > 0, $"seen {seenTicks}, unseen {unseenTicks}");
    }

    // m7-battle-tactical SV2: firepower per side = guns x shot damage / reload of the working guns, by side
    [Fact]
    public void SV2_FirepowerPerSideFromTheData()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate" });
        var ark = b.View(Side.Collective).Own.Single();
        Assert.NotNull(ark.FirepowerMilli);
        // weapons.csv: Ark fore = heavy 6 x 40 / 20 s + ion 4 x 20 / 10 s = 20/s; port = heavy 12 x 40 / 20 + ion 6 x 20 / 10 = 36/s; then the
        // played-battle scale (TacticalDamagePercent, §10.8)
        int pct = new TacticalParams().TacticalDamagePercent;
        Assert.Equal(20_000 * pct / 100, ark.FirepowerMilli![(int)Arc.Fore]);
        Assert.Equal(20_000 * pct / 100, ark.FirepowerMilli[(int)Arc.Aft]);
        Assert.Equal(36_000 * pct / 100, ark.FirepowerMilli[(int)Arc.Port]);
        Assert.Equal(36_000 * pct / 100, ark.FirepowerMilli[(int)Arc.Starboard]);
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

    // m7-battle-tactical SV4: the move preview gives squadrons the tiles the order then sets (shape kept, stacked, room overflow in id order,
    // each member's end counting for the next), and leaves the battle as it was
    [Fact]
    public void SV4_MovePreviewOfSquadronsEqualsTheOrdersWaypoints()
    {
        var b = TB.Create(new TacticalSetup
        {
            Collective = new(new[] { new FleetSetup(new[] { new ShipSetup("Rake") }, 40) }, Commander.None),
            Hand = new(new[] { new FleetSetup(new[] { new ShipSetup("Mandate", Squadrons: new[] { "Sickle", "Sickle", "Sickle", "Gleaner", "Gleaner", "Thresher" }),
                new ShipSetup("Decree", Squadrons: new[] { "Sickle", "Gleaner" }), new ShipSetup("Warrant") }, 40) }, Commander.None),
            Diameter = 30, DebrisPercent = 10, BattleSeed = 1, FieldSeed = 2,
        }, null, new TacticalParams { ClosingField = false });
        b.Begin();
        foreach (var c in b.View(Side.Hand).Own.Where(u => u.DockedSquadrons is { Count: > 0 })) b.Submit(Side.Hand, new LaunchOrder(c.Id));
        for (int i = 0; i < 80; i++) b.Step();
        var squads = b.View(Side.Hand).Own.Where(u => u.IsSquadron && !u.Docked).Select(u => u.Id).ToList();
        Assert.Equal(8, squads.Count);
        var ships = b.View(Side.Hand).Own.Where(u => !u.IsSquadron).ToList();
        var all = squads.Concat(ships.Select(u => u.Id)).ToList();
        int checkedMoves = 0;
        // to an empty tile, onto a ship's tile (room 4, the rest overflow), and squadrons with ships in one order
        foreach (var (ids, dest) in new[] { (squads, new Tile(0, 0)), (squads, ships[1].Anchor), (all, new Tile(2, -1)), (squads.Take(3).ToList(), ships[0].Anchor) })
        {
            if (!b.Field.In(dest) || b.View(Side.Hand).KnownDebris.Contains(dest)) continue;
            ulong before = b.StateHash();
            var preview = b.PreviewMove(Side.Hand, ids, dest);
            Assert.Equal(before, b.StateHash());
            b.Submit(Side.Hand, new MoveOrder(ids, new[] { dest }));
            b.Step();
            var after = b.View(Side.Hand).Own.ToDictionary(u => u.Id);
            foreach (var (id, t) in preview) Assert.Equal(t, after[id].Waypoints![^1]);
            checkedMoves++;
            for (int i = 0; i < 20; i++) b.Step();
        }
        Assert.True(checkedMoves >= 3);
    }

    // m7-battle-tactical SV5: the row the screen shows as closing next (ClosingTiles at ClosedRows + 1) is the row that then closes: its tiles
    // are closed after the RowClosed event, and an attacker's ship anchored on it is pushed out
    [Fact]
    public void SV5_NextClosingRowIsTheRowThatCloses()
    {
        var b = TB.Create(new TacticalSetup
        {
            Collective = new(new[] { new FleetSetup(new[] { new ShipSetup("Rake") }, 40) }, Commander.None),
            Hand = new(new[] { new FleetSetup(new[] { new ShipSetup("Warrant"), new ShipSetup("Writ") }, 40) }, Commander.None),
            Owner = Side.Collective, Diameter = 24, DebrisPercent = 0, BattleSeed = 1, FieldSeed = 1,
        }, null, new TacticalParams());
        b.Begin();
        Assert.Empty(b.ClosingTiles(Side.Collective, 1)); // the defender's edge never closes
        // the attacker's ships go and park well inside their half (hexes: the first closed rows take the whole deployment zone, so ships left
        // there are pushed out by the first closing and the battle ends after one; parked deeper, at least two closings pass before they go)
        var hand = b.View(Side.Hand).Own.Select(u => u.Id).OrderBy(id => id).ToList();
        b.Submit(Side.Hand, new SetBehaviourOrder(hand, Behaviour.Passive));
        b.Submit(Side.Hand, new MoveOrder(new[] { hand[0] }, new[] { new Tile(0, -4) }));
        b.Submit(Side.Hand, new MoveOrder(new[] { hand[1] }, new[] { new Tile(2, -5) }));
        int rowsSeen = 0, pushed = 0;
        for (int i = 0; i < 6000 && b.Phase == Phase.Running && (rowsSeen < 2 || pushed == 0); i++)
        {
            var v = b.View(Side.Hand);
            var now = b.ClosingTiles(Side.Hand, v.ClosedRows[(int)Side.Hand]).ToHashSet();
            var next = b.ClosingTiles(Side.Hand, v.ClosedRows[(int)Side.Hand] + 1).Where(t => !now.Contains(t)).ToList();
            var onNext = v.Own.Where(u => next.Contains(u.Anchor)).Select(u => u.Id).ToList();
            b.Step();
            var closed = b.DrainEvents(Side.Hand).OfType<RowClosed>().Where(r => r.Side == Side.Hand).ToList();
            if (closed.Count == 0) continue;
            rowsSeen++;
            Assert.NotEmpty(next);
            var after = b.View(Side.Hand);
            var nowClosed = b.ClosingTiles(Side.Hand, after.ClosedRows[(int)Side.Hand]).ToHashSet();
            Assert.All(next, t => Assert.Contains(t, nowClosed));
            Assert.Equal(next.Count + now.Count, b.ClosingTiles(Side.Hand, after.ClosedRows[(int)Side.Hand]).Count);
            foreach (int id in onNext) Assert.DoesNotContain(after.Own, u => u.Id == id);
            pushed += onNext.Count;
        }
        // the ships stand still where they parked: later rows reach them and the battle ends with them pushed out; at least two closings
        // were seen, so the announcement moved on from one closing row to the next
        Assert.True(rowsSeen >= 2 && pushed > 0, $"rows {rowsSeen}, pushed {pushed}");
    }
}
