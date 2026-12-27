using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceFights;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Places and fleets apart from each other, ships that start hurt, and the record of such a battle. rule: m7-space-battle §20 (77-ground-and-specials part A)</summary>
public class SpaceGroundTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
    private static readonly SpaceFleet Hand = SpaceFleet.Of("Mandate", "Writ", "Mandate", "Mandate", "Writ", "Mandate", "Mandate", "Writ");
    private static readonly SpaceFleet Collective = SpaceFleet.Of("Wasp", "Rake", "Rake", "Wasp", "Rake", "Rake", "Rake", "Wasp");

    private static SpaceGround Shallows => SpaceGround.Load(Design, "shallows");

    // m7-space-battle T200: the first place is the field of the scene `first`, circle for circle, but for one stone: it stood before the bows of the north fleet, and the south start won 67 of 100 (order 104);
    // the first fight was measured with it and keeps it; every file of the folder is a place, in the order of their names
    [Fact]
    public void ThePlacesOfTheFolder()
    {
        var first = Scene("first");
        Assert.Equal(first.RadiusMm, Shallows.RadiusMm);
        const int Moved = 3;
        Assert.Equal(first.Rocks.Where(r => r.Id != Moved).SelectMany(r => r.Circles), Shallows.Rocks.Where(r => r.Id != Moved).SelectMany(r => r.Circles));
        Assert.Equal(first.Rocks.Where(r => r.Id != Moved).Select(r => (r.Id, r.Size, r.Look)), Shallows.Rocks.Where(r => r.Id != Moved).Select(r => (r.Id, r.Size, r.Look)));
        SpaceShape was = first.Rocks.Single(r => r.Id == Moved), now = Shallows.Rocks.Single(r => r.Id == Moved);
        Assert.Equal(was.Circles.Select(c => c with { X = c.X - 2700 * M, Y = c.Y - 2700 * M }), now.Circles); // the same stone, elsewhere
        Assert.Equal(first.Gas.SelectMany(g => g.Circles), Shallows.Gas.SelectMany(g => g.Circles));
        var all = SpaceGround.All(Design);
        Assert.Contains("shallows", all.Select(g => g.Id));
        Assert.Equal(all.Select(g => g.Id).Order(StringComparer.Ordinal), all.Select(g => g.Id));
        Assert.Equal(Directory.GetFiles(Path.Combine(Design, SpaceGround.Folder), "*.csv").Length, all.Length);
    }

    // m7-space-battle T200: a file that is no place says why
    [Theory]
    [InlineData("p,field,0,,0,0,7500,,x\np,side,0,,0,-5000,,0,x", "side 1")]
    [InlineData("p,side,0,,0,-5000,,0,x\np,side,1,,0,5000,,180,x", "no field")]
    [InlineData("p,field,0,,0,0,7500,,x\np,side,0,,0,-5000,,0,x\np,side,1,,0,8000,,180,x", "off the field")]
    [InlineData("p,field,0,,0,0,7500,,x\nq,rock,0,small,0,0,100,,x", "not 'q'")]
    [InlineData("p,field,0,,0,0,7500,,x\np,ship,0,Writ,0,0,,0,x", "no 'ship'")]
    [InlineData("p,field,0,,0,0,7500,,x\np,rock,0,small,0,0,0,,x", "above 0")]
    [InlineData("p,field,0,,0,0,7500,,x\np,side,0,,0,-5000,,0,x\np,side,1,,0,5000,,180,x\np,wide,3,,0,0,,,x", "wide field for rock 3")]
    [InlineData("p,field,0,,0,0,7500,,x\np,side,0,,0,-5000,,0,x\np,side,1,,0,5000,,180,x\np,rock,3,small,0,0,100,,x\np,wide,3,,0,11000,,,x", "stands off")]
    [InlineData("p,field,0,,0,0,7500,,x\np,wide,3,,0,0,,,x\np,wide,3,,0,9,,,x", "two places")]
    public void AFileThatIsNoPlace(string rows, string why)
    {
        var e = Assert.Throws<DataLoadException>(() => SpaceGround.Load(CsvTable.Parse("scene,kind,id,name,x_m,y_m,radius_m,heading_deg,source\n" + rows + "\n", "test"), "p"));
        Assert.Contains(why, e.Message);
    }

    // m7-space-battle T201: with an Edict the field is 22 km across; a rock moves out as one body round the point it is drawn at and grows by a fifth, and the drawn rock does the same
    [Fact]
    public void AWideField()
    {
        foreach (var g in SpaceGround.All(Design))
        {
            var w = g.Wide;
            Assert.True(w.IsWide);
            Assert.Same(w, w.Wide);
            Assert.Equal(g.RadiusMm * 22 / 15, w.RadiusMm);
            foreach (var (a, b) in g.Rocks.Concat(g.Gas).Zip(w.Rocks.Concat(w.Gas)))
            {
                var (from, to) = (a.Middle, b.Middle);
                var (x, y) = a.InWide ?? (from.X * 22 / 15, from.Y * 22 / 15);
                Assert.InRange(to.X - x, -1000, 1000); // a look is in whole metres
                Assert.InRange(to.Y - y, -1000, 1000);
                foreach (var (p, q) in a.Circles.Zip(b.Circles))
                {
                    Assert.Equal(p.R * 12 / 10, q.R);
                    Assert.InRange(q.X - to.X - (p.X - from.X) * 12 / 10, -1000, 1000);
                    Assert.InRange(q.Y - to.Y - (p.Y - from.Y) * 12 / 10, -1000, 1000);
                }
            }
        }
        Assert.Equal(11_000_000, Shallows.Wide.RadiusMm);
        Assert.Equal("""{"shape":211,"at":[-5676,4092,-486],"r":1836,"stretch":[1.2,0.8,0.95],"turn":[0.3,0.7,0.1]}""", Shallows.Wide.Rocks[0].Look);
    }

    // m7-space-battle T207: only in the wide field does a rock of The Shallows stand elsewhere, as one body with what is drawn, and an Edict has a way through the middle there
    [Fact]
    public void ARockElsewhereInTheWideField()
    {
        var a = Assert.Single(Shallows.Rocks, r => r.InWide != null);
        var b = Assert.Single(Shallows.Wide.Rocks, r => r.Id == a.Id);
        Assert.Equal((5, (4_972_000L, 4_312_000L)), (a.Id, a.InWide!.Value));
        Assert.Equal((2_790_000L, 2_340_000L), a.Middle);
        Assert.Equal(a.InWide, b.Middle);
        Assert.Equal(new Circle(4_972_000 + 8_000 * 12 / 10, 4_312_000 + 5_000 * 12 / 10, 124_000 * 12 / 10), Assert.Single(b.Circles));
        Assert.Contains("\"at\":[4972,4312,-38]", b.Look);
        SpaceFleet edict = SpaceFleet.Of("Edict");
        Assert.True(Shallows.For(Collective, edict, -1, Real).IsWide);
        Assert.False(Shallows.For(Collective, Hand, -1, Real).IsWide);
    }

    // m7-space-battle T207: sent at a place in the far half it takes the street, not the way round the field: after 155 s it was 10 km away and more, now less than 8
    [Fact]
    public void AnEdictTakesTheStreetOfTheShallows()
    {
        var wide = Shallows.Wide;
        var from = wide.Sides[0];
        var b = SB.Create(new SpaceScene("wide", wide.RadiusMm, wide.Rocks, wide.Gas, [new SpaceStart("Edict", from.X, from.Y, from.Heading)]), Sheet, 1, true);
        long x = 2_000 * M, y = 5_500 * M;
        b.Submit(SpaceOrder.Move(0, (x, y)));
        while (b.Tick < 1550) b.Step();
        Assert.InRange(Away(b.Ships[0].Motion, x, y) / M, 0, 8_000);
    }

    // m7-space-battle T207, order 103: right of the middle an Edict crosses the river of The Rings in less than 150 s, both ways (it was 293 to 442 s, by the left gate); the small field has no stone elsewhere
    [Theory]
    [InlineData(2_000, 1)] [InlineData(3_000, 1)] [InlineData(2_000, -1)] [InlineData(3_000, -1)]
    public void AnEdictTakesTheRightGateOfTheRings(int east, int way)
    {
        var wide = SpaceGround.Load(Design, "rings").Wide;
        long x = east * M, y = 3_200 * M * way;
        var b = SB.Create(new SpaceScene("wide", wide.RadiusMm, wide.Rocks, wide.Gas, [new SpaceStart("Edict", x, -y, way > 0 ? 0 : 180_000_000)]), Sheet, 1, true);
        b.Submit(SpaceOrder.Move(0, (x, y)));
        while (b.Tick < 1500 && Away(b.Ships[0].Motion, x, y) > 500 * M) b.Step();
        Assert.InRange(b.Tick, 1, 1499);
    }

    // m7-space-battle T202: two fleets of eight in every place, either side at either start, forty numbers: nobody in a rock, in gas or too near to somebody, bows to the enemy; the same number, the same places
    [Fact]
    public void WhereTheShipsStand()
    {
        foreach (var g in SpaceGround.All(Design).SelectMany(g => new[] { g, g.Wide }))
            foreach (var (one, two) in new[] { (Hand, Collective), (Collective, Hand) })
            {
                var seen = new HashSet<string>();
                for (ulong n = 0; n < 40; n++)
                {
                    var s = SpaceScene.Of(g, one, two, 1, n, Real);
                    Assert.Null(SB.NoStart(s, Real));
                    Assert.Equal(s.Ships.Select(x => (x.Class, x.X, x.Y, x.Heading, x.Escorts, x.Bearing)), SpaceScene.Of(g, one, two, 1, n, Real).Ships.Select(x => (x.Class, x.X, x.Y, x.Heading, x.Escorts, x.Bearing)));
                    Assert.True(seen.Add(string.Join(' ', s.Ships.Select(x => (x.X, x.Y)))), $"{g.Id}: {n} is a start there was before");
                    foreach (var (x, i) in s.Ships.Select((x, i) => (x, i)))
                    {
                        Assert.All(g.Gas.SelectMany(q => q.Circles), q => Assert.True(SpaceMath.Length(x.X - q.X, x.Y - q.Y) >= q.R + Real[x.Class].LengthMm / 2));
                        Assert.InRange(Math.Abs(SpaceMath.Delta(g.Sides[i < 8 ? 0 : 1].Heading, x.Heading)), 0, 10 * Deg);
                        Assert.Equal(i < 8, SpaceMath.Length(x.X - g.Sides[0].X, x.Y - g.Sides[0].Y) < SpaceMath.Length(x.X - g.Sides[1].X, x.Y - g.Sides[1].Y));
                    }
                }
            }
    }

    // m7-space-battle T202: on an open field: the biggest in the middle, 1.3 km apart, side by side; scouts 2 km ahead, each with a big one of its own
    [Fact]
    public void TheLineUp()
    {
        var open = Shallows with { Rocks = ImmutableArray<SpaceShape>.Empty, Gas = ImmutableArray<SpaceShape>.Empty };
        var s = SpaceScene.Of(open, SpaceFleet.Of("Mandate", "Writ", "Mandate", "Writ", "Mandate"), SpaceFleet.Of("Wasp", "Wasp"), 0, 0, Real).Ships;
        var (side, far) = (new SideStart(s[0].X, s[0].Y, 0), s[5].Y); // so far in as both fleets ask for: T208
        Assert.InRange(side.Y, open.Sides[0].Y, 0);
        Assert.Equal(new[] { -1300 * M, 1300 * M }, new[] { s[2].X - side.X, s[4].X - side.X }.Order());
        Assert.All(new[] { 0, 2, 4 }, i => Assert.Equal((side.Y, 0, -1), (s[i].Y, s[i].Heading, s[i].Escorts)));
        Assert.All(new[] { 1, 3 }, i => Assert.Equal(side.Y + 2000 * M, s[i].Y));
        Assert.Equal(2, new[] { s[1].Escorts, s[3].Escorts }.Distinct().Count());
        Assert.All(s.Skip(5), w => Assert.Equal(far, w.Y)); // nobody to be ahead of
    }

    // m7-space-battle T202: a troop ship never starts in front of the big gun that is nearest to it, on any place, on either side, however the rocks lie
    [Fact]
    public void TroopShipsStartBehindTheGuns()
    {
        SpaceFleet hand = SpaceFleet.Parse("Mandate+Warrant*2+Bond+Bond II"), collective = SpaceFleet.Parse("Rake+Grudge+Mule+Barge");
        foreach (var ground in SpaceGround.All(Design))
            foreach (bool turned in new[] { false, true })
                for (ulong n = 0; n < 6; n++)
                {
                    var scene = turned ? SpaceScene.Of(ground, collective, hand, -1, n, Real) : SpaceScene.Of(ground, hand, collective, -1, n, Real);
                    for (int side = 0; side < 2; side++)
                    {
                        var own = scene.Ships.Where(s => Real[s.Class].Side == side).ToList(); bool north = ground.Sides[side == scene.FirstSide ? 0 : 1].Heading != 0;
                        long Ahead(SpaceStart s) => north ? -s.Y : s.Y;
                        foreach (var t in own.Where(s => Real[s.Class].Small && Real[s.Class].Troops > 0))
                        {
                            var gun = own.Where(s => !Real[s.Class].Small).MinBy(s => SpaceMath.Length(s.X - t.X, s.Y - t.Y))!;
                            Assert.True(Ahead(t) < Ahead(gun), $"{ground.Id} {n}: {t.Class} {(Ahead(t) - Ahead(gun)) / M} m in front of {gun.Class}");
                        }
                    }
                }
    }

    // m7-space-battle T209: with two big guns and more each has its own troop ship or carrier straight behind it, a third one shares; with one gun they stand side by side behind it
    [Fact]
    public void OneBehindEachBigGun()
    {
        var open = Shallows with { Rocks = [], Gas = [] };
        // to the right of the first gun and behind it, metres
        (long Right, long Behind)[] Own(string fleet)
        {
            var own = SpaceScene.Of(open, SpaceFleet.Parse(fleet), SpaceFleet.Of("Rake"), 1, 0, Real).Ships.Where(x => Real[x.Class].Side == 0).ToArray();
            double turn = own[0].Heading / (double)SpaceMath.Turn * Math.Tau;
            return own.Select(x => (X: x.X - own[0].X, Y: x.Y - own[0].Y)).Select(d => ((long)Math.Round((d.X * Math.Cos(turn) - d.Y * Math.Sin(turn)) / M), -(long)Math.Round((d.X * Math.Sin(turn) + d.Y * Math.Cos(turn)) / M))).ToArray();
        }
        var two = Own("Mandate+Decree+Bond+Bond II");
        long other = two[1].Right;
        Assert.InRange(Math.Abs(other), 1299, 1301);
        Assert.Equal(new[] { (0L, 1100L), (other, 1100L) }.Order(), two.Skip(2).Order());
        var three = Own("Mandate+Decree+Bond+Bond II+Bond").Skip(2).ToArray();
        Assert.All(three, r => Assert.InRange(r.Behind, 1000, 1200));
        Assert.Equal(1, three.Count(r => Math.Abs(r.Right - other) < Math.Abs(r.Right)));
        var one = Own("Mandate+Bond+Bond II").Skip(1).Order().ToArray();
        Assert.All(one, r => Assert.Equal(1000, r.Behind));
        Assert.True(one[0].Right is >= -700 and <= -500 && one[1].Right is >= 500 and <= 700);
    }

    /// <summary>The named fights, and with who comes on Hard only (31.1) once more.</summary>
    private static IEnumerable<SpaceFight> Named => SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).SelectMany(f => f.HardAlso.IsEmpty ? new[] { f } : new[] { f, f.On(AdmiralGrade.Hard) });

    // m7-space-battle T391: nobody of a fleet of three and more stands where its biggest ship turns or in its way for 3 km straight ahead of its bow, random shift, rocks and all: every named fight from
    // twelve starts, drawn fleets, and the biggest ones on every place. Before, the Edict of What the Hand Left had a Mandate beside its stern and three ships before its bow, and lost three minutes
    [Fact]
    public void TheBiggestHasItsWayFree()
    {
        var scenes = Named.SelectMany(f => Enumerable.Range(0, 12).Select(n => (Name: $"{f.Id} {n}", Scene: f.Scene(Design, Real, (ulong)n)))).ToList();
        var places = SpaceGround.All(Design);
        SpaceFleet hand = SpaceFleet.Parse("Edict+Mandate*2+Decree+Injunction+Writ*3"), collective = SpaceFleet.Parse("Barricade+Ark+Shiv+Rake+Dodger*2+Wasp*2");
        foreach (var g in places) for (ulong n = 0; n < 6; n++) scenes.Add(($"{g.Id} {n}", SpaceScene.Of(g, hand, collective, -1, n, Real)));
        for (ulong n = 0; n < 120; n++)
        {
            var one = SpaceFleet.Against(collective, 0, n, Real);
            scenes.Add(($"drawn {n}", SpaceScene.Of(places[(int)n % places.Length], one, SpaceFleet.Against(one, 1, n, Real), (int)n % 2, n, Real)));
        }
        int asked = 0;
        foreach (var (name, scene) in scenes)
            foreach (var fleet in scene.Ships.GroupBy(s => Real[s.Class].Side).Select(g => g.ToList()).Where(f => f.Count >= 3))
            {
                if (fleet.Where(s => SpaceScene.Part(Real[s.Class]) == FleetPart.Line).MaxBy(s => Real[s.Class].HullMilli) is not { } big) continue;
                long ex = big.X + SpaceMath.Scale(3000 * M, SpaceMath.Sin(big.Heading)), ey = big.Y + SpaceMath.Scale(3000 * M, SpaceMath.Cos(big.Heading));
                foreach (var s in fleet.Where(s => s != big))
                {
                    long room = Math.Max(1000 * M, (Real[s.Class].LengthMm + Real[big.Class].LengthMm) / 2), off = Routes.Near(big.X, big.Y, ex, ey, s.X, s.Y);
                    Assert.True(off >= room, $"{name}: {s.Class} {off / M} m from the way of {big.Class}, {room / M} m are needed");
                    asked++;
                }
            }
        Assert.True(asked > 2000, $"{asked} ships looked at");
    }

    // m7-space-battle T392: no ship starts in a hole among the rocks that is too narrow for it: from every start a way leads to where the enemy starts, or to the middle. Every named fight from twelve starts, two full
    // fleets on every place from six. Before, a ship could not leave its start in 3 of 144
    [Fact]
    public void NobodyIsShutIn()
    {
        var scenes = Named.SelectMany(f => Enumerable.Range(0, 12).Select(n => (Name: $"{f.Id} {n}", Scene: f.Scene(Design, Real, (ulong)n)))).ToList();
        foreach (var g in SpaceGround.All(Design)) for (ulong n = 0; n < 6; n++) scenes.Add(($"{g.Id} {n}", SpaceScene.Of(g, Hand, Collective, -1, n, Real)));
        foreach (var (name, scene) in scenes)
            foreach (var s in scene.Ships)
            {
                var c = Real[s.Class];
                var to = scene.Ground!.Sides[c.Side == scene.FirstSide ? 1 : 0];
                var rooms = scene.RockCircles.Select(q => q with { R = q.R + c.RockRoomMm + Planner.RockSpareMm }).ToList();
                Assert.False(Routes.ShutOff(s.X, s.Y, to.X, to.Y, rooms, scene.RadiusMm - 1000) && Routes.ShutOff(s.X, s.Y, 0, 0, rooms, scene.RadiusMm - 1000), $"{name}: {s.Class} at {s.X / M}, {s.Y / M} does not get away");
            }
    }

    // m7-space-battle T460: a carrier starts where everything it has aboard can leave over its bow. Every named fight from twelve starts, and its fleets on every other place. Before, the six
    // squadrons of the Tender in Burn the Books stayed aboard from every start: its bow stood before a gun station
    [Fact]
    public void NoSquadronIsShutIn()
    {
        var fights = Named.ToList();
        var scenes = fights.SelectMany(f => Enumerable.Range(0, 12).Select(n => (Name: $"{f.Id} {n}", Scene: f.Scene(Design, Real, (ulong)n)))).ToList();
        var grounds = SpaceGround.All(Design);
        scenes.AddRange(grounds.SelectMany((g, k) => fights.Select((f, n) => ($"{f.Id} on {g.Id}", SpaceScene.Of(g, f.Fleets[0], f.Fleets[1], -1, (ulong)(k + n), Real)))));
        int carriers = 0;
        Parallel.ForEach(scenes, q =>
        {
            var b = SB.Create(q.Scene, Real, 1, false, true);
            var own = b.Ships.Where(s => b.Fighters.Any(f => f.Carrier == s.Id)).ToList();
            foreach (var f in b.Fighters.Where(f => f.Carrier >= 0).ToList()) b.Submit(SpaceOrder.Launch(f.Id)); // each by itself: told to a carrier, its bombers wait for a shield to fall (§14.17)
            for (int t = 0; t < 150; t++) b.Step();
            foreach (var s in own) Assert.True(s.Gone || !b.Fighters.Any(f => f.Carrier == s.Id && !f.Out), $"{q.Name}: a squadron of the {s.Class.Name} is still aboard");
            Interlocked.Add(ref carriers, own.Count);
        });
        Assert.True(carriers > 300, $"{carriers} carriers");
    }

    // m7-space-battle T203: the plain line-up of the first four ships in the first place is the start of the scene `first`, but for how far apart the two sides start (T208). Where the
    // place is too narrow for that distance, scouts stand less far ahead: here it is wide enough
    [Fact]
    public void TheFirstFourStandWhereTheyAlwaysDid()
    {
        var scene = SpaceScene.Of(Shallows with { Rocks = [], Gas = [] }, SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Wasp"), -1, 0, SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { StartFlyTicks = 300 }));
        (long X, long Y) In(int side) => (Shallows.Sides[side].X - scene.Ground!.Sides[side].X, Shallows.Sides[side].Y - scene.Ground.Sides[side].Y);
        Assert.Equal(Scene("first").Ships.Select(x => (x.Class, x.X, x.Y, x.Heading)), scene.Ships.Select((x, i) => (x.Class, x.X + In(i / 2).X, x.Y + In(i / 2).Y, x.Heading)));
    }

    // m7-space-battle T208: how far apart two fleets start follows from where the first gun can hit and from the slowest big ship of those who come; never nearer than 7.5 km, with an
    // Edict 16 km, in a place whose file says so (`near`) 9.5 km, never further off than the file of the place says, both sides further in by the same; a fleet with a pack of fast scouts starts 1.5 km further off
    [Fact]
    public void HowFarApartTheyStart()
    {
        long Apart(SpaceGround g) => SpaceMath.Length(g.Sides[0].X - g.Sides[1].X, g.Sides[0].Y - g.Sides[1].Y) / M;
        long At(string one, string two, int attacker) => Apart(Shallows.For(SpaceFleet.Parse(one), SpaceFleet.Parse(two), attacker, Real));
        // the Mender's 4.0 km reach the Writ, 2 km ahead of the Decree; the Decree flies 80.5 m/s (70 and 15 of 100 on top, Paul 2026-12-25) for 70 s
        Assert.InRange(At("Decree+Writ", "Mender+Dodger*2", 0), 11_590, 11_690);
        Assert.InRange(At("Decree+Writ", "Mender+Dodger*2", 1), At("Decree+Writ", "Mender+Dodger*2", 0) + 100, 12_600); // the Mender is the faster one of the two
        Assert.InRange(At("Decree*2+Statute", "Shiv+Grudge+Wasp*3", 0) - At("Decree*2+Statute", "Shiv+Grudge+Wasp*2", 0), 1_499, 1_501);
        Assert.InRange(At("Bond", "Barge", -1), 7_499, 7_501);
        // two hits on the engines of the Decree that comes, and it starts nearer by as much as it is slower in these 70 s; with four it cannot come at all, and the Writ's pace counts
        long Hurt(int hits) => Apart(Shallows.For(new SpaceFleet(ImmutableArray.Create(new FleetShip("Decree") { Hits = ImmutableArray.Create(0, 0, 0, hits, 0) }, new FleetShip("Writ"))), SpaceFleet.Parse("Mender+Dodger*2"), 0, Real));
        Assert.InRange(Hurt(0) - Hurt(2) - (Flight.TopSpeed(Real["Decree"], 0) - Flight.TopSpeed(Real["Decree"], 2)) * 700 / 1_000_000, -1, 1);
        Assert.InRange(Hurt(0) - Hurt(4) - (Real["Decree"].TopSpeed - Real["Writ"].TopSpeed) * 700L / 1_000_000, -1, 1);
        var kept = SpaceGround.Load(CsvTable.Parse(File.ReadAllText(Path.Combine(Design, SpaceGround.Folder, "shallows.csv")).TrimEnd() + "\nshallows,near,0,,0,0,9500,,test\n", "test"), "shallows"); // no place has such a row today
        Assert.InRange(Apart(kept.For(SpaceFleet.Of("Bond"), SpaceFleet.Of("Barge"), -1, Real)), 9_499, 9_501);
        Assert.InRange(At("Edict", "Wasp", -1), 15_999, 16_001);
        foreach (var ground in SpaceGround.All(Design))
            foreach (var g in new[] { ground, ground.Wide })
                foreach (int attacker in new[] { -1, 0, 1 })
                {
                    var near = g.For(Hand, Collective, attacker, Real);
                    Assert.InRange(Apart(near), 7_499, Apart(g));
                    Assert.Equal(near.Sides[0].Y - g.Sides[0].Y, g.Sides[1].Y - near.Sides[1].Y);
                    Assert.Equal(g.Sides.Select(s => s.Heading), near.Sides.Select(s => s.Heading));
                    Assert.Equal(near.Sides, near.For(Hand, Collective, attacker, Real).Sides); // from another start of the same battle
                }
    }

    // m7-space-battle T208: a place may say where both sides start when the one of start 1 attacks (rows `comes`): 7.5 km apart and more; only then, never with an Edict, never when nobody was there first; turned halfway round it is start 0, a quarter round there is none.
    // Whoever defends stands in its own third all the same
    [Fact]
    public void WhereTheyComeOutOfTheDeepAmongTheRocks()
    {
        var ice = SpaceGround.Load(Design, "icering");
        (long X, long Y)[] At(SpaceGround g, SpaceFleet first, SpaceFleet second, int attacker) => SpaceScene.Of(g, first, second, attacker, 1, Real).Ground!.Sides.Select(s => (s.X / M, s.Y / M)).ToArray();
        Assert.Equal(new[] { (0L, -5_300L), (700L, 2_200L) }, At(ice, Hand, Collective, 1));
        Assert.Equal(new[] { (0L, -5_300L), (700L, 2_200L) }, At(ice, Collective, Hand, 0));
        Assert.Equal(new[] { (-700L, -2_200L), (0L, 5_300L) }, At(ice.Turned(180, false), Hand, Collective, 0));
        Assert.Equal(new[] { (0L, -5_300L), (-700L, 2_200L) }, At(ice.Turned(0, true), Hand, Collective, 1));
        foreach (var (g, attacker) in new[] { (ice, 0), (ice, -1), (ice.Turned(180, false), 1), (ice.Turned(90, false), 1) })
            Assert.Equal(g.For(Hand, Collective, attacker, Real).Sides.Select(s => (s.X / M, s.Y / M)), At(g, Hand, Collective, attacker));
        Assert.Equal(ice.For(SpaceFleet.Of("Edict"), Collective, 1, Real).Sides.AsEnumerable(), SpaceScene.Of(ice, SpaceFleet.Of("Edict"), Collective, 1, 1, Real).Ground!.Sides);
        foreach (var g in SpaceGround.All(Design).Where(g => !g.Comes.IsEmpty)) Assert.InRange(SpaceMath.Length(g.Comes[0].X - g.Comes[1].X, g.Comes[0].Y - g.Comes[1].Y) / M, 7_500, 2 * g.RadiusMm / M);
        for (ulong n = 0; n < 8; n++) foreach (var (first, second, attacker) in new[] { (Hand, Collective, 1), (Collective, Hand, 0) })
            {
                var s = SpaceScene.Of(ice, first, second, attacker, n, Real);
                Assert.Null(SB.NoStart(s, Real));
                Assert.All(Enumerable.Range(0, first.Ships.Length), i => Assert.Equal(NoPlace.None, s.Why(i, s.Ships[i].X, s.Ships[i].Y, Real)));
            }
        string file = File.ReadAllText(Path.Combine(Design, SpaceGround.Folder, "shallows.csv")).TrimEnd() + "\n";
        foreach (string wrong in new[] { "shallows,comes,1,,0,3000,,180,test\n", "shallows,comes,0,,0,-5000,,0,test\nshallows,comes,1,,0,9000,,180,test\n" })
            Assert.Throws<DataLoadException>(() => SpaceGround.Load(CsvTable.Parse(file + wrong, "test"), "shallows"));
    }

    // m7-space-battle T208: every named fight nine times, two Normal admirals: the first shell in the median between 30 and 70 s, never before 20
    [Fact, Trait("Category", "Play")]
    public void TheFirstShellWithinAMinute()
    {
        const int Times = 9;
        var fights = SpaceFight.All(Design).Where(f => !f.Fleets.IsEmpty).ToArray();
        var shots = new int[fights.Length * Times];
        Parallel.For(0, shots.Length, i =>
        {
            ulong n = (ulong)(i % Times + 1);
            var b = SB.Create(fights[i / Times].Scene(Design, Real, n), Real, n, false, true);
            ISpaceCommander[] led = { new ComputerAdmiral(0, AdmiralGrade.Normal, n), new ComputerAdmiral(1, AdmiralGrade.Normal, n + 1_000_003) };
            while (shots[i] == 0 && b.Tick < 3000)
            {
                b.Step();
                if (b.DrainEvents().Any(e => e is TurnFired)) shots[i] = b.Tick;
                for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o);
            }
        });
        for (int f = 0; f < fights.Length; f++)
        {
            var own = shots.Skip(f * Times).Take(Times).Order().ToArray();
            string all = $"{fights[f].Id}: {string.Join(' ', own.Select(t => t / 10))} s";
            Assert.True(own[0] >= 200 && own[Times / 2] is >= 300 and <= 700, all);
        }
    }

    // m7-space-battle T203: who can meet
    [Fact]
    public void WhoCannotMeet()
    {
        SpaceScene Of(SpaceFleet a, SpaceFleet b, int attacker = -1) => SpaceScene.Of(Shallows, a, b, attacker, 0, Real);
        var rake = SpaceFleet.Of("Rake");
        Assert.Throws<ArgumentException>(() => Of(SpaceFleet.Of(), rake));
        Assert.Throws<ArgumentException>(() => Of(SpaceFleet.Of(Enumerable.Repeat("Writ", 9).ToArray()), rake));
        Assert.Throws<ArgumentException>(() => Of(SpaceFleet.Of("Writ", "Wasp"), rake));
        Assert.Throws<ArgumentException>(() => Of(SpaceFleet.Of("Wasp"), rake));
        Assert.Throws<ArgumentException>(() => Of(SpaceFleet.Of("Writ"), rake, 2));
        Assert.Equal(1, Of(rake, SpaceFleet.Of("Writ")).FirstSide);
    }

    // m7-space-battle T204: a ship starts as hurt as it is, and its shield as full as the hull that is left allows; with a dead generator it has none, with dead engines it lies there
    [Fact]
    public void ShipsThatStartHurt()
    {
        var fleet = new SpaceFleet(ImmutableArray.Create(
            new FleetShip("Mandate") { HullMilli = 1_100_000, Hits = ImmutableArray.Create(0, 2, 0, 0, 4) },
            new FleetShip("Mandate") { Hits = ImmutableArray.Create(4, 0, 0, 4, 0) }));
        var b = SB.Create(SpaceScene.Of(Shallows, fleet, SpaceFleet.Of("Rake"), 1, 0, Real), Real, 1);
        ShipView Ship(int id) => b.View(0).Ship(id)!;
        Assert.Equal((1_100_000, SpaceDamage.ShieldCap(Real["Mandate"], 1_100_000), "jump"), (Ship(0).Hull, Ship(0).Shield, Ship(0).CannotLeave));
        Assert.Equal(new[] { 0, 2, 0, 0, 4 }, Ship(0).Systems);
        Assert.Equal((Real["Mandate"].HullMilli, 0, "engines"), (Ship(1).Hull, Ship(1).Shield, Ship(1).CannotLeave));
        b.Submit(SpaceOrder.Move(0, (0, 0))); b.Submit(SpaceOrder.Move(1, (0, 0)));
        var from = (Ship(1).Motion.Xmm, Ship(1).Motion.Ymm);
        for (int k = 0; k < 100; k++) b.Step();
        Assert.True(Ship(0).Motion.Speed > 0);
        Assert.Equal((from, 0), ((Ship(1).Motion.Xmm, Ship(1).Motion.Ymm), Ship(1).Shield));
    }

    // m7-space-battle T205: the record of such a battle names the place, both fleets as they came, who attacked and the number; it is fought again from there, and the same fleets from another start
    [Fact]
    public void ItsRecord()
    {
        var hand = new SpaceFleet(ImmutableArray.Create(new FleetShip("Mandate") { HullMilli = 2_000_000, Hits = ImmutableArray.Create(1, 0, 3, 0, 0), Squadrons = ImmutableArray.Create("Sickle", "Gleaner") }, new FleetShip("Writ"), new FleetShip("Writ")));
        var b = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Rake", "Rake", "Wasp"), hand, 1, 7, Real), Real, 3);
        var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Result == null && b.Tick < 1500) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(("shallows", 7UL, (false, 1, 1)), (record.Scene, record.Start, record.Set));
        var again = record.Again(Design, Real);
        Assert.Null(record.PartsAt);
        Assert.Equal((b.Tick, b.StateHash()), (again.Tick, again.StateHash()));
        Assert.Equal(b.Record.Lines(), again.Record.Lines());
        var fleet = again.Scene.Fleet(0, Real).Ships;
        Assert.Equal(hand.Ships.Select(s => (s.Class, s.HullMilli)), fleet.Select(s => (s.Class, s.HullMilli)));
        Assert.Equal(hand.Ships[0].Hits.AsEnumerable(), fleet[0].Hits); Assert.Equal(hand.Ships[0].Squadrons.AsEnumerable(), fleet[0].Squadrons);
        var other = again.Scene.Start(8, Real);
        Assert.Equal((8UL, 1, 1, "shallows"), (other.Number, other.Attacker, other.FirstSide, other.Ground!.Id));
        Assert.Equal(again.Scene.Start(7, Real).Ships.Select(s => (s.X, s.Y, s.Heading)), b.Scene.Ships.Select(s => (s.X, s.Y, s.Heading)));
        Assert.NotEqual(other.Ships.Select(s => (s.X, s.Y)), b.Scene.Ships.Select(s => (s.X, s.Y)));
    }

    // m7-space-battle T206: what is left of a fleet goes on to the next place as it is
    [Fact]
    public void WhatIsLeftFightsOn()
    {
        var b = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of("Mandate", "Writ"), SpaceFleet.Of("Rake", "Wasp"), -1, 0, Real), Real, 1);
        var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Result == null) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        int won = b.Result!.Winner;
        var left = b.View(won).Ships.Where(s => s.Side == won).ToList();
        var next = SB.Create(SpaceScene.Of(Shallows, SpaceFleet.Of(left), won == 0 ? SpaceFleet.Of("Rake") : SpaceFleet.Of("Mandate"), won, 0, Real), Real, 2);
        Assert.Equal(left.Select(s => (s.Class.Name, s.Hull)), next.Ships.Take(left.Count).Select(s => (s.Class.Name, s.Hull)));
        Assert.All(left.Zip(next.Ships), p => Assert.Equal(p.First.Systems, Enum.GetValues<SpaceSystem>().Select(k => p.Second.Hits(k))));
        Assert.True(left.Any(s => s.Hull < s.Class.HullMilli), "a battle that hurts nobody shows nothing");
    }

    // m7-space-battle §31.9, T374: a mark lies round something that stands there and goes with it, in the wide field too: the ring of the Tabularium is 2 km from the wall of the moon, 1.8 where a dock sticks out of it
    [Fact]
    public void AMarkLiesRoundItsBody()
    {
        var charter = SpaceGround.Load(Design, "charter");
        foreach (var g in new[] { charter, charter.Wide })
        {
            var mark = Assert.Single(g.Marks);
            Assert.Equal("Tabularium", mark.Name);
            var moon = g.Rocks.MinBy(r => r.Circles.Min(c => SpaceMath.Length(c.X - mark.X, c.Y - mark.Y)))!;
            Assert.InRange(mark.ReachMm - moon.Circles.Max(c => SpaceMath.Length(c.X - mark.X, c.Y - mark.Y) + c.R), 1_800_000, 2_000_000);
        }
    }
}
