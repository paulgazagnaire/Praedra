using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Groups of ships under one number (the board of the big night): Cmd (Ctrl elsewhere) with a number key keeps the chosen ships under it, the number alone brings them back, once more goes to them; Shift with it adds them to the chosen ones, as Shift does with a click (order 89: on a French keyboard a digit is typed with Shift). The number of a ship that is lost chooses nobody and says so. The number stands small at their icons in the list.
// Until something else is kept there a number is the ship that has it in the list. Keeping that ship alone under its own number gives it back.
public partial class SpaceCommand
{
    const float KeptSays = 1.6f; // seconds the pointer says what was kept
    readonly int[][] _groups = new int[9][]; (int Number, float Until) _kept = (-1, 0);
    int[] Group(int n) => _groups[n]?.Where(i => i < _log.Ships.Length ? Mine(i) : StrayOf(i) != null).ToArray() ?? [];

    /// <summary>The living ships that a number key brings, or the squadrons without a ship.</summary>
    public int[] Crew(int n) => n is < 0 or > 8 ? [] : Group(n) is { Length: > 0 } kept ? kept : n < _numbered.Length && Mine(_numbered[n]) ? [_numbered[n]] : [.. Of(n)];
    /// <summary>The numbers a ship is kept under, besides its own.</summary>
    public IEnumerable<int> KeptAs(int ship) => Enumerable.Range(0, 9).Where(n => _groups[n] is { } g && g.Contains(ship) && Mine(ship));
    /// <summary>Whether a ship's own number still brings that ship.</summary>
    bool Answers(int n) => n < 9 && Group(n).Length == 0;

    bool Numbered(int n, bool keep, bool add)
    {
        if (keep)
        {
            var those = _chosen.Where(Mine).Concat(_loose).ToArray(); if (those.Length == 0) { Refuse("Choose ships first", Pointer); return true; }
            _groups[n] = n < _numbered.Length && those.Length == 1 && those[0] == _numbered[n] ? null : those; _kept = (n, _real + KeptSays); return true;
        }
        var crew = Crew(n); if (crew.Length == 0)
        {
            // whoever presses the number of a ship that has just gone means that ship and nobody else: the next order must not go to those who were chosen before
            var gone = _groups[n] ?? (n < _numbered.Length ? [_numbered[n]] : []); if (gone.Length == 0) return false; if (!add) Choose([]); bool lost = gone.Any(i => _log.Deaths.Any(d => d.Ship == i)); Refuse(gone.Length == 1 ? $"The {_log.Units[gone[0]].Class} {(lost ? "is lost" : "has left")}" : $"Nobody of number {n + 1} is left", Pointer); return true;
        }
        // whoever he has sent away is on his way out: the next click for the group turned the dying Rake round again without a word, and it was lost (the critic of 27 December). By its row, by a click on it, or by Ctrl and A, which means all of them, it can be called back.
        if (crew.Where(i => i >= _log.Ships.Length || !Retreats(i)).ToArray() is { Length: > 0 } stay) crew = stay;
        // twice goes there, as the page of keys says, and once is no hand on the view: over a dying ship the battle stops with that ship chosen already, he presses its number to be sure, and the view was nailed to it from then on (River of Stone, played as a stranger and again by hand, order 233)
        bool twice = _pressed1.Number == n && _real - _pressed1.At < TwiceIn; _pressed1 = (n, _real);
        Restores(true); if (add) Choose(crew, true); else if (_chosen.Count + _loose.Count == crew.Length && crew.All(i => _chosen.Contains(i) || _loose.Contains(i))) { if (twice) { if (_chosen.Count > 0) Follow(); else LookAtLoose(); } } else Choose(crew); return true;
    }

    (int Number, float At) _pressed1 = (-1, -99); const float TwiceIn = 1.5f; // the number that was pressed last; seconds in which a second press belongs to the first

    (string, string, bool)? KeptWords() => _kept.Number < 0 || _real > _kept.Until || _mouse.X < 0 ? null : ($"Number {_kept.Number + 1}", Crew(_kept.Number) is var kept && kept.Length == 1 ? kept[0] < _log.Ships.Length ? "is this ship" : "is this squadron" : kept.All(i => i < _log.Ships.Length) ? $"brings these {kept.Length} ships" : $"brings all {kept.Length} of them", false);

    static readonly string[] Digits = ["010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111", "111001001010010", "111101111101111", "111101111001111"]; // 3 by 5, in the size of an icon's own points
    void KeptMarks(SpacePane p, int ship, float x, float y)
    {
        foreach (int n in KeptAs(ship).Take(2)) { for (int i = 0; i < 15; i++) if (Digits[n][i] == '1') p.Fill(x + i % 3 * 2, y + i / 3 * 2, 2, 2, n == _kept.Number && _real < _kept.Until || _chosen.Contains(ship) ? Bright : Ui.You); y += 13; }
    }
}
