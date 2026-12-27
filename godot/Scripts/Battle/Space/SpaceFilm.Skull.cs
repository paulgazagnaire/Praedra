using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The mark on the enemy that does the most harm (order 209): --space-trial skull [setup=what-the-hand-left] [seed=1] [for=200]. The first stop names it once, with the nearest one; from then on the skull stands at the ship the rules name, on the field or at the edge, and does not jump about.
public partial class SpaceFilm
{
    IEnumerable<int> Skulls()
    {
        string setup = Opt("setup", "what-the-hand-left"); foreach (int i in Fresh(setup, (ulong)F("seed", 1), true, true)) yield return i; if (_c.Paused) Hit(Key.Space); yield return 0; foreach (int i in All1()) yield return i; int told = 0, stops = 0, named = 0, stood = 0, moved = 0, was = -1; int plain = 0, again = 0, hops = 0, halted = 0, halts = 0; int under = 0, held = -1, last = -1; float hopped = -9, stay = 999; bool could = false; float since = 0, shortest = 999, end = F("for", 200); string says = ""; var where = new Dictionary<string, int>();
        if (Opt("part", "") == "asked")
        {
            // the quieter form: nothing while the pointer is elsewhere, no word at the stops; on an enemy, whichever, it stands at the one that carries it
            _c.AskedSkull = true; int looked = 0, quiet = 0, loud = 0; while (View.Result == null && _c.Clock < end && looked < 6)
            {
                if (_c.WorstSays != "") loud++; if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(6)) yield return i; if (View.Worst < 0) continue; if (!_c.Paused) Hit(Key.Space); if (_c.WorstSays != "") loud++; foreach (int i in Go(FreeSpot, 0.1f)) yield return i; yield return 0; yield return 0; if (_c.Pointed < 0) { quiet++; Check("nobody asks: no skull", _c.SkullStands == "", $"{_c.Clock:0.0} s: {_c.SkullStands}"); }
                Draws(true); yield return 0; if (Foes().Where(f => Clear(Spot(f))).Cast<int?>().FirstOrDefault() is not { } foe) continue; foreach (int i in Go(() => Spot(foe), 0.1f)) yield return i; yield return 0; yield return 0; if (_c.Pointed != foe) continue; looked++; Check("the pointer on one of them: the skull stands at the one that hurts most", _c.SkullStands != "", $"{_c.Clock:0.0} s, pointer on {View.Ship(foe)?.Class.Name}, {View.Ship(View.Worst)?.Class.Name}"); if (looked == 1) foreach (int i in Keep($"skull-{setup}-asked")) yield return i;
            }
            Check("both were seen", looked > 2 && quiet > 2, $"{looked}, {quiet}"); Check("no stop speaks of it", loud == 0, $"{loud}"); yield break;
        }
        while (View.Result == null && _c.Clock < end)
        {
            yield return 0; int now = View.Worst; if (_c.Paused)
            {
                stops++; string first = _c.WaitsSays; int looks = 0; foreach (int i in Wait(1.6f)) { yield return i; if (++looks * Dt > 0.5f && View.Worst >= 0) { halts++; if (_c.SkullStands != "") halted++; else GD.Print($"     {_c.Clock:0.0} s, picture {looks} of the stop: nowhere; {View.Ship(View.Worst)?.Class.Name} at {_c.ShipAt(View.Worst)} of {Size}{(_c.Covered(_c.ShipAt(View.Worst)) ? ", covered" : "")}"); } } var foes = View.Ships.Where(s => s.Side != View.Side).ToArray(); could |= View.Worst >= 0 && foes.Select(f => f.Class.Name).Distinct().Count() > 1 && _c.WaitsSays.Contains("in sight"); if (_c.WorstSays.StartsWith("The skull marks ") && !_c.WorstSays.Contains(" now: ")) { plain++; GD.Print($"     {setup}, {_c.Clock:0.0} s: {_c.WaitsSays} | {_c.WorstSays}"); Check("what the skull means is said while only one kind of them is there", foes.Select(f => f.Class.Name).Distinct().Count() == 1, _c.WorstSays); foreach (int i in Keep($"skull-{setup}-means")) yield return i; } else if (_c.WorstSays.StartsWith("The skull marks the ") && _c.WorstSays.Contains(" now: ")) { again++; GD.Print($"     {setup}, {_c.Clock:0.0} s: {_c.WaitsSays} | {_c.WorstSays}"); Check("it says once more when the skull goes to one just come into sight, and names that one", told == 1 && again == 1 && _c.WorstSays == $"The skull marks the {View.Ship(View.Worst).Class.Name} now: {(View.WorstHarm > 0 ? "it hurts you most" : "the heaviest guns")}.", _c.WorstSays); foreach (int i in Keep($"skull-{setup}-again")) yield return i; } else if (_c.WorstSays != "")
                {
                    told++; Check("never when one of them is back", !_c.WaitsSays.Contains("is back"), _c.WaitsSays); says = _c.WorstSays; var mine = View.Ships.Where(s => s.Side == View.Side).ToArray(); double Far(Rules.ShipView s) => mine.Min(o => Math.Sqrt(Math.Pow(o.Motion.Xmm - s.Motion.Xmm, 2) + Math.Pow(o.Motion.Ymm - s.Motion.Ymm, 2))); var near = foes.OrderBy(Far).First(); var worst = View.Ship(View.Worst); GD.Print($"     {setup}, {_c.Clock:0.0} s: {_c.WaitsSays} | {_c.TakesSays}; in sight {string.Join(", ", foes.Select(f => $"{f.Class.Name} {Far(f) / 1e6:0.0} km"))}");
                    Check("the stop names the one that carries the mark", says.StartsWith($"The {worst.Class.Name} {(View.WorstHarm > 0 ? "hurts you most" : "has the heaviest guns")}."), says); Check("and the nearest one, if that is another", near.Class.Name == worst.Class.Name ? !says.Contains("only nearer") : says.EndsWith(foes.Count(f => f.Class.Name == near.Class.Name) > 1 ? $"The {near.Class.Name}s are only nearer." : $"The {near.Class.Name} is only nearer."), $"{says} nearest: {near.Class.Name}"); Check("it stands there to be read", _c.TakesSays == says || _c.TakesSays != "", _c.TakesSays); foreach (int i in Keep($"skull-{setup}-{told}")) yield return i;
                }
                Hit(Key.Space); yield return 0; continue;
            }
            if (now != was) { if (was >= 0 && View.Ship(was) != null) { moved++; shortest = Math.Min(shortest, _c.Clock - since); } since = _c.Clock; was = now; } if (now < 0) continue; named++; string at = _c.SkullStands; where[at] = where.GetValueOrDefault(at) + 1; if (at != "") stood++; int corner = _c.SkullCorner; if (corner >= 0) { if (held == now && last >= 0 && corner != last) { hops++; stay = Math.Min(stay, _c.Clock - hopped); } if (held != now || corner != last) hopped = _c.Clock; (held, last) = (now, corner); var spot = _c.SkullSpot; if (_c.Scene.Names().Any(n => n.Lit > 0.5f && n.Spots.Any(q => _c.Scene.Cam.UnprojectPosition(new Vector3(q.X, 0, q.Y)).DistanceTo(spot) < 9))) under++; } Check("it is one of theirs, in sight", View.Ship(now) is { } s1 && s1.Side != View.Side, $"{now}");
            if (Opt("shots", "") != "" && named % 900 == 450) foreach (int i in Keep($"skull-{setup}-at-{_c.Clock:0}")) yield return i;
        }
        GD.Print($"     {setup}: marked in {named} pictures, seen in {stood} ({string.Join(", ", where.Select(w => $"{(w.Key == "" ? "nowhere" : w.Key)} {w.Value}"))}); it moved from one that was still there {moved} times in {_c.Clock:0} s, after {shortest:0.0} s at the least; {stops} stops"); Check("somebody carried it", named > 100, $"{named}"); GD.Print($"     at the same ship it changed its corner {hops} times, after {stay:0.0} s at the least; a name over it in {under} pictures; at the stops seen in {halted} of {halts}"); Check("97 pictures of 100 show where", stood * 100 >= named * 97, $"{stood} of {named}"); Check("it keeps its place: another corner not more than four times a minute", hops <= Math.Max(2, _c.Clock / 15), $"{hops} in {_c.Clock:0} s"); Check("no name lies over it, but for the moment in which the name goes", under * 100 <= named * 3, $"{under} of {named}"); Check("and also while the battle stands", halted * 100 >= halts * 97, $"{halted} of {halts}"); Check("what it means is said once at the most", plain <= 1, $"{plain}"); Check("said once at the most", told <= 1, $"{told}"); if (could) Check("it was said at the first stop with more than one kind of them in sight", told == 1, $"{told}, {stops} stops"); else GD.Print("     no stop with two kinds of enemies in sight: nothing said about the words"); Check("it does not jump about: not more than twice a minute", moved <= Math.Max(2, _c.Clock / 30), $"{moved} in {_c.Clock:0} s");
    }
}
