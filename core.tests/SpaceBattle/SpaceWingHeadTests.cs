using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The head for the squadrons of a computer's side: what it does with a fleet that waits. Rule sheet: m7-space-battle §14.10 (board order 122).</summary>
public class SpaceWingHeadTests
{
    private const long Km = 1_000_000;
    // the head sends the bombers itself only when they do not wait on their deck; with the deck the battle does it: SpaceDeckTests. rule: m7-space-battle §14.17 (the switch at 100)
    private static readonly SpaceData Real = SpaceFights.With(p => p with { BombersStartPercent = 100 });
    private static readonly SpaceGround Shallows = SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), "shallows");

    /// <summary>What the Hand sees with a Mandate and an escort carrier 3 km beside it, and an enemy so far north of the Mandate with so much of its shield.</summary>
    private static SpaceView Seen(string hand, string enemy, long northKm, int shieldPercent)
    {
        var b = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Parse(hand), SpaceFleet.Parse(enemy), -1, 1, Real), Real, 1, false, false);
        var v = b.View(0);
        var foe = b.Ships.First(s => s.Side == 1);
        var one = v.Ships.First(s => s.Side == 0);
        var there = new ShipView(foe.Id, foe.Class, At(0, northKm), default, foe.Class.HullMilli, foe.Class.ShieldMilli * shieldPercent / 100, 3, 0, one.Systems);
        return v with { Ships = v.Ships.Where(s => s.Side == 0).Select((s, i) => s with { Motion = At(3 * i, 0) }).Append(there).ToImmutableArray() };
    }

    private static Motion At(long xKm, long yKm) => new() { X = xKm * Km * 1000, Y = yKm * Km * 1000 };

    private static List<SpaceOrder> Told(WingHead head, SpaceView v, int tick) { var orders = new List<SpaceOrder>(); head.Think(v with { Tick = tick }, orders); return orders; }

    // m7-space-battle T450: an enemy within 10 km of the biggest ship brings the dogfighters of every ship out, and they stay round the biggest; nobody waits for a shield. Farther off, or bombers: nothing
    [Theory, InlineData(9, true), InlineData(11, false)]
    public void TheDogfightersComeOutAndStayWithTheBiggest(long km, bool comes)
    {
        var v = Seen("Mandate(Sickle Thresher)+Decree(Sickle)", "Barricade", km, 100);
        int big = v.Ships.Where(s => s.Side == 0).MaxBy(s => s.Class.LengthMm)!.Id;
        var hunters = v.Fighters.Where(f => f.Side == 0 && !f.Class.Fighter!.Bomber).Select(f => f.Id).ToList();
        Assert.Equal(2, hunters.Count);
        var orders = Told(new WingHead(0), v, 10);
        Assert.Equal(comes ? hunters : new List<int>(), orders.Select(o => o.Ship).Order().ToList());
        Assert.All(orders, o => Assert.True(o.Kind == SpaceOrderKind.Escort && o.Target == big));
    }

    // m7-space-battle T451: the bombers go for a big ship 8 km off only when it has lain still for 20 s, and not at once again when it flies
    [Fact]
    public void TheBombersFlyFartherAtWhoLiesStill()
    {
        var v = Seen("Mandate(Thresher*2)", "Barricade", 8, 50);
        var head = new WingHead(0);
        for (int t = 10; t < 210; t += 10) Assert.Empty(Told(head, v, t));
        var orders = Told(head, v, 210);
        Assert.Equal(2, orders.Count);
        Assert.All(orders, o => Assert.True(o.Kind == SpaceOrderKind.Attack && o.Target == v.Ships.First(s => s.Side == 1).Id));
        // one that flies is left alone at that distance
        var flies = v with { Ships = v.Ships.Select(s => s.Side == 0 ? s : s with { Motion = s.Motion with { VX = s.Class.TopSpeed * 1000 / 10 } }).ToImmutableArray() };
        head = new WingHead(0);
        for (int t = 10; t < 500; t += 10) Assert.Empty(Told(head, flies, t));
    }
}
