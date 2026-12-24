using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>The first place: two big rocks, open water between them, one cloud. Its ground is the first battle's, circle for circle.</summary>
public sealed class Shallows : SpaceMap
{
    public override string Id => First;
    public override string Title => "The Shallows";
    public override string Words => "Open space with room to turn. Two great rocks to slip behind, and one cloud to hide in.";
    public override IReadOnlyList<SpaceRocks.Rock> Rocks { get; } = SpaceRocks.Field();
    public override IEnumerable<CloudLook> Clouds() { yield return new CloudLook((-4030, 1960, 1100), (-3030, 1560, 900), (-4630, 1160, 800)); }

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            At = new Vector3(24000, -62000, -36000), Radius = 27000, Kind = PlanetKind.Dry, Seed = 11, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.42f, Craters = 0.2f,
            Colours = [Ink.Of("#4a2a26"), Ink.Of("#8f5a45"), Ink.Of("#c99b72"), Ink.Of("#e6cfa6"), Ink.Of("#f3e9d8")], CloudColour = Ink.Of("#efe0d2"), Air = Ink.Of("#e7a79c"),
        });
        sky.Add(new SpaceMoon { At = new Vector3(-52000, -78000, 40000), Radius = 5200, Seed = 5, Colours = [Ink.Of("#3b3a40"), Ink.Of("#75706c"), Ink.Of("#a8a094")] });
    }
}
