using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Words never lie over other words (70-the-battle-screen, G): at every stop, from the game's own view and from others over the places where one of them was seen last. And the tip of a fight stands until the first Space.
public partial class SpaceFilm
{
    /// <summary>--space-trial apart [setup=the-roll-call] [seed=1] [to=150]; apart part=tip [fights=the-convoy,night-shift]</summary>
    IEnumerable<int> Aparts()
    {
        if (Opt("part", "") == "tip") { foreach (int i in Tips1()) yield return i; yield break; }
        string setup = _c.Setup; SpaceCommand.AsListed = true; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = true, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; Draws(true); for (int i = 0; i < 6; i++) yield return 0;
        int stops = 0, looks = 0, notes = 0, beside = 0; string where = ""; foreach (int i in Look("before the start")) yield return i; Hit(Key.Space); yield return 0;
        for (float next = 0; View.Result == null && _c.Clock < F("to", 150);)
        {
            if (!_c.Paused) { if (_c.Clock >= next && View.Marks.Length > 0) { next = _c.Clock + 6; Hit(Key.Space); yield return 0; } else { foreach (int i in Wait(0.2f)) yield return i; continue; } } if (!_c.Paused) continue; // a stop by itself, or one of ours every six seconds
            stops++; foreach (int i in Wait(0.4f)) yield return i; foreach (int i in Look($"at {_c.Clock:0.0} s")) yield return i;
            foreach (var m in View.Marks.OrderBy(m => m.Id).Take(3).ToArray()) for (int n = 0; n < 3; n++) { Over(SpaceLog.Place(m.Motion.Xmm, m.Motion.Ymm) + new Vector3(Any(-3500, 3500), 0, Any(-2500, 2500)), Any(4000, 13000), 0); foreach (int i in Look($"at {_c.Clock:0.0} s over the {m.Class.Name}")) yield return i; }
            if (_c.Paused) Hit(Key.Space); if (!_c.Keeps) { Hit(Key.F); } yield return 0;
        }
        Check("enough was looked at", stops > 4 && notes > 20 && beside > 5, $"{stops} stops, {looks} pictures, {notes} with words of who was seen where, {beside} of them with a mark near by"); GD.Print($"     {stops} stops, {looks} pictures, {notes} with words of who was seen where, {beside} with an arrow at the edge beside them{(where == "" ? "" : ". " + where)}");

        // what stands over what, now and three pictures later: whoever makes way does so in the next picture
        IEnumerable<int> Look(string when)
        {
            for (int i = 0; i < 3; i++) yield return 0; var first = Over2(); for (int i = 0; i < 3; i++) yield return 0; var both = Over2().Where(first.Contains).ToArray(); looks++; if (_c.LostWords.Any()) { notes++; if (_c.LostWords.Any(l => _c.EdgeMarks.Any(e => e.Box.Grow(60).Intersects(l.Box)))) beside++; }
            if (both.Length > 0) { where = $"{when}: {string.Join(", ", both)}"; foreach (int i in Keep($"apart-{looks:000}")) yield return i; } Check("no words lie over other words", both.Length == 0, $"{when}: {string.Join(", ", both)}");
        }
        string[] Over2()
        {
            (string Text, Rect2 Box)[] all = _c.EdgeMarks.Select(e => (Text: $"the arrow \"{_c.WordsOn(e.Ship)}\"", e.Box)).Concat(_c.PlaceMark.HasArea() ? [("the arrow to the place", _c.PlaceMark)] : []).Concat(_c.LostWords.Select(l => ($"\"{l.Text}\"", l.Box))).Concat(_c.Others.Select(o => ($"\"{o.Text}\"", o.Box))).Concat(_c.ClockWords.HasArea() ? [("the words under the clock", _c.ClockWords)] : []).ToArray(); var over = new List<string>();
            for (int i = 0; i < all.Length; i++) for (int j = i + 1; j < all.Length; j++) if (all[i].Box.Intersection(all[j].Box) is { } both && both.Size.X > 4 && both.Size.Y > 4) over.Add($"{all[i].Text} over {all[j].Text}"); return [.. over];
        }
    }

    /// <summary>Order 245: what helps in a fight stands under the clock while he places his ships, word for word as in the table, over nothing else and in the picture; the first Space takes it away, a fight without a tip has none.</summary>
    IEnumerable<int> Tips1()
    {
        string design = SpaceRecords.Design; foreach (string f in Opt("fights", "the-convoy,river-of-stone,the-roll-call,night-shift").Split(','))
        {
            SpaceCommand.AsListed = true; RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = f, Opens = true, StopsAtContact = true, ByHand = Dt, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; Draws(true); for (int i = 0; i < 4 || _c.Opening; i++) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
            var (what, how) = SpaceHelp.TipOf(design, f); string want = what == null ? "" : $"{what} {how}"; Check("the tip stands while he places his ships", _c.TipSays == want, $"{f}: \"{_c.TipSays}\" instead of \"{want}\""); var box = _c.ClockWords; Check("in the picture, beside the list, the news and the panels", new Rect2(Vector2.Zero, Size).Encloses(box) && !box.Intersects(_c.ListBox) && !_c.NewsLines.Any(n => n.Box.Intersects(box)), $"{f}: {box}, list {_c.ListBox}");
            Check("nobody of his lies under it", !Mine().Any(i => box.HasPoint(Spot(i))), $"{f}: {string.Join(", ", Mine().Where(i => box.HasPoint(Spot(i))).Select(i => View.Ship(i).Class.Name))}"); foreach (int i in Keep($"tip-{f}")) yield return i; Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; Check("the first Space takes it away", _c.TipSays == "" && !_c.Paused, $"{f}: \"{_c.TipSays}\""); if (!_c.Paused) Hit(Key.Space); foreach (int i in Wait(0.5f)) yield return i; Check("it does not come back at a stop", _c.TipSays == "", $"{f}: \"{_c.TipSays}\"");
        }
    }
}
