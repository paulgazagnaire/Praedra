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
    const float CoverFrom = 400, CoverMost = 2500, CoverWide = 0.5f, CoverOff = 100, FacesHim = -0.3f; // metres: so near to a rock the place snaps; further than this it does not move; as in the rules' own placing it lies 100 m further off than it must; a rock hides a ship that is at most twice as long as the rock is wide; (no metres) which part of the hull looks at the enemy: with the bow to him both sides do, just not
    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
    static (Vector2 At, float R) Flat(Rules.Circle c) => (Flat(SpaceLog.Place(c.X, c.Y)), c.R / 1000f);

    /// <summary>The place beside the rock that lies there: the nearest one, or with the pointer on the rock itself the one behind it, out of sight of the enemy this ship has to fear most. No rock near that could hide this ship: the place itself. nose: behind a rock that is too narrow for its broadside, bow and stern would stick out on both sides, so it turns its bow to that enemy.</summary>
    Vector3 Snug(int ship, Vector3 goal, out int? nose)
    {
        nose = null; _hides = (ship, -1); _snugBy = Vector3.Zero; Vector3? feared = null;
        if (_view.Ship(ship) is not { } s) return goal; var p = Flat(goal); (Vector2 At, float R)[] rock = null; (Vector2 At, float R) by = default; float near = CoverFrom;
        foreach (var shape in _view.Scene.Rocks) { var all = shape.Circles.Select(Flat).ToArray(); if (Across(all) < s.Class.BoxLengthMm / 1000f * CoverWide) continue; foreach (var c in all) if (p.DistanceTo(c.At) - c.R is var d && d < near) { near = d; rock = all; by = c; } }
        if (rock == null || near >= 0) return goal; /* under the pointer itself (order 171): the rules lay it alongside the rock as near to that as its hull has room (order 216) */ var from = by.At; var way = p - by.At;
        if (near < 0 && Feared(ship, goal).Select(k => ((int Id, Vector3 At)?)(k.Id, k.At)).FirstOrDefault() is (int id, { } foe)) { _hides = (ship, id); feared = foe; from = rock.Aggregate(Vector2.Zero, (a, c) => a + c.At) / rock.Length; way = from - Flat(foe); }
        if (feared == null || way.LengthSquared() < 1) return goal; /* nobody to hide from: alongside the rock, where the rules find room for its hull (order 216) */ way = way.Normalized(); float room = s.Class.RockRoomMm / 1000f + CoverOff, far = 0; var rooms = _view.Scene.RockCircles.Select(Flat).ToArray(); bool moved = true;
        while (moved && far < 20000) { moved = false; foreach (var c in rooms) { var a = from + way * far - c.At; float r = c.R + room; if (a.LengthSquared() >= r * r) continue; float along = a.Dot(way); far += -along + MathF.Sqrt(Math.Max(0, along * along - a.LengthSquared() + r * r)) + 0.5f; moved = true; } } // out along that line until there is room beside every rock
        var to = from + way * far; if (to.DistanceTo(p) > CoverMost || to.Length() > Scene.Radius - 5) return goal; var place = new Vector3(to.X, goal.Y, to.Y);
        if (feared is { } fear) { var side = way.Orthogonal() * (s.Class.BoxLengthMm / 1000f * 0.45f); if (!new[] { to - side, to + side }.All(end => rooms.Any(r => Between(Flat(fear), end, r.At) < r.R))) nose = Facing(place, fear); }
        _snugBy = place - goal; return place;
        static float Across((Vector2 At, float R)[] all) => Math.Max(all.Max(c => c.At.X + c.R) - all.Min(c => c.At.X - c.R), all.Max(c => c.At.Y + c.R) - all.Min(c => c.At.Y - c.R));
    }

    /// <summary>The enemies with guns he knows of: where they are, or where they were seen last.</summary>
    IEnumerable<(int Id, Vector3 At)> Known() => _view.Ships.Where(e => e.Side != Side && !e.Class.Batteries.IsDefaultOrEmpty).Select(e => (e.Id, _s.Ships[e.Id].Flight.Place(_clock))).Concat(_view.Marks.Where(m => !m.Class.Batteries.IsDefaultOrEmpty && _view.Ship(m.Id) == null).Select(m => (m.Id, Place(m.Motion))));

    (int Ship, int Foe) _hides = (-1, -1); // whom the pointer on a rock hides from
    const float Soon1 = 30; // seconds: whoever can fire at the ship within so long counts before everybody else (order 105)
    /// <summary>The same, the one first from which this ship has to hide at that place: of those who can fire at it within half a minute the one whose guns hurt it most, heavy ones before all others, and then the nearest. A Rake with heavy guns counts before a Wasp next door.</summary>
    IEnumerable<(int Id, Vector3 At, bool Hurts)> Feared(int ship, Vector3 at)
    {
        if (_view.Ship(ship) is not { } me) return []; var here = _s.Ships[ship].Flight.Place(_clock); return Known().Select(k =>
        {
            var c = _view.Ship(k.Id)?.Class ?? _view.Marks.First(m => m.Id == k.Id).Class; float far = Math.Min(k.At.DistanceTo(here), k.At.DistanceTo(at)); bool soon = far - c.LongReachMm / 1000f <= Rules.Flight.TopSpeed(c, 0) / 1e5f * Soon1; float heavy = soon ? Harm(c, true) : 0, all = soon ? Harm(c, false) : 0; return (k.Id, k.At, Hurts: all > 0, Heavy: heavy, All: all, Far: far);
        }).OrderByDescending(f => f.Heavy).ThenByDescending(f => f.All).ThenBy(f => f.Far).ThenBy(f => f.Id).Select(f => (f.Id, f.At, f.Hurts));
        // what its strongest side fires in a second at this ship; its close-in guns are no danger to an armoured hull, and to nobody before the others. rule: m7-space-battle §12.10
        float Harm(Rules.SpaceClass c, bool heavy) => c.Batteries.Where(b => heavy ? b.Gun == Rules.GunKind.Heavy : b.Gun != Rules.GunKind.Ciws).GroupBy(b => b.Arc).Select(g => g.Sum(b => b.ShotMilli * b.Turns.Length / (float)Math.Max(1, b.ReloadTicks))).DefaultIfEmpty(0).Max();
    }

    (int Ship, Vector2 At, int Nose, int Tick) _coverFor; int[] _coverOf = []; int _coverKnown, _coverNot = -1; /* the one that hurts most, when just that one sees the ship there */ readonly List<(Vector3 A, Vector3 B)> _hatch = new(); float _hatchPixel;
    /// <summary>For the check: from whom the place under the pointer is covered, and how many strokes show it.</summary>
    public (int[] From, int Strokes) Cover => (_coverOf, _hatch.Count); public int CoverNot => _coverNot; public (Vector3 At, float Nose) GhostNow => _ghosts.Count > 0 ? (_ghosts[0].At, _ghosts[0].Nose) : default;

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
            _coverFor = here; CoverAt = at; _hatchPixel = pixel; _hatch.Clear(); _coverOf = []; _coverNot = _coverBy = -1; var rocks = _view.Scene.RockCircles.Select(Flat).ToArray(); float half = k.Length * SpaceShipSize.Share / 2; rocks = Array.FindAll(rocks, r => r.At.DistanceTo(Flat(at)) < r.R + half + CoverFrom).Length > 0 ? rocks : []; var hulls = Hulls(ship, at); if (rocks.Length + hulls.Length == 0) return;
            var bow = Ahead(nose); var known = Feared(ship, at).OrderBy(f => ship == _hides.Ship && f.Id == _hides.Foe ? 0 : 1).ToArray(); /* first the one for whose sake the place was chosen */ _coverKnown = known.Length; bool Hidden(Vector3 foe, Vector3 p) => Stone(foe, p) || hulls.Any(h => Stops(h.Id, foe, p)); bool Stone(Vector3 foe, Vector3 p) => rocks.Any(r => Between(Flat(foe), Flat(p), r.At) < r.R);
            _coverOf = known.Where(f => new[] { -0.45f, 0, 0.45f }.All(x => Hidden(f.At, at + bow * (half * 2 * x)))).Select(f => f.Id).ToArray(); if (_coverOf.Length == 0) return; if (known[0].Hurts && !_coverOf.Contains(known[0].Id)) _coverNot = known[0].Id; var foes = known.Where(f => _coverOf.Contains(f.Id)).Select(f => f.At).ToArray(); var first = known.First(f => f.Id == _coverOf[0]).At; if (rocks.Length == 0) _coverBy = hulls.Where(h => Stops(h.Id, first, at)).Select(h => h.Id).FirstOrDefault(-1);
            var hull = SpaceOutline.Of(k, Pose(at, nose), Towards(at)); float step = 7 * pixel, left = 0; for (int i = 0; i < hull.Length; i++)
            {
                Vector3 a = hull[i], b = hull[(i + 1) % hull.Length]; float length = a.DistanceTo(b); for (; left < length; left += step)
                {
                    var p = a.Lerp(b, left / Math.Max(1e-3f, length)); var spine = at + bow * Math.Clamp((p - at).Dot(bow), -half, half); var inward = spine - p; inward.Y = 0; float deep = inward.Length(); if (deep < 1e-2f || !foes.Any(f => (f - p).Normalized().Dot(-inward / deep) > FacesHim && Hidden(f, p))) continue;
                    inward /= deep; float cut = Math.Min(deep * 0.8f, 13 * pixel); _hatch.Add((p, p + (inward + bow * 0.7f) * cut));
                }
                left -= length;
            }
        }
        foreach (var (a, b) in _hatch) _over.Line(a, b, White * (0.55f * Mathf.SmoothStep(0.5f, 0.9f, _calm)), 1.3f);
    }

    int _coverBy = -1; const float BigEnough = 0.7f; /// <summary>For the check: the friend whose hull is the cover, -1: a rock, or none.</summary>
    public int CoverBy => _coverBy; /// <summary>For the check: the place it was reckoned for. Not anew for every metre the ghost glides.</summary>
    public Vector3 CoverAt { get; private set; }
    /// <summary>The friends whose hull can cover this ship there: a shell strikes the first one on its way. rule: m7-space-battle §12.15 (order 162). As long as most of it, near that place, and not one that is told to go somewhere else with it.</summary>
    Rules.ShipView[] Hulls(int ship, Vector3 at) => !_view.Data.Params.RealShells ? [] : Own().Where(s => s.Id != ship && !_chosen.Contains(s.Id) && _log.Ships[s.Id].Length >= _log.Ships[ship].Length * BigEnough && _s.Ships[s.Id].Flight.Place(_clock).DistanceTo(at) < CoverMost + _log.Ships[s.Id].Length / 2).OrderByDescending(s => _log.Ships[s.Id].Length).ThenBy(s => s.Id).ToArray();
    /// <summary>Whether the line between these two goes through the hull of that friend, as it lies now.</summary>
    bool Stops(int friend, Vector3 from, Vector3 to)
    {
        if (_view.Ship(friend)?.Class is not { } hull) return false; var pose = _s.Ships[friend].Flight.Pose(_clock); var turn = pose.Basis.Orthonormalized().Transposed(); Vector3 a = turn * (from - pose.Origin), d = turn * (to - pose.Origin) - a; float begins = 0, ends = 1;
        foreach (var (p, way, half) in new[] { (a.X, d.X, hull.BoxWidthMm / 2000f), (a.Z, d.Z, hull.BoxLengthMm / 2000f) }) { if (Math.Abs(way) < 1e-3f) { if (Math.Abs(p) > half) return false; continue; } float one = (-half - p) / way, two = (half - p) / way; begins = Math.Max(begins, Math.Min(one, two)); ends = Math.Min(ends, Math.Max(one, two)); }
        return begins <= ends;
    }

    /// <summary>"Cover from the Rake", when the place he points at is hidden from an enemy he knows of; "Cover from the Wasp, not the Rake", when it is not hidden from the one that would hurt most; "Covered by the Edict", when no rock does it but a friend who lies between.</summary>
    string CoverWords()
    {
        if (_ghosts.Count != 1 || _coverOf.Length == 0 || _coverFor.Ship != _ghosts[0].Ship) return null; int n = _coverOf.Length; if (_coverBy >= 0) return $"Covered by the {_log.Ships[_coverBy].Class}{(_coverNot >= 0 ? $", not from the {_log.Ships[_coverNot].Class}" : "")}"; return n > 1 && n == _coverKnown ? $"Cover from all {n}" : $"Cover from the {_log.Ships[_coverOf[0]].Class}{(_coverNot >= 0 ? $", not the {_log.Ships[_coverNot].Class}" : n > 1 ? $" and {n - 1} more" : "")}";
    }
}
