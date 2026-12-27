using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The way in (57-played-by-hand, point 3; 65-first-fight-without-fighters, C1 and C2): the picture opens on the player's ships, glides to every place where enemies come out of the Deep, the biggest ship first, and then back until it holds all of it: his ships and every one
// of those places. Any key or click goes there at once. The battle stands still all the while.
public partial class SpaceCommand
{
    /// <summary>The checks that begin with an order switch it off.</summary>
    public bool Opens = true;
    const float SeesOurs = 0.7f, Crosses = 1.1f, SeesPlace = 1.05f, SeesOnly = 2.2f, Home = 1.4f, Hurries = 0.6f, RingsFrom = 0.6f, Staggers = 0.12f; // seconds: on the player's ships, from place to place, at a place, at the only one, to the last picture, there after a click; how long before the camera arrives the first ring opens, from one ring to the next
    const float OnePlace = 4000; // metres: enemies that come out nearer to one another than this are one place
    float _open = -1, _leaves; (Vector3 Look, float Across)? _home; bool _homewards; readonly List<(Rules.MarkView[] Of, Vector3 Look, float Across, float There, float Leaves)> _places = new(); int _place, _saidPlaces; Rules.MarkView[] _comes = [];
    /// <summary>It is going on: neither lists nor orders yet.</summary>
    public bool Opening => _open >= 0;
    float _opened = -9; const float Lately = 0.35f; /// <summary>It has only just ended: a click or two fingers that were meant to skip it do nothing, nor does the key that has skipped it.</summary>
    bool TooLate => _real - _opened < Lately; float _slid = -9; // when the slide that began too soon was last felt: the rest of it does nothing either

    void OpenUp()
    {
        if (!Opens || Fought > 0 || _view.Tick > 0) return; if (_view.Marks.IsEmpty && !Chased) { FirstLook(); return; } _comes = _view.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).ToArray(); _open = 0; _homewards = false; _skippedBy = Key.None; _early.Clear(); _places.Clear(); _place = _saidPlaces = 0;
        float turn = Faces; foreach (var m in _comes) { var s = _s.Ships[m.Id]; s.Stands = Pose(Place(m.Motion), Deg(m.Motion.H)); s.Comes = -1; s.Goes = 1; }
        var left = _comes.ToList(); float at = SeesOurs; while (left.Count > 0)
        {
            var of = new List<Rules.MarkView> { left[0] }; left.RemoveAt(0); for (int i = 0; i < left.Count; i++) if (of.Any(m => Place(m.Motion).DistanceTo(Place(left[i].Motion)) < OnePlace)) { of.Add(left[i]); left.RemoveAt(i); i = -1; }
            var (look, across) = Around(of.Select(m => Place(m.Motion)).ToArray()); at += Crosses; _places.Add((of.ToArray(), look, across, at, at += _places.Count == 0 && left.Count == 0 ? SeesOnly : SeesPlace));
        }
        _leaves = at; turn = Hunts(); var ours = Around(Own().Select(s => _s.Ships[s.Id].Flight.Place(_clock)).ToArray()); _eye.Set(ours.Look, ours.Across, turn); _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn;
        (Vector3 Look, float Across) Around(Vector3[] all) { var mid = all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length; float across = Math.Clamp(all.Max(p => p.DistanceTo(mid)) * 3.8f + 2200, 4200, SpaceEye.Fighting); return (mid + new Vector3(0, 0, across * 0.05f).Rotated(Vector3.Up, Mathf.DegToRad(turn)), across); } // a little above the middle: names keep off the line at the lower edge
    }

    /// <summary>Nobody has been seen yet, so there is nothing to fly to: ten kilometres as ever, and as much more as it takes for every ship of the player to stand clear of what is written, with its ring and its name (the stones lead's stranger, 27 December: "the right-hand ship fades under the panel of the chosen ship").</summary>
    void FirstLook()
    {
        _panels = true; var own = Circles(Own().Select(s => s.Id).ToArray()); var at = Goal1.Length > 0 ? Frame([.. own, .. Goal1], (_eye.Look, _eye.Across), FirstMost, Blocks(), ShadeRoom) ?? Frame([.. own, .. Goal1], (_eye.Look, _eye.Across), FirstMost, Blocks()) : null; at ??= Frame(own, (_eye.Look, _eye.Across), FirstMost, Blocks(), ShadeRoom) ?? Frame(own, (_eye.Look, _eye.Across), FirstMost, Blocks()); _panels = false; if (at is not { } to) return; _eye.Set(to.Look, to.Across, _eye.Turn); _s.Look = _eye.Look; _s.Across = _eye.Across;
    }
    const float ShadeRoom = 90; /* like LeastRoom, 60 points of the picture: so far the shade of a panel reaches beyond it, and a ring that touches it is half gone (The Canyon: his Decree II) */ const float FirstMost = 15500; // metres across: farther out nobody can tell the ships apart (the Admiral, 26 December, 19:51)

    /// <summary>Who hunts stands at the lower edge of the picture and sees them run away upwards: so many degrees the view is turned for that. Everybody else looks as the place lies. rule: 69-the-big-night board, order 83, 11:18</summary>
    float Hunts()
    {
        if (!Chased || HuntsMe) return Faces; Vector3 Mid(bool his) => _view.Ships.Where(s => s.Side == Side == his).Select(s => Place(s.Motion)).DefaultIfEmpty().Aggregate(Vector3.Zero, (a, b) => a + b) / Math.Max(1, _view.Ships.Count(s => s.Side == Side == his));
        var way = Mid(false) - Mid(true); return way with { Y = 0 } == Vector3.Zero ? Faces : Mathf.RadToDeg(MathF.Atan2(-way.X, -way.Z));
    }

    /// <summary>The place that the fight is about, as big as what stands there: the first view shows it, free of what is written, when there is such a view. The Tabularium lay under the order buttons as Burn the Books opened (the Admiral, 27 December, 08:37).</summary>
    (Vector3 At, float Reach)[] Goal1 => Duty?.Place is { } p ? [(SpaceLog.Place(p.X, p.Y), p.ReachMm / 1000f * 0.3f)] : []; // three tenths of its reach: 840 m at the Tabularium, whose rock measures 811; 660 at the big wreck of Roll Call
    const float Outlined = 0.5f / RingWide, Farther = 1.12f; float _wider = 1; // the share of its ring that the hull alone takes; so many times as wide as the whole field the opening may end
    /// <summary>The nearest picture, from ten kilometres on, that holds the player's ships and every place where an enemy came out of the Deep, free of everything that is written; the whole field at most.</summary>
    (Vector3 Look, float Across) Opened()
    {
        var own = Own().Select(s => (At: _s.Ships[s.Id].Flight.Place(_clock) with { Y = 0 }, Reach: _s.Ships[s.Id].Long * RingWide)).ToArray(); var theirs = _comes.Select(m => (At: Place(m.Motion) with { Y = 0 }, Reach: m.Class.LengthMm / 1000f * RingWide))
            .Concat(_view.Ships.Where(s => s.Side != Side).Select(s => (At: _s.Ships[s.Id].Flight.Place(_clock) with { Y = 0 }, Reach: _s.Ships[s.Id].Long * RingWide))).ToArray(); // in a chase they are in sight from the start
        var whole = _eye.Whole; var from = (whole.Look.Lerp(own[0].At, 0.5f), SpaceEye.Fighting); var blocks = Places(true).ToArray(); var goal = Goal1; var found = (goal.Length > 0 ? Holds() : null); if (found == null) { goal = []; found = Holds(); } found ??= whole; _eye.Whole = whole; if (found == whole) _wider = 1; return found.Value;
        (Vector3 Look, float Across)? Holds() => Holds1(1, LeastRoom, 1) ?? Holds1(1, LeastRoom, Farther) ?? Holds1(Outlined, LeastRoom, 1) ?? Holds1(Outlined, 20, Farther) ?? Holds1(1, 10, 1);
        // a ship of the player's that would stand ten pixels from the buttons, in their shade, makes the picture a little wider than the whole field first; only then the outlines of the enemies who have come out of the Deep give up the room for their rings (Burn the Books: his Tender; The Convoy: the names of the two Bonds)
        (Vector3 Look, float Across)? Holds1(float theirs1, float enough, float wider) { _wider = wider; _eye.Whole = (whole.Look, whole.Across * wider); return Frame([.. own, .. goal, .. theirs.Select(t => (t.At, t.Reach * theirs1))], from, _eye.Whole.Across, blocks, enough); }
    }

    /// <summary>In every picture until the camera has come to its last view.</summary>
    void OpenOn(float dt)
    {
        if (!Opening) { if (_early.Count > 0) { var keys = _early.ToArray(); _early.Clear(); foreach (var k in keys) Does(k); } return; } _open += dt; if (_open > 0.2f) _home ??= Opened();
        for (int p = 0; p < _places.Count; p++) { var (of, _, _, there, leaves) = _places[p]; for (int i = 0; i < of.Length; i++) { var s = _s.Ships[of[i].Id]; s.Comes = _open - there + RingsFrom - i * Staggers; s.Goes = 1 - Mathf.SmoothStep(leaves + 0.5f, leaves + 1.1f, _open); } }
        if (_saidPlaces < _places.Count && _open >= _places[_saidPlaces].There + 0.3f) Say();
        if (!_homewards && _place < _places.Count && _open >= _places[_place].There - Crosses) { _eye.Go(look: _places[_place].Look, across: _places[_place].Across, takes: Crosses, arc: 0.35f); _place++; }
        if (!_homewards && _open >= _leaves) Homewards(Home); if (_homewards && _open >= _leaves + Home) Stop();
        void Stop() { _open = -1; _opened = _real; foreach (var m in _comes) _s.Ships[m.Id].Stands = null; }
    }
    /// <summary>One line of news for each place.</summary>
    void Say() { var of = _places[_saidPlaces++].Of; Put(of[0].Id, $"{Capital(Counted(of.Select(m => m.Class.Name), true))} {(of.All(InDock) ? of.Length == 1 ? "lies in the docks." : "lie in the docks." : of.Length == 1 ? "has come out of the Deep." : "have come out of the Deep.")}", false); }
    void Homewards(float takes) { _homewards = true; _leaves = _open + takes - Home; _home ??= Opened(); var to = _home.Value; _eye.Whole = (_eye.Whole.Look, _eye.Whole.Across * _wider); /* the same freedom the view was looked for with, or the camera does not get there */ _eye.Go(look: to.Look, across: to.Across, takes: takes); }

    Key _skippedBy; readonly List<InputEventKey> _early = new(); /// <summary>It flies to its last view.</summary>
    public bool FliesHome => Opening && _homewards;
    /// <summary>A key before the last view stands still. While the view still goes round it skips the rest and does nothing else. While it flies home the key counts, as soon as it is there: whoever presses "2" there wants his second ship. Only the key that
    /// has skipped it, pressed once more, is impatience and does nothing. rule: 69-the-big-night board, order 128</summary>
    void Early(InputEventKey k) { if (!_homewards) _skippedBy = k.Keycode; else if (k.Keycode != _skippedBy) _early.Add(k); if (Opening) Skip(); }

    /// <summary>A key, a click or two fingers: the player has seen enough.</summary>
    void Skip() { while (_saidPlaces < _places.Count) Say(); if (_homewards && _open >= _leaves + Home - Hurries) return; Homewards(Hurries); }
}
