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

    // ================================================================== Read the tells (the Reader sparring bot, Rooster 2026-12-04)

    private bool ReadTellsOn => _side == Side.Hand && _p.ReadTellsGarrison > 0;

    /// <summary>
    /// The told worlds (ReadTellsGarrison), most told first (ties by name), at most ReadTellsWorlds, cached per day: held worlds with at least
    /// ReadTellsMin tells within ReadTellsRadius map units over the last ReadTellsDays. A tell is a distinct system and day of an enemy mission
    /// the side's feed showed (TellSeen notes) or an enemy shelling of its worlds (Bombardment notes): fog only, nothing the feed did not show.
    /// rule: ai tuning, SimpleAiParams.ReadTellsGarrison; areas as m6-influence-zones measures them (dx * dx + dy * dy &lt;= r * r).
    /// </summary>
    private List<string> ToldWorlds()
    {
        if (_told is { } c && _toldDay == Today) return c;
        _toldDay = Today;
        var told = new List<string>();
        _told = told;
        if (!ReadTellsOn) return told;
        int since = Today - _p.ReadTellsDays;
        var g = _h.Data.Galaxy;
        var tells = NotesSince(AiNoteKind.TellSeen, since).Concat(EnemyBombardmentsSince(since))
            .Where(n => n.Day >= since && n.System != null && g.TryFindSystem(n.System, out _))
            .Select(n => (n.System!, n.Day)).Distinct().Select(t => g.Get(t.Item1)).ToList();
        if (tells.Count < _p.ReadTellsMin) return told;
        long r2 = (long)_p.ReadTellsRadius * _p.ReadTellsRadius;
        var scored = new List<(string Name, int N)>();
        foreach (var name in HeldSystems().OrderBy(x => x, StringComparer.Ordinal))
        {
            var w = g.Get(name);
            int n = tells.Count(t => (long)(t.MapX - w.MapX) * (t.MapX - w.MapX) + (long)(t.MapY - w.MapY) * (t.MapY - w.MapY) <= r2);
            if (n >= _p.ReadTellsMin) scored.Add((name, n));
        }
        told.AddRange(scored.OrderByDescending(x => x.N).ThenBy(x => x.Name, StringComparer.Ordinal).Take(Math.Max(0, _p.ReadTellsWorlds)).Select(x => x.Name));
        return told;
    }
    private List<string>? _told;
    private int _toldDay = int.MinValue;

    /// <summary>The world is one of the told worlds (ReadTellsGarrison).</summary>
    private bool Told(string system) => ToldWorlds().Contains(system);

    // ================================================================== Brittle worlds (influence zones, 2026-12-06)

    private bool BrittleOn => _side == Side.Hand && _p.BrittleMargin > 0;

    /// <summary>
    /// BrittleMargin: the held world's support is below 60 + BrittleMargin and a world the side's picture shows enemy-held lies within
    /// BrittleRadius map units (the enemy worlds cached per day). rule: ai tuning, SimpleAiParams.BrittleMargin; m2-control-and-capture
    /// (Derived: a world with no regiments stays held at 60 or more).
    /// </summary>
    private bool Brittle(string system)
    {
        if (_h.Economy.SupportOf(system, _side) >= Praedra.Core.Control.ControlModule.JoinSupport + _p.BrittleMargin) return false;
        var g = _h.Data.Galaxy;
        if (!g.TryFindSystem(system, out _)) return false;
        if (_brittleDay != Today || _brittleEnemy == null)
        {
            _brittleDay = Today;
            _brittleEnemy = EnemySystems().Where(n => g.TryFindSystem(n, out _)).Select(n => g.Get(n)).ToList();
        }
        var w = g.Get(system);
        long r2 = (long)_p.BrittleRadius * _p.BrittleRadius;
        foreach (var e in _brittleEnemy)
            if ((long)(e.MapX - w.MapX) * (e.MapX - w.MapX) + (long)(e.MapY - w.MapY) * (e.MapY - w.MapY) <= r2) return true;
        return false;
    }
    private List<Praedra.Core.Map.StarSystem>? _brittleEnemy;
    private int _brittleDay = int.MinValue;
}
