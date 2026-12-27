using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

// The hunt: an attack on an enemy that is out of sight, at the mark of where it was seen last. rule: m7-space-battle §35
public sealed partial class SpaceBattle
{
    /// <summary>
    /// The orders with which these ships and squadrons hunt an enemy that their side does not see: the ships fly at the pace of the slowest of them, so that they are together when they find it; the
    /// squadrons fly ahead and look. Submit them as they are, or show them first with <see cref="Preview(IReadOnlyList{SpaceOrder}, IReadOnlyList{SpacePreview})"/>. rule: m7-space-battle §35
    /// </summary>
    public ImmutableArray<SpaceOrder> Hunt(IEnumerable<int> units, int target, AttackManner manner = AttackManner.Close)
    {
        var all = units.Distinct().ToList();
        var ships = all.Where(i => i >= 0 && i < _ships.Length && !_ships[i].Gone && !_ships[i].EnginesOut && _ships[i].Armed).ToList();
        int pace = ships.Count < 2 ? 0 : (int)(ships.Min(i => Flight.TopSpeed(_ships[i].Class, _ships[i].EngineHits)) / 1000);
        return all.Select(i => SpaceOrder.Attack(i, target, manner) with { Hunts = true, Pace = ships.Contains(i) ? pace : 0 }).ToImmutableArray();
    }

    /// <summary>The same from what one side sees, for a screen that has no battle at hand, only its view. Each ship with its own manner. rule: m7-space-battle §35</summary>
    public static ImmutableArray<SpaceOrder> Hunt(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner> manner)
    {
        var all = units.Distinct().ToList();
        var ships = all.Select(view.Ship).OfType<ShipView>().Where(s => s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut && s.Class.Batteries.Any(b => SpaceDamage.ShellsLeft(b.Shells, s.Systems[(int)SpaceSystem.Weapons]) > 0)).ToList();
        int pace = ships.Count < 2 ? 0 : (int)(ships.Min(s => Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])) / 1000);
        return all.Select(i => SpaceOrder.Attack(i, target, manner(i)) with { Hunts = true, Pace = ships.Any(s => s.Id == i) ? pace : 0 }).ToImmutableArray();
    }

    /// <summary>Its side has a mark of where it saw this ship last, and nobody has seen since that it is not there any more. rule: m7-space-battle §13.6</summary>
    private bool Marked(int side, int ship) => ship < _ships.Length && _marks[side].Length > 0 && _marks[side][ship].Shown;

    /// <summary>The hunted one is in sight: from here on it is an attack like every other, each as fast as it can.</summary>
    private SpaceOrder Sighted(SpaceOrder o) => o.Ship >= 0 && o.Ship < _units.Length && o.Target >= 0 && o.Target < _units.Length && Seen(_units[o.Ship].Side, _units[o.Target]) ? o with { Hunts = false, Pace = 0 } : o;

    private void GoesAtIt(SpaceShip s, SpaceOrder o)
    {
        s.Order = Sighted(o);
        if (s.PlanFor == o) s.PlanFor = s.Order;
        s.Helm = HelmOf(s, s.Order);
        s.RoundSince = _done;
    }

    private static SpaceClass? WithTheSlowest(SpaceShip s, SpaceOrder o)
    {
        long top = Flight.TopSpeed(s.Class, s.EngineHits), pace = o.Pace * 1000L;
        return pace <= 0 || pace >= top ? null : s.Class with { TopSpeed = s.Class.TopSpeed * pace / top };
    }

    private const long AbreastGapMm = 200_000; // between two that hunt side by side, a hull and this. rule: m7-space-battle §6.1 (order 184)

    /// <summary>
    /// Big ships that hunt the same enemy do not all fly to the one mark, where they would lie in one another when it comes into sight: they come abreast, each at a place of its own beside the
    /// mark, in the order in which they lie now, so that no two ways cross. rule: m7-space-battle §35.2 (order 184)
    /// </summary>
    private (long X, long Y) Abreast(SpaceShip s, SpaceOrder o, long x, long y)
    {
        if (s.Class.Small || !Data.Params.HuntsAbreast) return (x, y);
        var line = _ships.Where(f => f.Id == s.Id || f.Side == s.Side && !f.Class.Small && !f.Gone && !f.EnginesOut && NewestOrder(s, f) is { Kind: SpaceOrderKind.Attack, Hunts: true } a && a.Target == o.Target).ToList();
        if (line.Count < 2) return (x, y);
        long mx = line.Sum(f => f.M.Xmm) / line.Count, my = line.Sum(f => f.M.Ymm) / line.Count, far = SpaceMath.Length(x - mx, y - my);
        if (far == 0) return (x, y);
        long Aside(SpaceShip f) => ((f.M.Xmm - mx) * (y - my) - (f.M.Ymm - my) * (x - mx)) / far; // to the right of the line from their middle to the mark
        line = line.OrderBy(Aside).ThenBy(f => f.Id).ToList();
        long at = 0, own = 0;
        for (int i = 0; i < line.Count; i++)
        {
            if (i > 0) at += (line[i - 1].Class.LengthMm + line[i].Class.LengthMm) / 2 + AbreastGapMm;
            if (line[i].Id == s.Id) own = at; // in a preview it is a copy
        }
        own -= at / 2;
        var place = (X: x + own * (y - my) / far, Y: y - own * (x - mx) / far);
        // from there it has to see the mark: not in gas, and no rock between; and no great rock may lie between the ways to both (§7.11)
        return Data.Params.Fog && Sight.CloudsAt(place.X, place.Y) != 0 || Scene.InTheWay(s.Class).Any(r => Routes.Near(x, y, place.X, place.Y, r.X, r.Y) < r.R + s.Class.RockRoomMm)
            || OneSide.Parts((s.M.Xmm, s.M.Ymm), (x, y), place, Scene) ? (x, y) : place;
    }

    /// <summary>What this friend is told last, also in this very tick, or in the preview of a click for all of them.</summary>
    private SpaceOrder? NewestOrder(SpaceShip s, SpaceShip f) => (s.OnlyShown ? _asked : _inbox).LastOrDefault(o => o.Ship == f.Id) ?? f.Order;

    // ---- nobody is at the mark, but something is near it. rule: m7-space-battle §35.5

    private const long GoesOnMm = 3_000_000; // so far from the mark a hunt goes on to a "?", and never further: nobody is led across the field by his own ships

    /// <summary>What a side sees of this "?" lies near the place where it saw the hunted one last.</summary>
    private bool NearMark(int side, int hunted, in Trace t)
        => t.On && _marks[side][hunted].M is var last && SpaceMath.Length(t.M.Xmm + t.OffX - last.Xmm, t.M.Ymm + t.OffY - last.Ymm) <= GoesOnMm;

    /// <summary>The mark has been seen empty: the hunt goes on to the "?" that is nearest to it, all its ships to the same one; false: there is none. rule: m7-space-battle §35.5</summary>
    private bool GoOn(SpaceShip s, SpaceOrder o)
    {
        int number = 0;
        long least = long.MaxValue;
        var last = _marks[s.Side][o.Target].M;
        foreach (var t in _traces[s.Side])
        {
            if (!NearMark(s.Side, o.Target, t)) continue;
            long d = SpaceMath.Length(t.M.Xmm + t.OffX - last.Xmm, t.M.Ymm + t.OffY - last.Ymm);
            if (d < least || d == least && t.Number < number) (least, number) = (d, t.Number);
        }
        if (number == 0) return false;
        Begins(s, OnField(SpaceOrder.Towards(s.Id, number, o.Manner) with { Target = o.Target, Pace = o.Pace }));
        MakePlan(s, PlanReason.Target);
        return true;
    }

    /// <summary>
    /// On its way to the "?" (contact: the ship it is, -1 = heard again since, under another number). The hunted one is in sight, wherever that is: it goes at it. The "?" is gone or has
    /// flown too far from the mark, and another one is near it: it goes on to that. There is no other: the hunt is over, at once or when the ship has come to where the "?" was last. True: it follows the "?" as every ship does that goes to look.
    /// rule: m7-space-battle §35.5
    /// </summary>
    private bool HuntGoesOn(SpaceShip s, SpaceOrder o, int contact)
    {
        if (Seen(s.Side, _ships[o.Target])) { Take(s, SpaceOrder.Attack(s.Id, o.Target, o.Manner), s.OwnWill); return false; }
        if (contact >= 0 && Seen(s.Side, _ships[contact])) return true; // somebody else. rule: m7-space-battle §24.4
        bool heard = contact >= 0 && _traces[s.Side][contact].On;
        if (heard && NearMark(s.Side, o.Target, _traces[s.Side][contact])) return true;
        if (!GoOn(s, o) && (heard || !HasWay(s) && s.Search == null && s.RetryAt < 0)) EndOrder(s, "lost");
        return false;
    }

    /// <summary>A squadron that hunts has not come to the mark yet.</summary>
    private bool StillToLook(SpaceShip f, int target)
        => Marked(f.Side, target) && _marks[f.Side][target].M is var last && SpaceMath.Length(last.Xmm - f.M.Xmm, last.Ymm - f.M.Ymm) > 2 * Data.Params.FighterRingM * 1000L;
}
