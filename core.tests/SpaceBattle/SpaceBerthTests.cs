using System.Diagnostics;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using Xunit.Abstractions;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Ships lie close beside rocks and friends: put there before the start, and sent there. Paul, 2026-12-27: "make sure we can place and order/move ships so they can be very close to objects and other allied ships". rule: m7-space-battle §6.2, §26.2 (order 216)</summary>
public class SpaceBerthTests(ITestOutputHelper output)
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { Fog = false, Guns = false });
    private static readonly string[] Places = ["shallows", "belt", "barricade-reef"];
    private static readonly SpaceFleet Hand = SpaceFleet.Of("Mandate", "Decree", "Writ"), Collective = SpaceFleet.Of("Wasp");

    private static SpaceScene On(string place, int attacker = -1) => Free(SpaceScene.Of(SpaceGround.Load(Design, place), Hand, Collective, attacker, 0, Data)) with { Person = 0 };
    private static IEnumerable<SpaceGround> Grounds => SpaceGround.All(Design);
    /// <summary>
    /// The air between its hull and the nearest rock. Alongside every stone counts. In free flight a big ship passes over small stones, and half its length and 50 m are kept free all round it: the corners of a broad hull reach a few metres beyond that.
    /// </summary>
    private static long RockAir(SpaceScene s, SpaceShip x) => SpaceScene.RockAir(x.Class, x.Motion.Xmm, x.Motion.Ymm, x.Motion.H, x.Berth != null ? s.RockCircles : s.InTheWay(x.Class)) is var air && x.Berth != null ? air
        : Math.Min(air, 1000 * Km) + Math.Max(0, SpaceMath.Length(x.Class.BoxLengthMm / 2, x.Class.BoxWidthMm / 2) - x.Class.RockRoomMm);
    private static SB Quiet(SpaceScene s, ulong seed = 1)
    {
        var b = SB.Create(s, Data, seed, false);
        foreach (var x in b.Ships) b.Submit(SpaceOrder.Behave(x.Id, SpaceBehaviour.Passive));
        return b;
    }

    // m7-space-battle T730: a hull may be put down 40 m beside a friend's and 40 m beside a rock, not nearer; the battle begins with it there and it lies still
    [Fact]
    public void PutDownHullBesideHull()
    {
        int beside = 0, rocks = 0, inRock = 0, wider = 0;
        foreach (var g in Grounds)
        {
            var s = Free(SpaceScene.Of(g, Hand, Collective, 1, 0, Data)) with { Person = 0 };
            int big = 0, small = 2; var friend = s.Ships[big]; var (a, c) = (Data[friend.Class], Data[s.Ships[small].Class]);
            long side = (a.BoxWidthMm + c.BoxWidthMm) / 2 + Data.Params.HullGapM * M, sin = SpaceMath.Sin(friend.Heading), cos = SpaceMath.Cos(friend.Heading);
            foreach (int k in new[] { 1, -1 })
            {
                (long X, long Y) At(long off) => (friend.X + k * SpaceMath.Scale(off, cos), friend.Y - k * SpaceMath.Scale(off, sin));
                if (s.Why(small, At(side + 10).X, At(side + 10).Y, Data, friend.Heading) != NoPlace.None) continue; // a rock, another ship or the line is there
                beside++;
                Assert.Equal((NoPlace.TooNear, big), s.WhyNot(small, At(side - 2 * M).X, At(side - 2 * M).Y, Data, friend.Heading));
                Assert.Equal(NoPlace.TooNear, s.Why(small, At(side + 10).X, At(side + 10).Y, Data, SpaceMath.Wrap(friend.Heading + SpaceMath.QuarterTurn))); // its bow would be in the friend
                LiesStill(s.Put(small, At(side + 10).X, At(side + 10).Y, friend.Heading, Data));
            }
            foreach (var r in s.RockCircles.Where(r => r.R > 150 * M && s.Third!.Value.Behind(r.X, r.Y) > 2000 * M).Take(6))
                for (int way = 0; way < SpaceMath.Turn; way += 45 * SpaceMath.Degree)
                {
                    long off = r.R + a.BoxWidthMm / 2 + Data.Params.BerthGapM * M; int nose = SpaceMath.Wrap((long)way + SpaceMath.QuarterTurn);
                    (long X, long Y) At(long far) => (r.X + SpaceMath.Scale(far, SpaceMath.Sin(way)), r.Y + SpaceMath.Scale(far, SpaceMath.Cos(way)));
                    // beside the rock as it is seen: below the ships it may be wider than its circles, so the first place that is allowed may lie further off
                    var first = s.Why(big, At(off - 2 * M).X, At(off - 2 * M).Y, Data, nose); long most = off + 500 * M; while (off < most && s.Why(big, At(off + 10).X, At(off + 10).Y, Data, nose) != NoPlace.None) off += 5 * M;
                    if (off >= most) continue;
                    if (off > r.R + a.BoxWidthMm / 2 + Data.Params.BerthGapM * M) wider++;
                    Assert.True(SpaceScene.RockAir(a, At(off + 10).X, At(off + 10).Y, nose, s.RockSeen) >= Data.Params.BerthGapM * M - 1 * M);
                    rocks++;
                    foreach (var why in off > r.R + a.BoxWidthMm / 2 + Data.Params.BerthGapM * M ? [first] : new[] { first, s.Why(big, At(off + 10).X, At(off + 10).Y, Data, way) /* stern in the rock */ })
                    {
                        Assert.True(why is NoPlace.InTheRock or NoPlace.TooNear or NoPlace.OffTheField, $"{g.Id}: {why}");
                        if (why == NoPlace.InTheRock) inRock++;
                    }
                    LiesStill(s.Put(big, At(off + 10).X, At(off + 10).Y, nose, Data));
                }
        }
        output.WriteLine($"{beside} beside a friend, {rocks} beside a rock, {wider} of them where it is seen to be wider than its circles");
        Assert.True(beside >= 10 && rocks >= 20 && inRock > rocks, $"{beside} beside a friend, {rocks} beside a rock, {inRock} times in it");

        void LiesStill(SpaceScene put)
        {
            var b = Quiet(put);
            for (int t = 0; t < 100; t++) b.Step();
            foreach (int i in new[] { 0, 1, 2 }) Assert.Equal((put.Ships[i].X, put.Ships[i].Y, put.Ships[i].Heading), (b.Ships[i].Motion.Xmm, b.Ships[i].Motion.Ymm, b.Ships[i].Motion.H));
        }
    }

    // m7-space-battle T731: sent to the edge of a rock a ship comes to lie alongside it, its hull 40 to 120 m off, never in it on the way, where the preview showed it; sent away again it goes, and arrives. The enemy, and whoever nobody leads, lie where they can turn, as before
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SentAlongside(int which)
    {
        int near = 0, all = 0, shown = 0; long worst = 0; var late = new List<string>();
        foreach (var g in Grounds)
        {
            var s = Free(SpaceScene.Of(g, Hand, Collective, -1, 0, Data)) with { Person = 0 };
            var c = Data[s.Ships[which].Class];
            // places on the rim of a rock where this hull can lie along it, no two near each other
            var spots = new List<(long X, long Y)>();
            foreach (var r in s.RockCircles.Where(r => r.R > 150 * M && SpaceMath.Length(r.X, r.Y) < s.RadiusMm - 3 * Km).OrderBy(r => SpaceMath.Length(r.X - s.Ships[which].X, r.Y - s.Ships[which].Y)))
                for (int way = 0; way < SpaceMath.Turn && spots.Count < 3; way += 30 * SpaceMath.Degree)
                {
                    long off = r.R + c.BoxWidthMm / 2 + Data.Params.BerthGapM * M + 5 * M; (long X, long Y) p; int nose = SpaceMath.Wrap((long)way + SpaceMath.QuarterTurn);
                    for (long far = 0; ; far += 10 * M) { p = (r.X + SpaceMath.Scale(off + far, SpaceMath.Sin(way)), r.Y + SpaceMath.Scale(off + far, SpaceMath.Cos(way))); if (far > 400 * M || SpaceScene.RockAir(c, p.X, p.Y, nose, s.RockSeen) >= Data.Params.BerthGapM * M) break; } // beside the rock as it is seen
                    if (spots.All(q => SpaceMath.Length(p.X - q.X, p.Y - q.Y) > 3 * Km) && s.Ships.All(q => SpaceMath.Length(p.X - q.X, p.Y - q.Y) > 2 * Km) && s.BerthAt(c, p.X, p.Y, SpaceMath.Wrap((long)way + SpaceMath.QuarterTurn), Data.Params.BerthGapM * M) != null) spots.Add(p);
                }
            foreach (var want in spots)
            {
                var b = Quiet(s); b.Step(); var x = b.Ships[which];
                all++;
                var order = SpaceOrder.Move(which, want);
                if (all % 2 == 0)
                {
                    var p = b.Preview(order)!; for (int k = 0; k < 400 && p.Searching; k++) p = b.Preview(order, p)!;
                    if (p.Plan != null) { order = order with { Shown = p }; shown++; }
                }
                b.Submit(order);
                Motion? told = null;
                int t = 0; for (; t < 6000; t++)
                {
                    b.Step(); if (t == 2 && order.Shown != null) told = x.Plan?.Rest;
                    Assert.True(RockAir(s, x) >= 0, $"{g.Id} {c.Name} tick {t}: {RockAir(s, x) / M} m");
                    if (t > 5 && Lies(x) && (x.Order is not { Berth: not null } || x.Berth != null && !x.EasesIn)) break;
                }
                if (t == 6000) { late.Add($"{g.Id}: still under way, {Away(x.Motion, want.X, want.Y) / M} m"); continue; }
                long air = SpaceScene.RockAir(x.Class, x.Motion.Xmm, x.Motion.Ymm, x.Motion.H, s.RockSeen), miss = Away(x.Motion, want.X, want.Y);
                worst = Math.Max(worst, miss);
                Assert.True(air >= 0 || x.Berth == null, $"{g.Id} {c.Name}: {air / M} m from the rock as it is seen");
                if (air is >= 0 and <= 120 * M && miss <= 100 * M) near++; else late.Add($"{g.Id}: {air / M} m from the rock, {miss / M} m from the place");
                if (told is { } there && x.Berth != null) Assert.True(Away(x.Motion, there.Xmm, there.Ymm) < 10 * M, $"{g.Id}: shown {Away(x.Motion, there.Xmm, there.Ymm) / M} m beside where it lies");
                // and away again
                (long X, long Y) home = (s.Ships[which].X, s.Ships[which].Y);
                b.Submit(SpaceOrder.Move(which, home));
                for (t = 0; t < 6000; t++) { b.Step(); Assert.True(RockAir(s, x) >= 0, $"{g.Id} {c.Name} away, tick {t}"); if (t > 5 && Lies(x) && x.Berth == null) break; }
                Assert.True(Away(x.Motion, home.X, home.Y) < 60 * M, $"{g.Id} {c.Name}: {Away(x.Motion, home.X, home.Y) / M} m from home after {t} ticks");
                Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
            }
        }
        output.WriteLine($"{Hand.Line}: {near} of {all} close, {shown} shown before, worst {worst / M} m; {string.Join("; ", late)}");
        Assert.True(all >= 10 && near >= all * 9 / 10, $"{near} of {all}: {string.Join("; ", late)}");
    }

    // m7-space-battle T732: whatever a person orders among rocks and friends: no hull in a rock at any moment, nobody at rest in a friend's hull, nobody stuck in a berth, and the same battle again from its record
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ClicksAtRandomBesideRocks(ulong seed)
    {
        int berths = 0;
        foreach (var g in Grounds)
        {
            var s = Free(SpaceScene.Of(g, Hand, Collective, -1, 0, Data)) with { Person = 0 };
            var rng = new GameRng(seed); var b = Quiet(s, seed); var rocks = s.RockCircles.Where(r => SpaceMath.Length(r.X, r.Y) < s.RadiusMm - Km).ToArray(); if (rocks.Length == 0) continue;
            var own = b.Ships.Where(x => x.Side == 0).ToArray(); var was = new bool[own.Length];
            for (int t = 0; t < 4500; t++)
            {
                if (t % 150 == 0 && t < 3000)
                {
                    var r = rocks[rng.NextInt(0, rocks.Length - 1)]; int who = rng.NextInt(0, own.Length - 1), way = rng.NextInt(0, 359) * SpaceMath.Degree; long off = r.R + rng.NextInt(-100, 500) * M;
                    var o = SpaceOrder.Move(own[who].Id, (r.X + SpaceMath.Scale(off, SpaceMath.Sin(way)), r.Y + SpaceMath.Scale(off, SpaceMath.Cos(way))));
                    b.Submit(rng.NextInt(0, 2) == 0 ? o with { Facing = rng.NextInt(0, 359) * SpaceMath.Degree } : o);
                }
                b.Step();
                foreach (var x in own) { Assert.True(RockAir(s, x) >= 0, $"{g.Id} {x.Class.Name} tick {t}: {RockAir(s, x) / M} m"); if (x.Berth != null && !was[x.Id]) berths++; was[x.Id] = x.Berth != null; }
            }
            foreach (var x in own)
            {
                if (!Lies(x)) continue;
                Assert.True(x.Berth == null || x.EasesIn || SpaceScene.RockAir(x.Class, x.Motion.Xmm, x.Motion.Ymm, x.Motion.H, s.RockSeen) >= 0, $"{g.Id} {seed}: {x.Class.Name} lies on a rock as it is seen; {How(x)}");
                foreach (var f in own) if (f != x && Lies(f)) Assert.True(Air(x, f) >= -1 * M, $"{g.Id} {seed}: {x.Class.Name} and {f.Class.Name} {Air(x, f) / M} m; {How(x)}; {How(f)}");
            }
            foreach (var x in own) b.Submit(SpaceOrder.Move(x.Id, (s.Ships[x.Id].X, s.Ships[x.Id].Y)));
            for (int t = 0; t < 6000 && !own.All(x => x.Berth == null && Lies(x) && Away(x.Motion, s.Ships[x.Id].X, s.Ships[x.Id].Y) < 100 * M); t++) b.Step();
            foreach (var x in own) Assert.True(Away(x.Motion, s.Ships[x.Id].X, s.Ships[x.Id].Y) < 100 * M && x.Berth == null, $"{g.Id} {seed}: {x.Class.Name} is {Away(x.Motion, s.Ships[x.Id].X, s.Ships[x.Id].Y) / M} m from home, in a berth: {x.Berth != null}");
            Assert.Equal(b.StateHash(), SpaceRecord.Of(b.Record.Lines()).Again(Design, Data).StateHash());
        }
        output.WriteLine($"{berths} times alongside");
        static string How(SpaceShip x) => $"{x.Class.Name} at {x.Motion.Xmm / M} {x.Motion.Ymm / M} {x.Motion.H / SpaceMath.Degree}, told {x.Order}, berth {x.Berth} {(x.EasesIn ? "goes in" : "")} {(x.BerthFor == x.Order ? "for this order" : "")}, yields {x.YieldsTo}, shut by {x.ShutBy}, again {x.RetryAt}, adrift {x.Adrift}";
        Assert.InRange(berths, 20, 20 * Grounds.Count()); // of at most twenty orders on each ground: nobody goes in and out of one all the time
    }

    // m7-space-battle T733: the largest ship of a named fight between a rock and a friend, hull to hull on both sides, and sent beside another rock: it comes out along the rock, or the friend makes room, and it lies where it was shown
    [Fact]
    public void OutOfABerthWithAFriendInTheWay()
    {
        var data = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"));
        int all = 0, shut = 0, shown = 0; var wrong = new List<string>();
        foreach (var fight in SpaceFight.All(Design))
        {
            var s = fight.Scene(Design, data); if (s.Places < 0) continue;
            s = s with { Person = s.Places };
            var own = Enumerable.Range(0, s.Ships.Length).Where(i => data[s.Ships[i].Class] is var c && c.Side == s.Places && !c.Small && s.Task?.Docks(i) != true).OrderByDescending(i => data[s.Ships[i].Class].LengthMm).ToArray();
            if (own.Length < 2) continue;
            int big = own[0], friend = own[1], h = s.Ships[big].Heading, tried = 0; SpaceClass c = data[s.Ships[big].Class], cf = data[s.Ships[friend].Class];
            foreach (var r in s.RockCircles.Where(r => r.R > 200 * M))
                for (int k = -1; k <= 1 && tried < 4; k += 2)
                {
                    int way = SpaceMath.Wrap(h + k * (long)SpaceMath.QuarterTurn);
                    if (Beside(r, way, (x, y) => s.Why(big, x, y, data, h) == NoPlace.None) is not { } a) continue;
                    tried++;
                    var put = s.Put(big, a.X, a.Y, h, data);
                    long side = (c.BoxWidthMm + cf.BoxWidthMm) / 2 + 42 * M; var q = Off(a, way, side);
                    if (put.Why(friend, q.X, q.Y, data, h) != NoPlace.None) continue;
                    var b = SB.Create(put.Put(friend, q.X, q.Y, h, data), data, 1); var x = b.Ships[big];
                    for (int t = 0; t < 50; t++) b.Step();
                    // the nearest side of another rock, as it is seen
                    (long X, long Y)? goal = null;
                    foreach (var z in s.RockCircles.Where(z => z.R > 200 * M && SpaceMath.Length(z.X - a.X, z.Y - a.Y) is > 2500 * M and < 6 * Km).OrderBy(z => SpaceMath.Length(z.X - a.X, z.Y - a.Y)))
                        goal ??= Beside(z, SpaceMath.Wrap((long)h - SpaceMath.QuarterTurn), Open) ?? Beside(z, SpaceMath.Wrap((long)h + SpaceMath.QuarterTurn), Open);
                    if (goal is not { } to) continue;
                    all++; if (x.Berth != null) shut++;
                    var o = SpaceOrder.Move(big, to); Motion? said = null;
                    if (all % 2 == 0)
                    {
                        var v = b.Preview(o)!; for (int n = 0; n < 400 && v.Searching; n++) v = b.Preview(o, v)!;
                        if (v.Plan != null) { shown++; o = o with { Shown = v }; said = v.Plan.Rest; }
                    }
                    b.Submit(o);
                    int still = 0, most = 0;
                    for (int t = 0; t < 3000 && !x.Gone && b.Result == null; t++)
                    {
                        b.Step();
                        if (t > 5 && Lies(x) && (x.Order?.Berth == null ? x.Berth == null : x.Berth != null && !x.EasesIn && x.BerthFor == x.Order)) break;
                        most = Math.Max(most, still = x.Plan == null && x.Motion.Speed == 0 ? still + 1 : 0);
                    }
                    if (x.Gone || b.Result != null) continue; // the fight goes on meanwhile, and may be over
                    // half a minute is the slowest turn on the spot
                    if (most > 400 || Away(x.Motion, to.X, to.Y) > 60 * M || said is { } l && Away(x.Motion, l.Xmm, l.Ymm) > 20 * M) wrong.Add($"{fight.Id} {c.Name}: {Away(x.Motion, to.X, to.Y) / M} m from the place, still for {most} ticks, waits for {x.WaitsFor}");

                    bool Open(long px, long py) => SpaceScene.RockAir(c, px, py, h, s.RockSeen) >= 40 * M && SpaceMath.Length(px, py) < s.RadiusMm - 1500 * M;
                }
            static (long X, long Y) Off((long X, long Y) p, int way, long far) => (p.X + SpaceMath.Scale(far, SpaceMath.Sin(way)), p.Y + SpaceMath.Scale(far, SpaceMath.Cos(way)));
            (long X, long Y)? Beside(Circle r, int way, Func<long, long, bool> fits)
            {
                for (long off = r.R + c.BoxWidthMm / 2 + 41 * M; off < r.R + c.BoxWidthMm / 2 + 500 * M; off += 10 * M) if (Off((r.X, r.Y), way, off) is var p && fits(p.X, p.Y)) return p;
                return null;
            }
        }
        output.WriteLine($"{all} sent away, {shut} from between a rock and a friend, {shown} shown before; {string.Join("; ", wrong)}");
        Assert.True(all >= 10 && shut >= 5 && shown >= 5, $"{all}, {shut}, {shown}");
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    // m7-space-battle T750 (QA-262): sent to where it may turn, but over the wide foot of a rock as it is seen, however far in, a ship is given a place beside that foot, on every map: a Mender rested 506 m inside one
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void NobodyIsSentOntoAFoot(int which)
    {
        int all = 0, deep = 0; var stays = new List<string>();
        foreach (var g in Grounds)
        {
            var s = Free(SpaceScene.Of(g, Hand, Collective, -1, 0, Data)) with { Person = 0 };
            var c = Data[s.Ships[which].Class]; var rng = new GameRng(742); int here = 0;
            for (int k = 0; k < 20000 && here < 12; k++)
            {
                if (s.RockSeen.Length == 0) break;
                var r = s.RockSeen[rng.NextInt(0, s.RockSeen.Length - 1)]; int way = rng.NextInt(0, 359) * SpaceMath.Degree, nose = rng.NextInt(0, 359) * SpaceMath.Degree; long off = r.R * rng.NextInt(0, 100) / 100;
                long x = r.X + SpaceMath.Scale(off, SpaceMath.Sin(way)), y = r.Y + SpaceMath.Scale(off, SpaceMath.Cos(way));
                if (SpaceMath.Length(x, y) > s.RadiusMm - 2 * Km || SpaceScene.RockAir(c, x, y, nose, s.RockSeen) is var over && over > -20 * M) continue;
                if (s.RockCircles.Any(q => SpaceMath.Length(q.X - x, q.Y - y) < q.R + c.LengthMm / 2 + 150 * M)) continue; // there it may turn
                var b = Quiet(s); b.Step();
                b.Submit(SpaceOrder.Move(which, (x, y)) with { Facing = nose }); b.Step();
                if (b.Ships[which].Order is not { } o) continue;
                all++; here++; if (over < -250 * M) deep++;
                var (lx, ly) = o.Berth is { } at ? (at.X, at.Y) : o.Points[^1];
                if (SpaceScene.RockAir(c, lx, ly, nose, s.RockSeen) is var air && air < 0) stays.Add($"{g.Id} {over / M}>{air / M}");
            }
        }
        output.WriteLine($"{all} sent onto a foot, {deep} of them more than 250 m in; {stays.Count} go there: {string.Join(", ", stays)}");
        Assert.True(all >= 12 && deep >= 3 && stays.Count == 0, $"{stays.Count} of {all}");
    }

    // m7-space-battle T750 (QA-262), as most people do it: a plain click, nobody says where the nose is to point. The ship flies there, and where it comes to rest it lies beside the foot too. 15 m: it arrives a little off the way that was reckoned
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)] // as in the running game: the way is on the screen before the click
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void NobodyComesToRestOnAFoot(int which, bool shown)
    {
        var all = new List<(SpaceScene S, long X, long Y, string Id)>();
        foreach (var g in Grounds)
        {
            var s = Free(SpaceScene.Of(g, Hand, Collective, -1, 0, Data)) with { Person = 0 };
            var c = Data[s.Ships[which].Class]; var rng = new GameRng(742); int here = 0;
            for (int k = 0; k < 20000 && here < 24 && s.RockSeen.Length > 0; k++)
            {
                var r = s.RockSeen[rng.NextInt(0, s.RockSeen.Length - 1)]; int way = rng.NextInt(0, 359) * SpaceMath.Degree, nose = rng.NextInt(0, 359) * SpaceMath.Degree; long off = r.R * rng.NextInt(0, 100) / 100;
                long x = r.X + SpaceMath.Scale(off, SpaceMath.Sin(way)), y = r.Y + SpaceMath.Scale(off, SpaceMath.Cos(way));
                if (SpaceMath.Length(x, y) > s.RadiusMm - 2 * Km || SpaceScene.RockAir(c, x, y, nose, s.RockSeen) > -20 * M || s.RockCircles.Any(q => SpaceMath.Length(q.X - x, q.Y - y) < q.R + c.LengthMm / 2 + 150 * M)) continue;
                here++; all.Add((s, x, y, g.Id));
            }
        }
        var ends = new string[all.Count]; int rested = 0;
        Parallel.For(0, all.Count, i =>
        {
            var (s, x, y, id) = all[i]; var b = Quiet(s); b.Step(); var go = SpaceOrder.Move(which, (x, y)); b.Submit(shown ? go with { Shown = b.Preview(go) } : go); b.Step(); var ship = b.Ships[which];
            for (int t = 0, still = 0, nose = -1; t < 6000; t++) { b.Step(); still = Lies(ship) && ship.Motion.H == nose && !ship.EasesIn ? still + 1 : 0; nose = ship.Motion.H; if (still == 100) { Interlocked.Increment(ref rested); break; } } // it turns its nose when it is there
            ends[i] = SpaceScene.RockAir(ship.Class, ship.Motion.Xmm, ship.Motion.Ymm, ship.Motion.H, s.RockSeen) is var air && air < -15 * M ? $"{id} {air / M}" : "";
        });
        var stays = ends.Where(e => e != "").ToList();
        output.WriteLine($"{all.Count} plain clicks onto a foot, {rested} at rest; {stays.Count} lie on one: {string.Join(", ", stays)}");
        Assert.True(all.Count >= 12 && rested >= all.Count * 3 / 4 && stays.Count == 0, $"{stays.Count} of {all.Count}, {rested} at rest");
    }
}
