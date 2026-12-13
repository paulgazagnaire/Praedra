namespace Praedra.Core.TacticalBattle;

/// <summary>
/// What a computer admiral decided, read-only, for tests and tables: both versions (§16.4 version 1, §16.5 version 2) answer it, so a test
/// that holds for both runs over both. rule: m7-battle-tactical §16.4, §16.5
/// </summary>
public interface IComputerAdmiral : ITacticalAdmiral
{
    /// <summary>Why it ordered its fleet out (None while it fights).</summary>
    LeaveCase Left { get; }
    int LeaveTick { get; }
    int LeaveRatio { get; }
    /// <summary>The strength ratio of its last read (ours x 100 / theirs; 100 when no enemy is known).</summary>
    int Ratio { get; }
    /// <summary>The ratio when the shooting started (-1 before).</summary>
    int ContactRatio { get; }
    /// <summary>Tick the defender stopped holding its zone (-1: not yet, or not a defender).</summary>
    int SprangAt { get; }
    /// <summary>The attacker's opening route: -1 west, 0 centre, +1 east (2 = not drawn).</summary>
    int Route { get; }
    /// <summary>The defender's hold position shift (0,0 = kept).</summary>
    Tile HoldShift { get; }
    /// <summary>Every order it gave that replaced a live order of the same unit: (tick, unit).</summary>
    List<(int Tick, int Unit)> Replaced { get; }
}
