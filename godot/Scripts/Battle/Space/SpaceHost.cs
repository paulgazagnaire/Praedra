using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Fights a battle beside the picture, ten steps a second, on a thread of its own, so that no picture ever waits for it (sheet m7-space-battle §17.3: orders and previews are worked out on the thread that steps).
/// The screen hands over orders and questions and takes finished answers; it never touches the battle itself, and what it gets is only what its side knows.
/// </summary>
public sealed class SpaceHost : IDisposable
{
    /// <summary>One tick: what the side knows after it and what happened in it. At: when it was ready, on the clock that stands still with the battle (<see cref="Ran"/>).</summary>
    public sealed record Tock(SpaceView View, IReadOnlyList<SpaceEvent> Events, double At) { /* not one more tick: the battle begins from here instead */ public bool Anew { get; init; } }
    /// <summary>What an order would do, or does: the way, who can shoot at whom from its end, what the ship sees there. Plan null: none is known yet, and Why says it when the ship cannot take the order at all. Searching: a way, or a better one, may still come.</summary>
    public sealed record Way(SpaceOrder Order, Plan Plan, IReadOnlyList<FireLine> Lines, IReadOnlyList<(long X, long Y)> Sight, int Tick) { public bool Searching { get; init; } /* the tick in which its target comes within reach of its guns; -1: not known, or it waits for a shield */ public int InRangeAt { get; init; } = -1; /* the seen enemy whose guns would hurt it where the ships of its formation come together; -1: nobody */ public int FormsUnder { get; init; } = -1; /* it is after a ship that is faster */ public bool TooSlow { get; init; } /* it will wait out of reach until the shield of the one it attacks is down */ public bool Waits { get; init; } public string Why { get; init; } /* holding a ship, a field, how far it shows itself, and what would hold its count at the edge: what these orders would do */ public HoldPreview Holds { get; init; } public FieldPreview Field { get; init; } public Showing Showing { get; init; } public JumpHold Held { get; init; } /* waypoints the way does not reach yet; of a retreat the place at the edge is one of them */ public int Ahead { get; init; } /* a retreat: the tick in which the ship would be gone, -1 not known yet */ public int LeavesAt { get; init; } = -1; }
    /// <summary>The newest question with its answers, one for each order asked about. Now: who can shoot at whom from where these ships are this moment.</summary>
    public sealed record Answer(int Ask, Way[] Ways, (int Ship, IReadOnlyList<FireLine> Lines)[] Now) { /* what an attack of the squadrons asked about would do there */ public (int On, IReadOnlyList<StrikeView> List)? Strikes { get; init; } /* the ways are worth showing in the place of those before: not one that is flown only until a better one is there. The screen keeps the last ripe ones meanwhile (order 171) */ public bool Ripe { get; init; } }

    SpaceBattle _b; Praedra.Core.SpaceBattle.SpaceScene _next; readonly int _side; readonly int? _sees; readonly ISpaceCommander _foe; readonly Thread _thread; readonly object _wake = new(); readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    readonly ConcurrentQueue<Tock> _tocks = new(); readonly ConcurrentQueue<SpaceOrder> _orders = new(); readonly ConcurrentQueue<Way> _taken = new();
    (int N, SpaceOrder[] Orders, int[] Now, int[] Wing, int On)? _ask; Answer _answer; bool _stop, _paused = true; double _due; float _speed = 1;
    /// <summary>What went wrong on the battle's thread; the screen has to say so.</summary>
    public Exception Broken => Rerun?.Broken ?? Volatile.Read(ref _broken); Exception _broken;
    /// <summary>Not fought here but shown again out of its record: every tick comes from there. rule: 69-the-big-night board, order 133</summary>
    public SpaceRerun Rerun { get; init; }
    const int Sweep = 5; // ticks: used memory is cleared away in small pieces twice a second (1 to 3 ms each). Left to itself the computer does it every 8 seconds, and every picture waits up to a tenth of a second for it
    /// <summary>A computer that leads the player's ships too, for the checks: null as long as the player leads them.</summary>
    public ISpaceCommander Mine { get => Volatile.Read(ref _mine); set => Volatile.Write(ref _mine, value); } ISpaceCommander _mine;
    public SpaceView First { get; }
    /// <summary>He is hunted, and nothing he has can hurt anybody: he can only run. rule: m7-pursuit §C7</summary>
    public bool OnlyFlees { get; }
    /// <summary>Known when the battle has ended: what the player's side paid most for, and what brought it most; null: nothing that stands out.</summary>
    public SpaceStory Mistake { get; private set; } public SpaceStory GoodMove { get; private set; }
    /// <summary>The longest step and the longest answer so far (milliseconds).</summary>
    public double LongestStep { get; private set; } public double LongestAnswer { get; private set; }
    /// <summary>The longest time a picture has ever waited here for the battle's thread (milliseconds): it only hands over a few words at a time.</summary>
    public double LongestWait { get; private set; }

    /// <summary>The file this battle is written down in: once a minute, at its end and when somebody leaves it. Null: it is not. A battle nobody has started leaves none.</summary>
    public string Keeps { get; init; }
    const int Often = 100; // ticks from one writing down to the next: no more than ten seconds are lost with a game that ends by itself
    /// <summary>The battle is a chase: the record holds the one before it as well. rule: m7-pursuit §C6</summary>
    public SpaceChase Chase { get; init; }
    /// <summary>For the checks, which have no thread: from the next tick on the engines of that ship are dead.</summary>
    public void Lame(int ship) { if (_thread == null) _b.SetEngineHits(ship, Praedra.Core.SpaceBattle.Flight.EnginesOut); }
    /// <summary>For the checks, which have no thread: the battle so far into this file.</summary>
    public void Keep(string file) => SpaceRecords.Write(_b, Chase, file);
    void Keep() { if (Keeps != null && _b.Tick > 0) SpaceRecords.Write(_b, Chase, Keeps); }
    /// <summary>The battle itself, once it is over: nobody steps it any more, so the account of it may be read here. Null before.</summary>
    public SpaceBattle Ended => Rerun != null ? Rerun.Fought : _b.Result != null ? _b : null;

    /// <summary>all: the picture shows what both sides know, for somebody who only watches. byHand: no thread; whoever films calls <see cref="Work"/> himself, so that a film is the same every time.</summary>
    /// <remarks>past: the battle has begun already. It fights it again up to where it was left and calls back after every tick; all of them come to the screen first. battle is then the same one before its first tick.</remarks>
    public SpaceHost(SpaceBattle battle, int side, ISpaceCommander foe, bool byHand = false, bool all = false, Func<Action<SpaceBattle>, SpaceBattle> past = null)
    {
        _b = battle; _side = side; _sees = all ? null : side; _foe = foe; First = battle.View(_sees); OnlyFlees = battle.OnlyFlees(side); battle.DrainEvents(_sees); if (past != null) _b = past(b => _tocks.Enqueue(new Tock(b.View(_sees), b.DrainEvents(_sees), 0)));
        if (!byHand) { _thread = new Thread(Run) { IsBackground = true, Name = "space battle" }; _thread.Start(); }
    }

    public bool Paused { get => Volatile.Read(ref _paused); set => Hand(() => { if (_paused == value) return; double now = Seconds; if (value) { _ran += now - _since; _left = Math.Clamp(_due - now, 0, 0.1 / _speed); } else { _since = now; _due = now + _left; } _paused = value; Monitor.Pulse(_wake); }); } // after a pause the next tick comes as much later as it was away when the battle was stopped
    double _ran, _since, _left;
    /// <summary>Seconds of the player in which the battle was not stopped.</summary>
    public double Ran { get { lock (_wake) return _paused ? _ran : _ran + Seconds - _since; } }
    /// <summary>Everything the screen hands over goes through here, and is timed.</summary>
    void Hand(Action what) { double from = Seconds; lock (_wake) { LongestWait = Math.Max(LongestWait, (Seconds - from) * 1000); what(); } }
    /// <summary>Battle seconds in a second of the player.</summary>
    public float Speed { get => _speed; set => Hand(() => _speed = value); }
    public double Seconds => _clock.Elapsed.TotalSeconds;

    /// <summary>Gives an order. It counts from the next tick; its way is worked out at once (<see cref="Taken"/>).</summary>
    public void Give(SpaceOrder order) { _orders.Enqueue(order); Wake(); }
    /// <summary>Asks what these orders would do. Only the newest question is answered.</summary>
    public void Ask(int n, SpaceOrder[] orders, int[] now, int[] wing = null, int on = -1) => Hand(() => { _ask = (n, orders, now, wing ?? [], on); Monitor.Pulse(_wake); });
    /// <summary>Before the first tick: the battle begins from this scene instead, the same but for where the player has put his ships. rule: m7-space-battle §26.3</summary>
    public void Put(Praedra.Core.SpaceBattle.SpaceScene scene) => Hand(() => { _next = scene; Monitor.Pulse(_wake); });
    void Wake() => Hand(() => Monitor.Pulse(_wake));

    public bool Next(out Tock tock) => Rerun != null ? Rerun.Next(Ran, _speed, out tock) : _tocks.TryDequeue(out tock);
    public bool Taken(out Way way) => _taken.TryDequeue(out way);
    public Answer Told => Volatile.Read(ref _answer);

    void Run()
    {
        try
        {
            while (true)
            {
                lock (_wake)
                {
                    while (!_stop && !More && _next == null && _ask == null && _orders.IsEmpty && (_paused || Seconds < _due)) { if (_paused) Monitor.Wait(_wake); else Monitor.Wait(_wake, Math.Max(1, (int)((_due - Seconds) * 1000))); }
                    if (_stop) break;
                }
                Work(!Paused && Seconds >= _due);
            }
        }
        catch (Exception e) { Volatile.Write(ref _broken, e); }
        try { Keep(); } catch (Exception e) { Godot.GD.PushWarning($"This battle could not be written down: {e.Message}"); } // nothing may end the game from here: it is not the window's thread
    }

    readonly List<(SpaceOrder Order, SpacePreview Shown, Way Told)> _waits = new(); // orders the battle takes with its next tick; in the pause their ways are looked for here
    const double Patient = 0.06; const int PatientRounds = 6; // the pointer moves on in every picture: the search for where it was goes on until its answer is ripe, but no longer than so many seconds (rounds, for whoever films), else there would never be one
    double _askedAt; int _rounds, _took = -1; // when the question was taken up, rounds since then, and how long the ways of the last ripe answer take (ticks; -1: there was none)
    int[] _wing = []; int _on = -1; int _n; SpaceOrder[] _asked = []; SpacePreview[] _shown = []; int[] _now = []; Way[] _ways = [];
    /// <summary>Somebody is still looking for a way: there is work without a tick.</summary>
    public bool More { get; private set; }

    /// <summary>One round of the battle's thread: orders in, a tick if it is due, then as much looking for ways as fits into a tick (sheet §17.3).</summary>
    public void Work(bool step)
    {
        Praedra.Core.SpaceBattle.SpaceScene next; lock (_wake) { next = _next; _next = null; } if (next != null && _b.Tick == 0)
        {
            // the orders that wait keep waiting; their ways are looked for again from the new places
            _b = SpaceBattle.Create(next, _b.Data, _b.Seed, false, true); (_asked, _shown, _ways) = ([], [], []); _home.Clear(); _homeAt.Clear(); for (int i = 0; i < _waits.Count; i++) _waits[i] = (_waits[i].Order, null, null); _tocks.Enqueue(new Tock(_b.View(_sees), [], Ran) { Anew = true }); _b.DrainEvents(_sees);
        }
        bool took = false; while (_orders.TryDequeue(out var o))
        {
            if (_b.WhyNot(o) is string why) { _taken.Enqueue(new Way(o, null, [], [], _b.Tick) { Why = why }); continue; }
            if (!Aside(o)) { int before = o.Kind == SpaceOrderKind.Attack && o.Ship >= _b.Ships.Count ? Waiting(o.Ship) : -1; for (int i = _waits.Count - 1; i >= 0; i--) if (i != before && _waits[i].Order.Ship == o.Ship && !Aside(_waits[i].Order)) _waits.RemoveAt(i); } int k = Array.FindIndex(_asked, a => Same(a, o)); _waits.Add((o, k < 0 ? Aside(o) || Before(o) is not { } near ? null : _b.Preview(o, near) : _shown[k], null)); took |= k >= 0 || Array.Exists(_asked, a => Akin(a, o)); // what the pointer was looking for goes on being looked for; the click came before its place was asked about: the same way as for the place beside it
        }
        if (took) (_asked, _shown, _ways) = ([], [], []);
        if (step && _b.Result == null)
        {
            double from = Seconds; foreach (var (o, shown, _) in _waits) _b.Submit(o with { Shown = shown }); _waits.Clear(); _b.Step(); foreach (var o in _foe.Think(_b.View(1 - _side))) _b.Submit(o); if (Mine is { } mine) foreach (var o in mine.Think(_b.View(_side))) _b.Submit(o); LongestStep = Math.Max(LongestStep, (Seconds - from) * 1000); if (_b.Tick % Sweep == 0) GC.Collect(0, GCCollectionMode.Forced, true);
            lock (_wake) { _due += 0.1 / _speed; if (_due < Seconds - 0.3) _due = Seconds; } // a computer that cannot keep up fights more slowly; it does not race afterwards
            if (_b.Result != null) (Mistake, GoodMove) = (_b.MistakeOf(_side), _b.GoodMoveOf(_side)); _tocks.Enqueue(new Tock(_b.View(_sees), _b.DrainEvents(_sees), Ran)); if (_b.Tick % Often == 0 || _b.Result != null) Keep();
        }
        else if (step) lock (_wake) _due = double.PositiveInfinity;
        double at = Seconds; bool given = _waits.Count > 0 && Given(), asked = Asked(); LookHome(); More = given || asked; LongestAnswer = Math.Max(LongestAnswer, (Seconds - at) * 1000);
    }

    /// <summary>Whoever is to be brought home and has not been sent off yet: the screen asks when each of them would be gone if it were sent off now.</summary>
    public int[] ToBringHome { get => Volatile.Read(ref _toBring); set => Volatile.Write(ref _toBring, value); }
    int[] _toBring = []; readonly Dictionary<int, (int Tick, SpacePreview Shown)> _home = new(); readonly System.Collections.Concurrent.ConcurrentDictionary<int, (int At, int Asked)> _homeAt = new(); const int HomeAgain = 10; // ticks: looked up once a second
    /// <summary>The tick in which it would be gone, by the way it would really fly, round every rock, and the tick in which that was asked; null: not looked up yet, and then the guess straight to the edge has to do. rule: m7-space-battle §17.3, §19.4</summary>
    public (int At, int Asked)? GoneAt(int ship) => _homeAt.TryGetValue(ship, out var at) ? at : null;
    /// <summary>The same way that the pointer over Retreat would show: it hits the jump to the second, where the guess straight to the edge was 7 to 29 s short in the middle of the field (the critic, order 223).</summary>
    void LookHome()
    {
        if (_b.Result != null) return; foreach (int i in ToBringHome)
        {
            bool had = _home.TryGetValue(i, out var last); if (had && _b.Tick - last.Tick < HomeAgain && last.Shown is not { Searching: true }) continue;
            var p = _b.Preview(SpaceOrder.Retreat(i), had ? last.Shown : null); _home[i] = (_b.Tick, p);
            // only a way that is found counts: while it is still looking, a makeshift one that waits for a friend said 205 s where 177 were flown (The Convoy, order 223). One that finds none for ten seconds has no number
            if (p is { Searching: false, LeavesAt: >= 0 }) _homeAt[i] = (p.LeavesAt, _b.Tick); else if (p == null || _homeAt.TryGetValue(i, out var old) && _b.Tick - old.Asked > HomeAgain * 10) _homeAt.TryRemove(i, out _);
        }
    }

    /// <summary>The ways of the orders that wait for the next tick. True: there is more to look for.</summary>
    bool Given()
    {
        var seen = _b.Preview(_waits.Select(w => w.Order).ToArray(), _waits.Select(w => w.Shown).ToArray()); bool more = false; for (int i = 0; i < seen.Count; i++)
        {
            var (o, _, told) = _waits[i]; if (seen[i] is not { } p) continue; more |= p.Searching; if (told == null || !ReferenceEquals(told.Plan, p.Plan) || told.Searching != p.Searching) _taken.Enqueue(told = Of(o, p, told)); _waits[i] = (o, p, told);
        }
        return more;
    }

    /// <summary>The newest question, and the last one again while there may be a better answer to it. The orders that wait come first: the new way keeps clear of theirs.</summary>
    bool Asked()
    {
        (int N, SpaceOrder[] Orders, int[] Now, int[] Wing, int On)? ask; bool ripe = Ripe(); lock (_wake) { ask = _ask; if (ask is { } next && !ripe && next.Orders.Length == _asked.Length && next.Orders.Zip(_asked).All(p => Akin(p.First, p.Second)) && (_thread == null ? _rounds < PatientRounds : Seconds - _askedAt < Patient)) ask = null; else _ask = null; } if (ask == null && !_ways.Any(w => w.Searching)) return false;
        if (ask is var (n, orders, now, wing, on))
        {
            // the pointer has moved: the last way for this ship goes along, so that the new one passes the rocks on the same sides. rule: m7-space-battle §7.10
            if (orders.Length != _asked.Length || !orders.Zip(_asked).All(p => Akin(p.First, p.Second))) _took = -1; (_wing, _on) = (wing, on); (_askedAt, _rounds) = (Seconds, 0); _shown = orders.Select(o => Array.FindIndex(_asked, a => Same(a, o)) is int k and >= 0 ? _shown[k] : Before(o)).ToArray(); _ways = new Way[orders.Length]; (_n, _asked, _now) = (n, orders, now);
        }
        _rounds++;
        var first = _waits.TakeWhile(w => _asked.All(a => a.Ship != w.Order.Ship)).Where(w => w.Shown != null).ToArray(); var seen = _b.Preview([.. first.Select(w => w.Order), .. _asked], [.. first.Select(w => w.Shown), .. _shown]);
        for (int i = 0; i < _asked.Length; i++) { var p = _shown[i] = seen[first.Length + i]; _ways[i] = p == null ? new Way(_asked[i], null, [], [], _b.Tick) { Why = _b.WhyNot(_asked[i]) } : Of(_asked[i], p, _ways[i]); }
        var view = _b.View(_sees); Volatile.Write(ref _answer, new Answer(_n, [.. _ways], _now.Select(i => (i, view.Ship(i) is { } s ? _b.FireLines(i, s.Motion.Xmm, s.Motion.Ymm, s.Motion.H) : (IReadOnlyList<FireLine>)[])).ToArray()) { Strikes = _wing.Length > 0 ? (_on, _b.Strike(_wing, _on)) : null, Ripe = ripe = Ripe() }); if (ripe) _took = Takes(); return _ways.Any(w => w.Searching);
    }

    /// <summary>The same ship, the same thing to do: only the place is another one.</summary>
    /// <summary>Which of the orders that wait is the last one for this squadron, -1: none. It stays when the squadron is sent at an enemy after it: the same enemy told twice means go in now, shield or not, and while the battle stands it has to hear both. rule: m7-space-battle §14.7</summary>
    int Waiting(int squadron) => _waits.FindLastIndex(w => w.Order.Ship == squadron && !Aside(w.Order));
    static bool Akin(SpaceOrder a, SpaceOrder b) => a.Ship == b.Ship && a.Kind == b.Kind && a.Target == b.Target && a.Manner == b.Manner && a.Hunts == b.Hunts && a.Leader == b.Leader && a.Points.Length == b.Points.Length;
    SpacePreview Before(SpaceOrder o) => Array.FindIndex(_asked, a => Akin(a, o)) is int k and >= 0 ? _shown[k] : null;
    int Takes() => _ways.Where(w => w?.Plan != null).Select(w => w.Plan.There - _b.Tick).DefaultIfEmpty(-1).Max();
    /// <summary>The search is over, or it has found ways that take no more than a tenth longer than the last ones that were shown. A way from corner to corner with a stop at each is there first, and it is never the last word.</summary>
    bool Ripe() => _ways.All(w => w != null && (!w.Searching || w.Plan is { } p && p.Kind != PlanKind.LastWay)) && (_took < 0 || !_ways.Any(w => w.Searching) || Takes() <= _took * 11 / 10 + 20);

    /// <summary>It sets something on the ship and leaves its order alone.</summary>
    public static bool Aside(SpaceOrder o) => o.Kind is SpaceOrderKind.Behaviour or SpaceOrderKind.Field or SpaceOrderKind.Launch or SpaceOrderKind.Recall or SpaceOrderKind.LetGo;

    Way Of(SpaceOrder o, SpacePreview p, Way before) => Laid(o, p, before) with { InRangeAt = p.InRangeAt, FormsUnder = p.FormsUnder, Holds = p.Holds, Field = p.Field, Showing = p.Showing, Held = p.JumpHeld };
    Way Laid(SpaceOrder o, SpacePreview p, Way before)
    {
        if (Aside(o)) return new Way(o, null, [], [], _b.Tick);
        if (p.Plan is not { } plan) return new Way(o, null, [], [], _b.Tick) { Searching = p.Searching, Waits = p.Waits, Ahead = o.Points.Length + (o.Kind == SpaceOrderKind.Retreat ? 1 : 0) }; if (before != null && ReferenceEquals(before.Plan, plan) && before.Tick == _b.Tick) return before with { Searching = p.Searching, Waits = p.Waits };
        var rest = plan.Rest; return new Way(o, plan, _b.FireLines(o.Ship, rest.Xmm, rest.Ymm, rest.H), _b.OutlineAt(o.Ship, rest.Xmm, rest.Ymm), _b.Tick) { Searching = p.Searching, TooSlow = p.TooSlow, Waits = p.Waits, Ahead = p.WayAhead.Length, LeavesAt = p.LeavesAt };
    }
    public static bool Same(SpaceOrder a, SpaceOrder b) => a.Ship == b.Ship && a.Kind == b.Kind && a.Target == b.Target && a.Facing == b.Facing && a.Bearing == b.Bearing && a.Manner == b.Manner && a.Switch == b.Switch && a.Behaviour == b.Behaviour && a.Contact == b.Contact && a.Pace == b.Pace && a.JoinPace == b.JoinPace && a.Leader == b.Leader && a.Turn == b.Turn && a.Hunts == b.Hunts && a.Points.SequenceEqual(b.Points);

    /// <summary>The thread ends after the piece of work it is on. If that takes longer than two seconds it goes on alone for a moment; it touches nothing but its own battle.</summary>
    /// <summary>Nobody steps it any more: the battle as it stands now, for whoever goes on with it.</summary>
    public SpaceBattle Stop() { lock (_wake) { _stop = true; Monitor.Pulse(_wake); } _thread?.Join(); return _b; }
    public void Dispose() { Rerun?.Dispose(); lock (_wake) { _stop = true; Monitor.Pulse(_wake); } _thread?.Join(2000); }
}
