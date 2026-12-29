using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceSpecials;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>A raid that nobody ends: Night Shift on Hard ran into the 20 minutes. The guard ran round the edge, kept there by a field that lets go only when everybody runs, and the ship in its dock cannot; and the last raider fired at that one for ever. rule: m7-space-battle §18.8, §21.8, §31.8</summary>
public class SpaceLostRaidTests
{
    private static readonly SpaceData Foggy = SpaceSpecials.With(p => p with { Guns = false });

    private static SpaceTask Raid(params int[] docked) => new(SpaceTaskKind.Raid, 0, docked.ToImmutableArray(), 100_000_000, 50);

    // m7-space-battle T866: a Writ of the guard goes home, the raiders' Snare keeps it at the edge, and a Tender lies in its dock. That one cannot leave, so it keeps nobody here: 90 s after the Writ was held the field lets it go, and it is
    // gone 15 s later. A Decree that has no order to leave still keeps it here. And for the Tender alone no field has anybody to let go
    [Theory, InlineData("Writ", true), InlineData("Writ+Decree", false), InlineData("", false)]
    public void WhoLiesInItsDockKeepsNobodyHere(string free, bool lets)
    {
        var ships = ImmutableArray.CreateBuilder<SpaceStart>(); ships.Add(At("Tender", 0, 6900, 0)); ships.Add(At("Snare", 5850, 0, 90));
        if (free != "") ships.Add(At("Writ", 0, -5850, 180)); if (free.EndsWith("Decree", StringComparison.Ordinal)) ships.Add(At("Decree", -5000, 0, 270));
        var b = SB.Create(Empty with { Ships = ships.ToImmutable(), Task = Raid(0) }, Foggy, 1, true, true);
        b.Submit(SpaceOrder.Field(1, FieldSwitch.On)); if (free != "") b.Submit(SpaceOrder.Retreat(2));
        int held = -1;
        while (b.Tick < 3000 && (free == "" || !b.Ships[2].Gone)) { b.Step(); if (held < 0 && free != "" && b.Ships[2].JumpHeld == JumpHold.Field) held = b.Tick; }
        Assert.Equal(free != "", held > 0);
        Assert.Equal(lets, b.DrainEvents().OfType<SideTrapped>().Any(e => e.Outrun));
        if (lets) Assert.InRange(b.Tick - held, Foggy.Params.FieldOutrunTicks + Foggy.Params.JumpTicks, Foggy.Params.FieldOutrunTicks + Foggy.Params.JumpTicks + 3);
        else if (free != "") Assert.False(b.Ships[2].Gone);
    }

    // m7-space-battle T867: the simple leader came for Tenders in their dock and his Rakes are dead: he wins only when nobody of the guard is left. A Snare and a Mule are at it for a quarter of an hour and get one Tender down to a fifth: too
    // slow, so 15 minutes after the start they go home, and the Barge without a gun with them. A Grudge is quick enough: he stays and wins in the seventeenth minute
    [Theory, InlineData("Snare+Mule", 9000), InlineData("Grudge", -1)]
    public void ALostRaidThatIsTooSlowGoesHome(string raid, int home)
    {
        var (b, went) = Raids(With(p => p), raid, "Tender+Writ+Writ", 50, 1, b => { foreach (var r in b.Ships.Where(s => s.Class.Name == "Rake")) r.Hull = 0; });
        Assert.Equal(home, went);
        Assert.Equal((home > 0 ? 0 : 1, home > 0 ? SpaceEndReason.Task : SpaceEndReason.Destroyed), (b.Result?.Winner, b.Result?.Reason));
    }

    // m7-space-battle T868: the same with a time of ten minutes, so he looks at five. A lost raid that a Snare alone cannot end goes home then, also when nobody of the guard is in sight; and he knows what he did to a Tender he no longer sees:
    // for one that is more than half gone he stays a while. Who has a little more than the half left (66 of 126) stays, a little less (66 of 136) goes; a raid that came for less stays longer. The guard's own leader never goes for this. And a Snare whose
    // jump drive is broken stays at the Tender while the Barge goes
    [Theory, InlineData("Snare", "", 50, 1, 3000), InlineData("Snare", "unseen", 50, 1, 3000), InlineData("Snare", "unseen, half gone", 50, 1, -1), InlineData("Snare", "one Rake", 50, 1, -1), InlineData("Snare+Mule", "one Rake and the Mule", 50, 1, 3000),
     InlineData("Snare", "", 30, 1, -1), InlineData("Snare", "", 50, 0, -1), InlineData("Snare", "no jump", 50, 1, 3000)]
    public void WhoGoesHomeFromALostRaid(string raid, string how, int home, int side, int at)
    {
        bool one = how.StartsWith("one Rake", StringComparison.Ordinal);
        var (b, went) = Raids(With(p => p with { TickCap = 6000 }), raid, side == 0 ? "Tender+Warrant+Decree+Decree" : "Tender", home, side, b =>
        {
            foreach (var s in b.Ships.Where(s => s.Class.Name is "Rake" or "Mule" or "Decree")) s.Hull = 0;
            if (how == "no jump") b.Ships.First(s => s.Class.Name == "Snare").Systems[(int)SpaceSystem.Jump] = SpaceDamage.Broken;
        }, one ? 1 : 2, how.StartsWith("unseen", StringComparison.Ordinal) ? 2970 : -1, how.EndsWith("gone", StringComparison.Ordinal), how.EndsWith("gone", StringComparison.Ordinal) ? 3100 : int.MaxValue);
        Assert.Equal(at, went);
        var snare = b.Ships.First(s => s.Class.Name == "Snare");
        if (how == "no jump") Assert.Equal((SpaceOrderKind.Attack, 0, false), (snare.Order!.Kind, snare.Order.Target, snare.Gone));
        Assert.Equal(at > 0, b.Ships.First(s => s.Class.Name == "Barge").Gone);
    }

    private static SpaceData With(Func<SpaceParams, SpaceParams> how) { string root = Path.Combine(TestData.RepoRoot, "data"); return SpaceData.Load(root, how(SpaceParams.Load(Path.Combine(root, "design")))); }

    /// <summary>A raid on Tenders in their dock, one side led by the simple leader, until the end; and when the first of his ships was sent home. <paramref name="blind"/>: at that tick his ships stand far off, so that nobody of the guard is in sight; <paramref name="half"/>: he saw the Tender more than half gone before.</summary>
    private static (SB Battle, int Went) Raids(SpaceData data, string raid, string guard, int home, int side, Action<SB> at, int rakes = 2, int blind = -1, bool half = false, int last = int.MaxValue)
    {
        string[] g = guard.Split('+'), r = raid.Split('+');
        var ships = g.Select((n, i) => At(n, -3000 + 1500 * i, 5000, 90)).Concat(r.Select((n, i) => At(n, 1200 * i, 1500, 0))).Concat(Enumerable.Range(0, rakes).Select(i => At("Rake", -2000 + 4000 * i, -7050, 180))).Append(At("Barge", 0, -7000, 180));
        var b = SB.Create(Empty with { Ships = ships.ToImmutableArray(), Task = new(SpaceTaskKind.Raid, 0, Enumerable.Range(0, g.Length).Where(i => g[i] == "Tender").ToImmutableArray(), 100_000_000, home) }, data, 1, true, true);
        var leads = new SimpleEnemy(side); int went = -1;
        b.Step(); at(b);
        while (b.Result == null && b.Tick < last)
        {
            b.Step(); if (half && b.Tick == blind - 10) (b.Ships[0].Hull, b.Ships[0].Shield) = (400_000, 0);
            if (b.Tick == blind) foreach (var s in b.Ships.Where(s => s.Side == 1 && s.Class.Name != "Barge")) (s.M, s.Plan, s.Order) = (s.M with { X = 0, Y = -6_000_000_000 }, null, null);
            if (blind > 0 && b.Tick == blind + 29) Assert.DoesNotContain(b.View(side).Ships, s => s.Side == 0);
            foreach (var o in leads.Think(b.View(side))) { if (went < 0 && o.Kind == SpaceOrderKind.Retreat) went = b.Tick; b.Submit(o); }
        }
        return (b, went);
    }
}
