using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// What a battle of the campaign needs of the data files: the classes and the place of every system. Read when the first battle is fought and shared by all games of a program, so it hands out
/// places from several threads. rule: m7-campaign-battles §Where
/// </summary>
public sealed class CampaignPlaces
{
    private const string Yard = "yard";
    private const int HalfRound = 180;
    /// <summary>A place where every fleet has room: where the others have none for these ships.</summary>
    internal const string Open = "shallows";

    private readonly string _design;
    private readonly ImmutableSortedDictionary<string, SystemPlace> _of;
    private readonly SortedDictionary<(string Place, int Turned, bool Mirrored), SpaceGround> _built = new();

    private CampaignPlaces(string design, SpaceData data) { _design = design; Data = data; _of = SystemPlaces.Load(design); }

    public SpaceData Data { get; }

    /// <summary>This class has its place among the ships and squadrons that fly. rule: m7-campaign-battles §What is a battle</summary>
    public bool Knows(string shipClass) => Data.Has(shipClass);

    public static CampaignPlaces Load(string dataDir) => new(Path.Combine(dataDir, "design"), SpaceData.Load(dataDir));

    /// <summary>The place of this system as its defender sees it; over a shipyard of the defender it is The Yard, which is never mirrored. rule: m7-campaign-battles §Where</summary>
    /// <remarks>otherSide: as whoever attacks there sees it.</remarks>
    public SpaceGround At(string system, bool shipyard, bool otherSide = false)
    {
        var at = _of.TryGetValue(system, out var p) ? p : new SystemPlace(Open, 0, false);
        if (shipyard) at = new SystemPlace(Yard, at.Turned == HalfRound ? HalfRound : 0, false);
        return Built(otherSide ? at.FromTheOtherSide() : at);
    }

    internal SpaceGround Built(SystemPlace p)
    {
        lock (_built)
        {
            if (!_built.TryGetValue((p.Place, p.Turned, p.Mirrored), out var g)) _built[(p.Place, p.Turned, p.Mirrored)] = g = p.Ground(_design);
            return g;
        }
    }
}
