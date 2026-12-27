namespace Praedra.Core.SpaceBattle;

/// <summary>This part: a battle about a place. Whoever came for it puts a strong ship there and covers it, whoever guards it goes for the one that stands there. rule: m7-space-battle §31.9, §30.10</summary>
public sealed partial class ComputerAdmiral
{
    private const int HurtPercent = 50;           // of its hull: when the ship at the place has less, a second one begins to stand there as well. DEFAULT. rule: m7-space-battle §30.10
    private const int AlarmPercent = 15;          // of the time it takes: then every big ship of the guard goes for whoever stands there. DEFAULT. rule: m7-space-battle §30.10
    private const long NearPlaceMm = 4_000_000;   // on the way in the fleet stays together until it is so near to the place
    private const long InsideMm = 400_000;        // it stands so far inside the ring at least
    private const int Berths = 16;                // headings round the middle of the place that it looks at
    private readonly SortedDictionary<int, (long X, long Y)> _berth = new(); // by ship: where it stands

    /// <summary>The place that the battle is about; null when it is about something else, or the admiral does not know.</summary>
    private GroundMark? Goal => Cause is { Kind: SpaceTaskKind.Hold, Place: { } place } ? place : null;

    /// <summary>A big ship at the place.</summary>
    private bool AtGoal(SpaceClass c, in Motion m) => Goal is { } place && !c.Small && place.Has(m.Xmm, m.Ymm);

    /// <summary>One of its big ships stands at the place it came for: that wins the battle, so nobody goes home for want of hits. rule: m7-space-battle §30.10</summary>
    private bool Takes => Goal != null && !Guards(Cause!) && _p.View.TaskHeld.Ship >= 0;

    /// <summary>The way that every plan is laid along ends at the place, and the guard's begins there. rule: m7-space-battle §30.10</summary>
    private void AimAtGoal((long X, long Y) from, (long X, long Y) foes)
    {
        if (Goal is { } place) if (Guards(Cause!)) Aim((place.X, place.Y), foes); else Aim(from, (place.X, place.Y));
    }

    /// <summary>One or two of the big ships that came stand at the place, and nobody calls them away; where a ship of the guard stops the count, one of his stands there too.</summary>
    private void Stand()
    {
        if (Goal is not { } place) return;
        if (Beginner && _p.Seen.Count > 0) { _berth.Clear(); return; } // he forgets what he came for as long as there is somebody to shoot at. rule: m7-space-battle §30.12
        bool guards = Guards(Cause!);
        if (guards) Alarm();
        if (guards && !_p.View.Data.Params.HoldGuardStops) return;
        var fit = _p.Big.Where(s => !Picture.Drifts(s) && !Later(s) && s.Order?.Kind != SpaceOrderKind.Retreat).ToList();
        foreach (int id in _berth.Keys.Where(id => fit.TrueForAll(s => s.Id != id)).ToList()) _berth.Remove(id);
        if (_stage == Stage.Approach && !guards && !fit.Exists(s => Picture.Far(s.Motion, (place.X, place.Y)) < NearPlaceMm)) return;
        bool fresh = fit.Exists(s => _berth.ContainsKey(s.Id) && s.Hull * 100 >= s.Class.HullMilli * HurtPercent);
        if (!fresh && _berth.Count < 2 && fit.Where(s => !_berth.ContainsKey(s.Id)).OrderByDescending(s => Worthy(s, place)).ThenBy(s => s.Id).FirstOrDefault() is { } next && Berth(next, place) is { } spot) _berth[next.Id] = spot;
        foreach (var s in fit)
        {
            if (!_berth.TryGetValue(s.Id, out var at)) continue;
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id && o.Kind != SpaceOrderKind.Behaviour);
            if (s.Order is not { Kind: SpaceOrderKind.Move } o || o.Points.IsEmpty || o.Points[^1] != at) Give(SpaceOrder.Move(s.Id, at));
        }
    }

    /// <summary>How long it lives there, by how long it takes until it has done it.</summary>
    private long Worthy(ShipView s, GroundMark place) =>
        (s.Hull + s.Shield) / Math.Max(1, Cause!.Ready + Picture.Far(s.Motion, (place.X, place.Y)) * 1000 / Math.Max(1, Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])));

    /// <summary>The nearest free spot well inside the ring.</summary>
    private (long X, long Y)? Berth(ShipView s, GroundMark place)
    {
        (long X, long Y)? best = null; long near = long.MaxValue, most = Math.Max(0, place.ReachMm - InsideMm);
        for (int part = 0; part <= 3; part++)
            for (int k = 0; k < (part == 0 ? 1 : Berths); k++)
            {
                int h = SpaceMath.Turn / Berths * k;
                (long X, long Y) q = (place.X + SpaceMath.Scale(most * part / 3, SpaceMath.Sin(h)), place.Y + SpaceMath.Scale(most * part / 3, SpaceMath.Cos(h)));
                if (Free(s.Class, q) && Alone(s, q) && Picture.Far(s.Motion, q) is var d && d < near) (best, near) = (q, d);
            }
        return best;
    }

    /// <summary>Somebody has stood there for a while: every big ship of the guard that can fly goes for that one.</summary>
    private void Alarm()
    {
        var (ship, ticks) = _p.View.TaskHeld;
        if (ship < 0 || ticks * 100 < Cause!.Ready * AlarmPercent || _p.Foe(ship) is not { Seen: true }) return;
        foreach (var s in _p.Big)
        {
            if (Picture.Drifts(s) || s.Order?.Kind == SpaceOrderKind.Retreat || _berth.ContainsKey(s.Id)) continue;
            _hunters.Add(s.Id); _orders.RemoveAll(o => o.Ship == s.Id && o.Kind != SpaceOrderKind.Behaviour);
            if (s.Order is not { Kind: SpaceOrderKind.Attack } o || o.Target != ship) Give(SpaceOrder.Attack(s.Id, ship));
        }
    }
}
