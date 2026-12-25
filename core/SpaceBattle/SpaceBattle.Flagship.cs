namespace Praedra.Core.SpaceBattle;

/// <summary>The leadership of the Admiral aboard each fleet: 0 = an Admiral who adds nothing, -1 = the fleet has none. rule: m7-space-battle §28.1</summary>
public readonly record struct Admirals(int Hand, int Collective)
{
    public int this[int side] => side == 0 ? Hand : Collective;
    internal Admirals With(int side, int leadership) => side == 0 ? this with { Hand = leadership } : this with { Collective = leadership };
}

public sealed partial record SpaceScene
{
    /// <summary>Who leads the two fleets. rule: m7-space-battle §28.1</summary>
    public Admirals Admirals { get; init; }
}

// The most powerful ship of each side carries its Admiral, and the guns of the whole side hit harder for it. rule: m7-space-battle §28
public sealed partial class SpaceBattle
{
    private readonly int[] _flag = { -1, -1 }; // by side: the ship with the Admiral aboard, -1 = none

    /// <summary>The ship that carries the Admiral of this side; -1 = the fleet has none, or no ship of it is left on the field. rule: m7-space-battle §28.1</summary>
    public int Flagship(int side) => _flag[side];

    /// <summary>So much harder all guns of this side hit now, per cent. rule: m7-space-battle §28.2</summary>
    public int AdmiralPercent(int side) => _flag[side] < 0 ? 0 : Scene.Admirals[side] / Data.Params.AdmiralStep;

    /// <summary>What a gun of this side does, with its Admiral. For every gun there is, a squadron's too. rule: m7-space-battle §28.2</summary>
    private long Led(int side, long damage) => damage * (100 + AdmiralPercent(side)) / 100;

    /// <summary>The ship of this side that cost the most and is still on the field; of two equal ones the one with the lower id. rule: m7-space-battle §28.1</summary>
    private int MostPowerful(int side)
    {
        if (Scene.Admirals[side] < 0) return -1;
        int best = -1;
        foreach (var s in _ships) if (!s.Gone && s.Side == side && (best < 0 || s.Class.Cost > _ships[best].Class.Cost)) best = s.Id;
        return best;
    }

    private void Embark() { for (int side = 0; side < 2; side++) _flag[side] = MostPowerful(side); }

    /// <summary>The flagship is gone: its Admiral is on the next one at once. rule: m7-space-battle §28.3, §Tick order 9</summary>
    private void MoveFlags()
    {
        for (int side = 0; side < 2; side++)
        {
            int from = _flag[side];
            if (from < 0 || !_ships[from].Gone) continue;
            int to = _flag[side] = MostPowerful(side), enemy = 1 - side;
            Tell(new FlagshipMoved(Tick, side, from, to), Bit(side) | TruthOnly);
            // an enemy hears of it when it sees the new one, and of the old one when it saw that go. rule: m7-space-battle §28.4
            if (to >= 0 && Seen(enemy, _ships[to])) Tell(new FlagshipMoved(Tick, side, (_ships[from].GoneFor & Bit(enemy)) != 0 ? from : -1, to), Bit(enemy));
        }
    }
}
