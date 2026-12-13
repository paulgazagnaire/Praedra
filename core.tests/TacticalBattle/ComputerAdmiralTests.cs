using System.Reflection;
using Praedra.Core.Clock;
using Praedra.Core.TacticalBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;

namespace Praedra.Core.Tests.TacticalBattle;

/// <summary>
/// The computer admiral, version 2 (Step 7: the script's approach and line, one fleet target re-ranked every beat, wings on squadrons near our
/// ships else the target). The rules it keeps from version 1 (rows, shot-out ships, rearguard, unarmed hulls, no refused orders, no stalls) run
/// against both versions in <see cref="ComputerAdmiralV1Tests"/>. rule: m7-battle-tactical §16.4
/// </summary>
public class ComputerAdmiralTests
{
    private static readonly TacticalParams Quiet = new() { ClosingField = false, NoFightTicks = 1_000_000 };

    private static SideSetup Side_(Commander c, params string[] ships) =>
        new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, c);

    private static UnitView U(TB b, int id) => b.ObserverView().Own.Single(u => u.Id == id);

    /// <summary>Records every order an admiral gives with the view it gave it from.</summary>
    private sealed class Rec : ITacticalAdmiral
    {
        public readonly ITacticalAdmiral Inner;
        public readonly List<(int Tick, TacticalOrder Order, SideView View)> Orders = new();
        public int FirstSeen = -1;
        public Rec(ITacticalAdmiral inner) { Inner = inner; }
        public void Think(SideView view, IOrderSink orders)
        {
            if (FirstSeen < 0 && view.Enemies.Count > 0) FirstSeen = view.Tick;
            Inner.Think(view, new Sink(this, view, orders));
        }
        void ITacticalAdmiral.Attach(IAdmiralContext context) => Inner.Attach(context);
        void ITacticalAdmiral.Deploy(SideView view, IOrderSink orders) => Inner.Deploy(view, new Sink(this, view, orders));
        private sealed class Sink : IOrderSink
        {
            private readonly Rec _r; private readonly SideView _v; private readonly IOrderSink _o;
            public Sink(Rec r, SideView v, IOrderSink o) { _r = r; _v = v; _o = o; }
            public void Submit(TacticalOrder order) { _r.Orders.Add((_v.Tick, order, _v)); _o.Submit(order); }
        }
    }

    private static ITacticalAdmiral Make(string kind, TacticalParams p, Side s) => kind switch
    {
        "computer" => new ComputerAdmiral(TacticalData.Default, p, s),
        "v1" => new ComputerAdmiralV1(TacticalData.Default, p, s),
        _ => new ScriptedAdmiral(TacticalData.Default, p),
    };

    private static string Show(TacticalOrder o) => $"{o.GetType().Name}:{string.Join(",", o.Units)}:" + o switch
    {
        MoveOrder m => string.Join(";", m.Waypoints) + "/" + m.Facing, AttackOrder a => a.Target.ToString(), SetBehaviourOrder s => s.Behaviour.ToString(),
        RetreatOrder r => string.Join(";", r.Edges ?? Array.Empty<Tile>()), HoldBeamOrder h => h.Target.ToString(), _ => "",
    };

    [Theory] // m7-battle-tactical T110, §16.1, §16.4.1 (Admiral, Step 7: "no cheating" for every admiral the tables use)
    [InlineData("computer")]
    [InlineData("scripted")]
    [InlineData("v1")]
    public void NoAdmiralSeesThroughTheFog(string kind)
    {
        // (a) the T84 set-up: orders before the first sighting are the same wherever the unseen Mandate stands
        (List<string> Orders, int FirstSeen) Run(Tile hidden)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.Computer, "Rake", "Rake"), Hand = Side_(Commander.None, "Mandate"), Diameter = 30, BattleSeed = 2 };
            var rec = new Rec(Make(kind, Quiet, Side.Collective));
            var b = TB.Create(setup, null, Quiet, null, rec);
            b.SetDebrisForTest(Enumerable.Range(-6, 13).Select(x => Dirs.At(x, 18)));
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

        // (b) no reference to the battle, its field or a generator: only the view and the context's read-only queries
        var type = Make(kind, Quiet, Side.Hand).GetType();
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.DoesNotContain(fields, f => f.FieldType == typeof(TB) || f.FieldType == typeof(Field) || f.FieldType == typeof(GameRng));

        // (c) a whole battle of the main matchup, 3 seeds, this admiral on both sides: every unit it orders is its own, and every unit it attacks
        // or holds is in the view it thought from (seen, or a marker)
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var p = new TacticalParams();
            var rh = new Rec(Make(kind, p, Side.Hand)); var rc = new Rec(Make(kind, p, Side.Collective));
            var b = TB.Create(new TacticalSetup
            {
                Collective = Side_(Commander.Computer, "Ark", "Ark", "Rake", "Rake", "Grudge", "Grudge", "Wasp", "Wasp"),
                Hand = Side_(Commander.Computer, "Mandate", "Mandate", "Decree", "Decree", "Decree", "Writ", "Writ", "Writ", "Writ"),
                BattleSeed = seed, FieldSeed = seed, DebrisPercent = 8,
            }, null, p, rh, rc);
            b.Run();
            foreach (var r in new[] { rh, rc })
                foreach (var (tick, o, v) in r.Orders)
                {
                    Assert.All(o.Units, id => Assert.Contains(v.Own, u => u.Id == id));
                    int target = o switch { AttackOrder at => at.Target, HoldBeamOrder hb when hb.Target >= 0 => hb.Target, _ => -1 };
                    if (target >= 0)
                        Assert.True(v.Enemies.Any(e => e.Id == target) || v.Markers.Any(m => m.Id == target), $"{kind} seed {seed} t{tick}: {Show(o)} names an enemy it does not know");
                }
        }
    }

    /// <summary>Two Hand Decrees under the computer admiral (ids 2, 3) three hexes south of two passive Collective Decrees (ids 0, 1), all
    /// in reach; shields as the test sets them; the admiral never leaves.</summary>
    private static (TB B, Rec R, ComputerAdmiral A) Line(string[] coll, string[] hand, TacticalParams? p = null, int rule = 0)
    {
        p ??= Quiet;
        var setup = new TacticalSetup { Collective = Side_(Commander.None, coll), Hand = Side_(Commander.Computer, hand), Diameter = 30, BattleSeed = 1, FieldSeed = 1 };
        var a = new ComputerAdmiral(TacticalData.Default, p, Side.Hand, new ComputerAdmiralParams { HandLeaveRatio = 0, TargetRule = rule }); // outgunned: it must not leave
        var rec = new Rec(a);
        var b = TB.Create(setup, null, p, rec, null);
        b.Begin();
        for (int i = 0; i < coll.Length; i++) { b.PutForTest(i, new Tile(-2 + 4 * i, -2), 3); b.SetBehaviourForTest(i, Behaviour.Passive); }
        for (int i = 0; i < hand.Length; i++) b.PutForTest(coll.Length + i, new Tile(-2 + 4 * i, 1), 0);
        return (b, rec, a);
    }

    private static int FirstAttack(Rec r, int unit) =>
        r.Orders.Select(o => o.Order).OfType<AttackOrder>().Where(o => o.Units.Contains(unit)).Select(o => o.Target).DefaultIfEmpty(-1).First();

    [Theory] // m7-battle-tactical T111, §16.5.4 (Step 7: the fleet target is re-ranked every beat among the enemies in reach; it changes only for one
    // scored 100/70 times as high: rule 0, the quickest kill, DEFAULT; rule 2, the script's score)
    [InlineData(0)]
    [InlineData(2)]
    public void TheTargetIsReRankedAmongThoseInReach(int rule)
    {
        // Barricades, so nobody dies to the fire of a line still forming
        var (b, rec, a) = Line(new[] { "Barricade", "Barricade" }, new[] { "Decree", "Decree" }, rule: rule);
        int reach = TacticalData.Default.Class("Decree").LongestReach;
        Assert.True(reach >= 4, $"Decree reach {reach}"); // the fixture's 3-hex gap is in reach
        b.SetHullForTest(1, U(b, 1).HullMax / 2); // Barricade 1 is the quicker kill
        for (int i = 0; i < 600 && !rec.Orders.Any(o => o.Order is AttackOrder); i++) b.Step();
        for (int i = 0; i < 10; i++) b.Step();
        // the line formed first: each Hand ship got its Move with a facing before the first attack order
        var firstAttack = rec.Orders.FindIndex(o => o.Order is AttackOrder);
        Assert.True(firstAttack > 0);
        Assert.Contains(rec.Orders.Take(firstAttack), o => o.Order is MoveOrder m && m.Facing >= 0);
        Assert.Equal((OrderKind.Attack, 1), (U(b, 2).Order, U(b, 2).OrderTarget));
        Assert.Equal((OrderKind.Attack, 1), (U(b, 3).Order, U(b, 3).OrderTarget));
        Assert.Equal(1, a.Target);

        // Barricade 0 made a little quicker to kill than the target (85%): the target stays; much quicker (50%): it changes within a beat or two
        long Pool(int id) { var u = U(b, id); return u.Hull + u.Shield; }
        b.SetHullForTest(0, Math.Max(1, Pool(1) * 85 / 100 - U(b, 0).Shield));
        for (int i = 0; i < 20; i++) b.Step();
        Assert.Equal(1, a.Target);
        b.SetHullForTest(0, Math.Max(1, Pool(1) * 50 / 100 - U(b, 0).Shield));
        for (int i = 0; i < 20; i++) b.Step();
        Assert.Equal(0, a.Target);
        Assert.Equal(OrderKind.Attack, U(b, 2).Order);
        Assert.Equal(0, U(b, 2).OrderTarget);
    }

    [Fact] // m7-battle-tactical T112, §16.4.5 (Step 7: a ship that cannot hurt the target takes the nearest seen enemy it can hurt)
    public void AShipThatCannotHurtTheTargetTakesOneItCan()
    {
        // the Writ's lasers do nothing against a raised shield. Collective Barricade 0: shield kept full, hull low (the quicker kill); Barricade 1:
        // shield down, and no shield charges in this fixture (ShieldRegenPercent 0). The Hand Decree attacks 0, the Writ attacks 1 (Barricades: nobody dies to the forming line's fire).
        var writ = TacticalData.Default.Class("Writ");
        var (b, rec, a) = Line(new[] { "Barricade", "Barricade" }, new[] { "Decree", "Writ" }, Quiet with { ShieldRegenPercent = 0 });
        b.SetHullForTest(0, U(b, 0).HullMax * 3 / 10);
        for (int i = 0; i < 610; i++)
        {
            b.SetShieldForTest(0, U(b, 0).ShieldMax); b.SetShieldForTest(1, 0); b.Step();
            if (i > 10 && rec.Orders.FindIndex(o => o.Order is AttackOrder) is int k && k >= 0 && rec.Orders[k].Tick + 10 < b.Tick) break;
        }
        Assert.Equal(0, a.Target);
        Assert.Equal((OrderKind.Attack, 0), (U(b, 2).Order, U(b, 2).OrderTarget));
        Assert.Equal((OrderKind.Attack, 1), (U(b, 3).Order, U(b, 3).OrderTarget));
        Assert.True(writ.HasWeapon);
    }

    [Fact] // m7-battle-tactical T113, §16.4.9 (Step 7: wings take enemy squadrons near our capital ships, else the fleet target)
    public void WingsGuardOurShipsElseTheyJoinTheTarget()
    {
        int Wing(int fangSteps)
        {
            var setup = new TacticalSetup { Collective = Side_(Commander.None, "Decree", "Fang"), Hand = Side_(Commander.Computer, "Decree", "Sickle"), Diameter = 30, BattleSeed = 1, FieldSeed = 1 };
            var a = new ComputerAdmiral(TacticalData.Default, Quiet, Side.Hand);
            var rec = new Rec(a);
            var b = TB.Create(setup, null, Quiet, rec, null);
            b.Begin();
            var all = b.ObserverView().Own;
            int dec = all.Single(u => u.Side == Side.Collective && u.ClassName == "Decree").Id, fang = all.Single(u => u.ClassName == "Fang").Id;
            int mine = all.Single(u => u.Side == Side.Hand && u.ClassName == "Decree").Id, sickle = all.Single(u => u.ClassName == "Sickle").Id;
            b.PutForTest(dec, new Tile(0, -2), 3); b.SetBehaviourForTest(dec, Behaviour.Passive);
            b.PutForTest(mine, new Tile(0, 1), 0);
            b.PutForTest(sickle, new Tile(1, 1), 0);
            b.PutForTest(fang, new Tile(fangSteps, 1 - fangSteps), 0); b.SetBehaviourForTest(fang, Behaviour.Passive);
            for (int i = 0; i < 400 && FirstAttack(rec, sickle) < 0; i++) b.Step();
            int t = FirstAttack(rec, sickle);
            return t == fang ? 1 : t == dec ? 2 : 0;
        }
        Assert.Equal(1, Wing(3));   // a Fang 3 hexes from our Decree (within WingGuardTiles 6): the Sickle takes it
        Assert.Equal(6, new ComputerAdmiralParams().WingGuardTiles);
        Assert.Equal(2, Wing(10));  // 10 hexes off: the Sickle joins the fleet target
    }

    [Fact] // m7-battle-tactical T114, T103 (QA-156's work bounds hold with the computer admiral on both sides)
    public void PathSearchWorkStaysBoundedWithTheComputerAdmiral()
    {
        var hand = Enumerable.Repeat("Mandate", 5).Concat(Enumerable.Repeat("Decree", 5)).Concat(Enumerable.Repeat("Writ", 10)).ToArray();
        var coll = Enumerable.Repeat("Ark", 5).Concat(Enumerable.Repeat("Rake", 5)).Concat(Enumerable.Repeat("Grudge", 10)).ToArray();
        var b = TB.Create(new TacticalSetup { Hand = Side_(Commander.Computer, hand), Collective = Side_(Commander.Computer, coll), FieldSeed = 3, BattleSeed = 9, Diameter = 42 },
            null, new TacticalParams { ClosingField = false });
        int ticks = 0;
        while (b.Phase == Phase.Running && ticks < 3600) { b.Step(); ticks++; }
        Assert.True(ticks >= 600, $"{ticks} ticks");
        long states = b.PathStates * 10 / ticks, goals = b.PathGoalTests * 10 / ticks;
        Assert.True(states <= 4500, $"{states} search states per battle second");
        Assert.True(goals <= 1550, $"{goals} goal tests per battle second");
    }

    [Theory] // m7-battle-tactical T115, §16.5.8 (Admiral on #609: the Collective's character on version 2 leaves once, completely, after a visible hit)
    [InlineData(1000)]
    [InlineData(700)]
    public void TheCollectiveLeavesAfterAHitOnceTheTradeTurns(int rakeHull)
    {
        // T89's field: two Decrees out of their reach of the Rake, a Writ at 32% near; the Rake cripples and kills it untouched. Whole, the
        // Rake's cost lost stays 0 under the Writ's, so it stays and keeps fighting. At 70% hull its cost lost (18) is already over the most the
        // Writ can cost the Hand (14): it leaves on the beat it has hit something, not before (at half hull the floor ratio sends it out first)
        var setup = new TacticalSetup
        {
            Collective = new SideSetup(new[] { new FleetSetup(new[] { new ShipSetup("Rake", rakeHull) }, 40) }, Commander.Computer),
            Hand = new SideSetup(new[] { new FleetSetup(new[] { new ShipSetup("Decree"), new ShipSetup("Decree"), new ShipSetup("Writ", 320) }, 40) }, Commander.None),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        // the refusal before contact (CollectiveLeaveRatio, ratio under 60 at 70% hull) is switched off: this test is the leave after a hit
        var adm = new ComputerAdmiral(TacticalData.Default, Quiet, Side.Collective, new ComputerAdmiralParams { CollectiveLeaveRatio = 0, CollectiveFinishTicks = 0 }); // the exit itself, no finish (T124)
        Assert.True(new ComputerAdmiralParams().CollectiveCharacter);
        Assert.Equal(100, new ComputerAdmiralParams().CollectiveTradeTurnPercent);
        var b = TB.Create(setup, null, Quiet, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(-7, -6), 2); b.PutForTest(2, new Tile(7, -13), 4); b.PutForTest(3, new Tile(0, -2), 0);
        b.Begin();
        int crippled = -1;
        BreakingOff? told = null;
        while (b.Phase == Phase.Running && b.Tick < 1500)
        {
            b.Step();
            told ??= b.DrainEvents(Side.Collective).OfType<BreakingOff>().FirstOrDefault();
            bool writ = b.ObserverView().Own.Any(u => u.Id == 3);
            if (crippled < 0 && (!writ || U(b, 3).Hull * 100 < U(b, 3).HullMax * 30)) crippled = b.Tick;
            if (crippled < 0) Assert.Equal(LeaveCase.None, adm.Left); // never before a hit
        }
        Assert.True(crippled >= 0);
        if (rakeHull == 1000)
        {
            Assert.Equal(LeaveCase.None, adm.Left);
            Assert.DoesNotContain(b.ObserverView().Own, u => u.Id == 3); // the Writ is gone, the Rake stayed
        }
        else
        {
            Assert.Equal(LeaveCase.CollectiveAfterHit, adm.Left);
            Assert.True(adm.LeaveTick - crippled <= 10, $"crippled {crippled}, leave {adm.LeaveTick}");
            // the notice names the hit (Admiral on #609: "after destroying the Writ, the Collective breaks off")
            Assert.NotNull(told);
            Assert.Equal(BreakOffReason.AfterHit, told!.Reason);
            Assert.Equal(3, told.Hit);
            Assert.Equal("Writ", told.HitClass);
            Assert.Equal(BreakOffReason.AfterHit, b.Result!.BreakOff[(int)Side.Collective]);
            Assert.False(b.Result.EnemyWithdrew(Side.Hand));
        }
    }

    [Fact] // m7-battle-tactical T115b, §16.5.8 (Ponytail on #609: hurt, under fire, nothing hit yet: it never leaves by its character)
    public void AHurtCollectiveThatHasHitNothingStays()
    {
        // a version 2 Rake at 70% hull (cost lost 18 of 60) with a whole Decree (68) in reach of it, both firing: until the Decree is under 74% its
        // seen loss is under the Rake's, so the trade has "turned" from the first shot; but nothing is destroyed or crippled, so the Rake may
        // leave only under the floor ratio (Beaten), never AfterHit or Late (the refusal before contact is off)
        var setup = new TacticalSetup
        {
            Collective = new SideSetup(new[] { new FleetSetup(new[] { new ShipSetup("Rake", 700) }, 40) }, Commander.Computer),
            Hand = Side_(Commander.None, "Decree"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var adm = new ComputerAdmiral(TacticalData.Default, Quiet, Side.Collective, new ComputerAdmiralParams { CollectiveLeaveRatio = 0 });
        var b = TB.Create(setup, null, Quiet, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(-2, -1), 2);
        b.Begin();
        int fired = 0, turned = 0;
        while (b.Phase == Phase.Running && b.Tick < 1500)
        {
            b.Step();
            fired += b.DrainEvents(null).OfType<Salvo>().Count(x => x.Shooter == 1);
            if (b.ObserverView().Own.All(u => u.Id != 1) || U(b, 1).Hull * 100 < U(b, 1).HullMax * 30) break; // the Rake has now hit something
            if (fired > 0 && U(b, 1).Hull * 100 > U(b, 1).HullMax * 74) turned++;
            Assert.True(adm.Left is LeaveCase.None or LeaveCase.Beaten, $"tick {b.Tick}: left {adm.Left} with nothing hit");
        }
        Assert.True(fired > 0, "the Decree never fired");
        Assert.True(turned >= 100, $"only {turned} ticks under fire with the trade turned");
    }

    [Fact] // m7-battle-tactical T116, §16.5.8 (Admiral on #609: the refusal before contact is told as "refuses battle" and reported as "Enemy withdrew")
    public void ARefusalBeforeContactIsToldAndReportedAsWithdrawn()
    {
        // T90's field without the interdiction field: a version 2 Rake sees two Mandates and a Subpoena first (ratio under 60): it leaves after its opening volley
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Rake"), Hand = Side_(Commander.None, "Subpoena", "Mandate", "Mandate"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var adm = new ComputerAdmiral(TacticalData.Default, Quiet, Side.Collective);
        var b = TB.Create(setup, null, Quiet, null, adm);
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(0, -1), 0); b.PutForTest(2, new Tile(-4, -1), 0); b.PutForTest(3, new Tile(4, -5), 0);
        foreach (int id in new[] { 1, 2, 3 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        // the Rake sees them only within its reach, so its first volley lands in the tick it reads itself outmatched: a side that hit something
        // leaves as FiredAndLeft, never Refused (Admiral 2026-12-13; the pure refusal is T123's Rake case)
        b.Begin();
        var own = new List<BreakingOff>(); var theirs = new List<BreakingOff>();
        while (b.Phase == Phase.Running && b.Tick < 3000)
        {
            b.Step();
            own.AddRange(b.DrainEvents(Side.Collective).OfType<BreakingOff>());
            theirs.AddRange(b.DrainEvents(Side.Hand).OfType<BreakingOff>());
        }
        Assert.Equal(LeaveCase.CollectiveOutmatched, adm.Left);
        Assert.Equal(Phase.Ended, b.Phase);
        var told = Assert.Single(own);
        Assert.Equal(BreakOffReason.FiredAndLeft, told.Reason);
        Assert.Equal(-1, told.Hit);
        Assert.Equal(BreakOffReason.FiredAndLeft, Assert.Single(theirs).Reason);
        Assert.Equal(BreakOffReason.FiredAndLeft, b.Result!.BreakOff[(int)Side.Collective]);
        Assert.True(b.Result.EnemyWithdrew(Side.Hand));
        Assert.False(b.Result.EnemyWithdrew(Side.Collective));
    }

    /// <summary>Gives a break-off order naming a given enemy at a given tick, then sends every ship out.</summary>
    private sealed class Breaker : ITacticalAdmiral
    {
        private readonly int _at, _hit; private readonly BreakOffReason _why; private bool _done;
        public Breaker(int at, BreakOffReason why, int hit) { _at = at; _why = why; _hit = hit; }
        public void Think(SideView view, IOrderSink orders)
        {
            if (_done || view.Tick < _at) return;
            _done = true;
            orders.Submit(new BreakOffOrder(_why, _hit));
            orders.Submit(new RetreatOrder(view.Own.Where(u => !u.IsSquadron).Select(u => u.Id).ToList()));
        }
    }

    private sealed class RefuseFirst : ITacticalAdmiral
    {
        public void Think(SideView view, IOrderSink orders) { if (view.Tick == 0) orders.Submit(new BreakOffOrder(BreakOffReason.Refused, -1)); }
    }

    [Fact] // m7-battle-tactical T123c (Ponytail on #611: a refusal that later hits something becomes FiredAndLeft, and both sides are told again)
    public void ARefusalThatLaterHitsIsToldAgainAsFiredAndLeft()
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Rake"), Hand = Side_(Commander.None, "Mandate", "Mandate"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var b = TB.Create(setup, null, Quiet, null, new RefuseFirst());
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(0, 12), 0); b.PutForTest(2, new Tile(2, 12), 0); // far out of reach: nothing is hit when it refuses
        foreach (int id in new[] { 1, 2 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.Begin();
        var own = new List<BreakingOff>(); var theirs = new List<BreakingOff>();
        void Drain() { own.AddRange(b.DrainEvents(Side.Collective).OfType<BreakingOff>()); theirs.AddRange(b.DrainEvents(Side.Hand).OfType<BreakingOff>()); }
        for (int k = 0; k < 20; k++) { b.Step(); Drain(); }
        Assert.Equal(BreakOffReason.Refused, Assert.Single(own).Reason);
        b.PutForTest(1, new Tile(0, -1), 0); // a Mandate comes into its reach and its sight: it fires
        for (int k = 0; k < 300 && b.Result == null; k++)
        {
            b.Step(); Drain();
            if (b.Result == null && b.Phase == Phase.Running && b.ObserverView().Own.Any(u => u.Id == 1 && u.Shield < u.ShieldMax)) b.KillForTest(0);
        }
        Assert.Equal(BreakOffReason.FiredAndLeft, b.Result!.BreakOff[(int)Side.Collective]);
        Assert.Equal(new[] { BreakOffReason.Refused, BreakOffReason.FiredAndLeft }, own.Select(o => o.Reason));
        Assert.Equal(BreakOffReason.FiredAndLeft, theirs[^1].Reason);
    }

    [Theory] // m7-battle-tactical T117, §16.5.8 fog (Ponytail on #609: the notice must not tell the breaking side what it never saw)
    [InlineData(0)] // names a ship it never saw: no name
    [InlineData(1)] // names a ship it saw, alive: named, not destroyed
    [InlineData(2)] // names a ship it saw die: named, destroyed
    [InlineData(3)] // names a ship it saw, that later died out of its sight: named, NOT destroyed for it; the enemy knows its own ship died
    public void TheBreakOffNoticeTellsOnlyWhatTheSideKnows(int c)
    {
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Rake"), Hand = Side_(Commander.None, "Mandate", "Mandate"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true,
        };
        var b = TB.Create(setup, null, Quiet, null, new Breaker(30, c == 3 ? BreakOffReason.Beaten : BreakOffReason.AfterHit, c == 0 ? 2 : 1));
        b.PutForTest(0, new Tile(0, -6), 3);
        b.PutForTest(1, new Tile(0, -1), 0); b.PutForTest(2, new Tile(0, 12), 0);
        foreach (int id in new[] { 0, 1, 2 }) b.SetBehaviourForTest(id, Behaviour.Passive);
        b.Begin();
        for (int k = 0; k < 5; k++) b.Step();
        Assert.True(b.SeenForTest(Side.Collective, 1));
        Assert.False(b.SeenForTest(Side.Collective, 2));
        if (c == 0) b.KillForTest(2);           // dies unseen
        if (c == 2) b.KillForTest(1);           // dies in sight
        if (c == 3)
        {
            b.PutForTest(1, new Tile(0, 12 - 2), 0); // moved out of sight (the far Mandate's neighbour), then dies there
            b.PutForTest(2, new Tile(0, -1), 0);     // and the other Mandate takes its place, so the Hand sees the Rake leave
            b.Step(); Assert.False(b.SeenForTest(Side.Collective, 1));
            b.KillForTest(1);
        }
        var own = new List<BreakingOff>(); var theirs = new List<BreakingOff>();
        while (b.Phase == Phase.Running && b.Tick < 600)
        {
            b.Step();
            own.AddRange(b.DrainEvents(Side.Collective).OfType<BreakingOff>());
            theirs.AddRange(b.DrainEvents(Side.Hand).OfType<BreakingOff>());
        }
        var told = Assert.Single(own);
        switch (c)
        {
            case 0: Assert.Equal(-1, told.Hit); Assert.Null(told.HitClass); Assert.False(told.HitDestroyed); break;
            case 1: Assert.Equal(1, told.Hit); Assert.Equal("Mandate", told.HitClass); Assert.False(told.HitDestroyed); break;
            case 2: Assert.Equal(1, told.Hit); Assert.True(told.HitDestroyed); break;
            case 3:
                Assert.Equal(1, told.Hit); Assert.False(told.HitDestroyed);
                Assert.Equal(BreakOffReason.Beaten, told.Reason);
                var heard = Assert.Single(theirs);
                Assert.True(heard.HitDestroyed);                  // the Hand knows its own ship died
                Assert.Equal(BreakOffReason.None, heard.Reason);  // Beaten is not told to the enemy
                break;
        }
    }

    [Fact] // m7-battle-tactical T119, §17.4 (Admiral on #610: a battle never ends silently)
    public void TheEndTellsBothSidesWhyWhateverTheySaw()
    {
        // the Collective refuses unseen: it breaks off and jumps out far from the Hand, who never sees a leaving ship during play
        var setup = new TacticalSetup
        {
            Collective = Side_(Commander.Computer, "Rake"), Hand = Side_(Commander.None, "Mandate"),
            Diameter = 30, DebrisPercent = 0, BattleSeed = 1, KeepEvents = true, Owner = Side.Collective,
        };
        var b = TB.Create(setup, null, Quiet, null, new Breaker(5, BreakOffReason.Refused, -1));
        b.PutForTest(0, new Tile(0, -12), 3);
        b.PutForTest(1, new Tile(0, 12), 0);
        b.SetBehaviourForTest(1, Behaviour.Passive);
        b.Begin();
        var during = new List<TacticalEvent>(); var all = new List<TacticalEvent>();
        while (b.Phase == Phase.Running && b.Tick < 3000)
        {
            b.Step();
            var ev = b.DrainEvents(Side.Hand).ToList();
            all.AddRange(ev);
            if (b.Phase == Phase.Running) during.AddRange(ev);
        }
        Assert.Equal(Phase.Ended, b.Phase);
        Assert.False(b.SeenForTest(Side.Hand, 0));
        Assert.DoesNotContain(during, e => e is BreakingOff); // fog during play
        var told = Assert.Single(all.OfType<BreakingOff>());   // told at the end
        Assert.Equal(BreakOffReason.Refused, told.Reason);
        var end = Assert.Single(all.OfType<BattleEnded>());
        Assert.Equal(end.Tick, told.Tick); // at the end tick
        Assert.Equal(EndCause.SideOut, end.Result.Cause);
        Assert.Equal(BreakOffReason.Refused, end.Result.BreakOff[(int)Side.Collective]);
        Assert.True(end.Result.EnemyWithdrew(Side.Hand));
    }
}
