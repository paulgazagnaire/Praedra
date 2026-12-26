namespace Praedra.Core.SpaceBattle;

/// <summary>
/// This part: bombers wait on their deck. Nobody circles with torpedoes aboard: they start when the shield of an enemy is down or nearly down, all of a carrier together, with the dogfighters
/// that are free beside them, strike once and go home to load. The same for both sides and for whoever leads them. rule: m7-space-battle §14.17 (board order 148)
/// </summary>
public sealed partial class SpaceBattle
{
    // a target lies so near to their carrier at most; one that lies still, slower than this share of its top speed, may be further off. rule: m7-space-battle §14.10, §14.17
    private const long StrikeMm = 6_000_000, FarStrikeMm = 10_000_000;
    private const int StillPercent = 5;
    private const int StrikeFitPercent = 60;       // of its hull: a bomber with less stays aboard and mends. DEFAULT. rule: m7-space-battle §14.17

    /// <summary>The switch: with 100 bombers come out as soon as an enemy is seen, as before.</summary>
    private bool DecksWait => Data.Params.BombersStartPercent < 100;

    /// <summary>The shield of this ship is so nearly down that bombers start for it, or nobody covers it and its shield does not count for them. rule: m7-space-battle §14.16, §14.17</summary>
    private bool NearlyOpen(SpaceShip t, int side) => t.Shield * 100 <= t.Class.ShieldMilli * (long)Data.Params.BombersStartPercent || Uncovered(t, side);

    /// <summary>A bomber that is told to attack a ship whose shield still holds waits for it aboard; the same order once more sends it at once. rule: m7-space-battle §14.17</summary>
    private bool WaitsAboard(SpaceShip f) =>
        DecksWait && f.Class.Fighter!.Bomber && !f.Squadron!.Now && StrikesAt(f) is { } t && !(Seen(f.Side, t) && NearlyOpen(t, f.Side));

    /// <summary>It is aboard with its torpedoes and starts by itself when a shield falls: "Bombers ready, waiting for its shield to fall". rule: m7-space-battle §14.17</summary>
    private bool Ready(SpaceShip f) => f.Squadron is { State: FighterState.Aboard, Torpedoes: > 0 } && OnCall(f);

    /// <summary>The same, and for one that flies home for new torpedoes or takes them aboard: nobody has called it home, and it will start by itself. rule: m7-space-battle §14.13, §14.17</summary>
    private bool OnCall(SpaceShip f) =>
        DecksWait && f.Class.Fighter!.Bomber && f.Squadron is { Stays: false, Carrier: >= 0 } w
            && (w.Home ? WaitsAboard(f) || f.Order == null && !w.Leaves && MayStrike(f) : f.Order?.Kind == SpaceOrderKind.Recall && MayStrike(f));

    /// <summary>The ship at which it was sent, or null.</summary>
    private SpaceShip? StrikesAt(SpaceShip f) => f.Order is { Kind: SpaceOrderKind.Attack } o && o.Target < _ships.Length ? _ships[o.Target] : null;

    /// <summary>It is out with torpedoes aboard and has nothing to do with them, or the shield of its target has come back before its run began: home. rule: m7-space-battle §14.17</summary>
    private bool ForNothing(SpaceShip f)
    {
        var w = f.Squadron!;
        if (!DecksWait || !f.Class.Fighter!.Bomber || w.Torpedoes == 0 || w.Now || w.Run == Run.In || Haven(f) == null) return false;
        if (f.Order == null) return !w.Told;
        return StrikesAt(f) is { } t && ShieldAgainst(f, t, f.Side) * 100 > t.Class.ShieldMilli * (long)Data.Params.WingTurnBackPercent;
    }

    /// <summary>A bomber with torpedoes that is on its way in does not turn back when it is hurt: of 88 that did 83 were shot down all the same, their torpedoes aboard. rule: m7-space-battle §14.17</summary>
    private bool FliesOnHurt(SpaceShip f) => DecksWait && f.Class.Fighter!.Bomber && f.Squadron is { Torpedoes: > 0, Holds: false } && StrikesAt(f) != null;

    /// <summary>
    /// It strikes by its own will: its ship attacks somebody or covers a friend, and the bombers are part of that, or its ship was told to launch. A fleet that nobody leads keeps them aboard: when every deck struck
    /// by itself a player who gave no order at all won 62 of 96 battles, 38 before (board order 153). rule: m7-space-battle §14.17
    /// </summary>
    private bool MayStrike(SpaceShip f) => _ships[f.Squadron!.Carrier] is { Gone: false } s && s.Behaviour != SpaceBehaviour.Passive && (s.Order?.Kind is SpaceOrderKind.Attack or SpaceOrderKind.Escort || f.Squadron.Free && s.Order?.Kind != SpaceOrderKind.Retreat);

    /// <summary>Once a second: the bombers on each deck look whether there is a target for them, and those that fly beside them, whether there is still somebody to cover. rule: m7-space-battle §14.17</summary>
    private void WatchTheShields()
    {
        if (!DecksWait || Tick % SecondTicks != 0) return;
        foreach (var f in _fighters)
            if (!f.Gone && f.Squadron!.Own && !f.Class.Fighter!.Bomber && !(StrikesAt(f) is { } at && _fighters.Any(q => !q.Gone && q.Side == f.Side && q.Class.Fighter!.Bomber && (q.Out || q.Squadron!.Leaves) && StrikesAt(q) == at)))
            {
                f.Squadron.Own = false;
                if (f.Order is not { Kind: SpaceOrderKind.Attack } done) continue;
                Tell(new OrderEnded(Tick, done, "done"), Own(f));
                f.Order = null; f.Squadron.Run = Run.To; f.Squadron.Holds = false;
            }
        foreach (var s in _ships)
        {
            if (s.Gone) continue;
            var ready = Of(s).Where(f => f.Class.Fighter!.Bomber && f.Squadron is { State: FighterState.Aboard, Stays: false, Torpedoes: > 0 } && (f.Order == null || f.Squadron.Own) && MayStrike(f) && f.Hull * 100 >= f.Class.HullMilli * (long)StrikeFitPercent).ToList();
            if (ready.Count == 0) continue;
            if (StrikeOf(s) is not { } t)
            {
                foreach (var f in ready) if (f.Squadron!.Own) { f.Order = null; f.Squadron.Own = f.Squadron.Leaves = false; } // it closed again before they were off the deck
                continue;
            }
            var beside = Of(s).Where(f => !f.Class.Fighter!.Bomber && f.Order == null && f.Squadron is { State: FighterState.Flying, Prey: < 0 });
            foreach (var f in ready.Concat(beside).Where(f => StrikesAt(f) != t).ToList())
            {
                var go = SpaceOrder.Attack(f.Id, t.Id);
                Tell(new OrderTaken(Tick, go, false) { OwnWill = true }, Own(f));
                TakeFighter(f, go);
                f.Squadron!.Own = true;
            }
        }
    }

    /// <summary>
    /// Where the bombers of this carrier strike now: the enemy that it attacks itself, else the dearest one near it, when the shield is nearly down. Small ships only when there is nothing
    /// else: their CIWS shoots a bomber down before it is through. rule: m7-space-battle §14.10, §14.17
    /// </summary>
    private SpaceShip? StrikeOf(SpaceShip s)
    {
        bool Good(SpaceShip t) => !t.Gone && t.Side != s.Side && Seen(s.Side, t) && NearlyOpen(t, s.Side) && Apart(s.M, t.M) <= (t.M.Speed * 100 <= t.Class.TopSpeed * StillPercent ? FarStrikeMm : StrikeMm);
        if (s.Order is { Kind: SpaceOrderKind.Attack } o && o.Target < _ships.Length && _ships[o.Target] is var at && !at.Class.Small && Good(at)) return at;
        bool any = _ships.Any(t => !t.Gone && t.Side != s.Side && !t.Class.Small && Seen(s.Side, t));
        return _ships.Where(t => Good(t) && (!t.Class.Small || !any)).OrderByDescending(t => t.Class.Cost).ThenBy(t => t.Id).FirstOrDefault();
    }
}
