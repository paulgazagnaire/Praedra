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
        if (!Opens || Fought > 0 || _view.Tick > 0) return; var shows = PlaceShows(); if (_view.Marks.IsEmpty && !Chased) { FirstLook(); if (shows == null) return; }
        _comes = _view.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).ToArray(); _open = 0; _homewards = false; _skippedBy = Key.None; _early.Clear(); _places.Clear(); _place = _saidPlaces = 0;
        _toOurs = null; float turn = Faces; if (_comes.Length == 0 && !Chased) { _home = (_eye.Look, _eye.Across); _leaves = ShowsPlace; Shows(shows.Value); return; }
        foreach (var m in _comes) { var s = _s.Ships[m.Id]; s.Stands = Pose(Place(m.Motion), Deg(m.Motion.H)); s.Comes = -1; s.Goes = 1; }
        var left = _comes.ToList(); float at = SeesOurs + (shows is { } s0 ? ShowsPlace + Comes1(s0.Turn) : 0); while (left.Count > 0)
        {
            var of = new List<Rules.MarkView> { left[0] }; left.RemoveAt(0); for (int i = 0; i < left.Count; i++) if (of.Any(m => Place(m.Motion).DistanceTo(Place(left[i].Motion)) < OnePlace)) { of.Add(left[i]); left.RemoveAt(i); i = -1; }
            var (look, across) = Around(of.Select(m => Place(m.Motion)).ToArray()); at += Crosses; _places.Add((of.ToArray(), look, across, at, at += _places.Count == 0 && left.Count == 0 ? SeesOnly : SeesPlace));
        }
        _leaves = at; turn = Hunts(); var ours = Around(Own().Select(s => _s.Ships[s.Id].Flight.Place(_clock)).ToArray()); _eye.Set(ours.Look, ours.Across, turn); if (shows is { } to) { _home = Opened(); _toOurs = ours; Shows(to); } _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn;
        void Shows((Vector3 Look, float Across, float Turn, float Slant) p) { _bare1 = Fetches ? 0 : 1; _faces1 = _eye.Turns; _eye.Set(p.Look, p.Across, p.Turn, p.Slant); _s.Look = _eye.Look; _s.Across = _eye.Across; _s.Turn = _eye.Turn; _s.Slant = _eye.Slant; Unveil(0); }
        (Vector3 Look, float Across) Around(Vector3[] all) { var mid = all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length; float across = Math.Clamp(all.Max(p => p.DistanceTo(mid)) * 3.8f + 2200, 4200, SpaceEye.Fighting); return (mid + new Vector3(0, 0, across * 0.05f).Rotated(Vector3.Up, Mathf.DegToRad(turn)), across); } // a little above the middle: names keep off the line at the lower edge
    }

    /// <summary>Nobody has been seen yet, so there is nothing to fly to: ten kilometres as ever, and as much more as it takes for every ship of the player to stand clear of what is written, with its ring and its name (the stones lead's stranger, 27 December: "the right-hand ship fades under the panel of the chosen ship").</summary>
    void FirstLook()
    {
        _panels = true; var own = Circles(Own().Select(s => s.Id).ToArray()); float most = Fetches ? FetchMost : FirstMost; var at = Goal1.Length > 0 ? Frame([.. own, .. Goal1], (_eye.Look, _eye.Across), most, Blocks(), ShadeRoom) ?? Frame([.. own, .. Goal1], (_eye.Look, _eye.Across), most, Blocks()) : null; at ??= Frame(own, (_eye.Look, _eye.Across), FirstMost, Blocks(), ShadeRoom) ?? Frame(own, (_eye.Look, _eye.Across), FirstMost, Blocks()); _panels = false; if (at is not { } to) return; _eye.Set(to.Look, to.Across, _eye.Turn); _s.Look = _eye.Look; _s.Across = _eye.Across;
    }
    const float ShadeRoom = 90; /* like LeastRoom, 60 points of the picture: so far the shade of a panel reaches beyond it, and a ring that touches it is half gone (The Canyon: his Decree II) */ const float FirstMost = 15500; // metres across: farther out nobody can tell the ships apart (the Admiral, 26 December, 19:51)
    const float FetchMost = 17500; // and when he has come to take a place: his ships AND that place, clear of every panel, are worth two kilometres more; he goes nearer himself as soon as he has sent them

    /// <summary>Who hunts stands at the lower edge of the picture and sees them run away upwards: so many degrees the view is turned for that. Everybody else looks as the place lies. rule: 69-the-big-night board, order 83, 11:18</summary>
    float Hunts()
    {
        if (!Chased || HuntsMe) return Faces; Vector3 Mid(bool his) => _view.Ships.Where(s => s.Side == Side == his).Select(s => Place(s.Motion)).DefaultIfEmpty().Aggregate(Vector3.Zero, (a, b) => a + b) / Math.Max(1, _view.Ships.Count(s => s.Side == Side == his));
        var way = Mid(false) - Mid(true); return way with { Y = 0 } == Vector3.Zero ? Faces : Mathf.RadToDeg(MathF.Atan2(-way.X, -way.Z));
    }

    /// <summary>The place that the fight is about, as big as what stands there: the first view shows it, free of what is written, when there is such a view. The Tabularium lay under the order buttons as Burn the Books opened (the Admiral, 27 December, 08:37). Or the place where the tip of the fight wants a ship to be put: in The Convoy it lay under the panel of the chosen ship (FightPlaces).</summary>
    (Vector3 At, float Reach)[] Goal1 => Duty?.Place is { } p ? [(SpaceLog.Place(p.X, p.Y), p.ReachMm / 1000f * 0.3f)] : Duty != null && OnGuard && _view.Scene.Places == Side && _screen.FightPlaces.TryGetValue(Choice?.Fight ?? Setup, out var at) ? [(SpaceLog.Place(at.X * 1000L, at.Y * 1000L), at.Reach)] : []; // three tenths of its reach: 840 m at the Tabularium, whose rock measures 811; 660 at the big wreck of Roll Call
    const float Outlined = 0.5f / RingWide, Farther = 1.12f; float _wider = 1; // the share of its ring that the hull alone takes; so many times as wide as the whole field the opening may end
    /// <summary>The nearest picture, from ten kilometres on, that holds the player's ships and every place where an enemy came out of the Deep, free of everything that is written; the whole field at most.</summary>
    (Vector3 Look, float Across) Opened()
    {
        var own = Own().Select(s => (At: _s.Ships[s.Id].Flight.Place(_clock) with { Y = 0 }, Reach: _s.Ships[s.Id].Long * RingWide)).ToArray(); var theirs = _comes.Select(m => (At: Place(m.Motion) with { Y = 0 }, Reach: m.Class.BoxLengthMm / 1000f * RingWide))
            .Concat(_view.Ships.Where(s => s.Side != Side).Select(s => (At: _s.Ships[s.Id].Flight.Place(_clock) with { Y = 0 }, Reach: _s.Ships[s.Id].Long * RingWide))).ToArray(); // in a chase they are in sight from the start
        var whole = _eye.Whole; var from = (whole.Look.Lerp(own[0].At, 0.5f), SpaceEye.Fighting); var blocks = Places(true).ToArray(); var goal = Goal1; var found = (goal.Length > 0 ? Holds() : null); if (found == null) { goal = []; found = Holds(); } found ??= whole; _eye.Whole = whole; if (found == whole) _wider = 1; return found.Value;
        (Vector3 Look, float Across)? Holds() => Holds1(1, LeastRoom, 1) ?? Holds1(1, LeastRoom, Farther) ?? Holds1(Outlined, LeastRoom, 1) ?? Holds1(Outlined, 20, Farther) ?? Holds1(1, 10, 1);
        // a ship of the player's that would stand ten pixels from the buttons, in their shade, makes the picture a little wider than the whole field first; only then the outlines of the enemies who have come out of the Deep give up the room for their rings (Burn the Books: his Tender; The Convoy: the names of the two Bonds)
        (Vector3 Look, float Across)? Holds1(float theirs1, float enough, float wider) { _wider = wider; _eye.Whole = (whole.Look, whole.Across * wider); return Frame([.. own, .. goal, .. theirs.Select(t => (t.At, t.Reach * theirs1))], from, _eye.Whole.Across, blocks, enough); }
    }

    // ---------------------------------------------------------------- a place shows itself first (order 188)

    /// <summary>The checks and films that know what comes do without it unless they ask; nothing: only in the game itself.</summary>
    public bool? ShowsPlaces; static readonly HashSet<string> _showed = new(); // the fights whose place has shown itself since the game was started: not when one of them is fought again
    const float ShowsPlace = 2, ComesHome = 1.6f, TurnsBy = 55; /* at 60 the way half round, for whoever takes the other side of Charter, ran at 71 degrees a second; 70 is the mark */ (Vector3 Look, float Across)? _toOurs; float _bare1, _faces1; // seconds: at the place's best side; from there to where the opening stands, and degrees that take one second more; then the view goes to the player's ships; 1: no names, no rings, nothing written; the way the opening looks
    float Comes1(float from) => ComesHome + Math.Abs(Mathf.Wrap(_faces1 - from, -180, 180)) / TurnsBy;
    /// <summary>The player came to take a place: the first thing he sees is that place, with its ring and its name, instead of the best side of the ground (the Admiral, 2026-12-27, The Roll Call: "the place is seen from the first second").</summary>
    public bool Fetches => DutyIs == Rules.SpaceTaskKind.Hold && !OnGuard && !Watching && !Chased; const float FetchWide = 4.5f; // the picture is so many times as wide as the place's reach
    /// <summary>For the check: the place shows itself, without a name, a ring or a line over it; or, when it is what the player came for, with them.</summary>
    public bool PlaceStands => Opening && !_homewards && (_bare1 >= 1 || Fetches) && _open < ShowsPlace; public float Bareness => _bare1; /* for the check: what is drawn over the field in this picture */ public string Overlaid => string.Join(", ", new[] { (_ink.Visible, "lines"), (_over.Visible, "outlines"), (_words.Visible, "words"), (_s.Rim.Visible, "dotted rings"), (_panes.Any(q => q.On && q.Lit > 0), "a panel"), (_s.NamedBy > 0, "names") }.Where(q => q.Item1).Select(q => q.Item2));
    /// <summary>The one side that says best where one is: data/design/space-first-looks.csv, one line for each place; a place without a line opens as ever. Counted from the player's side, for what hangs in the sky, or from stones of the place, for what is built there: in the wide field they lie farther out.</summary>
    (Vector3 Look, float Across, float Turn, float Slant)? PlaceShows()
    {
        if (Fetches && Duty.Place is { } goal) return (ShowsPlaces ?? ByHand <= 0) && (_showed.Add($"{Setup} {Choice?.Fight} {_s.Map.Id}") || ByHand > 0) ? (SpaceLog.Place(goal.X, goal.Y), goal.ReachMm / 1000f * FetchWide, Faces, SpaceLook.Slant) : null;
        if (!(ShowsPlaces ?? ByHand <= 0) || Chased || !_screen.FirstLooks.TryGetValue(_s.Map.Id, out var at) || !_showed.Add($"{Setup} {Choice?.Fight} {_s.Map.Id}") && ByHand <= 0) return null; _faces1 = Hunts(); var ground = _view.Scene.Ground; bool wide = ground?.IsWide == true;
        if (at.Stones.Length == 0) return (new Vector3(at.X, 0, wide ? at.ZWide : at.Z).Rotated(Vector3.Up, Mathf.DegToRad(Faces)), wide ? at.AcrossWide : at.Across, Faces + at.Turn, at.Slant);
        float side = ground?.Mirrored == true ? -1 : 1; var mid = Vector3.Zero; foreach (int k in at.Stones) if (_view.Scene.Rocks.FirstOrDefault(r => r.Id == k) is { } stone) mid += SpaceLog.Place((long)stone.Circles.Average(c => c.X), (long)stone.Circles.Average(c => c.Y)) / at.Stones.Length; else return null;
        return (mid + new Vector3(at.X * side, 0, wide ? at.ZWide : at.Z), wide ? at.AcrossWide : at.Across, at.Turn * side, at.Slant);
    }
    /// <summary>Names, rings and whatever else is drawn over the field come in while the view goes to where the opening stands.</summary>
    void Unveil(float dt) { if (_bare1 <= 0) return; if (!Opening || _homewards || _open >= ShowsPlace + 0.5f) _bare1 = Mathf.MoveToward(_bare1, 0, dt / (Opening && !_homewards ? 0.8f : 0.4f)); _s.NamedBy = 1 - _bare1; _ink.Hides = _over.Hides = _bare1 >= 1; _words.Visible = _s.Rim.Visible = _bare1 < 1; /* the dotted ring of the place and that of the edge too: they ran right behind the Tabularium (the critic of 27 December) */ }

    /// <summary>In every picture until the camera has come to its last view.</summary>
    void OpenOn(float dt)
    {
        if (!Opening) { if (_early.Count > 0) { var keys = _early.ToArray(); _early.Clear(); foreach (var k in keys) Does(k); } Unveil(dt); return; } _open += dt; Unveil(dt); if (_toOurs is { } ours && !_homewards && _open >= ShowsPlace) { _toOurs = null; Turns1(ours, Comes1(_eye.Turns)); } if (_open > 0.2f) _home ??= Opened();
        for (int p = 0; p < _places.Count; p++) { var (of, _, _, there, leaves) = _places[p]; for (int i = 0; i < of.Length; i++) { var s = _s.Ships[of[i].Id]; s.Comes = _open - there + RingsFrom - i * Staggers; s.Goes = 1 - Mathf.SmoothStep(leaves + 0.5f, leaves + 1.1f, _open); } }
        if (_saidPlaces < _places.Count && _open >= _places[_saidPlaces].There + 0.3f) Say();
        if (!_homewards && _place < _places.Count && _open >= _places[_place].There - Crosses) { _eye.Go(look: _places[_place].Look, across: _places[_place].Across, takes: Crosses, arc: 0.35f); _place++; }
        if (!_homewards && _open >= _leaves) Homewards(_comes.Length > 0 ? Home : Comes1(_eye.Turns)); if (_homewards && _open >= _leaves + Home) Stop();
        void Stop() { _open = -1; _opened = _real; _restsAt = _mouse; /* a ship's outline with "Move as far as the edge" hung where the pointer lay from the click in the menu (the critic of build 35) */ foreach (var m in _comes) _s.Ships[m.Id].Stands = null; }
    }
    /// <summary>One line of news for each place.</summary>
    void Say() { var of = _places[_saidPlaces++].Of; Put(of[0].Id, $"{Capital(Counted(of.Select(m => m.Class.Name), true))} {(of.All(InDock) ? of.Length == 1 ? "lies in the docks." : "lie in the docks." : of.Length == 1 ? "has come out of the Deep." : "have come out of the Deep.")}", false); }
    void Homewards(float takes) { _homewards = true; _leaves = _open + takes - Home; _home ??= Opened(); Turns1(_home.Value, takes); }
    /// <summary>Back to the way the opening looks. How far the camera may go is counted from the way it looks: from the one it will have, or a player who skips the place's side ends up beside the view that the fight opens with.</summary>
    void Turns1((Vector3 Look, float Across) to, float takes) { var (turn, slant) = (_s.Turn, _s.Slant); (_s.Turn, _s.Slant) = (_eye.Turns + Faced, SpaceLook.Slant); _eye.Whole = _s.WholeView(); _eye.Whole = (_eye.Whole.Look, _eye.Whole.Across * _wider); /* the same freedom the view was looked for with, or the camera does not get there */ (_s.Turn, _s.Slant) = (turn, slant); _eye.Go(look: to.Look, across: to.Across, turn: Faced, takes: takes); }
    float Faced => _bare1 > 0 || _toOurs != null ? Mathf.Wrap(_faces1 - _eye.Turns, -180, 180) : 0; // from the place's side to the player's

    Key _skippedBy; readonly List<InputEventKey> _early = new(); /// <summary>It flies to its last view.</summary>
    public bool FliesHome => Opening && _homewards;
    /// <summary>A key before the last view stands still. While the view still goes round it skips the rest and does nothing else. While it flies home the key counts, as soon as it is there: whoever presses "2" there wants his second ship. Only the key that
    /// has skipped it, pressed once more, is impatience and does nothing. rule: 69-the-big-night board, order 128</summary>
    void Early(InputEventKey k) { if (!_homewards) _skippedBy = k.Keycode; else if (k.Keycode != _skippedBy) _early.Add(k); if (Opening) Skip(); }

    /// <summary>A key, a click or two fingers: the player has seen enough.</summary>
    void Skip() { while (_saidPlaces < _places.Count) Say(); if (_homewards && _open >= _leaves + Home - Hurries) return; Homewards(Hurries); }
}
