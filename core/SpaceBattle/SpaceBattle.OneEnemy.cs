namespace Praedra.Core.SpaceBattle;

public sealed partial class SpaceShip
{
    internal int SentAt = -1, SentTo = -1; // the last attack order it got from outside: when, and at whom; -1 = its last order was another one, or it gave itself all of them. rule: m7-space-battle §9 (order 226)
}

/// <summary>
/// The big ships that a person has sent at one enemy with one order stay together: when that one is dead they go on to one enemy, and not each to its own.
/// The computer has its own head for that (§30.4). rule: m7-space-battle §9 (order 226)
/// </summary>
public sealed partial class SpaceBattle
{
    private const int OneClickTicks = 5; // one click: the screen hands the orders of it on one by one, and a tick may fall between two of them. rule: m7-space-battle §Numbers (in the code)

    /// <summary>
    /// An order from outside: an attack makes it one of those that were sent at this enemy, and so does a click at a contact that nobody has made out yet; any other order takes it out. How it behaves, and its
    /// field generator, have nothing to do with it. What counts is the tick of the click, not the one since which it flies there: a ship that is at this enemy already is sent at it together with the others.
    /// </summary>
    private void NoteSent(SpaceShip s, SpaceOrder o)
    {
        if (o.Kind is SpaceOrderKind.Behaviour or SpaceOrderKind.Field) return;
        int at = o.Kind == SpaceOrderKind.Attack ? o.Target : IndexOf(s.Side, o.Contact);
        (s.SentAt, s.SentTo) = at >= 0 ? (Tick, at) : (-1, -1);
    }

    /// <summary>The big ships that were sent with it, itself among them, and that choose for themselves by now. Empty when no person leads them.</summary>
    private List<SpaceShip> SentWith(SpaceShip s) => s.SentAt < 0 || s.Class.Small || s.Side != Scene.Person ? new()
        : _ships.Where(x => x.Side == s.Side && !x.Gone && !x.EnginesOut && !x.Class.Small && x.FightsOn && x.SentTo == s.SentTo && Math.Abs(x.SentAt - s.SentAt) <= OneClickTicks).ToList();

    /// <summary>Whom those that were sent with it are at by now, those that they took by themselves; whom most of them are at comes first.</summary>
    private IEnumerable<SpaceShip> AtBy(SpaceShip s, List<SpaceShip> with) => with.Where(x => x != s && x.OwnWill && x.Order is { Kind: SpaceOrderKind.Attack }).GroupBy(x => x.Order!.Target)
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => _ships[g.Key]).Where(t => Seen(s.Side, t) && CanHurt(s, t));

    /// <summary>
    /// The enemy for this ship and for those that were sent with it: the one that they are at already, else the one they choose together. Null when it is alone, or when that one is too far off for it while
    /// another one is at hand: then it chooses for itself. For what they came for no way is too far. rule: m7-space-battle §9 (order 226)
    /// </summary>
    private SpaceShip? OneForAll(SpaceShip s)
    {
        var with = SentWith(s);
        return with.Count > 1 && (AtBy(s, with).FirstOrDefault() ?? ChooseTogether(with)) is { } one && CanHurt(s, one) && !Shuns(s, one) && (CameFor(s, one) || InReach(s, one, SoonTicks) || Worst(s) == null) ? one : null;
    }

    /// <summary>Of the enemies that every one of them can hurt, or the most of them, for one may have lost its guns: what they came for; else the one that most of them have in reach or could have there in twenty seconds, of those the one whose guns do the most to
    /// their side; else, and of two that are the same in that, the one that is nearest to all of them together.</summary>
    private SpaceShip? ChooseTogether(List<SpaceShip> with)
    {
        var (first, side) = (with[0], with[0].Side); var own = _ships.Where(x => x.Side == side && !x.Gone).Select(x => x.Fighting).ToList();
        var foes = _ships.Where(x => x.Side != side && Seen(side, x)).Select(x => (Foe: x, Hurt: with.Count(s => CanHurt(s, x)))).Where(f => f.Hurt > 0).ToList();
        int most = foes.Count == 0 ? 0 : foes.Max(f => f.Hurt); foes.RemoveAll(f => f.Hurt < most);
        if (foes.Exists(f => CameFor(first, f.Foe))) return foes.Select(f => f.Foe).Where(x => CameFor(first, x)).MinBy(Far);
        long Far(SpaceShip x) => with.Sum(s => Gap(s.Class, s.M, x.Class, x.M));
        return foes.Select(f => (f.Foe, Reach: with.Count(s => InReach(s, f.Foe, SoonTicks)))).OrderByDescending(f => f.Reach)
            .ThenByDescending(f => f.Reach == 0 ? 0 : SpaceDamage.Threat(Data, f.Foe.Fighting, own)).ThenBy(f => Far(f.Foe)).ThenBy(f => f.Foe.Id).Select(f => f.Foe).FirstOrDefault();
    }

    /// <summary>It is at a small enemy that it took by itself, and one that was sent with it has turned to a big one: it does the same when that one is in reach, or will be soon. rule: m7-space-battle §9 (orders 147, 226)</summary>
    private SpaceShip? TurnsWithThem(SpaceShip s) => AtBy(s, SentWith(s)).FirstOrDefault(t => !t.Class.Small && InReach(s, t, t.Id == s.LetGoOf ? 0 : SoonTicks));
}
