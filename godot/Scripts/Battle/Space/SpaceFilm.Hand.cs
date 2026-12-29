using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Somebody plays the new battle from a file (godot/space-play.sh): one line, one thing a hand does, and a picture after it. `play=lines orders=FILE` films the same battle from the same lines; with live=1 the game stands still at the end of the file
// and waits for more, and every line leaves NNN.png beside the file. The battle takes its steps between the pictures, so the same lines always give the same battle.
//   tap X Y            two-finger tap (right click) there; "shift tap X Y" adds a waypoint
//   click X Y          one-finger click
//   point X Y          only moves the pointer there and rests
//   press X Y          two fingers down and held: the way shows in a running battle; "release" lets go
//   drag X Y TO_X TO_Y one finger, from a to b;  look X Y TO_X TO_Y  the same with two fingers: go there and look that way
//   pinch FACTOR X Y   zoom, over 1 comes closer;  slide DX DY  moves the field with two fingers, so many points (Godot hands every gesture on twice, here as on a Mac);  turn D  the same with Alt
//   key NAME           Space, X, B, V, H, 1, Escape ...
//   on SECONDS         so many seconds of battle go by, Space at every stop
//   run SECONDS        time goes by (only the battle's if it is not stopped);  # anything: a remark, left alone;  end
// X and Y are points of the picture as it was written.
public partial class SpaceFilm
{
    const int Waits = 1; // what a play gives when no picture is to go by
    int _taken = -1, _line = -1; bool _shoot; string _lineIs = ""; bool _live;

    IEnumerable<int> Lines()
    {
        string file = Opt("orders", ""); _live = Opt("live", "0") == "1"; int next = 0; _at = Point(0.6f * GetWindow().Size.X, 0.7f * GetWindow().Size.Y); foreach (int i in Wait(0.5f)) yield return i; _line = 0; _lineIs = "the beginning"; _shoot = true; yield return 0;
        while (true)
        {
            string[] all = File.Exists(file) ? File.ReadAllText(file).Split('\n') : []; if (next >= all.Length - 1) { if (!_live) break; yield return Waits; continue; } // the last piece is empty, or a line that is still being written
            string line = all[next++].Trim(); if (line == "" || line[0] == '#') continue; if (line == "end") break;
            IEnumerable<int> does = null; string wrong = null; try { does = Do(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException) { wrong = e.Message; }
            if (does != null) foreach (int i in does) yield return i; _line = next; _lineIs = wrong == null ? line : $"NOT UNDERSTOOD: {line} ({wrong})"; _shoot = true; yield return 0; // the picture of this line
        }
    }

    Vector2 Point(float x, float y) => new Vector2(x, y) * (GetViewportRect().Size / GetWindow().Size);

    /// <summary>Plays on to that second of the battle, with Space whenever it stands.</summary>
    IEnumerable<int> On(float until) { float stood = 0; for (int i = 0; i < 60 * 600 && _c.Clock < until && !_c.Ended; i++) { if (!_c.Paused) stood = 0; else if ((stood += Dt) > 1) { stood = 0; Hit(Key.Space); } yield return 0; } }

    IEnumerable<int> Do(string[] w)
    {
        bool shift = w[0] == "shift"; if (shift) w = w[1..]; float N(int i) => float.Parse(w[i], CultureInfo.InvariantCulture); var a = w.Length > 2 && w[0] is not ("pinch" or "slide" or "over") ? Point(N(1), N(2)) : _at;
        IEnumerable<int> All(params IEnumerable<int>[] parts) { foreach (var p in parts) foreach (int i in p) yield return i; }
        IEnumerable<int> Then(Action act) { act(); yield return 0; }
        IEnumerable<int> Drag(MouseButton b) { var to = Point(N(3), N(4)); return All(Go(() => a, 0.5f), Wait(0.2f), Then(() => Mouse(b, true)), Go(() => to, 0.7f), Wait(0.2f), Then(() => Mouse(b, false)), Wait(0.3f)); }
        var does = w[0] switch
        {
            "tap" => All(Go(() => a, 0.5f), Wait(0.3f), Click(MouseButton.Right), Wait(0.3f)), "click" => All(Go(() => a, 0.5f), Wait(0.1f), Click(MouseButton.Left), Wait(0.3f)), "point" => All(Go(() => a, 0.5f), Wait(0.6f)),
            "here" => All(Click(MouseButton.Left), Wait(0.4f)), "there" => All(Click(MouseButton.Right), Wait(0.4f)), "over" => All(Go(() => _c.ButtonAt(string.Join(" ", w[1..])), 0.4f), Wait(0.7f)), "ship" => All(Go(() => _c.Scene.Cam.UnprojectPosition(_c.Scene.Ships[int.Parse(w[1])].Node.Position), 0.5f), Wait(0.6f)),
            "press" => All(Go(() => a, 0.5f), Then(() => Mouse(MouseButton.Right, true)), Wait(0.6f)), "release" => All(Then(() => Mouse(MouseButton.Right, false)), Wait(0.3f)), "drag" => Drag(MouseButton.Left), "look" => Drag(MouseButton.Right),
            "pinch" => All(w.Length > 3 ? Go(() => Point(N(2), N(3)), 0.3f) : [], Pinch(N(1), 0.6f), Wait(0.5f)), "slide" => All(Pan(new Vector2(N(1), N(2)) / (2 * 0.0053f * GetWindow().Size.X), 0.6f), Wait(0.4f)), "turn" => All(Pan(new Vector2(N(1), 0), 0.6f, true), Wait(0.4f)),
            "key" => All(Then(() => Hit(Enum.Parse<Key>(w[1].Length == 1 && char.IsDigit(w[1][0]) ? "Key" + w[1] : w[1], true))), Wait(0.7f)), "run" => Wait(N(1)), "on" => On(_c.Clock + N(1)), _ => throw new ArgumentException("no such thing to do")
        };
        return shift ? All(Then(() => Shift(true)), does, Then(() => Shift(false))) : does;
    }

    /// <summary>The picture of a line, beside the file with the lines: first under another name, so that whoever waits for it never reads half of it.</summary>
    void Shoot(Image im)
    {
        string dir = System.IO.Path.GetDirectoryName(Opt("orders", "")), name = System.IO.Path.Combine(dir, $"{_line:000}.png"); im.SavePng(name + ".part.png"); File.Move(name + ".part.png", name, true); GD.Print($"{_line:000}: {_lineIs}");
        File.AppendAllText(System.IO.Path.Combine(dir, "said.txt"), $"{_line:000} {_lineIs}\n");
    }
}
