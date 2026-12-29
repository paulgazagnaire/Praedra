using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>CIWS shoots at torpedoes on their way. rule: m7-space-battle §14.19 (order 201)</summary>
public class SpaceTorpedoTests(ITestOutputHelper output)
{
    /// <summary>A wave of so many bombers at a big ship whose shield is down, with so many escorts beside it: how much of its hull is gone, thousandths, on average over the sides from which they come. Side: where the
    /// first escort stands, in degrees from where the wave comes from; -1 = anywhere.</summary>
    private static (int Lost, int Pairs, int Down, int Bombers) Wave(SpaceData data, string big, string escort, int escorts, string bomber, int runs, int wide, int side = -1)
    {
        long lost = 0; int pairs = 0, down = 0, gone = 0;
        Parallel.For(0, runs, k =>
        {
            var ships = new List<SpaceStart> { At(big, 0, 0, k * 31 % 360) };
            for (int i = 0; i < escorts; i++) { double a = (i * 360.0 / escorts + (side < 0 ? k * 47 % 360 : k * 360 / runs + side)) * Math.PI / 180; ships.Add(At(escort, (long)(1500 * Math.Sin(a)), (long)(1500 * Math.Cos(a)), k * 31 % 360)); }
            int them = ships.Count; double from = k * 360.0 / runs * Math.PI / 180;
            bool hand = data[big].Side == 0;
            ships.Add(At(hand ? "Rake" : "Mandate", (long)(-6300 * Math.Sin(from)), (long)(-6300 * Math.Cos(from)), 0));
            var wave = Enumerable.Range(0, wide).Select(i => new SquadronStart(bomber, -1, (long)((5500 + i / 3 * 250) * Math.Sin(from) + (i % 3 - 1) * 250 * Math.Cos(from)) * M, (long)((5500 + i / 3 * 250) * Math.Cos(from) - (i % 3 - 1) * 250 * Math.Sin(from)) * M, SpaceMath.Wrap((long)((from * 180 / Math.PI + 180) * Deg)))).ToImmutableArray();
            var b = SB.Create(Open with { Ships = ships.ToImmutableArray(), Squadrons = wave }, data, (ulong)k + 1, false, true);
            b.Submit(SpaceOrder.Behave(them, SpaceBehaviour.Passive));
            for (int i = 0; i < escorts; i++) b.Submit(SpaceOrder.Escort(1 + i, 0, SpaceMath.Wrap((long)((i * 360.0 / escorts + (side < 0 ? k * 47 % 360 : k * 360 / runs + side) - k * 31 % 360) * Deg))));
            b.Submit(Enumerable.Range(them + 1, wide).ToArray(), SpaceOrder.Attack(-1, 0));
            int p = 0, d = 0;
            while (b.Result == null && b.Tick < 700 && !b.Ships[0].Gone)
            {
                b.Step(); b.Ships[0].Shield = 0; b.Ships[0].LastHit = b.Tick;
                foreach (var e in b.DrainEvents()) if (e is TurnFired { Gun: GunKind.Torpedo }) p++; else if (e is TorpedoesShotAt { Down: true }) d++;
            }
            Interlocked.Add(ref lost, 1000 * (b.Ships[0].Class.HullMilli - Math.Max(0, b.Ships[0].Hull)) / b.Ships[0].Class.HullMilli); Interlocked.Add(ref pairs, p); Interlocked.Add(ref down, d); Interlocked.Add(ref gone, b.Fighters.Count(f => f.Gone));
        });
        return ((int)(lost / runs), pairs / runs, down / runs, gone * 10 / runs);
    }

    private static readonly SpaceData On = With(p => p with { Fog = false, CiwsAtTorpedoes = true }), Off = With(p => p with { Fog = false, CiwsAtTorpedoes = false });

    // m7-space-battle T684: what so many Writs beside a Mandate are worth against a wave of four Breakers while its shield is down (the Admiral, order 201): alone it loses what it always lost; with two about
    // half of that; with four never nothing, at least a quarter; and where one Writ stands decides: between the wave and the Mandate it saves more than half, on the far side hardly anything
    [Fact, Trait("Category", "Play")]
    public void WhatEscortsAreWorth()
    {
        int Lost(SpaceData data, int escorts, int side = -1) => Wave(data, "Mandate", "Writ", escorts, "Breaker", 48, 4, side).Lost;
        int off = Lost(Off, 0), alone = Lost(On, 0), one = Lost(On, 1), two = Lost(On, 2), four = Lost(On, 4), before = Lost(On, 1, 0), behind = Lost(On, 1, 180);
        string got = $"off {off}, alone {alone}, one {one}, two {two}, four {four}, one before it {before}, one behind it {behind}";
        output.WriteLine(got);
        Assert.Equal(off, alone);
        Assert.True(off > 400 && one * 100 <= off * 85 && two * 100 >= off * 35 && two * 100 <= off * 60 && four < two && four * 100 >= off * 25 && before * 100 <= off * 50 && behind > one && behind < off, got);
    }

    // m7-space-battle T685: the same for the other side: four Wasps, whose guns reach much farther at a ship, do not stop a whole wave of Threshers
    [Fact, Trait("Category", "Play")]
    public void FourWaspsDoNotStopAWholeWave()
    {
        int off = Wave(Off, "Rake", "Wasp", 4, "Thresher", 48, 4).Lost, four = Wave(On, "Rake", "Wasp", 4, "Thresher", 48, 4).Lost;
        output.WriteLine($"off {off}, four {four}");
        Assert.True(four * 5 >= off && four * 2 <= off, $"off {off}, four {four}");
    }

    /// <summary>One wave of four Breakers at a Mandate with two Writs beside it, one of them where they come from, and all that is told of it.</summary>
    private static (SB Battle, List<(SpaceEvent E, Motion[] Ships)> Told) One(SpaceData data, SpaceBehaviour escorts = SpaceBehaviour.Aggressive, int? seenBy = null, bool guard = true, string ward = "Mandate", bool wardEscorts = false)
    {
        var ships = ImmutableArray.Create(At(ward, 0, 0, 90), At("Writ", 0, 1500, 90), At("Writ", 0, -1500, 90), At("Rake", 0, -6300, 0));
        var wave = Enumerable.Range(0, 4).Select(i => new SquadronStart("Breaker", -1, (i - 1) * 250 * M, (5500 + i * 100) * M, 180 * Deg)).ToImmutableArray();
        var b = SB.Create(Open with { Ships = ships, Squadrons = wave }, data, 3, false, true);
        b.Submit(SpaceOrder.Behave(3, SpaceBehaviour.Passive));
        foreach (int i in new[] { 1, 2 }) { b.Submit(guard ? SpaceOrder.Escort(i, 0, i == 1 ? 180 * Deg : 0) : SpaceOrder.Stop(i)); b.Submit(SpaceOrder.Behave(i, escorts)); }
        if (wardEscorts) b.Submit(SpaceOrder.Escort(0, 1, 0)); // the ward itself escorts one of the two
        int[] bombers = Enumerable.Range(4, 4).ToArray(); bool sent = false;
        foreach (int f in bombers) b.Submit(SpaceOrder.Move(f, (0, 2000 * M)));
        var told = new List<(SpaceEvent, Motion[])>();
        while (b.Result == null && b.Tick < 700 && !b.Ships[0].Gone)
        {
            if (!sent && (sent = b.View(1).Ship(0) != null)) b.Submit(bombers, SpaceOrder.Attack(-1, 0));
            b.Step(); b.Ships[0].Shield = 0; b.Ships[0].LastHit = b.Tick;
            var now = b.Ships.Select(s => s.Motion).ToArray();
            told.AddRange(b.DrainEvents(seenBy).Select(e => (e, now)));
        }
        return (b, told);
    }

    // m7-space-battle T686: every pair either falls on its way or lands, never both, and one that has fallen does no harm; the one that lands first is shot at first; nobody shoots at one farther off than 1.7 km
    [Fact]
    public void APairFallsWholeOrFliesOnWhole()
    {
        var (b, told) = One(On);
        var fired = told.Select(t => t.E).OfType<TurnFired>().Where(f => f.Gun == GunKind.Torpedo).ToDictionary(f => f.N);
        var landed = told.Select(t => t.E).OfType<TurnLanded>().Where(l => fired.ContainsKey(l.N)).Select(l => l.N).ToList();
        var shots = told.Where(t => t.E is TorpedoesShotAt).Select(t => (E: (TorpedoesShotAt)t.E, t.Ships)).ToList();
        var down = shots.Where(s => s.E.Down).Select(s => s.E.N).ToList();
        Assert.True(down.Count >= 5 && landed.Count > 0, $"{fired.Count} pairs, {down.Count} fell, {landed.Count} landed");
        Assert.Equal(down.Count, down.Distinct().Count());
        Assert.Empty(down.Intersect(landed));
        Assert.All(shots, s => Assert.Contains(s.E.N, fired.Keys));
        Assert.All(shots, s => { var c = b.Data["Writ"]; Assert.InRange(SpaceMath.Length(s.E.X - s.Ships[s.E.Ship].Xmm, s.E.Y - s.Ships[s.E.Ship].Ymm), 0, 1700 * M + c.LengthMm); });
        // of all pairs that a Writ shoots at in this battle it begins with the one that lands first
        foreach (var writ in shots.GroupBy(s => s.E.Ship)) Assert.Equal(writ.Min(s => fired[s.E.N].Land), fired[writ.First().E.N].Land);
    }

    // m7-space-battle T687: a ship told to be passive lets them by, and with the switch off everybody does: the battle is then the one from before, number for number, whatever the other two numbers say
    [Fact]
    public void PassiveLetsThemByAndOffIsAsBefore()
    {
        Assert.DoesNotContain(One(With(p => p with { Fog = false, CiwsAtTorpedoes = true, QuietEnds = false }), SpaceBehaviour.Passive).Told, t => t.E is TorpedoesShotAt);
        var (off, told) = One(Off);
        Assert.DoesNotContain(told, t => t.E is TorpedoesShotAt);
        var (other, _) = One(With(p => p with { Fog = false, CiwsAtTorpedoes = false, CiwsAtTorpedoPercent = 1, CiwsAtTorpedoM = 1 }));
        Assert.Equal(off.StateHash(), other.StateHash());
        Assert.NotEqual(off.StateHash(), One(On).Battle.StateHash());
    }

    // m7-space-battle T688: whose torpedoes they are learns that they are gone, and by whom only when it sees that ship
    [Fact]
    public void TheBombersSideLearnsThatTheyAreGone()
    {
        var (_, told) = One(With(p => p with { CiwsAtTorpedoes = true }), seenBy: 1);
        var shots = told.Select(t => t.E).OfType<TorpedoesShotAt>().ToList();
        Assert.Contains(shots, s => s.Down);
        Assert.All(shots, s => Assert.Equal(s.Ship < 0, s.Mount == ""));
    }

    // m7-space-battle T689: only a ship that was told to escort shoots at the torpedoes that fly at the ship it escorts; the same two Writs told to lie beside it, just as near, let them by. Whoever escorts nobody
    // shoots at none, also when it is their target and has CIWS itself; an escort defends itself too
    [Fact]
    public void OnlyAGuardShootsThemDown()
    {
        static List<TorpedoesShotAt> Shots((SB Battle, List<(SpaceEvent E, Motion[] Ships)> Told) one) => one.Told.Select(t => t.E).OfType<TorpedoesShotAt>().ToList();
        Assert.Contains(Shots(One(On)), s => s.Ship is 1 or 2);
        var (lying, told) = One(On, guard: false);
        Assert.DoesNotContain(told, t => t.E is TorpedoesShotAt);
        var pairs = told.Select(t => t.E).OfType<TurnFired>().Where(f => f.Gun == GunKind.Torpedo).Select(f => f.N).ToHashSet();
        var landed = told.Where(t => t.E is TurnLanded l && pairs.Contains(l.N)).ToList(); long near = lying.Data.Params.CiwsAtTorpedoM * M;
        Assert.True(landed.Count > 0 && landed.TrueForAll(t => Enumerable.Range(1, 2).Any(w => SpaceMath.Length(t.Ships[w].Xmm - t.Ships[0].Xmm, t.Ships[w].Ymm - t.Ships[0].Ymm) < near)), "one of them lay where it could have");
        Assert.Empty(Shots(One(On, guard: false, ward: "Subpoena")));
        var own = Shots(One(On, guard: false, ward: "Subpoena", wardEscorts: true));
        Assert.True(own.Count > 0 && own.All(s => s.Ship == 0), string.Join(" ", own));
    }
}
