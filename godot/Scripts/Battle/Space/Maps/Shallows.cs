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

    /// <summary>Gas on the side of the sun, where the big rock lies and the cloud; open water to the south-east, where the planet stands.</summary>
    public override GasLook Gas => new() { Shape = [(2500, 500, 4300, -0.34f), (-900, 5200, 2600, -0.20f), (-3400, -3000, 4200, 0.12f), (-3800, 1500, 2600, 0.10f), (5200, -3600, 2200, 0.14f)] };

    public override void Sky(SpaceSky sky)
    {
        sky.Add(new SpacePlanet
        {
            At = new Vector3(19000, -60000, -41000), Radius = 22500, Kind = PlanetKind.Dry, Seed = 11, Scale = 1.5f, Mountains = 0.8f, Clouds = 0.42f, Craters = 0.2f,
            Colours = [Ink.Of("#4a2f30"), Ink.Of("#8b5f55"), Ink.Of("#c09a7c"), Ink.Of("#e0c9a4"), Ink.Of("#f2e8d8")], CloudColour = Ink.Of("#efe0d2"), Air = Ink.Of("#e2b4ae"), Dusk = Ink.Of("#8d4450"),
        });
        sky.Add(new SpaceMoon { At = new Vector3(-52000, -78000, 40000), Radius = 5200, Seed = 5, Colours = [Ink.Of("#3b3a40"), Ink.Of("#75706c"), Ink.Of("#a8a094")] });
    }
}
