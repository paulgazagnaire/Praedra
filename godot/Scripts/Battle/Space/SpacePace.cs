using System;
using System.Collections.Generic;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Decides when a battle has to be drawn a step simpler to stay smooth (order 151), and when there is room again. It knows nothing but how long the pictures take. Two seconds of them, without the slowest tenth (one hiccup is no slow
/// battle): over 14 ms, one step down; twenty seconds under 9 ms, one step up, twice in a battle at most, so that it never swings to and fro. A screen that shows a picture only every 16.7 ms cannot say how fast it could be: there the
/// marks are its own beat and a tenth.
/// </summary>
public sealed class SpacePace
{
    public const double Slow = 14, Room = 9, Watch = 2, Calm = 20, Eases = 0.5; public const int Climbs = 2;
    readonly List<double> _took = new(); double _from = -1, _last, _calm, _climbed = -1e9, _wait = Calm; int _climbs;

    /// <summary>How many steps there are in this place, and on which one it stands: 0 draws everything.</summary>
    public int Steps { get; init; } = 5; public int Step { get; private set; }
    /// <summary>How long a picture took in the last two seconds, in ms.</summary>
    public double Took { get; private set; }

    /// <summary>The window was away, or the battle has just begun: what was seen until now does not count.</summary>
    public void Away() => _from = -1;
    /// <summary>One picture more. now: seconds; beat: ms from one picture of the screen to the next. True: it stands on another step now.</summary>
    public bool Picture(double now, double beat)
    {
        if (_from < 0 || now - _last > 1) { _from = _last = now; _took.Clear(); _calm = 0; return false; } // a picture of more than a second is something else: a window that was dragged, a computer that slept
        double each = (now - _last) * 1000; _last = now; if (now < _from) return false; _took.Add(each); if (now - _from < Watch) return false;
        _took.Sort(); int n = _took.Count - _took.Count / 10; double sum = 0; for (int i = 0; i < n; i++) sum += _took[i]; Took = sum / n; _took.Clear(); _from = now;
        if (Took > Math.Max(Slow, beat * 1.10)) { _calm = 0; if (Step >= Steps) return false; if (now - _climbed < 10) _wait *= 2; Step++; _from = now + Eases; return true; } // it had just climbed: not again so soon
        if (Took > Math.Max(Room, beat * 1.10) || Step == 0 || _climbs >= Climbs) { _calm = 0; return false; }
        if ((_calm += Watch) < _wait) return false; _calm = 0; _climbs++; _climbed = now; Step--; _from = now + Eases; return true;
    }
}
