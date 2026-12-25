using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The check of the groups: --space-trial groups setup=what-the-hand-left
public partial class SpaceFilm
{
    /// <summary>One more ship to the chosen ones: Shift and a click on its line.</summary>
    IEnumerable<int> Beside(int ship) { foreach (int i in Go(() => _c.RowAt(ship), 0.2f)) yield return i; Shift(true); foreach (int i in Click(MouseButton.Left)) yield return i; Shift(false); yield return 0; }

    /// <summary>Cmd or Ctrl with a number keeps any choice of ships, the number brings exactly them back, once more goes to them, Shift with it adds them to the chosen ones and keeps nothing; keeping others under it lets go of the first; a ship kept alone under its own number has it again; nothing chosen keeps nothing.</summary>
    IEnumerable<int> Groups()
    {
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
                var due = Brings(k); var then = _c.Chosen.ToArray(); bool had = Same(then, due); Press(k, false); yield return 0; if (due.Length == 0) { Check("an empty number does nothing", Same(_c.Chosen, then), $"number {k + 1}"); continue; }
                Check("the number brings them", Same(_c.Chosen, due), $"number {k + 1} due {string.Join(" ", due)}, came {string.Join(" ", _c.Chosen)}"); if (!had) Press(k, false); yield return 0; Check("once more goes to them", Same(_c.Following.Ships, due), $"number {k + 1} due {string.Join(" ", due)}, follows {string.Join(" ", _c.Following.Ships)}");
            }
            {
                int k = _dice.RandiRange(0, 8), first = own[_dice.RandiRange(0, own.Length - 1)]; Hit(Key.Escape); yield return 0; if (_c.Chosen.Count > 0) { Hit(Key.Escape); yield return 0; } foreach (int i in Go(() => _c.RowAt(first), 0.2f)) yield return i; foreach (int i in Click(MouseButton.Left)) yield return i; yield return 0;
                var due = Brings(k).Append(first).Distinct().ToArray(); Press(k, false, true); yield return 0; Check("Shift and a number adds", Same(_c.Chosen, due), $"number {k + 1} to {first} due {string.Join(" ", due)}, came {string.Join(" ", _c.Chosen)}");
            }
            foreach (int s in own) Check("its small numbers", Same(_c.KeptAs(s), kept.Where(g => g.Value.Contains(s)).Select(g => g.Key)), $"ship {s}: {string.Join(" ", _c.KeptAs(s).Select(x => x + 1))}");
            foreach (int i in Wait(0.4f)) yield return i;
        }
    }
}
