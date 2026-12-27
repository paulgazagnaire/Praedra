using System.Collections.Immutable;
using Praedra.Core.Data;
using Praedra.Core.SpaceBattle;
using static Praedra.Core.Tests.SpaceBattle.SpaceRuns;
using SB = Praedra.Core.SpaceBattle.SpaceBattle;

namespace Praedra.Core.Tests.SpaceBattle;

/// <summary>Which system has which place of the space battle, and a place turned and mirrored. rule: 78-the-campaign-fights §The rules 10; the list's own rules stand in tools/battle-places/place-systems.py</summary>
public class SystemPlaceTests
{
    private static readonly string Design = Path.Combine(TestData.RepoRoot, "data", "design");
    private static readonly SpaceData Real = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design));
    private static readonly SpaceData FromTheFile = SpaceData.Load(Path.Combine(TestData.RepoRoot, "data"), SpaceParams.Load(Design) with { StartLeastM = 100_000 });
    private static readonly ImmutableSortedDictionary<string, SystemPlace> Places = SystemPlaces.Load(Design);
    private static readonly CsvTable Galaxy = CsvTable.Load(Path.Combine(Design, "extended-galaxy-v6-planets.csv"));

    /// <summary>Every way a system sees its place, once.</summary>
    private static IEnumerable<SystemPlace> Views => Places.Values.Distinct().OrderBy(v => v.Place, StringComparer.Ordinal).ThenBy(v => v.Turned).ThenBy(v => v.Mirrored);

    // 78-the-campaign-fights rule 10: each system of the galaxy has one place, and the place is there
    [Fact]
    public void EverySystemHasAPlace()
    {
        Assert.Equal(Enumerable.Range(0, Galaxy.RowCount).Select(r => Galaxy.Get(r, "name")).Order(StringComparer.Ordinal), Places.Keys);
        Assert.Equal(SpaceGround.All(Design).Select(g => g.Id), Places.Values.Select(p => p.Place).Distinct().Order(StringComparer.Ordinal));
    }

    // the harvested worlds of the start are The Harvested World and nobody else is
    [Fact]
    public void TheHarvestedWorldsOfTheStart()
    {
        var harvested = CsvTable.Load(Path.Combine(Design, "harvested-before-game.csv"));
        Assert.Equal(Enumerable.Range(0, harvested.RowCount).Select(r => harvested.Get(r, "system")).Order(StringComparer.Ordinal), Places.Where(p => p.Value.Place == "harvested").Select(p => p.Key));
    }

    /// <summary>The kind of every system's planet, and its ring ("" for none), as its picture has them (planets-live.json: what a system does not say stands in `base`).</summary>
    private static ImmutableSortedDictionary<string, (string Kind, string Ring)> Planets()
    {
        using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(TestData.RepoRoot, "godot", "art", "planets", "planets-live.json")));
        var usual = file.RootElement.GetProperty("base");
        System.Text.Json.JsonElement Of(System.Text.Json.JsonElement planet, string what) => planet.TryGetProperty(what, out var own) ? own : usual.GetProperty(what);
        return file.RootElement.GetProperty("systems").EnumerateObject().ToImmutableSortedDictionary(p => p.Name, p =>
        {
            var ring = Of(p.Value, "ring");
            return (Of(p.Value, "kind").GetString()!, ring.TryGetProperty("on", out var on) && on.ValueKind == System.Text.Json.JsonValueKind.True ? ring.GetProperty("type").GetString()! : "");
        }, StringComparer.Ordinal);
    }

    /// <summary>Whether the ground of a place is there: a place that is still being built is not asked for, and its worlds have the next best until then.</summary>
    private static bool There(string place) => File.Exists(Path.Combine(Design, "space-maps", place + ".csv"));

    // Paul, 2026-12-27 08:39 (82-a-map-for-every-planet): "Half of the ice planets must have rings and a third of desert planets"
    [Theory]
    [InlineData("ice", 2)]
    [InlineData("desert", 3)]
    public void HalfOfTheIceAndAThirdOfTheDesertHaveRings(string kind, int oneIn)
    {
        var worlds = Planets().Values.Where(p => p.Kind == kind).ToList();
        Assert.True(worlds.Count(p => p.Ring != "") * oneIn >= worlds.Count, $"{worlds.Count(p => p.Ring != "")} of {worlds.Count}");
    }

    // 82-a-map-for-every-planet, order 197: a world with a ring is fought over in a ring, its own kind of ring as soon as that place is there, and no other world is.
    // Only a ring that is a wreck (of ships, of a moon, or what the lore calls an asteroid belt) may have the place of that wreck
    [Fact]
    public void ARingWhereThereIsARing()
    {
        foreach (var (system, (kind, ring)) in Planets())
        {
            string place = Places[system].Place, own = kind switch { "ice" when There("icering") => "icering", "desert" when There("dustring") => "dustring", _ => "rings" };
            if (place == "harvested") continue;
            if (ring == "") Assert.True(place is not ("rings" or "icering" or "dustring"), $"{system} has no ring, but {place}");
            else Assert.True(place == own || (ring == "wreck" && place is "graveyard" or "belt" or "moon"), $"{system}, {kind}, ring {ring}: {place} and not {own}");
        }
    }

    // 82-a-map-for-every-planet, the table told to Paul on 2026-12-27: every kind of planet has a map of its own, and most of its worlds have it
    [Theory]
    [InlineData("gas", "storm")]
    [InlineData("terran", "shallows night")]
    [InlineData("desert", "veil belt")]
    [InlineData("rock", "moon belt")]
    [InlineData("ice", "ice")]
    [InlineData("ocean", "shallows")]
    [InlineData("swamp", "veil")]
    [InlineData("locked", "night")]
    [InlineData("lava", "plume")]
    [InlineData("city", "night")]
    [InlineData("ring", "yard")]
    public void EveryKindOfPlanetHasItsMap(string kind, string maps)
    {
        string[] own = There(maps.Split(' ')[0]) ? maps.Split(' ') : new[] { "moon", "belt" }; // The Plume is being built
        var worlds = Planets().Where(p => p.Value.Kind == kind && p.Value.Ring == "" && Places[p.Key].Place is not ("harvested" or "charter")).Select(p => Places[p.Key].Place).ToList();
        Assert.True(worlds.Count(own.Contains) * 100 >= worlds.Count * 75, $"{kind}: {string.Join(", ", worlds.GroupBy(p => p).Select(g => $"{g.Count()} {g.Key}"))}");
        if (kind == "terran") Assert.InRange(worlds.Count(p => p == "night"), 1, worlds.Count / 3); // only where it is full of cities
    }

    // order 197: a map of another kind stands only for wrecks, docks, a broken moon or a belt of rock; a giant without storms has The Veil. And no wreck and no dock is forgotten
    [Fact]
    public void AnotherKindOnlyForItsStory()
    {
        var own = new Dictionary<string, string> { ["gas"] = "storm veil", ["terran"] = "shallows night", ["desert"] = "veil belt", ["rock"] = "moon belt", ["ice"] = "ice", ["ocean"] = "shallows", ["swamp"] = "veil", ["locked"] = "night", ["lava"] = "plume", ["city"] = "night", ["ring"] = "yard", ["shell"] = "yard" };
        foreach (var (system, (kind, ring)) in Planets())
            if (ring == "" && Places[system].Place is not ("harvested" or "charter") and var place)
                Assert.True(own[kind].Split(' ').Contains(place) || place is "graveyard" or "yard" or "moon" or "belt", $"{system}, {kind}: {place}");
        Assert.InRange(Places.Values.Count(p => p.Place == "graveyard"), 13, 16);
        Assert.InRange(Places.Values.Count(p => p.Place == "yard"), 21, 24);
    }

    // order 197: a map of another kind only where the lore says so, and there it does. Worlds whose page a player would hold against the list
    [Theory]
    [InlineData("Breakyard", "graveyard")] // "The breakers beach dead hulls on the flats in long rows"
    [InlineData("Old Salvage", "graveyard")] // "under a ring of wrecked ships"
    [InlineData("Blind Eye", "graveyard")] // "a thin ring of satellite wreckage"
    [InlineData("Fiducia", "yard")] // a built ring round it
    [InlineData("Pyrite", "yard")] // two toll stations "with docking towers"
    [InlineData("Ferraria", "belt")] // "inside a dense belt of rock"
    [InlineData("Cutbank", "belt")] // "at the heart of a belt of smaller claims"
    [InlineData("Stonerain", "moon")] // "stone from the broken moon rains down"
    [InlineData("Vallum", "moon")] // "a white cratered rock half shot away"
    [InlineData("Overgrowth", "shallows")] // "At night almost nothing: a few faint village lights"
    [InlineData("Four Lamps", "storm")] // a giant with lit moons is no city-world
    [InlineData("The Shoal", "veil")] // "very little weather: no great storms"
    [InlineData("Aubrine", "veil")] // "A violet gas giant": the rose nebula keeps a home (the Skies lead, 27 December)
    public void WhatThePageSays(string system, string place) => Assert.Equal(place, Places[system].Place);

    // orders 98 and 113: a place is turned and never mirrored (the picture cannot draw that, SpaceLive says no to it), a quarter round only where no rock comes to lie in a start, and one that only one system has stands as it was drawn
    [Fact]
    public void PlacesAreOnlyTurned()
    {
        Assert.DoesNotContain(Places.Values, p => p.Mirrored);
        Assert.DoesNotContain(Places.Values, p => p.Turned is 90 or 270 && p.Place is not ("night" or "storm" or "veil"));
        Assert.All(Places.Values.GroupBy(p => p.Place).Where(g => g.Count() == 1), g => Assert.Equal((0, false), (g.First().Turned, g.First().Mirrored)));
    }

    // orders 98 and 197: two systems that a lane joins never see the same: where both have the map of their kind it is turned
    [Fact]
    public void NeighboursDiffer()
    {
        var lanes = CsvTable.Load(Path.Combine(Design, "extended-galaxy-v6-lanes.csv"));
        var pairs = Enumerable.Range(0, lanes.RowCount).Select(r => (A: Places[lanes.Get(r, "from")], B: Places[lanes.Get(r, "to")])).ToList();
        Assert.All(pairs, p => Assert.NotEqual(p.A, p.B));
    }

    // order 98: turned and mirrored, a place is the same place: what stands before start 0 stands there from the other side, nothing changes its size, and each fleet still looks at the other
    [Fact]
    public void APlaceTurns()
    {
        foreach (var g in SpaceGround.All(Design))
        {
            Assert.Same(g, g.Turned(0, false));
            foreach (bool mirrored in new[] { false, true })
                foreach (int degrees in new[] { 0, 90, 180, 270 })
                {
                    var t = g.Turned(degrees, mirrored);
                    Assert.Equal((g.Id, g.RadiusMm, degrees, mirrored), (t.Id, t.RadiusMm, t.Turn, t.Mirrored));
                    Assert.Equal(g.Sides.Select(s => s.Heading), t.Sides.Select(s => s.Heading));
                    foreach (var (a, b) in g.Rocks.Concat(g.Gas).Zip(t.Rocks.Concat(t.Gas)))
                    {
                        Assert.Equal(To(a.Middle.X, a.Middle.Y), b.Middle);
                        Assert.Equal(a.Circles.Select(c => (To(c.X, c.Y), c.R)), b.Circles.Select(c => ((c.X, c.Y), c.R)));
                    }
                    var mark = (g with { Marks = ImmutableArray.Create(new GroundMark("Tabularium", 1_000_000, 2_000_000, 500_000)) }).Turned(degrees, mirrored).Marks.Single(); // m7-space-battle §31.9
                    Assert.Equal((To(1_000_000, 2_000_000), 500_000L), ((mark.X, mark.Y), mark.ReachMm));
                    if (degrees is 0 or 180) for (int k = 0; k < 2; k++) Assert.Equal(To(g.Sides[k].X, g.Sides[k].Y), (t.Sides[degrees == 0 ? k : 1 - k].X, t.Sides[degrees == 0 ? k : 1 - k].Y));
                    // the wide one of the turned place is the turned one of the wide place
                    var (one, two) = (t.Wide, g.Wide.Turned(degrees, mirrored));
                    Assert.Equal(one.Rocks.Concat(one.Gas).SelectMany(s => s.Circles), two.Rocks.Concat(two.Gas).SelectMany(s => s.Circles));
                    Assert.Equal((one.Sides[0], one.Sides[1]), (two.Sides[0], two.Sides[1]));

                    (long, long) To(long x, long y)
                    {
                        if (mirrored) x = -x;
                        for (int k = 0; k < degrees / 90; k++) (x, y) = (y, -x); // to the right: what was ahead (north) is now to the right (east)
                        return (x, y);
                    }
                }
        }
        Assert.Throws<ArgumentException>(() => SpaceGround.Load(Design, "belt").Turned(45, false));
        Assert.Throws<InvalidOperationException>(() => SpaceGround.Load(Design, "belt").Turned(90, false).Turned(90, false));
    }

    // order 113: who attacks at a system stands where the enemy stands when he defends it, and sees the same place from there
    [Fact]
    public void WhoAttacksComesFromTheOtherSide()
    {
        foreach (var view in Views)
        {
            var (mine, theirs) = (view.Ground(Design), view.FromTheOtherSide().Ground(Design));
            Assert.Equal(view, view.FromTheOtherSide().FromTheOtherSide());
            Assert.Equal(mine.Rocks.Concat(mine.Gas).SelectMany(s => s.Circles).Select(c => (-c.X, -c.Y, c.R)), theirs.Rocks.Concat(theirs.Gas).SelectMany(s => s.Circles).Select(c => (c.X, c.Y, c.R)));
            if (view.Turned is 0 or 180) for (int k = 0; k < 2; k++) Assert.Equal((-mine.Sides[k].X, -mine.Sides[k].Y), (theirs.Sides[1 - k].X, theirs.Sides[1 - k].Y));
        }
    }

    // order 98: as every system sees its place, two full fleets find room at their starts, close together, and an Edict and a Barricade find a way from their own start to the other one
    [Fact]
    public void EveryViewCanBeFought()
    {
        SpaceFleet[] small = { SpaceFleet.Of("Mandate", "Writ", "Mandate", "Mandate", "Writ", "Mandate", "Mandate", "Writ"), SpaceFleet.Of("Wasp", "Rake", "Rake", "Wasp", "Rake", "Rake", "Rake", "Wasp") };
        SpaceFleet[] big = { SpaceFleet.Of("Edict", "Mandate", "Mandate", "Decree", "Decree", "Writ"), SpaceFleet.Of("Barricade", "Rake", "Rake", "Rake", "Rake", "Wasp") };
        foreach (var view in Views)
            foreach (var fleets in new[] { small, big })
                for (int first = 0; first < 2; first++)
                {
                    SpaceScene At(ulong n) => SpaceScene.Of(view.Ground(Design), fleets[first], fleets[1 - first], -1, n, Real);
                    for (ulong n = 0; n < 8; n++)
                    {
                        var s = At(n);
                        Assert.Null(SB.NoStart(s, Real));
                        Assert.All(s.Ships.Select((x, i) => (x, i)), p => { var side = s.Ground!.Sides[p.i < fleets[first].Ships.Length ? 0 : 1]; Assert.InRange(SpaceMath.Length(p.x.X - side.X, p.x.Y - side.Y), 0, 5 * Km); }); // 4 km, before nobody stood in the lane of the biggest ship any more (§20.3)
                    }
                    if (fleets == small) continue;
                    var b = SB.Create(SpaceScene.Of(view.Ground(Design), fleets[first], fleets[1 - first], -1, 0, FromTheFile), Real, 1); // where the place has its starts; how much nearer two fleets stand is T208
                    var across = new[] { (Ship: 0, To: b.Scene.Ground!.Sides[1]), (Ship: fleets[first].Ships.Length, To: b.Scene.Ground.Sides[0]) };
                    foreach (var (ship, to) in across) b.Submit(new SpaceOrder(ship, SpaceOrderKind.Move) { Points = ImmutableArray.Create((to.X, to.Y)) });
                    b.Step();
                    // a place that a ship cannot get to is changed for the nearest one that it can: here it has to stay the one that was asked for
                    foreach (var (ship, to) in across) Assert.True(b.Ships[ship].Order is { } o && o.Points.SequenceEqual(new[] { (to.X, to.Y) }), $"{view}: {b.Ships[ship].Class.Name} does not get to the other start");
                }
    }

    // 78-the-campaign-fights rule 10: the record of a battle in a turned place knows how it was turned, and is fought again to the last millimetre
    [Fact]
    public void TheRecordOfATurnedPlace()
    {
        var b = SB.Create(SpaceScene.Of(new SystemPlace("night", 270, true).Ground(Design), SpaceFleet.Of("Rake", "Wasp"), SpaceFleet.Of("Mandate", "Writ"), 1, 7, Real), Real, 3);
        var led = new[] { new SimpleEnemy(0), new SimpleEnemy(1) };
        while (b.Result == null && b.Tick < 900) { b.Step(); for (int side = 0; side < 2; side++) foreach (var o in led[side].Think(b.View(side))) b.Submit(o); }
        var record = SpaceRecord.Of(b.Record.Lines());
        Assert.Equal(("night", 270, true), (record.Scene, record.Turn, record.Mirrored));
        var again = record.Again(Design, Real);
        Assert.Null(record.PartsAt);
        Assert.Equal((b.Tick, b.StateHash()), (again.Tick, again.StateHash()));
        Assert.Equal(b.Record.Lines(), again.Record.Lines());
    }

    // a list that is none says why
    [Theory]
    [InlineData("Here,belt,45,no,x,x", "not by 45")]
    [InlineData("Here,belt,90,1,x,x", "yes or no")]
    [InlineData("Here,belt,0,no,x,x\nHere,ice,0,no,x,x", "already")]
    public void AListThatIsNone(string rows, string why) =>
        Assert.Contains(why, Assert.Throws<DataLoadException>(() => SystemPlaces.Load(CsvTable.Parse("system,place,turned,mirrored,why,source\n" + rows + "\n", "test"))).Message);
}
