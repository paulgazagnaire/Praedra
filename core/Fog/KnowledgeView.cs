using Praedra.Core.Clock;

namespace Praedra.Core.Fog;

/// <summary>A group value with its stamp and age (age null in Classic). rule: m5-fog-and-hq §N2.</summary>
public sealed record Seen<T>(T Value, int Stamp, int? AgeDays);

/// <summary>
/// A read-only look at one explored picture, with ages on day <c>Day</c>. A group never written is null. rule: m5-fog-and-hq §N2, §N8 Systems.
/// </summary>
public sealed class SystemPicture
{
    private readonly SystemKnowledge _k;
    private readonly int _day;
    private readonly bool _ages;

    internal SystemPicture(string system, SystemKnowledge k, int day, bool ages) { System = system; _k = k; _day = day; _ages = ages; }

    public string System { get; }
    public int? LastLookDay => _k.LastLookDay;
    private Seen<T>? G<T>(int? stamp, T v) => stamp is int s ? new Seen<T>(v, s, _ages ? _day - s : null) : null;

    /// <summary>Group A: populated, energy and raw slots.</summary>
    public Seen<(bool Populated, int Energy, int Raw)>? Status => G(_k.StampA, (_k.Populated, _k.Energy, _k.Raw));
    /// <summary>Group B: holder (null = neutral) and Collective support.</summary>
    public Seen<(Side? Owner, int CollectiveSupport)>? Owner => G(_k.StampB, (_k.Owner, _k.CollectiveSupport));
    /// <summary>Group C: completed facilities by class.</summary>
    public Seen<IReadOnlyDictionary<string, int>>? Facilities => G<IReadOnlyDictionary<string, int>>(_k.StampC, _k.Facilities);
    public bool HqHere => _k.HqHere;
    /// <summary>Group C: the other side was building a harvester here at that look. rule: m5-fog-and-hq §N6b.</summary>
    public Seen<bool>? HarvesterQueued => G(_k.StampC, _k.HarvesterQueued);
    /// <summary>The side knows the system was destroyed by the harvester. rule: m5-harvester §2 effect 6.</summary>
    public bool Destroyed => _k.Destroyed;
    /// <summary>Group D: ground forces by side and class.</summary>
    public Seen<IReadOnlyList<GroundPicture>>? Ground => G<IReadOnlyList<GroundPicture>>(_k.StampD, _k.Ground);
    /// <summary>Group D: the characters present (either side, id order), same stamp as <see cref="Ground"/>. rule: m5-fog-and-hq §F1 group D.</summary>
    public Seen<IReadOnlyList<CharacterPicture>>? Characters =>
        G<IReadOnlyList<CharacterPicture>>(_k.StampD, _k.Characters ?? (IReadOnlyList<CharacterPicture>)Array.Empty<CharacterPicture>());
    /// <summary>Group E: the other side's fleets at the last look (class counts only).</summary>
    public Seen<IReadOnlyList<FleetPicture>>? Fleets => G<IReadOnlyList<FleetPicture>>(_k.StampE, _k.Fleets);
}

/// <summary>
/// Everything one side may read (the fairness contract): the day, its own pictures with levels and ages, its sighting log, its HQ belief and
/// clues, and its filtered event feed. The truth world, the other side's ids, orders and the HQ state are not reachable from here.
/// Own-side state (own fleets, pools, the Collective's own HQ) is read from the game as before: it is the side's own. rule: m5-fog-and-hq §N8.
/// </summary>
public sealed class KnowledgeView
{
    private readonly FogModule _fog;
    private readonly Game _game;

    internal KnowledgeView(FogModule fog, Side side, Game game) { _fog = fog; Side = side; _game = game; }

    public Side Side { get; }
    public int Day => _game.Day;
    public int ObservedWindowDays => _fog.Params.ObservedWindowDays;

    public KnowledgeLevel Level(string system) => _fog.Level(Side, system);
    public bool Sees(string system) => _fog.Sees(Side, system);
    public bool IsExplored(string system) => _fog.IsExplored(Side, system);
    public SystemPicture? Picture(string system) => _fog.Picture(Side, system);
    /// <summary>The side's picture of the system showed the other side building a harvester at its last group C write (possibly out of date). rule: §N6b.</summary>
    public bool HarvesterQueued(string system) => Picture(system)?.HarvesterQueued?.Value == true;
    public IReadOnlyList<(string System, FleetPicture Fleet)> VisibleFleets() => _fog.VisibleFleets(Side);
    public KnownHqInfo? KnownHq => _fog.KnownHq(Side);
    /// <summary>The HQ is destroyed: public news, both sides learn it from HqDestroyed. rule: §F7.</summary>
    public bool HqDestroyed => _fog.HqDestroyedNews;
    /// <summary>Every character the side's pictures show in group D (system ordinal, then id), with the stamp; stale entries included. rule: §F1 group D, §N8.</summary>
    public IReadOnlyList<(string System, CharacterPicture Character, int Stamp)> CharactersSeen() => _fog.CharactersSeen(Side);
    public IReadOnlyList<HqSectorClue> HqSectorClues => _fog.Clues(Side);
    /// <summary>The side's inbound sightings: leaders its spies saw travelling alone to a system, with the reach day. rule: §N6d, §N8.</summary>
    public IReadOnlyList<InboundLeader> LeadersInbound => _fog.LeadersInbound(Side);
    public IReadOnlyList<Sighting> Sightings(int sinceDay = 0) => _fog.Sightings(Side, sinceDay);
    /// <summary>The side's Sensor Station warnings from a day on (its own sighting-log entries of kind SensorArrival: system, side, size, ReachDay). rule: §N4, §N8.</summary>
    public IReadOnlyList<Sighting> SensorReports(int sinceDay = 0) => _fog.Sightings(Side, sinceDay).Where(s => s.Kind == SightingKind.SensorArrival).ToList();
    /// <summary>The events this side may see (§N8 audience), in order.</summary>
    public IReadOnlyList<GameEvent> Events => _fog.EventsFor(Side);
    public string Hash() => _fog.KnowledgeHash(Side);
}
