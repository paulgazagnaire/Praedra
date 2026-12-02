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
    /// The Collective's siege reading of its own shellings and refused landings (ShieldsFelt, WinWallsForgetDays, WinSiege:
    /// SimpleAiCollectivePlans.cs) also serves the Hand while Pin the Hearth is on: its win target is the Hearth its picture shows, a fleet in orbit
    /// there sees no facilities (m5-fog-and-hq §F2), so without them a pin parked on a stale picture of two generators shells walls that are
    /// long gone and never lands.
    /// </summary>
    private bool SiegeReadsOn => _side == Side.Collective || PinHearthOn;

    private static int ShipsIn(IEnumerable<Fleet> fleets) => fleets.Sum(f => f.Ships.Count);

    /// <summary>
    /// The Hearth world the Hand's own picture shows (KnownEnemyHq, never the true one), when this pile should go and pin it there: the pile has
    /// PinHearthShips ships or more, the world is not held, reachable, and the enemy fleets seen there are beaten at the target odds, and no
    /// PinHearthShips of the Hand's are there or on the way already. rule: m5-fog-and-hq §F6 departure refusal (an HQ under a blockade of
    /// enough ships cannot leave); m1-forced-stop-and-blockade §Rule (Classic) (any fleet at an enemy world with no enemy presence blockades it).
    /// </summary>
    private string? PinHearthTarget(Pile p, string from)
    {
        if (!PinHearthOn || KnownEnemyHq is not { } hq || hq == from || Held(hq) || ShipsIn(p.Members) < _p.PinHearthShips) return null;
        int speed = _h.Fleets.SpeedOf(p.Leader);
        if (speed <= 0 || Ticks(from, hq, speed) == int.MaxValue) return null;
        var enemies = TargetFleetsAt(hq);
        if (enemies.Count > 0 && Duel(p.Members, enemies) < TargetOdds(hq)) return null;
        int mine = S.Fleets.Values.Where(f => f.Side == _side && (f.At == hq || (f.Transit != null && f.Transit.Path.Count > 0 && f.Transit.Path[^1] == hq))).Sum(f => f.Ships.Count);
        return mine >= _p.PinHearthShips ? null : hq;
    }

    /// <summary>PinHearthShips of the Hand's ships sit at this world and its picture shows the Hearth there (the pin holds, as far as the Hand knows).</summary>
    private bool PinOn(string system) => PinHearthOn && system == KnownEnemyHq && ShipsIn(_h.Fleets.FleetsAt(system).Where(f => f.Side == _side)) >= _p.PinHearthShips;

    /// <summary>The Hand's fleets at the Hearth world its picture shows hold PinHearthShips ships or more: they stay in orbit (the pin) and do not leave.</summary>
    private bool PinHolds(string at, List<Fleet> mineHere) => PinHearthOn && at == KnownEnemyHq && ShipsIn(mineHere) >= _p.PinHearthShips;
}
