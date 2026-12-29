using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The check of the groups: --space-trial groups setup=what-the-hand-left [part=lost led=1]
public partial class SpaceFilm
{
    /// <summary>One more ship to the chosen ones: Shift and a click on its line.</summary>
    IEnumerable<int> Beside(int ship) { foreach (int i in Go(() => _c.RowAt(ship), 0.2f)) yield return i; Shift(true); foreach (int i in Click(MouseButton.Left)) yield return i; Shift(false); yield return 0; }

    /// <summary>Cmd or Ctrl with a number keeps any choice of ships, the number brings exactly them back, once more goes to them, Shift with it adds them to the chosen ones and keeps nothing; keeping others under it lets go of the first; a ship kept alone under its own number has it again; nothing chosen keeps nothing.</summary>
    IEnumerable<int> Groups()
    {
        if (Opt("part", "") == "lost") { foreach (int i in LostOne()) yield return i; yield break; }
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; var kept = new Dictionary<int, int[]>(); var own = Mine().ToArray();
        static bool Same(IEnumerable<int> a, IEnumerable<int> b) => a.OrderBy(i => i).SequenceEqual(b.OrderBy(i => i));
        int[] Brings(int n) => kept.TryGetValue(n, out var g) ? g : n < own.Length ? [own[n]] : [];
        void Press(int n, bool keep, bool add = false) { if (add) Shift(true); if (keep) (_ctrl, _cmd) = n % 2 == 0 ? (true, false) : (false, true); Hit(Key.Key1 + n); _ctrl = _cmd = false; if (add) Shift(false); }
        for (int n = 0; n < 40; n++)
        {
            int many = _dice.RandiRange(1, System.Math.Min(4, own.Length)), under = _dice.RandiRange(0, 8); var those = own.OrderBy(_ => _dice.Randf()).Take(many).ToArray(); foreach (int i in Go(() => _c.RowAt(those[0]), 0.2f)) yield return i; Hit(Key.Escape); yield return 0; if (_c.Chosen.Count > 0) { Hit(Key.Escape); yield return 0; }
            if (n % 8 == 7) { var before = _c.Crew(under); Press(under, true); yield return 0; yield return 0; Check("nothing chosen keeps nothing", Same(_c.Crew(under), before) && _c.Refused != null, $"number {under + 1}"); }
            foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0; foreach (int s in those.Skip(1)) foreach (int i in Beside(s)) yield return i; Check("they are chosen", Same(_c.Chosen, those), $"{string.Join(" ", those)}, but {string.Join(" ", _c.Chosen)}");
            Press(under, true); if (under < own.Length && those.Length == 1 && those[0] == own[under]) kept.Remove(under); else kept[under] = those; yield return 0; Check("keeping changes no choice", Same(_c.Chosen, those), $"{string.Join(" ", _c.Chosen)}"); if (Opt("shots", "") != "") foreach (int i in Keep($"group-{n:00}")) yield return i;
            foreach (int k in new[] { under, _dice.RandiRange(0, 8), _dice.RandiRange(0, 8) })
            {
                var due = Brings(k); var then = _c.Chosen.ToArray(); bool had = Same(then, due); var with = _c.Following.Ships.ToArray(); foreach (int i in Wait(1.6f)) yield return i; /* a press of before is no first one any more: the page of keys says twice (order 233, the Admiral, 29 December) */ Press(k, false); yield return 0; if (due.Length == 0) { Check("an empty number does nothing", Same(_c.Chosen, then), $"number {k + 1}"); continue; }
                Check("the number brings them", Same(_c.Chosen, due), $"number {k + 1} due {string.Join(" ", due)}, came {string.Join(" ", _c.Chosen)}"); if (had && due.Any(i => i < _c.Log.Ships.Length)) Check("once, when they are chosen already, moves nothing", !Same(_c.Following.Ships, due) || Same(with, due), $"number {k + 1}"); Press(k, false); yield return 0; Check("once more goes to them", Same(_c.Following.Ships, due), $"number {k + 1} due {string.Join(" ", due)}, follows {string.Join(" ", _c.Following.Ships)}");
            }
            {
                int k = _dice.RandiRange(0, 8), first = own[_dice.RandiRange(0, own.Length - 1)]; Hit(Key.Escape); yield return 0; if (_c.Chosen.Count > 0) { Hit(Key.Escape); yield return 0; } foreach (int i in Go(() => _c.RowAt(first), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0;
                var due = Brings(k).Append(first).Distinct().ToArray(); Press(k, false, true); yield return 0; Check("Shift and a number adds", Same(_c.Chosen, due), $"number {k + 1} to {first} due {string.Join(" ", due)}, came {string.Join(" ", _c.Chosen)}");
            }
            foreach (int s in own) Check("its small numbers", Same(_c.KeptAs(s), kept.Where(g => g.Value.Contains(s)).Select(g => g.Key)), $"ship {s}: {string.Join(" ", _c.KeptAs(s).Select(x => x + 1))}");
            foreach (int i in Wait(0.4f)) yield return i;
        }
    }

    /// <summary>The number of a ship that has just been destroyed lets go of whoever was chosen and says why: the next order was meant for that ship and must not go to the others (the Admiral lost a battle that way).</summary>
    IEnumerable<int> LostOne()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } var own = Mine().ToArray(); if (_c.Paused) Hit(Key.Space); for (int i = 0; i < 500 / Dt && View.Result == null && own.All(o => View.Ship(o) != null); i++) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        int dead = own.FirstOrDefault(o => View.Ship(o) == null, -1), at = System.Array.IndexOf(own, dead); var rest = Mine().ToArray(); Check("a ship is lost and others live", dead >= 0 && rest.Length > 0 && View.Result == null, $"{dead}, {rest.Length} left at {_c.Clock:0} s"); if (dead < 0 || rest.Length == 0) yield break; if (!_c.Paused) Hit(Key.Space); yield return 0; string name = _c.Log.Ships[dead].Class;
        void Number(int n, bool add) { if (add) Shift(true); Hit(Key.Key1 + n); if (add) Shift(false); }
        foreach (int i in Choose(rest[0])) yield return i; Check("a living one is chosen", _c.Chosen.SequenceEqual([rest[0]]), string.Join(" ", _c.Chosen)); Number(at, true); yield return 0; yield return 0; Check("with Shift the others stay chosen", _c.Chosen.SequenceEqual([rest[0]]) && _c.Refused == $"The {name} is lost", $"{string.Join(" ", _c.Chosen)}, \"{_c.Refused}\"");
        Number(at, false); yield return 0; yield return 0; Check("its number chooses nobody and says why", _c.Chosen.Count == 0 && _c.Refused == $"The {name} is lost" && _c.TagSays == $"The {name} is lost", $"{string.Join(" ", _c.Chosen)}, \"{_c.Refused}\", \"{_c.TagSays}\""); foreach (int i in Keep("lost-number")) yield return i;
        var orders = rest.Select(r => View.Ship(r).Order).ToArray(); Hit(Key.R); foreach (int i in Wait(0.5f)) yield return i; Check("and the next order goes to nobody", rest.All(r => View.Ship(r)?.Leaving != true), string.Join(" ", rest.Where(r => View.Ship(r)?.Leaving == true)));
        Number(System.Array.IndexOf(own, rest[0]), false); yield return 0; yield return 0; Check("a living one's number still brings it", _c.Chosen.SequenceEqual([rest[0]]), string.Join(" ", _c.Chosen));
    }
}
