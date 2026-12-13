using System.Reflection;
using System.Text.RegularExpressions;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;
using OrderRejected = Praedra.Core.TacticalBattle.OrderRejected;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The played space battle, first slice (rules lead Step 2). Each test names its sheet test id. Fixtures: neutral system (no deployment) unless
/// stated, D 30, no debris, both sides without an admiral (Commander.None), closing field off unless the test is about it.
/// </summary>
public class TacticalBattleTests
{
    private static readonly TacticalParams NoClose = new() { ClosingField = false, NoFightTicks = 1_000_000 }; // rule B (§17.3) off here: several fixtures pit ships that cannot hurt each other (Writ lasers v shields)

    private static SideSetup Side_(Commander c, params string[] ships) =>
        new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, c);

    /// <summary>A fixture battle: Collective ships get ids 0.., then the Hand's.</summary>
    private static TB Fix(string[] coll, string[] hand, TacticalParams? p = null, Side? owner = null, int d = 30, Commander cmd = Commander.None,
        ulong battleSeed = 1, ulong fieldSeed = 1, int debris = 0)
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(cmd, coll), Hand = Side_(cmd, hand), Owner = owner, Diameter = d, DebrisPercent = debris,
            BattleSeed = battleSeed, FieldSeed = fieldSeed,
        };
        return TB.Create(setup, null, p ?? NoClose);
    }

    private static UnitView U(TB b, int id) => b.ObserverView().Own.Single(u => u.Id == id);

    private static int StepUntil(TB b, Func<bool> done, int max = 20000)
    {
        for (int i = 0; i < max && b.Phase == Phase.Running; i++)
        {
            if (done()) return b.Tick;
            b.Step();
        }
        return done() ? b.Tick : -1;
    }

    // ---------------------------------------------------------------- scale

    [Fact] // m7-battle-tactical T1
    public void RangeConversion()
    {
        var p = new TacticalParams();
        var expect = new Dictionary<int, int> { [7] = 1, [10] = 1, [12] = 1, [17] = 2, [18] = 2, [20] = 2, [24] = 3, [25] = 3, [35] = 4, [40] = 5, [50] = 6, [60] = 8, [65] = 8, [70] = 9, [75] = 10 };
        foreach (var (range, tiles) in expect) Assert.Equal(tiles, TacticalData.Reach(range, p));
        var t = Praedra.Core.Data.CsvTable.Load(Path.Combine(TestData.DesignDir, "weapons.csv"));
        for (int r = 0; r < t.RowCount; r++) Assert.True(expect.ContainsKey(t.GetInt(r, "range_dat")), $"range {t.GetInt(r, "range_dat")} not in the T1 table");
    }

    [Fact] // m7-battle-tactical T2
    public void WithinR()
    {
        // hex steps (sheet §2.2): the 6 neighbours are 1 step; (2,-1) is 2 steps, (2,1) is 3
        var o = new Tile(0, 0);
        for (int d = 0; d < Dirs.Count; d++) Assert.True(Field.Within(o, o.Step(d), 1));
        Assert.False(Field.Within(o, new Tile(2, 0), 1));
        Assert.True(Field.Within(o, new Tile(2, -1), 2));
        Assert.False(Field.Within(o, new Tile(2, 1), 2));
        Assert.Equal(3, Field.Steps(o, new Tile(2, 1)));
    }

    [Fact] // m7-battle-tactical T3
    public void FieldSize()
    {
        var p = new TacticalParams();
        Assert.Equal(20, Field.DiameterFor(1, p));  // 14 + 3 = 17, clamped to FieldMin 20
        Assert.Equal(24, Field.DiameterFor(10, p)); // 14 + 9 = 23, rounded up to even
        Assert.Equal(26, Field.DiameterFor(17, p)); // the main mark (deploy closer, report 15)
        Assert.Equal(823, new Field(30, Array.Empty<(Tile, int)>()).Tiles.Count); // hexes with q*q + q*r + r*r <= 15 * 15
        Assert.Equal(26, Field.DiameterFor(20, p));
        Assert.Equal(38, Field.DiameterFor(80, p));
        Assert.Equal(48, Field.DiameterFor(200, p));
    }

    // ---------------------------------------------------------------- movement

    private static int ArriveTicks(string cls, int dir, int steps)
    {
        var b = Fix(new[] { cls }, new[] { "Writ" });
        b.PutForTest(0, new Tile(-6, 0), dir);
        var goal = new Tile(-6 + steps * Dirs.Dq[dir], steps * Dirs.Dr[dir]);
        b.Submit(Side.Collective, new MoveOrder(new[] { 0 }, new[] { goal }));
        int start = b.Tick;
        int at = StepUntil(b, () => U(b, 0).Anchor == goal);
        return at - start; // ticks of movement, the order's tick included
    }

    [Fact] // m7-battle-tactical T4
    public void SpeedEdgeSteps()
    {
        Assert.Equal(100, ArriveTicks("Wasp", 2, 10));
        Assert.Equal(172, ArriveTicks("Rake", 2, 10)); // sublight 5 (the sheet's Mandate example; same speed class)
        Assert.Equal(400, ArriveTicks("Barge", 2, 10));
    }

    [Fact] // m7-battle-tactical T5
    public void EveryStepCostsTheSame()
    {
        // hexes: all six directions are edge steps of 1,200 (sheet §3.1; the octagon's diagonal step is gone)
        Assert.Equal(100, ArriveTicks("Wasp", 1, 10));
        Assert.Equal(100, ArriveTicks("Wasp", 3, 10));
    }

    [Fact] // m7-battle-tactical T6
    public void TurnInPlace()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.PutForTest(1, new Tile(0, 0), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }, 3));
        int start = b.Tick;
        var seen = new List<int>();
        int at = StepUntil(b, () =>
        {
            var f = U(b, 1).Facing;
            if (seen.Count == 0 || seen[^1] != f) seen.Add(f);
            return f == 3;
        });
        // maneuver 1: a 60-degree turn = ceil(ceil(50 / 1) x 4 / 3) = 67 ticks; north to south = 3 turns
        Assert.Equal(201, at - start);
        Assert.Equal(new[] { 0, 1, 2, 3 }, seen);
    }

    [Fact] // m7-battle-tactical T7
    public void HarvesterCannotTurn()
    {
        var b = Fix(new[] { "Writ" }, new[] { "harvester" });
        b.PutForTest(1, new Tile(0, 0), 3);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(3, 0) }, 2));
        b.Step();
        var ev = b.DrainEvents(Side.Hand);
        Assert.Contains(ev, e => e is CannotTurn c && c.Unit == 1);
        Assert.DoesNotContain(ev, e => e is OrderRejected);
        StepUntil(b, () => U(b, 1).Anchor == new Tile(3, 0), 3000);
        Assert.Equal(new Tile(3, 0), U(b, 1).Anchor);
        Assert.Equal(3, U(b, 1).Facing);
    }

    [Fact] // m7-battle-tactical T8
    public void SublightHits()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.PutForTest(1, new Tile(-5, 0), 2);
        b.SetHitsForTest(1, 3, 2);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(-4, 0) }));
        int start = b.Tick;
        int at = StepUntil(b, () => U(b, 1).Anchor == new Tile(-4, 0));
        Assert.Equal(30, at - start); // 20 + 10 x floor(5 x 2 / 4) = 40 per tick: 1,200 / 40 = 30 ticks
        b.SetHitsForTest(1, 3, 4);
        long seq = b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(-3, 0) }));
        b.Step();
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is OrderRejected r && r.Seq == seq && r.Reason == Reject.CannotMove);
    }

    [Fact] // m7-battle-tactical T9
    public void EdictPivot()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Edict" });
        b.PutForTest(1, new Tile(0, 0), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }, 1));
        int start = b.Tick;
        int at = StepUntil(b, () => U(b, 1).Facing == 1, 500);
        Assert.Equal(67, at - start); // one 60-degree turn at maneuver 1
        var tiles = U(b, 1).Tiles.OrderBy(t => t.X).ToList();
        Assert.Equal(new[] { new Tile(-1, 1), new Tile(0, 0), new Tile(1, -1) }, tiles);

        var b2 = Fix(new[] { "Writ" }, new[] { "Edict" });
        b2.PutForTest(1, new Tile(0, 0), 0);
        b2.SetDebrisForTest(new[] { new Tile(1, -1) });
        b2.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }, 1));
        for (int i = 0; i < 300; i++) b2.Step();
        Assert.Equal(0, U(b2, 1).Facing); // the turn is refused while (1,-1) is debris
    }

    [Fact] // m7-battle-tactical T10
    public void EdictSlidesAndIsBlocked()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Edict", "Decree" });
        b.PutForTest(1, new Tile(0, 0), 2);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(1, 0) }));
        StepUntil(b, () => U(b, 1).Anchor == new Tile(1, 0), 500);
        Assert.Equal(new[] { new Tile(0, 0), new Tile(1, 0), new Tile(2, 0) }, U(b, 1).Tiles.OrderBy(t => t.X).ToList());
        // a capital ship on the new front tile blocks the step
        b.PutForTest(2, new Tile(4, 0), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(2, 0) }));
        for (int i = 0; i < 15; i++) b.Step();
        Assert.Equal(new Tile(1, 0), U(b, 1).Anchor);
        Assert.Equal(new Tile(4, 0), U(b, 2).Anchor);
    }

    [Fact] // m7-battle-tactical T11
    public void OneCapitalPerTile()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ", "Writ" });
        b.PutForTest(1, new Tile(-4, 0), 2);
        b.PutForTest(2, new Tile(4, 0), 5);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }));
        b.Submit(Side.Hand, new MoveOrder(new[] { 2 }, new[] { new Tile(0, 0) }));
        for (int i = 0; i < 1500; i++)
        {
            b.Step();
            var a = U(b, 1); var c = U(b, 2);
            Assert.Empty(a.Tiles.Intersect(c.Tiles));
        }
        Assert.Equal(new Tile(0, 0), U(b, 1).Anchor);
        Assert.True(Field.Within(U(b, 2).Anchor, new Tile(0, 0), 1) && U(b, 2).Anchor != new Tile(0, 0));
    }

    [Fact] // m7-battle-tactical T12
    public void NeighboursNeverPassThroughEachOther()
    {
        // hexes have no diagonal crossing (sheet §3.3): what remains is two neighbours swapping; they never share a tile and never step
        // through each other in the same moment
        var b = Fix(new[] { "Writ" }, new[] { "Writ", "Writ" });
        b.PutForTest(1, new Tile(0, 0), 2);
        b.PutForTest(2, new Tile(1, 0), 5);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(1, 0) }));
        b.Submit(Side.Hand, new MoveOrder(new[] { 2 }, new[] { new Tile(0, 0) }));
        for (int i = 0; i < 600; i++)
        {
            b.Step();
            var a = U(b, 1); var c = U(b, 2);
            bool aSwap = a.StepPermille > 0 && a.StepTo == c.StepFrom;
            bool cSwap = c.StepPermille > 0 && c.StepTo == a.StepFrom;
            Assert.False(aSwap && cSwap);
            Assert.Empty(a.Tiles.Intersect(c.Tiles));
        }
    }

    // ---------------------------------------------------------------- debris and lines

    [Fact] // m7-battle-tactical T16
    public void DebrisMasterLayout()
    {
        var p = new TacticalParams();
        var a = DebrisMaster.Build(7, 8, p);
        var b = DebrisMaster.Build(7, 8, p);
        Assert.Equal(a, b);
        Assert.True(a.Count >= 2083 * 8 / 100); // the master field D 48 holds 2,083 hexes
        var byPiece = a.GroupBy(x => x.Piece).ToList();
        Assert.All(byPiece, g => Assert.InRange(g.Count(), 1, 7));
        var piece = a.ToDictionary(x => x.T, x => x.Piece);
        foreach (var (t, pc) in a)
            for (int d = 0; d < Dirs.Count; d++) // pieces never touch: no two hexes of different pieces share an edge
                if (piece.TryGetValue(t.Step(d), out var q)) Assert.Equal(pc, q);
    }

    [Fact] // m7-battle-tactical T17
    public void DebrisCropIsTheSameLayout()
    {
        var small = Fix(new[] { "Writ" }, new[] { "Writ" }, d: 22, debris: 8, fieldSeed: 5);
        var big = Fix(new[] { "Writ" }, new[] { "Writ" }, d: 40, debris: 8, fieldSeed: 5);
        var s = small.Field.DebrisTiles.ToHashSet();
        int R = 11, z = 4;
        bool Zone(Tile t) => t.South <= -2 * R + 2 * z - 1 || t.South >= 2 * R - 2 * z + 1; // zone rows in half rows (sheet §2.4)
        var expected = big.Field.DebrisTiles.Where(t => small.Field.In(t) && !Zone(t)).ToHashSet();
        // pieces may also be removed to join the zones; every small-field debris tile must be in the big one
        Assert.Subset(expected, s);
        Assert.True(s.Count * 10 >= expected.Count * 7, "most of the layout survives the crop");
    }

    [Fact] // m7-battle-tactical T18
    public void ZonesAreAlwaysJoined()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var b = Fix(new[] { "Writ" }, new[] { "Writ" }, d: 24, debris: 30, fieldSeed: seed);
            // a 1-tile path from the north zone to the south zone exists (6 neighbours, sheet §2.5)
            var f = b.Field;
            int R = f.Radius;
            var seen = new HashSet<Tile>();
            var q = new Queue<Tile>(f.Tiles.Where(t => t.South <= -2 * R + 6 && f.Open(t)));
            foreach (var t in q) seen.Add(t);
            bool reached = false;
            while (q.Count > 0 && !reached)
            {
                var t = q.Dequeue();
                if (t.South >= 2 * R - 6) { reached = true; break; }
                for (int d = 0; d < Dirs.Count; d++)
                {
                    var n = t.Step(d);
                    if (!f.Open(n) || seen.Contains(n)) continue;
                    seen.Add(n); q.Enqueue(n);
                }
            }
            Assert.True(reached, $"field seed {seed}: zones not joined");
        }
    }

    [Fact] // m7-battle-tactical T19
    public void LineThroughACorner()
    {
        // (0,0) to (2,2) runs exactly along the edges between (1,0) and (0,1) and between (2,1) and (1,2): blocked only if both are debris
        var one = new Field(30, new[] { (new Tile(1, 0), 0) });
        Assert.True(one.Clear(new Tile(0, 0), new Tile(2, 2)));
        var two = new Field(30, new[] { (new Tile(1, 0), 0), (new Tile(0, 1), 1) });
        Assert.False(two.Clear(new Tile(0, 0), new Tile(2, 2)));
        var mid = new Field(30, new[] { (new Tile(1, 1), 0) }); // the centre of the line
        Assert.False(mid.Clear(new Tile(0, 0), new Tile(2, 2)));
    }

    // ---------------------------------------------------------------- sight

    [Fact] // m7-battle-tactical T20
    public void SightRadiusAndDebris()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(1, new Tile(0, 0), 2);
        b.PutForTest(0, new Tile(6, 0), 5);
        b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0));
        b.PutForTest(0, new Tile(7, 0), 5);
        b.Step();
        Assert.False(b.SeenForTest(Side.Hand, 0));
        b.PutForTest(0, new Tile(5, 0), 5);
        b.SetDebrisForTest(new[] { new Tile(3, 0) });
        b.Step();
        Assert.False(b.SeenForTest(Side.Hand, 0));
    }

    [Fact] // m7-battle-tactical T21
    public void SharedSightLetsALongGunFire()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Wasp", "Edict" }); // a Hand-side Wasp as the spotter (fixture)
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.PutForTest(0, new Tile(0, -8), 3);  // enemy
        b.PutForTest(1, new Tile(0, -2), 0);  // spotter, 6 tiles away, sight 10
        b.PutForTest(2, new Tile(8, -8), 5);  // Edict (sight 5) facing W: the enemy 8 tiles fore, heavy cannon reach 9
        b.Step();
        var ev = b.DrainEvents(null);
        Assert.Contains(ev, e => e is Salvo s && s.Shooter == 2 && s.Target == 0 && s.Weapon == WeaponKind.HeavyCannon);
    }

    [Fact] // m7-battle-tactical T22
    public void PassiveIsHarderToSee()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(1, new Tile(0, 0), 2);
        b.PutForTest(0, new Tile(-6, 0), 2);
        b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0)); // before 10 s of quiet: seen at 6
        for (int i = 0; i < 100; i++) b.Step();
        Assert.False(b.SeenForTest(Side.Hand, 0)); // quiet: only within 3
        b.PutForTest(0, new Tile(-3, 0), 2);
        b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0));
    }

    [Fact] // m7-battle-tactical T23
    public void LastSeenMarker()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(1, new Tile(0, 0), 2);
        b.PutForTest(0, new Tile(5, 0), 2);
        b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0));
        b.PutForTest(0, new Tile(10, 0), 2);
        b.Step();
        var m = Assert.Single(b.View(Side.Hand).Markers);
        Assert.Equal((0, "Writ", new Tile(5, 0)), (m.Id, m.ClassName, m.Anchor));
        // still there while the Mandate only looks at the tile from afar
        for (int i = 0; i < 5; i++) b.Step();
        Assert.Single(b.View(Side.Hand).Markers);
        // the Mandate goes next to the marker's tile: the Writ is not there, the marker goes
        b.PutForTest(0, new Tile(12, -6), 2);
        b.PutForTest(1, new Tile(4, 0), 2);
        b.Step();
        Assert.Empty(b.View(Side.Hand).Markers);
    }

    [Fact] // m7-battle-tactical T24
    public void DebrisKnowledge()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ" }, owner: Side.Hand, debris: 8, fieldSeed: 3);
        Assert.Equal(b.Field.DebrisTiles.Count, b.View(Side.Hand).KnownDebris.Count);
        Assert.True(b.Field.DebrisTiles.Count > 0);
        var att = b.View(Side.Collective).KnownDebris.Count;
        Assert.True(att < b.Field.DebrisTiles.Count);
        var n = Fix(new[] { "Writ" }, new[] { "Writ" }, owner: null, debris: 8, fieldSeed: 3);
        Assert.Empty(n.View(Side.Hand).KnownDebris.Where(t => !Field.Within(n.View(Side.Hand).Own[0].Anchor, t, 10)));
    }

    // ---------------------------------------------------------------- arcs and guns

    private static Arc FiringArc(TB b, int shooter, int target)
    {
        var ev = b.DrainEvents(null);
        return ev.OfType<Salvo>().First(s => s.Shooter == shooter && s.Target == target).Arc;
    }

    private static TB ArcFixture(string shooter, int facing, Tile target, out int t)
    {
        var b = Fix(new[] { "Mender" }, new[] { shooter });
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetShieldForTest(0, 0);
        b.PutForTest(1, new Tile(0, 0), facing);
        b.PutForTest(0, target, 0);
        b.SetBehaviourForTest(1, Behaviour.Defensive);
        t = 0;
        b.DrainEvents(null);
        StepUntil(b, () => b.Tick % 10 == 1, 20);
        return b;
    }

    [Fact] // m7-battle-tactical T25
    public void ArcsFacingNorth()
    {
        Assert.Equal(Arc.Fore, FiringArc(ArcFixture("Mandate", 0, new Tile(0, -3), out _), 1, 0));
        Assert.Equal(Arc.Starboard, FiringArc(ArcFixture("Mandate", 0, new Tile(3, 0), out _), 1, 0));
        Assert.Equal(Arc.Aft, FiringArc(ArcFixture("Mandate", 0, new Tile(0, 3), out _), 1, 0));
        Assert.Equal(Arc.Port, FiringArc(ArcFixture("Mandate", 0, new Tile(-3, 0), out _), 1, 0));
    }

    [Fact] // m7-battle-tactical T26, T27
    public void ArcBoundaryGoesToTheStrongerSide()
    {
        // hexes (sheet §6.2): the cones are cut on the true bearing, whatever the side's strength. Facing N, (2,-3) lies 41 degrees off
        // the bow (fore) and (3,-4) 46 degrees (starboard), for the fore-strong Mandate and the side-strong Grudge alike
        Assert.Equal(Arc.Fore, FiringArc(ArcFixture("Mandate", 0, new Tile(2, -3), out _), 1, 0));
        Assert.Equal(Arc.Fore, FiringArc(ArcFixture("Grudge", 0, new Tile(2, -3), out _), 1, 0));
        Assert.Equal(Arc.Starboard, FiringArc(ArcFixture("Mandate", 0, new Tile(3, -4), out _), 1, 0));
        Assert.Equal(Arc.Starboard, FiringArc(ArcFixture("Grudge", 0, new Tile(3, -4), out _), 1, 0));
        // T27: the same two bearings turned 60 degrees with the ship (facing NE): (3,-1) fore, (4,-1) starboard
        Assert.Equal(Arc.Fore, FiringArc(ArcFixture("Mandate", 1, new Tile(3, -1), out _), 1, 0));
        Assert.Equal(Arc.Starboard, FiringArc(ArcFixture("Mandate", 1, new Tile(4, -1), out _), 1, 0));
    }

    [Fact] // m7-battle-tactical T28
    public void EverySideFiresOnItsOwn()
    {
        var b = Fix(new[] { "Mender", "Mender" }, new[] { "Mandate" });
        foreach (int id in new[] { 0, 1 }) { b.SetBehaviourForTest(id, Behaviour.Passive); b.SetShieldForTest(id, 0); }
        b.PutForTest(2, new Tile(0, 0), 0);
        b.PutForTest(0, new Tile(-3, 0), 0);
        b.PutForTest(1, new Tile(3, 0), 0);
        b.DrainEvents(null);
        StepUntil(b, () => b.Tick % 10 == 1, 20);
        var salvos = b.DrainEvents(null).OfType<Salvo>().Where(s => s.Shooter == 2).ToList();
        Assert.Contains(salvos, s => s.Arc == Arc.Port && s.Target == 0);
        Assert.Contains(salvos, s => s.Arc == Arc.Starboard && s.Target == 1);
        // StrongestSideOnly: one side only
        var p = NoClose with { StrongestSideOnly = true };
        var c = Fix(new[] { "Mender", "Mender" }, new[] { "Mandate" }, p);
        foreach (int id in new[] { 0, 1 }) { c.SetBehaviourForTest(id, Behaviour.Passive); c.SetShieldForTest(id, 0); }
        c.PutForTest(2, new Tile(0, 0), 0); c.PutForTest(0, new Tile(-3, 0), 0); c.PutForTest(1, new Tile(3, 0), 0);
        c.DrainEvents(null);
        StepUntil(c, () => c.Tick % 10 == 1, 20);
        Assert.Single(c.DrainEvents(null).OfType<Salvo>().Where(s => s.Shooter == 2).Select(s => s.Arc).Distinct());
    }

    [Fact] // m7-battle-tactical T29
    public void DebrisBlocksShots()
    {
        var b = Fix(new[] { "Mender" }, new[] { "Mandate", "Wasp" });
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetShieldForTest(0, 0);
        b.SetBehaviourForTest(2, Behaviour.Passive);
        b.PutForTest(1, new Tile(0, 0), 0);
        b.PutForTest(0, new Tile(0, -4), 3);
        b.PutForTest(2, new Tile(2, -5), 5); // spotter with a clear view
        b.SetDebrisForTest(new[] { new Tile(0, -2) });
        for (int i = 0; i < 25; i++) b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0));
        Assert.DoesNotContain(b.DrainEvents(null), e => e is Salvo s && s.Shooter == 1);
    }

    [Fact] // m7-battle-tactical T30
    public void GunModelParity()
    {
        // a Decree (Collective side, fixture) and a Mandate 4 tiles apart, each with its strongest side (fore) on the other, defensive, no movement
        var setup = new TacticalSetup { Collective = Side_(Commander.None, "Decree"), Hand = Side_(Commander.None, "Mandate"), Diameter = 30, DebrisPercent = 0, BattleSeed = 1 };
        var full = NoClose with { TacticalDamagePercent = 100 }; // parity with today's damage: the played-battle scale off
        var b = TB.Create(setup, null, full);
        b.PutForTest(0, new Tile(0, -2), 3);
        b.PutForTest(1, new Tile(0, 2), 0);
        b.Step();
        var data = TacticalData.Default; var p = full; var m = new TacticalMath(data, p);
        var dc = data.Class("Decree"); var mc = data.Class("Mandate");
        long[] hull = { dc.HullMilli, mc.HullMilli }, shield = { dc.ShieldPoolMilli, mc.ShieldPoolMilli };
        int[][] hits = { new int[5], new int[5] };
        int[][] cool = { new int[dc.Batteries.Count], new int[mc.Batteries.Count] };
        int[] lastHit = { int.MinValue / 2, int.MinValue / 2 };
        var rng = new GameRng(1);
        var cls = new[] { dc, mc };
        var arcs = new[] { Arc.Fore, Arc.Fore };
        var bp = new BattleParams();
        for (int beat = 0; beat < 300 && b.Phase == Phase.Running; beat++)
        {
            // engine: run to the end of this beat
            if (beat > 0) for (int i = 0; i < 10; i++) b.Step();
            // reference beat
            var recs = new List<(int Shooter, WeaponKind W, long Dmg)>[] { new(), new() };
            for (int s = 0; s < 2; s++)
            {
                int o = 1 - s; if (hull[s] <= 0 || hull[o] <= 0) continue;
                long hr = Math.Clamp(hull[s] * 1000 / cls[s].HullMilli, 0, 1000);
                for (int bi = 0; bi < cls[s].Batteries.Count; bi++)
                {
                    var bat = cls[s].Batteries[bi];
                    if (bat.Arc != arcs[s] || cool[s][bi] > 0 || !Field.Within(new Tile(0, 0), new Tile(0, 4), bat.Reach)) continue;
                    int guns = TacticalMath.GunsActive(bat, hits[s][1]);
                    if (guns <= 0 || m.ShotValue(bat.Weapon, bat.ShotMilli, cls[s], cls[o], shield[o] > 0) <= 0) continue;
                    cool[s][bi] = bat.Reload;
                    uint thr = data.Weapon(bat.Weapon).Threshold[(int)cls[o].Size];
                    for (int g = 0; g < guns; g++) if (rng.NextUInt() < thr) recs[o].Add((s, bat.Weapon, bat.ShotMilli * hr / 1000));
                }
            }
            for (int v = 0; v < 2; v++)
            {
                if (recs[v].Count == 0) continue;
                lastHit[v] = beat;
                long sl = 0, hl = 0;
                foreach (var r in recs[v])
                {
                    var row = data.Weapon(r.W);
                    if (shield[v] > 0)
                    {
                        long x = r.Dmg * row.VsShield / 1000;
                        if ((r.W == WeaponKind.LaserCannon && !p.LaserPenetratesShield) || x <= cls[v].DeflectionMilli) continue;
                        if (x <= shield[v]) { shield[v] -= x; sl += x; }
                        else { hl += r.Dmg * row.VsHull / 1000 * (x - shield[v]) / x; sl += shield[v]; shield[v] = 0; }
                    }
                    else hl += r.Dmg * row.VsHull / 1000;
                }
                hull[v] -= hl;
                bool dead = hull[v] <= 0;
                if (sl > 0)
                {
                    int i = rng.NextInt(0, 99);
                    if (i < 1 || (long)i * cls[v].ShieldPoolMilli < 100 * sl) { if (hits[v][0] < 4) hits[v][0]++; }
                }
                if (hl > 0 && !dead)
                {
                    long n = rng.NextInt(0, 100), hm = cls[v].HullMilli, sc = n * hm + 100 * hl;
                    if (sc > bp.SubsystemScoreAbove * hm)
                    {
                        int idx = sc <= bp.ShieldGeneratorUpTo * hm ? 0 : sc <= bp.WeaponsUpTo * hm ? 1 : sc <= bp.HoldBeamUpTo * hm ? 2 : sc <= bp.SubLightUpTo * hm ? 3 : 4;
                        int cap = idx == 4 ? cls[v].HyperdriveComponents : 4;
                        if (hits[v][idx] < cap) hits[v][idx]++;
                    }
                }
            }
            for (int v = 0; v < 2; v++)
            {
                for (int i = 0; i < cool[v].Length; i++) cool[v][i] = Math.Max(0, cool[v][i] - 1);
                if (hull[v] <= 0 || beat - lastHit[v] < p.ShieldRegenPause) continue;
                long hr = Math.Clamp(hull[v] * 1000 / cls[v].HullMilli, 0, 1000), cap = cls[v].ShieldPoolMilli * hr / 1000;
                if (shield[v] >= cap) continue;
                shield[v] = Math.Min(cap, shield[v] + cls[v].RegenMilli * hr / 1000 * (4 - Math.Min(hits[v][0], 4)) / 4);
            }
            var view = b.ObserverView().Own;
            for (int v = 0; v < 2; v++)
            {
                var uv = view.FirstOrDefault(x => x.Id == v);
                if (uv == null) { Assert.True(hull[v] <= 0, $"beat {beat}: unit {v} gone in the engine only"); continue; }
                Assert.True(hull[v] == uv.Hull && shield[v] == uv.Shield, $"beat {beat}: unit {v} engine {uv.Hull}/{uv.Shield} reference {hull[v]}/{shield[v]}");
            }
            Assert.Equal(rng.Draws, b.Draws);
        }
    }

    // ---------------------------------------------------------------- deployment and orders

    [Fact] // m7-battle-tactical T31
    public void SetFormation()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate", "Mandate", "Mandate", "Mandate", "Edict" }, owner: Side.Collective);
        var own = b.View(Side.Hand).Own;
        var edict = own.Single(u => u.ClassName == "Edict");
        Assert.True(own.All(u => u.Facing == 3)); // north attacker faces south
        Assert.Equal(0, edict.Anchor.X);
        // the largest ship is placed first, on the central column; on hexes the curved edge lets the next ships sit level with its stern
        var zone = b.View(Side.Hand).Zone.ToHashSet();
        Assert.All(own, u => Assert.All(u.Tiles, t => Assert.Contains(t, zone)));
        foreach (var a in own) foreach (var c in own) if (a != c)
            Assert.DoesNotContain(a.Tiles, t => c.Tiles.Any(x => Field.Steps(x, t) <= 1));
    }

    [Fact] // m7-battle-tactical T32
    public void DefenderPlacement()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Mandate", "Mandate" }, owner: Side.Hand);
        Assert.Equal(Phase.Deployment, b.Phase);
        long s1 = b.Submit(Side.Hand, new PlaceOrder(1, new Tile(0, 0), 0));
        var other = b.View(Side.Hand).Own.Single(u => u.Id == 2).Anchor;
        long s2 = b.Submit(Side.Hand, new PlaceOrder(1, other, 0));
        var ev = b.DrainEvents(Side.Hand);
        Assert.Contains(ev, e => e is OrderRejected r && r.Seq == s1 && r.Reason == Reject.OutsideZone);
        Assert.Contains(ev, e => e is OrderRejected r && r.Seq == s2 && r.Reason == Reject.Overlaps);
        var zone = b.View(Side.Hand).Zone;
        var free = zone.First(t => b.View(Side.Hand).Own.All(u => !u.Tiles.Contains(t)) && Math.Abs(t.X) > 4);
        b.Submit(Side.Hand, new PlaceOrder(1, free, 1));
        Assert.Equal(free, b.View(Side.Hand).Own.Single(u => u.Id == 1).Anchor);
        b.Begin();
        Assert.Equal(Phase.Running, b.Phase);
    }

    [Fact] // m7-battle-tactical T33
    public void NeutralSystem()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ" }, owner: null, debris: 8, fieldSeed: 4);
        Assert.Equal(Phase.Running, b.Phase);
        Assert.Equal(0, b.Tick);
        Assert.True(b.View(Side.Hand).IsAttacker && b.View(Side.Collective).IsAttacker);
    }

    [Fact] // m7-battle-tactical T34
    public void OrdersWhilePausedAndReplay()
    {
        var b = Fix(new[] { "Writ", "Writ" }, new[] { "Mandate" }, NoClose);
        b.PutForTest(2, new Tile(0, 13), 0); b.SetBehaviourForTest(2, Behaviour.Passive);
        b.Submit(Side.Collective, new MoveOrder(new[] { 0 }, new[] { new Tile(-3, 0) }));
        b.Submit(Side.Collective, new MoveOrder(new[] { 0 }, new[] { new Tile(3, 0) }));
        b.Submit(Side.Collective, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 2) }));
        for (int i = 0; i < 800; i++) b.Step();
        Assert.Equal(new Tile(3, 0), U(b, 0).Anchor); // the later order replaced the earlier one
        Assert.Equal(3, b.OrderLog.Count);
        // replay from the log
        var r = Fix(new[] { "Writ", "Writ" }, new[] { "Mandate" }, NoClose);
        r.PutForTest(2, new Tile(0, 13), 0); r.SetBehaviourForTest(2, Behaviour.Passive);
        int k = 0;
        for (int i = 0; i < 800; i++)
        {
            while (k < b.OrderLog.Count && b.OrderLog[k].Tick == r.Tick) { r.Submit(b.OrderLog[k].Side, b.OrderLog[k].Order); k++; }
            r.Step();
        }
        Assert.Equal(b.StateHash(), r.StateHash());
    }

    [Fact] // m7-battle-tactical T35
    public void AttackOrderGoesToBestRangeAndFires()
    {
        var b = Fix(new[] { "Decree" }, new[] { "Mandate" }, NoClose);
        b.PutForTest(0, new Tile(0, -8), 3); // the Collective-side Decree (fixture)
        b.PutForTest(1, new Tile(0, 7), 0);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        // the Hand cannot see it at 15 tiles: let a marker exist by sight first
        b.PutForTest(0, new Tile(0, 2), 3);
        b.Step();
        b.Submit(Side.Hand, new AttackOrder(new[] { 1 }, 0));
        b.Step();
        StepUntil(b, () => !U(b, 1).Path!.Any() && b.DrainEvents(null).OfType<Salvo>().Any(s => s.Shooter == 1 && s.Weapon == WeaponKind.HeavyCannon), 2000);
        var mv = U(b, 1);
        Assert.True(Field.Within(mv.Anchor, new Tile(0, 2), 4), $"at {mv.Anchor}"); // best range: the ion batteries hold most of the fore dps (90% rule)
        Assert.Equal(0, mv.Facing);
    }

    [Fact] // m7-battle-tactical T36
    public void AttackOnATargetNotHurtableYet()
    {
        var b = Fix(new[] { "Mandate", "Mule" }, new[] { "Writ" }, NoClose);
        b.PutForTest(0, new Tile(0, -3), 3);
        b.PutForTest(2, new Tile(0, 3), 0);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.Step();
        long seq = b.Submit(Side.Hand, new AttackOrder(new[] { 2 }, 0));
        b.Step();
        var ev = b.DrainEvents(Side.Hand);
        Assert.DoesNotContain(ev, e => e is OrderRejected r && r.Seq == seq);
        Assert.Contains(ev, e => e is CannotHurtYet c && c.Unit == 2 && c.Target == 0);
        for (int i = 0; i < 200; i++) b.Step();
        Assert.True(Field.Within(U(b, 2).Anchor, U(b, 0).Anchor, 2));
        Assert.DoesNotContain(b.DrainEvents(null), e => e is Salvo s && s.Shooter == 2);
        b.SetShieldForTest(0, 0);
        for (int i = 0; i < 11; i++) b.Step();
        Assert.Contains(b.DrainEvents(null), e => e is Salvo s && s.Shooter == 2 && s.Target == 0);
        // a unit with no weapon at all (a Mule) cannot attack
        var mule = Fix(new[] { "Writ" }, new[] { "Bond" }, NoClose);
        mule.PutForTest(0, new Tile(0, -2), 3); mule.PutForTest(1, new Tile(0, 1), 0);
        mule.Step();
        long s2 = mule.Submit(Side.Hand, new AttackOrder(new[] { 1 }, 0));
        mule.Step();
        Assert.Contains(mule.DrainEvents(Side.Hand), e => e is OrderRejected r && r.Seq == s2 && r.Reason == Reject.NoWeapon);
    }

    // ---------------------------------------------------------------- the admiral and fog

    private sealed class Recorder : ITacticalAdmiral
    {
        private readonly ScriptedAdmiral _inner;
        public readonly List<string> Orders = new();
        public int FirstSeen = -1;
        public Recorder(ScriptedAdmiral inner) { _inner = inner; }
        public void Think(SideView view, IOrderSink orders)
        {
            if (FirstSeen < 0 && view.Enemies.Count > 0) FirstSeen = view.Tick;
            _inner.Think(view, new Sink(this, orders, view.Tick));
        }
        private sealed class Sink : IOrderSink
        {
            private readonly Recorder _r; private readonly IOrderSink _o; private readonly int _t;
            public Sink(Recorder r, IOrderSink o, int t) { _r = r; _o = o; _t = t; }
            public void Submit(TacticalOrder order)
            {
                _r.Orders.Add($"{_t}:{order.GetType().Name}:{string.Join(",", order.Units)}:{order switch { MoveOrder m => string.Join(";", m.Waypoints), AttackOrder a => a.Target.ToString(), SetBehaviourOrder s => s.Behaviour.ToString(), _ => "" }}");
                _o.Submit(order);
            }
        }
    }

    [Fact] // m7-battle-tactical T37
    public void AdmiralSeesOnlyItsFog()
    {
        (List<string> Orders, int FirstSeen) Run(Tile hidden)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.Scripted, "Rake", "Rake"), Hand = Side_(Commander.None, "Mandate"), Diameter = 30, BattleSeed = 2 };
            var rec = new Recorder(new ScriptedAdmiral(TacticalData.Default, NoClose));
            var b = TB.Create(setup, null, NoClose, null, rec);
            // the Hand's ship hides behind a debris wall; moved between two hidden tiles in the two runs
            b.SetDebrisForTest(Enumerable.Range(-6, 13).Select(x => Dirs.At(x, 18))); // a wall across the way, half rows 17-18
            b.PutForTest(2, hidden, 0);
            b.SetBehaviourForTest(2, Behaviour.Passive);
            for (int i = 0; i < 1500 && b.Phase == Phase.Running && rec.FirstSeen < 0; i++) b.Step();
            int cut = rec.FirstSeen < 0 ? int.MaxValue : rec.FirstSeen;
            return (rec.Orders.Where(o => int.Parse(o[..o.IndexOf(':')]) < cut).ToList(), cut);
        }
        var a = Run(Dirs.At(-2, 24));
        var c = Run(Dirs.At(3, 24));
        int cut = Math.Min(a.FirstSeen, c.FirstSeen);
        Assert.Equal(a.Orders.Where(o => int.Parse(o[..o.IndexOf(':')]) < cut), c.Orders.Where(o => int.Parse(o[..o.IndexOf(':')]) < cut));
        Assert.NotEmpty(a.Orders);
    }

    [Fact] // m7-battle-tactical T38
    public void AdmiralHasNoBattleReference()
    {
        var fields = typeof(ScriptedAdmiral).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.DoesNotContain(fields, f => f.FieldType == typeof(TB));
        var mfields = typeof(TacticalMath).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.DoesNotContain(mfields, f => f.FieldType == typeof(TB));
        // SideView shows no hidden unit: a hidden enemy is in no member
        var b = Fix(new[] { "Writ" }, new[] { "Mandate" });
        b.PutForTest(0, new Tile(0, -14), 3);
        b.PutForTest(1, new Tile(0, 14), 0);
        b.Step();
        var v = b.View(Side.Hand);
        Assert.Empty(v.Enemies);
        Assert.Empty(v.Markers);
        foreach (var pr in typeof(SideView).GetProperties())
        {
            if (pr.GetValue(v) is IEnumerable<UnitView> l) Assert.DoesNotContain(l, u => u.Side == Side.Collective);
        }
        Assert.All(b.View(Side.Collective).Enemies, e => Assert.Null(e.Path));
    }

    [Fact] // m7-battle-tactical T58
    public void IntegerRetreatCheck()
    {
        var m = new TacticalMath(TacticalData.Default, new TacticalParams());
        foreach (var (own, enemy) in new (long, long)[] { (0, 0), (0, 1), (32, 100), (33, 100), (34, 100), (329, 1000), (330, 1000), (1_000_000, 3_030_304), (1, 3) })
            Assert.Equal(enemy > 0 && own * 100 < 33 * enemy, m.ShouldRetreat(own, enemy));
    }

    // ---------------------------------------------------------------- retreat, closing, flagship, end

    [Fact] // m7-battle-tactical T39
    public void RetreatByOrder()
    {
        var b = Fix(new[] { "Mandate" }, new[] { "Writ" }, NoClose);
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(12, 0), 5);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        int start = b.Tick;
        int edge = StepUntil(b, () => b.CountdownForTest(1) >= 0, 500);
        Assert.True(b.Field.IsEdge(U(b, 1).Anchor));
        int gone = StepUntil(b, () => b.Phase == Phase.Ended || !b.ObserverView().Own.Any(u => u.Id == 1), 500);
        Assert.Equal(150, gone - edge);
        Assert.Equal(UnitEnd.Retreated, b.Result!.Units[1].End);
        Assert.Equal(BattleOutcome.Retreated, b.Result.Summary.HandOutcome);
        Assert.True(start >= 0);
    }

    [Fact] // m7-battle-tactical T40
    public void NoRetreatWithoutTheOrder()
    {
        var b = Fix(new[] { "Mandate" }, new[] { "Writ" }, NoClose);
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(10, 0), 5);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(15, 0) }));
        for (int i = 0; i < 600; i++) b.Step();
        Assert.Equal(new Tile(15, 0), U(b, 1).Anchor);
        Assert.Equal(-1, U(b, 1).CountdownTicksLeft);
        Assert.Equal(Phase.Running, b.Phase);
    }

    [Fact] // m7-battle-tactical T45
    public void ClosingField()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand);
        b.Begin();
        foreach (int id in new[] { 0, 1 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.PutForTest(0, new Tile(0, -13), 3); // the attacker's Writ on the third row from its edge
        b.PutForTest(1, new Tile(0, 15), 0);  // the defender's Writ on its own edge row; never seen (T59 covers the clock start)
        int a = b.ClockStartForTest(Side.Collective), c = a + 900;
        var ev = new List<TacticalEvent>();
        var handEv = new List<TacticalEvent>(); var collEv = new List<TacticalEvent>();
        while (b.Tick < c) { b.Step(); ev.AddRange(b.DrainEvents(null)); handEv.AddRange(b.DrainEvents(Side.Hand)); collEv.AddRange(b.DrainEvents(Side.Collective)); }
        Assert.Empty(ev.OfType<RowClosed>());
        Assert.Contains(ev, e => e is ClosingWarning w && w.TicksLeft == 300 && w.Tick == c - 300);
        // the warning is the attacker's own: the defender is not told the attacker's quiet clock (Dev lead on #583)
        Assert.Contains(collEv, e => e is ClosingWarning);
        Assert.DoesNotContain(handEv, e => e is ClosingWarning or ClosingStopped);
        b.Step(); ev.AddRange(b.DrainEvents(null));
        var first = Assert.Single(ev.OfType<RowClosed>());
        Assert.Equal((c, Side.Collective, -15), (first.Tick, first.Side, first.Row));
        while (b.Phase == Phase.Running && b.Tick <= c + 100) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
        Assert.Equal(new[] { c, c + 50, c + 100 }, ev.OfType<RowClosed>().Select(r => r.Tick));
        Assert.DoesNotContain(ev, e => e is RowClosed r && r.Side == Side.Hand); // the defender's half never closes
        var f = Assert.Single(ev.OfType<ForcedOut>());
        Assert.Equal((c + 100, 0), (f.Tick, f.Unit));
        Assert.Equal(Phase.Ended, b.Phase);
        Assert.Equal(BattleOutcome.Retreated, b.Result!.Summary.CollectiveOutcome);
        Assert.Equal(UnitEnd.ForcedOut, b.Result.Units[0].End);
    }

    [Fact] // m7-battle-tactical T45 (closing stops on a shot)
    public void ClosingStopsWhenTheAttackerFires()
    {
        var b = Fix(new[] { "Mandate" }, new[] { "Mender" }, new TacticalParams(), owner: Side.Hand);
        b.Begin();
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(0, new Tile(0, -2), 3);
        b.PutForTest(1, new Tile(0, 12), 0);
        int a = b.ClockStartForTest(Side.Collective);
        while (b.Tick < a + 960) b.Step();
        Assert.Equal(2, b.View(Side.Hand).ClosedRows[(int)Side.Collective]);
        b.SetShieldForTest(1, 0);
        b.PutForTest(1, new Tile(0, 2), 0);
        b.SetBehaviourForTest(0, Behaviour.Defensive);
        b.SetBehaviourForTest(1, Behaviour.Defensive); // a quiet passive Mender would be seen only within 3 tiles
        for (int i = 0; i < 20; i++) b.Step();
        Assert.Contains(b.DrainEvents(null), e => e is ClosingStopped);
        for (int i = 0; i < 300; i++) b.Step();
        Assert.Equal(2, b.View(Side.Hand).ClosedRows[(int)Side.Collective]);
    }

    [Fact] // m7-battle-tactical T98, §17.2 (QA-154: a closed row is out of bounds for everyone)
    public void ClosedRowsAreOutOfBoundsForEveryone()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ", "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand); // the Collective attacks from the north
        b.Begin();
        foreach (int id in new[] { 0, 1, 2 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.PutForTest(0, new Tile(0, 0), 3);   // the attacker on the centre row, which never closes
        b.PutForTest(1, new Tile(0, 12), 0);  // a defender on its own half
        int a = b.ClockStartForTest(Side.Collective), c = a + 900;
        while (b.Tick < c - 301) b.Step();
        Assert.Equal(-1, b.View(Side.Hand).TicksToClose[(int)Side.Collective]); // the attacker's clock is its own
        b.PutForTest(2, new Tile(0, -15), 0); // a defender on the attacker's edge row, the row that closes first
        b.Step();
        Assert.Equal(300, b.View(Side.Hand).TicksToClose[(int)Side.Collective]); // told while it stands on the row that closes next
        b.Step();
        var handEv = new List<TacticalEvent>(b.DrainEvents(Side.Hand));
        Assert.Contains(handEv, e => e is ClosingWarning { TicksLeft: 300, Side: Side.Collective });
        while (b.Tick <= c) { b.Step(); handEv.AddRange(b.DrainEvents(Side.Hand)); }
        // forced out like an attacker's ship, counted as retreated
        Assert.Contains(handEv, e => e is ForcedOut { Unit: 2 });
        Assert.Equal(Phase.Running, b.Phase);
        // nobody enters a closed row: the defender's other Writ, sent deep into the attacker's half, stops short of every closed row
        while (b.View(Side.Hand).ClosedRows[(int)Side.Collective] < 15) b.Step(); // the whole half up to the centre row
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, -12) }));
        for (int i = 0; i < 1200 && b.Phase == Phase.Running; i++)
        {
            b.Step();
            var w = U(b, 1);
            Assert.True(w.Anchor.South > -2 * 15 + 2 * b.View(Side.Hand).ClosedRows[(int)Side.Collective] - 1, $"tick {b.Tick}: {w.Anchor} on a closed row");
        }
        Assert.Equal(Phase.Running, b.Phase);
        Assert.True(Field.Steps(U(b, 1).Anchor, new Tile(0, 0)) <= 3, $"it went as near as it could: {U(b, 1).Anchor}");
        Assert.DoesNotContain(b.ObserverView().Own, u => u.Id == 2);
    }

    [Fact] // m7-battle-tactical T99, §4.3, §7.1 (QA-154: an Edict never plans a turn it cannot make, nor drives into a pose with no way out)
    public void EdictNeverPlansATurnItCannotMake()
    {
        // nose-in at the edge facing NE at (-7, -10): nothing ahead, and both 60 degree turns need a tile off the field
        var b = Fix(new[] { "Writ" }, new[] { "Edict" });
        b.Begin();
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(1, new Tile(-7, -10), 1);
        b.PutForTest(0, new Tile(0, 14), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }));
        for (int i = 0; i < 100; i++) b.Step();
        var e = U(b, 1);
        Assert.Equal(new Tile(-7, -10), e.Anchor);
        Assert.True(e.Path == null || e.Path.Count == 0, "no path through a turn it cannot make");
        // an Edict sent to the field's edge beside that corner never ends its trip in a pose it cannot leave
        foreach (var (from, to) in new[] { (new Tile(-2, -6), new Tile(-8, -8)), (new Tile(3, 2), new Tile(10, -15)), (new Tile(0, 5), new Tile(-15, 1)) })
        {
            var c = Fix(new[] { "Writ" }, new[] { "Edict" });
            c.Begin();
            c.SetBehaviourForTest(0, Behaviour.Passive); c.SetBehaviourForTest(1, Behaviour.Passive);
            c.PutForTest(1, from, 0);
            c.PutForTest(0, new Tile(0, 14), 0);
            c.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { to }));
            for (int i = 0; i < 3000 && U(c, 1).Order == OrderKind.Move; i++) c.Step();
            c.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }));
            for (int i = 0; i < 600; i++) c.Step();
            Assert.NotEqual(to, U(c, 1).Anchor); // it got out again
        }
    }

    [Fact] // m7-battle-tactical T101, §7.8 (Admiral on QA-154 A: a boxed-in ship backs one hex astern at half speed, then plans again)
    public void BoxedInEdictBacksOut()
    {
        // the QA-154 sweep's box (seed 253): an Edict facing S at (-7,-1); rock ahead of its bow tile and beside its pivot both ways
        var rocks = new[] { new Tile(-7, 1), new Tile(-6, -1), new Tile(-6, -2), new Tile(-8, -1), new Tile(-8, -2), new Tile(-5, -1) };
        var b = Fix(new[] { "Writ" }, new[] { "Edict" }, owner: Side.Hand);
        b.Begin();
        b.SetDebrisForTest(rocks);
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.PutForTest(1, new Tile(-7, -1), 3);
        b.PutForTest(0, new Tile(0, -14), 3);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(3, 6) }));
        int backs = 0, firstBack = -1;
        b.Step();
        foreach (var e in b.DrainEvents(Side.Hand)) if (e is BackingOut { Unit: 1 }) { backs++; firstBack = b.Tick; }
        for (int i = 0; i < 2400 && U(b, 1).Order == OrderKind.Move; i++)
        {
            b.Step();
            foreach (var e in b.DrainEvents(Side.Hand)) if (e is BackingOut { Unit: 1 }) { backs++; if (firstBack < 0) firstBack = b.Tick; }
        }
        Assert.True(backs >= 1, "it backed out");
        Assert.True(Field.Steps(U(b, 1).Anchor, new Tile(3, 6)) <= 1, $"it got out and on its way: {U(b, 1).Anchor}");
        Assert.True(backs <= 2, $"one hex at a time, only while boxed in: {backs}");
        // the first hex astern takes two forward steps' worth of progress (half speed)
        var c = Fix(new[] { "Writ" }, new[] { "Edict" }, owner: Side.Hand);
        c.Begin();
        c.SetDebrisForTest(rocks);
        c.SetBehaviourForTest(0, Behaviour.Passive); c.SetBehaviourForTest(1, Behaviour.Passive);
        c.PutForTest(1, new Tile(-7, -1), 3);
        c.PutForTest(0, new Tile(0, -14), 3);
        c.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(3, 6) }));
        int t0 = c.Tick;
        for (int i = 0; i < 300 && U(c, 1).Anchor == new Tile(-7, -1); i++) c.Step();
        Assert.Equal(new Tile(-7, -2), U(c, 1).Anchor); // straight astern
        Assert.Equal(3, U(c, 1).Facing);
        int speed = 20 + 10 * TacticalData.Default.Class("Edict").Sublight;
        int perStep = (1200 + speed - 1) / speed; // ticks per forward hex
        Assert.InRange(c.Tick - t0, 2 * perStep - 2, 2 * perStep + 2); // a hex astern takes two
    }

    [Fact] // m7-battle-tactical T101b, §7.8 (a ship with any forward path never reverses)
    public void ShipsWithAWayForwardNeverBack()
    {
        foreach (var cls in new[] { "Edict", "Decree", "Mandate" })
            foreach (var to in new[] { new Tile(0, 13), new Tile(-6, 12), new Tile(8, 4) })
            {
                var b = Fix(new[] { "Writ" }, new[] { cls }, owner: Side.Hand, debris: 14, fieldSeed: 7);
                b.Begin();
                b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
                b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { to }));
                b.Step();
                for (int i = 0; i < 3000 && U(b, 1).Order == OrderKind.Move; i++)
                {
                    b.Step();
                    Assert.DoesNotContain(b.DrainEvents(Side.Hand), e => e is BackingOut);
                }
            }
    }

    [Fact] // m7-battle-tactical T102, §17.3 (Admiral on QA-154 B: 30 s with nobody able to hurt anybody ends the battle indecisive)
    public void NoFightLeftEndsTheBattle()
    {
        foreach (bool armed in new[] { false, true })
        {
            var b = Fix(new[] { "Decree" }, new[] { "Decree" }, new TacticalParams { ClosingField = false }, owner: Side.Hand);
            b.Begin();
            b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
            b.SetHitsForTest(0, 1, 4);                 // the Collective's guns all shot away
            if (!armed) b.SetHitsForTest(1, 1, 4);     // and the Hand's
            var ev = new List<TacticalEvent>();
            while (b.Phase == Phase.Running && b.Tick < 600) { b.Step(); ev.AddRange(b.DrainEvents(Side.Collective)); }
            if (armed) { Assert.Equal(Phase.Running, b.Phase); continue; } // the Hand can still hurt: the fight goes on
            Assert.Equal(Phase.Ended, b.Phase);
            Assert.True(b.Result!.EndedNoFight);
            Assert.False(b.Result.EndedByCap);
            Assert.Equal(BattleOutcome.Indecisive, b.Result.Summary.CollectiveOutcome);
            Assert.Equal(BattleOutcome.Indecisive, b.Result.Summary.HandOutcome);
            Assert.InRange(b.Result.Ticks, 300, 312);
            Assert.Contains(ev, e => e is NoFightLeft); // both sides are told why
        }
    }

    [Fact] // m7-battle-tactical T46
    public void NeutralClosingBothHalves()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: null);
        foreach (int id in new[] { 0, 1 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.PutForTest(0, new Tile(-3, -2), 3);
        b.PutForTest(1, new Tile(3, 2), 0);
        var ev = new List<TacticalEvent>();
        while (b.Tick <= 950) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
        var rows = ev.OfType<RowClosed>().ToList();
        Assert.Equal(new[] { (900, Side.Hand, 15), (900, Side.Collective, -15), (950, Side.Hand, 14), (950, Side.Collective, -14) },
            rows.Select(r => (r.Tick, r.Side, r.Row)).ToArray());
    }

    [Fact] // m7-battle-tactical T47 (ships only; the fighter bonus is Step 3)
    public void FlagshipHops()
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.None, "Barricade"),
            Hand = new SideSetup(new[] { new FleetSetup(new[] { new ShipSetup("Edict"), new ShipSetup("Mandate") }, 60) }, Commander.None),
            Diameter = 30,
        };
        var b = TB.Create(setup, null, NoClose);
        Assert.True(U(b, 1).IsFlagship);
        Assert.False(U(b, 2).IsFlagship);
        b.PutForTest(1, new Tile(0, 0), 3);
        b.PutForTest(0, new Tile(0, -3), 3);
        b.PutForTest(2, new Tile(8, 8), 0);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        b.SetHitsForTest(1, 1, 4);
        b.SetShieldForTest(1, 0);
        int at = StepUntil(b, () => !b.ObserverView().Own.Any(u => u.Id == 1), 5000);
        Assert.True(at > 0);
        Assert.True(U(b, 2).IsFlagship);
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is FlagshipChanged f && f.From == 1 && f.To == 2);
    }

    [Fact] // m7-battle-tactical T48
    public void EndWhenTheLastCapitalGoes()
    {
        var b = Fix(new[] { "Barricade" }, new[] { "Writ" }, NoClose);
        b.PutForTest(0, new Tile(0, -2), 3);
        b.PutForTest(1, new Tile(0, 2), 0);
        b.SetShieldForTest(1, 0);
        int at = StepUntil(b, () => b.Phase == Phase.Ended, 3000);
        Assert.True(at > 0);
        Assert.Equal(BattleOutcome.Annihilated, b.Result!.Summary.HandOutcome);
        Assert.Equal(BattleOutcome.Victorious, b.Result.Summary.CollectiveOutcome);
        Assert.Equal(b.Result.Ticks, b.Tick);
        Assert.Equal(UnitEnd.Destroyed, b.Result.Units[1].End);
    }

    [Fact] // m7-battle-tactical T49
    public void CapIsIndecisive()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ" }, NoClose);
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        var r = b.Run();
        Assert.Equal(12000, r.Ticks);
        Assert.True(r.EndedByCap);
        Assert.Equal(BattleOutcome.Indecisive, r.Summary.HandOutcome);
        Assert.Equal(BattleOutcome.Indecisive, r.Summary.CollectiveOutcome);
        Assert.All(r.Units, u => Assert.Equal(UnitEnd.OnField, u.End));
        Assert.Equal(1200, r.Summary.Seconds);
    }

    private static TacticalSetup T50Setup(ulong seed = 9) => new()
    {
        Hand = Side_(Commander.Scripted, "Mandate", "Mandate", "Mandate", "Mandate", "Mandate", "Mandate"),
        Collective = Side_(Commander.Scripted, "Ark", "Ark", "Ark", "Barricade", "Barricade"),
        Owner = Side.Hand, FieldSeed = 3, BattleSeed = seed, DebrisPercent = 8,
    };

    [Fact] // m7-battle-tactical T50 (capital ships only; squadrons arrive with Step 3)
    public void Determinism()
    {
        var a = TB.Create(T50Setup()); var b = TB.Create(T50Setup());
        a.Begin(); b.Begin();
        while (a.Phase == Phase.Running)
        {
            a.Step(); b.Step();
            Assert.Equal(a.StateHash(), b.StateHash());
        }
        Assert.Equal(Phase.Ended, b.Phase);
        Assert.Equal(a.Result!.Hash, b.Result!.Hash);
        Assert.Equal(a.Result.Summary.Draws, b.Result.Summary.Draws);
        Assert.True(a.Result.Summary.Draws > 0);
        Assert.NotEqual(TB.Create(T50Setup(10)).Run().Hash, a.Result.Hash);
    }

    [Fact] // m7-battle-tactical T51
    public void NoBannedCallsInTheFolder()
    {
        var dir = Path.Combine(TestData.RepoRoot, "core", "TacticalBattle");
        var files = Directory.EnumerateFiles(dir, "*.cs").ToList();
        Assert.NotEmpty(files);
        foreach (var f in files)
        {
            var text = File.ReadAllText(f);
            foreach (var bad in new[] { @"\bSystem\.Random\b", @"\bnew\s+Random\b", @"\bDateTime\b", @"\bStopwatch\b", @"\bGuid\.NewGuid\b", @"\bfloat\b", @"\bdouble\b", @"\bdecimal\b" })
                Assert.False(Regex.IsMatch(text, bad), $"{Path.GetFileName(f)} uses {bad}");
            // code only (comments and string literals removed): floating-point maths and literals
            var code = Regex.Replace(Regex.Replace(text, @"""(?:[^""\\\n]|\\.)*""", "\"\""), @"//[^\n]*", "");
            foreach (var bad in new[] { @"\bMath(F)?\.(Sqrt|Pow|Exp|Log|Log10|Log2|Sin|Cos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Cbrt|Round|Ceiling|Floor)\b",
                @"\b\d+\.\d+([eE][-+]?\d+)?[fFdDmM]?\b", @"\b\d+[fFdDmM]\b", @"\b\d+[eE][-+]?\d+\b" })
                Assert.False(Regex.IsMatch(code, bad), $"{Path.GetFileName(f)} uses {bad}");
        }
    }

    [Fact] // m7-battle-tactical T52
    public void ResultRecordAddsUp()
    {
        var r = TB.Create(T50Setup(4)).Run();
        foreach (var s in new[] { Side.Hand, Side.Collective })
        {
            var mine = r.Units.Where(u => u.Side == s).ToList();
            var theirs = r.Units.Where(u => u.Side != s).ToList();
            Assert.Equal(mine.Sum(u => u.DealtHull + u.DealtShield), theirs.Sum(u => u.TakenHull + u.TakenShield));
            int lost = mine.Count(u => u.End is UnitEnd.Destroyed or UnitEnd.LostNoBerth or UnitEnd.LostWithCarrier);
            Assert.Equal(lost, s == Side.Hand ? r.Summary.HandLosses : r.Summary.CollectiveLosses);
            Assert.Equal(mine.Count - lost, s == Side.Hand ? r.Summary.HandSurvivors : r.Summary.CollectiveSurvivors);
        }
        Assert.Equal(r.Units.Count(u => u.End == UnitEnd.Destroyed), r.Units.Sum(u => u.Kills));
    }

    [Fact, Trait("Category", "Speed")] // m7-battle-tactical T53 (its own CI run: a wall-clock bar must not share the CPU with other tests)
    public void Speed20v20()
    {
        var hand = Enumerable.Repeat("Mandate", 5).Concat(Enumerable.Repeat("Decree", 5)).Concat(Enumerable.Repeat("Writ", 10)).ToArray();
        var coll = Enumerable.Repeat("Ark", 5).Concat(Enumerable.Repeat("Rake", 5)).Concat(Enumerable.Repeat("Grudge", 10)).ToArray();
        var setup = new TacticalSetup { Hand = Side_(Commander.Scripted, hand), Collective = Side_(Commander.Scripted, coll), FieldSeed = 3, BattleSeed = 9 };
        TB.Create(setup, null, NoClose).Run(); // warm up
        // best of 3 runs: one wall-clock sample on a shared runner is noise; the bar stays 10 ms (Dev lead, #580's play job)
        double best = double.MaxValue;
        for (int run = 0; run < 3; run++)
        {
            var b = TB.Create(setup, null, NoClose);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int ticks = 0;
            while (b.Phase == Phase.Running && ticks < 3600) { b.Step(); ticks++; }
            sw.Stop();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds / (ticks / 10.0));
        }
        Assert.True(best < 10, $"{best:F2} ms per battle second (best of 3)");
    }

    [Fact] // m7-battle-tactical T103 (QA-156: the path searches' work per battle second, deterministic, in the suite; the wall-clock test runs alone)
    public void PathSearchWorkStaysBounded()
    {
        // Speed20v20's battle. #594 once asked an attack's goal test on every neighbour of every search state: 2.6x the time per battle second
        // (Admiral, screen lead). Today: about 3,600 states and 1,240 goal tests a battle second; the bounds leave 25% room.
        var hand = Enumerable.Repeat("Mandate", 5).Concat(Enumerable.Repeat("Decree", 5)).Concat(Enumerable.Repeat("Writ", 10)).ToArray();
        var coll = Enumerable.Repeat("Ark", 5).Concat(Enumerable.Repeat("Rake", 5)).Concat(Enumerable.Repeat("Grudge", 10)).ToArray();
        // the field the bounds were measured on, pinned (D 42 = the old formula 18 + 4 x isqrt(40)): today's default field (D 32, deploy closer)
        // ends this battle in 245 s with a third of the work, which would leave the bounds no longer watching anything
        var b = TB.Create(new TacticalSetup { Hand = Side_(Commander.Scripted, hand), Collective = Side_(Commander.Scripted, coll), FieldSeed = 3, BattleSeed = 9, Diameter = 42 }, null, NoClose);
        int ticks = 0;
        while (b.Phase == Phase.Running && ticks < 3600) { b.Step(); ticks++; }
        Assert.True(ticks >= 3000, $"{ticks} ticks");
        long states = b.PathStates * 10 / ticks, goals = b.PathGoalTests * 10 / ticks;
        Assert.True(states <= 4500, $"{states} search states per battle second");
        Assert.True(goals <= 1550, $"{goals} goal tests per battle second");
    }

    [Fact] // m7-battle-tactical §16.2 (blind advance): a search tile on known debris must not park the attacker (Ponytail on #578)
    public void BlindAdvanceGoesRoundKnownDebrisAtTheCentre()
    {
        // the Hand defends at its edge; the Collective attacks blind; a 7-hex rock (the centre and its ring) sits on the centre tile, the first
        // search tile
        var b = Fix(new[] { "Decree", "Decree" }, new[] { "Decree" }, owner: Side.Hand, cmd: Commander.Scripted);
        var rock = new List<Tile> { new Tile(0, 0) };
        for (int d = 0; d < Dirs.Count; d++) rock.Add(new Tile(0, 0).Step(d));
        b.SetDebrisForTest(rock);
        b.Begin();
        int seen = StepUntil(b, () => b.SeenForTest(Side.Collective, 2), 6000);
        Assert.True(seen > 0, "the attacker never found the defender (parked at the rock)");
    }

    [Fact] // m7-battle-tactical T30 (dice sources): the shield-generator floor the engine reads as a whole percent is whole
    public void SubsystemDiceComeFromTheNewBattle()
    {
        var np = new NewBattleParams();
        Assert.Equal(System.Math.Truncate(np.ShieldGeneratorMinPercent), np.ShieldGeneratorMinPercent);
    }

    [Fact] // m7-battle-tactical T54
    public void DataFilePinned()
    {
        var loaded = TacticalParams.Load(TestData.DesignDir);
        var def = new TacticalParams();
        foreach (var pr in TacticalParams.Props()) Assert.Equal(pr.GetValue(def), pr.GetValue(loaded));
        var t = Praedra.Core.Data.CsvTable.Load(Path.Combine(TestData.DesignDir, TacticalParams.File));
        for (int r = 0; r < t.RowCount; r++) Assert.False(string.IsNullOrWhiteSpace(t.Get(r, "tag")));
        Assert.Equal(TacticalParams.Props().Count, t.RowCount);
    }

    [Fact] // m7-battle-tactical §4.1 footprints
    public void Footprints()
    {
        Assert.Equal(Footprint.Line3, TacticalData.Default.Class("Edict").Footprint);
        Assert.Equal(Footprint.Ring7, TacticalData.Default.Class("harvester").Footprint);
        Assert.Equal(Footprint.Single, TacticalData.Default.Class("Mandate").Footprint);
        // the Edict: 3 hexes in a line along its facing; the harvester: its hex and the ring of 6 around it
        var b = Fix(new[] { "Writ" }, new[] { "Edict", "harvester" });
        b.PutForTest(1, new Tile(-5, 0), 0);
        b.PutForTest(2, new Tile(5, 0), 0);
        Assert.Equal(new[] { new Tile(-5, -1), new Tile(-5, 0), new Tile(-5, 1) }, U(b, 1).Tiles.OrderBy(t => t.Y).ToArray());
        var ring = U(b, 2).Tiles.ToHashSet();
        Assert.Equal(7, ring.Count);
        Assert.All(ring, t => Assert.True(Field.Steps(t, new Tile(5, 0)) <= 1));
    }

    // ---------------------------------------------------------------- Step 2b experiment switches (DEFAULT = today; specs/space-combat/tactical/06-step2b-positioning-report.md)

    [Fact] // m7-battle-tactical Step 2b: TurnTicksPercentLarge / Huge
    public void TurnTimeBySize()
    {
        int Turn(TacticalParams p, string cls)
        {
            var b = Fix(new[] { "Writ" }, new[] { cls }, p);
            b.PutForTest(1, new Tile(0, 0), 0);
            b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }, 3));
            int start = b.Tick;
            return StepUntil(b, () => U(b, 1).Facing == 3) - start;
        }
        var slow = NoClose with { TurnTicksPercentLarge = 200, TurnTicksPercentHuge = 300 };
        Assert.Equal(201, Turn(NoClose, "Mandate"));  // large, maneuver 1: 3 turns of 67 ticks (T6)
        Assert.Equal(402, Turn(slow, "Mandate"));     // large at 200%: 3 turns of 134
        Assert.Equal(Turn(NoClose, "Rake"), Turn(slow, "Rake")); // medium: unchanged
    }

    private static long HullLostOnFirstHit(TacticalParams p, int targetFacing)
    {
        var b = Fix(new[] { "Mender" }, new[] { "Mandate" }, p);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetShieldForTest(0, 0);
        b.PutForTest(1, new Tile(0, 0), 0);
        b.PutForTest(0, new Tile(0, -3), targetFacing);
        b.SetBehaviourForTest(1, Behaviour.Defensive);
        b.DrainEvents(null);
        Damage? d = null;
        StepUntil(b, () => (d ??= b.DrainEvents(null).OfType<Damage>().FirstOrDefault(x => x.Target == 0)) != null, 200);
        Assert.NotNull(d);
        return d!.HullLost;
    }

    [Fact] // m7-battle-tactical Step 2b: AftHitDamagePercent
    public void AftHitsScale()
    {
        var aft = NoClose with { AftHitDamagePercent = 150 };
        // the Mender faces north and the Mandate sits 3 tiles south of it: the shooter is in the target's aft cone
        long today = HullLostOnFirstHit(NoClose, 0), more = HullLostOnFirstHit(aft, 0);
        Assert.True(today > 0);
        Assert.InRange(more * 100, today * 149, today * 151);
        // facing the shooter (south): no change
        Assert.Equal(HullLostOnFirstHit(NoClose, 4), HullLostOnFirstHit(aft, 4));
    }

    [Fact] // m7-battle-tactical Step 2b: TacticalDamagePercent
    public void PlayedBattleDamageScale()
    {
        long today = HullLostOnFirstHit(NoClose with { TacticalDamagePercent = 100 }, 4), half = HullLostOnFirstHit(NoClose with { TacticalDamagePercent = 50 }, 4);
        Assert.Equal(50, new TacticalParams().TacticalDamagePercent); // Admiral 2026-12-12: the played battle deals half of today's damage
        Assert.True(today > 0);
        Assert.InRange(half * 100, today * 49, today * 51);
    }

    [Fact] // m7-battle-tactical §10.9 (pace report lever ShieldRegenPercent: regeneration scaled like the damage)
    public void ShieldRegenScale()
    {
        long After(int pct)
        {
            var b = Fix(new[] { "Writ" }, new[] { "Writ" }, NoClose with { ShieldRegenPercent = pct, NoFightTicks = 1_000_000 });
            b.Begin();
            b.SetShieldForTest(0, 0);
            for (int i = 0; i < 10; i++) b.Step(); // one beat: the Writs stand far apart, nobody is hit
            return U(b, 0).Shield;
        }
        Assert.Equal(100, new TacticalParams().ShieldRegenPercent); // DEFAULT 100 = today
        long full = After(100), half = After(50);
        Assert.Equal(TacticalData.Default.Class("Writ").RegenMilli, full);
        Assert.Equal(full / 2, half);
    }

    [Fact] // m7-battle-tactical T107b, §18.4 (Ponytail on #607: a side is never told the id of a killer it does not see)
    public void AnUnseenKillerIsNotNamed()
    {
        // a Shiv (reach 10, sight 6) kills a Decree (sight 6) on one volley; a Wasp (sight 10) beside the Shiv sees the Decree for the
        // Collective; firing reveals nothing here (FiringRevealsTicks 0)
        (int Hand, int Observer) Run(int gap)
        {
            var b = Fix(new[] { "Shiv", "Wasp" }, new[] { "Decree" }, NoClose with { FiringRevealsTicks = 0 });
            b.Begin();
            b.PutForTest(0, new Tile(0, -4), 3);
            b.PutForTest(1, new Tile(-1, -4), 3);
            b.PutForTest(2, new Tile(0, -4 + gap), 0);
            b.SetBehaviourForTest(1, Behaviour.Passive); b.SetBehaviourForTest(2, Behaviour.Passive);
            b.SetShieldForTest(2, 0); b.SetHullForTest(2, 1);
            int hand = -2, obs = -2;
            for (int i = 0; i < 400 && b.Phase == Phase.Running && (hand == -2 || obs == -2); i++)
            {
                b.Step();
                foreach (var d in b.DrainEvents(Side.Hand).OfType<Praedra.Core.TacticalBattle.UnitDestroyed>()) if (d.Unit == 2) hand = d.By;
                foreach (var d in b.DrainEvents(null).OfType<Praedra.Core.TacticalBattle.UnitDestroyed>()) if (d.Unit == 2) obs = d.By;
            }
            return (hand, obs);
        }
        Assert.Equal((-1, 0), Run(9)); // 9 hexes: the Decree never saw the Shiv: its side learns it died, not who did it
        Assert.Equal((0, 0), Run(4));  // 4 hexes: seen, so named
    }

    [Fact] // m7-battle-tactical T107, §6.7 (pace report A: a unit that fires is seen, on its tile, by the side it fired at for FiringRevealsTicks)
    public void FiringRevealsTheShooter()
    {
        // a Shiv (reach 10, sight 6) fires at a Decree 9 hexes south (sight 6); a Wasp (sight 10) beside the Shiv sees the Decree for the Collective
        (int Shot, List<int> Seen, bool MarkerAfter, int UnknownSalvoes) Run(int reveal)
        {
            var b = Fix(new[] { "Shiv", "Wasp" }, new[] { "Decree" }, NoClose with { FiringRevealsTicks = reveal, NoFightTicks = 1_000_000 });
            b.Begin();
            b.PutForTest(0, new Tile(0, -4), 3);
            b.PutForTest(1, new Tile(-1, -4), 3);
            b.PutForTest(2, new Tile(0, 5), 0);
            b.DrainEvents(Side.Hand);
            int shot = -1; var seen = new List<int>(); int unknown = 0;
            for (int i = 0; i < 400 && b.Phase == Phase.Running; i++)
            {
                b.Step();
                foreach (var e in b.DrainEvents(Side.Hand).OfType<Salvo>())
                {
                    if (shot < 0 && e.Target == 2) shot = e.Tick;
                    if (e.Shooter < 0 && e.Tick > shot && e.Tick <= shot + reveal) unknown++; // the first volley lands unseen (an ambush keeps it)
                }
                if (b.View(Side.Hand).Enemies.Any(x => x.Id == 0)) seen.Add(b.Tick);
                if (shot >= 0 && b.Tick >= shot + 40) break; // before its broadside, turned onto the Decree, fires a new first volley
            }
            return (shot, seen, b.View(Side.Hand).Markers.Any(m => m.Id == 0), unknown);
        }
        Assert.Equal(30, new TacticalParams().FiringRevealsTicks); // Admiral 2026-12-13, DEFAULT 3 s
        var on = Run(30);
        Assert.True(on.Shot >= 0);
        Assert.Equal(0, on.UnknownSalvoes);                              // while revealed the target's side sees who shoots it
        Assert.DoesNotContain(on.Seen, t => t <= on.Shot);               // not seen before the shot
        Assert.Contains(on.Shot + 2, on.Seen);                           // seen from the next sight update (orders and sight run before guns)
        Assert.Contains(on.Shot + 30, on.Seen);
        Assert.DoesNotContain(on.Seen, t => t > on.Shot + 32);           // then out of sight again
        Assert.True(on.MarkerAfter);                                     // a last-seen marker where it fired from
        var off = Run(0);
        Assert.True(off.Shot >= 0);
        Assert.Empty(off.Seen);                                          // switch off: never seen
    }

    // ---------------------------------------------------------------- closing field fixes from play (Admiral 2026-12-12)

    private static int StraightRun(Tile a, int sublight)
    {
        int cost = Field.Steps(a, new Tile(0, 0)) * 1200, speed = 20 + 10 * sublight; // hex steps, all 1,200
        return (cost + speed - 1) / speed;
    }

    [Fact] // m7-battle-tactical T59
    public void QuietClockStartsAtSightingOrTravelAllowance()
    {
        // a) no sighting: the slowest deployed ship's straight run to the centre tile + 300 ticks; the Bond (sublight 2) sets it, not the Writ (3)
        var b = Fix(new[] { "Writ", "Bond" }, new[] { "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand);
        int expect = Math.Max(StraightRun(U(b, 0).Anchor, 3), StraightRun(U(b, 1).Anchor, 2)) + 300;
        Assert.Equal(expect, b.ClockStartForTest(Side.Collective));
        Assert.True(StraightRun(U(b, 1).Anchor, 2) > StraightRun(U(b, 0).Anchor, 3));
        Assert.Equal(900 + expect, b.View(Side.Collective).TicksToClose[(int)Side.Collective]);

        // b) the attacker sees an enemy before that: the clock starts at the sighting
        var c = Fix(new[] { "Writ" }, new[] { "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand);
        c.Begin();
        foreach (int id in new[] { 0, 1 }) c.SetBehaviourForTest(id, Behaviour.Passive);
        c.PutForTest(0, new Tile(0, -13), 3);
        c.PutForTest(1, new Tile(0, 15), 0);
        for (int i = 0; i < 100; i++) c.Step();
        Assert.True(c.ClockStartForTest(Side.Collective) > 100);
        c.SetBehaviourForTest(1, Behaviour.Defensive); // no stealth: seen within sight
        c.PutForTest(1, new Tile(0, -10), 0);
        c.Step();
        Assert.True(c.SeenForTest(Side.Collective, 1));
        Assert.Equal(100, c.ClockStartForTest(Side.Collective));
        var ev = new List<TacticalEvent>();
        c.PutForTest(1, new Tile(0, 15), 0); // gone out of sight again: the clock keeps its start
        while (c.Phase == Phase.Running && c.Tick <= 1000) { c.Step(); ev.AddRange(c.DrainEvents(null)); }
        Assert.Equal(1000, ev.OfType<RowClosed>().First().Tick);
    }

    [Fact] // m7-battle-tactical T60
    public void HidingEndsAfterClosing()
    {
        TB Stall(TacticalParams p)
        {
            var b = Fix(new[] { "Writ" }, new[] { "Writ" }, p, owner: Side.Hand);
            b.Begin();
            foreach (int id in new[] { 0, 1 }) b.SetBehaviourForTest(id, Behaviour.Passive);
            b.PutForTest(0, new Tile(0, 0), 3);   // the attacker on the centre row, which never closes
            b.PutForTest(1, new Tile(0, 15), 0);  // the defender hides on its edge row, passive
            b.SetDebrisForTest(new[] { new Tile(0, 8) }); // a debris tile on the line between them
            return b;
        }
        var b = Stall(new TacticalParams { NoFightTicks = 1_000_000 });
        int c = b.ClockStartForTest(Side.Collective) + 900, full = c + 50 * 14; // R = 15: the 15th row closes 14 steps after the first
        var ev = new List<TacticalEvent>();
        while (b.Phase == Phase.Running && b.Tick <= full + 1) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
        Assert.Equal(15, b.View(Side.Hand).ClosedRows[(int)Side.Collective]);
        var h = Assert.Single(ev.OfType<HidingEnded>());
        Assert.Equal(full, h.Tick);
        // both sides see each other although the defender is passive and a debris tile is on the line; the views say so
        Assert.True(b.SeenForTest(Side.Collective, 1));
        Assert.True(b.SeenForTest(Side.Hand, 0));
        Assert.True(b.View(Side.Hand).HidingEnded);
        // debris still blocks shots: a defensive Writ (reach 2) next to the debris does not fire through it
        b.SetBehaviourForTest(1, Behaviour.Defensive);
        b.PutForTest(0, new Tile(0, 7), 3);
        b.PutForTest(1, new Tile(0, 9), 0);
        b.DrainEvents(null);
        for (int i = 0; i < 30; i++) b.Step();
        Assert.True(b.SeenForTest(Side.Hand, 0));
        Assert.DoesNotContain(b.DrainEvents(null), e => e is Salvo);
        // switch off: no reveal
        var off = Stall(new TacticalParams { HidingEndsAfterClosing = false });
        var ev2 = new List<TacticalEvent>();
        while (off.Phase == Phase.Running && off.Tick <= full + 100) { off.Step(); ev2.AddRange(off.DrainEvents(null)); }
        Assert.DoesNotContain(ev2, e => e is HidingEnded);
        Assert.False(off.SeenForTest(Side.Collective, 1));
    }

    [Fact] // m7-battle-tactical T118, §7.5 (Admiral on #610: a single ship ordered to a free tile ends on that tile)
    public void AShipOrderedToATileAnOwnShipIsCrossingWaitsAndEndsOnIt()
    {
        // the screen's orders script, in the engine: the Hand defends (field 3, seed 1, 8% debris) against the scripted Collective; a Mandate set
        // Aggressive crosses the tile the Writ is then ordered to, and stands on it a while. Before the fix the Writ ended one hex off
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Mandate", "Mandate", "Writ", "Warrant"), Collective = S(Commander.Scripted, "Rake", "Rake", "Shiv", "Wasp"),
            Owner = Side.Hand, FieldSeed = 3, BattleSeed = 1, DebrisPercent = 8, Diameter = 20,
        });
        var own = b.View(Side.Hand).Own.OrderBy(u => u.Id).ToList();
        int mandate = own[1].Id, writ = own[2].Id;
        b.Begin();
        b.Submit(Side.Hand, new SetBehaviourOrder(new[] { mandate }, Behaviour.Aggressive));
        for (int i = 0; i < 6; i++) b.Step();
        var goal = new Tile(-3, 7);
        Assert.Equal(new Tile(-1, 9), b.View(Side.Hand).Own.Single(u => u.Id == writ).Anchor);
        b.Submit(Side.Hand, new MoveOrder(new[] { writ }, new[] { goal }, 5));
        bool crossed = false;
        UnitView w = null!;
        for (int i = 0; i < 1200; i++)
        {
            b.Step();
            crossed |= b.View(Side.Hand).Own.Single(u => u.Id == mandate).Tiles.Contains(goal);
            w = b.View(Side.Hand).Own.Single(u => u.Id == writ);
            if (w.Order != OrderKind.Move && w.TurnFrom == w.TurnTo) break;
        }
        Assert.True(crossed); // the Mandate did stand on the Writ's goal on its way
        Assert.Equal(goal, w.Anchor);
        Assert.Equal(5, w.Facing);
    }

    [Theory] // m7-battle-tactical T121 (Admiral 2026-12-13: a Defensive ship never sits and dies without replying; the screen lead's First battle)
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void DefensiveShipsCloseOnAnOutRangingAttackerAndReply(int seed, bool selfDefence)
    {
        // three Defensive Mandates (reach 6) with no orders; a Grudge (reach 8) parks 7 steps away and fires. Sight is stretched to 12 so both
        // see each other without a spotter: the Mandates see their attacker and cannot reach it from where they stand
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var p = new TacticalParams { SelfDefence = selfDefence, SightBase = 12 };
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p);
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Mandate", "Mandate", "Mandate"), Collective = S(Commander.Player, "Grudge"),
            FieldSeed = (ulong)seed, BattleSeed = (ulong)seed, DebrisPercent = 0, Diameter = 24,
        }, data, p);
        b.Begin();
        Assert.All(b.View(Side.Hand).Own, u => Assert.Equal(Behaviour.Defensive, u.Behaviour)); // the player's default stays Defensive (Admiral)
        int g = b.View(Side.Collective).Own.Single().Id;
        var hand = b.View(Side.Hand).Own.Select(u => u.Id).ToHashSet();
        var anchors = b.View(Side.Hand).Own.Select(u => u.Anchor).ToList();
        var goal = Enumerable.Range(-11, 24).Select(y => new Tile(0, -y)).First(t => anchors.Min(a => Field.Steps(a, t)) == 7);
        b.Submit(Side.Collective, new MoveOrder(new[] { g }, new[] { goal }));
        int unanswered = 0, worst = 0, replies = 0;
        for (int i = 0; i < 1800 && b.Phase == Phase.Running; i++)
        {
            b.Step();
            foreach (var sv in b.DrainEvents(null).OfType<Salvo>())
            {
                if (sv.Shooter == g && hand.Contains(sv.Target)) worst = Math.Max(worst, ++unanswered);
                else if (hand.Contains(sv.Shooter) && sv.Target == g) { unanswered = 0; replies++; }
            }
        }
        if (!selfDefence) { Assert.Equal(0, replies); Assert.True(worst >= 5); return; } // the gap the rule closes: they sit and take it
        Assert.True(replies > 0, "the Mandates never replied");
        Assert.True(worst <= 2, $"the Grudge fired {worst} salvoes in a row unanswered");
    }

    [Theory] // m7-battle-tactical T121b (Ponytail on #609: self-defence under real fog; an unseen shooter, lost sight, the way back to post)
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void SelfDefenceNeedsASeenAttackerAndEndsAtItsPost(int seed, bool reveals)
    {
        // default sight (Mandate 6, Wasp 10): three Defensive Mandates; a Grudge (reach 8) is put 7 steps from the nearest, out of their
        // sight, and a Passive Wasp 9 steps out spots for it. reveals false (FiringRevealsTicks 0): the Mandates never see who hits them, so
        // they never move (an unseen shooter is no self-defence target). reveals true (the default): firing shows the Grudge, the Mandates
        // close; then both Collective ships go Passive and fly off: once the Grudge is out of sight no Mandate keeps an Attack (no chase), and
        // after the quiet time each is back on the tile it stood on, its view no longer flagged
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var p = reveals ? new TacticalParams() : new TacticalParams { FiringRevealsTicks = 0 };
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Mandate", "Mandate", "Mandate"), Collective = S(Commander.Player, "Grudge", "Wasp"),
            FieldSeed = (ulong)seed, BattleSeed = (ulong)seed, DebrisPercent = 0, Diameter = 30,
        }, null, p);
        b.Begin();
        const int grudge = 0, wasp = 1; // ids: the Collective's capital ships first, then the Hand's
        var hand = b.View(Side.Hand).Own.Select(u => u.Id).ToList();
        var posts = b.View(Side.Hand).Own.ToDictionary(u => u.Id, u => u.Anchor);
        int Near(Tile t) => posts.Values.Min(a => Field.Steps(a, t));
        var line = Enumerable.Range(-14, 29).Select(y => new Tile(0, y)).OrderBy(t => Field.Steps(t, new Tile(0, 0))).ToList();
        var gt = line.First(t => Near(t) == 7);
        var wt = line.Where(t => Near(t) == 9).OrderBy(t => Field.Steps(t, gt)).First();
        b.PutForTest(grudge, gt, 0);
        b.PutForTest(wasp, wt, 0);
        b.SetBehaviourForTest(wasp, Behaviour.Passive);
        Assert.Empty(b.View(Side.Hand).Enemies); // the Mandates see neither
        b.Submit(Side.Collective, new AttackOrder(new[] { grudge }, hand.OrderBy(h => Field.Steps(posts[h], gt)).First()));
        int hits = 0, flagged = 0;
        bool moved = false;
        for (int i = 0; i < 600 && b.Phase == Phase.Running; i++)
        {
            b.Step();
            hits += b.DrainEvents(null).OfType<Salvo>().Count(sv => sv.Shooter == grudge && hand.Contains(sv.Target) && sv.Hits > 0);
            var own = b.View(Side.Hand).Own;
            if (own.Any(u => u.SelfDefence)) flagged++;
            if (own.Any(u => u.Anchor != posts[u.Id])) moved = true;
            if (reveals && flagged > 0 && i > 300) break;
        }
        Assert.True(hits > 0, "the Grudge never hit"); // the case is not empty: the Mandates are being hit
        if (!reveals)
        {
            Assert.Equal(0, flagged);
            Assert.False(moved, "a Mandate moved on an unseen shooter");
            Assert.All(b.View(Side.Hand).Own, u => Assert.Equal(OrderKind.None, u.Order));
            return;
        }
        Assert.True(flagged > 0 && moved, "the Mandates never closed on a seen attacker");
        // both Collective ships stop firing and leave towards the far side
        var away = line.Where(t => Near(t) >= 16 && Field.Steps(t, gt) < Field.Steps(t, posts.Values.First())).OrderBy(t => Near(t)).Last();
        b.SetBehaviourForTest(grudge, Behaviour.Passive);
        b.Submit(Side.Collective, new MoveOrder(new[] { grudge, wasp }, new[] { away }));
        int unseenTicks = 0, chase = 0, home = -1;
        for (int i = 0; i < 1200 && b.Phase == Phase.Running; i++)
        {
            b.Step();
            b.DrainEvents(null);
            var v = b.View(Side.Hand);
            bool unseen = v.Enemies.All(e => e.Id != grudge);
            unseenTicks = unseen ? unseenTicks + 1 : 0;
            if (unseenTicks > 10 && v.Own.Any(u => u.Order == OrderKind.Attack)) chase++; // one beat to notice
            if (home < 0 && unseenTicks > 0 && v.Own.All(u => u.Anchor == posts[u.Id] && u.Order == OrderKind.None && !u.SelfDefence && (u.Path == null || u.Path.Count == 0))) home = b.Tick;
        }
        Assert.Equal(0, chase);
        Assert.True(home > 0, "the Mandates never went back to their posts");
    }

    [Theory] // m7-battle-tactical T121d (the self-defence levers, Ponytail on #609; Admiral 2026-12-13: SelfDefenceOnOwnGround DEFAULT off)
    [InlineData(0, false, false)] // defaults, open field: they close (T121)
    [InlineData(1, false, false)] // leash 1: none goes more than 1 step from where its defence began
    [InlineData(0, false, true)]  // defaults, the Hand at home: the Mandates keep their posts
    [InlineData(0, true, true)]   // own-ground lever on, the Hand at home: they close as in the open
    public void SelfDefenceLeversLeashAndOwnGround(int leash, bool ownGround, bool handHome)
    {
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var p = new TacticalParams { SightBase = 12, SelfDefenceLeashSteps = leash, SelfDefenceOnOwnGround = ownGround };
        if (!ownGround) Assert.Equal(new TacticalParams().SelfDefenceOnOwnGround, ownGround); // the DEFAULT (Admiral: off)
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p);
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Mandate", "Mandate", "Mandate"), Collective = S(Commander.Player, "Grudge"),
            FieldSeed = 1, BattleSeed = 1, DebrisPercent = 0, Diameter = 24, Owner = handHome ? Side.Hand : null,
        }, data, p);
        if (b.Phase != Phase.Running) b.Begin();
        int g = b.View(Side.Collective).Own.Single().Id;
        var start = b.View(Side.Hand).Own.ToDictionary(u => u.Id, u => u.Anchor);
        var goal = Enumerable.Range(-11, 24).Select(y => new Tile(0, -y)).First(t => start.Values.Min(a => Field.Steps(a, t)) == 7);
        b.Submit(Side.Collective, new MoveOrder(new[] { g }, new[] { goal }));
        int far = 0, hits = 0;
        for (int i = 0; i < 1200 && b.Phase == Phase.Running; i++)
        {
            b.Step();
            hits += b.DrainEvents(null).OfType<Salvo>().Count(sv => sv.Shooter == g && sv.Hits > 0);
            foreach (var u in b.View(Side.Hand).Own) far = Math.Max(far, Field.Steps(u.Anchor, start[u.Id]));
        }
        Assert.True(hits > 0, "the Grudge never hit");
        if (!ownGround && handHome) Assert.Equal(0, far);
        else if (leash > 0) Assert.InRange(far, 1, leash + 1); // it may finish the step under way when the leash is reached
        else Assert.True(far >= 1, "the Mandates never closed");
    }

    [Fact] // m7-battle-tactical T121c (an order of its own given under fire wins over self-defence until the ship is quiet again)
    public void AStopUnderFireHoldsUntilTheShipIsQuiet()
    {
        // the T121 fixture: the Mandates close on the Grudge; the player stops them while the Grudge still fires. They stay stopped (before
        // the rule the reflex came back the next beat: a ship stopped by its admiral crept on). The Grudge goes quiet, then fires again
        // after the quiet time: that is a new attack, and the Mandates close once more
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var p = new TacticalParams { SightBase = 12 };
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p);
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Mandate", "Mandate", "Mandate"), Collective = S(Commander.Player, "Grudge"),
            FieldSeed = 1, BattleSeed = 1, DebrisPercent = 0, Diameter = 24,
        }, data, p);
        b.Begin();
        int g = b.View(Side.Collective).Own.Single().Id;
        var hand = b.View(Side.Hand).Own.Select(u => u.Id).ToList();
        var anchors = b.View(Side.Hand).Own.Select(u => u.Anchor).ToList();
        var goal = Enumerable.Range(-11, 24).Select(y => new Tile(0, -y)).First(t => anchors.Min(a => Field.Steps(a, t)) == 7);
        b.Submit(Side.Collective, new MoveOrder(new[] { g }, new[] { goal }));
        bool Closing() => b.View(Side.Hand).Own.Any(u => u.SelfDefence && u.Order == OrderKind.Attack);
        for (int i = 0; i < 1800 && b.Phase == Phase.Running && !Closing(); i++) b.Step();
        Assert.True(Closing(), "the Mandates never closed");
        Assert.All(b.View(Side.Hand).Own.Where(u => u.SelfDefence && u.Order == OrderKind.Attack), u => Assert.True(u.OrderAuto)); // the ship's own move
        var stopped = b.View(Side.Hand).Own.Where(u => u.SelfDefence).Select(u => u.Id).ToHashSet(); // each was under fire when stopped
        b.Submit(Side.Hand, new StopOrder(hand));
        for (int i = 0; i < 50; i++) b.Step(); // a stop finishes the step under way to the next tile
        var held = b.View(Side.Hand).Own.ToDictionary(u => u.Id, u => u.Anchor);
        int hitsWhileStopped = 0;
        for (int i = 0; i < 150 && b.Phase == Phase.Running; i++) // 15 s
        {
            b.Step();
            hitsWhileStopped += b.DrainEvents(null).OfType<Salvo>().Count(sv => sv.Shooter == g && sv.Hits > 0);
            // a Mandate not yet hit when the stop came defends itself once hit (the rule is per ship; Passive holds a ship whatever comes)
            Assert.All(b.View(Side.Hand).Own.Where(u => stopped.Contains(u.Id)), u => { Assert.Equal(held[u.Id], u.Anchor); Assert.NotEqual(OrderKind.Attack, u.Order); });
        }
        Assert.True(hitsWhileStopped > 0, "the Grudge stopped firing, so the stop was never tested");
        // quiet: the Grudge holds its fire for longer than the quiet time; nobody moves (the stop forgot the post)
        b.Submit(Side.Collective, new SetBehaviourOrder(new[] { g }, Behaviour.Passive));
        b.Submit(Side.Collective, new StopOrder(new[] { g }));
        for (int i = 0; i < p.SelfDefenceQuietTicks + 20 && b.Phase == Phase.Running; i++) b.Step();
        held = b.View(Side.Hand).Own.ToDictionary(u => u.Id, u => u.Anchor);
        // a new attack after the quiet time: self-defence again (the Mandates moved nearer while stopped, so the Grudge first backs off)
        var far = Enumerable.Range(-11, 24).Select(y => new Tile(0, -y)).First(t => held.Values.Min(a => Field.Steps(a, t)) == 7);
        b.Submit(Side.Collective, new MoveOrder(new[] { g }, new[] { far }));
        for (int i = 0; i < 300 && b.Phase == Phase.Running; i++) b.Step();
        b.Submit(Side.Collective, new SetBehaviourOrder(new[] { g }, Behaviour.Defensive));
        b.Submit(Side.Collective, new AttackOrder(new[] { g }, hand[0]));
        bool again = false;
        for (int i = 0; i < 600 && b.Phase == Phase.Running && !again; i++) { b.Step(); again = Closing(); }
        Assert.True(again, "a new attack after the quiet time did not bring self-defence back");
    }

    [Theory] // m7-battle-tactical T120 (Admiral 2026-12-13: one outcome class by cost, one test per class, the 10% even band at its edges)
    [InlineData(10, 100, 50, false, false, TacticalOutcome.Victory)]          // enemy lost half: we lost less
    [InlineData(50, 100, 50, true, false, TacticalOutcome.Victory)]           // equal loss is still a plain victory
    [InlineData(60, 100, 50, false, false, TacticalOutcome.CostlyVictory)]    // enemy lost half, we lost more
    [InlineData(10, 100, 20, true, false, TacticalOutcome.EnemyDrivenOff)]    // it left under half, having lost more than we did
    [InlineData(20, 100, 20, true, false, TacticalOutcome.EnemyWithdrew)]     // it left under half, as much lost as ours
    [InlineData(30, 100, 10, true, false, TacticalOutcome.EnemyWithdrewWinningExchange)] // it left having won the exchange
    [InlineData(0, 100, 0, true, true, TacticalOutcome.EnemyRefused)]         // it left before contact
    [InlineData(5, 100, 0, true, true, TacticalOutcome.EnemyRefused)]         // refused, even if it hurt us on the way out unseen
    [InlineData(5, 100, 10, true, true, TacticalOutcome.EnemyDrivenOff)]      // a refusal that cost it more is a drive-off
    // the even band (Admiral: within 10% of the larger loss is an even exchange; both zero is even)
    [InlineData(55, 100, 50, false, false, TacticalOutcome.Victory)]          // 5 over 55: inside the band
    [InlineData(56, 100, 50, false, false, TacticalOutcome.CostlyVictory)]    // 6 over 56: beyond it
    [InlineData(20, 100, 22, true, false, TacticalOutcome.EnemyWithdrew)]     // 2 of 22: even
    [InlineData(20, 100, 23, true, false, TacticalOutcome.EnemyDrivenOff)]    // 3 of 23: driven off
    [InlineData(22, 100, 20, true, false, TacticalOutcome.EnemyWithdrew)]     // 2 of 22: even
    [InlineData(23, 100, 20, true, false, TacticalOutcome.EnemyWithdrewWinningExchange)] // 3 of 23: it won the exchange
    [InlineData(10, 100, 9, true, false, TacticalOutcome.EnemyWithdrew)]      // exactly 10% of the larger: still even
    [InlineData(0, 100, 0, true, false, TacticalOutcome.EnemyWithdrew)]       // both zero after contact: even
    public void TheOutcomeIsClassedByCost(long ownLost, long enemyStart, long enemyLost, bool enemyLeft, bool refused, TacticalOutcome want)
    {
        var o = TacticalOutcomes.ForHolder(ownLost, enemyStart, enemyLost, enemyLeft, refused);
        Assert.Equal(want, o);
        Assert.Equal(want is TacticalOutcome.Victory or TacticalOutcome.CostlyVictory or TacticalOutcome.EnemyDrivenOff, o.IsWin());
        var m = TacticalOutcomes.Mirror(o);
        Assert.False(m.IsWin());
        Assert.NotEqual(TacticalOutcome.Indecisive, m);
    }

    [Fact] // m7-battle-tactical T120b (the result carries the class: a one-sided battle, a raid that leaves, and the cap)
    public void TheResultCarriesTheOutcomeForBothSides()
    {
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var one = TB.Create(new TacticalSetup { Hand = S(Commander.Scripted, "Mandate", "Mandate", "Decree", "Decree"), Collective = S(Commander.None, "Wasp"),
            FieldSeed = 1, BattleSeed = 1, DebrisPercent = 0 }).Run();
        Assert.Equal(TacticalOutcome.Victory, one.Outcome[(int)Side.Hand]);
        Assert.Equal(TacticalOutcome.Defeat, one.Outcome[(int)Side.Collective]);
        Assert.Equal(one.CostStart[(int)Side.Collective], one.CostLost[(int)Side.Collective]);
        // every outcome a computer battle produces agrees with its own numbers
        for (int seed = 1; seed <= 12; seed++)
        {
            var r = TB.Create(new TacticalSetup { Hand = S(Commander.Computer, "Mandate", "Decree", "Decree", "Writ", "Writ"),
                Collective = S(Commander.Computer, "Rake", "Rake", "Grudge", "Wasp"), FieldSeed = (ulong)seed, BattleSeed = (ulong)seed, DebrisPercent = 8 }).Run();
            for (int s = 0; s < 2; s++)
            {
                var o = r.Outcome[s];
                if (o == TacticalOutcome.Indecisive) { Assert.True(r.Outcome[1 - s] == TacticalOutcome.Indecisive); continue; }
                Assert.Equal(TacticalOutcomes.Mirror(o) == r.Outcome[1 - s] ? o : TacticalOutcomes.Mirror(r.Outcome[1 - s]), o);
                if (o.IsWin()) Assert.True(r.CostLost[1 - s] * 2 >= r.CostStart[1 - s] || TacticalOutcomes.MoreThan(r.CostLost[1 - s], r.CostLost[s], 10));
            }
            Assert.False(r.Outcome[0].IsWin() && r.Outcome[1].IsWin());
        }
    }

    [Fact] // m7-battle-tactical T118b (Ponytail on #609: two own ships ordered onto each other's tiles never wait on each other for good)
    public void TwoShipsOrderedOntoEachOthersTilesBothFinish()
    {
        static SideSetup S(Commander c, params string[] ships) => new(new[] { new FleetSetup(ships.Select(x => new ShipSetup(x)).ToList(), 40) }, c);
        var b = TB.Create(new TacticalSetup
        {
            Hand = S(Commander.Player, "Decree", "Decree", "Decree"), Collective = S(Commander.None, "Wasp"),
            Owner = Side.Hand, FieldSeed = 3, BattleSeed = 1, DebrisPercent = 0, Diameter = 24,
        });
        b.Begin();
        var own = b.View(Side.Hand).Own.OrderBy(u => u.Id).ToList();
        var (a, c) = (own[0], own[1]);
        b.Submit(Side.Hand, new MoveOrder(new[] { a.Id }, new[] { c.Anchor }));
        b.Submit(Side.Hand, new MoveOrder(new[] { c.Id }, new[] { a.Anchor }));
        int done = -1;
        for (int i = 0; i < 600 && done < 0; i++)
        {
            b.Step();
            var v = b.View(Side.Hand).Own;
            if (v.Single(u => u.Id == a.Id).Order != OrderKind.Move && v.Single(u => u.Id == c.Id).Order != OrderKind.Move) done = i;
        }
        Assert.True(done >= 0, "the two ships still wait on each other after 60 s");
        var end = b.View(Side.Hand).Own;
        // each ends on its goal or as near it as the other ship leaves room (a parked ship holds its tile)
        Assert.True(Field.Steps(end.Single(u => u.Id == a.Id).Anchor, c.Anchor) <= 2);
        Assert.True(Field.Steps(end.Single(u => u.Id == c.Id).Anchor, a.Anchor) <= 2);
    }

    [Fact] // m7-battle-tactical T61 (the screen lead's stall replay: Hand attacks a Collective system, field 3, seed 2)
    public void StallReplayEndsBeforeTheCap()
    {
        TacticalResult Play(bool hidingEnds)
        {
            var setup = new TacticalSetup
            {
                Hand = Side_(Commander.None, "Mandate", "Mandate", "Decree", "Decree", "Warrant", "Warrant", "Writ", "Writ", "Statute", "Edict"),
                Collective = Side_(Commander.Scripted, "Barricade", "Rake", "Rake", "Shiv", "Shiv", "Homeward", "Wasp", "Dodger"),
                Owner = Side.Collective, FieldSeed = 3, BattleSeed = 2,
            };
            var b = TB.Create(setup, null, new TacticalParams { HidingEndsAfterClosing = hidingEnds });
            b.Begin();
            var hand = b.View(Side.Hand).Own.Select(u => u.Id).ToList();
            b.Submit(Side.Hand, new SetBehaviourOrder(hand, Behaviour.Aggressive));
            b.Submit(Side.Hand, new MoveOrder(hand, new[] { new Tile(0, 0) }));
            return b.Run();
        }
        Assert.True(Play(false).EndedByCap); // the stall as the screen saw it
        var r = Play(true);
        Assert.False(r.EndedByCap);
        Assert.True(r.FirstShotTick >= 0);
    }

    // ---------------------------------------------------------------- the approach fix (Admiral review of Step 2b)

    private static TB Line(TacticalParams p, int n, out List<int> ids, string target = "Mender")
    {
        // n Decrees of the Hand in a row at y 0 facing north; a passive Mender of the Collective 12 tiles north, seen (shield down)
        var b = Fix(new[] { target }, Enumerable.Repeat("Decree", n).ToArray(), p);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetShieldForTest(0, 0);
        b.PutForTest(0, new Tile(0, -12), 3);
        ids = Enumerable.Range(1, n).ToList();
        for (int i = 0; i < n; i++) b.PutForTest(1 + i, new Tile(2 * i - (n - 1), 0), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(-(n - 1), 0) })); // a no-op order to let sight update
        for (int i = 0; i < 3; i++) b.Step();
        return b;
    }

    [Fact] // m7-battle-tactical T62
    public void AttackersTakeTheirOwnFiringTiles()
    {
        foreach (bool spread in new[] { true, false })
        {
            var b = Line(NoClose with { AttackSpread = spread }, 6, out var ids, "Barricade"); // a hull that lives through the first beats
            for (int i = 0; i < ids.Count; i++) b.PutForTest(ids[i], new Tile(0, 2 * i), 0); // a column: every ship's nearest firing tile is the same
            b.PutForTest(0, new Tile(0, -6), 3);
            b.SetHitsForTest(0, 1, 4); // its guns out of action (fixture)
            b.SetBehaviourForTest(0, Behaviour.Defensive); // seen by the column's head (Decree sight 6)
            b.Step();
            Assert.True(b.SeenForTest(Side.Hand, 0));
            foreach (int id in ids) b.SetBehaviourForTest(id, Behaviour.Defensive);
            b.Submit(Side.Hand, new AttackOrder(ids, 0));
            StepUntil(b, () => b.Tick % 10 == 1, 20);
            var ends = ids.Select(id => U(b, id)).Select(u => u.Path is { Count: > 0 } path ? path[^1] : u.Anchor).ToList();
            string info = string.Join(" ; ", ids.Select(id => $"{U(b, id).Anchor} {U(b, id).Order} -> {ends[id - 1]}"));
            Assert.True(ids.Skip(1).All(id => U(b, id).Path is { Count: > 0 }), info); // the ships behind the head plan a way forward
            if (spread) Assert.True(ends.Count == ends.Distinct().Count(), info); // no two plan the same tile
            else Assert.True(ends.Distinct().Count() < ends.Count, info);         // the first slice's approach shared goal tiles
        }
    }

    [Fact] // m7-battle-tactical T63
    public void GroupMoveDoesNotQueue()
    {
        var b = Line(NoClose, 8, out var ids);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.PutForTest(0, new Tile(14, 0), 0); // out of the way
        b.Submit(Side.Hand, new MoveOrder(ids, new[] { new Tile(0, 9) }));
        b.Step();
        var arrived = new Dictionary<int, int>();
        StepUntil(b, () =>
        {
            foreach (int id in ids) if (!arrived.ContainsKey(id) && U(b, id).Order == OrderKind.None) arrived[id] = b.Tick;
            return arrived.Count == ids.Count;
        }, 3000);
        Assert.Equal(ids.Count, arrived.Count);
        Assert.Equal(ids.Count, ids.Select(id => U(b, id).Anchor).Distinct().Count());
        Assert.True(arrived.Values.Max() - arrived.Values.Min() <= 60, $"arrivals spread over {arrived.Values.Max() - arrived.Values.Min()} ticks"); // keeps its shape
    }

    [Fact] // m7-battle-tactical T64
    public void GroupPlacementUsesOnlyKnownDebris()
    {
        // two Writs of the Hand (a neutral field) move as a group; one member's place falls on a debris tile the Hand does not know
        var b = Fix(new[] { "Mender" }, new[] { "Writ", "Writ" }, NoClose);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.PutForTest(0, new Tile(14, 0), 0);
        b.PutForTest(1, new Tile(-1, 12), 0);
        b.PutForTest(2, new Tile(1, 12), 0);
        b.SetDebrisForTest(new[] { new Tile(1, -2) });  // 14 rows away: not known to the Hand (no owner)
        b.Step();
        b.Submit(Side.Hand, new MoveOrder(new[] { 1, 2 }, new[] { new Tile(-1, -2) }));
        b.Step();
        var path = U(b, 2).Path!;
        Assert.Equal(new Tile(1, -2), path[^1]); // the group's place is not steered around the unknown rock
        var ev = new List<TacticalEvent>();
        StepUntil(b, () => { ev.AddRange(b.DrainEvents(Side.Hand)); return U(b, 2).Order == OrderKind.None; }, 3000);
        Assert.Contains(ev, e => e is DebrisFound d && d.Unit == 2); // found by sight on the way: a notice, then a new plan
        Assert.NotEqual(new Tile(1, -2), U(b, 2).Anchor);
    }

    [Fact] // m7-battle-tactical T64 (Ponytail on #575): the screen's move preview places a group on known debris only, as the order does
    public void PreviewMoveUsesOnlyKnownDebris()
    {
        var b = Fix(new[] { "Mender" }, new[] { "Writ", "Writ" }, NoClose);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.PutForTest(0, new Tile(14, 0), 0);
        b.PutForTest(1, new Tile(-1, 12), 0);
        b.PutForTest(2, new Tile(1, 12), 0);
        b.SetDebrisForTest(new[] { new Tile(1, -2) }); // an unseen rock where member 2's place falls
        b.Step();
        var ghost = b.PreviewMove(Side.Hand, new[] { 1, 2 }, new Tile(-1, -2));
        Assert.Contains((2, new Tile(1, -2)), ghost); // no hint of the rock in the preview
        b.Submit(Side.Hand, new MoveOrder(new[] { 1, 2 }, new[] { new Tile(-1, -2) }));
        b.Step();
        Assert.Equal(new Tile(1, -2), U(b, 2).Path![^1]); // the preview matches the order
    }

    [Fact] // m7-battle-tactical §10.8: the played-battle scale applies after the deflection test (Development lead's finding on #574)
    public void ScaleAppliesAfterDeflection()
    {
        // a shooter whose every non-laser battery clears the target's deflection on its full shot, and a damage percent that pushes every scaled shot under it:
        // the old order (scale, then test deflection) turned every shot into a blank; the rule order lands them on the shield
        var d = TacticalData.Default;
        (TClass S, TClass T, int Pct)? pick = null;
        foreach (var t in d.Classes.Where(c => !c.IsSquadron && c.DeflectionMilli > 0 && c.ShieldPoolMilli > 0).OrderBy(c => c.Index))
            foreach (var sc in d.Classes.Where(c => !c.IsSquadron && c.Side != t.Side).OrderBy(c => c.Index))
            {
                var xs = sc.Batteries.Where(b => b.Weapon != WeaponKind.LaserCannon).Select(b => b.ShotMilli * d.Weapon(b.Weapon).VsShield / Milli.One).ToList();
                if (pick != null || xs.Count == 0 || xs.Min() <= t.DeflectionMilli) continue;
                long p0 = t.DeflectionMilli * 100 / xs.Max();
                if (p0 >= 1 && p0 < 100) pick = (sc, t, (int)p0);
            }
        Assert.NotNull(pick);
        var (shooter, target, pct) = pick!.Value;
        var bat = shooter.Batteries.Where(b => b.Weapon != WeaponKind.LaserCannon).MinBy(b => b.Reach)!;
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.None, target.Side == 1 ? target.Name : shooter.Name),
            Hand = Side_(Commander.None, target.Side == 1 ? shooter.Name : target.Name), Diameter = 30, DebrisPercent = 0,
        };
        var b2 = TB.Create(setup, null, NoClose with { TacticalDamagePercent = pct });
        int ti = target.Side == 1 ? 0 : 1, si = 1 - ti;
        b2.PutForTest(si, new Tile(0, 0), 0);
        b2.PutForTest(ti, new Tile(0, -Math.Min(bat.Reach, 4)), 3);
        b2.SetBehaviourForTest(ti, Behaviour.Passive);
        b2.SetBehaviourForTest(si, Behaviour.Defensive);
        b2.DrainEvents(null);
        var ev = new List<TacticalEvent>();
        for (int i = 0; i < 400 && !ev.Any(e => e is Damage dm && dm.Target == ti && dm.ShieldLost > 0); i++) { b2.Step(); ev.AddRange(b2.DrainEvents(null)); }
        // shots that clear deflection on their full value reach the shield at the scaled value
        Assert.Contains(ev, e => e is Damage dm && dm.Target == ti && dm.ShieldLost > 0);
    }

    // ---------------------------------------------------------------- round 2c (Admiral review of #578)

    [Fact] // m7-battle-tactical T65: neither side plans, claims or moves first by id; the leading side alternates
    public void TurnOrderAlternatesSides()
    {
        var b = Fix(new[] { "Rake", "Rake" }, new[] { "Decree", "Decree" });
        Assert.Equal(new[] { 2, 0, 3, 1 }, b.TurnOrderForTest()); // tick 0: the Hand leads
        b.Step();
        Assert.Equal(new[] { 0, 2, 1, 3 }, b.TurnOrderForTest()); // tick 1: the Collective leads
        var off = Fix(new[] { "Rake", "Rake" }, new[] { "Decree", "Decree" }, NoClose with { AlternateSideOrder = false });
        Assert.Equal(new[] { 0, 1, 2, 3 }, off.TurnOrderForTest());
    }

    /// <summary>A Rake (broadside 120 v fore 70) attacks a passive Mandate seen by a Wasp; the Rake's facing on the tick it first has the target
    /// within its planned range.</summary>
    private static (int Facing, int Toward) EnterReach(bool turned)
    {
        var b = Fix(new[] { "Rake", "Wasp" }, new[] { "Mandate" }, NoClose with { ArriveTurned = turned }, d: 34);
        b.PutForTest(0, new Tile(0, -14), 3);
        b.PutForTest(1, new Tile(6, -3), 3);
        b.PutForTest(2, new Tile(0, 0), 0);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        b.SetBehaviourForTest(2, Behaviour.Passive);
        b.Step();
        b.Submit(Side.Collective, new AttackOrder(new[] { 0 }, 2));
        // the planned range: against a shielded Mandate the Rake's best range is its ion cannons' reach (90% of the side's dps), §11
        int reach = TacticalData.Default.Class("Rake").Batteries.Where(x => x.Arc == Arc.Port).Min(x => x.Reach);
        StepUntil(b, () => Field.Within(U(b, 0).Anchor, new Tile(0, 0), reach), 3000);
        var r = U(b, 0);
        Assert.True(Field.Within(r.Anchor, new Tile(0, 0), reach));
        // the side the target is on, by the hex arc test (sheet §6.2): 0 fore, 1 a broadside, 2 aft
        var off = new Tile(0, 0) - r.Anchor;
        long a = Dirs.Dot2(Dirs.Vec(r.Facing), off), c = Dirs.Cross(Dirs.Vec(r.Facing), off);
        int side = 3 * c * c > a * a ? 1 : a > 0 ? 0 : 2;
        return (r.Facing, side);
    }

    [Fact] // m7-battle-tactical T66: an attack approach enters reach already showing the strongest side
    public void AttackArrivesTurned()
    {
        var (f, side) = EnterReach(true);
        Assert.True(side == 1, $"facing {f}: a broadside should face the target");
        var (f0, side0) = EnterReach(false);
        Assert.Equal(0, side0); // the plain approach enters bow first and turns in reach
    }

    private static (int AtArrival, int Final) MoveTurned(bool turned)
    {
        var b = Fix(new[] { "Writ" }, new[] { "Decree" }, NoClose with { ArriveTurned = turned });
        b.PutForTest(1, new Tile(-3, 6), 0);
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }, 0));
        StepUntil(b, () => U(b, 1).Anchor == new Tile(0, 0), 3000);
        int at = U(b, 1).Facing;
        StepUntil(b, () => U(b, 1).Order == OrderKind.None, 3000);
        return (at, U(b, 1).Facing);
    }

    [Fact] // m7-battle-tactical T67: a move with an arrival facing ends with a step in that facing where the path allows
    public void MoveArrivesTurned()
    {
        Assert.Equal((0, 0), MoveTurned(true));
        Assert.Equal(0, MoveTurned(false).Final); // plain: arrives facing the way it went (N or NE, the path's choice), then turns
    }

    /// <summary>A Decree facing north fires its fore side (the strongest) at a Rake to the north and its starboard side at a Rake to the east.</summary>
    private static List<TacticalEvent> TwoSides(int secondary)
    {
        var b = Fix(new[] { "Rake", "Rake" }, new[] { "Decree" }, NoClose with { SecondarySidePercent = secondary });
        b.PutForTest(0, new Tile(0, -4), 3);
        b.PutForTest(1, new Tile(4, 0), 5);
        b.PutForTest(2, new Tile(0, 0), 0);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        b.SetBehaviourForTest(2, Behaviour.Defensive);
        b.DrainEvents(null);
        var ev = new List<TacticalEvent>();
        for (int i = 0; i < 60; i++) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
        Assert.Equal(0, U(b, 2).Facing);
        return ev;
    }

    [Fact] // m7-battle-tactical T68: SecondarySidePercent scales every firing side but the strongest; 0 = only the strongest side fires
    public void SecondarySideScale()
    {
        Damage First(List<TacticalEvent> ev, int t) => ev.OfType<Damage>().First(d => d.Target == t);
        var full = TwoSides(100); var half = TwoSides(50); var none = TwoSides(0);
        Assert.Contains(full, e => e is Salvo s && s.Shooter == 2 && s.Arc == Arc.Starboard);
        Assert.DoesNotContain(none, e => e is Salvo s && s.Shooter == 2 && s.Arc == Arc.Starboard);
        Assert.Contains(none, e => e is Salvo s && s.Shooter == 2 && s.Arc == Arc.Fore);
        // the strongest side is untouched, the other side lands half (same dice: the percent draws nothing)
        Assert.Equal(First(full, 0).ShieldLost + First(full, 0).HullLost, First(half, 0).ShieldLost + First(half, 0).HullLost);
        long f1 = First(full, 1).ShieldLost + First(full, 1).HullLost, h1 = First(half, 1).ShieldLost + First(half, 1).HullLost;
        Assert.True(f1 > 0 && Math.Abs(2 * h1 - f1) <= 2, $"starboard: {f1} at 100, {h1} at 50");
    }

    // ---------------------------------------------------------------- QA-151: ships of several tiles measure from their nearest tile

    /// <summary>A Barricade (one tile) off a big Hand ship facing north at (0,0); both defensive. Which of the two fire in 6 s.</summary>
    private static (bool Small, bool Big) Exchange(string big, Tile at)
    {
        // both sides see far (sight is not under test here): data loaded with SightBase 20
        var p = NoClose with { SightBase = 20 };
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), p);
        var setup = new TacticalSetup { Collective = Side_(Commander.None, "Barricade"), Hand = Side_(Commander.None, big), Diameter = 34, DebrisPercent = 0 };
        var b = TB.Create(setup, data, p);
        b.PutForTest(1, new Tile(0, 0), 0);
        b.PutForTest(0, at, Dirs.Toward(at, new Tile(0, 0)));
        b.SetBehaviourForTest(0, Behaviour.Defensive);
        b.SetBehaviourForTest(1, Behaviour.Defensive);
        b.DrainEvents(null);
        var ev = new List<TacticalEvent>();
        for (int i = 0; i < 60; i++) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
        return (ev.Any(e => e is Salvo s && s.Shooter == 0), ev.Any(e => e is Salvo s && s.Shooter == 1));
    }

    [Theory] // m7-battle-tactical T69 (QA-151): reach between footprints is measured on their nearest tiles, both ways, so a big ship always answers
    [InlineData("Edict", 0, -10)]   // off the bow: 9 tiles from the bow tile, 10 from the middle (reach 9 both)
    [InlineData("Edict", 0, 10)]    // off the stern
    [InlineData("Edict", 9, 0)]     // off a flank
    [InlineData("Edict", 6, -7)]    // off the bow quarter
    [InlineData("harvester", 0, -9)] // 3 x 3: 8 tiles from the near row (its reach 8), 9 from the middle
    [InlineData("harvester", 9, 0)]
    [InlineData("harvester", 7, -7)] // the corner tile
    [InlineData("harvester", 0, 9)]
    public void BigShipsAnswerFromTheirNearestTile(string big, int x, int y)
    {
        var (small, bigFires) = Exchange(big, new Tile(x, y));
        Assert.True(small, "the Barricade should fire");
        Assert.True(bigFires, $"the {big} should answer");
    }
}
