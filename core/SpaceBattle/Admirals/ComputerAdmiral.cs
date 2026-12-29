using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>What the computer admiral is up to. rule: m7-space-battle §30.3</summary>
public enum AdmiralPlan { Press, Flank, Ambush, StandOff, StripAndStrike, Raid, Charge }

/// <summary>
/// A computer admiral: it looks at the place and at both fleets, takes a plan, brings its ships into the fight by it, and once the guns speak it plays each order ahead on its
/// <see cref="SandTable"/> before it gives it. It gets the view of its side and gives orders that a player could give; there is nothing else it could use. The Hand fights as a machine, the
/// Collective as a pack. rule: m7-space-battle §30
/// </summary>
public sealed partial class ComputerAdmiral : ISpaceCommander, IPlansAloud
{
    // the numbers of this file that are not in data/design/space-admirals.csv. rule: m7-space-battle §30, Numbers
    private const int LookTicks = 5;              // it puts its picture in order twice a second
    private const long ContactSpareMm = 600_000;  // the fight begins when an enemy is this near to the reach of either
    private const int LostTicks = 150;            // nobody in sight for so long: the fight is over for now, it searches
    private const int DryTicks = 600;             // it has hurt nobody for so long: no more flying about, everybody attacks. rule: m7-space-battle §30.6
    private const int DanceTicks = 2400;          // nor when they have fought for so long: else two wrecks fly round each other until the time is over. DEFAULT
    private const int NeverHurtTicks = 1200;      // when it has never hurt anybody the time counts from so long after the fight began. DEFAULT
    private const int EnoughTicks = 1200, WeakPercent = 80; // nor for so long, and it has less left than this against them: it goes home

    private enum Stage { Approach, Fight, Search }

    private readonly int _side;
    private readonly AdmiralGrade _grade;
    private readonly GameRng _rng;
    private readonly Picture _p;
    private readonly WingHead _wings;              // the squadrons: they strike where a shield is down, their hunters keep others off them. rule: m7-space-battle §14.10, §30.7
    private readonly List<SpaceOrder> _orders = new();
    private readonly SortedDictionary<int, int> _toldAt = new();   // by ship: the tick of its last order
    private readonly List<string> _story = new();
    private AdmiralDials _d = null!;
    private Stage _stage;
    private bool _left, _planned, _enough;
    private int _seenAt, _hurtAt = -1;             // when it saw somebody last, and when it hurt somebody last; -1 = the fight has not begun
    private readonly SortedDictionary<int, long> _hulls = new(); // of the enemies, as it knew them last

    /// <param name="number">The same fleets and another number: often another plan.</param>
    public ComputerAdmiral(int side, AdmiralGrade grade, ulong number)
    {
        _side = side; _grade = grade;
        _rng = new GameRng(number ^ ((ulong)side + 1) * 0x9E3779B97F4A7C15UL);
        _p = new Picture(side); _wings = new WingHead(side);
    }

    public ComputerAdmiral(int side, AdmiralDials dials, ulong number) : this(side, AdmiralGrade.Hard, number) => _d = dials;

    /// <summary>Its numbers: those of its grade, or the ones it was made with.</summary>
    internal AdmiralDials Dials(SpaceData data) => _d ??= data.Admirals[(int)_grade];

    /// <summary>It guards something that falls when none of its ships stays, a harvester: nobody goes home because nothing is decided, or because it is the weaker one, no badly hurt ship leaves alone, and it plans no raid, which ends with everybody going home. Whoever can hurt nobody any more still leaves. rule: m7-campaign-battles §Who runs</summary>
    public bool Stays { get; init; }

    public AdmiralPlan Plan { get; private set; }
    public string Story => string.Join(", ", _story);

    private bool Hand => _side == 0;
    private int KeepTicks => Hand ? _d.HandKeepTicks : _d.CollectiveKeepTicks;

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        _orders.Clear();
        Dials(v.Data);
        if (v.Broken == _side && _p.View != null && !Done() && !_enough) // rule: m7-space-battle §30.6 (board order 154)
        {
            if (v.Tick % LookTicks == 1) LastOnes(v);
            LeadWings(v);
            return _orders.ToArray();
        }
        if (v.Helpless == _side || _enough || _p.View != null && Done())
        {
            // nothing it has left can hurt anybody, or it has not for minutes and is the weaker one: all of them leave together. rule: m7-space-battle §15.3, §30.6
            if (!_left) { _p.Look(v); foreach (var s in _p.Own.Concat(_p.Spent)) if (s.Order?.Kind != SpaceOrderKind.Retreat) Away(s); } // who is on its way already is not turned round
            _left = true;
            return _orders.ToArray();
        }
        _left = false;
        if (v.Tick % LookTicks == 1 || _p.View == null) See(v);
        if (Plan == AdmiralPlan.Raid) return _orders.Concat((_raid ??= new RaidEnemy(_side)).Think(v)).ToArray(); // rule: m7-space-battle §19.7
        if (Plan == AdmiralPlan.Charge) return Together(v);
        if (_stage == Stage.Fight) Ponder();
        _orders.RemoveAll(o => TooLate(v, o));
        LeadWings(v);
        return _orders.ToArray();
    }

    /// <summary>One that does not lead squadrons keeps the bombers aboard: from their deck they would strike without it. rule: m7-space-battle §14.17, §30.7</summary>
    private void LeadWings(SpaceView v)
    {
        if (_d.Wings) _wings.Think(v, _orders);
        else foreach (var f in v.Fighters) if (f.Side == _side && f.Ready) _orders.Add(SpaceOrder.Recall(f.Id));
    }

    /// <summary>It thinks for a second over what it saw: by now the ship may be gone, or its target out of sight. Such an order would only be refused, so it is not given. rule: m7-space-battle §8</summary>
    private static bool TooLate(SpaceView now, SpaceOrder o) => now.Ship(o.Ship) == null || o.Target >= 0 && now.Ship(o.Target) == null;

    /// <summary>What there is to see, and what it changes: the way in, the fight, the search.</summary>
    private void See(SpaceView v)
    {
        _p.Look(v); _placed.Clear();
        if (_p.Own.Count == 0) return;
        if (_planned && Plan == AdmiralPlan.Charge && Charging(v)) return;
        Feel();
        Rear();
        if (_p.Seen.Count > 0) _seenAt = v.Tick;
        Hurts();
        if (!_planned) { _planned = true; ChoosePlan(); if (Plan == AdmiralPlan.Charge) { _orders.Clear(); Charging(v); return; } }
        bool together = KeepsTogether && LieStill;
        if (together && !_anew) Anew();
        if (_stage != Stage.Fight && Contact()) { if (together) Onward(); _stage = Stage.Fight; if (_foughtAt < 0) _foughtAt = v.Tick; Loud(); }
        else if (_stage == Stage.Approach && Plan != AdmiralPlan.Press && (Prey || Goal == null && !(KeepsTogether && LieStill) && Strong() && _p.Seen.Exists(f => !f.Class.Small))) Change(AdmiralPlan.Press); // one scout in sight makes nobody the stronger one
        else if (_stage == Stage.Fight && v.Tick - _seenAt > LostTicks) { _stage = Stage.Search; _quietSince = v.Tick; _sentTo.Clear(); _square.Clear(); } // where it was sent before the fight counts no more: else a ship that the fight has sent elsewhere stands there for the rest of the battle (T453)
        if (Plan == AdmiralPlan.Raid) return;
        Seek();
        if (_stage == Stage.Approach) Approach();
        else if (_stage == Stage.Search) Search();
        else if (Beginner) OneByOne();
        else Told();
        Hunt();
        Shelter();
        Slip();
        Cover();
        Stand();
        Fields();
        HoldBack();
        Listen();
    }

    private int _foughtAt = -1;                   // when the first shots were near
    /// <summary>Nobody is sent to a place any more, everybody attacks. rule: m7-space-battle §30.6</summary>
    private bool Dry => _hurtAt >= 0 && _p.Tick - _hurtAt > DryTicks || _foughtAt >= 0 && _p.Tick - _foughtAt > DanceTicks;

    /// <summary>Whether its ships still get anything done, and when it is time to go home. rule: m7-space-battle §30.6</summary>
    private void Hurts()
    {
        foreach (var f in _p.Foes)
        {
            if (_hulls.TryGetValue(f.Id, out long was) && f.Hull < was) _hurtAt = _p.Tick;
            _hulls[f.Id] = f.Hull;
        }
        // it counts from a while after the first contact, else a fleet that never gets a shot through dances for the rest of the battle
        if (_hurtAt < 0 && _stage == Stage.Fight) _hurtAt = _p.Tick + NeverHurtTicks;
        if (_p.View.Trapped == null && !Stays && (LosesAlone() || Drawn() || NoEnd())) _enough = true; // a field lets nobody go: they fight on
        if (_hurtAt < 0 || _p.Tick - _hurtAt <= EnoughTicks) return;
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull));
        if (own * 100 < foes * WeakPercent && !Takes && !Stays) _enough = true;
        else _hurtAt = _p.Tick - DryTicks;
    }

    /// <summary>
    /// The last ship of its side has fought alone for longer than anybody dances, against one enemy or against several, and it has less left than they have: it goes home. Two worn ships pass each other again and again and strike a
    /// few times each round; one such duel went on for ten minutes, until the time was over, and a Hauler without a shield flew round a Warrant and a Writ for six (T306). So does its last big ship, small ones beside it or not: those hurt
    /// no big one (§12.13), and a Hauler with two Wasps flew round a Warrant with a Writ until the time was over. A fleet that never had more than one big ship is no rest of one. rule: m7-space-battle §30.6 (orders 217, 219, T788)
    /// </summary>
    private bool LosesAlone()
    {
        _mostBig = Math.Max(_mostBig, _p.Big.Count);
        if (_p.Own.Count != 1 && !LastBig || _p.Foes.Count == 0 || _stage != Stage.Fight || Cause != null) { _aloneAt = -1; return false; }
        if (_aloneAt < 0) _aloneAt = _p.Tick;
        return _p.Tick - _aloneAt > DanceTicks && _p.Own.Sum(s => Left(s.Class, s.Hull)) * 100 < _p.Foes.Sum(f => Left(f.Class, f.Hull)) * WeakPercent;
    }
    /// <summary>One big ship is left of several, whatever small ones it still has.</summary>
    private bool LastBig => _mostBig > 1 && _p.Big.Count == 1;
    private int _aloneAt = -1, _mostBig;          // since when it is the last one of its side, or the last big one; and the most big ones it ever had

    /// <summary>
    /// Two of its ships are left against two at the most, for longer than anybody dances, it is not clearly the stronger side and does not win in time either: it breaks off and goes home. A Warrant and a Writ flew round a Grudge and a
    /// Hauler for eleven minutes, until the time was over (T306); one Warrant takes a tenth of such a hull in two minutes. Whoever stays looks again after as long. A fight that began so small is no rest of one, and the last one alone has
    /// its own rule above. One big ship of several against two at the most, small ones beside them or not, is such a rest as well: a Warrant without engines and a Writ against a Grudge without engines, a Hauler and a Wasp, until the time was over.
    /// rule: m7-space-battle §30.6 (order 219, T783, T788)
    /// </summary>
    private bool Drawn()
    {
        _most = Math.Max(_most, _p.Own.Count);
        if (_most <= FewShips || !(_p.Own.Count == FewShips && _p.Foes.Count <= FewShips || LastBig && _p.Foes.Count(f => !f.Class.Small) <= FewShips) || _p.Foes.Count == 0 || _stage != Stage.Fight || Cause != null) { _fewAt = -1; return false; }
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull));
        if (_fewAt < 0) (_fewAt, _fewOwn, _fewFoes) = (_p.Tick, own, foes);
        if (_p.Tick - _fewAt <= DanceTicks) return false;
        if (own * 100 < foes * StrongPercent && !WinsInTime(own, foes)) return true;
        (_fewAt, _fewOwn, _fewFoes) = (_p.Tick, own, foes);
        return false;
    }

    /// <summary>They have lost a bigger share than it has since it looked last, and at `Faster` times that pace nothing is left of them before the time is over: whoever is hurt shoots less, so the end goes faster than the middle.</summary>
    private bool WinsInTime(long own, long foes)
    {
        long hit = _fewFoes - foes, lost = _fewOwn - own;
        return hit > 0 && hit * _fewOwn > lost * _fewFoes && foes * (_p.Tick - _fewAt) <= hit * Faster * (_p.View.Data.Params.TickCap - _p.Tick);
    }
    private const int FewShips = 2, Faster = 2;   // so few are left of each side. DEFAULT
    private int _fewAt = -1, _most;               // since when, or when it looked last; and the most ships it ever had
    private long _fewOwn, _fewFoes;               // what both sides had left then

    /// <summary>
    /// No end in sight: the fight is ten minutes old, and at `Faster` times the pace of the last four neither side would be gone before the time is over. Then it breaks off, also as the stronger one: a Rake, a Hauler and three Wasps did not
    /// get through the shield of one Warrant for eight minutes, and a Grudge and two Wasps took a hundredth a minute off a Decree that lay still, until the time was over (T306 with the hulls as they are drawn). Whoever stays looks again
    /// after four minutes, and once more when it is just early enough to get home before the time is over, then at the pace as it is: a Warrant chased a hurt Grudge from the tenth minute on, set out for home in the nineteenth and was still on its way at the end. Whoever fights about something stays, as above. rule: m7-space-battle §30.6 (order 217, T746)
    /// </summary>
    private bool NoEnd()
    {
        if (_stage != Stage.Fight || Cause != null || _p.Foes.Count == 0 || _foughtAt < 0 || _p.Tick < Math.Min(_foughtAt + LongTicks - DanceTicks, _p.View.Data.Params.TickCap - HomeTicks - DanceTicks)) return false;
        long own = _p.Own.Sum(s => Left(s.Class, s.Hull)), foes = _p.Foes.Sum(f => Left(f.Class, f.Hull)), since = _p.Tick - _longAt;
        long cap = _p.View.Data.Params.TickCap; bool last = _p.Tick >= cap - HomeTicks && _longAt >= 0 && _longAt < cap - HomeTicks && since >= PaceTicks; // the last look from which it still gets home
        SlowOnesFirst(foes, since);
        if (_longAt >= 0 && since <= DanceTicks && !last) return false;
        bool Ends(long was, long now) => now * since <= (was - now) * (last ? 1 : Faster) * (cap - _p.Tick);
        bool ends = _longAt < 0 || Ends(_longOwn, own) || Ends(_longFoes, foes);
        (_longAt, _longOwn, _longFoes) = (_p.Tick, own, foes);
        return !ends;
    }

    /// <summary>One with broken engines needs longer than <see cref="HomeTicks"/>, a Decree with three hits on them five to six minutes. When at the pace as it is they are not gone in time, it sets out by itself, as long before the time is over as it needs to the edge and through its
    /// count there and three tenths more, and the nearest friend covers it; the others fight on until their own last look. One that would need longer than <see cref="SlowestTicks"/> goes at once from there on. rule: m7-space-battle §30.6 (No end in sight)</summary>
    private void SlowOnesFirst(long foes, long since)
    {
        long left = _p.View.Data.Params.TickCap - _p.Tick;
        if (_longAt < 0 || since < PaceTicks || left > SlowestTicks || foes * since <= (_longFoes - foes) * left) return;
        foreach (var s in _p.Own.ToList())
        {
            if (s.Systems[(int)SpaceSystem.Engines] == 0 || s.Order?.Kind == SpaceOrderKind.Retreat || s.CannotLeave != null || Bound(s)) continue;
            long needs = WayOut.Takes(_p.View, s.Id) * 13L;
            if (needs > HomeTicks && left <= needs) { Away(s); Cover(s); }
        }
    }

    private const int LongTicks = 6000;           // a battle in the middle is over after eight minutes. DEFAULT
    private const int HomeTicks = 2400;           // whoever sets out later is still on its way when the time is over, also with whole engines. DEFAULT
    private const int SlowestTicks = 4800;        // DEFAULT
    private const int PaceTicks = 600;            // a pace is taken over a minute at least. DEFAULT
    private int _longAt = -1;                     // when it looked last whether an end is in sight
    private long _longOwn, _longFoes;             // and what both sides had left then

    /// <summary>They can hurt nobody: there is nothing to wait for, and whoever waits lets them go. rule: m7-space-battle §30.3</summary>
    private bool Prey => _p.View.Helpless == 1 - _side;

    /// <summary>An enemy that counts is nearly in reach, or one that can hurt nobody is in sight, or one of its own is under fire.</summary>
    private bool Contact()
    {
        if (Prey && _p.Seen.Count > 0) return true;
        if (Goal == null && !(KeepsTogether && LieStill) && Strong() && _p.Seen.Exists(f => !f.Class.Small)) return true; // the stronger side waits for nothing: straight in, together. rule: m7-space-battle §30.4 (board order 130)
        if (_stage == Stage.Approach && Springs() is { } now) return now;
        bool onlySmall = _p.Seen.All(f => f.Class.Small);
        if (onlySmall && KeepsTogether) return false;
        foreach (var f in _p.Seen)
        {
            if (f.Class.Small && !onlySmall) continue;
            foreach (var s in _p.Own)
                if (Picture.Far(s.Motion, f.M) < Math.Max(s.Class.LongReachMm, f.Class.LongReachMm) + ContactSpareMm) return true;
        }
        return false;
    }

    /// <summary>In a fight nobody is without an order: whoever has none goes for the enemy that is nearest.</summary>
    private void Told()
    {
        foreach (var s in _p.Own)
            if (s.Order == null || s.Order.Kind == SpaceOrderKind.Stop)
                if (Nearest(s) is { Seen: true } f) Give(SpaceOrder.Attack(s.Id, f.Id));
    }

    private Known? Nearest(ShipView s)
    {
        Known? best = null; long near = long.MaxValue;
        foreach (var f in _p.Seen)
        {
            if (f.Class.Small && !s.Class.Small && _p.Seen.Exists(x => !x.Class.Small)) continue;
            long d = Picture.Far(s.Motion, f.M);
            if (d < near) (best, near) = (f, d);
        }
        return best;
    }

    private void Give(SpaceOrder o)
    {
        if (_p.View.Ship(o.Ship) is { Docked: true }) return; // it lies in its dock, nobody sends it anywhere. rule: m7-space-battle §31.8
        if (_p.Mine(o.Ship) is { } s)
        {
            if (s.Order?.Kind == SpaceOrderKind.Retreat && o.Kind is (SpaceOrderKind.Move or SpaceOrderKind.Attack or SpaceOrderKind.Escort)) return; // whoever goes home goes home: only Stop calls it back
            o = WithBeam(s, o);
        }
        _orders.RemoveAll(x => x.Ship == o.Ship && x.Kind is (SpaceOrderKind.Move or SpaceOrderKind.Attack or SpaceOrderKind.Escort or SpaceOrderKind.Stop)); // one errand at a time: the last one counts
        _orders.Add(o); _toldAt[o.Ship] = _p.Tick;
    }

    private void Away(ShipView s)
    {
        if (Picture.Drifts(s) || s.CannotLeave != null && s.Order?.Kind == SpaceOrderKind.Move) return;
        Give(SimpleEnemy.Away(_p.View, s));
    }

    private void Take(AdmiralPlan plan)
    {
        if (_story.Count > 0 && Plan == plan) return;
        Plan = plan;
        _story.Add($"{_p.Tick / 10} {plan}");
    }
}
