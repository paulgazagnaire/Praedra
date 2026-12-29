using System.Collections.Immutable;

namespace Praedra.Core.SpaceBattle;

// A small ship in an attack of several: while it can do nothing to the target's shield it covers the biggest of them. rule: m7-space-battle §19.6 (order 121)
public sealed partial class SpaceBattle
{
    /// <summary>
    /// The orders with which these units attack one target together. A ship that has only CIWS can do nothing to an armoured one whose shield is up: it covers the biggest of the others until
    /// that is down, and goes in then. Without a big one among them each attacks for itself. Whoever has no gun flies along behind a big friend. rule: m7-space-battle §19.6 (orders 121 and 230)
    /// </summary>
    public static ImmutableArray<SpaceOrder> AttackTogether(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner>? manner = null)
    {
        var how = manner ?? (_ => AttackManner.Close); var (all, behind) = WhoGoes(view, units);
        if (view.Ship(target) is not { } t) return all.Select(i => SpaceOrder.Attack(i, target, how(i))).Concat(behind).ToImmutableArray();
        var covers = Holds(view.Data.Params, t.Class, t.Shield) ? Covering(view, all, target, t.Class, how, behind) : new();
        return all.Select(i => covers.GetValueOrDefault(i) ?? SpaceOrder.Attack(i, target, how(i))).Concat(behind).ToImmutableArray();
    }

    /// <summary>
    /// The same for an enemy that is out of sight, at its mark: the big ones hunt it, and the small ones do not fly ahead of them into guns that nobody sees yet; they cover the biggest until the
    /// shield of the hunted one is down. rule: m7-space-battle §35.2, §19.6 (order 165)
    /// </summary>
    public static ImmutableArray<SpaceOrder> HuntTogether(SpaceView view, IEnumerable<int> units, int target, Func<int, AttackManner> manner)
    {
        var (all, behind) = WhoGoes(view, units);
        var covers = view.Marks.FirstOrDefault(m => m.Id == target) is { } mark ? Covering(view, all, target, mark.Class, manner, behind) : new();
        return Hunt(view, all, target, manner).Select(o => covers.GetValueOrDefault(o.Ship) ?? o).Concat(behind).ToImmutableArray();
    }

    /// <summary>
    /// Those of these units that a click on an enemy is for, and what the others do meanwhile. A ship that has no gun, or none left, never attacks, and one that has to come home does not when others are sent with it: one tap for everybody sent
    /// the Bond that he had to bring home beside the biggest ship, and when the enemy's shield fell alone at the enemy. It flies along with a big ship, on the side away from the enemy. One that escorts a friend already, is on its way home or cannot fly keeps what it has. With no armed ship among them
    /// the order goes to all: then the refusal says why. One that has to come home and that he has put out of the way himself stays there (<see cref="StaysPut(SpaceView, int)"/>). rule: m7-space-battle §19.6 (orders 230 and 244)
    /// </summary>
    public static (ImmutableArray<int> Go, ImmutableArray<SpaceOrder> Behind) WhoGoes(SpaceView view, IEnumerable<int> units)
    {
        var all = units.Distinct().ToList(); var can = all.Where(i => view.Ship(i) is not { } s || s.Armed).ToImmutableArray(); var behind = new List<SpaceOrder>();
        if (can.IsEmpty) return ([.. all], []);
        var go = can.RemoveAll(i => view.Ship(i) is { ComesHome: true }); if (go.IsEmpty) go = can; // it alone was sent
        foreach (var s in all.Except(go).Select(view.Ship).OfType<ShipView>().Where(s => s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut && s.Order is not ({ Kind: SpaceOrderKind.Retreat } or { Kind: SpaceOrderKind.Escort, Until: < 0 })))
        {
            if (FriendOf(view, s) is int friend && !StaysPut(view, s, friend)) behind.Add(SpaceOrder.Escort(s.Id, friend, FreePlace(PlacesAt(friend, behind))));
        }
        return (go, [.. behind]);
    }

    /// <summary>The big friend that this ship of the view would stay with; null: there is none.</summary>
    private static int? FriendOf(SpaceView view, ShipView s) => StaysWith(s.Motion,
        view.Ships.Where(f => f.Id != s.Id && f.Side == s.Side && !f.Class.Small && f.Armed && f.Order?.Kind != SpaceOrderKind.Retreat).Select(f => (f.Id, f.Class, f.Motion, f.Systems[(int)SpaceSystem.Engines] >= Flight.EnginesOut)),
        view.Ships.Where(e => e.Side != s.Side).Select(e => e.Motion).ToList());

    /// <summary>
    /// He has put this ship, which has to come home, out of the way himself: before the start or with an order of its own, more than PutApartM from the big friend that it would fly with. Behind a rock perhaps: no order for several fetches it from
    /// there, it moves only when it alone is told to, or together with others that have to come home. Counted from where each of the two was told to go, so that it holds from the first second of the way there, and not for two that fly to one place
    /// and are apart on the way. rule: m7-space-battle §19.6 (order 244)
    /// </summary>
    public static bool StaysPut(SpaceView view, int ship) => view.Ship(ship) is { ComesHome: true } s && s.Systems[(int)SpaceSystem.Engines] < Flight.EnginesOut && FriendOf(view, s) is int friend && StaysPut(view, s, friend);

    private static bool StaysPut(SpaceView view, ShipView s, int friend)
    {
        if (view.Data.Params.PutApartM <= 0 || !s.ComesHome || s.Order is not (null or { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back or SpaceOrderKind.Stop, Contact: <= 0 }) || view.Ship(friend) is not { } big) return false;
        var (a, b) = (Goal(s), Goal(big)); return SpaceMath.Length(a.X - b.X, a.Y - b.Y) > view.Data.Params.PutApartM * 1000L;
        static (long X, long Y) Goal(ShipView x) => x.Order is { Kind: SpaceOrderKind.Move or SpaceOrderKind.Back, Points: { IsDefaultOrEmpty: false } way } ? way[^1] : (x.Motion.Xmm, x.Motion.Ymm);
    }

    /// <summary>Those of these units that an order for all of them is meant for: without those who stay where he has put them, unless nobody is told but ships that have to come home. rule: m7-space-battle §19.6 (order 244)</summary>
    public static ImmutableArray<int> Called(SpaceView view, IEnumerable<int> units)
    {
        var all = units.ToImmutableArray(); return all.All(i => view.Ship(i) is { ComesHome: true }) ? all : all.RemoveAll(i => StaysPut(view, i));
    }

    /// <summary>
    /// The big friend that a ship which does not attack stays with: the biggest, and of two as big the nearer one; but none that cannot fly, and none with an enemy in sight between them (nearer to each of the two than they are to each other), for the way
    /// there leads past his guns. When all of them are such ones, the nearest. rule: m7-space-battle §19.6 (order 230)
    /// </summary>
    private static int? StaysWith(Motion at, IEnumerable<(int Id, SpaceClass Class, Motion M, bool Lame)> friends, IReadOnlyList<Motion> foes)
    {
        static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
        var near = friends.OrderBy(f => Far(f.M, at)).ThenBy(f => f.Id).ToList();
        return near.Where(f => !f.Lame && foes.All(e => Math.Max(Far(e, f.M), Far(e, at)) >= Far(f.M, at))).OrderByDescending(f => f.Class.LengthMm).Concat(near).Select(f => (int?)f.Id).FirstOrDefault();
    }

    private static List<int> PlacesAt(int friend, IEnumerable<SpaceOrder> orders) => orders.Where(o => o.Target == friend).Select(o => o.Bearing).ToList();

    /// <summary>The orders of those of these units that can do nothing to this target while its shield is up: each beside the biggest of the others, at a place of its own. None without a big one among them. rule: m7-space-battle §19.6</summary>
    private static Dictionary<int, SpaceOrder> Covering(SpaceView view, IEnumerable<int> units, int target, SpaceClass prey, Func<int, AttackManner> manner, IEnumerable<SpaceOrder> behind)
    {
        var covers = new Dictionary<int, SpaceOrder>();
        var own = units.Select(view.Ship).OfType<ShipView>().Where(s => s.Class.Fighter == null && s.Armed).ToList();
        if (own.Where(s => !s.Class.Small).OrderByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault() is not { } big) return covers;
        var taken = PlacesAt(big.Id, behind);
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
        if (o is { Kind: SpaceOrderKind.Attack, Manner: not AttackManner.Hold } && !s.Armed) { FallsBack(s); return; }
        if (o is { Kind: SpaceOrderKind.Attack, Covers: true })
        {
            var t = _ships[o.Target];
            if (Seen(s.Side, t) && WaitsForShield(s, t, s.Waiting) && BiggestAt(s, t.Id) is { } friend) Take(s, SpaceOrder.Cover(s.Id, friend.Id, t.Id, PlaceBeside(s, friend)) with { Manner = o.Manner }, s.OwnWill);
        }
        else if (o is { Kind: SpaceOrderKind.Escort, Until: >= 0 })
        {
            var t = _ships[o.Until];
            if (!s.Armed) StaysBeside(s, o); // its guns are gone: it guards nobody's attack any more and goes in at nobody. rule: m7-space-battle §19.6 (order 230)
            else if (t.Gone && ((t.GoneFor & Bit(s.Side)) != 0 || _ships[o.Target].Order?.Target != t.Id)) { s.Order = SpaceOrder.Attack(s.Id, t.Id, o.Manner); EndOrder(s, t.Left ? "left" : "gone"); }
            else if (Seen(s.Side, t)) { if (!WaitsForShield(s, t, true)) Take(s, GoesIn(o), s.OwnWill); }
            else if (!Marked(s.Side, t.Id) && _ships[o.Target].Order?.Target != t.Id)
            {
                StaysBeside(s, o); // the hunt found nobody. rule: m7-space-battle §35.5
                Remembers(s, t);
                if (s.Covered >= 0 && s.Behaviour != SpaceBehaviour.Passive) s.OwnWill = s.FightsOn = s.Returned = true; // until he is seen again it strikes from beside its friend at whoever is bare near by. rule: m7-space-battle §9
            }
        }
        else if (s.Covered >= 0) CoversAgain(s, o);
    }

    /// <summary>A person sent it at this enemy together with a big ship, and he was lost. For as long as a ship looks for a lost target it is his order again as soon as somebody sees him. rule: m7-space-battle §35.5 (QA-267)</summary>
    private void Remembers(SpaceShip s, SpaceShip t) { if (Data.Params.CoversAgain && s.Side == Scene.Person) (s.Covered, s.CoveredTill) = (t.Id, Tick + Data.Params.LostTargetTicks); }

    /// <summary>
    /// Now he is in sight: it leaves whom it took by itself meanwhile and covers its big friend against him as it was told, in the manner it was told, until his shield is down. Later than that only when a big friend attacks him,
    /// the biggest of those, for nobody is led across the field by his own ships. It is the order of the person again, not its own choice. rule: m7-space-battle §35.5 (QA-267)
    /// </summary>
    private void CoversAgain(SpaceShip s, SpaceOrder o)
    {
        var t = _ships[s.Covered];
        if (t.Gone || !s.Armed || !Seen(s.Side, t)) return;
        if ((BiggestAt(s, t.Id) ?? (Tick > s.CoveredTill ? null : o.Kind == SpaceOrderKind.Escort ? _ships[o.Target] : NextFriend(s))) is not { } friend) return;
        s.Covered = -1;
        if (o.Kind == SpaceOrderKind.Escort && friend.Id == o.Target) { s.Order = o with { Until = t.Id, Manner = s.Habit }; if (s.PlanFor == o) s.PlanFor = s.Order; }
        else Take(s, SpaceOrder.Cover(s.Id, friend.Id, t.Id, PlaceBeside(s, friend)) with { Manner = s.Habit }, true);
        s.OwnWill = s.FightsOn = s.Returned = false;
    }

    /// <summary>
    /// Its last gun was shot out while it attacked: it goes back to a big friend that can still shoot, as those without a gun do from the start; with no such friend its order is over. A beam that holds needs no gun.
    /// rule: m7-space-battle §19.6 (order 230)
    /// </summary>
    private void FallsBack(SpaceShip s)
    {
        if (StaysWith(s.M, _ships.Where(f => f.Id != s.Id && f.Side == s.Side && !f.Gone && !f.Class.Small && f.Armed && !Retreats(f)).Select(f => (f.Id, f.Class, f.M, f.EnginesOut)), _ships.Where(e => e.Side != s.Side && Seen(s.Side, e)).Select(e => e.M).ToList()) is int big)
            Take(s, SpaceOrder.Escort(s.Id, big, PlaceBeside(s, _ships[big])), s.OwnWill);
        else EndOrder(s, "guns");
    }

    /// <summary>It covers for nobody any more, but stays beside its big friend, on the way that it flies.</summary>
    private static void StaysBeside(SpaceShip s, SpaceOrder o)
    {
        s.Order = o with { Until = -1 };
        if (s.PlanFor == o) s.PlanFor = s.Order;
    }

    /// <summary>What becomes of the order to cover when the shield is down, or when the covered one is gone.</summary>
    private static SpaceOrder GoesIn(SpaceOrder o) => SpaceOrder.Attack(o.Ship, o.Until, o.Manner) with { Covers = true };

    /// <summary>The biggest friend that attacks this one.</summary>
    private SpaceShip? BiggestAt(SpaceShip s, int target)
        => _ships.Where(f => f.Side == s.Side && !f.Gone && !f.Class.Small && f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target == target).OrderByDescending(f => f.Class.LengthMm).ThenBy(f => f.Id).FirstOrDefault();
}
