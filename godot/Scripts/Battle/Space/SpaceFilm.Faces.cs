using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The check of the Admirals' faces (79-the-admiral-has-a-face): `-- --space-trial faces setup=the-convoy [seeds=FIRST,LAST] [watch=1: nobody leads, the camera films] [shots=DIR]`. Whole battles that both computers fight, and every window that comes up in them: where it stands, when, whose it is.
public partial class SpaceFilm
{
    IEnumerable<int> Faces()
    {
        var seeds = Opt("seeds", "1,2").Split(',').Select(int.Parse).ToArray(); string setup = _c.Setup; for (int seed = seeds[0]; seed <= seeds[1]; seed++)
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, ByHand = Dt, Led = true, Watching = Opt("watch", "") != "", StopsAtContact = false, Seed = (ulong)seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; string mine = _c.AdmiralOf(0), theirs = _c.AdmiralOf(1);
            float real = 0, from = 0, stood = 0, last = -99, seen = -1, met = -1; float rests = 0; int shot = 0, before = -1, spoke = 0; bool pointed = false; string now = null, tag = ""; float Longest(bool beside, bool points) => points ? 99 : beside ? 3.1f : 4.1f; var was = _c.FaceNow; Check("both have a name", mine != "" && theirs != "", setup);
            while (View.Result == null && _c.Clock < 900)
            {
                if (_c.Paused && !_c.Opening && (rests += Dt) > 4 && (int)(real * 2) != (int)((real - Dt) * 2)) Hit(Key.Space); // more than once: a window that has only just opened loses the first keys
                yield return 0; real += Dt; if (seen < 0 && View.Ships.Any(s => s.Side != 0 && s.Flagship)) seen = real; var f = _c.FaceNow; string line = f is { } g ? $"{(g.Side == 0 ? mine : theirs)}: {g.Line}{(g.Points ? " (pointed at)" : "")}" : null;
                if (line != now)
                {
                    if (now != null) { Check("it stands four seconds at the most", stood <= Longest(was.Value.Beside, was.Value.Points), $"{tag}: {stood:0.0} s"); GD.Print($"     seed {seed}, {_c.Clock - stood:0} s: {now} ({stood:0.0} s, at {was.Value.Box.Position})"); if (was.Value.Beside) Check("your own Admiral is there at the start, long enough to read", stood > 2.5f, $"{tag}: {stood:0.0} s"); }
                    now = line; stood = 0; tag = $"seed {seed}, {_c.Clock:0} s, {now}"; if (f is { Beside: false, Points: false } n) { bool words = !n.Line.StartsWith("Aboard the "); Check("twenty seconds from one to the next", real - last >= 19.9f || !words && _c.Clock < 10 /* a watcher sees both at the start */, $"{tag}: {real - last:0.0} s"); last = from = real; if (words) { Check("nobody twice in a row, but for the worst", n.Side != before || n.Grave, tag); before = n.Side; spoke++; } else met = real; }
                }
                if (f is { } w)
                {
                    was = f; stood += Dt; if (stood > 0.9f && stood <= 0.9f + Dt) foreach (int i in Keep($"{seed:00}-face-{++shot}")) yield return i; var box = w.Box; Check("whole in the picture", new Rect2(Vector2.Zero, Size).Encloses(box), $"{tag}: {box}"); Check("never over the pointer", !box.HasPoint(_at), $"{tag}: {box}, pointer {_at}");
                    foreach (int s in Mine()) Check("never over a ship of yours", !box.Grow(2).HasPoint(Spot(s)), $"{tag}: {View.Ship(s).Class.Name} at {Spot(s)}, {box}"); Check("never over anything that is written", _c.Panelled.All(p => !p.Intersects(box)), $"{tag}: {box}"); if (!w.Beside) Check("never in the middle", !new Rect2(Size * 0.3f, Size * 0.4f).Intersects(box), $"{tag}: {box}"); Check("yours left, theirs right", w.Beside || w.Side == 0 == box.GetCenter().X < Size.X / 2, $"{tag}: {box}");
                }
                if (!pointed && !_c.Films && seen > 0 && real - seen > 8 && f == null && _c.FlagOf(1) is >= 0 and var flag && Clear(Spot(flag)))
                {
                    pointed = true; bool runs = !_c.Paused; if (runs) Hit(Key.Space); for (int i = 0; i < 1.2f / Dt && _c.FaceNow is not { Points: true }; i++) { foreach (int k in Go(() => Spot(flag), 0.05f)) yield return k; yield return 0; } if (_c.PointerOn.Contains("ship") || _c.FaceNow != null) Check("the enemy's flagship has a face when you point at it", _c.FaceNow is { Points: true, Side: 1 }, $"seed {seed}, {_c.Clock:0} s: {_c.PointerOn}"); foreach (int i in Wait(0.6f)) yield return i; foreach (int i in Keep($"{seed:00}-pointed")) yield return i;
                    foreach (int i in Go(() => Size * new Vector2(0.62f, 0.9f), 0.2f)) yield return i; yield return 0; Check("and none when you point elsewhere", _c.FaceNow is not { Points: true }, $"seed {seed}"); if (runs) Hit(Key.Space); now = null; stood = 0; yield return 0;
                }
            }
            if (seen >= 0 && real - seen > 25) Check("the enemy's Admiral shows as soon as you see the flagship", met >= 0 && met - seen < 21, $"seed {seed}: seen at {seen:0.0}, shown at {met:0.0}"); for (int i = 0; i < 30 / Dt && !_c.Ended; i++) yield return 0; foreach (int i in Wait(1)) yield return i; foreach (int i in Keep($"{seed:00}-card")) yield return i;
            int won = View.Result?.Winner ?? -1; string card = _c.CardSays; if (won >= 0) Check("the card shows the Admiral who has won", card.Contains((won == 0 ? mine : theirs) + ": "), card); GD.Print($"     seed {seed}: {mine} against {theirs}, {View.Result?.Reason} after {_c.Clock:0} s, winner {won}, {spoke} lines; {card}");
        }
    }
}
