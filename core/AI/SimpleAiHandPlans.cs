using Praedra.Core.Clock;
using Praedra.Core.Fleets;

namespace Praedra.Core.AI;

/// <summary>
/// The Hand commander's plans from the adaptive design (AI trainer "Maverick", from 2026-12-01; design
/// specs/engine/ai-notes/2026-11-26-adaptive-commander.md §3, the Hand). Each plan is a switch in SimpleAiParams.cs, off by DEFAULT.
/// rule: ai tuning.
/// </summary>
public sealed partial class SimpleAi
{
    // ================================================================== Pin the Hearth (plan 5)

    private bool PinHearthOn => _p.PinHearthShips > 0 && _side == Side.Hand;

    /// <summary>
    /// The Collective's siege reading of its own shellings and refused landings (ShieldsFelt, WinWallsForgetDays, WinWallsFeltDown:
    /// SimpleAiCollectivePlans.cs) also serves the Hand with HandReadsShellings: a fleet in orbit sees no facilities (m5-fog-and-hq §F2), so
    /// without it the Hand trusts an old look at a world's shield generators long after they fell, and its pin never landed.
    /// </summary>
    private bool SiegeReadsOn => _side == Side.Collective || HandReadsOn;

    private bool HandReadsOn => _p.HandReadsShellings && _side == Side.Hand;

    /// <summary>
    /// The Hearth world to pin: the one the Hand's own picture shows (KnownEnemyHq), while that sighting is at most PinHearthMaxDays old (0 = no
    /// limit). A Hearth that left while the Hand's looks there kept failing leaves a picture that only ages; past the limit the ships go back to
    /// their other work instead of sitting on an empty world for the rest of the game.
    /// </summary>
    private string? PinTarget => PinHearthOn && (_p.PinHearthMaxDays <= 0 || _view?.KnownHq is not { } k || Today - k.Stamp <= _p.PinHearthMaxDays) ? KnownEnemyHq : null;

    private static int ShipsIn(IEnumerable<Fleet> fleets) => fleets.Sum(f => f.Ships.Count);

    /// <summary>
    /// The Hearth world the Hand's own picture shows (KnownEnemyHq, never the true one), when this pile should go and pin it there: the pile has
    /// PinHearthShips ships or more, the world is not held, reachable, and the enemy fleets seen there are beaten at the target odds, and no
    /// PinHearthShips of the Hand's are there or on the way already. rule: m5-fog-and-hq §F6 departure refusal (an HQ under a blockade of
    /// enough ships cannot leave); m1-forced-stop-and-blockade §Rule (Classic) (any fleet at an enemy world with no enemy presence blockades it).
    /// </summary>
    private string? PinHearthTarget(Pile p, string from)
    {
        if (PinTarget is not { } hq || hq == from || Held(hq) || ShipsIn(p.Members) < _p.PinHearthShips) return null;
        int speed = _h.Fleets.SpeedOf(p.Leader);
        if (speed <= 0 || Ticks(from, hq, speed) == int.MaxValue) return null;
        var enemies = TargetFleetsAt(hq);
        if (enemies.Count > 0 && Duel(p.Members, enemies) < TargetOdds(hq)) return null;
        int mine = S.Fleets.Values.Where(f => f.Side == _side && (f.At == hq || (f.Transit != null && f.Transit.Path.Count > 0 && f.Transit.Path[^1] == hq))).Sum(f => f.Ships.Count);
        return mine >= _p.PinHearthShips ? null : hq;
    }

    /// <summary>PinHearthShips of the Hand's ships sit at this world and its picture shows the Hearth there (PinTarget) (the pin holds, as far as the Hand knows).</summary>
    private bool PinOn(string system) => PinTarget is { } hq && system == hq && ShipsIn(_h.Fleets.FleetsAt(system).Where(f => f.Side == _side)) >= _p.PinHearthShips;

    /// <summary>The Hand's fleets at the Hearth world its picture shows hold PinHearthShips ships or more: they stay in orbit (the pin) and do not leave.</summary>
    private bool PinHolds(string at, List<Fleet> mineHere) => PinTarget is { } hq && at == hq && ShipsIn(mineHere) >= _p.PinHearthShips;
}
