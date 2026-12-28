using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Hard is hard: the charge, and what the plain leader wins against it. Rule sheet: m7-space-battle §30.13.</summary>
public class SpaceHardTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
    private static readonly SpaceFight[] Led = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();
    private static AdmiralDials Charging => Real.Admirals[(int)AdmiralGrade.Hard] with { OnlyPlan = 1 + (int)AdmiralPlan.Charge };

    private static SB Start(string id, ulong n, out SpaceFight fight)
    {
        fight = Led.Single(f => f.Id == id);
        return SB.Create(fight.Scene(Design, Real, n), Real, n, false, true);
    }

    // m7-space-battle T695: Hard mostly charges, and not always, where it is come to, and where it attacks with three big ships or more that are about equally fast.
    // In a fight whose row says `Charge/2` or `Charge/3` about every second or third time. Where it hunts certain ships, or came for a place with unlike ones, it only presses; nor do Normal and Easy ever charge
    [Theory]
    [InlineData("the-canyon", AdmiralPlan.Charge), InlineData("no-cover", AdmiralPlan.Charge), InlineData("rose-weather", AdmiralPlan.Charge)]
    [InlineData("burn-the-books", AdmiralPlan.Charge), InlineData("no-way-out", AdmiralPlan.Charge), InlineData("thunderheads", AdmiralPlan.Charge)]
    [InlineData("night-shift", AdmiralPlan.Charge), InlineData("black-morning", AdmiralPlan.Charge)]
    [InlineData("the-convoy", AdmiralPlan.Press), InlineData("among-the-dead", AdmiralPlan.Press)]
    public void HowItComes(string id, AdmiralPlan mostly)
    {
        const int Numbers = 40;
        var b = Start(id, 1, out var fight); var view = b.View(1 - fight.Side);
        int Takes(AdmiralGrade grade, AdmiralPlan plan) => Enumerable.Range(1, Numbers).Count(n => { var a = new ComputerAdmiral(1 - fight.Side, grade, (ulong)n); a.Think(view); return a.Plan == plan; });
        int hard = Takes(AdmiralGrade.Hard, mostly);
        output.WriteLine($"{hard} of {Numbers}");
        if (mostly == AdmiralPlan.Press) Assert.Equal(Numbers, hard);
        else if (fight.ChargeOneIn > 0) Assert.InRange(hard, Numbers * 60 / 100 / fight.ChargeOneIn, Numbers * 140 / 100 / fight.ChargeOneIn); // two ways to come, neither of them the rule
        else Assert.InRange(hard, Numbers * 65 / 100, Numbers - 1);
        Assert.Equal(0, Takes(AdmiralGrade.Normal, AdmiralPlan.Charge)); Assert.Equal(0, Takes(AdmiralGrade.Easy, AdmiralPlan.Charge));
    }

    // m7-space-battle T695 (§30.3, All at once): with unlike ships and nothing to hunt it is no riddle either: in the ruined town of What the Hand Left, where the usual corner is never free, it comes straight in and from the side,
    // each in a fifth of 40 numbers at least, and round the side every big ship has a corner of its own with room for it
    [Theory, InlineData(AdmiralGrade.Normal), InlineData(AdmiralGrade.Hard)]
    public void ItComesTwoWaysThroughTheTown(AdmiralGrade grade)
    {
        const int Numbers = 40; var plans = new SortedDictionary<AdmiralPlan, int>();
        for (int n = 1; n <= Numbers; n++)
        {
            var b = Start("what-the-hand-left", (ulong)n, out var fight); int side = 1 - fight.Side; var a = new ComputerAdmiral(side, grade, (ulong)n); var told = a.Think(b.View(side));
            plans[a.Plan] = plans.GetValueOrDefault(a.Plan) + 1; if (a.Plan != AdmiralPlan.Flank) continue;
            var corners = told.Where(o => o.Kind == SpaceOrderKind.Move && !b.Ships[o.Ship].Class.Small).Select(o => (Ship: b.Ships[o.Ship], At: o.Points[0], o.Points.Length)).ToList();
            Assert.Equal(b.Ships.Count(s => s.Side == side && !s.Gone && !s.Class.Small), corners.Count); Assert.All(corners, c => Assert.Equal(2, c.Length));
            foreach (var c in corners)
            {
                Assert.DoesNotContain(b.Scene.InTheWay(c.Ship.Class), r => SpaceMath.Length(r.X - c.At.X, r.Y - c.At.Y) < r.R + c.Ship.Class.RockRoomMm);
                Assert.All(corners.Where(d => d.Ship != c.Ship), d => Assert.True(SpaceMath.Length(d.At.X - c.At.X, d.At.Y - c.At.Y) > 500_000, $"{n}: {c.Ship.Class.Name} and {d.Ship.Class.Name} at one corner"));
            }
        }
        output.WriteLine($"{grade}: {string.Join(", ", plans)}"); Assert.InRange(plans[AdmiralPlan.Press], Numbers / 5, Numbers * 4 / 5); Assert.InRange(plans[AdmiralPlan.Flank], Numbers / 5, Numbers * 4 / 5);
    }

    /// <summary>One charge against whoever leads the other side; what it did a tick.</summary>
    private static ComputerAdmiral Charge(SB b, int side, ulong n, ISpaceCommander? you, int ticks, Action<ComputerAdmiral, IReadOnlyList<SpaceOrder>> each)
    {
        var hard = new ComputerAdmiral(side, Charging, n); foreach (var o in hard.Think(b.View(side))) b.Submit(o); Assert.Equal(AdmiralPlan.Charge, hard.Plan); // else the trial dial has quietly given another plan
        while (b.Result == null && b.Tick < ticks)
        {
            b.Step();
            var told = hard.Think(b.View(side)); foreach (var o in told) b.Submit(o);
            foreach (var o in you?.Think(b.View(1 - side)) ?? []) b.Submit(o);
            each(hard, told);
        }
        return hard;
    }

    // m7-space-battle T696: who attacks sails at once, all together: after three seconds every big ship has an order, and after a minute none of them is still where it began
    [Theory]
    [InlineData("burn-the-books"), InlineData("no-way-out"), InlineData("thunderheads")]
    public void WhoAttacksSailsAtOnce(string id)
    {
        for (ulong n = 1; n <= 4; n++)
        {
            var b = Start(id, n, out var fight); int side = 1 - fight.Side;
            var big = b.Ships.Where(s => s.Side == side && !s.Class.Small && !s.Class.Batteries.IsEmpty).ToList();
            var from = big.ToDictionary(s => s.Id, s => s.Motion);
            Charge(b, side, n, new SimpleEnemy(fight.Side), 600, (_, _) =>
            {
                if (b.Tick == 30) Assert.All(big, s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Attack }, $"{id} {n}: {s.Class.Name} has {s.CurrentOrder?.Kind}"));
            });
            Assert.All(big, s => Assert.True(SpaceMath.Length(s.Motion.Xmm - from[s.Id].Xmm, s.Motion.Ymm - from[s.Id].Ymm) > 1_500_000, $"{id} {n}: {s.Class.Name} stays behind"));
        }
    }

    // m7-space-battle T700: an attacker's charge comes straight, from the left or from the right, and always as one fleet. Burn the Books, twelve starts: all three occur. There, in Thunderheads and in No Way Out, where rocks would
    // send one ship round alone (the critic of this rule: the last one there 35 to 132 s after the first in 12 of 12 starts from the side): in at least five of six starts the last big ship has a big enemy within 5.5 km no later
    // than 25 s after the first
    [Theory]
    [InlineData("burn-the-books", 12, 3), InlineData("thunderheads", 6, 1), InlineData("no-way-out", 6, 1)]
    public void FromTheSideOrStraightAlwaysTogether(string id, int starts, int ways)
    {
        var from = new int[starts]; var apart = new int[starts];
        Parallel.For(0, starts, k =>
        {
            ulong n = 21 + (ulong)k; var b = Start(id, n, out var fight); int side = 1 - fight.Side;
            var big = b.Ships.Where(s => s.Side == side && !s.Class.Small).ToList(); var there = new Dictionary<int, int>();
            Charge(b, side, n, new SimpleEnemy(fight.Side), 2000, (_, _) =>
            {
                if (b.Tick == 1 && big[0].CurrentOrder is { Kind: SpaceOrderKind.Move, Points.Length: 2 } o) from[k] = Starboard(big[0].Motion, o.Points[0], o.Points[1]) ? 1 : -1;
                foreach (var s in big) if (!s.Gone && !there.ContainsKey(s.Id) && b.Ships.Any(e => e.Side != side && !e.Gone && !e.Class.Small && SpaceMath.Length(e.Motion.Xmm - s.Motion.Xmm, e.Motion.Ymm - s.Motion.Ymm) < 5_500_000)) there[s.Id] = b.Tick;
            });
            apart[k] = there.Count == 0 ? int.MaxValue : there.Values.Max() - there.Values.Min();
        });
        output.WriteLine($"from {string.Join(' ', from)}, apart {string.Join(' ', apart.Select(a => a / 10))} s");
        Assert.True(from.Distinct().Count() >= ways, $"{id}: always the same way in");
        Assert.True(apart.Count(a => a <= 250) * 6 >= starts * 5, $"{id}: the last one comes {string.Join(' ', apart.Select(a => a / 10))} s after the first");

        // the bend lies to the right of the straight line from the ship to where it goes
        static bool Starboard(Motion m, (long X, long Y) by, (long X, long Y) to) => (double)(to.Y - m.Ymm) * (by.X - m.Xmm) - (double)(to.X - m.Xmm) * (by.Y - m.Ymm) > 0;
    }

    // m7-space-battle T696: who is come to lies still and tells nobody anything until a big enemy is in reach of its big guns or it is worn down; three seconds later all its big ships are on their way. Whoever sails until he sees
    // them and then stops does not lure it out (the critic of this rule: he won 28 of 40 that way), and nor does somebody who never comes. It lies at home, or aside from its first look on (order 218)
    [Theory]
    [InlineData("no-cover"), InlineData("night-shift"), InlineData("two-lamps")]
    public void WhoIsComeToWaitsForThem(string id)
    {
        for (ulong n = 1; n <= 3; n++)
        {
            var b = Start(id, n, out var fight); int side = 1 - fight.Side, near = -1, sails = -1;
            List<SpaceShip> Big() => b.Ships.Where(s => s.Side == side && !s.Class.Small && !s.Class.Batteries.IsEmpty && b.View(side).Ship(s.Id) is { Docked: false }).ToList();
            var big = Big();
            bool InReach() => b.View(side).Ships.Any(f => f.Side != side && !f.Class.Small && big.Any(s => !s.Gone && SpaceMath.Length(f.Motion.Xmm - s.Motion.Xmm, f.Motion.Ymm - s.Motion.Ymm) < s.Class.LongReachMm));
            long Left() => b.Ships.Where(s => s.Side == side && !s.Gone).Sum(s => s.Hull + s.Shield);
            long full = Left(); bool Worn() => Left() * 100 < full * 95; // all of them: the small ones lie a little ahead and are shot at first
            Charge(b, side, n, new SimpleEnemy(fight.Side), 2400, (_, told) =>
            {
                if (near < 0 && (InReach() || Worn() || b.View(side).Helpless == fight.Side)) near = b.Tick;
                if (sails < 0 && told.Count > 0) { sails = b.Tick; Assert.True(near >= 0, $"{id} {n}: they sail at {b.Tick / 10} s, and nobody is near"); }
                if (sails > 0 && b.Tick == sails + 30) Assert.All(big.Where(s => !s.Gone), s => Assert.True(s.CurrentOrder is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Attack }, $"{id} {n}: {s.Class.Name} has {s.CurrentOrder?.Kind}"));
            });
            Assert.True(sails > 0, $"{id} {n}: nobody came in four minutes");

            b = Start(id, n, out _); big = Big(); int stopped = -1, orders = 0; bool off = false; // the ships of this battle: those of the first one lie where it ended
            Charge(b, side, n, new Halts(fight.Side), 1800, (_, told) =>
            {
                if (stopped < 0 && b.View(fight.Side).Ships.Any(s => s.Side == side && !s.Class.Small)) stopped = b.Tick;
                off |= InReach() || Worn();
                if (!off) orders += told.Count;
            });
            output.WriteLine($"{id} {n}: sails at {sails / 10} s; the other stops at {stopped / 10} s");
            Assert.True(stopped > 0); Assert.Equal(0, orders);

            b = Start(id, n, out _); orders = 0;
            Charge(b, side, n, null, 1400, (_, told) => orders += told.Count); // from about 150 s on the front has swept an attacker off the field who does not come (§27)
            Assert.Equal(0, orders);
        }
    }

    /// <summary>All his ships sail to where the others began; when he sees a big one of theirs all of them stop, and he tells them nothing more.</summary>
    private sealed class Halts(int side) : ISpaceCommander
    {
        private bool _sails, _stopped;
        public IReadOnlyList<SpaceOrder> Think(SpaceView v)
        {
            var own = v.Ships.Where(s => s.Side == side && !s.Class.Small && !s.Docked).ToList();
            if (_stopped || own.Count == 0) return [];
            if (v.Ships.Any(s => s.Side != side && !s.Class.Small)) { _stopped = true; return own.Select(s => SpaceOrder.Stop(s.Id)).ToList(); }
            if (_sails) return [];
            _sails = true; return own.Select(s => SpaceOrder.Move(s.Id, (-s.Motion.Xmm, -s.Motion.Ymm))).ToList();
        }
    }

    // m7-space-battle T697: the ship that a charge guards goes as soon as it may, and nobody calls it back into the fight; the others fight on
    [Fact]
    public void TheGuardedShipStillGoes()
    {
        int went = 0;
        for (ulong n = 1; n <= 4; n++)
        {
            var b = Start("no-way-out", n, out var fight); int side = 1 - fight.Side, home = b.Scene.Task!.Ships[0], told = -1, held = 0;
            Charge(b, side, n, null, 6000, (_, orders) => // nobody leads the Hand; its field may be up for a while
            {
                if (b.View(side).Trapped != null) held = b.Tick;
                foreach (var o in orders.Where(o => o.Ship == home))
                    if (o.Kind == SpaceOrderKind.Retreat) { if (told < 0) told = b.Tick; } else Assert.True(told < 0, $"start {n}, {b.Tick / 10} s: the guarded ship is told {o.Kind}");
            });
            output.WriteLine($"start {n}: told to leave at {told / 10} s, held until {held / 10}, {b.Ships[home].Fate} at {b.Tick / 10} s");
            if (held >= b.Tick - 1) { Assert.Equal(-1, told); continue; } // the field held it until the battle was over
            went++;
            int hot = b.Scene.HotUntil(b.View(side).Ship(home)!, Real.Params);
            Assert.InRange(told, held, Math.Max(hot, held + 20));
        }
        Assert.True(went >= 2, $"only {went} of four starts let it go at all");
    }

    // m7-space-battle T699: who came for a place wins the fight first. Among the Dead, four starts: how often Hard sends a big ship to stand there while two big enemies are within 5 km of it and nobody has
    // stood there for most of the time yet, and how often without the rule
    // The fight is the row for which the rule was written, as it stood before 5084a91b (2026-12-27): with a third Dodger the ships fly elsewhere, and what is counted here is every move that ends at the place, whatever it is for.
    // The row as it is now answers in seconds, below, and so does the enemy that comes from one side (order 218): here it comes straight ahead, as it did then
    [Fact]
    public void FirstTheFightThenThePlace()
    {
        var fight = Led.Single(f => f.Id == "among-the-dead") with { Fleets = [SpaceFleet.Parse("Mandate(Sickle*3 Thresher*3)+Decree II(Sickle Thresher)+Statute(Sickle)+Warrant*2+Writ*2"), SpaceFleet.Parse("Jubilee(Swift*2 Fang*2 Ox*2)+Rake+Shiv+Grudge(Fang)+Dodger*2")], Task = "hold: Roll Call for 240 s" };
        int Parked(AdmiralDials dials)
        {
            int parked = 0;
            Parallel.For(1, 5, n =>
            {
                var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true); int side = 1 - fight.Side; var place = b.Scene.Task!.Place!.Value;
                var a = new ComputerAdmiral(side, dials with { OnlyPlan = 1 + (int)AdmiralPlan.Press }, (ulong)n); var you = new SimpleEnemy(fight.Side);
                while (b.Result == null && b.Tick < 2400)
                {
                    b.Step();
                    foreach (var o in a.Think(b.View(side)))
                    {
                        if (o is { Kind: SpaceOrderKind.Move, Points: { IsEmpty: false } way } && o.Ship < b.Ships.Count && b.Ships[o.Ship] is { Class.Small: false } s && place.Has(way[^1].X, way[^1].Y)
                            && b.Ships.Count(f => f.Side != side && !f.Gone && !f.Class.Small && SpaceMath.Length(f.Motion.Xmm - s.Motion.Xmm, f.Motion.Ymm - s.Motion.Ymm) < 5_000_000) > 1
                            && b.View(side).TaskHeld.Ticks * 100 < b.Scene.Task.Ready * 60) Interlocked.Increment(ref parked);
                        b.Submit(o);
                    }
                    foreach (var o in you.Think(b.View(fight.Side))) b.Submit(o);
                }
            });
            return parked;
        }
        var hard = Real.Admirals[(int)AdmiralGrade.Hard] with { FromOneSide = false }; int later = Parked(hard), atOnce = Parked(hard with { PlaceLater = false });
        output.WriteLine($"sent to the place under fire: {later}, without the rule {atOnce}");
        Assert.True(atOnce >= 40); Assert.True(later * 3 <= atOnce);
    }

    // m7-space-battle T699: who came for a place wins the fight first. Among the Dead, four starts: for how many seconds a big ship of Hard is told to stand there while two big enemies are within 5 km of it and nobody has
    // stood there for most of the time yet, and for how many without the rule. The order to stand there is the one without a heading: every move of the fight has one, and some of them end at the place because the fight is there.
    // The test above counts how often a move to the place is ordered, whatever it is for: 286 of 307 were one Mandate, told again twice a second, and a third Dodger in the row ended that
    // So this one asks both: the row as it is, and the fight for which the rule was written, with its old fleet and its old time
    [Theory, InlineData("", ""), InlineData("Jubilee(Swift*2 Fang*2 Ox*2)+Rake+Shiv+Grudge(Fang)+Dodger*2", "hold: Roll Call for 240 s")]
    public void FirstTheFightThenThePlaceInSeconds(string old, string task)
    {
        var row = Led.Single(f => f.Id == "among-the-dead"); if (old != "") row = row with { Fleets = row.Fleets.SetItem(1, SpaceFleet.Parse(old)), Task = task };
        int Parked(AdmiralDials dials)
        {
            int parked = 0;
            Parallel.For(1, 5, n =>
            {
                var b = SB.Create(row.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true); int side = 1 - row.Side; var place = b.Scene.Task!.Place!.Value;
                var a = new ComputerAdmiral(side, dials with { OnlyPlan = 1 + (int)AdmiralPlan.Press }, (ulong)n); var you = new SimpleEnemy(row.Side);
                while (b.Result == null && b.Tick < 2400)
                {
                    b.Step();
                    if (b.Tick % 10 == 0 && b.View(side).TaskHeld.Ticks * 100 < b.Scene.Task.Ready * 60)
                        foreach (var s in b.Ships.Where(s => s.Side == side && !s.Gone && !s.Class.Small))
                            if (s.CurrentOrder is { Kind: SpaceOrderKind.Move, Facing: null, Points: { IsEmpty: false } way } && place.Has(way[^1].X, way[^1].Y)
                                && b.Ships.Count(f => f.Side != side && !f.Gone && !f.Class.Small && SpaceMath.Length(f.Motion.Xmm - s.Motion.Xmm, f.Motion.Ymm - s.Motion.Ymm) < 5_000_000) > 1) Interlocked.Increment(ref parked);
                    foreach (var o in a.Think(b.View(side))) b.Submit(o);
                    foreach (var o in you.Think(b.View(row.Side))) b.Submit(o);
                }
            });
            return parked;
        }
        var hard = Real.Admirals[(int)AdmiralGrade.Hard]; int later = Parked(hard), atOnce = Parked(hard with { PlaceLater = false });
        output.WriteLine($"told to stand at the place under fire: {later} s, without the rule {atOnce} s");
        Assert.True(atOnce >= 40); Assert.True(later * 3 <= atOnce);
    }

    // the fights T698 was written for, 104 battles together. A fight that came later answers for itself (HardIsHardInTheFightsThatCameSince)
    private static readonly string[] Thirteen = { "two-lamps", "no-cover", "river-of-stone", "the-convoy", "rose-weather", "between-the-floes", "no-way-out", "thunderheads", "the-canyon", "among-the-dead", "night-shift", "what-the-hand-left", "burn-the-books" };

    // m7-space-battle T698: hard is hard (board, 2026-12-27 07:59): over the thirteen named fights that had fleets then, eight starts each, the simple leader wins 35 to 45 of 100. 104 battles are worth plus or minus 5 of 100, so this
    // asks for 31 to 52 of them; the Hard before the rule lost 58 of 100, 60 of them
    [Fact, Trait("Category", "Play")]
    public void HardIsHard() => Hard(Thirteen.Select(id => Led.Single(f => f.Id == id)).ToArray());

    // m7-space-battle T698: the same question, with the same marks, to the fights that have come since: 104 battles together again, shared out evenly among them (the Admiral, 2026-12-27 15:58, as in T658)
    [Fact, Trait("Category", "Play")]
    public void HardIsHardInTheFightsThatCameSince() => Hard(Led.Where(f => !Thirteen.Contains(f.Id)).ToArray());

    private void Hard(SpaceFight[] fights)
    {
        var ends = new (bool Won, SpaceEndReason Why)[104];
        Parallel.For(0, ends.Length, k => // every battle has its own numbers: the order in which they are fought changes nothing
        {
            var fight = fights[k % fights.Length].On(AdmiralGrade.Hard); ulong n = 400 + (ulong)(k / fights.Length); var scene = fight.Scene(Design, Real, n); var b = SB.Create(scene, Real, n, false, true); int side = 1 - fight.Side;
            ISpaceCommander you = new SimpleEnemy(fight.Side), foe = SpaceFight.Enemy(scene, side, AdmiralGrade.Hard, n);
            while (b.Result == null)
            {
                b.Step();
                foreach (var o in foe.Think(b.View(side))) b.Submit(o);
                foreach (var o in you.Think(b.View(fight.Side))) b.Submit(o);
            }
            ends[k] = (b.Result.Winner == fight.Side, b.Result.Reason);
        });
        int won = ends.Count(e => e.Won);
        output.WriteLine($"{won} of {ends.Length}: " + string.Join(", ", fights.Select((f, i) => $"{f.Id} {ends.Where((_, k) => k % fights.Length == i).Count(e => e.Won)}")));
        Assert.InRange(won, 31, 52);
        Assert.DoesNotContain(ends, e => e.Why == SpaceEndReason.Cap);
    }
}
