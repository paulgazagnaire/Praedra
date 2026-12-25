using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>How a fight looks: nobody runs from its own target, small ships fly fast, an escort knows where it belongs. rule: m7-space-battle §8 (Escort), §10.3, §10.6</summary>
public class SpaceWayTests
{
    /// <summary>48 battles of the scene for pictures, each start up to 300 m and 9 degrees off, as in the 100 battles of `sim space fights`.</summary>
    private static readonly Lazy<(SB B, List<(Motion[] Where, int[] Threat, Duty[] Duties)> At)[]> _fights = new(() =>
    {
        var all = new (SB, List<(Motion[], int[], Duty[])>)[48];
        Parallel.For(0, all.Length, k =>
        {
            var scene = Scene("first");
            scene = scene with { Ships = scene.Ships.Select((s, n) => s with { X = s.X + (k * 5 + n * 3) % 8 * 75 * M - 262 * M, Heading = SpaceMath.Wrap(s.Heading + ((k * 3 + n) % 7 - 3) * 3L * Deg) }).ToImmutableArray() };
            var b = SB.Create(scene, With(p => p), (ulong)k + 1);
            var led = new ISpaceCommander[] { new SimpleEnemy(0), new SimpleEnemy(1) };
            var at = new List<(Motion[], int[], Duty[])>();
            while (b.Result == null)
            {
                b.Step(); b.DrainEvents();
                at.Add((b.Ships.Select(s => s.M).ToArray(), b.Ships.Select(s => s.Threat).ToArray(), b.Ships.Select(s => DutyOf(b, s)).ToArray()));
                foreach (var c in led) foreach (var o in c.Think(b.View(c == led[0] ? 0 : 1))) b.Submit(o);
            }
            all[k] = (b, at);
        });
        return all;
    });

    /// <summary>
    /// 48 duels of a Wasp and a Writ among the rocks of the scene, in plain sight, each sent at the other, three minutes. In whole battles a small ship seldom goes for another small one: 1,500 to 7,000
    /// ticks in 48 to 96 battles, and one long spell moves their share by a tenth (over 288 battles it was 17, 21 and 26% for the same rules).
    /// </summary>
    private static readonly Lazy<(SB B, List<(Motion[] Where, int[] Threat, Duty[] Duties)> At)[]> _duels = new(() =>
    {
        var all = new (SB, List<(Motion[], int[], Duty[])>)[48];
        Parallel.For(0, all.Length, k =>
        {
            var b = SB.Create(Scene("first") with { Ships = ImmutableArray.Create(At("Writ", k % 7 * 400 - 1200, -6000, k * 53), At("Wasp", k % 5 * 500 - 1000, 6000, 180 + k * 37)) }, With(p => p with { Fog = false, NoFightTicks = 100_000 }), (ulong)k + 1);
            b.Submit(SpaceOrder.Attack(0, 1)); b.Submit(SpaceOrder.Attack(1, 0));
            var at = new List<(Motion[], int[], Duty[])>();
            while (b.Result == null && b.Tick < 1800)
            {
                b.Step();
                at.Add((b.Ships.Select(s => s.M).ToArray(), b.Ships.Select(s => s.Threat).ToArray(), b.Ships.Select(s => DutyOf(b, s)).ToArray()));
            }
            all[k] = (b, at);
        });
        return all;
    });

    /// <summary>What a small ship is about: hunts a faster ship; goes for the stern of a big one or guards that of its friend against a small enemy; anything else.</summary>
    private enum Duty { Plain, Hunts, Stern }
    private static Duty DutyOf(SB b, SpaceShip s) => s.CurrentOrder switch
    {
        { Kind: SpaceOrderKind.Attack } o => b.Ships[o.Target].Class.TopSpeed > s.Class.TopSpeed ? Duty.Hunts : b.Ships[o.Target].Class.Armoured ? Duty.Stern : Duty.Plain,
        { Kind: SpaceOrderKind.Escort } o when b.Ships[o.Target].Class.Armoured && (s.Threat >= 0 && b.Ships[s.Threat].Class.Small || b.Ships.Any(e => e.Side != s.Side && !e.Gone && e.Class.Small && (e.SeenBy >> s.Side & 1) != 0)) => Duty.Stern,
        _ => Duty.Plain,
    };

    // m7-space-battle T80: further than 75% of its good range from a target that it sees, the Mandate does not fly away from it, but while its nose comes about, or while a rock lies between and
    // it goes round that (§10.12)
    [Fact]
    public void ABigShipDoesNotRunFromItsOwnTarget()
    {
        int away = 0, all = 0, longest = 0;
        for (int v = 0; v < 12; v++)
        {
            // the Rake flies about among the rocks and stays in sight
            var b = Fight(With(p => p with { Guns = false, Fog = false }), (ulong)v, Free(Scene("first")), At("Mandate", -1500 + v * 250, -6000, v * 30), At("Rake", 1500 - v * 250, 5500, 180));
            b.Submit(SpaceOrder.Attack(0, 1));
            b.Submit(SpaceOrder.Move(1, (2000 * M, 1000 * M), (-2000 * M, -1000 * M), (1000 * M, -3000 * M), (0, 4000 * M)));
            var c = b.Ships[0].Class;
            int k = 0;
            for (int t = 0; t < 2400; t++)
            {
                b.Step();
                Motion m = b.Ships[0].M, e = b.Ships[1].M;
                long d = Away(m, e);
                bool flees = d * 100 > c.GoodRangeMm * 75L && ((m.Xmm - e.Xmm) * m.VX + (m.Ymm - e.Ymm) * m.VY) / d * 100 > c.TopSpeed * 2L && !Planner.ComesAbout(m, e)
                    && Routes.Clear(m.Xmm, m.Ymm, e.Xmm, e.Ymm, b.Scene.RockCircles);
                k = flees ? k + 1 : 0; all++; if (flees) away++; longest = Math.Max(longest, k);
            }
        }
        Assert.True(away * 100 <= 2 * all && longest <= 80, $"{away} of {all} ticks, longest {longest}");
    }

    // m7-space-battle T81: sight that blinks changes nothing for an escort; it looks to another enemy only when that one is much nearer; after 30 s without anybody it scouts again
    [Fact]
    public void AnEscortDoesNotChangeItsMindWhenSightBlinks()
    {
        var b = Fight(With(p => p with { Guns = false }), 1, Open, At("Mandate", 0, -3000, 0), At("Writ", 0, -1500, 0), At("Rake", 0, 1500, 180), At("Rake", 0, 7400, 180)); // no Wasp: that one goes for the engines of its friend, and comes first
        b.Submit(SpaceOrder.Escort(1, 0, 90 * Deg));
        SpaceShip one = b.Ships[2], other = b.Ships[3];
        void Put(SpaceShip s, long yM) => s.M = new Motion { X = 0, Y = yM * M * 1000, H = SpaceMath.HalfTurn };
        void Steps(int n, long oneM, long otherM) { for (int k = 0; k < n; k++) { Put(one, oneM); Put(other, otherM); b.Step(); } }
        Steps(20, 1500, 7400);
        Assert.Equal(2, b.Ships[1].Threat);
        Steps(280, 7400, 7400); // out of sight for 28 s
        Assert.Equal(2, b.Ships[1].Threat);
        Steps(280, 1500, 1300); // the other one is a little nearer
        Assert.Equal(2, b.Ships[1].Threat);
        Steps(20, 1500, -500); // and now much nearer
        Assert.Equal(3, b.Ships[1].Threat);
        Steps(330, 7400, 7400);
        Assert.Equal(-1, b.Ships[1].Threat);
    }

    // m7-space-battle T82: from the first enemy seen on the ships without a gun that hurts a shield are on the move: at rest for longer than 10 s in one battle of 48, for
    // 25 s at most. How often they are below half of their speed has a mark for each thing they do, near a stern itself (they keep that one's pace there) none
    [Fact]
    public void SmallShipsDart()
    {
        int longest = 0, stands = 0, atStern = 0, slowThere = 0;
        int[] all = new int[3], slow = new int[3];
        string who = "";
        foreach (var (b, at) in _fights.Value.Concat(_duels.Value))
            foreach (var s in b.Ships.Where(s => s.Class.Small))
            {
                int end = Math.Min(at.Count, new[] { s.Tally.GoneAt, s.EngineHits > 0 ? 0 : int.MaxValue }.Where(t => t >= 0).DefaultIfEmpty(int.MaxValue).Min());
                for (int t = Math.Max(0, b.FirstSight[s.Side]) + 100, k = 0; t < end; t++)
                {
                    long v = at[t].Where[s.Id].Speed;
                    bool there = b.Ships.Any(x => x.Class.Armoured && (x.Tally.GoneAt < 0 || t < x.Tally.GoneAt) && SB.Behind(at[t].Where[x.Id], at[t].Where[s.Id]) && Away(at[t].Where[x.Id], at[t].Where[s.Id]) < 2500 * M);
                    if (there) { atStern++; if (v * 2 < s.Class.TopSpeed) slowThere++; }
                    else { int d = (int)at[t].Duties[s.Id]; all[d]++; if (v * 2 < s.Class.TopSpeed) slow[d]++; }
                    k = v * 50 < s.Class.TopSpeed ? k + 1 : 0;
                    if (k == 101) stands++;
                    if (k > longest) (longest, who) = (k, $"{s.Class.Name} {s.Id} of seed {b.Seed} at {t}");
                }
            }
        string says = $"below half speed: {string.Join(", ", Enum.GetValues<Duty>().Select(d => $"{d} {slow[(int)d]} of {all[(int)d]}"))}, at a stern {slowThere} of {atStern}; {stands} at rest for more than 10 s, the longest {longest}: {who}";
        Assert.True(all.All(n => n > 1_000) && stands <= 1 && longest <= 250, says);
        Assert.True(slow[(int)Duty.Plain] * 100 <= 10 * all[(int)Duty.Plain] && slow[(int)Duty.Hunts] * 100 <= 60 * all[(int)Duty.Hunts] && slow[(int)Duty.Stern] * 100 <= 60 * all[(int)Duty.Stern], says);
    }

    // m7-space-battle T83: a small friend in the way of a big ship that attacks clears its way: from 100 m short of the clear space it takes two quarter turns and a
    // kilometre aside, and the big ship is past in 70 s
    [Fact]
    public void ASmallFriendMakesWay()
    {
        Assert.InRange(Passed(), 0, 700);

        static int Passed()
        {
            // the Writ lies right ahead of the Mandate and is as slow as a ship can be; both attack the Rake
            var b = Fight(With(p => p with { Guns = false, Fog = false }), 1, Open, At("Mandate", 0, -5000, 0), At("Writ", 0, -3900, 180), At("Rake", 0, 4000, 90));
            b.Submit(SpaceOrder.Attack(0, 2));
            b.Submit(SpaceOrder.Escort(1, 0, 0));
            for (int t = 0; t < 3000; t++) { b.Step(); if (b.Ships[0].M.Ymm > -2500 * M) return t; }
            return 3000;
        }
    }
}
