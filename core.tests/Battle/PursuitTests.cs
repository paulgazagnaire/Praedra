using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Fleets;
using Praedra.Core.Setup;
using Praedra.Core.Travel;

namespace Praedra.Core.Tests.Battle;

/// <summary>
/// Pursuit (Paul 2026-12-24): the enemy fled, the side it attacked goes after it, catches it, and that is the end of the chase. rule: m7-pursuit.
/// Small map A-B-C, B-D: Dodgers that meet a Mandate at B run back to A.
/// </summary>
public class PursuitTests
{
    private const string Corvette = "Dodger", Mandate = "Mandate";

    private static (BattleWorld W, PursuitModule P) World(bool on = true, PursuitParams? p = null, BattleRuleset r = BattleRuleset.New)
    {
        var w = new BattleWorld(new BattleParams { Ruleset = r, SubsystemRolls = false, New = new NewBattleParams { HoldBeamsHoldRetreat = false } }, galaxy: Near4());
        return (w, PursuitModule.Attach(w.Game, w.Fleets, w.Battles, on, p));
    }

    // the map of BattleWorld at a third of its size, so that a pursuit is a few days long
    private static Praedra.Core.Map.Galaxy Near4() => TestData.Synthetic(
        new[] { ("A", 0, 0), ("B", 30, 0), ("C", 60, 0), ("D", 30, 18) }, new[] { ("A", "B"), ("B", "C"), ("B", "D") });

    /// <summary>Four Dodgers from A attack a Mandate that stands at B and run home; stops on the day after the battle, before any order.</summary>
    private static (BattleWorld W, PursuitModule P, int Raiders, int Guard) Raid(bool on = true, PursuitParams? p = null, int raiders = 4, Side? holder = Side.Hand)
    {
        var (w, m) = World(on, p);
        w.Fleets.SetOwner("A", Side.Collective);
        if (holder is { } h) w.Fleets.SetOwner("B", h);
        int r = w.Fleet(Side.Collective, "A", Corvette, raiders), g = w.Fleet(Side.Hand, "B", Mandate, 1);
        w.Fleets.SubmitMove(Side.Collective, r, "B");
        for (int i = 0; i < 60 && w.Events<BattleEnded>().Count == 0; i++) w.Run();
        Assert.Equal("A", w.F(r).At);
        return (w, m, r, g);
    }

    // m7-pursuit P1: the enemy ran, the side it attacked is told where to and may go after it, that day only
    [Fact]
    public void P1_TheAttackedSideMayPursue()
    {
        var (w, m, r, g) = Raid();
        var c = Assert.Single(m.ChancesOf(Side.Hand));
        Assert.Equal(("B", w.Game.Day), (c.From, c.Day));
        Assert.Equal(new[] { g }, c.Fleets);
        var refuge = Assert.Single(c.Refuges);
        Assert.Equal("A", refuge.To);
        Assert.Equal(w.F(r).Ships, refuge.Ships);
        Assert.Empty(m.ChancesOf(Side.Collective));
        var told = Assert.Single(w.Events<PursuitOffered>());
        Assert.Equal((Side.Hand, "B", w.Game.Day), (told.Side, told.From, told.Day));
        w.Run();
        Assert.Empty(m.ChancesOf(Side.Hand));
        w.Fleets.SetOwner("C", Side.Hand);
        long late = m.SubmitPursue(Side.Hand, "B", "A");
        w.Run();
        Assert.Equal(PursuitReject.NoPursuit, w.Events<OrderRejected>().Single(o => o.Sequence == late).Reason);
        Assert.Null(w.F(g).Transit);
    }

    // m7-pursuit P2: a side that came to attack a system that is not its own gets no pursuit when the defenders run
    [Fact]
    public void P2_ThePureAttackerDoesNot()
    {
        var (w, m) = World();
        w.Fleets.SetOwner("B", Side.Collective); w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("C", Side.Hand);
        w.Fleet(Side.Collective, "B", Corvette, 4);
        int hand = w.Fleet(Side.Hand, "C", Mandate, 1);
        w.Fleets.SubmitMove(Side.Hand, hand, "B");
        for (int i = 0; i < 60 && w.Events<BattleEnded>().Count == 0; i++) w.Run();
        Assert.Single(w.Events<FleetRetreated>());
        Assert.Empty(m.ChancesOf(Side.Hand));
        Assert.Empty(w.Events<PursuitOffered>());
        Assert.Null(w.Game.State.Pursuits);
    }

    // m7-pursuit P3: whoever comes to the relief of its own system may pursue, though its fleet arrives on the day of the battle
    [Fact]
    public void P3_ReliefOfAnOwnSystemMay()
    {
        var (w, m) = World();
        w.Fleets.SetOwner("A", Side.Collective); w.Fleets.SetOwner("B", Side.Hand); w.Fleets.SetOwner("C", Side.Hand);
        w.Fleet(Side.Collective, "B", Corvette, 4);
        int hand = w.Fleet(Side.Hand, "C", Mandate, 1);
        w.Fleets.SubmitMove(Side.Hand, hand, "B");
        for (int i = 0; i < 60 && w.Events<BattleEnded>().Count == 0; i++) w.Run();
        Assert.Equal("D", Assert.Single(Assert.Single(m.ChancesOf(Side.Hand)).Refuges).To); // they came from nowhere, so they ran to the nearest
    }

    // m7-pursuit P4: at a neutral system the side that stood there first is the defender
    [Fact]
    public void P4_NeutralSystemWhoStoodThereFirst()
    {
        var (_, m, _, _) = Raid(holder: null);
        Assert.Single(m.ChancesOf(Side.Hand));
    }

    // m7-pursuit P5: the order does what the plan said: same fleets, same day; both sides are told
    [Fact]
    public void P5_TheFleetSetsOutAndArrivesAsPlanned()
    {
        var (w, m, r, g) = Raid();
        var plan = m.Plan(Side.Hand, "B", "A")!;
        Assert.Equal(new[] { g }, plan.Going); Assert.Empty(plan.Staying);
        Assert.Equal(w.Fleets.PlanPath(w.F(g), "A").TotalTicks, plan.Days); // the usual travel rules, no head start
        Assert.Equal(w.Game.Day + plan.Days, plan.ArrivalDay);
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run();
        var s = Assert.Single(w.Events<PursuitStarted>());
        Assert.Equal((Side.Hand, "B", "A", plan.ArrivalDay), (s.Side, s.From, s.To, s.ArrivalDay));
        Assert.Equal(w.F(r).Ships, s.Ships.Items);
        Assert.Equal(m.Running.Single(), m.PursuitOf(g));
        Assert.Equal(m.Running.Single(), m.HuntOf(w.F(r)));
        w.Run(plan.Days);
        Assert.Equal(plan.ArrivalDay, w.Events<FleetArrived>().Last(a => a.Fleet == g).Day);
    }

    // m7-pursuit P6: the hunted ships are stuck: no move, no split that leaves, and a move ordered earlier the same day is called back
    [Fact]
    public void P6_TheHuntedCannotLeave()
    {
        var (w, m, r, g) = Raid();
        w.Fleets.SubmitMove(Side.Collective, r, "B"); // before the hunters' order in the same Step
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run();
        Assert.Equal("A", w.F(r).At); Assert.Null(w.F(r).Transit);
        Assert.Equal(PathStatus.DrivesHot, w.Fleets.PlanPath(w.F(r), "B").Status);
        long move = w.Fleets.SubmitMove(Side.Collective, r, "B");
        long split = w.Game.Submit(q => new SplitFleetOrder(q, Side.Collective, r, w.F(r).Ships.Take(1).ToList(), "B"));
        // splitting without leaving is allowed and frees nobody
        w.Run();
        foreach (var seq in new[] { move, split }) Assert.Equal(RejectReason.DrivesHot, w.Events<OrderRejected>().Single(o => o.Sequence == seq).Reason);
        w.Fleets.SubmitSplitFleet(Side.Collective, r, w.F(r).Ships.Take(1));
        w.Run();
        Assert.Equal(2, w.Game.State.Fleets.Values.Count(f => f.At == "A"));
        Assert.All(w.Game.State.Fleets.Values.Where(f => f.At == "A"), f => Assert.NotNull(m.HuntOf(f)));
    }

    // m7-pursuit P7: caught: in the second battle the hunted cannot jump before their drives are cold, the chase ends with it and gives no new one
    [Theory]
    [InlineData(0)]
    [InlineData(60)]
    public void P7_CaughtAndOver(int hot)
    {
        var (w, m, r, g) = Raid(p: new PursuitParams { HotSeconds = hot }, raiders: 12);
        w.Fleets.SetOwner("D", Side.Collective); w.Fleets.SetOwner("B", Side.Collective); // somewhere to run to
        var plan = m.Plan(Side.Hand, "B", "A")!;
        int hunted = plan.Ships.Count;
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run(plan.Days);
        Assert.Equal(2, w.Events<BattleEnded>().Count);
        var second = w.Events<BattleEnded>()[1].Result;
        Assert.Equal("A", second.System);
        var refused = w.Events<RetreatRefused>().Where(e => e.System == "A").ToList();
        if (hot == 0) { Assert.Empty(refused); Assert.InRange(second.Seconds, 5, 6); }
        else { Assert.Equal(RetreatRefusal.HotDrives, Assert.Single(refused).Reason); Assert.True(second.Seconds >= hot || second.CollectiveSurvivors == 0, $"{second.Seconds} s"); }
        var e = Assert.Single(w.Events<PursuitEnded>());
        Assert.Equal((PursuitEnd.Caught, hunted, 0), (e.How, e.Hunted, e.OwnLost));
        Assert.Equal(second.CollectiveLosses, e.Destroyed);
        Assert.Equal(hunted, e.Destroyed + e.GotAway);
        if (hot > 0) Assert.True(e.Destroyed > 0, "a caught fleet pays");
        Assert.Null(w.Game.State.Pursuits);
        Assert.Single(w.Events<PursuitOffered>()); // one flight, one chase
        Assert.Empty(m.ChancesOf(Side.Hand));
    }

    // m7-pursuit P8: turning round: back where it came from after as many days as it flew; the hunted are free at once
    [Fact]
    public void P8_CallOff()
    {
        var (w, m, r, g) = Raid();
        var plan = m.Plan(Side.Hand, "B", "A")!;
        Assert.True(plan.Days >= 3, "the trip is long enough to turn round");
        int start = w.Game.Day;
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run(2);
        long off = m.SubmitCallOff(Side.Hand, g);
        w.Run();
        Assert.Contains(w.Events<OrderAccepted>(), o => o.Sequence == off);
        Assert.Equal(PursuitEnd.CalledOff, Assert.Single(w.Events<PursuitEnded>()).How);
        Assert.Null(w.Game.State.Pursuits);
        Assert.True(w.Fleets.PlanPath(w.F(r), "B").Ok);
        w.Run(5);
        var back = w.Events<FleetArrived>().Last(a => a.Fleet == g);
        Assert.Equal(("B", start + 4), (back.System, back.Day)); // two days out, two days back
        Assert.Single(w.Events<BattleEnded>());
    }

    // m7-pursuit P8b: turning round past a system on the way, on the day it passes and later: the whole way back, no day more
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void P8b_TurnBackAfterAStop(int after)
    {
        var (w, _) = World();
        int g = w.Fleet(Side.Hand, "A", Mandate, 1);
        w.Fleets.SubmitMove(Side.Hand, g, "C", new[] { "B" });
        while (w.Events<FleetPassed>().Count == 0) w.Run();
        int passed = w.Events<FleetPassed>().Single().Day, first = passed - 0;
        w.Run(after);
        int turned = w.Game.Day;
        w.Game.RegisterOrderHandler<TurnRound>((ctx, o) => { w.Fleets.TurnBack(ctx, w.F(g)); return OrderResult.Accept((i, d) => new OrderAccepted(i, d, o.Sequence, g)); });
        w.Game.Submit(q => new TurnRound(q, Side.Hand));
        for (int i = 0; i < 60 && w.F(g).At != "A"; i++) w.Run();
        Assert.Equal("A", w.F(g).At); Assert.Null(w.F(g).Transit);
        Assert.Equal(2 * turned, w.Events<FleetArrived>().Single().Day);
        Assert.Equal(2, w.Events<FleetPassed>().Count(p => p.System == "B") + (after == 0 ? 1 : 0));
        Assert.True(first > 0);
    }

    private sealed record TurnRound(long Sequence, Side Side) : Order(Sequence, Side);

    // m7-pursuit P9: all who fought and can be there in time go as one, at the speed of the slowest; who cannot be there in time stays
    [Fact]
    public void P9_TheyFlyTogether()
    {
        foreach (bool strict in new[] { false, true })
        {
            int quick = 0, slow = 0;
            (BattleWorld, PursuitModule, int, int) Set(int hold)
            {
                var (w0, m0) = World(p: new PursuitParams { HoldDays = hold });
                w0.Fleets.SetOwner("A", Side.Collective); w0.Fleets.SetOwner("B", Side.Hand);
                int r = w0.Fleet(Side.Collective, "A", Corvette, 4), g = w0.Fleet(Side.Hand, "B", Mandate, 1), s = w0.Fleet(Side.Hand, "B", Mandate, 1);
                w0.Obj(w0.F(s).Ships[0]).Hits = new List<int> { 0, 0, 0, 0, 1, 0 }; // its jump drive is hurt: it goes, but slowly
                quick = w0.Fleets.PlanPath(w0.F(g), "A").TotalTicks; slow = w0.Fleets.PlanPath(w0.F(s), "A").TotalTicks;
                w0.Battles.SubmitSetFleetOnContact(Side.Collective, r, OnContactMode.Retreat);
                w0.Fleets.SubmitMove(Side.Collective, r, "B");
                for (int i = 0; i < 60 && w0.Events<BattleEnded>().Count == 0; i++) w0.Run();
                return (w0, m0, g, s);
            }
            var (w, m, a, b) = Set(60);
            int lo = Math.Min(quick, slow), hi = Math.Max(quick, slow);
            Assert.NotEqual(lo, hi);
            if (strict) (w, m, a, b) = Set(lo);
            var plan = m.Plan(Side.Hand, "B", "A")!;
            int fast = quick < slow ? a : b;
            if (strict) { Assert.Equal(new[] { fast }, plan.Going); Assert.Single(plan.Staying); Assert.Equal(lo, plan.Days); }
            else { Assert.Equal(new[] { a, b }, plan.Going); Assert.Equal(hi, plan.Days); }
            m.SubmitPursue(Side.Hand, "B", "A");
            w.Run(plan.Days);
            Assert.All(plan.Going, id => Assert.Equal(plan.ArrivalDay, w.Events<FleetArrived>().Last(e => e.Fleet == id).Day));
            foreach (var id in plan.Staying) Assert.Equal("B", w.F(id).At);
        }
    }

    // m7-pursuit P10: nobody can be there within HoldDays: no pursuit is offered, so one that is offered always catches
    [Fact]
    public void P10_TooFarIsNotOffered()
    {
        var (w, m, _, _) = Raid(p: new PursuitParams { HoldDays = 1 });
        Assert.Empty(m.ChancesOf(Side.Hand)); Assert.Empty(w.Events<PursuitOffered>()); Assert.Null(w.Game.State.Pursuits);
        Assert.Throws<ArgumentOutOfRangeException>(() => World(p: new PursuitParams { HoldDays = 0 }));
    }

    // m7-pursuit P11: switched off, and in Classic whatever the switch says, there is no pursuit
    [Fact]
    public void P11_OffAndClassic()
    {
        var (w, m, _, _) = Raid(on: false);
        Assert.False(m.On); Assert.Empty(m.ChancesOf(Side.Hand)); Assert.Empty(w.Events<PursuitOffered>());
        long o = m.SubmitPursue(Side.Hand, "B", "A"); w.Run();
        Assert.Equal(PursuitReject.NoPursuit, w.Events<OrderRejected>().Single(e => e.Sequence == o).Reason);
        Assert.False(World(r: BattleRuleset.Classic).P.On);
        Assert.False(GameHost.New(1, new GameSettings { Battle = new BattleParams { Ruleset = BattleRuleset.Classic } }).Pursuits.On);
        Assert.True(GameHost.New(1).Pursuits.On);
    }

    // m7-pursuit P12: they scattered: one refuge has to be picked, and only the ships that fled there are held
    [Fact]
    public void P12_ScatteredPickOne()
    {
        var (w, m) = World();
        foreach (var s in new[] { "A", "D" }) w.Fleets.SetOwner(s, Side.Collective);
        w.Fleets.SetOwner("B", Side.Hand);
        int fromA = w.Fleet(Side.Collective, "A", Corvette, 2), fromD = w.Fleet(Side.Collective, "D", Corvette, 2), g = w.Fleet(Side.Hand, "B", Mandate, 1);
        int a = w.Fleets.PlanPath(w.F(fromA), "B").TotalTicks, d = w.Fleets.PlanPath(w.F(fromD), "B").TotalTicks;
        w.Fleets.SubmitMove(Side.Collective, fromA, "B");
        w.Run(a - d);
        w.Fleets.SubmitMove(Side.Collective, fromD, "B");
        w.Run(d);
        var c = Assert.Single(m.ChancesOf(Side.Hand));
        Assert.Equal(new[] { "A", "D" }, c.Refuges.Select(r => r.To));
        Assert.Null(m.Plan(Side.Hand, "B", "C"));
        m.SubmitPursue(Side.Hand, "B", "D");
        long second = m.SubmitPursue(Side.Hand, "B", "A"); // one flight, one chase
        w.Run();
        Assert.Equal(PursuitReject.NoPursuit, w.Events<OrderRejected>().Single(e => e.Sequence == second).Reason);
        Assert.NotNull(m.HuntOf(w.F(fromD))); Assert.Null(m.HuntOf(w.F(fromA)));
        Assert.True(w.Fleets.PlanPath(w.F(fromA), "B").Ok);
        Assert.Equal("D", w.F(g).Transit!.Path[^1]);
    }

    // m7-pursuit P13: the hunted may be reinforced and the hunters may lose: a trap; the end is told as it was
    [Fact]
    public void P13_ATrap()
    {
        var (w, m, r, g) = Raid();
        w.Fleet(Side.Collective, "A", "Ark", 8);
        var plan = m.Plan(Side.Hand, "B", "A")!;
        Assert.Equal(4, plan.Ships.Count); // what else waits there is not in the plan
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run(plan.Days);
        var e = Assert.Single(w.Events<PursuitEnded>());
        Assert.Equal((PursuitEnd.Caught, 4), (e.How, e.Hunted));
        Assert.Equal(1, e.OwnLost + (w.Game.State.Fleets.ContainsKey(g) ? 1 : 0));
        Assert.Empty(m.ChancesOf(Side.Collective)); // and no chase back
    }

    // m7-pursuit P14: a fleet set to Elusive tries again the second its drives are cold; before that it is held like any other
    [Fact]
    public void P14_ElusiveWaitsForColdDrives()
    {
        var (w, m, r, _) = Raid(p: new PursuitParams { HotSeconds = 9 }, raiders: 12);
        w.Fleets.SetOwner("B", Side.Collective);
        w.Battles.SubmitSetFleetOnContact(Side.Collective, r, OnContactMode.Retreat);
        m.SubmitPursue(Side.Hand, "B", "A");
        w.Run(m.Plan(Side.Hand, "B", "A")!.Days);
        var second = w.Events<BattleEnded>()[1].Result;
        Assert.InRange(second.Seconds, 14, 15); // 9 s hot, 5 s to jump
        Assert.True(w.Game.State.Fleets.ContainsKey(r));
    }

    // m7-pursuit P15: a running pursuit is in the save: the loaded game goes on to the same state
    [Fact]
    public void P15_SavedAndLoaded()
    {
        var h = GameHost.New(1, new GameSettings { IncidentsEnabled = false });
        var (from, to) = Near(h);
        h.Fleets.SetOwner(from, Side.Hand); h.Fleets.SetOwner(to, Side.Collective);
        int g = h.Fleets.AddFleet(Side.Hand, "Guard", new[] { Mandate, Mandate }, from), r = h.Fleets.AddFleet(Side.Collective, "Raiders", new[] { Corvette, Corvette }, from);
        h.Game.State.Fleets[r].PreviousSystem = to;
        h.Game.Step();
        var offered = GameHost.Load(h.SaveWithSettings()); // an open chance is in the save too
        Assert.Equal(h.StateHash(), offered.StateHash());
        Assert.Equal(to, Assert.Single(Assert.Single(offered.Pursuits.ChancesOf(Side.Hand)).Refuges).To);
        foreach (var x in new[] { h, offered }) { x.Pursuits.SubmitPursue(Side.Hand, from, to); x.Game.Step(); }
        var running = GameHost.Load(h.SaveWithSettings());
        Assert.Equal(g, Assert.Single(running.Pursuits.Running).Fleets.Single());
        for (int i = 0; i < 12; i++) foreach (var x in new[] { h, offered, running }) x.Game.Step();
        Assert.Equal(h.StateHash(), offered.StateHash()); Assert.Equal(h.StateHash(), running.StateHash());
        Assert.Single(h.Game.Events.OfType<PursuitEnded>());
        Assert.Null(h.Game.State.Pursuits);
    }

    private static (string From, string To) Near(GameHost h)
    {
        foreach (var a in h.Data.Galaxy.Systems)
        {
            if (h.Fleets.OwnerOf(a.Name) != null) continue;
            int f = h.Fleets.AddFleet(Side.Hand, "Probe", new[] { Mandate }, a.Name);
            foreach (var b in h.Data.Galaxy.Systems)
                if (b.Name != a.Name && h.Fleets.OwnerOf(b.Name) == null && h.Fleets.PlanPath(h.Game.State.Fleets[f], b.Name) is { Ok: true } p && p.TotalTicks is >= 2 and <= 6 && p.Names(h.Data.Galaxy).Count == 2)
                { h.Game.State.Fleets.Remove(f); return (a.Name, b.Name); }
            h.Game.State.Fleets.Remove(f);
        }
        throw new InvalidOperationException("no two empty systems near each other");
    }

    // m7-pursuit P16: a game without a flight has nothing of this in its state, so its save and its hash are what they were
    [Fact]
    public void P16_NothingInTheStateWithoutAFlight()
    {
        var on = GameHost.New(3); var off = GameHost.New(3, new GameSettings { Pursuit = false });
        for (int i = 0; i < 5; i++) { on.Game.Step(); off.Game.Step(); }
        Assert.Null(on.Game.State.Pursuits);
        Assert.DoesNotContain("Pursuits", on.Save());
        Assert.Equal(off.StateHash(), on.StateHash());
    }

    // m7-pursuit P17: the chance is told to the pursuer only, the chase and its end to both
    [Fact]
    public void P17_WhoIsTold()
    {
        var h = GameHost.New(1, new GameSettings { IncidentsEnabled = false });
        var (from, to) = Near(h);
        h.Fleets.SetOwner(from, Side.Hand); h.Fleets.SetOwner(to, Side.Collective);
        h.Fleets.AddFleet(Side.Hand, "Guard", new[] { Mandate, Mandate }, from);
        int r = h.Fleets.AddFleet(Side.Collective, "Raiders", new[] { Corvette, Corvette }, from);
        h.Game.State.Fleets[r].PreviousSystem = to;
        h.Game.Step(); h.Pursuits.SubmitPursue(Side.Hand, from, to);
        for (int i = 0; i < 12; i++) h.Game.Step();
        var hand = h.Fog.EventsFor(Side.Hand); var coll = h.Fog.EventsFor(Side.Collective);
        Assert.Single(hand.OfType<PursuitOffered>()); Assert.Empty(coll.OfType<PursuitOffered>());
        foreach (var seen in new[] { hand, coll }) { Assert.Single(seen.OfType<PursuitStarted>()); Assert.Single(seen.OfType<PursuitEnded>()); }
    }
}
