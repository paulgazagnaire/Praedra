namespace Praedra.Core.SpaceBattle;

// A battle about a place: the side that came for it wins when one of its big ships has stood there for so long without a break. rule: m7-space-battle §31.9
public sealed partial class SpaceBattle
{
    /// <summary>The place, for a battle that is about one.</summary>
    private GroundMark? Goal => Scene.Task is { Kind: SpaceTaskKind.Hold, Place: { } place } ? place : null;

    /// <summary>It came for the place and is there: the lookouts of the place see it, whatever its size, wherever the guard's ships are.</summary>
    private bool Trespasses(SpaceShip s) => Goal is { } place && s.Side != Scene.Task!.Side && s.Out && place.Has(s.M.Xmm, s.M.Ymm);

    /// <summary>A big ship of the guard is there, and that stops the count. Off unless <see cref="SpaceParams.HoldGuardStops"/> says so.</summary>
    private bool GuardStops => Data.Params.HoldGuardStops && Goal is { } place && _ships.Any(s => s.Side == Scene.Task!.Side && !s.Gone && !s.Class.Small && place.Has(s.M.Xmm, s.M.Ymm));

    /// <summary>A big ship of the side that comes stands at the place.</summary>
    private bool AtPlace(SpaceShip s) => !s.Gone && !s.Class.Small && Trespasses(s);

    /// <summary>Each big ship counts for itself: who leaves begins again. A stopped count stands still, it does not go back.</summary>
    private void CountHold()
    {
        if (Goal == null) return;
        bool stops = GuardStops;
        if (Scene.Task!.OneCount) { CountOne(stops); return; }
        foreach (var s in _ships) s.Holding(!AtPlace(s) ? 0 : stops ? s.Holds : s.Holds + 1);
    }

    /// <summary>One count for all of them, and one ship that has it. When the flagship comes in it takes the count over as it stands; when the one that has it is lost or leaves, the next one begins at nothing. rule: m7-space-battle §31.9</summary>
    private void CountOne(bool stops)
    {
        var had = _ships.FirstOrDefault(s => s.Holds > 0); int count = had != null && AtPlace(had) ? had.Holds : 0;
        var has = _ships.FirstOrDefault(s => AtPlace(s) && s.Id == _flag[s.Side]) ?? (count > 0 ? had : _ships.Where(AtPlace).OrderByDescending(s => s.Hull).ThenBy(s => s.Id).FirstOrDefault());
        foreach (var s in _ships) s.Holding(s != has ? 0 : stops ? count : count + 1);
    }

    /// <summary>The one that has stood there longest, by id where two have, and since how many ticks; (-1, 0) when nobody has.</summary>
    private (int Ship, int Ticks) LongestThere => _ships.Where(s => s.Holds > 0).OrderByDescending(s => s.Holds).ThenBy(s => s.Id).Select(s => (s.Id, s.Holds)).FirstOrDefault((-1, 0));
}
