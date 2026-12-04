using Praedra.Core.Clock;

namespace Praedra.Core.Economy;

/// <summary>
/// The lane tolls' saved state (<see cref="EconomyState.Tolls"/>): per side the toll room worked out in the last slot 6.65, the high-water mark H
/// and the raid timers. Null in a game that has never run slot 6.65 with LaneTolls on (Classic, an old save), so those games save and hash as
/// before; a missing part loads as empty or zero. Sorted collections only. rule: m6-lane-tolls §T-5, §T-6.
/// </summary>
public sealed class TollState
{
    public TollSide Hand { get; init; } = new();
    public TollSide Collective { get; init; } = new();

    public TollSide Of(Side s) => s == Side.Hand ? Hand : Collective;

    internal void CopyFrom(TollState o)
    {
        Hand.CopyFrom(o.Hand);
        Collective.CopyFrom(o.Collective);
    }
}

/// <summary>One side's toll state. rule: m6-lane-tolls §T-3 (tollRoom), §T-5 (timers per stop and victim side), §T-6 (H).</summary>
public sealed class TollSide
{
    /// <summary>The side's toll room after the last slot 6.65 (capped, rounded down once). rule: m6-lane-tolls §T-3.</summary>
    public int Room { get; set; }
    /// <summary>H: the most toll room the side has had since its load last fitted under its full room. rule: m6-lane-tolls §T-6.</summary>
    public int Mark { get; set; }
    /// <summary>The raid timers on this side's stops, by stop name (ordinal). A stop with counter 0 is not listed. rule: m6-lane-tolls §T-5 Timer.</summary>
    public SortedDictionary<string, RaidTimer> Raids { get; set; } = new(StringComparer.Ordinal);

    internal void CopyFrom(TollSide o)
    {
        Room = o.Room; Mark = o.Mark;
        Raids = new SortedDictionary<string, RaidTimer>(StringComparer.Ordinal);
        if (o.Raids != null)
            foreach (var kv in o.Raids) Raids[kv.Key] = new RaidTimer { Days = kv.Value.Days, Cut = kv.Value.Cut == null ? null : new List<string>(kv.Value.Cut) };
    }
}

/// <summary>One (stop, victim side) timer. rule: m6-lane-tolls §T-5 Timer, Cut.</summary>
public sealed class RaidTimer
{
    /// <summary>Days in a row a raider has been at the stop (slot 6.65 counts).</summary>
    public int Days { get; set; }
    /// <summary>While the raid cuts (ramp on: from the first RampStepDays day, the links cut so far; ramp off: from RaidCutDelay, the whole reach):
    /// the keys of the victim's links cut by it (<see cref="TollLink.Key"/>), in link order. Null before the first cut. Omitted from the save while
    /// null. rule: m6-lane-tolls §T-5 Ramp, Ramp off.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Cut { get; set; }
}
