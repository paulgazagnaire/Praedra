using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Squadrons that fight: the strike, the dogfight, the guard, and what CIWS does to them. rule: m7-space-battle §14</summary>
public class SpaceWingFightTests
{
    private static SquadronStart Out(string cls, long xM, long yM, int heading) => new(cls, -1, xM * M, yM * M, SpaceMath.Wrap(heading * (long)Deg));

    private static SB Fight(ulong seed, SpaceStart[] ships, params SquadronStart[] squadrons) => Fight(Clear, seed, ships, squadrons);
    private static SB Fight(SpaceData data, ulong seed, SpaceStart[] ships, params SquadronStart[] squadrons) =>
        SB.Create(Open with { Ships = ships.ToImmutableArray(), Squadrons = squadrons.ToImmutableArray() }, data, seed, false, true);

    private static List<SpaceEvent> Steps(SB b, int ticks, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++) { b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
        return all;
    }

    /// <summary>The shield of this ship stays down, or up: it has just been hit.</summary>
    private static Action Shield(SB b, int ship, bool up) => () => { b.Ships[ship].Shield = up ? b.Ships[ship].Class.ShieldMilli : 0; b.Ships[ship].LastHit = b.Tick; };

    // m7-space-battle T125, T131: three Threshers launched at a Rake 6 km ahead whose shield is down: all torpedoes leave, each is seen for a second at least, and about half of
    // its hull is gone; while the shield is up none leaves
    [Fact]
    public void ThreeThreshersOnARakeWithoutAShield()
    {
        long hull = 0; int runs = 12;
        for (int k = 0; k < runs; k++)
        {
            var b = Fight((ulong)k + 1, new[] { At("Mandate", 0, -3500, 0), At("Rake", (k % 5 - 2) * 200, 2500, k * 37 % 360) }, Enumerable.Repeat(new SquadronStart("Thresher", 0), 3).ToArray());
            b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
            b.Submit(new[] { 2, 3, 4 }, SpaceOrder.Attack(-1, 1));
            var all = new List<SpaceEvent>();
            while (b.Tick < 300 && (b.Fighters.Any(f => f.Squadron!.Torpedoes > 0) || all.OfType<TurnFired>().Last(e => e.Gun == GunKind.Torpedo).Tick > b.Tick - 30)) all.AddRange(Steps(b, 1, Shield(b, 1, false)));
            var drops = all.OfType<TurnFired>().Where(e => e.Ship >= 2 && e.Gun == GunKind.Torpedo).ToList();
            Assert.Equal(24, drops.Sum(e => e.Shots.Length));
            var numbers = drops.ToDictionary(e => e.N, e => e.Tick);
            foreach (var l in all.OfType<TurnLanded>()) if (numbers.TryGetValue(l.N, out int fired)) Assert.InRange(l.Tick - fired, 10, 60);
            hull += b.Ships[1].Class.HullMilli - b.Ships[1].Hull;
        }
        Assert.InRange(100 * hull / runs / Clear["Rake"].HullMilli, 30, 60); // ● 56

        var full = Fight(1, new[] { At("Mandate", 0, -3500, 0), At("Rake", 0, 2500, 90) }, Enumerable.Repeat(new SquadronStart("Thresher", 0), 3).ToArray());
        full.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        full.Submit(new[] { 2, 3, 4 }, SpaceOrder.Attack(-1, 1));
        Assert.DoesNotContain(Steps(full, 260, Shield(full, 1, true)), e => e is TurnFired { Gun: GunKind.Torpedo });
        Assert.All(full.Fighters, f => Assert.Equal(8, f.Squadron!.Torpedoes));
    }

    // m7-space-battle T129: two equal fighters: neither wins nearly always, and in the middle it is decided within half a minute; the better turner beats the worse one
    [Theory]
    [InlineData("Sickle", "Fang", 25, 75)]
    [InlineData("Winnower", "Swift", 75, 100)]
    public void ADogfightIsDecided(string hand, string collective, int least, int most)
    {
        var ends = new List<int>(); int wins = 0, runs = 24;
        for (int k = 0; k < runs; k++)
        {
            var b = Fight((ulong)k + 1, new[] { At("Mandate", 0, -7000, 0), At("Rake", 0, 7000, 180) }, Out(hand, 0, -2000, 0), Out(collective, k * 13 % 200, 2000, 180));
            foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
            b.Submit(SpaceOrder.Attack(2, 3)); b.Submit(SpaceOrder.Attack(3, 2));
            int met = -1;
            while (b.Tick < 1500 && b.Fighters.All(f => !f.Gone)) { b.Step(); if (b.DrainEvents().Any(e => e is TurnFired) && met < 0) met = b.Tick; }
            Assert.True(b.Fighters.Any(f => f.Gone), $"run {k}: nobody wins in {b.Tick} ticks");
            if (!b.Fighters[0].Gone) wins++;
            ends.Add(b.Tick - met);
        }
        ends.Sort();
        Assert.InRange(100 * wins / runs, least, most);
        Assert.InRange(ends[runs / 2], 30, 300);
    }

    private static GunArc Side(in Motion m, in Motion t)
    {
        int off = SpaceMath.Delta(m.H, SpaceMath.Direction(t.Xmm - m.Xmm, t.Ymm - m.Ymm)), size = Math.Abs(off) / Deg;
        return size < 45 ? GunArc.Bow : size > 135 ? GunArc.Stern : off < 0 ? GunArc.Port : GunArc.Starboard;
    }

    // m7-space-battle T130: CIWS takes a squadron before a ship, and the squadron does not live long inside its reach
    [Fact]
    public void CiwsReachesForTheSquadronFirst()
    {
        var lives = new List<int>(); int at = 0, other = 0;
        for (int k = 0; k < 16; k++)
        {
            var b = Fight((ulong)k + 1, new[] { At("Writ", 0, 0, k * 37 % 360), At("Rake", 0, -7000, 0), At("Wasp", 0, 1300, 180) }, Out("Ox", 0, -2000, 0));
            foreach (int s in new[] { 1, 2 }) b.Submit(SpaceOrder.Behave(s, SpaceBehaviour.Passive));
            b.Submit(SpaceOrder.Stop(0)); b.Submit(SpaceOrder.Attack(3, 0)); b.Submit(SpaceOrder.Attack(3, 0)); // told twice: it does not wait for the shield (§14.7)
            int inside = 0;
            while (b.Tick < 900 && !b.Fighters[0].Gone)
            {
                bool there = SB.Gap(b.Ships[0].Class, b.Ships[0].Motion, b.Fighters[0].Class, b.Fighters[0].Motion) <= b.Ships[0].Class.CiwsReachMm - 100 * M;
                if (there) inside++;
                b.Step(); b.Ships[0].Hull = b.Ships[0].Class.HullMilli;
                foreach (var e in b.DrainEvents()) if (there && e is TurnFired { Ship: 0 } f) { if (f.Target == 3) at++; else if (f.Arc == Side(b.Ships[0].Motion, b.Fighters[0].Motion)) other++; }
            }
            lives.Add(inside);
        }
        lives.Sort();
        Assert.True(at > 400 && at > 12 * other, $"{at} turns at the squadron, {other} at the Wasp from the side the squadron is on");
        Assert.InRange(lives[8], 40, 200);
    }

    // m7-space-battle T128: those that guard a ship meet a squadron that comes near it, and not one that stays away
    [Theory]
    [InlineData(2000, true)]
    [InlineData(4500, false)]
    public void AGuardMeetsWhoComesNear(long offM, bool meets)
    {
        var b = Fight(1, new[] { At("Mandate", 0, 0, 0), At("Rake", 0, 7000, 0) }, Out("Sickle", 300, -1000, 0), Out("Sickle", -300, -1000, 0), Out("Ox", offM + 600, 0, 0));
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        b.Submit(new[] { 2, 3 }, SpaceOrder.Escort(-1, 0));
        b.Submit(SpaceOrder.Move(4, (offM * M, 0)));
        bool after = false;
        Steps(b, 400, () => after |= b.View(0).Fighters.Any(f => f.Prey == 4));
        Assert.Equal(meets, after);
        Assert.All(b.Fighters.Take(2).Where(f => !f.Gone && f.Squadron!.Prey < 0), f => Assert.InRange(Away(f.Motion, 0, 0), 500 * M, 2600 * M));
    }

    // m7-space-battle T132: what the player is told before a strike comes true: it can go in, and with a shield up it says so
    [Fact]
    public void TheStrikeIsWhatWasSaid()
    {
        var b = Fight(3, new[] { At("Mandate", 0, -3500, 0), At("Rake", 0, 2500, 90) }, Enumerable.Repeat(new SquadronStart("Thresher", 0), 3).ToArray());
        b.Submit(SpaceOrder.Behave(0, SpaceBehaviour.Passive));
        Shield(b, 1, false)();
        var said = b.Strike(new[] { 2, 3, 4 }, 1);
        Assert.Equal(("Thresher", 3, true, false), (Assert.Single(said).Class, said[0].Count, said[0].Now, said[0].ShieldUp));
        b.Submit(new[] { 2, 3, 4 }, SpaceOrder.Attack(-1, 1));
        Assert.Contains(Steps(b, 260, Shield(b, 1, false)), e => e is TurnFired { Gun: GunKind.Torpedo });
    }

    // m7-space-battle T135: a side whose last ship is gone fights on with a bomber that has torpedoes as long as there is a ship without a shield; without torpedoes, or when the shield is up,
    // it has lost
    [Theory]
    [InlineData(8, false, false)]
    [InlineData(8, true, true)]
    [InlineData(0, false, true)]
    public void ABomberWithTorpedoesFightsOn(int torpedoes, bool shield, bool lost)
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), Clear.Params with { HelplessTicks = 150 });
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, -4000, 0), At("Wasp", 0, 6500, 180)), Squadrons = ImmutableArray.Create(Out("Ox", 3000, 6000, 180)) }, data, 1, false, true);
        b.Fighters[0].Squadron!.Torpedoes = torpedoes;
        b.Submit(SpaceOrder.Move(2, (5000 * M, 4000 * M)));
        Steps(b, 20);
        b.Ships[1].Shield = 0; b.Ships[1].Hull = 0; b.Ships[1].HullLost = 1000;
        Shield(b, 0, shield)();
        Steps(b, 100, Shield(b, 0, shield));
        Assert.True(lost == (b.Result != null), $"{b.Result}");
        if (lost) Assert.Equal(0, b.Result!.Winner);
    }

    // m7-space-battle T124: a squadron can be sent to a contact, and finds out what it is; a contact that nobody knows of is refused
    [Fact]
    public void ASquadronGoesAndLooks()
    {
        var fog = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), Clear.Params with { Fog = true, Guns = false });
        int sight = fog["Mandate"].SightMm / 1000;
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, -4000, 0), At("Rake", 0, sight * 13 / 10 - 4000, 90)), Squadrons = ImmutableArray.Create(new SquadronStart("Sickle", 0)) }, fog, 1, false, true);
        b.Submit(SpaceOrder.Move(1, (5000 * M, (sight * 13 / 10 - 4000) * M)));
        while (b.Tick < 100 && b.View(0).Contacts.IsEmpty) b.Step();
        b.DrainEvents();
        Assert.Equal("nocontact", b.WhyNot(SpaceOrder.Towards(2, 99)));
        Assert.Null(b.Preview(SpaceOrder.Towards(2, 1)));
        b.Submit(SpaceOrder.Towards(2, b.View(0).Contacts.Single().Number));
        while (b.Tick < 600 && b.View(0).Ship(1) == null) b.Step();
        Assert.NotNull(b.View(0).Ship(1));
        Assert.DoesNotContain(b.DrainEvents(), e => e is OrderRefused);
    }

    /// <summary>Bombers wait for a shield in flight, beside their ship. On the deck: <see cref="SpaceDeckTests"/>. rule: m7-space-battle §14.7, §14.17 (the switch at 100)</summary>
    private static readonly SpaceData AllOut = With(p => p with { Fog = false, BombersStartPercent = 100 });

    /// <summary>A Mandate with this wing 6 km from a Barricade whose shield holds; its ships keep still.</summary>
    private static SB Siege(int seed, params string[] wing)
    {
        var b = Fight(AllOut, (ulong)seed, new[] { At("Mandate", 0, -4000, 0), At("Barricade", 0, 4000, seed * 47 % 360) }, wing.Select(c => new SquadronStart(c, 0)).ToArray());
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        return b;
    }

    // m7-space-battle T166: squadrons sent at a ship whose shield holds wait beside their own big ship, and say so. When it is down they go in, all within a few seconds, and drop.
    // When it is back above half before their run they turn back; the same order once more sends them in, shield or not
    [Fact]
    public void AStrikeWaitsForTheShield()
    {
        var wing = new[] { "Thresher", "Thresher", "Thresher", "Winnower", "Winnower", "Sickle" };
        for (int k = 1; k <= 4; k++)
        {
            var b = Siege(k, wing); int[] ids = b.Fighters.Select(f => f.Id).ToArray();
            long Near() => b.Fighters.Where(f => f.Out).Min(f => SpaceMath.Length(f.Motion.Xmm - b.Ships[1].Motion.Xmm, f.Motion.Ymm - b.Ships[1].Motion.Ymm));
            b.Submit(ids, SpaceOrder.Attack(-1, 1));
            long nearest = long.MaxValue;
            Steps(b, 500, () => { Shield(b, 1, true)(); if (b.Fighters.Any(f => f.Out)) nearest = Math.Min(nearest, Near()); });
            Assert.True(nearest > 4000 * M, $"start {k}: {nearest / M} m from the Barricade while its shield holds");
            Assert.All(b.View(0).Fighters, f => Assert.True(f is { Waits: true, GoesIn: false, Order.Kind: SpaceOrderKind.Attack }, $"start {k}: {f}"));

            // a moment without a shield, and it is back: they turn round on the way
            Steps(b, 40, Shield(b, 1, false));
            Assert.DoesNotContain(b.View(0).Fighters, f => f.Waits);
            Steps(b, 10, Shield(b, 1, true));
            Assert.All(b.View(0).Fighters, f => Assert.True(f.Waits, $"start {k}: {f}"));
            Assert.All(b.Fighters, f => Assert.False(f.Gone));

            var ins = new Dictionary<int, int>();
            var all = Steps(b, 400, () => { Shield(b, 1, false)(); foreach (var f in b.Fighters) if (f.Squadron!.Run == Run.In) ins.TryAdd(f.Id, b.Tick); });
            Assert.Equal(wing.Length, ins.Count);
            Assert.InRange(ins.Values.Max() - ins.Values.Min(), 0, 100);
            Assert.Contains(all, e => e is TurnFired { Gun: GunKind.Torpedo });

            var now = Siege(k, wing);
            now.Submit(ids, SpaceOrder.Attack(-1, 1));
            Steps(now, 200, Shield(now, 1, true));
            now.Submit(ids, SpaceOrder.Attack(-1, 1));
            Steps(now, 1, Shield(now, 1, true));
            Assert.All(now.View(0).Fighters, f => Assert.True(f is { Waits: false, GoesIn: true }, $"start {k}: {f}"));
            bool ran = false;
            Steps(now, 300, () => { Shield(now, 1, true)(); ran |= now.Fighters.Any(f => f.Squadron!.Run == Run.In); });
            Assert.True(ran, $"start {k}: told twice, and nobody goes in");
        }
    }

    // m7-space-battle T492: bombers wait beside a Mandate for the shield of a Rake to fall, and a Wasp comes at the Mandate, which has lost its own: they leave for the other side in time, so far
    // out that its CIWS does not reach them, and nearly all their craft are left when the shield falls
    [Fact]
    public void WhoWaitsIsNotShotDown()
    {
        var left = new List<long>();
        foreach (int from in new[] { 0, 60, 120, 180, 240, 300 })
        {
            long x = SpaceMath.Scale(7000, SpaceMath.Sin(SpaceMath.Wrap(from * (long)Deg))), y = SpaceMath.Scale(7000, SpaceMath.Cos(SpaceMath.Wrap(from * (long)Deg)));
            var b = Fight((ulong)from + 1, new[] { At("Mandate", 0, 0, 0), At("Rake", 0, 6500, 180), At("Wasp", x == 0 && y > 0 ? 1500 : x, y, from + 180) }, Out("Thresher", 800, 0, 0), Out("Thresher", -800, 0, 0));
            b.Submit(b.Fighters.Select(f => f.Id).ToArray(), SpaceOrder.Attack(-1, 1));
            b.Submit(SpaceOrder.Stop(0)); b.Submit(SpaceOrder.Stop(1)); b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Attack(2, 0));
            long full = b.Fighters.Sum(f => f.Hull); int came = 0;
            Steps(b, 700, () => { Shield(b, 0, false)(); Shield(b, 1, true)(); b.Ships[0].Hull = b.Ships[0].Class.HullMilli; b.Ships[2].Hull = b.Ships[2].Class.HullMilli; if (Apart(b.Ships[0], b.Ships[2]) < 2000 * M) came++; });
            Assert.True(came > 100, $"from {from}: the Wasp does not come near");
            left.Add(b.Fighters.Sum(f => f.Hull) * 100 / full);
        }
        Assert.True(left.All(l => l >= 90), $"left of 100: {string.Join(", ", left)}");
        static long Apart(SpaceShip a, SpaceShip c) => SpaceMath.Length(a.Motion.Xmm - c.Motion.Xmm, a.Motion.Ymm - c.Motion.Ymm);
    }

    // m7-space-battle T279: two bombers come at a Mandate 5 km beside the Tender whose dogfighters nobody has told anything: they go for the bombers, and are back round the Tender when those are gone. Told to
    // guard the Tender they stay with it; so they do when the Mandate is 9 km away, and when the switch is off
    [Theory]
    [InlineData(5000, false, 6000, true)]
    [InlineData(5000, true, 6000, false)]
    [InlineData(9000, false, 6000, false)]
    [InlineData(5000, false, 0, false)]
    public void DogfightersHelpTheShipBeside(int away, bool told, int reach, bool help)
    {
        foreach (ulong seed in new ulong[] { 1, 2, 3, 4 })
        {
            var b = Fight(With(p => p with { Fog = false, HelpReachM = reach }), seed, new[] { At("Tender", -4500, -2000, 0), At("Mandate", away - 4500, -2000, 0), At("Hauler", 0, 6000, 0) },
                new("Gleaner", 0), new("Gleaner", 0), Out("Ox", away - 4000, 1500, 180), Out("Ox", away - 5000, 1500, 180));
            for (int s = 0; s < 3; s++) { b.Submit(SpaceOrder.Behave(s, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Stop(s)); }
            int[] mine = b.Fighters.Where(f => f.Side == 0).Select(f => f.Id).ToArray(), theirs = b.Fighters.Where(f => f.Side == 1).Select(f => f.Id).ToArray();
            b.Submit(SpaceOrder.Launch(0)); if (told) b.Submit(mine, SpaceOrder.Escort(-1, 0, 0)); b.Submit(theirs, SpaceOrder.Attack(-1, 1));
            bool went = false; int near = 0;
            Steps(b, 600, () =>
            {
                Shield(b, 1, false)(); b.Ships[1].Hull = b.Ships[1].Class.HullMilli; went |= b.Fighters.Any(f => f.Side == 0 && f.Squadron!.Prey >= 0);
                if (b.Fighters.Any(f => f.Side == 0 && !f.Gone && b.Fighters.Any(x => x.Side == 1 && !x.Gone && SpaceMath.Length(f.Motion.Xmm - x.Motion.Xmm, f.Motion.Ymm - x.Motion.Ymm) < 1000 * M))) near++;
            });
            Assert.True(went == help, $"start {seed}: they {(went ? "go" : "do not go")} for the bombers"); Assert.True(!help || near > 50, $"start {seed}: only {near} ticks near them");
            if (!help) continue;
            foreach (int x in theirs) b.Submit(SpaceOrder.Recall(x)); for (int k = 0; k < 900 && b.Fighters.Any(f => f.Side == 0 && !f.Gone && f.Squadron!.Prey >= 0); k++) b.Step();
            Steps(b, 200); Assert.All(b.Fighters.Where(f => f.Side == 0 && !f.Gone && f.Squadron!.Prey < 0), f => Assert.True(SpaceMath.Length(f.Motion.Xmm - b.Ships[0].Motion.Xmm, f.Motion.Ymm - b.Ships[0].Motion.Ymm) < 2500 * M, $"start {seed}: not back at the Tender"));
        }
    }

    // m7-space-battle T167: a bomber without torpedoes flies home for new ones and comes again to the same target by itself; one below half of its hull goes home and stays
    [Fact]
    public void ABomberComesAgainAndAHurtOneGoesHome()
    {
        var b = Siege(1, "Thresher", "Thresher");
        b.Submit(new[] { 2, 3 }, SpaceOrder.Attack(-1, 1));
        int drops = 0, docked = 0;
        Steps(b, 1500, () =>
        {
            Shield(b, 1, false)(); b.Ships[1].Hull = b.Ships[1].Class.HullMilli;
            foreach (var f in b.Fighters) { f.Hull = f.Class.HullMilli; if (f.Squadron!.State == FighterState.Rearming) docked |= 1 << f.Id; }
        }).OfType<TurnFired>().Where(e => e.Gun == GunKind.Torpedo).ToList().ForEach(e => drops += e.Shots.Length);
        Assert.Equal(12, docked);
        Assert.True(drops > 2 * 8, $"{drops} torpedoes: nobody came again");
        Assert.All(b.Fighters, f => Assert.Equal(1, (f.Squadron!.Then ?? f.Order)?.Target));

        var hurt = Siege(1, "Winnower", "Thresher");
        hurt.Submit(new[] { 2, 3 }, SpaceOrder.Attack(-1, 1));
        Steps(hurt, 200, Shield(hurt, 1, true));
        foreach (var f in hurt.Fighters) f.Hull = f.Class.HullMilli * 45 / 100;
        var told = Steps(hurt, 20, Shield(hurt, 1, true)).OfType<OrderTaken>().Where(e => e.OwnWill).ToList();
        Assert.Equal(new[] { (2, SpaceOrderKind.Recall), (3, SpaceOrderKind.Recall) }, told.Select(e => (e.Order.Ship, e.Order.Kind)).OrderBy(e => e.Ship));
        Steps(hurt, 600, Shield(hurt, 1, true));
        Assert.All(hurt.Fighters, f => Assert.True(f.Squadron!.Home && !f.Squadron.Leaves));
    }

    // m7-space-battle T443, QA-213: the last ship of a side is gone and its bombers fly on. That side does not win because the enemy has no ship to
    // hurt any more: it wins only when the last enemy ship is gone, else it has lost, NoFightTicks after its last torpedo at the latest. Its last
    // torpedoes still strike: three bombers sink a lone Barge though all three are empty by then
    [Theory]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    public void SquadronsAloneMakeNobodyHelpless(int enemies, bool attack)
    {
        var data = With(p => p with { Fog = false, HelplessTicks = SpaceData.Default.Params.HelplessTicks });
        int won = 0, lost = 0;
        for (ulong n = 1; n <= 12; n++)
        {
            var ships = Enumerable.Range(0, enemies).Select(i => At("Barge", -1500 + 1500 * i, 3500, (int)n * 30)).Prepend(At("Writ", 0, -3500, 0)).ToImmutableArray();
            var b = SB.Create(Open with { Ships = ships, Squadrons = [Out("Thresher", -300, -2500, 0), Out("Thresher", 0, -2500, 0), Out("Thresher", 300, -2500, 0)] }, data, n, false, true);
            if (attack) b.Submit(b.Fighters.Select(f => f.Id).ToArray(), SpaceOrder.Attack(-1, 1));
            void Bare() { for (int i = 1; i <= enemies; i++) if (!b.Ships[i].Gone) Shield(b, i, false)(); }
            Bare(); Steps(b, 20, Bare);
            b.Ships[0].HullLost = b.Ships[0].Hull;
            int last = b.Tick;
            var all = Steps(b, 6000, () => { Bare(); last = Math.Max(last, b.Fighters.Max(f => f.Squadron!.DroppedAt)); });
            var end = Assert.Single(all.OfType<BattleEnded>());
            Assert.DoesNotContain(all, e => e is SideHelpless { On: true });
            Assert.Equal((b.Ships.Skip(1).All(s => s.Gone) ? 0 : 1, SpaceEndReason.Destroyed), (end.Winner, end.Reason));
            Assert.InRange(end.Tick, last, last + data.Params.NoFightTicks + 1);
            if (end.Winner == 0) won++; else lost++;
        }
        Assert.True(attack && enemies == 1 ? won > 0 : lost > 0, $"{won} won, {lost} lost");
    }

    // m7-space-battle T133, T145: a battle of two wings with the simple heads on both sides, over the rocks and in the fog: nobody orders what is refused, strikes happen, and it comes out
    // the same when it is fought again from its record
    [Fact]
    public void TwoWingsFightAndTheRecordFightsItAgain()
    {
        int strikes = 0;
        for (ulong n = 1; n <= 4; n++)
        {
            var b = SB.Create(Scene("wings").Start(n, SpaceData.Default), SpaceData.Default, n, false, true);
            var heads = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            while (b.Result == null)
            {
                b.Step();
                foreach (var e in b.DrainEvents())
                {
                    if (e is TurnFired { Gun: GunKind.Torpedo }) strikes++;
                    Assert.False(e is OrderRefused r && r.Order.Ship >= b.Ships.Count, $"start {n}: {e}");
                }
                for (int s = 0; s < 2; s++) foreach (var o in heads[s].Think(b.View(s))) b.Submit(o);
            }
            var again = SpaceRecord.Of(b.Record.Lines(), "wings").Again(Path.Combine(TestData.RepoRoot, "data", "design"), SpaceData.Default);
            while (again.Result == null && again.Tick < b.Tick) again.Step();
            Assert.Equal((b.Tick, b.StateHash()), (again.Tick, again.StateHash()));
        }
        Assert.True(strikes > 0, "nobody dropped a torpedo in four battles");
    }
}
