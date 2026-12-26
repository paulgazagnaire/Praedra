using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// A battle that is over runs once more out of its record ("Watch it again" on the card, 69-the-big-night board, order 133, and "Watch" on the report of a battle of the campaign, 78-the-campaign-fights 2). The rules fight it again (<see cref="SpaceRecord.Again"/>, the same way a battle goes on that somebody left in the middle), on a
/// thread of its own and ahead of the picture, and the picture gets each tick when its time has come. Because it is ahead, it knows what comes next that is worth a look. Nobody orders anything here, nothing is written down, and the battle that was fought is not touched.
/// </summary>
public sealed class SpaceRerun : IDisposable
{
    /// <summary>Something worth a look: the tick in which it happens, and to which ship; With: who does it, -1 nobody.</summary>
    public readonly record struct Moment(int Tick, string What, int Ship, int With = -1);

    const int Ahead = 600, Near = 50, Apart = 80, Sweep = 5; // ticks: so far it runs ahead, with fewer than that it does not rest, a shield that falls so soon after the last moment is no moment of its own, used memory is cleared away so often (see SpaceHost)
    const int Rests = 12; // milliseconds between two ticks, so that the picture beside it has the computer
    readonly SpaceRecord _of; readonly string _design; readonly SpaceData _rules; readonly object _wake = new(); readonly ConcurrentQueue<SpaceHost.Tock> _tocks = new(); readonly List<Moment> _moments = new(); readonly List<int> _fires = new();
    Thread _thread; bool _stop, _hurries, _all; int _made, _taken, _until; double _due; Exception _broken;

    public SpaceRerun(SpaceRecord of, string design, SpaceData rules) { _of = of; _design = design; _rules = rules; }
    /// <summary>The battle before its first tick, for whoever builds the picture.</summary>
    public SpaceBattle Begin() => _of.Begin(_design, _rules, false, true);
    public void Start() { _thread = new Thread(Run) { IsBackground = true, Name = "space battle again" }; _thread.Start(); }

    public Exception Broken => Volatile.Read(ref _broken);
    /// <summary>All of it is worked out: <see cref="Next(int)"/> knows every moment there is.</summary>
    public bool All => Volatile.Read(ref _all);
    /// <summary>The last tick of the battle.</summary>
    public int Ticks => _of.Ticks;
    /// <summary>Known when <see cref="All"/>: the first tick that was not as it is written down; null: it was the same battle to the last millimetre. rule: m7-space-battle §16.12</summary>
    public int? PartsAt => _of.PartsAt;
    /// <summary>The battle that was fought again, once it is over: nobody steps it any more. Null before.</summary>
    public SpaceBattle Fought => Volatile.Read(ref _fought); SpaceBattle _fought;
    /// <summary>Somebody waits for the next moment and it is not known yet: it runs as fast as it can.</summary>
    public bool Hurries { get => Volatile.Read(ref _hurries); set { lock (_wake) { _hurries = value; Monitor.Pulse(_wake); } } }

    void Run()
    {
        try { _of.Again(_design, _rules, false, true, Stepped); Volatile.Write(ref _all, true); } catch (OperationCanceledException) { } catch (Exception e) { Volatile.Write(ref _broken, e); }
    }

    /// <summary>After every tick, on its own thread.</summary>
    void Stepped(SpaceBattle b)
    {
        var events = b.DrainEvents(null); if (b.Result != null) Volatile.Write(ref _fought, b); lock (_wake) foreach (var e in events) Look(e, b.Ships.Count); _tocks.Enqueue(new SpaceHost.Tock(b.View(null), events, 0)); Volatile.Write(ref _made, b.Tick); if (b.Tick % Sweep == 0) GC.Collect(0, GCCollectionMode.Forced, true);
        lock (_wake)
        {
            while (!_stop && !_hurries && b.Tick - _taken > Ahead) Monitor.Wait(_wake); if (!_stop && !_hurries && b.Tick - _taken > Near) Monitor.Wait(_wake, Rests);
            if (_stop) throw new OperationCanceledException();
        }
    }
    void Look(SpaceEvent e, int ships)
    {
        bool Ship(int i) => i >= 0 && i < ships; switch (e)
        {
            case TurnFired { Gun: not GunKind.Ciws } f: if (_fires.Count == 0 && Ship(f.Ship)) _moments.Add(new(f.Tick, "first shells", f.Ship, Ship(f.Target) ? f.Target : -1)); if (_fires.Count == 0 || _fires[^1] != f.Tick) _fires.Add(f.Tick); break;
            case ShieldChanged { Up: false } s when Ship(s.Ship) && (_moments.Count == 0 || s.Tick - _moments[^1].Tick >= Apart): _moments.Add(new(s.Tick, "shield down", s.Ship)); break;
            case ShipDestroyed d when Ship(d.Ship): _moments.Add(new(d.Tick, "breaks", d.Ship, Ship(d.By) ? d.By : -1)); break;
            case ShipLeft l when Ship(l.Ship): _moments.Add(new(l.Tick, "jumps", l.Ship)); break;
        }
    }

    // ---------------------------------------------------------------- the picture asks

    /// <summary>The next tick, if its time has come. ran: seconds of the player in which the battle was not stopped; speed: battle seconds in one of them.</summary>
    public bool Next(double ran, float speed, out SpaceHost.Tock tock)
    {
        tock = null; bool skips = _taken < _until; if (!skips && ran < _due || !_tocks.TryDequeue(out var t)) return false; if (_due < ran - 0.3 || skips) _due = ran; tock = t with { At = _due }; _due += 0.1 / speed; lock (_wake) { _taken = t.View.Tick; Monitor.Pulse(_wake); } return true;
    }
    /// <summary>Everything before this tick is given out at once.</summary>
    public void Skip(int until) => _until = Math.Min(until, Volatile.Read(ref _made));
    /// <summary>The first moment after this tick, as far as it is known.</summary>
    public Moment? Next(int after) { lock (_wake) { foreach (var m in _moments) if (m.Tick > after) return m; return null; } }
    /// <summary>The moments after the first of these ticks up to the second, as far as they are known.</summary>
    public Moment[] Between(int from, int to) { lock (_wake) return _moments.Where(m => m.Tick > from && m.Tick <= to).ToArray(); }
    /// <summary>So many ticks after this one the next gun of size fires, as far as it is known; nobody fires any more: until the end.</summary>
    public int Quiet(int from) { int made = Volatile.Read(ref _made); lock (_wake) { int i = _fires.BinarySearch(from); if (i < 0) i = ~i; return i < _fires.Count ? _fires[i] - from : (All ? Ticks : made) - from; } }
    /// <summary>Somebody fires a gun of size between these ticks, or nobody knows yet.</summary>
    public bool Fires(int from, int to) { if (!All && Volatile.Read(ref _made) < to) return true; lock (_wake) { int i = _fires.BinarySearch(from); if (i < 0) i = ~i; return i < _fires.Count && _fires[i] <= to; } }

    public void Dispose() { lock (_wake) { _stop = true; Monitor.PulseAll(_wake); } _thread?.Join(2000); }
}
