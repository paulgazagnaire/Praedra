using System.Collections.Immutable;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Nobody hides for ever: the attackers' edge moves in. rule: m7-space-battle §27 (77-ground-and-specials part G)</summary>
public class SpaceFrontTests(ITestOutputHelper output)
{
    private const long M = 1000;
    private const int Wait = 900, KmTicks = 200, Outside = 1500; // 90 s, 1 km at 50 m/s, and so many metres outside the field it begins
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Data = SpaceSpecials.With(p => p with { StartFlyTicks = 300, StartLeastM = 100_000 }); // as far apart as the place has them, and no narrower than they want it: the Writ and the Wasp stand 2 km ahead, where an escort lies still, and nobody moves by itself
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data")); // as the game has it
    private static readonly SpaceFleet Hand = SpaceFleet.Of("Mandate", "Writ"), Collective = SpaceFleet.Of("Rake", "Wasp");

    /// <summary>The Collective comes, the Hand is there. Nobody has an order: they lie where they arrived, out of sight of each other.</summary>
    private static SpaceScene Scene(int attacker = 1) => SpaceScene.Of(SpaceGround.Load(Design, "shallows"), Hand, Collective, attacker, 0, Data);
    private static SB Quiet(int attacker = 1, SpaceData? data = null) => SB.Create(Scene(attacker), data ?? Data, 5, true, true);
    private static SpaceShip[] Of(SB b, int side) => b.Ships.Where(s => s.Side == side).ToArray();
    /// <summary>How far a ship lies from the attackers' edge, straight ahead of it, metres.</summary>
    private static long In(SB b, SpaceShip s) => InMm(b, s) / M;
    private static long InMm(SB b, SpaceShip s)
    {
        int way = b.Scene.Third!.Value.Heading; // to the attackers
        return b.Scene.RadiusMm - SpaceMath.Scale(s.Motion.Xmm, SpaceMath.Sin(way)) - SpaceMath.Scale(s.Motion.Ymm, SpaceMath.Cos(way));
    }
    private static void Until(SB b, int tick, List<SpaceEvent>? told = null, int? side = null)
    {
        while (b.Tick < tick && b.Result == null) { b.Step(); told?.AddRange(b.DrainEvents(side)); }
    }

    // m7-space-battle T255: after 90 s in which nobody fires, sees or hears anybody the attackers' edge begins to move in, 1,500 m outside the field, 50 m/s, across the way between the two sides; both sides are told the same. A ship that is
    // heard, or an enemy in sight, keeps it where it is; without an attacker it never moves
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheEdgeMovesIn(int attacker)
    {
        var b = Quiet(attacker);
        List<SpaceEvent> mine = new(), theirs = new();
        while (b.Tick < Wait + 3 * KmTicks / 2)
        {
            b.Step();
            mine.AddRange(b.DrainEvents(attacker)); theirs.AddRange(b.DrainEvents(1 - attacker));
            var front = b.View(attacker).Front;
            Assert.Equal(front, b.View(1 - attacker).Front);
            if (b.Tick < Wait) { Assert.Null(front); continue; }
            Assert.NotNull(front);
            Assert.Equal((attacker, Wait, false), (front!.Side, front.StartsAt, front.Stopped));
            Assert.Equal(SpaceMath.Wrap(b.Scene.Third!.Value.Heading + 180 * Deg), front.Heading);
            Assert.InRange(SpaceMath.Length(front.X, front.Y), b.Scene.RadiusMm + Outside * M - (b.Tick - Wait) * 5 * M - 2, b.Scene.RadiusMm + Outside * M - (b.Tick - Wait) * 5 * M + 2);
            foreach (var s in b.Ships) Assert.InRange(front.Ahead(s.Motion.Xmm, s.Motion.Ymm) / M, In(b, s) + Outside - (b.Tick - Wait) * 5 - 2, In(b, s) + Outside - (b.Tick - Wait) * 5 + 2);
        }
        var moves = mine.OfType<FrontMoves>().ToArray();
        Assert.Equal(new[] { (Wait, 0), (Wait + 100, 500), (Wait + 200, 1000), (Wait + 300, 1500) }, moves.Select(e => (e.Tick, e.Metres)));
        Assert.Equal(moves, theirs.OfType<FrontMoves>());
        Assert.All(moves, e => Assert.Equal(attacker, e.Side));

        var none = Quiet(-1);
        Until(none, Wait + 50);
        Assert.Null(none.View(null).Front);
        var off = Quiet(attacker, SpaceSpecials.With(p => p with { HidingTicks = 0 }));
        Until(off, Wait + 50);
        Assert.Null(off.View(null).Front);
    }

    // m7-space-battle T255
    [Fact]
    public void AShipThatIsHeardKeepsItBack()
    {
        var b = Quiet();
        var (wasp, hand) = (Of(b, 1).Single(s => s.Class.Name == "Wasp"), Of(b, 0));
        // it goes to where the Hand can hear it, and lies still there
        var near = hand.MinBy(s => Away(s.Motion, wasp.Motion))!;
        long far = Away(near.Motion, wasp.Motion), stay = near.Class.SightMm * 13L / 10;
        b.Submit(SpaceOrder.Move(wasp.Id, (near.Motion.Xmm + (wasp.Motion.Xmm - near.Motion.Xmm) * stay / far, near.Motion.Ymm + (wasp.Motion.Ymm - near.Motion.Ymm) * stay / far)));
        int known = -1;
        while (b.Tick < 4000 && b.Front == null) { b.Step(); if (!b.View(0).Contacts.IsEmpty || b.View(0).Ships.Any(s => s.Side == 1) || b.View(1).Ships.Any(s => s.Side == 0)) known = b.Tick; }
        Assert.InRange(known, 50, 2000);
        Assert.InRange(b.Front!.StartsAt, known + Wait, known + Wait + 5); // its last metres forward count as well (T263)
    }

    // m7-space-battle T275: a ship is found once. Nobody has an order, but the Writ circles its Decree and the Wasp its Grudges, each is heard, lost and heard again, and the edge comes all the same: 90 s after the last FIRST contact
    // has gone. Without that two fleets that both lie still sat there for ten minutes
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void ALostShipHeardAgainFindsNobodyNew(ulong seed)
    {
        var data = SpaceSpecials.With(p => p with { StartFlyTicks = 300, IdleTicks = 0, BoxPercent = 100 }); // the box of before order 216, on which the circles of the escorts hang; as the game flies: T737
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Of("Decree", "Writ"), SpaceFleet.Of("Grudge", "Grudge", "Wasp"), 0, seed, data);
        var b = SB.Create(scene, data, seed, true, true);
        int found = 0, again = 0;
        var heard = new HashSet<(int, SpaceShip)>();
        var now = new Dictionary<(int, int), bool>(); // by side and contact: is it the first one of its ship
        while (b.Tick < 6000 && b.Front == null)
        {
            b.Step();
            foreach (var e in b.DrainEvents().OfType<ContactChanged>().Where(e => e.On))
            {
                var c = b.View(e.Side).Contacts.Single(c => c.Number == e.Number);
                var ship = Of(b, 1 - e.Side).MinBy(s => SpaceMath.Length(s.Motion.Xmm - c.X, s.Motion.Ymm - c.Y))!;
                now[(e.Side, e.Number)] = heard.Add((e.Side, ship));
            }
            for (int side = 0; side < 2; side++)
            {
                if (b.View(side).Ships.Any(s => s.Side != side)) found = b.Tick; // an enemy in sight always counts
                foreach (var c in b.View(side).Contacts)
                    if (now[(side, c.Number)]) found = b.Tick; else again = b.Tick;
            }
        }
        output.WriteLine($"{b.Tick}: the last first contact or sight until {found}, others until {again}");
        Assert.True(again > found + 100, "nobody was heard again: this start says nothing");
        Assert.Equal(found + Wait, b.Front!.StartsAt);
    }

    // m7-space-battle T737: the same three starts as the game flies them, with the box of today and the rule of the three minutes (T276): the edge is due at 1800 at the latest, however often the two escorts see each other
    // on their circles (the Admiral, 2026-12-28; without that rule, in the last of the three, they do so every 88 s, and it is due at 6389)
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void TwoFleetsThatLieStillDoNotSitThere(ulong seed)
    {
        var data = SpaceSpecials.With(p => p with { StartFlyTicks = 300 });
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Design, "shallows"), SpaceFleet.Of("Decree", "Writ"), SpaceFleet.Of("Grudge", "Grudge", "Wasp"), 0, seed, data), data, seed, true, true);
        while (b.Tick < 1800 && b.Front == null) b.Step();
        Assert.NotNull(b.Front);
        Assert.InRange(b.Front.StartsAt, 0, 1800);
    }

    // m7-space-battle T276: whoever attacks and does nothing gets the edge after 3 minutes, though both sides see each other all the time; with the switch at 0 it never comes
    [Theory]
    [InlineData(1800)]
    [InlineData(0)]
    public void WhoOnlyLooksOnIsIdle(int idle)
    {
        var data = SpaceSpecials.With(p => p with { StartFlyTicks = 300, StartLeastM = 100_000, IdleTicks = idle, Guns = false });
        var scene = SpaceScene.Of(SpaceGround.Load(Design, "night"), Hand, Collective, 1, 0, data); int k = 0; // open space, 5 km apart
        scene = scene with { Ships = scene.Ships.Select(x => x with { X = (Data[x.Class].Side == 0 ? -2500 : 2500) * M, Y = 1300 * M * (k++ % 2), Escorts = -1 }).ToImmutableArray() };
        var b = SB.Create(scene, data, 5, true, true);
        var told = new List<SpaceEvent>();
        Until(b, 2000, told);
        for (int side = 0; side < 2; side++) Assert.Contains(b.View(side).Ships, s => s.Side != side);
        Assert.Equal(idle == 0 ? [] : new[] { (idle, true) }, told.OfType<FrontMoves>().Where(e => e.Metres == 0).Select(e => (e.Tick, e.Idle)));
    }

    // m7-space-battle T277: the same after the first shot, in Two Lamps as a player has it who gives no order: a scout of the enemy looks in and is shot at. The edge comes 3 minutes after the last blow between them and a bigger ship,
    // the next one takes it away, and nobody wins asleep. Before, all of these went on for the whole 20 minutes
    // Two Lamps has bombers since 2026-12-27 (order 201): they do not lie and wait, they come for whoever sleeps, and the edge has nothing to do in it any more. So the fight for which this was written stands here with its old
    // fleets and its old marks, and beside it the row as it is: nobody wins asleep, and it is over just as soon
    [Theory, InlineData("Decree(Winnower*2)+Writ", "Rake+Wasp*3", 3), InlineData("", "", 0)]
    public void WhoSleepsLoses(string hand, string collective, int edges)
    {
        var fight = SpaceFight.Load(Design, "two-lamps"); if (hand != "") fight = fight with { Fleets = [SpaceFleet.Parse(hand), SpaceFleet.Parse(collective)] };
        int ended = 0, again = 0;
        Parallel.For(102, 108, n =>
        {
            var b = SB.Create(fight.Scene(Design, Real, (ulong)n), Real, (ulong)n, false, true); var they = SpaceFight.Enemy(b.Scene, 1 - fight.Side, AdmiralGrade.Normal, (ulong)n);
            Assert.Equal(fight.Side, b.Scene.Attacker);
            int hit = 0;
            while (b.Result == null && b.Tick < 12_000)
            {
                foreach (var o in they.Think(b.View(1 - fight.Side))) b.Submit(o);
                b.Step();
                if (b.Ships.Any(s => s.LastHit == b.Tick && (s.Side != fight.Side ? s : s.HurtBy < 0 ? s : b.Ships.FirstOrDefault(x => x.Id == s.HurtBy)) is { Class.Small: false } e && e.Side != fight.Side)) hit = b.Tick; // a blow with a bigger enemy ship
                foreach (var e in b.DrainEvents())
                    if (e is FrontMoves { Metres: 0, Idle: true }) { Assert.True(b.Tick - hit >= Real.Params.IdleTicks); if (b.FirstShot.Any(t => t >= 0)) Interlocked.Increment(ref again); }
                    else if (e is FrontGone { First: false }) Assert.Equal(b.Tick, hit);
            }
            Assert.NotEqual(fight.Side, b.Result?.Winner);
            if (b.Result?.Reason != SpaceEndReason.Cap) Interlocked.Increment(ref ended);
        });
        output.WriteLine($"{ended} of 6 were over before the 20 minutes, the edge came {again} times after a shot");
        Assert.InRange(ended, 4, 6);
        Assert.InRange(again, edges, int.MaxValue);
    }

    // m7-space-battle T278: a ship that comes out of the reserve is measured from where it came out: the 3 minutes begin anew with its arrival and with every 500 m that it goes forward. Before, it counted only past the middle of the field
    [Fact]
    public void WhoComesFromTheReserveGoesForwardToo()
    {
        var scene = SpaceFight.Load(Design, "two-lamps").Scene(Design, Real, 0).WithReserve(0, SpaceFleet.Parse("Mandate").Ships, Real) with { Person = 0 };
        var b = SB.Create(scene, Real, 1, false, true);
        var last = b.Ships[^1];
        b.Submit(SpaceOrder.Retreat(1)); // the Writ makes room
        int came = -1, forward = -1; long from = 0;
        while (b.Tick < 6000 && b.Front == null)
        {
            b.Step();
            if (last.Gone) continue;
            if (came < 0) { came = b.Tick; from = InMm(b, last); b.Submit(SpaceOrder.Move(last.Id, (last.Motion.Xmm / 20, last.Motion.Ymm / 20))); }
            if (InMm(b, last) >= from + 500 * M) (from, forward) = (InMm(b, last), b.Tick);
        }
        Assert.InRange(came, 100, 1000);
        Assert.InRange(forward, came + 300, 5000);
        Assert.InRange(b.Front!.StartsAt, forward + Real.Params.IdleTicks, forward + Real.Params.IdleTicks + 1); // it was 1800, the 3 minutes from the beginning
        Assert.False(last.Gone);
    }

    // m7-space-battle T263: attackers who fly towards the enemy are never caught, however slow they are and however wide the field: the 90 s begin anew with every 500 m that one of them comes further than before.
    // When they lie still the edge comes for them, also there
    [Theory]
    [InlineData("shallows")]
    [InlineData("belt")] // between rocks: it goes round them and slows down for them
    public void WhoGoesForwardIsNotCaught(string ground)
    {
        var far = SpaceSpecials.With(p => p with { StartLeastM = 100_000 }); // as far apart as the place has them: a long way without an enemy
        var scene = SpaceScene.Of(SpaceGround.Load(Design, ground), SpaceFleet.Of("Edict", "Writ"), SpaceFleet.Of("Rake", "Wasp"), 0, 0, far);
        Assert.True(scene.IsWide);
        var b = SB.Create(scene, Data, 5, true, true);
        var edict = Of(b, 0)[0];
        foreach (var s in Of(b, 1)) b.Submit(SpaceOrder.Behave(s.Id, SpaceBehaviour.Passive));
        long from = In(b, edict), furthest = from;
        var counted = Of(b, 0).ToDictionary(s => s.Id, s => InMm(b, s)); // how far each of them had come when the 90 s last began anew
        b.Submit(SpaceOrder.Move(edict.Id, (edict.Motion.Xmm / 3, edict.Motion.Ymm / 3)));
        int last = 0;
        while (b.Front == null && b.Tick < 9000 && b.Result == null)
        {
            b.Step();
            furthest = Math.Max(furthest, In(b, edict));
            foreach (var s in Of(b, 0)) if (InMm(b, s) >= counted[s.Id] + 500 * M) (counted[s.Id], last) = (InMm(b, s), b.Tick);
        }
        Assert.True(last > Wait + 300, $"it was on its way for {last / 10} s only");
        Assert.True(furthest > from + 5000, $"{furthest - from} m");
        Assert.True(b.Front != null, $"no edge at {b.Tick}; seen by {string.Join(" ", b.Ships.Select(s => s.SeenBy))}, contacts {b.View(0).Contacts.Length} {b.View(1).Contacts.Length}, shots {string.Join(" ", b.FirstShot)}");
        Assert.InRange(b.Front!.StartsAt, last + Wait - 1, last + Wait + 1);
        Assert.All(Of(b, 0), s => Assert.False(s.Gone));
    }

    // m7-space-battle T258: while a field of the defender keeps the attackers here nobody can leave: the front does not begin to move, and one that moves waits, takes nobody, and goes on from there afterwards
    [Fact]
    public void AFieldHoldsTheFront()
    {
        var hand = SpaceFleet.Of("Mandate", "Subpoena");
        var b = SB.Create(SpaceScene.Of(SpaceGround.Load(Design, "shallows"), hand, Collective, 1, 0, Data), Data, 5, true, true);
        int subpoena = b.Ships.Single(s => s.Class.HasField).Id;
        Until(b, 300);
        b.Submit(SpaceOrder.Field(subpoena, FieldSwitch.On));
        Until(b, 1500);
        Assert.Null(b.Front);
        b.Submit(SpaceOrder.Field(subpoena, FieldSwitch.Off));
        while (b.Tick < 4000 && b.Front == null) b.Step();
        int began = b.Tick;
        Assert.InRange(began, 1500 + Wait, 1500 + Wait + Data.Params.FieldStaysTicks + 10);
        Until(b, began + 40);
        b.Submit(SpaceOrder.Field(subpoena, FieldSwitch.On));
        while (b.Tick < began + 400 && !b.Front!.Held) b.Step();
        var held = b.Front!;
        Assert.True(held.Held);
        foreach (var s in b.View(1).Ships.Where(s => s.Side == 1)) Assert.Equal(-1, s.FrontAt);
        Until(b, b.Tick + 1500);
        Assert.Equal(held, b.Front);
        Assert.All(b.Ships, s => Assert.Equal(ShipFate.OnField, s.Fate));
        b.Submit(SpaceOrder.Field(subpoena, FieldSwitch.Off));
        while (b.Tick < 9000 && b.Front!.Held) b.Step();
        int free = b.Tick;
        long stood = SpaceMath.Length(held.X, held.Y);
        Until(b, free + 20);
        Assert.InRange(stood - SpaceMath.Length(b.Front!.X, b.Front.Y), 20 * 5 * M - 2, 21 * 5 * M + 2);
        Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
    }

    // m7-space-battle T256: a ship of the attackers that the front reaches has left the battle, in the tick that was foretold, lying still or on its way; a defender behind the front stays. With the last one gone the
    // defender has won
    [Fact]
    public void WhoIsReachedLeaves()
    {
        var b = Quiet();
        var rake = Of(b, 1).Single(s => s.Class.Name == "Rake");
        var wasp = Of(b, 1).Single(s => s.Class.Name == "Wasp");
        var told = new List<SpaceEvent>();
        Until(b, Wait - 1, told);
        Assert.All(b.View(1).Ships, s => Assert.Equal(-1, s.FrontAt));
        Until(b, Wait, told);
        Assert.All(b.View(0).Ships, s => Assert.Equal(-1, s.FrontAt));
        int at = b.View(1).Ship(rake.Id)!.FrontAt;
        Assert.InRange(at, Wait + (Outside + In(b, rake)) / 5, Wait + (Outside + In(b, rake)) / 5 + 2);
        Assert.True(at > Wait + 450, $"{at}: from the first word on it has 45 s");
        Assert.InRange(b.View(1).Ship(wasp.Id)!.FrontAt, at + 1, int.MaxValue);

        // the way back to the front takes it sooner, and the preview says when
        int back = b.Scene.Third!.Value.Heading;
        var order = SpaceOrder.Move(wasp.Id, (wasp.Motion.Xmm + SpaceMath.Scale(1500 * M, SpaceMath.Sin(back)), wasp.Motion.Ymm + SpaceMath.Scale(1500 * M, SpaceMath.Cos(back))));
        var shown = b.Preview(order);
        for (int k = 0; k < 50 && shown!.Searching; k++) shown = b.Preview(order, shown);
        int gone = shown!.FrontAt;
        Assert.InRange(gone, Wait + 10, b.View(1).Ship(wasp.Id)!.FrontAt - 50);
        b.Submit(order with { Shown = shown });
        Until(b, Math.Min(gone, at) - 1, told);
        Assert.Equal(gone, b.View(1).Ship(wasp.Id)!.FrontAt);
        Until(b, 9000, told);
        Assert.Equal(new[] { (gone, wasp.Id), (at, rake.Id) }.OrderBy(x => x.Item1), told.OfType<ShipLeft>().Select(e => (e.Tick, e.Ship)));
        Assert.All(new[] { rake, wasp }, s => Assert.Equal(ShipFate.Left, s.Fate));
        Assert.Equal((0, SpaceEndReason.Left, Math.Max(at, gone)), (b.Result!.Winner, b.Result.Reason, b.Result.Tick));
        Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
    }

    /// <summary>The attackers stand a little beyond the middle, apart from the defenders, with no order.</summary>
    private static SB BeyondTheMiddle(SpaceData? data = null, params (long Right, long On)[] at)
    {
        var s = Scene();
        int way = SpaceMath.Wrap(s.Third!.Value.Heading + 180 * Deg), k = 0;
        (long, long) Place((long Right, long On) p) => (SpaceMath.Scale(p.On * M, SpaceMath.Sin(way)) + SpaceMath.Scale(p.Right * M, SpaceMath.Cos(way)), SpaceMath.Scale(p.On * M, SpaceMath.Cos(way)) - SpaceMath.Scale(p.Right * M, SpaceMath.Sin(way)));
        var ships = s.Ships.Select(x => { var (px, py) = Place(at[k++]); return x with { X = px, Y = py, Heading = way, Escorts = -1 }; }).ToImmutableArray();
        return SB.Create(s with { Ships = ships }, data ?? Data, 5, true, true);
    }

    // m7-space-battle T257: at the middle of the field the front stops and everybody is seen, for the rest of the battle; the first shot takes the front away, whenever it falls (and it comes back only for attackers who do nothing, T277)
    [Fact]
    public void EverybodyIsSeen()
    {
        var order = Scene().Ships.Select(x => x.Class).ToArray();
        // the Hand's two on the left, the Collective's two on the right, 9 km apart, all on the defender's half
        var b = BeyondTheMiddle(null, order.Select((c, i) => Data[c].Side == 0 ? (-4500L, 1500L + 1300 * (i % 2)) : (4500L, 1500L + 1300 * (i % 2))).ToArray());
        int middle = Wait + (int)((b.Scene.RadiusMm + Outside * M) / (5 * M));
        List<SpaceEvent> told = new();
        Until(b, middle - 1, told);
        Assert.DoesNotContain(told, e => e is HidingEnded or SightChanged);
        Until(b, middle + 1, told);
        Assert.Equal(middle, told.OfType<HidingEnded>().Single().Tick);
        Assert.Equal((true, 0L, 0L), (b.Front!.Stopped, b.Front.X, b.Front.Y));
        for (int side = 0; side < 2; side++) { Assert.Equal(4, b.View(side).Ships.Length); Assert.Empty(b.View(side).Contacts); }
        Assert.All(b.View(1).Ships.Where(s => s.Side == 1), s => { Assert.Equal(-1, s.FrontAt); Assert.Equal(2 * b.Scene.RadiusMm / M, s.Showing!.SeenM); });
        Until(b, middle + 300, told);
        Assert.All(b.Ships, s => Assert.Equal(3, s.SeenBy & 3));
        // now somebody goes and shoots
        var (wasp, rake, mandate) = (Of(b, 1).Single(s => s.Class.Name == "Wasp"), Of(b, 1).Single(s => s.Class.Name == "Rake"), Of(b, 0).Single(s => s.Class.Name == "Mandate"));
        b.Submit(SpaceOrder.Attack(rake.Id, mandate.Id));
        while (b.FirstShot.All(t => t < 0) && b.Tick < 9000) { b.Step(); told.AddRange(b.DrainEvents()); }
        int shot = b.FirstShot.Max();
        Assert.InRange(shot, middle, 8999);
        Assert.Null(b.Front);
        Assert.Equal(shot, told.OfType<FrontGone>().Single().Tick);
        Until(b, shot + 200, told);
        Assert.Single(told.OfType<FrontGone>());
        Assert.All(b.Ships.Where(s => s.Fate == ShipFate.OnField), s => Assert.Equal(3, s.SeenBy & 3));
        Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
        Assert.False(wasp.Gone && wasp.Fate == ShipFate.Left);
    }
}
