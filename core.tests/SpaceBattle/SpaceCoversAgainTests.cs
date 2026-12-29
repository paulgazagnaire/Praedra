using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A small ship does not forget whom it was sent at because the hunt found nobody. Rule sheet: m7-space-battle §35.5 (QA-267).</summary>
public class SpaceCoversAgainTests
{
    private const int Mandate = 0, Writ = 1, Rake = 2, Grudge = 3, Second = 4;

    /// <summary>A Mandate and a Writ hunt a Rake, the Writ from behind, and nobody is at the mark. A second Mandate stands where they came from. The Rake and a Grudge are far off, out of everybody's sight, until a test puts them somewhere.</summary>
    private sealed class Stage
    {
        public readonly SB B; public (long X, long Y) RakeAt = (6500, 6500), GrudgeAt = (-6500, 6500);
        public Stage(bool again = true, int person = 0, bool holds = false)
        {
            B = Fight(With(p => p with { DamagePercent = 1, RevealTicks = 0, CoversAgain = again }), 1, Open with { Person = person }, At("Mandate", 0, -6500, 0), At("Writ", 1200, -6500, 0), At("Rake", 0, 1000, 90), At("Grudge", -4500, 5500, 90), At("Mandate", 3000, -6500, 0));
            B.Step(); if (holds) B.Submit(SpaceOrder.Behave(Writ, SpaceBehaviour.Passive)); Go(3);
            foreach (var o in SB.HuntTogether(B.View(0), new[] { Mandate, Writ }, Rake, i => i == Writ ? AttackManner.FromBehind : AttackManner.Close)) B.Submit(o);
            Go(1); Assert.Equal(Rake, Until);
            while (Until >= 0) { Go(1); Assert.True(B.Tick < 3000, "the hunt does not end"); }
            Assert.Equal((SpaceOrderKind.Escort, Mandate), (Order.Kind, Order.Target));
        }
        public SpaceOrder Order => B.Ships[Writ].CurrentOrder!;
        public int Until => Order.Kind == SpaceOrderKind.Escort ? Order.Until : -2;
        public readonly HashSet<int> Bare = new(); // whose shield is down
        public bool Seen(int ship) => (B.Ships[ship].SeenBy & 1) != 0;
        public void Go(int ticks) { for (int i = 0; i < ticks; i++) { Put(B.Ships[Rake], RakeAt.X, RakeAt.Y); Put(B.Ships[Grudge], GrudgeAt.X, GrudgeAt.Y); foreach (int b in Bare) { B.Ships[b].Shield = 0; B.Ships[b].LastHit = B.Tick; } B.Step(); } }
        /// <summary>A place in sight, before the big one.</summary>
        public (long, long) Near(long x) => (B.Ships[Mandate].M.Xmm / M + x, B.Ships[Mandate].M.Ymm / M + 2500);
        public void Shows() { RakeAt = Near(1500); Go(3); Assert.True(Seen(Rake)); }
        public void Hides() { RakeAt = (6500, 6500); Go(3); Assert.False(Seen(Rake)); }
    }

    // m7-space-battle T851: the hunt found nobody, and 2 or 28 s later the hunted one is in sight: the Writ covers its Mandate against him again, in the manner it was told, and goes in from behind when his shield is
    // down. Not with the switch off, nor when nobody leads it: the computer gives its orders anew by itself
    [Theory]
    [InlineData(20, true, 0, true)]
    [InlineData(280, true, 0, true)]
    [InlineData(20, false, 0, false)]
    [InlineData(20, true, -1, false)]
    [InlineData(20, true, 1, false)]
    public void ItCoversAgainstHimAgain(int later, bool on, int person, bool again)
    {
        var g = new Stage(on, person);
        g.Go(later); Assert.Equal(-1, g.Until);
        g.Shows();
        Assert.Equal(again ? Rake : -1, g.Until);
        g.B.Ships[Rake].Shield = 0; g.B.Ships[Rake].LastHit = g.B.Tick; g.Go(1);
        if (again) Assert.Equal((SpaceOrderKind.Attack, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Target, g.Order.Manner));
        else Assert.Equal((SpaceOrderKind.Escort, Mandate), (g.Order.Kind, g.Order.Target));
    }

    // m7-space-battle T852: after 40 s his mere sight is no reason any more; when the big friend is sent at him it is
    [Fact]
    public void LaterOnlyWithItsFriend()
    {
        var g = new Stage();
        g.B.Submit(SpaceOrder.Stop(Mandate)); g.Go(400); g.Shows(); g.Go(20);
        Assert.Equal(-1, g.Until);
        g.B.Submit(SpaceOrder.Attack(Mandate, Rake)); g.Go(2);
        Assert.Equal((SpaceOrderKind.Escort, Mandate, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Target, g.Order.Until, g.Order.Manner));
    }

    // m7-space-battle T852: any big friend counts, not only the one beside which it flies
    [Fact]
    public void LaterAlsoWithAnotherFriend()
    {
        var g = new Stage();
        g.B.Submit(SpaceOrder.Stop(Mandate)); g.Go(400); g.Shows(); g.Go(20); Assert.Equal((Mandate, -1), (g.Order.Target, g.Until));
        g.B.Submit(SpaceOrder.Attack(Second, Rake)); g.Go(2);
        Assert.Equal((SpaceOrderKind.Escort, Second, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Target, g.Order.Until, g.Order.Manner));
    }

    // m7-space-battle T853: whoever told it something else meanwhile meant it: also the same escort, given by hand
    [Fact]
    public void ANewOrderEndsThat()
    {
        var g = new Stage();
        g.B.Submit(SpaceOrder.Escort(Writ, Mandate, 90_000_000)); g.Go(5); g.Shows(); g.Go(20);
        Assert.Equal((SpaceOrderKind.Escort, Mandate, -1), (g.Order.Kind, g.Order.Target, g.Order.Until));
    }

    // m7-space-battle T854: another enemy is none of its business, and once more out of sight is once more as before: the hunt is over, he comes back, it covers
    [Fact]
    public void OnlyThatOneAndEachTime()
    {
        var g = new Stage();
        g.GrudgeAt = g.Near(-1500); g.Go(20); Assert.True(g.Seen(Grudge)); Assert.Equal(-1, g.Until);
        g.GrudgeAt = (-6500, 6500);
        for (int k = 0; k < 2; k++)
        {
            g.Shows(); Assert.Equal(Rake, g.Until);
            g.Hides(); for (int i = 0; g.Until >= 0; i++) { g.Go(1); Assert.True(i < 1500, "it never stops looking"); }
        }
    }

    // m7-space-battle T855: he is destroyed while nobody of them sees him: it stays a plain escort
    [Fact]
    public void WhenHeIsGone()
    {
        var g = new Stage(); var r = g.B.Ships[Rake]; r.HullLost = r.Hull; g.Go(30);
        Assert.True(r.Gone); Assert.Equal((SpaceOrderKind.Escort, Mandate, -1), (g.Order.Kind, g.Order.Target, g.Order.Until));
    }

    // m7-space-battle T856: its big friend dies before he is seen again: it covers the other one against him, in the manner it was told, and it is the player's order: when it has gone in, no bare enemy beside it draws it away
    [Fact]
    public void WithAnotherFriend()
    {
        var g = new Stage(); var m = g.B.Ships[Mandate]; m.HullLost = m.Hull; g.Go(30);
        Assert.Equal((SpaceOrderKind.Escort, Second), (g.Order.Kind, g.Order.Target));
        var f = g.B.Ships[Second].M; g.RakeAt = (f.Xmm / M + 1500, f.Ymm / M + 2500); g.Go(5);
        Assert.Equal((SpaceOrderKind.Escort, Second, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Target, g.Order.Until, g.Order.Manner));
        g.Bare.Add(Rake); g.Bare.Add(Grudge); g.Go(2);
        for (int i = 0; i < 60; i++)
        {
            var w = g.B.Ships[Writ].M; g.GrudgeAt = (w.Xmm / M - 900, w.Ymm / M); g.RakeAt = (g.RakeAt.X, g.RakeAt.Y + 80); g.Go(1);
            Assert.Equal((SpaceOrderKind.Attack, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Target, g.Order.Manner));
        }
    }

    // m7-space-battle T857 (§9): until he is seen again it does what every small ship does after an attack: from beside its friend it strikes at a Grudge near by whose shield is down. Then he shows himself, and it is with its
    // friend against him, whatever it did meanwhile. With the switch off it lets the Grudge be, and with "hold fire" too
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void MeanwhileItStrikes(bool on, bool holds, bool strikes)
    {
        var g = new Stage(on, holds: holds);
        g.GrudgeAt = g.Near(-1500); g.Bare.Add(Grudge); g.Go(30); Assert.True(g.Seen(Grudge));
        Assert.Equal(strikes ? (SpaceOrderKind.Attack, Grudge) : (SpaceOrderKind.Escort, Mandate), (g.Order.Kind, g.Order.Target));
        if (!strikes) return;
        g.Shows();
        Assert.Equal((SpaceOrderKind.Escort, Mandate, Rake), (g.Order.Kind, g.Order.Target, g.Order.Until));
    }

    // m7-space-battle T858: it had gone in, and he got away from everybody's sight until it gave him up; twenty seconds later he is back, and so is his order
    [Fact]
    public void AlsoWhenItHadGoneIn()
    {
        var g = new Stage(); g.Shows(); g.Bare.Add(Rake); g.Go(20); Assert.Equal((SpaceOrderKind.Attack, Rake), (g.Order.Kind, g.Order.Target));
        g.Bare.Clear(); g.Hides();
        for (int i = 0; g.B.Ships[Writ].CurrentOrder is { Kind: SpaceOrderKind.Attack }; i++) { g.Go(1); Assert.True(i < 1500, "it never gives him up"); }
        g.Go(200); g.B.Ships[Rake].Shield = g.B.Ships[Rake].Class.ShieldMilli; g.Shows();
        Assert.Equal((SpaceOrderKind.Escort, Rake, AttackManner.FromBehind), (g.Order.Kind, g.Order.Until, g.Order.Manner));
    }
}
