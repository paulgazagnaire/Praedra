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

    // ================================================================== Lane lock (plan 12, the Lock sparring bot, Maverick 2026-12-05)

    private bool LaneLockOn => _side == Side.Hand && _p.LaneLockShips > 0;

    /// <summary>The fleet carries a gravity-well ship (it pulls passing enemy fleets out of the deep).</summary>
    private bool HasGravity(Fleet f) => f.Ships.Any(IsGravityShip);
    private bool IsGravityShip(int id) => _h.Economy.Find(id) is { } o && _h.Fleets.ShipClasses.TryGetValue(o.Class, out var c) && c.GravityWellProjector > 0;

    /// <summary>
    /// The lock hubs (LaneLockShips), most used first (ties by name), at most LaneLockShips, renewed every 10 days: for every own world the
    /// enemy shelled over the last LaneLockDays (Bombardment notes, fog only), the way from the nearest world the side sees enemy-held (map
    /// distance, ties by name); each system on the way (not its ends) that is not seen enemy-held counts one; hubs need LaneLockMin.
    /// rule: ai tuning, SimpleAiParams.LaneLockShips; m1-forced-stop-and-blockade §Update 2026-10-16 (only systems on the path pull out).
    /// </summary>
    private List<string> LockHubs()
    {
        if (_lockHubs is { } c && Today / 10 == _lockHubsWhen) return c;
        _lockHubsWhen = Today / 10;
        var hubs = new List<string>();
        _lockHubs = hubs;
        if (!LaneLockOn) return hubs;
        var g = _h.Data.Galaxy;
        var hit = EnemyBombardmentsSince(Today - _p.LaneLockDays).Select(n => n.System).Where(x => x != null && g.TryFindSystem(x, out _) && Held(x!))
            .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
        if (hit.Count == 0) return hubs;
        var foes = EnemySystems().OrderBy(x => x, StringComparer.Ordinal).Select(x => g.Get(x)).ToList();
        if (foes.Count == 0) return hubs;
        var count = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var t in hit)
        {
            var w = g.Get(t!);
            var src = foes.OrderBy(f => (long)(f.MapX - w.MapX) * (f.MapX - w.MapX) + (long)(f.MapY - w.MapY) * (f.MapY - w.MapY)).ThenBy(f => f.Name, StringComparer.Ordinal).First();
            var path = _h.Fleets.FindPath(src.Name, t!, UnratedSpeed);
            if (!path.Ok) continue;
            for (int k = 1; k < path.Systems.Count - 1; k++)
            {
                string n = g.Systems[path.Systems[k]].Name;
                if (!IsEnemyHeld(n)) count[n] = count.GetValueOrDefault(n) + 1;
            }
        }
        hubs.AddRange(count.Where(kv => kv.Value >= _p.LaneLockMin).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(_p.LaneLockShips).Select(kv => kv.Key));
        return hubs;
    }
    private List<string>? _lockHubs;
    private int _lockHubsWhen = int.MinValue;

    /// <summary>
    /// Lane lock: the idle fleets left for the other plans. A gravity fleet idle at a hub no lower fleet id holds stays (one per hub); one
    /// elsewhere with at most LaneLockEscort + 1 ships flies to the nearest hub nobody holds or flies to; a bigger one splits off its
    /// gravity-well ships and up to LaneLockEscort armed ships (highest ids), which go from the next review. rule: ai tuning, SimpleAiParams.LaneLockShips.
    /// </summary>
    private List<Fleet> LaneLock(List<Fleet> idle)
    {
        var hubs = LockHubs();
        if (hubs.Count == 0) return idle;
        var mine = S.Fleets.Values.Where(f => f.Side == _side && f.Ships.Count > 0 && HasGravity(f)).OrderBy(f => f.Id).ToList();
        var held = new HashSet<string>(StringComparer.Ordinal);
        var keep = new HashSet<int>();
        var idleIds = idle.Select(f => f.Id).ToHashSet();
        foreach (var f in mine)
        {
            string? at = f.Transit != null ? (f.Transit.Path.Count > 0 ? f.Transit.Path[^1] : null) : f.At;
            if (at == null || !hubs.Contains(at) || held.Contains(at)) continue;
            if (f.Transit == null && !idleIds.Contains(f.Id)) continue; // busy (an order pending): not counted
            held.Add(at);
            if (f.Transit == null) keep.Add(f.Id);
        }
        foreach (var f in mine.Where(f => f.Transit == null && idleIds.Contains(f.Id) && !keep.Contains(f.Id)))
        {
            var free = hubs.Where(h => !held.Contains(h)).ToList();
            if (free.Count == 0) break;
            if (f.Ships.Count > _p.LaneLockEscort + 1)
            {
                var grav = f.Ships.Where(IsGravityShip).OrderBy(id => id).ToList();
                var esc = f.Ships.Where(id => !IsGravityShip(id) && ClassStrength(_h.Economy.Find(id)!.Class) > 0).OrderByDescending(id => id).Take(_p.LaneLockEscort);
                var off = grav.Concat(esc).OrderBy(id => id).ToList();
                if (off.Count == 0 || off.Count >= f.Ships.Count) continue;
                long seq = _h.Fleets.SubmitSplitFleet(_side, f.Id, off);
                Note(seq, "Split", $"{off.Count} ships off fleet {f.Id} at {f.At} (lane lock)");
                keep.Add(f.Id); // the split lands at the next step: the fleet waits one day
                continue;
            }
            int speed = _h.Fleets.SpeedOf(f);
            var hub = free.Select(h => (h, t: Ticks(f.At!, h, speed))).Where(x => x.t != int.MaxValue).OrderBy(x => x.t).ThenBy(x => x.h, StringComparer.Ordinal).Select(x => x.h).FirstOrDefault();
            if (hub == null) continue;
            if (hub == f.At || Move(f, hub)) { held.Add(hub); keep.Add(f.Id); }
        }
        return keep.Count == 0 ? idle : idle.Where(f => !keep.Contains(f.Id)).ToList();
    }

    /// <summary>Lane lock: gravity-well ships wanted beyond those the side has built or ordered (LaneLockShips); built first while short.</summary>
    private int LockShipGap()
    {
        if (!LaneLockOn || _advisor) return 0;
        int have = 0;
        foreach (var o in _h.Economy.Objects)
            if (o.Category == Praedra.Core.Economy.ObjectCategory.CapitalShip && _h.Economy.OwnerOf(o) == _side
                && _h.Fleets.ShipClasses.TryGetValue(o.Class, out var c) && c.GravityWellProjector > 0) have++;
        return Math.Max(0, _p.LaneLockShips - have);
    }
}
