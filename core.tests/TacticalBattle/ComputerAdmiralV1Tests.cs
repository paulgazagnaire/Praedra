using System.Reflection;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Data;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;
using OrderRejected = Praedra.Core.TacticalBattle.OrderRejected;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The computer admiral (Step 5): the Admiral's spec tests 1 to 9 and draft 2 item 10, the retreat edge and the break-off notice, the data file.
/// Each test names its sheet test id. rule: m7-battle-tactical §16.4, §14.3
/// </summary>
public class ComputerAdmiralV1Tests
{
    private static readonly TacticalParams NoClose = new() { ClosingField = false };

    private static SideSetup Side_(Commander c, params string[] ships) =>
        new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, c);

    private static UnitView U(TB b, int id) => b.ObserverView().Own.Single(u => u.Id == id);
    private static bool In(TB b, int id) => b.ObserverView().Own.Any(u => u.Id == id);

    /// <summary>Records every order an admiral gives, with the tick and the view it gave it from.</summary>
    private sealed class Rec : ITacticalAdmiral
    {
        public readonly ITacticalAdmiral Inner;
        public readonly List<(int Tick, TacticalOrder Order)> Orders = new();
        public int FirstSeen = -1;
        public Rec(ITacticalAdmiral inner) { Inner = inner; }
        public void Think(SideView view, IOrderSink orders)
        {
            if (FirstSeen < 0 && view.Enemies.Count > 0) FirstSeen = view.Tick;
            Inner.Think(view, new Sink(this, view.Tick, orders));
        }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => Inner.Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => Inner.Deploy(view, new Sink(this, -1, orders));
        private sealed class Sink : IOrderSink
        {
            private readonly Rec _r; private readonly int _t; private readonly IOrderSink _o;
            public Sink(Rec r, int t, IOrderSink o) { _r = r; _t = t; _o = o; }
            public void Submit(TacticalOrder order) { _r.Orders.Add((_t, order)); _o.Submit(order); }
        }
    }

    private static string Show(TacticalOrder o) => $"{o.GetType().Name}:{string.Join(",", o.Units)}:" + o switch
    {
        MoveOrder m => string.Join(";", m.Waypoints) + "/" + m.Facing, AttackOrder a => a.Target.ToString(), SetBehaviourOrder s => s.Behaviour.ToString(),
        RetreatOrder r => string.Join(";", r.Edges ?? Array.Empty<Tile>()), _ => "",
    };

    /// <summary>Version 2 (the computer admiral, Step 7) or version 1 (spec 10), for the rules both keep.</summary>
    private static IComputerAdmiral Make(bool v2, TacticalParams p, Side s, ComputerAdmiralParams? a = null) =>
        v2 ? new ComputerAdmiral(TacticalData.Default, p, s, a) : new ComputerAdmiralV1(TacticalData.Default, p, s, a);

    /// <summary>The admiral a Commander names (ComputerV1 or Computer), for the tests that run over both versions (Admiral on #609).</summary>
    private static IComputerAdmiral Make(Commander cmd, TacticalParams p, Side s, ComputerAdmiralParams? a = null) => Make(cmd == Commander.Computer, p, s, a);

    private static ComputerAdmiralV1 Adm(Side s) => new(TacticalData.Default, NoClose, s);

    [Theory] // m7-battle-tactical T122 (Admiral 2026-12-13: a Collective that has exchanged fire does not take the Beaten leave unhurt; lever
             // CollectiveStaysOnceFired; it checks the Beaten leave only, AfterHit and Late stay open)
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(true, 1)] // CollectiveStayMaxTicks 1: the Beaten leave opens again at once, as with the lever off
    public void TheCollectiveStaysOnceFiredUntilItLosesAShip(bool stays, int maxTicks)
    {
        // the old First battle (Rake 2 + Grudge v Mandate 3 + Statute, open, 8% debris), the Hand giving no orders, seeds 1-10: as adopted the
        // Collective reads itself beaten once it sees the whole Hand fleet and leaves after the first shot with no ship lost (the film's seeds
        // 1, 2, 3, 7, 10); with the lever on it never leaves "beaten" before it has lost a ship
        int unhurtBeaten = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var p = new TacticalParams(); var a = new ComputerAdmiralParams { CollectiveStaysOnceFired = stays, CollectiveStayMaxTicks = maxTicks, CollectiveStayBreakRatio = 0 };
            var setup = new TacticalSetup
            {
                Collective = Side_(Commander.Computer, "Rake", "Rake", "Grudge"), Hand = Side_(Commander.Player, "Mandate", "Mandate", "Mandate", "Statute"),
                BattleSeed = seed, FieldSeed = seed, DebrisPercent = 8,
            };
            var r = TB.Create(setup, TacticalData.Default, p, null, Make(true, p, Side.Collective, a)).Run();
            if (r.BreakOff[(int)Side.Collective] == BreakOffReason.Beaten && r.FirstShotTick >= 0 && r.CostLost[(int)Side.Collective] == 0) unhurtBeaten++;
        }
        if (stays && maxTicks == 0) Assert.Equal(0, unhurtBeaten);
        else Assert.True(unhurtBeaten >= 3, $"only {unhurtBeaten} unhurt 'beaten' leaves: the case is empty");
    }

    [Fact] // m7-battle-tactical T122d (Ponytail on #611: the shipped combination, stay on + break ratio 25 + finish 250, on the adopted First battle)
    public void TheFirstBattleWithTheShippedLeaveRules()
    {
        // First battle as adopted (Rake 2, Grudge, Wasp v Mandate 2, Injunction, Statute, open, 8% debris), the Hand giving no orders, default
        // admiral params, seeds 1-100 at the default field size: the Collective leaves having lost nothing in 7 battles, none of them after fire
        // with nobody losing anything. Before the finish it was 10 and 3 (appendix E5b): the shipped finish (CollectiveFinishTicks 250, report 23
        // appendix H3) turns 3 unhurt leaves into hurt battles, the Collective staying to kill a cripple and taking fire while it does
        Assert.True(new ComputerAdmiralParams().CollectiveStaysOnceFired);
        Assert.Equal(25, new ComputerAdmiralParams().CollectiveStayBreakRatio);
        Assert.Equal(250, new ComputerAdmiralParams().CollectiveFinishTicks);
        int unhurt = 0, nobody = 0;
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var p = new TacticalParams();
            var setup = new TacticalSetup
            {
                Collective = Side_(Commander.Computer, "Rake", "Rake", "Grudge", "Wasp"), Hand = Side_(Commander.Player, "Mandate", "Mandate", "Injunction", "Statute"),
                BattleSeed = seed, FieldSeed = seed, DebrisPercent = 8,
            };
            var r = TB.Create(setup, TacticalData.Default, p, null, Make(true, p, Side.Collective, new ComputerAdmiralParams())).Run();
            bool left = r.Units.Any(u => u.Side == Side.Collective && u.End == UnitEnd.Retreated && !TacticalData.Default.Class(u.ClassName).IsSquadron);
            if (left && r.CostLost[(int)Side.Collective] == 0) { unhurt++; if (r.FirstShotTick >= 0 && r.CostLost[(int)Side.Hand] == 0) nobody++; }
        }
        Assert.Equal((7, 0), (unhurt, nobody));
    }

    [Theory] // m7-battle-tactical T123 (Admiral 2026-12-13, on the screen lead's Shiv film: a side that shot first did not refuse battle)
    [InlineData(true)]
    [InlineData(false)]
    public void ASideThatHitSomethingNeverRefusedBattle(bool shivs)
    {
        // 10 Hand ships (no orders) on an open D 30 field, seed 1. Shiv 2 + Wasp 2 hit two Decrees, then read themselves outmatched and leave:
        // FiredAndLeft, the Hand's report "Enemy withdrew". Rake 2 + Wasp read the same before any shot: Refused, "Enemy refused"
        var p = new TacticalParams();
        var setup = new TacticalSetup
        {
            Collective = shivs ? Side_(Commander.Computer, "Shiv", "Shiv", "Wasp", "Wasp") : Side_(Commander.Computer, "Rake", "Rake", "Wasp"),
            Hand = Side_(Commander.Player, "Mandate", "Mandate", "Mandate", "Decree", "Decree", "Decree", "Injunction", "Injunction", "Statute", "Statute"),
            BattleSeed = 1, FieldSeed = 1, DebrisPercent = 0, Diameter = 30,
        };
        var adm = Make(true, p, Side.Collective);
        var b = TB.Create(setup with { KeepEvents = true }, TacticalData.Default, p, null, adm);
        b.Begin();
        var own = new List<BreakingOff>(); var theirs = new List<BreakingOff>();
        while (b.Phase == Phase.Running) { b.Step(); own.AddRange(b.DrainEvents(Side.Collective).OfType<BreakingOff>()); theirs.AddRange(b.DrainEvents(Side.Hand).OfType<BreakingOff>()); }
        var r = b.Result!;
        Assert.Equal(LeaveCase.CollectiveOutmatched, adm.Left); // the same leave rule in both: the reason says what happened
        Assert.Equal(r.BreakOff[(int)Side.Collective], Assert.Single(own).Reason); // told as it is, to itself and (a reason it can see) to the Hand
        Assert.All(theirs, t => Assert.Equal(r.BreakOff[(int)Side.Collective], t.Reason));
        bool hit = r.Units.Any(u => u.Side == Side.Collective && u.DealtShield + u.DealtHull > 0);
        Assert.Equal(shivs, hit);
        Assert.Equal(shivs ? BreakOffReason.FiredAndLeft : BreakOffReason.Refused, r.BreakOff[(int)Side.Collective]);
        Assert.Equal(shivs ? TacticalOutcome.EnemyWithdrew : TacticalOutcome.EnemyRefused, r.Outcome[(int)Side.Hand]);
        Assert.True(r.EnemyWithdrew(Side.Hand));
    }

    [Theory] // m7-battle-tactical T124 (Admiral on report 23 H3: finish the cripple before leaving; CollectiveFinishTicks)
    [InlineData(0, 4, 1680, 2640)]
    [InlineData(150, 11, 2220, 2700)]
    [InlineData(250, 16, 2520, 2940)]  // the adopted DEFAULT: Hand +50% cost lost, Collective +11%
    public void TheCollectiveFinishesACrippleBeforeItLeaves(int finish, int expectKilled, int expectHandLost, int expectCollectiveLost)
    {
        // Rake 3 v Rake 3, Hand computer v Collective computer, open, 8% debris, seeds 1-40: the battles in which the Collective breaks off after a
        // hit naming a ship it saw destroyed, the Hand's total cost lost and the Collective's; with the finish all three go up, the Hand's most
        // (the price, accepted knowingly by the Admiral: §16.5.8; exact seeded counts)
        int killed = 0, handLost = 0, collLost = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var p = new TacticalParams(); var a = new ComputerAdmiralParams { CollectiveFinishTicks = finish };
            var setup = new TacticalSetup
            {
                Collective = Side_(Commander.Computer, "Rake", "Rake", "Rake"), Hand = Side_(Commander.Computer, "Rake", "Rake", "Rake"),
                BattleSeed = seed, FieldSeed = seed, DebrisPercent = 8,
            };
            var r = TB.Create(setup, TacticalData.Default, p, Make(true, p, Side.Hand), Make(true, p, Side.Collective, a)).Run();
            int h = r.BreakOffHit[(int)Side.Collective];
            if (r.BreakOff[(int)Side.Collective] == BreakOffReason.AfterHit && h >= 0 && r.Units[h].End == UnitEnd.Destroyed) killed++;
            handLost += (int)r.CostLost[(int)Side.Hand]; collLost += (int)r.CostLost[(int)Side.Collective];
        }
        Assert.Equal((expectKilled, expectHandLost, expectCollectiveLost), (killed, handLost, collLost));
    }

    [Fact] // m7-battle-tactical T123b (Ponytail on #611 and #614: a leave before the first shot is a refusal however hopeless the read; a reason
           // that changes at the end is told again)
    public void AHopelessLeaveBeforeAnyShotIsARefusal()
    {
        // Wasp 2 against the 10 Hand ships of T123 (open, D 30, seed 1): the read is under HandLeaveRatio before any shot, so the admiral's case is
        // Beaten, but the reason is Refused
        var p = new TacticalParams();
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Wasp", "Wasp"),
            Hand = Side_(Commander.Player, "Mandate", "Mandate", "Mandate", "Decree", "Decree", "Decree", "Injunction", "Injunction", "Statute", "Statute"),
            BattleSeed = 1, FieldSeed = 1, DebrisPercent = 0, Diameter = 30, KeepEvents = true,
        };
        var adm = Make(true, p, Side.Collective);
        var b = TB.Create(setup, TacticalData.Default, p, null, adm);
        b.Begin();
        var own = new List<BreakingOff>(); var theirs = new List<BreakingOff>();
        while (b.Phase == Phase.Running) { b.Step(); own.AddRange(b.DrainEvents(Side.Collective).OfType<BreakingOff>()); theirs.AddRange(b.DrainEvents(Side.Hand).OfType<BreakingOff>()); }
        var r = b.Result!;
        Assert.Equal(LeaveCase.Beaten, adm.Left);
        Assert.True(r.FirstShotTick < 0 || r.FirstShotTick > adm.LeaveTick, "the fixture must leave before any shot");
        bool hit = r.Units.Any(u => u.Side == Side.Collective && u.DealtShield + u.DealtHull > 0);
        var want = hit ? BreakOffReason.FiredAndLeft : BreakOffReason.Refused;
        Assert.Equal(want, r.BreakOff[(int)Side.Collective]);
        Assert.Equal(BreakOffReason.Refused, own[0].Reason); // told at the order
        Assert.Equal(want, own[^1].Reason); // and, if it changed, again at the end
        Assert.Equal(want, theirs[^1].Reason);
        Assert.False(hit); // as it stands the Wasps never hit anything: a plain refusal (the end re-tell is T123c)
    }

    [Fact] // m7-battle-tactical T123d (Dev lead on #616: the Hand's floor leave before any shot is a refusal too, as intended in §16.5.8)
    public void TheHandsHopelessLeaveBeforeAnyShotIsARefusal()
    {
        // a Writ (Hand computer, 14) against a Barricade (248) giving no orders, open, D 30, seed 1: the Hand reads itself under HandLeaveRatio
        // before any shot (case HandBeaten) and its reason is Refused, the Collective's report "Enemy refused"
        var p = new TacticalParams();
        var setup = new TacticalSetup
        {
            Hand = Side_(Commander.Computer, "Writ"),
            Collective = Side_(Commander.Player, "Barricade"),
            BattleSeed = 1, FieldSeed = 1, DebrisPercent = 0, Diameter = 30,
        };
        var adm = Make(true, p, Side.Hand);
        var r = TB.Create(setup, TacticalData.Default, p, adm, null).Run();
        Assert.Equal(LeaveCase.HandBeaten, adm.Left);
        Assert.True(r.FirstShotTick < 0 || r.FirstShotTick >= adm.LeaveTick, $"the fixture must leave before any shot ({r.FirstShotTick} v {adm.LeaveTick})"); // a shot in the order's own tick comes after it
        Assert.DoesNotContain(r.Units, u => u.Side == Side.Hand && u.DealtShield + u.DealtHull > 0);
        Assert.Equal(BreakOffReason.Refused, r.BreakOff[(int)Side.Hand]);
        Assert.Equal(TacticalOutcome.EnemyRefused, r.Outcome[(int)Side.Collective]);
    }

    [Theory] // m7-battle-tactical T122c (Admiral on the #609 follow-up: once fired the Collective still leaves at once when it reads a fleet it has no
             // business fighting; CollectiveStayBreakRatio)
    [InlineData(0, 0)]
    [InlineData(20, 3)]
    [InlineData(25, 5)]  // the shipped DEFAULT: pinned exactly, its neighbours differ (Ponytail on #611)
    [InlineData(30, 11)]
    public void AHopelessCollectiveStillBreaksOffAfterFiring(int breakRatio, int expected)
    {
        // Rake 2 + Grudge (164) against Mandate 4, Decree 2, Statute (622), open, 8% debris, the Hand giving no orders: with the break
        // ratio it leaves "beaten" after the first shot without waiting to lose a ship in some battles, more the higher the ratio; with 0 never (seeds 1-40: exact seeded counts)
        int unhurtBeaten = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var p = new TacticalParams(); var a = new ComputerAdmiralParams { CollectiveStayBreakRatio = breakRatio };
            var setup = new TacticalSetup
            {
                Collective = Side_(Commander.Computer, "Rake", "Rake", "Grudge"),
                Hand = Side_(Commander.Player, "Mandate", "Mandate", "Mandate", "Mandate", "Decree", "Decree", "Statute"),
                BattleSeed = seed, FieldSeed = seed, DebrisPercent = 8,
            };
            var r = TB.Create(setup, TacticalData.Default, p, null, Make(true, p, Side.Collective, a)).Run();
            if (r.BreakOff[(int)Side.Collective] == BreakOffReason.Beaten && r.FirstShotTick >= 0 && r.CostLost[(int)Side.Collective] == 0) unhurtBeaten++;
        }
        Assert.Equal(expected, unhurtBeaten);
    }

    private sealed class Keep : ITacticalAdmiral
    {
        public IAdmiralContext? Ctx;
        public void Attach(IAdmiralContext context) => Ctx = context;
        public void Think(SideView view, IOrderSink orders) { }
    }

    [Fact] // m7-battle-tactical T122b (Ponytail on #609: the admiral counts a ship lost only when it was destroyed, not when it left the field)
    public void TheAdmiralCountsOnlyDestroyedShipsAsLost()
    {
        // a standing Collective (no admiral orders) against the Hand's computer admiral; one Rake is ordered out at once and jumps; the others die
        var p = new TacticalParams(); var keep = new Keep();
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Rake", "Rake", "Grudge"), Hand = Side_(Commander.Computer, "Mandate", "Mandate", "Mandate", "Mandate", "Decree", "Decree"),
            BattleSeed = 3, FieldSeed = 3, DebrisPercent = 0, Diameter = 20,
        };
        var b = TB.Create(setup, TacticalData.Default, p, Make(true, p, Side.Hand), keep);
        b.Begin();
        b.Submit(Side.Collective, new RetreatOrder(new[] { 0 }));
        while (b.Phase == Phase.Running && b.Tick < 12000) b.Step();
        var r = b.Result!;
        Assert.Contains(r.Units, u => u.Side == Side.Collective && u.End == UnitEnd.Destroyed);
        Assert.Contains(r.Units, u => u.Side == Side.Collective && u.End == UnitEnd.Retreated);
        foreach (var u in r.Units)
            Assert.Equal(u.Side == Side.Collective && u.End == UnitEnd.Destroyed, keep.Ctx!.OwnDestroyed(u.Id));
    }

    [Fact] // m7-battle-tactical T84 (spec test 1: T37 and T38 against the computer admiral)
    public void ComputerAdmiralSeesOnlyItsFog()
    {
        (List<string> Orders, int FirstSeen) Run(Tile hidden)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.ComputerV1, "Rake", "Rake"), Hand = Side_(Commander.None, "Mandate"), Diameter = 30, BattleSeed = 2 };
            var rec = new Rec(Adm(Side.Collective));
            var b = TB.Create(setup, null, NoClose, null, rec);
            b.SetDebrisForTest(Enumerable.Range(-6, 13).Select(x => Dirs.At(x, 18))); // a wall across the way, half rows 17-18
            b.PutForTest(2, hidden, 0);
            b.SetBehaviourForTest(2, Behaviour.Passive);
            for (int i = 0; i < 1500 && b.Phase == Phase.Running && rec.FirstSeen < 0; i++) b.Step();
            int cut = rec.FirstSeen < 0 ? int.MaxValue : rec.FirstSeen;
            return (rec.Orders.Where(o => o.Tick < cut).Select(o => $"{o.Tick}:{Show(o.Order)}").ToList(), cut);
        }
        var a = Run(Dirs.At(-2, 24));
        var c = Run(Dirs.At(3, 24));
        int cut = Math.Min(a.FirstSeen, c.FirstSeen);
        Assert.Equal(a.Orders.Where(o => int.Parse(o[..o.IndexOf(':')]) < cut), c.Orders.Where(o => int.Parse(o[..o.IndexOf(':')]) < cut));
        Assert.NotEmpty(a.Orders);
        // no reference to the battle, its generator or the field's debris: only the context's read-only queries
        var fields = typeof(ComputerAdmiralV1).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.DoesNotContain(fields, f => f.FieldType == typeof(TB) || f.FieldType == typeof(Field) || f.FieldType == typeof(GameRng));
        Assert.DoesNotContain(typeof(IAdmiralContext).GetProperties(), p => p.PropertyType == typeof(Field) || p.PropertyType == typeof(TB));
    }

    private static TB Mirror(ulong seed, Commander c, Commander h, int debris = 0, Side? owner = null, string ship = "Decree", int n = 8,
        ITacticalAdmiral? ha = null, ITacticalAdmiral? ca = null, TacticalParams? p = null, TacticalData? data = null) =>
        TB.Create(new TacticalSetup
        {
            Collective = Side_(c, Enumerable.Repeat(ship, n).ToArray()), Hand = Side_(h, Enumerable.Repeat(ship, n).ToArray()), Owner = owner,
            DebrisPercent = debris, BattleSeed = seed, FieldSeed = seed, KeepEvents = true,
        }, data, p ?? new TacticalParams(), ha, ca);

    [Theory] // m7-battle-tactical T85 (spec test 2: one body; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void TheLineMovesAsOneBody(Commander cmd)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var b = Mirror(seed, cmd, cmd, debris: 8, owner: Side.Hand);
            b.Begin();
            int worst = 0;
            while (b.Phase == Phase.Running && b.Result == null)
            {
                b.Step();
                if (b.Tick % 10 != 0) continue;
                if (b.DrainEvents(null).OfType<Salvo>().Any()) break;
                foreach (var s in new[] { Side.Collective, Side.Hand })
                {
                    var caps = b.ObserverView().Own.Where(u => u.Side == s && !u.IsSquadron).ToList();
                    long mx = caps.Sum(u => (long)u.Anchor.X), my = caps.Sum(u => (long)u.Anchor.Y), k = caps.Count;
                    var mean = new Tile((int)(mx / k), (int)(my / k));
                    worst = Math.Max(worst, caps.Max(u => Field.Steps(u.Anchor, mean)));
                }
            }
            // 8 ships abreast two hex steps apart (slots -4 to +3 from the line's anchor): the far end is 7 to 9 steps from the line's mean. None is
            // ever more than 12 steps from it: that end, two, one for a ship stepping round debris (seed 3), and one for the L-shaped legs of the
            // fewest-turn paths (seed 2). The spec's 6 tiles cannot hold for 8 ships abreast (rules lead's reading; 12 Admiral on the hex PR)
            Assert.True(worst <= 12, $"seed {seed}: a ship {worst} steps from the line's centre");
        }
    }

    [Theory] // m7-battle-tactical T86 (spec test 3: entering reach together; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void TheLineEntersReachTogether(Commander cmd)
    {
        // the Collective attacks a Hand computer defender, Decree 8 mirror, no debris: 6 of its 8 fire within 5 s of its first shot.
        // The defender's line is known to the attacker from deployment (sight across the whole field, both sides): Decree sight 6 equals its
        // reach 6, so a hidden defender is first seen already inside reach and the line never gets to form; that case is a home-ground row of
        // the marks table, not this test (Admiral on the hex PR)
        var known = new TacticalParams { SightBase = 60 };
        var data = TacticalData.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data"), known);
        foreach (ulong seed in new ulong[] { 1, 2, 3, 4, 5 })
        {
            var b = Mirror(seed, cmd, cmd, owner: Side.Hand, p: known, data: data);
            b.Begin();
            var shots = new Dictionary<int, int>(); // shooter -> first salvo tick (lookup only)
            int first = -1;
            while (b.Phase == Phase.Running && (first < 0 || b.Tick < first + 60))
            {
                b.Step();
                foreach (var s in b.DrainEvents(null).OfType<Salvo>())
                {
                    if (s.Shooter < 0 || s.Shooter >= 8) continue; // the Collective's ships are ids 0 to 7
                    if (first < 0) first = s.Tick;
                    shots.TryAdd(s.Shooter, s.Tick);
                }
            }
            Assert.True(shots.Values.Count(t => t <= first + 50) >= 6, $"seed {seed}: " + string.Join(" ", shots.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value - first}")));
        }
    }

    [Theory] // m7-battle-tactical T87 (spec test 4: the defender does not chase scouts; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void DefenderDoesNotChaseScouts(Commander cmd)
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.None, "Decree", "Fang", "Fang"), Hand = Side_(cmd, "Decree", "Decree", "Decree"),
            Owner = Side.Hand, Diameter = 30, DebrisPercent = 0, BattleSeed = 1,
        };
        var b = TB.Create(setup, null, NoClose);
        b.Begin();
        var before = b.ObserverView().Own.Where(u => u.Side == Side.Hand).Select(u => u.Anchor).ToList();
        var line = before[0];
        b.PutForTest(0, new Tile(0, -14), 3);
        // as far out as the Decree sees a passive squadron (sight less the stealth tiles), at most 10 tiles
        int far = Math.Min(10, TacticalData.Default.Class("Decree").Sight - new TacticalParams().StealthTiles);
        b.PutForTest(4, new Tile(line.X, line.Y - far), 3); // ids: Collective capital ships, the Hand's, then squadrons
        b.PutForTest(5, new Tile(line.X + 1, line.Y - far), 3);
        foreach (int id in new[] { 0, 4, 5 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        for (int i = 0; i < 600 && b.Phase == Phase.Running; i++) b.Step();
        var v = b.View(Side.Hand);
        Assert.Contains(v.Enemies, e => e.IsSquadron);
        Assert.DoesNotContain(v.Enemies, e => !e.IsSquadron);
        Assert.Equal(before, v.Own.Select(u => u.Anchor).ToList());
    }

    [Theory] // m7-battle-tactical T88 (spec test 5 as changed by draft 2 item 1: the longer guns do not close once in their own reach; both versions)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void LongerGunsDoNotCloseInsideTheirOwnReach(Commander cmd)
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(cmd, "Rake", "Rake", "Grudge", "Grudge"), Hand = Side_(Commander.None, "Decree", "Decree", "Decree", "Decree"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        // the Decrees are stand-still targets by design (the test measures where the Collective stops), so self-defence (§12, T121) is off here
        var b = TB.Create(setup, null, NoClose with { SelfDefence = false });
        b.Begin();
        // the Decrees stand still; distances to the living ones (a destroyed Decree's tile is not a threat), in hex steps, the reach metric
        List<Tile> hand = new();
        long Near2(UnitView c) => hand.Count == 0 ? long.MaxValue : c.Tiles.Min(t => hand.Min(x => Field.Steps(t, x)));
        var inReach = new Dictionary<int, (int Tick, long D2)>(); // ship -> first tick an enemy was within its reach, and its distance then (lookup only)
        var with = new Dictionary<int, HashSet<int>>(); // ship -> the enemies it has seen within its reach in this contact (lookup and membership only)
        var contacts = new HashSet<int>(); // ships that ever had one (membership only)
        var minD = new SortedDictionary<string, int>(StringComparer.Ordinal); // version 2: closest a ship came to its own target after contact, per class
        var tgt = new Dictionary<int, (int Target, int Tick, int D)>(); // version 2: ship -> its target, the tick it came within reach, distance then (lookup only)
        int fired = 0;
        while (b.Phase == Phase.Running && b.Tick < 1800)
        {
            b.Step();
            fired += b.DrainEvents(null).OfType<Salvo>().Count(s => s.Shooter >= 0 && s.Shooter < 4);
            hand = b.ObserverView().Own.Where(u => u.Side == Side.Hand).SelectMany(u => u.Tiles).ToList();
            foreach (var c in b.ObserverView().Own.Where(u => u.Side == Side.Collective))
            {
                if (cmd == Commander.Computer)
                {
                    // REWRITTEN FOR VERSION 2 (Admiral on #609; spec 10 test 5 overturned, report 21): version 2 does not hold its longer guns at
                    // their longest reach; the engine's Attack brings the strongest side's whole broadside into reach (§11), so a Rake closes from 8
                    // to 4 steps (inside a Decree's 6). What it keeps: every ship makes contact with its own target, and none comes nearer to it
                    // than its strongest side's shortest gun reaches (pinned below)
                    var own = b.ObserverView().Own.FirstOrDefault(u => u.Id == c.OrderTarget);
                    if (c.Order != OrderKind.Attack || own == null || own.Side != Side.Hand) continue;
                    int dt = c.Tiles.Min(t => own.Tiles.Min(x => Field.Steps(t, x)));
                    if (dt <= TacticalData.Default.Class(c.ClassName).LongestReach) { if (contacts.Add(c.Id)) tgt[c.Id] = (own.Id, b.Tick, dt); }
                    if (contacts.Contains(c.Id)) minD[c.ClassName] = Math.Min(minD.GetValueOrDefault(c.ClassName, 99), dt);
                    continue;
                }
                long d2 = Near2(c);
                int r = TacticalData.Default.Class(c.ClassName).LongestReach;
                // from the first tick its side sees an enemy within its reach (a Rake sees 7 tiles and reaches 8: it learns late)
                var near = b.View(Side.Collective).Enemies.Where(e => c.Tiles.Any(t => e.Tiles.Any(x => Field.Within(t, x, r)))).Select(e => e.Id).ToList();
                bool seen = near.Count > 0;
                // a contact ends only when every enemy it was with is gone from the field (destroyed or left): its baseline then starts again
                // from the next contact's distance. Losing sight of an enemy that is still there never resets it (a ship that loses a hiding
                // Decree and finds it again one tile closer fails, Ponytail on #606)
                var alive = b.ObserverView().Own.Where(u => u.Side == Side.Hand).Select(u => u.Id).ToHashSet(); // membership only
                if (with.TryGetValue(c.Id, out var w) && !w.Any(alive.Contains)) { inReach.Remove(c.Id); with.Remove(c.Id); }
                if (seen) { if (!with.TryGetValue(c.Id, out w)) with[c.Id] = w = new HashSet<int>(); w.UnionWith(near); }
                if (!inReach.ContainsKey(c.Id)) { if (seen) { inReach[c.Id] = (b.Tick, d2); contacts.Add(c.Id); } continue; }
                // a ship caught mid-step finishes that step (2 s grace); after that it never comes nearer than one tile closer
                var (t0, first) = inReach[c.Id];
                if (b.Tick - t0 > 20) Assert.True(d2 >= first - 1, $"tick {b.Tick}: {c.ClassName} {c.Id} closed from {first} to {d2} steps");
            }
        }
        Assert.True(fired > 0);
        Assert.Equal(4, contacts.Count);
        if (cmd == Commander.Computer)
        {
            // measured (rules lead, #609): the engine stops where the strongest side's shortest gun reaches, a Rake at 4 (its ion cannon,
            // floor(35 x 2 / 15)), a Grudge at 5; never nearer. Closing pays for the Collective: holding at the longest reach instead
            // (HoldLongReach) moved its trade on the main matchup from -32 to -59 and on the fair one from -83 to -91 (report 21)
            Assert.True(minD["Rake"] >= 4, $"a Rake came to {minD["Rake"]} steps of its target");
            Assert.True(minD["Grudge"] >= 5, $"a Grudge came to {minD["Grudge"]} steps of its target");
        }
    }

    [Theory] // m7-battle-tactical T89 (spec test 6: the Collective leaves after a hit; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void CollectiveLeavesAfterAHit(Commander cmd)
    {
        // draft 1's case (a), "leave after any hit": CollectiveHitDropPoints 0 (the DEFAULT is now 15, T89b)
        const int DropPoints = 0;
        // a Rake against two Decrees and a Writ already at 32% hull, all in sight: weaker (ratio under 110, not under 60), it cripples the Writ
        var setup = new TacticalSetup
        {
            Collective = Side_(cmd, "Rake"),
            Hand = new SideSetup(new[] { new FleetSetup(new[] { new ShipSetup("Decree"), new ShipSetup("Decree"), new ShipSetup("Writ", 320) }, 40) }, Commander.None),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        // version 2 keeps case (a) as an option (CollectiveTradeTurnPercent 0); its DEFAULT, the trade turning, is T115
        var adm = Make(cmd, NoClose, Side.Collective, new ComputerAdmiralParams { CollectiveHitDropPoints = DropPoints, CollectiveTradeTurnPercent = 0, CollectiveFinishTicks = 0 });
        var b = TB.Create(setup, null, NoClose, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        // the Decrees stand in the Rake's sight (7) but out of their own reach of it (6), 7 steps NW and NE of it (one on each broadside when
        // it faces south); the Writ is near, to the south
        b.PutForTest(1, new Tile(-7, -6), 2); b.PutForTest(2, new Tile(7, -13), 4); b.PutForTest(3, new Tile(0, -2), 0);
        b.Begin();
        int crippled = -1;
        bool told = false;
        while (b.Phase == Phase.Running && b.Tick < 3000)
        {
            b.Step();
            if (b.Tick == 11) Assert.InRange(adm.Ratio, 60, 109);
            if (crippled < 0 && (!In(b, 3) || U(b, 3).Hull * 100 < U(b, 3).HullMax * 30)) crippled = b.Tick;
            told |= b.DrainEvents(Side.Hand).OfType<BreakingOff>().Any(e => e.Side == Side.Collective);
        }
        Assert.Equal(LeaveCase.CollectiveAfterHit, adm.Left);
        Assert.True(crippled >= 0 && adm.LeaveTick - crippled <= 50, $"crippled {crippled}, leave {adm.LeaveTick}");
        Assert.True(told);
        Assert.Equal(Phase.Ended, b.Phase);
        Assert.True(b.Result!.Ticks - adm.LeaveTick <= 900, $"ended {b.Result.Ticks - adm.LeaveTick} ticks after the leave order");
        Assert.All(b.Result.Units.Where(u => u.Side == Side.Collective), u => Assert.Contains(u.End, new[] { UnitEnd.Retreated, UnitEnd.Destroyed }));
    }

    [Theory] // m7-battle-tactical T89b (case (a) with the DEFAULT CollectiveHitDropPoints 15: a hit alone is not enough, the trade must turn; both versions)
    [InlineData(false, Commander.ComputerV1)]
    [InlineData(true, Commander.ComputerV1)]
    [InlineData(false, Commander.Computer)]
    [InlineData(true, Commander.Computer)]
    public void CollectiveLeavesOnlyWhenTheTradeTurns(bool underFire, Commander cmd)
    {
        var hand = underFire
            // two Decrees within their reach of the Rake and a Writ already crippled (20%): the Rake has "hit something" from the start
            ? new[] { (new ShipSetup("Decree"), new Tile(-2, -1)), (new ShipSetup("Decree"), new Tile(2, -3)), (new ShipSetup("Writ", 200), new Tile(0, -2)) }
            // T89's field: the Decrees out of their reach, the Writ at 32% near; the Rake cripples and kills it untouched
            : new[] { (new ShipSetup("Decree"), new Tile(-7, -6)), (new ShipSetup("Decree"), new Tile(7, -13)), (new ShipSetup("Writ", 320), new Tile(0, -2)) };
        var setup = new TacticalSetup
        {
            Collective = Side_(cmd, "Rake"),
            Hand = new SideSetup(new[] { new FleetSetup(hand.Select(h => h.Item1).ToArray(), 40) }, Commander.None),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        // the Hand ships are placed targets that must stay where they are put (the test reads the Rake's leave), so self-defence (§12, T121) is off
        var fixedTargets = NoClose with { SelfDefence = false };
        var adm = Make(cmd, fixedTargets, Side.Collective, new ComputerAdmiralParams { CollectiveTradeTurnPercent = 0 }); // version 2: case (a) as an option, T115
        Assert.Equal(15, new ComputerAdmiralParams().CollectiveHitDropPoints);
        var b = TB.Create(setup, null, fixedTargets, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        for (int i = 0; i < hand.Length; i++) b.PutForTest(1 + i, hand[i].Item2, i == 1 ? 4 : 2);
        b.Begin();
        int lowest = 999;
        while (b.Phase == Phase.Running && b.Tick < 1000 && adm.Left == LeaveCase.None)
        {
            b.Step();
            if (adm.ContactRatio >= 0) lowest = Math.Min(lowest, adm.Ratio);
        }
        Assert.InRange(adm.ContactRatio, 60, 109);
        if (!underFire)
        {
            // the Writ is crippled and gone, nothing hit the Rake: it stays (draft 1 left here, T89). The ratio still dips
            // under contact - 15 before the cripple (the Writ's shield regenerating), which case (a) ignores until something is hit
            Assert.False(In(b, 3));
            Assert.Equal(LeaveCase.None, adm.Left);
            Assert.Equal(U(b, 0).HullMax, U(b, 0).Hull);
        }
        else
        {
            // it leaves on the beat the ratio first falls 15 points under its ratio at first contact, not before
            Assert.Equal(LeaveCase.CollectiveAfterHit, adm.Left);
            Assert.True(adm.LeaveRatio <= adm.ContactRatio - 15 && adm.LeaveRatio >= 60, $"contact {adm.ContactRatio}, leave {adm.LeaveRatio}");
        }
    }

    [Theory] // m7-battle-tactical T90 (spec test 7: interdicted while wanting out; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void InterdictedLineTurnsOnTheInterdictor(Commander cmd)
    {
        // a Rake outmatched at first sight (case b) by two Mandates, with a Subpoena's field on: it turns on the Subpoena
        var setup = new TacticalSetup
        {
            Collective = Side_(cmd, "Rake"), Hand = Side_(Commander.None, "Subpoena", "Mandate", "Mandate"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var adm = Make(cmd, NoClose, Side.Collective);
        var b = TB.Create(setup, null, NoClose, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(0, -1), 0); b.PutForTest(2, new Tile(-4, -1), 0); b.PutForTest(3, new Tile(4, -5), 0); // the Mandates level, 4 columns out each side
        b.Submit(Side.Hand, new InterdictionOrder(1, true));
        b.Begin();
        int turned = -1;
        while (b.Phase == Phase.Running && b.Tick < 1200 && turned < 0)
        {
            b.Step();
            if (adm.LeaveTick >= 0 && b.View(Side.Collective).Own.Where(u => !u.IsSquadron).All(u => u.Order == OrderKind.Attack && u.OrderTarget == 1)) turned = b.Tick;
        }
        Assert.Equal(LeaveCase.CollectiveOutmatched, adm.Left);
        Assert.True(turned >= 0 && turned - adm.LeaveTick <= 50, $"leave {adm.LeaveTick}, turned {turned}");
    }

    [Theory] // m7-battle-tactical T91 (spec test 8, draft 2 item 11: never twitches; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void NoUnitGetsTwoOrdersWithinThreeSeconds(Commander cmd)
    {
        foreach (ulong seed in new ulong[] { 1, 2 })
        {
            var hc = Make(cmd, new TacticalParams(), Side.Hand); var cc = Make(cmd, new TacticalParams(), Side.Collective);
            var b = TB.Create(new TacticalSetup
            {
                Collective = Side_(cmd, "Ark", "Ark", "Rake", "Rake", "Grudge", "Grudge", "Wasp", "Wasp"),
                Hand = Side_(cmd, "Mandate", "Mandate", "Decree", "Decree", "Decree", "Writ", "Writ", "Writ", "Writ"),
                Owner = Side.Hand, DebrisPercent = 8, BattleSeed = seed, FieldSeed = seed,
            }, null, new TacticalParams(), hc, cc);
            b.Begin();
            while (b.Phase == Phase.Running) b.Step();
            foreach (var a in new[] { hc, cc })
                foreach (var g in a.Replaced.GroupBy(x => x.Unit))
                {
                    var ts = g.Select(x => x.Tick).OrderBy(t => t).ToList();
                    for (int i = 1; i < ts.Count; i++) Assert.True(ts[i] - ts[i - 1] >= 30, $"seed {seed}, unit {g.Key}: orders at {ts[i - 1]} and {ts[i]}");
                }
        }
    }

    [Theory] // m7-battle-tactical T92 (spec test 9: seed variety; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void OpeningsAndHoldPositionsVaryWithTheSeed(Commander cmd)
    {
        if (cmd == Commander.ComputerV1)
        {
            // version 1: the drawn route and the defender's hold shift vary with the battle seed
            var routes = new SortedSet<int>(); var holds = new SortedSet<(int, int)>();
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var hc = Adm(Side.Hand); var cc = Adm(Side.Collective);
                var b = TB.Create(new TacticalSetup
                {
                    Collective = Side_(cmd, "Decree", "Decree", "Decree"), Hand = Side_(cmd, "Decree", "Decree", "Decree"),
                    Owner = Side.Hand, DebrisPercent = 8, BattleSeed = seed, FieldSeed = 7,
                }, null, new TacticalParams(), hc, cc);
                b.Begin();
                for (int i = 0; i < 11; i++) b.Step();
                routes.Add(cc.Route); holds.Add((hc.HoldShift.X, hc.HoldShift.Y));
            }
            Assert.True(routes.Count >= 2);
            Assert.True(holds.Count >= 2);
            return;
        }
        // REWRITTEN FOR VERSION 2 (Ponytail and the Admiral on #609: positions, not a label; tightened on the Dev lead's hold). One field, one
        // fleet, the defender at home, 50 battle seeds: the attacker's fleet mean after 60 s falls in at least three places more than 3 hex
        // steps apart (its three lanes), each holding at least 15% of the battles and none more than 60% (today 19/17/14). Measured at the
        // first sighting instead it is two places (36/14): the lanes rejoin before contact, which is point A of report 21 (contact in 1-2
        // zones; the Admiral withdrew the contact-zone test for the defender case). The defender keeps its deployment (DefenderHoldPosition off: drawing it cost the Hand's defender
        // 24 wins in 200, report 21), so its half is not checked
        var at = new List<Tile>();
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var b = TB.Create(new TacticalSetup
            {
                Collective = Side_(cmd, "Decree", "Decree", "Decree"), Hand = Side_(cmd, "Decree", "Decree", "Decree"),
                Owner = Side.Hand, DebrisPercent = 8, BattleSeed = seed, FieldSeed = 7,
            }, null, new TacticalParams());
            b.Begin();
            for (int i = 0; i < 600 && b.Phase == Phase.Running; i++) b.Step();
            var caps = b.ObserverView().Own.Where(u => u.Side == Side.Collective && !u.IsSquadron).ToList();
            at.Add(new Tile((int)Math.Round(caps.Average(u => (double)u.Anchor.X)), (int)Math.Round(caps.Average(u => (double)u.Anchor.Y))));
        }
        // group the positions: a position more than 3 hex steps from every group's first starts a new group
        var groups = new List<(Tile First, int N)>();
        foreach (var t in at)
        {
            int k = groups.FindIndex(g => Field.Steps(g.First, t) <= 3);
            if (k < 0) groups.Add((t, 1)); else groups[k] = (groups[k].First, groups[k].N + 1);
        }
        string show = string.Join(" ", groups.Select(g => $"{g.First}x{g.N}"));
        Assert.True(groups.Count(g => g.N * 100 >= at.Count * 15) >= 3, show);
        Assert.True(groups.Max(g => g.N) * 10 <= at.Count * 6, show);
    }

    [Theory] // m7-battle-tactical T93 (draft 2 item 10: a held ship; both versions, Admiral on #609)
    [InlineData(Commander.ComputerV1)]
    [InlineData(Commander.Computer)]
    public void EveryShipTurnsOnTheHolder(Commander cmd)
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.None, "Barricade", "Rake"), Hand = Side_(cmd, "Mandate", "Decree", "Decree", "Decree"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var b = TB.Create(setup, null, NoClose);
        int reach = TacticalData.Default.Class("Barricade").HoldBeamReach;
        b.PutForTest(0, new Tile(0, -4), 3);
        b.PutForTest(1, new Tile(-12, -3), 3);
        b.PutForTest(2, new Tile(0, -4 + Math.Max(2, reach - 1)), 0);
        b.PutForTest(3, new Tile(-4, 10), 0); b.PutForTest(4, new Tile(4, 10), 0); b.PutForTest(5, new Tile(0, 12), 0);
        b.SetBehaviourForTest(0, Behaviour.Passive); b.SetBehaviourForTest(1, Behaviour.Passive);
        b.Begin();
        b.Step(); // the Barricade sees the Mandate
        b.Submit(Side.Collective, new HoldBeamOrder(0, 2));
        int held = -1, all = -1;
        while (b.Phase == Phase.Running && b.Tick < 1500)
        {
            b.Step();
            if (held < 0 && In(b, 2) && U(b, 2).HeldBy == 0) held = b.Tick;
            if (held >= 0 && all < 0 && b.View(Side.Hand).Own.Where(u => !u.IsSquadron && u.HeldBy < 0).All(u => u.Order == OrderKind.Attack && u.OrderTarget == 0)) all = b.Tick;
            if (held >= 0 && (!In(b, 2) || U(b, 2).HeldBy < 0)) break;
        }
        Assert.True(held >= 0);
        Assert.True(all >= 0 && all - held <= 50, $"held {held}, all on the holder {all}");
        Assert.True(b.Tick - held <= 600, $"still held after {b.Tick - held} ticks");
    }

    [Fact] // m7-battle-tactical T94 (retreat by a chosen edge tile; the break-off notice)
    public void RetreatByAChosenEdgeAndBreakOffNotice()
    {
        var b = TB.Create(new TacticalSetup { Collective = Side_(Commander.None, "Rake"), Hand = Side_(Commander.None, "Writ", "Writ"), Diameter = 30, DebrisPercent = 0, KeepEvents = true }, null, NoClose);
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(10, 0), 5); b.PutForTest(2, new Tile(-10, 5), 2);
        foreach (int id in new[] { 0, 1, 2 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.Begin();
        b.DrainEvents(Side.Hand);
        // a tile that is not an edge, and a list of the wrong length: refused
        long s1 = b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }, new[] { new Tile(5, 0) }));
        long s2 = b.Submit(Side.Hand, new RetreatOrder(new[] { 1, 2 }, new[] { new Tile(15, 0) }));
        b.Step();
        var rej = b.DrainEvents(Side.Hand).OfType<OrderRejected>().ToList();
        Assert.Equal(Reject.NotEdge, rej.Single(r => r.Seq == s1).Reason);
        Assert.Equal(Reject.NotEdge, rej.Single(r => r.Seq == s2).Reason);
        // the Writ at (10,0) leaves by (0,15), the south edge, not the nearer east one
        b.Submit(Side.Hand, new RetreatOrder(new[] { 1 }, new[] { new Tile(0, 15) }));
        int started = -1;
        while (b.Phase == Phase.Running && b.Tick < 3000 && In(b, 1))
        {
            b.Step();
            if (started < 0 && b.DrainEvents(Side.Hand).OfType<CountdownStarted>().Any(e => e.Unit == 1)) { started = b.Tick; Assert.Equal(new Tile(0, 15), U(b, 1).Anchor); }
        }
        Assert.True(started > 0);
        Assert.False(In(b, 1));
        // the break-off notice under fog: the breaking side is told at once, and once
        b.Submit(Side.Collective, new BreakOffOrder());
        b.Submit(Side.Collective, new BreakOffOrder());
        b.Step();
        Assert.Single(b.DrainEvents(Side.Collective).OfType<BreakingOff>());
        // the Rake leaves by the west edge tile (-17,8), past the Writ at (-10,5) (same southing); while the Hand sees no leaving ship it is told nothing
        Assert.False(b.SeenForTest(Side.Hand, 0));
        b.Submit(Side.Collective, new RetreatOrder(new[] { 0 }, new[] { new Tile(-17, 8) }));
        int toldAt = -1, firstSeen = -1;
        while (b.Phase == Phase.Running && b.Tick < 3000 && In(b, 0) && toldAt < 0)
        {
            b.Step();
            if (firstSeen < 0 && b.SeenForTest(Side.Hand, 0)) firstSeen = b.Tick;
            int n = b.DrainEvents(Side.Hand).OfType<BreakingOff>().Count();
            if (n > 0) { Assert.Equal(1, n); toldAt = b.Tick; }
            if (firstSeen < 0) Assert.Equal(-1, toldAt);
        }
        // then it is told, on the tick it first sees the Rake, and never again
        Assert.True(firstSeen > 0, "the Writ never saw the leaving Rake");
        Assert.Equal(firstSeen, toldAt);
        for (int i = 0; i < 50 && b.Phase == Phase.Running; i++) { b.Step(); Assert.Empty(b.DrainEvents(Side.Hand).OfType<BreakingOff>()); }
        Assert.Empty(b.DrainEvents(Side.Collective).OfType<BreakingOff>());
    }

    [Fact] // m7-battle-tactical T95 (the data file carries the sheet's values)
    public void AdmiralDataFileMatchesTheSheet()
    {
        var loaded = ComputerAdmiralParams.Load(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data", "design"));
        Assert.Equal(new ComputerAdmiralParams(), loaded);
        var t = CsvTable.Parse(File.ReadAllText(Path.Combine(Praedra.Core.Setup.GameData.FindRepoRoot(), "data", "design", ComputerAdmiralParams.File)), ComputerAdmiralParams.File);
        var keys = Enumerable.Range(0, t.RowCount).Select(r => t.Get(r, "key")).ToList();
        Assert.Equal(keys.OrderBy(k => k, StringComparer.Ordinal), keys);
        Assert.Equal(ComputerAdmiralParams.Props().Count, keys.Count);
    }

    // ---------------------------------------------------------------- QA-154: no computer battle sits to the cap

    private static SideSetup Fleet(Commander c, params string[] n) => new(new[] { new FleetSetup(n.Select(x => x.Contains(':')
        ? new ShipSetup(x.Split(':')[0], 1000, x.Split(':')[1].Split('+').ToList()) : new ShipSetup(x)).ToList(), 40) }, c);

    private static readonly (string Name, string[] Coll, string[] Hand, Side? Owner)[] CapSet =
    {
        ("Snare+2 Barricade v Edict, Hand home", new[] { "Snare", "Barricade", "Barricade" }, new[] { "Edict" }, Side.Hand),
        ("Edict wing v 2 Barricade, Hand home", new[] { "Barricade", "Barricade" }, new[] { "Edict:Thresher+Thresher+Thresher+Thresher" }, Side.Hand),
        ("Decree 8 mirror, Hand home", Enumerable.Repeat("Decree", 8).ToArray(), Enumerable.Repeat("Decree", 8).ToArray(), Side.Hand),
        ("mixed, Collective home", new[] { "Rake", "Rake", "Grudge", "Grudge", "Snare" }, new[] { "Decree", "Decree", "Decree", "Mandate" }, Side.Collective),
        ("mixed, neutral", new[] { "Rake", "Rake", "Grudge", "Grudge", "Snare" }, new[] { "Decree", "Decree", "Decree", "Mandate" }, null),
        ("mixed, Hand home", new[] { "Rake", "Rake", "Grudge", "Grudge", "Snare" }, new[] { "Decree", "Decree", "Decree", "Mandate" }, Side.Hand),
        ("carriers, Hand home", new[] { "Barricade", "Rake", "Grudge", "Ark:Fang+Fang+Fang" }, new[] { "Mandate:Thresher+Thresher", "Decree", "Decree", "Writ" }, Side.Hand),
        ("big, Collective home", new[] { "Barricade", "Barricade", "Rake", "Rake", "Grudge", "Grudge", "Snare", "Snare" }, new[] { "Edict", "Mandate", "Mandate", "Decree", "Decree", "Decree" }, Side.Collective),
    };

    private static TacticalResult CapRun(int set, int seed, Commander cmd = Commander.ComputerV1)
    {
        var (_, c, h, own) = CapSet[set];
        var b = TB.Create(new TacticalSetup { Collective = Fleet(cmd, c), Hand = Fleet(cmd, h), Owner = own, BattleSeed = (ulong)seed, FieldSeed = (ulong)seed,
            DebrisPercent = seed % 2 == 0 ? 8 : 14, KeepEvents = false }, null, new TacticalParams());
        return b.Run();
    }

    [Theory] // m7-battle-tactical T105, §16.4.7 (Admiral on QA-155: a ship with no working weapon leaves, unless it holds the only field or berths a wing out)
    [InlineData(true)]
    [InlineData(false)]
    public void GunlessShipsAreOrderedOut(bool v2)
    {
        UnitView After(string[] coll, int gunless, int ticks = 120)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.ComputerV1, coll), Hand = Side_(Commander.None, "Decree"), Diameter = 30, BattleSeed = 1, FieldSeed = 1 };
            var p = new TacticalParams { ClosingField = false };
            var b = TB.Create(setup, null, p, null, Make(v2, p, Side.Collective));
            b.Begin();
            b.SetBehaviourForTest(coll.Length, Behaviour.Passive); // the Hand's Decree, far south
            b.SetHitsForTest(gunless, 1, 4);
            for (int i = 0; i < ticks && b.Phase == Phase.Running; i++) b.Step();
            return U(b, gunless);
        }
        Assert.Equal(OrderKind.Retreat, After(new[] { "Rake", "Rake" }, 0).Order);             // guns gone, engines and hyperdrive fine: out
        Assert.NotEqual(OrderKind.Retreat, After(new[] { "Snare", "Rake" }, 0).Order);         // the side's only interdiction field stays
        Assert.Equal(OrderKind.Retreat, After(new[] { "Snare", "Snare", "Rake" }, 0).Order);   // another ship carries a field: out
    }

    [Theory] // m7-battle-tactical T108, §16.4.11 (Admiral, Step 6 B2: the Hand's rearguard covers its withdrawal)
    [InlineData(true)]
    [InlineData(false)]
    public void TheHandsRearguardCoversTheWithdrawal(bool v2)
    {
        // three Hand Decrees (ids 3, 4, 5) beaten by three passive Barricades (ids 0 to 2) four hexes north: 3's hyperdrive is shot away, 4's
        // engines are shot away, 5 is at 20% hull with the Barricades in reach (it can still get out: the low-hull clause was deleted, #608)
        (TB B, List<TacticalEvent> Hand, List<TacticalEvent> Coll) Run(bool rearguard)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.None, "Barricade", "Barricade", "Barricade"), Hand = Side_(Commander.ComputerV1, "Decree", "Decree", "Decree"),
                Diameter = 30, BattleSeed = 1, FieldSeed = 1, KeepEvents = true };
            var p = new TacticalParams { ClosingField = false };
            var a = new ComputerAdmiralParams { HandRearguard = rearguard };
            var b = TB.Create(setup, null, p, Make(v2, p, Side.Hand, a), null);
            b.Begin();
            for (int i = 0; i < 3; i++) { b.PutForTest(i, new Tile(-2 + 2 * i, -3), 3); b.SetBehaviourForTest(i, Behaviour.Passive); }
            for (int i = 3; i < 6; i++) b.PutForTest(i, new Tile(-5 + 2 * i - 3, 1), 0);
            b.SetHitsForTest(3, 4, 9);
            b.SetHitsForTest(4, 3, 4);
            b.SetHullForTest(5, U(b, 5).HullMax / 5);
            var hand = new List<TacticalEvent>(); var coll = new List<TacticalEvent>();
            for (int i = 0; i < 100 && b.Phase == Phase.Running; i++) { b.Step(); hand.AddRange(b.DrainEvents(Side.Hand)); coll.AddRange(b.DrainEvents(Side.Collective)); }
            return (b, hand, coll);
        }
        var (on, h, c) = Run(true);
        Assert.Contains(h, e => e is BreakingOff);
        var told = h.OfType<CoveringWithdrawal>().Select(e => e.Unit).OrderBy(x => x).ToList();
        Assert.Equal(new[] { 3, 4 }, told);                                   // both that cannot get out, once each; never the damaged one that can
        Assert.Equal(Behaviour.Aggressive, U(on, 3).Behaviour);
        Assert.NotEqual(OrderKind.Retreat, U(on, 4).Order);
        Assert.Equal(OrderKind.Retreat, U(on, 5).Order);
        Assert.Equal(new[] { 3, 4 }, c.OfType<CoveringWithdrawal>().Select(e => e.Unit).OrderBy(x => x).ToList()); // the enemy sees them: told too
        // a ship already on its way out whose hyperdrive dies keeps going: never stopped to cover (#608 review: stopping one cost escapes)
        on.SetHitsForTest(5, 4, 9);
        for (int i = 0; i < 40 && on.Phase == Phase.Running; i++) { on.Step(); h.AddRange(on.DrainEvents(Side.Hand)); }
        Assert.Equal(OrderKind.Retreat, U(on, 5).Order);
        Assert.DoesNotContain(h, e => e is CoveringWithdrawal cw && cw.Unit == 5);
        var (off, h0, _) = Run(false);
        Assert.Contains(h0, e => e is BreakingOff);
        Assert.DoesNotContain(h0, e => e is CoveringWithdrawal);
        Assert.Equal(OrderKind.Retreat, U(off, 4).Order);                    // switch off: the engineless one is ordered out like the rest
    }

    [Theory] // m7-battle-tactical T109, §16.4.12, §9.4 (Admiral, Step 6.2: an unarmed hull stays out of the line)
    [InlineData(true)]
    [InlineData(false)]
    public void AnUnarmedHullStaysBehindTheLine(bool v2)
    {
        // the main matchup, open, both computer, with a Bond (troop ship, no weapon) in the Hand's fleet: over 20 seeds it is never the Hand's
        // first ship lost and, while it is not leaving, never the Hand ship nearest the enemy. Switch off: it is (2 first losses, 5 seeds with
        // beats in front), so the test is not empty.
        (int FirstLost, int Front) Run(bool sw)
        {
            int firsts = 0, fronts = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var p = new TacticalParams(); var data = TacticalData.Default; var a = new ComputerAdmiralParams { UnarmedStandOff = sw };
                var setup = new TacticalSetup
                {
                    Collective = Side_(Commander.ComputerV1, "Ark", "Ark", "Rake", "Rake", "Grudge", "Grudge", "Wasp", "Wasp"),
                    Hand = Side_(Commander.ComputerV1, "Mandate", "Mandate", "Decree", "Decree", "Decree", "Writ", "Writ", "Writ", "Writ", "Bond"),
                    BattleSeed = seed, FieldSeed = seed, KeepEvents = true,
                };
                var b = TB.Create(setup, data, p, Make(v2, p, Side.Hand, a), Make(v2, p, Side.Collective, a));
                b.Begin();
                const int bond = 17;
                int first = -1;
                bool front = false;
                while (b.Phase == Phase.Running && b.Tick < 12000)
                {
                    b.Step();
                    foreach (var e in b.DrainEvents(null).OfType<Praedra.Core.TacticalBattle.UnitDestroyed>()) if (first < 0 && e.Unit >= 8) first = e.Unit;
                    if (b.Tick % 10 != 0) continue;
                    var caps = b.ObserverView().Own.Where(u => !u.IsSquadron).ToList();
                    var coll = caps.Where(u => u.Side == Side.Collective).ToList();
                    var bd = caps.FirstOrDefault(u => u.Id == bond);
                    if (bd == null || coll.Count == 0 || bd.Order == OrderKind.Retreat || caps.All(u => u.Order != OrderKind.Attack)) continue;
                    // distance to the nearest enemy ship, leaving out one out on self-defence (§12, T121): it goes where whoever hits it stands,
                    // which says nothing about the Bond's place; a flanking pair still counts
                    var near = coll.Where(e => !e.SelfDefence).ToList();
                    if (near.Count == 0) continue;
                    int D(UnitView u) => near.Min(e => Field.Steps(e.Anchor, u.Anchor));
                    if (caps.Where(u => u.Side == Side.Hand && u.Id != bond).All(u => D(u) > D(bd))) front = true;
                }
                if (first == bond) firsts++;
                if (front) fronts++;
            }
            return (firsts, fronts);
        }
        var on = Run(true);
        var off = Run(false);
        if (!v2)
        {
            Assert.Equal((0, 0), on);
            Assert.True(off.Front > 0, $"switch off: {off}"); // the front measure itself is not empty (Ponytail on #609)
            return;
        }
        // version 2 (Step 7): the enemy's fleet target is the quickest kill in its reach, and once the lines break up its ships come to the
        // Bond wherever it stands: it is the nearest Hand ship in 2 of 20 seeds, late in the melee, while moving away (switch off: 0). What the
        // rule still buys is that the Bond is never the first ship lost (switch off: 1 of 20)
        Assert.Equal(0, on.FirstLost);
        Assert.True(on.Front <= 3, $"switch on: {on}");
        Assert.True(off.FirstLost > 0, $"switch on: {on}, off: {off}");
    }

    [Theory] // m7-battle-tactical T105b, §16.4.7, §3 (Ponytail on #606: "cannot move" is the engine's integer sublight, not 4 engine hits)
    [InlineData(true)]
    [InlineData(false)]
    public void AGunlessShipWhoseEnginesStoppedIsNotOrderedOut(bool v2)
    {
        UnitView After(int engineHits, bool hyper)
        {
            // the Hand's computer admiral: a gunless Decree (sublight 3: it stops at 3 engine hits) and a whole one; a passive Rake within reach
            var setup = new TacticalSetup { Collective = Side_(Commander.None, "Rake"), Hand = Side_(Commander.ComputerV1, "Decree", "Decree"), Diameter = 30, BattleSeed = 1, FieldSeed = 1 };
            var p = new TacticalParams { ClosingField = false, NoFightTicks = 1_000_000 };
            var b = TB.Create(setup, null, p, Make(v2, p, Side.Hand), null);
            b.Begin();
            b.PutForTest(0, new Tile(0, 0), 3); b.SetBehaviourForTest(0, Behaviour.Passive); b.SetHitsForTest(0, 1, 4);
            b.PutForTest(1, new Tile(0, 3), 0); b.PutForTest(2, new Tile(3, 3), 0);
            b.SetHitsForTest(1, 1, 4); b.SetHitsForTest(1, 3, engineHits);
            if (!hyper) b.SetHitsForTest(1, 4, Math.Max(1, TacticalData.Default.Class("Decree").HyperdriveComponents));
            for (int i = 0; i < 120 && b.Phase == Phase.Running; i++) b.Step();
            return U(b, 1);
        }
        Assert.Equal(3, TacticalData.Default.Class("Decree").Sublight);
        Assert.Equal(OrderKind.Retreat, After(2, true).Order);      // sublight 3 x 2 / 4 = 1: it can still move, so out
        Assert.NotEqual(OrderKind.Retreat, After(3, true).Order);   // 3 x 1 / 4 = 0: it cannot move, so no retreat it could never finish
        var still = After(3, false);                                 // no hyperdrive either: no stand-off move
        Assert.NotEqual(OrderKind.Move, still.Order);
        Assert.Equal(new Tile(0, 3), still.Anchor);
        var moving = After(2, false);
        Assert.True(moving.Order == OrderKind.Move || moving.Anchor != new Tile(0, 3), $"{moving.Order} {moving.Anchor}"); // with engines turning it steps out of the Rake's reach
    }

    // ---------------------------------------------------------------- pace report D: an admiral never gives an order the engine refuses

    private static readonly (string[] Coll, string[] Hand, Side? Owner, int Debris)[] RefuseSet =
    {
        // the test mode's "Normal, 10 against 7" preset with its squadrons aboard (scouts were sent onto known rocks here)
        (new[] { "Barricade:Fang+Fang+Fang+Swift+Swift+Swift+Breaker+Breaker", "Rake", "Rake", "Shiv", "Homeward", "Wasp", "Dodger" },
         new[] { "Mandate:Sickle+Sickle+Sickle+Sickle+Gleaner+Gleaner", "Mandate:Gleaner+Thresher", "Decree", "Decree", "Warrant", "Warrant", "Writ", "Writ", "Injunction", "Statute" },
         Side.Collective, 8),
        // the marks' main matchup on an open field (a body move once carried a ship whose engines were shot away)
        (new[] { "Ark", "Ark", "Rake", "Rake", "Grudge", "Grudge", "Wasp", "Wasp" }, new[] { "Mandate", "Mandate", "Decree", "Decree", "Decree", "Writ", "Writ", "Writ", "Writ" }, null, 0),
        (new[] { "Ark", "Ark", "Rake", "Rake", "Grudge", "Grudge", "Wasp", "Wasp" }, new[] { "Mandate", "Mandate", "Decree", "Decree", "Decree", "Writ", "Writ", "Writ", "Writ" }, Side.Hand, 8),
        (Enumerable.Repeat("Decree", 8).ToArray(), Enumerable.Repeat("Decree", 8).ToArray(), Side.Hand, 8),
    };

    private static List<string> Refused(int set, int seed, Commander cmd = Commander.ComputerV1)
    {
        var (c, h, own, debris) = RefuseSet[set];
        var b = TB.Create(new TacticalSetup { Collective = Fleet(cmd, c), Hand = Fleet(cmd, h), Owner = own, BattleSeed = (ulong)seed, FieldSeed = (ulong)seed,
            DebrisPercent = debris, KeepEvents = true }, null, new TacticalParams());
        b.Begin();
        var why = new List<string>();
        while (b.Phase == Phase.Running)
        {
            b.Step();
            foreach (var s in new[] { Side.Hand, Side.Collective })
                foreach (var e in b.DrainEvents(s).OfType<OrderRejected>()) why.Add($"set {set} seed {seed} t={e.Tick} {s} {e.Reason}");
        }
        return why;
    }

    [Theory] // m7-battle-tactical T106, §16.1 (pace report D: the engine refuses no computer admiral's order; the quick half; both versions, Step 7)
    [InlineData(Commander.Computer)]
    [InlineData(Commander.ComputerV1)]
    public void AdmiralOrdersAreNeverRefused(Commander cmd)
    {
        var why = Enumerable.Range(1, 12).SelectMany(seed => Refused(0, seed, cmd)).ToList();
        Assert.True(why.Count == 0, string.Join("; ", why.Take(5)));
    }

    [Theory, Trait("Category", "Play")] // m7-battle-tactical T106 (the long half: 100 battles, 25 a setup; both versions, Step 7)
    [InlineData(Commander.Computer)]
    [InlineData(Commander.ComputerV1)]
    public void AdmiralOrdersAreNeverRefusedInAHundredBattles(Commander cmd)
    {
        // the open main matchup from seed 61: seed 77 is where a body move once carried a ship whose engines were shot away
        var why = Enumerable.Range(0, RefuseSet.Length).SelectMany(set => Enumerable.Range(set == 1 ? 61 : 1, 25).SelectMany(seed => Refused(set, seed, cmd))).ToList();
        Assert.True(why.Count == 0, $"{why.Count} refused: " + string.Join("; ", why.Take(5)));
    }

    [Fact] // m7-battle-tactical T100b, §16.4.2, §16.4.10 (Admiral on #594: a seen enemy stays in the strength read until it has left the field)
    public void EnemyOnAClosingRowStaysInTheRead()
    {
        var setup = new TacticalSetup { Collective = Side_(Commander.ComputerV1, "Rake"), Hand = Side_(Commander.None, "Decree", "Writ"), Owner = Side.Hand, Diameter = 30, BattleSeed = 1 };
        var p = new TacticalParams { NoFightTicks = 1_000_000 }; // nobody here can hurt anybody: rule B (§17.3) off, this tests the read
        var adm = new ComputerAdmiralV1(TacticalData.Default, p, Side.Collective);
        var b = TB.Create(setup, null, p, null, adm); // the Collective attacks from the north
        b.Begin();
        // the attacker's Rake: guns, engines and hyperdrive shot away. It never fires (the quiet clock runs on), never moves, never leaves
        b.PutForTest(0, new Tile(0, -8), 3);
        b.SetHitsForTest(0, 1, 4); b.SetHitsForTest(0, 3, 99); b.SetHitsForTest(0, 4, 99);
        b.PutForTest(1, new Tile(0, -13), 3);  // a Hand Decree on the attacker's third row from its edge (South -26); its guns are out, so it never fires
        b.SetHitsForTest(1, 1, 4);
        b.PutForTest(2, new Tile(0, 14), 0);   // a Writ far south, never seen: the battle goes on after the Decree is out
        b.SetBehaviourForTest(2, Behaviour.Passive);
        b.Step();                              // the Rake sees the Decree: the attacker's quiet clock starts at that sighting (§17.2)
        int c = b.ClockStartForTest(Side.Collective) + 900 + 2 * 50; // the third row closes two ClosingStepTicks after the edge row
        while (b.Phase == Phase.Running && b.Tick < c - 400) b.Step();
        Assert.Equal(Phase.Running, b.Phase);
        Assert.Contains(b.View(Side.Collective).Enemies, e => e.Id == 1);
        int before = adm.Ratio;
        Assert.True(before < 100, $"ratio {before}"); // a gunless Rake against a Decree it reads at full strength (enemy damage is not seen)
        while (b.Phase == Phase.Running && b.Tick < c - 50) b.Step(); // the Decree's row closes within CloseAvoidTicks: it is no target, but it still counts
        Assert.Equal(300, new ComputerAdmiralParams().CloseAvoidTicks);
        Assert.True(In(b, 1));
        Assert.Contains(b.View(Side.Collective).Enemies, e => e.Id == 1); // still seen, not a marker
        Assert.Equal(before, adm.Ratio);
        while (b.Phase == Phase.Running && b.Tick <= c + 1) b.Step(); // the row closes: the Decree is forced out and leaves the read
        Assert.False(In(b, 1));
        for (int i = 0; i < 20; i++) b.Step(); // the admiral's next think
        Assert.DoesNotContain(b.View(Side.Collective).Markers, m => m.Id == 1);
        Assert.Equal(100, adm.Ratio);         // nobody known: the read is even
    }

    [Theory] // m7-battle-tactical T100, §17.2, §16.4.10 (QA-154: the battles that sat 20 minutes to the cap before the fix; both versions, Step 7)
    [InlineData(Commander.Computer)]
    [InlineData(Commander.ComputerV1)]
    public void FormerStallsEndBeforeTheCap(Commander cmd)
    {
        // (set, seed) pairs that reached the cap with both sides alive before QA-154: a closed row the defender stood on, an Edict nose-in at
        // the edge, an out-ranging line behind a rock it knew
        foreach (var (set, seed) in new[] { (4, 71), (4, 181), (7, 68), (7, 101), (5, 146), (3, 247) })
        {
            var r = CapRun(set, seed, cmd);
            Assert.False(r.EndedByCap, $"{CapSet[set].Name} seed {seed} reached the cap");
        }
    }
}
