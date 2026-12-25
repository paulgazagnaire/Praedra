using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// Keeps a big battle smooth. When the pictures come too slowly for two seconds, the space picture (not the words, not the panels) is drawn at 85% of its size, then at 75%; when there has been room for a while it goes back up. Each time it has to come
/// down again soon after, it waits twice as long before it tries once more, so it never swings to and fro.
/// </summary>
public partial class SpaceScene
{
    const double TooSlow = 14, Watch = 2, Rest = 12; static readonly float[] Sizes = [1, 0.85f, 0.75f];
    int _size, _pictures; double _since = -1, _calm, _wait = Rest, _wentUp = -1e9; static readonly bool Asked = Array.IndexOf(OS.GetCmdlineUserArgs(), "--space-pace") >= 0; float _full = 1; bool? _keeps;

    /// <summary>Once for every picture of the running game (films, stills and checks draw as well as they can, however long it takes).</summary>
    public void KeepPace()
    {
        _keeps ??= RenderingServer.GetVideoAdapterType() != RenderingDevice.DeviceType.Cpu || Asked; if (_keeps == false) return; // a cloud machine without a graphics chip is always slow; --space-pace: there too, to look at it
        double now = Time.GetTicksUsec() / 1e6; if (_since < 0 || now - _since > Watch * 2 || !Asked && !GetWindow().HasFocus()) { _since = now; _pictures = 0; _calm = 0; return; } // just begun, or the window was away
        _pictures++; if (now - _since < Watch) return;
        float hertz = DisplayServer.ScreenGetRefreshRate(); double beat = hertz > 20 ? 1000 / hertz : 1000 / 60.0, each = (now - _since) * 1000 / _pictures; _since = now; _pictures = 0;
        if (each > Math.Max(TooSlow, beat * 1.10)) { _calm = 0; if (_size < Sizes.Length - 1) { if (now - _wentUp < 10) _wait = Math.Min(_wait * 2, 240); To(_size + 1); } }
        else if (_size > 0 && (_calm += Watch) >= _wait) { _calm = 0; _wentUp = now; To(_size - 1); }

        void To(int to) { if (_size == 0) _full = Parts.Sharp; _size = to; Parts = Parts with { Sharp = _full * Sizes[to] }; GetViewport().Scaling3DScale = Parts.Sharp; GD.Print($"battle picture at {Sizes[to]:0%} of its size, {each:0.0} ms a picture before"); }
    }
}
