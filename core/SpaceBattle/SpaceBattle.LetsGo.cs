namespace Praedra.Core.SpaceBattle;

public sealed partial class SpaceShip
{
    internal int OutOf = -1, OutSince;     // the enemy it took by itself that is out of its reach, and since when it is looked at; -1 = none
    internal long OutBy;                   // how far out of its reach that one was then
    internal int LetGoOf = -1, LetGoTill;  // whom it let go of, and until when it does not choose that one again. rule: m7-space-battle §9 (order 231)
}

/// <summary>
/// Who ran after something by itself lets go: an enemy that a ship took by itself, and that has been out of its reach for a few seconds, does not hold it when another one is in reach, or when one that
/// it could soon have there is firing at a friend near by. What a person or the computer ordered stays the order. rule: m7-space-battle §9 (order 231)
/// </summary>
public sealed partial class SpaceBattle
{
    private const long NearByMm = 4_000_000;  // a friend this near is one it looks after: as near as a small ship joins in. rule: m7-space-battle §9 (order 231)
    private const int JustHitTicks = 50;      // it was hit so lately: heavy guns fire every few seconds. rule: m7-space-battle §9 (order 231)

    /// <summary>Whom it turns to instead of the one it cannot reach, or null.</summary>
    private SpaceShip? LetsGo(SpaceShip s)
    {
        if (Data.Params.LetsGoTicks == 0 || !s.OwnWill || s.Order is not { Kind: SpaceOrderKind.Attack, Target: var at } || at == s.Meant || HasDoneIt(s) || CameFor(s, _ships[at]) || !Seen(s.Side, _ships[at])) { s.OutOf = -1; return null; }
        long by = Gap(s.Class, s.M, _ships[at].Class, _ships[at].M) - HurtsFrom(s, _ships[at]);
        if (by <= 0) { s.OutOf = -1; return null; }
        if (s.OutOf != at) (s.OutOf, s.OutSince, s.OutBy) = (at, Tick, by);
        int looked = Tick - s.OutSince;
        if (looked < Data.Params.LetsGoTicks || Tick < s.LetGoTill) return null; // once in ten seconds at most, so that nobody dithers
        var foe = HitsAFriend(s, _ships[at]) || FiresAtAFriend(s) is not { } f || f.Id == s.LetGoOf ? null : f; // never back to the one it let go of last while that one is out of its reach: it would swing between two that it does not reach
        bool gains = by * looked <= (s.OutBy - by) * SoonTicks; // it has it in reach within twenty seconds like this
        if (gains && foe == null) { (s.OutSince, s.OutBy) = (Tick, by); return null; }
        bool Other(SpaceShip x) => x.Id != at && InReach(s, x, 0) && (s.Class.Small || !x.Class.Small || _ships[at].Class.Small); // a big ship does not leave a big enemy for a small one: it would turn back to the first big one in reach (order 147)
        return (gains ? null : OneForAll(s) is { } one && Other(one) ? one : s.Class.Small ? Nearest(s, Other) : Worst(s, 0, Other)) ?? foe;
    }

    private void LetGoOf(SpaceShip s, SpaceShip other)
    {
        int left = s.Order!.Target;
        (s.LetGoOf, s.LetGoTill, s.OutOf) = (left, Tick + Data.Params.ShunsTicks, -1);
        Take(s, AsBefore(s, other.Id), true, leaves: left, outOfReach: true);
    }

    /// <summary>It let go of that one a moment ago and still cannot reach it: it chooses another one, if there is one.</summary>
    private bool Shuns(SpaceShip s, SpaceShip x) => x.Id == s.LetGoOf && Tick < s.LetGoTill && !InReach(s, x, 0);

    /// <summary>The nearest one it can hurt; but it does not run after that one while another one is firing at a friend near by.</summary>
    private SpaceShip? NextPrey(SpaceShip s) => Prey(s) is { } near && !InReach(s, near, 0) && FiresAtAFriend(s) is { } foe ? foe : Prey(s);

    /// <summary>
    /// A small ship beside its big friend would join in on this enemy, whose shield is down (<see cref="SmallShips.Goes"/>). When that one is out of its reach it does not leave the one it is at for him, and it
    /// goes at one that is firing at a friend near by first.
    /// </summary>
    private int Joins(SpaceShip s, int now, int goes)
        => Data.Params.LetsGoTicks == 0 || goes < 0 || goes == now || InReach(s, _ships[goes], 0) ? goes : now >= 0 && SmallShips.Stays(_ships[now].Class, _ships[now].Shield) ? now : FiresAtAFriend(s)?.Id ?? goes;

    /// <summary>The nearest of the enemies that have just hit a friend near by and that it can hurt and could have in reach in twenty seconds; null when none does.</summary>
    private SpaceShip? FiresAtAFriend(SpaceShip s) => Data.Params.LetsGoTicks == 0 ? null : Nearest(s, x => InReach(s, x, SoonTicks) && !Shuns(s, x) && HitsAFriend(s, x));

    private bool HitsAFriend(SpaceShip s, SpaceShip x) => _ships.Any(f => f != s && f.Side == s.Side && !f.Gone && f.HurtBy == x.Id && Tick - f.LastHit <= JustHitTicks && Apart(s.M, f.M) <= NearByMm);
}
