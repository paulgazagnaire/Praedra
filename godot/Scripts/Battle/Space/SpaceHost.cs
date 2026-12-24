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
    public sealed record Tock(SpaceView View, IReadOnlyList<SpaceEvent> Events, double At);
    /// <summary>What an order would do, or does: the way, who can shoot at whom from its end, what the ship sees there. Plan null: the ship cannot take the order.</summary>
    public sealed record Way(SpaceOrder Order, Plan Plan, IReadOnlyList<FireLine> Lines, IReadOnlyList<(long X, long Y)> Sight, int Tick);
    /// <summary>The newest question with its answers, one for each order asked about. Now: who can shoot at whom from where these ships are this moment.</summary>
    public sealed record Answer(int Ask, Way[] Ways, (int Ship, IReadOnlyList<FireLine> Lines)[] Now);

    readonly SpaceBattle _b; readonly int _side; readonly ISpaceCommander _foe; readonly Thread _thread; readonly object _wake = new(); readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    readonly ConcurrentQueue<Tock> _tocks = new(); readonly ConcurrentQueue<SpaceOrder> _orders = new(); readonly ConcurrentQueue<Way> _taken = new();
    (int N, SpaceOrder[] Orders, int[] Now)? _ask; Answer _answer; bool _stop, _paused = true; double _due; float _speed = 1;
    /// <summary>What went wrong on the battle's thread; the screen has to say so.</summary>
    public Exception Broken { get; private set; }
    const int Sweep = 5; // ticks: used memory is cleared away in small pieces twice a second (1 to 3 ms each). Left to itself the computer does it every 8 seconds, and every picture waits up to a tenth of a second for it
    public SpaceView First { get; }
    /// <summary>The longest step and the longest answer so far (milliseconds).</summary>
    public double LongestStep { get; private set; } public double LongestAnswer { get; private set; }
    /// <summary>The longest time a picture has ever waited here for the battle's thread (milliseconds): it only hands over a few words at a time.</summary>
    public double LongestWait { get; private set; }

    /// <summary>byHand: no thread; whoever films calls <see cref="Work"/> himself, so that a film is the same every time.</summary>
    public SpaceHost(SpaceBattle battle, int side, ISpaceCommander foe, bool byHand = false)
    {
        _b = battle; _side = side; _foe = foe; First = battle.View(side); battle.DrainEvents(side);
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
    public void Ask(int n, SpaceOrder[] orders, int[] now) => Hand(() => { _ask = (n, orders, now); Monitor.Pulse(_wake); });
    void Wake() => Hand(() => Monitor.Pulse(_wake));

    public bool Next(out Tock tock) => _tocks.TryDequeue(out tock);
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
                    while (!_stop && _ask == null && _orders.IsEmpty && (_paused || Seconds < _due)) { if (_paused) Monitor.Wait(_wake); else Monitor.Wait(_wake, Math.Max(1, (int)((_due - Seconds) * 1000))); }
                    if (_stop) return;
                }
                Work(!Paused && Seconds >= _due);
            }
        }
        catch (Exception e) { Broken = e; }
    }

    /// <summary>One round of the battle's thread: orders in, a tick if it is due, then the newest question.</summary>
    public void Work(bool step)
    {
        while (_orders.TryDequeue(out var o)) { _b.Submit(o); _taken.Enqueue(Of(o)); }
        if (step && _b.Result == null)
        {
            double from = Seconds; _b.Step(); foreach (var o in _foe.Think(_b.View(1 - _side))) _b.Submit(o); LongestStep = Math.Max(LongestStep, (Seconds - from) * 1000); if (_b.Tick % Sweep == 0) GC.Collect(0, GCCollectionMode.Forced, true);
            lock (_wake) { _due += 0.1 / _speed; if (_due < Seconds - 0.3) _due = Seconds; } // a computer that cannot keep up fights more slowly; it does not race afterwards
            _tocks.Enqueue(new Tock(_b.View(_side), _b.DrainEvents(_side), Ran));
        }
        else if (step) lock (_wake) _due = double.PositiveInfinity;
        (int N, SpaceOrder[] Orders, int[] Now)? ask; lock (_wake) { ask = _ask; _ask = null; }
        if (ask is var (n, orders, now))
        {
            double from = Seconds; var view = _b.View(_side); Volatile.Write(ref _answer, new Answer(n, orders.Select(Of).ToArray(), now.Select(i => (i, view.Ship(i) is { } s ? _b.FireLines(i, s.Motion.Xmm, s.Motion.Ymm, s.Motion.H) : (IReadOnlyList<FireLine>)[])).ToArray())); LongestAnswer = Math.Max(LongestAnswer, (Seconds - from) * 1000);
        }
    }

    Way Of(SpaceOrder o)
    {
        var plan = _b.Preview(o); if (plan == null) return new Way(o, null, [], [], _b.Tick);
        var rest = plan.Rest; return new Way(o, plan, _b.FireLines(o.Ship, rest.Xmm, rest.Ymm, rest.H), _b.OutlineAt(o.Ship, rest.Xmm, rest.Ymm), _b.Tick);
    }

    public void Dispose() { lock (_wake) { _stop = true; Monitor.Pulse(_wake); } _thread?.Join(2000); }
}
