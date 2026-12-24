using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Behaviour, escort, crippled ships and how a battle ends. rule: m7-space-battle §8, §9, §15, §18</summary>
public class SpaceEndTests
{
    private static readonly SpaceData Quiet = With(p => p with { DamagePercent = 0 });

    private static List<SpaceEvent> Run(SB b, int ticks, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++) { b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke(); }
        return all;
    }

    // m7-space-battle T55
    [Theory]
    [InlineData(SpaceBehaviour.Defensive)] [InlineData(SpaceBehaviour.Aggressive)] [InlineData(SpaceBehaviour.Passive)]
    public void ThreeBehaviours(SpaceBehaviour how)
    {
        SB New() => Fight(Quiet, 1, Open, At("Mandate", 0, 0, 90), At("Rake", 0, 2900, 90));
        var b = New();
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive)); b.Submit(SpaceOrder.Behave(0, how));
        var all = Run(b, 1200);
        var m = b.Ships[0];
        Assert.Equal(how != SpaceBehaviour.Passive, all.OfType<TurnFired>().Any(f => f.Ship == 0));
        Assert.Equal(how == SpaceBehaviour.Aggressive, m.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 1 });
        Assert.Equal(how == SpaceBehaviour.Aggressive, SpaceMath.Length(m.Motion.Xmm, m.Motion.Ymm) > 100 * M);
        if (how == SpaceBehaviour.Defensive) Assert.True(Off(m.Motion.H, 0) < 2 * Deg, "the bow is on the threat"); // it lay across at the start

        // told to stop, an aggressive ship waits for a new order; a passive one fires at the target it was given, and at no other
        if (how == SpaceBehaviour.Aggressive) { b.Submit(SpaceOrder.Stop(0)); Run(b, 100); Assert.Null(m.CurrentOrder); }
        if (how != SpaceBehaviour.Passive) return;
        b.Submit(SpaceOrder.Attack(0, 1));
        Assert.Contains(Run(b, 600).OfType<TurnFired>(), f => f.Ship == 0 && f.Target == 1);
    }

    // m7-space-battle T56: every way a battle ends
    [Fact]
    public void EveryEnd()
    {
        var b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 5000, 90));
        Run(b, 10); Assert.Null(b.Result);
        b.Ships[1].HullLost = b.Ships[1].Hull;
        var end = Assert.Single(Run(b, 10).OfType<BattleEnded>());
        Assert.Equal((11, 0, SpaceEndReason.Destroyed), (end.Tick, end.Winner, end.Reason));
        ulong last = b.StateHash(); b.Step(); Assert.Equal(last, b.StateHash()); // it stands still

        b = Fight(Quiet, 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 5000, 90));
        foreach (var s in b.Ships) s.HullLost = s.Hull;
        Run(b, 10); Assert.Equal((-1, SpaceEndReason.Destroyed, 1), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));

        b = Fight(With(p => p with { TickCap = 50 }), 1, Open, At("Mandate", 0, 0, 0), At("Rake", 0, 6000, 90));
        Run(b, 100); Assert.Equal((-1, SpaceEndReason.Cap, 50), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));

        // CIWS against shields: neither can hurt the other
        b = Fight(SpaceData.Default, 1, Open, At("Writ", 0, 0, 0), At("Wasp", 0, 1500, 180));
        Run(b, 1000); Assert.Equal((-1, SpaceEndReason.NoFight, 300), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));

        foreach (var o in Whole) Assert.Equal(o.B.Result!.Winner < 0 ? 0 : 1, new[] { 0, 1 }.Count(side => o.B.Ships.Any(s => s.Side == side && !s.Gone) && o.B.Result.Reason == SpaceEndReason.Destroyed));
    }

    // m7-space-battle T3: the same for a whole battle with sight, guns and the script on both sides
    [Fact]
    public void AWholeBattleComesOutTheSame()
    {
        var again = SpaceFights.Battle("first", 1, SpaceData.Default).B;
        Assert.Equal(Whole[0].B.StateHash(), again.StateHash());
        Assert.Equal(Whole[0].B.Result, again.Result);
        Assert.Equal(BattleHash, again.StateHash()); // Linux x64; other processors are compared against this number
    }
    private const ulong BattleHash = 5183732216504870605;

    // m7-space-battle T63: a Wasp stays by its place beside a Rake that flies and turns
    [Fact]
    public void AnEscortStaysByItsPlace()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Rake", 0, -5000, 0), At("Wasp", -1200, -5000, 0));
        b.Submit(SpaceOrder.Move(0, (0, 0), (4000 * M, 2000 * M), (4000 * M, -3000 * M), (-3000 * M, -3000 * M)));
        b.Submit(SpaceOrder.Escort(1, 0, -100 * Deg));
        var off = new List<long>();
        for (int k = 0; k < 2400; k++)
        {
            b.Step();
            var (x, y) = Escorter.Place(b.Ships[0].Motion, null, -100 * Deg, SpaceData.Default.Params.EscortM * M);
            off.Add(Away(b.Ships[1].Motion, x, y) / M);
        }
        off.Sort();
        Assert.True(off[off.Count / 2] < 500 && off[off.Count * 9 / 10] < 1000, $"half the time within {off[off.Count / 2]} m of its place, nine tenths within {off[off.Count * 9 / 10]}, at most {off[^1]}");
        Assert.True(Away(b.Ships[1].Motion, b.Ships[0].Motion) < 2000 * M);
    }

    // m7-space-battle T69 (the Admiral on Ponytail's point 1): without engines a ship keeps its target, and takes a new one; it cannot be sent anywhere
    [Fact]
    public void ACrippledShipStillBites()
    {
        var b = Fight(Harmless, 1, Open, At("Mandate", 0, -3500, 0), At("Rake", 0, 0, 90), At("Wasp", 2000, -500, 0));
        b.Submit(SpaceOrder.Attack(0, 1));
        Run(b, 100);
        Assert.True(b.Ships[0].Motion.Speed > 0);
        b.SetEngineHits(0, 4);
        var all = Run(b, 200);
        var way = b.Ships[0].Motion;
        Assert.Equal((SpaceOrderKind.Attack, 1), (b.Ships[0].CurrentOrder!.Kind, b.Ships[0].CurrentOrder!.Target));
        Assert.Null(b.Ships[0].CurrentPlan);
        Assert.True(way.Speed > 0, "it drifts on");
        Assert.True(Off(way.H, SpaceMath.Direction(b.Ships[1].Motion.Xmm - way.Xmm, b.Ships[1].Motion.Ymm - way.Ymm)) < 3 * Deg, "its bow stays on the target");
        Assert.All(all.OfType<TurnFired>().Where(f => f.Ship == 0 && f.Arc == GunArc.Bow), f => Assert.Equal(1, f.Target));
        Assert.Contains(all.OfType<TurnFired>(), f => f.Ship == 0 && f.Target == 1);

        b.Submit(SpaceOrder.Attack(0, 2)); b.Submit(SpaceOrder.Move(0, (0, 0))); b.Submit(SpaceOrder.Back(0, 0, -5000 * M)); b.Submit(SpaceOrder.Escort(0, 0));
        all = Run(b, 10);
        Assert.Equal(new[] { "engines", "engines", "engines" }, all.OfType<OrderRefused>().Select(r => r.Why));
        Assert.Equal(2, b.Ships[0].CurrentOrder!.Target);

        b.Ships[0].Systems[(int)SpaceSystem.Weapons] = 4;
        b.Submit(SpaceOrder.Attack(0, 1));
        Assert.Equal("guns", Assert.Single(Run(b, 1).OfType<OrderRefused>()).Why);
    }

    // m7-space-battle T70: the script's small ships wait out of the enemy's bow, join in when a shield is down, and stay on it until half of it is back
    [Fact]
    public void TheWaspsWaitForAShieldToBreak()
    {
        foreach (var o in Whole.Where(o => o.B.Scene.Name != "two-rakes"))
        {
            var orders = o.All.OfType<OrderTaken>().Where(t => o.B.Ships[t.Order.Ship].Class.Name == "Wasp").ToList();
            Assert.Equal(SpaceOrderKind.Escort, orders[0].Order.Kind);
            Assert.NotEqual(0, orders[0].Order.Bearing);
            foreach (var t in orders.Where(t => t.Order.Kind == SpaceOrderKind.Attack))
            {
                var before = o.Moments[t.Tick - 1];
                bool alone = !o.B.Ships.Any(s => s.Class.Name == "Rake" && !before.Gone[s.Id]);
                Assert.True(alone || before.Shield[t.Order.Target] == 0, $"tick {t.Tick}");
            }
        }
        Assert.Contains(Whole, o => o.All.OfType<OrderTaken>().Any(t => t.Order.Kind == SpaceOrderKind.Attack && o.B.Ships[t.Order.Ship].Class.Name == "Wasp"));
        // several of them take different places
        var five = Whole.Single(o => o.B.Scene.Name == "five-wasps");
        var first = five.All.OfType<OrderTaken>().Where(t => t.Order.Kind == SpaceOrderKind.Escort && five.B.Ships[t.Order.Ship].Class.Name == "Wasp").GroupBy(t => t.Order.Ship).Select(g => g.First().Order.Bearing).ToList();
        Assert.Equal(5, first.Distinct().Count());
    }
}
