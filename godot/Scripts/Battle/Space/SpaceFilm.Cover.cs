using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The check of cover beside a rock (70-the-battle-screen, C3): --space-trial cover setup=the-convoy
public partial class SpaceFilm
{
    /// <summary>The pointer on a rock and beside it, for every ship: the place lies clear of every rock and near it, the rules fly there and nowhere else, and whoever the word at the pointer calls hidden from has no line to bow, middle or stern.</summary>
    IEnumerable<int> CoverTrial()
    {
        while (!_c.Raised || _c.Opening) { if (_c.Raised) Hit(Key.Escape); foreach (int i in Wait(0.3f)) yield return i; } if (_c.Paused) Hit(Key.Space); for (int k = 0; k < 3 && !Foes().Any(); k++) { if (_c.Paused) Hit(Key.Space); foreach (int i in Wait(1)) yield return i; } if (!_c.Paused) Hit(Key.Space); yield return 0;
        int behind = 0, beside = 0, hid = 0, seconds = 0, holes = 0, feared = 0, other = 0, from1 = 0; for (int n = 0; n < 40 && View.Result == null; n++)
        {
            var mine = Mine().ToArray(); if (mine.Length == 0) break; int own = mine[n % mine.Length]; var me = View.Ship(own).Class; foreach (int i in Choose(own)) yield return i; var rocks = View.Scene.Rocks.Where(r => Wide(r) >= me.LengthMm / 1000f * 0.6f).ToArray(); if (rocks.Length == 0) { Check("there are rocks to hide behind", false, me.Name); break; }
            var circle = rocks[_dice.RandiRange(0, rocks.Length - 1)].Circles is var all ? all[_dice.RandiRange(0, all.Length - 1)] : default; var at = SpaceLog.Place(circle.X, circle.Y); float r = circle.R / 1000f; bool on = n % 2 == 0; var way = Vector2.FromAngle(Any(0, Mathf.Tau)); var spot = at + new Vector3(way.X, 0, way.Y) * (on ? r * Any(0, 0.8f) : r + Any(20, 350));
            Over(at, Any(5000, 9000), 0); yield return 0; yield return 0; foreach (int i in Go(() => Spot2(spot), 0.2f)) yield return i; if (_c.Covered(_at) || _c.Nearest(_at) >= 0) continue; foreach (int i in Wait(0.8f)) yield return i; if (_c.Goal is not { } goal) { if (_c.Refused == null) Check("a way is asked for", false, $"{me.Name} at {spot}"); continue; }
            float room = View.Scene.RockCircles.Min(c => goal.DistanceTo(SpaceLog.Place(c.X, c.Y)) - c.R / 1000f) - me.RockRoomMm / 1000f; bool snapped = goal.DistanceTo(_c.OnGround(_at)) > 1; string where = $"{me.Name}, {(on ? "on" : "beside")} the rock at ({at.X:0},{at.Z:0}) r {r:0}, pointer ({spot.X:0},{spot.Z:0}), place ({goal.X:0},{goal.Z:0}), {room:0} m to spare";
            if (snapped) { if (on) behind++; else beside++; Check("beside the rock, with room", room is >= 0 and < 160, where); if (_c.WayEnds is { } rest && !Mine().Any(m => m != own && (Near(_c.Scene.Ships[m].Flight.Place(_c.Clock)) || View.Ship(m).Plan is { } p && Near(SpaceLog.Place(p.Rest.Xmm, p.Rest.Ymm))))) /* a friend that lies there or goes there keeps its place */ { if (rest.DistanceTo(goal) is > 200 and < 6000) { holes++; continue; } /* a hole that no way leads into for this ship: the rules take the nearest place outside (section 8 of the sheet) */ if (rest.DistanceTo(goal) >= 30 && Opt("keep", "") is { Length: > 0 } keep) _c.Host.Keep($"{keep}/cover-{n:00}.txt"); Check("the rules take it as it is", rest.DistanceTo(goal) < 30, $"{where}; the way ends at ({rest.X:0},{rest.Z:0}); the ship is at {_c.Scene.Ships[own].Flight.Place(_c.Clock)}, {_c.WaySays}"); } }
            var (from, strokes) = _c.Cover; string tag = _c.TagSays; if (snapped && on && Worst(own, spot) is >= 0 and var worst) { feared++; if (worst != Foes().Where(f => View.Ship(f).Class.Batteries.Length > 0).OrderBy(f => _c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(spot)).First()) other++; if (from.Contains(worst)) from1++; Check("the word names the one whose heavy guns are near", from.Length == 0 || (from.Contains(worst) ? tag.StartsWith($"Cover from the {_c.Log.Ships[worst].Class}") || tag.StartsWith("Cover from all") : tag.Contains($", not the {_c.Log.Ships[worst].Class}")), $"{tag}, worst {worst}, hidden from {string.Join(",", from)}; {where}"); } if (tag.EndsWith(" s") || tag.Contains(" s,")) seconds++; if (from.Length > 0 && snapped) { hid++; Check("the word says it", tag.StartsWith("Cover from"), $"{tag}; {where}"); Check("and the hatching shows it", strokes > 3, $"{strokes} strokes; {where}"); }
            if (Opt("shots", "") != "") foreach (int i in Keep($"cover-{n:00}")) yield return i; if (n % 6 == 5) { foreach (int i in Click(MouseButton.Right)) yield return i; Hit(Key.Space); foreach (int i in Wait(4)) yield return i; if (!_c.Paused) Hit(Key.Space); yield return 0; }
        }
        GD.Print($"     {behind} behind, {beside} beside, {hid} hidden from somebody, {seconds} with seconds, {holes} in a hole; {feared} times on a rock with heavy guns near, {other} times it was not the nearest enemy, hidden from it {from1} times"); if (F("heavy", 0) > 0) Check("it hides from the one whose heavy guns are near", feared > 3 && other > 0 && from1 >= feared * 0.8f, $"{from1} of {feared}, {other} times not the nearest"); Check("hardly ever a hole", holes * 4 < behind + beside, $"{holes} of {behind + beside}"); Check("enough was tried", behind >= 5 && beside >= 5 && hid >= 3, $"{behind} behind, {beside} beside, {hid} hidden");
        // the one that can fire heavy shells at it within half a minute, or -1; the strongest, then the nearest
        int Worst(int own, Vector3 spot) => Foes().Select(f => (Id: f, View.Ship(f).Class, Off: Math.Min(_c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(spot), _c.Scene.Ships[f].Flight.Place(_c.Clock).DistanceTo(_c.Scene.Ships[own].Flight.Place(_c.Clock))))).Where(f => f.Class.Batteries.Any(b => b.Gun == Rules.GunKind.Heavy) && f.Off < f.Class.LongReachMm / 1000f + Rules.Flight.TopSpeed(f.Class, 0) / 1e5f * 29).OrderByDescending(f => f.Class.Batteries.Where(b => b.Gun == Rules.GunKind.Heavy).GroupBy(b => b.Arc).Max(g => g.Sum(b => b.ShotMilli * b.Turns.Length / (float)b.ReloadTicks))).ThenBy(f => f.Off).Select(f => f.Id).FirstOrDefault(-1);
        bool Near(Vector3 p) => _c.Goal is { } g && g.DistanceTo(p) < 1500;
        static float Wide(Rules.SpaceShape s) => Math.Max(s.Circles.Max(c => c.X + c.R) - s.Circles.Min(c => c.X - c.R), s.Circles.Max(c => c.Y + c.R) - s.Circles.Min(c => c.Y - c.R)) / 1000f;
        Vector2 Spot2(Vector3 p) => _c.Scene.Cam.UnprojectPosition(p);
    }
}
