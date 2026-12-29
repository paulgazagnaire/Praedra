using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The view that he has taken and gives back (River of Stone as a stranger, 29 December: one press of 0, and it followed nobody for almost four minutes): --space-trial giveback [setup=first] [seed=1].
// A second press of 0 is back at the fight, also while the battle stands; "To the fight" stands under the clock once somebody who shoots has been outside for three seconds, and not before; a click on it or F does the same.
public partial class SpaceFilm
{
    IEnumerable<int> GivesBack()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = Opt("setup", "first"), Opens = false, StopsAtContact = true, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        bool Shoot() => View.Ships.Count(s => _c.Fires(s.Id)) >= 3; Vector2 Button() => _c.ButtonAt("follow"); if (_c.Paused) Hit(Key.Space);
        while (View.Result == null && !Shoot()) { if (_c.Paused) Hit(Key.Space); yield return 0; } for (float t = 0; t < 12 && View.Result == null; t += Dt) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (View.Result != null) { Check("there was a fight", false, $"{_c.Clock:0} s"); yield break; }
        string Who() => string.Join(", ", View.Ships.Where(s => _c.Fires(s.Id)).Select(s => $"{s.Class.Name}{(_c.InPicture(s.Id) ? "" : " outside")}")); int Out() => View.Ships.Count(s => _c.Fires(s.Id) && !_c.InPicture(s.Id));
        Check("no button while the game has the view", _c.Keeps && Button().X < 0, $"{_c.Keeps}, {Button()}");
        foreach (bool stands in new[] { true, false })
        {
            if (_c.Paused != stands) Hit(Key.Space); yield return 0; float near = _c.Eye.Wanted; Hit(Key.O); yield return 0; Check("0 shows the whole field and takes the view", !_c.Keeps && _c.Eye.Wanted >= _c.Eye.Whole.Across * 0.98f, $"{near:0} m, then {_c.Eye.Wanted:0}"); foreach (int i in Wait(2.5f)) yield return i;
            Hit(Key.O); yield return 0; string how = stands ? "while it stands" : "while it runs"; Check($"0 again gives it back, {how}", _c.Keeps, ""); foreach (int i in Wait(2.5f)) yield return i; Check($"and it is at the fight, {how}", _c.Eye.Across < _c.Eye.Whole.Across * 0.8f && Out() * 3 <= View.Ships.Count(s => _c.Fires(s.Id)), $"{_c.Eye.Across:0} m across, {Who()}");
        }
        // everybody who shoots lies straight above the picture, so their marks stand where the button comes up: none of them jumps in that moment
        if (View.Result == null)
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; var all = View.Ships.Where(s => _c.Fires(s.Id)).Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)).ToArray(); var mid = all.Aggregate(Vector3.Zero, (a, p) => a + p) / Math.Max(1, all.Length); foreach (int i in Pan(new Vector2(14, 0), 0.5f)) yield return i; Over(mid + new Vector3(0, 0, 5200), 5000, 0); yield return 0; yield return 0; var before = _c.EdgeMarks.ToArray();
            for (float t = 0; t < 8 && Button().X < 0 && !_c.Keeps && View.Result == null; t += Dt) { if (_c.Paused) Hit(Key.Space); before = _c.EdgeMarks.ToArray(); yield return 0; } var those = _c.EdgeMarks.Where(e => Math.Abs(e.At.X - Size.X / 2) < 160 && before.Any(b => b.Ship == e.Ship)).Select(e => (e.Ship, By: before.First(b => b.Ship == e.Ship).Box.Position.DistanceTo(e.Box.Position))).ToArray();
            Check("no mark jumps when the button comes up above it", Button().X > 0 && those.Length > 0 && those.All(m => m.By < 12), $"{Button()}, {string.Join(", ", those.Select(m => $"{_c.Log.Ships[m.Ship].Class} by {m.By:0}"))}; {_c.EdgeMarks.Count()} marks"); foreach (int i in Keep("marks")) yield return i; Hit(Key.F); foreach (int i in Wait(3)) yield return i;
        }
        int seen = 0; foreach (string way in new[] { "a click", "F", "0 and 0" })
        {
            if (View.Result != null) break; if (_c.Paused) Hit(Key.Space); foreach (int i in Go(() => Size * new Vector2(0.55f, 0.5f), 0.2f)) yield return i;
            foreach (int i in Pan(new Vector2(14, 0), 0.5f)) yield return i; yield return 0; Check("a slide takes the view, and as long as he sees who shoots nothing is said", !_c.Keeps && (Out() > 0 || Button().X < 0), $"{_c.Keeps}, {Out()}, {Button()}"); var shoots = View.Ships.Where(s => _c.Fires(s.Id)).Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)).ToArray(); var lone = View.Ships.Select(s => _c.Scene.Ships[s.Id].Flight.Place(_c.Clock)).OrderByDescending(p => shoots.Select(p.DistanceTo).DefaultIfEmpty(0).Max()).First(); Over(lone, Math.Min(6000, shoots.Select(lone.DistanceTo).Max() * 1.2f), 0); yield return 0; // near one of them, and others who shoot are outside
            float since = _c.Clock; for (float t = 0; t < 8 && Button().X < 0 && Out() > 0 && !_c.Keeps; t += Dt) { if (_c.Paused) Hit(Key.Space); yield return 0; } if (_c.Keeps || Button().X < 0 && Out() == 0) { GD.Print($"     {way}: {(_c.Keeps ? "the middle was empty, the game took it back by itself" : "they came back into the picture")}"); continue; }
            seen++; Check("\"To the fight\" stands under the clock when somebody who shoots is outside", Button() is { X: > 0, Y: < 160 }, $"after {_c.Clock - since:0.0} s, {Button()}, {Who()}"); foreach (int i in Keep($"follow-{seen}")) yield return i;
            if (_c.Paused) Hit(Key.Space); yield return 0; var stood1 = Button(); Hit(Key.Space); for (int n = 0; n < 12; n++) yield return 0; Check("it stays under the pointer when the battle stops", _c.Paused && Button().DistanceTo(stood1) < 1, $"{_c.Paused}, {stood1}, then {Button()}"); if (seen == 1) foreach (int i in Keep("follow-stands")) yield return i; Hit(Key.Space); yield return 0;
            if (way == "a click") { foreach (int i in Press("follow")) yield return i; } else if (way == "F") Hit(Key.F); else { Hit(Key.Key0); foreach (int i in Wait(1)) yield return i; Hit(Key.Key0); } yield return 0; yield return 0; Check($"{way} gives it back", _c.Keeps && Button().X < 0, $"{_c.Keeps}, {Button()}"); foreach (int i in Wait(3)) yield return i;
        }
        // he goes to a ship of his in the rear, its number twice as the "?" page says: the button stands there too, but only when nobody at all who shoots is beside it (its critic, River of Stone)
        if (View.Result == null)
        {
            if (_c.Paused) Hit(Key.Space); yield return 0; Vector3 Where(int i) => _c.Scene.Ships[i].Flight.Place(_c.Clock); float Far(int i) => View.Ships.Where(s => s.Id != i && _c.Fires(s.Id)).Select(s => Where(i).DistanceTo(Where(s.Id))).DefaultIfEmpty(0).Min(); int rear = Mine().Where(i => !_c.Fires(i)).OrderByDescending(Far).DefaultIfEmpty(-1).First();
            if (rear < 0) GD.Print("     all of his shoot: nobody is in the rear");
            else
            {
                foreach (int i in Choose(rear)) yield return i; Over(Where(rear), Math.Clamp(Far(rear), 1200, 5000), 0); yield return 0; Hit(_c.KeyOf(rear)); yield return 0; if (!_c.Eye.Follows) { Hit(_c.KeyOf(rear)); yield return 0; } Check("its number twice goes to it and stays with it", _c.Eye.Follows && !_c.Keeps, $"{_c.Eye.Follows}, {_c.Keeps}"); float alone = 0, missed = 0; bool stood = false; string at = "";
                for (float t = 0; t < 12 && View.Result == null && View.Ship(rear) != null && _c.Eye.Follows; t += Dt) { if (_c.Paused) Hit(Key.Space); yield return 0; bool none = View.Ships.Any(s => _c.Fires(s.Id)) && !View.Ships.Any(s => _c.Fires(s.Id) && _c.InPicture(s.Id)); alone = none ? alone + Dt : 0; stood |= Button().X > 0; if (Button().X < 0 && alone > missed) { missed = alone; at = $"at {_c.Clock:0.0} s, paused {_c.Paused}, {Who()}"; } }
                Check("beside a ship in the rear the button stands when nobody who shoots is in the picture", missed < 4.5f, $"alone for {missed:0.0} s without it, {at}"); GD.Print($"     the {View.Ship(rear)?.Class.Name}, {Far(rear):0} m from the next who shoots: the button {(stood ? "stood" : "did not stand")}; without it for {missed:0.0} s at most"); if (stood) foreach (int i in Keep("rear")) yield return i;
            }
        }
        Check("there was such a moment", seen > 0, $"{seen}");
    }
}
