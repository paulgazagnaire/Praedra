using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Leads a side of a battle of the campaign that no player leads, and knows when it has lost: it runs with everything, at once when it came far too weak, else from the first hit on a hull on as
/// soon as it is worth too little beside the enemies it knows of. Its squadrons, or without any its fastest armed ship, go at the nearest enemy until the others are through half of what they need at
/// the edge, and leave then too: whoever hunts them sees them go, and has somebody in his way. Whoever cannot leave fights on. Who runs once never comes back. Admiral, 2026-12-26. rule: m7-campaign-battles §Who runs, m7-space-battle §30.14
/// </summary>
public sealed class Withdrawal(int side, bool atOnce, int losing, ISpaceCommander fights) : ISpaceCommander, IPlansAloud
{
    private const int ThinkTicks = 10; // rule: m7-space-battle §18
    private const int HomeSpare = 50;  // ticks a squadron has left over when it is back in time. DEFAULT
    private const int BearingTicks = 100;     // so often they take a new bearing on a field whose ship they do not see. DEFAULT
    private const long BearingMm = 6_000_000; // and so far they go for it. DEFAULT
    private bool _begun, _hit, _chosen, _over; private int _since, _bearing = -BearingTicks; private HashSet<int> _turned = new(); // looked up only

    /// <summary>It has made up its mind to go. The player is told as soon as he sees one of them.</summary>
    public bool Runs { get; private set; }
    /// <summary>The ship that covers the others, by its number; -1 = none, or the squadrons do it. rule: m7-campaign-battles §Who runs</summary>
    public int Guard { get; private set; } = -1;
    /// <summary>The enemy ship whose field holds them here and that they have turned on; -1 = none. The player is told.</summary>
    public int Jailer { get; private set; } = -1;
    /// <summary>Its squadrons cover the others.</summary>
    public bool WingsGuard { get; private set; }

    /// <summary>
    /// A battle beside the campaign: beaten it goes home, and at which share of what it knows of the enemy, that is drawn for each battle anew, the Collective sooner than the Hand. An enemy out of sight counts as it was
    /// seen last, and no ship stays behind alone to cover the others. rule: m7-space-battle §30.14 (board order 213)
    /// </summary>
    public Withdrawal(int side, ulong number, ComputerAdmiral fights) : this(side, false, 0, fights) { _own = fights; _number = number; }
    private readonly ComputerAdmiral? _own; private readonly ulong _number; private int? _share; private int _wentAt;
    private readonly SortedDictionary<int, long> _last = new(); // of each enemy: what was left of it when it was seen last

    /// <summary>Who leads until then, and when it went.</summary>
    public string Story => (fights is IPlansAloud p ? p.Story : "") + (Runs ? $", {_wentAt / 10} GoesHome" : "");

    /// <summary>It goes home when what is left of it is worth less than this share of the enemies it knows of, of 100.</summary>
    internal int Share(SpaceData data)
    {
        if (_own?.Dials(data) is not { } d) return losing;
        int most = side == 0 ? d.HandHomePercent : d.CollectiveHomePercent;
        return _share ??= most == 0 ? 0 : new GameRng(_number ^ ((ulong)side + 1) * HomeSalt).NextInt(Math.Max(1, most - d.HomeSpread), most);
    }
    private const ulong HomeSalt = 0xD1B54A32D192ED03; // a die of its own: no other draw of this battle moves

    public IReadOnlyList<SpaceOrder> Think(SpaceView v)
    {
        if (!_begun) { _begun = true; Runs = atOnce && v.Tick <= ThinkTicks; } // who takes over a battle that goes on already judges it as it is now
        bool now = v.Tick % ThinkTicks == 1; if (!Runs && now && Lost(v)) { Runs = true; _wentAt = v.Tick; }
        if (!Runs) return fights.Think(v);
        var goes = v.Ships.Where(s => s.Side == side && s.CannotLeave == null).ToList(); var orders = new List<SpaceOrder>();
        if (now && goes.Count > 0)
        {
            if (!_chosen) { _chosen = true; _since = v.Tick; Choose(v, goes); }
            var others = goes.Where(s => s.Id != Guard).ToList();
            _over |= others.All(s => s.LeavesAt >= 0 && s.LeavesAt - v.Tick <= Half(v)); 
            var turn = Turns(v, goes); _turned = turn; bool anew = v.Tick - _bearing >= BearingTicks; if (anew) _bearing = v.Tick;
            foreach (var s in goes)
            {
                if (turn.Contains(s.Id)) { if (Breaks(v, s, anew) is { } order) orders.Add(order); }
                else if (s.Id == Guard && !_over) { if (Goes(v, s) is { } order) orders.Add(order); }
                else if (s.Order?.Kind != SpaceOrderKind.Retreat) orders.Add(SimpleEnemy.Away(v, s));
            }
            if (WingsGuard) foreach (var f in v.Fighters.Where(f => f.Side == side)) if (Flies(v, f, goes, turn.Count > 0) is { } order) orders.Add(order);
        }
        orders.AddRange(fights.Think(v).Where(o => goes.All(s => s.Id != o.Ship) && !(WingsGuard && v.Fighters.Any(f => f.Id == o.Ship && goes.Any(s => s.Id == f.Carrier)))));
        return orders;
    }

    /// <summary>Half of what a ship at the edge needs until it is gone, from when they began to run: its drive charges, and then it counts.</summary>
    private int Half(SpaceView v) => (v.Data.Params.JumpTicks + Math.Max(0, v.Scene.HotUntil(side, v.Data.Params) - _since)) / 2;

    /// <summary>A hull has been hit, and what is left of this side is worth too little beside what it knows of the other.</summary>
    private bool Lost(SpaceView v)
    {
        _hit |= v.Ships.Any(s => s.Hull < (s.Side == side && v.Scene.Ships[s.Id].HullMilli is >= 0 and var began ? began : s.Class.HullMilli));
        long own = v.Ships.Where(s => s.Side == side).Sum(Worth) + v.Reserve.Sum(i => v.Data[v.Scene.Ships[i].Class].Worth * 100L), theirs = v.Ships.Where(s => s.Side != side).Sum(Worth) + v.Marks.Sum(m => _last.GetValueOrDefault(m.Id, m.Class.Worth * 100L));
        if (_own != null) { foreach (var s in v.Ships) if (s.Side != side) _last[s.Id] = Worth(s); if (!Bled(v)) return false; }
        return _hit && own * 100 < theirs * Share(v.Data);
        static long Worth(ShipView s) => s.Class.Worth * 100L * s.Hull / s.Class.HullMilli;
    }

    /// <summary>
    /// It has lost a big ship, or any ship when it brought no big one: before that it does not go home, or the player would have won a battle in which nothing was destroyed. A ship that left by itself is not lost.
    /// rule: m7-space-battle §30.14
    /// </summary>
    private bool Bled(SpaceView v)
    {
        if (_bled) return true;
        bool anyBig = v.Scene.Ships.Select((s, i) => (s, i)).Any(x => SideOf(x.i) == side && !v.Data[x.s.Class].Small);
        foreach (var (id, at) in _mine) if (v.Ship(id) == null && !v.Reserve.Contains(id) && (at < 0 || at > v.Tick + ThinkTicks)) _bled |= !anyBig || !v.Data[v.Scene.Ships[id].Class].Small;
        _mine.Clear(); foreach (var s in v.Ships) if (s.Side == side) _mine[s.Id] = s.LeavesAt;
        return _bled;
        int SideOf(int i) => v.Data[v.Scene.Ships[i].Class].Side;
    }
    private bool _bled; private readonly SortedDictionary<int, int> _mine = new(); // its own ships a second ago, and when each would be gone

    private void Choose(SpaceView v, List<ShipView> goes)
    {
        WingsGuard = v.Fighters.Any(f => f.Side == side && goes.Any(s => s.Id == f.Carrier));
        // without them the fastest ship with guns that hurt a shield, the cheaper one of two; it covers somebody or it goes too. One that is on its way home already does not turn round for it
        // in a battle beside the campaign nobody stays behind alone: it sets out only when the others are nearly gone, and the player has one more little ship to hunt. rule: m7-space-battle §30.14
        if (_own == null && !WingsGuard && goes.Count > 1 && goes.Where(Armed).OrderByDescending(s => Flight.TopSpeed(s.Class, s.Systems[(int)SpaceSystem.Engines])).ThenBy(s => s.Class.Worth).ThenBy(s => s.Id).FirstOrDefault() is { } first && first.Order?.Kind != SpaceOrderKind.Retreat) Guard = first.Id;
    }

    /// <summary>
    /// Those who turn round because a field holds the whole side: everybody with guns that hurt a shield. Whoever waits at the edge under a field is shot there one by one, and only its end lets them go. They stay at that
    /// ship until it is gone or its generator is broken, even when it switches the field off meanwhile. rule: m7-campaign-battles §Who runs
    /// </summary>
    private HashSet<int> Turns(SpaceView v, List<ShipView> goes) // looked up only
    {
        if (v.Trapped is { Ship: >= 0 } t) Jailer = t.Ship;
        else if (Jailer >= 0 && v.Trapped == null && (v.Ship(Jailer) is not { } j || j.Systems[(int)SpaceSystem.HoldBeam] >= SpaceDamage.Broken)) Jailer = -1;
        // the field went off while they were on their way to it: they go to the end of that way, for it comes back as soon as one of them leaves. But a ship that is gone switches nothing on again
        bool over = v.Trapped == null && v.KnownGone.Any(i => v.Data[v.Scene.Ships[i].Class].HasField);
        return goes.Where(s => Armed(s) && (Jailer >= 0 || v.Trapped != null || !over && _turned.Contains(s.Id) && s.Order?.Kind == SpaceOrderKind.Move)).Select(s => s.Id).ToHashSet();
    }

    /// <summary>One of them: at the ship that holds them, or where the field comes from as long as they do not see it.</summary>
    private SpaceOrder? Breaks(SpaceView v, ShipView s, bool anew)
    {
        if (v.Ship(Jailer) != null) return s.Order is { Kind: SpaceOrderKind.Attack } on && on.Target == Jailer ? null : SpaceOrder.Attack(s.Id, Jailer);
        if (v.Trapped is not { } t || s.Order?.Kind == SpaceOrderKind.Move && !anew) return null;
        int way = t.Eighth * (SpaceMath.Turn / 8); long x = t.X + SpaceMath.Scale(BearingMm, SpaceMath.Sin(way)), y = t.Y + SpaceMath.Scale(BearingMm, SpaceMath.Cos(way)), far = SpaceMath.Length(x, y), most = v.Scene.RadiusMm * 9 / 10;
        return SpaceOrder.Move(s.Id, far <= most ? (x, y) : (x * most / far, y * most / far));
    }

    private static bool Armed(ShipView s) => s.Class.LongReachMm > 0 && s.Guns.Any(g => g.ShellsLeft > 0);

    private ShipView? Nearest(SpaceView v, Motion from) => v.Ships.Where(e => e.Side != side).OrderBy(e => Far(from, e.Motion)).ThenBy(e => e.Id).FirstOrDefault();

    /// <summary>The guard at the nearest enemy: at one it sees, else to where the nearest was last.</summary>
    private SpaceOrder? Goes(SpaceView v, ShipView s)
    {
        if (s.Order is { Kind: SpaceOrderKind.Attack } on && v.Ships.Any(e => e.Id == on.Target)) return null;
        if (Nearest(v, s.Motion) is { } e) return SpaceOrder.Attack(s.Id, e.Id);
        return s.Order?.Kind == SpaceOrderKind.Move ? null : ToMark(v, s.Id, s.Motion);
    }

    /// <summary>To where the nearest enemy was last. Nobody knows of any, and the drives have to charge first: out to the middle of the field, for they will come.</summary>
    private static SpaceOrder? ToMark(SpaceView v, int id, Motion from) => v.Marks.OrderBy(m => Far(from, m.Motion)).ThenBy(m => m.Id).FirstOrDefault() is { } m ? SpaceOrder.Move(id, (m.Motion.Xmm, m.Motion.Ymm)) : v.Scene.Charges ? SpaceOrder.Move(id, (0, 0)) : null;

    /// <summary>A squadron at the nearest enemy, straight in, and home in time: when its ship jumps it has to be aboard.</summary>
    private SpaceOrder? Flies(SpaceView v, FighterView f, List<ShipView> goes, bool turn)
    {
        if (goes.Find(s => s.Id == f.Carrier) is not { } home) return null;
        long way = f.Motion is { } m ? Far(m, home.Motion) * 1000 / f.Class.TopSpeed : 0;
        if (!turn && (_over || home.LeavesAt >= 0 && home.LeavesAt - v.Tick <= Math.Max(Half(v), way + HomeSpare))) return f.Motion == null || f.Order?.Kind == SpaceOrderKind.Recall ? null : SpaceOrder.Recall(f.Id);
        if ((turn ? v.Ship(Jailer) : null) is not { } e && (e = Nearest(v, f.Motion ?? home.Motion)) == null) return f.Order?.Kind == SpaceOrderKind.Move ? null : ToMark(v, f.Id, f.Motion ?? home.Motion);
        return f.Order is { Kind: SpaceOrderKind.Attack } on && v.Ships.Any(x => x.Id == on.Target) ? f.Waits && !f.GoesIn ? SpaceOrder.Attack(f.Id, on.Target) : null : SpaceOrder.Attack(f.Id, e.Id);
    }

    private static long Far(in Motion a, in Motion b) => SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm);
}
