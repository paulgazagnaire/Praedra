namespace Praedra.Core.SpaceBattle;

// "Let them go": who has won need not watch the others fly to the edge for a minute. rule: m7-space-battle §19.11 (order of 28 December, 18:27)
public sealed partial class SpaceBattle
{
    /// <summary>The side that has given the word in this tick, or -1.</summary>
    private int _letsGo = -1;

    /// <summary>
    /// Every ship of the other side that is still on the field has the order to leave it, none is still to come out of the Deep, and the battle is about nothing but the enemy. While one of them stays, because it
    /// covers the others or because its drive is dead, the battle goes on: that one can be had. A hunt is about nothing but those who run. rule: m7-space-battle §19.11
    /// </summary>
    private bool MayLetGo(int side)
    {
        if (Result != null || Scene.Task != null || Scene.HotSide >= 0 || !GaveUp(1 - side) && Reserve(1 - side).Any() || !_ships.Any(s => s.Side == side && !s.Gone)) return false;
        bool any = false;
        foreach (var s in _ships) if (s.Side != side && !s.Gone) { if (!Retreats(s)) return false; any = true; }
        return any;
    }

    /// <summary>They are gone in this tick, with their squadrons: they got away, as those of a helpless side do. rule: m7-space-battle §19.11, §15.3</summary>
    private bool LetsThemGo()
    {
        if (_letsGo < 0) return false;
        int side = _letsGo; _letsGo = -1;
        if (!MayLetGo(side)) return false;
        foreach (var s in _units) if (!s.Gone && s.Side != side) { s.GotAway = true; Tell(new ShipGotAway(Tick, s.Id), AllSides); }
        Finish(side, SpaceEndReason.Left, true);
        return true;
    }
}
