using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Who ran after an enemy by itself lets go of it. Rule sheet: m7-space-battle §9, order 231.</summary>
public class SpaceLetsGoTests
{
    private const int Far = 9000; // metres beyond its reach: not in this fight

    private static List<SpaceEvent> Step(SB b, int ticks, Action each)
    {
        var all = new List<SpaceEvent>();
        for (int i = 0; i < ticks; i++) { each(); b.Step(); all.AddRange(b.DrainEvents()); }
        return all;
    }
    private static void Kill(SpaceShip s) => s.HullLost = s.Hull;

    /// <summary>A ship in the middle of an empty field; every other one is held where the test wants it, so many metres outside (or, below zero, inside) the reach of its guns.</summary>
    private sealed class Stage
    {
        public readonly SB B; public readonly SpaceShip S; public readonly int[] Out; public int Friend = -1, By = -1; public readonly HashSet<int> Shields = new();
        public Stage(Func<SpaceParams, SpaceParams> change, string name, params string[] others) : this(change, Open, name, others) { }
        public Stage(Func<SpaceParams, SpaceParams> change, SpaceScene scene, string name, params string[] others)
        {
            B = Fight(With(p => change(p with { DamagePercent = 0, Fog = false })), 1, scene, others.Select((o, i) => At(o, -4000 + 2000 * i, 5000, 90)).Prepend(At(name, 0, 0, 0)).ToArray());
            S = B.Ships[0]; Out = Enumerable.Repeat(Far, others.Length + 1).ToArray();
        }
        /// <summary>The orders that it took meanwhile.</summary>
        public List<OrderTaken> Go(int ticks, Action? each = null) => Step(B, ticks, () =>
        {
            each?.Invoke(); Put(S, 0, 0);
            foreach (var x in B.Ships.Skip(1)) if (!x.Gone)
            {
                if (x.Side != S.Side) x.Shield = Shields.Contains(x.Id) ? x.Class.ShieldMilli : 0; // small guns can hurt it too
                double a = Math.PI * 2 * x.Id / B.Ships.Count; long at = (S.Class.LongReachMm + (long)(S.Class.LengthMm + x.Class.LengthMm) / 2) / 1000 + Out[x.Id];
                Put(x, (long)(at * Math.Sin(a)), (long)(at * Math.Cos(a)));
                long off = SB.Gap(S.Class, S.M, x.Class, x.M) / 1000 - S.Class.LongReachMm / 1000 - Out[x.Id]; at -= off;
                Put(x, (long)(at * Math.Sin(a)), (long)(at * Math.Cos(a)));
            }
            if (Friend >= 0 && By >= 0) (B.Ships[Friend].HurtBy, B.Ships[Friend].LastHit) = (By, B.Tick);
        }).OfType<OrderTaken>().Where(o => o.Order.Ship == 0).ToList();
        /// <summary>The player sends it at the first of them, that one dies, and it takes the next one by itself.</summary>
        public void Takes(int next)
        {
            Go(5); Out[1] = -300; B.Submit(SpaceOrder.Attack(0, 1)); Go(20); Kill(B.Ships[1]);
            Assert.True(Go(20)[^1].OwnWill); Assert.Equal(next, At);
        }
        public int At => S.CurrentOrder is { Kind: SpaceOrderKind.Attack } o ? o.Target : -1;
    }

    // m7-space-battle T840: the enemy that a ship took by itself runs out of its reach while another one stands within it: three to five seconds later it turns to that one, and says whom it leaves. Not when the
    // player has named the one that runs, not with the switch off, and a big ship not from a big enemy to a small one
    [Theory]
    [InlineData("Mandate", "Homeward", "Hauler", false, 30, true)]
    [InlineData("Rake", "Mandate", "Statute", false, 30, true)]
    [InlineData("Writ", "Hauler", "Hauler", false, 30, true)]
    [InlineData("Mandate", "Homeward", "Hauler", true, 30, false)]
    [InlineData("Mandate", "Homeward", "Hauler", false, 0, false)]
    [InlineData("Mandate", "Homeward", "Wasp", false, 30, false)]
    public void ItLetsGoOfWhatItCannotReach(string name, string runs, string other, bool told, int ticks, bool turns)
    {
        var g = new Stage(p => p with { LetsGoTicks = ticks }, name, name == "Rake" ? "Writ" : "Hauler", runs, other); g.Out[2] = -200; g.Takes(2);
        if (told) { g.B.Submit(SpaceOrder.Attack(0, 2)); g.Go(2); }
        int from = g.B.Tick; g.Out[2] = 500; g.Out[3] = -200;
        var all = g.Go(80, () => g.Out[2] += 2);
        if (!turns) { Assert.Empty(all); Assert.Equal(2, g.At); return; }
        var one = Assert.Single(all);
        Assert.Equal((true, 3, 2, true), (one.OwnWill, one.Order.Target, one.Leaves, one.OutOfReach));
        Assert.InRange(one.Tick - from, 30, 50);
    }

    // m7-space-battle T841: it keeps the one it gains on, when it would have that one in reach within twenty seconds; as soon as the way does not get shorter any more it lets go
    [Fact]
    public void ItKeepsTheOneItGainsOn()
    {
        var g = new Stage(p => p, "Mandate", "Hauler", "Homeward", "Hauler"); g.Out[2] = -200; g.Takes(2);
        g.Out[2] = 900; g.Out[3] = -200;
        Assert.Empty(g.Go(120, () => g.Out[2] -= 6)); // nine hundred metres in fifteen seconds
        int from = g.B.Tick; var one = Assert.Single(g.Go(80));
        Assert.Equal((3, 2), (one.Order.Target, one.Leaves));
        Assert.InRange(one.Tick - from, 10, 60);
    }

    // m7-space-battle T842: whom it let go of it does not take again for ten seconds. Its new target dies: it goes on to another one that is farther off; but when the one it left has come back into its
    // reach, when nobody else is there, and when the ten seconds are over, it takes that one
    [Theory]
    [InlineData(400, 3000, 20, 4)]
    [InlineData(-200, 3000, 20, 2)]
    [InlineData(400, null, 20, 2)]
    [InlineData(400, 3000, 110, 2)]
    public void ItDoesNotTakeItAgainAtOnce(int left, int? another, int after, int next)
    {
        var g = new Stage(p => p, "Writ", another == null ? new[] { "Hauler", "Hauler", "Hauler" } : new[] { "Hauler", "Hauler", "Hauler", "Hauler" }); g.Out[2] = -200; g.Takes(2);
        g.Out[2] = 400; g.Out[3] = -200; if (another is int far) g.Out[4] = far;
        int turned = Assert.Single(g.Go(60)).Tick; Assert.Equal(3, g.At);
        g.Go(Math.Max(0, turned + after - g.B.Tick)); g.Out[2] = left; Kill(g.B.Ships[3]);
        var one = g.Go(20)[^1];
        Assert.Equal((next, true), (one.Order.Target, one.OwnWill));
    }

    // m7-space-battle T843: the two Writs of The Canyon. A ship runs after an enemy that it does not catch, and near by another one shoots at its friend: it lets go and takes that one, although it is not in reach yet. Not
    // when nobody shoots, not when the friend is far off, and not when it could not have that one in reach within twenty seconds
    [Theory]
    [InlineData("Writ", true, -500, 900, true)]
    [InlineData("Decree", true, -500, 900, true)]
    [InlineData("Writ", false, -500, 900, false)]
    [InlineData("Writ", true, 5000, 900, false)]
    [InlineData("Writ", true, -500, 2500, false)]
    public void ItDoesNotLeaveAFriendUnderFire(string name, bool fires, int friend, int off, bool turns)
    {
        var g = new Stage(p => p, name, "Hauler", "Ark", "Ark", "Decree II"); g.Out[2] = -200; g.Out[4] = friend; g.Takes(2);
        g.Out[2] = 300; g.Out[3] = off; if (fires) (g.Friend, g.By) = (4, 3);
        var all = g.Go(80, () => g.Out[2] += 3);
        if (!turns) { Assert.Empty(all); return; }
        var one = Assert.Single(all);
        Assert.Equal((3, 2), (one.Order.Target, one.Leaves));
    }

    // m7-space-battle T844: a small ship beside its big friend joins in on an Ark without a shield. A thin hull without a shield three kilometres off does not draw it away from there; one within its reach does
    [Fact]
    public void ASmallShipJoinsInOnWhatIsWithinItsReach()
    {
        var g = new Stage(p => p, "Writ", "Hauler", "Ark", "Wasp", "Decree II"); g.Out[4] = -500; g.Shields.Add(2); g.Shields.Add(3);
        g.Go(5); g.Out[1] = -300; g.B.Submit(SpaceOrder.Attack(0, 1)); g.Go(20); Kill(g.B.Ships[1]); g.Go(20);
        Assert.Equal(SpaceOrderKind.Escort, g.S.CurrentOrder!.Kind);
        g.Out[2] = -200; g.Out[3] = 800; g.Shields.Remove(2); g.Go(20); Assert.Equal(2, g.At);
        g.Shields.Remove(3); Assert.Empty(g.Go(80)); Assert.Equal(2, g.At);
        g.Out[3] = -200; g.Go(20); Assert.Equal(3, g.At);
    }

    // m7-space-battle T845: two enemies out of its reach fire at its friend in turn: it goes from the one to the other once and not back again, also after the ten seconds, while that one is still out of its reach
    [Theory, InlineData("Writ"), InlineData("Decree")]
    public void ItDoesNotSwingBetweenTwoThatItCannotReach(string name)
    {
        var g = new Stage(p => p, name, "Hauler", "Ark", "Ark", "Decree II"); g.Out[2] = -200; g.Out[4] = -500; g.Takes(2);
        g.Out[2] = g.Out[3] = 900; g.Friend = 4; var all = g.Go(450, () => g.By = g.At == 2 ? 3 : 2);
        Assert.Equal((3, 2), (Assert.Single(all).Order.Target, all[0].Leaves));
    }

    // m7-space-battle T846: the one it turned to runs too, and a third one stands within its reach: it lets go of that one as well, but not before ten seconds are over since the first time
    [Fact]
    public void ItLetsGoOnceInTenSeconds()
    {
        var g = new Stage(p => p, "Mandate", "Hauler", "Hauler", "Hauler", "Hauler"); g.Out[2] = -200; g.Takes(2);
        g.Out[2] = 900; g.Out[3] = -200; int first = Assert.Single(g.Go(50)).Tick; Assert.Equal(3, g.At);
        g.Out[3] = 900; g.Out[4] = -200; var second = Assert.Single(g.Go(120)); Assert.Equal(4, g.At);
        Assert.InRange(second.Tick - first, 100, 130);
    }

    // m7-space-battle T847: its enemy is dead and nobody is within its reach: a Writ goes at the one that fires at its friend, and at the nearest when nobody fires
    [Theory, InlineData(true, 3), InlineData(false, 2)]
    public void ASmallShipGoesAtTheOneThatFiresAtItsFriend(bool fires, int next)
    {
        var g = new Stage(p => p, "Writ", "Hauler", "Ark", "Ark", "Decree II"); g.Out[2] = 500; g.Out[3] = 900; g.Out[4] = -500; if (fires) (g.Friend, g.By) = (4, 3);
        g.Takes(next);
    }

    // m7-space-battle T848: it is gaining on its enemy, and near by another one fires at its friend: it leaves the one it gains on for that one, but not when the one it is after fires at the friend itself
    [Theory, InlineData(3, 3), InlineData(2, 2), InlineData(-1, 2)]
    public void AFriendUnderFireComesFirst(int by, int at)
    {
        var g = new Stage(p => p, "Decree", "Hauler", "Ark", "Ark", "Decree II"); g.Out[2] = -200; g.Out[4] = -500; g.Takes(2);
        g.Out[2] = 900; g.Out[3] = 900; g.Friend = 4; g.By = by; var all = g.Go(60, () => g.Out[2] -= 6);
        Assert.Equal((at, at == 2 ? 0 : 1), (g.At, all.Count)); // and no order in between
    }

    // m7-space-battle T849: whom it does not let go of, although he runs and another one is within its reach: what the player came for in this battle, and the one it goes back to because the player had named him
    [Theory, InlineData(false, false, 3), InlineData(true, false, 2), InlineData(false, true, 2)]
    public void ItStaysWithWhatThePlayerWants(bool task, bool meant, int at)
    {
        var g = new Stage(p => p, Open with { Person = 0, Task = task ? new SpaceTask(SpaceTaskKind.Raid, 1, [2], 0, 0) : null }, "Mandate", "Hauler", "Hauler", "Hauler"); g.Out[2] = -200; g.Takes(2); if (meant) g.S.Meant = 2;
        g.Out[2] = 900; g.Out[3] = -200; g.Go(80);
        Assert.Equal(at, g.At);
    }

    // m7-space-battle T850: two ships that had one order. The common enemy runs, and two others are within its reach: it takes the one that the other ship can have too, not the one that hurts most. Sent one after the other it takes that one
    [Theory, InlineData(true, 4), InlineData(false, 3)]
    public void ItTurnsToTheOneTheyTakeTogether(bool together, int next)
    {
        var g = new Stage(p => p, Open with { Person = 0 }, "Mandate", "Hauler", "Hauler", "Homeward", "Hauler", "Statute"); g.Out[2] = -200; g.Out[5] = -300;
        g.Go(5); g.Out[1] = -300; g.B.Submit(SpaceOrder.Attack(5, 1)); if (!together) g.Go(30); g.B.Submit(SpaceOrder.Attack(0, 1)); g.Go(20); Kill(g.B.Ships[1]); g.Go(20); Assert.Equal(2, g.At);
        g.Out[2] = 900; g.Out[3] = g.Out[4] = -200; g.Go(60);
        Assert.Equal(next, g.At);
    }
}
