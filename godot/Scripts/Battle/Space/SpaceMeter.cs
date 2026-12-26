using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// How light a battle runs on this computer, noted while it is played (the Admiral's order 151): pictures a second, and how long the drawing chip and our own part take for one; the middle and the slowest second. The "?" page says it in one line, and one line for each battle goes into a small file
/// beside the saved battles. Nothing is ever sent anywhere.
/// </summary>
public sealed class SpaceMeter
{
    public readonly record struct Second(float Pictures, float Chip, float Own); // pictures; milliseconds for one picture, on average
    const int Least = 3, Most = 200; // whole seconds before it says anything; battles in the file
    readonly List<Second> _all = new(); double _from = -1, _chip, _own; long _drawn; int _many;
    /// <summary>All whole seconds so far.</summary>
    public IReadOnlyList<Second> All => _all;

    /// <summary>
    /// Once for every picture. now: seconds; drawn: how many pictures the engine has drawn since the start, for one that nobody saw would count as very fast; chip, own: milliseconds; counts: no while the window is in the background, where the system gives it less, and while the player reads the "?" page.
    /// The first second after each such break is not counted: something is always made ready in it.
    /// </summary>
    public void Picture(double now, long drawn, double chip, double own, bool counts)
    {
        if (!counts) { _from = -1; return; } if (_from < 0) { Begin(now + 1, -1); return; } if (now < _from) return; if (_drawn < 0) { Begin(now, drawn); return; }
        _chip += chip; _own += own; _many++; double took = now - _from; if (took < 1) return; _all.Add(new((float)((drawn - _drawn) / took), (float)(_chip / _many), (float)(_own / _many))); Begin(now, drawn);
        void Begin(double from, long at) { _from = from; _drawn = at; _chip = _own = 0; _many = 0; }
    }

    float Middle(Func<Second, float> of) { var row = _all.Select(of).Order().ToArray(); return row[row.Length / 2]; }

    /// <summary>For the "?" page; empty while there is too little to say.</summary>
    public string Words => _all.Count < Least ? "" : string.Create(CultureInfo.InvariantCulture, $"This battle: {Middle(s => s.Pictures):0} {(MathF.Round(Middle(s => s.Pictures)) == 1 ? "picture" : "pictures")} a second, slowest second {_all.Min(s => s.Pictures):0}.");

    public static string Path => ProjectSettings.GlobalizePath("user://battle-speed.csv");
    const string Head = "when,game,battle,place,ships,seconds,pictures a second,slowest second,drawing chip ms,its slowest second,our own part ms,its slowest second,window,share of it drawn,screen hertz,steps down at the end,most steps down,of,drawing chip";

    /// <summary>The battle's line. The game's version, the battle and the chip's name come from outside and may hold a comma.</summary>
    public string Line(string when, string game, string battle, string place, int ships, Vector2I window, float sharp, float hertz, (int Now, int Most, int Of) paces, string card)
    {
        static string Plain(string s) => (s ?? "").Replace(',', ' ').Replace('\n', ' ').Trim(); string N(float v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
        return string.Join(",", when, Plain(game), Plain(battle), Plain(place), ships, _all.Count, N(Middle(s => s.Pictures), "0"), N(_all.Min(s => s.Pictures), "0"), N(Middle(s => s.Chip), "0.0"), N(_all.Max(s => s.Chip), "0.0"), N(Middle(s => s.Own), "0.0"), N(_all.Max(s => s.Own), "0.0"), $"{window.X}x{window.Y}", N(sharp, "0.00"), hertz > 0 ? N(hertz, "0") : "unknown", paces.Now, paces.Most, paces.Of, Plain(card));
    }

    /// <summary>Puts the line under the others; only the newest two hundred stay. A full disk must not spoil the end of a battle: then there is no line.</summary>
    public static void Keep(string line, string path)
    {
        try { var old = File.Exists(path) ? File.ReadAllLines(path).Skip(1).ToArray() : []; string half = path + ".half"; File.WriteAllLines(half, [Head, .. old.TakeLast(Most - 1), line]); File.Move(half, path, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"How fast this battle ran could not be written down: {e.Message}"); }
    }
    public bool Enough => _all.Count >= Least;
}
