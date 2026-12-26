using System.Collections.Immutable;
using Praedra.Core.Battle;
using Praedra.Core.Clock;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>The field remembers: big ships of an earlier battle lie there as cover. rule: m7-space-battle §33 (78-the-campaign-fights, rule 12)</summary>
public class OldWreckTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
    private static readonly SpaceData FromTheFile = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { StartLeastM = 100_000 }); // both sides start where the file of the place has them
    private static readonly SpaceFleet Hand = SpaceFleet.Of("Mandate", "Mandate", "Writ"), Collective = SpaceFleet.Of("Ark", "Rake", "Rake", "Wasp");

    private static SpaceGround Place(string id) => SpaceGround.Load(Design, id);
    private static ImmutableArray<OldWreck> List(params string[] words) => words.Select(OldWreck.Parse).ToImmutableArray();
    /// <summary>An empty place, 15 km across, with these rocks (metres).</summary>
    private static SpaceGround Empty(params (long X, long Y, long R)[] rocks) => new("empty", 7_500 * M, rocks.Select((r, i) => new SpaceShape(i, "large", ImmutableArray.Create(new Circle(r.X * M, r.Y * M, r.R * M)))).ToImmutableArray(),
        ImmutableArray<SpaceShape>.Empty, ImmutableArray.Create(new SideStart(0, -5_000 * M, 0), new SideStart(0, 5_000 * M, 180 * Deg)));
    private static SpaceScene Battle(SpaceGround g, SpaceFleet? first = null, SpaceFleet? second = null, SpaceData? data = null) => SpaceScene.Of(g, first ?? Hand, second ?? Collective, -1, 0, data ?? Real);
    private static SpaceShape[] Lying(SpaceScene s) => s.Rocks.Where(r => r.Size == "wreck").ToArray();
    private static (long X, long Y) Middle(SpaceShape s) => ((long)s.Circles.Average(c => c.X), (long)s.Circles.Average(c => c.Y));
    private static SB Fought(SpaceScene scene, ulong seed, int most = int.MaxValue, List<SpaceEvent>? all = null)
    {
        var b = SB.Create(scene, Real, seed, false, true); var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Result == null && b.Tick < most) { b.Step(); all?.AddRange(b.DrainEvents()); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        return b;
    }

    // m7-space-battle T410: a wreck is one word, the same back and forth, and a word that is none says so
    [Fact]
    public void OneWord()
    {
        foreach (string word in new[] { "Mandate:300:-200:45:80", "Decree_II:-1:0:359:-133" }) Assert.Equal(word, OldWreck.Parse(word).ToString());
        Assert.Equal("Decree II", OldWreck.Parse("Decree_II:0:0:0:0").Class);
        foreach (string word in new[] { "", "Mandate", "Mandate:1:2:3", "Mandate:1:2:3:x", "Mandate:1:2:3:4:5" }) Assert.Throws<FormatException>(() => OldWreck.Parse(word));
    }

    // m7-space-battle T411: the list is kept as the place lies in its file: whichever way it is turned and however wide it is, a wreck lies at the same spot between the same rocks, and comes back as it was
    [Fact]
    public void ItGoesRoundWithThePlace()
    {
        var w = OldWreck.Parse("Mandate:300:-200:45:80"); var place = Place("belt");
        foreach (bool mirrored in new[] { false, true })
            foreach (int turn in new[] { 0, 90, 180, 270 })
                foreach (bool wide in new[] { false, true })
                {
                    var g = place.Turned(turn, mirrored); if (wide) g = g.Wide;
                    var (x, y, h) = g.Here(w);
                    Assert.Equal(w, g.Own(w with { X = 0, Y = 0, Heading = 0 }, x, y, h));
                    // as far from the nearest rock as before, or 22/15 of it
                    long Near(SpaceGround q, long px, long py) => q.Rocks.Min(r => SpaceMath.Length(r.Middle.X - px, r.Middle.Y - py));
                    var here = place.Here(w); long before = Near(wide ? place.Wide : place, wide ? here.X * SpaceGround.WideTo / SpaceGround.WideFrom : here.X, wide ? here.Y * SpaceGround.WideTo / SpaceGround.WideFrom : here.Y);
                    Assert.InRange(Near(g, x, y), before - 20 * M, before + 20 * M);
                }
        // clockwise, as the rocks go: what lay in the north, bow to the north, lies in the east and points there
        var (ex, ey, eh) = place.Turned(90, false).Here(OldWreck.Parse("Mandate:0:500:0:0"));
        Assert.Equal((place.RadiusMm / 2, 0L, 90 * Deg), (ex, ey, eh));
    }

    // m7-space-battle T412: it is cover like a rock: nobody looks through it, shells stop at it, and ships steer round it
    [Fact]
    public void ItIsCover()
    {
        var with = Empty() with { Wrecks = List("Ark:0:0:90:100") };
        var there = Battle(with, SpaceFleet.Of("Mandate"), SpaceFleet.Of("Rake"));
        var wreck = Assert.Single(Lying(there)); Assert.Equal(1, wreck.Id);
        var pair = new[] { SpaceFights.At("Mandate", 580, -1_500, 90), SpaceFights.At("Rake", 580, 1_500, 90) }; // behind the bow; between the two parts there is a gap
        foreach (bool lies in new[] { true, false })
        {
            var scene = lies ? there : Battle(Empty(), SpaceFleet.Of("Mandate"), SpaceFleet.Of("Rake"));
            var b = SB.Create(scene with { Ships = pair.ToImmutableArray() }, Real, 1, false, true); b.Step();
            Assert.Equal(!lies, b.View(0).Ships.Any(s => s.Side == 1)); // sight
            var c = SpaceFights.Fight(SpaceFights.Clear, 1, scene, pair);
            Assert.Equal(!lies, SpaceFights.Nailed(c, 300).OfType<TurnLanded>().Any(e => e.Hits > 0)); // no gun fires through it
        }
        // the way: from one side of it to the other, never nearer than to a rock
        var f = SB.Create(there with { Ships = pair.Take(1).ToImmutableArray() }, Sheet, 1); long room = f.Ships[0].Class.RockRoomMm, near = long.MaxValue;
        f.Submit(SpaceOrder.Move(0, (580 * M, 3_000 * M)));
        for (int k = 0; k < 3_000 && Away(f.Ships[0].Motion, 580 * M, 3_000 * M) > 100 * M; k++) { f.Step(); near = Math.Min(near, wreck.Circles.Min(q => Away(f.Ships[0].Motion, q.X, q.Y) - q.R)); }
        Assert.InRange(Away(f.Ships[0].Motion, 580 * M, 3_000 * M), 0, 100 * M);
        Assert.InRange(near, room - 1 * M, 2 * room);
    }

    // m7-space-battle T412: a shell that is on its way when its target goes behind a wreck ends there, as at a rock
    [Fact]
    public void ShellsStopAtIt()
    {
        // whether a target goes behind one in these seconds is chance: six fights
        var fights = Enumerable.Range(1, 6).AsParallel().Select(k => { var all = new List<SpaceEvent>(); return (All: all, B: Fought(Battle(Empty() with { Wrecks = List("Ark:0:0:90:100", "Barricade:200:100:20:300", "Barricade:-200:-100:20:300", "Rake:60:-200:0:47", "Rake:-60:200:0:47") }, data: FromTheFile), (ulong)k, all: all)); }).ToList();
        var wrecks = Lying(fights[0].B.Scene).Select(r => r.Id).ToArray(); Assert.Equal(5, wrecks.Length);
        Assert.Contains(fights.SelectMany(f => f.All).OfType<TurnLanded>(), e => e.End == ShellEnd.Rock && wrecks.Contains(e.Rock));
        foreach (var (all, b) in fights)
            Assert.All(all.OfType<TurnLanded>().Where(e => e.Rock >= 0), e => Assert.Contains(b.Scene.Rocks.Single(r => r.Id == e.Rock).Circles, c => Math.Abs(SpaceMath.Length(c.X - e.AtX, c.Y - e.AtY) - c.R) < 5 * M));
    }

    // m7-space-battle T413: its circles are one piece for each part, without a hole, as wide as the hull, and no longer than the wreck; a ship of two hulls lies there as two long ones
    [Fact]
    public void ItsCircles()
    {
        foreach (var c in Real.Classes.Where(c => c.Size != SizeClass.Small && c.Fighter == null))
        {
            var g = Empty(); var w = new OldWreck(c.Name, 100, -50, 30, OldWreck.Breaks(c, 200)); var (one, other) = w.Lies(g, c);
            foreach (var part in new[] { one, other })
            {
                var circles = part.Circles().ToList();
                Assert.InRange(circles.Count, 1, 4);
                Assert.All(circles.Zip(circles.Skip(1)), p => Assert.True(SpaceMath.Length(p.First.X - p.Second.X, p.First.Y - p.Second.Y) <= p.First.R + p.Second.R + 1, $"{c.Name} has a hole"));
                Assert.All(circles, q => Assert.True(q.R >= part.Width / 2 && SpaceMath.Length(q.X - part.X, q.Y - part.Y) + q.R <= part.Length / 2 + q.R));
            }
            Assert.Equal(OldWreck.Lengthwise(c.Name) ? c.WidthMm : c.LengthMm, OldWreck.Lengthwise(c.Name) ? one.Width + other.Width : one.Length + other.Length);
        }
        var rake = Real["Rake"]; var (hull, second) = OldWreck.Parse("Rake:0:0:0:47").Lies(Empty(), rake);
        Assert.Equal((rake.LengthMm, rake.LengthMm), ((int)hull.Length, (int)second.Length));
        Assert.True(hull.X > 0 && second.X < 0 && Math.Abs(hull.Y) + Math.Abs(second.Y) < 10 * M, "side by side");
    }

    // m7-space-battle T414: six at most, the first of the list that fit; none lies in another or in a rock; a small ship leaves none; without a list the place is as it always was
    [Fact]
    public void SixAtMost()
    {
        string[] eight = { "Rake:-800:0:0:47", "Rake:-600:300:0:47", "Rake:-590:300:90:47", "Ark:-300:-300:0:100", "Rake:300:300:0:47", "Rake:600:300:0:47", "Rake:800:0:0:47", "Rake:600:-300:0:47" };
        var s = Battle(Empty() with { Wrecks = List(eight) });
        Assert.Equal(eight.Where((_, i) => i != 2).Take(6), s.Ground!.Wrecks.Select(w => w.ToString()));
        Assert.Equal(6, Lying(s).Length);
        Assert.Equal(s.Rocks.Length, s.Rocks.Select(r => r.Id).Distinct().Count());
        Assert.Equal(s.Ground.Wrecks.AsEnumerable(), s.Start(3, Real).Ground!.Wrecks); // another start among the same ones
        Assert.Throws<ArgumentException>(() => Battle(Empty() with { Wrecks = List("Writ:0:0:0:12") }));
        Assert.Empty(Lying(Battle(Empty((0, 0, 900)) with { Wrecks = List("Rake:20:0:0:47") })));
        var place = Place("ice"); Assert.Equal(place.Rocks.AsEnumerable(), Battle(place).Rocks);
    }

    // m7-space-battle T415: one that shuts the way of the biggest ship is left out, and lies there again when only smaller ones fight; so is one on the very start
    [Fact]
    public void TheWayStaysOpen()
    {
        // a wall from edge to edge with one street of 1,900 m through it
        var wall = Empty(Enumerable.Range(0, 14).SelectMany(i => new[] { (-1_350L - 450 * i, 0L, 400L), (1_350L + 450 * i, 0L, 400L) }).ToArray());
        SpaceScene With(string wreck, string biggest) => Battle(wall with { Wrecks = List(wreck) }, SpaceFleet.Of(biggest, "Writ"), SpaceFleet.Of("Wasp"));
        Assert.Empty(Lying(With("Rake:0:0:0:47", "Mandate")));
        Assert.Single(Lying(With("Rake:0:0:0:47", "Writ")));
        Assert.Single(Lying(With("Rake:0:-300:0:47", "Mandate")));
        Assert.Empty(Lying(With("Rake:0:-667:0:47", "Mandate")));
    }

    // m7-space-battle T415: on every place, with six wrecks anywhere, the biggest ship gets from one start to the other
    [Theory]
    [MemberData(nameof(Places))]
    public void AWayOnEveryPlace(string id)
    {
        var rng = new GameRng(7); string[] big = { "Ark", "Mandate", "Grudge", "Rake", "Decree", "Barricade" };
        var wrecks = Enumerable.Range(0, 24).Select(i => new OldWreck(big[i % 6], rng.NextInt(-650, 650), rng.NextInt(-650, 650), rng.NextInt(0, 359), 0)).ToImmutableArray();
        var s = Battle(Place(id) with { Wrecks = wrecks }, SpaceFleet.Of("Mandate"), SpaceFleet.Of("Wasp"));
        Assert.InRange(Lying(s).Length, 3, 6);
        var b = SB.Create(s with { Ships = s.Ships.Take(1).ToImmutableArray() }, Sheet, 1); var to = s.Ground!.Sides[1];
        b.Submit(SpaceOrder.Move(0, (to.X, to.Y))); long near = long.MaxValue;
        for (int k = 0; k < 6_000 && near > 600 * M; k++) { b.Step(); near = Math.Min(near, Away(b.Ships[0].Motion, to.X, to.Y)); }
        Assert.InRange(near, 0, 600 * M);
    }
    public static TheoryData<string> Places() { var all = new TheoryData<string>(); foreach (var g in SpaceGround.All(Design)) all.Add(g.Id); return all; }

    // m7-space-battle T416: a battle hands out its own big ships that were destroyed, the longest first, where they came to rest, and the next one at that place takes the list as it is, turned or not
    [Fact]
    public void TheBattleHandsThemOut()
    {
        var place = Place("graveyard"); var b = Fought(Battle(place.Turned(180, false) with { Wrecks = List("Barricade:-500:-500:10:300") }), 5);
        var fell = b.Ships.Where(s => s.Fate == ShipFate.Destroyed && s.Class.Size != SizeClass.Small).ToList();
        Assert.True(fell.Count >= 2, "a battle in which nobody falls shows nothing");
        Assert.Equal(fell.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).Select(s => s.Class.Name), b.Wrecks.Select(w => w.Class)); // not the Barricade that lay there, not the small ones
        foreach (var (s, w) in fell.OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).Zip(b.Wrecks))
        {
            var (x, y, h) = b.Scene.Ground!.Here(w);
            Assert.InRange(SpaceMath.Length(x - s.Motion.Xmm, y - s.Motion.Ymm), 0, s.Class.TopSpeed * SB.WreckGlideTicks / 1000 + 20 * M);
            Assert.InRange(Off(h, s.Rest.H), 0, 1 * Deg);
            // in the place as it is in its file it lies at the opposite spot, and points the other way
            var (px, py, ph) = place.Here(w);
            Assert.Equal((-x, -y), (px, py)); Assert.Equal(180 * Deg, Off(h, ph));
        }
        var next = Battle(place with { Wrecks = b.Wrecks });
        Assert.NotEmpty(Lying(next));
        Assert.All(next.Ground!.Wrecks, w => Assert.Contains(w, b.Wrecks));
    }

    // m7-space-battle T417: it breaks at the weak line of its class next to the wound that took it below two thirds, and everybody hears the same place as the list says; without a weak line at the wound, but not at the very tip
    [Fact]
    public void WhereItBreaks()
    {
        Assert.Equal(-778, OldWreck.Breaks(Real["Edict"], -400)); Assert.Equal(-259, OldWreck.Breaks(Real["Edict"], 400));
        Assert.Equal(90, OldWreck.Breaks(Real["Mandate"], 100)); Assert.Equal(108, OldWreck.Breaks(Real["Mandate"], 450)); Assert.Equal(-144, OldWreck.Breaks(Real["Mandate"], -450));
        Assert.Equal(47, OldWreck.Breaks(Real["Rake"], -450));
        var all = new List<SpaceEvent>(); var b = Fought(Battle(Empty()), 4, all: all);
        foreach (var s in b.Ships.Where(s => s.Fate == ShipFate.Destroyed))
        {
            int at = Assert.Single(all.OfType<ShipDestroyed>().Where(e => e.Ship == s.Id).Select(e => e.BreakM).Distinct());
            if (s.Class.Size != SizeClass.Small) Assert.Contains(b.Wrecks, w => w.Class == s.Class.Name && w.BreakM == at);
        }
        Assert.Contains(b.Wrecks, w => w.Class == "Mandate" || w.Class == "Ark" || w.Class == "Rake");
    }

    // m7-space-battle T418: the record of the battle knows them, and it is fought again among them to the millimetre
    [Fact]
    public void ItsRecord()
    {
        var b = Fought(SpaceScene.Of(Place("rings").Turned(180, false) with { Wrecks = List("Ark:0:0:90:100", "Mandate:-300:200:20:-144", "Rake:350:-100:80:47") }, Hand, Collective, 1, 5, Real), 9, 800);
        Assert.NotEmpty(b.Scene.Ground!.Wrecks);
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(b.Scene.Ground.Wrecks.AsEnumerable(), record.Wrecks);
        var again = record.Again(Design, Real);
        Assert.Null(record.PartsAt);
        Assert.Equal(b.Scene.RockCircles.AsEnumerable(), again.Scene.RockCircles);
        Assert.Equal((b.Tick, b.StateHash()), (again.Tick, again.StateHash()));
        // m7-campaign-battles CB54: and for the one who only looks on, who takes every step by themselves
        var watched = record.Begin(Design, Real); var tell = record.Teller();
        Assert.Equal(b.Scene.Ground.Wrecks.AsEnumerable(), watched.Scene.Ground!.Wrecks);
        while (watched.Tick < b.Tick && watched.Result == null) { tell(watched); watched.Step(); }
        tell(watched); // an order given after the last step waits in the one as in the other
        Assert.Equal((b.Tick, b.StateHash()), (watched.Tick, watched.StateHash()));
        Assert.DoesNotContain(Fought(Battle(Place("rings")), 9, 10).Record.Lines(), l => l.StartsWith("wrecks", StringComparison.Ordinal));
    }
}
