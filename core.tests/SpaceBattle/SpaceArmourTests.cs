using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Armour (sheet §12.10) and what the small ships do about it: flight behind the stern (§10.10), the guard there (§8), the simple enemy (§18.3).</summary>
public class SpaceArmourTests
{
    private const int Hand = 0, Foe = 1;

    /// <summary>A Mandate whose bow points north and a Wasp 1.9 km from it, so many degrees round it from its bow, with its flank to it.</summary>
    private static SB Beside(int degrees, ulong seed = 1, SpaceData? data = null)
    {
        int at = degrees * Deg;
        return Fight(data ?? Full, seed, Open, At("Mandate", 0, 0, 0), At("Wasp", SpaceMath.Scale(1900, SpaceMath.Sin(at)), SpaceMath.Scale(1900, SpaceMath.Cos(at)), degrees + 90));
    }

    /// <summary>The Wasp fires so many turns, and nothing ever happens to it; the Mandate has no shield.</summary>
    private static List<TurnLanded> Turns(SB b, int atLeast, int ticks = 0)
    {
        var all = new List<TurnLanded>();
        for (int k = 0; k < ticks || k < 10_000 && all.Count < atLeast; k++)
            all.AddRange(Nailed(b, 1, () => { b.Ships[Hand].Shield = 0; Mend(b.Ships[Foe]); }).OfType<TurnLanded>().Where(l => l.Target == Hand));
        Assert.True(all.Count >= atLeast);
        return all;
    }

    private static readonly SpaceData DrawnFull = With(p => p with { Fog = false, DamagePercent = 100, RealShells = false });
    private static void Mend(SpaceShip s, bool shield = true) { s.Hull = s.Class.HullMilli; s.Shield = shield ? s.Class.ShieldMilli : 0; Array.Clear(s.Systems); s.Struck = -1; }

    // m7-space-battle T102: a hundred turns of CIWS at a Mandate without a shield, from the bow, from both sides and from 46 degrees off its stern: they glance off
    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(-90)]
    [InlineData(134)]
    [InlineData(-134)]
    public void CiwsGlancesOffArmour(int degrees)
    {
        var b = Beside(degrees);
        b.Ships[Hand].Shield = 0;
        var all = Turns(b, 100);
        var m = b.Ships[Hand];
        Assert.Equal(m.Class.HullMilli, m.Hull);
        Assert.All(m.Systems, hits => Assert.Equal(0, hits));
        Assert.All(all, l => Assert.True(l is { Hull: 0, Shield: 0, End: ShellEnd.Armour or ShellEnd.Missed }, l.ToString()));
        Assert.True(all.Count(l => l.End == ShellEnd.Armour) > 80);
    }

    // m7-space-battle T103: from 44 degrees off its stern they go into the engines: one engine hit for every 100 points, and nothing for the hull
    [Theory]
    [InlineData(136)]
    [InlineData(180)]
    [InlineData(-136)]
    public void FromBehindItBreaksTheEngines(int degrees)
    {
        var b = Beside(degrees);
        b.Ships[Hand].Shield = 0;
        var m = b.Ships[Hand];
        var ciws = b.Ships[Foe].Class.Batteries.First(x => x.Gun == GunKind.Ciws);
        long one = SpaceDamage.Worth(b.Data.Weapon(ciws.Gun), ciws.ShotMilli, m.Class, false, true), points = 0;
        while (points < 400_000)
        {
            int felt = (int)(points / 100_000); // a hit counts from the next tick on
            foreach (var l in Turns(b, 0, 1))
            {
                Assert.True(l is { Hull: 0, Shield: 0, End: ShellEnd.Engines or ShellEnd.Missed }, l.ToString());
                points += l.Hits * one;
            }
            Assert.Equal(felt, m.EngineHits);
        }
        Turns(b, 0, 1);
        Assert.Equal(m.Class.HullMilli, m.Hull);
        Assert.True(m.EnginesOut);
        Assert.All(Turns(b, 20), l => Assert.True(l.End is ShellEnd.Armour or ShellEnd.Missed, l.ToString())); // nothing left to break
    }

    /// <summary>An Edict whose bow points north and a Rake 2 km from its middle, so many degrees round it from its bow, that points at it. The Rake never comes to harm.</summary>
    private static (List<TurnFired> Fired, List<TurnLanded> Landed, SB Battle) AtAnEdict(int degrees, int turns, bool shield, SpaceData? data = null, int hullPercent = 100)
    {
        int at = degrees * Deg;
        var b = Fight(data ?? Full, 1, Open, At("Edict", 0, 0, 0), At("Rake", SpaceMath.Scale(2000, SpaceMath.Sin(at)), SpaceMath.Scale(2000, SpaceMath.Cos(at)), degrees + 180));
        var (fired, landed) = (new List<TurnFired>(), new List<TurnLanded>());
        void Whole() { Mend(b.Ships[Hand], shield); Mend(b.Ships[Foe]); b.Ships[Foe].Hull = b.Ships[Foe].Class.HullMilli * hullPercent / 100; }
        Whole();
        for (int k = 0; k < 6_000 && landed.Count < turns; k++)
            foreach (var e in Nailed(b, 1, Whole))
            {
                if (e is TurnFired { Target: Hand, Gun: GunKind.Heavy } f) fired.Add(f);
                else if (e is TurnLanded { Target: Hand } l && fired.Any(x => x.N == l.N)) landed.Add(l);
            }
        Assert.True(landed.Count >= turns, $"{landed.Count} turns");
        return (fired, landed, b);
    }

    // m7-space-battle T419: heavy shells at an Edict without a shield. As many of 100 as `glance_percent` says are marked when they are fired, and the marked ones do nothing when they land. From behind every one bites. With `RealShells` off; on: T596
    [Theory]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(134, true)]
    [InlineData(136, false)]
    [InlineData(180, false)]
    public void SomeShellsGlanceOffAnEdict(int degrees, bool plates)
    {
        var (fired, landed, b) = AtAnEdict(degrees, 120, false, DrawnFull);
        var heavy = b.Ships[Foe].Class.Batteries.First(x => x.Gun == GunKind.Heavy);
        long one = SpaceDamage.Worth(b.Data.Weapon(heavy.Gun), heavy.ShotMilli, b.Ships[Hand].Class, false, true);
        int hits = 0, marked = 0;
        foreach (var l in landed)
        {
            var shots = fired.Single(f => f.N == l.N).Shots;
            int marks = shots.Count(q => q.Hit && q.Glances), off = plates ? marks : 0;
            Assert.DoesNotContain(shots, q => q.Glances && !q.Hit);
            Assert.Equal((shots.Count(q => q.Hit), off, (l.Hits - off) * one), (l.Hits, l.Glanced, l.Hull));
            Assert.Equal(l.Hits == 0 ? ShellEnd.Missed : off == l.Hits ? ShellEnd.Armour : ShellEnd.Hull, l.End);
            hits += l.Hits; marked += marks;
        }
        Assert.InRange(marked * 1000 / hits, b.Ships[Hand].Class.GlancePercent * 10 - 30, b.Ships[Hand].Class.GlancePercent * 10 + 30);
    }

    // m7-space-battle T420: its shield knows nothing of it, and no other class has such plates; CIWS and torpedoes are never marked
    [Fact]
    public void OnlyTheBareHullOfAnEdictHasPlates()
    {
        var (fired, landed, b) = AtAnEdict(90, 60, true, DrawnFull);
        Assert.Contains(fired, f => f.Shots.Any(q => q.Glances));
        Assert.All(landed, l => Assert.True(l is { Glanced: 0, Hull: 0 }, l.ToString()));
        Assert.Equal(["Edict"], b.Data.Names.Where(n => b.Data[n].GlancePercent > 0));
        var edict = b.Data["Edict"];
        foreach (var gun in Enum.GetValues<GunKind>()) Assert.Equal(gun is GunKind.Heavy or GunKind.Pulse, SpaceDamage.CanGlance(b.Data.Weapon(gun), edict));
    }

    // m7-space-battle T421: whoever reckons what a gun does to it takes the share of its plates off, but not from behind and not at a shield
    [Fact]
    public void TheReckoningKnowsThePlates()
    {
        var edict = Clear["Edict"];
        foreach (var gun in new[] { GunKind.Heavy, GunKind.Pulse })
        {
            var w = Clear.Weapon(gun);
            long bare = SpaceDamage.Worth(w, 10_000, edict, false, true);
            Assert.Equal((bare * (100 - edict.GlancePercent) / 100, bare), (SpaceDamage.Worth(w, 10_000, edict, false), SpaceDamage.Strike(w, 10_000, 100, edict, 0).Hull));
        }
        var torpedo = Clear.Weapon(GunKind.Torpedo);
        Assert.Equal(SpaceDamage.Worth(torpedo, 10_000, edict, false, true), SpaceDamage.Worth(torpedo, 10_000, edict, false));
    }

    // m7-space-battle T422: with `HullWeakensFirePercent` 0 a ship with a tenth of its hull hits as hard as a whole one, at 100 its fire goes down with it, and the computer admiral's table says the same
    [Fact]
    public void WhatAHurtShipStillFires()
    {
        SpaceData strong = With(p => p with { Fog = false, HullWeakensFirePercent = 0 }), weak = With(p => p with { Fog = false, HullWeakensFirePercent = 100, LeastFirePercent = 0 }), least = With(p => p with { Fog = false, HullWeakensFirePercent = 100, LeastFirePercent = 33 });
        long Each(int hull) { var (_, landed, _) = AtAnEdict(180, 20, false, strong, hull); return landed.Sum(l => l.Hull) / landed.Sum(l => l.Hits); }
        Assert.Equal(Each(100), Each(10));
        long Reckoned(SpaceData data, int hull)
        {
            var b = Fight(data, 1, Open, At("Rake", 0, 0, 0), At("Mandate", 0, 2000, 180));
            b.Ships[0].Hull = b.Ships[0].Class.HullMilli * hull / 100;
            b.Ships[1].Shield = 0;
            b.Step();
            var p = new Picture(Foe); p.Look(b.View(Foe));
            var table = new SandTable(data, b.Scene);
            table.Set(p.Own, p.Foes, _ => true);
            table.Play([new Job(Errand.Hold)], 10);
            return b.Ships[1].Hull - table.After[1].Hull;
        }
        Assert.Equal(Reckoned(strong, 100), Reckoned(strong, 50));
        Assert.InRange(Reckoned(weak, 50) * 100 / Reckoned(weak, 100), 45, 55);
        // T603: never weaker than with a third of its hull, in the battle and on the table; above that the floor changes nothing
        Assert.Equal(330, SpaceDamage.Fire(least.Params, 30));
        Assert.Equal(500, SpaceDamage.Fire(least.Params, 500));
        Assert.Equal(Reckoned(least, 10), Reckoned(least, 33));
        Assert.True(Reckoned(weak, 10) * 2 < Reckoned(least, 10));
        Assert.Equal(Reckoned(weak, 50), Reckoned(least, 50));
    }

    // m7-space-battle T606: on the sand table a ship counts what it does in a fight, not its price: the last of a Bond (10 to build, 8 in a fight) shot away is 8 lost and not 10
    [Fact]
    public void ThePriceOfAShipIsNotWhatItCountsInAFight()
    {
        var data = With(p => p with { Fog = false });
        var bond = data["Bond"];
        Assert.NotEqual(bond.Cost, bond.Worth);
        var b = Fight(data, 1, Open, At("Bond", 0, 2000, 180), At("Rake", 0, 0, 0)); // the Bond has no gun: the Rake loses nothing
        b.Ships[Hand].Hull = bond.HullMilli / 10; b.Ships[Hand].Shield = 0;
        b.Step();
        var seen = new Picture(Foe); seen.Look(b.View(Foe));
        var table = new SandTable(data, b.Scene);
        table.Set(seen.Own, seen.Foes, _ => true);
        long lost = table.Play([new Job(Errand.Hold)], 10);
        Assert.True(table.After[1].Gone);
        Assert.Equal(bond.Worth * (300L + 550 / 10), lost); // of 1,000 are 300 for being there and 550 for the hull, of which a tenth was left
    }

    // m7-space-battle T104: on a thin hull CIWS does all its damage: one flank of a Writ, 1.2 km from a Wasp without a shield
    [Fact]
    public void CiwsShredsThinHulls()
    {
        var takes = new int[40];
        Parallel.For(0, takes.Length, k =>
        {
            var b = Fight(Full, (ulong)k + 1, Open, At("Writ", 0, 0, 0), At("Wasp", 1200, 0, 0));
            b.Ships[Foe].Shield = 0; b.Ships[Foe].LastHit = 0; // it has just been shot down: the first shells are a second on their way
            int first = -1;
            for (int t = 0; t < 1200 && !b.Ships[Foe].Gone; t++)
                if (Nailed(b, 1, () => Mend(b.Ships[Hand])).OfType<TurnFired>().Any(f => f.Ship == Hand) && first < 0) first = b.Tick;
            takes[k] = b.Ships[Foe].Gone ? b.Tick - first : 9999;
        });
        Assert.InRange(takes.Order().ElementAt(takes.Length / 2), 100, 150);
    }

    // m7-space-battle T105: rounds that do nothing are hits all the same: the shield of a Mandate at whose side a Wasp fires does not come back. Without the Wasp it is full after 25 seconds
    [Fact]
    public void ItKeepsTheShieldDown()
    {
        foreach (bool fired in new[] { true, false })
        {
            var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", fired ? 1900 : 6000, 0, 0));
            var m = b.Ships[Hand];
            m.Shield = 0; m.LastHit = 0;
            int full = -1;
            Nailed(b, 300, () => { Mend(b.Ships[Foe]); if (full < 0 && m.Shield == m.Class.ShieldMilli) full = b.Tick; });
            if (fired) Assert.Equal(0, m.Shield); else Assert.InRange(full, 200, 260);
        }
    }

    // m7-space-battle T106: whom CIWS fires at: a thin hull without a shield, then engines that are bare to it, then whatever is in reach; an order counts, unless the ordered ship is out of its power and another one is not
    [Theory]
    [InlineData(0, 0, false, "Writ")]
    [InlineData(0, 1, false, "Writ")]
    [InlineData(1, 0, false, "Mandate")]
    [InlineData(1, 1, false, "either")]
    [InlineData(0, 0, true, "Mandate")]
    [InlineData(0, 1, true, "Writ")]
    [InlineData(1, 1, true, "Mandate")]
    public void WhomItFiresAt(int writShield, int mandateShield, bool ordered, string at)
    {
        // the Wasp lies astern of the Mandate, and the Writ on the same side of it
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, -1900, 90), At("Writ", -900, -700, 0));
        void Set() { Mend(b.Ships[0], mandateShield > 0); Mend(b.Ships[1]); Mend(b.Ships[2], writShield > 0); b.SetEngineHits(1, Flight.EnginesOut); } // it lies there and fires
        Set();
        if (ordered) b.Submit(SpaceOrder.Attack(1, 0));
        var fired = Nailed(b, 300, Set).OfType<TurnFired>().Where(f => f.Ship == 1 && f.Arc == GunArc.Port).ToList();
        Assert.True(fired.Count > 20);
        Assert.All(fired, f => Assert.True(at == "either" || b.Ships[f.Target].Class.Name == at, $"tick {f.Tick}: at {b.Ships[f.Target].Class.Name}"));
    }

    // m7-space-battle T107: the help line can say why: armour stops it
    [Fact]
    public void TheFireLineSaysArmour()
    {
        FireAnswer Ask(int degrees, bool shield)
        {
            var b = Beside(degrees);
            b.Step();
            if (!shield) b.Ships[Hand].Shield = 0;
            var w = b.Ships[Foe].Motion;
            return b.FireLines(Foe, w.Xmm, w.Ymm, w.H).Single().Out;
        }
        Assert.Equal(FireAnswer.BouncesOff, Ask(90, true));
        Assert.Equal(FireAnswer.BouncesOff, Ask(180, true));
        Assert.Equal(FireAnswer.Armour, Ask(90, false));
        Assert.Equal(FireAnswer.Armour, Ask(134, false));
        Assert.Equal(FireAnswer.Hurts, Ask(136, false));
    }

    // m7-space-battle T108: a Wasp ordered onto a lone Mandate, and not waiting for its shield to fall (T157), goes to its stern at once and stays there, whatever the Mandate does. It never lies still.
    // Behind one that flies about it depends on the start by how much: 40 of them, never still for more than 10 s, and more than 5 s in 6 at most; at the stern 80% of the time over all of them, and 70% in each
    [Theory]
    [InlineData("idle", 0, 4000)]
    [InlineData("attack", 3000, 0)]
    [InlineData("move", 0, -4000)]
    public void ItStaysBehindTheStern(string doing, int x, int y)
    {
        int starts = doing == "move" ? 40 : 1, over = 0, astern = 0, ticks = 0;
        for (int i = 0; i < starts; i++)
        {
            var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, 0, 0), At("Wasp", x + 60 * (i % 5), y + 60 * (i / 5), 180));
            b.Step();
            b.Submit(SpaceOrder.Attack(Foe, Hand));
            if (doing == "attack") b.Submit(SpaceOrder.Attack(Hand, Foe));
            if (doing == "move") b.Submit(SpaceOrder.Move(Hand, (0, 3500 * M), (3500 * M, 0), (0, -3500 * M), (-3500 * M, 0)));
            int all = 0, behind = 0, still = 0, longest = 0;
            for (int t = 0; t < 3000; t++)
            {
                b.Step();
                var (w, m) = (b.Ships[Foe], b.Ships[Hand]);
                bool there = SB.Behind(m.M, w.M) && SB.Gap(w.Class, w.M, m.Class, m.M) < w.Class.LongReachMm;
                if (all > 0 || there) { all++; if (there) behind++; }
                else Assert.True(t < 900, "it has not arrived after 90 seconds");
                still = w.M.Speed * 50 < w.Class.TopSpeed ? still + 1 : 0;
                if (t > 100) longest = Math.Max(longest, still);
            }
            Assert.True(behind * 100 >= all * (starts > 1 ? 70 : 80), $"start {i}: behind the stern {behind * 100 / all}% of the time");
            astern += behind; ticks += all;
            Assert.True(longest <= 100, $"start {i}: still for {longest / 10.0} s");
            if (longest > 50) over++;
        }
        Assert.True(astern * 100 >= ticks * 80, $"behind the stern {astern * 100 / ticks}% of the time");
        Assert.True(over * 100 <= starts * 15, $"still for more than 5 s in {over} of {starts}");
    }

    // m7-space-battle T109: a target that is faster than the ship: it flies at it, and the order says that it only reaches it when it comes near, before it is given and after.
    // A thin one that comes into reach by itself, and one that is slower, say nothing
    [Fact]
    public void TheOrderSaysThatItIsTooSlow()
    {
        var b = Fight(Clear, 1, Open, At("Writ", 0, 0, 0), At("Rake", 0, 5000, 90), At("Mandate", -4000, 0, 0), At("Wasp", -4000, 5000, 180), At("Wasp", 4000, 0, 0));
        b.Step();
        Assert.True(b.Preview(SpaceOrder.Attack(0, 1))!.TooSlow);
        Assert.True(b.Preview(SpaceOrder.Attack(0, 3))!.TooSlow); // 6.4 km off
        Assert.False(b.Preview(SpaceOrder.Attack(0, 4))!.TooSlow); // 4 km off
        Assert.False(b.Preview(SpaceOrder.Attack(3, 2))!.TooSlow);
        b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Attack(3, 2));
        b.Step();
        Assert.True(b.View(0).Ships.Single(s => s.Id == 0).TooSlow);
        Assert.False(b.View(1).Ships.Single(s => s.Id == 3).TooSlow);
        b.SetEngineHits(1, 2); b.Step(); b.Step();
        Assert.False(b.View(0).Ships.Single(s => s.Id == 0).TooSlow); // half its engines gone, and now it is slower
    }

    // m7-space-battle T110: a wreck drifts toward the ship that is after it: that one flies out of its way and does not wait for it
    [Fact]
    public void NobodyWaitsForAWreck()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 0, -1900, 90));
        b.SetEngineHits(Hand, Flight.EnginesOut); b.Step();
        b.Ships[Hand].M.VY = -b.Ships[Hand].Class.TopSpeed / 5;
        b.Submit(SpaceOrder.Attack(Foe, Hand));
        int still = 0;
        for (int t = 0; t < 900; t++)
        {
            b.Step();
            Assert.True(Away(b.Ships[0].M, b.Ships[1].M) >= b.Data.Params.ClearSpaceM * M, $"tick {b.Tick}: too near");
            Assert.True(b.Ships[Hand].M.Speed > 0, $"tick {b.Tick}: they ran into each other");
            still = b.Ships[Foe].M.Speed * 50 < b.Ships[Foe].Class.TopSpeed ? still + 1 : 0;
            Assert.True(still <= 50, $"tick {b.Tick}: it lies still");
        }
    }

    // m7-space-battle T111: with an enemy small ship in sight the escort guards the stern of its friend. Behind a Mandate that lies there the Wasp hardly ever gets then, behind one that turns its nose on it one time in five at most, and without the guard it
    // stays there (T108). When the Mandate flies off, both are behind it, the Writ more than half of the time. All of it over 20 starts: one alone says nothing (0 to 93% of the time)
    [Theory]
    [InlineData("idle", 75, 10)]
    [InlineData("attack", 75, 20)]
    [InlineData("move", 50, 100)]
    public void TheEscortGuardsTheStern(string doing, int writAtLeast, int waspAtMost)
    {
        int all = 0, writ = 0, wasp = 0;
        for (int i = 0; i < 20; i++)
        {
            var b = Fight(Harmless, 1, Open, At("Mandate", 0, 0, 0), At("Wasp", 2500 + 60 * (i % 5), 4000 + 60 * (i / 5), 180), At("Writ", 0, 1500, 0));
            b.Step();
            b.Submit(SpaceOrder.Attack(1, 0)); b.Submit(SpaceOrder.Escort(2, 0, 180 * Deg));
            if (doing == "attack") b.Submit(SpaceOrder.Attack(0, 1));
            if (doing == "move") b.Submit(SpaceOrder.Move(0, (0, 3500 * M), (3500 * M, 0), (0, -3500 * M), (-3500 * M, 0)));
            for (int t = 0; t < 2400; t++)
            {
                b.Step();
                if (t < 400) continue; // on their way there
                all++;
                if (SB.Behind(b.Ships[0].M, b.Ships[2].M)) writ++;
                if (SB.Behind(b.Ships[0].M, b.Ships[1].M)) wasp++;
            }
        }
        Assert.True(writ * 100 >= all * writAtLeast && wasp * 100 <= all * waspAtMost, $"the Writ is behind the Mandate {writ * 100 / all}% of the time, the Wasp {wasp * 100 / all}%");
    }

    // m7-space-battle T747: the same as T111 over 300 other starts. Twenty of these fights swing by ten in a hundred with every change of the flying, three hundred by two
    [Theory, Trait("Category", "Play")]
    [InlineData("idle", 75, 10)]
    [InlineData("attack", 75, 20)]
    [InlineData("move", 50, 100)]
    public void TheEscortGuardsTheSternOverManyStarts(string doing, int writAtLeast, int waspAtMost)
    {
        int all = 0, writ = 0, wasp = 0;
        Parallel.For(0, 300, i =>
        {
            var b = Fight(Harmless, (ulong)i + 2, Open, At("Mandate", 0, 0, 0), At("Wasp", -3000 + i * 617 % 6000, 3800 + i * 271 % 900, 180), At("Writ", 0, 1500, 0));
            b.Step();
            b.Submit(SpaceOrder.Attack(1, 0)); b.Submit(SpaceOrder.Escort(2, 0, 180 * Deg));
            if (doing == "attack") b.Submit(SpaceOrder.Attack(0, 1));
            if (doing == "move") b.Submit(SpaceOrder.Move(0, (0, 3500 * M), (3500 * M, 0), (0, -3500 * M), (-3500 * M, 0)));
            for (int t = 0; t < 2400; t++)
            {
                b.Step();
                if (t < 400) continue; // on their way there
                Interlocked.Increment(ref all);
                if (SB.Behind(b.Ships[0].M, b.Ships[2].M)) Interlocked.Increment(ref writ);
                if (SB.Behind(b.Ships[0].M, b.Ships[1].M)) Interlocked.Increment(ref wasp);
            }
        });
        Assert.True(writ * 100 >= all * writAtLeast && wasp * 100 <= all * waspAtMost, $"the Writ is behind the Mandate {writ * 100 / all}% of the time, the Wasp {wasp * 100 / all}%");
    }

    // m7-space-battle T112: the Wasp of the simple enemy stays with the Rake while the shields are up. Then a thin hull comes first, then the engines of the Mandate; when they are gone it goes on until a better prey turns up
    [Fact]
    public void TheSimpleEnemyPicksWhatItCanBreak()
    {
        SpaceOrder? Asks(bool mandate, bool writ, int engines = 0, int? now = null)
        {
            // the Mandate is the nearer one
            var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Writ", 1500, 0, 0), At("Rake", 0, 5500, 90), At("Wasp", -500, 3000, 180));
            if (now is { } target) b.Submit(SpaceOrder.Attack(3, target));
            b.SetEngineHits(0, engines); b.Step();
            b.Ships[0].Shield = mandate ? b.Ships[0].Class.ShieldMilli : 0; b.Ships[1].Shield = writ ? b.Ships[1].Class.ShieldMilli : 0;
            while (b.Tick % 10 != 0) { b.Step(); b.Ships[0].Shield = mandate ? b.Ships[0].Class.ShieldMilli : 0; b.Ships[1].Shield = writ ? b.Ships[1].Class.ShieldMilli : 0; }
            return new SimpleEnemy(1).Think(b.View(1)).SingleOrDefault(o => o.Ship == 3);
        }
        Assert.Equal((SpaceOrderKind.Escort, 2), (Asks(true, true)!.Kind, Asks(true, true)!.Target));
        Assert.Equal((SpaceOrderKind.Attack, 0), (Asks(false, true)!.Kind, Asks(false, true)!.Target));
        Assert.Equal((SpaceOrderKind.Attack, 1), (Asks(false, false)!.Kind, Asks(false, false)!.Target));
        Assert.Equal((SpaceOrderKind.Attack, 1), (Asks(false, false, now: 0)!.Kind, Asks(false, false, now: 0)!.Target));
        Assert.Null(Asks(false, false, now: 1));
        Assert.Null(Asks(false, true, engines: Flight.EnginesOut, now: 0));
    }

    // m7-space-battle T144: rounds that hit are told as a hit, also when they are too weak to take anything: `Hull` on a thin ship, `Armour` on an armoured one, never `Missed`
    [Theory]
    [InlineData("Wasp", ShellEnd.Hull)]
    [InlineData("Rake", ShellEnd.Armour)]
    public void AWeakHitIsStillAHit(string at, ShellEnd told)
    {
        var b = Fight(With(p => p with { Fog = false, CiwsThinPercent = 0 }), 1, Open, At("Writ", 0, 0, 0), At(at, 0, 1300, 0));
        b.Submit(SpaceOrder.Attack(0, 1));
        var landed = new List<TurnLanded>();
        for (int t = 0; t < 200; t++) { b.Ships[1].Shield = 0; b.Step(); landed.AddRange(b.DrainEvents().OfType<TurnLanded>().Where(e => e.Target == 1 && e.Hits > 0 && e.End != ShellEnd.Engines)); }
        Assert.True(landed.Count > 20 && landed.All(e => e.End == told && e.Hull == 0), $"{landed.Count}: {string.Join(", ", landed.Select(e => e.End).Distinct())}");
    }
}
