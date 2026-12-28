using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Shells that have left the barrel belong to nobody: they fly straight on and strike the first thing on their way. rule: m7-space-battle §12.15, §11.9 (order 162)</summary>
public class SpaceShellsTests
{
    private const int First = 0, Second = 1, Third = 2;

    /// <summary>A gunner who judges the speed right and points his turret exactly.</summary>
    private static readonly SpaceData Exact = With(p => p with { Fog = false, LeadErrorPercent = 0, AimErrorMilliDegrees = 0, PulseAimErrorMilliDegrees = 0, BarrelErrorMilliDegrees = 0 });
    private static readonly SpaceData Usual = With(p => p with { Fog = false });
    /// <summary>The same two, and a friend stops a shell without harm, as in the first version of order 169: then turrets wait for him (§11.9, §12.17).</summary>
    private static readonly SpaceData ExactStops = With(p => p with { Fog = false, LeadErrorPercent = 0, AimErrorMilliDegrees = 0, PulseAimErrorMilliDegrees = 0, BarrelErrorMilliDegrees = 0, FriendsStopShells = true }), UsualStops = With(p => p with { Fog = false, FriendsStopShells = true });

    private static (List<TurnFired> Fired, List<TurnLanded> Landed) Shells(IEnumerable<SpaceEvent> all)
    {
        var (fired, landed) = (new List<TurnFired>(), new List<TurnLanded>());
        foreach (var e in all) if (e is TurnFired { Ways.IsEmpty: false } f) fired.Add(f); else if (e is TurnLanded { Strikes.IsEmpty: false } l) landed.Add(l);
        return (fired, landed);
    }

    /// <summary>All turrets of the first ship aim at the middle of their targets.</summary>
    private static void AtItsMiddle(SB b) { for (int i = 0; i < b.Ships[First].Turrets.Length; i++) b.Ships[First].Turrets[i].Aim = 0; }

    /// <summary>Everybody whole again after each tick, so that it can be looked at for as long as it takes.</summary>
    private static List<SpaceEvent> Lasting(SB b, int ticks) => Nailed(b, ticks, () => { foreach (var s in b.Ships) if (!s.Gone) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; } });

    // m7-space-battle T590: whole battles, every heavy and every pulse shell of a ship. It never bends: where it strikes lies on the way that it began, at that time, and at the edge of the hull as that lies then;
    // none strikes twice, none flies further than half as far again as its gun reaches, and the shells of one turn are within 25 m of one another after 4 km
    [Fact]
    public void NoShellBends()
    {
        int struck = 0, others = 0, rocks = 0;
        foreach (var o in Whole)
        {
            var (fired, landed) = Shells(o.All);
            var turns = fired.ToDictionary(f => f.N);
            var ended = new HashSet<(int, int)>();
            foreach (var f in fired)
            {
                Assert.True(f.Gun is GunKind.Heavy or GunKind.Pulse && f.Ship < o.B.Ships.Count, f.ToString());
                Assert.Equal(f.Shots.Length, f.Ways.Length);
                long reach = o.B.Ships[f.Ship].Class.Batteries.First(b => b.Gun == f.Gun && b.Arc == f.Arc).ReachMm;
                foreach (var w in f.Ways)
                {
                    long way = SpaceMath.Length(w.VX / 1000, w.VY / 1000) * Math.Max(1, w.Last - f.FromTick);
                    Assert.InRange(way, 1, reach * 3 / 2 + 1000);
                }
                if (f.Gun != GunKind.Heavy) continue;
                foreach (var w in f.Ways)
                {
                    long n = 4_000_000 / SpaceMath.Length(w.VX / 1000, w.VY / 1000), dx = w.X - f.Ways[0].X + (w.VX - f.Ways[0].VX) * n / 1000, dy = w.Y - f.Ways[0].Y + (w.VY - f.Ways[0].VY) * n / 1000;
                    Assert.InRange(SpaceMath.Length(dx, dy), 0, 25_000);
                }
            }
            foreach (var l in landed)
            {
                var f = turns[l.N];
                foreach (var q in l.Strikes)
                {
                    var w = f.Ways[q.Shell];
                    Assert.True(ended.Add((l.N, q.Shell)), $"shell {q.Shell} of turn {l.N} strikes twice");
                    Assert.True(l.Tick <= w.Last, $"{l}: its way ends in tick {w.Last}");
                    long whole = f.Gun == GunKind.Pulse ? q.Part : (l.Tick - f.FromTick - 1) * 1000L + q.Part;
                    long room = f.Gun == GunKind.Pulse ? SpaceMath.Length(w.VX / 1000, w.VY / 1000) / 500 : 300; // a pulse shell does metres in a thousandth of its tick
                    Assert.InRange(SpaceMath.Length(w.X + w.VX * whole / 1_000_000 - q.X, w.Y + w.VY * whole / 1_000_000 - q.Y), 0, room + 300);
                    if (l.End == ShellEnd.Rock) { rocks++; continue; }
                    if (l.End == ShellEnd.Gone) continue; // on a hulk
                    struck++;
                    if (l.Target != f.Target) others++;
                }
                Assert.Equal(l.End is ShellEnd.Rock or ShellEnd.Gone or ShellEnd.Own ? 0 : l.Strikes.Length, l.Hits);
            }
        }
        Assert.True(struck > 500 && others > 5 && rocks > 5, $"{struck} on hulls, {others} of them on somebody else, {rocks} on rocks");
    }

    // m7-space-battle T591: one turret, one aim. An Edict and a Barricade lie side by side, and nothing is misjudged: every turn of a turret strikes the same spot of the hull, on the middle six tenths, and
    // the turrets do not all pick the same one
    [Fact]
    public void ATurretKeepsItsAim()
    {
        var b = Fight(Exact, 3, Open, At("Edict", 0, 0, 0), At("Barricade", 2400, 0, 0));
        var (fired, landed) = Shells(Lasting(b, 900));
        var spots = new Dictionary<string, HashSet<int>>();
        foreach (var f in fired.Where(f => f.Ship == First && f.Gun == GunKind.Heavy && f.Tick < 850))
        {
            var l = Assert.Single(landed, l => l.N == f.N);
            Assert.Equal((f.Target, f.Ways.Length), (l.Target, l.Hits));
            (spots.TryGetValue(f.Mount, out var at) ? at : spots[f.Mount] = new()).Add((int)l.Strikes.Average(q => q.Along));
        }
        Assert.True(spots.Count >= 4, $"{spots.Count} turrets");
        Assert.All(spots, s => Assert.True(s.Value.Max() - s.Value.Min() <= 1 && Math.Abs(s.Value.First()) <= 330, $"{s.Key}: {string.Join(", ", s.Value)}")); // 30: a shell that comes in at a slant
        Assert.True(spots.Values.Select(s => s.First()).Distinct().Count() >= spots.Count / 2, string.Join("; ", spots.Select(s => $"{s.Key} {s.Value.First()}")));
    }

    // m7-space-battle T592: the first thing on its way stops it, whoever that is. A Shiv lies between the Mandate and the Barricade that the shells are meant for: it takes all of them. A Writ of the Mandate's own side
    // that is put there when they are under way stops them as well with `FriendsStopShells` on, and nothing happens to it (T616); off, they fly through it (T617)
    [Theory]
    [InlineData("Shiv")]
    [InlineData("Writ")]
    public void WhoeverIsInTheWayIsStruck(string between)
    {
        var b = Fight(ExactStops, 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90), At(between, 6000, 0, 90));
        b.Submit(SpaceOrder.Attack(First, Second));
        List<TurnFired> fired = new(); List<TurnLanded> landed = new();
        var at = b.Ships.Select(s => s.M).ToArray();
        for (int k = 0; k < 900 && landed.Count < 6; k++)
        {
            b.Step();
            foreach (var s in b.Ships) s.M = at[s.Id];
            var (f, l) = Shells(b.DrainEvents());
            fired.AddRange(f.Where(x => x.Ship == First && x.Target == Second && x.Gun == GunKind.Heavy)); landed.AddRange(l.Where(x => fired.Any(y => y.N == x.N)));
            foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
            AtItsMiddle(b);
            // it comes in when shells are in the air, and is gone again before the next turn
            Put(b.Ships[Third], fired.Count > 0 && b.Tick - fired[^1].Tick is >= 1 and < 20 ? 0 : 6000, 1800); at[Third] = b.Ships[Third].M;
        }
        Assert.True(landed.Count >= 6, $"{landed.Count} turns");
        bool own = b.Ships[Third].Side == b.Ships[First].Side;
        Assert.Equal(between == "Writ", own);
        Assert.All(landed, l => Assert.Equal((Third, !own, own), (l.Target, l.Hits > 0, l.End == ShellEnd.Own)));
        int hits = landed.Sum(l => own ? l.Strikes.Length : l.Hits);
        Assert.True(own ? b.Ships[First].Tally is { Strays: 0 } t && t.OwnHits >= hits : b.Ships[First].Tally is { OwnHits: 0 } u && u.Strays >= hits, $"{hits} hits, told as {b.Ships[First].Tally.OwnHits} on its own and {b.Ships[First].Tally.Strays} strays");
    }

    // m7-space-battle T616 (§12.17, order 169, `FriendsStopShells` on): shells of a Mandate meet a Writ of its own side. They end there, nobody behind it is struck, and nothing happens to the
    // Writ: no shield, no hull, no system, no end to the coming back of its shield, no order of its own; the event says "Own", with no hit and no harm in it
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFriendStopsShellsAndIsNotHurt(bool shield)
    {
        var b = Fight(ExactStops, 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90), At("Writ", 6000, 0, 90));
        b.Submit(SpaceOrder.Attack(First, Second));
        b.Ships[Second].Systems[(int)SpaceSystem.Weapons] = 4; // nobody else fires at the Writ
        var writ = b.Ships[Third]; writ.Shield = shield ? writ.Class.ShieldMilli / 2 : 0;
        var (at, start, hull) = (b.Ships.Select(s => s.M).ToArray(), writ.Shield, writ.Hull);
        List<TurnFired> fired = new(); List<TurnLanded> stopped = new(); var on = new HashSet<(int, int)>(); // shells that struck the Barricade
        for (int k = 0; k < 900 && stopped.Count < 6; k++)
        {
            b.Step();
            foreach (var s in b.Ships) s.M = at[s.Id];
            var all = b.DrainEvents(); var (f, l) = Shells(all);
            fired.AddRange(f.Where(x => x.Ship == First && x.Gun == GunKind.Heavy)); stopped.AddRange(l.Where(x => x.Target == Third));
            Assert.DoesNotContain(all, e => e is ShieldChanged { Ship: Third, Up: false } or SystemHit { Ship: Third });
            on.UnionWith(l.Where(x => x.Target == Second).SelectMany(x => x.Strikes.Select(q => (x.N, q.Shell))));
            Assert.True(writ.Shield >= start); start = writ.Shield;
            foreach (var s in b.Ships.Take(2)) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
            AtItsMiddle(b);
            Put(writ, fired.Count > 0 && b.Tick - fired[^1].Tick is >= 1 and < 20 ? 0 : 6000, 1800); at[Third] = writ.M;
        }
        Assert.True(stopped.Count >= 6, $"{stopped.Count} turns");
        Assert.All(stopped, l => Assert.Equal((ShellEnd.Own, 0, 0L, 0L, 0, 0), (l.End, l.Hits, l.Shield, l.Hull, l.Bounced, l.Glanced)));
        Assert.Equal((hull, -1), (writ.Hull, writ.HurtBy));
        Assert.True(writ.LastHit < 0 && writ.Tally is { HullTaken: 0, ShieldTaken: 0 } && writ.Shield > 0, $"last hit {writ.LastHit}, shield {writ.Shield}");
        Assert.Equal(b.Ships[First].Tally.OwnHits, stopped.Sum(l => l.Strikes.Length));
        Assert.DoesNotContain(stopped, l => l.Strikes.Any(q => on.Contains((l.N, q.Shell))));
    }

    // m7-space-battle T617 (§12.17, order 169, Paul: "Make it go through"): a Mandate fires through a Writ that lies in its line, as often as without it, and strikes the Barricade behind it. Nothing happens to the Writ, nobody says that
    // a friend is in the way, and no event names the Writ. When the Writ is a burning wreck it stops the shells like any other wreck
    [Fact]
    public void AShellFliesThroughAFriend()
    {
        (int Turns, int Hits, int OnWreck) Through(bool friend, bool wreck)
        {
            var ships = new List<SpaceStart> { At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90) }; if (friend) ships.Add(At("Writ", 0, 1800, 90));
            var b = Fight(Exact, 1, Open, ships.ToArray()); b.Submit(SpaceOrder.Attack(First, Second));
            var (fired, landed) = Shells(Nailed(b, wreck ? 100 : 400, () =>
            {
                if (wreck && !b.Ships[Third].Gone && b.Ships[First].Turrets.Any(t => t.FiredAt >= 0)) b.Ships[Third].HullLost = b.Ships[Third].Hull; // it dies when the first shells are on their way
                b.Ships[Second].Systems[(int)SpaceSystem.Weapons] = 4; AtItsMiddle(b); // only the Mandate fires
                foreach (var s in b.Ships) if (!s.Gone && s.HullLost == 0) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
                Assert.Equal(-1, b.View(0).Ships.Single(s => s.Id == First).FriendInTheWay);
            }));
            if (friend && !wreck) { Assert.DoesNotContain(landed, l => l.Target == Third); Assert.True(b.Ships[Third].LastHit < 0); }
            Assert.Equal((0, 0), (b.Ships[First].Tally.OwnHits, b.Ships[First].Tally.Held));
            return (fired.Count(f => f.Ship == First), landed.Where(l => l.Target == Second).Sum(l => l.Hits), b.Ships[First].Tally.OnWreck);
        }
        var (alone, through) = (Through(false, false), Through(true, false));
        Assert.True(alone.Hits > 20, $"{alone}"); Assert.Equal(alone, through);
        Assert.True(Through(true, true).OnWreck > 0);
    }

    // m7-space-battle T618 (§16.2, §12.17): shells of the Mandate strike the burning wreck of its own Writ. Its side hears of it, the other side does not: a stray of theirs on a wreck of theirs tells it nothing, whether it saw the Writ die or not
    [Fact]
    public void OnlyItsOwnSideHearsWhatStrikesAWreck()
    {
        var b = Fight(Exact, 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90), At("Writ", 0, 1800, 90)); b.Submit(SpaceOrder.Attack(First, Second));
        var at = b.Ships.Select(s => s.M).ToArray(); var heard = new int[2];
        for (int k = 0; k < 100; k++)
        {
            b.Step();
            if (!b.Ships[Third].Gone && b.Ships[First].Turrets.Any(t => t.FiredAt >= 0)) b.Ships[Third].HullLost = b.Ships[Third].Hull;
            foreach (var s in b.Ships) if (!s.Gone && s.HullLost == 0) { s.M = at[s.Id]; s.Hull = s.Class.HullMilli; }
            b.Ships[Second].Systems[(int)SpaceSystem.Weapons] = 4;
            for (int side = 0; side < 2; side++) heard[side] += b.DrainEvents(side).Count(e => e is TurnLanded { Target: Third });
        }
        Assert.True(b.Ships[First].Tally.OnWreck > 0 && heard[0] > 0, $"{b.Ships[First].Tally.OnWreck} on the wreck, {heard[0]} heard");
        Assert.Equal(0, heard[1]);
    }

    // m7-space-battle T593: a ship that lies over the shooter when it fires is not struck by it: ships pass over and under one another (§6.1)
    [Fact]
    public void WhoeverLiesOverTheShooterIsPassed()
    {
        var b = Fight(Exact, 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3000, 90), At("Writ", 3000, 0, 0));
        Put(b.Ships[Third], 0, 300);
        var (fired, landed) = Shells(Lasting(b, 400));
        Assert.Contains(fired, f => f.Ship == First);
        Assert.All(landed.Where(l => fired.Single(f => f.N == l.N).Ship == First), l => Assert.Equal(Second, l.Target));
        Assert.Equal(0, b.Ships[First].Tally.OwnHits);
    }

    // m7-space-battle T594: a Writ lies in the line of its Mandate: the Mandate holds its fire and says who stands there, and only its own side hears of it. When the Writ goes, it fires. With a second enemy
    // beside the line it takes that one instead
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATurretWaitsForAFriend(bool second)
    {
        var ships = new List<SpaceStart> { At("Mandate", 0, 0, 0), At("Rake", 0, 2800, 90), At("Writ", 0, 1300, 90) };
        if (second) ships.Add(At("Rake", 1500, 2300, 90));
        var b = Fight(UsualStops, 1, Open, ships.ToArray());
        int says = 0;
        var (fired, _) = Shells(Nailed(b, 150, () =>
        {
            foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
            if (b.Tick > 20 && b.View(0).Ships.Single(s => s.Id == First).FriendInTheWay == Third) says++;
            Assert.Equal(-1, b.View(1).Ships.Single(s => s.Id == First).FriendInTheWay);
        }));
        var mine = fired.Where(f => f.Ship == First && f.Gun == GunKind.Heavy).ToList();
        if (second) { Assert.NotEmpty(mine); Assert.All(mine, f => Assert.Equal(3, f.Target)); return; }
        Assert.Empty(mine);
        Assert.InRange(says, 100, 130);
        Put(b.Ships[Third], 3000, 1300);
        Assert.Contains(Nailed(b, 30), e => e is TurnFired { Ship: First, Gun: GunKind.Heavy, Target: Second });
        Assert.Equal(0, b.Ships[First].Tally.OwnHits);
        Nailed(b, 20);
        Assert.Equal(-1, b.View(0).Ships.Single(s => s.Id == First).FriendInTheWay);
    }

    // m7-space-battle T615: a turret does not fire at a wall. A Dodger flies behind a rock: while it is still in the open, but will be behind the rock when a shell gets there, the Mandate holds its fire at it, and no turn ends in the
    // rock. With the switch off some do. A Rake that lies beside the rock is fired at meanwhile
    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(true, true)]
    public void NoTurretFiresAtAWall(bool holds, bool second)
    {
        var data = With(p => p with { Fog = false, LeadErrorPercent = 0, AimErrorMilliDegrees = 0, PulseAimErrorMilliDegrees = 0, BarrelErrorMilliDegrees = 0, HoldsBeforeRocks = holds });
        var scene = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "great", ImmutableArray.Create(new Circle(0, 1700 * M, 300 * M)))) };
        var ships = new List<SpaceStart> { At("Mandate", 0, 0, 0), At("Dodger", -2400, 2700, 90) with { FullSpeed = true } };
        if (second) ships.Add(At("Rake", 1500, 2400, 90));
        var b = Fight(data, 1, scene, ships.ToArray());
        b.Submit(SpaceOrder.Move(Second, (6000 * M, 2700 * M)));
        var at = b.Ships.Select(s => s.M).ToArray();
        var turns = new Dictionary<int, TurnFired>(); int rock = 0, late = 0, there = 0;
        for (int k = 0; k < 300 && b.Ships[Second].M.X < 2400 * M; k++)
        {
            b.Step();
            foreach (var s in b.Ships) { if (s.Id != Second) s.M = at[s.Id]; s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; Array.Clear(s.Systems); }
            AtItsMiddle(b);
            foreach (var e in b.DrainEvents())
                if (e is TurnFired { Ship: First, Gun: GunKind.Heavy } f) { turns[f.N] = f; if (f.Target == Second) late++; else there++; }
                else if (e is TurnLanded { End: ShellEnd.Rock } l && turns.ContainsKey(l.N)) rock++;
        }
        Assert.True(second ? there > 0 : late > 0, $"{late} turns at the Dodger, {there} at the Rake");
        Assert.True(holds ? rock == 0 : rock > 0, $"{rock} turns in the rock");
    }

    // m7-space-battle T615b: a gunner who aims a little wrong does not fire at the rock beside his aim either: he aims again. A Rake lies still just past the edge of a rock as the turrets see it (they stand where they are drawn, order 217), and the turrets aim as badly as they usually do
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void NoTurretFiresAtTheWallBesideItsAim(bool holds)
    {
        var data = With(p => p with { Fog = false, BarrelErrorMilliDegrees = 0, BarrelGapM = 0, HoldsBeforeRocks = holds });
        var scene = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "great", ImmutableArray.Create(new Circle(0, 1700 * M, 300 * M)))) };
        int fired = 0, rock = 0;
        for (ulong start = 1; start <= 4; start++)
        {
            var b = Fight(data, start, scene, At("Mandate", 0, 0, 0), At("Rake", 570, 2700, 0));
            var at = b.Ships.Select(s => s.M).ToArray();
            var turns = new HashSet<int>();
            for (int k = 0; k < 600; k++)
            {
                b.Step();
                foreach (var s in b.Ships) { s.M = at[s.Id]; s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; Array.Clear(s.Systems); }
                foreach (var e in b.DrainEvents())
                    if (e is TurnFired { Ship: First, Gun: GunKind.Heavy } f) { turns.Add(f.N); fired++; }
                    else if (e is TurnLanded { End: ShellEnd.Rock } l && turns.Contains(l.N) && l.AtY < 2000 * M) rock++;
            }
        }
        Assert.True(fired >= 40, $"{fired} turns"); // it does not fall silent over it
        Assert.True(holds ? rock == 0 : rock > 0, $"{rock} of {fired} turns in the rock");
    }

    // m7-space-battle T595: a small ship that crosses the line of fire at full speed at 3 km is struck at most two thirds as often as one that lies still. Not a Writ or a
    // Mender: while a shell flies they move hardly more than their own length, and no dial helps against that
    [Theory]
    [InlineData("Wasp")]
    [InlineData("Dodger")]
    [InlineData("Mule")]
    public void WhoeverCrossesFastIsHardToHit(string name)
    {
        var c = Usual[name];
        long v = c.TopSpeed / 1000; // mm a tick
        double Share(bool crosses)
        {
            int fired = 0, hits = 0;
            Parallel.For(0, 40, k =>
            {
                long from = crosses ? -v * 25 / M : 0;
                var b = Fight(Usual, (ulong)k + 1, Open, At(c.Side == 0 ? "Shiv" : "Mandate", 0, 0, 0), At(name, from, 2700, 90) with { FullSpeed = crosses });
                if (crosses) b.Submit(SpaceOrder.Move(Second, ((from + 6000) * M, 2700 * M)));
                var (mine, his) = (b.Ships[First].M, b.Ships[Second].M);
                var turns = new HashSet<int>();
                for (int t = 0; t < 110; t++)
                {
                    b.Step();
                    b.Ships[First].M = mine; if (!crosses) b.Ships[Second].M = his;
                    foreach (var s in b.Ships) { s.Hull = s.Class.HullMilli; s.Shield = s.Class.ShieldMilli; }
                    foreach (var e in b.DrainEvents())
                        if (e is TurnFired { Ship: First, Gun: GunKind.Heavy } f && t < 60) { turns.Add(f.N); Interlocked.Add(ref fired, f.Ways.Length); }
                        else if (e is TurnLanded { Target: Second } l && turns.Contains(l.N)) Interlocked.Add(ref hits, l.Hits);
                }
            });
            Assert.True(fired >= 60, $"{fired} shells");
            return hits * 100.0 / fired;
        }
        double still = Share(false), crossing = Share(true);
        Assert.True(crossing * 3 <= still * 2, $"{crossing:F0} of 100 crossing, {still:F0} lying still");
    }

    // m7-space-battle T739 (§12.15, order 217): the gunner errs by the ship he sees. With ships, targets and both errors at 65 of 100 as many shells are reckoned to strike as with all of them at 100, for every class from ahead and from the
    // side, near and far, still and moving, within 1 of 100; and as many do strike a ship that lies still. With `ErrorByDrawnSize` off a small ship is struck clearly less often
    [Fact]
    public void HeErrsByTheShipHeSees()
    {
        var whole = With(p => p with { Fog = false, BoxPercent = 100 }); var off = With(p => p with { Fog = false, ErrorByDrawnSize = false }); Assert.Equal(65, Usual.Params.BoxPercent);
        foreach (var c in Usual.Classes.OrderBy(c => c.Name, StringComparer.Ordinal))
            foreach (var gun in new[] { GunKind.Heavy, GunKind.Pulse })
                foreach (long gap in new[] { 1_500_000L, 2_500_000L, 4_000_000L })
                    foreach (int turned in new[] { 0, 45, 90 })
                        foreach (long across in new[] { 0L, c.TopSpeed / 200 })
                        {
                            var line = new ShotLine(gap, turned * SpaceMath.Degree, across); int now = ShellOdds.Milli(Usual.Params, gun, c, line), then = ShellOdds.Milli(whole.Params, gun, whole[c.Name], line);
                            Assert.True(Math.Abs(now - then) <= 10, $"{c.Name} {gun} {gap / M} m, {turned} degrees, {across} mm/s: {now} and {then} of 1000");
                        }
        double Struck(SpaceData data, string name)
        {
            int fired = 0, hits = 0;
            for (ulong k = 1; k <= 40; k++)
            {
                var all = Lasting(Fight(data, k, Open, At("Mandate", 0, 0, 0), At(name, 0, 2700, 90)), 150); var turns = all.OfType<TurnFired>().Where(f => f is { Ship: First, Gun: GunKind.Heavy or GunKind.Pulse } && f.Tick < 110).ToDictionary(f => f.N, f => f.Ways.Length);
                fired += turns.Values.Sum(); hits += all.OfType<TurnLanded>().Where(l => l.Target == Second && turns.ContainsKey(l.N)).Sum(l => l.Hits);
            }
            Assert.True(fired > 500, $"{fired} shells"); return 100.0 * hits / fired;
        }
        double wasp = Struck(Usual, "Wasp"), wholeWasp = Struck(whole, "Wasp"), rake = Struck(Usual, "Rake"), wholeRake = Struck(whole, "Rake"), without = Struck(off, "Wasp");
        Assert.True(Math.Abs(wasp - wholeWasp) <= 8 && Math.Abs(rake - wholeRake) <= 8 && without <= wasp - 10, $"of 100 shells: Wasp {wasp:F0}, at full size {wholeWasp:F0}, without the rule {without:F0}; Rake {rake:F0}, at full size {wholeRake:F0}");
    }

    // m7-space-battle T596: what a shell does is settled where it strikes. At a bare Edict as many of 100 as `glance_percent` says do nothing, drawn for each shell when it strikes, and from behind every one bites (§12.11)
    [Theory]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(180, false)]
    public void PlatesAreDrawnWhereItStrikes(int degrees, bool plates)
    {
        int at = degrees * Deg;
        var full = With(p => p with { Fog = false, DamagePercent = 100 });
        var b = Fight(full, 1, Open, At("Edict", 0, 0, 0), At("Rake", SpaceMath.Scale(2000, SpaceMath.Sin(at)), SpaceMath.Scale(2000, SpaceMath.Cos(at)), degrees + 180));
        void Bare() { b.Ships[First].Hull = b.Ships[First].Class.HullMilli; b.Ships[First].Shield = 0; Array.Clear(b.Ships[First].Systems); b.Ships[Second].Hull = b.Ships[Second].Class.HullMilli; b.Ships[Second].Shield = b.Ships[Second].Class.ShieldMilli; }
        Bare();
        var (fired, landed) = Shells(Nailed(b, 12_000, Bare));
        var heavy = b.Ships[Second].Class.Batteries.First(x => x.Gun == GunKind.Heavy);
        long one = SpaceDamage.Worth(b.Data.Weapon(heavy.Gun), heavy.ShotMilli, b.Ships[First].Class, false, true);
        var turns = fired.Where(f => f.Ship == Second && f.Gun == GunKind.Heavy).Select(f => f.N).ToHashSet();
        int hits = 0, off = 0;
        foreach (var l in landed.Where(l => turns.Contains(l.N) && l.Target == First)) { Assert.Equal((l.Hits - l.Glanced) * one, l.Hull); hits += l.Hits; off += l.Glanced; }
        Assert.True(hits > 150, $"{hits} hits");
        int percent = b.Ships[First].Class.GlancePercent;
        if (plates) Assert.InRange(off * 1000 / hits, percent * 10 - 35, percent * 10 + 35); else Assert.Equal(0, off);
    }

    // m7-space-battle T598: nothing that happens after the shot turns a shell. The shooter dies: they strike all the same. The target dies: they strike its hulk. It has broken in two, or is somewhere else: they fly on
    // through the place where it was, and into the rock behind it. It turns: they strike it where they meet the hull as it lies then
    [Theory]
    [InlineData("nothing", ShellEnd.Shield)] [InlineData("shooter dies", ShellEnd.Shield)] [InlineData("turns", ShellEnd.Shield)] [InlineData("target dies", ShellEnd.Gone)] [InlineData("target breaks", ShellEnd.Rock)] [InlineData("elsewhere", ShellEnd.Rock)]
    public void NothingTurnsAShellInTheAir(string what, ShellEnd end)
    {
        var scene = Open with { Rocks = ImmutableArray.Create(new SpaceShape(0, "great", ImmutableArray.Create(new Circle(0, 4200 * M, 700 * M)))) };
        var b = Fight(Exact, 1, scene, At("Mandate", 0, 0, 0), At("Rake", 0, 2600, 90), At("Wasp", -6000, 0, 0), At("Writ", 6000, 0, 0));
        TurnFired? first = null;
        for (int k = 0; k < 100 && first == null; k++) first = Shells(Nailed(b, 1, () => AtItsMiddle(b))).Fired.FirstOrDefault(f => f.Ship == First && f.Gun == GunKind.Heavy);
        SpaceShip by = b.Ships[First], t = b.Ships[Second];
        Assert.Equal(Second, first!.Target);
        switch (what)
        {
            case "target dies": t.HullLost = t.Hull; break;
            case "target breaks": t.HullLost = t.Hull; Nailed(b, 1); t.HulkTill = 0; break;
            case "shooter dies": by.HullLost = by.Hull; break;
            case "elsewhere": Put(t, -4000, 2600); break;
            case "turns": t.M.H = 0; break;
        }
        var down = Assert.Single(Nailed(b, 60).OfType<TurnLanded>(), l => l.N == first.N);
        Assert.Equal((end, end == ShellEnd.Shield ? first.Ways.Length : 0, first.Ways.Length), (down.End, down.Hits, down.Strikes.Length));
        if (what == "turns") Assert.All(down.Strikes, q => Assert.Equal(-500, q.Along)); // its stern is towards the shooter now
        if (what == "nothing") Assert.All(down.Strikes, q => Assert.InRange(q.Across, 499, 500));
    }

    // m7-space-battle T600: a hulk that burns in one piece stops what flies into it, and hurts nobody; when it has broken in two the shells fly through its place to whom they were meant for. It glides as the screen draws it,
    // its way and its swing dying down (§33.5), within a metre and a tenth of a degree
    [Fact]
    public void AHulkStopsShellsUntilItBreaks()
    {
        var b = Fight(Exact, 1, Open, At("Mandate", 0, 0, 0), At("Barricade", 0, 3600, 90), At("Rake", 6000, 0, 90));
        b.Submit(SpaceOrder.Attack(First, Second));
        SpaceShip by = b.Ships[First], far = b.Ships[Second], hulk = b.Ships[Third];
        var fired = new List<TurnFired>(); var stopped = new List<TurnLanded>(); var hit = new List<TurnLanded>();
        for (int k = 0; k < 900 && hit.Count < 3; k++)
        {
            var (f, l) = Shells(Nailed(b, 1, () => { AtItsMiddle(b); far.Hull = far.Class.HullMilli; far.Shield = far.Class.ShieldMilli; }));
            fired.AddRange(f.Where(x => x.Ship == First && x.Gun == GunKind.Heavy && x.Target == Second));
            if (fired.Count == 0) continue;
            if (!hulk.Gone) { Put(hulk, 0, 1800); hulk.HullLost = hulk.Hull; continue; } // it comes into the line when the first shells are on their way, and dies there
            foreach (var x in l.Where(x => fired.Any(y => y.N == x.N))) (hulk.Burns(b.Tick) ? stopped : hit).Add(x);
        }
        Assert.NotEmpty(stopped);
        Assert.All(stopped, l => Assert.Equal((Third, ShellEnd.Gone, 0, 0L, 0L), (l.Target, l.End, l.Hits, l.Shield, l.Hull)));
        Assert.Equal(3, hit.Count);
        Assert.All(hit, l => Assert.Equal((Second, true), (l.Target, l.Hits > 0)));
        Assert.True(by.Tally.OnWreck > 0 && by.Tally.Strays == 0, $"{by.Tally.OnWreck} on the hulk, {by.Tally.Strays} strays");

        var c = Fight(Exact, 1, Open, At("Mandate", -6000, 0, 0), At("Barricade", 0, 0, 0), At("Rake", 6000, 0, 0));
        var s = c.Ships[Second]; (s.M.VX, s.M.VY, s.M.W) = (3_000_000, 7_000_000, SpaceMath.Degree / 5);
         s.HullLost = s.Hull; c.Step(); var start = s.M with { X = s.M.X, Y = s.M.Y, H = s.M.H, VX = s.Hulk.VX, VY = s.Hulk.VY, W = s.Hulk.W };
        int burns = SB.BurnTicks(s.Class.LengthMm);
        for (int k = 1; k < burns; k++)
        {
            c.Step();
            double way = SB.WreckGlideTicks * (1 - Math.Exp(-k / (double)SB.WreckGlideTicks)), swing = SB.WreckSwingTicks * (1 - Math.Exp(-k / (double)SB.WreckSwingTicks));
            Assert.True(s.Burns(c.Tick) && Math.Abs(s.Hulk.X - start.X - start.VX * way) < 1e6 && Math.Abs(s.Hulk.Y - start.Y - start.VY * way) < 1e6 && Math.Abs(SpaceMath.Delta(start.H, s.Hulk.H) - start.W * swing) < SpaceMath.Degree / 10, $"after {k} ticks: {s.Hulk.X}, {s.Hulk.Y}, {s.Hulk.H}");
        }
        c.Step(); Assert.False(s.Burns(c.Tick));
    }

    // m7-space-battle T597 (§11.9, with `FriendsStopShells` on): all named fights three times, led by the simple leader: fewer than 2 of 100 hits are on friends, and more than 60 of 100 heavy and pulse shells strike whom they were meant for
    [Fact, Trait("Category", "Play")]
    public void FewShellsStrikeAFriend()
    {
        string design = Path.Combine(TestData.RepoRoot, "data", "design");
        string root = Path.Combine(TestData.RepoRoot, "data");
        var data = SpaceData.Load(root, SpaceParams.Load(design) with { FriendsStopShells = true }); // with it off nobody strikes a friend
        var fights = SpaceFight.All(design).Where(f => !f.Fleets.IsEmpty).ToArray();
        long own = 0, hits = 0, shells = 0, meant = 0;
        Parallel.For(0, fights.Length * 3, k =>
        {
            var f = fights[k % fights.Length]; ulong seed = (ulong)(k / fights.Length) + 1;
            var scene = f.Scene(design, data, seed);
            var b = SB.Create(scene, data, seed, false, true);
            var led = new ISpaceCommander[] { new SimpleEnemy(f.Side), SpaceFight.Enemy(scene, 1 - f.Side, AdmiralGrade.Normal, seed) };
            var turns = new Dictionary<int, int>();
            while (b.Result == null)
            {
                b.Step();
                foreach (var e in b.DrainEvents())
                    if (e is TurnFired { Ways.IsEmpty: false } t) { turns[t.N] = t.Target; Interlocked.Add(ref shells, t.Ways.Length); }
                    else if (e is TurnLanded l && turns.TryGetValue(l.N, out int target) && l.Target == target) Interlocked.Add(ref meant, l.Hits);
                foreach (int side in new[] { f.Side, 1 - f.Side }) foreach (var o in led[side == f.Side ? 0 : 1].Think(b.View(side))) b.Submit(o);
            }
            foreach (var s in b.Ships) { Interlocked.Add(ref own, s.Tally.OwnHits); Interlocked.Add(ref hits, s.Tally.OwnHits + s.Tally.Strays); }
        });
        hits += meant;
        Assert.True(own * 100 < hits * 2, $"{own} of {hits} hits are on friends");
        Assert.True(meant * 100 > shells * 60, $"{meant} of {shells} shells strike whom they were meant for");
    }
}
