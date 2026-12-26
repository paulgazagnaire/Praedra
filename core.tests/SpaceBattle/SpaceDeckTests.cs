using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Bombers wait on their deck until the shield of an enemy is nearly down. rule: m7-space-battle §14.17 (board order 148)</summary>
public class SpaceDeckTests
{
    private static readonly string[] Wing = { "Thresher", "Thresher", "Thresher", "Sickle", "Sickle" };

    /// <summary>A Mandate with this wing, told to launch, and a Barricade so far north of it. The Barricade keeps still and holds its fire.</summary>
    private static SB Siege(int seed, long northM = 5000, SpaceData? data = null, params string[] wing)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, -northM / 2, 0), At("Barricade", 0, northM - northM / 2, seed * 47 % 360)), Squadrons = wing.Select(c => new SquadronStart(c, 0)).ToImmutableArray() }, data ?? Clear, (ulong)seed, false, true);
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        b.Submit(SpaceOrder.Launch(0));
        return b;
    }

    /// <summary>So many ticks, with this share of the Barricade's shield, per cent, in each of them.</summary>
    private static List<SpaceEvent> Steps(SB b, int ticks, int shield, Action? each = null)
    {
        var all = new List<SpaceEvent>();
        for (int k = 0; k < ticks && b.Result == null; k++)
        {
            b.Ships[1].Shield = b.Ships[1].Class.ShieldMilli * shield / 100; b.Ships[1].LastHit = b.Tick;
            b.Step(); all.AddRange(b.DrainEvents()); each?.Invoke();
        }
        return all;
    }

    private static List<SpaceShip> Bombers(SB b) => b.Fighters.Where(f => f.Class.Fighter!.Bomber).ToList();
    private static List<SpaceShip> Hunters(SB b) => b.Fighters.Where(f => !f.Class.Fighter!.Bomber).ToList();
    private static bool Says(SB b, SpaceShip f) => b.View(0).Fighters.First(v => v.Id == f.Id).Ready;
    private static bool OnCall(SB b, SpaceShip f) => b.View(0).Fighters.First(v => v.Id == f.Id).OnCall;

    // m7-space-battle T530: while the shield of the enemy holds only the dogfighters are out, also after "Launch"; the bombers stay on their deck and the view says that they are ready. When it is nearly
    // down all of them come out one after the other, the dogfighters fly with them, every torpedo leaves, and they are home again to load
    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void BombersWaitOnTheirDeck(int seed)
    {
        var b = Siege(seed, wing: Wing);
        Steps(b, 1, 100);
        Steps(b, 300, 100, () => Assert.All(Bombers(b), f => Assert.True(!f.Out && Says(b, f))));
        Assert.All(Hunters(b), f => Assert.True(f.Out));
        Assert.Equal("ready", b.WhyNot(SpaceOrder.Launch(0)));

        int start = b.Tick, first = -1, last = -1; bool beside = false;
        var all = Steps(b, 250, 5, () =>
        {
            int away = Bombers(b).Count(f => f.Out);
            if (away > 0 && first < 0) first = b.Tick;
            if (away == 3 && last < 0) last = b.Tick;
            beside |= Hunters(b).All(f => f.Order is { Kind: SpaceOrderKind.Attack, Target: 1 });
        });
        Assert.InRange(first - start, 1, 12);
        Assert.InRange(last - first, 0, 12);
        Assert.True(beside, "nobody flies beside them");
        Assert.Equal(24, all.OfType<TurnFired>().Where(e => e.Gun == GunKind.Torpedo).Sum(e => e.Shots.Length));
        Assert.All(Bombers(b).Where(f => !f.Gone), f => Assert.True(OnCall(b, f) && !Says(b, f), "it flies home for torpedoes or loads them, and starts again by itself")); // what the button of the player goes by
        Steps(b, 250, 100);
        Assert.All(Bombers(b), f => Assert.False(f.Out));
        Assert.All(Hunters(b), f => Assert.Null(f.Order)); // nobody left to cover: they guard their ship again
    }

    // m7-space-battle T531: whoever leads them has the last word. Told to attack a ship whose shield holds they are ready for that one; the same order again sends them out at once. One that is launched by
    // itself comes out. Called home they stay there, shield or not, until they are told to launch
    [Fact]
    public void AnOrderCountsMoreThanTheDeck()
    {
        var b = Siege(1, wing: Wing); int[] ids = Bombers(b).Select(f => f.Id).ToArray();
        b.Submit(ids, SpaceOrder.Attack(-1, 1));
        Steps(b, 100, 100, () => Assert.All(Bombers(b), f => Assert.True(!f.Out && Says(b, f) && f.Order is { Target: 1 })));
        b.Submit(ids, SpaceOrder.Attack(-1, 1));
        Steps(b, 40, 100);
        Assert.All(Bombers(b), f => Assert.True(f.Out));

        b = Siege(1, wing: Wing);
        Steps(b, 20, 100);
        b.Submit(SpaceOrder.Launch(ids[0]));
        Steps(b, 200, 100);
        Assert.Equal(new[] { true, false, false }, Bombers(b).Select(f => f.Out));

        b = Siege(1, wing: Wing);
        b.Submit(SpaceOrder.Recall(0));
        Steps(b, 200, 0);
        Assert.All(Bombers(b), f => Assert.True(!f.Out && !Says(b, f) && !OnCall(b, f)));
        b.Submit(SpaceOrder.Launch(0));
        Steps(b, 40, 0);
        Assert.All(Bombers(b), f => Assert.True(f.Out));
    }

    // m7-space-battle T532: nobody circles with torpedoes aboard: when the shield is back before the run begins they fly home, and start again when it falls
    [Fact]
    public void TheyComeHomeWhenTheShieldIsBack()
    {
        var b = Siege(2, 6000, wing: Wing);
        while (b.Tick < 200 && !Bombers(b).All(f => f.Squadron!.State == FighterState.Flying)) Steps(b, 1, 5);
        Steps(b, 450, 100);
        Assert.All(Bombers(b), f => Assert.True(f is { Out: false, Squadron.Torpedoes: 8 }, $"{f.Squadron!.State} {f.Squadron.Torpedoes}"));
        Assert.Contains(Steps(b, 250, 5), e => e is TurnFired { Gun: GunKind.Torpedo });
    }

    // m7-space-battle T533: hurt on the way in it flies on and drops; before, it turned back below half its hull and was shot down all the same
    [Fact]
    public void AHurtOneFliesOn()
    {
        var b = Siege(3, wing: "Thresher");
        while (b.Tick < 200 && Bombers(b)[0].Squadron!.State != FighterState.Flying) Steps(b, 1, 0);
        Bombers(b)[0].Hull = Bombers(b)[0].Class.HullMilli / 4;
        Assert.Equal(8, Steps(b, 200, 0).OfType<TurnFired>().Where(e => e.Gun == GunKind.Torpedo).Sum(e => e.Shots.Length));
    }

    // m7-space-battle T534: they strike within 6 km of their ship, and at one that lies still within 10 (board order 122)
    [Theory, InlineData(9000, false, true), InlineData(9000, true, false), InlineData(11000, false, false)]
    public void HowFarTheyGo(long northM, bool flies, bool come)
    {
        var b = Siege(1, northM, wing: Wing);
        if (flies) b.Submit(SpaceOrder.Move(1, (9000 * M, northM / 2 * M)));
        if (flies) Steps(b, 150, 100);
        bool any = false;
        Steps(b, 60, 0, () => any |= Bombers(b).Any(f => f.Out));
        Assert.Equal(come, any);
    }

    // m7-space-battle T536: they are part of what their ship does. A ship that nobody leads keeps them aboard, also with an enemy without a shield before it, and does not call them ready; told to attack, by the
    // same order that sends the ship, they strike (board order 153: nobody wins asleep)
    [Fact]
    public void AShipThatNobodyLeadsKeepsThem()
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, -2500, 0), At("Barricade", 0, 2500, 90)), Squadrons = Wing.Select(c => new SquadronStart(c, 0)).ToImmutableArray() }, Clear, 1, false, true);
        b.Submit(SpaceOrder.Behave(1, SpaceBehaviour.Passive));
        Steps(b, 300, 0, () => Assert.All(Bombers(b), f => Assert.True(!f.Out && !Says(b, f))));
        b.Submit(SpaceOrder.Attack(0, 1));
        Steps(b, 40, 0);
        Assert.All(Bombers(b), f => Assert.True(f.Out && f.Order is { Kind: SpaceOrderKind.Attack, Target: 1 }));
    }

    // m7-space-battle T539: its target is destroyed while it takes new torpedoes aboard. With another one within 4 km it is ready for that one, alone it is ready for whoever opens, without a word from anybody:
    // it does not come out to circle with its torpedoes, and it does not forget that it was told to strike
    [Theory, InlineData(true), InlineData(false)]
    public void ItsTargetIsGoneAndItIsReady(bool another)
    {
        var b = SB.Create(Open with { Ships = ImmutableArray.Create(At("Mandate", 0, 0, 0), At("Homeward", 0, 3000, 0), At("Homeward", another ? 1500 : 0, another ? 3000 : -5000, 0)), Squadrons = ImmutableArray.Create(new SquadronStart("Thresher", 0)) }, Harmless, 1, false, true); // no shield falls but the one that the test takes away
        foreach (var s in b.Ships) b.Submit(SpaceOrder.Behave(s.Id, s.Id == 0 ? SpaceBehaviour.Defensive : SpaceBehaviour.Passive));
        var f = b.Fighters.Single();
        b.Submit(SpaceOrder.Attack(3, 1)); Steps(b, 1, 100); b.Submit(SpaceOrder.Attack(3, 1)); // at once, shield or not
        for (int k = 0; k < 900 && f.Squadron!.State != FighterState.Rearming; k++) { if (f.Out && b.Tick > 60) f.Squadron.Torpedoes = 0; Steps(b, 1, 100); }
        Assert.Equal(FighterState.Rearming, f.Squadron!.State);
        b.Ships[1].Hull = 0;
        Steps(b, 600, 100, () => Assert.False(f.Out));
        Assert.True(Says(b, f)); Assert.Equal(8, f.Squadron.Torpedoes);
        Assert.Equal(another ? 2 : null, b.View(0).Fighters.Single().Order?.Target);
        for (int k = 0; k < 40; k++) { b.Ships[2].Shield = 0; b.Ships[2].LastHit = b.Tick; b.Step(); }
        Assert.True(f is { Out: true, Order: { Kind: SpaceOrderKind.Attack, Target: 2 } });
    }

    // m7-space-battle T535: the deck of a ship that dies takes them with it
    [Fact]
    public void ADyingDeckTakesThemWithIt()
    {
        var b = Siege(1, wing: Wing);
        Steps(b, 30, 100);
        b.Ships[0].HullLost = b.Ships[0].Hull;
        Steps(b, 2, 100);
        Assert.True(b.Ships[0].Gone);
        Assert.All(Bombers(b), f => Assert.True(f.Gone));
        Assert.All(Hunters(b), f => Assert.False(f.Gone));
    }
}
