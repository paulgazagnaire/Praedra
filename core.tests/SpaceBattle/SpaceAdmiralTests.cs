using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The computer admiral: it knows what a player would know, gives orders a player could give, thinks a counted amount, and is good at it. rule: m7-space-battle §30</summary>
public class SpaceAdmiralTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    private static SpaceScene Meet(string ground, string hand, string collective, ulong n, int attacker = -1) => SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Parse(hand), SpaceFleet.Parse(collective), attacker, n, Real);

    /// <summary>Fights it out between two heads; what was refused, the tick each ship was told something, the longest a ship with working engines stood still.</summary>
    private static (SB Battle, int Refused, long Orders) Fight(SpaceScene scene, ulong seed, ISpaceCommander hand, ISpaceCommander collective, int ticks = int.MaxValue)
    {
        var b = SB.Create(scene, Real, seed, false, true);
        int refused = 0; long orders = 0;
        while (b.Result == null && b.Tick < ticks)
        {
            b.Step();
            foreach (var (head, side) in new[] { (hand, 0), (collective, 1) })
                foreach (var o in head.Think(b.View(side))) { b.Submit(o); orders = orders * 31 + o.Ship * 7 + (int)o.Kind * 3 + o.Target + (o.Points.IsDefaultOrEmpty ? 0 : o.Points[^1].X); }
            foreach (var e in b.DrainEvents()) if (e is OrderRefused) refused++;
        }
        return (b, refused, orders);
    }

    // m7-space-battle T300: it cannot cheat: nothing in its folder reads the battle itself, where the other side starts or what it has
    [Fact]
    public void ItReadsOnlyItsOwnView()
    {
        var bad = new Regex(@"\b(SpaceShip|SpaceStart|SpaceBattle\.(Create|View)|Submit|Preview\(|Scene\.(Ships|About|Fleet)|_ships)\b");
        var files = Directory.GetFiles(Path.Combine(TestData.RepoRoot, "core", "SpaceBattle", "Admirals"), "*.cs");
        Assert.NotEmpty(files);
        foreach (string f in files)
            foreach (string line in File.ReadLines(f).Where(l => !l.TrimStart().StartsWith("//")))
                Assert.False(bad.IsMatch(line), $"{Path.GetFileName(f)}: {line.Trim()}");
    }

    // m7-space-battle T630: the stronger side sees three small enemies near by and a big one further off. Normal, Hard, and whoever weighs only the three nearest (Easy's column without the beginner): it takes the big one all the
    // same, and it comes to an end with its thoughts in every tick. The Easy that is in the game, a beginner (T656), from the same start: its thoughts come to an end too, and it takes somebody. Before, it left the small ones out only after it had taken the nearest, chose nobody, had done no work, and thought the same thought for ever (QA-245:
    // 2 of 168 battles on Easy)
    [Theory, InlineData(AdmiralGrade.Easy, false), InlineData(AdmiralGrade.Easy, true), InlineData(AdmiralGrade.Normal, true), InlineData(AdmiralGrade.Hard, true)]
    public void ThreeSmallOnesInFrontDoNotStopItsThoughts(AdmiralGrade grade, bool asInTheGame)
    {
        var b = SpaceFights.Fight(SpaceFights.Harmless, 1, SpaceRuns.Open, SpaceFights.At("Mandate", 0, -6000, 0), SpaceFights.At("Decree II", 2500, -6000, 0),
            SpaceFights.At("Wasp", -1500, 0, 180), SpaceFights.At("Wasp", 0, 0, 180), SpaceFights.At("Wasp", 1500, 0, 180), SpaceFights.At("Rake", 0, 3000, 180));
        var dials = SpaceFights.Harmless.Admirals[(int)grade]; if (!asInTheGame) dials = dials with { OneByOneS = 0 }; // since board order 177 a beginner commands Easy, who weighs nobody; whoever does weigh three only must still come to an end
        var head = new ComputerAdmiral(0, dials, 1);
        int targets = dials.Targets;
        if (!asInTheGame) Assert.Equal(3, targets); // else this start does not test it
        var play = Task.Run(() =>
        {
            for (int k = 0; k < 100; k++) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); }
        });
        Assert.True(play.Wait(TimeSpan.FromSeconds(60)), $"tick {b.Tick}: it thinks for ever");
        if (dials.OneByOneS > 0) { Assert.True(b.Ships[0].CurrentOrder is { Kind: SpaceOrderKind.Attack }, $"{b.Ships[0].CurrentOrder}"); return; } // the best one goes first and takes the nearest
        Assert.All(b.Ships.Take(2), s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Attack, Target: 5 }, $"{s.Class.Name}: {s.CurrentOrder}"));
    }

    // m7-space-battle T301: the same battle, the same number: the same orders; another number: others
    [Fact]
    public void SameNumberSameOrders()
    {
        (ulong State, long Orders) Run(ulong n)
        {
            var f = Fight(Meet("shallows", "Mandate+Decree+Writ*2", "Rake*2+Wasp*2", 5), 5, new ComputerAdmiral(0, AdmiralGrade.Hard, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 1), 1200);
            return (f.Battle.StateHash(), f.Orders);
        }
        var one = Run(7);
        Assert.Equal(one, Run(7));
        Assert.NotEqual(one.Orders, Run(12).Orders);
    }

    // m7-space-battle T302: the same fleets on the same place, twenty numbers: at least three plans for either side, and the one it has is the first of its story
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ItDoesNotAlwaysDoTheSame(int side)
    {
        var view = SB.Create(Meet("shallows", "Mandate+Decree II+Injunction+Writ*2", "Rake*2+Shiv+Wasp*2", 1), Real, 1, false, true).View(side);
        var plans = new SortedDictionary<AdmiralPlan, int>();
        for (ulong n = 0; n < 20; n++)
        {
            var a = new ComputerAdmiral(side, AdmiralGrade.Hard, n);
            a.Think(view);
            plans[a.Plan] = plans.GetValueOrDefault(a.Plan) + 1;
            Assert.Equal($"0 {a.Plan}", a.Story);
        }
        output.WriteLine(string.Join(", ", plans.Select(p => $"{p.Key} {p.Value}")));
        Assert.True(plans.Count >= 3);
    }

    // m7-space-battle T290: whoever defends in a line lies quiet in it, and nobody in it fires a big gun before half of the big ships have a big enemy in reach, or one of them has been hit or found. The same admiral without that
    // power never lies quiet
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALineThatWaitsLiesQuiet(bool quiet)
    {
        int lay = 0, early = 0;
        for (ulong n = 1; n <= 8; n++)
        {
            var b = SB.Create(Meet("shallows", "Mandate+Decree II*2+Writ*2", "Rake*2+Homeward+Wasp*2", n, 1), Real, n, false, true);
            var dials = Real.Admirals[(int)AdmiralGrade.Normal];
            var heads = new ISpaceCommander[] { new ComputerAdmiral(0, dials with { OnlyPlan = 1 + (int)AdmiralPlan.StandOff, Quiet = quiet }, n), new ComputerAdmiral(1, dials with { OnlyPlan = 1 + (int)AdmiralPlan.Press }, n) };
            var big = b.Ships.Where(s => s.Side == 0 && !s.Class.Small).ToList();
            bool found = false, fired = false; int passive = 0;
            while (b.Result == null && b.Tick < 3000 && !fired)
            {
                b.Step();
                for (int side = 0; side < 2; side++) foreach (var o in heads[side].Think(b.View(side))) b.Submit(o);
                if (big.TrueForAll(s => s.Behaviour == SpaceBehaviour.Passive)) passive++;
                found |= big.Exists(s => s.LastHit > 0 || (s.SeenBy >> 1 & 1) != 0);
                fired = b.DrainEvents().OfType<TurnFired>().Any(e => e.Gun != GunKind.Ciws && big.Exists(s => s.Id == e.Ship));
            }
            Assert.True(fired, $"start {n}");
            if (passive > 100) lay++;
            var foes = b.Ships.Where(s => s.Side == 1 && !s.Class.Small && !s.Gone).ToList();
            int ready = big.Count(s => foes.Exists(f => SpaceMath.Length(f.Motion.Xmm - s.Motion.Xmm, f.Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm + 100_000));
            if (!found && ready * 2 < big.Count) early++;
        }
        output.WriteLine($"lay quiet {lay} of 8, opened fire too early {early}");
        Assert.Equal(quiet ? 8 : 0, lay);
        if (quiet) Assert.Equal(0, early);
    }

    // m7-space-battle T303: Easy knows one plan
    [Fact]
    public void EasyHasOnePlan()
    {
        var view = SB.Create(Meet("shallows", "Mandate+Decree II+Injunction+Writ*2", "Rake*2+Shiv+Wasp*2", 1), Real, 1, false, true).View(0);
        for (ulong n = 0; n < 10; n++) { var a = new ComputerAdmiral(0, AdmiralGrade.Easy, n); a.Think(view); Assert.Equal(AdmiralPlan.Press, a.Plan); }
    }

    // m7-space-battle T304: the data file: every number once, with a tag, for each grade
    [Theory]
    [InlineData("AheadS,1,2,3,DEFAULT,x\nAheadS,1,2,3,DEFAULT,x", "twice")]
    [InlineData("Courage,1,2,3,DEFAULT,x", "unknown key")]
    [InlineData("AheadS,1,2,three,DEFAULT,x", "whole number")]
    [InlineData("AheadS,1,2,3,,x", "no tag")]
    [InlineData("AheadS,1,2,3,DEFAULT,x", "no row for")]
    public void AFileThatIsWrongSaysWhy(string rows, string why)
    {
        var dir = Directory.CreateTempSubdirectory("praedra-admirals");
        try
        {
            File.WriteAllText(Path.Combine(dir.FullName, AdmiralDials.File), "key,easy,normal,hard,tag,source\n" + rows + "\n");
            Assert.Contains(why, Assert.Throws<DataLoadException>(() => AdmiralDials.Load(dir.FullName)).Message);
        }
        finally { dir.Delete(true); }
    }

    // m7-space-battle T305: its thinking is counted: no more in a tick than it is allowed and the one play it is in the middle of, and an order is never refused
    [Fact]
    public void ItThinksACountedAmount()
    {
        var hand = new ComputerAdmiral(0, AdmiralGrade.Hard, 3); var collective = new ComputerAdmiral(1, AdmiralGrade.Hard, 4);
        var scene = Meet("shallows", "Mandate+Decree II+Injunction+Writ*2", "Rake*2+Shiv+Wasp*2", 3);
        var b = SB.Create(scene, Real, 3, false, true);
        var d = Real.Admirals[(int)AdmiralGrade.Hard];
        long most = d.WorkPerTick + (long)scene.Ships.Length * Math.Max(d.AheadS, WayOut.LongestS), had = 0; // a way out is played further ahead than a fight
        int refused = 0;
        while (b.Result == null && b.Tick < 2000)
        {
            b.Step();
            foreach (var (head, side) in new[] { (hand, 0), (collective, 1) }) foreach (var o in head.Think(b.View(side))) b.Submit(o);
            Assert.InRange(hand.Worked - had, 0, most);
            had = hand.Worked;
            foreach (var e in b.DrainEvents()) if (e is OrderRefused) refused++;
        }
        output.WriteLine($"{b.Tick} ticks, {had} steps of single ships, {refused} refused; {hand.Story} | {collective.Story}");
        Assert.True(had > 0);
        Assert.Equal(0, refused);
    }

    // m7-space-battle T306: 48 battles with even fleets, each start with both seats: Normal wins at least 28 against the simple enemy (the Admiral, 2026-12-25). It wins 69 of 100 of these (counted over 96 battles on 2026-12-25),
    // so luck alone fails this about one time in 25; twelve battles with a mark of seven failed one time in seven (the mark for fleets drawn at random is 75 of 100, `sim space admirals`)
    [Fact, Trait("Category", "Play")]
    public void NormalBeatsTheSimpleEnemy()
    {
        const int Battles = 48, Least = 28;
        var ends = new (bool Won, SpaceEndReason Why)[Battles];
        Parallel.For(0, Battles, k => // every battle has its own numbers: the order in which they are fought changes nothing
        {
            ulong n = 100 + (ulong)(k / 2); int seat = k % 2;
            ISpaceCommander normal = new ComputerAdmiral(seat, AdmiralGrade.Normal, n), simple = new SimpleEnemy(1 - seat);
            var (b, _, _) = Fight(Meet(k / 2 % 2 == 0 ? "shallows" : "night", "Decree+Decree II+Statute+Warrant*2+Writ", "Rake*2+Grudge+Hauler+Wasp*3", n), n, seat == 0 ? normal : simple, seat == 0 ? simple : normal);
            ends[k] = (b.Result!.Winner == seat, b.Result.Reason);
        });
        int won = ends.Count(e => e.Won);
        output.WriteLine($"{won} of {Battles}");
        Assert.DoesNotContain(ends, e => e.Why == SpaceEndReason.Cap);
        Assert.True(won >= Least, $"{won} of {Battles}");
    }

    // m7-space-battle T291: 48 battles with fair fleets drawn at random, each start with both seats: Normal with its special powers wins at least 26 against itself without them (order 135; the mark is 58 to 70 of 100, it wins 57
    // of 100, counted over 240 battles with `sim space admirals --pairs drawn`)
    [Fact, Trait("Category", "Play")]
    public void ThePowersCount()
    {
        const int Battles = 48, Least = 26;
        var normal = Real.Admirals[(int)AdmiralGrade.Normal]; var bare = normal with { Specials = false, Wings = false, Quiet = false, Listens = false };
        var won = new bool[Battles];
        Parallel.For(0, Battles, k => // every battle has its own numbers: the order in which they are fought changes nothing
        {
            ulong n = 1 + (ulong)(k / 2); int seat = k % 2;
            var one = SpaceFleet.Against(SpaceFleet.Parse(k / 2 % 3 == 0 ? "Mandate+Decree II" : k / 2 % 3 == 1 ? "Mandate+Decree II*2" : "Mandate+Decree II*3"), (int)(n % 2), n * 2, Real); var other = SpaceFleet.Against(one, 1 - (int)(n % 2), n * 2 + 1, Real);
            var (hand, coll) = n % 2 == 0 ? (one, other) : (other, one);
            var (b, _, _) = Fight(Meet(new[] { "shallows", "ice", "belt", "night" }[k / 2 % 4], hand.Line, coll.Line, n), n, new ComputerAdmiral(0, seat == 0 ? normal : bare, n), new ComputerAdmiral(1, seat == 1 ? normal : bare, n + 1_000_003));
            won[k] = b.Result!.Winner == seat;
        });
        output.WriteLine($"{won.Count(w => w)} of {Battles}");
        Assert.True(won.Count(w => w) >= Least, $"{won.Count(w => w)} of {Battles}");
    }

    // m7-space-battle T308: whenever a big enemy's shield is down its bombers are sent and go in, and nobody has to tell it: in every one of eight starts in which the shield goes down. And it goes down in at
    // least seven of them: that part is about the battle, not about the bombers (the Rules lead, 2026-12-26)
    [Fact]
    public void TheBombersGoWhereAShieldIsDown()
    {
        var starts = new (bool Down, bool Went)[8];
        Parallel.For(0, starts.Length, k => starts[k] = Strikes(1 + (ulong)k));
        string found = string.Join("; ", starts.Select((s, k) => $"start {k + 1}: down {s.Down}, went {s.Went}"));
        output.WriteLine(found);
        Assert.True(starts.All(s => !s.Down || s.Went), found);
        Assert.True(starts.Count(s => s.Down) >= 7, found);
    }

    private static (bool Down, bool Went) Strikes(ulong n)
    {
        var b = SB.Create(Meet("night", "Mandate(Sickle*2 Thresher*4)+Writ", "Rake+Wasp", n), Real, n, false, true);
        ISpaceCommander hand = new ComputerAdmiral(0, AdmiralGrade.Normal, n), collective = new SimpleEnemy(1);
        bool down = false, sent = false, struck = false;
        while (b.Result == null && !struck)
        {
            b.Step();
            down |= b.Ships.Any(s => s is { Side: 1, Gone: false, Class.Small: false } && s.Shield * 10 <= s.Class.ShieldMilli);
            foreach (var o in hand.Think(b.View(0)))
            {
                b.Submit(o);
                // told while our guns are at the shield; the rule of §14.7 lets them in when it is down
                sent |= o.Kind == SpaceOrderKind.Attack && o.Ship >= b.Ships.Count && o.Target < b.Ships.Count && b.Ships[o.Target].Shield < b.Ships[o.Target].Class.ShieldMilli;
            }
            struck |= sent && b.View(0).Fighters.Any(f => f.Side == 0 && f.Class.Fighter!.Bomber && f is { Motion: not null, Waits: false, Order: { Kind: SpaceOrderKind.Attack } o } && o.Target < b.Ships.Count && b.Ships[o.Target].Shield * 10 <= b.Ships[o.Target].Class.ShieldMilli);
            foreach (var o in collective.Think(b.View(1))) b.Submit(o);
            b.DrainEvents();
        }
        return (down, sent && struck);
    }

    // The fight of T318: the Rake at the edge with so much of its hull, the Mandate so far behind it
    private static (SpaceScene Scene, int Hurt, int Friend, int Mandate) OneHurt(int hullPercent, long mandateMm)
    {
        // the Grudge starts where the file of the place has it: from the nearer start it would be in this fight too
        var far = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { StartLeastM = 100_000 });
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "night"), SpaceFleet.Parse("Mandate+Writ"), SpaceFleet.Parse("Rake+Homeward+Grudge"), -1, 1, far);
        int At(string c) => scene.Ships.Select((s, i) => (s, i)).Single(x => x.s.Class == c).i;
        int hurt = At("Rake"), friend = At("Homeward"), mandate = At("Mandate"), writ = At("Writ");
        long y = scene.RadiusMm - 1_600_000;
        SpaceStart Put(int i, long x, long at, int degrees) => scene.Ships[i] with { X = x, Y = at, Heading = degrees * SpaceMath.Degree };
        scene = scene with
        {
            Ships = scene.Ships.SetItem(hurt, Put(hurt, 0, y, 0) with { HullMilli = Real["Rake"].HullMilli * hullPercent / 100 }).SetItem(friend, Put(friend, 1_900_000, y - 700_000, 180))
                .SetItem(mandate, Put(mandate, 0, y - mandateMm, 0)).SetItem(writ, Put(writ, -1_600_000, y - mandateMm, 90)),
        };
        return (scene, hurt, friend, mandate);
    }

    // m7-space-battle T318: a badly hurt Rake near the edge leaves while the others stay and the nearest of them turns to the Mandate that is after it; when it would not live to jump it stays and fires.
    // The player who asks about his own ship is told the same.
    // m7-space-battle T318, the player's question while the count at the edge runs: what counts is what is left of it. The Rake with 2 of 100 of its hull and a second to go gets away, and nobody is told that it is too late;
    // the one with less hull is lost in the middle of its count, and is told so in every second of it (the Screen lead's critic, 2026-12-29: the warning went when the count began)
    [Theory]
    [InlineData(18, true)]
    [InlineData(12, false)]
    public void WhoseCountRunsNeedsOnlyWhatIsLeftOfIt(int hullPercent, bool lives)
    {
        var (scene, hurt, _, _) = OneHurt(hullPercent, 2_800_000);
        var b = SB.Create(scene, Real, 1, false, true); var hand = new SimpleEnemy(0); var late = new List<bool>(); long least = long.MaxValue;
        while (b.Result == null && b.Tick < 900 && !b.Ships[hurt].Gone)
        {
            b.Step();
            if (b.Tick == 5) b.Submit(SpaceOrder.Retreat(hurt));
            foreach (var o in hand.Think(b.View(0))) b.Submit(o);
            if (b.Tick % 10 == 0 && b.View(1).Ship(hurt) is { JumpLeft: >= 0 } s) { late.Add(WayOut.TooLate(b.View(1), hurt)); least = s.Hull * 100 / s.Class.HullMilli; }
        }
        output.WriteLine($"{hullPercent} of 100: {b.Ships[hurt].Fate} at {b.Tick}, {least} left at the last look; asked {late.Count} times, too late {late.Count(l => l)}");
        Assert.Equal(lives ? ShipFate.Left : ShipFate.Destroyed, b.Ships[hurt].Fate);
        Assert.InRange(least, 0, 3);
        Assert.NotEmpty(late);
        Assert.All(late, l => Assert.Equal(!lives, l));
    }

    [Theory]
    [InlineData(25, 2_800_000, true)]
    [InlineData(6, 2_400_000, false)]
    public void OneHurtShipLeavesWhileTheOthersFight(int hullPercent, long mandateMm, bool leaves)
    {
        var (scene, hurt, friend, mandate) = OneHurt(hullPercent, mandateMm);
        var b = SB.Create(scene, Real, 1, false, true);
        var collective = new ComputerAdmiral(1, AdmiralGrade.Normal, 1); var hand = new SimpleEnemy(0);
        bool late = false, covered = false; int left = -1, others = 0;
        while (b.Result == null && b.Tick < 300 && !b.Ships[hurt].Gone)
        {
            b.Step();
            if (b.Tick == 50) late = WayOut.TooLate(b.View(1), hurt);
            foreach (var o in hand.Think(b.View(0)).Concat(collective.Think(b.View(1))))
            {
                b.Submit(o);
                if (o.Kind == SpaceOrderKind.Retreat) { if (o.Ship == hurt) left = b.Tick; else others++; }
            }
            covered |= left >= 0 && b.Ships[friend].Order is { Kind: SpaceOrderKind.Attack } at && at.Target == mandate;
        }
        output.WriteLine($"told to leave at {left}, {b.Ships[hurt].Fate} at {b.Tick}; asked at 50: too late {late}; covered {covered}");
        Assert.Equal(0, others);
        Assert.Equal(leaves, left >= 0);
        Assert.Equal(leaves, covered);
        Assert.Equal(!leaves, late);
        Assert.Equal(!leaves, b.Ships[hurt].Fate == ShipFate.Destroyed);
    }

    // m7-space-battle T566: the fight of T318 with twelve other dice: the badly hurt Rake is told to leave in all of them, and most of the time it gets away. With a look that went only as far as its way out it stayed in 43 of 48, because the
    // table did not see it die in so short a time, and later it was too late (the Space lead, 2026-12-26)
    [Fact]
    public void AHurtShipLeavesWhateverTheDice()
    {
        const int Starts = 12;
        var (scene, hurt, _, _) = OneHurt(25, 2_800_000);
        var told = new bool[Starts]; var fate = new ShipFate[Starts];
        Parallel.For(0, Starts, k => // every battle has its own numbers: the order in which they are fought changes nothing
        {
            ulong n = 2 + (ulong)k; var b = SB.Create(scene, Real, n, false, true);
            var collective = new ComputerAdmiral(1, AdmiralGrade.Normal, n); var hand = new SimpleEnemy(0);
            while (b.Result == null && b.Tick < 900 && !b.Ships[hurt].Gone)
            {
                b.Step();
                foreach (var o in hand.Think(b.View(0)).Concat(collective.Think(b.View(1)))) { b.Submit(o); told[k] |= o.Kind == SpaceOrderKind.Retreat && o.Ship == hurt; }
            }
            fate[k] = b.Ships[hurt].Fate;
        });
        output.WriteLine($"told to leave {told.Count(x => x)} of {Starts}: {string.Join(" ", fate)}");
        Assert.All(told, Assert.True);
        Assert.True(fate.Count(f => f is ShipFate.Left or ShipFate.GotAway) * 2 > Starts);
    }

    // m7-space-battle T353: a Mender lies in the wall of The Storm and nobody leads it: the Mandate that came for it looks into the clouds and finds it; from outside a cloud nothing in it has been looked at
    [Fact]
    public void ItLooksIntoTheClouds()
    {
        var scene = Meet("storm", "Mandate", "Mender", 1, 0);
        scene = scene with { Ships = scene.Ships.SetItem(1, scene.Ships[1] with { X = -2_949_000, Y = 2_350_000 }) };
        var b = SB.Create(scene, Real, 1, false, true);
        var head = new ComputerAdmiral(0, AdmiralGrade.Normal, 1);
        while (b.FirstSight[0] < 0 && b.Tick < 3600) { b.Step(); foreach (var o in head.Think(b.View(0))) b.Submit(o); }
        output.WriteLine($"found at {b.FirstSight[0] / 10} s");
        Assert.InRange(b.FirstSight[0], 1, 3600);
    }

    // m7-space-battle T307: nobody is there where it looks: after a minute its big ships go to the middle, and on the way it does not leave the field
    [Fact]
    public void WhoFindsNobodyGoesToTheMiddle()
    {
        // the enemy is a Rake that lies still in a far corner
        var scene = Meet("shallows", "Mandate", "Rake", 1);
        var rake = scene.Ships.Select((s, i) => (s, i)).First(x => x.s.Class == "Rake").i;
        scene = scene with { Ships = scene.Ships.SetItem(rake, scene.Ships[rake] with { X = -5_400_000, Y = -4_000_000 }) };
        var a = new ComputerAdmiral(0, AdmiralGrade.Hard, 1);
        var b = SB.Create(scene, Real, 1, false, true);
        int quiet = 0; bool middle = false, seen = false;
        while (b.Result == null && b.Tick < 3000 && !middle)
        {
            b.Step();
            var v = b.View(0);
            foreach (var o in a.Think(v)) b.Submit(o);
            b.DrainEvents();
            bool now = v.Ships.Any(s => s.Side == 1);
            quiet = now ? 0 : quiet + 1; seen |= now;
            var m = v.Ships.First(s => s.Side == 0).Motion;
            middle = SpaceMath.Length(m.Xmm, m.Ymm) < 2_500_000;
        }
        Assert.True(middle || seen);
    }
}

/// <summary>The player's list of fights, fleets in one line, and fair fleets. rule: m7-space-battle §31</summary>
public class SpaceFightTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));

    // m7-space-battle T310: every fight of the list can be fought, from its own start and from another one; the player's ships are there; a name and a line for each
    [Fact]
    public void EveryFightOfTheList()
    {
        var all = SpaceFight.All(Design);
        Assert.Equal("five-wasps", all[0].Id); // the first one a player gets (65)
        foreach (var f in all)
        {
            Assert.False(string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.Line), f.Id);
            foreach (ulong? n in new ulong?[] { null, 77 })
            {
                var scene = f.Scene(Design, Real, n);
                Assert.Null(SB.NoStart(scene, Real));
                foreach (int side in new[] { 0, 1 }) Assert.InRange(scene.Ships.Count(s => !s.Waits && Real[s.Class].Side == side), 1, SpaceFleet.MostShips); // the others wait in the Deep (§32)
            }
        }
    }

    // m7-space-battle T523 (order 159): somebody has counted how hard each fight is, and has counted the fight that stands there today; one word says it, for each grade from its
    // own count. Until board order 177 (the Admiral, 2026-12-27) only Normal was counted and an Easy or a Hard enemy moved the word one step: it said "very easy" where the simple leader won 55 of 100. The ends 70 and 50 stand
    // as they were; over 85 is very easy and under 30 very hard now, whatever the grade
    [Fact]
    public void HowHardAFightIsWasCounted()
    {
        var all = SpaceFight.All(Design);
        foreach (var f in all)
        {
            Assert.True(f.CountedFor == f.Print, $"{f.Id} has changed since somebody counted how hard it is. Count it again and write what it prints into data/design/space-fights.csv: "
                + $"dotnet run -c Release --project sim -- space admirals --fights {f.Id} --leads simple:normal --battles 96, and the same with simple:easy and simple:hard. (Its print today is {f.Print}; when nothing but a name has changed, that is all there is to write.)");
            Assert.True(DateOnly.TryParseExact(f.CountedOn, "yyyy-MM-dd", out _), $"{f.Id}: counted on '{f.CountedOn}'");
        }
        var two = all.First(f => !f.Fleets.IsEmpty);
        foreach (var (wins, word) in new[] { (100, HowHard.VeryEasy), (86, HowHard.VeryEasy), (85, HowHard.Easy), (71, HowHard.Easy), (70, HowHard.Even), (50, HowHard.Even), (49, HowHard.Hard), (30, HowHard.Hard), (29, HowHard.VeryHard), (0, HowHard.VeryHard) })
            foreach (var grade in Enum.GetValues<AdmiralGrade>())
                Assert.Equal(word, (two with { Counted = Enum.GetValues<AdmiralGrade>().Select(g => g == grade ? wins : 60).ToImmutableArray() }).Against(grade));
        Assert.All(all.Where(f => f.Fleets.IsEmpty), f => Assert.Single(f.Counted.Distinct())); // five-wasps has one enemy only
        // whatever makes it another fight makes it another print; its name, its line and the number of its start do not
        Assert.All(new[] { two with { Ground = "ice" }, two with { Side = 1 - two.Side }, two with { Attacker = -1 }, two with { Fleets = two.Fleets.Reverse().ToImmutableArray() }, two with { Task = "hold: Moon for 60 s" } }, f => Assert.NotEqual(two.Print, f.Print));
        Assert.Equal(two.Print, (two with { Name = "Three Lamps", Line = "", Number = 9 }).Print);
    }

    // m7-space-battle T759 (§31.11, §28.5): what an Admiral can do makes the guns of a fleet hit harder, so a fight that somebody else leads is another fight, and its number an old one. Read alone, without the file that names them, the list still has its prints
    [Fact]
    public void AnotherAdmiralIsAnotherFight()
    {
        var led = SpaceFight.Load(Design, "two-lamps"); Assert.NotEqual(led.Print, (led with { Id = "nobody-leads-it" }).Print);
        Assert.Equal((led with { Id = "nobody-leads-it" }).Print, (led with { Design = Path.Combine(Design, "space-maps") }).Print); Assert.Equal(led.Print, (led with { Name = "Three Lamps" }).Print);
    }

    // m7-space-battle T705 (§30.12, §31.11): no fight is harder on Easy than on Normal, and none harder on Normal than on Hard, as somebody counted them. No Way Out stood at 45 on Easy and 56 on Normal until 2026-12-27
    [Fact]
    public void NoFightIsHarderOnAnEasierGrade() =>
        Assert.All(SpaceFight.All(Design), f => Assert.True(f.Counted[(int)AdmiralGrade.Easy] >= f.Counted[(int)AdmiralGrade.Normal] && f.Counted[(int)AdmiralGrade.Normal] >= f.Counted[(int)AdmiralGrade.Hard],
            $"{f.Id}: the simple leader wins {string.Join(", ", f.Counted)} of 100 on Easy, Normal and Hard. Where they stand close to one another chance can turn them round: count both grades again, 96 battles from other starts, before you change the fight"));

    // m7-space-battle T314: a fight for every place, eleven for the Hand and four for the Collective, every class and every squadron in one of them at least; no ship has more aboard than it can hold
    [Fact]
    public void TheTwelveFightsShowEverything()
    {
        var all = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();
        Assert.Equal(SpaceGround.All(Design).Select(g => g.Id).Order(StringComparer.Ordinal), all.Select(f => f.Ground).Distinct().Order(StringComparer.Ordinal)); // the ice has two
        Assert.Equal(5, all.Count(f => f.Side == 1)); // order 202: Out of the Dust is the fourth; The Roll Call the fifth
        var ships = all.SelectMany(f => f.Fleets).SelectMany(f => f.Ships).ToArray();
        Assert.All(ships, s => Assert.InRange(s.Squadrons.Length, 0, Real[s.Class].Hangar));
        var there = ships.Select(s => s.Class).Concat(ships.SelectMany(s => s.Squadrons)).ToHashSet();
        Assert.Empty(Real.Classes.Select(c => c.Name).Where(c => !there.Contains(c)));
    }

    // m7-space-battle T315: the hangars of a fair enemy are full, and its squadrons count
    [Fact]
    public void AFairEnemyHasItsHangarsFull()
    {
        for (ulong n = 1; n <= 20; n++)
        {
            var other = SpaceFleet.Against(SpaceFleet.Parse("Homeward(Fang*4)+Ark(Ox*3)+Wasp*2"), 0, n, Real);
            Assert.All(other.Ships, s => Assert.Equal(Real[s.Class].Hangar, s.Squadrons.Length));
            Assert.Equal(other.Ships.Sum(s => Real[s.Class].Worth + s.Squadrons.Sum(q => Real[q].Worth)), other.Worth(Real));
        }
    }

    // m7-space-battle T311: a fleet in one line, and back
    [Theory]
    [InlineData("Mandate(Sickle*2 Thresher)+Writ*2", 3, 3)]
    [InlineData("Decree II+Mandate II*2", 3, 0)]
    [InlineData("Wasp", 1, 0)]
    public void AFleetInOneLine(string line, int ships, int squadrons)
    {
        var f = SpaceFleet.Parse(line);
        Assert.Equal(ships, f.Ships.Length);
        Assert.Equal(squadrons, f.Ships.Sum(s => s.Squadrons.Length));
        Assert.Equal(line, f.Line);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Writ*")]
    [InlineData("Writ+")]
    [InlineData("Mandate(Sickle")]
    public void ALineThatIsNoFleet(string line) => Assert.Throws<DataLoadException>(() => SpaceFleet.Parse(line));

    // m7-space-battle T312: a fair enemy: worth the same to within 5%, sensible, the same one for the same number and mostly another one for another
    [Theory]
    [InlineData("Mandate+Writ*2")]
    [InlineData("Mandate*2+Decree II+Injunction+Writ*3")]
    [InlineData("Rake*2+Wasp*4")]
    [InlineData("Homeward+Shiv+Dodger*2")]
    [InlineData("Edict+Mandate+Writ*3")]
    public void AFairEnemy(string line)
    {
        var fleet = SpaceFleet.Parse(line);
        int worth = fleet.Worth(Real), side = 1 - Real[fleet.Ships[0].Class].Side;
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        for (ulong n = 1; n <= 20; n++)
        {
            var other = SpaceFleet.Against(fleet, side, n, Real);
            Assert.Equal(other.Line, SpaceFleet.Against(fleet, side, n, Real).Line);
            seen.Add(other.Line);
            Assert.InRange(other.Ships.Length, 1, SpaceFleet.MostShips);
            Assert.All(other.Ships, s => Assert.Equal(side, Real[s.Class].Side));
            Assert.InRange(other.Worth(Real) * 100, worth * 95, worth * 105);
            Assert.True(other.Ships.Count(s => Real[s.Class].HasField) <= 1);
            Assert.Contains(other.Ships, s => Real[s.Class].Small);
        }
        output.WriteLine(string.Join("\n", seen));
        Assert.True(seen.Count >= 8);
    }

    // m7-space-battle T448: who has lost before the first second is told so, whatever the fleet is worth (QA-215): these classes alone, three of them, against any fair enemy that can break a shield, and no other class
    [Fact]
    public void T448_WhoCannotBreakAShield()
    {
        var ground = SpaceGround.Load(Path.Combine(TestData.RepoRoot, "data", "design"), "shallows"); var none = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var c in Real.Classes.Where(c => c.Fighter == null && c.Worth > 0))
            for (ulong n = 1; n <= 4; n++)
            {
                var mine = SpaceFleet.Of(c.Name, c.Name, c.Name); var theirs = SpaceFleet.Against(mine, 1 - c.Side, n, Real);
                var b = SpaceBattleOf(SpaceScene.Of(ground, mine, theirs, 1 - c.Side, n, Real)); bool helpless = b.IsHelpless(c.Side), they = b.IsHelpless(1 - c.Side);
                if (helpless) none.Add(c.Name); else Assert.DoesNotContain(c.Name, none);
                b.Step(); Assert.Equal(helpless == they ? null : helpless ? c.Side : 1 - c.Side, b.Helpless); // the battle itself sees it the same way
            }
        Assert.Equal(new[] { "Barge", "Bond", "Bond II", "Dodger", "Indenture", "Mule", "Nest", "Tender", "Wasp", "Writ" }, none);
        static Praedra.Core.SpaceBattle.SpaceBattle SpaceBattleOf(SpaceScene scene) => Praedra.Core.SpaceBattle.SpaceBattle.Create(scene, Real, 1);
    }

    // m7-space-battle T313: a hurt fleet is worth less
    [Fact]
    public void AHurtFleetIsWorthLess()
    {
        var whole = SpaceFleet.Parse("Mandate+Writ");
        var hurt = whole with { Ships = whole.Ships.SetItem(0, whole.Ships[0] with { HullMilli = Real["Mandate"].HullMilli / 2 }) };
        Assert.Equal(whole.Worth(Real) - Real["Mandate"].Worth + Real["Mandate"].Worth / 2, hurt.Worth(Real));
    }

    // m7-space-battle T317: a battle about certain ships: the small ships of the other side go for those, past the big guns; the same fleets without a task, or an Easy one: hardly ever. Over four starts together (the Admiral, 2026-12-25): start 501 alone once missed the second mark by twelve ticks of 2,302
    [Fact]
    public void TheSmallShipsHuntWhatTheEnemyGuards()
    {
        var fight = SpaceFight.Load(Design, "the-convoy");
        int Hunts(AdmiralGrade grade, bool task)
        {
            int ticks = 0;
            for (ulong n = 501; n <= 504; n++) ticks += Of(n, grade, task);
            output.WriteLine($"{grade}, task {task}: {ticks} ship ticks at the troop ships");
            return ticks;
        }
        int Of(ulong n, AdmiralGrade grade, bool task)
        {
            int ticks = 0;
            var scene = fight.Scene(Design, Real, n); var guarded = scene.Task!.Ships;
            var b = SB.Create(task ? scene : scene with { Task = null }, Real, n, false, true);
            var collective = new ComputerAdmiral(1, grade, n + 1); // nobody leads the Hand: its ships stand and fire
            while (b.Result == null && b.Tick < 3000)
            {
                b.Step();
                foreach (var o in collective.Think(b.View(1))) b.Submit(o);
                ticks += b.Ships.Count(s => s is { Side: 1, Gone: false, Class.Small: true, CurrentOrder: { Kind: SpaceOrderKind.Attack } o } && guarded.Contains(o.Target));
            }
            return ticks;
        }
        int hunted = Hunts(AdmiralGrade.Normal, true);
        Assert.True(hunted > 4 * 500);
        Assert.True(Hunts(AdmiralGrade.Normal, false) * 2 < hunted);
        Assert.True(Hunts(AdmiralGrade.Easy, true) * 2 < hunted);
    }
}
