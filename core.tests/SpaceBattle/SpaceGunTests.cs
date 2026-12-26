using System.Reflection;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using Praedra.Core.TacticalBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;
using TB = Praedra.Core.TacticalBattle.TacticalBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Guns, shells and damage. rule: m7-space-battle §11, §12</summary>
public class SpaceGunTests
{
    private const int Hand = 0, Foe = 1;

    /// <summary>The Mandate and a Rake that lies 2.2 km ahead of it with its side to it: all bow guns and all guns of the Rake's side reach.</summary>
    private static SB Pair(SpaceData data, ulong seed = 1) => Fight(data, seed, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 2200, 90));

    private static List<TurnFired> Turns(IEnumerable<SpaceEvent> all, int ship, GunKind gun, GunArc arc) => all.OfType<TurnFired>().Where(f => f.Ship == ship && f.Gun == gun && f.Arc == arc).ToList();

    // m7-space-battle T27, for every class that can be in a battle (74-every-ship A3)
    [Fact]
    public void TurretsAndTurnsFitTheGunData()
    {
        var guns = CsvTable.Load(Path.Combine(TestData.RepoRoot, "data", "design", "weapons.csv"));
        foreach (string name in SpaceData.Default.Names)
        {
            var c = SpaceData.Default[name];
            if (c.Fighter != null) continue; // a squadron fires with everything it has at what lies ahead (T121 to T133)
            int batteries = 0;
            for (int r = 0; r < guns.RowCount; r++)
            {
                if (guns.Get(r, "name") != name || SpaceGuns.Gun(guns.Get(r, "weapon")) is not GunKind gun) continue;
                var arc = guns.Get(r, "arc") switch { "fore" => GunArc.Bow, "aft" => GunArc.Stern, "port" => GunArc.Port, _ => GunArc.Starboard };
                Assert.Equal(guns.GetInt(r, "guns"), c.Batteries.Single(b => b.Gun == gun && b.Arc == arc).Shells);
                batteries++;
            }
            Assert.Equal(batteries, c.Batteries.Length);
            Assert.Equal(Enumerable.Range(0, c.Turrets.Length), c.Batteries.SelectMany(b => b.Mounts).Distinct().Order());
        }
    }

    // m7-space-battle T28: turn k comes at start + k x reload / turns, for ten reloads
    [Fact]
    public void TurnsComeEvenly()
    {
        var b = Pair(Harmless);
        var all = Nailed(b, 2100);
        foreach (var battery in b.Ships[Hand].Class.Batteries.Where(x => x.Arc == GunArc.Bow))
        {
            var ticks = Turns(all, Hand, battery.Gun, GunArc.Bow).Select(f => f.Tick).ToArray();
            int n = battery.Turns.Length;
            Assert.True(ticks.Length > 2050 * n / battery.ReloadTicks, $"{battery.Gun}: {ticks.Length} turns");
            for (int k = 0; k < ticks.Length; k++) Assert.Equal(ticks[0] + k * battery.ReloadTicks / n, ticks[k]);
        }
    }

    // m7-space-battle T29: the same shells rolling and by volley in 200 seconds, and on a hull the same damage
    [Fact]
    public void BothRhythmsDoTheSame()
    {
        var volley = With(p => p with { Fog = false, VolleyFire = true });
        long[] shells = new long[2], damage = new long[2];
        for (int kind = 0; kind < 2; kind++)
            Parallel.For(1, 101, seed =>
            {
                var b = Pair(kind == 0 ? Clear : volley, (ulong)seed);
                // nobody weakens: hulls full, no system broken, the Rake's shield down
                var all = Nailed(b, 2060, () => { foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; s.Shield = s.Id == Foe ? 0 : s.Class.ShieldMilli; Array.Clear(s.Systems); s.Struck = -1; } });
                var fired = all.OfType<TurnFired>().Where(f => f.Ship == Hand).ToList();
                var counted = fired.Where(f => f.Tick < fired[0].Tick + 2000).ToDictionary(f => f.N);
                Interlocked.Add(ref shells[kind], counted.Values.Sum(f => f.Shots.Length));
                Interlocked.Add(ref damage[kind], all.OfType<TurnLanded>().Where(l => counted.ContainsKey(l.N)).Sum(l => l.Hull));
            });
        Assert.Equal(shells[0], shells[1]);
        Assert.InRange(damage[1] * 1000 / damage[0], 980, 1020);
    }

    // m7-space-battle T30: no turn is saved up while nobody is in reach
    [Fact]
    public void ASilentBatteryStartsWithOneTurn()
    {
        var b = Pair(Harmless);
        Put(b.Ships[Foe], 0, 6500);
        Assert.Empty(Nailed(b, 600).OfType<TurnFired>());
        Put(b.Ships[Foe], 0, 2200);
        var heavy = b.Ships[Hand].Class.Batteries.Single(x => x.Arc == GunArc.Bow && x.Gun == GunKind.Heavy);
        var ticks = Turns(Nailed(b, 300), Hand, GunKind.Heavy, GunArc.Bow).Select(f => f.Tick).ToArray();
        Assert.Equal(600 + 1 + Harmless.Params.AimTicks, ticks[0]);
        Assert.True(ticks[1] - ticks[0] >= heavy.ReloadTicks / heavy.Turns.Length, $"{ticks[0]} {ticks[1]}");
    }

    // m7-space-battle T31
    [Fact]
    public void ATurretAimsBeforeItFires()
    {
        foreach (var o in Whole)
        {
            var on = new Dictionary<(int, string), TurretAims>();
            var busy = new Dictionary<(int, string), TurnFired>();
            foreach (var e in o.All)
            {
                if (e is TurretAims a) on[(a.Ship, a.Mount)] = a;
                if (e is not TurnFired f) continue;
                var aim = on[(f.Ship, f.Mount)];
                Assert.Equal(f.Target, aim.Target);
                Assert.True(f.Tick - aim.Tick >= (f.Gun == GunKind.Ciws ? 5 : 15), $"{f.Mount} fires {f.Tick - aim.Tick} ticks after it began to swing");
                if (busy.TryGetValue((f.Ship, f.Mount), out var last) && last.Tick == f.Tick) Assert.Equal(last.Arc, f.Arc);
                busy[(f.Ship, f.Mount)] = f;
            }
        }
    }

    // m7-space-battle T32: with weapon hits fewer shells, still evenly spread
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void WeaponHitsTakeTurnsAway(int hits)
    {
        var b = Pair(Harmless);
        b.Ships[Hand].Systems[(int)SpaceSystem.Weapons] = hits;
        var all = Nailed(b, 1000);
        foreach (var battery in b.Ships[Hand].Class.Batteries.Where(x => x.Arc == GunArc.Bow))
        {
            var turns = Turns(all, Hand, battery.Gun, GunArc.Bow);
            int left = battery.Shells * (4 - hits) / 4;
            if (left == 0) { Assert.Empty(turns); continue; }
            Assert.Equal(left, turns.Where(f => f.Tick < turns[0].Tick + battery.ReloadTicks).Sum(f => f.Shots.Length));
            var gaps = turns.Zip(turns.Skip(1), (x, y) => y.Tick - x.Tick).ToArray();
            if (gaps.Length > 0) Assert.True(gaps.Max() - gaps.Min() <= 1, string.Join(" ", gaps));
        }
    }

    // m7-space-battle T33: the four sides meet at 45 and 135 degrees; exactly there the stronger side fires
    [Fact]
    public void SidesMeetAtFortyFiveDegrees()
    {
        var b = Pair(Harmless);
        b.Step();
        GunArc? With(int off) => b.FireLines(Hand, 0, 0, SpaceMath.Wrap(-off * (long)Deg)).Single().With; // the Rake is so many degrees to starboard
        Assert.Equal(GunArc.Bow, With(44)); Assert.Equal(GunArc.Starboard, With(46)); Assert.Equal(GunArc.Starboard, With(134)); Assert.Equal(GunArc.Stern, With(136));
        Assert.Equal(GunArc.Bow, With(-44)); Assert.Equal(GunArc.Port, With(-46));
        long One(GunArc a) => SpaceDamage.PerSecond(Harmless, b.Ships[Hand].Fighting, a, b.Ships[Foe].Fighting);
        Assert.Equal(One(GunArc.Bow) >= One(GunArc.Starboard) ? GunArc.Bow : GunArc.Starboard, With(45));
        Assert.Equal(One(GunArc.Bow) >= One(GunArc.Port) ? GunArc.Bow : GunArc.Port, With(-45));
    }

    // m7-space-battle T34: CIWS fires where it does something: at a bare thin hull, else at the shield of a ship without armour, not at a ship with armour; an ordered target comes first
    [Fact]
    public void CiwsFiresWhereItDoesSomething()
    {
        var b = Fight(Harmless, 1, Open, At("Writ", 0, 0, 0), At("Rake", -300, 1400, 90), At("Wasp", 900, 1200, 90));
        b.Submit(SpaceOrder.Attack(0, 1));
        b.SetEngineHits(0, 4); // it does not turn away while the test holds it in its place
        b.Ships[2].Shield = 0;
        var all = Nailed(b, 40, () => b.Ships[2].Shield = 0).OfType<TurnFired>().Where(f => f.Ship == 0).ToList();
        Assert.NotEmpty(all);
        Assert.All(all, f => Assert.Equal(2, f.Target));
        all = Nailed(b, 60, () => { b.Ships[1].Shield = 0; b.Ships[2].Shield = b.Ships[2].Class.ShieldMilli; }).OfType<TurnFired>().Where(f => f.Ship == 0 && f.Tick > 50).ToList();
        Assert.NotEmpty(all);
        Assert.All(all, f => Assert.Equal(2, f.Target)); // the Rake has armour, the shield of the Wasp has none behind it
        foreach (int ordered in new[] { 1, 2 }) // of two shields it can wear down the ordered one; the guns of a side that does not bear on it take the other, and stay with it
        {
            b = Fight(Harmless, 1, Open, At("Writ", 0, 0, 0), At("Wasp", -500, 1000, 90), At("Wasp", 700, 1200, 90));
            b.Submit(SpaceOrder.Attack(0, ordered));
            all = Nailed(b, 60).OfType<TurnFired>().Where(f => f.Ship == 0).ToList();
            Assert.True(all.Count > 20 && all.Count(f => f.Target == ordered) * 2 > all.Count, $"{all.Count(f => f.Target == ordered)} of {all.Count} at {ordered}");
            Assert.All(all.GroupBy(f => f.Arc), arc => Assert.Single(arc.Select(f => f.Target).Distinct()));
        }
    }

    // m7-space-battle T35: rocks block a shot, gas and ships do not
    [Fact]
    public void NoShellFliesThroughARock()
    {
        foreach (var o in Whole)
        {
            var rocks = o.B.Scene.RockCircles;
            foreach (var f in o.All.OfType<TurnFired>())
                foreach (var shot in f.Shots.Where(q => q.Hit))
                {
                    var p = Sight.OnHull(o.B.Ships[f.Target].Class, o.Moments[f.Tick].Where[f.Target], shot.Along);
                    Assert.InRange(shot.Along, -500, 500); // rule: m7-space-battle §12.3, T36
                    Assert.True(Routes.Clear(f.FromX, f.FromY, p.X, p.Y, rocks), $"turn {f.N} in tick {f.Tick}");
                }
        }
    }

    // m7-space-battle T35: the Mandate slides out from behind the medium rock, and the foremost of its port turrets fires first
    [Fact]
    public void TheTurretThatIsOutFiresFirst()
    {
        var rock = Open with { Rocks = System.Collections.Immutable.ImmutableArray.Create(new SpaceShape(0, "medium", System.Collections.Immutable.ImmutableArray.Create(new Circle(0, 1500 * M, 500 * M)))) };
        var b = Fight(Harmless, 1, rock, At("Mandate", -100, 0, 90), At("Rake", 0, 2900, 0));
        var heavy = b.Ships[Hand].Class.Batteries.Single(x => x.Arc == GunArc.Port && x.Gun == GunKind.Heavy);
        TurnFired? first = null;
        for (int x = -100; x < 1600 && first == null; x += 4)
        {
            Put(b.Ships[Hand], x, 0);
            first = Turns(Nailed(b, 1), Hand, GunKind.Heavy, GunArc.Port).FirstOrDefault();
        }
        var c = b.Ships[Hand].Class;
        Assert.NotNull(first);
        Assert.Equal(heavy.Mounts.Max(m => c.Turrets[m].AlongMm), c.Turrets.Single(t => t.Id == first!.Mount).AlongMm);

        // gas and a ship in between change nothing
        var gas = Open with { Gas = rock.Rocks };
        foreach (var scene in new[] { Open, gas })
        {
            var with = Turns(Nailed(Fight(Harmless, 1, scene, At("Mandate", 0, 0, 0), At("Rake", 0, 2800, 90), At("Writ", 0, 1300, 0)), 100), Hand, GunKind.Heavy, GunArc.Bow);
            var without = Turns(Nailed(Fight(Harmless, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 2800, 90)), 100), Hand, GunKind.Heavy, GunArc.Bow);
            Assert.NotEmpty(with);
            Assert.Equal(without.Select(f => f.Tick), with.Select(f => f.Tick));
        }
    }

    // m7-space-battle T36, T37
    [Fact]
    public void HitsAndMissesAreAsInTheGunData()
    {
        var rng = new GameRng(7);
        foreach (var gun in Enum.GetValues<GunKind>())
            foreach (var size in Enum.GetValues<SizeClass>())
            {
                var w = SpaceData.Default.Weapon(gun);
                int hits = 0;
                for (int k = 0; k < 20_000; k++) if (rng.NextUInt() < w.Threshold(size)) hits++;
                Assert.InRange(hits / 20.0 - w.HitMilli[(int)size], -10, 10); // thousandths
            }
        foreach (var shot in Whole.SelectMany(o => o.All).OfType<TurnFired>().SelectMany(f => f.Shots)) if (!shot.Hit) Assert.InRange(Math.Abs(shot.MissM), 50, 150);
    }

    // m7-space-battle T38
    [Fact]
    public void AHeavyShellIsThreeSecondsUnderWay()
    {
        var b = Fight(Clear, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 3500, 90));
        var c = b.Ships[Hand].Class;
        // so that the first turret stands 3.3 km from the Rake's middle
        var turret = c.Turrets[c.Batteries.Single(x => x.Arc == GunArc.Bow && x.Gun == GunKind.Heavy).Mounts[0]];
        b.Ships[Foe].M.Y = (3_300_000L + turret.AlongMm) * 1000; b.Ships[Foe].M.X = turret.AcrossMm * 1000L;
        TurnFired? first = null;
        TurnLanded? down = null;
        for (int k = 0; k < 400 && (down == null || down.Hits == 0); k++)
        {
            var all = Nailed(b, 1);
            if (down == null && (first == null || down != null)) first = all.OfType<TurnFired>().FirstOrDefault(f => f.Ship == Hand) ?? first;
            down = all.OfType<TurnLanded>().FirstOrDefault(l => l.Target == Foe) ?? down;
            if (down == null) Assert.Equal(b.Ships[Foe].Class.ShieldMilli, b.Ships[Foe].Shield);
        }
        Assert.InRange(first!.Land - first.Tick, 30, 31);
        Assert.True(b.Ships[Foe].Shield < b.Ships[Foe].Class.ShieldMilli);
    }

    // m7-space-battle T39: what changes while the shells are in the air
    [Theory]
    [InlineData("target dies", ShellEnd.Gone)] [InlineData("rock", ShellEnd.Rock)] [InlineData("shooter dies", ShellEnd.Shield)]
    [InlineData("out of reach", ShellEnd.Shield)] [InlineData("turns", ShellEnd.Shield)]
    public void ShellsInTheAirCount(string what, ShellEnd end)
    {
        for (ulong seed = 1; ; seed++) // the first turn whose shells all hit
        {
            Assert.True(seed < 200);
            var scene = Open with { Rocks = System.Collections.Immutable.ImmutableArray.Create(new SpaceShape(0, "small", System.Collections.Immutable.ImmutableArray.Create(new Circle(3000 * M, 1100 * M, 300 * M)))) };
            var b = Fight(Clear, seed, scene, At("Mandate", 0, 0, 0), At("Rake", 0, 2900, 90), At("Wasp", -6000, 0, 0), At("Writ", 6000, 0, 0));
            var first = Nailed(b, 16).OfType<TurnFired>().First(f => f.Ship == 0);
            if (first.Shots.Any(q => !q.Hit)) continue;
            SpaceShip by = b.Ships[0], t = b.Ships[1];
            Assert.Equal((GunKind.Heavy, 1), (first.Gun, first.Target));
            switch (what)
            {
                case "target dies": t.HullLost = t.Hull; break;
                case "shooter dies": by.HullLost = by.Hull; break;
                case "rock": Put(t, 5900, 2100); break; // the line now runs through the small rock
                case "out of reach": Put(t, -4000, 5000); break;
                case "turns": t.M.H = 0; break;
            }
            var down = Nailed(b, first.Land - first.Tick).OfType<TurnLanded>().Single(l => l.N == first.N);
            Assert.Equal(end, down.End);
            Assert.Equal(end == ShellEnd.Shield ? first.Shots.Length : 0, down.Hits);
            Assert.Equal(end == ShellEnd.Shield, down.Shield > 0);
            if (end == ShellEnd.Rock) Assert.Equal(0, down.Rock);
            return;
        }
    }

    // m7-space-battle T40: the copied arithmetic against the older battle's own step, 10,000 random salvos
    [Fact]
    public void DamageIsTheOlderBattles()
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        SideSetup Side_(params string[] ships) => new(new[] { new FleetSetup(ships.Select(s => new ShipSetup(s)).ToList(), 40) }, Commander.None);
        var old = TB.Create(new TacticalSetup { Collective = Side_("Rake", "Wasp"), Hand = Side_("Mandate", "Writ"), Diameter = 30, BattleSeed = 1, FieldSeed = 1 });
        var units = ((System.Collections.IEnumerable)typeof(TB).GetField("_u", any)!.GetValue(old)!).Cast<object>().ToArray();
        Type u = typeof(TB).GetNestedType("U", any)!, rec = typeof(TB).GetNestedType("Rec", any)!;
        var step = typeof(TB).GetMethod("ApplyDamage", any)!;
        FieldInfo F(string n) => u.GetField(n)!;
        string Name(object x) => ((TClass)F("C").GetValue(x)!).Name;
        var kinds = new[] { (GunKind.Heavy, WeaponKind.HeavyCannon), (GunKind.Pulse, WeaponKind.IonCannon), (GunKind.Ciws, WeaponKind.LaserCannon) };
        var rng = new GameRng(40);
        int broke = 0, bounced = 0;
        for (int k = 0; k < 10_000; k++)
        {
            var v = units[rng.NextInt(0, units.Length - 1)];
            var c = SpaceData.Default[Name(v)];
            long hull = c.HullMilli, shield = rng.NextInt(0, 3) == 0 ? 0 : rng.NextInt(1, (int)c.ShieldMilli);
            foreach (var x in units) { F("End").SetValue(x, UnitEnd.OnField); F("Hull").SetValue(x, SpaceData.Default[Name(x)].HullMilli); }
            F("Shield").SetValue(v, shield);
            var list = (System.Collections.IList)F("Recs").GetValue(v)!;
            int percent = rng.NextInt(1, 200), off = 0;
            long mine = shield, lost = 0;
            for (int n = rng.NextInt(1, 4); n > 0; n--)
            {
                var (gun, was) = kinds[rng.NextInt(0, 2)];
                long damage = rng.NextInt(1, 30_000);
                var r = Activator.CreateInstance(rec)!;
                rec.GetField("A")!.SetValue(r, units.First(x => x != v)); rec.GetField("W")!.SetValue(r, was); rec.GetField("Dmg")!.SetValue(r, damage); rec.GetField("Pct")!.SetValue(r, (long)percent);
                list.Add(r);
                var weapon = SpaceData.Default.Weapon(gun);
                var (sh, hu, bounce) = SpaceDamage.Strike(weapon with { VsThin = weapon.VsHull, VsThinShield = 0 }, damage, percent, c, mine); // it knew no armour
                if (sh > 0 && hu > 0) broke++;
                mine -= sh; lost += hu; if (bounce) off++;
            }
            var by = units.First(x => x != v);
            int before = (int)F("Deflected").GetValue(by)!;
            step.Invoke(old, new object[] { k });
            Assert.Equal(mine, (long)F("Shield").GetValue(v)!);
            Assert.Equal(hull - lost, (long)F("Hull").GetValue(v)!);
            Assert.Equal(off, (int)F("Deflected").GetValue(by)! - before);
            bounced += off;
        }
        Assert.True(broke > 100 && bounced > 100, $"{broke} {bounced}");
    }

    // m7-space-battle T41: CIWS bounces off the shield of a ship with armour. That of a ship without it wears down, a share of what the same hit does to its hull; the guns of a squadron do not
    [Fact]
    public void CiwsWearsDownAThinShieldOnly()
    {
        var p = SpaceData.Default.Params;
        SpaceWeapon ciws = SpaceData.Default.Weapon(GunKind.Ciws), cannon = SpaceData.Default.Weapon(GunKind.Cannon);
        SpaceClass wasp = SpaceData.Default["Wasp"], mandate = SpaceData.Default["Mandate"];
        Assert.Equal((0L, 0L, true), SpaceDamage.Strike(ciws, 1_000_000, 100, mandate, 1));
        Assert.Equal((0L, 0L, true), SpaceDamage.Strike(cannon, 1_000_000, 100, wasp, 1));
        long hull = SpaceDamage.Strike(ciws, 1_000_000, 100, wasp, 0).Hull;
        Assert.Equal((hull * p.CiwsShieldPercent / 100, 0L, false), SpaceDamage.Strike(ciws, 1_000_000, 100, wasp, 1_000_000_000));
        Assert.InRange(p.CiwsShieldPercent, 1, 50);
    }

    // m7-space-battle T491: two small ships that shoot at each other: the shield of the Dodger falls after 60 to 85 s, and the fight is decided within three minutes
    [Fact]
    public void SmallAgainstSmallIsAFight()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), "shallows"), SpaceFleet.Of("Writ"), SpaceFleet.Of("Dodger"), 1, seed, SpaceData.Default), SpaceData.Default, seed, events: true);
            var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            int first = -1, down = -1;
            while (b.Result == null && b.Tick < 6000)
            {
                b.Step();
                if (first < 0 && b.DrainEvents().OfType<TurnFired>().Any()) first = b.Tick;
                if (down < 0 && b.Ships[1].Shield == 0) down = b.Tick;
                for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
            }
            Assert.InRange(down - first, 600, 850);
            Assert.True(b.Ships[1].Gone && b.Tick - first < 1800, $"seed {seed}: over after {(b.Tick - first) / 10} s");
        }
    }

    // m7-space-battle T520: what guns do is turned down (order 149), what a torpedo does is not; whoever reckons with it knows both; and where nothing hurts anybody no torpedo does either
    [Fact]
    public void ATorpedoKeepsItsPunch()
    {
        foreach (var gun in new[] { GunKind.Heavy, GunKind.Pulse, GunKind.Ciws, GunKind.Cannon }) Assert.Equal(60, SpaceDamage.Percent(SpaceData.Default.Params, gun));
        Assert.Equal(100, SpaceDamage.Percent(SpaceData.Default.Params, GunKind.Torpedo));
        Assert.Equal(100, SpaceDamage.Percent(SpaceData.Default.Params, GunKind.Cannon, true)); // squadron against squadron
        Assert.Equal((600L, 1_000L), (SpaceDamage.Dialled(SpaceData.Default, 1_000), SpaceDamage.Dialled(SpaceData.Default, 1_000, GunKind.Torpedo)));
        Assert.Equal(0, SpaceDamage.Percent(Harmless.Params, GunKind.Torpedo));
    }

    // m7-space-battle T42, T43: nothing comes back within the pause; one roll for every 16% of the hull, whatever the rhythm
    [Fact]
    public void ShieldsWaitAndRollsAreCounted()
    {
        int back = 0;
        foreach (var o in Whole)
        {
            int pause = o.B.Data.Params.VolleyFire ? o.B.Data.Params.ShieldPauseVolleyTicks : o.B.Data.Params.ShieldPauseTicks, n = o.B.Ships.Count;
            var hit = o.All.OfType<TurnLanded>().Where(l => l.Hits > 0).ToLookup(l => l.Tick);
            var last = Enumerable.Repeat(int.MinValue / 2, n).ToArray();
            for (int t = 1; t < o.Moments.Count; t++)
            {
                foreach (var l in hit[t]) last[l.Target] = t;
                for (int i = 0; i < n; i++)
                {
                    if (o.Moments[t].Shield[i] > o.Moments[t - 1].Shield[i]) { back++; Assert.True(t - last[i] >= pause, $"ship {i}, tick {t}"); }
                    if (!o.Moments[t].Gone[i])
                    {
                        var c = o.B.Ships[i].Class;
                        Assert.Equal((c.HullMilli - o.Moments[t].Hull[i]) % (c.HullMilli * 16 / 100), o.Moments[t].SinceRoll[i]);
                    }
                }
            }
        }
        Assert.True(back > 0);
    }

    // m7-space-battle T42: a Mandate's bow heavy guns break a Rake's shield by volley sooner than rolling, but by less than one reload
    [Fact]
    public void AShieldBreaksInBothRhythms()
    {
        double Mean(bool volley)
        {
            var data = With(p => p with { Fog = false, VolleyFire = volley, DamagePercent = 100 });
            return Enumerable.Range(1, 40).Average(seed =>
            {
                var b = Fight(data, (ulong)seed, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 3000, 90)); // too far for the pulse guns
                b.Submit(SpaceOrder.Behave(Foe, SpaceBehaviour.Passive));
                return Nailed(b, 6000).OfType<ShieldChanged>().First(e => e.Ship == Foe && !e.Up).Tick;
            });
        }
        double rolling = Mean(false), volleys = Mean(true);
        Assert.True(rolling - volleys is >= 0 and < 200, $"rolling {rolling}, volleys {volleys}"); // the first volley comes at once: sooner, but by less than a reload
    }

    // m7-space-battle T44: nobody dies before every shell of the tick has landed
    [Fact]
    public void TwoShipsCanKillEachOther()
    {
        var data = With(p => p with { Fog = false, HullWeakensFirePercent = 0 }); // else a ship with no hull left fires blanks
        for (ulong seed = 1; seed < 200; seed++)
        {
            var b = Fight(data, seed, Open, At("Writ", 0, 0, 0), At("Wasp", 0, 1100 + (int)(seed % 10) * 40, 180)); // from each distance the shells need another time
            foreach (var s in b.Ships) { s.Hull = 1; s.Shield = 0; s.LastHit = 0; }
            var all = Nailed(b, 200, () => { foreach (var s in b.Ships) { s.Shield = 0; s.LastHit = b.Tick; } });
            var end = b.Result!;
            var last = all.OfType<TurnFired>().Where(f => f.Land == end.Tick).ToList();
            var struck = all.OfType<TurnLanded>().Where(l => l.Tick == end.Tick && l.Hits > 0).Select(l => l.Target).Distinct().ToList();
            Assert.Equal(struck.Count == 2 ? -1 : struck[0] == 0 ? 1 : 0, end.Winner);
            if (struck.Count < 2) continue;
            Assert.Equal(new[] { 0, 1 }, last.Select(f => f.Ship).Distinct().Order());
            Assert.Equal(SpaceEndReason.Destroyed, end.Reason);
            return;
        }
        Assert.Fail("never in the same tick");
    }

    // m7-space-battle T61: when one of two ships with equal reach is in reach, so is the other
    [Fact]
    public void ReachIsFair()
    {
        var rng = new GameRng(61);
        for (int k = 0; k < 2000; k++)
        {
            SpaceClass a = SpaceData.Default[Four[rng.NextInt(0, 3)]], c = SpaceData.Default[Four[rng.NextInt(0, 3)]];
            Motion Any() { var (x, y) = RandomPlace(rng, 3000); return new Motion { X = x * 1000, Y = y * 1000, H = rng.NextInt(0, 359) * Deg }; }
            Motion m = Any(), n = Any();
            Assert.Equal(SB.Gap(a, m, c, n), SB.Gap(c, n, a, m));
        }
    }

    // m7-space-battle T68: the lines of fire that the order view asks for are the ones the guns use
    [Fact]
    public void FireLinesAreTheFight()
    {
        int checkedTurns = 0;
        foreach (var o in Whole)
            foreach (var (f, line) in o.Lines) { Assert.Equal(f.Arc, line.With); checkedTurns++; }
        Assert.True(checkedTurns > 1000);

        // behind the medium rock nobody can fire at anybody, and asking changes nothing
        var b = Fight(Harmless, 1, First, At("Mandate", 0, -5000, 0), At("Rake", 3900, 400, 180));
        b.Step();
        ulong before = b.StateHash();
        var hidden = b.FireLines(Hand, 3900 * M, -3200 * M, 0).Single();
        var open = b.FireLines(Hand, 1500 * M, -1500 * M, 45 * Deg).Single();
        Assert.Equal((null, null), (hidden.With, hidden.BackWith));
        Assert.Equal((GunArc.Bow, true), (open.With, open.Hurts));
        Assert.NotNull(open.BackWith);
        Assert.Equal(before, b.StateHash());
    }

    // m7-space-battle T68: an enemy that went out of sight counts where it was last seen, as if nothing had happened to it since; one that was never seen where it
    // came out of the Deep
    [Fact]
    public void FireLinesToWhereItWasLastSeen()
    {
        var b = Fight(With(p => p with { DamagePercent = 0 }), 1, Open, At("Mandate", 0, -5000, 0), At("Rake", 0, -3500, 90), At("Rake", 0, 7000, 90));
        b.Step();
        FireLine Line(int enemy) => b.FireLines(Hand, 500 * M, -5000 * M, 0).Single(l => l.Enemy == enemy);
        var seen = Line(1);
        Assert.False(seen.LastSeen);
        Assert.True(Line(2).LastSeen);
        Assert.NotNull(b.FireLines(Hand, 0, 5500 * M, 0).Single(l => l.Enemy == 2).With);
        // both are somewhere else: a mark in a place that the ship can look into would go
        b.Ships[0].M = new Motion { X = 0, Y = -7400 * M * 1000 };
        b.Ships[1].M = new Motion { X = 7000 * M * 1000, Y = 0, H = 90 * Deg };
        for (int t = 0; t < 120 && b.View(0).Ship(1) != null; t++) b.Step(); // it fired: it stays in sight for ten seconds
        Assert.Null(b.View(0).Ship(1));
        Assert.Equal(seen with { LastSeen = true }, Line(1));
    }
}
