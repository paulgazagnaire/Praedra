using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;
using OrderRejected = Praedra.Core.TacticalBattle.OrderRejected;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The played space battle, Step 3: fighters, carriers and wings. Each test names its sheet test id. Fixtures: neutral system, D 30, no debris,
/// no admirals, closing field off unless stated. A ship is written "Mandate" or "Mandate:Thresher*6" (squadrons docked aboard, hangar order).
/// rule: m7-battle-tactical §4.5, §4.6, §10.7, §11, §12, §13, §17.3
/// </summary>
public class TacticalFightersTests
{
    private static readonly TacticalParams NoClose = new() { ClosingField = false };

    private static ShipSetup Ship(string spec)
    {
        var parts = spec.Split(':');
        if (parts.Length == 1) return new ShipSetup(spec);
        var sq = new List<string>();
        foreach (var x in parts[1].Split(','))
        {
            var k = x.Split('*');
            int n = k.Length > 1 ? int.Parse(k[1]) : 1;
            for (int i = 0; i < n; i++) sq.Add(k[0]);
        }
        return new ShipSetup(parts[0], 1000, sq);
    }

    private static SideSetup Side_(Commander c, params string[] ships) =>
        new(new[] { new FleetSetup(ships.Select(Ship).ToList(), 40) }, c);

    private static TB Fix(string[] coll, string[] hand, TacticalParams? p = null, Side? owner = null, int d = 30, Commander cmd = Commander.None,
        ulong battleSeed = 1, ulong fieldSeed = 1, int debris = 0, bool events = true) =>
        TB.Create(new TacticalSetup
        {
            Collective = Side_(cmd, coll), Hand = Side_(cmd, hand), Owner = owner, Diameter = d, DebrisPercent = debris,
            BattleSeed = battleSeed, FieldSeed = fieldSeed, KeepEvents = events,
        }, null, p ?? NoClose);

    private static UnitView U(TB b, int id) => b.ObserverView().Own.Single(u => u.Id == id);
    private static bool In(TB b, int id) => b.ObserverView().Own.Any(u => u.Id == id);

    private static void Steps(TB b, int n) { for (int i = 0; i < n && b.Phase == Phase.Running; i++) b.Step(); }

    private static int StepUntil(TB b, Func<bool> done, int max = 20000)
    {
        for (int i = 0; i < max && b.Phase == Phase.Running; i++)
        {
            if (done()) return b.Tick;
            b.Step();
        }
        return done() ? b.Tick : -1;
    }

    private static void Passive(TB b, IEnumerable<int> ids) { foreach (int id in ids) b.SetBehaviourForTest(id, Behaviour.Passive); }

    private static List<int> Squads(TB b, Side s) => b.ObserverView().Own.Where(u => u.Side == s && u.IsSquadron).Select(u => u.Id).OrderBy(x => x).ToList();

    // ---------------------------------------------------------------- setup and launch

    [Fact] // m7-battle-tactical T70, §Tick order (ids), §13.1
    public void SquadronsStartDockedWithIdsAfterTheShips()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Decree:Sickle*2" });
        var own = b.View(Side.Hand).Own;
        // Ark 0, Mandate 1, Decree 2, then the Hand's squadrons in carrier order, then hangar order
        Assert.Equal(new[] { 3, 4, 5, 6 }, own.Where(u => u.IsSquadron).Select(u => u.Id));
        Assert.All(own.Where(u => u.IsSquadron), q => Assert.True(q.Docked));
        Assert.Equal(new[] { 3, 4 }, U(b, 1).DockedSquadrons);
        Assert.Equal(1, U(b, 3).Carrier);
        Assert.Equal(12, U(b, 3).Craft);
        // docked squadrons are not on the field: the enemy can never see them, and they are not in its view
        Assert.DoesNotContain(b.View(Side.Collective).Enemies, e => e.IsSquadron);
        Assert.Throws<ArgumentException>(() => Fix(new[] { "Ark" }, new[] { "Decree:Sickle*3" }));
        Assert.Throws<ArgumentException>(() => Fix(new[] { "Ark" }, new[] { "Mandate:Writ" }));
        Assert.Throws<ArgumentException>(() => Fix(new[] { "Ark" }, new[] { "Mandate:Fang" })); // a Collective squadron in a Hand fleet
        Fix(new[] { "Decree:Fang*2" }, new[] { "Mandate" }); // a Hand hull in a Collective fleet carries Collective squadrons (test mode mirrors)
    }

    [Fact] // m7-battle-tactical T70, §13.1 (launch after LaunchTicks, fire from the next beat)
    public void LaunchTakesFiveSeconds()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2" });
        b.Begin();
        Steps(b, 3);
        long seq = b.Submit(Side.Hand, new LaunchOrder(1));
        int t0 = b.Tick;
        int at = StepUntil(b, () => !U(b, 2).Docked);
        Assert.Equal(t0 + 50, at);
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is SquadronLaunched { Squadron: 2, Carrier: 1 });
        Assert.Equal(U(b, 1).Anchor, U(b, 2).Anchor);
        Assert.Equal(1, U(b, 2).Wing);
        Assert.Equal(U(b, 2).Wing, U(b, 3).Wing);
        // nothing left to launch
        long s2 = b.Submit(Side.Hand, new LaunchOrder(1));
        b.Step();
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is OrderRejected r && r.Seq == s2 && r.Reason == Reject.NoneDocked);
        Assert.True(seq > 0);
    }

    [Fact] // m7-battle-tactical T71, §12 (a carrier that is not passive launches when its side first sees an enemy)
    public void CarriersLaunchOnFirstSight()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Mandate:Thresher*2" });
        b.SetBehaviourForTest(2, Behaviour.Passive); // the second Mandate holds its squadrons
        b.Begin();
        Steps(b, 30);
        Assert.True(U(b, 3).Docked); // nobody seen yet
        b.PutForTest(0, new Tile(U(b, 1).Anchor.X, U(b, 1).Anchor.Y - 4), 3);
        int seen = StepUntil(b, () => b.SeenForTest(Side.Hand, 0));
        Assert.True(seen >= 0);
        int out_ = StepUntil(b, () => !U(b, 3).Docked);
        Assert.InRange(out_ - seen, 49, 51);
        Assert.True(U(b, 5).Docked); // passive carrier: no automatic launch
    }

    // ---------------------------------------------------------------- room per tile

    [Fact] // m7-battle-tactical T13
    public void SquadronRoomOnACapitalTile()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*6" });
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 52);
        var m = U(b, 1).Anchor;
        var q = Squads(b, Side.Hand).Select(id => U(b, id)).ToList();
        Assert.Equal(4, q.Count(x => x.Anchor == m));
        var rest = q.Where(x => x.Anchor != m).ToList();
        Assert.Equal(2, rest.Count);
        // the nearest tile with room by path cost, then tile order as the side sees it from its own edge (the Hand stands south: the most
        // southerly first, then the larger q). The Mandate stands on the field's edge at (0,15): the three tiles behind it are off the disc,
        // so the two sideways neighbours tie on southing and (1,14) comes first
        Assert.Equal(new Tile(0, 15), m);
        Assert.All(rest, x => Assert.Equal(new Tile(1, 14), x.Anchor));
        Assert.Equal(new[] { 2, 3, 4, 5 }, q.Where(x => x.Anchor == m).Select(x => x.Id)); // the first in id order get the carrier's tile
    }

    [Fact] // m7-battle-tactical T14
    public void EnemySquadronsCountedApart()
    {
        // Collective: 5 Fangs (a side of squadrons only); Hand: a Mandate with 4 Threshers launched onto its tile.
        // ids: the Mandate 0 (capital ships first), the Fangs 1 to 5, the Threshers 6 to 9
        var b = Fix(new[] { "Fang", "Fang", "Fang", "Fang", "Fang" }, new[] { "Mandate:Thresher*4" });
        var fangs = new[] { 1, 2, 3, 4, 5 };
        Passive(b, new[] { 0, 6, 7, 8, 9 });
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(0));
        Steps(b, 52);
        var m = U(b, 0).Anchor;
        Assert.Equal(4, Squads(b, Side.Hand).Count(id => U(b, id).Anchor == m));
        foreach (int f in fangs) b.PutForTest(f, new Tile(m.X, m.Y - 3), 3);
        Steps(b, 2);
        Assert.True(b.SeenForTest(Side.Collective, 0));
        b.Submit(Side.Collective, new AttackOrder(fangs, 0));
        Steps(b, 11); // applied next tick, planned on the next beat
        StepUntil(b, () => fangs.All(f => !U(b, f).Moving()), 400);
        Assert.Equal(4, fangs.Count(f => U(b, f).Anchor == m));
        var fifth = fangs.Select(f => U(b, f)).Single(x => x.Anchor != m);
        Assert.True(Math.Abs(fifth.Anchor.X - m.X) <= 1 && Math.Abs(fifth.Anchor.Y - m.Y) <= 1, $"5th Fang at {fifth.Anchor}");
        Assert.Equal(4, Squads(b, Side.Hand).Count(id => U(b, id).Anchor == m)); // the escorts are still there too
    }

    [Fact] // m7-battle-tactical T15
    public void OverflowOntoAnEmptyTile()
    {
        var ten = Enumerable.Repeat("Fang", 10).ToArray();
        var b = Fix(ten, new[] { "Mandate" }); // the Mandate 0, the Fangs 1 to 10
        var ids = Enumerable.Range(1, 10).ToList();
        b.Begin();
        var dest = new Tile(0, 0);
        foreach (int i in ids) b.Submit(Side.Collective, new MoveOrder(new[] { i }, new[] { dest }));
        Steps(b, 11); // applied next tick, planned on the next beat
        StepUntil(b, () => ids.All(i => U(b, i).Order == OrderKind.None), 2000);
        var at = ids.Select(i => U(b, i).Anchor).ToList();
        Assert.Equal(8, at.Count(x => x == dest));
        Assert.Equal(2, at.Count(x => x == new Tile(0, -1))); // nearest by path cost, then tile order
        // as one group order (a wing): 8 on the tile, every squadron within a step of it
        var g = Fix(ten, new[] { "Mandate" });
        g.Begin();
        foreach (int i in ids) g.PutForTest(i, new Tile(-3, 8), 0);
        g.Submit(Side.Collective, new MoveOrder(ids, new[] { dest }));
        Steps(g, 11); // applied next tick, planned on the next beat
        StepUntil(g, () => ids.All(i => U(g, i).Order == OrderKind.None), 2000);
        var gat = ids.Select(i => U(g, i).Anchor).ToList();
        Assert.Equal(8, gat.Count(x => x == dest));
        Assert.All(gat, x => Assert.True(Field.Within(x, dest, 1)));
    }

    [Fact] // m7-battle-tactical T72, §4.7, §13.3 (squadrons ignore other units, turn instantly)
    public void SquadronsFlyThroughShips()
    {
        var b = Fix(new[] { "Fang" }, new[] { "Mandate", "Mandate" }); // Mandates 0, 1; the Fang 2
        Passive(b, new[] { 0, 1 });
        b.Begin();
        b.PutForTest(2, new Tile(0, -3), 0);
        b.PutForTest(0, new Tile(0, -1), 0);
        b.PutForTest(1, new Tile(0, 1), 0);
        int t0 = b.Tick;
        b.Submit(Side.Collective, new MoveOrder(new[] { 2 }, new[] { new Tile(0, 3) }));
        int t = StepUntil(b, () => U(b, 2).Anchor == new Tile(0, 3), 400) - t0;
        Assert.True(t > 0);
        // speed 20 + 10 x 10 = 120 per tick, 6 orthogonal steps of 1,200 = 60 ticks, no turns, no detour
        Assert.InRange(t, 58, 63);
    }

    // ---------------------------------------------------------------- orders

    [Fact] // m7-battle-tactical §11 (reject reasons): the screen asks before a paused order shows; asking changes nothing
    public void WouldRejectAnswersAsStepWould()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Writ" });
        b.Begin();
        var orders = new TacticalOrder[]
        {
            new MoveOrder(new[] { 3 }, new[] { new Tile(0, 0) }),
            new DefendOrder(new[] { 1 }, 2),
            new LaunchOrder(2),
            new MoveOrder(new[] { 1 }, new[] { new Tile(0, 2) }),
        };
        var asked = orders.Select(o => b.WouldReject(Side.Hand, o)).ToList();
        Assert.Equal(new[] { Reject.Docked, Reject.NotSquadron, Reject.NotCarrier, null }, asked);
        Assert.Empty(b.OrderLog);
        var seqs = orders.Select(o => b.Submit(Side.Hand, o)).ToList();
        b.Step();
        var ev = b.DrainEvents(Side.Hand).OfType<OrderRejected>().ToList();
        for (int i = 0; i < orders.Length; i++)
            Assert.Equal(asked[i], ev.FirstOrDefault(r => r.Seq == seqs[i])?.Reason);
    }

    [Fact] // m7-battle-tactical T73, §11 (Defend, Recall, Launch, SetWing, Retreat: reject reasons)
    public void FighterOrderRejects()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Writ" });
        b.Begin();
        var seqs = new List<(long, string)>
        {
            (b.Submit(Side.Hand, new MoveOrder(new[] { 3 }, new[] { new Tile(0, 0) })), Reject.Docked),
            (b.Submit(Side.Hand, new DefendOrder(new[] { 1 }, 2)), Reject.NotSquadron),
            (b.Submit(Side.Hand, new LaunchOrder(2)), Reject.NotCarrier),
            (b.Submit(Side.Hand, new RecallOrder(1)), Reject.NoneOut),
            (b.Submit(Side.Hand, new SetWingOrder(new[] { 1 })), Reject.NotSquadron),
        };
        b.Step();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 52);
        seqs.Add((b.Submit(Side.Hand, new RetreatOrder(new[] { 3 })), Reject.Squadron));
        seqs.Add((b.Submit(Side.Hand, new DefendOrder(new[] { 3 }, 0)), Reject.NotFriendlyCapital));
        seqs.Add((b.Submit(Side.Hand, new LaunchOrder(1)), Reject.NoneDocked));
        b.Step();
        var ev = b.DrainEvents(Side.Hand).OfType<OrderRejected>().ToList();
        foreach (var (seq, why) in seqs) Assert.Contains(ev, r => r.Seq == seq && r.Reason == why);
        // SetWing splits a wing
        long ok = b.Submit(Side.Hand, new SetWingOrder(new[] { 4 }));
        b.Step();
        Assert.DoesNotContain(b.DrainEvents(Side.Hand).OfType<OrderRejected>(), r => r.Seq == ok);
        Assert.NotEqual(U(b, 3).Wing, U(b, 4).Wing);
    }

    [Fact] // m7-battle-tactical T74, §13.4 (recall, dock after DockTicks, repair up to the living craft, no torpedo rearm)
    public void RecallDocksAndRepairs()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher" });
        Passive(b, new[] { 1, 2 });
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 52);
        b.Submit(Side.Hand, new MoveOrder(new[] { 2 }, new[] { new Tile(U(b, 1).Anchor.X + 3, U(b, 1).Anchor.Y) }));
        StepUntil(b, () => U(b, 2).Order == OrderKind.None, 400);
        b.SetHullForTest(2, 60_000); // 8 craft (ceil 60 / 8) with 60 of their 64 hull
        b.Submit(Side.Hand, new RecallOrder(1));
        int on = StepUntil(b, () => U(b, 2).Anchor == U(b, 1).Anchor && U(b, 2).StepPermille == 0, 400);
        int docked = StepUntil(b, () => U(b, 2).Docked, 400);
        Assert.InRange(docked - on, 19, 22);
        Assert.Contains(b.DrainEvents(Side.Hand), e => e is SquadronDocked { Squadron: 2, Carrier: 1 });
        Steps(b, 100);
        Assert.Equal(64_000, U(b, 2).Hull); // repaired to 8 craft x 8, lost craft not replaced
        Assert.Equal(8, U(b, 2).Craft);
        var r = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher" }, new TacticalParams { ClosingField = false, DockReplacesCraft = true });
        Passive(r, new[] { 1, 2 });
        r.Begin();
        r.SetHullForTest(2, 60_000);
        Steps(r, 400);
        Assert.Equal(96_000, U(r, 2).Hull);
    }

    [Fact] // m7-battle-tactical T75, §11 (Defend), §12 (defensive squadrons defend their carrier)
    public void DefendersEngageSquadronsNearTheShip()
    {
        var b = Fix(new[] { "Fang" }, new[] { "Mandate:Thresher*2" }); // the Mandate 0, the Fang 1, Threshers 2, 3
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(0));
        Steps(b, 52);
        var m = U(b, 0).Anchor;
        b.Submit(Side.Hand, new DefendOrder(new[] { 2 }, 0));
        Steps(b, 12);
        Assert.Equal(OrderKind.Defend, U(b, 2).Order);
        // a Fang comes next to the Mandate: the defenders go for it
        b.PutForTest(1, new Tile(m.X + 1, m.Y - 1), 3);
        int t = StepUntil(b, () => U(b, 2).Anchor == U(b, 1).Anchor && U(b, 3).Anchor == U(b, 1).Anchor, 200);
        Assert.True(t > 0); // the one with no order (defensive behaviour) defends its carrier too
    }

    // ---------------------------------------------------------------- fire

    [Fact] // m7-battle-tactical T76, §10.7 (dogfight first, torpedoes once, all together)
    public void SquadronTargetsAndTorpedoes()
    {
        // a Breaker (Collective torpedo bomber) next to an unshielded Hand ship and a Thresher on that ship's tile
        var b = Fix(new[] { "Breaker" }, new[] { "Injunction:Thresher" }); // the Injunction 0, the Breaker 1, the Thresher 2
        Passive(b, new[] { 0 });
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(0));
        Steps(b, 52);
        var m = U(b, 0).Anchor;
        b.SetBehaviourForTest(2, Behaviour.Passive);
        b.PutForTest(1, new Tile(m.X, m.Y - 1), 3);
        Assert.True(U(b, 1).TorpedoesLeft > 0);
        b.DrainEvents(null);
        Steps(b, 12);
        var salvos = b.DrainEvents(null).OfType<Salvo>().Where(s => s.Shooter == 1).ToList();
        Assert.NotEmpty(salvos);
        Assert.All(salvos, s => Assert.Equal(2, s.Target)); // the enemy squadron first
        // the squadron gone: the Breaker turns on the ship; torpedoes go once
        b.KillForTest(2);
        b.SetShieldForTest(0, 0);
        Steps(b, 60);
        var torps = b.DrainEvents(null).OfType<Salvo>().Where(s => s.Shooter == 1 && s.Weapon == WeaponKind.Torpedo).ToList();
        Assert.Single(torps);
        Assert.Equal(0, torps[0].Target);
        Assert.Equal(0, U(b, 1).TorpedoesLeft);
    }

    [Fact] // m7-battle-tactical T79, §10.5 (LasersPreferSquadrons)
    public void LasersPreferSquadrons()
    {
        foreach (bool on in new[] { true, false })
        {
            // the Ark 0 and the Warrant 1 (heavy cannon reach 6, lasers reach 2) facing north; a Fang (2) one tile north of it, the Ark three
            var b = Fix(new[] { "Ark", "Fang" }, new[] { "Warrant" }, new TacticalParams { ClosingField = false, LasersPreferSquadrons = on });
            Passive(b, new[] { 0, 2 });
            b.Begin();
            b.PutForTest(1, new Tile(0, 2), 0);
            b.PutForTest(2, new Tile(0, 1), 3);
            b.PutForTest(0, new Tile(0, -1), 3);
            b.DrainEvents(null);
            Steps(b, 31);
            var salvos = b.DrainEvents(null).OfType<Salvo>().Where(x => x.Shooter == 1).ToList();
            var lasers = salvos.Where(x => x.Weapon == WeaponKind.LaserCannon).ToList();
            var heavy = salvos.Where(x => x.Weapon == WeaponKind.HeavyCannon).ToList();
            Assert.NotEmpty(heavy);
            Assert.All(heavy, x => Assert.Equal(0, x.Target)); // heavy cannon: the capital ship in reach, never the squadron
            if (on)
            {
                Assert.NotEmpty(lasers);
                Assert.All(lasers, x => Assert.Equal(2, x.Target)); // lasers: the squadron first
            }
            else Assert.DoesNotContain(lasers, x => x.Target == 2); // today: one target per side
        }
    }

    [Fact] // m7-battle-tactical T80, §16.2 (the scripted defender is not pulled out by what its scouts see)
    public void ScriptedDefenderHoldsAgainstFarSightings()
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.None, "Ark"), Hand = Side_(Commander.Scripted, "Mandate:Thresher"), Owner = Side.Hand,
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, FieldSeed = 1,
        };
        var b = TB.Create(setup, null, NoClose); // the Ark 0, the Mandate 1, the Thresher 2
        b.SetBehaviourForTest(0, Behaviour.Passive);
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 60);
        var ark = U(b, 0).Anchor;
        b.Submit(Side.Hand, new MoveOrder(new[] { 2 }, new[] { new Tile(ark.X, ark.Y + 3) }));
        Assert.True(StepUntil(b, () => b.SeenForTest(Side.Hand, 0), 2000) > 0); // the scout sees the Ark far from the Mandate
        Steps(b, 100);
        Assert.Equal(Behaviour.Defensive, U(b, 1).Behaviour); // the Mandate holds its home ground
        Assert.NotEqual(OrderKind.Attack, U(b, 1).Order);
        // the Ark comes within the Mandate's own sight: now it goes in
        var m = U(b, 1).Anchor;
        b.PutForTest(0, new Tile(m.X, m.Y - 2), 3); // close enough to see through its passive stealth
        Steps(b, 30);
        Assert.Equal(Behaviour.Aggressive, U(b, 1).Behaviour);
    }

    // ---------------------------------------------------------------- carriers lost, stranded squadrons, the end

    [Fact] // m7-battle-tactical T44
    public void CarrierDestroyedWithSquadronsDocked()
    {
        foreach (bool spare in new[] { true, false })
        {
            var hand = spare ? new[] { "Mandate:Thresher*2", "Mandate:Thresher*2", "Mandate" } : new[] { "Mandate:Thresher*2", "Mandate:Thresher*2", "Writ" };
            var b = Fix(new[] { "Ark" }, hand);
            Passive(b, Enumerable.Range(0, 8));
            b.Begin();
            b.Submit(Side.Hand, new LaunchOrder(1)); // squadrons 4, 5 out; 6, 7 stay docked on Mandate 2
            Steps(b, 52);
            b.KillForTest(2);
            Steps(b, 1);
            var mid = b.ObserverView();
            Assert.DoesNotContain(mid.Own, u => u.Id == 6 || u.Id == 7);
            b.KillForTest(1);
            Steps(b, 10);
            Assert.True(In(b, 4) && In(b, 5)); // launched ones fight on
            Assert.Equal(-1, U(b, 4).Carrier);
            b.KillForTest(0);
            Steps(b, 2);
            Assert.Equal(Phase.Ended, b.Phase);
            var r = b.Result!;
            Assert.Equal(UnitEnd.LostWithCarrier, r.Units[6].End);
            Assert.Equal(UnitEnd.LostWithCarrier, r.Units[7].End);
            var end = spare ? UnitEnd.OnField : UnitEnd.LostNoBerth;
            Assert.Equal(end, r.Units[4].End);
            Assert.Equal(end, r.Units[5].End);
            Assert.Equal(spare ? 4 : 6, r.Summary.HandLosses); // 2 Mandates + 2 lost with the carrier (+ 2 with no berth)
        }
    }

    [Fact] // m7-battle-tactical T56
    public void SquadronOnlySide()
    {
        var b = Fix(new[] { "Fang", "Fang", "Fang", "Fang" }, new[] { "Mandate" }, new TacticalParams(), owner: Side.Hand, cmd: Commander.Scripted); // Hand home: in a neutral system the Mandate chased the Fangs into their half and its closing rows forced it out (QA-154)
        b.Begin();
        b.Step();
        Assert.Equal(Phase.Running, b.Phase);
        var r = b.Run();
        Assert.False(r.EndedByCap);
        Assert.Equal(BattleOutcome.Annihilated, r.Summary.CollectiveOutcome);
        Assert.Equal(BattleOutcome.Victorious, r.Summary.HandOutcome);
        Assert.All(r.Units.Where(u => u.Side == Side.Collective), u => Assert.NotEqual(UnitEnd.OnField, u.End));
        Assert.True(r.Ticks > 100);
    }

    [Fact] // m7-battle-tactical T57
    public void StrandedSquadrons()
    {
        foreach (bool second in new[] { false, true })
        {
            var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*6", second ? "Mandate" : "Writ" });
            Passive(b, Enumerable.Range(0, 9));
            b.Begin();
            b.Submit(Side.Hand, new LaunchOrder(1));
            Steps(b, 52);
            Assert.Equal(second ? 0 : 6, U(b, 1).StrandedIfLeaves);
            Assert.Equal(0, b.View(Side.Hand).StrandedNow);
            b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
            // the Retreat recalls the wing (QA-152); sent away again at once, it is not aboard when the Mandate jumps
            b.Submit(Side.Hand, new MoveOrder(Enumerable.Range(3, 6).ToList(), new[] { new Tile(0, -10) }));
            Assert.True(StepUntil(b, () => !In(b, 1), 3000) > 0);
            Assert.Equal(second ? 0 : 6, b.View(Side.Hand).StrandedNow);
            Assert.All(Enumerable.Range(3, 6), id => Assert.True(In(b, id))); // they fight on
            b.KillForTest(0);
            Steps(b, 2);
            var r = b.Result!;
            foreach (int id in Enumerable.Range(3, 6))
            {
                Assert.Equal(second ? UnitEnd.OnField : UnitEnd.LostNoBerth, r.Units[id].End);
            }
            Assert.Equal(UnitEnd.Retreated, r.Units[1].End);
        }
    }

    // ---------------------------------------------------------------- a retreating carrier and its wing (QA-152, QA-153)

    /// <summary>The Hand's Mandate (id 1) with 6 Threshers (ids 3 to 8) launched on the south edge, a Writ (2), a passive Collective Ark (0).</summary>
    private static TB WingOut(TacticalParams? p = null, Tile? send = null)
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*6", "Writ" }, p);
        Passive(b, Enumerable.Range(0, 9));
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 52);
        if (send is Tile t)
        {
            b.Submit(Side.Hand, new MoveOrder(Enumerable.Range(3, 6).ToList(), new[] { t }));
            Steps(b, 1);
            StepUntil(b, () => Enumerable.Range(3, 6).All(id => U(b, id).Order == OrderKind.None), 600);
        }
        return b;
    }

    private static TacticalResult EndNow(TB b) { b.KillForTest(0); Steps(b, 2); return b.Result!; }

    [Fact] // m7-battle-tactical T96 (QA-152: a Retreat recalls the carrier's wing; it docks on the carrier under way and jumps with it)
    public void RetreatingCarrierRecallsItsWing()
    {
        var b = WingOut(send: new Tile(-4, 9));
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(8, 10) })); // under way along the south edge when it is told to leave
        Steps(b, 30);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(b, 1);
        Assert.All(Enumerable.Range(3, 6), id => Assert.Equal(OrderKind.Recall, U(b, id).Order));
        Assert.True(StepUntil(b, () => !In(b, 1), 3000) > 0);
        var r = EndNow(b);
        Assert.All(Enumerable.Range(3, 6), id => Assert.Equal(UnitEnd.Retreated, r.Units[id].End));
    }

    [Fact] // m7-battle-tactical T96b (QA-152: the jump waits for recalled squadrons within JumpWaitTiles, at most JumpWaitTicks)
    public void TheJumpWaitsForTheWing()
    {
        var p = NoClose with { JumpTicks = 5 };
        foreach (bool near in new[] { true, false })
        {
            // the Mandate stands on its edge: the countdown starts at once and ends 5 ticks later
            var b = WingOut(p, near ? new Tile(0, 10) : new Tile(0, 4));
            var dist = Enumerable.Range(3, 6).Select(id => Field.Steps(U(b, id).Anchor, U(b, 1).Anchor)).ToList();
            Assert.True(dist.All(d => near ? d <= p.JumpWaitTiles : d > p.JumpWaitTiles), $"m {U(b, 1).Anchor} steps {string.Join(",", dist)} " + string.Join(" ", Enumerable.Range(3, 6).Select(id => U(b, id).Anchor + U(b, id).Order.ToString())));
            int t0 = b.Tick;
            b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
            bool sawWait = false;
            int gone = StepUntil(b, () =>
            {
                sawWait |= b.View(Side.Hand).Own.Any(u => u.Id == 1 && u.WaitingForWing);
                return !In(b, 1);
            }, 3000);
            Assert.True(gone > 0);
            Assert.Equal(near, sawWait); // the screen can show "waiting for wing"
            var r = EndNow(b);
            if (near)
            {
                Assert.True(gone - t0 > p.JumpTicks + 1, "waited for its wing");
                Assert.True(gone - t0 <= p.JumpTicks + p.JumpWaitTicks + 2, "at most JumpWaitTicks after the countdown");
                Assert.All(Enumerable.Range(3, 6), id => Assert.Equal(UnitEnd.Retreated, r.Units[id].End));
            }
            else
            {
                Assert.True(gone - t0 <= p.JumpTicks + 2, "no wait for a wing beyond JumpWaitTiles");
                Assert.All(Enumerable.Range(3, 6), id => Assert.Equal(UnitEnd.LostNoBerth, r.Units[id].End)); // the Writ is no carrier
            }
        }
    }

    [Fact] // m7-battle-tactical T96c (QA-152: a second Retreat on a retreating carrier jumps now)
    public void SecondRetreatJumpsNow()
    {
        var p = NoClose with { JumpTicks = 5 };
        var b = WingOut(p, new Tile(0, 10));
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(b, 8); // the countdown is over; the jump waits for the wing
        Assert.True(In(b, 1));
        Assert.Contains(Enumerable.Range(3, 6), id => In(b, id) && !U(b, id).Docked);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(b, 1);
        Assert.False(In(b, 1));
        var r = EndNow(b);
        Assert.Contains(Enumerable.Range(3, 6), id => r.Units[id].End == UnitEnd.LostNoBerth); // those not aboard stay behind
    }

    [Fact] // m7-battle-tactical T97 (QA-153: at the end a carrier still on the field is a berth, counting down or not)
    public void CarrierCountingDownIsABerthAtTheEnd()
    {
        var b = WingOut();
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Assert.True(StepUntil(b, () => b.CountdownForTest(1) >= 0, 600) > 0);
        b.Submit(Side.Hand, new MoveOrder(Enumerable.Range(3, 6).ToList(), new[] { new Tile(0, 4) })); // the wing is out, the Mandate counts down
        Steps(b, 10);
        Assert.True(In(b, 1) && b.CountdownForTest(1) > 0);
        var r = EndNow(b); // the Hand holds the field while its Mandate counts down
        Assert.All(Enumerable.Range(3, 6), id => Assert.Equal(UnitEnd.OnField, r.Units[id].End));
        Assert.Equal(UnitEnd.OnField, r.Units[1].End);
    }

    [Theory] // m7-battle-tactical T96d (QA-152 mark: QA's set-up, both computer, seeds 201 to 400; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void TheEdictKeepsItsWingWhenItLeaves(Commander cmd)
    {
        SideSetup S(params ShipSetup[] x) => new(new[] { new FleetSetup(x.ToList(), 40) }, cmd);
        int left = 0, kept = 0;
        // the wing rule alone: the Hand's rearguard (§16.4.11) keeps a badly hurt Edict fighting instead of leaving, which halves this sample
        // of retreats; it is measured on its own (T108, report 16)
        var p = new TacticalParams();
        var noCover = new ComputerAdmiralParams { HandRearguard = false };
        for (ulong seed = 201; seed <= 400; seed++)
        {
            var b = TB.Create(new TacticalSetup
            {
                Collective = S(new ShipSetup("Barricade"), new ShipSetup("Barricade")),
                Hand = S(new ShipSetup("Edict", 1000, Enumerable.Repeat("Thresher", 4).ToList())),
                Owner = Side.Hand, BattleSeed = seed, FieldSeed = seed, KeepEvents = false,
            }, null, p, cmd == Commander.Computer ? new ComputerAdmiral(TacticalData.Default, p, Side.Hand, noCover) : new ComputerAdmiralV1(TacticalData.Default, p, Side.Hand, noCover), null);
            b.Begin();
            while (b.Phase == Phase.Running && b.Tick < 20000) b.Step();
            var r = b.Result!;
            if (r.Units[2].End != UnitEnd.Retreated) continue;
            left++;
            if (Enumerable.Range(3, 4).Count(i => r.Units[i].End == UnitEnd.Retreated) >= 3) kept++;
        }
        Assert.True(left >= 10, $"only {left} retreats");
        Assert.True(kept * 10 >= left * 9, $"kept 3 of 4 in {kept} of {left} retreats");
    }

    [Fact] // m7-battle-tactical T96f, §13.6, §14.3 (QA-152 seed 204; Admiral: the player's Retreat and the admiral's are one rule)
    public void LeavingCarrierTakesStrandedSquadrons()
    {
        // two Threshers based with no carrier (ids: Collective ships, the Hand's ships, then squadrons); the Hand's only carrier leaves
        var b = Fix(new[] { "Writ" }, new[] { "Edict", "Thresher", "Thresher" });
        Passive(b, Enumerable.Range(0, 4));
        b.Begin();
        var sq = Squads(b, Side.Hand);
        Assert.Equal(2, sq.Count);
        Assert.All(sq, id => Assert.Equal(-1, U(b, id).Carrier));
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(b, 2);
        Assert.All(sq, id => { Assert.Equal(1, U(b, id).Carrier); Assert.Equal(OrderKind.Recall, U(b, id).Order); });
        Assert.True(StepUntil(b, () => !In(b, 1), 4000) > 0);
        b.KillForTest(0);
        Steps(b, 2);
        Assert.All(sq, id => Assert.Equal(UnitEnd.Retreated, b.Result!.Units[id].End)); // it waited for them and took them home
        // another carrier of the side is up with a free berth: the leaving one takes none (they are not stranded)
        var c = Fix(new[] { "Writ" }, new[] { "Edict", "Mandate", "Thresher" });
        Passive(c, Enumerable.Range(0, 4));
        c.Begin();
        int t = Squads(c, Side.Hand).Single();
        c.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Steps(c, 2);
        Assert.Equal(-1, U(c, t).Carrier);
        Assert.NotEqual(OrderKind.Recall, U(c, t).Order);
    }

    [Fact] // m7-battle-tactical T104, §17.3: the hulk stretch is readable while it runs (the screen warns before the battle ends; Admiral on #630)
    public void HulkStretchIsReadable()
    {
        var b = Fix(new[] { "Rake" }, new[] { "Decree" });
        b.Begin();
        Passive(b, new[] { 0, 1 });
        Steps(b, 5);
        Assert.Null(b.HulkStretch);
        b.SetHitsForTest(0, 1, 4); b.SetHitsForTest(0, 3, 4);
        int at = b.Tick;
        Steps(b, 20);
        Assert.Equal(Phase.Running, b.Phase);
        Assert.True(b.HulkStretch.HasValue);
        var s = b.HulkStretch!.Value;
        Assert.Equal(Side.Collective, s.Side);
        Assert.InRange(s.FromTick, at, at + 10); // checked once a beat (BeatTicks 10)
    }

    [Fact] // m7-battle-tactical §18.4: a reader learns a unit's class only from its own units and enemies it has seen (screen, Ponytail on #631)
    public void KnownClassNameKeepsTheFog()
    {
        var b = Fix(new[] { "Rake" }, new[] { "Decree" });
        b.PutForTest(0, new Tile(0, -14), 3); // the Collective's Rake far north, the Hand's Decree far south: neither sees the other
        b.PutForTest(1, new Tile(0, 14), 0);
        Passive(b, new[] { 0, 1 });
        b.Step();
        Assert.Empty(b.View(Side.Hand).Enemies);
        Assert.Equal("Decree", b.KnownClassName(Side.Hand, 1)); // its own ship
        Assert.Null(b.KnownClassName(Side.Hand, 0));            // an enemy it never saw
        Assert.Equal("Rake", b.KnownClassName(null, 0));        // the observer knows all
        Assert.Null(b.KnownClassName(Side.Hand, -1));
        Assert.Null(b.KnownClassName(Side.Hand, 99));
        b.PutForTest(0, new Tile(0, 10), 3);                    // the Rake comes into sight
        b.Step();
        Assert.Contains(b.View(Side.Hand).Enemies, e => e.Id == 0);
        Assert.Equal("Rake", b.KnownClassName(Side.Hand, 0));
        Assert.Null(b.KnownClassName(Side.Collective, 99));
    }

    [Fact] // m7-battle-tactical T104, §17.3 (Admiral on QA-155: a side left with only hulks loses once the other side can hurt it)
    public void HulksEndTheBattle()
    {
        // a hulk = no working weapon and no working engines; the Decree can hurt it (passive: what counts is that it could)
        TB Run(string coll, bool guns, bool engines)
        {
            var b = Fix(new[] { coll }, new[] { "Decree" });
            b.Begin();
            Passive(b, new[] { 0, 1 });
            if (!guns) b.SetHitsForTest(0, 1, 4);
            if (!engines) b.SetHitsForTest(0, 3, 4);
            return b;
        }
        var h = Run("Rake", false, false);
        var hand = new List<TacticalEvent>(); var col = new List<TacticalEvent>();
        while (h.Phase == Phase.Running && h.Tick < 400) { h.Step(); hand.AddRange(h.DrainEvents(Side.Hand)); col.AddRange(h.DrainEvents(Side.Collective)); }
        Assert.Equal(Phase.Ended, h.Phase);
        Assert.InRange(h.Result!.Ticks, 100, 112);
        Assert.True(h.Result.EndedHulks);
        Assert.Equal(UnitEnd.Destroyed, h.Result.Units[0].End);
        Assert.Equal(BattleOutcome.Annihilated, h.Result.Summary.CollectiveOutcome);
        Assert.Equal(BattleOutcome.Victorious, h.Result.Summary.HandOutcome);
        Assert.Contains(hand, e => e is HulksLost l && l.Side == Side.Collective); // both sides are told why
        Assert.Contains(col, e => e is HulksLost l && l.Side == Side.Collective);
        // not a hulk: guns out but engines working (it can leave), or engines out but a gun working (it can still hurt)
        foreach (var (guns, engines) in new[] { (false, true), (true, false) })
        {
            var b = Run("Rake", guns, engines);
            Steps(b, 400);
            Assert.Equal(Phase.Running, b.Phase);
        }
        // a hulk carrier with a squadron still aboard is not a side of hulks; once the squadron is gone it is
        var c = Run("Ark:Breaker", false, false);
        Steps(c, 400);
        Assert.Equal(Phase.Running, c.Phase);
        int sq = Squads(c, Side.Collective).Single();
        c.Submit(Side.Collective, new LaunchOrder(0));       // out on the field it still counts
        Assert.True(StepUntil(c, () => In(c, sq) && !U(c, sq).Docked, 400) > 0);
        Steps(c, 200);
        Assert.Equal(Phase.Running, c.Phase);
        c.KillForTest(sq);
        Steps(c, 150);
        Assert.Equal(Phase.Ended, c.Phase);
        Assert.True(c.Result!.EndedHulks);
        // the switch off: the hulk sits on (rule B does not apply: the Decree can hurt it)
        var off = TB.Create(new TacticalSetup { Collective = Side_(Commander.None, "Rake"), Hand = Side_(Commander.None, "Decree"), Diameter = 30, BattleSeed = 1, FieldSeed = 1 },
            null, new TacticalParams { ClosingField = false, HulksEndBattle = false });
        off.Begin();
        Passive(off, new[] { 0, 1 });
        off.SetHitsForTest(0, 1, 4); off.SetHitsForTest(0, 3, 4);
        Steps(off, 400);
        Assert.Equal(Phase.Running, off.Phase);
    }

    [Fact] // m7-battle-tactical T8b, §3, §7.3 (step 6 marks, row 1d seed 69: a ship frozen half-way through a step held the tile ahead for good)
    public void AShipWhoseEnginesDieMidStepStaysAndFreesTheTileAhead()
    {
        var b = Fix(new[] { "Rake" }, new[] { "Decree" });
        b.Begin();
        Passive(b, new[] { 0, 1 });
        int east = Dirs.Of(new Tile(0, 0), new Tile(1, 0)), west = Dirs.Of(new Tile(1, 0), new Tile(0, 0));
        b.PutForTest(0, new Tile(0, 0), east);
        b.PutForTest(1, new Tile(4, 0), west);
        b.Submit(Side.Collective, new MoveOrder(new[] { 0 }, new[] { new Tile(3, 0) }));
        Steps(b, 3); // the Rake is on its way to (1, 0) and has claimed it
        Assert.Equal(new Tile(0, 0), U(b, 0).Anchor);
        b.SetHitsForTest(0, 3, 4); // engines shot to sublight 0 half-way
        Steps(b, 50);
        Assert.Equal(new Tile(0, 0), U(b, 0).Anchor); // it stays on the tile it was leaving
        // the tile it had claimed is free: the Decree goes through it
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(1, 0) }));
        StepUntil(b, () => U(b, 1).Anchor == new Tile(1, 0), 400);
        Assert.Equal(new Tile(1, 0), U(b, 1).Anchor);
        Assert.Equal(new Tile(0, 0), U(b, 0).Anchor);
    }

    [Fact] // m7-battle-tactical T104c, §17.3 (deploy-closer PR: a gunless ship with engines but no hyperdrive can neither hurt nor leave)
    public void AGunlessShipThatCannotJumpIsAHulk()
    {
        foreach (bool hyper in new[] { true, false })
        {
            var b = Fix(new[] { "Rake" }, new[] { "Decree" });
            b.Begin();
            Passive(b, new[] { 0, 1 });
            b.SetHitsForTest(0, 1, 4); // guns out, engines working
            if (!hyper) b.SetHitsForTest(0, 4, Math.Max(1, TacticalData.Default.Class("Rake").HyperdriveComponents));
            Steps(b, 400);
            if (hyper) { Assert.Equal(Phase.Running, b.Phase); continue; } // it can still leave: not a hulk
            Assert.Equal(Phase.Ended, b.Phase);
            Assert.True(b.Result!.EndedHulks);
            Assert.InRange(b.Result.Ticks, 100, 112);
            Assert.Equal(UnitEnd.Destroyed, b.Result.Units[0].End);
        }
    }

    [Fact] // m7-battle-tactical T104b, §17.3 (Admiral on Ponytail's #601 finding: a hulk already jumping out is leaving, not lost)
    public void AHulkJumpingOutIsNotLost()
    {
        foreach (bool interdicted in new[] { false, true })
        {
            // a Rake with guns and engines shot away on the north edge row, ordered out; its hyperdrive works
            var b = Fix(new[] { "Rake" }, new[] { "Decree", "Subpoena" });
            b.Begin();
            Passive(b, new[] { 0, 1, 2 });
            b.PutForTest(0, new Tile(0, -15), 0);
            b.SetHitsForTest(0, 1, 4); b.SetHitsForTest(0, 3, 4);
            if (interdicted) b.Submit(Side.Hand, new InterdictionOrder(2, true)); // the Subpoena's field blocks every jump countdown
            Steps(b, 2);
            b.Submit(Side.Collective, new RetreatOrder(new[] { 0 }));
            Steps(b, 400);
            Assert.Equal(Phase.Ended, b.Phase);
            if (!interdicted)
            {
                // JumpTicks 150 > HulkTicks 100: the countdown runs to the end and the Rake jumps
                Assert.Equal(UnitEnd.Retreated, b.Result!.Units[0].End);
                Assert.False(b.Result.EndedHulks);
                Assert.Equal(BattleOutcome.Retreated, b.Result.Summary.CollectiveOutcome);
            }
            else
            {
                Assert.Equal(UnitEnd.Destroyed, b.Result!.Units[0].End); // the field holds its countdown stopped: a hulk, lost after HulkTicks
                Assert.True(b.Result.EndedHulks);
                Assert.InRange(b.Result.Ticks, 100, 115);
            }
        }
    }

    [Fact] // m7-battle-tactical T96e, §13.1, §14.3 (a Retreat order stops a launch under way; T96d seed 257)
    public void RetreatStopsALaunchUnderWay()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Writ" });
        Passive(b, Enumerable.Range(0, 5));
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        Steps(b, 10);
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Assert.True(StepUntil(b, () => !In(b, 1), 3000) > 0);
        b.KillForTest(0);
        Steps(b, 2);
        Assert.Equal(UnitEnd.Retreated, b.Result!.Units[3].End);
        Assert.Equal(UnitEnd.Retreated, b.Result.Units[4].End);
    }

    [Fact] // m7-battle-tactical T77, §13.6 (a retreating carrier takes its docked squadrons)
    public void RetreatingCarrierTakesItsDockedSquadrons()
    {
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher*2", "Writ" });
        Passive(b, Enumerable.Range(0, 5));
        b.Begin();
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }));
        Assert.True(StepUntil(b, () => !In(b, 1), 3000) > 0);
        Assert.False(In(b, 3));
        b.KillForTest(0);
        Steps(b, 2);
        Assert.Equal(UnitEnd.Retreated, b.Result!.Units[3].End);
        Assert.Equal(UnitEnd.Retreated, b.Result.Units[4].End);
    }

    [Fact] // m7-battle-tactical T78, §17.2 (launched squadrons of an attacker on closed rows are lost)
    public void ClosedRowsTakeSquadrons()
    {
        var p = new TacticalParams { ClosingQuietTicks = 50, ClosingStepTicks = 10, ClosingTravelExtraTicks = 0 };
        var b = Fix(new[] { "Ark" }, new[] { "Mandate:Thresher" }, p, owner: Side.Collective); // the Hand attacks: only its half closes
        Passive(b, Enumerable.Range(0, 3));
        b.Begin();
        b.Submit(Side.Hand, new LaunchOrder(1));
        b.Submit(Side.Hand, new MoveOrder(new[] { 1 }, new[] { new Tile(0, 0) }));
        Steps(b, 52);
        var lost = StepUntil(b, () => b.DrainEvents(null).Any(e => e is SquadronLost { Squadron: 2 }), 6000);
        Assert.True(lost > 0);
    }

    [Fact] // m7-battle-tactical T50 (with squadrons: 6 Mandates + 12 squadrons v 3 Arks + 2 Barricades)
    public void DeterminismWithSquadrons()
    {
        static TacticalSetup S(ulong seed) => new()
        {
            Hand = Side_(Commander.Scripted, "Mandate:Thresher,Sickle", "Mandate:Thresher,Sickle", "Mandate:Thresher,Sickle", "Mandate:Thresher,Sickle",
                "Mandate:Thresher,Sickle", "Mandate:Thresher,Sickle"),
            Collective = Side_(Commander.Scripted, "Ark", "Ark", "Ark", "Barricade", "Barricade"),
            Owner = Side.Hand, FieldSeed = 3, BattleSeed = seed, DebrisPercent = 8,
        };
        var a = TB.Create(S(9)); var c = TB.Create(S(9));
        a.Begin(); c.Begin();
        bool launched = false;
        while (a.Phase == Phase.Running)
        {
            a.Step(); c.Step();
            Assert.Equal(a.StateHash(), c.StateHash());
            launched |= a.DrainEvents(null).Any(e => e is SquadronLaunched);
        }
        Assert.True(launched);
        Assert.Equal(a.Result!.Hash, c.Result!.Hash);
        Assert.Equal(a.Result.Summary.Draws, c.Result.Summary.Draws);
        Assert.True(a.Result.Units.Where(u => u.ClassName is "Thresher" or "Sickle").Sum(u => u.Shots) > 0);
    }

    [Fact] // m7-battle-tactical T82: a whole wing of 6 recalled onto one carrier, mid-step, all dock (screen lead's Recall repro, Admiral 2026-12-12)
    public void RecallDocksAWholeWingOfSix()
    {
        var b = TB.Create(new TacticalSetup
        {
            Collective = Side_(Commander.None, "Rake"),
            Hand = Side_(Commander.None, "Mandate:Sickle*4,Gleaner*2", "Decree:Thresher*2"),
            Owner = Side.Collective, BattleSeed = 1, FieldSeed = 3, DebrisPercent = 8, KeepEvents = true,
        }, null, NoClose);
        b.Begin();
        var m = b.View(Side.Hand).Own.First(u => u.ClassName == "Mandate");
        var d = b.View(Side.Hand).Own.First(u => u.ClassName == "Decree");
        b.Submit(Side.Hand, new LaunchOrder(m.Id));
        Steps(b, 60);
        var sq = b.View(Side.Hand).Own.Where(u => u.IsSquadron && !u.Docked).Select(u => u.Id).ToList();
        Assert.Equal(6, sq.Count);
        b.Submit(Side.Hand, new DefendOrder(sq, d.Id));
        Steps(b, 30);
        Assert.Contains(b.View(Side.Hand).Own.Where(u => sq.Contains(u.Id)), u => u.StepFrom != u.StepTo); // some are mid-step when recalled
        b.Submit(Side.Hand, new RecallOrder(m.Id));
        int done = StepUntil(b, () => U(b, m.Id).DockedSquadrons!.Count == 6, 600);
        Assert.True(done > 0, "not every squadron docked: " + string.Join(" ", b.View(Side.Hand).Own.Where(u => sq.Contains(u.Id) && !u.Docked).Select(u => $"{u.Id}@{u.Anchor}")));
    }

    [Fact] // m7-battle-tactical T83: views for the screen (Admiral 2026-12-12): stranded if several ships leave, seen squadrons' craft, own closing clock only
    public void ScreenViewsForSquadronsAndClosing()
    {
        // two carriers each with 2 squadrons out and no other carrier: each alone strands 0 (the other has room), together all 4
        var b = Fix(new[] { "Rake" }, new[] { "Decree:Sickle*2", "Decree:Sickle*2", "Writ" });
        b.PutForTest(0, new Tile(0, -12), 3);
        var hand = b.View(Side.Hand).Own;
        var decrees = hand.Where(u => u.ClassName == "Decree").Select(u => u.Id).ToList();
        foreach (int c in decrees) b.Submit(Side.Hand, new LaunchOrder(c));
        Steps(b, 80);
        Assert.Equal(4, b.View(Side.Hand).Own.Count(u => u.IsSquadron && !u.Docked));
        Assert.Equal(4, b.StrandedIfTheseLeave(Side.Hand, decrees));
        Assert.Equal(b.View(Side.Hand).Own.Single(u => u.Id == decrees[0]).StrandedIfLeaves, b.StrandedIfTheseLeave(Side.Hand, new[] { decrees[0] }));
        // a seen enemy squadron shows its craft
        var q = b.View(Side.Hand).Own.First(u => u.IsSquadron && !u.Docked);
        b.PutForTest(q.Id, new Tile(0, -11), 0);
        Steps(b, 2);
        var seen = b.View(Side.Collective).Enemies.Single(e => e.Id == q.Id);
        Assert.Equal(12, seen.Craft);
        // closing clock: each side sees only its own entry
        var c2 = Fix(new[] { "Writ" }, new[] { "Writ" }, new TacticalParams { NoFightTicks = 1_000_000 }, owner: Side.Hand);
        c2.Begin();
        Assert.True(c2.View(Side.Collective).TicksToClose[(int)Side.Collective] > 0);
        Assert.Equal(-1, c2.View(Side.Hand).TicksToClose[(int)Side.Collective]);
        Assert.True(c2.ObserverView().TicksToClose[(int)Side.Collective] > 0);
    }

    [Fact] // m7-battle-tactical T83b: a target that leaves the field unseen (Dev lead on #581: no fog leak)
    public void TargetGoneUnseenIsChasedToItsMarker()
    {
        // ids: Rake 0; Writs 1 and 2; the Fang squadron 3
        var b = Fix(new[] { "Rake", "Fang" }, new[] { "Writ", "Writ" });
        b.PutForTest(0, new Tile(0, -14), 3);
        b.PutForTest(3, new Tile(0, -5), 3);
        b.PutForTest(1, new Tile(0, 0), 0);
        b.PutForTest(2, new Tile(-12, 8), 0);
        foreach (int id in new[] { 0, 1, 2, 3 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.Step();
        Assert.True(b.SeenForTest(Side.Collective, 1));
        b.Submit(Side.Collective, new AttackOrder(new[] { 3 }, 1));
        b.Submit(Side.Collective, new AttackOrder(new[] { 0 }, 1));
        b.Step();
        // the Writ slips out of sight, then is destroyed where the Collective cannot see it
        b.PutForTest(1, new Tile(13, -1), 0);
        for (int i = 0; i < 10 && b.SeenForTest(Side.Collective, 1); i++) b.Step();
        Assert.False(b.SeenForTest(Side.Collective, 1));
        Assert.Contains(b.View(Side.Collective).Markers, m => m.Id == 1);
        b.KillForTest(1);
        b.DrainEvents(Side.Collective);
        for (int i = 0; i < 10; i++) b.Step();
        var v = b.View(Side.Collective);
        Assert.Contains(v.Markers, m => m.Id == 1);
        Assert.All(v.Own.Where(u => u.Id is 0 or 3), u => Assert.Equal((OrderKind.Attack, 1), (u.Order, u.OrderTarget)));
        Assert.DoesNotContain(b.DrainEvents(Side.Collective), e => e is Praedra.Core.TacticalBattle.UnitDestroyed d && d.Unit == 1);
        // a new attack order on that marker is accepted, as it would be if the Writ were still there
        long seq = b.Submit(Side.Collective, new AttackOrder(new[] { 0 }, 1));
        b.Step();
        Assert.DoesNotContain(b.DrainEvents(Side.Collective).OfType<OrderRejected>(), r => r.Seq == seq);
        // the squadron reaches the marker and reports the target lost
        int lost = -1;
        for (int i = 0; i < 1200 && b.Phase == Phase.Running && lost < 0; i++)
        {
            b.Step();
            if (b.DrainEvents(Side.Collective).OfType<TargetLost>().Any(e => e.Unit == 3)) lost = b.Tick;
        }
        Assert.True(lost > 0, $"phase {b.Phase} tick {b.Tick} sq {U(b, 3).Anchor} {U(b, 3).Order} {U(b, 3).OrderTarget} markers {string.Join(",", b.View(Side.Collective).Markers.Select(m => m.Id + "@" + m.Anchor))}");
        Assert.True(Field.Within(U(b, 3).Anchor, new Tile(0, 0), 1)); // at the marker, or next to it when it saw the tile empty
        Assert.Equal(OrderKind.None, U(b, 3).Order);
    }

}

internal static class UnitViewMoving
{
    public static bool Moving(this UnitView u) => u.StepPermille > 0 || u.StepFrom != u.StepTo || (u.Path?.Count ?? 0) > 0;
}
