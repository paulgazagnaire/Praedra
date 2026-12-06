namespace Praedra.Core.Influence;

/// <summary>How a cluster's size adds reach. rule: m6-influence-zones §Z3 Growth (DRAFT, Paul to pick).</summary>
public enum InfluenceGrowth
{
    /// <summary>+GrowthStep per doubling of the cluster: 1 system +0, 2 +1 step, 4 +2, 8 +3, 16 +4, 32 +5 (DEFAULT in the draft).</summary>
    PerDoubling,
    /// <summary>+GrowthStep per extra system, up to MaxRadius (the big side runs away fastest).</summary>
    PerSystem,
    /// <summary>No growth: every system projects alone.</summary>
    None,
}

/// <summary>
/// The influence zones' numbers. Map units are the planets file's map_x / map_y (the galaxy is about 1000 across; a system's nearest
/// neighbour is 20 away at the median, its third nearest 33). Every value is a DRAFT for Paul's A/B questions. rule: m6-influence-zones §Numbers.
/// </summary>
public sealed record InfluenceParams
{
    /// <summary>A held system projects only while its holder's support is above this (a hated ruler projects nothing). rule: §Z1.</summary>
    public int SupportFloor { get; init; } = 50;
    /// <summary>Radius of a lone system at 100 support, in map units. Scales linearly down to 0 at SupportFloor. rule: §Z1.</summary>
    public int FullRadius { get; init; } = 30; // Paul 2026-12-04 (4B)
    /// <summary>Smallest radius of a projecting system (so a 51-support world still shows a dot of zone). rule: §Z1.</summary>
    public int MinRadius { get; init; } = 10;
    /// <summary>How a cluster's size adds reach. rule: §Z3.</summary>
    public InfluenceGrowth Growth { get; init; } = InfluenceGrowth.PerDoubling;
    /// <summary>Map units added per growth step. rule: §Z3.</summary>
    public int GrowthStep { get; init; } = 3; // Paul 2026-12-04 (3: slow growth)
    /// <summary>Hard cap on any system's radius, growth included. rule: §Z3.</summary>
    public int MaxRadius { get; init; } = 60;
    /// <summary>Days between two conversion ticks (the Classic support timers run every 30 days). rule: §Z5.</summary>
    public int ConversionDays { get; init; } = 30;
    /// <summary>Support points a neutral world inside one side's zone moves toward that side per tick. 0 = zones are a picture only. rule: §Z5.</summary>
    public int ConversionStep { get; init; } = 1;
    /// <summary>Also push enemy-held worlds inside your zone (only where the enemy has no regiments). Off = neutral worlds only (Paul's words). rule: §Z6.</summary>
    public bool PushEnemyWorlds { get; init; }
    /// <summary>Overstretch: a side's conversion tick comes every ConversionDays x (1 + worlds it holds / this), so a big realm wins neutrals
    /// over more slowly than a small one. 0 = off (every side ticks every ConversionDays). rule: §Z7.</summary>
    public int OverstretchWorlds { get; init; } = 50; // DEFAULT 2026-12-04: Paul "Both" (12:57Z); 64-game sweeps, m6-influence-zones §Hydra check
    /// <summary>Whose zones win neutral worlds over (both by default; one side only is the asymmetric option). rule: §Z5.</summary>
    public bool HandConverts { get; init; } = true;
    public bool CollectiveConverts { get; init; } = true;
    /// <summary>The area that replaces a sector in every rule that walked a sector (capture ripple, harvester strike and flag, Hearth arrival,
    /// Hearth clue, starting troop spread), in map units around the world: 60 holds 9 worlds at the median, the size of a median sector.
    /// Used only with InfluenceZones on. rule: m6-influence-zones §Areas (Paul 2026-12-04, 8B: replace all the sector rules).</summary>
    public int AreaRadius { get; init; } = 60;
    /// <summary>The capture ripple walks at most this many worlds of the area (the nearest; 0 = the whole area). An area of 60 holds 10 worlds at
    /// the median but 30 around Charter; uncapped, the Collective won 100 of 128 Hard games (2026-12-05). Fresh MedE Hard seeds 1813-1940 (Hand /
    /// Collective / open, Hearths lost): sectors 8 / 69 / 51, 42; cap 12 9 / 83 / 36, 29; cap 9 10 / 63 / 55, 43; cap 6 17 / 54 / 57, 54.
    /// 6: Paul's pick 2026-12-06 (card "Go to 6"), the Collective a little easier to beat than with sectors. rule: m6-influence-zones §Areas S1.</summary>
    public int RippleWorlds { get; init; } = 6;
}
