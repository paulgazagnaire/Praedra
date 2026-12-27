using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of the camera of a battle that nobody leads (order 95): --space-trial director setup=what-the-hand-left watch=1 [for=SECONDS] [shots=DIR: a picture five seconds into every one]
public partial class SpaceFilm
{
    /// <summary>
    /// It begins five seconds after the last movement and not before, ends with the next one, and begins again. It stays six to twelve seconds with one thing, unless a great ship breaks somewhere else; what it shows is in the picture as soon as it has got there; the camera is never in a rock, never lower than 28 degrees, and no rock stands before the ship for long;
    /// there are no panels meanwhile; it sees the first shells and every big ship that breaks; and whoever takes it finds the picture of always.
    /// </summary>
    IEnumerable<int> Directs()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } if (_c.Paused) Hit(Key.Space); yield return 0; yield return 0; float rests = _c.Screen1.WatcherRestsMs / 1000f, least = _c.Screen1.ShotLeastMs / 1000f, most = _c.Screen1.ShotMostMs / 1000f, long1 = F("for", 240), went = 0, sinceHand = 0;
        var rocks = View.Scene.RockCircles.Select(r => (At: SpaceLog.Place(r.X, r.Y) with { Y = 0 }, R: r.R / 1000f)).ToArray(); var told = new HashSet<int>(); var broke = new HashSet<int>(); var shots = new List<string>(); (string What, int Ship, int With) was = default; float began = 0, behind = 0, lost = 0, blind = 0; bool filmed = false; bool firstShells = false; int high = 0; float nextHand = Any(40, 60), near1 = 99; bool close = false; /* in lengths of the ship: the nearest that it came to one it does not show */
        while (went < long1 && View.Result == null)
        {
            yield return 0; went += Dt; if (View.Result != null) break; bool films = _c.Films; float rested = _c.HandRested; if (_c.Paused) { Hit(Key.Space); continue; }
            Check("it waits until the hand has rested", films == rested >= rests - 0.001f || Math.Abs(rested - rests) < 2 * Dt, $"{rested:0.00} s after the hand, films {films}"); if (!films) { if (sinceHand > 1.5f && filmed) Check("the watcher has the height of always", Math.Abs(_c.Eye.Slant - SpaceLook.Slant) < 0.5f, $"{_c.Eye.Slant:0.0}"); sinceHand += Dt; behind = lost = blind = 0; was = default; continue; }
            filmed = true; sinceHand = 0; var now = _c.Filming; float age = _c.FilmedFor; Check("no panels meanwhile", !_c.PanelsUp || age < 1 || went < 9, $"after {age:0.0} s"); Check("not lower than the picture is good for", _c.Eye.Slant > 27.9f && _c.Eye.Slant < SpaceLook.Slant + 0.1f, $"{_c.Eye.Slant:0.0}");
            if (now.Ship != was.Ship || now.What != was.What && age < 2 * Dt) { if (was.What != null && now.Ship != was.Ship) Check("it stays six seconds, or a great ship breaks", began >= least - 3 * Dt || blind > 1.4f || now.What == "breaks" && _c.Log.Ships[now.Ship].Length > 600 && began >= 2.4f, $"{was.What} of {was.Ship}: {began:0.0} s"); shots.Add($"{_c.Clock:0} {now.What} {_c.Log.Ships[now.Ship].Class}"); if (_c.Eye.Heading > 44) high++; behind = lost = blind = 0; } if (now.Ship != was.Ship) began = 0; began += Dt; was = (now.What, now.Ship, now.With);
            blind = _c.ToSee(now.Ship) ? 0 : blind + Dt; Check("what it shows can be seen", blind < 2, $"{now.What} of {_c.Log.Ships[now.Ship].Class}, for {blind:0.0} s"); foreach (var s in View.Ships) if (!_c.ToSee(s.Id)) Check("nobody is hidden from a watcher", false, $"{s.Class.Name} at {_c.Clock:0}"); // the Admiral, order 111: forty seconds of empty fog, a Barricade only the Collective saw
            if (Opt("shots", "") != "" && age >= 5 && age < 5 + Dt * 1.01f) foreach (int i in Keep($"{shots.Count:00}-{now.What.Replace(' ', '-')}-{_c.Log.Ships[now.Ship].Class}")) yield return i;
            Check("not one thing for ever while there are others", began < 3.2f * most, $"{now.What} of {now.Ship} for {began:0.0} s"); if (now.What == "first shells") firstShells = true;
            var cam = _c.Scene.Cam.GlobalPosition; Check("never in a rock", rocks.All(r => cam.DistanceTo(r.At) > r.R), $"{cam}"); if (_c.Eye.Rides) continue; if (age < 5) foreach (var o in _c.Scene.Ships) if (o.Index != now.Ship && o.Index != now.With && _c.ToSee(o.Index)) near1 = Math.Min(near1, cam.DistanceTo(o.Flight.Pose(_c.Clock).Origin) / o.Long); if (near1 < 0.75f && !close) { close = true; Check("the camera stands beside no ship that it does not show", false, $"{now.What} of {_c.Log.Ships[now.Ship].Class} at {_c.Clock:0} s: {near1:0.00} lengths"); } var at = Spot(now.Ship); bool inside = at.X > 0 && at.Y > 0 && at.X < Size.X && at.Y < Size.Y; lost = inside ? 0 : lost + Dt; Check("what it shows is in the picture", lost < 0.5f, $"{now.What} of {_c.Log.Ships[now.Ship].Class} at {at}, for {lost:0.0} s");
            var p = _c.Scene.Ships[now.Ship].Flight.Place(_c.Clock); bool hidden = rocks.Any(r => { var d = p - cam; float t = Math.Clamp((r.At - cam).Dot(d) / d.LengthSquared(), 0, 1); return t < 0.97f && (cam + d * t).DistanceTo(r.At) < r.R * 0.8f && p.DistanceTo(r.At) > r.R; }); behind = hidden ? behind + Dt : 0; Check("no rock before it for long", behind < 5, $"{now.What} of {_c.Log.Ships[now.Ship].Class} for {behind:0.0} s");
            if (now.What == "breaks" && !_c.Eye.Rides) broke.Add(now.Ship); foreach (var d in _c.Log.Deaths.Where(d => d.At < _c.Clock - 8 && d.At > _c.Clock - 8.5f && _c.Log.Ships[d.Ship].Length > 600).ToArray()) if (rested > rests + 12 && told.Add(d.Ship)) Check("a great ship that breaks is seen", broke.Contains(d.Ship) || _c.Log.Deaths.Any(o => o.Ship == now.Ship && Math.Abs(o.At - d.At) < 12), $"the {_c.Log.Ships[d.Ship].Class} at {d.At:0}, seen is {now.What} of {_c.Log.Ships[now.Ship].Class}");
            if ((nextHand -= Dt) < 0) { nextHand = Any(30, 60); var before = (_c.Eye.Look, _c.Eye.Across); foreach (int i in Go(() => new Vector2(Any(200, Size.X - 200), Any(200, Size.Y - 200)), 0.1f)) yield return i; yield return 0; Check("a movement takes the camera", !_c.Films, ""); foreach (int i in Wait(0.5f)) yield return i; Check("and it stands where it was", (_c.Eye.Look - before.Look).Length() < 400, $"{(_c.Eye.Look - before.Look).Length():0} m"); went += 0.6f; }
        }
        foreach (string s in shots) GD.Print("     " + s); if (!close) Check("the camera stands beside no ship that it does not show", true, ""); GD.Print($"     nearest to a ship that it does not show: {near1:0.00} of its lengths"); Check("it has filmed", filmed && shots.Count > 5, $"{shots.Count} shots"); if (_c.Log.Map == "night") Check("every third one from higher up, so that the ground is seen", Math.Abs(high - shots.Count / 3f) < 2, $"{high} of {shots.Count}"); else Check("only over Night Side from higher up", high == 0, $"{high}"); if (F("first", 0) > 0) Check("the first shells", firstShells, "");
    }
}
