using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// The view of a place (order 208): --space-trial view setup=white-lie at=2,sight,130,whole (sight: when the first enemy comes into sight; whole: the whole field at that moment; turned=2: Q pressed twice first) : the same battle at the same moments, led by the plain leader, the view as the game leads it; how large every ship is in it, how flat its circle lies, how many metres a pixel is worth there, and whether the pointer finds each ship.
public partial class SpaceFilm
{
    IEnumerable<int> Views()
    {
        foreach (int i in Fresh(_c.Setup, (ulong)F("seed", 1), true, false)) yield return i; _c.StopsForDying = false; for (int n = 0; n < (int)F("turned", 0); n++) { Hit(Key.Q); foreach (int i in Wait(2)) yield return i; } int moment = 0, asked = 0, found = 0, near = 0, pairs = 0; double off = 0;
        foreach (string when in Opt("at", "70,130").Split(','))
        {
            bool whole = when == "whole", sight = when == "sight"; float at = whole || sight ? -1 : float.Parse(when, System.Globalization.CultureInfo.InvariantCulture); while (View.Result == null && (sight ? !View.Ships.Any(s => s.Side != View.Side) : _c.Clock < at)) { yield return 0; if (_c.Paused) Hit(Key.Space); } if (whole) { Hit(Key.O); foreach (int i in Wait(1.5f)) yield return i; } if (View.Result != null) break; if (!_c.Paused) Hit(Key.Space); yield return 0; foreach (int i in Choose(Mine().OrderByDescending(s => _c.Log.Ships[s].Length).First())) yield return i; foreach (int i in Wait(1.2f)) yield return i; moment++;
            var cam = _c.Scene.Cam; float half = Mathf.Tan(Mathf.DegToRad(cam.Fov / 2)); GD.Print($"     {_c.Clock:0} s, across {_c.Eye.Across:0} m, looks at {_c.Eye.Look:0}, down {_c.Eye.Slant:0}, lens {cam.Fov:0}; it is on its way to {_c.HeadsFor}"); var boxes = new List<(int Ship, Rect2 Box)>(); int ships = 0;
            foreach (var s in View.Ships.OrderBy(s => s.Id))
            {
                var place = _c.Scene.Ships[s.Id].Node.Position; float deep = (cam.Position - place).Dot(cam.Basis.Z), metre = 2 * half * deep / Size.Y, flat = cam.Position.Y / deep; var p = cam.UnprojectPosition(place); bool seen = new Rect2(Vector2.Zero, Size).HasPoint(p) && !_c.Covered(p); ships++; if (!seen) { GD.Print($"     {_c.Log.Ships[s.Id].Class}: outside or under a panel"); continue; }
                near++; float across = _c.Log.Ships[s.Id].Length / metre; var hull = SpaceOutline.Of(_c.Scene.Ships[s.Id].Kind, _c.Scene.Ships[s.Id].Node.Transform, cam.Position - place).Select(q => cam.UnprojectPosition(q)).ToArray(); var box = new Rect2(hull[0], Vector2.Zero); foreach (var q in hull) box = box.Expand(q); boxes.Add((s.Id, box)); var field = place with { Y = 0 }; var there = _c.FieldAt(cam.UnprojectPosition(field)); off = Math.Max(off, new Vector2(there.X - place.X, there.Z - place.Z).Length()); foreach (int i in Go(() => p, 0.1f)) yield return i; yield return 0; asked++; bool on = _c.Pointed == s.Id; if (on) found++;
                GD.Print($"     {(s.Side == View.Side ? "own" : "foe")} {_c.Log.Ships[s.Id].Class}: {across:0} pixels long, drawn {box.Size.X:0} x {box.Size.Y:0}, circle {flat * 100:0} of 100 high, a pixel {metre:0.0} m across and {metre / flat:0.0} m away, {deep:0} m off, {(on ? "found" : $"the pointer finds {_c.Pointed}")}");
            }
            int over = boxes.Sum(a => boxes.Count(b => b.Ship > a.Ship && a.Box.Intersects(b.Box))); pairs += over; GD.Print($"     {ships} ships, {boxes.Count} free in the picture, {over} pairs of hulls one before the other"); foreach (int i in Go(() => new Vector2(Size.X * 0.5f, 90), 0.1f)) yield return i; GD.Print("     written over it, in 100ths of the picture: " + string.Join("; ", _c.Shades().Where(r => r.HasArea()).Select(r => $"{r.Position.X * 100 / Size.X:0} to {r.End.X * 100 / Size.X:0} wide, {r.Position.Y * 100 / Size.Y:0} to {r.End.Y * 100 / Size.Y:0} high"))); foreach (int i in Keep($"view-{_c.Setup}-{moment}")) yield return i; Hit(Key.Space); foreach (int i in Wait(1)) yield return i; foreach (int i in Keep($"view-{_c.Setup}-{moment}-runs")) yield return i; // in its colours
        }
        var sky = new Vector2(Size.X * 0.42f, Size.Y * 0.15f); if (View.Result == null && _c.Scene.Cam.ProjectRayNormal(sky).Y > -0.05f) // over the horizon: a click there means the edge of the field straight under it
        {
            if (!_c.Paused) Hit(Key.Space); yield return 0; foreach (int i in Choose(Mine().OrderByDescending(s => _c.Log.Ships[s].Length).First())) yield return i; foreach (int i in Go(() => sky, 0.3f)) yield return i; foreach (int i in Wait(1)) yield return i; var at = _c.FieldAt(sky); float beside = Math.Abs(_c.Scene.Cam.UnprojectPosition(at).X - sky.X); int given = _c.Given; foreach (int i in Keep($"view-{_c.Setup}-sky")) yield return i; foreach (int i in Click(MouseButton.Right)) yield return i; foreach (int i in Wait(0.5f)) yield return i;
            Check("a click over the horizon means the edge of the field under it", beside < Size.X / 100 /* the camera looks down, so the line on the field under a point of the sky does not run quite upright in the picture */ && at.Length() < View.Scene.RadiusMm / 1000f + 1 && _c.Given > given, $"{at.Length():0} m from the middle, {beside:0.0} points beside, {_c.Given - given} orders");
        }
        GD.Print($"     {near} in the picture, {found} of {asked} found by the pointer, {pairs} pairs over one another, a click lands at most {off:0.0} m off"); Check("the battle has such moments", moment > 0, ""); Check("the pointer finds the ships", found == asked, $"{found} of {asked}");
    }
}
