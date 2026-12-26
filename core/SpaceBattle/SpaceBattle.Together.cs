using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

// A small ship in an attack of several: while it can do nothing to the target's shield it covers the biggest of them. rule: m7-space-battle §19.6 (order 121)
public sealed partial class SpaceBattle
{
    /// <summary>
    /// The orders with which these units attack one target together. A ship that has only CIWS can do nothing to an armoured one whose shield is up: it covers the biggest of the others until
    /// that is down, and goes in then. Without a big one among them each attacks for itself. rule: m7-space-battle §19.6 (order 121)
    /// </summary>
    public static ImmutableArray<SpaceOrder> AttackTogether(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner>? manner = null)
    {
        var how = manner ?? (_ => AttackManner.Close); var all = units.Distinct().ToList();
        if (view.Ship(target) is not { } t) return all.Select(i => SpaceOrder.Attack(i, target, how(i))).ToImmutableArray();
        var covers = Holds(view.Data.Params, t.Class, t.Shield) ? Covering(view, all, target, t.Class, how) : new();
        return all.Select(i => covers.GetValueOrDefault(i) ?? SpaceOrder.Attack(i, target, how(i))).ToImmutableArray();
    }

    /// <summary>
    /// The same for an enemy that is out of sight, at its mark: the big ones hunt it, and the small ones do not fly ahead of them into guns that nobody sees yet; they cover the biggest until the
    /// shield of the hunted one is down. rule: m7-space-battle §35.2, §19.6 (order 165)
    /// </summary>
    public static ImmutableArray<SpaceOrder> HuntTogether(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner> manner)
    {
        var all = units.Distinct().ToList();
        var covers = view.Marks.FirstOrDefault(m => m.Id == target) is { } mark ? Covering(view, all, target, mark.Class, manner) : new();
        return Hunt(view, all, target, manner).Select(o => covers.GetValueOrDefault(o.Ship) ?? o).ToImmutableArray();
    }

    /// <summary>The orders of those of these units that can do nothing to this target while its shield is up: each beside the biggest of the others, at a place of its own. None without a big one among them. rule: m7-space-battle §19.6</summary>
    private static Dictionary<int, SpaceOrder> Covering(SpaceView view, IEnumerable<int> units, int target, SpaceClass prey, Func<int, AttackManner> manner)
    {
        var covers = new Dictionary<int, SpaceOrder>();
        var own = units.Select(view.Ship).OfType<ShipView>().Where(s => s.Class.Fighter == null).ToList();
        if (own.Where(s => !s.Class.Small).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } big) return covers;
        var taken = new List<int>();
        foreach (var s in own.Where(s => AttackFlights.Hounds(s.Class, prey)))
        {
            int place = FreePlace(taken); taken.Add(place);
            covers[s.Id] = SpaceOrder.Cover(s.Id, big.Id, target, place) with { Manner = manner(s.Id) };
        }
        return covers;
    }

    /// <summary>The shield is so far up that a small ship stays away. rule: m7-space-battle §19.6</summary>
    private static bool Holds(SpaceParams p, SpaceClass c, long shield) => p.GoInShieldPercent < 100 && shield * 100 >= c.ShieldMilli * p.WaitShieldPercent;

    /// <summary>
    /// One that covers goes in as soon as the shield is down, and one that went in comes back to its big friend when the shield is back. The order of the player, or of the computer, stands all the
    /// while: neither ends it. rule: m7-space-battle §19.6 (order 121)
    /// </summary>
    private void CoverOrGoIn(SpaceShip s)
    {
        if (s.Gone || s.EnginesOut || s.Order is not { } o) return;
        if (o is { Kind: SpaceOrderKind.Attack, Covers: true })
        {
            var t = _ships[o.Target];
            if (Seen(s.Side, t) && WaitsForShield(s, t, s.Waiting) && BiggestAt(s, t.Id) is { } friend) Take(s, SpaceOrder.Cover(s.Id, friend.Id, t.Id, PlaceBeside(s, friend)) with { Manner = o.Manner }, s.OwnWill);
        }
        else if (o is { Kind: SpaceOrderKind.Escort, Until: >= 0 })
        {
            var t = _ships[o.Until];
            if (t.Gone && ((t.GoneFor & Bit(s.Side)) != 0 || _ships[o.Target].Order?.Target != t.Id)) { s.Order = SpaceOrder.Attack(s.Id, t.Id, o.Manner); EndOrder(s, t.Left ? "left" : "gone"); }
            else if (Seen(s.Side, t)) { if (!WaitsForShield(s, t, true)) Take(s, GoesIn(o), s.OwnWill); }
            else if (!Marked(s.Side, t.Id) && _ships[o.Target].Order?.Target != t.Id)
            {
                // the hunt found nobody: it stays beside its big friend, on the way that it flies. rule: m7-space-battle §35.5
                s.Order = o with { Until = -1 };
                if (s.PlanFor == o) s.PlanFor = s.Order;
            }
        }
    }

    /// <summary>What becomes of the order to cover when the shield is down, or when the covered one is gone.</summary>
    private static SpaceOrder GoesIn(SpaceOrder o) => SpaceOrder.Attack(o.Ship, o.Until, o.Manner) with { Covers = true };

    /// <summary>The biggest friend that attacks this one.</summary>
    private SpaceShip? BiggestAt(SpaceShip s, int target)
        => _ships.Where(f => f.Side == s.Side && !f.Gone && !f.Class.Small && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == target).OrderByDescending(f => f.Class.LengthMm).ThenBy(f => f.Id).FirstOrDefault();
}
