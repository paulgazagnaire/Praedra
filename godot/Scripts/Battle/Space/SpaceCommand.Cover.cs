using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Cover beside a rock (70-the-battle-screen, C3): the place of a move snaps beside it, the part of the ship that the rock covers is hatched, and the word at the pointer says from whom. Whether a shot gets there is
// the rules' business (FireLines); this only looks where a rock lies between the two, also when the enemy is still far away.
public partial class SpaceCommand
{
    const float CoverFrom = 400, CoverMost = 2500, CoverWide = 0.5f, CoverOff = 100; // metres: so near to a rock the place snaps; further than this it does not move; as in the rules' own placing it lies 100 m further off than it must; a rock hides a ship that is at most twice as long as the rock is wide
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    static (Vector2 At, float R) Flat(Rules.Circle c) => (Flat(SpaceLog.Place(c.X, c.Y)), c.R / 1000f);

    /// <summary>The place beside the rock that lies there: the nearest one, or with the pointer on the rock itself the one behind it, out of sight of the nearest enemy that is known. No rock near that could hide this ship: the place itself.</summary>
    Vector3 Snug(int ship, Vector3 goal)
    {
        if (_view.Ship(ship) is not { } s) return goal; var p = Flat(goal); (Vector2 At, float R)[] rock = null; (Vector2 At, float R) by = default; float near = CoverFrom;
        foreach (var shape in _view.Scene.Rocks) { var all = shape.Circles.Select(Flat).ToArray(); if (Across(all) < s.Class.LengthMm / 1000f * CoverWide) continue; foreach (var c in all) if (p.DistanceTo(c.At) - c.R is var d && d < near) { near = d; rock = all; by = c; } }
        if (rock == null) return goal; var from = by.At; var way = p - by.At;
        if (near < 0 && Known().OrderBy(k => Flat(k.At).DistanceTo(p)).Select(k => (Vector3?)k.At).FirstOrDefault() is { } foe) { from = rock.Aggregate(Vector2.Zero, (a, c) => a + c.At) / rock.Length; way = from - Flat(foe); }
        if (way.LengthSquared() < 1) return goal; way = way.Normalized(); float room = s.Class.RockRoomMm / 1000f + CoverOff, far = 0; var rooms = _view.Scene.RockCircles.Select(Flat).ToArray(); bool moved = true;
        while (moved && far < 20000) { moved = false; foreach (var c in rooms) { var a = from + way * far - c.At; float r = c.R + room; if (a.LengthSquared() >= r * r) continue; float along = a.Dot(way); far += -along + MathF.Sqrt(Math.Max(0, along * along - a.LengthSquared() + r * r)) + 0.5f; moved = true; } } // out along that line until there is room beside every rock
        var to = from + way * far; return to.DistanceTo(p) > CoverMost || to.Length() > Scene.Radius - 5 ? goal : new Vector3(to.X, goal.Y, to.Y);
        static float Across((Vector2 At, float R)[] all) => Math.Max(all.Max(c => c.At.X + c.R) - all.Min(c => c.At.X - c.R), all.Max(c => c.At.Y + c.R) - all.Min(c => c.At.Y - c.R));
    }

    /// <summary>The enemies with guns he knows of: where they are, or where they were seen last.</summary>
    IEnumerable<(int Id, Vector3 At)> Known() => _view.Ships.Where(e => e.Side != Side && !e.Class.Batteries.IsDefaultOrEmpty).Select(e => (e.Id, _s.Ships[e.Id].Flight.Place(_clock))).Concat(_view.Marks.Where(m => !m.Class.Batteries.IsDefaultOrEmpty && _view.Ship(m.Id) == null).Select(m => (m.Id, Place(m.Motion))));

    (int Ship, Vector2 At, int Nose, int Tick) _coverFor; int[] _coverOf = []; int _coverKnown; readonly List<(Vector3 A, Vector3 B)> _hatch = new(); float _hatchPixel;
    /// <summary>For the check: from whom the place under the pointer is covered, and how many strokes show it.</summary>
    public (int[] From, int Strokes) Cover => (_coverOf, _hatch.Count);

    /// <summary>For the check: the place that would be ordered, where the rules let the way end, and the words at the pointer.</summary>
    public Vector3? Goal => _want.Length == 1 && _want[0] is { Kind: Rules.SpaceOrderKind.Move, Points: { IsEmpty: false } to } ? SpaceLog.Place(to[^1].X, to[^1].Y) : null;
    public Vector3? WayEnds => _shown?.Ways is { Length: 1 } ways && ways[0] is { Plan: { } plan, Ahead: 0 } w && _want.Length == 1 && Same(w.Order, _want[0]) ? Place(plan.Rest) : null;
    public string WaySays => _shown?.Ways is { Length: 1 } w ? $"searching {w[0].Searching}, ahead {w[0].Ahead}, there in {(w[0].Plan?.Arrive ?? 0) - _view.Tick} ticks, asked at {w[0].Tick} of {_view.Tick}" : "";
    public bool TagShows => _tag.On; public Rules.SpaceOrder NewestOf(int ship) => OrderOf(ship);
    public string TagSays => AtPointer() is { } t ? $"{t.Verb} {t.Word}".Trim() : "";
    public Vector3 OnGround(Vector2 p) => Ground(p);

    /// <summary>The part of a hull at its goal that a rock hides from an enemy, hatched. Nothing in the open field.</summary>
    void DrawCover(int ship, Vector3 at, float nose)
    {
        var k = _s.Ships[ship].Kind; var here = (ship, (Flat(at) / 5).Round(), Mathf.RoundToInt(nose), _view.Tick); float pixel = Pixel();
        if (here != _coverFor || Math.Abs(pixel / _hatchPixel - 1) > 0.05f)
        {
            _coverFor = here; _hatchPixel = pixel; _hatch.Clear(); _coverOf = []; var rocks = _view.Scene.RockCircles.Select(Flat).ToArray(); float half = k.Length / 2; if (!rocks.Any(r => r.At.DistanceTo(Flat(at)) < r.R + half + CoverFrom)) return;
            var bow = Ahead(nose); var known = Known().OrderBy(f => f.At.DistanceTo(at)).ToArray(); _coverKnown = known.Length; bool Hidden(Vector3 foe, Vector3 p) => rocks.Any(r => Between(Flat(foe), Flat(p), r.At) < r.R);
            _coverOf = known.Where(f => new[] { -0.45f, 0, 0.45f }.All(x => Hidden(f.At, at + bow * (k.Length * x)))).Select(f => f.Id).ToArray(); if (_coverOf.Length == 0) return; var foes = known.Where(f => _coverOf.Contains(f.Id)).Select(f => f.At).ToArray();
            var hull = SpaceOutline.Of(k, Pose(at, nose), Towards(at)); float step = 7 * pixel, left = 0; for (int i = 0; i < hull.Length; i++)
            {
                Vector3 a = hull[i], b = hull[(i + 1) % hull.Length]; float length = a.DistanceTo(b); for (; left < length; left += step)
                {
                    var p = a.Lerp(b, left / Math.Max(1e-3f, length)); var spine = at + bow * Math.Clamp((p - at).Dot(bow), -half, half); var inward = spine - p; inward.Y = 0; float deep = inward.Length(); if (deep < 1e-2f || !foes.Any(f => (f - p).Dot(-inward) > 0 && Hidden(f, p))) continue;
                    inward /= deep; float cut = Math.Min(deep * 0.8f, 13 * pixel); _hatch.Add((p, p + (inward + bow * 0.7f) * cut));
                }
                left -= length;
            }
        }
        foreach (var (a, b) in _hatch) _over.Line(a, b, White * 0.55f, 1.3f);
    }

    /// <summary>"Cover from the Rake", when the place he points at is hidden from an enemy he knows of.</summary>
    string CoverWords()
    {
        if (_ghosts.Count != 1 || _coverOf.Length == 0 || _coverFor.Ship != _ghosts[0].Ship) return null; int n = _coverOf.Length; return n > 1 && n == _coverKnown ? $"Cover from all {n}" : $"Cover from the {_log.Ships[_coverOf[0]].Class}{(n > 1 ? $" and {n - 1} more" : "")}";
    }
}
