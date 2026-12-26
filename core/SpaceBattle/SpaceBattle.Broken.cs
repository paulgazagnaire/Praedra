namespace Praedra.Core.SpaceBattle;

/// <summary>This part: a fleet of which next to nothing is left hides from nobody. rule: m7-space-battle §19.10 (board order 154)</summary>
public sealed partial class SpaceBattle
{
    private long[]? _brought; // by side: what its ships and squadrons were worth when the battle began, those in the Deep too

    /// <summary>The side of which less is left than <see cref="SpaceParams.BrokenPercent"/> of what it brought, and of what stands against it. Null = none. rule: m7-space-battle §19.10</summary>
    public int? Broken { get; private set; }

    private long Left(int side)
    {
        long sum = 0;
        foreach (var x in _units) if (x.Side == side && (!x.Gone || x.InDeep)) sum += x.Class.Worth * 1000L * x.Hull / x.Class.HullMilli;
        return sum;
    }

    private void CountFleets()
    {
        long a = Left(0), b = Left(1), p = Data.Params.BrokenPercent;
        _brought ??= new[] { a, b };
        Broken = Falls(a, _brought[0], b) ? 0 : Falls(b, _brought[1], a) ? 1 : null;

        bool Falls(long left, long brought, long against) => left > 0 && left * 100 < brought * p && left * 100 < against * p;
    }

    /// <summary>A ship of a broken side that leaves: its jump drive charges on the way, and that is seen from everywhere. rule: m7-space-battle §19.10</summary>
    private bool Beacon(SpaceShip x) => x.Side == Broken && x.Squadron == null && Retreats(x) && CannotLeave(x) == null;
}
