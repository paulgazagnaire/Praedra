using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;
using OrderRejected = Praedra.Core.TacticalBattle.OrderRejected;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The played space battle, Step 4: retreat details, the interdiction field and the Hold beam. Each test names its sheet test id. Fixtures:
/// neutral system, D 30 (edge tile (15, 0)), no debris, no admirals, closing field off unless stated. Ids: Collective ships first, then the Hand's.
/// rule: m7-battle-tactical §14, §15, §17.2
/// </summary>
public class TacticalSpecialsTests
{
    private static readonly TacticalParams NoClose = new() { ClosingField = false, NoFightTicks = 1_000_000 }; // rule B (§17.3) off here: several fixtures pit ships that cannot hurt each other (Writ lasers v shields)

    private static SideSetup Side_(Commander c, params string[] ships) =>
        new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, c);

    private static TB Fix(string[] coll, string[] hand, TacticalParams? p = null, Side? owner = null, Commander cmd = Commander.None,
        ulong battleSeed = 1, ulong fieldSeed = 1, int debris = 0) =>
        TB.Create(new TacticalSetup
        {
            Collective = Side_(cmd, coll), Hand = Side_(cmd, hand), Owner = owner, Diameter = 30, DebrisPercent = debris,
            BattleSeed = battleSeed, FieldSeed = fieldSeed, KeepEvents = true,
        }, null, p ?? NoClose);

    private static UnitView U(TB b, int id) => b.ObserverView().Own.Single(u => u.Id == id);
    private static bool In(TB b, int id) => b.ObserverView().Own.Any(u => u.Id == id);
    private static void Steps(TB b, int n) { for (int i = 0; i < n && b.Phase == Phase.Running; i++) b.Step(); }
    private static void Passive(TB b, params int[] ids) { foreach (int id in ids) b.SetBehaviourForTest(id, Behaviour.Passive); }

    private static int StepUntil(TB b, Func<bool> done, int max = 20000)
    {
        for (int i = 0; i < max && b.Phase == Phase.Running; i++)
        {
            if (done()) return b.Tick;
            b.Step();
        }
        return done() ? b.Tick : -1;
    }

    private static string? Rejected(TB b, Side s, long seq) =>
        b.DrainEvents(s).OfType<OrderRejected>().Where(r => r.Seq == seq).Select(r => r.Reason).FirstOrDefault();

    [Fact] // m7-battle-tactical T41b (one entry, toward the nearest live field: the trapped side is not told how many)
    public void TwoFieldsShowAsOneEntryTowardTheNearest()
    {
        var b = Fix(new[] { "Snare", "Snare" }, new[] { "Writ" });
        b.PutForTest(0, new Tile(0, -10), 3);  // north, far from the Writ
        b.PutForTest(1, new Tile(10, 0), 5);   // south-east (bearing 120 degrees), nearer the Writ
        b.PutForTest(2, new Tile(4, 4), 5);
        Passive(b, 0, 1, 2);
        b.DrainEvents(Side.Hand);
        b.Submit(Side.Collective, new InterdictionOrder(0, true));
        b.Submit(Side.Collective, new InterdictionOrder(1, true));
        b.Step();
        // one event and one entry, with the east field's hint, however many fields are on
        var on = Assert.Single(b.DrainEvents(Side.Hand).OfType<InterdictionOn>());
        Assert.Equal(Compass.SE, on.Hint);
        Assert.Equal(Compass.SE, Assert.Single(b.View(Side.Hand).Interdicted).Hint);
        // its own side and the observer still get one event per field
        Assert.Equal(2, b.DrainEvents(Side.Collective).OfType<InterdictionOn>().Count());
        int on0 = on.Tick;
        // the east field off: nothing is told and the entry stays until the next refresh, HintTicks after the first field came on
        // (its timing must not tell when the nearest field changed); then it turns to the north one, once; no InterdictionOff while a field is on
        b.Submit(Side.Collective, new InterdictionOrder(1, false));
        var ev = new List<TacticalEvent>();
        while (!ev.OfType<InterdictionOn>().Any() && b.Tick < on0 + 200)
        {
            b.Step(); ev.AddRange(b.DrainEvents(Side.Hand));
            if (!ev.OfType<InterdictionOn>().Any()) Assert.Equal(Compass.SE, Assert.Single(b.View(Side.Hand).Interdicted).Hint);
        }
        var turned = Assert.Single(ev.OfType<InterdictionOn>());
        Assert.Equal((Compass.N, on0 + 100), (turned.Hint, turned.Tick));
        Assert.Empty(ev.OfType<InterdictionOff>());
        Assert.Equal(Compass.N, Assert.Single(b.View(Side.Hand).Interdicted).Hint);
        // the last field off: one InterdictionOff, no entry
        b.Submit(Side.Collective, new InterdictionOrder(0, false));
        b.Step();
        Assert.Single(b.DrainEvents(Side.Hand).OfType<InterdictionOff>());
        Assert.Empty(b.View(Side.Hand).Interdicted);
    }

    [Fact] // m7-battle-tactical T41
    public void InterdictionResetsAndStopsTheCountdown()
    {
        var b = Fix(new[] { "Snare", "Rake" }, new[] { "Writ" });
        b.PutForTest(0, new Tile(0, -5), 3);
        b.PutForTest(1, new Tile(-10, -3), 3); // keeps the Collective in the battle once the Snare is gone
        b.PutForTest(2, new Tile(15, 0), 5); // on an edge tile
        Passive(b, 0, 1, 2);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 2 }));
        Assert.True(StepUntil(b, () => b.CountdownForTest(2) == 40, 400) > 0);
        b.DrainEvents(Side.Hand);
        b.Submit(Side.Collective, new InterdictionOrder(0, true));
        b.Step();
        Assert.Equal(150, b.CountdownForTest(2)); // reset to full
        var ev = b.DrainEvents(Side.Hand);
        var on = Assert.Single(ev.OfType<InterdictionOn>());
        Assert.Equal((Side.Collective, Compass.N), (on.By, on.Hint));
        Assert.Contains(ev, e => e is CountdownBlocked c && c.Unit == 2 && c.Cause == BlockCause.Interdiction);
        Steps(b, 200);
        Assert.Equal(150, b.CountdownForTest(2)); // stopped
        Assert.True(In(b, 2));
        var hints = b.View(Side.Hand).Interdicted;
        Assert.Equal(Compass.N, Assert.Single(hints).Hint);
        Assert.Empty(b.View(Side.Collective).Interdicted); // its own field never shows against its own side
        // the interdictor destroyed: the countdown starts again from full
        b.KillForTest(0);
        int t0 = b.Tick;
        int gone = StepUntil(b, () => !In(b, 2) || b.Phase == Phase.Ended, 400);
        Assert.Equal(150, gone - t0);
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is InterdictionOff);
        Assert.True(b.Result!.BlockedByInterdiction[(int)Side.Hand]);
        Assert.False(b.Result.BlockedByInterdiction[(int)Side.Collective]);
    }

    [Fact] // m7-battle-tactical T94b (Ponytail on #585): a chosen edge tile blocked by a parked ship is retried, not dropped for good
    public void ChosenEdgeBlockedByAParkedShipIsRetried()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ", "Writ" });
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(0, 10), 3);
        b.PutForTest(2, new Tile(0, 15), 0); // parked on the chosen edge tile
        Passive(b, 0, 1, 2);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }, new[] { new Tile(0, 15) }));
        Steps(b, 150); // it goes as near as it can and waits there (about 5 failed plans), no countdown elsewhere
        Assert.Equal(-1, b.CountdownForTest(1));
        Assert.True(Field.Steps(U(b, 1).Anchor, new Tile(0, 15)) == 1, $"waits next to the tile, at {U(b, 1).Anchor}");
        b.PutForTest(2, new Tile(6, 6), 0); // the parked ship moves off
        Assert.True(StepUntil(b, () => b.CountdownForTest(1) >= 0, 200) > 0);
        Assert.Equal(new Tile(0, 15), U(b, 1).Anchor);
    }

    [Fact] // m7-battle-tactical T94b: blocked for EdgeRetryBeats plans, it leaves by any edge
    public void ChosenEdgeBlockedForLongGivesWay()
    {
        var b = Fix(new[] { "Writ" }, new[] { "Writ", "Writ" });
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(0, 10), 3);
        b.PutForTest(2, new Tile(0, 15), 0);
        Passive(b, 0, 1, 2);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }, new[] { new Tile(0, 15) }));
        var ev = new List<TacticalEvent>();
        for (int i = 0; i < 600 && In(b, 1); i++) { b.Step(); ev.AddRange(b.DrainEvents(Side.Hand)); }
        Assert.Contains(ev, e => e is UnitRetreated r && r.Unit == 1);
        Assert.True(ev.OfType<CountdownStarted>().First(e => e.Unit == 1).Tick >= 180); // the walk in (about 10 s) and 10 failed plans first
    }

    [Fact] // m7-battle-tactical T41 (own side never blocked)
    public void OwnFieldNeverBlocksOwnSide()
    {
        var b = Fix(new[] { "Snare", "Snare" }, new[] { "Writ" });
        b.PutForTest(0, new Tile(0, -5), 3);
        b.PutForTest(1, new Tile(15, 0), 5);
        b.PutForTest(2, new Tile(0, 8), 0);
        Passive(b, 0, 1, 2);
        b.Submit(Side.Collective, new InterdictionOrder(0, true));
        b.Submit(Side.Collective, new RetreatOrder(new[] { 1 }));
        int start = StepUntil(b, () => b.CountdownForTest(1) >= 0, 200);
        int gone = StepUntil(b, () => !In(b, 1), 400);
        Assert.Equal(150, gone - start);
        Assert.False(b.Result?.BlockedByInterdiction[(int)Side.Collective] ?? false);
    }

    [Fact] // m7-battle-tactical T41 (hint refresh, §15.1)
    public void HintRefreshesEveryTenSecondsNotWhenTheShipMoves()
    {
        var b = Fix(new[] { "Snare" }, new[] { "Writ" });
        b.PutForTest(0, new Tile(0, -5), 3);
        b.PutForTest(1, new Tile(0, 10), 0);
        Passive(b, 0, 1);
        b.Submit(Side.Collective, new InterdictionOrder(0, true));
        b.Step();
        int on = b.Tick - 1;
        Assert.Equal(Compass.N, b.View(Side.Hand).Interdicted.Single().Hint);
        b.DrainEvents(Side.Hand);
        b.PutForTest(0, new Tile(6, 0), 2); // now south-east of the centre (the hint has 6 hex sectors)
        while (b.Phase == Phase.Running && b.Tick < on + 100) b.Step();
        Assert.Equal(Compass.N, b.View(Side.Hand).Interdicted.Single().Hint); // not yet refreshed
        Assert.Empty(b.DrainEvents(Side.Hand).OfType<InterdictionOn>());
        b.Step();
        Assert.Equal(Compass.SE, b.View(Side.Hand).Interdicted.Single().Hint);
        Assert.Equal(Compass.SE, Assert.Single(b.DrainEvents(Side.Hand).OfType<InterdictionOn>()).Hint);
        // off by order
        b.Submit(Side.Collective, new InterdictionOrder(0, false));
        b.Step();
        Assert.Empty(b.View(Side.Hand).Interdicted);
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is InterdictionOff);
        // centre
        b.PutForTest(0, new Tile(0, 0), 0);
        b.Submit(Side.Collective, new InterdictionOrder(0, true));
        b.Step();
        Assert.Equal(Compass.Centre, b.View(Side.Hand).Interdicted.Single().Hint);
    }

    [Fact] // m7-battle-tactical T41 (rejects)
    public void InterdictionNeedsAGravityWell()
    {
        var b = Fix(new[] { "Snare" }, new[] { "Writ", "Subpoena" });
        long bad = b.Submit(Side.Hand, new InterdictionOrder(1, true));
        long ok = b.Submit(Side.Hand, new InterdictionOrder(2, true));
        b.Step();
        var ev = b.DrainEvents(Side.Hand);
        Assert.Contains(ev, e => e is OrderRejected r && r.Seq == bad && r.Reason == Reject.NoGravityWell);
        Assert.DoesNotContain(ev, e => e is OrderRejected r && r.Seq == ok);
        Assert.True(U(b, 2).Interdicting);
    }

    [Fact] // m7-battle-tactical T42
    public void HoldBeamStopsAndPulls()
    {
        // the Barricade (power 6, hull 3,000) holds a retreating Mandate (hull 2,750)
        var b = Fix(new[] { "Barricade", "Rake" }, new[] { "Mandate" }); // the Rake keeps the Collective in the battle once the Barricade is gone
        int reach = TacticalData.Default.Class("Barricade").HoldBeamReach;
        b.PutForTest(0, new Tile(15 - reach - 4, 0), 2);
        b.PutForTest(1, new Tile(-10, -3), 3);
        b.PutForTest(2, new Tile(15, 0), 5);
        Passive(b, 0, 1); // the Mandate stays defensive: a passive, quiet ship hides (6.3) and a hold needs sight
        b.Submit(Side.Hand, new RetreatOrder(new[] { 2 }));
        Assert.True(StepUntil(b, () => b.CountdownForTest(2) >= 0, 100) > 0);
        b.Submit(Side.Collective, new HoldBeamOrder(0, 2));
        int held = StepUntil(b, () => b.HeldByForTest(2) == 0, 140);
        Assert.True(held > 0, "the Barricade never took the Mandate");
        Assert.Equal(150, b.CountdownForTest(2)); // reset and stopped
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is CountdownBlocked c && c.Cause == BlockCause.Held);
        Assert.Equal(0, U(b, 2).HeldBy);
        Assert.Equal(2, U(b, 0).Holding);
        // a held ship cannot be moved by order
        long mv = b.Submit(Side.Hand, new MoveOrder(new[] { 2 }, new[] { new Tile(14, -1) }));
        b.Step();
        Assert.Equal(Reject.Held, Rejected(b, Side.Hand, mv));
        // pulled one tile every 30 ticks until next to the holder, never moving by itself
        var moves = new List<int>();
        var at = U(b, 2).Anchor;
        while (b.Phase == Phase.Running && b.Tick < held + 30 * 4)
        {
            b.Step();
            var now = U(b, 2).Anchor;
            if (now != at) { moves.Add(b.Tick - 1); Assert.True(Field.Steps(now, at) == 1); at = now; }
        }
        Assert.NotEmpty(moves);
        Assert.All(moves, t => Assert.Equal(0, (t - (held - 1)) % 30)); // the hold began in the tick before StepUntil saw it
        var h = U(b, 0);
        Assert.True(h.Tiles.Any(x => Field.Steps(x, at) <= 1), $"not next to the holder: {at}");
        // a pull cancels the countdown; on the new tile it starts again only if that is an edge tile, and stays stopped while held
        Assert.Equal(b.Field.IsEdge(at) ? 150 : -1, U(b, 2).CountdownTicksLeft);
        // the holder destroyed: the Mandate goes back to the edge and leaves
        b.KillForTest(0);
        Assert.True(StepUntil(b, () => !In(b, 2) || b.Phase == Phase.Ended, 1500) > 0);
        Assert.Equal(UnitEnd.Retreated, b.Result!.Units[2].End);
    }

    [Fact] // m7-battle-tactical T42 (rejects)
    public void HoldBeamRejects()
    {
        var b = Fix(new[] { "Barricade", "Snare", "Wasp" }, new[] { "Mandate II", "Mandate", "Writ" });
        foreach (int id in new[] { 0, 1, 2, 3, 4, 5 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.PutForTest(0, new Tile(0, -2), 3);
        b.PutForTest(1, new Tile(3, -2), 3);
        b.PutForTest(2, new Tile(-3, -2), 3);
        b.PutForTest(3, new Tile(0, 2), 0);
        b.PutForTest(4, new Tile(3, 2), 0);
        b.PutForTest(5, new Tile(-3, 2), 0);
        Steps(b, 2); // sight
        var seq = new Dictionary<string, long>
        {
            ["notSmaller"] = b.Submit(Side.Collective, new HoldBeamOrder(0, 3)), // Mandate II 3,000 = Barricade 3,000
            ["power"] = b.Submit(Side.Hand, new HoldBeamOrder(4, 1)),             // Mandate: power 3
            ["squadron"] = b.Submit(Side.Collective, new HoldBeamOrder(0, 2)),   // own unit
        };
        b.Step();
        var ev = b.DrainEvents(null).OfType<OrderRejected>().ToList();
        Assert.Equal(Reject.TargetNotSmaller, ev.Single(r => r.Seq == seq["notSmaller"]).Reason);
        Assert.Equal(Reject.PowerTooLow, ev.Single(r => r.Seq == seq["power"]).Reason);
        Assert.Equal(Reject.TargetFriendly, ev.Single(r => r.Seq == seq["squadron"]).Reason);
        b.SetHitsForTest(0, 2, 1);
        long dmg = b.Submit(Side.Collective, new HoldBeamOrder(0, 4));
        b.Step();
        Assert.Equal(Reject.BeamDamaged, Rejected(b, Side.Collective, dmg));
    }

    [Fact] // m7-battle-tactical T42 (the hold ends when the beam is damaged)
    public void HoldEndsWhenTheBeamIsHit()
    {
        var b = Fix(new[] { "Barricade" }, new[] { "Mandate" });
        b.PutForTest(0, new Tile(0, 0), 2);
        b.PutForTest(1, new Tile(2, 0), 5);
        Passive(b, 0, 1);
        Steps(b, 2);
        b.Submit(Side.Collective, new HoldBeamOrder(0, 1));
        Assert.True(StepUntil(b, () => b.HeldByForTest(1) == 0, 50) > 0);
        b.DrainEvents(Side.Collective);
        b.SetHitsForTest(0, 2, 1);
        b.Step();
        Assert.Equal(-1, b.HeldByForTest(1));
        Assert.Contains(b.DrainEvents(Side.Collective), e => e is HoldBeamOff o && o.Holder == 0 && o.Target == 1);
        Assert.Equal(OrderKind.None, U(b, 0).Order);
        // the freed ship moves again
        long mv = b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(6, 0) }));
        Steps(b, 300);
        Assert.Null(Rejected(b, Side.Hand, mv));
        Assert.Equal(new Tile(6, 0), U(b, 1).Anchor);
    }

    [Fact] // m7-battle-tactical T55
    public void ClosingPausedByInterdiction()
    {
        foreach (bool paused in new[] { true, false })
        {
            var b = Fix(new[] { "Snare" }, new[] { "Subpoena" }, new TacticalParams { ClosingPausedByInterdiction = paused }, owner: Side.Hand);
            b.Begin();
            Passive(b, 0, 1);
            b.PutForTest(0, new Tile(0, -13), 3); // the attacker, third row from its edge
            b.PutForTest(1, new Tile(0, 15), 0);  // the defender's interdictor on its edge row, never seen
            int a = b.ClockStartForTest(Side.Collective);
            var ev = new List<TacticalEvent>();
            while (b.Phase == Phase.Running && b.Tick < a + 800) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
            b.Submit(Side.Hand, new InterdictionOrder(1, true));
            while (b.Phase == Phase.Running && b.Tick < a + 1400) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
            if (!paused)
            {
                Assert.Equal(a + 900, ev.OfType<RowClosed>().First().Tick); // as before
                continue;
            }
            Assert.Empty(ev.OfType<RowClosed>());
            Assert.Equal(900, b.View(Side.Collective).TicksToClose[(int)Side.Collective]);
            b.Submit(Side.Hand, new InterdictionOrder(1, false));
            while (b.Phase == Phase.Running && !ev.OfType<RowClosed>().Any()) { b.Step(); ev.AddRange(b.DrainEvents(null)); }
            int off = ev.OfType<InterdictionOff>().Single().Tick;
            Assert.Equal(off + 900, ev.OfType<RowClosed>().First().Tick);
        }
    }

    [Fact] // m7-battle-tactical T55 (nobody forced out while the field is on; out at the tick it ends)
    public void ForcedOutWaitsForTheFieldToEnd()
    {
        var b = Fix(new[] { "Snare" }, new[] { "Subpoena" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand);
        b.Begin();
        Passive(b, 0, 1);
        b.PutForTest(0, new Tile(0, -13), 3);
        b.PutForTest(1, new Tile(0, 15), 0);
        int a = b.ClockStartForTest(Side.Collective);
        while (b.Phase == Phase.Running && b.Tick <= a + 900) b.Step(); // the attacker's edge row (y -15) is closed
        Assert.Equal(1, b.View(Side.Collective).ClosedRows[(int)Side.Collective]);
        b.Submit(Side.Hand, new InterdictionOrder(1, true));
        b.Step();
        b.PutForTest(0, new Tile(0, -15), 3); // onto the closed row while the field is on
        Steps(b, 200);
        Assert.True(In(b, 0));
        Assert.Equal(1, b.View(Side.Collective).ClosedRows[(int)Side.Collective]);
        b.DrainEvents(null);
        b.Submit(Side.Hand, new InterdictionOrder(1, false));
        b.Step();
        var ev = b.DrainEvents(null);
        int off = ev.OfType<InterdictionOff>().Single().Tick;
        Assert.Equal(off, ev.OfType<ForcedOut>().Single(f => f.Unit == 0).Tick);
    }

    [Fact] // m7-battle-tactical T81: what the enemy sees of the specials
    public void EnemiesSeeFieldsCountdownsAndHolds()
    {
        var b = Fix(new[] { "Barricade" }, new[] { "Subpoena" });
        b.PutForTest(0, new Tile(12, 0), 2);
        b.PutForTest(1, new Tile(15, 0), 5);
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.Submit(Side.Hand, new InterdictionOrder(1, true));
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(b, 3);
        var seen = b.View(Side.Collective).Enemies.Single(e => e.Id == 1);
        Assert.True(seen.Interdicting);
        Assert.True(seen.CountdownTicksLeft >= 0);
        Assert.Null(seen.Path); // still no orders or paths
        b.Submit(Side.Collective, new HoldBeamOrder(0, 1));
        Assert.True(StepUntil(b, () => b.HeldByForTest(1) == 0, 300) > 0);
        Assert.Equal(0, b.View(Side.Collective).Enemies.Single(e => e.Id == 1).HeldBy);
        Assert.Equal(1, b.View(Side.Hand).Enemies.Single(e => e.Id == 0).Holding);
    }

    [Fact] // m7-battle-tactical T50b: both scripted, interdictors and Hold beams on both sides, twice
    public void DeterminismWithSpecials()
    {
        ulong Run(out int ons)
        {
            var b = Fix(new[] { "Barricade", "Snare", "Rake", "Grudge" }, new[] { "Edict", "Subpoena", "Mandate", "Writ" }, new TacticalParams(),
                cmd: Commander.Scripted, battleSeed: 9, fieldSeed: 3, debris: 8);
            b.Begin();
            ons = 0;
            while (b.Phase == Phase.Running && b.Tick < 12000) { b.Step(); ons += b.DrainEvents(null).OfType<InterdictionOn>().Count(); }
            return b.Result?.Hash ?? b.StateHash();
        }
        ulong h1 = Run(out int o1), h2 = Run(out int o2);
        Assert.Equal(h1, h2);
        Assert.Equal(o1, o2);
        Assert.True(o1 > 0, "the scripted admirals never switched a field on");
    }
}
